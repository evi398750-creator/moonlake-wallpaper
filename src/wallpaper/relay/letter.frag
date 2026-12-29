#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D art, noiseMap;
uniform sampler2D student, academy;
uniform float phase;
uniform vec2 globe;
uniform float wand;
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
// Separable cubic convolution. Limit ringing against the four nearest
// texels, especially at the boundary between a bright window and slate.
vec4 cubicWeights(float t){
    float v=1.-t;
    const float k=.67;
    float a=-k*t*v*v, d=-k*v*t*t;
    float c=t*t*(3.-2.*t)-a;
    return vec4(a,1.-a-c-d,c,d);
}
vec3 source(vec2 coord){
    ivec2 sz=textureSize(art,0);
    vec2 pix=coord*vec2(sz)-.5;
    ivec2 base=ivec2(floor(pix));
    vec2 d=fract(pix);
    vec4 wx=cubicWeights(d.x),wy=cubicWeights(d.y);
    vec3 rgb=vec3(0.),lo=vec3(1.),hi=vec3(0.);
    for(int j=0;j<4;j++){
        vec3 row=vec3(0.);
        for(int i=0;i<4;i++){
            ivec2 tap=clamp(base+ivec2(i-1,j-1),ivec2(0),sz-1);
            vec3 s=texelFetch(art,tap,0).rgb;
            row+=wx[i]*s;
            if((i==1||i==2)&&(j==1||j==2)){
                lo=min(lo,s); hi=max(hi,s);
            }
        }
        rgb+=row*wy[j];
    }
    vec3 span=hi-lo;
    vec3 c=clamp(rgb,lo-.042*span,hi+.042*span);
    vec3 detail=c-textureLod(art,coord,1.16).rgb;
    vec3 lift=clamp(detail*.27,-.035*c-.010,.045*c+.012);
    return max(c+lift,vec3(0.));
}
vec3 water(vec2 px,vec3 orig,float t){
    float shore=617.;
    float y=(px.y-shore)/(992.-shore);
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
    vec2 tilt=vec2(5.3,2.05)*normal*sqrt(max(0.,y));
    vec3 r=source(uv+tilt/dim);
    vec3 secondary=textureLod(art,uv+vec2(-tilt.y*1.2,tilt.x*.29)/dim,.58).rgb;
    vec3 v=mix(r,secondary,.15);
    float lit=smoothstep(.045,.32,v.r-.12*v.b);
    vec3 tinted=v*(1.+lit*(.12*cos(a)+.08*sin(b)+.09*cos(c)));
    float sheen=pow(sat(.48+normal.y*.38),9.);
    tinted+=mix(vec3(.044,.097,.17),gold*.152,lit)*sheen;
    // small expanding Fresnel rings lit from behind
    for(int k=0;k<6;k++){
        float id=float(k);
        float dt=fract(t*.15915494+id*.173);
        vec2 xy=vec2(125.+mod(257.*id,698.),663.+mod(123.*id,227.));
        float distance=length((px-xy)*vec2(1.,4.2));
        float crest=distance-sqrt(dt)*141.;
        float life=sin(dt*3.14159)*(1.-smoothstep(.36,.88,dt));
        float wave=(.55+.45*cos(crest*1.09))*exp(-sqr(crest/9.));
        tinted+=life*wave*(.11+lit*.15)*mix(vec3(.43,.78,1.),gold,lit);
    }
    float reflection=exp(-sqr((px.x-globe.x-14.*normal.x)/47.))*(.015+.14*sheen);
    tinted+=reflection*gold;
    float sec=t*2.54647909;
    // Use the same curved viaduct and coach spacing as railScene.
    if(px.x<378. && sec>.28 && sec<9.){
        float rx=px.x-5.8*normal.x-1.8*normal.y;
        float station=log(1.+.00225*(rx-200.))/.00225;
        float d=-141.+50.*(sec-.73)-station;
        float span=smoothstep(82.,106.,rx)*(1.-smoothstep(293.,321.,rx));
        float fall=exp(-sqr((px.y-691.)/68.));
        float light=gaussian(vec2(d*.091,0.))*.98;
        float windows=smoothstep(45.,53.,d)*(1.-smoothstep(155.,166.,d));
        light+=windows*(.29+.27*cos((d-65.)*.15707963));
        float edge=smoothstep(.28,.96,sec)*(1.-smoothstep(8.22,8.97,sec));
        tinted+=vec3(1.,.52,.16)*span*fall*light*edge*(.052+.48*sheen+.103*max(0.,normal.y));
    }
    // Reflect the ball below its apparent height, then scatter the highlight
    // on the moving wave normals. The two crests originate at closest approach.
    if(sec>4. && sec<10.){
        float nearSurface=smoothstep(553.,707.,globe.y);
        vec2 q=px-vec2(globe.x,731.+.42*(708.-globe.y));
        q.x+=normal.x*6.;
        q.y+=normal.y*2.9;
        vec3 caustic=vec3(1.,.65,.21);
        tinted+=caustic*nearSurface*(gaussian(q/vec2(12.,11.))*(.15+sheen*.93)
                +gaussian(q/vec2(29.,43.))*(.068+.45*sheen));
        for(int k=0;k<3;k++){
            float i=float(k);
            float age=sec-5.91-.105*i;
            if(age<=0. || age>=3.1)continue;
            vec2 off=px-vec2(415.+30.5*i,726.5+1.5*sin(i*3.));
            off.y*=4.25;
            float r=length(off);
            float crest=r-109.*pow(age,.73)+1.32*normal.x;
            float wake=smoothstep(.025,.19,age)*(1.-smoothstep(.35,2.95,age));
            float scatter=.49+.30*normal.y+.21*cos(off.x*.28+age*7.);
            float lobe=exp(-sqr(crest/4.2))+.42*exp(-sqr((crest+11.)/3.7));
            vec3 glint=mix(caustic,vec3(.31,.64,.91),smoothstep(.3,1.9,age));
            tinted*=1.-wake*.28*exp(-sqr((crest-4.9)/3.8));
            tinted+=wake*glint*lobe*max(.08,scatter)*.80;
        }
    }
    return mix(orig,tinted,mask*.98);
}
// The figure has its own high-res surface. Keep the original star at
// the wand tip so the lighting and ember passes happen exactly once.
float lineAt(float y, vec2 a, vec2 b) {
    return mix(a.x,b.x,clamp((y-a.y)/(b.y-a.y),0.,1.));
}
vec3 figureLayer(vec3 base) {
    vec2 tile=uv*vec2(2560.,1600.)-vec2(1540.,160.);
    float y=tile.y;
    if(tile.x<134.||tile.x>801.||y<218.||y>1347.) return base;
    vec2 left[9]=vec2[9](vec2(193,278),vec2(251,389),vec2(247,680),
        vec2(215,855),vec2(172,1062),vec2(137,1170),vec2(152,1255),vec2(187,1347),vec2(187,1348));
    vec2 right[10]=vec2[10](vec2(491,218),vec2(535,309),vec2(533,394),vec2(564,486),
        vec2(607,695),vec2(609,850),vec2(625,935),vec2(681,1081),vec2(796,1201),vec2(797,1347));
    float l=left[0].x,r=right[0].x;
    for(int k=1;k<9;k++)if(y>=left[k-1].y)l=lineAt(y,left[k-1],left[k]);
    for(int k=1;k<10;k++)if(y>=right[k-1].y)r=lineAt(y,right[k-1],right[k]);
    float weight=smoothstep(0.,24.,min(min(tile.x-l,r-tile.x),min(y-218.,1347.-y)));
    // Exclude the still's baked-in glare from the animated wand.
    float hand=smoothstep(331.,379.,y);
    float hair=smoothstep(283.,345.,tile.x)*smoothstep(218.,255.,y);
    weight*=1.-(1.-hand)*(1.-hair);
    // A travelling gust down the loose end, pinned at the shoulder.
    float h=smoothstep(454.,886.,y);
    float x=tile.x;
    float lift=2.*phase-.004*y;
    float wind=.65*sin(lift)+.31*sin(5.*phase-.007*y)+.16*cos(8.*phase-.015*y);
    float scarf=smoothstep(312.,382.,x)*(1.-smoothstep(483.,544.,x))*(1.-smoothstep(893.,968.,y));
    float tassel=smoothstep(815.,884.,y);
    float bend=h*(12.5*wind+4.1*sin(3.*phase-.008*y))+tassel*3.*sin(8.*phase-.016*y);
    tile.x-=scarf*bend;
    tile.y+=scarf*(.009*bend*bend+.034*bend*(x-423.)/26.);
    // Heavy folds lag the scarf, the contact line with the stone stays planted.
    float cloth=smoothstep(603.,1190.,y)*(1.-smoothstep(1250.,1310.,y))
         *smoothstep(147.,255.,x)*(1.-smoothstep(517.,579.,x))*(1.-scarf);
    float gust=sin(2.*phase-.004*y-.39)+.31*cos(5.*phase-.007*y-.8);
    tile.x-=cloth*(4.6*gust+2.3*sin(.049*x+.004*y+3.*phase));
    tile.y+=cloth*1.65*cos(.034*x+2.*phase-.006*y);
    vec2 q=tile/vec2(960.,1440.);
    vec3 col=textureLod(student,q,0.).rgb;
    col+=clamp(.17*(col-textureLod(student,q,1.1).rgb),vec3(-.011),vec3(.016));
    col*=1.+cloth*.067*gust*sin(.081*x+.001*y);
    return mix(base,col,weight);
}
// Lighting stays in landscape coordinates even though this piece of the
// facade is painted at twice the background's linear pixel density.
vec3 facade(vec3 base, vec2 p) {
    vec2 q=p-vec2(232.,84.);
    if(q.x<0.||q.y<0.||q.x>=768.||q.y>=512.)return base;
    float x=q.x;
    float ceiling=318.;
    // Keep the halo of the moon and the Milky Way outside the new surface.
    ceiling=min(ceiling,184.+max(0.,abs(x-180.)-41.)*1.17);
    ceiling=min(ceiling,116.+max(0.,abs(x-180.)-13.)*2.);
    ceiling=min(ceiling,162.+max(0.,abs(x-258.)-41.)*.90);
    ceiling=min(ceiling,101.+max(0.,abs(x-295.)-12.)*1.85);
    ceiling=min(ceiling,12.+max(0.,abs(x-360.)-28.)*2.05);
    ceiling=min(ceiling,82.+max(0.,abs(x-475.)-22.)*1.68);
    ceiling=min(ceiling,134.+max(0.,abs(x-510.)-25.)*1.7);
    ceiling=min(ceiling,173.+max(0.,abs(x-582.)-35.)*1.31);
    float mask=smoothstep(0.,36.,q.y-ceiling)*(1.-smoothstep(428.,504.,q.y));
    mask*=smoothstep(4.,62.,x)*(1.-smoothstep(709.,764.,x));
    if(mask<.0001)return base;
    vec2 z=q/vec2(768.,512.);
    vec3 detail=textureLod(academy,z,0.).rgb;
    vec3 low=textureLod(academy,z,1.25).rgb;
    // Match local exposure to the original mountains without doubling edges.
    vec3 diff=textureLod(art,uv,3.64).rgb-textureLod(academy,z,4.64).rgb;
    detail+=clamp(diff*.62,vec3(-.067),vec3(.067));
    detail+=clamp((detail-low)*.09,vec3(-.008),vec3(.012));
    return mix(base,max(vec3(0.),detail),mask);
}
// EXTRA_SCENES
void main(){
    float t=phase;
    vec2 p=uv*dim;
    vec2 sampleAt=uv;
    if(p.x>1320. && p.x<1438. && p.y>511. && p.y<711.){
        float sec=t*2.54647909;
        float look=smoothstep(.22,1.13,sec)*(1.-smoothstep(2.88,5.72,sec));
        float dip=smoothstep(4.1,6.12,sec)*(1.-smoothstep(6.35,8.55,sec));
        float follow=smoothstep(8.1,10.65,sec)*(1.-smoothstep(12.8,15.7,sec));
        float a=.158*look-.104*dip+.192*follow+.016*sin(t*4.);
        vec2 neck=p-vec2(1378.,596.);
        float skull=(1.-smoothstep(583.,613.,p.y))*(1.-smoothstep(36.,56.,abs(neck.x)))
                    *smoothstep(516.,542.,p.y);
        float c=cos(a),s=sin(a);
        vec2 local=mat2(c,-s,s,c)*neck;
        float twitch=exp(-sqr((sec-.38)*8.))-.45*exp(-sqr((sec-.57)*9.))+exp(-sqr((sec-9.36)*7.));
        local.x-=twitch*3.4*smoothstep(-6.,4.,local.x)*(1.-smoothstep(-45.,-30.,local.y));
        vec2 at=p+(local-neck)*skull;
        float tail=(1.-smoothstep(1362.,1401.,p.x))*smoothstep(1331.,1353.,p.x)
                   *smoothstep(649.,672.,p.y)*(1.-smoothstep(680.,703.,p.y));
        float flick=pow(.5+.5*cos(t*2.-1.48),6.);
        at.y+=tail*(5.1*flick+1.5*sin(4.*t+.086*(p.x-1360.)));
        at.x+=tail*1.6*flick;
        sampleAt=at/dim;
    }
    vec3 v=facade(figureLayer(source(sampleAt)),p);
    vec3 soft=textureLod(art,uv,2.1).rgb;
    vec3 fog=textureLod(art,uv,4.5).rgb;
    vec2 tip=p-vec2(1100.5,274.);
    float sparkle=.47+.26*cos(t*5.)+.16*sin(t*9.)+.045*sin(27.*t);
    v+=gold*gaussian(tip/(33.+62.*wand))*(.019+.08*sparkle+.22*wand);
    v+=vec3(1.,.89,.67)*(.22+.75*sparkle+wand*.58)*(gaussian(tip/vec2(1.24,17.))+.43*gaussian(tip/vec2(23.,.91)));
    v+=gold*.24*gaussian((p-globe)/vec2(57.,53.));
    // Modulate isolated stars but keep the mountains and spires razor-sharp
    if (p.y<318.){
        float star=smoothstep(.20,.65,v.b-soft.b);
        float rr=floor(5.*cloud(floor(p*.111)));
        float flick=sin(t*(3.+rr)+p.x*.038+sin(p.y*1.1));
        float m=(1.-smoothstep(148.,206.,p.y))*smoothstep(32.,57.,length(p-vec2(263.5,188.)));
        v+=vec3(.76,.86,1.)*(star*m*.43*flick);
        float vapor=fbm(p/vec2(191.,44.)+circle(t)*vec2(.74,.14));
        float halo=gaussian((p-vec2(263.5,188.))/vec2(151.,108.));
        v+=vec3(.09,.179,.28)*(vapor-.35)*halo*smoothstep(22.,45.,length(p-vec2(263.5,188.)));
    }
    if (p.y>=616.9 && p.x<1112.)v=water(p,v,t);
    if(p.y>228.&&p.y<617.){
        float candle=smoothstep(.005,.21,v.r-v.b)*smoothstep(.17,.61,v.r);
        float flick=(.085*sin(6.*t+p.x*.22)+.055*sin(9.*t+.063*p.x+1.7)+.017*sin(t*17.+p.y*.22));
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
        v+=vec3(.31,.51,.81)*(edges*.179+low*.28)*site*smoothstep(.24,.80,wet)*(1.-smoothstep(.10,.59,v.b));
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
    v+=gold*(.043+.165*flame)*gaussian(fire/vec2(61.,70.));
    v+=gold*(.039+.13*flame)*gaussian(fire/vec2(14.,17.));
    v*=1.+(flame-.5)*.18*gaussian(fire/vec2(90.,103.))*smoothstep(.0,.26,v.r-v.b);
    // ribbons of pale blue light in the high air
    if(uv.y<.30){
        float base=.055+.08*(uv.x-.51)+.052*sin(uv.x*9.+sin(t)*.78)+.018*cos(t*2.+uv.x*20.);
        float altitude=(uv.y-base)/.111;
        float veil=exp(-sqr(altitude))*smoothstep(.16,.31,uv.x)*(1.-smoothstep(.66,.87,uv.x));
        float caustic=fbm(vec2(33.*uv.x+.36*altitude,1.2*altitude)+circle(t)*.46);
        v+=vec3(.066,.247,.27)*veil*(.16+.71*caustic)*(.45+.34*sin(t*2.+uv.x*5.));
    }
    v+=gold*(.022+.07*wand)*gaussian((p-vec2(1131.,335.))/49.);
    float sec=phase*(16./6.28318530718);
    v=lanternWalk(v,p,sec);
    // The upper room answers the courier after it crosses the moon.
    if(sec>12.9 && p.x>357. && p.x<455. && p.y>287. && p.y<418.){
        float fade=smoothstep(13.32,13.78,sec)*(1.-smoothstep(14.66,15.96,sec));
        vec2 delta=p-vec2(410.,380.);
        float pane=smoothstep(.10,.52,v.r-v.b*.68);
        float glass=gaussian(delta/vec2(7.,16.))*pane;
        v+=vec3(1.,.66,.23)*fade*(glass*.91+.14*gaussian(delta/vec2(18.,22.)));
    }
    v=railScene(v,p,sec);
    v=owlScene(v,p,sec);
    v=stoneSteps(v,p,sec);
    v*=.89+.11*smoothstep(0.,.19,uv.x);
    v*=1.-.23*smoothstep(.85,1.02,uv.y);
    v*=vec3(.978,.978,1.014);
    color=vec4(v,1.);
}
