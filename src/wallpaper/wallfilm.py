import os, sys, time
from pathlib import Path
os.chdir(Path(__file__).resolve().parent)
import moderngl as gl, numpy as np, cv2 as cv


import subprocess,imageio_ffmpeg
from functools import lru_cache
W,H=2560,1600
FPS,SECONDS=24,16
start=time.time()
ctx=gl.create_standalone_context(require=330)
print('Context:',ctx.info['GL_RENDERER'],flush=True)
def target(c=4,typ='f2',size=(W,H)):
    x=ctx.texture(size,c,dtype=typ)
    x.repeat_x=x.repeat_y=False
    return ctx.framebuffer([x]),x
def mip(tex):
    tex.build_mipmaps()
    tex.filter=gl.LINEAR_MIPMAP_LINEAR,gl.LINEAR
def tex(image,rep=False,typ='f1'):
    h,w=image.shape[:2]; c=image.shape[2] if image.ndim==3 else 1
    x=ctx.texture((w,h),c,np.ascontiguousarray(image).tobytes(),dtype=typ)
    x.repeat_x=x.repeat_y=rep
    return x
def quad(shader):
    prog=ctx.program(vertex_shader="""#version 330
    out vec2 uv;
    void main(){
        uv=vec2(gl_VertexID==1?2.:0.,gl_VertexID==2?2.:0.);
        gl_Position=vec4(2.*uv-1.,0,1);
    }""",fragment_shader=shader)
    vao=ctx.vertex_array(prog,[])
    def draw(**kwargs):
        k=0
        for name,arg in kwargs.items():
            if name not in prog: continue
            if isinstance(arg,gl.Texture):
                arg.use(k);prog[name].value=k;k+=1
            elif isinstance(arg,np.ndarray) and arg.ndim:
                prog[name].value=tuple(arg.tolist())
            else:prog[name].value=arg
        vao.render(gl.TRIANGLES,vertices=3)
    return draw
def stage(name):
    return quad(Path(name+'.frag').read_text(encoding='utf-8'))
landscape=stage('midnight')

high=quad("""#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D img;
void main(){
    vec3 v=textureLod(img,uv,0.).rgb;
    float f=max(v.r,max(v.g,v.b));
    color=vec4(v*smoothstep(.32,1.,f)*(.8+.17*clamp(f-1.,0.,2.)),1.);
}""")
pv="""#version 330
in vec2 pos;
in float radius;
in vec3 clr;
in float kind;
out vec3 rgb;
out float mode;
void main(){
    gl_Position=vec4(2.*pos-1.,0.,1.);
    gl_PointSize=2.*radius;
    mode=kind;
    rgb=clr;
}"""
pf="""#version 330
in vec3 rgb;
in float mode;
out vec4 col;
void main(){
    vec2 p=gl_PointCoord*2.-1.;
    float d=dot(p,p);
    if(d>1.)discard;
    float f=0.;
    if(mode<.5) f=.72*exp(-d*16.)+.31*exp(-d*6.);
    else if(mode<1.5){
        vec2 a=abs(p);
        f=exp(-d*92.)+exp(-5.*sqrt(d))*.60+.73*exp(-min(a.x,a.y)*52.-sqrt(d)*3.)+.38*exp(-abs(a.x-a.y)*29.-sqrt(d)*5.9);
    }else f=.87*(1.-smoothstep(.42,1.,d))+.15*exp(-d*5.);
    col=vec4(rgb*f,0.);
}"""
ppr=ctx.program(vertex_shader=pv,fragment_shader=pf)
vbo=ctx.buffer(reserve=7*4*32000,dynamic=True)
pvao=ctx.vertex_array(ppr,[(vbo,'2f 1f 3f 1f','pos','radius','clr','kind')])
ctx.enable(gl.PROGRAM_POINT_SIZE)
source=tex(cv.imread('moonlight.png')[:,:,::-1]);mip(source)
noise=tex(np.random.default_rng(7583).integers(0,256,(512,512,3),dtype='u1'),True)
background,env=target()
hdr,comp=target()
glares,gTex=target()
out,display=target(3,'f1')

