# cmp.py out.jpg tagA tagB view view ...  : before | after rows
import sys,os; from PIL import Image
R=os.path.expanduser('~/GridroamArtTest/Logs/ArtAudit/'); o,a,b,*v=sys.argv[1:]; W=960;H=540
im=Image.new('RGB',(W*2,H*len(v)))
import glob
for i,n in enumerate(v):
    for j,t in enumerate((a,b)):
        f=glob.glob(f'{R}{t}/{n}*.jpg')
        if f: im.paste(Image.open(f[0]).resize((W,H)),(j*W,i*H))
im.save(o,quality=85)
