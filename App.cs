using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using static Theme;

partial class App:PanelWindow {
 public Scene Scene;
 public string Current="main";
 public List<string> Pins=new List<string>{"main"};
 public Dictionary<string,PanelState> Panels=new Dictionary<string,PanelState>();
 public HashSet<string> Folded=new HashSet<string>();
 public Dictionary<string,List<string>> Order=new Dictionary<string,List<string>>();
 public bool Compact,Organize,Online,Magnet;
 public HashSet<string> Muted=new HashSet<string>();
 public string PanelName(string k,string fallback){
  PanelState p;Dictionary<string,string> names;string text;
  if(Panels.TryGetValue(k,out p)&&p.Title!=null)return String.IsNullOrWhiteSpace(p.Title)?fallback:p.Title;
  if(Scene!=null&&library.Names.TryGetValue(Profile,out names)&&names.TryGetValue(k,out text))return text;
  return fallback;
 }
 public void Rename(string k,string name){
  if(Scene==null||!Scene.All.ContainsKey(k)||!Panels.ContainsKey(k))return;
  name=name.Trim();Panels[k].Title=name;
  Dictionary<string,string> names;
  if(!library.Names.TryGetValue(Profile,out names))library.Names[Profile]=names=new Dictionary<string,string>();
  if(name.Length==0)names.Remove(k);else names[k]=name;
  if(!Persist())Notice("Nom modifié pour cette session seulement.");
  browser.RefreshList();surface.Invalidate();picker?.ResetScene(false);
 }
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
 Dictionary<long,object> pending=new Dictionary<long,object>();
 Browser browser=new Browser();
 Surface surface=new Surface();
 TextBox search=new TextBox();
 Label status=new Label(),info=new Label(),deck=new Label();
 Button tuto,saveButton,previewButton,presets,port,followBtn,organizeBtn,compactBtn;
 Timer timer=new Timer{Interval=22};
 Button minus,plus,scale,fit,quick;
 bool gDown;
 ToolTip shortcuts=new ToolTip();
 public void SelectionChanged(){picker?.RefreshTarget();browser.Invalidate();surface.Invalidate();}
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
  StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1190,735);MinimumSize=new Size(390,300);
  AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;KeyPreview=true;
  browser.app=this;surface.app=this;
  Controls.Add(browser);Controls.Add(surface);
  LabelAt(status,10,0,77,43,Mint);BuildMidi();InitPick();
  tuto=Btn("Tuto",0,54,()=>Tutorial.Open(this));tuto.ForeColor=Mint;
  shortcuts.SetToolTip(tuto,"Guide et raccourcis   ·   F1");
  presets=Btn("Presets   ▾",255,93,Pick);
  saveButton=Btn("+  Enregistrer",352,105,SavePreset);
  quick=Btn("G",461,33,()=>{surface.QuickGroup();surface.Focus();});
  quick.Font=Bold;quick.ForeColor=Mint;quick.AccessibleName="Grouper la sélection";
  shortcuts.SetToolTip(quick,"G   ·   Grouper la sélection immédiatement");
  organizeBtn=Btn("Groupes ▾",498,89,()=>surface.Groups(organizeBtn));
  compactBtn=Btn("Disposition ▾",590,114,()=>surface.LayoutMenu(compactBtn));
  followBtn=Btn("Suivre Arena",755,119,()=>{follow=!follow;State(followBtn,follow);Sync();});
  magnet.SetBounds(709,7,41,30);Controls.Add(magnet);
  magnet.Click+=(s,e)=>{Magnet=!Magnet;magnet.Active=Magnet;magnet.Invalidate();surface.Invalidate();Hint();};
  previewButton=Btn("Previews",0,96,OpenWall);previewButton.ForeColor=Mint;
  shortcuts.SetToolTip(previewButton,"Matrice indépendante   •   Ctrl + Maj + M");
  FormClosed+=(s,e)=>{closingWall=true;wall?.Close();ArenaFrame.Restore();};
  port=Btn("Auto",879,101,SetPort);
  search.BorderStyle=BorderStyle.None;search.BackColor=Tile;search.ForeColor=White;
  search.SetBounds(14,58,144,24);search.TextChanged+=(s,e)=>browser.RefreshList(true);Controls.Add(search);
  LabelAt(deck,10,82,235,30,Dim);
  LabelAt(info,13,0,950,29,Dim);
  minus=Btn("−",0,34,()=>surface.ZoomBy(1/1.2));
  plus=Btn("+",0,34,()=>surface.ZoomBy(1.2));
  scale=Btn("100 %",0,75,()=>surface.TopView());
  fit=Btn("Tout cadrer",0,106,()=>surface.Fit());
  tools=new WindowTools(this,testing,Duo,()=>false);tools.Drag(this);tools.Drag(status);tools.Drag(deck);tools.Drag(info);InitSlide();
  LayoutUI();Resize+=(s,e)=>LayoutUI();
  Hint();
  timer.Tick+=(s,e)=>{
   Checkpoint();
   if(!Online&&library.Port==0&&++portTicks>=150){portTicks=0;if(library.ResolvePort()!=actualPort)Connect();}
   if(Picking)picker.Poll();if(Online&&pending.Count>0){
    var changes=pending.ToArray();pending.Clear();
    foreach(var item in changes)_=link.Send("set",item.Key,item.Value);
   }
   if(dirty){surface.Invalidate();dirty=false;}
  };
  Shown+=(s,e)=>{
   Cue(search.Handle,0x1501,(IntPtr)1,"Rechercher…");
   if(readOnly)MessageBox.Show("Le fichier de presets est illisible. Sauvegarde désactivée pour le préserver.\n"+Library.FileName);
   Connect();timer.Start();surface.Focus();
   if(tools.ReopenWall&&!Testing)OpenWall();
   if(!Testing&&!String.IsNullOrEmpty(library.MidiDevice))OpenInput(library.MidiDevice);
  };
  FormClosed+=(s,e)=>{timer.Stop();midi.Dispose();link?.Dispose();};
  KeyUp+=(s,e)=>{if(e.KeyCode==Keys.G)gDown=false;};
  Deactivate+=(s,e)=>gDown=false;
  KeyDown+=(s,e)=>{
   if(surface.Editing)return;
   if(e.Control&&e.Shift&&e.KeyCode==Keys.M){e.SuppressKeyPress=true;OpenWall();return;}
   if(e.Control&&e.KeyCode==Keys.P){e.SuppressKeyPress=true;OpenPicker();return;}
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
   if(e.KeyData==(Keys.Control|Keys.B)){e.SuppressKeyPress=true;Fold(!collapsed);return;}
   if(e.Control&&e.KeyCode==Keys.F){e.SuppressKeyPress=true;Fold(false);search.Visible=true;search.Focus();search.SelectAll();}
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
 int topSize=44;
 void LayoutUI(){
  int w=ClientSize.Width,h=ClientSize.Height;
  if(w<=0||h<=0||WindowState==FormWindowState.Minimized)return;
  SuspendLayout();
  int x=9,y=9;
  bool footerPreview=w>=995&&w<1098;
  foreach(Control c in new Control[]{status,midiButton,pipette,presets,saveButton,quick,organizeBtn,compactBtn,magnet,followBtn,port,tuto,previewButton}){
   if(c==previewButton&&footerPreview)continue;
   if(x+c.Width>w-8){x=9;y+=34;}
   c.SetBounds(x,y,c.Width,30);x+=c.Width+4;
  }
  topSize=y+36;
  if(footerPreview)previewButton.SetBounds(w-386,h-29,108,25);
  else previewButton.Width=96;
  if(narrowMode!=(w<550)){narrowMode=w<550;slideTimer.Stop();collapsed=narrowMode||tools.Folded;tabLayers.Open=collapsed?0:1;}
  PositionPanels();tools.Layout(false);
  bool slim=w<625;
  int end=w-9;fit.Visible=w>=395;
  fit.Text=slim?"Tout":"Tout cadrer";fit.SetBounds(end-(slim?47:106),h-29,slim?47:106,25);
  int bx=fit.Left-3;
  foreach(var c in new[]{plus,scale,minus}){
   int width=c==scale?(slim?51:72):(slim?25:34);
   c.Visible=w>=528;bx-=width;c.SetBounds(bx,h-29,width,25);bx-=2;
  }
  int remaining=(footerPreview?previewButton.Left:bx)-347;
  info.Visible=remaining>=100;info.SetBounds(341,h-29,Math.Max(1,remaining),25);
  ResumeLayout(false);Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;Rect(g,Header,0,0,Width,topSize);Rect(g,Header,0,ClientSize.Height-30,Width,30);
  Rect(g,Tile,Offset+7,topSize+7,236,30);Rect(g,Header,Offset,topSize+38,250,30);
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
  Current=key;picker?.RefreshTarget();browser.Invalidate();surface.Invalidate();
 }
 public void Choose(string key){
  if(Scene==null||!Scene.All.ContainsKey(key))return;
  Raise(key);surface.SelectOnly(key);picker?.RefreshTarget();Folded.Remove(key);Sync();surface.Reveal(key);
 }
 public void Adjust(Board source,Dial dial,double value){
  Set(dial,value);
  if(source.Kind=="Perso")return;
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
  if(!Online||Testing||(!Scene.Params.ContainsKey(dial.Id)&&!Scene.ById.ContainsKey(dial.Id)))return;
  if(dial.Pulse){if(value>=.5)Fire(dial);return;}
  if(dial.Textual)return;
  dial.Value=Math.Max(0,Math.Min(1,value));var raw=dial.Output(dial.Value);pending[dial.Id]=raw;
  if(dial.Kind!=null)dial.Read(raw);
  dirty=true;
 }
 void Post(Link source,Action action){
  if(!IsHandleCreated||IsDisposed)return;
  try{BeginInvoke((Action)(()=>{if(link==source&&!IsDisposed)action();}));}catch(InvalidOperationException){}
 }
 void Offline(string reason){
  if(Online)Remember();colors?.Close();Online=false;pending.Clear();subscribed.Clear();surface.CancelDrag();
  status.ForeColor=Orange;status.Text=reason;
  surface.Invalidate();
 }
 void Connect(){
  link?.Dispose();Offline("Connexion…");
  actualPort=library.ResolvePort();port.Text=(library.Port==0?"Auto ":"Port ")+actualPort;
  var l=link=new Link(actualPort);
  l.Status=msg=>Post(l,()=>{Offline(msg);if(Testing)result+=msg+"\n";});
  l.PaletteChanged=(id,chips)=>Post(l,()=>{
   Dial d;if(!Online||Scene==null||!Scene.ById.TryGetValue(id,out d)||d.Kind!="ParamColor"||d.Swatches.SequenceEqual(chips))return;
   d.Swatches=chips;d.Version++;dirty=true;
   if(Picking)picker.Offer(d);
  });
  l.Update=scene=>Post(l,()=>Accept(scene));
  l.Removed=id=>Post(l,()=>{subscribed.Remove(id);});
  l.Change=(id,value,updated,path)=>Post(l,()=>{
   if(!Online||Scene==null)return;
   Dial known;if(Scene.ById.TryGetValue(id,out known)&&!string.IsNullOrEmpty(path))known.Osc=path;
   if(!surface.Dragging(id)&&!pending.ContainsKey(id))PickChange(id,value,updated);
   Dial d;Board b;
   if(Scene.Params.TryGetValue(id,out d)&&!surface.Dragging(id)&&!pending.ContainsKey(id)&&value is IConvertible&&!(value is string)){
    d.Value=Convert.ToDouble(value);dirty=true;
    if(Testing&&result.IndexOf("Retour")<0)result+="Retour "+id+"\n";
   }else if(Scene.Select.TryGetValue(id,out b)){
    bool now=value is bool&&(bool)value;
    bool hit=now&&!b.Selected;
    b.Selected=now;
    if(updated&&now&&Picking)PickSelection(b);
    else if(!Picking&&follow&&hit&&!surface.Busy)Choose(b.Key);
   }
  });
  Task.Run(()=>l.Run());
 }
 internal string Profile;
 string ProfileFor(Scene next){
  string name=next.Name??"";
  const string suffix="_autosave";
  if(name.Length<=suffix.Length||!name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))return name;
  string original=name.Substring(0,name.Length-suffix.Length);
  if(library.Custom.ContainsKey(name)||library.Midi.ContainsKey(name)||library.Names.ContainsKey(name)||library.Presets.Any(p=>p.Composition==name))return name;
  return library.Custom.ContainsKey(original)||library.Midi.ContainsKey(original)||library.Names.ContainsKey(original)||library.Presets.Any(p=>p.Composition==original)||File.Exists(Path.Combine(Sessions.Folder(original),"deck-"+next.DeckId+".json"))?original:name;
 }
 void Accept(Scene next){
  bool changed=Scene==null||Scene.Name!=next.Name||Scene.Identity!=next.Identity;
  bool deckChanged=changed||Scene.DeckId!=next.DeckId;
  if(deckChanged&&Scene!=null)Remember();
  if(!deckChanged)foreach(var entry in next.ById){Dial prev;if(Scene.ById.TryGetValue(entry.Key,out prev))entry.Value.Osc=prev.Osc;}
  if(deckChanged)armedKey=armedSlot=null;
  if(changed)Profile=ProfileFor(next);
  if(changed)Custom=library.Custom.ContainsKey(Profile)?CloneSets(library.Custom[Profile]):new Dictionary<string,List<string>>();
  if(changed)Labels=library.Labels!=null&&library.Labels.ContainsKey(Profile)?CloneLabels(library.Labels[Profile]):new Dictionary<string,Dictionary<string,string>>();
  next.RestoreCustom(Custom);
  var newlySelected=!deckChanged&&Picking?next.List.FirstOrDefault(b=>b.Kind=="Clip"&&b.Selected&&Scene.All.ContainsKey(b.Key)&&!Scene.All[b.Key].Selected):null;
  if(changed){
   List<MidiAssignment> saved;
   mappings=library.Midi.TryGetValue(Profile,out saved)?saved.Select(m=>m.Copy()).ToList():new List<MidiAssignment>();
  }
  if(deckChanged){surface.EndEdit(false);surface.TopView();surface.Selection.Clear();search.Clear();pending.Clear();Current="main";Folded.Remove("main");}
  if(follow&&!Picking&&!deckChanged&&!surface.Busy){
   var selected=next.List.LastOrDefault(b=>b.Selected&&Scene.All.ContainsKey(b.Key)&&!Scene.All[b.Key].Selected);
   if(selected!=null){Current=selected.Key;Folded.Remove(Current);}
  }
  if(changed||deckChanged&&UserSession){Muted.Clear();Pins.Clear();Panels.Clear();Order.Clear();Folded.Clear();Current="main";}
  if(deckChanged&&!Pins.Contains("main"))Pins.Insert(0,"main");
  if(follow&&!deckChanged&&Current!=""&&next.All.ContainsKey(Current)&&!Pins.Contains(Current))Pins.Add(Current);
  if(Scene!=null&&Scene.Identity!=next.Identity){pending.Clear();subscribed.Clear();}
  surface.CancelDrag();Scene=next;Online=true;if(deckChanged)colors?.Close();else colors?.Rebind();
  picker?.ResetScene(deckChanged);
  if(newlySelected!=null)PickSelection(newlySelected);
  if(!Scene.All.ContainsKey(Current))Current=Pins.LastOrDefault(Scene.All.ContainsKey)??"";
  status.Text="●   Arena";shortcuts.SetToolTip(status,Scene.Name);status.ForeColor=Mint;
  deck.Text=Scene.Name+"    /    "+Scene.Deck;
  shortcuts.SetToolTip(deck,deck.Text+"   ·   "+Scene.List.Count(b=>b.Kind=="Clip")+" clips");
  if(deckChanged){RestoreBanks(null);RestoreSession();wall?.LoadComposition(Profile);}
  browser.RefreshList(deckChanged);Sync();if(follow&&!deckChanged||deckChanged&&!UserSession)surface.Reveal(Current);
 }
 void Sync(){picker?.RefreshTarget();
  browser.Invalidate();surface.Invalidate();
  if(!Online)return;
  var ids=new HashSet<long>(VisibleBoards().SelectMany(b=>b.Dials).Select(d=>d.Id));
  foreach(var d in VisibleBoards().SelectMany(b=>b.Dials))if(d.Mode!=null)ids.Add(d.Mode.Id);
  if(follow)ids.UnionWith(Scene.Select.Keys);
  else if(wall!=null)ids.UnionWith(Scene.Select.Where(k=>k.Value.Kind=="Layer"||k.Value.Kind=="Groupe").Select(k=>k.Key));
  Watch(ids);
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
  var p=new Preset{Name=name,Composition=Profile,Current=Current,Pins=Pins.Where(Scene.All.ContainsKey).ToList(),Folded=Folded.ToList(),Compact=Compact};
  surface.Place();
  CaptureBanks(p);p.Custom=CloneSets(Custom);p.Labels=CloneLabels(Labels);
  p.Midi=mappings.Where(m=>p.Pins.Contains(m.Board)).Select(m=>m.Copy()).ToList();
  p.Zoom=surface.Zoom;p.PanX=surface.PanX;p.PanY=surface.PanY;
  p.Stack=p.Pins.ToList();p.Magnet=Magnet;p.Muted=Muted.ToList();
  p.Panels=Panels.Where(k=>p.Stack.Contains(k.Key)).ToDictionary(k=>k.Key,k=>k.Value.Copy());
  foreach(var pair in p.Panels)pair.Value.Title=PanelName(pair.Key,"");
  foreach(var b in VisibleBoards()){
   p.Order[b.Key]=Ordered(b).Select(d=>d.Slot).ToList();
   foreach(var d in b.Dials.Where(d=>d.Kind=="ParamColor"&&Dial.IsColor(d.Raw)))p.Colors[d.Slot]=d.Raw;
   p.Values[b.Key]=b.Dials.Where(d=>!d.Pulse&&!d.Textual).ToDictionary(d=>d.Slot,d=>d.Value);
  }
  return p;
 }
 void SavePreset(){
  if(!Online||readOnly)return;
  string name=Ask("Enregistrer la disposition et les valeurs","");if(string.IsNullOrEmpty(name)||!Online)return;
  var old=library.Presets.Find(p=>p.Composition==Profile&&String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
  if(old!=null&&MessageBox.Show("Remplacer « "+name+" » ?","Presets",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  if(old!=null)library.Presets.Remove(old);
  library.Presets.Add(CapturePreset(name));
  if(Persist())info.Text="Preset enregistré   /   "+name;
 }
 void Recall(Preset p,bool values){
  if(!Online||Profile!=p.Composition)return;
  if(values){
   var before=Scene;
   if(MessageBox.Show(this,"Appliquer les valeurs de « "+p.Name+" » aux dashboards enregistrés, composition comprise ?","Modifier le live",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes||!Online||Scene!=before)return;
  }
  armedKey=armedSlot=null;
  if(p.Custom!=null){Custom=CloneSets(p.Custom);if(p.Labels!=null)Labels=CloneLabels(p.Labels);Scene.RestoreCustom(Custom);browser.RefreshList();picker?.ResetScene(true);}
  if(p.Midi!=null)mappings=p.Midi.Select(m=>m.Copy()).ToList();
  Pins=(p.Stack??new List<string>{"main"}.Concat(p.Pins).Concat(new[]{p.Current})).Where(k=>k!=null&&Scene.All.ContainsKey(k)).Distinct().ToList();
  Current=Pins.Contains(p.Current)?p.Current:Pins.LastOrDefault()??"";
  Panels=(p.Panels??new Dictionary<string,PanelState>()).Where(k=>k.Value!=null).ToDictionary(k=>k.Key,k=>k.Value.Copy());
  RestoreBanks(p);
  surface.Selection.Clear();Muted=new HashSet<string>(p.Muted??new List<string>());
  Folded=new HashSet<string>(p.Folded);Order=p.Order.ToDictionary(k=>k.Key,k=>k.Value.ToList());Compact=p.Compact;Magnet=p.Magnet;magnet.Active=Magnet;magnet.Invalidate();Hint();
  Sync();surface.View(p.Zoom,p.PanX,p.PanY);int missing=0;
  foreach(var kv in p.Values){
   Board b;if(!Scene.All.TryGetValue(kv.Key,out b)){missing++;continue;}
   if(values)foreach(var d in b.Dials){
    if(kv.Value.ContainsKey(d.Slot))Set(d,kv.Value[d.Slot]);
    else if(d.Kind=="ParamColor"&&p.Colors!=null&&p.Colors.ContainsKey(d.Slot))ApplyColor(d,p.Colors[d.Slot]);
   }
  }
  info.Text=p.Name+"   /   "+(values?"Disposition et valeurs":"Disposition seule")+(missing>0?"   /   "+missing+" dashboard(s) absent(s) du deck":"");
 }
 void Pick(){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=Regular,BackColor=Header,ForeColor=White};
  var entries=library.Presets.Where(p=>Scene!=null&&p.Composition==Profile).OrderBy(p=>p.Name).ToList();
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
  var auto=new ToolStripMenuItem("Enregistrer Arena à la fermeture"){Checked=library.AutoSaveArena,CheckOnClick=true,Enabled=!readOnly};
  auto.Click+=(s,e)=>{library.AutoSaveArena=auto.Checked;Persist();};menu.Items.Add(auto);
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
   ToggleMidi();OpenPicker();await Task.Delay(1700);
   result+="Catalogue "+Scene.Catalog.Count+" / "+Scene.ById.Values.Count(d=>d.Osc!=null)+" chemins reçus\n";
   if(Scene.ById.Values.Count(d=>d.Osc!=null)<8)throw new Exception("Retours pipette");
   var picked=Scene.Sources[clip.Key].First(d=>d.Kind=="Clip");
   picker.Offer(picked);
   using(var bmp=new Bitmap(picker.Width,picker.Height)){picker.DrawToBitmap(bmp,new Rectangle(0,0,picker.Width,picker.Height));bmp.Save("Pipette.png");}
   picker.Confirm();string dest=TargetPanel;picker.Close();
   AddCustom(Scene.Sources[layer.Key].First(d=>d.Kind=="ParamBoolean"),dest);
   AddCustom(Scene.Sources[layer.Key].First(d=>d.Kind=="ParamRange"),dest);
   var effect=Scene.Catalog.Values.FirstOrDefault(d=>d.Effect=="Shine"&&d.Numeric)??Scene.Catalog.Values.First(d=>d.Effect!=null&&d.Numeric);
   AddCustom(effect,dest);surface.BeginRename(dest);
   surface.Controls.OfType<TextBox>().Single().Text="Mes effets";surface.EndEdit(true);
   var sample=CapturePreset("test2");
   if(sample.Panels[dest].Title!="Mes effets"||Library.Load().Names[Scene.Name][dest]!="Mes effets")throw new Exception("Rename");
   result+="Titre et effet OK : "+effect.Display+"\n";
   if(sample.Values[dest].Count!=3||Library.Load().Custom[Scene.Name][dest].Count!=4)throw new Exception("Custom");
   foreach(var extra in new[]{"ParamColor","ParamChoice","spinner","slider_color_hue"}){
    var item=Scene.Catalog.Values.FirstOrDefault(d=>extra=="ParamColor"&&d.PaletteMode)??Scene.Catalog.Values.FirstOrDefault(d=>d.Kind==extra||d.Style==extra);
    if(item!=null){AddCustom(item,dest);result+=extra+" "+item.Swatches.Length+"\n";
     if(item.Kind=="ParamColor"&&CapturePreset("color").Colors[item.Slot]!=item.Raw)throw new Exception("color");}
   }
   surface.TileAll();await Task.Delay(350);
   using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));bmp.Save("Commandes.png");}
   foreach(bool pal in new[]{true,false}){
    var cd=Scene.Catalog.Values.FirstOrDefault(d=>d.Kind=="ParamColor"&&d.PaletteMode==pal);if(cd==null)continue;
    OpenColors(cd);await Task.Delay(180);
    using(var bmp=new Bitmap(colors.Width,colors.Height)){colors.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(pal?"Palettes.png":"Roue.png");}
    colors.Close();
   }
   result+="Pipette OK\n";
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
























