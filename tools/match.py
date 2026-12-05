import struct,sys,os,hashlib,collections,json
root=sys.argv[1]
def parse(p):
    f=open(p,'rb'); h=f.read(16)
    n=struct.unpack_from('<I',h,4)[0]
    t=f.read(8*n); return f,[struct.unpack_from('<II',t,8*i) for i in range(n)]
# index archive entries by (size,hash)
idx=collections.defaultdict(list); bysize=collections.defaultdict(list)
arch={}
for p in sorted(x for x in os.listdir(root) if x.startswith('resfiles')):
    f,ents=parse(os.path.join(root,p)); arch[p]=ents
    for i,(o,s) in enumerate(ents):
        bysize[s].append((p,i,o))
def h(b): return hashlib.sha1(b).hexdigest()
cache={}
def ehash(p,i,o,s):
    k=(p,i)
    if k not in cache:
        with open(os.path.join(root,p),'rb') as f: f.seek(o); cache[k]=h(f.read(s))
    return cache[k]
out=[]
for sub in ['Data/BtlMap','Data/BtlMap/VS','Data/CityMap','PK/Data/BtlMap','PK/Data/BtlMap/MidMap','PK/Data/CityMap']:
    d=os.path.join(root,sub)
    for fn in sorted(os.listdir(d)):
        fp=os.path.join(d,fn)
        if not os.path.isfile(fp): continue
        s=os.path.getsize(fp)
        if s==0: out.append((sub,fn,s,'EMPTY')); continue
        hh=h(open(fp,'rb').read())
        m=[f'{p}#{i}' for p,i,o in bysize.get(s,[]) if ehash(p,i,o,s)==hh]
        out.append((sub,fn,s,','.join(m) or ('NOMATCH(same size %d)'%len(bysize.get(s,[])))))
for r in out: print(*r,sep='\t')
