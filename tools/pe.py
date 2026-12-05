import struct
class PE:
    def __init__(s,path):
        d=s.d=open(path,'rb').read()
        e=struct.unpack_from('<I',d,0x3c)[0]
        s.machine,ns=struct.unpack_from('<HH',d,e+4)
        osz=struct.unpack_from('<H',d,e+20)[0]
        opt=e+24; magic=struct.unpack_from('<H',d,opt)[0]
        s.is64=magic==0x20b
        s.base=struct.unpack_from('<Q' if s.is64 else '<I',d,opt+(24 if s.is64 else 28))[0]
        s.secs=[]
        for i in range(ns):
            o=opt+osz+40*i
            name=d[o:o+8].rstrip(b'\0').decode()
            vs,va,rs,ra=struct.unpack_from('<IIII',d,o+8)
            s.secs.append((name,va,vs,ra,rs))
    def off2va(s,off):
        for n,va,vs,ra,rs in s.secs:
            if ra<=off<ra+rs: return s.base+va+off-ra
    def va2off(s,v):
        r=v-s.base
        for n,va,vs,ra,rs in s.secs:
            if va<=r<va+rs: return ra+r-va
    def sec(s,name):
        for x in s.secs:
            if x[0]==name: return x
