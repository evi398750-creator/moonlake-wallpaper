#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D scene;
uniform sampler2D noiseMap;
uniform float t;
uniform vec3 lens;
uniform vec4 sn;
uniform float focus;
const vec3 fire=vec3(1.,0.62,0.23);
float sat(float x){return clamp(x,0.,1.);}
float sqr(float x){return x*x;}
float snoise(vec2 p){return textureLod(noiseMap,(floor(p)+smoothstep(0.,1.,fract(p))+.5)/512.,0.).r;}
float fbm(vec2 p){return (snoise(p)+snoise(p*2.2+8.)*.46+snoise(p*4.8-9.)*.22+snoise(p*10.3+6.)*.09)/1.77;}
float hash(vec2 p){vec3 a=fract(p.xyx*.1031);a+=dot(a,a.yzx+33.33); return fract((a.x+a.y)*a.z);}
float gaussian(vec2 p){return exp(-dot(p,p));}
float illumination(vec2 p){
    float gate=1.09+(p.x-.23)*2.6+.31*hash(floor(p*vec2(93.,32.)));
    float flash=max(0.,t-gate);
    return .055+.945*smoothstep(-.22,.21,t-gate)+.51*exp(-6.*flash)*smoothstep(-.17,.03,t-gate);
}
vec3 base(vec2 p){
    vec3 c=textureLod(scene,p,0.).rgb;
    vec3 blur=textureLod(scene,p,1.45).rgb;
    return max(c+(.21-.1*smoothstep(.62,.78,p.y))*(c-blur),vec3(0));
}
// Surface normals from several travelling wind wave components and high frequency capillary waves.
vec2 waves(vec2 x,float tm){
    vec2 q=x*vec2(.24,1.);
    vec2 a=vec2(.88,1.3), b=vec2(-1.15,2.71), c=vec2(2.8,4.7);
    float k=tm*2.;
    vec2 r=.25*a*cos(dot(a,q)+k)+.15*b*cos(dot(b,q)-k*1.37)+.045*c*cos(dot(c,q)+k*1.85);
    r+=textureLod(noiseMap,q*vec2(.28,.68)/512.+vec2(.45,-.96)*tm/512.,0.).rg-.5;
    r+=.59*(textureLod(noiseMap,q*vec2(1.6,2.71)/512.+vec2(-1.,2.6)*tm/512.,0.).gb-.5);
    return r;
}
vec3 water(vec2 p){
    float dep=clamp((p.y-.6835)/.43,0.,1.);
    float y=dep+.18;
    float z=1./y;
    vec2 q=vec2((p.x-.5)*315.*z,41.*z+t*1.26);
    vec2 n=waves(q,t);
    vec2 dp=vec2(.009*n.x,.012*n.y)*pow(dep,.80);
    vec2 r=p+dp;
    r.y=.683+abs(.683-r.y);
    vec3 tex=base(r);
    vec3 tex2=base(vec2(p.x-dp.y,p.y+dp.x*.6));
    vec3 col=mix(tex,tex2,.27);
    float i=illumination(vec2(p.x,.50));
    float gold=smoothstep(-.02,.09,col.r-col.b);
    vec3 shade=vec3(.025,.065,.118)*(.66+textureLod(scene,vec2(.9,p.y),2.65).b);
    col=mix(col*vec3(.99,1.07,1.12),mix(shade,col*(.93+.29*n.x),min(1.,i)),gold);
    float sparkle=pow(sat(.45+n.y*.5+n.x*.26),8.);
    float mu=p.x-.181+.041*n.x;
    col+=vec3(.7,.84,.99)*(.046+sparkle*.34)*exp(-mu*mu/(.00045+.0035*dep))*smoothstep(0.,.2,dep);
    float lu=(uv.x-sn.x)+.045*n.x;
    float ray=exp(-lu*lu*1100.)*smoothstep(.39,.67,sn.y)*(1.-smoothstep(.0,.4,abs(uv.y-max(.68,sn.y))*.74));
    col+=fire*ray*(.20+sparkle*.75)*smoothstep(.03,.27,dep);
    col+=fire*.42*i*smoothstep(.01,.18,col.r-.08)*sparkle;
    // Cold spray on the lake and a narrow blue line where rock meets water
    col+=vec3(.21,.34,.42)*exp(-dep*37.)*(.37+fbm(p*vec2(17.,53.)+vec2(t*.16,0.)));
    return col*(1.-.35*dep);
}
vec3 vista(vec2 p){
    vec3 col=base(p);
    vec2 pixel=p*vec2(1586,992);
    if(p.y<.418){
        vec2 sc=vec2(p.x-.1757,(p.y-.255)*.625);
        float d=length(sc);
        vec3 rim=vec3(.46,.71,.98)*exp(-d*18.)*.21;
        float env=fbm(p*vec2(6.,12.)+vec2(-.057*t,.035*t));
        float sky=(1.-smoothstep(.340,.399,p.y))*(1.-smoothstep(.025,.16,p.y-.24)*exp(-sqr((p.x-.5)*36.)));
        if(d>.019 && sky>.02){
            float env2=fbm(p*vec2(12.,22.)+vec2(-.11*t,-.015*t));
            float h=hash(floor(p*vec2(640.,400.)));
            float tw=sin(t*(1.89+2.65*h)+h*75.);
            float point=smoothstep(.16,.38,col.g-textureLod(scene,p,2.8).g);
            col+=col*max(0.,col.g-.205)*(.68*tw+.28*sqr(tw))*sky*point;
            col+=vec3(.12,.24,.35)*(.11+exp(-d*8.)*.67)*smoothstep(.40,.86,env*.8+env2*.2)*sky;
        }
        col+=rim*(.76+env*.41);
        col*=.74+.26*smoothstep(.012,.017,d);
    }
    float i=illumination(p);
    if(p.y>.29 && p.y<.69){
        float warm=smoothstep(-.032,.108,col.r-col.b)*smoothstep(.08,.30,col.r);
        float variation=1.+.052*sin(6.*t+p.x*220.+p.y*31.)+.037*cos(9.5*t-p.y*76.);
        vec3 night=vec3(.042,.076,.126)*(.53+col.g);
        col=mix(col,mix(night,col*variation*vec3(1.08,.985,.87),i),warm);
        // Fire glow across the stained glass and stone
        vec3 sampleLo=textureLod(scene,p,4.1).rgb;
        vec3 sampleHi=textureLod(scene,p,2.6).rgb;
        col+=fire*i*(max(0.,sampleLo.r-sampleLo.b*.85)*.25+max(0.,sampleHi.r-sampleHi.b)*.14);
        float clocklight=gaussian((pixel-vec2(793.,430.))/vec2(24.,23.));
        col+=fire*clocklight*(.098+.09*sin(t*2.5))*i;
        // Waterfall streaks, splash and drifting spray
        if(p.x>.548 && p.x<.631 && p.y>.564){
            float fall=pixel.y-566.;
            float v=sqrt(max(0.,fall)*.055+.035);
            float x=pixel.x-917.-min(0.,(fall-52.)*.19);
            float waterfall=exp(-sqr(x/(10.+max(fall,0.)*.032)))*smoothstep(.0,.10,col.b-col.r)*smoothstep(.0,.13,col.g-.12)*smoothstep(-1.,4.,fall);
            float a=fbm(vec2(x*.56,v*5.3-t*9.));
            float b=snoise(vec2(x*1.2,v*6.-t*13.));
            col*=1.+waterfall*(a+b-.96)*1.2;
            col+=vec3(.47,.72,1.)*gaussian((pixel-vec2(921,677))/vec2(39,22))*(.18+.45*a);
        }
        float mist=fbm(p*vec2(8.5,39.)+vec2(-.129*t,.03*t)+.57*fbm(p*vec2(16.,27.)-.048*t));
        float shadow=1.-smoothstep(.0,.47,col.b);
        float shore=exp(-sqr((p.y-.671)*34.));
        float mountain=exp(-sqr((p.y-.493)*10.))*smoothstep(.137,.315,abs(p.x-.5));
        col+=vec3(.39,.60,.86)*shadow*(shore*.33+mountain*.32)*smoothstep(.29,.76,mist);
    }
    return col;
}
void main(){
    // Projection into the distant ridges, the nearer cliff, and the open water.
    vec2 p=(uv-.5)/lens.z+vec2(.5,.5)+lens.xy;
    float edge=max(.0,abs(p.x-.5)-.12);
    float island=smoothstep(.29,.51,p.y+.027-1.25*edge)*(1.-smoothstep(.17,.43,abs(p.x-.5)));
    float plane=smoothstep(.647,.683,p.y);
    float par=mix(island,1.,plane);
    p+=(p-vec2(.5,.62))*(.55-par)*.033*lens.x*49.;
    p.x-=.0027*par*sin(t*.75);
    vec3 c= p.y>=.6835 ? water(p) : vista(p);
    float dusk=.65+.35*smoothstep(.48,2.5,t);
    c*=vec3(dusk*.95,dusk*.98,dusk*1.025);
    c*=1.-smoothstep(.68,1.15,p.y)*.33;
    // Tiny moving reflected gold on the world under the wings
    vec2 ds=(uv-sn.xy)*vec2(1.6,1.);
    c+=fire*exp(-dot(ds,ds)*61.)*.091*smoothstep(0.,.55,t)*(1.-smoothstep(6.9,7.25,t));
    color=vec4(c,1.);
}
