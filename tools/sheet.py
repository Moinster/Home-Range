# One picture of many: python tools/sheet.py out.jpg columns picture...
import sys
from PIL import Image
c=int(sys.argv[2]); f=sys.argv[3:]; w=1920//c; h=w*9//16; o=Image.new('RGB',(w*c,h*((len(f)+c-1)//c)))
for i,p in enumerate(f): o.paste(Image.open(p).convert('RGB').resize((w,h),Image.LANCZOS),(i%c*w,i//c*h))
o.save(sys.argv[1],quality=90)
