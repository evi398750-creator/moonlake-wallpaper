// Steps painted in emitted light on the stone landing. Footprints are
// projected onto the plane, with a separated heel and alternating left/right
// toe-out. Noise eats away at each print from the heel toward the toe.
float stepOval(vec2 x,vec2 r){return (length(x/r)-1.)*min(r.x,r.y);}
vec3 stoneSteps(vec3 base,vec2 p,float t) {
    if (t<3.25||t>11.8||p.y<850.||p.y>987.||p.x<925.||p.x>1420.) return base;
    vec2 xy=p*vec2(2560./1585.,1600./992.);
    float light=0., halo=0., dust=0.;
    for(int k=0;k<9;k++){
        float i=float(k), side=mod(i,2.)*2.-1.;
        float age=t-3.25-i*.574;
        if(age<0.||age>3.26)continue;
        float h=i/8.;
        vec2 c=vec2(2196.-593.*h+32.*h*h,
                    1500.-20.*h-86.*h*h*h*h+side*(10.-2.5*h));
        vec2 d=xy-c;
        if(abs(d.x)>67.||abs(d.y)>39.)continue;
        float z=1.-.215*h;
        float heading=.29+.25*h+.105*side;
        vec2 toe=vec2(-cos(heading),-sin(heading));
        vec2 q=d/vec2(z,z*.53);
        vec2 b=vec2(dot(q,toe),dot(q,vec2(-toe.y,toe.x))*side);
        float toeBox=stepOval(b-vec2(7.,-.6),vec2(11.5,7.25));
        float arch=stepOval(b-vec2(-1.9,1.85),vec2(5.13,4.55));
        float heel=max(stepOval(b+vec2(12.1,-.68),vec2(6.85,5.68)),b.x+8.5);
        float edge=min(heel,min(arch,toeBox));
        float grain=textureLod(noiseMap,(floor(xy*.65)+.5)/512.,0.).r;
        float phaseLife=smoothstep(0.,.16,age)*(1.-smoothstep(.93+grain*.41,2.89+grain*.32,age-.01*b.x));
        float ground=smoothstep(.052,.19,base.r+base.b);
        float ink=(1.-smoothstep(-.35,1.18,edge))*(.295+.233*grain);
        float etch=exp(-abs(edge)*1.14)*.65;
        float pulse=1.+.9*exp(-sqr((age-.18)*7.));
        light+=phaseLife*ground*(ink+etch)*pulse;
        halo+=phaseLife*gaussian(b/vec2(23.,16.))*.21*pulse;
        for(int j=0;j<4;j++){
            float seed=7.182*i+float(j)*12.036;
            float f=(age-.31*float(j))*.73;
            if(f<=0.||f>=1.)continue;
            vec2 pos=vec2(15.*sin(seed+f*.71),-20.*f+3.*cos(seed*2.));
            float bloom=sin(f*3.14159);
            dust+=bloom*(gaussian((d-pos)/1.17)*1.7+.14*gaussian((d-pos)/4.));
        }
    }
    return base+vec3(1.,.635,.197)*light+vec3(1.,.45,.10)*halo+vec3(1.,.79,.385)*dust;
}

// A warm light behind the stained-glass windows, broken up by the
// existing leadwork, travels from the nave toward the east end.
vec3 lanternWalk(vec3 base,vec2 p,float t){
    if(t<.7||t>7.8||p.x<681.||p.x>926.||p.y<290.||p.y>528.)return base;
    float u=clamp((t-.7)/7.1,0.,1.);
    vec2 pos=vec2(702.+196.*u,385.+4.*sin(t*1.6)+3.*u);
    vec2 delta=p-pos;
    float lit=smoothstep(.09,.52,base.r-.74*base.b);
    float height=smoothstep(302.,374.,p.y)*(1.-smoothstep(437.,469.,p.y));
    float pulse=sin(3.14159*u)*(.88+.12*cos(t*8.3));
    float shine=gaussian(delta/vec2(14.,62.));
    vec3 v=base+vec3(.30,.26,.14)*shine*lit*height*pulse;
    return v+vec3(1.,.56,.21)*pulse*.062*gaussian(delta/vec2(18.,37.));
}
