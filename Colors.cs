using System;
using System.IO;
using System.Xml;
using System.Net;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using J=System.Collections.Generic.Dictionary<string,object>;
using static Theme;

class PaletteFile{
 public string Name;
 public string[] Chips;
 public override string ToString()=>Name;
 public static PaletteFile Read(string file){
  var doc=new XmlDocument{XmlResolver=null};
  using(var r=XmlReader.Create(file,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4000000}))doc.Load(r);
  var chips=new List<string>();
  foreach(XmlElement c in doc.SelectNodes("(//ColorPalette)[1]//ParamChoice[@name='Colors']/Choice")){
   uint n;
   if(uint.TryParse(c.GetAttribute("value"),out n))chips.Add("#"+(n&255).ToString("x2")+((n>>8)&255).ToString("x2")+((n>>16)&255).ToString("x2")+(n>>24).ToString("x2"));
   else{
    string s=c.GetAttribute("name").Split(' ')[0].Replace("0x","#");
    if(Dial.IsColor(s))chips.Add(s);
   }
  }
  if(chips.Count==0)throw new InvalidDataException("Aucune palette Resolume dans ce fichier.");
  string name=doc.DocumentElement.GetAttribute("name");
  return new PaletteFile{Name=name==""?Path.GetFileNameWithoutExtension(file):name,Chips=chips.ToArray()};
 }
 public static IEnumerable<PaletteFile> Installed(){
  foreach(string app in new[]{"Resolume Arena","Resolume Avenue"}){
   string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),app,"Presets","Color Palettes");
   string[] files;
   try{files=Directory.GetFiles(dir,"*.xml");}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
   foreach(string path in files.OrderBy(s=>s)){
    PaletteFile p;try{p=Read(path);}catch(Exception){continue;}yield return p;
   }
  }
 }
}
partial class Dial {
 public Dial Mode;
 public bool PaletteMode=>Mode!=null&&Mode.Raw=="Palette";
 public int Version;
 public string PaintKey=>Kind=="ParamColor"?Raw+"|"+Mode?.Raw+"|"+Version:Raw;
}
partial class App {
 internal ColorWindow colors;
 public void OpenColors(Dial d){
  colors?.Close();colors=new ColorWindow(this,d);
  colors.FormClosed+=(s,e)=>colors=null;colors.Show(this);
 }
 public void LiveColor(Dial d,string hex){
  if(!d.PaletteMode)ApplyColor(d,hex);
 }
 internal Dictionary<string,string[]> Imported=>library.Imported;
 internal void Import(PaletteFile p){library.Imported[p.Name]=p.Chips;Persist();}
 readonly HashSet<long> writing=new HashSet<long>();
 internal async Task<string> WritePalette(Dial d,string[] chips){
  if(!Online||Testing||!d.PaletteMode||!Scene.Catalog.ContainsKey(d.Slot)||Scene.Catalog[d.Slot]!=d||chips.Length==0||!chips.All(Dial.IsColor))return "Palette indisponible.";
  if(!writing.Add(d.Id))return "Envoi en cours…";
  var source=link;
  try{
   string url="http://127.0.0.1:"+actualPort+"/api/v1/parameter/by-id/"+d.Id;
   using(var client=new WebClient{Proxy=null,Encoding=System.Text.Encoding.UTF8}){
    client.Headers[HttpRequestHeader.ContentType]="application/json";
    await client.UploadStringTaskAsync(new Uri(url),"PUT",Json.Codec().Serialize(new {palette=chips}));
    var json=await client.DownloadStringTaskAsync(new Uri(url));
    var obj=Json.Codec().DeserializeObject(json) as J;
    var read=(obj.Get("palette") as object[]??new object[0]).OfType<string>().ToArray();
    Dial current;
    if(source!=link||!Online||!Scene.Catalog.TryGetValue(d.Slot,out current)||current.Id!=d.Id)return "Cible modifiée.";
    if(!read.Select(ColorWindow.Expand).SequenceEqual(chips.Select(ColorWindow.Expand)))return "Arena n’a pas confirmé le changement de palette.";
    current.Swatches=read;current.Version++;dirty=true;return null;
   }
  }catch(Exception ex){return "Palette non confirmée · "+ex.Message;}
  finally{writing.Remove(d.Id);}
 }
}
class ColorWindow:Form{
 readonly App app;
 internal Dial d;
 readonly ListBox list=new ListBox();
 readonly Label status=new Label();
 readonly Panel strip=new Panel{AutoScroll=true,BackColor=Header};
 readonly TextBox search=new TextBox();
 readonly List<PaletteFile> files=new List<PaletteFile>();
 readonly bool palette;
 readonly Bitmap wheel=new Bitmap(224,224);
 double hue,sat,val,alpha;
 int gesture;
 string hex;
 public static string Expand(string s){
  if(s==null)return "";
  if(s.Length==4||s.Length==5)s="#"+String.Concat(s.Skip(1).Select(c=>new string(c,2)));
  return (s.Length==7?s+"ff":s).ToLowerInvariant();
 }
 static Color RGB(double h,double s,double v){
  double a=h*6;
  Func<int,int> channel=k=>(int)Math.Round(255*v*(1-s*Math.Max(0,Math.Min(1,Math.Min((k+a)%6,4-(k+a)%6)))));
  return Color.FromArgb(channel(5),channel(3),channel(1));
 }
 static Color Chip(string s)=>ColorTranslator.FromHtml(Expand(s).Substring(0,7));
 void SetHex(string color){
  hex=Expand(color);if(!Dial.IsColor(hex))hex="#ffffffff";
  Color c=Chip(hex);hue=c.GetHue()/360.0;
  double hi=Math.Max(c.R,Math.Max(c.G,c.B)),lo=Math.Min(c.R,Math.Min(c.G,c.B));
  sat=hi==0?0:1-lo/hi;val=hi/255;alpha=Convert.ToByte(hex.Substring(7),16)/255.0;Invalidate();
 }
 public void Rebind(){
  Dial next;
  if(!app.Scene.Catalog.TryGetValue(d.Slot,out next)||next.Id!=d.Id||next.PaletteMode!=palette){Close();return;}
  d=next;if(gesture==0)SetHex(d.Raw);
 }
 public ColorWindow(App owner,Dial target){
  app=owner;d=target;palette=d.PaletteMode;SetHex(d.Raw);
  Text=d.Display+"    /    "+(palette?"Preset de palette":"Couleur en direct");
  BackColor=Bg;ForeColor=White;Font=Regular;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
  FormBorderStyle=FormBorderStyle.FixedToolWindow;TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;
  if(app.Testing)Opacity=0;
  int x=palette?14:264;ClientSize=new Size(x+330,437);
  if(!palette)for(int j=0;j<224;j++)for(int i=0;i<224;i++){
   double dx=i-112,dy=j-112,r=Math.Sqrt(dx*dx+dy*dy)/111;
   if(r<=1)wheel.SetPixel(i,j,RGB((Math.Atan2(dy,dx)/Math.PI/2+1)%1,r,1));
  }
  search.SetBounds(x,42,204,26);search.BackColor=Tile;search.ForeColor=White;search.BorderStyle=BorderStyle.FixedSingle;
  search.TextChanged+=(s,e)=>Filter();
  var load=new Button{Text="Importer XML",FlatStyle=FlatStyle.Flat,BackColor=Tile,ForeColor=Mint};
  load.SetBounds(x+210,40,104,28);load.FlatAppearance.BorderSize=0;load.Click+=(s,e)=>LoadFiles();
  list.SetBounds(x,76,314,234);list.BackColor=Header;list.ForeColor=White;list.IntegralHeight=false;list.BorderStyle=BorderStyle.None;
  list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=29;list.DrawItem+=DrawRow;
  list.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&list.IndexFromPoint(e.Location)>=0)SelectFile();};
  list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;SelectFile();}};
  strip.SetBounds(x,318,314,67);
  status.SetBounds(14,393,ClientSize.Width-28,42);status.Font=Mini;status.ForeColor=Mint;
  Controls.AddRange(new Control[]{search,load,list,strip,status});
  files.AddRange(PaletteFile.Installed());files.AddRange(app.Imported.Select(k=>new PaletteFile{Name=k.Key,Chips=k.Value}));
  Filter();Preview(d.Swatches);
  status.Text=palette?"Clique sur un preset pour l’appliquer à Colorize.":"Glisse sur la roue ou clique sur une teinte pour l’envoyer en direct.";
  KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
  FormClosed+=(s,e)=>wheel.Dispose();
 }
 void Filter(){
  list.BeginUpdate();list.Items.Clear();
  list.Items.AddRange(files.Where(p=>p.Name.IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0).Cast<object>().ToArray());
  list.EndUpdate();
 }
 void LoadFiles(){
  using(var f=new OpenFileDialog{Filter="Palettes Resolume (*.xml)|*.xml",Multiselect=true}){
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   foreach(string path in f.FileNames)try{
    var p=PaletteFile.Read(path);app.Import(p);files.RemoveAll(k=>k.Name==p.Name);files.Insert(0,p);
    search.Clear();Filter();list.SelectedIndex=0;Preview(p.Chips);status.Text=p.Name+" importé. Clique sur la ligne pour le choisir.";
   }catch(Exception ex){MessageBox.Show(this,ex.Message,"Import impossible");}
  }
 }
 void DrawRow(object sender,DrawItemEventArgs e){
  if(e.Index<0)return;var p=(PaletteFile)list.Items[e.Index];var r=e.Bounds;
  Rect(e.Graphics,(e.State&DrawItemState.Selected)!=0?Color.FromArgb(40,78,68):Header,0,r.Y,r.Width,r.Height);
  Txt(e.Graphics,p.Name,7,r.Y,r.Width-121,r.Height,White,Mini);
  for(int i=0;i<104;i++)Rect(e.Graphics,Chip(p.Chips[i*p.Chips.Length/104]),r.Right-110+i,r.Y+6,1,17);
 }
 internal async void SelectFile(){
  var p=list.SelectedItem as PaletteFile;if(p==null)return;
  Preview(p.Chips);
  if(!palette){status.Text=p.Name+"    ·    Clique sur une teinte.";return;}
  status.Text="Envoi à Colorize…";list.Enabled=false;
  var error=await app.WritePalette(d,p.Chips);
  if(IsDisposed)return;list.Enabled=true;status.Text=error??("Palette confirmée   ·   "+p.Name);
  if(error!=null)Preview(d.Swatches);
 }
 void Preview(string[] chips){
  strip.SuspendLayout();while(strip.Controls.Count>0)strip.Controls[0].Dispose();
  int i=0;
  foreach(string chip in chips){
   var b=new Panel{BackColor=Chip(chip),Cursor=palette?Cursors.Default:Cursors.Hand};
   b.SetBounds(4+i%11*26,4+i/11*27,24,25);i++;
   if(!palette)b.Click+=(s,e)=>{SetHex(chip);app.LiveColor(d,hex);};
   strip.Controls.Add(b);
  }
  strip.ResumeLayout();
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  Txt(g,"PRESETS   /   PALETTES",palette?14:264,6,290,30,Mint,Bold);
  if(palette)return;
  Txt(g,"COULEUR   /   LIVE",16,6,228,30,Mint,Bold);
  g.DrawImageUnscaled(wheel,16,42);
  double angle=hue*2*Math.PI;
  int x=128+(int)(111*sat*Math.Cos(angle)),y=154+(int)(111*sat*Math.Sin(angle));
  using(var pen=new Pen(Color.Black,4))g.DrawEllipse(pen,x-6,y-6,12,12);
  using(var pen=new Pen(White,2))g.DrawEllipse(pen,x-6,y-6,12,12);
  for(int i=0;i<2;i++){
   int ty=291+i*43;double value=i==0?val:alpha;
   Txt(g,(i==0?"Luminosité":"Opacité")+"    "+(value*100).ToString("0")+" %",16,ty-22,225,20,White,Mini);
   var r=new Rectangle(16,ty,224,13);
   using(var brush=new LinearGradientBrush(r,i==0?Color.Black:Tile,RGB(hue,sat,i==0?1:val),0f))g.FillRectangle(brush,r);
   Rect(g,Mint,14+(int)(224*value),ty-2,4,17);
  }
  Rect(g,Chip(hex),16,360,96,26);Txt(g,hex.ToUpperInvariant(),122,360,132,26,White,Bold);
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(palette||e.Button!=MouseButtons.Left||e.X<12||e.X>244)return;
  int dx=e.X-128,dy=e.Y-154;
  gesture=dx*dx+dy*dy<=112*112?1:Math.Abs(e.Y-297)<13?2:Math.Abs(e.Y-340)<13?3:0;
  if(gesture!=0){Capture=true;UpdateColor(e.Location);}
 }
 protected override void OnMouseMove(MouseEventArgs e){if(gesture!=0)UpdateColor(e.Location);}
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)gesture=0;}
 protected override void OnMouseUp(MouseEventArgs e){gesture=0;Capture=false;}
 void UpdateColor(Point p){
  if(gesture==1){
   double dx=p.X-128,dy=p.Y-154;hue=(Math.Atan2(dy,dx)/Math.PI/2+1)%1;sat=Math.Min(1,Math.Sqrt(dx*dx+dy*dy)/111);
   if(val==0)val=1;
  }else{
   double n=Math.Max(0,Math.Min(1,(p.X-16)/224.0));if(gesture==2)val=n;else alpha=n;
  }
  hex="#"+(RGB(hue,sat,val).ToArgb()&0xffffff).ToString("x6")+((int)Math.Round(alpha*255)).ToString("x2");
  app.LiveColor(d,hex);Invalidate(new Rectangle(0,0,254,390));
 }
}
