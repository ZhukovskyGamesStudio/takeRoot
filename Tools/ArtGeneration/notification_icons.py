"""Значок вопроса для ленты уведомлений, 20×24. Точка рисунка 2×2, как у notification_close.png художника, тона светлой панели интерфейса.
Запуск из корня: python Tools/ArtGeneration/notification_icons.py [папка]"""
import sys
import guard  # не даёт писать поверх нарисованного
from pixels import SIDES, Sheet, save

OUT = "Assets/Sprites/Generated/Icons"
DOT = 2
# Свет, тело, тень справа и снизу
TONES = {"W": "f4f7e2", "w": "d6dfb0", "v": "a5b07c"}
LINE = "343a28"

QUESTION = """
.WWwwww.
WWwwwwwv
Ww....wv
wv....wv
....wwwv
...wwwv.
...wv...
........
...Ww...
...wv...
"""


def draw(rows):
    lines = rows.strip("\n").split("\n")
    cells = {(x + 1, y + 1): c for y, row in enumerate(lines) for x, c in enumerate(row) if c != "."}
    s = Sheet((len(lines[0]) + 2) * DOT, (len(lines) + 2) * DOT)
    tones = {(x + a, y + b): LINE for x, y in cells for a, b in SIDES}
    tones[4, 4] = LINE  # глухой просвет внутри крючка
    tones.update({p: TONES[c] for p, c in cells.items()})
    for (x, y), c in tones.items():
        s.rect(x * DOT, y * DOT, x * DOT + DOT - 1, y * DOT + DOT - 1, c)
    return s


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    save(draw(QUESTION).image(), f"{out}/icon_question.png")
