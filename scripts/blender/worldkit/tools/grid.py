# grid.py out.jpg tag [cols]
from PIL import Image,ImageDraw
import glob,os,sys
o,t=sys.argv[1:3]; C=int(sys.argv[3]) if len(sys.argv)>3 else 2
fs=sorted(glob.glob(os.path.expanduser(f'~/GridroamArtTest/Logs/ArtAudit/{t}/*.jpg'))); W=1600//C; H=W*9//16
im=Image.new('RGB',(W*C,H*((len(fs)+C-1)//C)))
for i,f in enumerate(fs):
    a=Image.open(f).resize((W,H)); ImageDraw.Draw(a).text((8,8),os.path.basename(f),fill=(255,0,0)); im.paste(a,((i%C)*W,(i//C)*H))
im.save(o,quality=88)
