using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using J=System.Collections.Generic.Dictionary<string,object>;
using static Theme;

partial class Dial {
 public string Owner,Kind,Caption,Raw,ActionPath,Osc,Effect;
 public string Display=>String.IsNullOrEmpty(Effect)?Name:Effect+" · "+Name;
 public double Low,High=1;
 public string[] Options,Swatches=new string[0];
 public string Style,Suffix;
 public double Factor=1,Step=1;
 public bool Slider=>Numeric&&Kind!=null&&Style!="rotary"&&Style!="spinner";
 public string Number=>Kind==null||Style=="rotary"&&Factor==1&&Low==0&&High==1&&String.IsNullOrEmpty(Suffix)
  ?(Value*100).ToString("0.#")+" %":((Low+Value*(High-Low))*Factor).ToString("0.##")+Suffix;
 public static bool IsColor(string s){
  uint n;return s!=null&&(s.Length==7||s.Length==9)&&s[0]=='#'&&uint.TryParse(s.Substring(1),System.Globalization.NumberStyles.HexNumber,null,out n);
 }
 public bool Pulse=>Kind=="Clip"||Kind=="ParamEvent"||Kind=="ParamTrigger";
 public bool Numeric=>Kind==null||Kind=="ParamRange"||Kind=="ParamNumber"||Kind=="ParamInteger";
 public bool Continuous=>Numeric||Kind=="ParamChoice";
 public bool Textual=>Kind=="ParamString"||Kind=="ParamText"||Kind=="ParamFile"||Kind=="ParamColor";
 public string Badge=>Kind=="Clip"?(Value>0?"EN LECTURE":"▶  LANCER"):Kind=="ParamBoolean"?(Value>0?"ON":"OFF"):
  Pulse?"DÉCLENCHER":Kind=="ParamFile"?"FICHIER":Raw;
 public double Normal(object value){
  if(Kind=="Clip")return Convert.ToString(value).StartsWith("Connected")?1:0;
  if(Kind=="ParamBoolean")return Convert.ToBoolean(value)?1:0;
  if(Kind=="ParamChoice")return Math.Max(0,Array.IndexOf(Options,Convert.ToString(value)))/(double)Math.Max(1,Options.Length-1);
  if(!Numeric||value==null)return 0;
  double n;
  try{n=Convert.ToDouble(value);}catch{return Value;}
  return Math.Max(0,Math.Min(1,(n-Low)/(High-Low)));
 }
 public void Read(object value){
  Raw=Convert.ToString(value);Value=Normal(value);
 }
 public object Output(double n){
  if(Kind=="ParamBoolean")return n>=.5;
  if(Kind=="ParamChoice")return Options[(int)Math.Round(n*(Options.Length-1))];
  double raw=Low+n*(High-Low);
  if(Kind=="ParamInteger"||Kind=="ParamNumber")return (int)Math.Round(raw);
  return raw;
 }
 public override string ToString()=>String.IsNullOrEmpty(Effect)?Caption:Display+"    /    "+Caption.Split(new[]{" / "},StringSplitOptions.None)[0];
}
partial class Scene {
 public Dictionary<string,Dial> Catalog=new Dictionary<string,Dial>();
 public Dictionary<long,Dial> ById=new Dictionary<long,Dial>();
 public Dictionary<string,List<Dial>> Sources=new Dictionary<string,List<Dial>>();
 void IndexBoard(Board b,J data){
  var list=Sources[b.Key]=new List<Dial>();
  string prefix=b.Caption+" · "+b.Name;
  Action<object,string,string,string> visit=null;
  visit=(obj,path,label,effect)=>{
   var array=obj as object[];
   if(array!=null){
    for(int i=0;i<array.Length;i++){
     var child=array[i] as J;if(child==null)continue;
     string name=child.Str("display_name");
     if(name==""&&child.Get("name") is string)name=child.Str("name");
     if(name=="")name=(i+1).ToString();
     visit(child,path+"/"+(child.Id()!=0?"#"+child.Id():i.ToString()),label+" / "+name,path.EndsWith("/effects")?name:effect);
    }
    return;
   }
   var j=obj as J;if(j==null)return;
   string kind=j.Str("valuetype");
   if(kind!=""){
    if(j.Id()==0||path=="/selected")return;
    if(path=="/connected"&&b.Kind=="Clip")kind="Clip";
    if(!new[]{"Clip","ParamBoolean","ParamEvent","ParamTrigger","ParamRange","ParamInteger","ParamNumber","ParamColor","ParamChoice","ParamString","ParamText","ParamFile"}.Contains(kind))return;
    if(kind=="ParamNumber"&&j.Get("min")==null)return;
    var opts=(j.Get("options") as object[]??new object[0]).Select(v=>Convert.ToString(v)).ToArray();
    if(kind=="ParamChoice"&&opts.Length==0)return;
    string name=label.Split('/').Last().Trim(),alias=j.Obj("view").Str("alternative_name");
    if(alias!="")name=alias;
    if(kind=="Clip"){name=b.Name;label=" / ▶ Lancer le clip";}
    var d=new Dial{Owner=b.Key,Id=j.Id(),Slot=b.Key+"|"+path,Kind=kind,Name=name,Effect=effect,
      Caption=prefix+label+(alias==""?"":" · "+alias),Options=opts};
    var view=j.Obj("view");
    d.Style=view.Str("control_type");d.Suffix=view.Str("suffix");
    d.Factor=Convert.ToDouble(view.Get("multiplier")??1);
    if(d.Factor==0)d.Factor=1;
    d.Step=Convert.ToDouble(view.Get("step")??1);
    if(d.Step<=0)d.Step=1;
    if(kind=="ParamColor")d.Swatches=(j.Get("palette") as object[]??new object[0]).OfType<string>().Select(ColorWindow.Expand).Where(Dial.IsColor).ToArray();
    if(kind=="Clip")d.ActionPath="/composition/clips/by-id/"+data.Id()+"/connect";
    if(d.Numeric){
     d.Low=Convert.ToDouble(j.Get("min")??0);d.High=Convert.ToDouble(j.Get("max")??1);
     if(d.Low==d.High)return;
    }
    d.Read(j.Get("value"));Catalog[d.Slot]=d;ById[d.Id]=d;list.Add(d);return;
   }
   foreach(var kv in j){
    if(kv.Key=="active_clip"||kv.Key=="thumbnail"||kv.Key=="fileinfo"||kv.Key=="clips"||kv.Key=="layers"||kv.Key=="layergroups")continue;
    if(kv.Key=="columns"&&b.Key!="main")continue;
    if(!(kv.Value is J)&&!(kv.Value is object[]))continue;
    visit(kv.Value,path+"/"+kv.Key,label+(kv.Key=="params"?"":" / "+kv.Key),effect);
   }
  };
  visit(data,"","",null);
  foreach(var color in list.Where(d=>d.Kind=="ParamColor"&&d.Slot.EndsWith("/params/Color"))){
   Dial mode;
   if(Catalog.TryGetValue(color.Slot.Substring(0,color.Slot.Length-5)+"Mode",out mode)&&mode.Kind=="ParamChoice"&&mode.Options.Contains("Palette")&&mode.Options.Contains("Color"))color.Mode=mode;
  }
 }
 public void RestoreCustom(Dictionary<string,List<string>> sets){
  foreach(string k in All.Keys.Where(k=>k.StartsWith("custom:")).ToArray())All.Remove(k);
  List.RemoveAll(b=>b.Kind=="Perso");
  int position=1;
  foreach(var pair in sets){
   if(!pair.Key.StartsWith("custom:")||pair.Value==null)continue;
   var b=new Board{Key=pair.Key,Name="Mes commandes "+pair.Key.Substring(7),Kind="Perso"};
   foreach(string slot in pair.Value.Distinct().Take(8)){
    Dial d;if(Catalog.TryGetValue(slot,out d))b.Dials.Add(d);
   }
   if(b.Dials.Count==0&&pair.Value.Count>0)continue;
   All[b.Key]=b;List.Insert(position++,b);
  }
 }
}
class PickButton:Button{
 public bool Armed;
 public PickButton(){DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleName="Pipette";}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Armed?Mint:ClientRectangle.Contains(PointToClient(MousePosition))?Tile:Header);
  var fg=Armed?Bg:Mint;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var pen=new Pen(fg,1.8f)){
   pen.EndCap=pen.StartCap=LineCap.Round;
   g.DrawLines(pen,new[]{new Point(16,12),new Point(7,21),new Point(6,25),new Point(10,24),new Point(19,15)});
   g.DrawLine(pen,13,9,22,18);pen.Width=5;g.DrawLine(pen,19,12,24,7);
  }
  Txt(g,"Pipette",31,0,Width-32,Height,Armed?Bg:White,Mini);
 }
}
class Picker:Form {
 readonly App app;
 readonly ListBox list=new ListBox();
 readonly TextBox query=new TextBox();
 readonly Label hint=new Label(),target=new Label();
 readonly Label destination=new Label();
 readonly CheckBox listen=new CheckBox{Text="Suivre les gestes dans Arena",Checked=true};
 readonly Button add=new Button();

