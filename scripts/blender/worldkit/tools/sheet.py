import sys,os,math
from PIL import Image,ImageDraw
# sheet.py out.jpg cols cell files...
out,cols,cell=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); fs=sys.argv[4:]
ims=[Image.open(f).convert('RGB') for f in fs]
h=int(cell*ims[0].height/ims[0].width); rows=math.ceil(len(fs)/cols)
S=Image.new('RGB',(cols*cell,rows*(h+14)),'white'); d=ImageDraw.Draw(S)
for i,(f,im) in enumerate(zip(fs,ims)):
    x,y=(i%cols)*cell,(i//cols)*(h+14); S.paste(im.resize((cell,h)),(x,y)); d.text((x+3,y+h+1),os.path.splitext(os.path.basename(f))[0],fill='black')
S.save(out,quality=88)
