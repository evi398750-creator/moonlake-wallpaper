// A small, backlit woodland courier. Positions in the landscape's 1585 x 992 space.
float owlCoverage(float d,float w) {
    return 1.0-smoothstep(-w,w,d);
}
float owlOval(vec2 p,vec2 r) {
    return (length(p/r)-1.)*min(r.x,r.y);
}
float owlLine(vec2 p,vec2 a,vec2 b) {
    vec2 ab=b-a;
    return length(p-a-ab*clamp(dot(p-a,ab)/dot(ab,ab),0.,1.));
}
vec3 owlWing(vec3 sky,vec2 p,float side,float phi,float drive,float w,float silver) {
    // The elbow rises first. The wrist bends and the primaries follow with a delay.
    float nearSide=step(0.,side);
    float shoulder=drive*sin(phi);
    float wrist=drive*sin(phi-.80);
    float tip=drive*sin(phi-1.44);
    float folding=drive*smoothstep(-.2,.95,cos(phi-.45));
    float span=mix(27.7,39.6,nearSide)*(1.-.21*folding-.18*shoulder*shoulder);
    float x=side*p.x-.7;
    if(x<-1. || x>span+1.) return sky;
    float f=clamp(x/span,0.,1.);
    float inner=min(f/.47,1.);
    float outer=max((f-.47)/.53,0.);
    // Smooth over the hinge where inner and outer primaries overlap.
    float a=f-.47, h=.5*(a+sqrt(a*a+.018));
    float lift=((f-h)/.47)*(7.7*shoulder+1.6*wrist)+(h/.53)*(7.0*wrist+6.5*tip);
    float y=-1.2-2.75*sin(f*3.5)+1.7*side*f-lift-1.7*folding*inner;
    float halfWidth=(4.05+1.65*sin(f*3.22))*sqrt(max(0.,1.-pow(f,7.)));
    float local=p.y-y;
    // Long, splayed fingers at the outer edge give way to shorter secondaries.
    float row=f*15.+local*(.065+.105*outer)-.48*outer*outer;
    float part=fract(row);
    float notch=pow(abs(2.*part-1.),3.);
    float trailing=halfWidth-(.54+1.62*outer)*notch;
    float dist=max(max(-x,x-span),max(-local-halfWidth,local-trailing));
    float crossFeather=clamp(.5+.5*local/(halfWidth+.01),0.,1.);
    float shaft=exp(-75.*(part-.58)*(part-.58));
    float stripe=.5+.5*cos(17.*crossFeather+.9*sin(row*1.7));
    float bars=.5+.5*cos(20.*crossFeather+1.25*abs(part-.47)+.01*row*row);
    float covert=.5+.5*sin(row*9.4+2.*sin(54.*crossFeather));
    vec3 plume=mix(vec3(.34,.262,.196),vec3(.085,.078,.087),crossFeather);
    plume*=.65+.22*stripe+.17*shaft-.2*notch+.34*bars;
    plume+=vec3(.12,.105,.087)*covert*(1.-smoothstep(.13,.54,crossFeather));
    plume*=mix(.67,.94,nearSide);
    float rim=exp(-abs(local+halfWidth)*2.26);
    plume+=vec3(.59,.68,.80)*rim*silver;
    plume+=vec3(.30,.36,.44)*.36*outer*exp(-abs(local-trailing)*2.);
    return mix(sky,plume,owlCoverage(dist,w));
}
vec3 owlScene(vec3 base,vec2 p,float sec) {
    if(sec<8.25 || sec>=15.65 || p.x>780. || p.y>340.) return base;
    float u=(sec-8.25)/7.40;
    float phi=6.2831853*(16.55*u+.23*sin(6.2831853*u));
    float drive=.94*(1.-.91*smoothstep(.57,.66,u)*(1.-smoothstep(.748,.828,u)));
    drive*=1.-.81*smoothstep(.22,.27,u)*(1.-smoothstep(.31,.38,u));
    float size=.295+.32*u+1.03*u*u;
    vec2 center=vec2(707.-256.*u-541.*u*u,109.+145.*u-45.*sin(3.14159265*u)+8.*sin(12.56637*u));
    if(abs(p.x-center.x)>47.*size || abs(p.y-center.y)>43.*size) return base;
    center.y+=size*drive*1.75*sin(phi-.76);
    float bank=.25*sin(u*8.8-.77)-.115+.042*drive*sin(phi+.35);
    float c=cos(bank),s=sin(bank);
    vec2 q=mat2(c,-s,s,c)*(p-center)/size;
    float w=.30/size;
    float silver=1.-.72*exp(-dot(p-vec2(263.,188.),p-vec2(263.,188.))/1450.);
    vec3 dest=owlWing(base,q,-1.,phi,drive,w,silver);
    dest=owlWing(dest,q,1.,phi,drive,w,silver);
    // Offset tail fan, soft streaks in the barred belly plumage.
    vec2 tail=mat2(.975,.222,-.222,.975)*(q-vec2(8.,1.1));
    float t=owlOval(tail,vec2(6.8,3.3))+.24*cos(tail.y*3.3);
    dest=mix(dest,vec3(.123,.107,.098)+.036*cos(3.3*tail.y),owlCoverage(t,w));
    float body=owlOval(q,vec2(8.2,5.8));
    float breast=.52+.19*cos(q.x*2.+.13*q.y*q.y)*cos(2.6*q.y);
    vec3 chest=mix(vec3(.122,.095,.089),vec3(.48,.38,.264),breast*smoothstep(-3.,5.,q.y));
    dest=mix(dest,chest,owlCoverage(body,w));
    // A parchment envelope flutters a few degrees below the talons.
    float pitch=-.14+.12*sin(27.*u)+.085*drive*sin(phi-1.4);
    float co=cos(pitch),si=sin(pitch);
    vec2 e=mat2(co,-si,si,co)*(q-vec2(1.7,8.78+.29*sin(phi-.7)*drive));
    vec2 edge=abs(e)-vec2(5.32,3.18);
    float paper=max(edge.x,edge.y);
    vec3 ivory=vec3(.81,.696,.509)*(.88+.045*e.y-.014*e.x);
    float fold=owlLine(vec2(abs(e.x),e.y),vec2(0.,.63),vec2(5.36,-3.15));
    ivory=mix(ivory,vec3(.35,.21,.128),owlCoverage(fold-.22,w));
    ivory=mix(ivory,vec3(.68,.065,.023),owlCoverage(length(e-vec2(0.,.35))-1.12,w));
    dest=mix(dest,vec3(.094,.078,.079),owlCoverage(paper-.43,w));
    dest=mix(dest,ivory,owlCoverage(paper,w));
    for(int i=0;i<2;i++){
        float x=float(i)*4.-.35;
        float foot=owlLine(q,vec2(x,4.),vec2(x+.23,6.54));
        dest=mix(dest,vec3(.30,.20,.113),owlCoverage(foot-.51,w));
        float claw=owlLine(q,vec2(x+.1,5.1),vec2(x+.91,6.37));
        dest=mix(dest,vec3(.152,.109,.089),owlCoverage(claw-.24,w));
    }
    // Tawny facial disk and tiny amber catchlights, viewed three-quarter front.
    vec2 h=q-vec2(-3.86,-1.52);
    float radial=atan(h.y,h.x);
    float streak=.50+.17*cos(38.*radial+length(h)+1.8*sin(radial*9.))+.19*sin(h.y*7.+h.x*h.x*3.5);
    float crown=owlOval(h,vec2(5.44,4.93))-.14*streak;
    vec3 hood=vec3(.196,.154,.117)*(.82+.35*streak)+vec3(.48,.59,.69)*silver*exp(-abs(crown)*2.)*smoothstep(.5,4.7,-h.y);
    dest=mix(dest,hood,owlCoverage(crown,w));
    for(int i=0;i<2;i++){
        float x=float(i)*3.5-2.63;
        vec2 b=h-vec2(x,.17);
        float mask=owlOval(b,vec2(2.24,3.02));
        vec3 disk=vec3(.434,.352,.270)*(.79+.19*streak+.17*smoothstep(-1.,2.,b.y));
        dest=mix(dest,disk,owlCoverage(mask-.23*streak,w));
        dest=mix(dest,vec3(.082,.069,.062),owlCoverage(length(b)-1.39,w+.1));
        vec2 iris=b+vec2(.24,.01);
        dest=mix(dest,vec3(.815,.477,.139),owlCoverage(length(iris)-.82,w));
        dest=mix(dest,vec3(.052,.045,.049),owlCoverage(length(iris)-.49,w));
        dest=mix(dest,vec3(.74,.734,.605),owlCoverage(length(iris+vec2(.25,.29))-.158,w));
        float brow=owlLine(b,vec2(-1.42,-1.64+.40*(1.-float(i))),vec2(1.34,-1.61+.40*float(i)));
        dest=mix(dest,vec3(.50,.42,.316),owlCoverage(brow-.22,w));
    }
    dest=mix(dest,vec3(.185,.123,.082),owlCoverage(owlLine(h,vec2(-.9,.55),vec2(-1.29,2.27))-.45,w));
    float opacity=smoothstep(.0,.085,u)*(1.-smoothstep(.977,1.,u));
    return mix(base,dest,opacity*(.62+.38*smoothstep(.0,.6,u)));
}
