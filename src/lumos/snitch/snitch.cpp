#include <cmath>
#include <algorithm>
#include <vector>
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <cstring>
using namespace std;
const float PI=3.14159265359f, TAU=2*PI;
const int W=1008,H=756;
const float R=96;
float clamp1(float x){return max(0.f,min(1.f,x));}
float sq(float x){return x*x;}
float smooth(float a,float b,float x){float t=clamp1((x-a)/(b-a));return t*t*(3-2*t);}
float gauss(float x){return expf(-sq(x));}
struct V{
 float x,y,z;
 V operator+(V b)const{return{x+b.x,y+b.y,z+b.z};}
 V operator-(V b)const{return{x-b.x,y-b.y,z-b.z};}
 V operator*(V b)const{return{x*b.x,y*b.y,z*b.z};}
 V operator*(float s)const{return{x*s,y*s,z*s};}
 float dot(V b)const{return x*b.x+y*b.y+z*b.z;}
 V cross(V b)const{return{y*b.z-z*b.y,z*b.x-x*b.z,x*b.y-y*b.x};}
 V unit()const{return *this * (1.f/sqrtf(1e-20f+dot(*this)));}
 V rotX(float a)const{return {x,y*cosf(a)-z*sinf(a),y*sinf(a)+z*cosf(a)};}
 V rotY(float a)const{return {x*cosf(a)+z*sinf(a),y,z*cosf(a)-x*sinf(a)};}
 V rotZ(float a)const{return {x*cosf(a)-y*sinf(a),y*cosf(a)+x*sinf(a),z};}
};
const V E{0,0,1},white{1,1,1},warm{1,.8,.37},ice{.52,.78,1};
struct P{
 V c;float a;
 void over(V rgb,float alpha){c=rgb*alpha+c*(1-alpha);a=alpha+a*(1-alpha);}
 void add(P p){c=c+p.c;a+=p.a;}
};
V bound(V c){return{clamp1(c.x),clamp1(c.y),clamp1(c.z)};}
float hash2(int x,int y){uint32_t h=15731u*uint32_t(x)+789221u*uint32_t(y);h=(h^(h>>16))*0x21f0aaadu;h=(h^(h>>15))*0x735a2d97u;return float(h^(h>>15))*2.3283064e-10f-.5f;}
float spot(V a,V b,float v){float x=(1-a.dot(b))*v;return x<10?expf(-x):0;}
V light(V n,V eye,float dyn,float silver=0){
 V refl=n*(2*n.dot(eye))-eye;
 float r=refl.x, h=refl.y+0.1f*refl.z+0.06f*r, d=refl.z;
 float fres=sq(sq(1.f-clamp1(n.dot(eye))));
 float sky=smooth(-.1f,.3f,h);
 float floor=smooth(.32f,-.62f,h);
 float env=.094f+.14f*sky+.118f*floor;
 env+=.42f*gauss((h-.32f)*4.3f)*(.66f-.32f*r)+.45f*gauss((h+.61f)*4.f)*(.8f+.5f*r);
 env+=.09f*gauss((h+.23f)*9.f)*(.7f+.4f*sinf(13*r+5*d));
 env+=.75f*gauss((r-.72f)*7.f)*gauss((h-.28f)*1.7f);
 env+=.54f*gauss((r+.92f)*8.f)*gauss(h*1.6f);
 float main=spot(refl,V{-.53f+.2f*dyn,.64f,.46f}.unit(),5.f);
 float hot=spot(refl,V{-.51f+.2f*dyn,.67f,.5f}.unit(),68);
 float lamp=spot(refl,V{.68f,-.36f,.58f}.unit(),19.f);
 float rim=spot(refl,V{.35f,.3f,-.8f}.unit(),9.f)+spot(refl,V{-.54f,-.37f,-.84f}.unit(),20.f);
 float streak=gauss(19.f*(h-.54f+.29f*r))*smooth(-.28f,.3f,d);
 V gold=V{1,.684f,.237f}*(env+.52f*main+.35f*fres)+V{.055f,.013f,.006f};
 gold=gold+V{.12f,.09f,.065f}*sky+V{.16f,.047f,.009f}*floor;
 V steel=V{.69f,.82f,1}*(env+.27f+.17f*main+.38f*fres);
 V c=gold*(1-silver)+steel*silver;
 c=c+ice*(.75f*rim+.18f*fres)+warm*(.97f*lamp)+V{1,.92f,.72f}*(1.18f*hot+.3f*main+.17f*streak);
 return c;
}
struct Relief{float h,occ;};
Relief emboss(float u,float v){
 // Lathed edges and engraved hand-chased scrollwork, in spherical coordinates
 float h=0.f,occ=1.f;
 auto wire=[&](float d,float w,float thick){
  float x=fabsf(d)/w;
  if(x>2.5f)return;
  h+=thick*(1.f-smooth(.23f,1.f,x)-.34f*gauss((x-1.21f)*3.82f));
  occ*=1.f-.67f*gauss((x-1.19f)*3.25f);
 };
 auto groove=[&](float d,float w){
  float x=d/w; if(fabsf(x)>2.5f)return;
  h-=w*.63f*gauss(x); occ*=1.f-.64f*gauss(x);
 };
 float a=fabsf(remainderf(u,PI)), b=fabsf(v);
 float t=v-.52f*sinf(u);
 float ring=sqrtf(sq(u*.95f)+sq(v));
 float band=atanf(1.35f*sinf(u))*0.62f;
 float yy=v-band;
 float w=.045f+.082f*sq(sinf(u));
 wire(yy,w*.62f,.027f);
 groove(fabsf(yy)-w*1.45f,.0095f);
 for(int i:{-1,1}){
   float y=i*v,x=i*u;
   float curve=.053f+.52f*sinf(x+.07f);
   if(x>-.125f && x<1.55f){
    float l=x+.125f;
    float f=smooth(0,.4f,l);
    float y0=band*i+w*1.82f+.018f+.48f*sq(sinf(l*1.1f));
    wire(y-y0,.006f+.032f*f,.018f*f);
    if(x>.12f)groove(y-y0-.083f,.009f);
   }
   float a=x+.97f,b=y-.5f;
   float rad=sqrtf(sq(a*.84f)+sq(b)),ang=atan2f(b,a);
   float rr=sqrtf(sq(a*.88f)+sq(b));
   wire(rr-.446f,.018f,.013f);
   wire(rr-.386f,.027f,.022f);
   groove(rr-.303f,.01f);
   if(rr<.303f){
    float spiral=rr+.045f*ang;
    float dist=remainderf(spiral,.045f*TAU);
    wire(dist,.016f,.013f);
   }
   if(rr>.49f && rr<.59f) {
    float dt=remainderf(ang,PI/11.f);
    float r=sqrtf(sq(rr-.52f)+sq(.52f*dt));
    wire(r,.014f,.012f);
   }
 }
 wire(b-1.18f,.035f,.024f);
 groove(b-1.105f,.012f);
 wire(b-1.29f,.016f,.012f);
 if(ring<.205f){
  float f=smooth(.20f,.18f,ring);
  h*=1-f;occ=occ*(1-f)+f;
  h+=.034f*smooth(.18f,.12f,ring);
  wire(ring-.154f,.019f,.02f);
  wire(ring-.108f,.008f,.009f);
  groove(ring-.078f,.009f);
  h+=.027f*gauss(ring/.047f);
 }
 return{h,occ};
}
struct Pose{
 float roll,yaw,pitch,phase,dyn,swing;
 Pose(float t){
  float a=t*PI;
  roll=.063f*sinf(2*a+.1f)+.019f*cosf(5*a);
  yaw=.47f*sinf(a+.21f)+.092f*sinf(3*a);
  pitch=-.085f+.115f*sinf(2*a-.8f)+.025f*sinf(11*a);
  phase=a*11+.21f*cosf(2*a);
  dyn=sinf(a*2+.4f);
  swing=1+.035f*sinf(3*a);
 }
 V rot(V p){return p.rotX(pitch).rotY(yaw).rotZ(roll);}
 V inv(V p){return p.rotZ(-roll).rotY(-yaw).rotX(-pitch);}
};
void ball(P* buf,Pose& po){
 for(int y=H/2-R-1;y<=H/2+R;y++)for(int x=W/2-R-1;x<=W/2+R;x++){
  if(sq((x+.5f-W*.5f)/R)+sq((H*.5f-y-.5f)/R)>1.028f)continue;
  V result{}; int covered=0;
  for(int j=0;j<3;j++)for(int k=0;k<3;k++){
  float a=(x+(j+.5f)/3.f-W*.5f)/R,b=(H*.5f-y-(k+.5f)/3.f)/R,rr=a*a+b*b;
  if(rr>=1.f)continue;
  V n{a,b,sqrtf(max(0.f,1-rr))};
  V p=po.inv(n);
  float u=atan2f(p.x,p.z),v=asinf(max(-1.f,min(p.y,1.f)));
  float e=.004f;
  Relief c=emboss(u,v);
  float du=(emboss(u+e,v).h-emboss(u-e,v).h)/(.008f*max(.3f,cosf(v)));
  float dv=(emboss(u,v+e).h-emboss(u,v-e).h)/.008f;
  float grain=hash2(int(490*u),int(390*v));
  du+=grain*.026f;dv+=.016f*hash2(int(140*u),int(260*v))+.008f*sinf(900*v);
  V U{cosf(u),0,-sinf(u)},Vv=p.cross(U);
  V nn=po.rot((p-U*du-Vv*dv).unit());
  V col=light(nn,(E*17.f-n).unit(),po.dyn);
  float rim=smooth(.72f,1.f,rr);
  col=col*(c.occ*(1+.049f*grain)) + warm*(.115f*rim)+V{1,.58f,.19f}*(.055f*(.65f+n.y));
  col=col+V{1,.72f,.32f}*(.4f*gauss((sqrtf(sq(u*.95f)+sq(v)))*24.f));
  col=col*(1-0.15f*gauss((b+.115f)*5.f)) + V{1,.85f,.49f}*(.11f*gauss((b-.53f)*7.f));
  result=result+bound(col);covered++;}
  if(covered)buf[x+y*W].over(result*(1.f/covered),covered/9.f);
 }
}
struct Vertex{float x,y;V c;float a;};
Vertex project(V p,V c,float a){
 float s=R*19.f/(19.f-p.z);
 return{W/2+s*p.x,H/2-s*p.y,bound(c),clamp1(a)};
}
void tri(P* buf,Vertex A,Vertex B,Vertex C,float ox,float oy){
 float ux=B.x-A.x,uy=B.y-A.y,vx=C.x-A.x,vy=C.y-A.y;
 float det=ux*vy-uy*vx;
 if(fabsf(det)<1e-6f)return;
 ux/=det;uy/=det;vx/=det;vy/=det;
 int left=max(0,(int)min({A.x,B.x,C.x})),right=min(W-1,(int)max({A.x,B.x,C.x}));
 int top=max(0,(int)min({A.y,B.y,C.y})),bottom=min(H-1,(int)max({A.y,B.y,C.y}));
 for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++){
  float dx=x+ox-A.x,dy=y+oy-A.y;
  float b=dx*vy-dy*vx,c=dy*ux-dx*uy,a=1-b-c;
  if(a<0||b<0||c<0)continue;
  buf[x+W*y].over(A.c*a+B.c*b+C.c*c,A.a*a+B.a*b+C.a*c);
 }
}
struct Wing{
 int s;
 Pose po;
 P* buf;float ox,oy;
 float phase;
 Wing(int side,Pose pose,P *B,float dx,float dy):s(side),po(pose),buf(B),ox(dx),oy(dy){
   phase=po.phase+side*.037f;
 }
 V transform(float x,float y,float z,float f){
  float t=phase-.46f*f-.13f*f*f;
  float ang=.244f+.475f*sinf(t)*po.swing;
  V q=V{x,y,z}.rotX(.38f*cosf(t)+.19f+f*.21f).rotZ(ang).rotY(.23f+.22f*cosf(t));
  return po.rot(V{s*(.806f+q.x),.31f+q.y,-.066f+q.z});
 }
 V strip(float i,float t,float v,bool spar){
  float f=i/17.f;
  float root=.032f+.58f*(1-f)*(1-f);
  float length=3.67f*(1-.67f*powf(f,1.43f));
  float x=root+(length-root)*t;
  float q=x/3.67f;
  float arc=.34f*sinf(q*PI)+.064f*q;
  float span=(.96f+.27f*sinf(f*PI))*f;
  float width=.029f*(1-t)+(.053f+.014f*f)*powf(max(.00001f,sinf(PI*t)),.53f);
  float y=arc-span*(.19f*t+.81f*powf(t,.76f))-.06f*f*sinf(PI*t);
  float z=-.29f*f*t+.13f*sinf(PI*t)-.05f*q;
  if(spar){
    x=3.74f*t; q=x/3.67f;
    width=.038f*powf(1.f-t,.51f)+.007f;
    y=.34f*sinf(q*PI)+.064f*q+.032f;
    z=.04f+.13f*sinf(PI*(x-.61f)/3.06f)-.05f*q;
  }
  y+=v*width;
  z+=width*((spar?.75f:.42f)*sqrtf(max(0.f,1.f-v*v))+.16f*v*sinf(PI*t+f));
  return transform(x,y,z,q);
 }
 void blade(int i,bool spar){
  const int N=93,M=11;
  const float coords[M]={-1,-.86f,-.71f,-.48f,-.15f,0,.16f,.49f,.73f,.89f,1};
  Vertex last[M],curr[M];
  for(int k=0;k<=N;k++){
   float t=k/(float)N;
   for(int j=0;j<M;j++){
    float v=coords[j];
    V p=strip(i,t,v,spar);
    V d1=strip(i,min(1.f,t+.003f),v,spar)-strip(i,max(.0f,t-.003f),v,spar);
    V d2=strip(i,t,min(1.f,v+.009f),spar)-strip(i,t,max(-1.f,v-.009f),spar);
    V n=d1.cross(d2).unit()*(float)s;
    V eye=(E*19.f-p).unit(); if(n.dot(eye)<0)n=n*-1.f;
    V col=light(n,eye,po.dyn,spar?.67f:.97f);
    float edge=smooth(.65f,.98f,fabsf(v));
    float mid=gauss(v*8);
    float a=.285f+.56f*edge+.38f*mid+.135f*t;
    float l=.68f+.14f*sinf(15.f*t+.33f*i)+.16f*cosf(1.27f*i);
    col=col*(l+.26f*edge+.21f*mid)+ice*(.17f+.22f*edge);
    col=col+V{1,.95f,.76f}*(.18f*mid+.25f*edge);
    col=col+warm*(.55f*gauss((1.f-t)*5.f)*(.6f+.4f*sinf(phase+.38f*i)));
    if(i==5||i==10||i==16){
      col=col+V{.45f,.29f,.044f}*mid;
      a+=.22f*mid;
    }
    if(spar){a=.96f;col=col+V{.34f,.27f,.15f};}
    curr[j]=project(p,col,a);
    if(k>0&&j>0){
      tri(buf,last[j-1],last[j],curr[j],ox,oy);
      tri(buf,last[j-1],curr[j-1],curr[j],ox,oy);
    }
   }
   memcpy(last,curr,sizeof(last));
  }
 }
 void joint(){
   V center=transform(.18f,.0f,.028f,.02f);
   Vertex c=project(center,white,1);
   float rad=12;
   for(int y=int(c.y-rad);y<=int(c.y+rad);y++)for(int x=int(c.x-rad);x<=int(c.x+rad);x++){
    float a=(x+ox-c.x)/rad,b=(c.y-y-oy)/rad,r=a*a+b*b;
    if(r>1)continue;
    V n{a,b,sqrtf(1-r)};
    V col=light(n,E,po.dyn,.09f)*(1-.66f*gauss((r-.5f)*14.f));
    buf[x+y*W].over(bound(col),1.f);
   }
 }
 void draw(){
   for(int i=17;i>=0;--i)blade(i,false);
   blade(0,true);
   joint();
 }
};
uint8_t b8(float x){return (uint8_t)(clamp1(x)*255+.5f);}
void render(int frame,int samples){
 vector<P> sum(W*H),img(W*H);
 vector<uint8_t> out(W*H*4);
 float now=frame/60.f;
 for(int k=0;k<samples;k++){
   memset(img.data(),0,img.size()*sizeof(P));
   float offset=(k+.5f)/(float)samples;
   Pose po(now+(offset-.5f)*.0045f);
   for(int s:{-1,1}){
    Wing w(s,po,img.data(),offset,fmodf(.5f+.618034f*k,1.f)); w.draw();
   }
   for(int j=0;j<W*H;j++)sum[j].add(img[j]);
 }
 Pose p(now);
 for(int j=0;j<W*H;j++){sum[j].a/=samples;sum[j].c=sum[j].c*(1.f/samples);}
 ball(sum.data(),p);
 for(int j=0;j<W*H;j++){
   if(sum[j].a<.001f)continue;
   V c=sum[j].c*(1.f/sum[j].a);
   out[4*j+0]=b8(c.x);out[4*j+1]=b8(c.y);out[4*j+2]=b8(c.z);out[4*j+3]=b8(sum[j].a);
 }
 char path[256];sprintf(path,"frames/%03d.rgba",frame);
 FILE* f=fopen(path,"wb");fwrite(out.data(),1,out.size(),f);fclose(f);
 fprintf(stderr,"%03d ",frame);fflush(stderr);
}
int main(int argc,char**argv){
 int start=argc>1?atoi(argv[1]):0,stop=argc>2?atoi(argv[2]):120,step=argc>3?atoi(argv[3]):1,samples=argc>4?atoi(argv[4]):23;
 #pragma omp parallel for schedule(dynamic) num_threads(6)
 for(int i=start;i<stop;i+=step)render(i,samples);
}
