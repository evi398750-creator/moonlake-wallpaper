#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D scenery;
uniform float focus;
void main(){
    vec3 sharp=textureLod(scenery,uv,0.).rgb;
    if(focus<.01){color=vec4(sharp,1.);return;}
    float level=max(0.,log2(focus*12.));
    vec3 sum=vec3(.0);
    float w=0.;
    vec2 p=vec2(1.0,0.);
    for(int i=0;i<42;++i){
        p=mat2(-.7373688,-.6754903,.6754903,-.7373688)*p;
        vec2 r=p*sqrt((float(i)+.5)/42.)*focus*vec2(.0096,.01536);
        vec3 v=textureLod(scenery,uv+r,level*.84).rgb;
        float k=1.+11.*v.r*v.r;
        sum+=v*k;
        w+=k;
    }
    color=vec4(mix(sharp,sum/w,smoothstep(.0,.105,focus))*(1.-.33*focus),1.);
}