wing=ctx.texture((1008,756),4)
wing.repeat_x=wing.repeat_y=False

hero=quad("""#version 330
in vec2 uv;
out vec4 color;
uniform vec4 sn;
uniform float phase;
uniform sampler2D oldwing, newwing;
uniform float between;
void main(){
    vec2 d=(uv-sn.xy)*vec2(1.6,1.);
    float rad=sn.z/1600.;
    float c=cos(sn.w),s=sin(sn.w);
    vec2 pos=mat2(c,-s,s,c)*d/rad;
    vec2 q=.5+pos*vec2(96./1008.,96./756.);
    float l=length(pos);
    if(l>5.85)discard;
    float lev=max(0.,log2(96./sn.z));
    vec4 a=mix(textureLod(oldwing,q,lev),textureLod(newwing,q,lev),between);
    vec2 p=pos-vec2(-.59,-.62);
    float glint=exp(-length(p)*7.)*.89+exp(-abs(p.x*25.)-abs(p.y*1.8))*.71+exp(-abs(p.y*40.)-abs(p.x*2.1))*.72;
    float glow=(.20*exp(-l*l*.36)+.061*exp(-l*l*.16))*(1.-a.a*.95);
    float reflect=.50+.47*sin(phase*3.);
    a.rgb*=vec3(1.05,.987,.95);
    a.rgb+=vec3(1.,.67,.19)*(glow+glint*reflect);
    color=a;
}""")
finish=quad("""#version 330
in vec2 uv;
out vec4 color;
uniform sampler2D raw,bloom;
void main(){
    vec3 v=textureLod(raw,uv,0.).rgb;
    vec3 f=textureLod(bloom,uv,2.3).rgb*.12+textureLod(bloom,uv,3.9).rgb*.14+textureLod(bloom,uv,5.8).rgb*.13;
    vec2 d=(uv-.5)*vec2(1.,.84);
    v*=1.035-.474*dot(d,d);
    v+=f*vec3(1.,.89,.79);
    v=min(v,vec3(.82))+.186*(1.-exp(-max(v-.82,vec3(0.))/.186));
    color=vec4(v,1.);
}""")
rng=np.random.default_rng(17697)
cluster=rng.random((116,9))
hills=rng.random((180,9))
sky=rng.random((158,7))
def cloud(p):
    sets=[]
    def put(x,y,r,col,k=0.):
        x,y,r,k=np.broadcast_arrays(x,y,r,k)
        sets.append(np.column_stack([x/1585.,y/992.,r,col,k]))
    # A tiny, very quiet arc of light just beyond the tip
    h=cluster
    u=h[:,0]
    a=2*np.pi*h[:,4]+p*h[:,2].__mul__(4).astype(int)
    x=1100-u*95+6.4*u*np.cos(2*p)+np.sin(a)*(5.+u*14.)
    y=274-u*80+22*np.sin(u*3.14)+np.cos(a)*(4.+u*16.)
    br=(.18+.82*np.cos(6.28*h[:,6]+p*(1.+np.floor(h[:,3]*2.)))**6)*(.06+.44*h[:,5]**3)
    put(x,y,1.32+3.28*h[:,8],np.array([1.,.68,.28])*br[:,None])
    h=hills
    phi=2.*np.pi*h[:,1]+p
    x=290.+h[:,2]*1250.+h[:,3]*19.*np.sin(phi)
    y=510.+h[:,0]*391.+h[:,5]*21.*np.cos(phi+2.*h[:,8])
    a=(.013+.39*(.5+.5*np.sin(h[:,6]*6.28+p*(2.+np.floor(h[:,4]*3))))**3)*(.27+h[:,7]**2*.88)
    put(x,y,2.4+3.4*h[:,5],a[:,None]*np.array([1.,.66,.26]))
    h=sky
    a=(.14+.86*np.cos(6.28*h[:,6]+p*(1.+np.floor(h[:,3]*2.)))**6)*(.1+.49*h[:,5]**2)
    put(h[:,0]*1280.,h[:,1]*152.,1.8+h[:,3]**6*8.,a[:,None]*np.array([.58,.75,1.]),h[:,3]>.83)
    return np.ascontiguousarray(np.vstack(sets),dtype='f4')
