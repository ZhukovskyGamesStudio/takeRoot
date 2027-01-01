"""Сизый голубь в профиль: тело, голова и крылья нарисованы руками по фото (Wikimedia Commons), ноги и взмах собираются по кадрам.
Длина от клюва до хвоста 22 px (33 см при 64 px на метр). Запуск из корня: python Tools/ArtGeneration/pigeon.py [папка] [кадры]"""
import sys
import guard  # не даёт писать поверх нарисованного
from PIL import Image
from pixels import SHADOW, color, save

OUT = "Assets/Sprites/Generated/Animals/Pigeon"
WIDTH, HEIGHT, GROUND, MIDDLE = 44, 44, 37, 22
GREY = {"k": "26272f", "d": "3a3c47", "s": "5c636f", "b": "7b838e", "l": "979ea6", "m": "b0b4b6", "h": "535d6c", "H": "69747f",
        "g": "4c7566", "p": "77597c", "o": "d27f3a", "w": "d6d1c4", "n": "3b3a42", "r": "b4565a", "R": "7c3f46"}
BROWN = {"k": "2c211f", "d": "50382f", "s": "6f5345", "b": "8c6c59", "l": "a88a74", "m": "bea38c", "h": "664a3e", "H": "7c5d4e",
         "g": "5f6b58", "p": "7c5567", "o": "d27f3a", "w": "d6d1c4", "n": "3b322f", "r": "b4565a", "R": "7c3f46"}
# Стоит: хвост опущен, на светлом крыле две тёмные перевязи
BODY = ("...........kkk.....",
        ".........kklllbb...",
        ".......kklmmllbbbb.",
        ".....kklmmmlllbbbbk",
        "....kllmmdlllsbbbbbk",
        "...klllldllldsbbbbbk",
        "..kslll dlll dsbbbbsk".replace(" ", ""),
        ".kddssddlldssbbbbsk",
        "kdddkkssddssbbbssk.",
        "kkkk..kksssssskk...",
        "........kkkkkk.....")
HEAD = ("..kkkk...",
        ".kHHhhk..",
        "khHhohwkk",
        "khhhhhkk.",
        "kghhhk...",
        "kgghpk...",
        "kggppk...",
        ".ggpppk..",
        "..pppbk..")
# Клюёт: тело наклонено, хвост задран
PECK = (".kkk...............",
        "kdddkkkkkk.........",
        ".kddsslllllkk......",
        "..kdsllmmmlllkk....",
        "..kksllmmmdllldkk..",
        "....kdslldllldbbbk.",
        ".....kksdllldsbbbbk",
        ".......kddsddsbbbbk",
        "........kkssssbbbbk",
        "..........ksssssbk.",
        "...........kkkkkk..")
PECK_HEAD = ("kk........",
             "bbkk......",
             "bbbgkk....",
             "bbbggpk...",
             "bbbgpphhk.",
             "bb.kphHhhk",
             "....khhhohk",
             ".....khhhwk",
             "......kkkkn",
             ".........kn")
# Поднял голову проглотить
SWALLOW = ("...kkkkk..",
           "kkkghHhhk.",
           "bbggphohwkk",
           "bbbgpphhkk",
           "bbbppppk..",
           "bbbkkkk...",
           "bb........")
FLYING = ("...............kkkk...",
          "..........kkkkkHHhhk..",
          ".kkkkkkkkklbbbghhohwkk",
          "kdddssllllllbbgghhhkk.",
          "kdddsslllbbbbbpppkk...",
          ".kkkkkssbbbbbbppk.....",
          "......kksssssskk......",
          "........kRrkkk........")

# Ближнее крыло: вверх, пошло вниз, внизу, складывается на подъёме. Снизу (у корня) контура нет: крыло растёт из спины
WING_UP = ("....kk.....",
           "...kddk....",
           ".kkdsbk....",
           "kdkdblmk...",
           "kddslblk...",
           ".kdblsmlk..",
           "kkdslblmk..",
           "kddblsllmk.",
           ".kdsblbllk.",
           "kkdbllsllk.",
           "kddsllblllk",
           ".kdbllblllk",
           ".kddslllllk",
           "..kdblllllk",
           "..kdslllbbk",
           "...kdblbbbk",
           "....sbbbbb.")
WING_MID = ("...bbblllll.",
            "..kblllllllk",
            ".kdsllmllllk",
            "kdbldllmlllk",
            "kddsldblllk.",
            ".kddbdsblkk.",
            "..kkddsbk...",
            "....kddk....",
            ".....kk.....")
WING_DOWN = ("..bbbllll..",
             ".kbllllllk.",
             "kdsllmlllk.",
             "kdbldlmllk.",
             ".kdsldbllk.",
             ".kddbldblk.",
             "..kdslbblk.",
             "..kddbsblk.",
             "...kdsdbbk.",
             "...kddsdbk.",
             "....kddddk.",
             ".....kddk..",
             "......kk...")
