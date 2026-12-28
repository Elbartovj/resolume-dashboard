using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using static Theme;
using J=System.Collections.Generic.Dictionary<string,object>;

partial class App {
 PreviewWall wall;bool closingWall;
 public int ArenaPort=>actualPort;
 void OpenWall(){
  if(wall==null||wall.IsDisposed){
   wall=new PreviewWall(this);
   wall.FormClosed+=(s,e)=>{wall=null;if(!Disposing&&!IsDisposed&&!closingWall){tools.ReopenWall=false;Sync();}};
   Sync();
  }
  if(wall.WindowState==FormWindowState.Minimized)wall.WindowState=FormWindowState.Normal;
  wall.Show();tools.ReopenWall=true;wall.Activate();
 }
}
class LocalFrame:Feed {
 const int Length=512*288*4;
 MemoryMappedFile file;
 MemoryMappedViewAccessor view;
 [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")]
 static extern void CopyPixels(IntPtr dest,IntPtr src,UIntPtr length);
 IntPtr pixels;
 int last;
 Bitmap staging=new Bitmap(512,288,PixelFormat.Format32bppPArgb);
 public LocalFrame(int id){
  frame=new Bitmap(512,288,PixelFormat.Format32bppPArgb);
  file=MemoryMappedFile.CreateOrOpen(@"Local\DashViewV1_"+id,64+Length);
  view=file.CreateViewAccessor();pixels=IntPtr.Add(view.SafeMemoryMappedViewHandle.DangerousGetHandle(),64);
 }
 // The plugin reads the requested interval, in milliseconds, from the header.
 public override bool Read(int period){
  fresh=false;int now=Environment.TickCount;view.Write(20,period);view.Write(4,now);
  int seq=view.ReadInt32(0);
  if(seq==0||unchecked((uint)(now-view.ReadInt32(8)))>1400)return false;if((seq&1)!=0)return last!=0;
  if(seq!=last){
   int w=view.ReadInt32(12),h=view.ReadInt32(16);
   var d=staging.LockBits(new Rectangle(0,0,512,288),ImageLockMode.WriteOnly,frame.PixelFormat);
   try{CopyPixels(d.Scan0,pixels,(UIntPtr)Length);}finally{staging.UnlockBits(d);}
   System.Threading.Thread.MemoryBarrier();
   if(view.ReadInt32(0)!=seq)return last!=0;
   if(w>0&&h>0)aspect=(float)w/h;
   var old=frame;frame=staging;staging=old;fresh=true;
   last=seq;
  }
  return true;
 }
 public override void Dispose(){view.Dispose();file.Dispose();frame.Dispose();staging.Dispose();}
}
class Pane {
 public int source,shape;
 public string key,title;
 [NonSerialized] internal string requested; public bool follow;
 public float x=800,y=450,w=640,h=360,angle;
 public bool mx,my,stretch,fill;
 public float zoom=1,panU,panV;
 // Hidden margins in units of the visible frame, independent of the video zoom.
 public float cutL,cutR,cutT,cutB;
 float FullW=>w*(1+cutL+cutR);
 float FullH=>h*(1+cutT+cutB);
 float ShiftX=>w*(cutR-cutL)*.5f*(mx?-1:1);
 float ShiftY=>h*(cutB-cutT)*.5f*(my?-1:1);
 public void CropFrom(Pane o,int hx,int hy,float dx,float dy){
  float l=o.w*o.cutL,r=o.w*o.cutR,t=o.h*o.cutT,b=o.h*o.cutB;
  float dw=hx==0?0:Math.Min(hx<0?l:r,Math.Max(Math.Min(12,o.w)-o.w,hx*dx));
  float dh=hy==0?0:Math.Min(hy<0?t:b,Math.Max(Math.Min(12,o.h)-o.h,hy*dy));
  w=o.w+dw;h=o.h+dh;
  cutL=(l-(hx<0?dw:0))/w;cutR=(r-(hx>0?dw:0))/w;
  cutT=(t-(hy<0?dh:0))/h;cutB=(b-(hy>0?dh:0))/h;
  var center=new[]{new PointF(hx*dw/2,hy*dh/2)};
  using(var m=o.Transform())m.TransformPoints(center);
  x=center[0].X;y=center[0].Y;
 }
 public void Uncrop(){
  var center=new[]{new PointF(w*(cutR-cutL)/2,h*(cutB-cutT)/2)};
  using(var m=Transform())m.TransformPoints(center);
  x=center[0].X;y=center[0].Y;w=FullW;h=FullH;cutL=cutR=cutT=cutB=0;
 }
 public void CenterImage(){zoom=1;panU=panV=0;}
 public SizeF ImageSize(float ratio){
  float w=FullW,h=FullH;
  if(stretch)return new SizeF(w,h);
  float width=fill?Math.Max(w,h*ratio):Math.Min(w,h*ratio);
  return new SizeF(width,width/ratio);
 }
 public RectangleF ImageRect(float ratio){
  var size=ImageSize(ratio);float width=size.Width*zoom,height=size.Height*zoom;
  float dx=Math.Max(0,(width-FullW)/2),dy=Math.Max(0,(height-FullH)/2);
  return new RectangleF(ShiftX-width/2+Math.Min(dx,Math.Max(-dx,panU*width)),ShiftY-height/2+Math.Min(dy,Math.Max(-dy,panV*height)),width,height);
 }
 public void SetOffset(float ratio,float x,float y){
  var size=ImageSize(ratio);float width=size.Width*zoom,height=size.Height*zoom;
  float dx=Math.Max(0,(width-FullW)/2),dy=Math.Max(0,(height-FullH)/2);
  x-=ShiftX;y-=ShiftY;
  panU=Math.Min(dx,Math.Max(-dx,x))/width;panV=Math.Min(dy,Math.Max(-dy,y))/height;
 }
 public void ZoomAt(float ratio,PointF world,int delta){
  var q=Local(world);var r=ImageRect(ratio);
  float old=zoom;zoom=Math.Max(1f,Math.Min(16f,zoom*(float)Math.Pow(1.15,delta/120f)));
  if(zoom<=1.00001f){CenterImage();return;}
  float k=zoom/old;
  SetOffset(ratio,k*(r.X+r.Width/2)+(1-k)*(mx?-q.X:q.X),k*(r.Y+r.Height/2)+(1-k)*(my?-q.Y:q.Y));
 }

