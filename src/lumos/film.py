import os, sys, time
from pathlib import Path
os.chdir(Path(__file__).resolve().parent)
import moderngl as gl, numpy as np, cv2 as cv
from flight import *
from inscription import title_data
import subprocess,imageio_ffmpeg
from functools import lru_cache
W,H=2560,1600
FPS,SECONDS=60,9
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
landscape=stage('landscape')
dof=stage('dof')
hero=stage('hero')
inscription=stage('inscription')
final=stage('finish')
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
source=tex(cv.imread('lake.png')[:,:,::-1]);mip(source)
noise=tex(np.random.default_rng(7583).integers(0,256,(512,512,3),dtype='u1'),True)
background,env=target()
hdr,comp=target()
glares,gTex=target()
out,display=target(3,'f1')
emblem=tex(title_data(),typ='f4')
wing=ctx.texture((1008,756),4)
wing.repeat_x=wing.repeat_y=False
def frame(t,raw=False):
    lens=camera(t)
    sn=flight(t);f=focus(t)
    v=(flight(t+.001)-flight(t-.001))[:2]*np.array([1.6,1.])*(.0067/.002)
    sweep,prog,width,ty=script(t)
    background.use()
    ctx.disable(gl.BLEND)
    landscape(scene=source, noiseMap=noise,t=t,lens=lens,sn=sn,focus=f)
    if f>0.:mip(env)
    hdr.use()
    dof(scenery=env,focus=f)
    ctx.enable(gl.BLEND)
    ctx.blend_func=gl.ONE,gl.ONE_MINUS_SRC_ALPHA
    if prog>.0:inscription(emblem=emblem,noiseMap=noise,t=t,sweep=sweep,progress=prog,width=width,titleY=ty)
    ctx.blend_func=gl.ONE,gl.ONE
    dots=particles(t)
    vbo.write(dots.tobytes())
    pvao.render(gl.POINTS,vertices=len(dots))
    if -.1<sn[0]<1.10:
        # Premultiplied coverage for correctly filtered wing edges
        im=np.fromfile('snitch/frames/%03d.rgba'%(int(round(t*60))%120),np.uint8).reshape(756,1008,4)
        im=cv.cvtColor(im,cv.COLOR_RGBA2mRGBA)
        wing.write(im.tobytes())
        mip(wing)
        ctx.blend_func=gl.ONE,gl.ONE_MINUS_SRC_ALPHA
        hero(flyer=wing,sn=sn,vel=v,t=t,focus=f)
    ctx.disable(gl.BLEND)
    glares.use()
    high(img=comp)
    mip(gTex)
    out.use()
    fade=float(smooth(-.04,.68,t)*(1.-smooth(8.45,9.02,t)))
    final(beauty=comp,hilite=gTex,noiseMap=noise,t=t,fade=fade,focus=f)
    data=out.read(components=3,alignment=1)
    if raw:return data
    return np.frombuffer(data,np.uint8).reshape(H,W,3)[:,:,::-1]
def tests():
    pics=[]
    for i,t in enumerate([.72,1.48,1.92,2.70,3.42,4.25,4.78,5.45,5.97,6.48,6.98,7.76]):
        pic=frame(t)
        cv.imwrite('scene%02d.jpg'%i,pic,[int(cv.IMWRITE_JPEG_QUALITY),97])
        item=cv.resize(pic,(720,450),interpolation=cv.INTER_AREA)
        pics.append(item)
    cv.imwrite('check.jpg',np.vstack([np.hstack(pics[j:j+3]) for j in range(0,len(pics),3)]),[int(cv.IMWRITE_JPEG_QUALITY),94])
def encode():
    ff=imageio_ffmpeg.get_ffmpeg_exe()
    hw='cpu' not in sys.argv
    enc=['-c:v','h264_nvenc','-preset','p6','-tune','hq','-rc','vbr','-cq','15','-b:v','24M','-maxrate','48M','-bufsize','70M','-spatial-aq','1','-aq-strength','8','-bf','3'] if hw else ['-c:v','libx264','-threads','10','-crf','14','-preset','fast','-maxrate','56M','-bufsize','64M']
    proc=subprocess.Popen([ff,'-hide_banner','-loglevel','warning','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(FPS),'-i','pipe:0','-an','-vf','scale=out_color_matrix=bt709:in_range=full:out_range=tv,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-color_range','tv',*enc,'-profile:v','high','-g','120','-movflags','+faststart','-metadata','title=Harry Potter | Lumos','master.mp4'],stdin=subprocess.PIPE)
    for n in range(SECONDS*FPS):
        data=frame(n/FPS,True)
        proc.stdin.write(data)
        if n%30==0:print(n,'frames',round(time.time()-start,1),'s',flush=True)
    proc.stdin.close()
    if proc.wait():raise RuntimeError('Video encoding failed')
if __name__=='__main__':
    if 'video' in sys.argv:encode()
    elif 'select' in sys.argv:
        for i,x in enumerate(sys.argv[2:]):
            cv.imwrite('pick%d.jpg'%i,frame(float(x)),[int(cv.IMWRITE_JPEG_QUALITY),98])
    else:tests()
    print('Done',round(time.time()-start,1),'s',flush=True)
