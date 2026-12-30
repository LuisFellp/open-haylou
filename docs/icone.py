# Desenha o ícone do app e grava app/S40.ico e docs/icone.png. Uso: python docs/icone.py (precisa do Pillow).
import math, os
from PIL import Image, ImageChops, ImageDraw

N = 1024
HERE = os.path.dirname(os.path.abspath(__file__))


def fade(top, bottom, mode="RGB"):
    column = Image.new(mode, (1, N))
    for y in range(N):
        t = y / (N - 1)
        column.putpixel((0, y), tuple(round(a + (b - a) * t) for a, b in zip(top, bottom)))
    return column.resize((N, N))


def mask():
    m = Image.new("L", (N, N), 0)
    return m, ImageDraw.Draw(m)


TILE, d = mask()
d.rounded_rectangle((16, 16, N - 17, N - 17), 224, fill=255)
BACK = fade((52, 32, 22), (12, 8, 6))
COPPER = fade((255, 200, 162), (210, 108, 52))


def put(image, shape, strength=1.0):
    layer = COPPER.convert("RGBA")
    layer.putalpha(shape.point(lambda v: int(v * strength)))
    image.alpha_composite(layer)


def headset(band, cup, radius, middle):
    m, d = mask()
    outer, inner = radius + band / 2, radius - band / 2
    d.ellipse((512 - outer, middle - outer, 512 + outer, middle + outer), fill=255)
    d.ellipse((512 - inner, middle - inner, 512 + inner, middle + inner), fill=0)
    d.rectangle((0, middle, N, N), fill=0)
    width, height = cup
    for x in (512 - radius, 512 + radius):
        d.rectangle((x - band / 2, middle - 1, x + band / 2, middle + 80), fill=255)
        d.rounded_rectangle((x - width / 2, middle + 40, x + width / 2, middle + 40 + height), width / 2, fill=255)
    return m


# A mesma onda do estilo "10 bandas", com três morros entre as conchas.
def wave(left, right, floor, heights=(130, 330, 130)):
    points = []
    for x in range(left, right + 1):
        at = (x - left) / (right - left) * 3
        b = min(int(at), 2)
        side = b - 1 if at - b < 0.5 else b + 1
        valley = 0.3 * min(heights[b], heights[side] if 0 <= side < 3 else heights[b])
        points.append((x, floor - valley - (heights[b] - valley) * (0.5 + 0.5 * math.cos(2 * math.pi * (at - b - 0.5)))))
    return points


def draw(size):
    image = Image.new("RGBA", (N, N))
    image.paste(BACK, (0, 0), TILE)
    if size <= 24:
        # Pequeno, a onda viraria borrão: fica só o headset, mais grosso.
        put(image, headset(112, (220, 330), 296, 500))
    else:
        line = wave(212, 812, 800)
        m, d = mask()
        d.polygon(line + [(812, 850), (212, 850)], fill=255)
        glow, g = mask()
        for y in range(N):
            g.line((0, y, N, y), fill=max(0, min(255, int(255 * (1 - (y - 480) / 370)))))
        put(image, ImageChops.multiply(m, glow), 0.6)
        m, d = mask()
        width = 48 if size <= 48 else 38
        for x, y in line:
            d.ellipse((x - width / 2, y - width / 2, x + width / 2, y + width / 2), fill=255)
        put(image, m)
        put(image, headset(84 if size <= 48 else 74, (176, 300), 300, 490))
    return image.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    sizes = (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)
    images = [draw(s) for s in sizes]
    images[-1].save(os.path.join(HERE, "..", "app", "S40.ico"), sizes=[(s, s) for s in sizes], append_images=images[:-1])
    images[-1].save(os.path.join(HERE, "icone.png"))