 public float[] points={-.46f,-.46f,0,-.46f,.46f,-.46f,.46f,0,.46f,.46f,0,.46f,-.46f,.46f,-.46f,0};
 public PointF Node(int i)=>new PointF(points[2*i]*w,points[2*i+1]*h);
 public Pane Copy(){var p=(Pane)MemberwiseClone();p.points=(float[])points.Clone();return p;}
 public Matrix Transform(){
  var m=new Matrix();m.Translate(x,y);m.Rotate(angle);return m;
 }
 public PointF Local(PointF p){
  using(var m=Transform()){m.Invert();var pts=new[]{p};m.TransformPoints(pts);return pts[0];}
 }
 public GraphicsPath Mask(){
  var path=new GraphicsPath();
  var r=new RectangleF(-w/2,-h/2,w,h);
  if(shape==1)path.AddEllipse(r);
  else if(shape==2)path.AddPolygon(new[]{new PointF(0,-h/2),new PointF(w/2,0),new PointF(0,h/2),new PointF(-w/2,0)});
  else if(shape==3)path.AddPolygon(new[]{new PointF(-w*.32f,-h/2),new PointF(w*.32f,-h/2),new PointF(w/2,h/2),new PointF(-w/2,h/2)});
  else if(shape==4)path.AddPolygon(new[]{new PointF(0,-h/2),new PointF(w/2,h/2),new PointF(-w/2,h/2)});
  else if(shape==5)path.AddPolygon(Enumerable.Range(0,8).Select(Node).ToArray());
  else path.AddRectangle(r);
  return path;
 }
}
class WallState {
 public List<Pane> panes=new List<Pane>();
 public int left,top,width,height;
 public float spaceW=1600,spaceH=900,unit,viewZoom=1,vx,vy;
}
class PreviewWall:PanelWindow {
 internal WindowTools tools;
 internal void ExitFull(){if(full)Fullscreen();}
 App app;
 WallState state=new WallState();
 List<Pane> panes=>state.panes;
 Pane selected;
 Timer tick=new Timer{Interval=10};
 int lastRedraw;Scene prevScene;
 Dictionary<int,Feed> feeds=new Dictionary<int,Feed>();
 // Spout senders use numbers after the 97 channels of Dash Preview.
 const int SpoutSource=-10,SpoutBase=1000;
 readonly List<string> senders=new List<string>();
 int SenderId(string name){int i=senders.IndexOf(name);if(i<0){i=senders.Count;senders.Add(name);}return SpoutBase+i;}
 HashSet<int> live=new HashSet<int>();
 bool ending,clean,full,changed,readOnly,cropping;
 int saveAt;
 readonly System.Threading.SemaphoreSlim router=new System.Threading.SemaphoreSlim(1);
 readonly Dictionary<string,string> status=new Dictionary<string,string>();
 readonly Dictionary<string,int> linked=new Dictionary<string,int>();
 long identity;
 bool autoFollow;
 string file;int node=-1;
 Panel bar=new Panel{BackColor=Header};
 Label footer=new Label{ForeColor=Dim,TextAlign=ContentAlignment.MiddleLeft,BackColor=Header};
 string[] shapes={"Rectangle","Ellipse","Losange","Trapèze","Triangle","Libre · 8 points"};
 float scale,ox,oy;
 float spaceW=>state.spaceW;float spaceH=>state.spaceH;
 Rectangle canvas;
 Button Tool(string name,int x,int width,Action run){
  var b=new Button{Text=name,Font=Mini,BackColor=Tile,ForeColor=White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;b.SetBounds(x,7,width,32);bar.Controls.Add(b);b.Click+=(s,e)=>run();return b;
 }
 public PreviewWall(App owner){
  app=owner;Text="Dashboard    /    Matrice de previews";Icon=app.Icon;BackColor=Color.FromArgb(17,18,19);Font=Regular;
  DoubleBuffered=true;KeyPreview=true;AutoScaleMode=AutoScaleMode.None;MinimumSize=new Size(390,300);ClientSize=new Size(1220,740);
  StartPosition=FormStartPosition.CenterScreen;
  file=Path.Combine(Path.GetDirectoryName(Library.FileName),"previews.json");
  try{
   if(File.Exists(file)){
    state=Json.Codec().Deserialize<WallState>(File.ReadAllText(file));
    if(state==null||panes==null||panes.Any(p=>p==null||p.points==null||p.points.Length!=16||p.w<1||p.h<1||p.shape<0||p.shape>=shapes.Length))throw new InvalidDataException();
    var r=new Rectangle(state.left,state.top,state.width,state.height);
    if(r.Width>=390&&r.Height>=300&&Screen.AllScreens.Any(s=>s.WorkingArea.IntersectsWith(new Rectangle(r.X,r.Y,100,35)))){StartPosition=FormStartPosition.Manual;Bounds=r;}
   }else{
    panes.Add(new Pane{source=0,x=800,y=450,w=1180,h=570});
   }
  }catch{state=new WallState();readOnly=true;}
  foreach(var p in panes){if(p.source==-2)p.source=0;if(p.source==-1)p.source=-3;}
  identity=app.Scene?.Identity??0;autoFollow=panes.Any(p=>p.follow);selected=panes.FirstOrDefault();
  Controls.Add(bar);Controls.Add(footer);
  Tool("+ Écran",8,80,()=>Sources(true,new Point(8,45))).ForeColor=Mint;
  Tool("Source ▾",92,85,()=>Sources(selected==null,new Point(92,45)));
  Tool("Ajuster",181,66,FitSource);
  Tool("Forme ▾",251,78,()=>Shapes(new Point(251,45)));
  Tool("↻ 90°",333,62,()=>Edit(p=>p.angle=(p.angle+90)%360));
  Tool("Miroir H",399,74,()=>Edit(p=>p.mx=!p.mx));
  Tool("Miroir V",477,74,()=>Edit(p=>p.my=!p.my));
  Tool("Dupliquer",555,86,Duplicate);
  Tool("Grille",645,56,Grid);
  var refresh=Tool("Actualiser",705,86,()=>Choose(selected));refresh.ForeColor=Mint;
  var fs=Tool("F11",813,42,Fullscreen);
  Tool("Tuto",0,54,()=>Tutorial.Open(this)).ForeColor=Mint;
  refresh.AccessibleName="Actualiser";
  footer.Font=Mini;tools=new WindowTools(this,app.Testing,app.Duo,()=>full);tools.Drag(bar);tools.Drag(footer);
  Resize+=(s,e)=>LayoutWall();LayoutWall();
  if(app.Online&&app.Scene!=null)LoadComposition(app.Profile);
  tick.Tick+=(s,e)=>RefreshVideo();tick.Start();
  FormClosed+=(s,e)=>{ending=true;tick.Stop();tick.Dispose();Save();foreach(var f in feeds.Values)f.Dispose();};
 }
 void LayoutWall(){
  if(WindowState==FormWindowState.Minimized||ClientSize.Width<=0||ClientSize.Height<=76)return;
  SuspendLayout();
  int tx=8,ty=9;
  foreach(Control c in bar.Controls){
   if(tx+c.Width>ClientSize.Width-8){tx=8;ty+=36;}
   c.Location=new Point(tx,ty);tx+=c.Width+4;
  }
  int top=clean?0:ty+37,bottom=clean?0:30;
  bar.Visible=footer.Visible=!clean;bar.SetBounds(0,0,ClientSize.Width,top);footer.SetBounds(341,ClientSize.Height-bottom,Math.Max(0,ClientSize.Width-348),bottom);tools.Layout(clean);ResumeLayout(false);
  if(WindowState==FormWindowState.Minimized||ClientSize.Width<=0||ClientSize.Height<=top+bottom)return;
  canvas=new Rectangle(0,top,ClientSize.Width,ClientSize.Height-top-bottom);
  // Legacy files used a different virtual canvas size for each window.
  // Freeze its display scale once. Only the viewport changes on resize.
  if(!(state.unit>0)){
   state.unit=state.width>0&&spaceW>0?state.width/spaceW:Math.Min(canvas.Width/1600f,canvas.Height/900f);
   state.unit=Limit(state.unit,.1f,8f);
  }
  UpdateView();
 }
 void UpdateView(){
  state.viewZoom=Limit(state.viewZoom,.05f,6f);
  scale=state.unit*state.viewZoom;
  ox=canvas.X-state.vx*scale;oy=canvas.Y-state.vy*scale;
  state.spaceW=canvas.Width/scale;state.spaceH=canvas.Height/scale;
  Change();
 }
 void ZoomView(Point cursor,int delta){
  var anchor=World(cursor);
  state.viewZoom=Limit(state.viewZoom*(float)Math.Pow(1.09,delta/120f),.05f,6f);
  float k=state.unit*state.viewZoom;
  state.vx=anchor.X-(cursor.X-canvas.X)/k;
  state.vy=anchor.Y-(cursor.Y-canvas.Y)/k;
  UpdateView();
 }
 void FrameAll(){
  if(panes.Count==0){ResetView();return;}
  RectangleF bounds=RectangleF.Empty;
  foreach(var p in panes){
   using(var m=p.Transform())using(var path=p.Mask()){
    var box=path.GetBounds(m);bounds=bounds.IsEmpty?box:RectangleF.Union(bounds,box);
   }
  }
  state.viewZoom=Limit(Math.Min((canvas.Width-48)/Math.Max(1f,bounds.Width),(canvas.Height-88)/Math.Max(1f,bounds.Height))/state.unit,.05f,6f);
  float k=state.viewZoom*state.unit;
  state.vx=bounds.X+bounds.Width/2-canvas.Width/(2*k);
  state.vy=bounds.Y+bounds.Height/2-(canvas.Height/2+12)/k;
  UpdateView();
 }
 void ResetView(){state.viewZoom=1;state.vx=state.vy=0;UpdateView();}
 void Change(){changed=true;saveAt=Environment.TickCount;Invalidate();}
 string wallName;
 internal void LoadComposition(string name){
  if(app.Testing||string.IsNullOrWhiteSpace(name)||wallName==name||ending)return;
  if(wallName!=null)Save();
  wallName=name;file=Path.Combine(Sessions.Folder(name),"previews.json");
  readOnly=false;linked.Clear();status.Clear();restored=-1;
  try{
   if(File.Exists(file)){
    var loaded=Json.Codec().Deserialize<WallState>(File.ReadAllText(file));
    if(loaded==null||loaded.panes==null||loaded.panes.Any(p=>p==null||p.points==null||p.points.Length!=16||p.w<1||p.h<1||p.shape<0||p.shape>=shapes.Length))throw new InvalidDataException();
    state=loaded;
   }else{
    state=new WallState();state.panes.Add(new Pane{source=0,x=800,y=450,w=1180,h=570});
   }
  }catch{readOnly=true;state=new WallState();}
  selected=panes.FirstOrDefault();autoFollow=panes.Any(p=>p.follow);LayoutWall();
 }
 void Save(){
  if(readOnly||app.Testing||wallName==null)return;
  try{
   if(!full&&WindowState==FormWindowState.Normal){state.left=Left;state.top=Top;state.width=Width;state.height=Height;}
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   var tmp=file+"."+Guid.NewGuid().ToString("N");File.WriteAllText(tmp,Json.Codec().Serialize(state));
   if(File.Exists(file))File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);
   changed=false;
  }catch{readOnly=true;}
 }
 Board Target(Pane p){
  if(p==null||p.source==SpoutSource||!app.Online||app.Scene==null)return null;
  if(p.source==-3||p.source==-4)return app.Scene.List.FirstOrDefault(t=>t.Selected&&t.Kind==(p.source==-3?"Layer":"Groupe"));
  Board b;
  if(!string.IsNullOrEmpty(p.key))return app.Scene.All.TryGetValue(p.key,out b)?b:null;
  b=app.Scene.List.FirstOrDefault(t=>t.Kind==(p.source==0?"Composition":p.source>64?"Groupe":"Layer")&&t.Row==(p.source>64?p.source-64:p.source));
  if(b!=null){p.key=b.Key;p.title=LabelFor(b);}
  return b;
 }
 int Resolve(Pane p){
  if(p!=null&&p.source==SpoutSource)return string.IsNullOrEmpty(p.key)?-1:SenderId(p.key);
  Board b=Target(p);int n;
  return b==null?-1:linked.TryGetValue(b.Key,out n)?n:b.PreviewChannel;
 }
 string LabelFor(Board b){
  if(b.Kind=="Composition")return "Composition";
  if(b.Kind=="Groupe")return b.Name;
  string title="Layer "+b.Row;return title==b.Name?title:title+"  ·  "+b.Name;
 }
 string Caption(Pane p){
  if(p.source==SpoutSource)return "Screen  ·  "+(p.title??"Spout");
  Board b=Target(p);
  string prefix=p.source==-3?"Layer sélectionné":p.source==-4?"Groupe sélectionné":"";
  if(b==null)return prefix!=""?prefix:p.title??(p.source==0?"Composition":"Source indisponible");
  return (prefix!=""?prefix+"  /  ":"")+LabelFor(b);
 }
 string MessageFor(Pane p){
  if(p.source==SpoutSource){
   Feed f;if(feeds.TryGetValue(Resolve(p),out f)&&f.Problem!=null)return f.Problem;
   return "Aucune image Spout\nDans l’Advanced Output, règle ce screen sur Spout";
  }
  if(!app.Online)return "Arena hors ligne";
  Board b=Target(p);if(b==null)return "Source indisponible";
  string text;if(status.TryGetValue(b.Key,out text))return text;
  if(Resolve(p)<0)return "Clique pour connecter";
  if(b.Kind=="Layer"&&!app.Scene.List.Any(c=>c.Parent==b.Key&&c.Kind=="Clip"&&c.Playing))return "Aucun clip actif";
  return "En attente de vidéo";
 }
 // The shared preview is downsampled to 512 x 288. Its pixel aspect
 // comes from the original source dimensions, not the staging bitmap.
 internal static Rectangle ContentBounds(Bitmap image){
  int w=image.Width,h=image.Height;
  var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
  try{
   var row=new int[w];
   int l=w,t=h,r=-1,b=-1,al=w,at=h,ar=-1,ab=-1;
   for(int y=0;y<h;y++){
    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,w);
    for(int x=0;x<w;x++){
     int px=row[x];if(((uint)px>>24)<6)continue;
     al=Math.Min(al,x);ar=Math.Max(ar,x);at=Math.Min(at,y);ab=y;
     if((px&0x00fcfcfc)==0)continue;
     l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=y;
    }
   }
   if(ar<0)return Rectangle.Empty;
   if(al>0||at>0||ar<w-1||ab<h-1)return Rectangle.FromLTRB(al,at,ar+1,ab+1);
   return r<0?Rectangle.Empty:Rectangle.FromLTRB(l,t,r+1,b+1);
  }finally{image.UnlockBits(data);}
 }
 internal static bool FitContent(Pane p,Bitmap image,float aspect){
  var box=ContentBounds(image);
  if(box.IsEmpty||aspect<=0)return false;
  float ratio=aspect*box.Width*image.Height/(box.Height*image.Width);
  float width=Math.Min(p.w,p.h*ratio);
  p.w=width;p.h=width/ratio;
  p.cutL=(p.mx?image.Width-box.Right:box.Left)/(float)box.Width;
  p.cutR=(p.mx?box.Left:image.Width-box.Right)/(float)box.Width;
  p.cutT=(p.my?image.Height-box.Bottom:box.Top)/(float)box.Height;
  p.cutB=(p.my?box.Top:image.Height-box.Bottom)/(float)box.Height;
  p.CenterImage();p.stretch=p.fill=false;
  return true;
 }
 void FitSource(){
  if(selected==null){FitNotice("Sélectionne une preview à ajuster.");return;}
  int n=Resolve(selected);
  if(!live.Contains(n)){FitNotice("La source ne fournit pas encore d’image.");return;}
  if(!FitContent(selected,feeds[n].frame,feeds[n].aspect)){FitNotice("Image vide ou noire, cadrage conservé.");return;}
  Change();
 }
 string fitMessage;int fitTime;
 void FitNotice(string text){fitMessage=text;fitTime=Environment.TickCount;footer.Text=text;}
 void RefreshVideo(){
  if(ending)return;if(changed&&Environment.TickCount-saveAt>600)Save();
  if(WindowState==FormWindowState.Minimized)return;
  if(!app.Testing&&wallName==null)return;
  if(app.Online&&app.Scene!=null&&identity!=app.Scene.Identity){
   identity=app.Scene.Identity;linked.Clear();status.Clear();autoFollow=panes.Any(p=>p.follow);
   foreach(var p in panes)p.requested=null;
  }
  if(app.Online&&app.Scene!=null&&restored!=identity)RestoreChannels(identity);
  if(autoFollow)foreach(var p in panes.Where(t=>(t.source==-3||t.source==-4)&&t.follow)){
   var b=Target(p);if(b!=null&&b.Key!=p.requested)Choose(p);
  }
  var ids=panes.Select(Resolve).Where(i=>i>=0).Distinct().ToList();
  // Only the previews in view cost a transfer, within a shared budget.
  var shown=new HashSet<int>(panes.Where(p=>ScreenBounds(p).IntersectsWith(canvas)).Select(Resolve));
  int period=1000/Math.Max(15,Math.Min(30,240/Math.Max(1,shown.Count(i=>i>=0))));
  var updated=new HashSet<int>();
  bool redraw=prevScene!=app.Scene||unchecked((uint)(Environment.TickCount-lastRedraw))>500;
  prevScene=app.Scene;
  foreach(int i in feeds.Keys.Except(ids).ToArray()){feeds[i].Dispose();feeds.Remove(i);live.Remove(i);redraw=true;}
  foreach(int i in ids)try{
   if(!feeds.ContainsKey(i))feeds[i]=i>=SpoutBase?(Feed)new SpoutFrame(senders[i-SpoutBase]):new DashFrame(i);
   if(!shown.Contains(i))continue;
   feeds[i].Want=(int)panes.Where(p=>Resolve(p)==i).Max(p=>p.ImageSize(feeds[i].aspect).Width*p.zoom*scale);
   if(feeds[i].Read(period)){if(live.Add(i))redraw=true;else if(feeds[i].fresh)updated.Add(i);}
   else if(live.Remove(i))redraw=true;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  if(!redraw&&!changed){
   foreach(var p in panes)if(updated.Contains(Resolve(p)))Invalidate(Rectangle.Intersect(canvas,ScreenBounds(p)));
   return;
  }
  lastRedraw=Environment.TickCount;
  footer.Text=fitMessage!=null&&unchecked((uint)(Environment.TickCount-fitTime))<2400?fitMessage:readOnly?"   Sauvegarde indisponible": "   Vue "+(state.viewZoom*100).ToString("0")+" %   •   F  Tout cadrer   •   0  Réinitialiser     |     "+(selected==null?"Aucun écran sélectionné":Caption(selected)+"   •   "+(selected.zoom*100).ToString("0")+" %   •   "+(int)selected.w+" × "+(int)selected.h+"   •   "+(int)selected.angle+"°")+"      |      Ctrl ou Retour souris + molette • Zoom     Alt + bord • Rogner     Ctrl + D • Dupliquer     Ctrl + glisser • Recadrer     Molette • Vue     Tab • Régie";
  Invalidate(canvas);
 }
 // Pane with its caption and handles, in window pixels.
 Rectangle ScreenBounds(Pane p){
  double a=p.angle*Math.PI/180,c=Math.Abs(Math.Cos(a)),s=Math.Abs(Math.Sin(a));
  float w=p.w*scale+76,h=p.h*scale+76;
  float bw=(float)(w*c+h*s),bh=(float)(w*s+h*c);
  return Rectangle.Ceiling(new RectangleF(p.x*scale+ox-bw/2,p.y*scale+oy-bh/2,bw,bh));
 }
 protected override void OnPaint(PaintEventArgs e){
  if(ending)return;var g=e.Graphics;g.SetClip(canvas,CombineMode.Intersect);g.TranslateTransform(ox,oy);g.ScaleTransform(scale,scale);
  g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.Bilinear;
  if(!clean)using(var grid=new Pen(Color.FromArgb(33,35,36),1/scale)){
   float step=50;while(step*scale<16)step*=2;
   g.SmoothingMode=SmoothingMode.None;
   float x=(float)Math.Floor(state.vx/step)*step,y=(float)Math.Floor(state.vy/step)*step;
   for(int i=0;i<spaceW/step+2;i++)g.DrawLine(grid,x+i*step,state.vy,x+i*step,state.vy+spaceH);
   for(int i=0;i<spaceH/step+2;i++)g.DrawLine(grid,state.vx,y+i*step,state.vx+spaceW,y+i*step);
   g.SmoothingMode=SmoothingMode.AntiAlias;
  }
  foreach(var p in panes){
   var area=ScreenBounds(p);
   if(!area.IntersectsWith(canvas)||!area.IntersectsWith(e.ClipRectangle))continue;
   var before=g.Save();g.TranslateTransform(p.x,p.y);g.RotateTransform(p.angle);
   int n=Resolve(p);Bitmap b=null;RectangleF src=RectangleF.Empty;float aspect=1;
   if(live.Contains(n)){b=feeds[n].frame;src=new RectangleF(0,0,b.Width,b.Height);aspect=feeds[n].aspect;}
   bool straight=p.shape==0&&p.angle%90==0;
   if(straight)g.SmoothingMode=SmoothingMode.None;
   using(var mask=p.Mask()){
    if(straight)g.FillRectangle(Brushes.Black,-p.w/2,-p.h/2,p.w,p.h);else g.FillPath(Brushes.Black,mask);
    var save=g.Save();
    if(straight)g.SetClip(new RectangleF(-p.w/2,-p.h/2,p.w,p.h),CombineMode.Intersect);else g.SetClip(mask,CombineMode.Intersect);
    if(b!=null){
     g.ScaleTransform(p.mx?-1:1,p.my?-1:1);
     g.CompositingMode=CompositingMode.SourceCopy;
     g.SmoothingMode=SmoothingMode.None;
     g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
     g.DrawImage(b,p.ImageRect(aspect),src,GraphicsUnit.Pixel);
    }else if(!clean){
     string msg=MessageFor(p);
     using(var f=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
     g.DrawString(msg,Regular,Brushes.LightGray,new RectangleF(-p.w/2,-p.h/2,p.w,p.h),f);
    }
    g.Restore(save);
    if(straight)g.SmoothingMode=SmoothingMode.AntiAlias;
    if(!clean){
     using(var pen=new Pen(p==selected?Mint:Tile,1.5f/scale))g.DrawPath(pen,mask);
     float textY=-p.h/2-26/scale;
     if(p.y+textY<state.vy||p.y-p.h/2<state.vy+28/scale)textY=-p.h/2+3/scale;
     using(var brush=new SolidBrush(p==selected?Mint:White))
     using(var font=new Font("Segoe UI",10/scale,FontStyle.Bold))
     using(var format=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
      g.DrawString(Caption(p),font,brush,new RectangleF(-p.w/2+5/scale,textY,p.w,26/scale),format);
    }
   }
   g.Restore(before);
  }
  if(!clean&&selected!=null&&ScreenBounds(selected).IntersectsWith(e.ClipRectangle)){
   var p=selected;g.TranslateTransform(p.x,p.y);g.RotateTransform(p.angle);
   bool cropMode=cropping||ModifierKeys.HasFlag(Keys.Alt);
   var color=cropMode?Orange:Mint;
   using(var pen=new Pen(color,1/scale))using(var brush=new SolidBrush(color)){
    // A smoothed dotted line costs more than the picture itself.
    if(p.angle%90==0)g.SmoothingMode=SmoothingMode.None;
    pen.DashStyle=DashStyle.Dot;g.DrawRectangle(pen,-p.w/2,-p.h/2,p.w,p.h);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.DrawLine(pen,0,-p.h/2,0,-p.h/2-30/scale);
    float r=5/scale;g.FillEllipse(brush,-r,-p.h/2-7*r,2*r,2*r);
    if(p.shape==5&&!cropMode){
     using(var dot=new SolidBrush(Orange))for(int i=0;i<8;i++){var q=p.Node(i);g.FillEllipse(dot,q.X-r,q.Y-r,2*r,2*r);}
    }else foreach(int x in new[]{-1,0,1})foreach(int y in new[]{-1,0,1})if(x!=0||y!=0)g.FillRectangle(brush,x*p.w/2-r,y*p.h/2-r,2*r,2*r);
   }
  }
  if(!clean&&panes.Count==0)g.DrawString("+ Écran    /    Choisis une source dans Arena",Bold,Brushes.Silver,state.vx+spaceW/2-200,state.vy+spaceH/2-10);
 }
 class Dark:ToolStripProfessionalRenderer {
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   using(var b=new SolidBrush(e.Item.Selected?Color.FromArgb(58,87,79):Header))e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));
  }
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){}
 }
 ContextMenuStrip MenuBox(){
  var m=new ContextMenuStrip{ShowImageMargin=false,BackColor=Header,ForeColor=White,Renderer=new Dark(),Font=Regular};
  m.Closed+=(s,e)=>{if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(()=>m.Dispose()));};return m;
 }
 void Item(ContextMenuStrip m,string name,Action a,bool active=false){
  var t=m.Items.Add((active?"●    ":"      ")+name);t.ForeColor=active?Mint:White;t.Height=26;t.Click+=(s,e)=>a();
 }
 void Heading(ContextMenuStrip m,string name){var t=m.Items.Add("   "+name);t.Font=Bold;t.ForeColor=Dim;t.Height=27;t.Enabled=false;}
 void AddPane(){
  int i=panes.Count%7;selected=new Pane{x=state.vx+spaceW/2+(-60+i*28)/state.viewZoom,y=state.vy+spaceH/2+(-80+i*26)/state.viewZoom};panes.Add(selected);
 }
 void Sources(bool add,Point at){
  var m=MenuBox();
  var list=app.Online&&app.Scene!=null?app.Scene.List:new List<Board>();
  Action<string> screen=name=>Item(m,Spout.Label(name),()=>{
   if(add||selected==null)AddPane();
   selected.source=SpoutSource;selected.key=name;selected.title=Spout.Label(name);selected.requested=null;selected.follow=false;Change();
  },!add&&selected!=null&&selected.source==SpoutSource&&selected.key==name);
  Action screens=()=>{
   Heading(m,"ADVANCED OUTPUT  ·  SPOUT");var found=Spout.Senders();
   foreach(var name in found.OrderBy(n=>n.StartsWith("Arena - ")?0:1))screen(name);
   if(found.Count==0)Heading(m,"Aucun : règle un screen sur Spout");
  };
  if(list.Count==0){Heading(m,"Arena hors ligne");screens();}
  else{
   Action<Board,int,string> option=(b,id,label)=>Item(m,label,()=>{
    if(add||selected==null)AddPane();
    selected.source=id;selected.key=b?.Key;selected.title=label;selected.requested=null;
    Change();Choose(selected);
   },!add&&selected!=null&&(b==null?selected.source==id:selected.source>=0&&Target(selected)==b));
   option(list.First(t=>t.Kind=="Composition"),0,"Composition");
   Heading(m,"LAYERS");option(null,-3,"Layer sélectionné");
   foreach(var b in list.Where(t=>t.Kind=="Layer").OrderByDescending(t=>t.Row))option(b,b.Row,LabelFor(b));
   Heading(m,"GROUPES");option(null,-4,"Groupe sélectionné");
   foreach(var b in list.Where(t=>t.Kind=="Groupe").OrderByDescending(t=>t.Row))option(b,64+b.Row,LabelFor(b));
   screens();
  }
  if(!add&&selected!=null&&at.Y!=45){
   m.Items.Add(new ToolStripSeparator());
   Item(m,"Forme et cadrage…",()=>Shapes(at));
   Item(m,"Premier plan",()=>{panes.Remove(selected);panes.Add(selected);Change();});
   Item(m,"Arrière-plan",()=>{panes.Remove(selected);panes.Insert(0,selected);Change();});
   Item(m,"Dupliquer    Ctrl + D",Duplicate);Item(m,"Retirer",Remove);
  }
  m.Show(this,at);
 }
 void Shapes(Point at){
  if(selected==null)return;var m=MenuBox();
  for(int i=0;i<shapes.Length;i++){int j=i;Item(m,shapes[j],()=>Edit(p=>p.shape=j),selected.shape==j);}
  m.Items.Add(new ToolStripSeparator());
  Item(m,"Annuler le rognage    Alt + 0",()=>Edit(p=>p.Uncrop()));
  Item(m,"Zoom à 100 %    Ctrl + 0",()=>Edit(p=>p.CenterImage()));
  Item(m,"Conserver le ratio",()=>Edit(p=>p.fill=p.stretch=false),!selected.stretch&&!selected.fill);
  Item(m,"Ajuster au contenu visible",FitSource);
  Item(m,"Remplir sans déformer",()=>Edit(p=>{p.fill=true;p.stretch=false;}),selected.fill&&!selected.stretch);
  Item(m,"Étirer au cadre",()=>Edit(p=>p.stretch=true),selected.stretch);
  Item(m,"Réinitialiser",()=>Edit(p=>{p.Uncrop();p.CenterImage();p.points=new Pane().points;p.shape=0;p.mx=p.my=p.fill=p.stretch=false;p.angle=0;p.w=640;p.h=360;}));
  m.Show(this,at);
 }
 void Edit(Action<Pane> act){if(selected!=null){act(selected);Change();}}
 void Remove(){panes.Remove(selected);selected=panes.LastOrDefault();Change();}
 void Duplicate(){
  if(selected==null)return;
  selected=selected.Copy();panes.Add(selected);selected.x=selected.x+44/scale;selected.y=selected.y+44/scale;Change();
 }
 void Grid(){
  if(panes.Count==0)return;
  int cols=Math.Max(1,Math.Min(panes.Count,(int)Math.Round(Math.Sqrt(panes.Count*spaceW/spaceH*9/16))));
  int rows=(panes.Count+cols-1)/cols;
  float h=spaceH/rows;
  for(int i=0;i<panes.Count;i++){
   int row=i/cols;
   float w=spaceW/Math.Min(cols,panes.Count-row*cols);
   var p=panes[i];p.angle=0;p.x=state.vx+(i%cols+.5f)*w;p.y=state.vy+(row+.5f)*h;
   p.w=w;p.h=h;
  }
  Change();
 }
 Rectangle oldBounds;FormWindowState oldState;
 void Fullscreen(){
  if(!full){tools.Save();Save();oldBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;oldState=WindowState;var screen=Screen.FromControl(this);
   full=clean=true;WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=screen.Bounds;
  }else{FormBorderStyle=tools.Style;Bounds=oldBounds;WindowState=oldState;full=clean=false;}
  LayoutWall();
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(key==(Keys.Control|Keys.D0)||key==(Keys.Control|Keys.NumPad0)){Edit(p=>p.CenterImage());return true;}
  if(key==Keys.F){FrameAll();return true;}
  if(key==Keys.D0||key==Keys.NumPad0){ResetView();return true;}
  if(key==Keys.F11||key==Keys.Escape&&full){Fullscreen();return true;}
  if(key==Keys.Tab||key==Keys.Escape&&clean){clean=!clean;LayoutWall();return true;}
  if(!clean){
   if(key==(Keys.Alt|Keys.D0)||key==(Keys.Alt|Keys.NumPad0)){Edit(p=>p.Uncrop());return true;}
   if(key==Keys.Delete){Remove();return true;}
   if(key==(Keys.Control|Keys.D)){Duplicate();return true;}
   if(key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down){
    Edit(p=>{p.x+=(key==Keys.Left?-1:key==Keys.Right?1:0);p.y+=(key==Keys.Up?-1:key==Keys.Down?1:0);});return true;
   }
  }
  return base.ProcessCmdKey(ref msg,key);
 }
 PointF World(Point p)=>new PointF((p.X-ox)/scale,(p.Y-oy)/scale);
 float Limit(float v,float a,float b)=>Math.Max(a,Math.Min(b,v));
 Pane Hit(PointF pt){
  foreach(var p in panes.AsEnumerable().Reverse())using(var mask=p.Mask())if(mask.IsVisible(p.Local(pt)))return p;
  return null;
 }
 bool panImage,panView;Point viewStart;float viewX,viewY;
 float AspectOf(Pane p){int n=Resolve(p);return live.Contains(n)?feeds[n].aspect:p.w/p.h;}
 Pane original;PointF start;int hx,hy;bool rotate;
 protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Menu)Invalidate();}
 protected override void OnKeyUp(KeyEventArgs e){base.OnKeyUp(e);if(e.KeyCode==Keys.Menu)Invalidate();}
 bool BeginCrop(PointF world){
  float pad=10/scale;
  foreach(var p in new[]{selected}.Concat(panes.AsEnumerable().Reverse())){
   if(p==null)continue;
   var q=p.Local(world);
   if(Math.Abs(q.X)>p.w/2+pad||Math.Abs(q.Y)>p.h/2+pad)continue;
   int edgeX=Math.Abs(Math.Abs(q.X)-p.w/2)<=Math.Min(pad,p.w*.35f)?Math.Sign(q.X):0;
   int edgeY=Math.Abs(Math.Abs(q.Y)-p.h/2)<=Math.Min(pad,p.h*.35f)?Math.Sign(q.Y):0;
   if(edgeX==0&&edgeY==0)continue;
   selected=p;original=p.Copy();start=world;hx=edgeX;hy=edgeY;
   cropping=true;Capture=true;Invalidate();return true;
  }
  return false;
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(!clean&&e.Button==MouseButtons.Left&&ModifierKeys.HasFlag(Keys.Alt)){
   ActiveControl=null;panImage=false;BeginCrop(World(e.Location));return;
  }
  if(e.Button==MouseButtons.Middle&&canvas.Contains(e.Location)){
   panView=true;viewStart=e.Location;viewX=state.vx;viewY=state.vy;Capture=true;Cursor=Cursors.Hand;return;
  }
  panImage=e.Button==MouseButtons.Left&&ModifierKeys.HasFlag(Keys.Control);
  if(panImage){
   start=World(e.Location);selected=Hit(start);
   if(selected!=null){original=selected.Copy();Capture=true;Cursor=Cursors.Hand;}
   return;
  }
  if(clean)return;ActiveControl=null;start=World(e.Location);node=-1;hx=hy=0;rotate=false;
  if(selected!=null&&e.Button==MouseButtons.Left){
   var q=selected.Local(start);float pad=10/scale;
   rotate=Math.Abs(q.X)<pad&&Math.Abs(q.Y+selected.h/2+30/scale)<pad;
   if(selected.shape==5){
    for(int i=0;i<8;i++){var a=selected.Node(i);if(Math.Abs(a.X-q.X)<pad&&Math.Abs(a.Y-q.Y)<pad){node=i;break;}}
   }else if(!rotate&&Math.Abs(q.X)<=selected.w/2+pad&&Math.Abs(q.Y)<=selected.h/2+pad){
    if(Math.Abs(Math.Abs(q.X)-selected.w/2)<pad)hx=Math.Sign(q.X);
    if(Math.Abs(Math.Abs(q.Y)-selected.h/2)<pad)hy=Math.Sign(q.Y);
   }
  }
  if(node<0&&!rotate&&hx==0&&hy==0)selected=Hit(start);
  Invalidate();
  if(e.Button==MouseButtons.Right||e.Clicks==2){Sources(selected==null,e.Location);return;}
  if(selected==null&&e.Button==MouseButtons.Left&&ModifierKeys==Keys.None)tools.Hold(this,e.Location);
  if(selected!=null&&e.Button==MouseButtons.Left){if(Resolve(selected)<0&&selected.requested==null&&hx==0&&hy==0&&node<0&&!rotate)Choose(selected);original=selected.Copy();Capture=true;}
 }
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture){if(cropping){cropping=false;Invalidate();}original=null;panView=panImage=false;Cursor=Cursors.Default;}base.OnMouseCaptureChanged(e);}
 protected override void OnMouseUp(MouseEventArgs e){original=null;Capture=false;}
 protected override void OnMouseMove(MouseEventArgs e){
  if(panView&&Capture){
   state.vx=viewX-(e.X-viewStart.X)/scale;state.vy=viewY-(e.Y-viewStart.Y)/scale;UpdateView();return;
  }
  if(original==null||selected==null||!Capture){tools.CheckHold(this,e);return;}
  var pt=World(e.Location);var o=original;var p=selected;
  if(cropping){
   var a=o.Local(start);var b=o.Local(pt);
   p.CropFrom(o,hx,hy,b.X-a.X,b.Y-a.Y);Change();return;
  }
  if(panImage){
   float ratio=AspectOf(p);var rect=o.ImageRect(ratio);var a=o.Local(start);var b=o.Local(pt);
   p.SetOffset(ratio,rect.X+rect.Width/2+(b.X-a.X)*(o.mx?-1:1),rect.Y+rect.Height/2+(b.Y-a.Y)*(o.my?-1:1));Change();return;
  }
  if(node>=0){
   var q=o.Local(pt);p.points[node*2]=Limit(q.X/p.w,-.5f,.5f);p.points[node*2+1]=Limit(q.Y/p.h,-.5f,.5f);
  }else if(rotate)p.angle=(float)(Math.Atan2(pt.Y-o.y,pt.X-o.x)*180/Math.PI+90);
  else if(hx!=0||hy!=0){
   var a=o.Local(start);var b=o.Local(pt);
   p.w=Limit(o.w+hx*(b.X-a.X),Math.Min(o.w,48),100000);p.h=Limit(o.h+hy*(b.Y-a.Y),Math.Min(o.h,36),100000);
   var c=new[]{new PointF(hx*(p.w-o.w)/2,hy*(p.h-o.h)/2)};
   using(var m=o.Transform())m.TransformPoints(c);p.x=c[0].X;p.y=c[0].Y;
  }else{p.x=o.x+pt.X-start.X;p.y=o.y+pt.Y-start.Y;}
  Change();
 }
 protected override void WndProc(ref Message m){
  if(m.Msg>=0x20A&&m.Msg<=0x20D&&ZoomGesture.Handle(this,ref m,OnMouseWheel))return;
  base.WndProc(ref m);
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  if(ZoomGesture.Ctrl(e)){
   var pos=World(e.Location);var hit=Hit(pos);
   if(hit!=null&&original==null){selected=hit;hit.ZoomAt(AspectOf(hit),pos,e.Delta);Change();}
   return;
  }
  if(clean||original!=null||panView||!canvas.Contains(e.Location))return;
  if(ModifierKeys.HasFlag(Keys.Shift)){
   var under=Hit(World(e.Location));if(under!=null){selected=under;Edit(p=>p.angle+=e.Delta/24f);}
  }else ZoomView(e.Location,e.Delta);
 }

 static async Task<string> Api(int port,string path,string method="GET",string body=null){
  var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://127.0.0.1:"+port+"/api/v1/"+path);
  req.Proxy=null;req.AllowAutoRedirect=false;req.Method=method;
  using(var timeout=new System.Threading.CancellationTokenSource(9000))
  using(timeout.Token.Register(req.Abort)){
   if(body!=null){
    req.ContentType=method=="POST"?"text/plain":"application/json";
    var bytes=System.Text.Encoding.UTF8.GetBytes(body);req.ContentLength=bytes.Length;
    using(var stream=await req.GetRequestStreamAsync())await stream.WriteAsync(bytes,0,bytes.Length);
   }
   using(var response=await req.GetResponseAsync())
   using(var sr=new StreamReader(response.GetResponseStream()))return await sr.ReadToEndAsync();
  }
 }
 static async Task<J> ReadBoard(int port,string path){
  string json=await Api(port,path);
  return await Task.Run(()=>FastJson.Parse(json) as J);
 }
 static IEnumerable<J> Taps(J data){
  return data.Obj("video").Items("effects").Where(e=>e.Str("name")=="Dash Preview");
 }
 static int Bus(J effect){
  int i;return int.TryParse(effect.Obj("params").Obj("Source").Str("index"),out i)?i:-1;
 }
 static System.Threading.EventWaitHandle Routing(){
  return new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,@"Local\DashRoutingV1");
 }
 long restored=-1;
 async void RestoreChannels(long scene){
  restored=scene;
  if(!app.Scene.List.Any(b=>b.HiddenTap))return;
  await router.WaitAsync();
  try{
   if(ending||scene!=identity)return;
   J data;
   using(var signal=Routing()){
    await Task.Delay(240);
    data=await ReadBoard(app.ArenaPort,"composition");
   }
   if(ending||identity!=scene||data.Obj("name").Id()!=scene)return;
   foreach(var board in data.Items("layers").Concat(data.Items("layergroups")).Concat(new[]{data})){
    string key=board==data?"main":(board.Get("layers")!=null?"Groupe":"Layer")+board.Id();
    foreach(var tap in Taps(board)){
     int ch=Bus(tap);
     if(ch>=0&&ch<97&&tap.Obj("bypassed").Str("value")!="True"){linked[key]=ch;break;}
    }
   }
  }catch(Exception){/* Actualiser retries a single route. */}
  finally{router.Release();}
 }
 async void Choose(Pane p){
  if(p==null||p.source==SpoutSource)return;
  if(p.source<0)p.follow=autoFollow=true;
  var b=Target(p);if(b==null)return;
  p.requested=b.Key;
  await ConnectSource(p,b);
 }
 async Task ConnectSource(Pane p,Board b){
  int port=app.ArenaPort;long scene=app.Scene.Identity;string key=b.Key;
  Func<bool> current=()=>!ending&&app.Online&&app.Scene!=null&&app.Scene.Identity==scene&&app.ArenaPort==port&&panes.Contains(p)&&Target(p)?.Key==key;
  await router.WaitAsync();
  try{
   if(!current())return;
   status[key]="Connexion…";
   using(var signal=Routing()){
   await Task.Delay(180);
   if(!current())return;
   string path="composition"+(key=="main"?"":(b.Kind=="Groupe"?"/layergroups/":"/layers/")+"by-id/"+key.Substring(b.Kind.Length));
   var board=await ReadBoard(port,path);
   if(!current())return;
   if(key=="main"?board.Obj("name").Id()!=scene:b.Kind+board.Id()!=key)throw new Exception("Source introuvable");
   var others=new HashSet<int>(app.Scene.List.Where(t=>t.Key!=key&&t.PreviewChannel>=0).Select(t=>t.PreviewChannel));
   foreach(var kv in linked)if(kv.Key!=key)others.Add(kv.Value);
   var taps=Taps(board).ToList();
   if(taps.Count==0){
    await Api(port,path+"/effects/video/add","POST","effect:///video/Dash%20Preview");
    for(int i=0;i<5&&taps.Count==0;i++){
     await Task.Delay(150);taps=Taps(await ReadBoard(port,path)).ToList();
    }
   }
   if(!current())return;
   var fx=taps.Where(t=>t.Obj("bypassed").Str("value")!="True").OrderBy(t=>Bus(t)>=0&&Bus(t)<97?0:1).FirstOrDefault();
   if(fx==null)throw new Exception(taps.Count==0?"Dash Preview introuvable":"Réactive Dash Preview dans Arena");
   var param=fx.Obj("params").Obj("Source");
   if(param.Id()==0)throw new Exception("Redémarre Arena et Dashboard");
   int channel=Bus(fx);
   if(channel<0||channel>=97||others.Contains(channel)){
    int preferred=b.Kind=="Composition"?0:b.Kind=="Groupe"?64+b.Row:b.Row;
    channel=Enumerable.Range(0,97).OrderBy(n=>n==preferred?0:1).Where(n=>!others.Contains(n)).DefaultIfEmpty(-1).First();
    if(channel<0)throw new Exception("Tous les canaux sont utilisés");
    string target="parameter/by-id/"+param.Id();
    var options=param.Get("options") as object[];
    if(options==null||options.Length<=channel)throw new Exception("Canal indisponible");
    await Api(port,target,"PUT",Json.Codec().Serialize(new {valuetype="ParamChoice",index=channel,value=options[channel]}));
    J check=await ReadBoard(port,target);
    if(check.Str("index")!=channel.ToString())throw new Exception("Canal non confirmé");
   }
   if(current()){
    linked[key]=channel;status.Remove(key);Change();
   }
   }
  }catch(Exception ex){
   if(current())status[key]=(ex is System.Net.WebException?"Vérifie Dash Preview dans Arena":ex.Message)+"   ·   Actualiser";
  }finally{router.Release();}
 }
}




