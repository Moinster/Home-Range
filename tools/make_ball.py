"""The print on the golf ball: left half is the side with the name, right half the alignment line. -> Assets/Art/Ball/ball_print.png
The dimples are real shapes, made by Assets/Editor/BallMaker.cs."""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
S = 2; H = 1024 * S; im = Image.new('RGB', (H * 2, H), 'white'); d = ImageDraw.Draw(im); F = r'C:\Windows\Fonts\\'
def text(x, y, t, size, col, font='ariblk.ttf', gap=0):
    f = ImageFont.truetype(F + font, size * S); w = sum(d.textlength(c, f) + gap * S for c in t) - gap * S; px = x * S - w / 2
    for c in t: d.text((px, y * S), c, font=f, fill=col, anchor='lm'); px += d.textlength(c, f) + gap * S
ink, red = (18, 22, 28), (196, 24, 30)
text(512, 480, 'HOME RANGE', 72, ink, 'arialbi.ttf', 3); text(512, 600, '1', 92, red)
X = 1536; text(X, 512, 'HR', 58, ink)
for s in (-1, 1):
    a, b = X + s * 80, X + s * 300
    for y in (-22, 0, 22): d.rectangle([min(a, b) * S, (512 + y - 4) * S, max(a, b) * S, (512 + y + 4) * S], fill=red if y == 0 else ink)
    d.polygon([((b + s * 6) * S, 470 * S), ((b + s * 52) * S, 512 * S), ((b + s * 6) * S, 554 * S)], fill=ink)
os.makedirs('Assets/Art/Ball', exist_ok=True); im.resize((2048, 1024), Image.LANCZOS).save('Assets/Art/Ball/ball_print.png')
