"""Build a local continuous playback index for the single-track CFR wall clip.
Only its MOV tables grow. All cycles read the same, unmodified H.264 samples.
No audio, extra tracks, open GOPs or B-frames are used by this preset.
"""
from pathlib import Path
import sys,struct,hashlib
def u32(buf,where):
    return struct.unpack_from('>I',buf,where)[0]
def put(*ns):
    return struct.pack('>'+'I'*len(ns),*ns)
def boxes(data):
    start=0
    while start<len(data):
        length=u32(data,start)
        assert 8<=length<=len(data)-start
        yield data[start+4:start+8],data[start+8:start+length]
        start+=length
def box(k,payload):
    return put(len(payload)+8)+k+payload
def build(original,out,n):
    blocks=list(boxes(original.read_bytes()))
    assert [x for x,d in blocks]==[b'ftyp',b'moov',b'free',b'mdat']
    ft,mo,sp,ma=(d for k,d in blocks)
    def one(buf,key):
        v,=[d for k,d in boxes(buf) if k==key]
        return v
    track=one(mo,b'trak')
    mdia=one(track,b'mdia')
    tbl=one(one(mdia,b'minf'),b'stbl')
    assert {k for k,d in boxes(tbl)}=={b'stsd',b'stts',b'stss',b'stsc',b'stsz',b'stco'}
    sizes=one(tbl,b'stsz')
    count=u32(sizes,8)
    assert count==960 and u32(sizes,4)==0 and len(sizes)==12+count*4
    assert sum(struct.unpack('>960I',sizes[12:]))==len(ma)
    assert one(tbl,b'stss')==put(0,1,1)
    assert u32(one(mo,b'mvhd'),16)==16000
    # Media Foundation may resolve a seek to zero to the middle chunk
    # when an even number of copies have identical file offsets. Keep
    # the midpoint between two keyframes and verify with the native reader.
    assert 3<=n<=8000 and n%2==1
    def change(k,d,base):
        if k in (b'moov',b'trak',b'mdia',b'minf',b'stbl',b'edts'):
            return b''.join(box(t,change(t,v,base)) for t,v in boxes(d))
        if k in (b'mvhd',b'mdhd',b'tkhd',b'elst'):
            assert d[0]==0
            off={b'elst':8,b'tkhd':20}.get(k,16)
            return d[:off]+put(u32(d,off)*n)+d[off+4:]
        if k==b'stts':
            assert d[:12]==put(0,1,count)
            return put(0,1,count*n,u32(d,12))
        if k==b'stss':
            return put(0,n)+b''.join(put(1+i*count) for i in range(n))
        if k==b'stsz':return put(0,0,n*count)+sizes[12:]*n
        if k==b'stsc':return put(0,1,1,count,1)
        if k==b'stco':return put(0,n)+put(base)*n
        return d
    head=box(b'ftyp',ft)
    pos=len(head)+8+len(box(b'moov',change(b'moov',mo,0)))
    header=head+box(b'moov',change(b'moov',mo,pos))
    assert len(header)+8==pos
    with out.open('wb') as f:
        f.write(header);f.write(put(len(ma)+8)+b'mdat');f.write(ma)
        # Bind the index to this exact edition. A custom clip or an absent
        # index will always play normally through the standard player.
        tag=b'Moon60v1'+put(original.stat().st_size)+hashlib.sha256(original.read_bytes()).digest()
        f.write(box(b'free',tag))
    print('repeat',n,'frames',n*count,'data offset',pos,'index length',len(header),'MP4 size',out.stat().st_size)
if __name__=='__main__':
    base=Path(__file__).resolve().parent
    build(base/'NightMail.mp4',base/'NightMail.play.mp4',int(sys.argv[1]) if len(sys.argv)>1 else 2701)
