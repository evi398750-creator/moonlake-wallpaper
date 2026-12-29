#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D emblem;
uniform sampler2D noiseMap;
uniform float t;
uniform float sweep;
uniform float progress;
uniform float width;
uniform float titleY;
float n(vec2 p){return textureLod(noiseMap,p/512.,0.).b;}
float sd(vec2 p){return textureLod(emblem,p/vec2(1100.,224.)+.5,0.).r;}
float sqr(float x){return x*x;}
void main(){
    vec2 p=(uv-vec2(.5,titleY))*vec2(1.,.625)*1100./width;
    if(abs(p.x)>549.||abs(p.y)>111.)discard;
    float d=sd(p);
    if(d< -10.)discard;
    float x=p.x/1100.+.5;
    float tx=sweep-x;
    float t0=.06*(n(p*.13)-.5)+.047*(n(p*.072+36.)-.5)+tx;
    float a=smoothstep(-.014,.084,t0)*progress;
    float front=exp(-sqr(t0*22.));
    float alpha=smoothstep(-.415,.415,d);
    vec2 norm=vec2(sd(p+vec2(.50,0))-sd(p-vec2(.50,0)),sd(p+vec2(0,.50))-sd(p-vec2(0,.50)));
    float grain=n(p*.86)*.51+n(p*3.5)*.29+n(p*.26)*.2-.5;
    float patina=n(p*.057+5.)*.39+n(p*.112)*.18+.43*n(p*.39)-.5;
    float bevel=1.-smoothstep(2.,5.5,d);
    vec3 N=normalize(vec3(-norm*(bevel*.72+.295),1.)+grain*.19);
    vec3 L=normalize(vec3(-.55+sin(t*1.5+p.x*.002)*.7,-.84,.65));
    float diffuse=max(0.,dot(N,L));
    vec3 R=reflect(vec3(0,0,-1),N);
    float sky=.66+.27*cos(5.*R.y+p.y*.048+p.x*.009+1.4*sin(t*1.33))+.16*sin(p.y*.125-R.x*2.);
    float shine=pow(abs(dot(N,normalize(L+vec3(0.,0.,1.)))),32.);
    vec3 lightGold=vec3(1.,.818,.48);
    vec3 silver=vec3(1.,.956,.836);
    vec3 dark=vec3(.25,.107,.032);
    float line=exp(-sqr(1.74*(d-.56)));
    float burn=exp(-sqr((x+.00093*p.y-(t-6.78)*.84)*9.5));
    float reflection=pow(.5+.5*sin(8.*R.y-R.x*2.+p.y*.049+1.5),4.);
    vec3 gold=mix(dark,lightGold,clamp(.09+diffuse*.80+sky*.27+.19*patina,0.,1.05));
    gold=mix(gold,gold*sky,.37);
    gold+=silver*(shine*.42+.145*reflection+.15*line+.14*sky+grain*.18+patina*.22+burn*(.38+reflection*.74));
    gold+=front*vec3(1.29,.79,.21)*1.3;
    float ring=exp(-sqr((d+1.)/.47));
    vec3 shadow=vec3(.041,.02,.008)+ring*.28*lightGold;
    float coverage=smoothstep(-3.7,-1.,d);
    vec3 rgb=mix(shadow,gold,alpha)*a*coverage;
    rgb+=vec3(1.,.58,.165)*front*exp(-abs(d)*.47)*.75*progress;
    color=vec4(rgb,a*coverage);
}
