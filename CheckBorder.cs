using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;
// Same rules as the Arena editor: the caption stays on screen, with a minimum size.
class Guarded:Form{
 [StructLayout(LayoutKind.Sequential)]struct Pos{public IntPtr h,after;public int x,y,cx,cy;public uint flags;}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x46){
   var p=(Pos)Marshal.PtrToStructure(m.LParam,typeof(Pos));
   if((p.flags&2)==0&&p.y<0)p.y=0;
   if((p.flags&1)==0){p.cx=Math.Max(700,p.cx);p.cy=Math.Max(400,p.cy);}
   Marshal.StructureToPtr(p,m.LParam,false);
  }
  base.WndProc(ref m);
 }
}
class CheckBorder{
 [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
 [StructLayout(LayoutKind.Sequential)]struct Box{public int l,t,r,b;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Box b);
 static object Call(string n,params object[] a)=>typeof(ArenaFrame).GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).Invoke(null,a);
 static T Get<T>(string n)=>(T)typeof(ArenaFrame).GetField(n,BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
 static string Rect(IntPtr h){Box b;GetWindowRect(h,out b);return b.l+","+b.t+","+b.r+","+b.b;}
 static bool failed;
 static void Is(bool ok,string s){Console.WriteLine((ok?"OK     ":"ECHEC  ")+s);failed|=!ok;}
 static void Try(IntPtr h,Rectangle view,string name){
  string before=Rect(h);
  bool ok=(bool)Call("Start",h,view);Application.DoEvents();
  Is(ok&&Get<bool>("clipped")&&(view.IsEmpty||Get<Rectangle>("shown")==view),name+" sans bordure   fenetre "+Rect(h)+"   visible "+Get<Rectangle>("shown"));
  Call("Restore");Application.DoEvents();Is(Rect(h)==before,name+" retabli "+before);
 }
 [STAThread]static void Main(string[] args){
  SetThreadDpiAwarenessContext((IntPtr)(-4));
  if(args.Length>0){
   var owner=Screen.PrimaryScreen;IntPtr arena;
   using(var f=new Form()){f.StartPosition=FormStartPosition.Manual;arena=(IntPtr)Call("Editor",f.Handle);}
   Is(arena!=IntPtr.Zero,"Arena trouvee");if(arena==IntPtr.Zero){Environment.ExitCode=1;return;}
   Box b;GetWindowRect(arena,out b);
   Try(arena,Rectangle.FromLTRB(b.l,b.t,b.r,b.b),"Arena");
   Try(arena,Rectangle.Empty,"Menu Arena sans bordure");
   // Successive fits, as when dragging the common edge.
   string start=Rect(arena);Call("Start",arena,new Rectangle(b.l,b.t,b.r-b.l,b.b-b.t));
   try{foreach(int d in new[]{60,120,0}){var v=new Rectangle(b.l,b.t,b.r-b.l,b.b-b.t-d);
    Is((bool)Call("Present",arena,v)&&Get<bool>("clipped")&&Get<Rectangle>("shown")==v,"hauteur "+v.Height);}}
   finally{Call("Restore");}
   Is(Rect(arena)==start,"Arena finale "+start);
  }else using(var f=new Guarded{StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(60,60,900,600),Opacity=.02,ShowInTaskbar=false}){
   f.Show();Application.DoEvents();
   Try(f.Handle,new Rectangle(0,0,1100,500),"Haut de l'ecran");
   Try(f.Handle,new Rectangle(200,150,1000,500),"Milieu");
   Try(f.Handle,Rectangle.Empty,"Menu Arena sans bordure");
   Is(!(bool)Call("Start",f.Handle,new Rectangle(0,0,500,200)),"taille minimale respectee");
  }
  Environment.ExitCode=failed?1:0;
 }
}
