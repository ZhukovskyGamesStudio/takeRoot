"""Лось: самец с рогами-лопатами. 1,9 м в холке при 64 px на метр, как и медведь. Пропорции сняты с профиля лося
на Wikimedia Commons (горб выше крупа, морда с нависшей губой, серьга под горлом, светлые ноги), фазы шага — с раскадровок Майбриджа.
Запуск из корня: python Tools/ArtGeneration/moose.py [папка] [кадры]"""
import math
import sys
from concurrent.futures import ThreadPoolExecutor
import guard  # не даёт писать поверх нарисованного
import numpy as np
from beasts import DEPTH, Beast, blend, chain, ellipsoid, knee, limb, plate
from pixels import save

OUT = "Assets/Sprites/Generated/Animals/Moose"
WIDTH, HEIGHT, GROUND, MIDDLE = 256, 216, 200, 112
HIDE = "1c1412", "2b1f1b", "3d2c25", "523c30", "6a4f3e", "84664f"
HIDE_FAR = "1a1311", "241a17", "31241f", "3f2f27", "4d3a30", "5a4538"
PALE = "2a201c", "5c4b3f", "7c695a", "9a8672", "b5a28b", "c9b8a1"
PALE_FAR = "241b18", "41352e", "574940", "6b5b4f", "7d6c5e", "8b7a6a"
HOOF = "15110f", "221c19", "332b27", "463c36", "5a4f47"
BONE = "33271e", "6b563d", "8c7352", "ad946b", "cbb388", "e0cda6"
BONE_FAR = "2b211a", "4f4030", "685540", "826c50", "988161", "a99272"


