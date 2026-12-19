using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
class Mock {
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 [STAThread] static void Main(string[] args){
  Library.FileName=Path.GetFullPath("mock-presets.json");
  new Library{Port=int.Parse(args[0])}.Save();
  var f=new App(false){Opacity=0,ShowInTaskbar=false};
  f.Shown+=async(s,e)=>{
   try{
    await Task.Delay(850);
    if(!f.Online||f.Scene.Name!="Mock")throw new Exception("offline");
    var surface=f.Controls.OfType<Surface>().Single();
    Action<int,int,int> mouse=(m,x,y)=>SendMessage(surface.Handle,m,(IntPtr)(m==514?0:1),(IntPtr)(x+(y<<16)));
    surface.Put(new[]{"main","Layer10"},new System.Drawing.Point(8,8));
    surface.TileAll();
    f.Controls.OfType<Button>().Single(b=>b.Text=="G").PerformClick();
    if(f.Panels.Values.Any(p=>p.Group!="Groupe 1"))throw new Exception("quick group");
    Console.WriteLine("G button OK");
    f.ToggleMidi();
    mouse(513,165,80);mouse(514,165,80);
    f.ReceiveMidi(0xb2|(74<<8)|(90<<16));
    var mapping=f.Mapping("main","Link 2");
    if(mapping==null||mapping.Channel!=3||mapping.Number!=74||mapping.Kind!=11)throw new Exception("CC learn");
    if(f.Scene.All["main"].Dials[1].Value!=.25)throw new Exception("MIDI learn changed live");
    f.Arm(f.Scene.All["main"],f.Scene.All["main"].Dials[2],false);f.ReceiveMidi(0x90|(54<<8)|(99<<16));
    f.Arm(f.Scene.All["Layer10"],f.Scene.All["Layer10"].Dials[2],false);f.ReceiveMidi(0x90|(54<<8)|(99<<16));
    f.Arm(f.Scene.All["main"],f.Scene.All["main"].Dials[3],false);f.ReceiveMidi(0xe4|(64<<16));
    f.ToggleMidi();
    f.ReceiveMidi(0xb1|(74<<8)|(127<<16));
    if(f.Scene.All["main"].Dials[1].Value!=.25)throw new Exception("wrong channel");
    f.ReceiveMidi(0xb2|(74<<8)|(127<<16));
    f.ReceiveMidi(0x90|(54<<8)|(64<<16));f.ReceiveMidi(0x90|(54<<8));f.ReceiveMidi(0x80|(54<<8));
    f.ReceiveMidi(0xe4|(127<<8)|(127<<16));
    if(f.Scene.All.Values.Any(b=>b.Dials.Skip(1).Take(3).Any(d=>d.Value!=1)))throw new Exception("MIDI group");
    if(Library.Load().Midi["Mock"].Count!=4)throw new Exception("MIDI storage");
    Console.WriteLine("MIDI Learn / channels / CC / note toggle / pitch bend / grouped / persistence OK");
    mouse(513,55,80);mouse(512,55,40);mouse(514,55,40);
    await Task.Delay(200);
    f.Controls.OfType<Button>().Single(b=>b.Text=="Suivre Arena").PerformClick();
    await Task.Delay(500);
    if(f.Current!="Layer10")throw new Exception("selection "+f.Current);
    f.Organize=true;mouse(513,55,80);mouse(512,160,80);mouse(514,160,80);
    if(f.Ordered(f.Scene.All["main"])[0].Slot!="Link 2")throw new Exception("order");
    f.ReceiveMidi(0xb2|(74<<8));if(f.Scene.All["main"].Dials[1].Value!=0)throw new Exception("reordered CC");
    Console.WriteLine("Drag / follow / order / reordered MIDI OK");
    f.Organize=false;surface.Put(new[]{"main","Layer10"},new System.Drawing.Point(8,8));surface.TileAll();
    mouse(513,4,4);mouse(512,490,300);mouse(514,490,300);
    if(surface.Selection.Count!=2)throw new Exception("rectangle");
    int y1=f.Panels["main"].Y,y2=f.Panels["Layer10"].Y;
    mouse(513,120,23);mouse(512,120,52);mouse(514,120,52);
    if(f.Panels["main"].Y!=y1+29||f.Panels["Layer10"].Y!=y2+29)throw new Exception("move");
    surface.Tint(System.Drawing.Color.Red);
    if(f.Panels.Values.Any(p=>p.Tint!=System.Drawing.Color.Red.ToArgb()))throw new Exception("tint");
    f.Magnet=true;
    mouse(513,120,52);mouse(512,120,26);mouse(514,120,26);
    if(f.Panels["main"].Y!=8)throw new Exception("snap "+f.Panels["main"].Y);
    f.Magnet=false;
    int right=f.Panels["main"].W+1;
    mouse(513,right,161);mouse(512,right-80,191);mouse(514,right-80,191);
    if(f.Panels["main"].W!=right-81)throw new Exception("resize "+f.Panels["main"].W);
    surface.ZoomBy(2,new System.Drawing.Point(100,60));
    if(surface.PanX!=50||surface.PanY!=30||surface.Zoom!=2)throw new Exception("anchor");
    surface.View(2,0,0);
    int priorW=f.Panels["main"].W;
    mouse(513,22,22);mouse(512,62,38);mouse(514,62,38);
    if(f.Panels["main"].X!=28||f.Panels["main"].Y!=16||f.Panels["main"].W!=priorW-20)throw new Exception("zoom grip");
    mouse(519,200,120);mouse(512,240,100);mouse(520,240,100);
    if(surface.PanX!=-20||surface.PanY!=10)throw new Exception("middle pan");
    surface.Fit();if(surface.Zoom<=0)throw new Exception("fit");
    Console.WriteLine("Zoom / anchor / top-left resize / pan / fit OK");
    surface.CloseSelection();if(f.VisibleBoards().Count!=0)throw new Exception("close");
    Console.WriteLine("Rectangle / move / tint / snap / resize / close OK");
    await Task.Delay(900);
    if(f.Scene.Name!="Autre composition"||f.Current!="main"||f.Scene.All.ContainsKey("Layer10")||!f.Scene.All.ContainsKey("Layer20"))throw new Exception("switch");
    if(f.Mapping("main","Link 2")!=null)throw new Exception("mapping leak");
    Console.WriteLine("Automatic composition switch OK");
   }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
   f.Close();
  };
  Application.Run(f);
 }
}





