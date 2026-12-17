import sys
from PIL import Image
pal={};frames={};cur=None
for l in open(sys.argv[1]).read().split("\n"):
    if not l or l.startswith("#"): continue
    if l.startswith("["): cur=l[1:-1]; frames.setdefault(cur,[]); continue
    if cur=="palette":
        k,v=l.split(" ",1); pal[k]=None if v=="transparent" else tuple(int(v[i:i+2],16) for i in (1,3,5))
    else: frames[cur].append(l)
S=10; names=[n for n in frames if n!="palette"]
img=Image.new("RGB",(len(names)*(24*S+20)+20,28*S+40),(40,44,60))
for i,n in enumerate(names):
    for y,row in enumerate(frames[n]):
        for x,c in enumerate(row):
            if pal[c]:
                x0=20+i*(24*S+20)+x*S; y0=20+y*S
                img.paste(pal[c],(x0,y0,x0+S,y0+S))
img.save(sys.argv[2])