 readonly List<string> recent=new List<string>();
 Dial item;
 internal Dial Candidate=>item;
 bool refreshing;
 int lastChange=Environment.TickCount-1000;
 public Picker(App owner){
  app=owner;if(app.Testing){Opacity=0;ShowInTaskbar=false;}Text="Pipette   /   Resolume";TopMost=true;ShowInTaskbar=false;
  BackColor=Bg;ForeColor=White;Font=Regular;FormBorderStyle=FormBorderStyle.SizableToolWindow;
  ClientSize=new Size(490,408);MinimumSize=new Size(422,350);KeyPreview=true;
  StartPosition=FormStartPosition.Manual;
  var screen=Screen.FromControl(app).WorkingArea;
  Location=new Point(Math.Max(screen.Left,screen.Right-Width-18),screen.Top+35);
  listen.SetBounds(12,6,270,28);
  var clear=new Button{Text="Rechercher",FlatStyle=FlatStyle.Flat,BackColor=Tile};clear.FlatAppearance.BorderSize=0;
  clear.SetBounds(Width-145,7,112,26);clear.Anchor=AnchorStyles.Top|AnchorStyles.Right;
  clear.Click+=(s,e)=>{query.Focus();query.SelectAll();};
  query.BackColor=Tile;query.ForeColor=White;query.BorderStyle=BorderStyle.FixedSingle;query.SetBounds(12,40,466,27);query.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right;
  target.SetBounds(12,70,466,42);target.Anchor=query.Anchor;target.ForeColor=Mint;target.AutoEllipsis=true;target.TextAlign=ContentAlignment.MiddleLeft;
  list.SetBounds(12,119,466,178);list.IntegralHeight=false;list.Anchor=query.Anchor|AnchorStyles.Bottom;
  list.BackColor=Header;list.ForeColor=White;list.BorderStyle=BorderStyle.None;list.HorizontalScrollbar=true;
  list.SelectedIndexChanged+=(s,e)=>{if(!refreshing&&list.SelectedItem is Dial)SelectDial((Dial)list.SelectedItem);};
  list.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&list.IndexFromPoint(e.Location)>=0)Confirm();};
  hint.SetBounds(12,301,466,56);hint.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;hint.ForeColor=Dim;hint.Font=Mini;
  destination.SetBounds(12,363,310,27);destination.Anchor=hint.Anchor;destination.TextAlign=ContentAlignment.MiddleLeft;destination.AutoEllipsis=true;
  destination.BackColor=Tile;destination.ForeColor=White;
  add.Text="+ Ajouter";add.SetBounds(334,360,144,32);add.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;add.BackColor=Mint;add.ForeColor=Bg;add.FlatStyle=FlatStyle.Flat;add.Enabled=false;
  add.Click+=(s,e)=>Confirm();
  Controls.AddRange(new Control[]{listen,query,clear,target,list,hint,destination,add});
  query.TextChanged+=(s,e)=>{if(query.Text.Length>0)listen.Checked=false;Filter();};
  listen.CheckedChanged+=(s,e)=>{if(listen.Checked)query.Clear();app.RefreshBoards();};
  KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Confirm();}};
  ResetScene(true);
 }
 public bool Listening=>listen.Checked;
 void SelectDial(Dial d){item=d;target.Text=d.ToString();add.Enabled=true;}
 public void ResetScene(bool reset){
  if(reset){recent.Clear();item=null;target.Text="Sélectionne un clip ou bouge un paramètre dans Arena.";add.Enabled=false;}
  if(item!=null){
   Dial next;
   if(app.Scene.Catalog.TryGetValue(item.Slot,out next))SelectDial(next);
   else{item=null;add.Enabled=false;target.Text="Contrôle indisponible";}
  }
  RefreshTarget();
  hint.Text="Clique sur une ligne ou manipule un paramètre dans Arena pour l’ajouter. Les animations peuvent aussi envoyer des changements.";
  Filter();
 }
 void Filter(){
  string[] terms=query.Text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  var matches=recent.Where(app.Scene.Catalog.ContainsKey).Select(k=>app.Scene.Catalog[k]).Concat(app.Scene.Catalog.Values)
   .Distinct().Where(d=>terms.All(t=>d.Caption.IndexOf(t,StringComparison.CurrentCultureIgnoreCase)>=0||(d.Osc!=null&&d.Osc.IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0)));
  refreshing=true;list.BeginUpdate();list.Items.Clear();
  list.Items.AddRange(matches.Take(query.Text.Length>0?int.MaxValue:500).Cast<object>().ToArray());
  if(query.Text.Length>0){item=null;add.Enabled=false;target.Text=list.Items.Count==0?"Aucun résultat. Essaie le nom du contrôle ou de son effet.":"Choisis une ligne dans la liste.";
   if(list.Items.Count==1){list.SelectedIndex=0;SelectDial((Dial)list.SelectedItem);}}
  if(item!=null&&list.Items.Contains(item))list.SelectedItem=item;
  list.EndUpdate();refreshing=false;
 }
 public void Offer(Dial d){
  if(!Listening||d==null||query.Text.Length>0||list.Focused&&ContainsFocus)return;
  if(item!=null&&item.Slot==d.Slot){AutoAdd();return;}
  if(recent.Contains(d.Slot)&&recent.Count>0&&recent.IndexOf(d.Slot)<4&&d.Kind!="Clip"&&Environment.TickCount-lastChange<500)return;
  lastChange=Environment.TickCount;
  recent.Remove(d.Slot);recent.Insert(0,d.Slot);if(recent.Count>20)recent.RemoveAt(20);
  SelectDial(d);
  refreshing=true;
  list.BeginUpdate();list.Items.Remove(d);list.Items.Insert(0,d);list.SelectedIndex=0;list.TopIndex=0;list.EndUpdate();refreshing=false;AutoAdd();
 }
 public void RefreshTarget(){
  var k=app.TargetPanel;
  destination.Text=k==null?"  Sélectionne un panneau perso":"  → "+app.PanelName(k,"Mes commandes "+k.Substring(7))+"   ·   "+app.Custom[k].Count+"/8";
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 bool down,consumed;
 int lastPress=Environment.TickCount-1000;
 public void Poll(){
  bool pressed=GetAsyncKeyState(1)<0;
  if(pressed&&!down){
   consumed=true;int pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
   try{using(var proc=System.Diagnostics.Process.GetProcessById(pid)){
    if(String.Equals(proc.ProcessName,"Arena",StringComparison.OrdinalIgnoreCase)||String.Equals(proc.ProcessName,"Avenue",StringComparison.OrdinalIgnoreCase)){consumed=false;lastPress=Environment.TickCount;}
   }}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
  down=pressed;
 }
 void AutoAdd(){
  Poll();
  if(!consumed&&(down||unchecked((uint)(Environment.TickCount-lastPress))<220)){
   consumed=true;Confirm();
  }
 }
 internal void Confirm(){
  if(!app.Online||item==null)return;
  string k=app.TargetPanel;
  if(k==null){hint.Text="Clique sur + Perso ou sélectionne un panneau perso.";return;}
  if(app.Custom[k].Contains(item.Slot)){hint.Text="Déjà dans ce panneau.";return;}
  if(app.AddCustom(item,k)==null){hint.Text="Panneau plein. Clique sur + Perso pour en créer un autre.";return;}
  RefreshTarget();hint.Text="Ajouté   ·   "+item.Display+"     /     Clic droit pour renommer ou retirer.";
 }
}

partial class App {
 public Dictionary<string,List<string>> Custom=new Dictionary<string,List<string>>();
 // Names given to the controls of a custom panel: panel, then slot.
 public Dictionary<string,Dictionary<string,string>> Labels=new Dictionary<string,Dictionary<string,string>>();
 internal Picker picker;
 PickButton pipette=new PickButton();
 bool Picking=>picker!=null&&!picker.IsDisposed&&picker.Listening;
 Dictionary<string,List<string>> CloneSets(Dictionary<string,List<string>> sets)=>sets.ToDictionary(k=>k.Key,k=>k.Value.ToList());
 Dictionary<string,Dictionary<string,string>> CloneLabels(Dictionary<string,Dictionary<string,string>> sets)=>sets.Where(k=>k.Value!=null&&k.Value.Count>0).ToDictionary(k=>k.Key,k=>new Dictionary<string,string>(k.Value));
 public string CommandLabel(string board,string slot){
  Dictionary<string,string> names;string text;
  return Labels.TryGetValue(board,out names)&&names.TryGetValue(slot,out text)?text:null;
 }
 public void RenameCommand(string board,string slot,string name){
  if(Scene==null||!Custom.ContainsKey(board)||!Custom[board].Contains(slot))return;
  Dial d;name=(name??"").Trim();
  if(name.Length==0||Scene.Catalog.TryGetValue(slot,out d)&&name==d.Name)name=null;
  if(name==CommandLabel(board,slot))return;
  Dictionary<string,string> names;
  if(!Labels.TryGetValue(board,out names))Labels[board]=names=new Dictionary<string,string>();
  if(name==null)names.Remove(slot);else names[slot]=name;
  if(!StoreCustom())Notice("Nom modifié pour cette session seulement.");
 }
 internal string TargetPanel=>surface.Selection.Count==1&&Custom.ContainsKey(surface.Selection.First())?surface.Selection.First():null;
 internal void DeleteEmpty(string k){
  if(!Custom.ContainsKey(k)||Custom[k].Count!=0)return;
  Custom.Remove(k);Labels.Remove(k);Pins.Remove(k);Panels.Remove(k);Order.Remove(k);Folded.Remove(k);surface.Selection.Remove(k);
  if(Current==k)Current=Pins.LastOrDefault()??"";
  if(library.Names.ContainsKey(Profile))library.Names[Profile].Remove(k);
  StoreCustom();
 }
 internal void NewPanel(){
  if(!Online){Notice("Connecte Arena pour ajouter un panneau.");return;}
  int n=1;while(Custom.ContainsKey("custom:"+n)||Panels.ContainsKey("custom:"+n))n++;
  var id="custom:"+n;Custom[id]=new List<string>();StoreCustom();Choose(id);picker?.RefreshTarget();
 }
 void InitPick(){
  var create=Btn("+ Perso",164,81,NewPanel);create.Top=52;create.ForeColor=Mint;
  shortcuts.SetToolTip(create,"Créer un panneau de paramètres vide");
  pipette.SetBounds(158,7,88,30);Controls.Add(pipette);
  shortcuts.SetToolTip(pipette,"Ajouter un contrôle depuis Resolume   ·   Ctrl + P");
  pipette.Click+=(s,e)=>OpenPicker();
 }
 public void OpenPicker(){
  if(picker!=null){picker.Close();return;}
  if(!Online||Scene==null){Notice("Connecte Arena avant d’utiliser la pipette.");return;}
  if(Learning)ToggleMidi();
  if(TargetPanel==null)NewPanel();
  picker=new Picker(this);pipette.Armed=true;pipette.Invalidate();
  picker.FormClosed+=(s,e)=>{picker=null;pipette.Armed=false;pipette.Invalidate();Sync();};
  picker.Show(this);Sync();
 }
 bool StoreCustom(){
  library.Custom[Profile]=CloneSets(Custom);
  if(library.Labels==null)library.Labels=new Dictionary<string,Dictionary<string,Dictionary<string,string>>>();
  library.Labels[Profile]=CloneLabels(Labels);bool saved=Persist();
  Scene.RestoreCustom(Custom);browser.RefreshList();Sync();return saved;
 }
 public string AddCustom(Dial d,string destination){
  if(!Online||!Scene.Catalog.ContainsKey(d.Slot))return null;
  if(destination==null){
   int n=1;while(Custom.ContainsKey("custom:"+n)||Panels.ContainsKey("custom:"+n))n++;
   destination="custom:"+n;Custom[destination]=new List<string>();
  }
  if(!Custom.ContainsKey(destination)||Custom[destination].Count>=8)return null;
  if(!Custom[destination].Contains(d.Slot))Custom[destination].Add(d.Slot);
  StoreCustom();Choose(destination);return destination;
 }
 public ContextMenuStrip CommandMenu(Board b,Dial d){
  if(!Custom.ContainsKey(b.Key))return null;
  string label=CommandLabel(b.Key,d.Slot);
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=Regular,BackColor=Header,ForeColor=White};
  menu.Items.Add("Renommer",null,(s,e)=>surface.BeginRename(b.Key,d.Slot));
  if(label!=null)menu.Items.Add("Rétablir le nom « "+d.Name.Replace("&","&&")+" »",null,(s,e)=>RenameCommand(b.Key,d.Slot,null));
  menu.Items.Add("Retirer « "+(label??d.Display).Replace("&","&&")+" »",null,(s,e)=>{
   if(!Custom.ContainsKey(b.Key))return;
   Custom[b.Key].Remove(d.Slot);if(Labels.ContainsKey(b.Key))Labels[b.Key].Remove(d.Slot);
   mappings.RemoveAll(m=>m.Board==b.Key&&m.Slot==d.Slot);
   library.Midi[Profile]=mappings.Select(m=>m.Copy()).ToList();
   if(Order.ContainsKey(b.Key))Order[b.Key].Remove(d.Slot);
   StoreCustom();picker?.ResetScene(false);
  });
  menu.Closed+=(s,e)=>BeginInvoke((Action)(()=>menu.Dispose()));menu.Show(Cursor.Position);return menu;
 }
 void Watch(HashSet<long> ids){
  if(!Picking)return;
  ids.UnionWith(Scene.Select.Keys);
  foreach(var b in Scene.List){
   if(b.Kind=="Perso")continue;
   foreach(var d in Scene.Sources[b.Key]){
    bool selected=(b.Key=="main"&&!d.Slot.StartsWith("main|/columns/"))||b.Selected||b.Kind=="Groupe"||b.Kind=="Layer";
    if(selected||d.Kind=="Clip"||d.Slot.EndsWith("|/bypassed"))ids.Add(d.Id);
   }
  }
 }
 void PickChange(long id,object value,bool updated){
  Dial d;
  if(Scene.ById.TryGetValue(id,out d)){
   if(value!=null)d.Read(value);if(d.Kind=="ParamChoice"){dirty=true;if(colors!=null&&colors.d.Mode==d)colors.Rebind();}
   if(updated&&Picking&&!d.Slot.EndsWith("/transport/position")&&(!d.Pulse||d.Kind=="ParamEvent"||d.Value>0||value is bool&&(bool)value))picker.Offer(d);
   if(Pins.Any(k=>k.StartsWith("custom:")&&Custom.ContainsKey(k)&&Custom[k].Contains(d.Slot)))dirty=true;
  }
 }
 void PickSelection(Board b){
  if(!Picking)return;
  if(b.Kind=="Clip")picker.Offer(Scene.Sources[b.Key].FirstOrDefault(d=>d.Kind=="Clip"));
  Sync();
 }
 public void ApplyColor(Dial d,string color){
  if(Online&&!Testing&&d.Kind=="ParamColor"&&Dial.IsColor(color)&&Scene.Catalog.ContainsKey(d.Slot)&&Scene.Catalog[d.Slot]==d)
   {d.Read(color);pending[d.Id]=color;dirty=true;}
 }
 public void Fire(Dial d){
  if(!Online||Testing||!Scene.Catalog.ContainsKey(d.Slot))return;
  if(d.Pulse){
   _=link.Send("trigger",d.Id,null,d.ActionPath);
  }else if(d.Kind=="ParamBoolean")Set(d,d.Value>.5?0:1);
  else if(d.Kind=="ParamChoice"){
   var menu=new ContextMenuStrip{Font=Regular,BackColor=Header,ForeColor=White};
   for(int i=0;i<d.Options.Length;i++){
    int choice=i;var it=new ToolStripMenuItem(d.Options[i].Replace("&","&&")){Checked=d.Options[i]==d.Raw};
    it.Click+=(s,e)=>Set(d,choice/(double)Math.Max(1,d.Options.Length-1));menu.Items.Add(it);
   }
   menu.Closed+=(s,e)=>BeginInvoke((Action)(()=>menu.Dispose()));menu.Show(Cursor.Position);
  }else if(d.Textual){
   string result=null;
   if(d.Kind=="ParamColor"){
    OpenColors(d);return;
   }else if(d.Kind=="ParamFile"){
    using(var dlg=new OpenFileDialog{Title=d.Name})if(dlg.ShowDialog(this)==DialogResult.OK)result=dlg.FileName;
   }else result=Ask(d.Name,d.Raw);
   if(result!=null&&Online&&Scene.ById.ContainsKey(d.Id))_=link.Send("set",d.Id,result);
  }
 }
}








