import math, numpy as np
def smooth(a,b,x):
    u=np.clip((x-a)/(b-a),0.,1.)
    return u*u*(3-2*u)
# time, normalized screen, projected radius in 1600p, bank angle
keys=np.array([
[-.45,-.08,.371,4,-25],
[.12,.114,.282,5,-20],
[.55,.225,.238,6,3],
[1.04,.277,.390,10,22],
[1.48,.374,.641,16,14],
[1.79,.495,.702,19,1],
[2.16,.664,.589,24,-28],
[2.57,.795,.358,26,-34],
[2.82,.82,.299,28,-3],
[3.08,.763,.344,42,26],
[3.49,.575,.489,90,14],
[3.86,.483,.460,119,-8],
[4.27,.471,.410,132,-3],
[4.68,.504,.446,117,6],
[4.96,.542,.443,89,-3],
[5.20,.510,.423,58,-18],
[5.49,.349,.350,30,-25],
[5.78,.210,.224,21,6],
[5.96,.222,.144,16,29],
[6.15,.314,.124,13,11],
[6.48,.507,.144,12,-5],
[6.87,.741,.155,13,-5],
[7.18,.94,.095,15,-12],
[7.42,1.14,.053,17,-17],
[9.,2.6,-.75,8,0]])
kt=keys[:,0].copy()
def spline(data,t):
    x=data[:,0]; y=data[:,1:]
    i=np.clip(np.searchsorted(x,t,'right')-1,0,len(x)-2)
    dt=x[i+1]-x[i]
    m=np.gradient(y,x,axis=0)
    a=np.clip((t-x[i])/dt,0.,1.)[...,None];dt=dt[...,None]
    return y[i]+a*a*(3-2*a)*(y[i+1]-y[i])+a*(1.-a)*dt*((1.-a)*m[i]-a*m[i+1])
def flight(t):
    v=spline(keys,t)
    env=smooth(3.36,3.83,t)*(1.-smooth(4.77,5.27,t))
    v[...,1]+=env*(.007*np.sin(15.57*t)+.00235*np.sin(34.5575*t))
    v[...,3]=np.radians(v[...,3]+env*3.*np.sin(12.5*t))
    return v
def camera(t):
    # field of view, pitch and turning as the lens follows the winged sphere
    return spline(np.array([[-1.,.044,.012,1.18],[0.,.038,.012,1.16],[1.1,.014,.025,1.115],[2.2,-.011,.020,1.105],[3.,-.025,-.008,1.134],[4.4,-.012,.0,1.18],[5.7,.015,-.017,1.116],[6.74,.005,-.029,1.077],[9.6,-.004,-.032,1.103]]),t)
def focus(t):
    return smooth(2.99,3.76,t)*(1.-smooth(4.87,5.63,t))
def script(t):
    width=.476+.036*smooth(6.,9.,t)
    return ((flight(t)[0]-.50)/width+.5, float(smooth(5.89,6.06,t)),width,.149-.002*(t-6.))
# x, y, radius, r g b, shape, aspect if needed
rng=np.random.default_rng(621377)
N=12800
burst=rng.uniform(.0,7.34,N)
spawn=flight(burst)
rand=rng.random((N,10)); norm=rng.normal(size=(N,4))
# fine magical motes against sky and lake, distributed in a 3D frustum
haze=rng.random((1950,9))
snow=rng.random((155,8))
starlight=rng.random((335,7))
def pack(x,y,r,c,s=0):
    x,y,r,s=np.broadcast_arrays(x,y,r,s)
    return np.column_stack([x,y,r,c,s])
