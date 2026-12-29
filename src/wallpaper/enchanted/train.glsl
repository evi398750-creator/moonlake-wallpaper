// The viaduct is drawn in the painting's 1585 x 992 coordinate system.
// Its grade and the apparent size of each compartment change along the bend.
float railBox(vec2 q, vec2 c, vec2 halfWidth, float radius){
    vec2 h=abs(q-c)-halfWidth+radius;
    float d=min(max(h.x,h.y),0.)+length(max(h,0.))-radius;
    return 1.-smoothstep(-.24,.24,d);
}
float railBell(float x){return exp(-x*x);}
float railGrain(vec2 p){
    vec3 h=fract(vec3(p.xyx)*vec3(.1031,.1073,.0973));
    h+=dot(h,h.yzx+33.33);
    return fract((h.x+h.y)*h.z);
}
float railCloud(vec2 p){
    vec2 a=floor(p),t=fract(p);
    t=t*t*(3.-2.*t);
    return mix(mix(railGrain(a),railGrain(a+vec2(1,0)),t.x),
               mix(railGrain(a+vec2(0,1)),railGrain(a+1.),t.x),t.y);
}
vec3 railScene(vec3 base,vec2 p,float sec){
    if(p.x<59.||p.x>319.||p.y<362.||p.y>469.||sec<.28||sec>9.)return base;
    float dx=p.x-200.;
    float deck=450.55-.122*dx+.00013*dx*dx;
    float sc=1.+.00225*dx;
    float rise=(deck-p.y)/sc;
    if(rise<-.9||rise>66.)return base;
    float station=log(sc)/.00225;
    float front=-141.+50.*(sec-.73);
    // x measures distance back from the front of the locomotive.
    float x=front-station, y=rise;
    if(x< -42.||x>172.)return base;
    float alpha=smoothstep(.28,.96,sec)*(1.-smoothstep(8.22,8.97,sec));
    float forest=85.+3.*railCloud(p*.36)+4.*sin(p.y*.12);
    float gate=317.-1.6*smoothstep(8.,10.,y);
    float route=smoothstep(forest-10.,forest+10.,p.x)*(1.-smoothstep(gate-1.2,gate+.25,p.x));
    float track=smoothstep(-.5,.66,y);
    vec3 amber=vec3(1.,.56,.174);
    vec3 c=base;
    if(y>8.&&x>0.&&x<133.){
        // Separate puffs have a rising, decelerating trajectory in a crosswind.
        float wind=sec*6.1;
        vec2 vapor=vec2(x-6.8,y-13.1);
        float ttl=clamp(vapor.x*.0105,0.,1.);
        float g=railCloud(vec2(x*.24-wind*1.6,y*.28-sec*2.3));
        float f=railCloud(vec2(x*.11-wind*.86,y*.12-sec*.6));
        vapor+=vec2((g-.5)*2.5,(f-.5)*6.+(g-.5)*2.)*(.17+ttl);
        float amount=0.;
        for(int i=0;i<12;i++){
            float age=(float(i)+fract(wind))/6.1;
            float u=age*.51;
            float id=floor(wind)-float(i);
            vec2 center=vec2(age*(34.+8.*age),25.*(1.-exp(-age*1.8))+age*2.4);
            center+=u*vec2(3.*sin(id*1.17),4.5*cos(id*2.48));
            vec2 r=(vapor-center)/vec2(2.7+12.*u,3.5+8.8*u);
            float s=exp(-dot(r,r))*(1.-smoothstep(.04,1.,u))*smoothstep(0.,.10,age);
            amount+=s;
        }
        float plume=(1.-exp(-amount*1.17))*(.53+.33*g+.38*f);
        plume+=.55*railBell((vapor.x-1.)/2.)*railBell((vapor.y-1.8)/3.9);
        float sun=clamp(.14+(y-16.)*.022+.15*g,0.,1.);
        vec3 steam=mix(vec3(.26,.357,.45),vec3(.70,.805,.916),sun);
        float edge=smoothstep(59.,93.,p.x)*(1.-smoothstep(305.,317.,p.x));
        c=mix(c,steam,clamp(plume*.74*edge*smoothstep(8.,13.,y),0.,1.));
    }
    c=mix(c,base,.04);
    vec3 car=c;
    vec3 metal=vec3(.035,.060,.095);
    vec3 rim=vec3(.483,.574,.674);
    vec3 crimson=vec3(.38,.062,.038);
    float lamp=0.;
    if(y<16.8&&x> -3.&&x<169.){
        vec2 q=vec2(x,y);
        car=mix(car,metal,railBox(q,vec2(82.,1.91),vec2(81.1,.69),.11));
        if(x<45.){
            // Front buffer, boiler hoops, chimney cap, pressure dome, and cab.
            car=mix(car,vec3(.54,.085,.034),railBox(q,vec2(13.4,3.24),vec2(13.5,.66),.26));
            car=mix(car,metal,railBox(q,vec2(7.,10.35),vec2(1.34,3.4),.36));
            car=mix(car,vec3(.095,.13,.172),railBox(q,vec2(7.,13.28),vec2(2.02,.74),.33));
            car=mix(car,rim*.83,railBox(q,vec2(7.,13.94),vec2(1.94,.22),.12));
            car=mix(car,vec3(.39,.22,.075),railBox(q,vec2(13.8,9.23),vec2(1.46,1.47),1.12));
            float boiler=railBox(q,vec2(11.,6.56),vec2(9.45,3.08),1.12);
            float hoop=railBell((mod(x+.7,5.45)-2.7)/.34);
            vec3 steel=metal+vec3(.093,.03,.02)+rim*(.42*railBell((y-8.48)/.68)+.33*hoop);
            steel+=vec3(.94,.53,.17)*hoop*.35;
            car=mix(car,steel,boiler);
            car=mix(car,crimson,railBox(q,vec2(22.6,7.12),vec2(4.28,4.36),.38));
            car=mix(car,metal,railBox(q,vec2(22.6,11.29),vec2(4.94,.87),.56));
            car=mix(car,rim*.83,railBox(q,vec2(22.6,12.22),vec2(4.57,.25),.2));
            lamp+=railBox(q,vec2(21.82,8.03),vec2(1.55,1.49),.43);
            car=mix(car,crimson*.76,railBox(q,vec2(36.5,5.),vec2(7.47,2.9),.5));
            car=mix(car,metal,railBox(q,vec2(36.5,7.8),vec2(6.44,1.3),1.1));
            car=mix(car,amber*.74,railBox(q,vec2(36.5,5.8),vec2(6.9,.20),.12));
            for(int k=0;k<3;k++){
                float r=length(q-vec2(6.45+float(k)*5.8,2.52));
                car=mix(car,metal+vec3(.34,.12,.04)*railBell((r-2.05)/.38),1.-smoothstep(2.1,2.67,r));
            }
            car=mix(car,rim*.8,railBox(q,vec2(12.2+.8*cos(front*.42),2.16+.64*sin(front*.42)),vec2(6.8,.23),.2));
        }else if(x<165.){
            // Three coaches, each with six pools of light behind brass mullions.
            float n=floor((x-45.)/40.);
            float s=mod(x-45.,40.)-20.;
            vec2 a=vec2(s,y);
            float side=railBox(a,vec2(0.,6.),vec2(19.3,4.39),.84);
            float panel=.79+.20*railBell((y-4.)/1.21)+.07*sin(s*4.);
            car=mix(car,crimson*panel,side);
            car=mix(car,amber*.58,railBox(a,vec2(0.,4.4),vec2(18.9,.18),.15));
            car=mix(car,metal,railBox(a,vec2(0.,10.31),vec2(19.52,1.38),1.15));
            car=mix(car,rim*.89,railBox(a,vec2(0.,11.49),vec2(18.48,.29),.24));
            float w=mod(s,5.75)-2.875;
            float bright=.71+.25*sin(floor(s/5.75)*8.4+n*1.83+1.5);
            float win=railBox(vec2(w,y),vec2(0.,6.98),vec2(1.92,1.72),.52)*(1.-smoothstep(16.8,17.4,abs(s)));
            lamp=win*bright*(1.-.21*railBell(w/.28));
            car+=vec3(.12,.032,.008)*win;
            if(n>1.5)car+=vec3(1.13,.034,.006)*railBell((s-18.86)/1.22)*railBell((y-4.3)/1.33);
        }
        car+=vec3(1.46,.87,.35)*lamp;
    }
    // Warm light on the stone balustrade and through the mist ahead.
    float lens=railBell((x-1.45)/.99)*railBell((y-6.77)/1.12);
    float lampGlow=railBell((x-1.45)/5.81)*railBell((y-6.77)/4.15);
    float beam=railBell((y-6.77-x*.073)/(1.+max(-x,0.)*.165))*railBell(x/20.)*(1.-smoothstep(-2.,1.4,x));
    car+=vec3(1.,.718,.389)*(lens*2.45+lampGlow*.57+beam*.39);
    car+=amber*.20*railBell(x/8.)*railBell(y/2.);
    // Restored pre-existing lamps and posts along the near side of the bridge.
    float post=smoothstep(.05,.50,base.r-base.b*.7)*(1.-smoothstep(5.,8.,y));
    float core=smoothstep(.48,.88,base.r);
    car=mix(car,base,clamp(post+core,0.,1.));
    vec3 scene=mix(c,car,route*track);
    return mix(base,scene,alpha);
}
