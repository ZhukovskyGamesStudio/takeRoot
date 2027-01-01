"""Тень под человеком: сам человек нарисован художником без неё, его рисунок не трогаем.

python Tools/ArtGeneration/human_shadow.py"""
import guard  # не даёт писать поверх нарисованного
from PIL import Image
from pixels import SHADOW, save

OUT = "Assets/Sprites/Generated/Animals/Human"
# Размер поля как у рисунка человека. Ступни у него правее середины
WIDTH, HEIGHT, FEET, LIFT = 58, 20, 36, 3
HALF_WIDTH, HALF_HEIGHT = 19.5, 4.5

if __name__ == "__main__":
    image = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
    middle = HEIGHT / 2 - LIFT
    for x in range(WIDTH):
        for y in range(HEIGHT):
            if ((x + 0.5 - FEET) / HALF_WIDTH) ** 2 + ((y + 0.5 - middle) / HALF_HEIGHT) ** 2 <= 1:
                image.putpixel((x, y), SHADOW)
    save(image, f"{OUT}/human_shadow.png", pivot=(0.5, 0.5))