// Shared controls remain accessible when the system caption is removed.
sealed class WindowTools {
 public class Settings {
  public bool Folded,Pin,Borderless=true,ReopenWall,Maximized;
  public int X,Y,W,H;
 }
 readonly Form form;
 readonly Action duo;
 readonly Func<bool> full;
 readonly string file;
 Settings settings=new Settings();
 readonly Panel row=new Panel{BackColor=Header};
 readonly List<Panel> edges=new List<Panel>();
 readonly ToolTip tips=new ToolTip();
 readonly Button pin;
 readonly Timer delayed=new Timer{Interval=400};
 bool closing;
 public bool ReopenWall{get=>settings.ReopenWall;set{if(settings.ReopenWall!=value){settings.ReopenWall=value;Save();}}}
 public bool Folded{get=>settings.Folded;set{settings.Folded=value;Save();}}
 public FormBorderStyle Style=>settings.Borderless?FormBorderStyle.None:FormBorderStyle.Sizable;
 public WindowTools(Form host,bool testing,Action pair,Func<bool> fullscreen){
  form=host;duo=pair;full=fullscreen;
  if(!testing&&Path.GetFileName(Library.FileName)=="presets.json"){
   file=Path.Combine(Path.GetDirectoryName(Library.FileName),host is App?"window-main.json":"window-preview.json");
   try{if(File.Exists(file))settings=Json.Codec().Deserialize<Settings>(File.ReadAllText(file))??new Settings();}catch{}
  }
  var before=form.Bounds;form.FormBorderStyle=Style;form.Bounds=before;
  var r=new Rectangle(settings.X,settings.Y,settings.W,settings.H);
  if(r.Width>=form.MinimumSize.Width&&r.Height>=form.MinimumSize.Height){
   // A saved window can cross the taskbar or two monitors. Keep its exact
   // coordinates when any draggable edge is still accessible.
   bool accessible=Screen.AllScreens.Any(sc=>{
    var v=Rectangle.Intersect(sc.Bounds,r);
    return v.Width>=80&&v.Height>=40&&(v.Left==r.Left||v.Right==r.Right||v.Top==r.Top||v.Bottom==r.Bottom);
   });
   if(!accessible){
    var a=Screen.FromRectangle(r).WorkingArea;
    r.Width=Math.Max(form.MinimumSize.Width,Math.Min(a.Width,r.Width));
    r.Height=Math.Max(form.MinimumSize.Height,Math.Min(a.Height,r.Height));
    r.Location=new Point(a.X+Math.Max(0,(a.Width-r.Width)/2),a.Y+Math.Max(0,(a.Height-r.Height)/2));
   }
   form.StartPosition=FormStartPosition.Manual;form.Bounds=r;
   if(settings.Maximized)form.WindowState=FormWindowState.Maximized;
  }
  settings.Pin=false;form.TopMost=false;
  form.Controls.Add(row);row.BringToFront();
  pin=Add("Épingler",0,84,TogglePin,"Toujours au-dessus  •  Ctrl + T");
  Add("Duo",87,48,duo,"Placer les deux panneaux sous les layers d’Arena");
  Add("Fenêtre ▾",138,89,Menu,"Bordure, réduction et fermeture");
  Add("Ajuster Arena",230,98,()=>ArenaFrame.Fit(form),"Ajuster Resolume à la place libre sur cet écran").ForeColor=Mint;
  for(int i=1;i<=8;i++){
   var edge=new Panel{BackColor=Header};edges.Add(edge);host.Controls.Add(edge);edge.BringToFront();
   Bind(edge,i);
  }
  host.ResizeEnd+=(s,e)=>{host.Invalidate(true);Save();if(ArenaFrame.Fitted&&!full()&&form is PanelWindow&&((PanelWindow)form).topDrag)ArenaFrame.Follow(form);};
  UpdatePin();
  delayed.Tick+=(s,e)=>{delayed.Stop();Save();};
  host.Resize+=(s,e)=>Queue();host.Move+=(s,e)=>Queue();
  host.FormClosing+=(s,e)=>{delayed.Stop();Save();};
  host.FormClosed+=(s,e)=>{closing=true;delayed.Dispose();tips.Dispose();};
  host.KeyDown+=(s,e)=>{
   if(e.KeyData== (Keys.Control|Keys.T)){TogglePin();e.SuppressKeyPress=true;}
   if(e.KeyData== (Keys.Control|Keys.Shift|Keys.B)&&!full()){ToggleFrame();e.SuppressKeyPress=true;}
  };
 }
 Button Add(string text,int x,int w,Action run,string tip){
  var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Tile,ForeColor=White,Font=Mini,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;b.SetBounds(x,0,w,25);b.Click+=(s,e)=>run();row.Controls.Add(b);tips.SetToolTip(b,tip);return b;
 }
 void Queue(){if(closing||file==null||form.IsDisposed)return;delayed.Stop();delayed.Start();}
 public void Save(){
  if(file==null||closing)return;
  if(!full()&&form.WindowState!=FormWindowState.Minimized){
   settings.Maximized=form.WindowState==FormWindowState.Maximized;
   var r=settings.Maximized?form.RestoreBounds:form.Bounds;
   if(r.Width>=form.MinimumSize.Width&&r.Height>=form.MinimumSize.Height){
    settings.X=r.X;settings.Y=r.Y;settings.W=r.Width;settings.H=r.Height;
   }
  }
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   var tmp=file+"."+Guid.NewGuid().ToString("N");File.WriteAllText(tmp,Json.Codec().Serialize(settings));
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
  }catch(IOException){SaveWarning();}catch(UnauthorizedAccessException){SaveWarning();}
 }
 void SaveWarning(){if(!form.Text.EndsWith(" · Position non enregistrée"))form.Text+=" · Position non enregistrée";}
 void UpdatePin(){pin.Text=settings.Pin?"Épinglé ✓":"Épingler";pin.ForeColor=settings.Pin?Bg:White;pin.BackColor=settings.Pin?Mint:Tile;}
 public void SetPin(bool on){settings.Pin=on;form.TopMost=on;UpdatePin();Save();}
 void TogglePin(){SetPin(!settings.Pin);}
 void ToggleFrame(){
  if(full())return;
  if(form.WindowState!=FormWindowState.Normal)form.WindowState=FormWindowState.Normal;
  var r=form.Bounds;settings.Borderless=!settings.Borderless;form.FormBorderStyle=Style;form.Bounds=r;Save();
 }
 public void Dock(Rectangle bounds){
  if(form.WindowState!=FormWindowState.Normal)form.WindowState=FormWindowState.Normal;
  settings.Borderless=true;form.FormBorderStyle=Style;form.Bounds=bounds;Save();
 }
 class WindowMenuRenderer:ToolStripProfessionalRenderer{protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){using(var brush=new SolidBrush(e.Item.Selected?Soft:Header))e.Graphics.FillRectangle(brush,new Rectangle(Point.Empty,e.Item.Size));}}
 void Menu(){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=Regular,BackColor=Header,ForeColor=White,Renderer=new WindowMenuRenderer()};
  menu.Items.Add(settings.Borderless?"Afficher la barre Windows":"Masquer la barre Windows",null,(s,e)=>ToggleFrame());
  menu.Items.Add(ArenaFrame.Active?"Rétablir la fenêtre Arena":"Arena sans bordure",null,(s,e)=>ArenaFrame.Toggle(form));
  menu.Items.Add("Barre des tâches    Ctrl + Alt + F10",null,(s,e)=>Application.OpenForms.OfType<App>().FirstOrDefault()?.BringAboveTaskbar());
  menu.Items.Add("Réduire",null,(s,e)=>form.WindowState=FormWindowState.Minimized);
  menu.Items.Add("Fermer",null,(s,e)=>form.Close());
  menu.Closed+=(s,e)=>{if(form.IsHandleCreated)form.BeginInvoke(new Action(menu.Dispose));};
  menu.Show(row,new Point(138,0),ToolStripDropDownDirection.AboveRight);
 }
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp);
 static readonly int[] sizes={0,1,2,3,6,4,5,7,8};
 public void Drag(Control c){Bind(c,0);}
 void Bind(Control c,int which){
  bool corner=which>=5;
  c.Cursor=corner?(which==5||which==8?Cursors.SizeNWSE:Cursors.SizeNESW):which==1||which==2?Cursors.SizeWE:which==3||which==4?Cursors.SizeNS:Cursors.SizeAll;
  c.MouseDown+=(s,e)=>{
   if(e.Button!=MouseButtons.Left||full()||form.WindowState!=FormWindowState.Normal)return;
   NativeDrag(which);
  };
 }
 Control held;
 Point origin;
 int pressed;
 public void Hold(Control c,Point p){
  if(full()||form.WindowState!=FormWindowState.Normal)return;
  held=c;origin=p;pressed=Environment.TickCount;
  c.MouseCaptureChanged+=EndHold;c.Capture=true;
 }
 void EndHold(object sender,EventArgs e){
  var c=(Control)sender;
  if(c.Capture)return;
  c.MouseCaptureChanged-=EndHold;held=null;
 }
 public bool CheckHold(Control c,MouseEventArgs e){
  if(held!=c||!c.Capture||e.Button!=MouseButtons.Left)return false;
  if(Math.Abs(e.X-origin.X)<4&&Math.Abs(e.Y-origin.Y)<4)return false;
  held=null;
  if(unchecked((uint)(Environment.TickCount-pressed))<220||Control.ModifierKeys!=Keys.None||full()||form.WindowState!=FormWindowState.Normal)return false;
  NativeDrag(0);return true;
 }
 void NativeDrag(int which){
   bool size=which!=0;
   var pos=Cursor.Position;
   ReleaseCapture();
   // Delegate the entire drag to the Windows modal move/size loop.
   int command=size?0xF000+sizes[which]:0xF012;
   SendMessage(form.Handle,0x112,(IntPtr)command,(IntPtr)((pos.X&65535)|(pos.Y<<16)));
   if(!closing&&!form.IsDisposed)Save();
 }
 public void Layout(bool hidden){
  int w=form.ClientSize.Width,h=form.ClientSize.Height;
  row.SetBounds(8,h-29,328,25);row.Visible=!hidden;
  for(int i=0;i<edges.Count;i++){
   var edge=edges[i];edge.Visible=!hidden&&!full()&&settings.Borderless&&form.WindowState==FormWindowState.Normal;
   if(i<2)edge.SetBounds(i==0?0:w-5,10,5,Math.Max(1,h-20));
   else if(i<4)edge.SetBounds(10,i==2?0:h-4,Math.Max(1,w-20),i==2?5:4);
   else edge.SetBounds(i%2==0?0:w-10,i<6?0:h-10,10,10);
  }
 }
}