class Moose(Beast):
    shade_steps = 5, 9, 14, 20
    line_gap = 4
    shadow_rows = 9

    def __init__(self):
        super().__init__(WIDTH, HEIGHT, GROUND, MIDDLE, 28)
        self.dark_below = (78, 20)

    def strands(self, a, b):
        return 0.34 * np.sin(a * 0.42 + b * 0.8 + 2.4 * np.sin(b * 0.23 + a * 0.1)) * np.sin(a * 0.13 - b * 0.11 + 1.3)

    def torso(self, rear=(0, 0), front=(0, 0), breath=0.0):
        (rx, rh), (fx, fh) = rear, front
        mx, mh = (rx + fx) / 2, (rh + fh) / 2
        self.rear, self.front = rear, front
        self.body = [ellipsoid(25 + fx, 88 + fh, 0, 22, 23 + breath * 0.5, 15), ellipsoid(-9 + mx, 84 + mh, 0, 36, 20 + breath, 16), ellipsoid(-42 + rx, 86 + rh, 0, 19, 18, 14),
                     ellipsoid(19 + fx, 104 + fh, 0, 21, 13, 8), ellipsoid(-61 + rx, 92 + rh, 0, 3.5, 5, 3.5)]

        if fh - rh > 8:
            # Встал на дыбы: спина поднимается к горбу ровным скатом, без уступа
            self.body.append(limb((17 + fx, 101 + fh, 0), (-40 + rx, 88 + rh, 0), 14, 15))

    def neck(self, head, base=(30, 92)):
        fx, fh = self.front
        self.body.append(limb((base[0] + fx, base[1] + fh, 0), (head[0] - 8, head[1] - 3, 0), 18, 11.5))
        self.add(blend(self.body, 9), (HIDE,), None, 0, "body")

    def head(self, x, h, turn=-0.3, eye=True, ears=0.0, bell=True, near=-11):
        """x, h — середина черепа, turn — наклон морды."""
        c, s = math.cos(turn), math.sin(turn)

        def at(a, b):
            return x + a * c - b * s, h + a * s + b * c
        face = blend([ellipsoid(*at(0, 0), 0, 12, 10.5, 9, turn), limb((*at(6, 0), 0), (*at(28, 0.5), 0), 8.5, 6.6), ellipsoid(*at(32.5, -2), 0, 7.5, 7.6, 6.5, turn), limb((*at(4, -7), 0), (*at(26, -8.5), 0), 5.5, 3.5)], 4)

        def grey(a, b, d):
            u, v = (a - x) * c + (b - h) * s, -(a - x) * s + (b - h) * c
            return (u > 27 + 1.5 * np.sin(v * 0.9)).astype(int)
        self.add(face, (HIDE, ("1c1412", "33261f", "483831", "5f4c41", "776152", "8c7663")), grey, 0.1 if turn > -0.7 else 0.7, "body")
        # Серьга под горлом висит отвесно
        bx, bh = at(1, -11)
        if bell:
            self.add(chain([(bx, bh), (bx - 1, bh - 9), (bx - 3, bh - 18)], [5, 4.2, 1.6], 0, soft=3), (HIDE,), None, -0.3, "body")
        for d, k, hide, tone in ((-8, 0, HIDE, 0.7), (8, 5, HIDE_FAR, 0)):
            ear = [at(a + k, b) for a, b in ((-5, 7), (-9, 4), (-16, 5 - ears), (-23, 9 - 2 * ears), (-17, 12 - ears), (-10, 12))]
            self.add(plate(ear, d, 1.2), (hide,), None, tone, "ear" if d < 0 else "ear_far", True)
        self.turn = turn
        for d, k, low, bone, name in ((near, 0, -3 + (near + 11) * DEPTH, BONE, "horn"), (11, 13, 7, BONE_FAR, "horn_far")):
            self.antler(at, d, k, low, bone, name)
        ex, eh = at(7.5, 3.5)
        dark = "0e0b0a"
        if eye:
            self.dots += [(ex + a, eh + b, -8, dark) for a in (0, 1) for b in (0, 1)] + [(ex, eh + 1, -8, "8a7459")]
        else:
            self.dots += [(ex + a, eh, -8, dark) for a in (-1, 0, 1, 2)]
        nx, nh = at(36, 1)
        self.dots += [(nx + a, nh + b, -6, dark) for a, b in ((0, 0), (1, 0), (0, 1), (1, 1))]
        self.dots += [(*at(u, -5.5 - 0.03 * (u - 23) ** 2 * (u < 23)), -6, HIDE[0]) for u in range(20, 34)]

    def antler(self, at, d, k, low, bone, name):
        """Лопата с отростками по верхнему краю, вперёд вилка. Стоит на коротком пеньке у темени."""
        def to(a, b, z=0.0):
            return (*at(a + k, b - low), d + z)

        def tine(a, b, thick=2.7):
            mid = (a[0] * 0.45 + b[0] * 0.55 + (b[1] - a[1]) * 0.05, a[1] * 0.45 + b[1] * 0.55)
            return chain([to(*a), to(*mid), to(*b)], [thick, thick * 0.72, 0.7], soft=1)
        c = to(-18, 23)
        turn = self.turn - 0.5
        palm = blend([ellipsoid(c[0], c[1], d, 19, 11.5, 3.8, turn), limb(to(-1, 10), to(-10, 17), 3.6, 5)], 4)
        tines = [((-4, 17), (4, 35)), ((-10, 23), (-6, 42)), ((-18, 27), (-18, 46)), ((-26, 30), (-31, 44)), ((-31, 28), (-42, 35)), ((-32, 23), (-43, 23))]
        brow = [chain([to(0, 10), to(9, 13), to(17, 23)], [3.2, 2.7, 0.8], soft=1), chain([to(6, 12), to(15, 13), to(24, 18)], [2.6, 2.1, 0.8], soft=1)]
        root = at(-2 + k * 0.5, 6)
        self.add(blend([palm] + [tine(*t) for t in tines] + brow, 1.6), (bone,), None, 0.2, name, True)
        self.add(limb((*root, d * 0.5), to(-1, 10), 3.2, 3.5), (bone,), None, -0.5, name, True)

    def foreleg(self, foot, d, far):
        """foot — (x, h, сгиб): при переносе запястье вперёд, копыто подогнуто назад."""
        x, h, fold = (*foot, 0)[:3]
        fx, fh = self.front
        sx, sh = 27 + fx, 84 + fh
        ex, eh = 24 + fx * 0.9 + (x - 20) * 0.22, 66 + fh + 4 * fold
        tx, th = x - 2 - 5 * fold, h + 9 + 2 * fold
        kx, kh = knee((ex, eh), (tx, th), 28.6, 28.7, 1)
        hide, pale = (HIDE_FAR, PALE_FAR) if far else (HIDE, PALE)
        leg = blend([limb((sx, sh, d * 0.7), (ex, eh, d), 13, 8), limb((ex, eh, d), (kx, kh, d), 6.6, 4), limb((kx, kh, d), (tx, th, d), 3.8, 2.8), limb((tx, th, d), (x - 0.5, h + 5, d), 2.9, 3.3)], 4)
        flat = abs(kx - ex) > 18   # нога поднята: зубцы чулка идут поперёк неё
        self.add(leg, (hide, pale), lambda a, b, c: ((((a - ex) * (kx - ex) + (b - eh) * (kh - eh)) / 28.6 > 12 + 2.2 * np.sin((b if flat else a) * 1.1 + (a if flat else b) * 0.3) + 1.8 * np.sin((b if flat else a) * 2.3 + 1)) | (b < min(kh, eh - 14))).astype(int), 0, "far" if far else "fore")
        self.hoof(x, h, d, far, fold)

    def hindleg(self, foot, d, far, thigh=16):
        """foot — (x, h, подъём пятки, толчок). thigh — толщина бедра: у вставшего на дыбы дальнее прячется за ближним."""
        x, h, lift, push = (*foot, 0, 0)[:4]
        rx, rh = self.rear
        sx, sh = -43 + rx, 85 + rh
        tx, th = x - 2 - 3 * lift * (1 - push) + 4 * push, h + 9 + 2 * lift
        ax, ah = x - 9 - 1 * lift * (1 - push) + 17 * push, h + 37 - 1 * lift * (1 - push) - 2 * push
        kx, kh = knee((sx, sh), (ax, ah), 30, 31, 1)
        if thigh < 16:
            kx -= 11
        hide, pale = (HIDE_FAR, PALE_FAR) if far else (HIDE, PALE)
        leg = blend([limb((sx, sh, d * 0.7), (kx, kh, d), thigh, min(9.5, thigh * 0.7)), limb((kx, kh, d), (ax, ah, d), 8.2, 4.3), limb((ax, ah, d), (tx, th, d), 4, 2.9), limb((tx, th, d), (x - 0.5, h + 5, d), 2.9, 3.4)], 4)
        ux, uh = ax - kx, ah - kh
        self.add(leg, (hide, pale), lambda a, b, c: ((((a - kx) * ux + (b - kh) * uh) / (ux * ux + uh * uh) + 0.07 * np.sin(b * 1.1) + 0.05 * np.sin(b * 2.3) > 0.55) & (b < kh + 3)).astype(int), 0, "far" if far else "hind")
        self.hoof(x, h, d, far, lift * (1 - push))

    def hoof(self, x, h, d, far, tip):
        """Копыто: передний край скошен, пятка ниже. tip — носок смотрит вниз."""
        c, s = math.cos(-0.6 * tip), math.sin(-0.6 * tip)
        pts = [(x + a * c - b * s, h + 3 + a * s + b * c) for a, b in ((-4, -3), (6.5, -3), (3.2, 4), (-3.6, 4))]
        self.add(plate(pts, d, 3.4), (HOOF,), None, 0.2 if not far else -0.5, "far" if far else None, True)


