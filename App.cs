using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using static Theme;

partial class App:Form {
 public Scene Scene;
 public string Current="main";
 public List<string> Pins=new List<string>{"main"};
 public Dictionary<string,PanelState> Panels=new Dictionary<string,PanelState>();
 public HashSet<string> Folded=new HashSet<string>();
 public Dictionary<string,List<string>> Order=new Dictionary<string,List<string>>();
 public bool Compact,Organize,Online,Magnet;
 public HashSet<string> Muted=new HashSet<string>();
 public bool Selected(string key)=>surface.Selection.Contains(key);
 public string AskGroup()=>Ask("Nom du groupe de contrôle","Groupe "+(Panels.Values.Select(p=>p.Group).Where(g=>g!=null).Distinct().Count()+1));
 public void Notice(string text){info.Text=text;}
 public void RefreshBoards(){Sync();}
 public void ToggleOrder(){Organize=!Organize;Hint();surface.Invalidate();}
 MagnetButton magnet=new MagnetButton();
 bool follow,dirty,readOnly;
 Library library;
 Link link;int actualPort,portTicks;
 HashSet<long> subscribed=new HashSet<long>();
 Dictionary<long,double> pending=new Dictionary<long,double>();
 Browser browser=new Browser();
 Surface surface=new Surface();
 TextBox search=new TextBox();
 Label status=new Label(),info=new Label(),deck=new Label();
 Button presets,port,followBtn,organizeBtn,compactBtn;
 Timer timer=new Timer{Interval=22};
 Button minus,plus,scale,fit,quick;
 bool gDown;
 ToolTip shortcuts=new ToolTip();
 public void SelectionChanged(){browser.Invalidate();surface.Invalidate();}
 public void ZoomText(float z){if(scale!=null)scale.Text=(z*100).ToString("0")+" %";}
 public string Query=>search.Text;
 public bool Testing;
 public string result="";
 public App(bool testing){
  Testing=testing;
  try{library=testing?new Library():Library.Load();}
  catch{library=new Library();readOnly=true;}
  Font=Regular;Text="Dashboard 2   /   Resolume";BackColor=Bg;ForeColor=White;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1190,735);MinimumSize=new Size(1020,470);
  AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;KeyPreview=true;
  browser.app=this;surface.app=this;
  Controls.Add(browser);Controls.Add(surface);
  LabelAt(status,13,0,154,43,Mint);BuildMidi();
  presets=Btn("Presets   ▾",255,93,Pick);
  Btn("+  Enregistrer",352,105,SavePreset);
  quick=Btn("G",461,33,()=>{surface.QuickGroup();surface.Focus();});
  quick.Font=Bold;quick.ForeColor=Mint;quick.AccessibleName="Grouper la sélection";
  shortcuts.SetToolTip(quick,"G   ·   Grouper la sélection immédiatement");
  organizeBtn=Btn("Groupes ▾",498,89,()=>surface.Groups(organizeBtn));
  compactBtn=Btn("Disposition ▾",590,114,()=>surface.LayoutMenu(compactBtn));
  followBtn=Btn("Suivre Arena",755,119,()=>{follow=!follow;State(followBtn,follow);Sync();});
  magnet.SetBounds(709,7,41,30);Controls.Add(magnet);
  magnet.Click+=(s,e)=>{Magnet=!Magnet;magnet.Active=Magnet;magnet.Invalidate();surface.Invalidate();Hint();};
  port=Btn("Auto",879,101,SetPort);
  search.BorderStyle=BorderStyle.None;search.BackColor=Tile;search.ForeColor=White;
  search.SetBounds(14,58,224,24);search.TextChanged+=(s,e)=>browser.RefreshList(true);Controls.Add(search);
  LabelAt(deck,10,82,235,30,Dim);
  LabelAt(info,13,0,950,29,Dim);
  minus=Btn("−",0,34,()=>surface.ZoomBy(1/1.2));
  plus=Btn("+",0,34,()=>surface.ZoomBy(1.2));
  scale=Btn("100 %",0,75,()=>surface.TopView());
  fit=Btn("Tout cadrer",0,106,()=>surface.Fit());
  LayoutUI();Resize+=(s,e)=>LayoutUI();
  Hint();
  timer.Tick+=(s,e)=>{
   if(!Online&&library.Port==0&&++portTicks>=150){portTicks=0;if(library.ResolvePort()!=actualPort)Connect();}
   if(Online&&pending.Count>0){
    var changes=pending.ToArray();pending.Clear();
    foreach(var item in changes)_=link.Send("set",item.Key,item.Value);
   }
   if(dirty){surface.Invalidate();dirty=false;}
  };
  Shown+=(s,e)=>{
   Cue(search.Handle,0x1501,(IntPtr)1,"Rechercher un clip, un layer…");
   if(readOnly)MessageBox.Show("Le fichier de presets est illisible. Sauvegarde désactivée pour le préserver.\n"+Library.FileName);
   Connect();timer.Start();surface.Focus();
   if(!Testing&&!String.IsNullOrEmpty(library.MidiDevice))OpenInput(library.MidiDevice);
  };
  FormClosed+=(s,e)=>{timer.Stop();midi.Dispose();link?.Dispose();};
  KeyUp+=(s,e)=>{if(e.KeyCode==Keys.G)gDown=false;};
  Deactivate+=(s,e)=>gDown=false;
  KeyDown+=(s,e)=>{
   if(e.Control&&e.KeyCode==Keys.L){e.SuppressKeyPress=true;ToggleMidi();return;}
   if(Learning&&e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;ToggleMidi();return;}
   if(!search.Focused&&e.KeyCode==Keys.G&&e.Modifiers==Keys.None){
    e.Handled=true;
    if(!gDown){gDown=true;surface.QuickGroup();}
    return;
   }
   if(e.Control&&e.KeyCode==Keys.D0){e.SuppressKeyPress=true;surface.TopView();}
   if(e.Control&&e.KeyCode==Keys.D1){e.SuppressKeyPress=true;surface.Fit();}
   if(e.Control&&e.KeyCode==Keys.S){e.SuppressKeyPress=true;SavePreset();}
   if(e.Control&&e.KeyCode==Keys.M){e.SuppressKeyPress=true;magnet.PerformClick();}
   if(e.Control&&e.KeyCode==Keys.F){e.SuppressKeyPress=true;search.Focus();search.SelectAll();}
   if(!search.Focused&&e.KeyCode==Keys.Delete){if(Learning)DeleteMapping(armedKey,armedSlot);else surface.CloseSelection();e.SuppressKeyPress=true;}
   if(!search.Focused&&e.Control&&e.KeyCode==Keys.G){e.SuppressKeyPress=true;surface.CreateGroup();}
   if(!search.Focused&&e.Control&&e.KeyCode==Keys.A){e.SuppressKeyPress=true;surface.SelectAllPanels();}
   if(e.KeyCode==Keys.Escape){search.Clear();surface.CancelDrag();surface.Selection.Clear();surface.Focus();browser.Invalidate();}
  };
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,EntryPoint="SendMessageW")]
 static extern IntPtr Cue(IntPtr h,int m,IntPtr w,string t);
 void LabelAt(Label l,int x,int y,int w,int h,Color c){
  l.ForeColor=c;l.BackColor=Header;l.SetBounds(x,y,w,h);l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;l.Font=Mini;Controls.Add(l);
 }
 Button Btn(string name,int x,int w,Action action){
  var b=new Button{Text=name,FlatStyle=FlatStyle.Flat,BackColor=Tile,ForeColor=White,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(72,79,77);
  b.SetBounds(x,7,w,30);b.Click+=(s,e)=>action();Controls.Add(b);return b;
 }
 void State(Button b,bool on){b.BackColor=on?Color.FromArgb(39,81,69):Tile;b.ForeColor=on?Mint:White;Hint();}
 void Hint(){
  info.Text=Organize?"Organisation    /    Glisse les boutons pour les réordonner. Glisse un titre pour déplacer son dashboard.":"G   •   Grouper     Ctrl + molette   •   Zoom     Ctrl + Maj + molette   •   Taille     Clic molette   •   Vue";
 }
 void LayoutUI(){
  int w=ClientSize.Width,h=ClientSize.Height;
  browser.SetBounds(0,113,250,h-144);int dy=Learning?46:0;
  midiBar.SetBounds(255,48,w-260,43);
  surface.SetBounds(255,48+dy,w-260,h-79-dy);
  minus.SetBounds(w-268,h-28,34,26);scale.SetBounds(w-233,h-28,75,26);plus.SetBounds(w-157,h-28,34,26);fit.SetBounds(w-118,h-28,106,26);
  info.SetBounds(12,h-29,w-290,29);port.Left=w-113;Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;Rect(g,Header,0,0,Width,44);Rect(g,Header,0,ClientSize.Height-29,Width,29);
  Rect(g,Tile,7,51,236,30);Rect(g,Header,0,82,250,30);
 }
 public List<Board> VisibleBoards(){
  var keys=Pins;
  if(Scene==null)return new List<Board>();
  return keys.Distinct().Where(Scene.All.ContainsKey).Select(k=>Scene.All[k]).ToList();
 }
 public List<Dial> Ordered(Board b){
  List<string> order;
  if(!Order.TryGetValue(b.Key,out order))return b.Dials;
  return b.Dials.OrderBy(d=>order.Contains(d.Slot)?order.IndexOf(d.Slot):999).ToList();
 }
 public void Pin(string key){
  if(!Pins.Contains(key)){Choose(key);return;}
  Pins.Remove(key);surface.Selection.Remove(key);
  if(Current==key)Current=Pins.LastOrDefault()??"";
  Sync();
 }
 public void Raise(string key){
  if(Pins.LastOrDefault()!=key){Pins.Remove(key);Pins.Add(key);}
  Current=key;browser.Invalidate();surface.Invalidate();
 }
 public void Choose(string key){
  if(Scene==null||!Scene.All.ContainsKey(key))return;
  Raise(key);surface.SelectOnly(key);Folded.Remove(key);Sync();surface.Reveal(key);
 }
 public void Adjust(Board source,Dial dial,double value){
  Set(dial,value);
  var group=Panels[source.Key].Group;
  if(group==null||Muted.Contains(group))return;
  foreach(var b in VisibleBoards()){
   PanelState frame;
   if(b==source||!Panels.TryGetValue(b.Key,out frame)||frame.Group!=group)continue;
   var d=b.Dials.FirstOrDefault(x=>x.Slot==dial.Slot);
   if(d!=null)Set(d,value);
  }
 }
 public void Set(Dial dial,double value){
  if(!Online||Testing||!Scene.Params.ContainsKey(dial.Id))return;
  dial.Value=Math.Max(0,Math.Min(1,value));pending[dial.Id]=dial.Value;dirty=true;
 }
 void Post(Link source,Action action){
  if(!IsHandleCreated||IsDisposed)return;
  try{BeginInvoke((Action)(()=>{if(link==source&&!IsDisposed)action();}));}catch(InvalidOperationException){}
 }
 void Offline(string reason){
  Online=false;pending.Clear();subscribed.Clear();surface.CancelDrag();
  status.ForeColor=Orange;status.Text=reason;
  surface.Invalidate();
 }
 void Connect(){
  link?.Dispose();Offline("Connexion…");
  actualPort=library.ResolvePort();port.Text=(library.Port==0?"Auto ":"Port ")+actualPort;
  var l=link=new Link(actualPort);
  l.Status=msg=>Post(l,()=>{Offline(msg);if(Testing)result+=msg+"\n";});
  l.Update=scene=>Post(l,()=>Accept(scene));
  l.Removed=id=>Post(l,()=>{subscribed.Remove(id);});
  l.Change=(id,value)=>Post(l,()=>{
   if(!Online||Scene==null)return;
   Dial d;Board b;
   if(Scene.Params.TryGetValue(id,out d)&&!surface.Dragging(id)&&!pending.ContainsKey(id)&&value is IConvertible&&!(value is string)){
    d.Value=Convert.ToDouble(value);dirty=true;
    if(Testing&&result.IndexOf("Retour")<0)result+="Retour "+id+"\n";
   }else if(Scene.Select.TryGetValue(id,out b)){
    bool now=value is bool&&(bool)value;
    if(follow&&now&&!b.Selected&&!surface.Busy)Choose(b.Key);
    b.Selected=now;
   }
  });
  Task.Run(()=>l.Run());
 }
 void Accept(Scene next){
  bool changed=Scene==null||Scene.Name!=next.Name||Scene.Identity!=next.Identity;
  bool deckChanged=changed||Scene.DeckId!=next.DeckId;
  if(deckChanged)armedKey=armedSlot=null;
  if(changed){
   List<MidiAssignment> saved;
   mappings=library.Midi.TryGetValue(next.Name,out saved)?saved.Select(m=>m.Copy()).ToList():new List<MidiAssignment>();
  }
  if(deckChanged){surface.TopView();surface.Selection.Clear();search.Clear();pending.Clear();Current="main";Folded.Remove("main");}
  if(follow&&!deckChanged&&!surface.Busy){
   var selected=next.List.LastOrDefault(b=>b.Selected&&Scene.All.ContainsKey(b.Key)&&!Scene.All[b.Key].Selected);
   if(selected!=null){Current=selected.Key;Folded.Remove(Current);}
  }
  if(changed){Muted.Clear();Pins.Clear();Panels.Clear();Order.Clear();Folded.Clear();Current="main";}
  if(deckChanged&&!Pins.Contains("main"))Pins.Insert(0,"main");
  if(follow&&!deckChanged&&Current!=""&&next.All.ContainsKey(Current)&&!Pins.Contains(Current))Pins.Add(Current);
  if(Scene!=null&&Scene.Identity!=next.Identity){pending.Clear();subscribed.Clear();}
  surface.CancelDrag();Scene=next;Online=true;
  if(!Scene.All.ContainsKey(Current))Current=Pins.LastOrDefault(Scene.All.ContainsKey)??"";
  status.Text="●   "+Scene.Name+"   /   Arena";status.ForeColor=Mint;
  deck.Text="DECK    "+Scene.Deck+"    ·    "+Scene.List.Count(b=>b.Kind=="Clip")+" clips";
  browser.RefreshList(deckChanged);Sync();if(follow||deckChanged)surface.Reveal(Current);
 }
 void Sync(){
  browser.Invalidate();surface.Invalidate();
  if(!Online)return;
  var ids=new HashSet<long>(VisibleBoards().SelectMany(b=>b.Dials).Select(d=>d.Id));
  if(follow)ids.UnionWith(Scene.Select.Keys);
  foreach(var id in subscribed.Except(ids))_=link.Send("unsubscribe",id);
  foreach(var id in ids.Except(subscribed))_=link.Send("subscribe",id);
  subscribed=ids;
 }
 string Ask(string title,string initial){
  using(var f=new Form{Text=title,BackColor=Header,ForeColor=White,FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(380,99),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,Font=Regular}){
   var t=new TextBox{Text=initial,BackColor=Tile,ForeColor=White,MaxLength=72};t.SetBounds(13,14,354,26);
   var ok=new Button{Text="Valider",BackColor=Mint,ForeColor=Bg,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};
   ok.SetBounds(263,54,104,30);var no=new Button{Text="Annuler",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
   no.SetBounds(148,54,104,30);f.Controls.AddRange(new Control[]{t,ok,no});f.AcceptButton=ok;f.CancelButton=no;
   return f.ShowDialog(this)==DialogResult.OK?t.Text.Trim():null;
  }
 }
 bool Persist(){
  if(readOnly)return false;
  try{library.Save();return true;}catch(Exception ex){MessageBox.Show(ex.Message,"Sauvegarde impossible");return false;}
 }
 void SetPort(){
  string value=Ask("Port du serveur web · 0 pour automatique",library.Port.ToString());if(value==null)return;
  int p;if(!int.TryParse(value,out p)||p<0||p>65535){MessageBox.Show("Port invalide.");return;}
  library.Port=p;port.Text="Port "+p;Persist();Connect();
 }
 Preset CapturePreset(string name){
  var p=new Preset{Name=name,Composition=Scene.Name,Current=Current,Pins=Pins.Where(Scene.All.ContainsKey).ToList(),Folded=Folded.ToList(),Compact=Compact};
  surface.Place();
  p.Midi=mappings.Where(m=>p.Pins.Contains(m.Board)).Select(m=>m.Copy()).ToList();
  p.Zoom=surface.Zoom;p.PanX=surface.PanX;p.PanY=surface.PanY;
  p.Stack=p.Pins.ToList();p.Magnet=Magnet;p.Muted=Muted.ToList();
  p.Panels=Panels.Where(k=>p.Stack.Contains(k.Key)).ToDictionary(k=>k.Key,k=>k.Value.Copy());
  foreach(var b in VisibleBoards()){
   p.Order[b.Key]=Ordered(b).Select(d=>d.Slot).ToList();
   p.Values[b.Key]=b.Dials.ToDictionary(d=>d.Slot,d=>d.Value);
  }
  return p;
 }
 void SavePreset(){
  if(!Online||readOnly)return;
  string name=Ask("Enregistrer la disposition et les valeurs","");if(string.IsNullOrEmpty(name)||!Online)return;
  var old=library.Presets.Find(p=>p.Composition==Scene.Name&&String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
  if(old!=null&&MessageBox.Show("Remplacer « "+name+" » ?","Presets",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  if(old!=null)library.Presets.Remove(old);
  library.Presets.Add(CapturePreset(name));
  if(Persist())info.Text="Preset enregistré   /   "+name;
 }
 void Recall(Preset p,bool values){
  if(!Online||Scene.Name!=p.Composition)return;
  if(values){
   var before=Scene;
   if(MessageBox.Show(this,"Appliquer les valeurs de « "+p.Name+" » aux dashboards enregistrés, composition comprise ?","Modifier le live",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes||!Online||Scene!=before)return;
  }
  armedKey=armedSlot=null;
  if(p.Midi!=null)mappings=p.Midi.Select(m=>m.Copy()).ToList();
  Pins=(p.Stack??new List<string>{"main"}.Concat(p.Pins).Concat(new[]{p.Current})).Where(k=>k!=null&&Scene.All.ContainsKey(k)).Distinct().ToList();
  Current=Pins.Contains(p.Current)?p.Current:Pins.LastOrDefault()??"";
  Panels=(p.Panels??new Dictionary<string,PanelState>()).Where(k=>k.Value!=null).ToDictionary(k=>k.Key,k=>k.Value.Copy());
  surface.Selection.Clear();Muted=new HashSet<string>(p.Muted??new List<string>());
  Folded=new HashSet<string>(p.Folded);Order=p.Order.ToDictionary(k=>k.Key,k=>k.Value.ToList());Compact=p.Compact;Magnet=p.Magnet;magnet.Active=Magnet;magnet.Invalidate();Hint();
  Sync();surface.View(p.Zoom,p.PanX,p.PanY);int missing=0;
  foreach(var kv in p.Values){
   Board b;if(!Scene.All.TryGetValue(kv.Key,out b)){missing++;continue;}
   if(values)foreach(var d in b.Dials)if(kv.Value.ContainsKey(d.Slot))Set(d,kv.Value[d.Slot]);
  }
  info.Text=p.Name+"   /   "+(values?"Disposition et valeurs":"Disposition seule")+(missing>0?"   /   "+missing+" dashboard(s) absent(s) du deck":"");
 }
 void Pick(){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=Regular,BackColor=Header,ForeColor=White};
  var entries=library.Presets.Where(p=>Scene!=null&&p.Composition==Scene.Name).OrderBy(p=>p.Name).ToList();
  if(entries.Count==0)menu.Items.Add("Aucun preset pour cette composition").Enabled=false;
  foreach(var p in entries){
   var root=new ToolStripMenuItem(p.Name.Replace("&","&&"));
   root.DropDownItems.Add("Charger la disposition",null,(s,e)=>Recall(p,false));
   root.DropDownItems.Add("Charger avec les valeurs…",null,(s,e)=>Recall(p,true));
   root.DropDownItems.Add("Supprimer…",null,(s,e)=>{
    if(!readOnly&&MessageBox.Show("Supprimer « "+p.Name+" » ?","Presets",MessageBoxButtons.YesNo)==DialogResult.Yes){library.Presets.Remove(p);Persist();}
   });
   menu.Items.Add(root);
  }
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("Ouvrir le dossier des presets",null,(s,e)=>{string dir=Path.GetDirectoryName(Library.FileName);Directory.CreateDirectory(dir);System.Diagnostics.Process.Start("explorer.exe","\""+dir+"\"");});
  menu.Closed+=(s,e)=>BeginInvoke((Action)(()=>menu.Dispose()));
  menu.Show(presets,0,presets.Height);
 }
 public async Task Check(){
  try{
   for(int i=0;i<150&&!Online;i++)await Task.Delay(100);
   if(!Online)throw new Exception("Pas de connexion");
   result+="Sources "+Scene.All.Count+" / "+Scene.Params.Count+" paramètres\n";
   if(Current!="main"||VisibleBoards().Count!=1)throw new Exception("défaut");
   var group=Scene.List.First(b=>b.Kind=="Groupe");Pin(group.Key);
   var layer=Scene.List.First(b=>b.Kind=="Layer");Pin(layer.Key);
   var clip=Scene.List.First(b=>b.Kind=="Clip");Choose(clip.Key);
   surface.TileAll();Panels[group.Key].Tint=Color.FromArgb(103,201,255).ToArgb();Panels[layer.Key].Tint=Color.FromArgb(247,173,83).ToArgb();Panels[clip.Key].Tint=Color.FromArgb(199,153,255).ToArgb();Order[clip.Key]=clip.Dials.AsEnumerable().Reverse().Select(x=>x.Slot).ToList();
   surface.Bind(new[]{layer.Key,group.Key},"Lumière");Magnet=true;
   surface.View(1.25f,22,19);
   ToggleMidi();Arm(group,group.Dials[0],false);ReceiveMidi(0xb0|(16<<8)|(64<<16));ToggleMidi();
   var saved=CapturePreset("test");mappings.Clear();surface.TopView();library.Presets.Add(saved);library.Save();Pins.Clear();Order.Clear();Choose("main");Recall(Library.Load().Presets[0],false);
   if(Mapping(group.Key,group.Dials[0].Slot)?.Number!=16||surface.Zoom!=1.25f||surface.PanX!=22||surface.PanY!=19||!Magnet||Panels[group.Key].Group!="Lumière"||VisibleBoards().Count!=4||Ordered(clip)[0]!=clip.Dials.Last()||Panels.Count!=4||Panels[group.Key].Tint!=Color.FromArgb(103,201,255).ToArgb()||Panels[layer.Key].X!=saved.Panels[layer.Key].X)throw new Exception("preset");
   Hint();result+="Preset OK\n";
   await Task.Delay(900);
   using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));bmp.Save("Apercu.png");}
   surface.TopView();await Task.Delay(260);
   using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));bmp.Save("Vue.png");}
   ToggleMidi();Arm(group,group.Dials[1],false);await Task.Delay(150);
   using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));bmp.Save("Midi.png");}
   if(!result.Contains("Retour"))throw new Exception("aucun retour");
   result+="OK";
  }catch(Exception e){result+=e.ToString();}
  File.WriteAllText("result.txt",result);Close();
 }
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  bool test=args.Contains("--check");
  if(test)Library.FileName=Path.GetFullPath("test-presets.json");
  var form=new App(test);
  if(test){form.ShowInTaskbar=false;form.Opacity=0;form.Shown+=async(s,e)=>await form.Check();}
  Application.Run(form);
 }
}