// Prevent Windows from copying stale child control pixels into the newly
// exposed area, especially when resizing from the top or left corner.
class PanelWindow:Form {
 internal bool topDrag;
 Rectangle[] snapTargets;
 Padding frameInsets;
 public Rectangle? beforeBar{get;set;}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(key==Keys.F1){Tutorial.Open(this);return true;}
  if(key==(Keys.Control|Keys.Alt|Keys.F10)){
   Application.OpenForms.OfType<App>().FirstOrDefault()?.BringAboveTaskbar();return true;
  }
  return base.ProcessCmdKey(ref msg,key);
 }
 public PanelWindow(){SetStyle(ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x231){topDrag=false;snapTargets=ArenaFrame.Neighbors(this,out frameInsets);}
  if(m.Msg==0x214)topDrag=m.WParam.ToInt32()>=3&&m.WParam.ToInt32()<=5&&!ModifierKeys.HasFlag(Keys.Alt);
  if(m.Msg==0x232){snapTargets=null;frameInsets=Padding.Empty;}
  if((m.Msg==0x216||m.Msg==0x214)&&m.LParam!=IntPtr.Zero&&!ModifierKeys.HasFlag(Keys.Alt)){
   base.WndProc(ref m);
   var p=m.LParam;
   var r=Rectangle.FromLTRB(Marshal.ReadInt32(p,0),Marshal.ReadInt32(p,4),Marshal.ReadInt32(p,8),Marshal.ReadInt32(p,12));
   var a=Screen.FromPoint(Cursor.Position).Bounds;
   var q=frameInsets;
   var visible=Rectangle.FromLTRB(r.Left+q.Left,r.Top+q.Top,r.Right-q.Right,r.Bottom-q.Bottom);
   var adjusted=SnapGrid.WithWindows(visible,a,m.Msg==0x216?0:m.WParam.ToInt32(),
    new Size(MinimumSize.Width-q.Horizontal,MinimumSize.Height-q.Vertical),snapTargets);
   var snap=Rectangle.FromLTRB(adjusted.Left-q.Left,adjusted.Top-q.Top,adjusted.Right+q.Right,adjusted.Bottom+q.Bottom);
   Marshal.WriteInt32(p,0,snap.Left);Marshal.WriteInt32(p,4,snap.Top);Marshal.WriteInt32(p,8,snap.Right);Marshal.WriteInt32(p,12,snap.Bottom);
   m.Result=(IntPtr)1;return;
  }
  if(m.Msg==0x46&&m.LParam!=IntPtr.Zero){
   int offset=2*IntPtr.Size+16;
   int flags=Marshal.ReadInt32(m.LParam,offset);
   if((flags&1)==0&&(Marshal.ReadInt32(m.LParam,offset-8)!=Width||Marshal.ReadInt32(m.LParam,offset-4)!=Height))
    Marshal.WriteInt32(m.LParam,offset,flags|0x100);
  }
  base.WndProc(ref m);
 }
 protected override void OnResizeEnd(EventArgs e){
  base.OnResizeEnd(e);Invalidate(true);
 }
}

