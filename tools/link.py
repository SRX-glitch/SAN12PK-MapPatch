import struct,sys,os,collections
def parse(p):
    f=open(p,'rb'); h=f.read(16)
    n=struct.unpack_from('<I',h,4)[0]
    t=f.read(8*n); ents=[struct.unpack_from('<II',t,8*i) for i in range(n)]
    return f,ents
root=sys.argv[1]
want=collections.Counter()
for d,_,fs in os.walk(os.path.join(root,'Data')):
    pass
for p in sorted(x for x in os.listdir(root) if x.startswith('resfiles')):
    f,ents=parse(os.path.join(root,p))
    sz=collections.Counter()
    mags=collections.Counter()
    for o,s in ents:
        f.seek(o); m=f.read(8)
        mags[m[:4]]+=1
    print(p,len(ents),'sizes top:',collections.Counter(s for o,s in ents).most_common(6))
    print('   magic:',mags.most_common(8))
