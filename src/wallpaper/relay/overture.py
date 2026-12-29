"""Four-second fly-by. Last beat matches the ball across the cut to the near shore."""
import letter as w
from letter import np,ctx,gl,cv,sys,subprocess,imageio_ffmpeg,Path
from inscription import title_data
def ease(a,b,x):
    f=np.clip((x-a)/(b-a),0.,1.)
    return f*f*(3.-2.*f)
# The second half of the retreat sweeps along the lettering.
keys=np.array([
 [-2.,2000,200,11,0],[-.38,1680,290,22,-6],[0.,1350,370,34,-14],
 [.28,1040,478,44,-12],[.61,810,438,61,1],[.87,763,405,70,-4],
 [1.08,728,409,60,-9],[1.38,472,334,42,-23],[1.56,351,213,21,-20],
 [1.73,394,121,16,13],[2.08,751,119,15,1],[2.45,1165,122,16,-2],
 [2.67,1253,162,19,22],[2.90,1152,265,23,13],[3.22,995,343,42,-8],
 [3.49,807,400,102,-14],[3.66,756,361,145,2],[3.83,929,235,52,13],[3.94,1011,190,21,-8],[4.,1005,185,20,-11]],float)
vel=np.gradient(keys[:,1:],keys[:,0],axis=0)
ordinary=w.motion
def fly(u):
    t=u*16.-12.
    i=np.clip(np.searchsorted(keys[:,0],t,'right')-1,0,len(keys)-2)
    dt=keys[i+1,0]-keys[i,0]
    p=np.clip((t-keys[i,0])/dt,0.,1.)[...,None]
    q=keys[i,1:]+(keys[i+1,1:]-keys[i,1:])*p*p*(3-2*p)+p*(1-p)*dt[...,None]*((1-p)*vel[i]-p*vel[i+1])
    q[...,3]=np.radians(q[...,3])
    a=ease(3.86,3.96,t)
    return tuple((1-a)*v+a*b for v,b in zip(q.T,ordinary(u)))
w.motion=fly
wide=Path('../../lumos')
lake=w.tex(cv.imread(str(wide/'lake.png'))[:,:,::-1])
w.mip(lake)
watercode=(wide/'landscape.frag').read_text(encoding='utf-8-sig')
vista=w.quad(watercode.replace('void main(){', Path('boats.glsl').read_text()+'\nvoid main(){').replace('color=vec4(c,1.);','color=vec4(crossing(c,p,t),1.);'))
emblem=w.tex(title_data(),typ='f4')
title=w.stage('inscription')
bg,background=w.target(size=w.SAMPLE_SIZE)
focus=w.quad("""#version 330
in vec2 uv;
out vec4 color;
uniform float amount;
uniform sampler2D scenery;
void main(){
    vec2 q=(uv-.5)/(1.+amount*.035)+.5;
    vec3 rgb=textureLod(scenery,q,amount*4.78).rgb;
    color=vec4(rgb*(1.-amount*.33),1.);
}""")
def shot(n):
    t=n/60.
    u=(12.+t)/16.
    p=u*2*np.pi
    ctx.disable(gl.BLEND)
    sx,sy,r,bank=fly(u)
    blur=ease(26.,105.,r)*(1.-.35*ease(2.8,3.5,t))
    if blur>0:bg.use()
    else:w.hdr.use()
    glide=ease(0.,4.,t)
    lens=(.014-.021*glide,-.017-.011*glide,1.047+.092*glide)
    vista(scene=lake,noiseMap=w.noise,t=t+2.2,lens=lens,
          sn=(sx/1585.,sy/992.,r,bank),focus=float(blur))
    if blur>0:
        w.mip(background)
        w.hdr.use()
        focus(scenery=background,amount=float(blur))
    ctx.enable(gl.BLEND)
    ctx.blend_func=gl.ONE,gl.ONE_MINUS_SRC_ALPHA
    if 1.56<t<3.73:
        width=.435+.018*ease(1.56,3.73,t)
        sweep=((sx/1585.-.5)/width+.5) if t<2.5 else 1.35
        alpha=ease(1.56,1.73,t)*(1-ease(3.04,3.46,t))
        title(emblem=emblem,noiseMap=w.noise,t=6.78+(t-2.39)*1.38,
              sweep=float(sweep),progress=float(alpha),width=float(width),titleY=.118)
    ctx.blend_func=gl.ONE,gl.ONE
    dots=w.cloud(p,wide=True)
    # Dissolve only residual sparks from the cinematic flight into the loop.
    if t>3.82:
        w.motion=ordinary
        other=w.cloud(p,wide=True)
        w.motion=fly
        f=ease(3.82,3.99,t)
        dots[:,3:6]*=1.-f
        other[:,3:6]*=f
        dots=np.vstack((dots,other))
    dots[:,3:6]*=1.-blur*.71
    w.vbo.write(dots.tobytes())
    w.pvao.render(gl.POINTS,vertices=len(dots))
    wt=u*240.+15.-(1.-ease(2.5,3.2,t))*37.*(2.8-t)
    for j,tex in enumerate([w.wing,w.wing2]):
        tex.write(w.wingframe(int(wt)+j));w.mip(tex)
    ctx.blend_func=gl.ONE,gl.ONE_MINUS_SRC_ALPHA
    w.hero(oldwing=w.wing,newwing=w.wing2,between=wt%1.,sn=(sx/1585.,sy/992.,r,bank),phase=p)
    ctx.disable(gl.BLEND)
    w.glares.use();w.high(img=w.comp);w.mip(w.gTex)
    w.out.use();w.finish(raw=w.comp,bloom=w.gTex)
    return w.out.read(components=3,alignment=1)
if __name__=='__main__':
    # Match the flyer only. The establishing shot stays across the lake.
    assert np.allclose(fly(1.),ordinary(0.),atol=1e-6)
    assert np.allclose(fly(1.-1/960),ordinary(-1/960),atol=1e-6)
    ff=imageio_ffmpeg.get_ffmpeg_exe()
    proc=subprocess.Popen([ff,'-hide_banner','-loglevel','warning','-y','-f','rawvideo','-pix_fmt','rgb24','-s','2560x1600','-r','60','-i','pipe:0','-an','-vf','scale=out_color_matrix=bt709:in_range=full:out_range=tv,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-color_range','tv','-c:v','libx264','-threads','8','-crf','14','-preset','fast','-maxrate','64M','-bufsize','84M','-profile:v','high','-g','120','-movflags','+faststart','-metadata','title=Moonlake | Lumos - Ripple','Lumos.mp4'],stdin=subprocess.PIPE)
    for n in range(240):
        proc.stdin.write(shot(n))
    proc.stdin.close()
    if proc.wait():raise RuntimeError('Video encoding failed')