class SideHandle:Button {
 public float Open=1;
 bool hot;
 public SideHandle(){
  FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;AccessibleName="Afficher ou masquer les layers";
  BackColor=Bg;DoubleBuffered=true;
  MouseEnter+=(s,e)=>{hot=true;Invalidate();};MouseLeave+=(s,e)=>{hot=false;Invalidate();};
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Bg);g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var path=new GraphicsPath()){
   path.AddArc(1,1,16,16,180,180);path.AddArc(1,Height-18,16,16,0,180);path.CloseFigure();
   using(var fill=new SolidBrush(hot?Mint:Color.FromArgb(41,54,51)))g.FillPath(fill,path);
   using(var outline=new Pen(hot?Mint:Color.FromArgb(59,99,87)))g.DrawPath(outline,path);
  }
  g.TranslateTransform(9,Height/2);g.RotateTransform(180*(1-Open));
  using(var stroke=new Pen(hot?Bg:Mint,2f)){
   stroke.StartCap=stroke.EndCap=LineCap.Round;stroke.LineJoin=LineJoin.Round;
   g.DrawLines(stroke,new PointF[]{new PointF(2,-5),new PointF(-2,0),new PointF(2,5)});
  }
 }
}
partial class App {
 internal WindowTools tools;
 readonly SideHandle tabLayers=new SideHandle();
 readonly Timer slideTimer=new Timer{Interval=15};
 readonly Stopwatch slideWatch=new Stopwatch();
 bool collapsed,narrowMode;
 float from;
 Button createPanel;
 void InitSlide(){
  createPanel=Controls.OfType<Button>().Single(b=>b.Text=="+ Perso");
  Controls.Add(tabLayers);tabLayers.BringToFront();
  shortcuts.SetToolTip(tabLayers,"Afficher ou masquer les layers   •   Ctrl + B");
  collapsed=tools.Folded;tabLayers.Open=collapsed?0:1;
  tabLayers.Click+=(s,e)=>Fold(!collapsed);
  slideTimer.Tick+=(s,e)=>{
   float u=Math.Min(1f,(float)slideWatch.Elapsed.TotalMilliseconds/210f);
   float ease=u*u*(3-2*u);
   tabLayers.Open=from+((collapsed?0:1)-from)*ease;
   if(u>=1){slideTimer.Stop();tabLayers.Open=collapsed?0:1;}
   PositionPanels();Invalidate(new Rectangle(0,44,274,Math.Max(1,ClientSize.Height-74)));
  };
  FormClosed+=(s,e)=>slideTimer.Dispose();
 }
 void Fold(bool hide){
  if(hide==collapsed)return;
  if(hide)surface.Focus();
  collapsed=hide;if(!narrowMode)tools.Folded=hide;from=tabLayers.Open;slideWatch.Restart();slideTimer.Start();
 }
 int Offset=> (int)Math.Round(250*tabLayers.Open)-250;
 void PositionPanels(){
  int offset=Offset,x=offset+271,w=ClientSize.Width,h=ClientSize.Height,dy=Learning?46:0;
  bool shown=offset>-250;
  SuspendLayout();
  browser.Visible=search.Visible=createPanel.Visible=deck.Visible=shown;
  browser.SetBounds(offset,topSize+69,250,Math.Max(1,h-topSize-100));
  search.Location=new Point(offset+14,topSize+14);createPanel.Location=new Point(offset+164,topSize+8);
  deck.Location=new Point(offset+10,topSize+38);
  tabLayers.SetBounds(offset+251,Math.Max(topSize+5,(h+topSize-94)/2),19,64);tabLayers.Invalidate();
  int mx=w-x>=490?x:6;
  midiBar.SetBounds(mx,topSize+4,Math.Max(1,w-mx-5),43);
  if(Learning&&mx!=x){
   midiBar.BringToFront();search.Top+=dy;createPanel.Top+=dy;deck.Top+=dy;
   browser.SetBounds(offset,topSize+69+dy,250,Math.Max(1,h-topSize-100-dy));
  }
  surface.SetBounds(x,topSize+4+dy,Math.Max(1,w-x-5),Math.Max(1,h-topSize-35-dy));
  ResumeLayout(false);
 }
 internal void Duo(){
  var area=Screen.FromControl(this).Bounds;
  OpenWall();wall.ExitFull();
  beforeBar=wall.beforeBar=null;
  int left=Math.Max(MinimumSize.Width,Math.Min(area.Width-wall.MinimumSize.Width,area.Width/2));
  int height=Math.Min(area.Height,Math.Max(Math.Max(MinimumSize.Height,wall.MinimumSize.Height),(int)Math.Round(area.Height*.75)));
  if(area.Width>=MinimumSize.Width+wall.MinimumSize.Width){
   tools.Dock(new Rectangle(area.Left,area.Bottom-height,left,height));
   wall.tools.Dock(new Rectangle(area.Left+left,area.Bottom-height,area.Width-left,height));
  }else{
   height=Math.Max(MinimumSize.Height,Math.Min(area.Height/2,height/2));
   tools.Dock(new Rectangle(area.Left,Math.Max(area.Top,area.Bottom-height*2),area.Width,height));
   wall.tools.Dock(new Rectangle(area.Left,area.Bottom-height,area.Width,height));
  }
  if(ArenaFrame.Fitted)ArenaFrame.Follow(this);
 }
}




