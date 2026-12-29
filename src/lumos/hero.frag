#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D flyer;
uniform vec4 sn;
uniform vec2 vel;
uniform float t;
uniform float focus;
void main(){
    vec2 d=(uv-sn.xy)*vec2(1.6,1.);
    float rad=sn.z/1600.;
    float c=cos(sn.w),s=sin(sn.w);
    vec2 pos=mat2(c,-s,s,c)*d/rad;
    vec2 q=.5+pos*vec2(96./1008.,96./756.);
    vec2 v=(mat2(c,-s,s,c)*vel)*vec2(96./1008.,96./756.)/rad;
    float l=length(pos);
    if(l>7.1) discard;
    float lev=max(0.,log2(96./sn.z));
    vec4 a=vec4(0);
    for(int i=0;i<7;i++)a+=textureLod(flyer,q+v*(float(i)/6.-.50),lev);
    a*=1./7.;
    float ph=sin(t*6.5);
    vec2 p=pos-vec2(-.61+.10*ph,-.614-.084*ph);
    float g=length(p);
    float sparkle=(exp(-g*7.)*1.75+exp(-abs(p.x*44.)-abs(p.y*2.6))*.72+exp(-abs(p.y*64.)-abs(p.x*2.1))*.92)*(.64+.38*ph);
    float shine=exp(-l*l*.32)*.41+exp(-l*l*.069)*.08;
    float strength=1.-smoothstep(16.,94.,sn.z);
    float light=(shine*(1.-a.a*.99)*(.56+strength*.86)+strength*.81*exp(-l*l*1.18)+sparkle*.82);
    a.rgb*=vec3(.945,.951,.976);
    a.rgb+=vec3(1.,.65,.22)*light;
    color=a;
}
