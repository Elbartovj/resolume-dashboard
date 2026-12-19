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
     if((b.Caption+" "+b.Name).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)<0)continue;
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
    Txt(g,b.Name,61,y,Width-85,H,sel?Mint:White,Mini);
   }else{
    Txt(g,b.Key=="main"?"◆":folded.Contains(b.Key)?"▶":"▼",5,y,23,H,group||sel?Mint:Dim,Mini,true);
    int left=b.Parent==null?32:44;
    Txt(g,b.Key=="main"?"Composition":b.Name,left,y,Width-left-24,H,sel||group?Mint:White,Bold);
   }
   if(i==hover||sel)for(int a=0;a<2;a++)for(int j=0;j<3;j++)Rect(g,Dim,Width-18+a*4,y+10+j*4,2,2);
  }
  if(Rows.Count*H>Height)Rect(g,Dim,Width-3,offset*Height/(Rows.Count*H),3,Math.Max(12,Height*Height/(Rows.Count*H)));
 }
}
class Surface:Control{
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
 public void Exact(string id){
  if(!frames.ContainsKey(id))return;
  var frame=frames[id];
  using(var f=new Form{Text="Taille du panneau à 100 %",BackColor=Header,ForeColor=White,Font=Regular,FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(342,131),StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   Func<string,int,int,int,NumericUpDown> field=(name,left,v,min)=>{
    var label=new Label{Text=name+" (px)",ForeColor=Dim};label.SetBounds(left,12,145,22);
    var n=new NumericUpDown{Minimum=min,Maximum=4096,Value=Limit(v,min,4096),BackColor=Tile,ForeColor=White};
    n.SetBounds(left,39,144,27);f.Controls.Add(label);f.Controls.Add(n);return n;
   };
   var w=field("Largeur",16,frame.W,MinW);var h=field("Hauteur",181,frame.H,MinH);
   var ok=new Button{Text="Appliquer",FlatStyle=FlatStyle.Flat,BackColor=Mint,ForeColor=Bg,DialogResult=DialogResult.OK};
   ok.SetBounds(217,85,108,30);f.Controls.Add(ok);f.AcceptButton=ok;
   var no=new Button{Text="Annuler",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
   no.SetBounds(99,85,108,30);f.Controls.Add(no);f.CancelButton=no;
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   if(!frames.ContainsKey(id)||frames[id]!=frame)return;
   foreach(var k in Selection.Where(frames.ContainsKey)){frames[k].W=(int)w.Value;frames[k].H=(int)h.Value;app.Folded.Remove(k);}
   Invalidate();
  }
 }

 string task="",key;
 Point start,mouse;
 Rectangle rubber,drop;
 Dictionary<string,PanelState> origins;
 HashSet<string> prior;
 Dial dial;double initial;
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
  m.Items.Add("Taille de la sélection…",null,(s,e)=>{if(Selection.Count>0)Exact(Selection.First());}).Enabled=Selection.Count>0;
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
  if(Selection.Count<2){app.Notice("Sélectionne au moins deux panneaux pour les grouper.");return;}
  int n=1;
  while(frames.Values.Any(f=>f.Group=="Groupe "+n))n++;
  string name="Groupe "+n;app.Muted.Remove(name);
  Bind(Selection,name);
 }
 public void CreateGroup(){
  Place();if(Selection.Count<2){app.Notice("Sélectionne au moins deux panneaux avec Ctrl + clic ou un rectangle.");return;}
  var keys=Selection.ToList();var name=app.AskGroup();
  if(String.IsNullOrEmpty(name)||keys.Any(k=>!frames.ContainsKey(k)))return;
  if(frames.Values.Any(p=>p.Group==name)){app.Notice("Ce nom existe déjà. Utilise Groupes pour ajouter les panneaux.");return;}
  Bind(keys,name);app.Muted.Remove(name);
 }
 public void Bind(IEnumerable<string> keys,string group){
  foreach(string k in keys)frames[k].Group=group;
  app.Notice(group==null?"Panneaux dissociés.":group+"    /    Contrôle commun par numéro de Link.");Invalidate();
 }
 public void Groups(Control anchor){
  Place();var m=MenuBox();
  m.Items.Add("Créer avec la sélection    Ctrl + G",null,(s,e)=>CreateGroup()).Enabled=Selection.Count>=2;
  m.Items.Add("Dissocier la sélection",null,(s,e)=>Bind(Selection,null)).Enabled=Selection.Any(k=>frames[k].Group!=null);
  foreach(var name in frames.Values.Select(f=>f.Group).Where(g=>g!=null).Distinct().OrderBy(g=>g)){
   var root=new ToolStripMenuItem((app.Muted.Contains(name)?"Pause   ·   ":"")+name.Replace("&","&&")+"   ("+Members(name).Length+")");
   root.DropDownItems.Add("Sélectionner les membres",null,(s,e)=>{Selection=new HashSet<string>(Members(name));app.RefreshBoards();});
   root.DropDownItems.Add("Ajouter la sélection",null,(s,e)=>Bind(Selection,name)).Enabled=Selection.Count>0;
   root.DropDownItems.Add(app.Muted.Contains(name)?"Réactiver le lien":"Suspendre le lien",null,(s,e)=>{if(!app.Muted.Add(name))app.Muted.Remove(name);Invalidate();});
   root.DropDownItems.Add("Dissoudre le groupe",null,(s,e)=>{foreach(var p in frames.Values)if(p.Group==name)p.Group=null;app.Muted.Remove(name);Invalidate();});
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
  });m.Show(this,at);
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
  if((ModifierKeys&(Keys.Control|Keys.Shift))==(Keys.Control|Keys.Shift)){
   var b=Hit(World(e.Location));if(b==null)return;
   if(!Selection.Contains(b.Key))SelectOnly(b.Key);
   ScalePanels(Math.Pow(1.1,e.Delta/120.0));app.SelectionChanged();
  }else if((ModifierKeys&Keys.Control)!=0)ZoomBy(Math.Pow(1.15,e.Delta/120.0),e.Location);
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
   Selection=new HashSet<string>(prior);task="select";Capture=true;app.RefreshBoards();return;
  }
  key=b.Key;var r=BoundsOf(key);
  if(ctrl){
   if(!Selection.Add(key))Selection.Remove(key);app.RefreshBoards();return;
  }
  if(!Selection.Contains(key))SelectOnly(key);
  app.Raise(key);
  int right=r.Right-start.X;
  grip=Edges(r,start);
  if(grip!=Edge.None){
   task="size";Cursor=Pointer(grip);
  }else if(start.Y<r.Top+Bar){
   if(e.Clicks==2&&right>66&&start.X-r.X>=30){Exact(key);return;}
   if(right<=32){CloseSelection();return;}
   if(right<=66||e.Button==MouseButtons.Right){Palette(e.Location);return;}
   if(start.X-r.X<30){if(!app.Folded.Add(key))app.Folded.Remove(key);Invalidate();return;}
   task="move";origins=Selection.ToDictionary(k=>k,k=>{
    var p=frames[k].Copy();var rect=BoundsOf(k);p.X=rect.X;p.Y=rect.Y;return p;});
  }else{
   dragIndex=IndexOf(b,start);if(dragIndex<0)return;
   if(app.Learning){app.Arm(b,app.Ordered(b)[dragIndex],e.Button==MouseButtons.Right);return;}
   if(app.Organize||e.Button==MouseButtons.Right)task="order";
   else if(app.Online){task="dial";dial=app.Ordered(b)[dragIndex];initial=dial.Value;}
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
   rubber=new Rectangle(Math.Min(mouse.X,start.X),Math.Min(mouse.Y,start.Y),Math.Abs(dx),Math.Abs(dy));
   Selection=new HashSet<string>(prior);
   foreach(string k in KeysOnScreen())if(BoundsOf(k).IntersectsWith(rubber))Selection.Add(k);
   app.SelectionChanged();
  }else if(task=="dial"){
   app.Adjust(app.Scene.All[key],dial,initial+(dx-dy)*Zoom/((ModifierKeys&Keys.Shift)!=0?1200.0:160));return;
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
     else{Cursor=Cursors.SizeAll;text="Glisser pour déplacer   ·   Double-clic pour la taille exacte";}
    }
    else{
     int i=IndexOf(b,mouse);if(i>=0){var d=app.Ordered(b)[i];text=d.Name+"   /   "+d.Slot;Cursor=app.Learning?Cursors.Hand:app.Organize?Cursors.SizeWE:Cursors.SizeNS;}
    }
   }
   if(help==text&&previousHover==b)return;previousHover=b;SetTip(text);
  }
  Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(task=="order"){
   var b=app.Scene.All[key];int i=IndexOf(b,World(e.Location));
   if(i>=0){
    var order=app.Ordered(b).Select(d=>d.Slot).ToList();string slot=order[dragIndex];
    order.RemoveAt(dragIndex);order.Insert(i,slot);app.Order[key]=order;
   }
  }
  CancelDrag();
 }
 void DrawDial(Graphics g,Rectangle c,Dial d,bool hot){
  if(c.Height<71||c.Width<50){
   int w=Math.Max(4,(int)((c.Width-8)*Math.Max(0,Math.Min(1,d.Value))));
   Rect(g,Tile,c.X+4,c.Bottom-6,c.Width-8,3);
   Rect(g,Mint,c.X+4,c.Bottom-6,w,3);
   Txt(g,c.Height<41?(d.Value*100).ToString("0")+"%":d.Name,c.X+2,c.Y,c.Width-4,c.Height<41?c.Height-5:20,White,Mini,true);
   if(c.Height>=41)Txt(g,(d.Value*100).ToString("0")+"%",c.X,c.Y+18,c.Width,c.Height-24,Dim,Mini,true);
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
  Txt(g,d.Name,c.X+2,c.Bottom-38,c.Width-4,20,White,c.Width<100?Mini:Regular,true);
  Txt(g,(d.Value*100).ToString("0.#")+" %",c.X,c.Bottom-18,c.Width,17,hot?Mint:Dim,Mini,true);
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
  string title=b.Caption+"   /   "+b.Name;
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
   for(int i=0;i<ds.Count;i++){
    var c=Cell(r,i);bool hot=hotIndex==i;
    if(hot)Rect(g,Line,c.X,c.Y,c.Width,c.Height);
    if(reorder)Rect(g,Soft,c.X+3,c.Y,c.Width-6,2);
    DrawDial(g,c,ds[i],hot);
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
   rebuild|=c.Tint!=frame.Tint||c.Folded!=fold||c.Title!=b.Name||c.Group!=frame.Group||
     c.Paused!=paused||c.Reorder!=reorder||c.Columns!=columns;
   if(!fold)for(int i=0;i<ds.Count;i++){
    if(c.Slots[i]!=ds[i]||c.Values[i]!=ds[i].Value)rebuild=true;
    c.Slots[i]=ds[i];c.Values[i]=ds[i].Value;
   }
   if(rebuild){
    c.Tint=frame.Tint;c.Folded=fold;c.Title=b.Name;c.Group=frame.Group;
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
    DrawDial(g,cell,ds[hot],true);
   }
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





