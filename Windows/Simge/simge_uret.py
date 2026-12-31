"""PatchCheck simgesini üretir: telefon ve onay işareti. Her boyut ayrı çizilir (8 kat büyük çizilip küçültülür).
Çıktılar: PatchCheck.ico (16-256 piksel) ve PatchCheck_256.png. Gereken: pip install pillow"""
import io, os, struct
from PIL import Image, ImageDraw

BOYUTLAR = [16, 20, 24, 32, 40, 48, 64, 128, 256]
KAT = 8
ZEMIN, KENAR, EKRAN, ONAY = (0, 121, 107), (255, 255, 255), (0, 77, 64), (255, 255, 255)

def ciz(n):
    s = n * KAT
    g = Image.new('RGBA', (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    p = lambda x: round(x * n) * KAT           # kenarlar tam piksele oturur
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=s * 0.2, fill=ZEMIN)
    k = max(1, round(n / 16)) * KAT
    x0, x1, y0, y1 = p(.25), p(.75), p(.10), p(.90)
    d.rounded_rectangle([x0, y0, x1 - 1, y1 - 1], radius=s * 0.08, fill=KENAR)
    d.rounded_rectangle([x0 + k, y0 + k, x1 - k - 1, y1 - k - 1], radius=s * 0.04, fill=EKRAN)
    w = round(s * (0.11 if n < 32 else 0.085))
    u = [(.335 * s, .52 * s), (.455 * s, .635 * s), (.665 * s, .385 * s)]
    d.line(u, fill=ONAY, width=w, joint='curve')
    for x, y in (u[0], u[2]):
        d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=ONAY)
    return g.resize((n, n), Image.LANCZOS)

def main():
    kok = os.path.dirname(os.path.abspath(__file__))
    png = []
    for n in BOYUTLAR:
        b = io.BytesIO(); ciz(n).save(b, 'PNG'); png.append(b.getvalue())
    ofs = 6 + 16 * len(png)
    with open(os.path.join(kok, 'PatchCheck.ico'), 'wb') as f:
        f.write(struct.pack('<HHH', 0, 1, len(png)))
        for n, v in zip(BOYUTLAR, png):
            f.write(struct.pack('<BBBBHHII', n % 256, n % 256, 0, 0, 1, 32, len(v), ofs)); ofs += len(v)
        for v in png: f.write(v)
    open(os.path.join(kok, 'PatchCheck_256.png'), 'wb').write(png[-1])

if __name__ == '__main__':
    main()