WING_FOLD = ("...........kk..",
             ".......kkkkllk.",
             "....kkkllllllk.",
             "..kkdbllllllllk",
             "kkddsbllllllllk",
             "kddddsllblllllk",
             ".kkddddsblllbk.",
             "...kkkddsbbbbk.",
             "......kksbbbb..")
FAR = str.maketrans("mlbs", "bssd")


class Pigeon:
    def __init__(self, tones):
        self.tones, self.px = tones, {}

    def stamp(self, rows, x, bottom):
        """x — левый столбец от середины холста, bottom — высота нижней строки над землёй."""
        for j, row in enumerate(rows):
            for i, c in enumerate(row):
                if c != ".":
                    self.px[MIDDLE + x + i, GROUND - bottom - len(rows) + j] = c

    def leg(self, hip, foot, lift, tone):
        """Голая цевка в пиксель и три пальца вперёд."""
        top, y = 4, GROUND - 1 - lift
        for h in range(lift, top + 1):
            k = (h - lift) / max(1, top - lift)
            self.px[MIDDLE + round(foot + (hip - foot) * k), GROUND - 1 - h] = tone
        for i in range(-1, 3 if lift == 0 else 2):
            self.px[MIDDLE + foot + i, y + (1 if lift and i > 0 else 0)] = tone

    def image(self, shadow=None):
        im = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
        px = im.load()
        if shadow:
            a, b = (shadow[0] + shadow[1]) / 2 + MIDDLE, (shadow[1] - shadow[0]) / 2
            for y in range(HEIGHT):
                for x in range(WIDTH):
                    if ((x + 0.5 - a) / b) ** 2 + ((y + 0.5 - GROUND) / 2.1) ** 2 <= 1:
                        px[x, y] = SHADOW
        for (x, y), c in self.px.items():
            px[x, y] = color(self.tones[c])
        return im


def standing(tones, near=(1, 0), far=(3, 0), head=0, drop=0):
    b = Pigeon(tones)
    b.leg(2, *far, "R")
    b.leg(1, *near, "r")
    b.stamp(BODY, -11, 3)
    b.stamp(HEAD, 2 + head, 9 - drop)
    return b.image((-9, 9))


def walking(i, tones):
    """Опорная лапа едет назад, другую переносит. Голова толчком уходит вперёд и ждёт, пока её догонит тело."""
    near, far = ((3, 0), (0, 0), (-2, 0), (1, 2))[i], ((-1, 0), (2, 2), (4, 0), (1, 0))[i]
    return standing(tones, near, far, (1, 0, 1, 0)[i])


def pecking(i, tones):
    b = Pigeon(tones)
    b.leg(2, 3, 0, "R")
    b.leg(0, 0, 0, "r")
    b.stamp(PECK, -12, 3)
    b.stamp(SWALLOW if i else PECK_HEAD, 3, 4 if i else 0)
    return b.image((-9, 10))


# Взмах: рисунок крыла, столбец и низ ближнего, столбец и низ дальнего, подъём тела
FLAPS = ((WING_UP, -8, 8, WING_UP, -4, 8, 0), (WING_MID, -8, -1, WING_MID[::-1], -5, 9, 1),
         (WING_DOWN, -7, -5, WING_DOWN, -2, -4, 2), (WING_FOLD, -11, 8, WING_FOLD, -8, 9, 1))


def flying(i, tones):
    wing, x, bottom, far, far_x, far_bottom, up = FLAPS[i]
    b = Pigeon(tones)
    b.stamp([row.translate(FAR) for row in far], far_x, far_bottom + up)
    b.stamp(FLYING, -11, 3 + up)
    b.stamp(wing, x, bottom + up)
    return b.image()


FRAMES = {"pigeon_idle_0": lambda t: standing(t), "pigeon_idle_1": lambda t: standing(t, drop=1)}
FRAMES.update({f"pigeon_walk_{i}": lambda t, i=i: walking(i, t) for i in range(4)})
FRAMES.update({f"pigeon_eat_{i}": lambda t, i=i: pecking(i, t) for i in range(2)})
FRAMES.update({f"pigeon_fly_{i}": lambda t, i=i: flying(i, t) for i in range(4)})

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    pivot = MIDDLE / WIDTH, round((HEIGHT - GROUND) / HEIGHT, 4)
    for folder, prefix, tones in ((out, "pigeon", GREY), (out + "Brown", "pigeon_brown", BROWN)):
        for name in sys.argv[2:] or FRAMES:
            save(FRAMES[name](tones), f"{folder}/{name.replace('pigeon', prefix, 1)}.png", pivot=pivot)
    # В полёте тени на рисунке нет: она остаётся на земле отдельным спрайтом, пока игра поднимает птицу
    save(Pigeon(GREY).image((-7, 7)), f"{out}/pigeon_shadow.png", pivot=pivot)
