// Small ferries seen from the far bank. The ripples lag behind the stern.
vec3 crossing(vec3 c,vec2 p,float time){
    if(p.y<.685 || p.y>.98 || p.x<.43 || p.x>.98)return c;
    for(int i=0;i<3;i++){
        float k=float(i),t=time-2.2;
        float scale=(1.-.21*k)*(1.-.029*t);
        vec2 center=vec2(.813-.114*k-(.028-.005*k)*t,.845-.050*k-(.014-.002*k)*t+.001*sin(time*4.+k));
        vec2 q=(p-center)*vec2(2560,1600)/scale;
        if(abs(q.x)>187.||abs(q.y)>160.)continue;
        float wind=sin(q.y*.6+t*4.)+.54*sin(q.y*1.71-t*6.+k);
        float wake=abs(q.y-.14*q.x)-q.x*.085;
        c+=vec3(.25,.41,.59)*smoothstep(22.,55.,q.x)*(1.-smoothstep(50.,173.,q.x))*exp(-wake*wake*.25)*(.29+.14*wind);
        float z=q.x/51.;
        float bow=4.*z*z+6.*pow(abs(z),6.);
        float top=-9.-bow;
        float hull=smoothstep(top-1.,top+.5,q.y)*(1.-smoothstep(-17.*z*z,1.-17.*z*z,q.y))*(1.-smoothstep(.92,1.,abs(z)));
        c=mix(c,vec3(.027,.039,.061)+vec3(.49,.24,.061)*exp(-abs(q.y-top)*.9-abs(q.x+25.)*.028),hull);
        vec2 l=q-vec2(-27.,-23.+.6*sin(time*5.+k));
        if(abs(l.x)<1.1 && l.y>0. && l.y<14.)c*=.23;
        float lit=.92+.08*sin(time*9.+k*6.);
        float g=length(l);
        vec3 amber=vec3(1.,.58,.18);
        c+=lit*amber*(1.7*exp(-dot(l,l)*.083)+.51*exp(-g*.13)+.13*exp(-g*.055));
        if(q.y>0.){
            float dx=l.x+wind*(3.+q.y*.067);
            c+=amber*lit*exp(-dx*dx/(38.+q.y*2.)-q.y*.036)*(.36+.29*wind+.19*cos(q.y*2.3));
        }
    }
    return c;
}