static class SnapGrid {
 public static Rectangle Adjust(Rectangle r,Rectangle area,int edge,Size minimum)=>WithWindows(r,area,edge,minimum,null);
 // Compare visible frame edges on each axis. A perpendicular overlap
 // (or a small corner gap) prevents snapping to distant windows.
 public static Rectangle WithWindows(Rectangle r,Rectangle area,int edge,Size minimum,Rectangle[] others){
  if(others==null)others=Array.Empty<Rectangle>();
  bool move=edge==0;
  bool left=move||edge==1||edge==4||edge==7,right=move||edge==2||edge==5||edge==8;
  bool top=move||edge>=3&&edge<=5,bottom=move||edge>=6;
  int dx=Delta(r.Left,r.Right,area.Left,area.Width,left,right,true,r,others);
  int dy=Delta(r.Top,r.Bottom,area.Top,area.Height,top,bottom,false,r,others);
  if(move)return new Rectangle(r.Left+dx,r.Top+dy,r.Width,r.Height);
  int l=r.Left,t=r.Top,b=r.Bottom,rt=r.Right;
  if(left)l=Math.Min(l+dx,rt-minimum.Width);
  if(right)rt=Math.Max(rt+dx,l+minimum.Width);
  if(top)t=Math.Min(t+dy,b-minimum.Height);
  if(bottom)b=Math.Max(b+dy,t+minimum.Height);
  return Rectangle.FromLTRB(l,t,rt,b);
 }
 static int Delta(int lo,int hi,int origin,int length,bool first,bool last,bool horizontal,Rectangle r,Rectangle[] others){
  if(!first&&!last)return 0;
  int best=13;
  foreach(var other in others){
   if(horizontal?(other.Bottom<r.Top-12||other.Top>r.Bottom+12):(other.Right<r.Left-12||other.Left>r.Right+12))continue;
   int a=horizontal?other.Left:other.Top,b=horizontal?other.Right:other.Bottom;
   if(first)Consider(ref best,b-lo);
   if(last)Consider(ref best,a-hi);
   if(first)Consider(ref best,a-lo);
   if(last)Consider(ref best,b-hi);
  }
  for(int i=0;i<=4;i++){
   int line=origin+(int)Math.Round(length*i/4.0);
   if(first)Consider(ref best,line-lo);
   if(last)Consider(ref best,line-hi);
  }
  return best==13?0:best;
 }
 static void Consider(ref int best,int delta){if(Math.Abs(delta)<Math.Abs(best))best=delta;}


}
partial class App {
 const int HotId=0x4910;
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 bool registered;
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  if(!Testing&&Path.GetFileName(Library.FileName)=="presets.json")registered=RegisterHotKey(Handle,HotId,0x4003,(uint)Keys.F10);
 }
 protected override void OnHandleDestroyed(EventArgs e){
  if(registered)UnregisterHotKey(Handle,HotId);registered=false;base.OnHandleDestroyed(e);
 }
 internal void BringAboveTaskbar(){
  var panels=Application.OpenForms.OfType<PanelWindow>().Where(f=>f.Visible&&f.WindowState!=FormWindowState.Minimized).ToList();
  bool undo=panels.Any(f=>f.beforeBar.HasValue);
  foreach(var panel in panels){
   if(panel is PreviewWall)((PreviewWall)panel).ExitFull();
   if(undo){
    if(panel.beforeBar.HasValue){
     var old=panel.beforeBar.Value;panel.beforeBar=null;
     panel.Bounds=old;
    }
    continue;
   }
   var monitor=Screen.FromControl(panel);var a=monitor.WorkingArea;var bounds=monitor.Bounds;
   int floor=Math.Min(a.Bottom,bounds.Bottom-48);
   var r=panel.Bounds;
   if(r.Bottom<=floor)continue;
   panel.beforeBar=r;
   if(panel.WindowState!=FormWindowState.Normal)panel.WindowState=FormWindowState.Normal;
   int height=Math.Min(r.Height,floor-bounds.Top);
   panel.Bounds=new Rectangle(r.Left,floor-height,r.Width,height);
  }
  if(ArenaFrame.Fitted)ArenaFrame.Follow(this);
 }
 internal void FitArena(){ArenaFrame.Fit(this);}
}


