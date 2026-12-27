"""Раскидистые кусты двора: сирень, пузыреплодник и рябинка-поросль. Запуск из корня: python Tools/ArtGeneration/shrubs.py [папка]

Выше человека, растут пучком стволиков от одного места. Листва начинается почти от земли, край рыхлый."""
import os
import sys
from PIL import Image
import guard  # не даёт писать поверх нарисованного
from old_trees import LIME, MAPLE, POPLAR, Old
from trees import OUT, drawn_leaves

LILAC = "33431f", "42572a", "4f6732", "5e773b", "6d8748"


def shrub(seed, width, height, tones, stems, caps, leaves, shade, thick=7):
    """stems — концы стволиков (x, y) от середины низа, caps — шапки (x, y, полуширина, полувысота, светлота, самый светлый тон) снизу вверх."""
    t = Old(width, height, seed, tones, leaves)
    cx, base = width / 2, height - 34
    t.ground(cx + 4, base, shade)
    for i, (x, y) in enumerate(stems):
        t.bough(cx + x * 0.2, base + (0, 3, 1, 4, 2)[i], cx + x, y, thick, 0)
    for x, y, rx, ry, bright, top in caps:
        t.cap(cx + x, y, rx, ry, bright, top)
    t.leafed(16)
    return t.render()


SHRUBS = [
    # Сирень: высокая, верх из трёх горбов
    dict(seed=3, width=196, height=184, tones=LILAC, shade=66, stems=((-46, 90), (-22, 80), (4, 84), (28, 82), (50, 92)),
         caps=((-54, 112, 32, 20, -0.35, 2), (52, 116, 34, 19, -0.35, 2), (-6, 118, 34, 18, -0.4, 2), (-62, 84, 30, 25, -0.1, 3), (60, 86, 32, 25, -0.12, 3), (4, 86, 38, 27, -0.2, 3), (-34, 54, 34, 28, 0.05, 4), (40, 58, 34, 27, 0.0, 4), (4, 36, 33, 27, 0.1, 4))),
    # Ниже и шире, завалился направо
    dict(seed=8, width=220, height=150, tones=MAPLE, shade=74, stems=((-48, 72), (-16, 64), (14, 62), (48, 62)), thick=5,
         caps=((-66, 86, 30, 17, -0.35, 2), (70, 90, 32, 16, -0.35, 2), (0, 88, 40, 17, -0.4, 2), (-46, 62, 38, 24, -0.05, 4), (76, 68, 28, 21, -0.05, 3), (32, 60, 40, 25, -0.05, 3), (-8, 40, 40, 24, 0.1, 4), (44, 42, 30, 20, 0.05, 4))),
    # Узкий и высокий, верхушка сбита влево
    dict(seed=14, width=160, height=202, tones=POPLAR, shade=54, stems=((-34, 100), (-12, 86), (12, 92), (34, 104)),
         caps=((-32, 130, 30, 19, -0.35, 2), (34, 132, 30, 18, -0.35, 2), (0, 126, 30, 18, -0.4, 2), (-40, 98, 28, 25, -0.1, 3), (40, 100, 28, 24, -0.1, 3), (0, 94, 34, 26, -0.2, 3), (26, 66, 30, 26, 0.0, 4), (-26, 60, 30, 27, 0.05, 4), (-8, 34, 25, 23, 0.1, 4))),
]


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    leaves = drawn_leaves(Image.open(os.path.join(guard.ROOT, OUT, "tree_big_0.png")).convert("RGBA"))
    for number, options in enumerate(SHRUBS):
        shrub(leaves=leaves, **options).save(os.path.join(out, f"shrub_{number}.png"))
