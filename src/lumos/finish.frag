#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D beauty;
uniform sampler2D hilite;
uniform sampler2D noiseMap;
uniform float t;
uniform float fade;
uniform float focus;
vec3 blurred(float lod){
    vec2 r=vec2(.00039,.000625)*exp2(lod)*.71;
    vec3 a=textureLod(hilite,uv+r,lod).rgb+textureLod(hilite,uv-r,lod).rgb;
    vec2 d=vec2(r.x,-r.y);
    a+=textureLod(hilite,uv-d,lod).rgb+textureLod(hilite,uv+d,lod).rgb;
    return a*.25;
}
void main(){
    vec3 bloom=blurred(1.6)*.24+blurred(2.7)*.32+blurred(4.)*.33+blurred(5.4)*.39+blurred(6.8)*.31;
    vec3 col=texture(beauty,uv).rgb+bloom*vec3(1.,.98,.9)*(.53-.29*focus);
    vec2 d=(uv-.5)*vec2(1.,.96);
    col*=1.035-.76*dot(d,d);
    // Luminous rolloff above diffuse white
    vec3 a=max(col-.76,vec3(0.));
    col=min(col,vec3(.76))+.245*(1.-exp(-a/.245));
    float grain=texture(noiseMap,(gl_FragCoord.xy+floor(t*25.)*vec2(76.,131.))/512.).g-.5;
    col+=grain*.010;
    color=vec4(col*fade,1);
}