static class ArenaFrame {
 const int Style=-16,Frame=0x00C40000;
 [StructLayout(LayoutKind.Sequential)]struct Box {
  public int l,t,r,b;
  public Rectangle Rect=>Rectangle.FromLTRB(l,t,r,b);
 }
 [StructLayout(LayoutKind.Sequential)]struct MonitorInfo{
  public int size;public Box bounds,work;public uint flags;
 }
 [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr hwnd,int cmd);
 [DllImport("user32.dll")]static extern bool EnumWindows(Visit callback,IntPtr data);
 delegate bool Visit(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr hwnd,System.Text.StringBuilder text,int max);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out Box rect);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetStyle(IntPtr hwnd,int index);
 [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(IntPtr hwnd,IntPtr z,int x,int y,int w,int h,uint flags);
 static IntPtr target;
 static uint pid;
 static Rectangle original;
 static bool maximized,fitted;
 public static bool Fitted=>Active&&fitted;
 public static bool Active{
  get{
   uint current;
   if(target==IntPtr.Zero||GetWindowThreadProcessId(target,out current)==0||current!=pid){ForgetRegion();target=IntPtr.Zero;fitted=false;return false;}
   return true;
  }
 }
 static Rectangle Monitor(IntPtr h){
  var info=new MonitorInfo{size=Marshal.SizeOf(typeof(MonitorInfo))};
  return GetMonitorInfo(MonitorFromWindow(h,2),ref info)?info.bounds.Rect:Rectangle.Empty;
 }
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attr,out Box value,int bytes);
 // DWM reports physical pixels. Convert only the invisible border offsets
 // to the same units as WM_MOVING, including monitors with negative origins.
 static Rectangle VisibleFrame(IntPtr h,out Padding inset){
  inset=Padding.Empty;Box raw,physical,visible;
  if(!GetWindowRect(h,out raw))return Rectangle.Empty;
  if(h==target&&clipped&&!outer.IsEmpty){
   double sx=raw.Rect.Width/(double)outer.Width,sy=raw.Rect.Height/(double)outer.Height;
   return Rectangle.FromLTRB(raw.l+(int)Math.Round((shown.Left-outer.Left)*sx),raw.t+(int)Math.Round((shown.Top-outer.Top)*sy),
    raw.r-(int)Math.Round((outer.Right-shown.Right)*sx),raw.b-(int)Math.Round((outer.Bottom-shown.Bottom)*sy));
  }
  if((GetStyle(h,Style)&Frame)==0)return raw.Rect;
  var old=SetThreadDpiAwarenessContext((IntPtr)(-4));
  try{
   if(!GetWindowRect(h,out physical)||DwmGetWindowAttribute(h,9,out visible,16)!=0||physical.Rect.Width<=0||physical.Rect.Height<=0)return raw.Rect;
   double sx=raw.Rect.Width/(double)physical.Rect.Width,sy=raw.Rect.Height/(double)physical.Rect.Height;
   inset=new Padding((int)Math.Round((visible.l-physical.l)*sx),(int)Math.Round((visible.t-physical.t)*sy),
    (int)Math.Round((physical.r-visible.r)*sx),(int)Math.Round((physical.b-visible.b)*sy));
   return Rectangle.FromLTRB(raw.l+inset.Left,raw.t+inset.Top,raw.r-inset.Right,raw.b-inset.Bottom);
  }finally{SetThreadDpiAwarenessContext(old);}
 }
 public static Rectangle[] Neighbors(PanelWindow owner,out Padding inset){
  VisibleFrame(owner.Handle,out inset);
  var list=new List<Rectangle>();
  foreach(var other in Application.OpenForms.OfType<PanelWindow>()){
   if(other==owner||!other.Visible||other.WindowState==FormWindowState.Minimized)continue;
   Padding unused;list.Add(VisibleFrame(other.Handle,out unused));
  }
  var arena=Active?target:FindEditor(owner.Handle,true);
  if(arena!=IntPtr.Zero&&IsWindowVisible(arena)&&!IsIconic(arena)){
   Padding unused;list.Add(VisibleFrame(arena,out unused));
  }
  return list.Where(r=>r.Width>0&&r.Height>0).ToArray();
 }

 static IntPtr Editor(IntPtr owner)=>FindEditor(owner,false);
 static IntPtr FindEditor(IntPtr owner,bool snap){
  var ids=new HashSet<uint>();
  foreach(var proc in Process.GetProcessesByName("Arena"))using(proc)ids.Add((uint)proc.Id);
  var candidates=new List<IntPtr>();var monitor=MonitorFromWindow(owner,2);
  EnumWindows((h,d)=>{
   uint id;GetWindowThreadProcessId(h,out id);
   if(!ids.Contains(id)||!IsWindowVisible(h)||IsIconic(h))return true;
   var text=new System.Text.StringBuilder(512);GetWindowText(h,text,text.Capacity);
   var title=text.ToString();
   if(title=="Resolume Arena"||title.StartsWith("Resolume Arena - ",StringComparison.OrdinalIgnoreCase))candidates.Add(h);
   return true;
  },IntPtr.Zero);
  if(candidates.Count==1)return candidates[0];
  var local=candidates.Where(h=>MonitorFromWindow(h,2)==monitor).ToList();
  if(!snap&&local.Count!=1)return IntPtr.Zero;
  // A second Arena monitor panel can have exactly the same title.
  try{
   string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Resolume Arena","Preferences","recentLayout.xml");
   using(var reader=System.Xml.XmlReader.Create(file,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null})){
    while(reader.Read())if(reader.NodeType==System.Xml.XmlNodeType.Element&&reader.Name=="Window"&&reader.GetAttribute("main")=="1"){
     int x,y;if(int.TryParse(reader.GetAttribute("x"),out x)&&int.TryParse(reader.GetAttribute("y"),out y)){
      if(snap){
       var matches=candidates.Where(h=>Monitor(h).Contains(x,y)).ToList();
       if(matches.Count==1)return matches[0];
       if(local.Count!=1)return IntPtr.Zero;
      }
      var r=Monitor(local[0]);r.Inflate(32,32);if(!r.Contains(x,y))return IntPtr.Zero;
     }
     break;
    }
   }
  }catch{return IntPtr.Zero;}
  return local.Count==1?local[0]:IntPtr.Zero;
 }
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
 static bool MoveEditor(IntPtr h,Rectangle bounds){
  Box pos;
  if(!GetWindowRect(h,out pos))return false;
  if(pos.Rect==bounds)return true;
  if(pos.Rect.Size!=bounds.Size){
   // Resize from inside the monitor: Windows rescales the coordinates of a
   // system-aware window that crosses to a monitor with another DPI.
   // Arena may still refuse a size, such as one below its minimum.
   var area=Monitor(h);
   if(!area.IsEmpty&&!area.Contains(pos.Rect.Location)&&!SlideEditor(h,area.Location))return false;
   if(!SetWindowPos(h,IntPtr.Zero,0,0,bounds.Width,bounds.Height,0x316)||!GetWindowRect(h,out pos)||pos.Rect.Size!=bounds.Size)return false;
  }
  return SlideEditor(h,bounds.Location);
 }
 // JUCE keeps its caption on screen in WM_WINDOWPOSCHANGING. Skip that message
 // (SWP_NOSENDCHANGING) to slide the hidden caption past the edge.
 static bool SlideEditor(IntPtr h,Point to){
  if(SlideOnce(h,to,to))return true;
  double scale=GetDpiForWindow(h)/96.0;
  if(scale<=0||scale==1)return false;
  int x=(int)Math.Round(to.X/scale),y=(int)Math.Round(to.Y/scale);
  foreach(int dy in new[]{0,-1,1})foreach(int dx in new[]{0,-1,1})
   if(SlideOnce(h,new Point(x+dx,y+dy),to))return true;
  return false;
 }
 static bool SlideOnce(IntPtr h,Point ask,Point to){
  Box pos;
  return SetWindowPos(h,IntPtr.Zero,ask.X,ask.Y,0,0,0x715)&&GetWindowRect(h,out pos)&&pos.l==to.X&&pos.t==to.Y;
 }
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point p);
 static bool Geometry(IntPtr h,out Rectangle frame,out Rectangle content){
  Box bounds,client;var origin=Point.Empty;
  frame=content=Rectangle.Empty;
  if(!GetWindowRect(h,out bounds)||!GetClientRect(h,out client)||!ClientToScreen(h,ref origin))return false;
  frame=bounds.Rect;content=new Rectangle(origin,client.Rect.Size);
  return content.Width>0&&content.Height>0&&frame.Contains(content);
 }
 static Rectangle Clamp(Rectangle r,Rectangle a){
  int w=Math.Min(a.Width,r.Width),h=Math.Min(a.Height,r.Height);
  return new Rectangle(Math.Max(a.Left,Math.Min(a.Right-w,r.Left)),Math.Max(a.Top,Math.Min(a.Bottom-h,r.Top)),w,h);
 }
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Box r);
 [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr h,IntPtr region,bool repaint);
 [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr h,IntPtr region);
 [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int x,int y,int r,int b);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr h,IntPtr rect,IntPtr region,uint flags);
 static IntPtr previousRegion;
 static Rectangle shown,outer;
 static bool running,clipped;
 static void ForgetRegion(){
  if(previousRegion!=IntPtr.Zero)DeleteObject(previousRegion);
  previousRegion=IntPtr.Zero;clipped=false;shown=outer=Rectangle.Empty;
 }
 static void Unclip(IntPtr h){
  if(clipped&&SetWindowRgn(h,previousRegion,true)!=0)previousRegion=IntPtr.Zero;
  ForgetRegion();
 }
 // Preserve the native non-client layout. JUCE uses its offsets for
 // screen-to-slider coordinates even after a style change. Only clip pixels.
 static bool Present(IntPtr h,Rectangle view){
  if(TryClip(h,view))return true;
  // Some JUCE builds constrain the outer rectangle to the monitor. Keep
  // the native title bar in that case, without changing any input offsets.
  Unclip(h);
  Rectangle frame,content;
  if(!MoveEditor(h,view)||!Geometry(h,out frame,out content)||frame!=view)return false;
  shown=view;outer=frame;
  return true;
 }
 static bool TryClip(IntPtr h,Rectangle view){
  Rectangle frame,content;
  if(!Geometry(h,out frame,out content))return false;
  if(clipped&&view==shown&&frame==outer&&content==view)return true;
  for(int pass=0;pass<2;pass++){
   int l=content.Left-frame.Left,t=content.Top-frame.Top;
   var desired=new Rectangle(view.Left-l,view.Top-t,view.Width+frame.Width-content.Width,view.Height+frame.Height-content.Height);
   var region=CreateRectRgn(l,t,l+view.Width,t+view.Height);
   if(region==IntPtr.Zero)return false;
   if(SetWindowRgn(h,region,false)==0){DeleteObject(region);return false;}
   clipped=true;
   if(!MoveEditor(h,desired)||!Geometry(h,out frame,out content))return false;
   if(content==view&&frame==desired){
    shown=content;outer=frame;
    RedrawWindow(h,IntPtr.Zero,IntPtr.Zero,0x185);
    return true;
   }
   if(content.Left-frame.Left==l&&content.Top-frame.Top==t)break;
  }
  return false;
 }
 static bool Hide(IntPtr h){return Start(h,Rectangle.Empty);}
 static bool Start(IntPtr h,Rectangle view){
  Box box;
  if(h==IntPtr.Zero||IsIconic(h)||!GetWindowRect(h,out box))return false;
  var area=Monitor(h);if(area.IsEmpty)return false;
  original=box.Rect;
  maximized=IsZoomed(h);GetWindowThreadProcessId(h,out pid);
  ForgetRegion();
  if(maximized)ShowWindow(h,9);
  previousRegion=CreateRectRgn(0,0,0,0);
  if(previousRegion!=IntPtr.Zero&&GetWindowRgn(h,previousRegion)==0){DeleteObject(previousRegion);previousRegion=IntPtr.Zero;}
  target=h;fitted=false;
  if(view.IsEmpty?TryClip(h,maximized?area:Clamp(original,area)):Present(h,view))return true;
  Restore();return false;
 }
 public static bool Restore(){
  if(!Active)return true;
  var old=SetThreadDpiAwarenessContext((IntPtr)(-4));
  try{
   Unclip(target);
   if(!maximized&&!MoveEditor(target,original))return false;
   if(maximized)ShowWindow(target,3);
   target=IntPtr.Zero;fitted=false;return true;
  }finally{SetThreadDpiAwarenessContext(old);}
 }
 // Only join an adjacent bottom row, preserving the user's horizontal split.
 internal static bool Row(Rectangle area,Rectangle a,Rectangle b,int top,out Rectangle left,out Rectangle right){
  left=a;right=b;
  if(Math.Abs(a.Left-area.Left)>4||Math.Abs(b.Right-area.Right)>4||Math.Abs(a.Right-b.Left)>5||
     Math.Abs(a.Bottom-b.Bottom)>4||a.Width<1||b.Width<1||top<area.Top+120)return false;
  int bottom=Math.Min(area.Bottom,Math.Max(a.Bottom,b.Bottom));
  if(bottom-top<300)return false;
  left=Rectangle.FromLTRB(area.Left,top,a.Right,bottom);
  right=Rectangle.FromLTRB(a.Right,top,area.Right,bottom);
  return true;
 }
 static void AlignRow(Rectangle area,List<IntPtr> panels,IntPtr anchor,bool manual){
  if(panels.Count!=2||panels.Any(h=>IsZoomed(h)||(GetStyle(h,Style)&Frame)!=0))return;
  Box a,b;
  var first=panels[0];var second=panels[1];
  if(!GetWindowRect(first,out a)||!GetWindowRect(second,out b))return;
  if(a.l>b.l){var tmp=first;first=second;second=tmp;var swap=a;a=b;b=swap;}
  Rectangle left,right;
  int top=manual?Math.Min(a.t,b.t):anchor==first?a.t:b.t;
  if(!Row(area,a.Rect,b.Rect,top,out left,out right))return;
  if(!manual&&Math.Abs(shown.Bottom-(anchor==first?b.t:a.t))>3)return;
  if(a.Rect!=left)SetWindowPos(first,IntPtr.Zero,left.X,left.Y,left.Width,left.Height,0x314);
  if(b.Rect!=right)SetWindowPos(second,IntPtr.Zero,right.X,right.Y,right.Width,right.Height,0x314);
 }

 public static Rectangle Free(Rectangle area,List<Rectangle> occupied){
  var blocks=occupied.Select(r=>Rectangle.Intersect(r,area)).Where(r=>r.Width>0&&r.Height>0).ToList();
  var xs=blocks.SelectMany(r=>new[]{r.Left,r.Right}).Concat(new[]{area.Left,area.Right}).Distinct().ToList();
  var ys=blocks.SelectMany(r=>new[]{r.Top,r.Bottom}).Concat(new[]{area.Top,area.Bottom}).Distinct().ToList();
  Rectangle best=Rectangle.Empty;
  foreach(int l in xs)foreach(int r in xs)foreach(int t in ys)foreach(int b in ys){
   if(r-l<320||b-t<120)continue;
   var box=Rectangle.FromLTRB(l,t,r,b);
   if(!blocks.Any(box.IntersectsWith)&&box.Width*box.Height>best.Width*best.Height)best=box;
  }
  return best;
 }
 public static void Fit(Form owner){Run(owner,true);}
 public static void Toggle(Form owner){Run(owner,false);}
 public static void Follow(Form owner){Run(owner,true,false);}
 static void Run(Form owner,bool fit,bool manual=true){
  if(running)return;
  running=true;
  try{RunOnce(owner,fit,manual);}finally{running=false;}
 }
 static void RunOnce(Form owner,bool fit,bool manual){
  if(Active&&!fit){if(!Restore())MessageBox.Show(owner,"Impossible de rétablir la bordure.","Arena");return;}
  string error=null;
  var handle=owner.Handle;
  var panels=Application.OpenForms.OfType<PanelWindow>().Where(f=>f.Visible&&f.WindowState!=FormWindowState.Minimized).Select(f=>f.Handle).ToList();
  var old=SetThreadDpiAwarenessContext((IntPtr)(-4));
  try{
   var h=Active?target:Editor(handle);
   if(h==IntPtr.Zero||IsIconic(h))error="Affiche l’éditeur principal de Resolume Arena sur le même écran que Dashboard.";
   else{
    var area=Monitor(h);var blocks=new List<Rectangle>();
    if(fit)AlignRow(area,panels,handle,manual);
    foreach(var hwnd in panels){Box r;if(GetWindowRect(hwnd,out r))blocks.Add(r.Rect);}
    var free=Free(area,blocks);
    if(fit&&free.IsEmpty)error="Laisse plus de place à Arena en réduisant les panneaux.";
    else if(!Active){
     if(!Start(h,fit?free:Rectangle.Empty))error="Arena a refusé la taille demandée. La fenêtre a été rétablie.";
     else fitted=fit;
    }else if(fit){
     if(Present(h,free))fitted=true;
     else{Restore();error="Arena a refusé la taille demandée. La fenêtre a été rétablie.";}
    }
   }
  }finally{SetThreadDpiAwarenessContext(old);}
  if(error!=null){if(fit)fitted=false;MessageBox.Show(owner,error,"Arena");}
  else if(fit&&!clipped)Application.OpenForms.OfType<App>().FirstOrDefault()?.Notice("Arena conserve sa bordure pour garder les clics alignés.");
 }
}