def particles(t):
    parts=[]
    # Brief shooting stars
    for when,x,y,vx,vy in [(1.48,.771,.061,-.222,.147),(3.05,.212,.055,.151,.115),(7.6,.882,.162,-.201,.157)]:
        u=(t-when)/.87
        if 0<u<1.3:
            z=np.linspace(.0,.32,176)
            f=smooth(0,.17,u)*(1.-smooth(.61,1.28,u))*(1.-z/.32)**2
            parts.append(pack(x+vx*(u-z),y+vy*(u-z),2.1,f[:,None]*np.array([.25,.35,.56]),0.))
            parts.append(pack(x+vx*u,y+vy*u,11,np.array([[.9,1.08,1.3]])*f[0],1.))
    # Airborne stars
    h=starlight
    lens=camera(t)
    x=(h[:,0]-.5-lens[0])*lens[2]+.5;y=(h[:,1]*.333-.5-lens[1])*lens[2]+.5
    k=(.25+.75*np.sin(h[:,3]*7.+t*(h[:,4]*2.+2.))**4)*(.12+.77*h[:,2]**3)*(1.-focus(t))
    parts.append(pack(x,y,1.8+4.4*h[:,5]**4,k[:,None]*np.array([.61,.82,1.]),0.))
    h=haze
    # Perspective drift: speed depends on the distance from the lens
    z=.88+5.9*h[:,2]-.071*t
    x=.5+(h[:,0]-.5)*(1.89+5.9*h[:,2])/z+.021*np.sin(.9*t+h[:,6]*6.)/z-lens[0]
    y=.52+(.55*h[:,1]-.071)*(1.92+5.9*h[:,2])/z-.065*t/z+.026*np.cos(.55*t+h[:,0]*12.)/z-lens[1]
    size=(.42+1.56*h[:,3]**4)*(1.+1.85/z)
    phase=np.sin(t*(1.26+h[:,5]*1.68)+h[:,6]*26.)**6
    alpha=(.18+.82*phase)*(.11+1.06*h[:,4]**3.4)*smooth(.08,1.04,z)
    col=np.array([1.,.62,.22])+h[:,7,None]**3*np.array([-.50,.11,.75])
    parts.append(pack(x,y,size*2.8,col*alpha[:,None],0))
    # closer soft defocused drifting motes
    h=snow
    zz=1.75+h[:,3]*3.5-.136*t
    x=.5+(h[:,0]-.5)*5./zz+.036*np.cos(t+h[:,5]*4.)-lens[0]*2
    y=.53+(h[:,1]-.38)*4./zz-.071*t/zz+.031*np.sin(.7*t+h[:,5]*5.)-lens[1]*2
    alpha=(.3+.7*np.cos(.9*t+h[:,7]*4.)**4)*(.04+.16*h[:,6]**2)
    parts.append(pack(x,y,5.+(4.+h[:,4]**2*33.)/zz,alpha[:,None]*np.array([1.,.65,.30]),2.))
    # Long-lived turbulent golden spark tail
    ids=(burst<t)&(burst>t-1.32)
    age=t-burst[ids]
    if len(age):
        r=rand[ids]; m=norm[ids]
        sx,sy,rad,roll=spawn[ids].T
        life=.13+.87*r[:,0]**1.6+.27*r[:,3]
        u=age/life
        # Scatter from the periphery of the ball
        dist=(rad/1600.*(.64+r[:,5]*.48)+.068*age)*np.minimum(1.,.31+u*2.98)
        dx=np.cos(r[:,6]*6.283)*dist+.023*age*m[:,0]
        dy=np.sin(r[:,6]*6.283)*dist+.052*age*m[:,1]+.094*age**2
        x=sx+dx/1.6+.015*age*np.sin(25.*sx+6.*t)
        y=sy+dy+.017*age*np.cos(53.*sy+4.6*t)-.032*age
        lum=(.25+.75*np.cos(t*(9.+r[:,9]*17.)+r[:,5]*9.)**2)*(.67+1.7*r[:,7]**4)
        lum*=(1.-smooth(.0,1.,u))**1.28*smooth(0.,.04,t)
        lum*=1.-smooth(42.,116.,rad)*.49
        sz=(2.35+3.2*r[:,1]+r[:,2]**8*6.)*(.79+rad*.008)*(1.-.62*np.clip(u,0.,1.))
        col=(np.array([1.,.49,.07])+r[:,4,None]*np.array([.0,.39,.51]))*lum[:,None]
        parts.append(pack(x,y,sz,col))
        mask=(r[:,8]>.948)&(u<.7)
        parts.append(pack(x[mask],y[mask],sz[mask]*3.1,col[mask]*1.15,1.))
    # fine intertwined filaments
    if .05<t<8.43:
        age=np.arange(.0,.832,.00055)
        x,y,r,roll=flight(t-age).T
        a=(1.-smooth(.0,.801,age))**1.4*(1.-smooth(29.,70.,r))*smooth(.0,.16,t-age)
        a*=.39+.26*np.sin(6.*t+12.*age)**2
        for i in range(3):
            ax=(.0012+age*(.022+.017*i))*np.cos(i*2.094+age*11.-t*7.)
            ay=(.0014+age*(.022+.017*i))*np.sin(i*2.094+age*11.-t*7.)
            parts.append(pack(x+ax/1.6,y+ay+age*.022,3.9-i*.56,a[:,None]*np.array([.88,.50,.11])*(.97-.29*i)))
            if i==0:parts.append(pack(x+ax/1.6,y+ay+age*.022,17.,a[:,None]*np.array([.046,.024,.008])))
    # individual reflection glints sweeping over the title
    sweep,prog,width,ty=script(t)
    for x0,y0,start,radius in [(-505,-87,6.24,70),(-230,41,6.61,31),(12,-80,6.91,57),(309,-57,7.43,32),(495,40,7.93,48),(-393,34,8.25,25)]:
        k=np.exp(-((t-start)/.124)**2)
        if k>.01:
            parts.append(pack(.5+x0*width/1100.,ty+y0*width/1100*1.6,radius*(.6+.4*k),np.array([[1.9,1.53,.89]])*k,1.))
    return np.ascontiguousarray(np.vstack(parts),dtype='f4')