@lru_cache(maxsize=5)
def wingframe(index):
    fr=np.fromfile('snitch/frames/%03d.rgba'%(index%120),np.uint8).reshape(756,1008,4)
    return cv.cvtColor(fr,cv.COLOR_RGBA2mRGBA).tobytes()
wing2=ctx.texture((1008,756),4)
wing2.repeat_x=wing2.repeat_y=False
def frame(n,raw=False):
    u=n/(SECONDS*FPS)
    p=2*np.pi*u
    ctx.disable(gl.BLEND)
    hdr.use()
    landscape(art=source,noiseMap=noise,phase=p)
    ctx.enable(gl.BLEND)
    ctx.blend_func=gl.ONE,gl.ONE
    dots=cloud(p)
    vbo.write(dots.tobytes())
    pvao.render(gl.POINTS,vertices=len(dots))
    sn=((1000.+5.1*np.cos(p*2.)+2.*np.sin(p*3.))/1585.,(187.+4.1*np.sin(3*p)+1.6*np.cos(11*p))/992.,17.96,.085*np.sin(3*p)-.14)
    wt=u*120.+15
    wing.write(wingframe(int(wt)));mip(wing)
    wing2.write(wingframe(int(wt)+1));mip(wing2)
    ctx.blend_func=gl.ONE,gl.ONE_MINUS_SRC_ALPHA
    hero(oldwing=wing,newwing=wing2,between=wt%1.,sn=sn,phase=p)
    ctx.disable(gl.BLEND)
    glares.use();high(img=comp)
    mip(gTex)
    out.use()
    finish(raw=comp,bloom=gTex)
    b=out.read(components=3,alignment=1)
    if raw:return b
    return np.frombuffer(b,np.uint8).reshape(H,W,3)[:,:,::-1]
def test():
    a=frame(0)
    cv.imwrite('wall/Moonlake.jpg',a,[cv.IMWRITE_JPEG_QUALITY,97])
    cv.imwrite('wallpreview.jpg',cv.resize(a,(1600,1000),interpolation=cv.INTER_AREA),[cv.IMWRITE_JPEG_QUALITY,97])
    b=frame(384)
    print('cycle equality',np.mean(cv.absdiff(a,b)))
    pics=[]
    for n in [0,4,9,13,17,26]:
        q=frame(n)
        pics.append(q[173:504,1410:1870])
    cv.imwrite('wingscheck.jpg',np.vstack([np.hstack(pics[0:3]),np.hstack(pics[3:])]),[cv.IMWRITE_JPEG_QUALITY,96])
def encode():
    ff=imageio_ffmpeg.get_ffmpeg_exe()
    args=['-c:v','libx264','-threads','9','-crf','14','-preset','medium','-maxrate','24M','-bufsize','38M','-profile:v','high','-g','192','-tune','animation','-x264-params','deblock=-1,-1:ref=3:aq-mode=3']
    proc=subprocess.Popen([ff,'-hide_banner','-loglevel','warning','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(FPS),'-i','pipe:0','-an','-vf','scale=out_color_matrix=bt709:in_range=full:out_range=tv,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-color_range','tv',*args,'-movflags','+faststart','-metadata','title=Moonlake | Lumos','wall/Moonlake.mp4'],stdin=subprocess.PIPE)
    for n in range(SECONDS*FPS):
        proc.stdin.write(frame(n,True))
        if n%48==0:print(n,'frames',round(time.time()-start,1),'s',flush=True)
    proc.stdin.close()
    if proc.wait():raise RuntimeError('encoding failed')
if __name__=='__main__':
    if 'render' in sys.argv: encode()
    else:test()
    print('Done',round(time.time()-start,1),'s',flush=True)
