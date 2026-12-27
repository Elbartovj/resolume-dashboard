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
 DWORD time,width,height;
 char reserved[44];
 BYTE pixels[Bytes];
};
static_assert(sizeof(Channel)==Bytes+64);
static bool routing(){
 HANDLE h=OpenEventW(SYNCHRONIZE,FALSE,L"Local\\DashRoutingV1");
 if(!h)return false;
 CloseHandle(h);return true;
}
class Preview: public CFFGLPlugin {
 FFGLScreenQuad quad;
 FFGLShader shader;
 GLuint fbo=0,rb=0;
 static constexpr unsigned Slots=3;
 GLuint buffers[Slots]={};
 GLsync fences[Slots]={};
 unsigned head=0,count=0;
 using Clock=std::chrono::steady_clock;
 Clock::time_point next{};
 std::atomic<int> route{97};
 int previous=-1;
 DWORD retry=0;
 Channel* data=nullptr;
 void detach(){
  if(data)UnmapViewOfFile(data);
  data=nullptr;
  for(auto& f:fences){if(f)glDeleteSync(f);f=nullptr;}
  head=count=0;next={};
 }
 bool requested(){
  int n=route.load(); DWORD now=GetTickCount();
  if(n!=previous){detach();previous=n;retry=now-500;}
  if(n==97)return false;
  if(data && now-DWORD(data->heartbeat)>2000)detach();
  if(!data && now-retry>=500){
   retry=now;
   auto name="Local\\DashViewV1_"+std::to_string(n);
   HANDLE h=OpenFileMappingA(FILE_MAP_ALL_ACCESS,FALSE,name.c_str());
   if(h){data=(Channel*)MapViewOfFile(h,FILE_MAP_ALL_ACCESS,0,0,sizeof(Channel));CloseHandle(h);}
  }
  if(!data||now-DWORD(data->heartbeat)>2000)return false;
  auto t=Clock::now();
  constexpr auto period=std::chrono::microseconds(16667);
  if(t+std::chrono::milliseconds(2)<next)return false;
  next=next+period<t?t+period:next+period;
  return true;
 }
 void transmit(const FFGLTextureStruct& t){
  GLint oldPack;glGetIntegerv(GL_PIXEL_PACK_BUFFER_BINDING,&oldPack);
  // Publish only the latest finished transfer. Never wait for the GPU.
  int ready=-1;
  while(count){
   GLenum result=glClientWaitSync(fences[head],0,0);
   if(result==GL_TIMEOUT_EXPIRED)break;
   glDeleteSync(fences[head]);fences[head]=nullptr;
   if(result!=GL_WAIT_FAILED)ready=int(head);
   head=(head+1)%Slots;--count;
  }
  if(count==Slots)return;
  if(ready>=0){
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
  }
  unsigned tail=(head+count)%Slots;
  glBindBuffer(GL_PIXEL_PACK_BUFFER,buffers[tail]);
  glBindFramebuffer(GL_FRAMEBUFFER,fbo);glViewport(0,0,W,H);
  glUniform1i(shader.FindUniform("flip"),1);quad.Draw();
  const GLenum keys[]={GL_PACK_ALIGNMENT,GL_PACK_ROW_LENGTH,GL_PACK_SKIP_ROWS,GL_PACK_SKIP_PIXELS};
  GLint saved[4];for(int i=0;i<4;i++){glGetIntegerv(keys[i],saved+i);glPixelStorei(keys[i],i?0:4);}
  glReadPixels(0,0,W,H,GL_BGRA,GL_UNSIGNED_BYTE,nullptr);
  fences[tail]=glFenceSync(GL_SYNC_GPU_COMMANDS_COMPLETE,0);if(fences[tail])++count;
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
  GLint d,r,program,a,tex,vao,v[4];
  glGetIntegerv(GL_DRAW_FRAMEBUFFER_BINDING,&d);glGetIntegerv(GL_READ_FRAMEBUFFER_BINDING,&r);
  glGetIntegerv(GL_CURRENT_PROGRAM,&program);glGetIntegerv(GL_VERTEX_ARRAY_BINDING,&vao);
  glGetIntegerv(GL_ACTIVE_TEXTURE,&a);glActiveTexture(GL_TEXTURE0);glGetIntegerv(GL_TEXTURE_BINDING_2D,&tex);
  glGetIntegerv(GL_VIEWPORT,v);
  bool blend=glIsEnabled(GL_BLEND),scissor=glIsEnabled(GL_SCISSOR_TEST);
  glDisable(GL_BLEND);glDisable(GL_SCISSOR_TEST);
  glUseProgram(shader.GetGLID());glBindTexture(GL_TEXTURE_2D,t.Handle);
  glUniform1i(shader.FindUniform("tex"),0);
  glUniform2f(shader.FindUniform("scale"),float(t.Width)/t.HardwareWidth,float(t.Height)/t.HardwareHeight);
  glBindFramebuffer(GL_DRAW_FRAMEBUFFER,p->HostFBO);glUniform1i(shader.FindUniform("flip"),0);quad.Draw();
  if(requested())transmit(t);
  glViewport(v[0],v[1],v[2],v[3]);glBindFramebuffer(GL_DRAW_FRAMEBUFFER,d);glBindFramebuffer(GL_READ_FRAMEBUFFER,r);
  glBindVertexArray(vao);glUseProgram(program);glBindTexture(GL_TEXTURE_2D,tex);glActiveTexture(a);
  if(blend)glEnable(GL_BLEND);if(scissor)glEnable(GL_SCISSOR_TEST);return FF_SUCCESS;
 }
};
static CFFGLPluginInfo info(PluginFactory<Preview>,"Dpv7","Dash Preview",2,1,1,0,FF_EFFECT,"Local preview for Dashboard","Dashboard");

extern "C" void PollDashSource(CFFGLPlugin* p){static_cast<Preview*>(p)->poll();}

