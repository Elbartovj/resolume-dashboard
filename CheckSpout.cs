using System;using System.Drawing;using System.Diagnostics;using System.Threading;
class CheckSpout{[STAThread]static int Main(string[] a){
 System.IO.Directory.CreateDirectory("build");
 var names=Spout.Senders();foreach(var n in names){SpoutInfo i;Spout.Info(n,out i);Console.WriteLine(n+" "+i.Width+"x"+i.Height+" format "+i.Format);}
 if(names.Count==0){Console.WriteLine("aucun emetteur");return 2;}
 foreach(int want in new[]{300,900})using(var f=new SpoutFrame(names[0]){Want=want}){
  int got=0;var p=Process.GetCurrentProcess();var c=p.TotalProcessorTime;var t=Stopwatch.StartNew();double first=0;
  while(t.ElapsedMilliseconds<3000){f.Read(33);if(f.fresh){if(got++==0)first=t.ElapsedMilliseconds;}Thread.Sleep(8);}
  p.Refresh();Console.WriteLine("voulu "+want+" : "+(f.frame==null?"rien":f.frame.Width+"x"+f.frame.Height)+", "+got/3+" i/s, premiere image "+first+" ms, processeur "+((p.TotalProcessorTime-c).TotalMilliseconds/30).ToString("0.0")+" % coeur, "+f.Problem);
  if(got<30)return 1;f.frame.Save("build/spout-"+want+".png");}
 using(var f=new SpoutFrame("Emetteur absent")){for(int i=0;i<40;i++){if(f.Read(33))return 1;Thread.Sleep(10);}Console.WriteLine("absent OK");}

 // Repeated opening and closing must not leak handles or memory.
 var self=Process.GetCurrentProcess();int h0=0;
 for(int k=0;k<24;k++){using(var f=new SpoutFrame(names[0]){Want=400}){var t=Stopwatch.StartNew();while(!f.Read(33)&&t.ElapsedMilliseconds<2000)Thread.Sleep(5);if(!f.Read(33))return 1;}Thread.Sleep(60);GC.Collect();GC.WaitForPendingFinalizers();self.Refresh();if(k%6==5)Console.WriteLine("  handles "+self.HandleCount+", memoire "+self.PrivateMemorySize64/1048576+" Mo");if(k==5)h0=self.HandleCount;}
 Console.WriteLine("handles "+h0+" -> "+self.HandleCount);if(self.HandleCount>h0+40)return 1;
 // The real wall, with one pane on the sender and one on an absent sender.
 Library.FileName=System.IO.Path.GetFullPath("build/presets-spout.json");
 using(var app=new App(true))using(var wall=new PreviewWall(app)){
  var fl=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;var type=wall.GetType();
  var st=(WallState)type.GetField("state",fl).GetValue(wall);st.panes.Clear();
  st.panes.Add(new Pane{source=-10,key=names[0],title=Spout.Label(names[0]),x=520,y=430,w=900,h=506});
  st.panes.Add(new Pane{source=-10,key="Arena - Absent",title="Absent",x=1250,y=430,w=420,h=236});
  wall.ShowInTaskbar=false;wall.StartPosition=System.Windows.Forms.FormStartPosition.Manual;wall.Location=new Point(-9000,-9000);wall.Show();
  var c0=self.TotalProcessorTime;var t=Stopwatch.StartNew();while(t.ElapsedMilliseconds<4000){System.Windows.Forms.Application.DoEvents();Thread.Sleep(2);}
  self.Refresh();Console.WriteLine("matrice : processeur "+((self.TotalProcessorTime-c0).TotalMilliseconds/40).ToString("0.0")+" % coeur");
  using(var b=new Bitmap(wall.Width,wall.Height)){wall.DrawToBitmap(b,new Rectangle(Point.Empty,wall.Size));b.Save("build/spout-matrice.png");}
  var json=Json.Codec().Serialize(st);var back=Json.Codec().Deserialize<WallState>(json);if(back.panes[0].source!=-10||back.panes[0].key!=names[0])return 1;
 }
 return 0;}}
