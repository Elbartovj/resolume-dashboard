using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
class CheckRename {
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 static void Is(bool ok,string what){if(!ok)throw new Exception(what);Console.WriteLine("OK  "+what);}
 static void Shot(Control c,string name){using(var b=new Bitmap(c.Width,c.Height)){c.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(name);}}
 [STAThread] static void Main(string[] args){
  Directory.CreateDirectory("build");Library.FileName=Path.GetFullPath("build/test-presets.json");
  if(File.Exists(Library.FileName))File.Delete(Library.FileName);
  new Library{Port=int.Parse(args[0])}.Save();
  string id=null,slot=null;
  for(int pass=0;pass<2;pass++){
   int run=pass;
   var f=new App(false){Opacity=.01,ShowInTaskbar=false};
   f.Shown+=async(s,e)=>{
    try{
     await Task.Delay(900);Is(f.Online,"connexion");
     var surface=f.Controls.OfType<Surface>().Single();
     if(run==1){Is(f.CommandLabel(id,slot)=="Mon flash","nom relu apres redemarrage");f.Close();return;}
     f.NewPanel();id=f.TargetPanel;
     var d=f.Scene.ById[403];slot=d.Slot;string original=d.Name;
     f.AddCustom(d,id);f.AddCustom(f.Scene.ById[404],id);
     f.NewPanel();var other=f.TargetPanel;f.AddCustom(d,other);
     surface.TileAll();await Task.Delay(100);
     Func<ContextMenuStrip> open=()=>f.CommandMenu(f.Scene.All[id],d);
     Action<string> click=text=>{var m=open();var it=m.Items.Cast<ToolStripItem>().Single(i=>i.Text.StartsWith(text));it.PerformClick();if(!m.IsDisposed)m.Close();};
     Func<TextBox> box=()=>surface.Controls.OfType<TextBox>().Single();
     Is(open().Items.Count==2,"menu Renommer / Retirer");
     click("Renommer");await Task.Delay(150);
     Is(surface.Editing&&box().Text==original,"champ ouvert et prerempli");
     Shot(surface,"build/Edition.png");
     box().Text="Mon flash";SendMessage(box().Handle,256,(IntPtr)13,IntPtr.Zero);
     Is(f.CommandLabel(id,slot)=="Mon flash"&&!surface.Editing,"Entree valide");
     Is(d.Name==original&&f.CommandLabel(other,slot)==null,"autre panneau inchange");
     await Task.Delay(100);Shot(surface,"build/Renomme.png");
     surface.BeginRename(id,slot);box().Text="Non";SendMessage(box().Handle,256,(IntPtr)27,IntPtr.Zero);
     Is(f.CommandLabel(id,slot)=="Mon flash","Echap annule");
     Is(open().Items.Count==3,"menu Retablir");
     click("Rétablir");Is(f.CommandLabel(id,slot)==null,"nom d'origine");
     surface.BeginRename(id,slot);box().Text="Temporaire";surface.EndEdit(true);
     click("Retirer");f.AddCustom(d,id);
     Is(f.CommandLabel(id,slot)==null,"retrait efface le nom");
     surface.BeginRename(id,slot);box().Text="Mon flash";surface.EndEdit(true);
     surface.BeginRename(id);box().Text="Panneau A";surface.EndEdit(true);
     Is(f.PanelName(id,"")=="Panneau A"&&f.CommandLabel(id,slot)=="Mon flash","titre du panneau independant");
     Is(Library.Load().Labels[f.Profile][id][slot]=="Mon flash","fichier");
    }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
    f.Close();
   };
   if(run==0)Application.Run(f);else f.ShowDialog();
  }
 }
}