STAND = (1, 0), (-1, 0), (14, 0), (10, 0)


def step(phase, reach=17, high=9):
    """Стопа за шаг: 0.64 цикла на земле, потом перенос. Сдвиг, подъём, сгиб."""
    phase %= 1
    if phase < 0.64:
        return reach - 2 * reach * phase / 0.64, 0, max(0, (phase - 0.5) / 0.14) * 0.3
    t = (phase - 0.64) / 0.36
    return -reach + 2 * reach * (0.5 - 0.5 * math.cos(math.pi * t)), high * math.sin(math.pi * t) ** 0.9, max(0, math.sin(math.pi * min(1, t * 1.15 + 0.12)))


def moose(legs, head=(76, 106), turn=-0.32, rear=(0, 0), front=(0, 0), breath=0.0, ears=0.0, base=(30, 92), thin=False):
    """legs — сдвиги стоп от места: ближняя задняя, ближняя передняя, дальняя задняя, дальняя передняя."""
    b = Moose()
    b.torso(rear, front, breath)
    b.neck(head, base)
    b.head(*head, turn, True, ears)
    hind, fore, hind_far, fore_far = legs
    b.hindleg((-47 + hind[0], *hind[1:]), -9, False)
    b.foreleg((22 + fore[0], *fore[1:]), -9, False)
    b.hindleg((-47 + hind_far[0], *hind_far[1:]), 10, True, 9 if thin else 16)
    b.foreleg((22 + fore_far[0], *fore_far[1:]), 10, True)
    b.reach = (-62, 54)
    return b


def pushing(legs, phases, end, width, size):
    """Задняя нога в конце опоры вытянута: толкает тело вперёд."""
    return [leg + (max(0, 1 - abs(p % 1 - end) / width) * size,) if n in (0, 2) else leg for n, (leg, p) in enumerate(zip(legs, phases))]


def walk(i, count=8):
    """Шаг: задняя, передняя той же стороны, затем другая сторона. Голова кивает в такт передним."""
    t = i / count
    phases = t, t - 0.25, t + 0.5, t + 0.25
    bob = 1.2 * math.cos(4 * math.pi * t)
    return moose(pushing([step(p) for p in phases], phases, 0.6, 0.18, 0.7), (77, 104 + 1.8 * math.sin(4 * math.pi * t)), -0.34, (0, bob), (0, -bob))


