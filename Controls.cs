using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static Theme;
static class Theme{
 [ThreadStatic] public static bool Scaled;
 public static Color Bg=Color.FromArgb(22,21,21),Header=Color.FromArgb(44,44,44),Tile=Color.FromArgb(55,55,55),
  Mint=Color.FromArgb(114,255,215),Soft=Color.FromArgb(72,144,122),White=Color.FromArgb(241,241,241),
  Dim=Color.FromArgb(180,180,180),Line=Color.FromArgb(35,35,35),Orange=Color.FromArgb(255,172,78);
 public static Font Regular=new Font("Segoe UI",10),Bold=new Font("Segoe UI",10,FontStyle.Bold),Mini=new Font("Segoe UI",9),Glyph=new Font("Segoe UI Symbol",11);
 public static void Rect(Graphics g,Color c,int x,int y,int w,int h){
  using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);
 }
 public static void Txt(Graphics g,string s,int x,int y,int w,int h,Color c,Font f=null,bool center=false){
  if(w<=0)return;
  if(Scaled){
   using(var brush=new SolidBrush(c))
   using(var fmt=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
    g.DrawString(s,f??Regular,brush,new RectangleF(x,y,w,h),fmt);
   }
   return;
  }
  TextRenderer.DrawText(g,s,f??Regular,new Rectangle(x,y,w,h),c,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|(center?TextFormatFlags.HorizontalCenter:0));
 }
}
class MagnetButton:Button{
 public bool Active;
 ToolTip tip=new ToolTip();
 public MagnetButton(){
  DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleName="Aimant";
  tip.SetToolTip(this,"Aimant   ·   Ctrl + M\nAligne les panneaux sur la grille et leurs voisins.");
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  g.Clear(Active?Mint:ClientRectangle.Contains(PointToClient(MousePosition))?Color.FromArgb(75,75,75):Tile);
  g.TranslateTransform(Width/2,Height/2);g.RotateTransform(35);
  using(var p=new Pen(Active?Bg:White,4.5f)){
   g.DrawArc(p,-7,-5,14,14,0,180);
   for(int i=-1;i<=1;i+=2){
    g.DrawLine(p,7*i,2,7*i,-4);
    g.DrawLine(p,7*i,-5.5f,7*i,-9);
   }
  }
 }
}
class Browser:Control{
 public App app;
 public List<Board> Rows=new List<Board>();
 HashSet<string> folded=new HashSet<string>(),picked=new HashSet<string>();
 int offset,hover=-1,anchor=-1;bool scrolling;
 Point down;string click;
 const int H=31;
 public Browser(){DoubleBuffered=true;BackColor=Bg;Cursor=Cursors.Hand;}
 public void RefreshList(bool reset=false){
  Rows.Clear();anchor=-1;if(reset){offset=0;picked.Clear();}
  if(app.Scene!=null){
   string q=app.Query.Trim();
   foreach(var b in app.Scene.List){
    if(q.Length>0){
     if((b.Caption+" "+b.Name+" "+app.PanelName(b.Key,"")).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)<0)continue;
    }else if(b.Parent!=null&&(folded.Contains(b.Parent)||folded.Contains(app.Scene.All[b.Parent].Parent)))continue;
    Rows.Add(b);
   }
  }
  picked.IntersectWith(Rows.Select(b=>b.Key));Clamp();Invalidate();
 }
 void Clamp(){offset=Math.Max(0,Math.Min(offset,Rows.Count*H-Height));}
 void ScrollTo(int y){offset=(int)((long)y*Rows.Count*H/Math.Max(1,Height))-Height/2;Clamp();Invalidate();}
 protected override void OnResize(EventArgs e){base.OnResize(e);Clamp();Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){offset-=e.Delta*H/40;Clamp();Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){
  if(scrolling){ScrollTo(e.Y);return;}
  if(click!=null&&Capture&&e.Button==MouseButtons.Left&&(Math.Abs(e.X-down.X)>5||Math.Abs(e.Y-down.Y)>5)){
   var keys=Rows.Where(b=>picked.Contains(b.Key)).Select(b=>b.Key).ToArray();
   click=null;Capture=false;
   if(keys.Length>0&&DoDragDrop(new DataObject("ArenaBoards",keys),DragDropEffects.Copy)==DragDropEffects.Copy)picked.Clear();
   Invalidate();return;
  }
  int i=(e.Y+offset)/H;if(hover!=i){hover=i;Invalidate();}
 }
 protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  Focus();click=null;
  if(e.X>=Width-8&&Rows.Count*H>Height){scrolling=true;Capture=true;ScrollTo(e.Y);return;}
  int i=(e.Y+offset)/H;if(i<0||i>=Rows.Count)return;
  var b=Rows[i];
  if(e.X<29&&b.Kind!="Clip"&&b.Key!="main"){
   if(!folded.Add(b.Key))folded.Remove(b.Key);RefreshList();return;
  }
  if((ModifierKeys&Keys.Shift)!=0&&anchor>=0){
   if((ModifierKeys&Keys.Control)==0)picked.Clear();
   for(int j=Math.Min(anchor,i);j<=Math.Max(anchor,i);j++)picked.Add(Rows[j].Key);
  }else if((ModifierKeys&Keys.Control)!=0){
   if(!picked.Add(b.Key))picked.Remove(b.Key);anchor=i;
  }else{
   if(!picked.Contains(b.Key)){picked.Clear();picked.Add(b.Key);}
   anchor=i;
  }
  down=e.Location;click=b.Key;Capture=true;Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  scrolling=false;string key=click;click=null;
  if(key!=null&&(ModifierKeys&(Keys.Control|Keys.Shift))==0&&ClientRectangle.Contains(e.Location)){
   picked.Clear();app.Choose(key);
  }
  Invalidate();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture){scrolling=false;click=null;}}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;
  if(Rows.Count==0)Txt(g,app.Scene==null?"En attente de Resolume…":"Aucun résultat",12,8,Width-24,36,Dim);
  for(int i=offset/H;i<Rows.Count&&i*H-offset<Height;i++){
   Board b=Rows[i];int y=i*H-offset;
   bool sel=picked.Count>0?picked.Contains(b.Key):app.Selected(b.Key),clip=b.Kind=="Clip",group=b.Kind=="Groupe";
   Rect(g,sel?Color.FromArgb(39,81,69):i==hover?Tile:clip?Bg:Header,0,y,Width,H-1);
   if(app.Pins.Contains(b.Key))Rect(g,Mint,0,y+3,3,H-7);
   if(clip){
    Txt(g,b.Col.ToString("00"),17,y,39,H,b.Playing?Mint:Dim,Mini,true);
    if(b.Playing)Txt(g,"▶",4,y,14,H,Mint,Mini);
    Txt(g,app.PanelName(b.Key,b.Name),61,y,Width-85,H,sel?Mint:White,Mini);
   }else{
    Txt(g,b.Key=="main"?"◆":folded.Contains(b.Key)?"▶":"▼",5,y,23,H,group||sel?Mint:Dim,Mini,true);
    int left=b.Parent==null?32:44;
    Txt(g,app.PanelName(b.Key,b.Key=="main"?"Composition":b.Name),left,y,Width-left-24,H,sel||group?Mint:White,Bold);
   }
   if(i==hover||sel)for(int a=0;a<2;a++)for(int j=0;j<3;j++)Rect(g,Dim,Width-18+a*4,y+10+j*4,2,2);
  }
  if(Rows.Count*H>Height)Rect(g,Dim,Width-3,offset*Height/(Rows.Count*H),3,Math.Max(12,Height*Height/(Rows.Count*H)));
 }
}
// Consume Back before WinForms creates a mouse capture or dispatches a click.
// Use the wheel packet's button state, so releasing Back outside is harmless.
static class ZoomGesture {
 public static bool Handle(Control target,ref Message m,Action<MouseEventArgs> wheel){
  if(m.Msg<0x20A||m.Msg>0x20D)return false;
  int flags=unchecked((int)m.WParam.ToInt64());
  if(m.Msg!=0x20A){
   if((flags>>16)!=1)return false;
   m.Result=(IntPtr)1;return true;
  }
  if((flags&0x20)==0)return false;
  int packed=unchecked((int)m.LParam.ToInt64());
  var at=target.PointToClient(new Point(unchecked((short)packed),packed>>16));
  wheel(new MouseEventArgs(MouseButtons.XButton1,0,at.X,at.Y,flags>>16));
  m.Result=IntPtr.Zero;return true;
 }
 public static bool Ctrl(MouseEventArgs e)=>(Control.ModifierKeys&Keys.Control)!=0||
  ((e.Button|Control.MouseButtons)&MouseButtons.XButton1)!=0;
}
class Surface:Control{
 protected override void WndProc(ref Message m){
  if(m.Msg>=0x20A&&m.Msg<=0x20D&&ZoomGesture.Handle(this,ref m,OnMouseWheel))return;
  base.WndProc(ref m);
 }
 public App app;
 public HashSet<string> Selection=new HashSet<string>();
 Dictionary<string,PanelState> frames=>app.Panels;
 const int Bar=34,Gap=10,MinW=220,MinH=100;
 int offset,guideX=-1,guideY=-1;
 public float Zoom=1f;
 public int PanX; public int PanY=>offset;
 int viewWidth=0;
 int VW=>(int)Math.Ceiling(Width/Zoom);
 int VH=>(int)Math.Ceiling(Height/Zoom);
 int MaxX=>Limit((viewWidth>0?viewWidth:VW)-12,540,4104);
 Point panAnchor,panOrigin;
 bool space;
 readonly Timer refine=new Timer{Interval=140};
 bool zooming;
 Point World(Point p)=>new Point(PanX+(int)Math.Round(p.X/Zoom),offset+(int)Math.Round(p.Y/Zoom));
 public void View(float z,int x,int y){
  Zoom=Math.Max(.1f,Math.Min(3f,z));PanX=Limit(x,-100000,100000);offset=Limit(y,-100000,100000);
  app.ZoomText(Zoom);Invalidate();
 }
 public void ZoomBy(double ratio,Point? where=null){
  if(Busy)return;
  var at=where??new Point(Width/2,Height/2);
  var anchor=World(at);float z=(float)Math.Max(.1,Math.Min(3,Zoom*ratio));
  zooming=true;refine.Stop();refine.Start();
  View(z,anchor.X-(int)Math.Round(at.X/z),anchor.Y-(int)Math.Round(at.Y/z));
 }
 public void Fit(){
  if(Busy)return;Place();var keys=KeysOnScreen();
  if(keys.Count==0){TopView();return;}
  var box=keys.Select(k=>BoundsOf(k)).Aggregate(Rectangle.Union);
  float z=Math.Max(.1f,Math.Min(3f,Math.Min((Width-24f)/box.Width,(Height-24f)/box.Height)));
  View(z,box.Left-(int)((Width/z-box.Width)/2),box.Top-(int)((Height/z-box.Height)/2));
 }
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space&&!Busy){space=true;Cursor=Cursors.Hand;e.Handled=true;}}
 protected override void OnKeyUp(KeyEventArgs e){if(e.KeyCode==Keys.Space){space=false;Cursor=Cursors.Default;}}
 protected override void OnLostFocus(EventArgs e){space=false;base.OnLostFocus(e);}
 public void ScalePanels(double factor){
  foreach(string k in Selection.Where(frames.ContainsKey)){
   var p=frames[k];p.W=Limit((int)Math.Round(p.W*factor),MinW,4096);p.H=Limit((int)Math.Round(p.H*factor),MinH,4096);
  }
  Invalidate();
 }
 TextBox editor;
 string editKey,editSlot;
 public bool Editing=>editor!=null;
 public void EndEdit(bool save){
  if(editor==null)return;
  var box=editor;var id=editKey;var slot=editSlot;editor=null;editKey=editSlot=null;
  var name=box.Text;Controls.Remove(box);box.Dispose();
  if(save&&slot!=null)app.RenameCommand(id,slot,name);
  else if(save)app.Rename(id,name);
  Invalidate();
 }
 public void BeginRename(string id){
  EndEdit(true);
  if(!frames.ContainsKey(id)||!app.Scene.All.ContainsKey(id))return;
  var r=BoundsOf(id);var board=app.Scene.All[id];
  var box=NameBox(app.PanelName(id,board.Name));editKey=id;
  int x=Limit((int)((r.X-PanX+28)*Zoom),0,Math.Max(0,Width-220));
  int y=Limit((int)((r.Y-offset+Bar/2)*Zoom)-box.PreferredHeight/2,0,Math.Max(0,Height-box.PreferredHeight));
  box.SetBounds(x,y,Math.Min(Width-x,Math.Max(215,(int)((r.Width-100)*Zoom))),box.PreferredHeight);
  OpenEditor(box);
 }
 // Rename one control of a custom panel, over its own cell.
 public void BeginRename(string id,string slot){
  EndEdit(true);
  if(!frames.ContainsKey(id)||!app.Scene.All.ContainsKey(id)||app.Folded.Contains(id))return;
  var dials=app.Ordered(app.Scene.All[id]);int i=dials.FindIndex(d=>d.Slot==slot);if(i<0)return;
  var c=Cell(BoundsOf(id),i);
  var box=NameBox(app.CommandLabel(id,slot)??dials[i].Name);editKey=id;editSlot=slot;
  int w=Math.Min(Width,Math.Max(150,(int)(c.Width*Zoom)));
  int x=Limit((int)((c.X+c.Width/2-PanX)*Zoom)-w/2,0,Math.Max(0,Width-w));
  int y=Limit((int)((c.Y+c.Height/2-offset)*Zoom)-box.PreferredHeight/2,0,Math.Max(0,Height-box.PreferredHeight));
  box.SetBounds(x,y,w,box.PreferredHeight);OpenEditor(box);
 }
 TextBox NameBox(string text)=>new TextBox{Text=text,MaxLength=72,BackColor=Bg,ForeColor=Mint,Font=Bold,BorderStyle=BorderStyle.FixedSingle};
 void OpenEditor(TextBox box){
  editor=box;
  box.KeyDown+=(s,e)=>{
   if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Escape){
    e.SuppressKeyPress=true;EndEdit(e.KeyCode==Keys.Enter);Focus();
   }
  };
  box.LostFocus+=(s,e)=>{if(editor==box)EndEdit(true);};
  Controls.Add(box);box.BringToFront();box.Focus();box.SelectAll();
 }
 string task="",key;
 Point start,mouse;
 Rectangle rubber,drop;
 Dictionary<string,PanelState> origins;
 HashSet<string> prior;
 Dial dial;double initial;
 Rectangle controlCell;
 bool fine;
 double SliderValue(int x)=>(x-controlCell.X-7)/(double)Math.Max(1,controlCell.Width-14);
 int dragIndex;
 ToolTip tip=new ToolTip{InitialDelay=380,ReshowDelay=100};
 string help="";
 public bool Busy=>task!="";
 public bool Dragging(long id)=>dial!=null&&dial.Id==id;
 public Surface(){
  DoubleBuffered=true;BackColor=Color.FromArgb(17,17,17);ResizeRedraw=true;AllowDrop=true;
  refine.Tick+=(s,e)=>{refine.Stop();zooming=false;Invalidate();};
 }
 static int Limit(int n,int a,int b)=>Math.Max(a,Math.Min(b,n));
 int MinHeight(int w)=>MinH;
 int FitW(PanelState p)=>Limit(p.W,MinW,4096);
 Rectangle BoundsOf(string k){
  var p=frames[k];int w=FitW(p);
  return new Rectangle(Limit(p.X,-100000,100000),Limit(p.Y,-100000,100000),w,app.Folded.Contains(k)?Bar:Limit(p.H,MinHeight(w),4096));
 }
 List<string> KeysOnScreen()=>app.VisibleBoards().Select(b=>b.Key).ToList();
 int CanvasBottom()=>KeysOnScreen().Where(frames.ContainsKey).Select(k=>BoundsOf(k).Bottom+12).DefaultIfEmpty(0).Max();
 int MaxScroll=>Math.Max(0,CanvasBottom()-Height);
 public void Place(){
  var keys=KeysOnScreen();
  if(keys.All(frames.ContainsKey))return;
  var taken=keys.Where(frames.ContainsKey).Select(k=>BoundsOf(k)).ToList();
  foreach(string k in keys.Where(k=>!frames.ContainsKey(k))){
   bool wide=k=="main";int w=wide?MaxX-8:(MaxX-18)/2;
   int h=wide?(app.Compact?126:162):(app.Compact?202:248);
   int x=8,y=8;
   foreach(int top in taken.Select(r=>r.Bottom+Gap).Concat(new[]{8}).Distinct().OrderBy(v=>v)){
    y=top;bool ok=false;
    foreach(int left in new[]{8,8+w+Gap}){
     if(left+w>MaxX)continue;
     var r=new Rectangle(left,top,w,h);r.Inflate(5,5);
     if(!taken.Any(t=>r.IntersectsWith(t))){x=left;ok=true;break;}
    }
    if(ok)break;
   }
   frames[k]=new PanelState{X=x,Y=y,W=w,H=h};taken.Add(BoundsOf(k));
  }
  Selection.IntersectWith(keys);
 }
 public void TileAll(){
  viewWidth=Width;
  var keys=KeysOnScreen().OrderBy(k=>k=="main"?0:1).ToList();Place();
  int w=(MaxX-18)/2,y=8,col=0;
  foreach(var k in keys){
   var p=frames[k];bool full=k=="main"||keys.Count==1;
   p.X=8+col*(w+Gap);p.Y=y;p.W=full?MaxX-8:w;
   int rows=Math.Max(1,(keys.Count-(keys.Contains("main")?1:0)+1)/2);
   int room=Height-20-(keys.Contains("main")?(app.Compact?136:172):0);
   p.H=full?(app.Compact?126:162):Limit((room+Gap)/rows-Gap,196,app.Compact?202:248);
   if(full||col==1){y+=p.H+Gap;col=0;}else col++;
  }
  TopView();
 }
 public void TopView(){viewWidth=0;View(1,0,0);}
 public void Reveal(string k){
  Place();if(!frames.ContainsKey(k))return;
  var r=BoundsOf(k);
  if(r.Top<offset||r.Height>VH)offset=r.Top-8;
  else if(r.Bottom>offset+VH)offset=r.Bottom-VH+8;
  if(r.Left<PanX||r.Width>VW)PanX=r.Left-8;
  else if(r.Right>PanX+VW)PanX=r.Right-VW+8;
  Invalidate();
 }
 public void SelectOnly(string k){Selection.Clear();Selection.Add(k);Invalidate();}
 public void SelectAllPanels(){Selection=new HashSet<string>(KeysOnScreen());app.RefreshBoards();}
 public void CloseSelection(){
  if(Selection.Count==0||Busy)return;
  app.Pins.RemoveAll(k=>Selection.Contains(k));Selection.Clear();
  app.Current=app.Pins.LastOrDefault()??"";app.RefreshBoards();
 }
 public void LayoutMenu(Control anchor){
  var m=MenuBox();
  m.Items.Add("Renommer le panneau",null,(s,e)=>{if(Selection.Count==1)BeginRename(Selection.First());}).Enabled=Selection.Count==1;
  m.Items.Add("Cadrer les panneaux",null,(s,e)=>Fit());
  m.Items.Add("Ranger en mosaïque",null,(s,e)=>TileAll());
  m.Items.Add("Mosaïque compacte",null,(s,e)=>{app.Compact=true;TileAll();app.Compact=false;});
  m.Items.Add(app.Organize?"Terminer le rangement des boutons":"Réordonner les boutons",null,(s,e)=>app.ToggleOrder());
  m.Items.Add("Tout sélectionner    Ctrl + A",null,(s,e)=>SelectAllPanels());
  m.Items.Add("Fermer la sélection    Suppr",null,(s,e)=>CloseSelection()).Enabled=Selection.Count>0;
  m.Show(anchor,0,anchor.Height);
 }
 ContextMenuStrip MenuBox(){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=Regular,BackColor=Header,ForeColor=White};
  menu.Closed+=(s,e)=>BeginInvoke((Action)(()=>menu.Dispose()));return menu;
 }
 string[] Members(string name)=>KeysOnScreen().Where(k=>frames[k].Group==name).ToArray();
 public void QuickGroup(){
  if(Busy)return;
  Place();
  if(Selection.Count<1){app.Notice("Sélectionne un ou plusieurs panneaux.");return;}
  int n=1;
  while(frames.Values.Any(f=>f.Group=="Groupe "+n))n++;
  string name="Groupe "+n;app.Muted.Remove(name);
  Bind(Selection,name);
 }
 public void CreateGroup(){
  Place();if(Selection.Count<1){app.Notice("Sélectionne un ou plusieurs panneaux.");return;}
  var keys=Selection.ToList();var name=app.AskGroup();
  if(String.IsNullOrEmpty(name)||keys.Any(k=>!frames.ContainsKey(k)))return;
  if(frames.Values.Any(p=>p.Group==name)){app.Notice("Ce nom existe déjà. Utilise Groupes pour ajouter les panneaux.");return;}
  Bind(keys,name);app.Muted.Remove(name);
 }
 public void Bind(IEnumerable<string> keys,string group){
  foreach(string k in keys)frames[k].Group=group;
  app.RefreshBanks(group);
  app.Notice(group==null?"Panneaux dissociés.":group+"    /    Profil MIDI actif.");Invalidate();
 }
 public void Groups(Control anchor){
  Place();var m=MenuBox();
  m.Items.Add("Créer avec la sélection    Ctrl + G",null,(s,e)=>CreateGroup()).Enabled=Selection.Count>=1;
  var banks=frames.Values.Select(f=>f.Group).Where(g=>g!=null).Distinct().OrderBy(g=>g).ToList();
  if(banks.Count>0){
   m.Items.Add(new ToolStripSeparator());
   m.Items.Add(app.Learning?"AFFECTER UN PAD AU GROUPE":"PROFIL MIDI ACTIF").Enabled=false;
   foreach(string group in banks){
    var map=app.SwitchFor(group);
    string label=(app.ListeningFor(group)?"ÉCOUTE   ":app.ActiveBank==group?"●   ":"     ")+group.Replace("&","&&")+(map==null?"":"     "+map.Label());
    var item=m.Items.Add(label,null,(s,e)=>{if(app.Learning)app.ArmBank(group);else app.ToggleBank(group);});
    item.ForeColor=app.ListeningFor(group)?Orange:app.ActiveBank==group?Mint:White;
   }
   m.Items.Add(new ToolStripSeparator());
  }
  m.Items.Add("Dissocier la sélection",null,(s,e)=>Bind(Selection,null)).Enabled=Selection.Any(k=>frames[k].Group!=null);
  foreach(var name in banks){
   var root=new ToolStripMenuItem((app.Muted.Contains(name)?"Pause   ·   ":"")+name.Replace("&","&&")+"   ("+Members(name).Length+")");
   root.DropDownItems.Add(app.ActiveBank==name?"Désélectionner le profil MIDI":"Activer le profil MIDI",null,(s,e)=>app.ToggleBank(name));
   root.DropDownItems.Add("Affecter un pad MIDI…",null,(s,e)=>app.ArmBank(name));
   if(app.SwitchFor(name)!=null)root.DropDownItems.Add("Délier le pad MIDI",null,(s,e)=>app.ArmBank(name,true));
   root.DropDownItems.Add("Sélectionner les membres",null,(s,e)=>{Selection=new HashSet<string>(Members(name));app.RefreshBoards();});
   root.DropDownItems.Add("Ajouter la sélection",null,(s,e)=>Bind(Selection,name)).Enabled=Selection.Count>0;
   root.DropDownItems.Add(app.Muted.Contains(name)?"Réactiver le lien":"Suspendre le lien",null,(s,e)=>{if(!app.Muted.Add(name))app.Muted.Remove(name);Invalidate();});
   root.DropDownItems.Add("Dissoudre le groupe",null,(s,e)=>{foreach(var p in frames.Values)if(p.Group==name)p.Group=null;app.Muted.Remove(name);app.RefreshBanks();Invalidate();});
   m.Items.Add(root);
  }
  m.Show(anchor,0,anchor.Height);
 }
 void Palette(Point at){
  var m=MenuBox();m.ShowImageMargin=true;
  Color[] colors={Header,Color.FromArgb(33,117,95),Color.FromArgb(39,96,151),Color.FromArgb(102,68,155),Color.FromArgb(155,57,104),Color.FromArgb(161,60,55),Color.FromArgb(175,99,26),Color.FromArgb(102,120,54)};
  string[] names={"Graphite","Menthe","Océan","Violet","Framboise","Corail","Ambre","Olive"};
  for(int i=0;i<colors.Length;i++){
   var c=colors[i];var bmp=new Bitmap(16,16);using(var g=Graphics.FromImage(bmp))g.Clear(c);
   m.Items.Add(names[i],bmp,(s,e)=>Tint(c));
  }
  m.Items.Add("Couleur personnalisée…",null,(s,e)=>{
   using(var picker=new ColorDialog{FullOpen=true,Color=Header})if(picker.ShowDialog(this)==DialogResult.OK)Tint(picker.Color);
  });
  if(Selection.Count==1&&app.TargetPanel!=null&&app.Custom[app.TargetPanel].Count==0){
   var empty=app.TargetPanel;m.Items.Add("Supprimer le panneau vide",null,(s,e)=>app.DeleteEmpty(empty));
  }
  m.Show(this,at);
 }
 public void Tint(Color c){foreach(string k in Selection)if(frames.ContainsKey(k))frames[k].Tint=c.ToArgb();Invalidate();}
 int Snap(int pos,int size,IEnumerable<int> targets,bool resize,out int guide){
  guide=-1;
  if(!app.Magnet||(ModifierKeys&Keys.Alt)!=0)return pos;
  int delta=99;
  foreach(int edge in targets){
   int d=edge-pos;
   if(Math.Abs(d)*Zoom<=5&&Math.Abs(d)<Math.Abs(delta)){delta=d;guide=edge;}
   d=edge-pos-size;
   if(!resize&&Math.Abs(d)*Zoom<=5&&Math.Abs(d)<Math.Abs(delta)){delta=d;guide=edge;}
  }
  if(guide==-1){
   int grid=(int)Math.Round((pos-8)/16.0)*16+8;
   return Math.Abs(pos-grid)*Zoom<=2?grid:pos;
  }
  return pos+delta;
 }
 List<int> Targets(bool horizontal){
  var edges=new List<int>{horizontal?PanX+8:offset+8,horizontal?PanX+VW-12:offset+VH-8};
  if(!app.Magnet)return edges;
  foreach(var k in KeysOnScreen()){
   if(task=="move"&&Selection.Contains(k)||task=="size"&&k==key||!frames.ContainsKey(k))continue;
   var r=BoundsOf(k);int a=horizontal?r.Left:r.Top,b=horizontal?r.Right:r.Bottom;
   edges.Add(a);edges.Add(b);edges.Add(a-Gap);edges.Add(b+Gap);
  }
  return edges;
 }
 protected override void OnDragEnter(DragEventArgs e){OnDragOver(e);}
 protected override void OnDragOver(DragEventArgs e){
  if(!e.Data.GetDataPresent("ArenaBoards"))return;
  e.Effect=DragDropEffects.Copy;Point p=World(PointToClient(new Point(e.X,e.Y)));
  int w=(MaxX-18)/2;
  int x=Snap(p.X-30,w,Targets(true),false,out guideX);
  int y=Snap(p.Y-16,240,Targets(false),false,out guideY);
  drop=new Rectangle(x,y,w,240);Invalidate();
 }
 protected override void OnDragLeave(EventArgs e){ClearGuides();Invalidate();}
 protected override void OnDragDrop(DragEventArgs e){
  if(!e.Data.GetDataPresent("ArenaBoards"))return;
  var keys=e.Data.GetData("ArenaBoards") as string[];
  if(keys!=null&&app.Scene!=null){Put(keys,drop.Location);e.Effect=DragDropEffects.Copy;}
  ClearGuides();Invalidate();
 }
 public void Put(IEnumerable<string> keys,Point location){
  Place();Selection.Clear();int x=location.X,y=location.Y,bottom=y;
  foreach(var k in keys.Where(app.Scene.All.ContainsKey).Distinct()){
   if(!frames.ContainsKey(k))frames[k]=new PanelState{W=(MaxX-18)/2,H=240};
   app.Folded.Remove(k);var p=frames[k];int w=FitW(p);
   if(x+w>VW+PanX&&Selection.Count>0){x=PanX+8;y=bottom+Gap;}
   p.X=x;p.Y=y;bottom=Math.Max(bottom,BoundsOf(k).Bottom);
   x=p.X+w+Gap;app.Raise(k);Selection.Add(k);
  }
  app.RefreshBoards();
 }
 void ClearGuides(){guideX=guideY=-1;drop=Rectangle.Empty;}
 public void CancelDrag(){task="";key=null;dial=null;rubber=Rectangle.Empty;ClearGuides();Capture=false;Invalidate();}
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture&&Busy)CancelDrag();}
 protected override void OnMouseWheel(MouseEventArgs e){if(Busy)return;
  bool ctrl=ZoomGesture.Ctrl(e);
  if(ctrl&&(ModifierKeys&Keys.Shift)!=0){
   var b=Hit(World(e.Location));if(b==null)return;
   if(!Selection.Contains(b.Key))SelectOnly(b.Key);
   ScalePanels(Math.Pow(1.1,e.Delta/120.0));app.SelectionChanged();
  }else if(ctrl)ZoomBy(Math.Pow(1.15,e.Delta/120.0),e.Location);
  else if((ModifierKeys&Keys.Shift)!=0)View(Zoom,PanX-(int)(e.Delta*.55/Zoom),offset);
  else View(Zoom,PanX,offset-(int)(e.Delta*.55/Zoom));}
 Board Hit(Point p)=>app.VisibleBoards().LastOrDefault(b=>frames.ContainsKey(b.Key)&&BoundsOf(b.Key).Contains(p));
 int ColumnsFor(Rectangle r)=>r.Width>=640&&(r.Height<230||r.Width>=r.Height*3)?8:4;
 Rectangle Cell(Rectangle r,int i){
  int columns=task=="size"&&r.Size==BoundsOf(key).Size&&r.Location==new Point(frames[key].X-PanX,frames[key].Y-offset)?fixedColumns:ColumnsFor(r),w=(r.Width-12)/columns,h=(r.Height-Bar-8)/(8/columns);
  return new Rectangle(r.X+(r.Width-w*columns)/2+i%columns*w,r.Y+Bar+2+i/columns*h,w,h);
 }
 int IndexOf(Board b,Point p){
  if(b==null||app.Folded.Contains(b.Key))return -1;
  var r=BoundsOf(b.Key);for(int i=0;i<b.Dials.Count;i++)if(Cell(r,i).Contains(p))return i;
  return -1;
 }
 void Scroll(int y){offset=Limit((int)((long)y*CanvasBottom()/Math.Max(1,Height))-Height/2,0,MaxScroll);Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  Focus();Place();start=World(e.Location);mouse=start;
  if(e.Button==MouseButtons.Middle||space){task="pan";panAnchor=e.Location;panOrigin=new Point(PanX,offset);Capture=true;Cursor=Cursors.Hand;return;}
  if(e.X>=Width-8&&MaxScroll>0&&Zoom==1&&offset>=0&&offset<=MaxScroll){task="scroll";Scroll(e.Y);Capture=true;return;}
  var b=Hit(start);bool ctrl=(ModifierKeys&Keys.Control)!=0;
  if(b==null){
   prior=ctrl?new HashSet<string>(Selection):new HashSet<string>();
   Selection=new HashSet<string>(prior);task="select";Capture=true;
   if(e.Button==MouseButtons.Left&&ModifierKeys==Keys.None)app.tools.Hold(this,e.Location);
   app.RefreshBoards();return;
  }
  key=b.Key;var r=BoundsOf(key);
  if(ctrl){
   if(!Selection.Add(key))Selection.Remove(key);app.RefreshBoards();return;
  }
  if(!Selection.Contains(key))SelectOnly(key);
  app.Raise(key);
  int right=r.Right-start.X;
  var group=frames[key].Group;
  if(group!=null&&start.Y>=r.Top+4&&start.Y<r.Top+Bar&&right>67&&right<=67+Math.Min(133,r.Width/3)){
   if(app.Learning)app.ArmBank(group,e.Button==MouseButtons.Right);
   else if(e.Button==MouseButtons.Left)app.ToggleBank(group);
   else Palette(e.Location);
   return;
  }
  grip=Edges(r,start);
  if(grip!=Edge.None){
   task="size";Cursor=Pointer(grip);
  }else if(start.Y<r.Top+Bar){
   if(e.Clicks==2&&right>66&&start.X-r.X>=30){Capture=false;BeginRename(b.Key);return;}
   if(right<=32){CloseSelection();return;}
   if(right<=66||e.Button==MouseButtons.Right){Palette(e.Location);return;}
   if(start.X-r.X<30){if(!app.Folded.Add(key))app.Folded.Remove(key);Invalidate();return;}
   task="move";origins=Selection.ToDictionary(k=>k,k=>{
    var p=frames[k].Copy();var rect=BoundsOf(k);p.X=rect.X;p.Y=rect.Y;return p;});
  }else{
   if(b.Kind=="Perso"&&b.Dials.Count==0&&e.Button==MouseButtons.Left){
    SelectOnly(b.Key);if(app.picker==null)app.OpenPicker();else app.picker.RefreshTarget();return;
   }
   dragIndex=IndexOf(b,start);if(dragIndex<0)return;
   if(app.Learning){app.Arm(b,app.Ordered(b)[dragIndex],e.Button==MouseButtons.Right);return;}
   if(b.Kind=="Perso"&&e.Button==MouseButtons.Right&&!app.Organize){app.CommandMenu(b,app.Ordered(b)[dragIndex]);return;}
   if(app.Organize||e.Button==MouseButtons.Right)task="order";
   else if(!app.Ordered(b)[dragIndex].Numeric&&app.Online){task="press";dial=app.Ordered(b)[dragIndex];}
   else if(app.Online){task="dial";dial=app.Ordered(b)[dragIndex];initial=dial.Value;
    controlCell=Cell(r,dragIndex);fine=(ModifierKeys&Keys.Shift)!=0;
    if(dial.Slider&&!fine)app.Adjust(b,dial,SliderValue(start.X));
    if(dial.Style=="spinner"){
     int dir=start.X<controlCell.X+22?-1:start.X>=controlCell.Right-22?1:0;
     if(dir!=0){initial+=dir*dial.Step/(dial.Factor*(dial.High-dial.Low));app.Adjust(b,dial,initial);}
    }
   }
  }
  if(geometry)Prepare(r);
  if(Busy)Capture=true;
 }
 Board previousHover;
 protected override void OnMouseLeave(EventArgs e){if(!Busy){mouse=new Point(int.MinValue/2,int.MinValue/2);previousHover=null;Invalidate();}}
 void SetTip(string s){if(help!=s){help=s;tip.SetToolTip(this,s);}}
 protected override void OnMouseMove(MouseEventArgs e){
  if(task=="pan"){View(Zoom,panOrigin.X+(int)((panAnchor.X-e.X)/Zoom),panOrigin.Y+(int)((panAnchor.Y-e.Y)/Zoom));return;}
  mouse=World(e.Location);
  int dx=mouse.X-start.X,dy=mouse.Y-start.Y;
  if(task=="scroll"){Scroll(e.Y);return;}
  if(geometry){TransformPanel(dx,dy);return;}
  if(task=="select"){
   if(app.tools.CheckHold(this,e))return;
   rubber=new Rectangle(Math.Min(mouse.X,start.X),Math.Min(mouse.Y,start.Y),Math.Abs(dx),Math.Abs(dy));
   Selection=new HashSet<string>(prior);
   foreach(string k in KeysOnScreen())if(BoundsOf(k).IntersectsWith(rubber))Selection.Add(k);
   app.SelectionChanged();
  }else if(task=="dial"){
   double n=initial+(dx-dy)*Zoom/((ModifierKeys&Keys.Shift)!=0?1200.0:160);
   if(dial.Slider)n=fine?initial+dx/(double)Math.Max(1,controlCell.Width-14)/10:SliderValue(mouse.X);
   if(dial.Style=="spinner")n=initial+Math.Round((dx-dy)*Zoom/(fine?15:3))*dial.Step/(dial.Factor*(dial.High-dial.Low));
   app.Adjust(app.Scene.All[key],dial,n);return;
  }else if(!Busy){
   var b=Hit(mouse);Cursor=Cursors.Cross;string text="";
   if(b!=null){
    var r=BoundsOf(b.Key);int right=r.Right-mouse.X;
    var edge=Edges(r,mouse);
    if(edge!=Edge.None){Cursor=Pointer(edge);text="Redimensionner";}
    else if(mouse.Y-r.Y<Bar){
     Cursor=Cursors.Hand;
     if(right<=32)text=Selection.Contains(b.Key)&&Selection.Count>1?"Fermer la sélection":"Fermer ce panneau";
     else if(right<=66)text="Couleur du bandeau";else if(mouse.X-r.X<30)text="Replier / déplier";
     else{Cursor=Cursors.SizeAll;text="Glisser pour déplacer   ·   Double-clic pour renommer";}
    }
    else{
     int i=IndexOf(b,mouse);if(i>=0){var d=app.Ordered(b)[i];text=d.Caption??(d.Name+"   /   "+d.Slot);var label=app.CommandLabel(b.Key,d.Slot);if(label!=null)text=label+"   ·   "+text;Cursor=app.Learning||!d.Numeric?Cursors.Hand:app.Organize||d.Slider?Cursors.SizeWE:Cursors.SizeNS;}
    }
   }
   if(help==text&&previousHover==b)return;previousHover=b;SetTip(text);
  }
  Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(task=="press"){
   var b=app.Scene.All[key];var selected=dial;var pos=World(e.Location);bool hit=IndexOf(b,pos)==dragIndex;var cell=Cell(BoundsOf(key),dragIndex);CancelDrag();
   if(hit&&selected.Kind=="ParamColor"){
    if(selected.PaletteMode){app.OpenColors(selected);return;}
    var area=SwatchArea(cell,selected);
    if(area.Contains(pos)){
     int i=(pos.X-area.X)*selected.Swatches.Length/area.Width;
     app.LiveColor(selected,selected.Swatches[i]);return;
    }
   }
   if(hit)app.Fire(selected);return;
  }
  if(task=="order"){
   var b=app.Scene.All[key];int i=IndexOf(b,World(e.Location));
   if(i>=0){
    var order=app.Ordered(b).Select(d=>d.Slot).ToList();string slot=order[dragIndex];
    order.RemoveAt(dragIndex);order.Insert(i,slot);app.Order[key]=order;
   }
  }
  CancelDrag();
 }
 Rectangle SwatchArea(Rectangle c,Dial d){
  if(d.Swatches.Length==0||c.Height<(String.IsNullOrEmpty(d.Effect)?40:56))return Rectangle.Empty;
  return new Rectangle(c.X+5,c.Bottom-20,c.Width-10,17);
 }
 Color Chip(string hex){
  if(!Dial.IsColor(hex))return Tile;
  var rgb=ColorTranslator.FromHtml(hex.Substring(0,7));
  return hex.Length==9?Color.FromArgb(Convert.ToInt32(hex.Substring(7),16),rgb):rgb;
 }
 void PaintChip(Graphics g,Rectangle r,string hex,bool chosen){
  var color=Chip(hex);
  if(color.A<255){
   Rect(g,Dim,r.X,r.Y,r.Width,r.Height);
   for(int y=0;y<r.Height;y+=5)for(int x=0;x<r.Width;x+=5)
    if((x/5+y/5)%2==0)Rect(g,Tile,r.X+x,r.Y+y,Math.Min(5,r.Width-x),Math.Min(5,r.Height-y));
  }
  Rect(g,color,r.X,r.Y,r.Width,r.Height);
  if(chosen)g.DrawRectangle(color.GetBrightness()>.56?Pens.Black:Pens.White,r.X+1,r.Y+1,r.Width-3,r.Height-3);
 }
 void DrawWidget(Graphics g,Rectangle c,Dial d,bool hot,string alias){
  var area=SwatchArea(c,d);
  int x=c.X+5,w=c.Width-10,bottom=area.IsEmpty?c.Bottom-3:area.Top-2;
  int y=c.Y+1;
  bool effect=!String.IsNullOrEmpty(d.Effect);
  if(bottom-y>=49){if(effect)Txt(g,d.Effect,x,y,w,16,Mint,Mini,true);y+=16;effect=false;}
  if(bottom-y>=33){Txt(g,alias??(effect?d.Display:d.Name),x,y,w,16,effect?Mint:White,Mini,true);y+=17;}
  int h=Math.Min(32,Math.Max(1,bottom-y));y+=Math.Min(4,(bottom-y-h)/2);
  Color face=hot?Color.FromArgb(78,78,78):Tile;
  if(d.Kind=="ParamColor"){
   if(d.PaletteMode){
    int split=w>72?w-60:0;
    for(int k=0;k<split&&d.Swatches.Length>0;k++)Rect(g,Chip(d.Swatches[k*d.Swatches.Length/split]),x+k,y,1,h);
    Rect(g,face,x+split,y,w-split,h);Txt(g,"Preset ▾",x+split,y,w-split,h,Mint,Mini,true);
   }else PaintChip(g,new Rectangle(x,y,w,h),d.Raw,false);
   if(!area.IsEmpty)for(int i=0;i<d.Swatches.Length;i++){
    int n=d.Swatches.Length,left=area.X+(i*area.Width+n-1)/n,right=area.X+((i+1)*area.Width+n-1)/n;
    PaintChip(g,new Rectangle(left,area.Y,Math.Max(1,right-left-1),area.Height),d.Swatches[i],right-left>=5&&String.Equals(d.Raw,d.Swatches[i],StringComparison.OrdinalIgnoreCase));
   }
   return;
  }
  if(d.Slider){
   int px=Limit((int)Math.Round(d.Value*(w-4)),0,w-4);
   int track=Math.Min(9,h/3),ty=y+h-track;
   Rect(g,face,x,y,w,h);
   Txt(g,d.Number,x,y,w,h-track,White,Mini,true);
   Rect(g,Bg,x,ty,w,track);
   if(d.Style!=null&&d.Style.StartsWith("slider_color_")){
    Color end=d.Style=="slider_color_red"?Color.Red:d.Style=="slider_color_green"?Color.Lime:d.Style=="slider_color_blue"?Color.Blue:Color.White;
    using(var brush=new LinearGradientBrush(new Rectangle(x,ty,w,track),Color.Black,end,0f)){
     if(d.Style=="slider_color_hue")brush.InterpolationColors=new ColorBlend{Colors=new[]{Color.Red,Color.Yellow,Color.Lime,Color.Cyan,Color.Blue,Color.Magenta,Color.Red},Positions=new[]{0f,1f/6,2f/6,.5f,4f/6,5f/6,1f}};
     g.FillRectangle(brush,x,ty,w,track);
    }
   }else Rect(g,Soft,x,ty,px+2,track);
   Rect(g,Bg,x+px-1,ty-3,6,track+4);Rect(g,hot?White:Mint,x+px,ty-2,4,track+2);
   return;
  }
  if(d.Style=="spinner"){
   Rect(g,face,x,y,w,h);
   Txt(g,"−",x,y,17,h,Mint,Bold,true);Txt(g,"+",x+w-17,y,17,h,Mint,Bold,true);
   Txt(g,d.Number,x+14,y,w-28,h,White,Mini,true);return;
  }
  if(d.Kind=="ParamChoice"||d.Textual){
   Rect(g,face,x,y,w,h);
   string label=d.Raw??"";
   if(d.Kind=="ParamFile")label=label.Split('/','\\').Last();
   Txt(g,label,x+4,y,w-23,h,White,Mini);
   Txt(g,d.Kind=="ParamChoice"?"▼":d.Kind=="ParamFile"?"…":"✎",x+w-19,y,19,h,Mint,Mini,true);return;
  }
  bool active=(d.Kind=="Clip"||d.Kind=="ParamBoolean")&&d.Value>.5;
  Rect(g,active?Mint:face,x,y,w,h);
  Txt(g,d.Badge??"Activer",x+2,y,w-4,h,active?Bg:White,Mini,true);
 }
 void DrawDial(Graphics g,Rectangle c,Dial d,bool hot,string alias){
  if(!d.Numeric||d.Slider||d.Style=="spinner"){DrawWidget(g,c,d,hot,alias);return;}
  if(!String.IsNullOrWhiteSpace(d.Effect)&&c.Height>=62){
   Txt(g,d.Effect,c.X+2,c.Y+1,c.Width-4,18,Mint,Mini,true);
   c.Y+=19;c.Height-=19;
  }
  if(c.Height<71||c.Width<50){
   int w=Math.Max(4,(int)((c.Width-8)*Math.Max(0,Math.Min(1,d.Value))));
   Rect(g,Tile,c.X+4,c.Bottom-6,c.Width-8,3);
   Rect(g,Mint,c.X+4,c.Bottom-6,w,3);
   Txt(g,c.Height<41?d.Number:alias??d.Name,c.X+2,c.Y,c.Width-4,c.Height<41?c.Height-5:20,White,Mini,true);
   if(c.Height>=41)Txt(g,d.Number,c.X,c.Y+18,c.Width,c.Height-24,Dim,Mini,true);
   return;
  }
  int radius=Limit(Math.Min((c.Width-18)/3,(c.Height-42)*2/5),11,65);
  int x=c.Left+c.Width/2,y=c.Top+(c.Height-35)/2;
  float v=(float)Math.Max(0,Math.Min(1,d.Value));
  float angle=132+276*v;
  bool blank=d.Slot==d.Name&&v==0&&!hot;
  using(var pen=new Pen(blank?Color.FromArgb(54,54,54):Color.FromArgb(53,91,79),radius*.32f)){
   pen.StartCap=pen.EndCap=LineCap.Round;
   g.DrawArc(pen,x-radius,y-radius,2*radius,2*radius,132,276);
   pen.Color=hot?White:Mint;
   if(v>.001)g.DrawArc(pen,x-radius,y-radius,2*radius,2*radius,132,276*v);
   pen.Color=blank?Color.FromArgb(65,65,65):hot?White:Soft;
   double a=angle*Math.PI/180;
   g.DrawLine(pen,x,y,x+(float)Math.Cos(a)*radius*.84f,y+(float)Math.Sin(a)*radius*.84f);
  }
  Txt(g,alias??d.Name,c.X+2,c.Bottom-38,c.Width-4,20,White,c.Width<100?Mini:Regular,true);
  Txt(g,d.Number,c.X,c.Bottom-18,c.Width,17,hot?Mint:Dim,Mini,true);
 }
 [Flags] enum Edge{None=0,Left=1,Right=2,Top=4,Bottom=8}
 Edge grip;
 Rectangle original,groupBox;
 int fixedColumns;
 List<int> horizontalTargets,verticalTargets;
 Point lastPointer;
 bool geometry=>task=="move"||task=="size";
 Edge Edges(Rectangle r,Point pt){
  if(r.Height==Bar)return Edge.None;
  int l=pt.X-r.Left,t=pt.Y-r.Top,b=r.Bottom-pt.Y,d=r.Right-pt.X;
  if(d<=21&&b<=21)return Edge.Right|Edge.Bottom;
  if(l<14&&b<=14)return Edge.Left|Edge.Bottom;
  if(l<11&&t<9)return Edge.Left|Edge.Top;
  if(d<=11&&t<9)return Edge.Right|Edge.Top;
  if(l<6)return Edge.Left;
  if(d<=6)return Edge.Right;
  if(t<5)return Edge.Top;
  if(b<=6)return Edge.Bottom;
  return Edge.None;
 }
 Cursor Pointer(Edge edge){
  switch(edge){
   case Edge.Left:case Edge.Right:return Cursors.SizeWE;
   case Edge.Top:case Edge.Bottom:return Cursors.SizeNS;
   case Edge.Left|Edge.Bottom:case Edge.Right|Edge.Top:return Cursors.SizeNESW;
   default:return Cursors.SizeNWSE;
  }
 }
 void Prepare(Rectangle r){
  original=r;fixedColumns=ColumnsFor(r);
  groupBox=r;
  if(task=="move")foreach(var id in origins.Keys)groupBox=Rectangle.Union(groupBox,BoundsOf(id));
  horizontalTargets=Targets(true);verticalTargets=Targets(false);
  lastPointer=start;SetTip("");
 }
 int Align(int value,int span,bool horizontal,bool size){
  int guide;
  int result=Snap(value,span,horizontal?horizontalTargets:verticalTargets,size,out guide);
  if(horizontal)guideX=guide;else guideY=guide;
  return result;
 }
 void TransformPanel(int dx,int dy){
  if(lastPointer==mouse)return;
  lastPointer=mouse;guideX=guideY=-1;
  if(task=="move"){
   int x=groupBox.Left,y=groupBox.Top;
   if(dx!=0)dx=Limit(Align(x+dx,groupBox.Width,true,false),-100000,100000)-x;
   if(dy!=0)dy=Limit(Align(y+dy,groupBox.Height,false,false),-100000,100000)-y;
   foreach(var kv in origins){frames[kv.Key].X=kv.Value.X+dx;frames[kv.Key].Y=kv.Value.Y+dy;}
  }else{
   var p=frames[key];int left=original.Left,right=original.Right,top=original.Top,bottom=original.Bottom;
   if(dx!=0){
    if((grip&Edge.Left)!=0)left=Limit(Align(left+dx,0,true,true),right-4096,right-MinW);
    if((grip&Edge.Right)!=0)right=Limit(Align(right+dx,0,true,true),left+MinW,left+4096);
   }
   if(dy!=0){
    if((grip&Edge.Top)!=0)top=Limit(Align(top+dy,0,false,true),bottom-4096,bottom-MinH);
    if((grip&Edge.Bottom)!=0)bottom=Limit(Align(bottom+dy,0,false,true),top+MinH,top+4096);
   }
   p.X=left;p.Y=top;p.W=right-left;p.H=bottom-top;
   if(guideX!=left&&guideX!=right)guideX=-1;
   if(guideY!=top&&guideY!=bottom)guideY=-1;
  }
  Invalidate();
 }
 // Keep the pixel content of each panel independent from its position.
 sealed class LayerImage:IDisposable {
  public Bitmap Image;
  public string Title,Group;
  public int Tint,Columns;
  public bool Paused,Folded,Reorder;
  public string[] LastText=new string[8];public int Count;
  public Dial[] Slots=new Dial[8];
  public double[] Values=new double[8];
  public void Dispose(){Image?.Dispose();}
 }
 readonly Dictionary<string,LayerImage> layers=new Dictionary<string,LayerImage>();
 Bitmap gridTile;
 TextureBrush dots;
 void Grid(Graphics g){
  if(dots==null){
   gridTile=new Bitmap(16,16);
   using(var dc=Graphics.FromImage(gridTile)){
    dc.Clear(BackColor);Rect(dc,Color.FromArgb(54,57,56),8,8,2,2);
   }
   dots=new TextureBrush(gridTile);
  }
  dots.ResetTransform();dots.TranslateTransform(-PanX%16,-offset%16);
  g.FillRectangle(dots,0,0,VW,VH);
 }
 protected override void Dispose(bool disposing){
  if(disposing){
   foreach(var c in layers.Values)c.Dispose();
   layers.Clear();dots?.Dispose();gridTile?.Dispose();tip.Dispose();refine.Dispose();
  }
  base.Dispose(disposing);
 }
 void DrawContents(Graphics g,Board b,Rectangle r,List<Dial> ds,int hotIndex,bool reorder){
  var frame=frames[b.Key];bool fold=app.Folded.Contains(b.Key);
  int x=r.X,y=r.Y,w=r.Width,h=r.Height;
  var tint=frame.Tint==0?Header:Color.FromArgb(frame.Tint);
  var fg=tint.R*.299+tint.G*.587+tint.B*.114>150?Bg:White;
  Rect(g,Color.FromArgb(26,26,26),x,y,w,h);
  Rect(g,tint,x,y,w,Bar);
  Txt(g,fold?"▶":"▼",x+5,y,23,Bar,fg,Mini,true);
  string title=b.Caption+"   /   "+app.PanelName(b.Key,b.Name);
  int groupWidth=frame.Group==null?0:Math.Min(133,w/3);
  Txt(g,title,x+32,y,w-100-groupWidth,Bar,fg,Bold);
  if(groupWidth>0){
   string name=(app.Muted.Contains(frame.Group)?"Ⅱ  ":"↔  ")+frame.Group;
   Txt(g,name,r.Right-groupWidth-67,y,groupWidth,Bar,fg,Mini,true);
  }
  using(var pen=new Pen(fg,1.6f)){
   g.DrawEllipse(pen,r.Right-54,y+10,13,13);
   using(var brush=new SolidBrush(fg))g.FillPie(brush,r.Right-54,y+10,13,13,90,180);
   g.DrawLine(pen,r.Right-22,y+12,r.Right-12,y+22);g.DrawLine(pen,r.Right-22,y+22,r.Right-12,y+12);
  }
  if(!fold){
   if(ds.Count==0)Txt(g,"Pipette   ·   Ajouter un paramètre",r.X,r.Y+Bar,r.Width,r.Height-Bar,Dim,Mini,true);
   for(int i=0;i<ds.Count;i++){
    var c=Cell(r,i);bool hot=hotIndex==i;
    if(hot)Rect(g,Line,c.X,c.Y,c.Width,c.Height);
    if(reorder)Rect(g,Soft,c.X+3,c.Y,c.Width-6,2);
    DrawDial(g,c,ds[i],hot,app.CommandLabel(b.Key,ds[i].Slot));
   }
   using(var pen=new Pen(Dim,1.5f))for(int d=7;d<=17;d+=5)g.DrawLine(pen,r.Right-d,r.Bottom-4,r.Right-4,r.Bottom-d);
  }
 }
 void PaintPanel(Graphics g,Board b,bool hover){
  var frame=frames[b.Key];var r=BoundsOf(b.Key);r.Offset(-PanX,-offset);
  if(r.Bottom<0||r.Y>VH||r.Left>VW||r.Right<0)return;
  bool sel=Selection.Contains(b.Key),fold=app.Folded.Contains(b.Key);
  bool reorder=app.Organize||task=="order"&&key==b.Key;
  int hot=hover&&!geometry?IndexOf(b,mouse):-1;
  if(task=="dial"&&b.Key==key)hot=dragIndex;
  var ds=app.Ordered(b);
  Rect(g,Color.FromArgb(12,12,12),r.X+2,r.Y+3,r.Width,r.Height);
  if((task=="size"&&key==b.Key)||r.Width*r.Height*Zoom*Zoom>2100000){
   DrawContents(g,b,r,ds,hot,reorder);
  }else{
   LayerImage c;
   if(!layers.TryGetValue(b.Key,out c))layers[b.Key]=c=new LayerImage();
   float scale=zooming&&c.Image!=null?(float)c.Image.Width/r.Width:Zoom;
   var desired=zooming&&c.Image!=null?c.Image.Size:new Size((int)Math.Ceiling(r.Width*scale),(int)Math.Ceiling(r.Height*scale));
   bool rebuild=c.Image==null||c.Image.Size!=desired;
   if(rebuild){
    c.Dispose();c.Image=new Bitmap(desired.Width,desired.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   }
   bool paused=frame.Group!=null&&app.Muted.Contains(frame.Group);
   int columns=ColumnsFor(r);
   rebuild|=c.Tint!=frame.Tint||c.Folded!=fold||c.Title!=app.PanelName(b.Key,b.Name)||c.Group!=frame.Group||
     c.Paused!=paused||c.Reorder!=reorder||c.Columns!=columns;
   if(c.Count!=ds.Count){rebuild=true;c.Count=ds.Count;}
   if(!fold)for(int i=0;i<ds.Count;i++){
    string paint=ds[i].PaintKey+"\n"+app.CommandLabel(b.Key,ds[i].Slot);
    if(c.LastText[i]!=paint){rebuild=true;c.LastText[i]=paint;}
    if(c.Slots[i]!=ds[i]||c.Values[i]!=ds[i].Value)rebuild=true;
    c.Slots[i]=ds[i];c.Values[i]=ds[i].Value;
   }
   if(rebuild){
    c.Tint=frame.Tint;c.Folded=fold;c.Title=app.PanelName(b.Key,b.Name);c.Group=frame.Group;
    c.Paused=paused;c.Reorder=reorder;c.Columns=columns;
    using(var dc=Graphics.FromImage(c.Image)){
     dc.SmoothingMode=SmoothingMode.AntiAlias;dc.ScaleTransform(scale,scale);
     Scaled=scale!=1;
     DrawContents(dc,b,new Rectangle(Point.Empty,r.Size),ds,-1,reorder);
    }
   }
   Scaled=Zoom!=1;
   if(Zoom==1&&c.Image.Size==r.Size)g.DrawImageUnscaled(c.Image,r.X,r.Y);
   else if(!zooming){
    var state=g.Save();
    g.ResetTransform();
    g.DrawImageUnscaled(c.Image,(int)Math.Round(r.X*Zoom),(int)Math.Round(r.Y*Zoom));
    g.Restore(state);
   }else g.DrawImage(c.Image,r);
   if(hot>=0&&!fold){
    var cell=Cell(r,hot);
    Rect(g,Line,cell.X,cell.Y,cell.Width,cell.Height);
    if(reorder)Rect(g,Soft,cell.X+3,cell.Y,cell.Width-6,2);
    DrawDial(g,cell,ds[hot],true,app.CommandLabel(b.Key,ds[hot].Slot));
   }
  }
  if(frame.Group!=null&&(app.Learning||frame.Group==app.ActiveBank)){
   int gw=Math.Min(133,r.Width/3),gx=r.Right-67-gw;
   bool listen=app.ListeningFor(frame.Group);
   var color=listen?Orange:frame.Group==app.ActiveBank?Mint:Tile;
   string label=listen?"ÉCOUTE":app.Learning?(app.SwitchFor(frame.Group)?.Label()??"+ Pad  "+frame.Group):"♪  "+frame.Group;
   Rect(g,color,gx,r.Y+4,gw,Bar-8);
   Txt(g,label,gx+2,r.Y+4,gw-4,Bar-8,color==Tile?White:Bg,Mini,true);
  }
  if(app.Learning&&!fold){
   for(int i=0;i<ds.Count;i++){
    var c=Cell(r,i);var m=app.Mapping(b.Key,ds[i].Slot);
    bool armed=app.Armed(b.Key,ds[i].Slot);
    Color color=armed?Orange:m==null?Tile:Mint;
    Rect(g,color,c.X+2,c.Bottom-18,c.Width-4,17);
    Txt(g,armed?"ÉCOUTE":m==null?"Affecter":m.Label(),c.X+3,c.Bottom-18,c.Width-6,18,armed||m!=null?Bg:White,Mini,true);
   }
  }
  using(var border=new Pen(sel?Mint:Color.FromArgb(65,65,65),sel?2:1))g.DrawRectangle(border,r.X,r.Y,r.Width-1,r.Height-1);
 }
 protected override void OnPaint(PaintEventArgs e){
  if(app==null)return;
  Place();var g=e.Graphics;
  var saved=g.Save();Scaled=Zoom!=1;
  try{
   g.ScaleTransform(Zoom,Zoom);
   if(app.Magnet||task=="select")Grid(g);
   if(Zoom!=1)g.InterpolationMode=InterpolationMode.Low;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   var list=app.VisibleBoards();var hovered=Busy?null:Hit(mouse);
   foreach(var b in list)PaintPanel(g,b,b==hovered);
   foreach(string id in layers.Keys.ToArray()){
    if(!frames.ContainsKey(id)||!app.Pins.Contains(id)||!BoundsOf(id).IntersectsWith(new Rectangle(PanX,offset,VW,VH))){
     layers[id].Dispose();layers.Remove(id);
    }
   }
   var mark=drop.IsEmpty?rubber:drop;
   if(!mark.IsEmpty){
    mark.Offset(-PanX,-offset);
    Rect(g,Color.FromArgb(42,Mint),mark.X,mark.Y,mark.Width,mark.Height);
    using(var pen=new Pen(Mint))g.DrawRectangle(pen,mark);
   }
   using(var pen=new Pen(Mint,1/Zoom){DashStyle=DashStyle.Dash}){
    if(guideX!=-1)g.DrawLine(pen,guideX-PanX,0,guideX-PanX,VH);
    if(guideY!=-1)g.DrawLine(pen,0,guideY-offset,VW,guideY-offset);
   }
  }finally{g.Restore(saved);Scaled=false;}
  if(app.Scene==null||app.VisibleBoards().Count==0){
   Txt(g,app.Scene==null?"Connexion à Resolume":"Glisse des dashboards depuis la liste",0,95,Width,36,White,Bold,true);
   Txt(g,app.Scene==null?"Active le serveur web dans les préférences d’Arena, puis vérifie le port.":"Ctrl + clic pour en choisir plusieurs   ·   Maj + clic pour sélectionner une plage",0,134,Width,26,Dim,Regular,true);
  }
  if(Zoom==1&&MaxScroll>0&&offset>=0&&offset<=MaxScroll)Rect(g,Dim,Width-5,offset*Height/CanvasBottom(),4,Math.Max(12,Height*Height/CanvasBottom()));
  if(geometry){
   var r=BoundsOf(key);
   string label=task=="size"?r.Width+" × "+r.Height+" px":"X "+r.X+"   Y "+r.Y;
   int x=Limit((int)((mouse.X-PanX)*Zoom)+17,0,Width-144),y=Limit((int)((mouse.Y-offset)*Zoom)+18,0,Height-31);
   Rect(g,Mint,x,y,140,27);Txt(g,label,x,y,140,27,Bg,Bold,true);
  }
 }
}













