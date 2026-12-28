#include <ffgl/FFGLPluginSDK.h>
#include <ffglex/FFGLShader.h>
#include <ffglex/FFGLScreenQuad.h>
#include <atomic>
#include <chrono>
#include <algorithm>
#include <string>
using namespace ffglex;
constexpr int W=512,H=288,Bytes=W*H*4;
struct Channel {
 volatile LONG sequence,heartbeat;
 DWORD time,width,height,period;
 // Shared textures. Dashboard writes set, setWidth, setHeight. Arena writes the rest.
 LONG set,imported,unused;
 DWORD frames,luid[2],setWidth,setHeight;
 volatile LONG shown;
 DWORD version; // 3: every picture is followed by its number.
 BYTE pixels[Bytes];
};
static_assert(sizeof(Channel)==Bytes+64);
static bool routing(){
 HANDLE h=OpenEventW(SYNCHRONIZE,FALSE,L"Local\\DashRoutingV1");
 if(!h)return false;
 CloseHandle(h);return true;
}
// Textures created by Dashboard and drawn here: nothing is read back in Arena.
namespace gpu {
 typedef void (APIENTRY*Create)(GLsizei,GLuint*);typedef void (APIENTRY*Param)(GLuint,GLenum,const GLint*);
 typedef void (APIENTRY*Import)(GLuint,GLuint64,GLenum,const void*);typedef void (APIENTRY*Storage)(GLenum,GLsizei,GLenum,GLsizei,GLsizei,GLuint,GLuint64);
 typedef void (APIENTRY*Delete)(GLsizei,const GLuint*);typedef void (APIENTRY*Bytes)(GLenum,GLubyte*);
 typedef void (APIENTRY*Frames)(GLsizei,GLuint*);typedef void (APIENTRY*Attach)(GLuint,GLenum,GLuint,GLint);
 typedef void (APIENTRY*Blit)(GLuint,GLuint,GLint,GLint,GLint,GLint,GLint,GLint,GLint,GLint,GLbitfield,GLenum);typedef void (APIENTRY*Fill)(GLuint,GLint,GLint,GLint,GLint,GLsizei,GLsizei,GLsizei,GLenum,GLenum,const void*);typedef GLenum (APIENTRY*Status)(GLuint,GLenum);
 Frames frames;Attach attach;Blit blit;Status status;Fill fill;
 Create create;Param param;Import import;Storage storage;Delete remove;Bytes bytes;
 DWORD luid[2];
 bool ready(){
  static int state=-1;if(state>=0)return state==1;
  auto get=[](const char* n){auto p=wglGetProcAddress(n);return size_t(p)>3&&size_t(p)!=size_t(-1)?p:nullptr;};
  create=(Create)get("glCreateMemoryObjectsEXT");param=(Param)get("glMemoryObjectParameterivEXT");
  import=(Import)get("glImportMemoryWin32NameEXT");storage=(Storage)get("glTexStorageMem2DEXT");
  remove=(Delete)get("glDeleteMemoryObjectsEXT");bytes=(Bytes)get("glGetUnsignedBytevEXT");
  frames=(Frames)get("glCreateFramebuffers");attach=(Attach)get("glNamedFramebufferTexture");
  blit=(Blit)get("glBlitNamedFramebuffer");status=(Status)get("glCheckNamedFramebufferStatus");
  fill=(Fill)get("glClearTexSubImage");
  state=0;if(!fill||!frames||!attach||!blit||!status||!create||!param||!import||!storage||!remove||!bytes)return false;
  while(glGetError());
  bytes(0x9599,(GLubyte*)luid);
  if(glGetError()||!(luid[0]|luid[1]))return false;
  state=1;return true;
 }
}
class Preview: public CFFGLPlugin {
 FFGLScreenQuad quad;
 FFGLShader shader;
 GLuint fbo=0,rb=0;
 GLint uTex=-1,uScale=-1,uFlip=-1;
 GLuint source=0,attached=0;
 static constexpr int Ring=5,Mark=2; // Mark: rows holding the number.
 // One texture holds them all, one above the other: a single one to open.
 GLuint memory=0,texture=0,target=0;
 LONG set=0;bool usable=false;
 int setWidth=0,setHeight=0;
 void drop(){
  if(target)glDeleteFramebuffers(1,&target);if(texture)glDeleteTextures(1,&texture);if(memory)gpu::remove(1,&memory);
  target=texture=memory=0;
  if(source)glDeleteFramebuffers(1,&source);source=attached=0;
  set=0;usable=false;
 }
 // Called once for each new set of textures.
 void take(){
  LONG wanted=data->set;
  if(wanted==set)return;
  // Opening a texture can hold a frame: never several effects at once.
  static DWORD opened=0;DWORD now=GetTickCount();
  if(wanted&&now-opened<150)return;
  if(wanted)opened=now;
  drop();set=wanted;data->imported=0;
  if(!wanted||!gpu::ready())return;
  setWidth=int(data->setWidth);setHeight=int(data->setHeight);
  if(setWidth<16||setHeight<16||setWidth>4096||setHeight>4096)return;
  while(glGetError());
  gpu::create(1,&memory);glGenTextures(1,&texture);gpu::frames(1,&target);gpu::frames(1,&source);
  const GLint one=1;gpu::param(memory,0x9581,&one);
  std::wstring name=L"Local\\DashTex_"+std::to_wstring(wanted);
  gpu::import(memory,GLuint64(setWidth)*(setHeight+Mark)*Ring*8,0x958B,name.c_str());
  glBindTexture(GL_TEXTURE_2D,texture);
  bool ok=!glGetError();
  if(ok){
   gpu::storage(GL_TEXTURE_2D,1,GL_RGBA8,setWidth,(setHeight+Mark)*Ring,memory,0);
   gpu::attach(target,GL_COLOR_ATTACHMENT0,texture,0);
   ok=!glGetError()&&gpu::status(target,GL_DRAW_FRAMEBUFFER)==GL_FRAMEBUFFER_COMPLETE;
  }
  glBindTexture(GL_TEXTURE_2D,0);
  while(glGetError());
  if(!ok){drop();set=wanted;data->imported=-wanted;return;}
  usable=true;data->imported=wanted;
 }
 // Copies without touching or asking for any OpenGL state. A single question
 // such as glGetIntegerv makes the driver empty its queue, and costs Arena
 // more frames than the picture itself.
 void draw(const FFGLTextureStruct& t){
  const DWORD number=DWORD(data->shown)+1;
  const int row=int(number%Ring)*(setHeight+Mark);
  if(attached!=t.Handle){gpu::attach(source,GL_COLOR_ATTACHMENT0,t.Handle,0);attached=t.Handle;}
  gpu::blit(source,target,0,0,t.Width,t.Height,0,row+setHeight,setWidth,row,GL_COLOR_BUFFER_BIT,GL_LINEAR);
  // The card works in order: once the number is there, so is the picture.
  // Dashboard checks it. Waiting for a fence here answered half a second late.
  const GLubyte mark[4]={GLubyte(number),GLubyte(number>>8),GLubyte(number>>16),255};
  gpu::fill(texture,0,0,row+setHeight,0,setWidth,Mark,1,GL_RGBA,GL_UNSIGNED_BYTE,mark);
  glFlush();
  data->width=t.Width;data->height=t.Height;data->time=GetTickCount();
  InterlockedExchange(&data->shown,LONG(number));
 }
 static constexpr unsigned Slots=3;
 GLuint buffers[Slots]={};
 GLsync fences[Slots]={};
 unsigned head=0,count=0;
 using Clock=std::chrono::steady_clock;
 long long slot=-1;
 std::atomic<int> route{97};
 int previous=-1;
 DWORD retry=0;
 Channel* data=nullptr;
 HANDLE map=nullptr; // Kept open: the name must survive a restart of Dashboard.
 void detach(){
  drop();
  if(data){data->imported=0;UnmapViewOfFile(data);}
  if(map)CloseHandle(map);map=nullptr;
  data=nullptr;
  for(auto& f:fences){if(f)glDeleteSync(f);f=nullptr;}
  head=count=0;slot=-1;
 }
 bool connected(){
  int n=route.load(); DWORD now=GetTickCount();
  if(n!=previous){detach();previous=n;retry=now-500;}
  if(n==97)return false;
  // Out of view, keep the texture. Opening it again would hold a frame.
  if(data && now-DWORD(data->heartbeat)>30000)detach();
  if(data && set && data->set!=set)drop();
  if(!data && now-retry>=500){
   retry=now;
   auto name="Local\\DashViewV1_"+std::to_string(n);
   HANDLE h=OpenFileMappingA(FILE_MAP_ALL_ACCESS,FALSE,name.c_str());
   if(h){data=(Channel*)MapViewOfFile(h,FILE_MAP_ALL_ACCESS,0,0,sizeof(Channel));if(data)map=h;else CloseHandle(h);}
   if(data){data->imported=0;if(gpu::ready()){data->luid[0]=gpu::luid[0];data->luid[1]=gpu::luid[1];data->version=3;}}
  }
  return data&&now-DWORD(data->heartbeat)<=2000;
 }
 // Dashboard chooses the interval. Each transfer costs GPU time to Arena.
 // Every channel has its own place in the interval, so that several previews
 // do not all transfer during the same frame.
 bool due(){
  DWORD ms=data->period;if(ms<16||ms>500)ms=33;
  const long long period=ms*1000LL;
  const double turn=previous*0.6180339887;
  const long long phase=(long long)((turn-(long long)turn)*period);
  const long long now=std::chrono::duration_cast<std::chrono::microseconds>(Clock::now().time_since_epoch()).count();
  const long long current=(now+phase)/period;
  if(current==slot)return false;
  slot=current;return true;
 }
 // Called on every frame, so that a finished transfer is shown at once.
 void publish(const FFGLTextureStruct& t){
  // Publish only the latest finished transfer. Never wait for the GPU.
  int ready=-1;
  while(count){
   GLenum result=glClientWaitSync(fences[head],0,0);
   if(result==GL_TIMEOUT_EXPIRED)break;
   glDeleteSync(fences[head]);fences[head]=nullptr;
   if(result!=GL_WAIT_FAILED)ready=int(head);
   head=(head+1)%Slots;--count;
  }
  if(ready>=0){
   GLint oldPack;glGetIntegerv(GL_PIXEL_PACK_BUFFER_BINDING,&oldPack);
   glBindBuffer(GL_PIXEL_PACK_BUFFER,buffers[ready]);
   auto src=glMapBufferRange(GL_PIXEL_PACK_BUFFER,0,Bytes,GL_MAP_READ_BIT);
   if(src){
    LONG seq=data->sequence;
    if(!(seq&1)&&InterlockedCompareExchange(&data->sequence,seq+1,seq)==seq){
     memcpy(data->pixels,src,Bytes);
     data->width=t.Width;data->height=t.Height;data->time=GetTickCount();
     InterlockedIncrement(&data->sequence);
    }
    glUnmapBuffer(GL_PIXEL_PACK_BUFFER);
   }
   glBindBuffer(GL_PIXEL_PACK_BUFFER,oldPack);
  }
 }
 void transmit(){
  if(count==Slots)return;
  GLint oldPack;glGetIntegerv(GL_PIXEL_PACK_BUFFER_BINDING,&oldPack);
  unsigned tail=(head+count)%Slots;
  glBindBuffer(GL_PIXEL_PACK_BUFFER,buffers[tail]);
  glBindFramebuffer(GL_FRAMEBUFFER,fbo);glViewport(0,0,W,H);
  glUniform1i(uFlip,1);quad.Draw();
  const GLenum keys[]={GL_PACK_ALIGNMENT,GL_PACK_ROW_LENGTH,GL_PACK_SKIP_ROWS,GL_PACK_SKIP_PIXELS};
  GLint saved[4];for(int i=0;i<4;i++){glGetIntegerv(keys[i],saved+i);glPixelStorei(keys[i],i?0:4);}
  glReadPixels(0,0,W,H,GL_BGRA,GL_UNSIGNED_BYTE,nullptr);
  fences[tail]=glFenceSync(GL_SYNC_GPU_COMMANDS_COMPLETE,0);if(fences[tail])++count;
  glFlush(); // Arena may not flush this context for a long time.
  for(int i=0;i<4;i++)glPixelStorei(keys[i],saved[i]);
  glBindBuffer(GL_PIXEL_PACK_BUFFER,oldPack);
 }
public:
 DWORD lastPoll=0;
 void poll(){
  DWORD now=GetTickCount();
  if(now-lastPoll<50)return;
  lastPoll=now;SetParamVisibility(0,routing(),true);
 }
 Preview(){
  SetMinInputs(1);SetMaxInputs(1);
  SetOptionParamInfo(0,"Source",98,97.f);SetParamVisibility(0,routing(),false);
  SetParamElementInfo(0,97,"Off",97.f);
  for(int i=0;i<=96;i++){
   std::string label=i==0?"Composition":i<=64?"Layer "+std::to_string(i):"Groupe "+std::to_string(i-64);
   SetParamElementInfo(0,i,label.c_str(),float(i));
  }
 }
 FFResult SetFloatParameter(unsigned i,float v) override{
  if(i||!(v>=0&&v<=97))return FF_FAIL;route=int(v+.5f);return FF_SUCCESS;
 }
 float GetFloatParameter(unsigned i) override{return float(route.load());}
 FFResult InitGL(const FFGLViewportStruct* vp) override{
  if(!shader.Compile(R"(#version 410 core
layout(location=0) in vec3 p;layout(location=1) in vec2 uv;
uniform vec2 scale;uniform int flip;out vec2 st;
void main(){gl_Position=vec4(p,1);st=vec2(uv.x,flip==1?1.-uv.y:uv.y)*scale;})",
R"(#version 410 core
in vec2 st;out vec4 color;uniform sampler2D tex;
void main(){color=texture(tex,st);})")||!quad.Initialise()){DeInitGL();return FF_FAIL;}
  uTex=shader.FindUniform("tex");uScale=shader.FindUniform("scale");uFlip=shader.FindUniform("flip");
  GLint d,r,b,k;glGetIntegerv(GL_DRAW_FRAMEBUFFER_BINDING,&d);glGetIntegerv(GL_READ_FRAMEBUFFER_BINDING,&r);
  glGetIntegerv(GL_RENDERBUFFER_BINDING,&b);glGetIntegerv(GL_PIXEL_PACK_BUFFER_BINDING,&k);
  glGenFramebuffers(1,&fbo);glBindFramebuffer(GL_FRAMEBUFFER,fbo);
  glGenRenderbuffers(1,&rb);glBindRenderbuffer(GL_RENDERBUFFER,rb);
  glRenderbufferStorage(GL_RENDERBUFFER,GL_RGBA8,W,H);
  glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_RENDERBUFFER,rb);
  bool ok=glCheckFramebufferStatus(GL_FRAMEBUFFER)==GL_FRAMEBUFFER_COMPLETE;
  glGenBuffers(Slots,buffers);for(auto id:buffers){glBindBuffer(GL_PIXEL_PACK_BUFFER,id);glBufferData(GL_PIXEL_PACK_BUFFER,Bytes,nullptr,GL_STREAM_READ);}
  glBindBuffer(GL_PIXEL_PACK_BUFFER,k);glBindRenderbuffer(GL_RENDERBUFFER,b);
  glBindFramebuffer(GL_DRAW_FRAMEBUFFER,d);glBindFramebuffer(GL_READ_FRAMEBUFFER,r);
  if(!ok){DeInitGL();return FF_FAIL;}return CFFGLPlugin::InitGL(vp);
 }
 FFResult DeInitGL() override{
  detach();quad.Release();shader.FreeGLResources();
  glDeleteBuffers(Slots,buffers);for(auto& id:buffers)id=0;glDeleteFramebuffers(1,&fbo);glDeleteRenderbuffers(1,&rb);
  fbo=rb=0;return FF_SUCCESS;
 }
 FFResult ProcessOpenGL(ProcessOpenGLStruct* p) override{
  if(!p||!p->numInputTextures||!p->inputTextures||!p->inputTextures[0])return FF_FAIL;
  auto& t=*p->inputTextures[0];if(!t.HardwareWidth||!t.HardwareHeight)return FF_FAIL;
  glActiveTexture(GL_TEXTURE0);
  glUseProgram(shader.GetGLID());glBindTexture(GL_TEXTURE_2D,t.Handle);
  glUniform1i(uTex,0);
  glUniform2f(uScale,float(t.Width)/t.HardwareWidth,float(t.Height)/t.HardwareHeight);
  glBindFramebuffer(GL_DRAW_FRAMEBUFFER,p->HostFBO);glUniform1i(uFlip,0);quad.Draw();
  if(connected()){
   data->frames++;
   take();
   if(!usable)publish(t);
   if(due()){
    if(usable)draw(t);
    else{
     GLint d,r,v[4];
     glGetIntegerv(GL_VIEWPORT,v);glGetIntegerv(GL_DRAW_FRAMEBUFFER_BINDING,&d);glGetIntegerv(GL_READ_FRAMEBUFFER_BINDING,&r);
     transmit();
     glViewport(v[0],v[1],v[2],v[3]);glBindFramebuffer(GL_DRAW_FRAMEBUFFER,d);glBindFramebuffer(GL_READ_FRAMEBUFFER,r);
    }
   }
  }
  // Same state as the FFGL SDK leaves. Asking OpenGL for it would stall its thread.
  glUseProgram(0);glBindTexture(GL_TEXTURE_2D,0);
  return FF_SUCCESS;
 }
};
static CFFGLPluginInfo info(PluginFactory<Preview>,"Dpv7","Dash Preview",2,1,1,0,FF_EFFECT,"Local preview for Dashboard","Dashboard");

extern "C" void PollDashSource(CFFGLPlugin* p){static_cast<Preview*>(p)->poll();}

