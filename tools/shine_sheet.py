# Puts pictures of tools/shine.sh side by side, one row for each spot. Usage: python tools/shine_sheet.py out.jpg spot[,spot...] folder [folder...]
import sys
from PIL import Image
o,s,f=sys.argv[1],sys.argv[2].split(','),sys.argv[3:]; w=2400//len(f); h=w*9//16; W=Image.new('RGB',(w*len(f),h*len(s)))
for i,n in enumerate(s):
    for j,d in enumerate(f): W.paste(Image.open(f'tools/out/shine/{d}/l-{n}.png').convert('RGB').resize((w,h),3),(j*w,i*h))
W.save(o,quality=90)
