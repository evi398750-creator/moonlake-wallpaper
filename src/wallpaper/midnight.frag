#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D art, noiseMap;
uniform float phase;
const vec2 dim=vec2(1585,992);
const vec3 gold=vec3(1.,.59,.171);
float sat(float a){return clamp(a,0.,1.);}
float sqr(float a){return a*a;}
float gaussian(vec2 v){return exp(-dot(v,v));}
vec2 circle(float t){return vec2(cos(t),sin(t));}
float cloud(vec2 p){
    vec2 g=floor(p)+smoothstep(0.,1.,fract(p));
    return textureLod(noiseMap,(g+.5)/512.,0.).r;
}
float fbm(vec2 p){return (cloud(p)+.45*cloud(p*2.31+5.)+.24*cloud(p*4.96)+.09*cloud(p*10.9-11.))/1.78;}
vec3 source(vec2 uv){
    vec3 a=textureLod(art,uv,0.).rgb;
    vec3 b=textureLod(art,uv,1.25).rgb;
    return max(a+.225*(a-b),vec3(0));
}
vec3 water(vec2 px,vec3 orig,float t){
    float y=(px.y-617.)/375.;
    float z=max(.0,y)+.18;
    float x=(px.x-620.)/950.;
    float dist=1./z;
    vec2 q=vec2(x*43.,109.)*dist;
    // Directional wave spectrum with periodic boundary conditions, projected onto the lake plane
    float a=dot(vec2(.90,1.15),q)+t*6.;
    float b=dot(vec2(-.61,1.76),q)-t*8.;
    float c=dot(vec2(1.12,2.62),q)+t*10.;
    vec2 normal=vec2(.73,.39)*cos(a)+vec2(-.59,.51)*cos(b)+vec2(.41,.17)*cos(c);
    normal+=.55*(textureLod(noiseMap,(q*1.6+circle(t)*4.)/512.,0.).gb-.5);
    float edge=1.-smoothstep(620.,680.,px.x-max(0.,916.-px.y)*1.00);
    edge=max(edge,1.-smoothstep(647.,724.,px.x+(px.y-980.)*.37));
    float shoreline=(1.-smoothstep(610.,746.,px.x-max(0.,925.-px.y)*1.20));
    float mask=(1.-smoothstep(1058.,1108.,px.x))*smoothstep(618.,638.,px.y)*shoreline;
    vec2 tilt=vec2(2.85,.975)*normal*sqrt(max(0.,y));
    vec3 r=source(uv+tilt/dim);
    vec3 secondary=textureLod(art,uv+vec2(-tilt.y*1.2,tilt.x*.29)/dim,.58).rgb;
    vec3 v=mix(r,secondary,.15);
    float lit=smoothstep(.045,.32,v.r-.12*v.b);
    vec3 tinted=v*(1.+lit*(.12*cos(a)+.08*sin(b)+.09*cos(c)));
    float sheen=pow(sat(.48+normal.y*.38),9.);
    tinted+=mix(vec3(.044,.097,.17),gold*.152,lit)*sheen;
    return mix(orig,tinted,mask*.95);
}
void main(){
    float t=phase;
    vec2 p=uv*dim;
    vec3 v=source(uv);
    vec3 soft=textureLod(art,uv,2.1).rgb;
    vec3 fog=textureLod(art,uv,4.5).rgb;
    // Modulate isolated stars but keep the mountains and spires razor-sharp
    if (p.y<318.){
        float star=smoothstep(.20,.65,v.b-soft.b);
        float rr=floor(5.*cloud(floor(p*.111)));
        float flick=sin(t*(3.+rr)+p.x*.038+sin(p.y*1.1));
        float m=(1.-smoothstep(148.,206.,p.y))*smoothstep(32.,57.,length(p-vec2(263.5,188.)));
        v+=vec3(.76,.86,1.)*(star*m*.245*flick);
        float vapor=fbm(p/vec2(191.,44.)+circle(t)*vec2(.74,.14));
        float halo=gaussian((p-vec2(263.5,188.))/vec2(151.,108.));
        v+=vec3(.09,.179,.28)*(vapor-.35)*halo*smoothstep(22.,45.,length(p-vec2(263.5,188.)));
    }
    if (p.y>=616.9 && p.x<1112.)v=water(p,v,t);
    if(p.y>228.&&p.y<617.){
        float candle=smoothstep(.005,.21,v.r-v.b)*smoothstep(.17,.61,v.r);
        float flick=(.045*sin(6.*t+p.x*.22)+.035*sin(9.*t+.063*p.x+1.7)+.017*sin(t*17.+p.y*.22));
        float wing=1.-smoothstep(955.,1100.,p.x);
        v*=1.+flick*candle*wing;
        vec3 warm=gold*max(0.,fog.r-fog.b)*.159;
        v+=warm*(1.+flick);
        float clockpulse=(1.+.33*sin(t*3.))*gaussian((p-vec2(593.,307.))/34.);
        v+=gold*clockpulse*.068;
        float below=smoothstep(507.,552.,p.y);
        float wet=fbm(p/vec2(113.,18.)+vec2(.57,.22)*circle(t)+.62*fbm(p/vec2(56.,23.)-circle(-t)*.2));
        float edges=gaussian((p-vec2(1009.,454.))/vec2(186.,98.))+gaussian((p-vec2(217.,359.))/vec2(130.,51.));
        float low=exp(-sqr((p.y-605.)/28.))*below;
        float site=1.-smoothstep(1020.,1117.,p.x);
        v+=vec3(.31,.51,.81)*(edges*.10+low*.20)*site*smoothstep(.24,.80,wet)*(1.-smoothstep(.10,.59,v.b));
        // Plunging waterfall lit by the moon
        if(p.x>761.&&p.x<827.&&p.y>501.){
            float h=max(p.y-501.,0.);
            float dx=p.x-777.-min(h*.317,14.8)-.043*h;
            float stream=exp(-sqr(dx/(4.8+h*.083)))*smoothstep(.0,.091,v.b-v.r)*smoothstep(0.,.11,v.g-.087)*smoothstep(1.,6.,h);
            float lane=cloud(vec2(dx*.47+6.,21.));
            float k=6.283185*lane;
            float s=sqrt(h*.08+.06);
            v+=vec3(.60,.79,1.)*(sin(s*19.-t*22.+k)*.063+sin(s*13.-t*17.+k*1.92)*.034)*stream;
            v+=vec3(.25,.49,.78)*gaussian((p-vec2(796.,610.))/vec2(28.,12.))*(.079+.055*wet);
        }
    }
    float flame=.49+.22*sin(t*9.)+.165*cos(17.*t+.14)+.134*sin(t*31.+.53)+.076*sin(t*42.);
    vec2 fire=p-vec2(1463.4,641.);
    v+=gold*(.037+.093*flame)*gaussian(fire/vec2(61.,70.));
    v+=gold*(.039+.13*flame)*gaussian(fire/vec2(14.,17.));
    v*=1.+(flame-.5)*.18*gaussian(fire/vec2(90.,103.))*smoothstep(.0,.26,v.r-v.b);
    vec2 tip=p-vec2(1100.5,274.);
    float spell=.52+.28*cos(t*3.)+.2*sin(t*7.);
    v+=gold*gaussian(tip/29.)*(.038+.089*spell);
    v+=vec3(1.,.84,.54)*(.25+.75*spell)*(gaussian(tip/vec2(1.24,12.))+.43*gaussian(tip/vec2(18.,.91)));
    v+=gold*.028*gaussian((p-vec2(1131.,335.))/42.)*spell;
    v*=.89+.11*smoothstep(0.,.19,uv.x);
    v*=1.-.23*smoothstep(.85,1.02,uv.y);
    v*=vec3(.978,.978,1.014);
    color=vec4(v,1.);
}
