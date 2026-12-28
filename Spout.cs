using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// One picture shown in the preview wall, whatever its transport.
abstract class Feed:IDisposable {
 public bool fresh;
 public Bitmap frame;
 public float aspect=16f/9;
 public int Want=512;                 // Width shown on screen, in pixels.
 public string Problem;
 public abstract bool Read(int period);
 public abstract void Dispose();
}
// Direct3D 11 through its COM tables, so that Dashboard stays a single file.
static class D3D {
 [StructLayout(LayoutKind.Sequential)]public struct Desc{public int Width,Height,Mips,Array,Format,Samples,Quality,Usage,Bind,Cpu,Misc;}
 [StructLayout(LayoutKind.Sequential)]public struct Mapped{public IntPtr Data;public int Row,Depth;}
 [DllImport("d3d11.dll")]static extern int D3D11CreateDevice(IntPtr adapter,int type,IntPtr software,int flags,IntPtr levels,int count,int sdk,out IntPtr device,out int level,out IntPtr context);
 [DllImport("dxgi.dll")]static extern int CreateDXGIFactory1(ref Guid id,out IntPtr factory);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int EnumFn(IntPtr self,int index,out IntPtr adapter);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int TextureFn(IntPtr self,ref Desc desc,IntPtr data,out IntPtr texture);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int ViewFn(IntPtr self,IntPtr resource,IntPtr desc,out IntPtr view);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int OpenFn(IntPtr self,IntPtr handle,ref Guid id,out IntPtr resource);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void DescFn(IntPtr self,out Desc desc);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void CopyFn(IntPtr self,IntPtr to,int toSub,int x,int y,int z,IntPtr from,int fromSub,IntPtr box);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void MipsFn(IntPtr self,IntPtr view);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void VoidFn(IntPtr self);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int MapFn(IntPtr self,IntPtr resource,int sub,int type,int flags,out Mapped mapped);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void UnmapFn(IntPtr self,IntPtr resource,int sub);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int AcquireFn(IntPtr self,ulong key,int ms);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int ReleaseFn(IntPtr self,ulong key);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int ShareFn(IntPtr self,IntPtr security,uint access,[MarshalAs(UnmanagedType.LPWStr)]string name,out IntPtr handle);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int AboutFn(IntPtr self,IntPtr desc);
 // Named, so that Arena can open the texture without knowing this process.
 public static IntPtr Share(IntPtr texture,string name){
  var id=new Guid("30961379-4609-4a41-998e-54fe567ee0c1");IntPtr resource,handle;
  Check(Marshal.QueryInterface(texture,ref id,out resource));
  try{Check(Fn<ShareFn>(resource,13)(resource,IntPtr.Zero,0x80000001,name,out handle));return handle;}finally{Marshal.Release(resource);}
 }
 // Number identifying the graphics card, also known to OpenGL.
 public static long Luid(IntPtr adapter){
  IntPtr d=Marshal.AllocHGlobal(512);
  try{return Fn<AboutFn>(adapter,8)(adapter,d)<0?0:Marshal.ReadInt64(d,296);}finally{Marshal.FreeHGlobal(d);}
 }
 public static readonly Guid TextureId=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"),KeyedId=new Guid("9d8e1289-d7b3-465f-8126-250e349af85d");
 static T Fn<T>(IntPtr o,int slot){return Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o),slot*IntPtr.Size));}
 static void Check(int hr){if(hr<0)throw new InvalidOperationException("Direct3D 0x"+hr.ToString("X8"));}
 public static void Release(ref IntPtr o){if(o!=IntPtr.Zero)Marshal.Release(o);o=IntPtr.Zero;}
 // A shared texture opens only on the graphics card that made it.
 public static List<IntPtr> Adapters(){
  var list=new List<IntPtr>();var id=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");IntPtr factory;
  if(CreateDXGIFactory1(ref id,out factory)<0)return list;
  var next=Fn<EnumFn>(factory,7);IntPtr a;
  for(int i=0;i<8&&next(factory,i,out a)>=0;i++)list.Add(a);
  Release(ref factory);return list;
 }
 public static bool Device(IntPtr adapter,out IntPtr device,out IntPtr context){int level;return D3D11CreateDevice(adapter,0,IntPtr.Zero,0x20,IntPtr.Zero,0,7,out device,out level,out context)>=0;}
 public static IntPtr Texture(IntPtr device,Desc d,IntPtr data){IntPtr t;Check(Fn<TextureFn>(device,5)(device,ref d,data,out t));return t;}
 public static IntPtr View(IntPtr device,IntPtr texture){IntPtr v;Check(Fn<ViewFn>(device,7)(device,texture,IntPtr.Zero,out v));return v;}
 public static IntPtr Open(IntPtr device,IntPtr handle){var id=TextureId;IntPtr t;return Fn<OpenFn>(device,28)(device,handle,ref id,out t)<0?IntPtr.Zero:t;}
 public static Desc Describe(IntPtr texture){Desc d;Fn<DescFn>(texture,10)(texture,out d);return d;}
 public sealed class Context {
  readonly IntPtr c;readonly CopyFn copy;readonly MipsFn mips;readonly VoidFn flush;readonly MapFn map;readonly UnmapFn unmap;
  public Context(IntPtr context){c=context;map=Fn<MapFn>(c,14);unmap=Fn<UnmapFn>(c,15);copy=Fn<CopyFn>(c,46);mips=Fn<MipsFn>(c,54);flush=Fn<VoidFn>(c,111);}
  // Part of a taller texture, starting at one row.
  public void Copy(IntPtr to,IntPtr from,int width,int row,int height){
   box[0]=0;box[1]=row;box[2]=0;box[3]=width;box[4]=row+height;box[5]=1;
   var pin=GCHandle.Alloc(box,GCHandleType.Pinned);
   try{copy(c,to,0,0,0,0,from,0,pin.AddrOfPinnedObject());}finally{pin.Free();}
  }
  readonly int[] box=new int[6];
  public void Copy(IntPtr to,IntPtr from,int sub){copy(c,to,0,0,0,0,from,sub,IntPtr.Zero);}
  public void Mips(IntPtr view){mips(c,view);}
  public void Flush(){flush(c);}
  // 1 ready, 0 the card is still working, -1 lost.
  public int Map(IntPtr t,out Mapped m){int hr=map(c,t,0,1,0x100000,out m);return hr>=0?1:hr==unchecked((int)0x887A000A)?0:-1;}
  public void Unmap(IntPtr t){unmap(c,t,0);}
 }
 public static bool Acquire(IntPtr keyed,int ms){return Fn<AcquireFn>(keyed,8)(keyed,0,ms)==0;}
 public static void Free(IntPtr keyed){Fn<ReleaseFn>(keyed,9)(keyed,0);}
}
struct SpoutInfo {public uint Handle;public int Width,Height,Format;}
static class Spout {
 internal static string List="SpoutSenderNames";
 public static bool Info(string name,out SpoutInfo info){
  info=new SpoutInfo();
  try{
   using(var file=MemoryMappedFile.OpenExisting(name,MemoryMappedFileRights.Read))using(var v=file.CreateViewAccessor(0,280,MemoryMappedFileAccess.Read)){
    info.Handle=v.ReadUInt32(0);info.Width=v.ReadInt32(4);info.Height=v.ReadInt32(8);info.Format=v.ReadInt32(12);
   }
   return info.Handle!=0&&info.Width>0&&info.Height>0&&info.Width<=16384&&info.Height<=16384;
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}catch(ArgumentException){return false;}
 }
 public static List<string> Senders(){
  var names=new List<string>();
  try{
   using(var file=MemoryMappedFile.OpenExisting(List,MemoryMappedFileRights.Read))using(var v=file.CreateViewStream(0,0,MemoryMappedFileAccess.Read)){
    var b=new byte[256];
    while(names.Count<256&&v.Read(b,0,256)==256){
     int n=Array.IndexOf(b,(byte)0);if(n<=0)break;
     string name=Encoding.Default.GetString(b,0,n);SpoutInfo info;
     if(Info(name,out info)&&!names.Contains(name))names.Add(name);
    }
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  names.Sort(StringComparer.CurrentCultureIgnoreCase);return names;
 }
 // Arena names its senders "Arena - <screen>".
 public static string Label(string name)=>name.StartsWith("Arena - ")?name.Substring(8):name;
}
// A picture taken from the graphics card at the size shown on screen. Only this
// small picture comes back to the processor, on a separate thread.
abstract class GpuFeed:Feed {
 static readonly List<GpuFeed> all=new List<GpuFeed>();
 static Thread worker;
 readonly object gate=new object();
 Bitmap back,ready;bool has,closed;float readyAspect;
 protected volatile bool alive;protected volatile int asked,interval=33;
 // Owned by the worker.
 protected IntPtr device,rawContext,staging;protected D3D.Context context;
 protected int wide,high,due,retry;protected bool pending,swap;protected float ratio=16f/9;
 protected void Start(){
  asked=due=retry=Environment.TickCount;
  lock(all){
   all.Add(this);
   if(worker==null){worker=new Thread(Loop){IsBackground=true,Name="Images"};worker.Start();}
  }
 }
 public override bool Read(int period){
  fresh=false;interval=period;asked=Environment.TickCount;Take();
  return alive&&frame!=null;
 }
 protected void Take(){lock(gate)if(has){var old=frame;frame=ready;ready=old;aspect=readyAspect;has=false;fresh=true;}}
 public override void Dispose(){lock(gate){closed=true;frame?.Dispose();ready?.Dispose();frame=ready=null;}}
 // Without this, every short wait lasts 16 ms.
 [DllImport("winmm.dll")]static extern int timeBeginPeriod(int ms);
 [DllImport("winmm.dll")]static extern int timeEndPeriod(int ms);
 static void Loop(){
  timeBeginPeriod(1);try{Work();}finally{timeEndPeriod(1);}
 }
 static void Work(){
  while(true){
   GpuFeed[] list;
   lock(all){
    if(all.Count==0){worker=null;return;}
    list=all.ToArray();
   }
   bool busy=false;
   foreach(var f in list){
    if(f.closed){try{f.Close();}finally{f.Finish();f.back?.Dispose();}lock(all)all.Remove(f);continue;}
    try{busy|=f.Step();}
    catch(Exception e){f.Close();f.alive=false;f.Problem=e.Message;f.retry=Environment.TickCount+1000;}
   }
   Thread.Sleep(busy?1:4);
  }
 }
 // True while the card is preparing a picture.
 protected abstract bool Step();
 protected virtual void Close(){
  D3D.Release(ref staging);context=null;D3D.Release(ref rawContext);D3D.Release(ref device);pending=false;
 }
 protected virtual void Finish(){}
 protected void Staging(int w,int h,int format){
  D3D.Release(ref staging);wide=w;high=h;
  staging=D3D.Texture(device,new D3D.Desc{Width=w,Height=h,Mips=1,Array=1,Format=format,Samples=1,Usage=3,Cpu=0x20000},IntPtr.Zero);
 }
 [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")]static extern void CopyPixels(IntPtr to,IntPtr from,UIntPtr length);
 int[] line;
 // First row of the picture to show, -1 when none is finished.
 protected virtual int Complete(IntPtr data,int row)=>0;
 protected virtual void Arrived(){}
 protected bool Collect(){
  D3D.Mapped m;int state=context.Map(staging,out m);
  if(state==0)return true;
  pending=false;if(state<0)throw new InvalidOperationException("Carte graphique indisponible");
  try{
   int top=Complete(m.Data,m.Row);if(top<0)return true;
   if(back==null||back.Width!=wide||back.Height!=high){back?.Dispose();back=new Bitmap(wide,high,PixelFormat.Format32bppRgb);}
   var d=back.LockBits(new Rectangle(0,0,wide,high),ImageLockMode.WriteOnly,back.PixelFormat);
   try{
    if(swap&&(line==null||line.Length!=wide))line=new int[wide];
    for(int y=0;y<high;y++){
     IntPtr from=IntPtr.Add(m.Data,(top+y)*m.Row),to=IntPtr.Add(d.Scan0,y*d.Stride);
     if(!swap){CopyPixels(to,from,(UIntPtr)(wide*4));continue;}
     Marshal.Copy(from,line,0,wide);
     for(int x=0;x<wide;x++){int p=line[x];line[x]=p&unchecked((int)0xFF00FF00)|(p&0xFF)<<16|(p>>16)&0xFF;}
     Marshal.Copy(line,0,to,wide);
    }
   }finally{back.UnlockBits(d);}
  }finally{context.Unmap(staging);}
  lock(gate){
   if(closed)return false;
   var old=ready;ready=back;back=old;readyAspect=ratio;has=true;
  }
  alive=true;Problem=null;Arrived();return false;
 }
}
// A Spout sender, reduced on the card by successive halvings.
class SpoutFrame:GpuFeed {
 const int Max=1024;
 readonly string name;
 IntPtr shared,keyed,small,view;
 SpoutInfo info;Mutex access;int level;
 public SpoutFrame(string sender){name=sender;Start();}
 protected override void Close(){
  D3D.Release(ref view);D3D.Release(ref small);D3D.Release(ref keyed);D3D.Release(ref shared);
  access?.Dispose();access=null;level=-1;base.Close();
 }
 bool Open(){
  Close();
  var adapters=D3D.Adapters();
  foreach(var a in adapters){
   if(shared==IntPtr.Zero&&D3D.Device(a,out device,out rawContext)){
    shared=D3D.Open(device,new IntPtr(unchecked((int)info.Handle)));
    if(shared==IntPtr.Zero){D3D.Release(ref rawContext);D3D.Release(ref device);}
   }
   var used=a;D3D.Release(ref used);
  }
  if(shared==IntPtr.Zero)return false;
  context=new D3D.Context(rawContext);
  var d=D3D.Describe(shared);
  int format=d.Format==90?87:d.Format==27?28:d.Format==91?87:d.Format==29?28:d.Format;
  if(format!=87&&format!=88&&format!=28)throw new InvalidOperationException("Format Spout non pris en charge");
  swap=format==28;info.Width=d.Width;info.Height=d.Height;ratio=(float)d.Width/d.Height;
  if((d.Misc&0x100)!=0){var id=D3D.KeyedId;Marshal.QueryInterface(shared,ref id,out keyed);}
  // Bind: shader view and render target, both required to build the reductions.
  small=D3D.Texture(device,new D3D.Desc{Width=d.Width,Height=d.Height,Mips=0,Array=1,Format=d.Format,Samples=1,Bind=0x28,Misc=1},IntPtr.Zero);
  view=D3D.View(device,small);
  try{access=Mutex.OpenExisting(name+"_SpoutAccessMutex");}catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}
  return true;
 }
 protected override bool Step(){
  int now=Environment.TickCount;
  if(now-asked>700){if(shared!=IntPtr.Zero)Close();return false;}
  if(pending)return Collect();
  if(now-due<0||now-retry<0)return false;
  SpoutInfo current;
  if(!Spout.Info(name,out current)){alive=false;Problem=null;if(shared!=IntPtr.Zero)Close();retry=now+300;return false;}
  if(shared==IntPtr.Zero||current.Handle!=info.Handle||current.Width!=info.Width||current.Height!=info.Height){
   info=current;if(!Open()){alive=false;Problem="Image Spout inaccessible";retry=now+1000;return false;}
  }
  int want=Math.Max(64,Math.Min(Max,Want)),next=0;
  while((info.Width>>(next+1))>=want||(info.Width>>next)>Max)next++;
  if(next!=level){
   level=next;Staging(Math.Max(1,info.Width>>level),Math.Max(1,info.Height>>level),D3D.Describe(small).Format);
  }
  bool held=false,locked=false;
  try{
   // The sender waits for this lock: only the copy is asked for while holding it.
   if(access!=null){try{held=access.WaitOne(4);}catch(AbandonedMutexException){held=true;}if(!held)return true;}
   if(keyed!=IntPtr.Zero){locked=D3D.Acquire(keyed,4);if(!locked)return true;}
   context.Copy(small,shared,0);context.Flush();
  }finally{if(locked)D3D.Free(keyed);if(held)access.ReleaseMutex();}
  if(level>0)context.Mips(view);
  context.Copy(staging,small,level);context.Flush();pending=true;
  due=now-due>interval?now+interval:due+interval;
  return true;
 }
}
// The Dash Preview effect. Dashboard creates a small texture, the effect
// copies its picture there, and nothing is read back inside Arena. The older
// transfer through memory stays for older effects and for other cards.
class DashFrame:GpuFeed {
 static int serial=Environment.TickCount&0xFFFFFF;
 readonly LocalFrame local;readonly MemoryMappedFile file;readonly MemoryMappedViewAccessor view;
 IntPtr texture,handle;
 const int Ring=5,Wide=640,Mark=2;
 volatile bool direct,held;volatile int changed;int set,size,last,refused;long card;
 public DashFrame(int id){
  local=new LocalFrame(id);
  file=MemoryMappedFile.CreateOrOpen(@"Local\DashViewV1_"+id,64+512*288*4);view=file.CreateViewAccessor(0,64);
  Start();
 }
 public bool Direct=>direct;
 public int ArenaFrames=>view.ReadInt32(36);
 public override bool Read(int period){
  if(direct){
   view.Write(20,period);view.Write(4,Environment.TickCount);
   return base.Read(period);
  }
  asked=Environment.TickCount;interval=period;
  // Between two sizes, keep the picture rather than an old one from memory.
  if(held&&asked-changed<600){view.Write(20,period);view.Write(4,asked);return base.Read(period);}
  held=false;
  bool ok=local.Read(period);fresh=local.fresh;
  if(ok){
   // LocalFrame keeps its own pictures: show a copy, disposed with this feed.
   if(fresh||frame==null||!alive){
    if(frame==null||frame.Width!=512||frame.Height!=288){frame?.Dispose();frame=new Bitmap(512,288,PixelFormat.Format32bppPArgb);}
    using(var g=Graphics.FromImage(frame)){g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;g.DrawImageUnscaled(local.frame,0,0);}
   }
   aspect=local.aspect;
  }
  return ok;
 }
 public override void Dispose(){base.Dispose();local.Dispose();}
 protected override void Finish(){view.Dispose();file.Dispose();}
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 protected override void Close(){
  if(direct){changed=Environment.TickCount;held=true;}
  direct=false;if(set!=0)view.Write(24,0);
  D3D.Release(ref texture);if(handle!=IntPtr.Zero)CloseHandle(handle);handle=IntPtr.Zero;
  set=0;blind=0;base.Close();
 }
 bool Open(long luid,int w,int h){
  Close();
  foreach(var a in D3D.Adapters()){
   if(device==IntPtr.Zero&&D3D.Luid(a)==luid)D3D.Device(a,out device,out rawContext);
   var used=a;D3D.Release(ref used);
  }
  if(device==IntPtr.Zero)return false;
  context=new D3D.Context(rawContext);
  int id=Interlocked.Increment(ref serial);
  texture=D3D.Texture(device,new D3D.Desc{Width=w,Height=(h+Mark)*Ring,Mips=1,Array=1,Format=28,Samples=1,Bind=0x28,Misc=0x802},IntPtr.Zero);
  handle=D3D.Share(texture,@"Local\DashTex_"+id);
  Staging(w,(h+Mark)*Ring,28);high=h;swap=true;card=luid;last=view.ReadInt32(56);
  view.Write(48,w);view.Write(52,h);Thread.MemoryBarrier();view.Write(24,id);set=id;return true;
 }
 protected override bool Step(){
  int now=Environment.TickCount;
  if(pending)return Collect();
  if(now-asked>700||now-retry<0)return false;
  long luid=view.ReadInt64(40);int w=view.ReadInt32(12),h=view.ReadInt32(16);
  // Until the effect has given its card and the size of its source, use memory.
  if(luid==0||view.ReadInt32(60)!=3||w<=0||h<=0||refused==Tag(luid))return false;
  // One size for good: opening a new texture can hold a frame of Arena.
  int wanted=Math.Min(Wide,Math.Max(16,w));
  if(set==0||luid!=card||wanted!=size||Math.Abs((float)w/h-ratio)>.001f){
   ratio=(float)w/h;size=wanted;
   int tall=Math.Max(16,Math.Min(2048,(int)Math.Round(wanted/ratio)));
   if(!Open(luid,wanted,tall)){refused=Tag(luid);return false;}
   retry=now+20;return false;
  }
  int answer=view.ReadInt32(28);
  if(answer==-set){refused=Tag(luid);Close();return false;}
  if(answer!=set){direct=false;return false;}
  newest=view.ReadInt32(56);
  if(newest==last){if(direct&&now-view.ReadInt32(8)>1400)alive=false;return false;}
  // Nothing readable after three seconds: go back to memory, never a still picture.
  if(direct)blind=0;
  else if(blind==0)blind=now|1;
  else if(now-blind>3000){refused=Tag(luid);Close();return false;}
  // All the places at once: asking again while the card is busy costs a turn.
  context.Copy(staging,texture,0);context.Flush();pending=true;first=!direct;
  return true;
 }
 bool first;int newest,blind;
 // How many pictures the card is behind the effect.
 public int Late;
 // Takes the newest picture whose number has arrived. Inside Arena the card can
 // be many pictures behind: look at what each place holds, not at what it should.
 protected override int Complete(IntPtr data,int row){
  int best=int.MaxValue,top=-1;
  for(int i=0;i<Ring;i++){
   int place=i*(high+Mark),mark=Marshal.ReadInt32(data,(place+high)*row);
   if((uint)mark>>24!=255)continue;
   int behind=(newest-mark)&0xFFFFFF;if(behind<best){best=behind;top=place;}
  }
  if(top>=0)Late=best;
  if(top<0||best>=newest-last)return -1;
  last=newest-best;return top;
 }
 static int Tag(long luid)=>luid.GetHashCode()|1;
 protected override void Arrived(){if(first){first=false;direct=true;}}
}
