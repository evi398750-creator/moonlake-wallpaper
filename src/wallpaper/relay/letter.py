import os, sys, time
if sys.platform=='win32':
    import ctypes
    ctypes.windll.kernel32.SetPriorityClass(ctypes.c_void_p(-1),0x4000)
from pathlib import Path
os.chdir(Path(__file__).resolve().parent)
import moderngl as gl, numpy as np, cv2 as cv


import subprocess,imageio_ffmpeg
from functools import lru_cache
W,H=2560,1600
SAMPLE_SIZE=(W*2,H*2)
WING_ROOT=Path(os.environ.get('MOONLAKE_WINGS','../snitch/frames'))
FPS,SECONDS=60,16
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
    code=Path(name+'.frag').read_text(encoding='utf-8')
    details='\n'.join(Path(f+'.glsl').read_text(encoding='utf-8-sig') for f in ('train','owl','magic'))
    return quad(code.replace('// EXTRA_SCENES',details))
landscape=stage('letter')
name='Ripple'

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
    gl_PointSize=4.*radius;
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
source=tex(cv.imread('../moonlight.png')[:,:,::-1]);mip(source)
character=tex(cv.imread('../backfigure.png')[:,:,::-1]);mip(character)
academy=tex(cv.imread('../stonework.png')[:,:,::-1]);mip(academy)
noise=tex(np.random.default_rng(7583).integers(0,256,(512,512,3),dtype='u1'),True)
hdr,comp=target(size=SAMPLE_SIZE)
comp.filter=gl.LINEAR,gl.LINEAR
glares,gTex=target(size=SAMPLE_SIZE)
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
    float lev=max(0.,log2(48./sn.z));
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
    // The linear center lookup resolves a 2x2 sample block. Add a
    // limited amount of local contrast in luminance only.
    vec3 v=textureLod(raw,uv,0.).rgb;
    vec2 dt=2./vec2(textureSize(raw,0));
    vec3 avg=.25*(textureLod(raw,uv+vec2(dt.x,0.),0.).rgb+textureLod(raw,uv-vec2(dt.x,0.),0.).rgb
                 +textureLod(raw,uv+vec2(0.,dt.y),0.).rgb+textureLod(raw,uv-vec2(0.,dt.y),0.).rgb);
    const vec3 luma=vec3(.2126,.7152,.0722);
    float y=dot(v,luma);
    float lift=clamp(.33*dot(v-avg,luma),-.011,.019);
    v*=1.+lift/max(y,.12);
    vec3 f=textureLod(bloom,uv,3.3).rgb*.103+textureLod(bloom,uv,4.9).rgb*.125+textureLod(bloom,uv,6.8).rgb*.13;
    vec2 d=(uv-.5)*vec2(1.,.84);
    v*=1.021-.427*dot(d,d);
    v+=f*vec3(1.,.89,.79);
    v=min(v,vec3(.82))+.186*(1.-exp(-max(v-.82,vec3(0.))/.186));
    color=vec4(v,1.);
}""")
rng=np.random.default_rng(782)
stars=rng.random((369,7))
spark=rng.random((1500,10))
rng.random((1160,8))  # Preserve the original sequence for the remaining particle layers.
motes=rng.random((343,9))
lift=rng.random((850,8))
# The wrapped cubic spline is continuous in position and velocity across playback boundaries
# Half-second samples. The last two seconds define the lead-in for Lumos.
keyA=np.array([
 [1005,185,20],[940,146,18],[848,117,15],[742,136,12],
 [654,136,11],[564,99,10],[444,113,11],[358,200,12],
 [314,320,14],[245,448,15],[220,578,17],[297,676,20],
 [442,708,24],[588,688,22],[713,610,17],[789,530,14],
 [861,491,13],[951,496,14],[1002,458,16],[993,396,17],
 [942,353,16],[917,297,14],[935,240,15],[991,222,17],
 [1034,253,17],[1043,300,16],[1013,326,15],[974,309,14],
 [969,261,14],[1005,239,15],[1046,245,18],[1049,223,20]],float)
def route(u):
    k=keyA
    p=np.asarray(u*len(k))
    i=np.floor(p).astype(int)
    t=(p-i)[...,None]
    a,b,c,d=[k[(i+j)%len(k)] for j in (-1,0,1,2)]
    return b+.5*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*b-3*c+d-a)))
def motion(u):
    x,y,r=route(u).T
    dx,dy,_=(route(u+.0005)-route(u-.0005)).T
    p=u*2.*np.pi
    return x+1.4*np.sin(8*p),y+.86*np.sin(22*p)+2.0*np.sin(7*p),r,.31*np.tanh(dy/1.8)+.052*np.sin(5.*p)-.033
def cloud(p,wide=False):
    sets=[]
    def put(x,y,r,col,k=0.):
        x,y,r,k=np.broadcast_arrays(x,y,r,k)
        sets.append(np.column_stack([x/1585.,y/992.,r,col,k]))
    u=p/(2*np.pi)
    h=stars
    a=(.073+.927*np.sin(p*(1.+np.floor(h[:,5]*3.))+6.*h[:,6])**6)*(.062+.56*h[:,3]**3)
    put(90.+h[:,0]*1150.,h[:,1]*180.,(1.68+h[:,2]**6*10.),a[:,None]*np.array([.65,.84,1.]),h[:,2]>.85)
    # A few swift lights in the upper sky with fading gold and silver tails
    for t0,x0,y0,vx,vy,dur in [(1.78,941,21,-237,108,1.34),(8.57,131,27,195,92,1.71),(12.58,1151,51,-297,92,1.56)]:
        t=(u*16.-t0)/dur
        if t<0 or t>1.1: continue
        b=np.linspace(0,.39,245)
        a=np.sin(np.pi*t/1.1)**2
        xy=t-b
        put(x0+vx*xy,y0+vy*xy,1.99,a*(1.-b[:,None]/.39)**2.2*np.array([.32,.47,.70]))
        put(x0+vx*t,y0+vy*t,12.3,a*np.array([[1.,1.4,1.8]]),1.)
    # Fireflies near the water and in the reeds
    h=motes
    v=np.mod(u+h[:,0],1.)
    x=(h[:,1]**.95*1317.+94.)+13*np.cos(3*p+h[:,2]*np.pi*2.)
    y=(565.+h[:,5]*372.)-123.*v+21.*np.sin(p*2.+h[:,7]*6.28)
    a=(.57+.43*np.sin(p*(4.+np.floor(h[:,3]*6.))+h[:,7]*10.))*np.sin(v*np.pi)**2
    a*=.45+h[:,8]**4*.99
    put(x,y,2.8+6.*h[:,2],a[:,None]*np.array([1.,.62,.19]))
    put(x,y,7.+14.*h[:,2],a[:,None]*np.array([.073,.036,.007]))
    if not wide:
        # An ascending fountain of embers at the wand
        x0,y0=(1100.5,274.)
        h=lift
        v=np.mod(5*u+h[:,0],1.)
        mag=.68
        x=x0+mag*(-v*91.+np.sin(9.5*v+3*p+5*h[:,7])*34.*v+93.*(h[:,5]-.5)*v)
        y=y0+mag*(-v*165.+(h[:,3]-.5)*v*112.)
        a=np.maximum(0,1.-v)**1.8*(.34+.66*np.sin(17.*p+h[:,3]*10.)**6)*(.14+.56*h[:,6]**4)*(.41+.59*np.cos(p*3.+v*1.8)**4)
        put(x,y,2.1+4.85*h[:,2]**3,a[:,None]*np.array([1.27,.77,.26]))
        # Delicate rising spirals springing from the wand on alternate breaths.
        for k in [0.,1.]:
            h=lift
            b=np.mod(h[:,2]+6.*u,1.)
            c=12.*b-3.*p+k*np.pi
            pulse=(.5+.5*np.cos(3*p-4.*b))**1.8
            power=np.sin(np.pi*b)**.65*pulse
            w=mag*b
            x=x0+w*(-144.+(37.+20.*b)*np.sin(c)+28.*(h[:,4]-.5))
            y=y0+w*(-153.+56.*np.cos(c)+22.*(h[:,5]-.5))
            put(x,y,1.85+2.9*h[:,6]**4,(power*(.07+.46*h[:,3]**4))[:,None]*np.array([1.,.69,.26]))
            put(x,y,10.+h[:,5]*9.,(power*.0085)[:,None]*np.array([1.,.51,.08]))
    # Volumetric golden trail with fine intertwined strands
    age=np.linspace(0.,1.43,548)
    ax,ay,ar,_=motion(u-age/16.)
    f=(1.-age/1.43)**2.35
    for strand in range(3):
        theta=4*p-9.9*age+strand*2.0944
        x=ax+(1.8+age*12.)*np.cos(theta)
        y=ay+(1.8+age*13.)*np.sin(theta)+age*age*5.
        a=f[:,None]*np.array([.22,.131,.038])*(1.-.24*strand)
        put(x,y,2.84-strand*.44,a)
        if strand==0:put(x,y,12.,a*.093)
    h=spark
    age=np.mod(8.*u+h[:,0],1.)*2.
    ax,ay,r,_=motion(u-age/16.)
    phi=h[:,2]*np.pi*2.+2.*p
    rr=(age*.94+.12)*(1.4+h[:,3]**2*39.)
    x=ax+np.cos(phi)*rr
    y=ay+np.sin(phi)*rr+age**2*17.
    a=(.26+.74*np.cos(15.*p+15.*h[:,5])**4)*(.39+1.5*h[:,6]**5)*np.maximum(0.,1.-age*.50)**2.
    tint=(np.array([1.,.52,.13])+h[:,7,None]*np.array([.0,.36,.44]))*a[:,None]
    put(x,y,1.87+3.*h[:,1]+2.2*h[:,3]**11,tint)
    b=h[:,9]>.963
    put(x[b],y[b],10.+h[b,5]*14.,tint[b]*.88,1.)
    return np.ascontiguousarray(np.vstack(sets),dtype='f4')
@lru_cache(maxsize=5)
def wingframe(index):
    fr=np.fromfile(WING_ROOT/('%03d.rgba'%(index%120)),np.uint8).reshape(756,1008,4)
    return cv.cvtColor(fr,cv.COLOR_RGBA2mRGBA).tobytes()
wing2=ctx.texture((1008,756),4)
wing2.repeat_x=wing2.repeat_y=False
def frame(n,raw=False):
    u=(n%(SECONDS*FPS))/(SECONDS*FPS)
    p=2*np.pi*u
    ctx.disable(gl.BLEND)
    hdr.use()
    sx,sy,r,bank=motion(u)
    amp=(.5+.5*np.cos(6.*p+.5))**3
    landscape(art=source,student=character,academy=academy,noiseMap=noise,phase=p,globe=(float(sx),float(sy)),wand=amp)
    ctx.enable(gl.BLEND)
    ctx.blend_func=gl.ONE,gl.ONE
    dots=cloud(p)
    vbo.write(dots.tobytes())
    pvao.render(gl.POINTS,vertices=len(dots))
    sn=(sx/1585.,sy/992.,r,bank)
    wt=u*240.+15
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
def encode():
    ff=imageio_ffmpeg.get_ffmpeg_exe()
    args=['-c:v','libx264','-threads','7','-crf','13','-preset','fast','-maxrate','84M','-bufsize','110M','-profile:v','high','-g','960','-bf','0','-level:v','5.1','-x264-params','deblock=-1,-1:ref=3:aq-mode=3:aq-strength=0.9:chroma-qp-offset=-2:scenecut=0:ipratio=1.25:zones=0,0,q=11/948,951,q=16/952,955,q=14/956,958,q=12/959,959,q=11']
    proc=subprocess.Popen([ff,'-hide_banner','-loglevel','warning','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(FPS),'-i','pipe:0','-an','-vf','scale=out_color_matrix=bt709:in_range=full:out_range=tv,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-color_range','tv',*args,'-movflags','+faststart','-metadata','title=Moonlake | '+name,name+'.mp4'],stdin=subprocess.PIPE)
    for n in range(SECONDS*FPS):
        proc.stdin.write(frame(n,True))
        if n%48==0:print(n,'frames',round(time.time()-start,1),'s',flush=True)
    proc.stdin.close()
    if proc.wait():raise RuntimeError('encoding failed')

import json
def contact(i):
    u=i/(SECONDS*FPS)
    x,y,r,bank=motion(u)
    return dict(frame=i,x=float(x/1585.),y=float(y/992.),radius1600=float(r),
                bankRadians=float(bank),wing=float((u*240.+15.)%120.))
if __name__=='__main__':
    Path('handoff.json').write_text(json.dumps(dict(fps=FPS,size=[W,H],samples=[
        contact(i) for i in range(-120,61)]),indent=2),encoding='ascii')
    first=frame(0)
    cv.imwrite(name+'.jpg',first,[cv.IMWRITE_JPEG_QUALITY,99,cv.IMWRITE_JPEG_SAMPLING_FACTOR,cv.IMWRITE_JPEG_SAMPLING_FACTOR_444])
    print(name,'loop equality',np.mean(cv.absdiff(frame(SECONDS*FPS),first)),flush=True)
    if 'render' in sys.argv:encode()
    else:
        grid=[]
        for i in (0,183,307,362,399,807):
            pic=frame(i)
            grid.append(cv.resize(pic,(768,480),interpolation=cv.INTER_AREA))
        cv.imwrite(name+'check.jpg',np.vstack([np.hstack(grid[i:i+2]) for i in [0,2,4]]),[cv.IMWRITE_JPEG_QUALITY,94])
        for i in [240,320,360,388,420,840]:
            cv.imwrite('sample%03d.jpg'%i,frame(i),[cv.IMWRITE_JPEG_QUALITY,98])
    