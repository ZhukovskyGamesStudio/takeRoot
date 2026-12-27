"""Тень под верхушкой стены на пиксель ниже границы клетки.

Нижний сосед закрывает её целиком, но на дробном масштабе граница клеток может прийтись ровно на центр
экранного пикселя, и тогда тёмная строка проглядывала полосой поперёк стены. Повторный запуск ничего не меняет.
Запуск из корня: python Tools/ArtGeneration/walls.py"""
import glob
import guard
from PIL import Image

CELL, SHADE = 32, 2

for path in glob.glob("Assets/Sprites/Generated/Walls/**/*.png", recursive=True):
    im = Image.open(path).convert("RGBA")
    w = im.width
    above, edge = im.crop((0, CELL - 1, w, CELL)), im.crop((0, CELL, w, CELL + 1))
    if im.height <= CELL + SHADE or above.tobytes() == edge.tobytes():
        continue
    shade = im.crop((0, CELL, w, CELL + SHADE))
    im.paste(shade, (0, CELL + 1))
    im.paste(above, (0, CELL))
    im.save(path)
    print(path)
