using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static Theme;

class MidiAssignment {
 public string Board,Slot;
 public int Kind,Channel,Number;
 public bool Inverted;
 public bool Matches(int kind,int channel,int number)=>Kind==kind&&Channel==channel&&Number==number;
 public string Label()=> (Kind==11?"CC "+Number:Kind==9?"Note "+Number:"Pitch")+" · "+Channel+(Inverted?" ↕":"");
 public MidiAssignment Copy()=>(MidiAssignment)MemberwiseClone();
}

sealed class MidiInput:IDisposable {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Caps {
  public ushort mid,pid; public uint version;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
  public uint support;
 }
 [DllImport("winmm.dll")]static extern uint midiInGetNumDevs();
 [DllImport("winmm.dll")]static extern uint midiInGetDevCapsW(UIntPtr index,out Caps caps,uint size);
 [DllImport("winmm.dll")]static extern uint midiInOpen(out IntPtr h,uint index,IntPtr callback,IntPtr instance,uint flags);
 [DllImport("winmm.dll")]static extern uint midiInStart(IntPtr h);
 [DllImport("winmm.dll")]static extern uint midiInStop(IntPtr h);
 [DllImport("winmm.dll")]static extern uint midiInReset(IntPtr h);
 [DllImport("winmm.dll")]static extern uint midiInClose(IntPtr h);
 [DllImport("winmm.dll",CharSet=CharSet.Unicode)]static extern uint midiInGetErrorTextW(uint code,System.Text.StringBuilder text,uint size);
 public IntPtr Handle{get;private set;}
 public string Device{get;private set;}
 public static Dictionary<string,uint> Inputs(){
  var all=new Dictionary<string,uint>();
  uint count=midiInGetNumDevs();
  for(uint i=0;i<count;i++){
   Caps c;if(midiInGetDevCapsW((UIntPtr)i,out c,(uint)Marshal.SizeOf(typeof(Caps)))!=0)continue;
   string name=c.name;int n=2;while(all.ContainsKey(name))name=c.name+" ("+(n++)+")";
   all.Add(name,i);
  }
  return all;
 }
 public string Open(IntPtr window,string name,uint index){
  Dispose();IntPtr h;
  uint code=midiInOpen(out h,index,window,IntPtr.Zero,0x10000);
  if(code==0){
   Handle=h;code=midiInStart(h);
   if(code==0){Device=name;return null;}
   Dispose();
  }
  var error=new System.Text.StringBuilder(256);midiInGetErrorTextW(code,error,256);
  return error.Length==0?"Erreur MIDI "+code:error.ToString();
 }
 public void Dispose(){
  var h=Handle;Handle=IntPtr.Zero;Device=null;
  if(h!=IntPtr.Zero){midiInStop(h);midiInReset(h);midiInClose(h);}
 }
}

