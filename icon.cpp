#include <cmath>
#include <algorithm>
#include <fstream>
#include <vector>
#include <cstdint>
using namespace std;
struct Pixel{float r,g,b,a;};
Pixel shade(float x,float y,int size){
    float edge=hypot(max(abs(x)-.59f,0.f),max(abs(y)-.59f,0.f))-.38f;
    if(edge>0)return {};
    float eye=abs(hypot(x,abs(y)+.42f)-1.0f),iris=abs(hypot(x,y)-.448f);
    float width=size<=24?.052f:.039f;
    float rim=abs(edge+.015f)-(size<=24?.015f:.006f);
    float outline=min({eye-width,iris-width*.88f,rim});
    const float a=.73f,radius=hypot(x,y);
    float arc=abs(radius-.275f)-(size<=24?.055f:.042f);
    if(y>0 && abs(x)<.68f*y)arc=hypot(abs(x)-.155f,y-.227f)-(size<=24?.055f:.042f);
    float t=clamp(x*sin(a)-y*cos(a),0.f,.261f);
    float needle=hypot(x-t*sin(a),y+t*cos(a))-(size<=24?.046f:.036f);
    float dial=min(min(needle,arc),radius-.055f);
    auto glow=[](float d,float s){float q=max(d,0.f)/s;return exp(-q*q);};
    float light=glow(outline,.014f)*.65f+glow(outline,.058f)*.27f+glow(outline,.14f)*.12f;
    float v=clamp(.5f+.54f*x+.4f*y,0.f,1.f);
    float mint=glow(dial,.012f)+glow(dial,.062f)*.19f;
    float shine=glow(outline+.023f,.018f)*.20f;
    return {.018f+shine+.13f*light+.43f*mint,.054f+shine+(.51f+.49f*v)*light+.95f*mint,.09f+shine+(1.f-.4f*v)*light+.74f*mint,1};
}
int main(){
    vector<int> sizes{16,20,24,32,40,48,64,96,128,256};
    ofstream out("Dashboard.ico",ios::binary);
    auto put=[&](uint32_t v,int n=4){out.write((char*)&v,n);};
    auto len=[](int s){return 4*s*s+4*((s+31)/32)*s;};
    put(65536);put((int)sizes.size(),2);
    int offset=6+16*(int)sizes.size();
    for(int s:sizes){
        put(s%256*257);put(1,2);put(32,2);put(40+len(s));put(offset);offset+=40+len(s);
    }
    for(int s:sizes){
        put(40);put(s);put(s*2);put(1,2);put(32,2);put(0);put(len(s));
        for(int i=0;i<4;i++)put(0);
        for(int y=s-1;y>=0;y--)for(int x=0;x<s;x++){
            Pixel v{};
            for(int j=0;j<4;j++)for(int i=0;i<4;i++){
                auto p=shade((x*4+i+.5f)/(2*s)-1,(y*4+j+.5f)/(2*s)-1,s);
                v.r+=p.r;v.g+=p.g;v.b+=p.b;v.a+=p.a;
            }
            for(float c:{v.b,v.g,v.r})put(uint32_t(min(1.f,c/max(v.a,1.f))*255+.5f),1);
            put(uint32_t(v.a*255/16+.5f),1);
        }
        for(int i=0;i<s*((s+31)/32);i++)put(0);
    }
    return !out;
}





