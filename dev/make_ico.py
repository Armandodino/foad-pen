"""Fichier .ico compatible partout : images BMP 32 bits (16 à 64 px) + PNG (128, 256 px)."""
import io, struct, sys
from PIL import Image

def bmp_frame(im):
    w, h = im.size
    im = im.convert('RGBA')
    px = im.tobytes('raw', 'BGRA')
    rows = [px[y * w * 4:(y + 1) * w * 4] for y in range(h)][::-1]          # de bas en haut
    xor = b''.join(rows)
    mask_row = ((w + 31) // 32) * 4
    andmask = b'\x00' * (mask_row * h)
    header = struct.pack('<IiiHHIIiiII', 40, w, h * 2, 1, 32, 0, len(xor) + len(andmask), 0, 0, 0, 0)
    return header + xor + andmask

def png_frame(im):
    b = io.BytesIO(); im.save(b, 'PNG'); return b.getvalue()

def make(src, dst):
    base = Image.open(src).convert('RGBA')
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    frames = []
    for s in sizes:
        im = base.resize((s, s), Image.LANCZOS)
        frames.append((s, png_frame(im) if s >= 128 else bmp_frame(im)))
    out = struct.pack('<HHH', 0, 1, len(frames))
    off = 6 + 16 * len(frames)
    body = b''
    for s, data in frames:
        out += struct.pack('<BBBBHHII', s % 256, s % 256, 0, 0, 1, 32, len(data), off + len(body))
        body += data
    open(dst, 'wb').write(out + body)

if __name__ == '__main__':
    make(sys.argv[1], sys.argv[2])