partial class App {
 const string SwitchKey="@midi-group";
 public string ActiveBank{get;private set;}
 Dictionary<string,MidiAssignment> switches=new Dictionary<string,MidiAssignment>();
 public MidiAssignment SwitchFor(string name){
  MidiAssignment m;return name!=null&&switches.TryGetValue(name,out m)?m:null;
 }
 public bool ListeningFor(string group)=>Armed(SwitchKey,group);
 string GroupOf(string key){
  PanelState panel;return Panels.TryGetValue(key,out panel)?panel.Group:null;
 }
 public void RefreshBanks(string preferred=null){
  var groups=Panels.Values.Select(p=>p.Group).Where(g=>!String.IsNullOrEmpty(g)).Distinct().ToList();
  foreach(var k in switches.Keys.Where(k=>!groups.Contains(k)).ToList())switches.Remove(k);
  if(!groups.Contains(preferred))preferred=ActiveBank==null||groups.Contains(ActiveBank)?ActiveBank:groups.FirstOrDefault();
  ActiveBank=preferred;
  armedKey=armedSlot=null;pressedKeys.Clear();BankDisplay();
 }
 void BankDisplay(){
  organizeBtn.AccessibleName="Groupes et profils MIDI";
  organizeBtn.UseMnemonic=false;
  organizeBtn.Font=ActiveBank==null?Regular:Mini;
  string label=ActiveBank??"Groupes";
  if(ActiveBank!=null){
   int len=label.Length;
   while(len>1&&TextRenderer.MeasureText("♪ "+label+" ▾",Mini).Width>organizeBtn.Width-7)label=ActiveBank.Substring(0,--len)+"…";
  }
  organizeBtn.Text=(ActiveBank==null?"":"♪ ")+label+" ▾";
  organizeBtn.ForeColor=ActiveBank==null?White:Mint;
  shortcuts.SetToolTip(organizeBtn,ActiveBank==null?"Groupes et profils MIDI":"Groupes · Profil MIDI actif  "+ActiveBank);
  surface.Invalidate();
 }
 public void ActivateBank(string name){
  if(name==null||!Panels.Values.Any(p=>p.Group==name))return;
  ActiveBank=name;armedKey=armedSlot=null;pressedKeys.Clear();
  BankDisplay();MidiStatus("Profil MIDI actif · "+name);
 }
 public void ToggleBank(string name){
  if(name==null||ActiveBank!=name){ActivateBank(name);return;}
  ActiveBank=null;armedKey=armedSlot=null;pressedKeys.Clear();
  BankDisplay();MidiStatus("Aucun groupe MIDI actif · "+name+" désélectionné");
 }
 string lastSwitch;int lastSwitchTime;
 // One press can send several values. Only a new press toggles the group.
 void PressSwitch(string group,int value){
  if(value==0){if(lastSwitch==group)lastSwitch=null;return;}
  bool repeated=lastSwitch==group&&unchecked((uint)(Environment.TickCount-lastSwitchTime))<250;
  lastSwitch=group;lastSwitchTime=Environment.TickCount;
  if(!repeated)ToggleBank(group);
 }
 public void ArmBank(string name,bool remove=false){
  if(Scene==null||!Panels.Values.Any(p=>p.Group==name))return;
  if(remove){DeleteMapping(SwitchKey,name);return;}
  if(!Learning)ToggleMidi();
  if(!Learning)return;
  armedKey=SwitchKey;armedSlot=name;
  MidiStatus("Sélectionner "+name+"   →   Appuie sur un pad ou un bouton CC.");
  surface.Invalidate();
 }
 void SaveSwitches(){
  armedKey=armedSlot=null;surface.Invalidate();Remember();
 }
 void AssignSwitch(int kind,int channel,int number){
  string group=armedSlot;
  if(!Panels.Values.Any(p=>p.Group==group))return;
  if(kind!=9&&kind!=11){MidiStatus("Utilise une note ou un bouton CC.");return;}
  if(mappings.Any(m=>m.Matches(kind,channel,number))||switches.Any(k=>k.Key!=group&&k.Value.Matches(kind,channel,number))){
   MidiStatus("Déjà affecté · Choisis un autre pad ou délie ce message.");return;
  }
  var map=new MidiAssignment{Kind=kind,Channel=channel,Number=number};
  switches[group]=map;SaveSwitches();MidiStatus(map.Label()+"   →   "+group);
 }
 void CaptureBanks(Preset p){
  p.ActiveBank=ActiveBank;p.Switches=switches.ToDictionary(k=>k.Key,k=>k.Value.Copy());
 }
 void RestoreBanks(Preset p){
  switches=p?.Switches?.ToDictionary(k=>k.Key,k=>k.Value.Copy())??new Dictionary<string,MidiAssignment>();
  // Presets older than the switches have no selection to restore. Otherwise
  // a missing group means that the user left every group deselected.
  ActiveBank=null;RefreshBanks(p?.ActiveBank??(p?.Switches==null?Panels.Values.Select(x=>x.Group).FirstOrDefault(g=>!String.IsNullOrEmpty(g)):null));
 }