static class Sessions {
 public static string Folder(string name){
  var token=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(name??"")).TrimEnd('=').Replace('/','_').Replace('+','-');
  if(token.Length>120)token=token.Substring(0,120);
  return Path.Combine(Path.GetDirectoryName(Library.FileName),"Sessions","c-"+token);
 }
 public static void Write(string file,string json){
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  if(File.Exists(file)&&File.ReadAllText(file)==json)return;
  var tmp=file+"."+Guid.NewGuid().ToString("N");File.WriteAllText(tmp,json);
  if(File.Exists(file))File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);
 }
}
partial class App {
 bool UserSession=>!Testing&&Path.GetFileName(Library.FileName)=="presets.json";
 string SessionFile=>Path.Combine(Sessions.Folder(Profile),"deck-"+Scene.DeckId+".json");
 int checkpoint;
 string lastSession;
 bool corruptLayout,closeCommitted;
 void Checkpoint(){
  if(!UserSession||!Online||surface.Busy||unchecked((uint)(Environment.TickCount-checkpoint))<3500)return;
  checkpoint=Environment.TickCount;Remember();
 }
 string saveError;
 void Remember(){
  saveError=null;
  if(!UserSession||readOnly||corruptLayout||Scene==null||String.IsNullOrWhiteSpace(Scene.Name)||Scene.DeckId==0)return;
  try{
   var snap=CapturePreset("Dernière session");
   snap.Panels=Panels.ToDictionary(t=>t.Key,t=>t.Value.Copy());
   snap.Pins=Pins.ToList();snap.Stack=Pins.ToList();
   snap.Midi=mappings.Select(t=>t.Copy()).ToList();
   foreach(var order in Order)snap.Order[order.Key]=order.Value.ToList();
   // Only the layout participates in periodic saves. Arena owns live values.
   snap.Values.Clear();snap.Colors.Clear();
   var json=Json.Codec().Serialize(snap);
   if(lastSession!=json){Sessions.Write(SessionFile,json);lastSession=json;}
  }catch(Exception e){saveError=e.Message;Notice("Sauvegarde impossible · "+e.Message);}
 }
 void RestoreSession(){
  lastSession=null;corruptLayout=false;
  if(!UserSession||Scene==null||Scene.DeckId==0)return;
  try{
   string file=SessionFile;
   if(File.Exists(file)){
    Preset p;
    try{p=Json.Codec().Deserialize<Preset>(File.ReadAllText(file));}
    catch{
     File.Copy(file,file+".unreadable-"+DateTime.Now.Ticks);
     p=Json.Codec().Deserialize<Preset>(File.ReadAllText(file+".bak"));
    }
    if(p==null||p.Composition!=Profile||p.Stack==null)throw new InvalidDataException();
    // Global custom controls and MIDI can be newer than this deck's layout.
    p.Midi=null;p.Custom=null;p.Labels=null;
    Recall(p,false);Pins=p.Stack.Distinct().ToList();
    if(Scene.All.ContainsKey(p.Current??""))Current=p.Current;
    return;
   }
   var recovered=Custom.Keys.Concat(mappings.Select(m=>m.Board)).Where(Scene.All.ContainsKey).Distinct().ToList();
   foreach(var k in recovered)if(!Pins.Contains(k))Pins.Add(k);
   if(recovered.Count>0){surface.TileAll();surface.Fit();Notice("Panneaux retrouvés · "+Scene.Name);}
  }catch(Exception e){corruptLayout=true;Notice("Disposition protégée · "+e.Message);}
 }
 void SaveArena(){
  var request=(System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://127.0.0.1:"+actualPort+"/api/v1/parameter/by-id/"+Scene.Identity);
  request.AllowAutoRedirect=false;request.Proxy=null;request.Timeout=2000;request.ReadWriteTimeout=2000;
  using(var res=request.GetResponse())using(var reader=new StreamReader(res.GetResponseStream())){
   var data=Json.Codec().DeserializeObject(reader.ReadToEnd()) as Dictionary<string,object>;
   if(data.Id()!=Scene.Identity||data.Str("value")!=Scene.Name)throw new InvalidOperationException("La composition active a changé.");
  }
  string name=Scene.Name;
  if(name.Length>0&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0){
   var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Resolume Arena","Compositions",name+".avc");
   if(File.Exists(path)){
    var dir=Sessions.Folder(name);Directory.CreateDirectory(dir);
    File.Copy(path,Path.Combine(dir,"avant-fermeture.avc"),true);
   }
  }
  var save=(System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://127.0.0.1:"+actualPort+"/api/v1/composition/save");
  save.AllowAutoRedirect=false;save.Proxy=null;save.Method="POST";save.ContentLength=0;save.Timeout=12000;
  using(var response=(System.Net.HttpWebResponse)save.GetResponse()){
   if((int)response.StatusCode!=204&&(int)response.StatusCode!=200)throw new IOException("Arena n’a pas confirmé la sauvegarde.");
  }
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  base.OnFormClosing(e);
  if(e.Cancel||closeCommitted||!UserSession)return;
  Remember();
  if(saveError!=null&&MessageBox.Show(this,"Impossible de sauvegarder la disposition. "+saveError+"\nFermer quand même ?","Dashboard",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){e.Cancel=true;return;}
  if(!readOnly&&Online&&Scene!=null&&library.AutoSaveArena&&e.CloseReason==CloseReason.UserClosing){
   try{SaveArena();}
   catch(Exception ex){
    if(MessageBox.Show(this,"Arena n’a pas confirmé la sauvegarde de « "+Scene.Name+" ».\n"+ex.Message+"\nFermer Dashboard quand même ?","Sauvegarde Arena",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){e.Cancel=true;return;}
   }
  }
  closeCommitted=true;
 }
}




