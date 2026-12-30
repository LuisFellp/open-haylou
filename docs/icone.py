# Desenha o ícone do app e grava app/S40.ico e docs/icone.png. Uso: python docs/icone.py (precisa do Pillow).
import math, os
from PIL import Image, ImageChops, ImageDraw, ImageFilter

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
WHITE = fade((255, 255, 255), (222, 232, 250))


# Degradê na diagonal: claro em cima, forte embaixo.
def slope(light, strong):
    down = Image.linear_gradient("L").resize((N, N))
    both = Image.blend(down, down.rotate(90), 0.5)
    return Image.composite(Image.new("RGB", (N, N), strong), Image.new("RGB", (N, N), light), both)


# Metade azul, metade laranja.
BACK = slope((98, 134, 172), (46, 72, 110))
BACK.paste(slope((208, 142, 116), (160, 86, 62)).crop((N // 2, 0, N, N)), (N // 2, 0))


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
        shape = headset(120, (230, 330), 290, 500)
    else:
        shape = headset(84 if size <= 48 else 74, (176, 300), 300, 490)
        d, width = ImageDraw.Draw(shape), 48 if size <= 48 else 40
        for x, y in wave(212, 812, 800):
            d.ellipse((x - width / 2, y - width / 2, x + width / 2, y + width / 2), fill=255)
        shadow = Image.new("RGBA", (N, N), (10, 20, 60, 0))
        soft = ImageChops.multiply(ImageChops.offset(shape, 0, 16).filter(ImageFilter.GaussianBlur(20)), TILE)
        shadow.putalpha(soft.point(lambda v: int(v * 0.28)))
        image.alpha_composite(shadow)
    front = WHITE.convert("RGBA")
    front.putalpha(shape)
    image.alpha_composite(front)
    return image.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    sizes = (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)
    images = [draw(s) for s in sizes]
    images[-1].save(os.path.join(HERE, "..", "app", "S40.ico"), sizes=[(s, s) for s in sizes], append_images=images[:-1])
    images[-1].save(os.path.join(HERE, "icone.png"))