 readonly MidiInput midi=new MidiInput();
 readonly Panel midiBar=new Panel{BackColor=Header};
 readonly Label midiText=new Label{BackColor=Header,ForeColor=White,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=Mini};
 Button midiButton,inputs;
 public bool Learning{get;private set;}
 string armedKey,armedSlot;
 bool manualOpen;
 List<MidiAssignment> mappings=new List<MidiAssignment>();
 public MidiAssignment Mapping(string k,string slot)=>k==SwitchKey?SwitchFor(slot):mappings.FirstOrDefault(m=>m.Board==k&&m.Slot==slot);
 public bool Armed(string k,string slot)=>Learning&&armedKey==k&&armedSlot==slot;
 void BuildMidi(){
  midiButton=Btn("MIDI",90,64,ToggleMidi);
  shortcuts.SetToolTip(midiButton,"MIDI Learn   ·   Ctrl + L");
  Controls.Add(midiBar);midiBar.Visible=false;
  inputs=Btn("Entrée MIDI  ▾",5,210,InputMenu);midiBar.Controls.Add(inputs);
  var manual=Btn("Manuel…",222,93,Manual);midiBar.Controls.Add(manual);
  var erase=Btn("Délier",321,70,()=>DeleteMapping(armedKey,armedSlot));midiBar.Controls.Add(erase);
  var finish=Btn("Terminer",0,91,ToggleMidi);midiBar.Controls.Add(finish);
  midiBar.Controls.Add(midiText);
  midiBar.Resize+=(s,e)=>{int w=midiBar.Width;
   int fw=w<415?60:88,mw=w<415?67:88;
   finish.Text=w<415?"Fin":"Terminer";manual.Text=w<415?"Manuel":"Manuel…";
   int iw=Math.Max(54,Math.Min(210,w-fw-mw-92));inputs.SetBounds(5,6,iw,30);
   manual.SetBounds(inputs.Right+4,6,mw,30);erase.SetBounds(manual.Right+4,6,65,30);
   finish.SetBounds(w-fw-5,6,fw,30);
   midiText.Visible=w>=530;midiText.SetBounds(erase.Right+6,2,Math.Max(1,finish.Left-erase.Right-10),39);};
 }
 void MidiStatus(string text){
  midiText.Text=text;shortcuts.SetToolTip(midiText,text);
  if(!Learning||!midiText.Visible)Notice(text);
  if(Learning)shortcuts.SetToolTip(midiButton,text);
 }
 void MidiState(){
  midiButton.BackColor=Learning?Color.FromArgb(146,78,28):Tile;
  midiButton.ForeColor=Learning?White:midi.Handle!=IntPtr.Zero?Mint:White;
  inputs.Text=(midi.Device??"Entrée MIDI")+"  ▾";shortcuts.SetToolTip(inputs,inputs.Text);
 }
 public void ToggleMidi(){
  if(surface.Busy)return;
  Learning=!Learning;armedKey=armedSlot=null;
  midiBar.Visible=Learning;MidiState();LayoutUI();surface.Focus();surface.Invalidate();
  if(Learning){
   string text=midi.Handle==IntPtr.Zero?"Choisis une entrée ou utilise Manuel.":"Clique sur un Link puis bouge un contrôle MIDI.";
   MidiStatus(text);Notice("Apprentissage   •   Pilotage MIDI suspendu pendant le mapping. Clic droit pour délier. Échap pour finir.");
  }else{shortcuts.SetToolTip(midiButton,"MIDI Learn   ·   Ctrl + L");Hint();}
 }
 void OpenInput(string name){
  midi.Dispose();MidiState();
  if(String.IsNullOrEmpty(name)){MidiStatus("Entrée MIDI désactivée.");return;}
  uint i;
  if(!MidiInput.Inputs().TryGetValue(name,out i)){MidiStatus("Entrée absente : "+name+". Rebranche-la et rouvre la liste.");return;}
  var error=midi.Open(Handle,name,i);MidiState();
  MidiStatus(error??"Clique sur un Link puis bouge un contrôle MIDI.");
 }
 void InputMenu(){
  var menu=new ContextMenuStrip{Font=Regular,BackColor=Header,ForeColor=White};
  var devices=MidiInput.Inputs();
  if(devices.Count==0)menu.Items.Add("Aucune entrée MIDI détectée").Enabled=false;
  foreach(string k in devices.Keys){
   var item=new ToolStripMenuItem(k.Replace("&","&&")){Checked=k==midi.Device};
   item.Click+=(s,e)=>{OpenInput(k);if(midi.Handle!=IntPtr.Zero){library.MidiDevice=k;Persist();}};
   menu.Items.Add(item);
  }
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("Actualiser",null,(s,e)=>BeginInvoke((Action)InputMenu));
  menu.Items.Add("Désactiver l’entrée",null,(s,e)=>{OpenInput(null);library.MidiDevice=null;Persist();});
  menu.Closed+=(s,e)=>BeginInvoke((Action)(()=>menu.Dispose()));
  menu.Show(inputs,0,inputs.Height);
 }
 public void Arm(Board b,Dial d,bool remove){
  if(d.Textual){MidiStatus("Ce type de contrôle ne se pilote pas en MIDI.");return;}
  var bank=GroupOf(b.Key);if(bank!=null&&bank!=ActiveBank)ActivateBank(bank);
  if(remove){DeleteMapping(b.Key,d.Slot);return;}
  armedKey=b.Key;armedSlot=d.Slot;
  var old=Mapping(b.Key,d.Slot);
  MidiStatus(PanelName(b.Key,b.Name)+" / "+(CommandLabel(b.Key,d.Slot)??d.Display)+(old==null?"":"   ·   "+old.Label())+"   →   Bouge un contrôle ou clique sur Manuel.");
  surface.Invalidate();
 }
 void DeleteMapping(string k,string slot){
  if(k==SwitchKey){switches.Remove(slot);SaveSwitches();MidiStatus("Sélection MIDI déliée · "+slot);return;}
  if(k==null){MidiStatus("Choisis un Link à délier.");return;}
  mappings.RemoveAll(m=>m.Board==k&&m.Slot==slot);Complete("Lien MIDI retiré.");
 }
 void Complete(string text){
  armedKey=armedSlot=null;
  if(Scene!=null){
   library.Midi[Profile]=mappings.Select(m=>m.Copy()).ToList();
   if(!Persist())text+="   •   Non enregistré sur disque.";
  }
  MidiStatus(text);surface.Invalidate();
 }
 void Assign(int kind,int channel,int number,bool invert){
  if(armedKey==SwitchKey){AssignSwitch(kind,channel,number);return;}
  if(switches.Values.Any(midiMap=>midiMap.Matches(kind,channel,number))){MidiStatus("Ce message sélectionne un groupe. Choisis un autre contrôle.");return;}
  if(Scene==null||armedKey==null||!Scene.All.ContainsKey(armedKey)||!Pins.Contains(armedKey)){armedKey=armedSlot=null;MidiStatus("Sélectionne un Link visible.");return;}
  var m=new MidiAssignment{Board=armedKey,Slot=armedSlot,Kind=kind,Channel=channel,Number=number,Inverted=invert};
  mappings.RemoveAll(x=>x.Board==m.Board&&x.Slot==m.Slot);
  mappings.Add(m);
  Complete(m.Label()+"   →   "+Scene.All[m.Board].Name+" / "+m.Slot+"   ·   Affecté");
 }
 void Manual(){
  if(armedKey==null){MidiStatus("Clique d’abord sur un Link.");return;}
  var old=Mapping(armedKey,armedSlot);
  using(var f=new Form{Text="Affectation MIDI   /   "+armedSlot,BackColor=Header,ForeColor=White,Font=Regular,FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(424,172),StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   var type=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=Tile,ForeColor=White};
   type.Items.AddRange(new[]{"CC absolu","Note · bascule","Pitch bend"});
   if(armedKey==SwitchKey){type.Items.RemoveAt(2);type.Items[1]="Note · sélection";}
   type.SelectedIndex=old==null?0:old.Kind==9?1:old.Kind==14?2:0;
   var channel=new NumericUpDown{Minimum=1,Maximum=16,Value=old?.Channel??1,BackColor=Tile,ForeColor=White};
   var number=new NumericUpDown{Maximum=127,Value=old?.Number??1,BackColor=Tile,ForeColor=White};
   var invert=new CheckBox{Text="Inverser le sens",Checked=old?.Inverted??false};
   invert.SetBounds(16,77,260,26);f.Controls.Add(invert);
   Action update=()=>{number.Enabled=type.SelectedIndex!=2;invert.Enabled=armedKey!=SwitchKey&&type.SelectedIndex!=1;};
   type.SelectedIndexChanged+=(s,e)=>update();update();
   int x=16;
   foreach(Control c in new Control[]{type,channel,number}){
    int w=c==type?167:100;
    var l=new Label{Text=c==type?"Message":c==channel?"Canal":"Numéro",ForeColor=Dim};
    l.SetBounds(x,12,w,24);c.SetBounds(x,40,w,30);f.Controls.Add(l);f.Controls.Add(c);x+=w+12;
   }
   var ok=new Button{Text="Affecter",BackColor=Mint,ForeColor=Bg,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};
   var no=new Button{Text="Annuler",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
   no.SetBounds(188,121,105,32);ok.SetBounds(302,121,105,32);
   f.Controls.AddRange(new Control[]{ok,no});f.AcceptButton=ok;f.CancelButton=no;
   DialogResult answer;manualOpen=true;
   try{answer=f.ShowDialog(this);}finally{manualOpen=false;}
   if(answer==DialogResult.OK)Assign(new[]{11,9,14}[type.SelectedIndex],(int)channel.Value,number.Enabled?(int)number.Value:0,invert.Enabled&&invert.Checked);
  }
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312&&m.WParam.ToInt32()==HotId){BringAboveTaskbar();return;}
  if(midi!=null&&midi.Handle!=IntPtr.Zero&&m.WParam==midi.Handle&&m.Msg==0x3c3){
   ReceiveMidi(unchecked((int)m.LParam.ToInt64()));return;
  }
  base.WndProc(ref m);
 }
 readonly HashSet<long> pressedKeys=new HashSet<long>();
 public void ReceiveMidi(int data){
  if(manualOpen)return;
  int kind=(data>>4)&15,ch=(data&15)+1,n=(data>>8)&127,v=(data>>16)&127;
  if(kind!=11&&kind!=14&&(kind!=9||v==0))return;
  double value=kind==14?(n+v*128)/16383.0:v/127.0;
  if(kind==14)n=0;
  if(Learning){
   if(armedKey==SwitchKey&&(kind==14||v==0))return;
   if(armedKey!=null)Assign(kind,ch,n,false);
   return;
  }
  if(!Online||Scene==null||Testing)return;
  foreach(var entry in switches){
   if(!entry.Value.Matches(kind,ch,n))continue;
   PressSwitch(entry.Key,v);return;
  }
  var handled=new HashSet<long>();
  bool local=ActiveBank!=null&&mappings.Any(m=>m.Matches(kind,ch,n)&&GroupOf(m.Board)==ActiveBank&&Pins.Contains(m.Board)&&Scene.All.ContainsKey(m.Board));
  foreach(var map in mappings){
   if(!map.Matches(kind,ch,n)||!Pins.Contains(map.Board))continue;
   var bank=GroupOf(map.Board);
   if(bank==null?local:bank!=ActiveBank)continue;
   Board b;if(!Scene.All.TryGetValue(map.Board,out b)||!Panels.ContainsKey(map.Board))continue;
   var d=b.Dials.FirstOrDefault(x=>x.Slot==map.Slot);
   if(d==null||surface.Dragging(d.Id)||!handled.Add(d.Id))continue;
   var group=Panels[b.Key].Group;
   if(group!=null&&!Muted.Contains(group)&&b.Kind!="Perso"&&!d.Pulse){
    foreach(var peer in VisibleBoards()){
     PanelState frame;
     if(!Panels.TryGetValue(peer.Key,out frame)||frame.Group!=group)continue;
     var linked=peer.Dials.FirstOrDefault(x=>x.Slot==d.Slot);if(linked!=null)handled.Add(linked.Id);
    }
   }
   if(d.Pulse){
    bool pressed=value>=.5||kind==9;
    if(kind==9||pressed&&!pressedKeys.Contains(d.Id))Fire(d);
    if(pressed)pressedKeys.Add(d.Id);else pressedKeys.Remove(d.Id);
    continue;
   }
   Adjust(b,d,kind==9?(d.Value>=.5?0:1):map.Inverted?1-value:value);
  }
 }
}