def trot(phase, reach=25, high=17):
    phase %= 1
    if phase < 0.4:
        return reach - 2 * reach * phase / 0.4, 0, max(0, (phase - 0.3) / 0.1) * 0.3
    t = (phase - 0.4) / 0.6
    return -reach + 2 * reach * (0.5 - 0.5 * math.cos(math.pi * t)), high * math.sin(math.pi * t), max(0, math.sin(math.pi * min(1, t * 1.15 + 0.1)))


def run(i, count=8):
    """Лось не скачет, а бежит размашистой рысью: ноги ходят накрест, между опорами короткий полёт."""
    t = i / count
    phases = t, t + 0.5, t + 0.5, t
    lift = 4 - 4 * math.cos(4 * math.pi * (t - 0.2))
    b = moose(pushing([trot(p, high=17 if n % 2 else 9) for n, p in enumerate(phases)], phases, 0.4, 0.16, 1), (83, 101 + lift * 0.8), -0.2, (0, lift - 2), (2, lift - 3), ears=0)
    b.reach = (-72, 60)
    return b


def eat(i):
    """Траву с земли достаёт, широко расставив передние ноги."""
    b = moose([(3, 0), (37, 0), (14, 0), (-20, 0)], (78, 36 + 2.5 * i), -0.95 + 0.06 * i, (0, 0), (3, -11), base=(28, 88))
    b.reach = (-62, 92)
    return b


def attack(i):
    """Удар передними копытами: вскинулся, выбросил ноги, обрушил их перед собой."""
    legs, head, turn, rear, front, reach = (
        ([(1, 0), (30, 46, 1), (14, 0), (38, 54, 0.9)], (66, 131), -0.05, (-3, -3), (-6, 24), 44),
        ([(1, 0), (66, 48, 0), (14, 0), (64, 66, 0.2)], (74, 127), -0.3, (-1, -3), (2, 20), 66),
        ([(1, 0), (42, 0, 0), (14, 0), (28, 0, 0)], (84, 97), -0.5, (4, 1), (8, -7), 72))[i]
    b = moose(legs, head, turn, rear, front, ears=-2, thin=i < 2)
    b.reach = (-62, reach)
    return b


def sleep(i):
    """Лежит, подобрав ноги, подбородок на земле."""
    b = Moose()
    b.dark_below = None
    b.torso((0, -62), (0, -61), i * 1.5)
    b.neck((72, 15), (30, 86))
    b.head(75, 9, 0.0, False, 1, False, -19)
    b.add(blend([limb((-42, 24, -8), (-16, 20, -15), 16, 9), limb((-16, 20, -15), (-46, 8, -18), 8, 4.3)], 4), (HIDE,), None, 0.1, None)
    b.add(blend([limb((-46, 8, -18), (-20, 5, -20), 4, 2.9), limb((-20, 5, -20), (-14, 4, -20), 2.9, 3.3)], 3), (PALE,), None, -0.3, None)
    b.hoof(-10, 0.5, -20, False, 0)
    b.add(blend([limb((26, 20, -8), (20, 12, -14), 12, 7), limb((20, 12, -14), (47, 7, -17), 6.5, 4.2)], 4), (HIDE,), None, 0, None)
    b.add(limb((47, 7, -17), (28, 4, -19), 3.8, 3), (PALE,), None, -0.3, None)
    b.hoof(23, 0.5, -19, False, 0)
    b.reach, b.shadow_drop = (-66, 120), 6
    return b


FRAMES = {"moose_idle_0": lambda: moose(STAND), "moose_idle_1": lambda: moose(STAND, (76, 105), breath=1.2, ears=-3)}
FRAMES.update({f"moose_walk_{i}": lambda i=i: walk(i) for i in range(8)})
FRAMES.update({f"moose_run_{i}": lambda i=i: run(i) for i in range(8)})
FRAMES.update({f"moose_eat_{i}": lambda i=i: eat(i) for i in range(2)})
FRAMES.update({f"moose_sleep_{i}": lambda i=i: sleep(i) for i in range(2)})
FRAMES.update({f"moose_attack_{i}": lambda i=i: attack(i) for i in range(3)})

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    names = sys.argv[2:] or list(FRAMES)
    with ThreadPoolExecutor(4) as pool:
        for name, im in zip(names, pool.map(lambda n: FRAMES[n]().render(), names)):
            save(im, f"{out}/{name}.png", pivot=(round(MIDDLE / WIDTH, 4), round((HEIGHT - GROUND) / HEIGHT, 4)))
