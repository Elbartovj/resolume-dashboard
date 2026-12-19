using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
class Perf {
 [STAThread] static void Main(){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var a=new App(true)){
   var s=a.Controls.OfType<Surface>().Single();
   a.Scene=new Scene();
   for(int i=0;i<6;i++){
    string k="Layer"+i;
    var b=new Board{Key=k,Kind="Layer",Name="Layer "+i};
    for(int j=0;j<8;j++)b.Dials.Add(new Dial{Id=i*8+j+1,Slot="Link "+j,Name="Vitesse "+j,Value=.67});
    a.Scene.All.Add(k,b);a.Pins.Add(k);a.Panels[k]=new PanelState{X=8+i%3*300,Y=8+i/3*245,W=290,H=230};
   }
   var render=(Action<PaintEventArgs>)Delegate.CreateDelegate(typeof(Action<PaintEventArgs>),s,typeof(Surface).GetMethod("OnPaint",BindingFlags.NonPublic|BindingFlags.Instance));
   using(var bmp=new Bitmap(s.Width,s.Height))
   using(var g=Graphics.FromImage(bmp))
   using(var e=new PaintEventArgs(g,s.ClientRectangle)){
    foreach(bool magnet in new[]{false,true}){
     a.Magnet=magnet;
     for(int i=0;i<10;i++)render(e);
     foreach(bool changing in new[]{false,true}){
      var sw=Stopwatch.StartNew();
      for(int i=0;i<120;i++){
       a.Panels["Layer1"].Y=8+i%60;
       if(changing)a.Scene.All["Layer0"].Dials[1].Value=i/120.0;
       g.Clear(Color.Black);render(e);
      }
      Console.WriteLine("magnet={0} dial={1} ms/frame={2:F3}",magnet,changing,sw.Elapsed.TotalMilliseconds/120);
     }
    }
   }
  }
 }
}
