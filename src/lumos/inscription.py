# Outline for the engraved title in the moving 3D ident.
import numpy as np, cv2 as cv, re
# The small capitals share their 100 unit cap height. Coordinates in local type space, y down.
letters={
'H': (113, """M -6 -7 L 38 3 31 10 29 59 74 51 74 9 65 0 110 -6 98 7 95 123 105 138 65 133 73 122 74 64 28 73 27 133 37 141 -4 153 6 135 8 5 Z"""),
'A': (83, """M 2 100 L 12 91 39 5 51 -3 77 92 86 100 48 98 56 91 50 68 26 71 20 92 28 99 Z M 29 61 L 47 59 39 28 Z"""),
'R': (82, """M -3 0 L 41 0 Q 74 0 73 23 Q 73 39 48 48 L 72 89 89 106 60 98 31 53 29 54 29 91 37 100 -1 100 7 90 7 10 Z M 29 7 L 29 45 Q 53 40 52 23 Q 51 7 34 7 Z"""),
'Y': (79, """M -2 0 L 39 1 31 9 47 46 64 8 56 0 85 0 75 8 50 58 49 95 59 103 19 100 28 92 29 61 6 9 Z"""),
'P': (102, """M -8 -4 L 47 -4 Q 95 -6 93 30 Q 93 60 33 75 L 32 81 51 76 5 173 21 99 6 105 8 10 Z M 33 5 L 33 65 Q 70 55 68 28 Q 67 4 33 5 Z"""),
'O': (97, """M 49 -4 Q 87 5 89 48 Q 87 91 45 104 Q 5 94 4 51 Q 6 11 49 -4 Z M 46 4 C 16 13 22 88 48 96 C 74 85 71 11 46 4 Z"""),
'T': (79, """M 1 -4 L 13 0 67 0 79 -5 75 25 65 9 51 9 49 92 59 102 19 100 28 92 29 9 13 9 -1 24 Z"""),
'E': (76, """M -1 0 L 57 0 68 -4 66 22 57 8 29 8 29 45 51 42 59 34 57 58 49 51 29 53 29 91 57 91 73 75 67 104 57 100 -1 100 8 90 8 9 Z""")}
def outlines(s):
    seq=re.findall(r'[A-Z]|-?\d+',s)
    a=[];p=[]
    def read():
        return np.array([float(seq.pop(0)),float(seq.pop(0))])
    while seq:
        if seq[0].isalpha(): m=seq.pop(0)
        if m=='Z': a.append(np.array(p)); p=[]
        elif m in 'ML': p.append(read())
        elif m=='Q':
            u,b,e=p[-1],read(),read()
            p.extend((1-t)**2*u+2*(1-t)*t*b+t*t*e for t in np.arange(1,33)/32)
        elif m=='C':
            u,b,v,e=p[-1],read(),read(),read()
            p.extend((1-t)**3*u+3*t*(1-t)**2*b+3*t*t*(1-t)*v+t**3*e for t in np.arange(1,41)/40)
    return a
def title_data():
    w,h,k=1100,224,5
    a=np.zeros((h*k,w*k),np.uint8)
    x=0; layout=[]
    for c in 'HARRY POTTER':
        if c==' ': x+=34;continue
        adv,s=letters[c]
        y=24 if c in 'HP' else 49
        layout.append((x,y,s))
        x+=adv+7+(4 if c in 'AR' else 0)
    for u,v,s in layout:
        curves=[]
        for p in outlines(s):
            p[:,0]+=u+(w-x)/2
            p[:,1]+=v - 17*((p[:,0]-w*.5)/500)**2 + 11
            curves.append(np.rint(p*k).astype(np.int32))
        cv.fillPoly(a,curves,255)
    d=cv.distanceTransform(a,cv.DIST_L2,5)-cv.distanceTransform(255-a,cv.DIST_L2,5)
    d=cv.GaussianBlur(d/k,(9,9),1.4)
    return np.ascontiguousarray(d, dtype='f4')
if __name__=='__main__':
    d=title_data()
    cv.imwrite('font.png',cv.resize(np.clip((d+.24)*400,0,255).astype('uint8'),(1375,280),interpolation=cv.INTER_AREA))
