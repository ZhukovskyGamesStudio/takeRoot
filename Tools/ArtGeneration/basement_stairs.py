"""Марш в подвал многоэтажки. Запуск из корня: python Tools/ArtGeneration/basement_stairs.py

Ступени и перила те же, что у бетонного марша. Ровная серая плоскость под ними на бетонном полу подвала
сливается с полом, и марш висит. Здесь это стенка из тех же блоков, что и стены подвала."""
import re
import uuid
from PIL import Image
import guard  # не даёт писать поверх нарисованного

STAIRS = "Assets/Sprites/Generated/Stairs"
BLOCKS = "Assets/Sprites/Generated/Wallpapers/basement_blocks_%d.png"
CELL, OVERHANG = 32, 4
PLANE = (114, 111, 107, 255)
# Стенка стоит в тени марша, поэтому темнее стен подвала
TONE = 0.68
# Торец стенки справа
EDGE = 0.72
# Под ступенями тень от них, у пола тёмная линия опоры
SHADOWS = (0.62, 0.68, 0.74, 0.8, 0.86, 0.92)
FOOT = (0.55, 0.78)
FIRST_BLOCK = 4
# В верхнем углу от соседнего блока остался бы столбик в пиксель: правее и выше этого места продолжается один блок
CORNER = (218, 139)
# Контур нижней ступени тоже стоит на полу
LEFT_FOOT = ((9, 293, (53, 51, 49)), (9, 294, (37, 36, 34)))


def is_plane(pixel):
    """У края ступеней тон плоскости отличается на единицу."""
    return pixel[3] == 255 and all(abs(a - b) <= 2 for a, b in zip(pixel, PLANE))


def wall(width, height):
    """Кусок стены подвала, низ у пола."""
    im = Image.new("RGBA", (width, height))
    for i in range(width // CELL + 1):
        block = Image.open(BLOCKS % ((FIRST_BLOCK + i) % 16)).convert("RGBA")
        im.paste(block, (OVERHANG + i * CELL, height - block.height))
    return im


def draw():
    lower = Image.open(f"{STAIRS}/stairs_lower_concrete.png").convert("RGBA")
    upper = Image.open(f"{STAIRS}/stairs_upper_concrete.png").convert("RGBA")
    im = Image.new("RGBA", (lower.width, lower.height + upper.height))
    im.paste(upper, (0, 0))
    im.paste(lower, (0, upper.height))
    blocks = wall(im.width, im.height)
    plane = {(x, y) for x in range(im.width) for y in range(im.height) if is_plane(im.getpixel((x, y)))}
    end = max(x for x, _ in plane)
    for x, y in plane:
        up = next((i for i in range(len(SHADOWS)) if (x, y - 1 - i) not in plane), None)
        down = im.height - 1 - y
        # Дальний конец тени сходит лесенкой
        if up is not None and up > 2 and (x + up - 2, y - 1 - up) in plane:
            up = None
        k = TONE * (SHADOWS[up] if up is not None else 1) * (FOOT[down] if down < len(FOOT) else 1) * (EDGE if x == end else 1)
        im.putpixel((x, y), tuple(round(c * k) for c in blocks.getpixel((min(x, CORNER[0]) if y < CORNER[1] else x, y))[:3]) + (255,))
    for x, y, tone in LEFT_FOOT:
        im.putpixel((x, y), tone + (255,))
    im.crop((0, 0, im.width, upper.height)).save(f"{STAIRS}/stairs_upper_basement.png")
    im.crop((0, upper.height, im.width, im.height)).save(f"{STAIRS}/stairs_lower_basement.png")
    return im


if __name__ == "__main__":
    draw()
