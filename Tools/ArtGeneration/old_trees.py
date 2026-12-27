"""Старые дворовые деревья: липы, клён и тополь выше пятиэтажки по грудь. Запуск из корня: python Tools/ArtGeneration/old_trees.py [папка]

Образец — дворы Жуковского: ствол голый на два-три метра и побелён, толстые сучья расходятся вверх, крона из шапок разного
размера, между шапками просветы. Номера продолжают tree_big_*: простой ствол, за ним побелённый."""
import math
import os
import random
import sys
import numpy as np
from PIL import Image
import greens
import guard  # не даёт писать поверх нарисованного
import pines
from trees import OUT, SHADOW, WOOD, color, drawn_leaves

LIME = "37451f", "47592b", "536834", "617a40", "6f8a4c"
MAPLE = "3b451f", "4d5a2a", "5c6a33", "6b7b3e", "7b8c4b"
POPLAR = "36442a", "465738", "546742", "62774c", "71875a"
FIRST = 12
# Отсюда вниз берётся ствол художника, его середина и ширина в этом месте
CUT, CUT_MIDDLE, CUT_WIDTH = 354, 167, 53


class Old(pines.Pine):
    def __init__(self, width, height, seed, tones, leaves):
        super().__init__(width, height, seed)
        self.tones, self.drawn = tones, leaves

    def cap(self, cx, cy, rx, ry, bright, top):
        """Шапка листвы: свет сверху слева, край волной, под ней тень на том, что ниже."""
        yy, xx = np.mgrid[0:self.h, 0:self.w] + 0.5
        phase = self.rnd.uniform(0, 6)
        angle = np.arctan2(yy - cy, xx - cx)
        bump = 1 + 0.07 * np.sin(angle * 5 + phase) + 0.045 * np.sin(angle * 9 + phase * 2)
        u, v = (xx - cx) / rx / bump, (yy - cy) / ry / bump
        body = u * u + v * v < 1
        under = (u * u + (v - 0.34) ** 2 < 1) & ~body & (self.leaf > 1)
        self.leaf[under] -= 1
        depth = np.sqrt((u + 0.18) ** 2 * 0.7 + (v + 0.72) ** 2) + 0.06 * np.sin(angle * 7 + phase) - bright
        level = np.where(depth < 0.6, 4, np.where(depth < 1.0, 3, np.where(depth < 1.38, 2, 1)))
        self.leaf[body] = np.minimum(level, top)[body]

    def render(self):
        self.fill_gaps()
        self.hide_stubs()
        out = Image.new("RGBA", (self.w, self.h))
        px, solid = out.load(), np.pad((self.leaf > 0) | (self.wood != 0), 1)
        for y in range(self.h):
            for x in range(self.w):
                near = [solid[y + 1 + b, x + 1 + a] for a, b in ((0, 1), (0, -1), (1, 0), (-1, 0))]
                if self.leaf[y, x]:
                    px[x, y] = color(self.tones[0 if not all(near) else self.leaf[y, x]])
                elif self.wood[y, x]:
                    t = self.wood[y, x]
                    shaded = sum(self.leaf[max(0, y - reach - x // 2 * 7 % 9):y, x].any() for reach in (12, 34))
                    edge = not all(near[2:]) or not near[0]
                    px[x, y] = color(WOOD[0 if edge else 1 if t < 0 else max(1, t - shaded)])
                elif self.shadow[y, x]:
                    px[x, y] = SHADOW
        return out


def on_drawn_roots(im, drawn, join, flipped, thinner):
    """Низ ствола с корнями и тенью — из копии дерева художника, выше свой ствол. join — строка стыка, thinner — на сколько столбцов уже."""
    wood = {greens.rgb(c) for c in greens.CHALK}
    low = Image.new("RGBA", drawn.size)
    for y in range(CUT - 10, drawn.height):
        for x in range(drawn.width):
            p = drawn.getpixel((x, y))
            # Край стыка идёт зубцами вдоль волокон
            if (0 < p[3] < 255 or p[3]) and y >= CUT + (x * 7 // 5 % 4 * 5 + x // 9 % 3 * 6) - 10:
                low.putpixel((x, y), p)
    middle = CUT_MIDDLE
    if thinner:
        slim = Image.new("RGBA", (low.width - thinner, low.height))
        slim.paste(low.crop((0, 0, middle + 6, low.height)), (0, 0))
        slim.paste(low.crop((middle + 6 + thinner, 0, low.width, low.height)), (middle + 6, 0))
        low, middle = slim, middle - thinner // 2
    if flipped:
        low, middle = low.transpose(Image.Transpose.FLIP_LEFT_RIGHT), low.width - 1 - middle
    out = Image.new("RGBA", (im.width, join + drawn.height - CUT))
    out.alpha_composite(im.crop((0, 0, im.width, join + 18)))
    out.alpha_composite(low.crop((max(0, middle - im.width // 2), 0, low.width, low.height)), (max(0, im.width // 2 - middle), join - CUT))
    return out


def lay_crown(rnd, middle, radius, sizes, gaps, ends):
    """Шапки вразнобой внутри неровного овала, по одной на конце каждого сука (ends). gaps — (x, y, радиус), где шапок нет. От нижних к верхним."""
    phase = rnd.uniform(0, 6)
    caps = [(x, y, sizes[0] * 1.05, (x - middle[0]) / radius[0], (y - middle[1]) / radius[1]) for x, y in ends]
    for _ in range(1500):
        x, y, size = rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(*sizes)
        angle = math.atan2(y, x)
        edge = 1 + 0.1 * math.sin(angle * 3 + phase) + 0.07 * math.sin(angle * 5 + phase * 2)
        wide, high = radius[0] - size * 0.72, radius[1] - size * 0.6
        # Низ кроны площе верха
        if x * x + (y * (1.12 if y > 0 else 1)) ** 2 > edge * edge:
            continue
        px, py = middle[0] + x * wide, middle[1] + y * high
        if any(math.hypot(px - a, py - b) < r + size * 0.6 for a, b, r in gaps) or any(math.hypot(px - c[0], (py - c[1]) * 1.25) < (size + c[2]) * 0.52 for c in caps):
            continue
        caps.append((px, py, size, x, y))
    return sorted(caps, key=lambda c: c[1], reverse=True)


def old(seed, width, height, tones, trunk, limbs, middle, radius, sizes, gaps, leaves, drawn, flipped=False, thinner=0, low=(), peak=(), hole=110):
    """Все x от середины ствола. trunk — (x, y, доля ширины) сверху вниз, limbs — сучья (x0, y0, x1, y1, толщина), low — нижние
    шапки (x, y, размер) поверх верха ствола, peak — свои шапки (x, y, размер) вместо
    выпавших выше их нижней."""
    t = Old(width, height, seed, tones, leaves)
    t.hole = hole
    cx, join, wide = width / 2, height - (drawn.height - CUT), CUT_WIDTH - thinner
    t.trunk([(cx + x, y, w * wide) for x, y, w in trunk] + [(cx, join - 34, wide * 0.97), (cx, join + 20, wide)])
    for x0, y0, x1, y1, w in limbs:
        t.bough(cx + x0, y0, cx + x1, y1, w, -8 if abs(x1 - x0) > 40 else 0)
    # Борозды длинные, вдоль ствола: у сосны корка плитами, у липы и тополя складками
    t.lay_bark(cx, height, -200, 6.5, 0.25)
    caps = lay_crown(t.rnd, middle, radius, sizes, gaps, [(x1, y1) for _, _, x1, y1, _ in limbs])
    if peak:
        caps = [c for c in caps if c[1] > max(y for _, y, _ in peak)] + [(x, y, size, x / radius[0], (y - middle[1]) / radius[1]) for x, y, size in peak]
    for x, y, size, u, v in caps:
        # Верх и края светлее, нутро кроны в тени
        light = -0.16 - 0.16 * v + 0.1 * abs(u) + t.rnd.uniform(-0.08, 0.08)
        t.cap(cx + x, y, size, size * t.rnd.uniform(0.66, 0.8), light, 4 if v < -0.25 else 3 if v < 0.55 else 2)
    for x, y, size in low:
        t.cap(cx + x, y, size, size * 0.62, -0.2, 2)
    t.leafed(60)
    return on_drawn_roots(t.render(), drawn, join, flipped, thinner)


TREES = [
    # Липа: высокий овал
    dict(seed=61, width=440, height=736, tones=LIME, middle=(4, 270), radius=(200, 256), sizes=(44, 74), gaps=((-120, 392, 26),),
         trunk=((10, 300, 0.45), (4, 430, 0.75), (-2, 540, 0.9)), limbs=((0, 520, -110, 380, 20), (2, 470, 104, 340, 18), (4, 420, -60, 250, 14))),
    # Клён: ниже и шире, ствол рано расходится на два
    dict(flipped=True, low=((60, 384, 44), (-22, 396, 46), (24, 404, 40)), hole=400, seed=77, width=572, height=650, tones=MAPLE, middle=(-6, 224), radius=(252, 208), sizes=(46, 78), gaps=((-150, 330, 20),),
         trunk=((-44, 250, 0.45), (-20, 380, 0.68), (-4, 480, 0.95)), limbs=((4, 474, 120, 270, 28), (-26, 390, -170, 280, 18), (60, 372, 40, 230, 14), (70, 350, 190, 290, 13))),
    # Тополь: выше всех, крона уже и сквозная
    dict(peak=((-62, 118, 46), (72, 112, 44), (-26, 92, 48), (40, 78, 42), (-2, 58, 40), (12, 28, 25)), thinner=8, low=((92, 512, 34), (38, 548, 40), (-14, 556, 38), (66, 470, 34)), hole=400, seed=95, width=380, height=860, tones=POPLAR, middle=(6, 320), radius=(166, 304), sizes=(38, 64), gaps=((150, 560, 60),),
         trunk=((14, 200, 0.35), (8, 420, 0.62), (0, 600, 0.85)), limbs=((4, 600, -92, 460, 16), (8, 470, -76, 320, 13), (10, 380, 80, 240, 12))),
]


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    drawn = Image.open(os.path.join(guard.ROOT, OUT, "tree_big_0.png")).convert("RGBA")
    leaves = drawn_leaves(drawn)
    for number, options in enumerate(TREES):
        tree = old(leaves=leaves, drawn=drawn, **options)
        tree.save(os.path.join(out, f"tree_big_{FIRST + 2 * number}.png"))
        greens.whitewash(tree, 94).save(os.path.join(out, f"tree_big_{FIRST + 2 * number + 1}.png"))
