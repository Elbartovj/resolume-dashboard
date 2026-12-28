using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.WebSockets;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using J=System.Collections.Generic.Dictionary<string,object>;

static class Json {
 public static JavaScriptSerializer Codec()=>new JavaScriptSerializer{MaxJsonLength=128*1024*1024,RecursionLimit=200};
 public static object Get(this J j,string k){object o;return j!=null&&j.TryGetValue(k,out o)?o:null;}
 public static J Obj(this J j,string k)=>j.Get(k) as J;
 public static string Str(this J j,string k)=>Convert.ToString(j.Get(k));
 public static long Id(this J j)=>Convert.ToInt64(j.Get("id"));
 public static IEnumerable<J> Items(this J j,string k)=>(j.Get(k) as object[]??new object[0]).OfType<J>();
}
// Arena sends the whole composition, tens of megabytes on a large project.
// Same result as JavaScriptSerializer.DeserializeObject, read from UTF-8 bytes.
sealed class FastJson {
 readonly byte[] s;readonly int end;int i;
 readonly string[] names=new string[4096];
 FastJson(byte[] data,int length){s=data;end=length;}
 public static object Parse(byte[] data,int length){
  var p=new FastJson(data,length);
  if(length>2&&data[0]==0xEF&&data[1]==0xBB&&data[2]==0xBF)p.i=3;
  var v=p.Value(0);if(p.Next()!=0)throw p.Error();return v;
 }
 // Composition message without what Scene ignores: the second copy of every
 // layer inside its group, and the content of the empty clips.
 public static object Composition(byte[] data,int length){
  var p=new FastJson(data,length){lean=true};
  if(length>2&&data[0]==0xEF&&data[1]==0xBB&&data[2]==0xBF)p.i=3;
  var v=p.Value(0);if(p.Next()!=0)throw p.Error();return v;
 }
 bool lean;
 // Moves past one value without building it.
 void Skip(){
  byte c=Next();
  if(c=='"'){SkipText();return;}
  if(c!='{'&&c!='['){
   int from=i;
   while(i<end&&s[i]>32&&s[i]!=','&&s[i]!='}'&&s[i]!=']')i++;
   if(i==from)throw Error();return;
  }
  int depth=0;
  while(i<end){
   c=s[i];
   if(c=='"'){SkipText();continue;}
   i++;
   if(c=='{'||c=='[')depth++;
   else if((c=='}'||c==']')&&--depth==0)return;
  }
  throw Error();
 }
 void SkipText(){
  i++;
  while(i<end){byte c=s[i++];if(c=='"')return;if(c==92)i++;}
  throw Error();
 }
 // Reads only one property of an object, then moves past the object.
 J Only(string wanted){
  if(Next()!='{')throw Error();
  var o=new J();i++;
  if(Next()=='}'){i++;return o;}
  while(true){
   if(Next()!='"')throw Error();
   string k=Text(true);
   if(Next()!=':')throw Error();
   i++;if(k==wanted)o[k]=Value(1);else Skip();
   byte c=Next();i++;
   if(c=='}')return o;if(c!=',')throw Error();
  }
 }
 object[] Reduced(bool clips,int depth){
  var a=new List<object>();i++;
  if(Next()==']'){i++;return a.ToArray();}
  while(true){
   int from=i;
   if(Next()!='{')a.Add(Value(depth+1));
   else{
    var o=Only(clips?"connected":"id");
    if(clips&&o.Obj("connected").Str("value")!="Empty"){i=from;a.Add(Value(depth+1));}
    else a.Add(o);
   }
   byte c=Next();i++;
   if(c==']')return a.ToArray();if(c!=',')throw Error();
  }
 }
 public static object Parse(string json){var b=Encoding.UTF8.GetBytes(json);return Parse(b,b.Length);}
 Exception Error()=>new InvalidDataException("JSON, position "+i);
 byte Next(){while(i<end&&s[i]<=32)i++;return i<end?s[i]:(byte)0;}
 object Word(string w,object v){
  if(i+w.Length>end)throw Error();
  foreach(char c in w)if(s[i++]!=c)throw Error();
  return v;
 }
 object Value(int depth){
  if(depth>200)throw Error();
  byte c=Next();
  switch(c){
   case (byte)'{':{
    var o=new J();i++;
    if(Next()=='}'){i++;return o;}
    while(true){
     if(Next()!='"')throw Error();
     string k=Text(true);
     if(Next()!=':')throw Error();
     i++;
     // Root 0, layers or layergroups array 1, one layer or group 2.
     if(lean&&depth==2&&(k=="clips"||k=="layers")&&Next()=='[')o[k]=Reduced(k=="clips",depth+1);
     else o[k]=Value(depth+1);
     c=Next();i++;
     if(c=='}')return o;if(c!=',')throw Error();
    }
   }
   case (byte)'[':{
    var a=new List<object>();i++;
    if(Next()==']'){i++;return a.ToArray();}
    while(true){
     a.Add(Value(depth+1));c=Next();i++;
     if(c==']')return a.ToArray();if(c!=',')throw Error();
    }
   }
   case (byte)'"':return Text(false);
   case (byte)'t':return Word("true",true);
   case (byte)'f':return Word("false",false);
   case (byte)'n':return Word("null",null);
   default:return Number();
  }
 }
 object Number(){
  int from=i;bool whole=true,exponent=false;
  while(i<end){
   byte c=s[i];
   if(c>='0'&&c<='9'||c=='-'||c=='+'){}
   else if(c=='.')whole=false;
   else if(c=='e'||c=='E'){whole=false;exponent=true;}
   else break;
   i++;
  }
  int n=i-from;if(n==0)throw Error();
  if(whole&&n<=18){
   int k=from;bool minus=s[k]=='-';if(minus)k++;
   if(k==i)throw Error();
   long v=0;for(;k<i;k++){int d=s[k]-'0';if(d<0||d>9)throw Error();v=v*10+d;}
   if(minus)v=-v;
   if(v>=int.MinValue&&v<=int.MaxValue)return (int)v;return v;
  }
  string t=Encoding.ASCII.GetString(s,from,n);
  var culture=System.Globalization.CultureInfo.InvariantCulture;
  if(!exponent){
   long l;if(whole&&long.TryParse(t,System.Globalization.NumberStyles.Integer,culture,out l))return l;
   decimal m;if(decimal.TryParse(t,System.Globalization.NumberStyles.Number,culture,out m))return m;
  }
  double r;if(double.TryParse(t,System.Globalization.NumberStyles.Float,culture,out r))return r;
  throw Error();
 }
 string Text(bool name){
  int from=++i;uint hash=17;
  while(i<end&&s[i]!='"'&&s[i]!=92){hash=hash*31+s[i];i++;}
  if(i>=end)throw Error();
  if(s[i]=='"'){
   int n=i-from;i++;if(n==0)return "";
   if(!name)return Encoding.UTF8.GetString(s,from,n);
   // Property names repeat thousands of times. Keep one copy of each.
   string known=names[hash&4095];
   if(known!=null&&known.Length==n){
    int k=0;while(k<n&&known[k]==s[from+k])k++;
    if(k==n)return known;
   }
   return names[hash&4095]=Encoding.UTF8.GetString(s,from,n);
  }
  var b=new StringBuilder(Encoding.UTF8.GetString(s,from,i-from));
  while(true){
   if(i>=end)throw Error();
   byte c=s[i];
   if(c=='"'){i++;return b.ToString();}
   if(c==92){
    if(++i>=end)throw Error();
    c=s[i++];
    switch(c){
     case (byte)'n':b.Append('\n');break;case (byte)'t':b.Append('\t');break;case (byte)'r':b.Append('\r');break;
     case (byte)'b':b.Append('\b');break;case (byte)'f':b.Append('\f');break;
     case (byte)'"':case 92:case (byte)'/':b.Append((char)c);break;
     case (byte)'u':{
      if(i+4>end)throw Error();
      ushort u;if(!ushort.TryParse(Encoding.ASCII.GetString(s,i,4),System.Globalization.NumberStyles.AllowHexSpecifier,null,out u))throw Error();
      b.Append((char)u);i+=4;break;
     }
     default:throw Error();
    }
   }else{
    int run=i;while(i<end&&s[i]!='"'&&s[i]!=92)i++;
    b.Append(Encoding.UTF8.GetString(s,run,i-run));
   }
  }
 }
}
partial class Dial {
 public long Id; public string Slot,Name; public double Value;
}
class Board {
 public string Key,Kind,Name,Parent;
 public int Row,Col,PreviewChannel=-1; public bool HiddenTap;
 public long Select;
 public bool Selected,Playing;
 public List<Dial> Dials=new List<Dial>();
 public string Caption=> Kind=="Clip"?"L"+Row+"  ·  C"+Col:Kind=="Layer"?"L"+Row:Kind;
}
partial class Scene {
 public Dictionary<string,Board> All=new Dictionary<string,Board>();
 public List<Board> List=new List<Board>();
 public Dictionary<long,Board> Select=new Dictionary<long,Board>();
 public Dictionary<long,Dial> Params=new Dictionary<long,Dial>();
 public string Name,Deck;
 public long Identity,DeckId;
 Board Add(J data,string kind,int row=0,int col=0,string parent=null){
  var sel=data.Obj("selected");
  string name=data.Obj("name").Str("value").Replace("#",row.ToString());
  var b=new Board{Key=kind=="Composition"?"main":kind+data.Id(),Kind=kind,Row=row,Col=col,Parent=parent,
    Name=String.IsNullOrWhiteSpace(name)?kind+" "+(col>0?col:row):name,Select=sel.Id(),Selected=sel.Str("value")=="True",
    Playing=data.Obj("connected").Str("value").StartsWith("Connected")};
  if(kind!="Clip")foreach(var effect in data.Obj("video").Items("effects")){
   if(effect.Str("name")!="Dash Preview"||effect.Obj("bypassed").Str("value")=="True")continue;
   if(effect.Obj("params").Obj("Source")==null)b.HiddenTap=true;
   int ch;
   if(int.TryParse(effect.Obj("params").Obj("Source").Str("index"),out ch)&&ch>=0&&ch<97)b.PreviewChannel=ch;
  }
  foreach(var pair in data.Obj("dashboard")??new J()){
   J p=pair.Value as J;if(p.Id()==0)continue;
   string alt=p.Obj("view").Str("alternative_name");
   var d=new Dial{Slot=pair.Key,Name=String.IsNullOrWhiteSpace(alt)?pair.Key:alt,Value=Convert.ToDouble(p.Get("value")),Id=p.Id()};
   b.Dials.Add(d);Params[d.Id]=d;
  }
  IndexBoard(b,data);
  All[b.Key]=b;List.Add(b);
  if(b.Select>0)Select[b.Select]=b;
  return b;
 }
 public static Scene Parse(J root){
  var s=new Scene{Name=root.Obj("name").Str("value"),Identity=root.Obj("name").Id()};
  var active=root.Items("decks").FirstOrDefault(d=>d.Obj("selected").Str("value")=="True");
  s.Deck=active.Obj("name").Str("value");s.DeckId=active.Id();
  s.Add(root,"Composition");
  var groups=root.Items("layergroups").ToList();
  var layers=root.Items("layers").ToList();
  var membership=new Dictionary<long,J>();
  foreach(var g in groups)foreach(var layer in g.Items("layers"))membership[layer.Id()]=g;
  for(int i=layers.Count-1;i>=0;i--){
   J layer=layers[i],group;string parent=null;
   if(membership.TryGetValue(layer.Id(),out group)){
    parent="Groupe"+group.Id();
    if(!s.All.ContainsKey(parent))s.Add(group,"Groupe",groups.IndexOf(group)+1);
   }
   var l=s.Add(layer,"Layer",i+1,0,parent);int col=0;
   foreach(var clip in layer.Items("clips")){
    col++;
    if(clip.Obj("connected").Str("value")=="Empty"||clip.Obj("dashboard")==null)continue;
    s.Add(clip,"Clip",i+1,col,l.Key);
   }
  }
  foreach(var g in groups)if(!s.All.ContainsKey("Groupe"+g.Id()))s.Add(g,"Groupe",groups.IndexOf(g)+1);
  return s;
 }
}
class PanelState {
 public int X,Y,W,H,Tint; public string Group,Title;
 public PanelState Copy()=>(PanelState)MemberwiseClone();
}
class Preset {
 public string ActiveBank;
 public Dictionary<string,MidiAssignment> Switches;
 public Dictionary<string,List<string>> Custom;
 public Dictionary<string,Dictionary<string,string>> Labels;
 public List<MidiAssignment> Midi;
 public float Zoom=1;public int PanX,PanY;
 public Dictionary<string,PanelState> Panels;
 public List<string> Stack,Muted;
 public string Name,Composition,Current; public bool Compact,Magnet;
 public List<string> Pins=new List<string>();
 public Dictionary<string,List<string>> Order=new Dictionary<string,List<string>>();
 public Dictionary<string,string> Colors=new Dictionary<string,string>();
 public Dictionary<string,Dictionary<string,double>> Values=new Dictionary<string,Dictionary<string,double>>();
 public List<string> Folded=new List<string>();
}
class Library {
 public Dictionary<string,string[]> Imported=new Dictionary<string,string[]>();
 public Dictionary<string,Dictionary<string,string>> Names=new Dictionary<string,Dictionary<string,string>>();
 public Dictionary<string,Dictionary<string,List<string>>> Custom=new Dictionary<string,Dictionary<string,List<string>>>();
 public Dictionary<string,Dictionary<string,Dictionary<string,string>>> Labels=new Dictionary<string,Dictionary<string,Dictionary<string,string>>>();
 public string MidiDevice;
 public Dictionary<string,List<MidiAssignment>> Midi=new Dictionary<string,List<MidiAssignment>>();
 public int Port=0;public bool AutoSaveArena=true;
 public int ResolvePort(){
  if(Port>0)return Port;
  foreach(string app in new[]{"Resolume Arena","Resolume Avenue"}){
   try{
    string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),app,"Preferences","server.xml");
    using(var reader=System.Xml.XmlReader.Create(file,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null})){
     reader.MoveToContent();int p;
     if(reader.GetAttribute("enabled")!="0"&&int.TryParse(reader.GetAttribute("port"),out p)&&p>0&&p<65536)return p;
    }
   }catch(Exception){}
  }
  return 8080;
 }
 public List<Preset> Presets=new List<Preset>();
 public static string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ArenaDashboard","presets.json");
 public static Library Load(){
  if(!File.Exists(FileName))return new Library();
  var lib=Json.Codec().Deserialize<Library>(File.ReadAllText(FileName));
  if(lib==null||lib.Presets==null||lib.Port<0||lib.Port>65535)throw new InvalidDataException();
  return lib;
 }
 public void Save(){
  Directory.CreateDirectory(Path.GetDirectoryName(FileName));
  string tmp=FileName+"."+Guid.NewGuid()+".tmp";
  File.WriteAllText(tmp,Json.Codec().Serialize(this));
  if(File.Exists(FileName))File.Replace(tmp,FileName,FileName+".bak");
  else File.Move(tmp,FileName);
 }
}
class Link:IDisposable {
 public Action<Scene> Update;
 public Action<long,string[]> PaletteChanged;
 public Action<long,object,bool,string> Change;
 public Action<string> Status;
 public Action<long> Removed;
 readonly int port;
 readonly CancellationTokenSource cancel=new CancellationTokenSource();
 ClientWebSocket socket;
 readonly SemaphoreSlim mutex=new SemaphoreSlim(1);
 public bool Ready=>socket!=null&&socket.State==WebSocketState.Open;
 public Link(int p){port=p;}
 public async Task Run(){
  var ct=cancel.Token;
  while(!ct.IsCancellationRequested){
   using(var ws=new ClientWebSocket()){
    try{
     socket=ws;ws.Options.Proxy=null;
     await ws.ConnectAsync(new Uri("ws://127.0.0.1:"+port+"/api/v1"),ct);
     var buffer=new byte[65536];
     // One buffer for every message: a composition takes tens of megabytes.
     using(var stream=new MemoryStream())while(!ct.IsCancellationRequested){
      {
       stream.SetLength(0);
       WebSocketReceiveResult result;
       do{
        result=await ws.ReceiveAsync(new ArraySegment<byte>(buffer),ct);
        if(result.MessageType==WebSocketMessageType.Close)throw new IOException();
        stream.Write(buffer,0,result.Count);
        if(stream.Length>128*1024*1024)throw new InvalidDataException();
       }while(!result.EndOfMessage);
       int size=(int)stream.Length;
       if(size>50000&&Encoding.UTF8.GetString(stream.GetBuffer(),0,100).Contains("\"value\":{\"audio\""))continue;
       J msg=FastJson.Composition(stream.GetBuffer(),size) as J;
       if(msg.Id()!=0&&msg.Get("palette") is object[]){
        var chips=((object[])msg.Get("palette")).OfType<string>().Select(ColorWindow.Expand).Where(Dial.IsColor).ToArray();
        PaletteChanged?.Invoke(msg.Id(),chips);
       }
       if(msg.Get("layers")!=null&&msg.Get("columns")!=null)Update(Scene.Parse(msg));
       else if(msg.Str("type")=="parameter_removed")Removed(msg.Id());
       else if(msg.Id()!=0&&(msg.Get("value")!=null||msg.Str("valuetype")=="ParamEvent"))Change(msg.Id(),msg.Get("value"),msg.Str("type")=="parameter_update"||msg.Str("type")=="parameter_set",msg.Str("path"));
      }
     }
    }catch(Exception e){
     if(!ct.IsCancellationRequested)Status("Hors ligne · "+port+"   "+e.GetType().Name);
    }
    socket=null;
   }
   try{await Task.Delay(2400,ct);}catch(OperationCanceledException){return;}
  }
 }
 public async Task Send(string op,long id,object value=null,string path=null){
  var ws=socket;if(ws==null||!Ready)return;
  var data=new J{{"action",op},{"parameter",path??"/parameter/by-id/"+id}};
  if(value!=null)data["value"]=value;
  byte[] bytes=Encoding.UTF8.GetBytes(Json.Codec().Serialize(data));
  await mutex.WaitAsync();
  try{
   if(socket==ws&&Ready)await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,cancel.Token);
  }catch(Exception){ws.Abort();}
  finally{mutex.Release();}
 }
 public void Dispose(){cancel.Cancel();socket?.Abort();}
}













