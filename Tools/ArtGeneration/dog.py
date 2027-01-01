"""Дворовая собака: рыжая с чёрным чепраком, уши полустоячие. Мерки и масть сняты с фото московской бездомной собаки
(Wikimedia Commons, Moscow stray dog), фазы шага и бега — с раскадровок Майбриджа. 55 см в холке, 64 px на метр.
Запуск из корня: python Tools/ArtGeneration/dog.py [папка] [кадры]"""
import math
import sys
from concurrent.futures import ThreadPoolExecutor
import guard  # не даёт писать поверх нарисованного
import numpy as np
from beasts import Beast, blend, chain, ellipsoid, knee, limb, plate
from pixels import save

OUT = "Assets/Sprites/Generated/Animals/Dog"
WIDTH, HEIGHT, GROUND, MIDDLE = 112, 72, 62, 54
TAN = "33201a", "6e4429", "96603a", "b87f4c", "cf9d66"
TAN_FAR = "281a17", "4f3324", "694428", "7f5635", "8f6540"
COAL = "17131a", "231d22", "2f272b", "413635", "5a4b43"
COAL_FAR = "17131a", "211b20", "2b2427", "372d2d", "453936"
BIG = 1.12      # голова чуть крупнее, чем на фото: иначе на экране не разобрать
NOSE = "0f0d10", "18151a", "241f24", "3a3338", "5d5458"


class Dog(Beast):
    def __init__(self):
        super().__init__(WIDTH, HEIGHT, GROUND, MIDDLE, 14)
        self.dark_below = (21, 8)

    def torso(self, rear=(0, 0), front=(0, 0), arch=0.0, breath=0.0):
        """rear, front — сдвиг крупа и груди, arch — выгиб поясницы вверх."""
        (rx, rh), (fx, fh) = rear, front
        mx, mh = (rx + fx) / 2, (rh + fh) / 2 + arch
        self.rear, self.front = rear, front
        hips, chest = (-17 + rx, 27 + rh), (10 + fx, 26 + fh)
        self.body = [ellipsoid(chest[0], chest[1] - 0.3, 0, 9.5, 9 + breath * 0.5, 5.6), ellipsoid(1 + mx, 26.6 + mh, 0, 12, 7.6 + breath, 5.6), ellipsoid(-9 + mx, 28.2 + mh, 0, 10, 5.4, 4.8),
                     ellipsoid(*hips, 0, 7, 6.5, 5), ellipsoid(10 + fx, 31.5 + fh, 0, 6, 3, 3)]
        # Чепрак: граница идёт от низа крупа к груди и не бывает ровной
        slope = (chest[1] - hips[1]) / (chest[0] - hips[0])

        def coat(a, b, c):
            t = np.clip((a - hips[0]) / (chest[0] - hips[0]), -0.3, 1.5)
            line = hips[1] + slope * (a - hips[0]) - 1.5 - 1.5 * np.sin(np.clip(t, 0, 1) * math.pi) + arch * 0.8 * np.sin(np.clip(t, 0, 1) * math.pi)
            line = line + np.where(t > 1, (t - 1) * 12, 0) + np.where(t < 0, -t * 10, 0)
            return (b > line + 0.9 * np.sin(a * 1.1) + 0.6 * np.sin(a * 2.3 + 1)).astype(int)
        self.coat = coat

    def neck(self, head, base=(15, 29)):
        fx, fh = self.front
        self.body.append(limb((base[0] + fx, base[1] + fh, 0), (head[0] - 2, head[1] - 1.5, 0), 6, 4.3))
        if head[1] < 20 < self.front[1] + 26:
            # Голова у земли: загривок тянется от холки к ушам наклонно, без обрыва
            self.body.append(limb((11 + fx, 28.5 + fh, 0), (head[0] - 5, head[1] + 4, 0), 6.3, 3.8))
        torso = self.coat
        ax, ah = base[0] - 3 + fx, base[1] - 1 + fh
        nx, nh = head[0] - ax, head[1] - ah
        long = math.hypot(nx, nh)

        def coat(a, b, c):
            # По загривку чепрак сходит на нет, горло и щёки рыжие
            along = ((a - ax) * nx + (b - ah) * nh) / long
            over = ((b - ah) * nx - (a - ax) * nh) / long
            return np.where(along > 1, (over > 0.3 + 0.9 * np.sin(along * 1.3) + np.clip(5 - along, 0, 5) * -0.9) & (along < long - 2.5), torso(a, b, c)).astype(int)
        self.add(blend(self.body, 4), (TAN, COAL), coat, 0, "body")

    def head(self, x, h, turn=0.0, jaw=0.0, eye=True, ears=0.0):
        """x, h — середина черепа. ears — насколько уши прижаты назад."""
        c, s = math.cos(turn), math.sin(turn)

        def at(a, b):
            return x + (a * c - b * s) * BIG, h + (a * s + b * c) * BIG
        skull = blend([ellipsoid(*at(0, 0), 0, 5.6, 4.8, 4.4, turn), limb((*at(3, -0.6), 0), (*at(10, -1.5), 0), 3.6, 2.5), ellipsoid(*at(0, -2), 0, 4.2, 3.6, 4.4, turn)], 2)

        def mask(a, b, c_):
            u = (a - x) * c + (b - h) * s
            v = -(a - x) * s + (b - h) * c
            return ((u > 6) & (v < 1.5 + 0.2 * u) | (u > 7.8)).astype(int)
        self.add(skull, (TAN, COAL), mask, 0.15, "body")
        self.add(ellipsoid(*at(12, -0.5), 0, 1.2, 1.3, 1.6, turn), (NOSE,), None, 0.4, "body", True)
        if jaw:
            low = turn - jaw
            px, ph = at(3, -2.8)
            self.add(limb((px, ph, 0), (px + 6 * math.cos(low), ph + 6 * math.sin(low), 0), 1.6, 1.0), (COAL,), None, 0, "body")
        # Ухо стоит до половины, кончик завёрнут вперёд
        for d, shift, low, ramp, tone in ((-2.6, 0, 0, COAL, 0.6), (2.6, 4.6, 2.6, COAL_FAR, 0)):
            back = [(-4.2, 1.5), (-4.4 - 2 * ears, 6.6 - ears), (-3.2 - 3.5 * ears, 9.6 - 2 * ears), (-1 - 4 * ears, 7 - 2.5 * ears), (0, 3)]
            flap = [(-3.4 - 3.5 * ears, 9.8 - 2 * ears), (-1.4 - 4 * ears, 9.4 - 2.5 * ears), (1.8 - 4.5 * ears, 5.2 - 1.5 * ears), (-1.4 - 2 * ears, 6.6 - 2 * ears)]
            back, flap = ([(a + shift, b - low) for a, b in part] for part in (back, flap))
            name = "ear" if d < 0 else "far"
            self.add(plate([at(*p) for p in back], d), (ramp,), None, tone - 1.2, name, True)
            self.add(plate([at(*p) for p in flap], d - 0.8), (ramp,), None, tone, name, True)
        if not jaw:
            self.dots += [(*at(u, -2.0 + 0.05 * u), -3, NOSE[0]) for u in (6.5, 7.5, 8.5, 9.5)]
        self.dots += [(*at(4, 1.2), -3.5, "120d0f"), (*((u := at(4, 1.2))[0], u[1] - 1), -3.5, "120d0f")] if eye else [(*at(3.3, 0.6), -3.5, COAL[0]), (*at(4.2, 0.6), -3.5, COAL[0])]

    def foreleg(self, foot, d, far):
        """foot — (x, h, сгиб запястья): при переносе лапа подогнута назад."""
        x, h, fold = foot
        fx, fh = self.front
        sx, sh = 12 + fx, 26 + fh
        wx, wh = x - 0.8 + 2.2 * fold, h + 5 + 1.5 * fold
        ex, eh = knee((sx, sh), (wx, wh), 10, 12.5, -1)
        ramps = ((TAN_FAR, COAL_FAR) if far else (TAN, COAL))
        arm = blend([limb((sx, sh, d * 0.7), (ex, eh, d), 4.2, 2.8), limb((ex, eh, d), (wx, wh, d), 2.5, 1.5), limb((wx, wh, d), (x - 0.3, h + 1.6, d), 1.5, 1.5), ellipsoid(x + 0.9, h + 1.3, d, 2.3, 1.4, 1.8)], 1.5)
        self.add(arm, ramps, lambda a, b, c: (b > eh + 3 + np.sin(a * 1.3)).astype(int), 0, "far" if far else "fore")

    def hindleg(self, foot, d, far):
        """foot — (x, h, подъём пятки, толчок): при толчке нога вытянута назад, пятка впереди носка."""
        x, h, lift, push = (*foot, 0)[:4]
        rx, rh = self.rear
        sx, sh = -17 + rx, 27 + rh
        ax, ah = x - 3 + 0.5 * lift + 6.5 * push, h + 8 + 1.2 * lift * (1 - push)
        kx, kh = knee((sx, sh), (ax, ah), 11.5, 12, 1)
        ramps = ((TAN_FAR, COAL_FAR) if far else (TAN, COAL))
        leg = blend([limb((sx, sh, d * 0.7), (kx, kh, d), 5.2, 3.4), limb((kx, kh, d), (ax, ah, d), 3.1, 1.5), limb((ax, ah, d), (x - 0.6 + 0.8 * push, h + 1.6 + 0.6 * push, d), 1.5, 1.4), ellipsoid(x + 0.6, h + 1.3, d, 2.4, 1.4, 1.8)], 1.5)
        tx, th = kx - sx, kh - sh
        # Чепрак спускается по бедру до колена, сзади бедро рыжее
        self.add(leg, ramps, lambda a, b, c: (((a - sx) * tx + (b - sh) * th) / (tx * tx + th * th) + 0.09 * ((a - sx) * th - (b - sh) * tx) / math.hypot(tx, th)
                                              + 0.1 * np.sin(a * 1.3 + b) < 0.72).astype(int), 0, "far" if far else "hind")

    def tail(self, points, radii=(2.0, 2.4, 2.2, 0.8)):
        rx, rh = self.rear
        self.add(chain([(-22 + rx, 29 + rh, 0)] + [(a + rx, b + rh, 0) for a, b in points], radii, soft=1.5), (COAL,), None, 0.1, "body")


def step(phase, reach=7.5, high=4.5):
    """Стопа за шаг: 0.64 цикла на земле, потом перенос. Возвращает сдвиг, подъём и сгиб."""
    phase %= 1
    if phase < 0.64:
        return reach - 2 * reach * phase / 0.64, 0, max(0, (phase - 0.5) / 0.14) * 0.6
    t = (phase - 0.64) / 0.36
    return -reach + 2 * reach * (0.5 - 0.5 * math.cos(math.pi * t)), high * math.sin(math.pi * t) ** 0.9, max(0, 1 - 1.15 * t)


HANG = (-26, 24), (-28, 17), (-31, 12)
STAND = (-3, 0, 0), (0.5, 0, 0), (5, 0, 0), (4, 0, 0)


def dog(legs, head=(24, 39), turn=-0.1, rear=(0, 0), front=(0, 0), arch=0.0, tail=HANG, breath=0.0, jaw=0.0, ears=0.0, base=(15, 29)):
    """legs — сдвиги стоп от места под суставом: ближняя задняя, ближняя передняя, дальняя задняя, дальняя передняя."""
    b = Dog()
    b.torso(rear, front, arch, breath)
    b.neck(head, base)
    b.head(*head, turn, jaw, True, ears)
    hind, fore, hind_far, fore_far = legs
    b.hindleg((-17 + hind[0], *hind[1:]), -3.6, False)
    b.foreleg((11 + fore[0], *fore[1:]), -3.4, False)
    b.hindleg((-17 + hind_far[0], *hind_far[1:]), 3.8, True)
    b.foreleg((11 + fore_far[0], *fore_far[1:]), 3.6, True)
    b.tail(tail)
    b.reach = (-27, 27)
    return b


def walk(i, count=8):
    """Шаг: задняя, передняя той же стороны, затем другая сторона. Голова чуть кивает."""
    t = i / count
    bob = 0.5 * math.cos(4 * math.pi * t)
    sway = 1.5 * math.sin(2 * math.pi * t)
    legs = [(x - 1, h, f) for x, h, f in (step(t), step(t - 0.25), step(t + 0.5), step(t + 0.25))]
    for n, phase in ((0, t % 1), (2, (t + 0.5) % 1)):
        legs[n] += (max(0, 1 - abs(phase - 0.62) / 0.16) * 0.7,)
    tail = (-26, 24.5), (-28.5 + sway * 0.4, 18), (-32 + sway, 13.5)
    return dog(legs, (25, 38.5 + 0.7 * math.sin(4 * math.pi * t)), -0.14, (0, bob), (0, -bob), tail=tail)


# Бег скачками, по кадрам Майбриджа: толчок задними, полёт вытянувшись, приём на передние, спина дугой, полёт собравшись, приём на задние
RUN = (
    dict(legs=[(-10, 0, 1, 1), (19, 13, 0.5), (-4, 0, 0.8, 0.8), (22, 15, 0.4)], rear=(0, -1), front=(2, 3), arch=-0.5, head=(28, 42), turn=0.0),
    dict(legs=[(-22, 9, 1, 1), (19, 8, 0), (-18, 7, 1, 1), (23, 11, 0)], rear=(-1, 2), front=(3, 2), arch=-1, head=(30, 40), turn=-0.05),
    dict(legs=[(-14, 11, 1), (8, 0, 0), (-10, 12, 1), (17, 3, 0)], rear=(0, 3), front=(2, 0), arch=0, head=(29, 37), turn=-0.1),
    dict(legs=[(3, 9, 0.6), (-7, 0, 0.3), (7, 8, 0.6), (2, 0, 0)], rear=(2, 2), front=(0, -1), arch=2, head=(26, 36), turn=-0.12),
    dict(legs=[(25, 5, 0.2), (-15, 8, 1), (29, 6, 0.2), (-10, 7, 0.9)], rear=(4, 1), front=(-1, 1), arch=3.5, head=(25, 37), turn=-0.1),
    dict(legs=[(8, 0, 0), (2, 11, 1), (15, 0, 0), (7, 13, 0.9)], rear=(2, -1), front=(0, 3), arch=1.5, head=(26, 41), turn=-0.03),
)
STREAM = (-28, 29), (-35, 31), (-41, 29)


def run(i):
    k = RUN[i]
    dy = (1, 2, 0, -2, -1, 1)[i]
    b = dog(k["legs"], k["head"], k["turn"], k["rear"], k["front"], k["arch"], [(a, b + dy * n * 0.5) for n, (a, b) in enumerate(STREAM)], ears=0.7)
    b.reach = (-36, 33)
    return b


def eat(i):
    """Морда у земли, шея вытянута вниз, передние лапы чуть расставлены."""
    b = dog([(-3, 0, 0), (-1, 0, 0), (5, 0, 0), (6, 0, 0)], (29.5, 11.5 + 1.5 * i), -0.72 + 0.1 * i, (0, 0), (1, -5), tail=HANG, base=(8, 27))
    b.reach = (-27, 38)
    return b


def sleep(i):
    """Лежит на животе, бедро сбоку, морда на вытянутых передних лапах, хвост вокруг."""
    b = Dog()
    b.dark_below = None
    b.torso((0, -18.5), (0, -16), 0.5, 0.8 * i)
    b.neck((26, 8 + 0.3 * i), (14, 25))
    b.head(26, 7.6 + 0.3 * i, -0.06, 0, False, 0.5)
    ramps = TAN, COAL
    b.add(blend([limb((-17, 8, -3), (-8, 8, -6), 5.5, 3.6), limb((-8, 8, -6), (-16, 2.6, -7), 3, 1.7), limb((-16, 2.6, -7), (-7, 1.7, -7.5), 1.7, 1.5)], 1.5), ramps,
          lambda a, h, c: (h - 9 - 0.25 * (a + 12) + 0.8 * np.sin(a * 1.3) > 0).astype(int), 0.1, None)
    b.add(blend([limb((12, 7, -4), (16, 2.6, -6.5), 3.6, 2), limb((16, 2.6, -6.5), (33, 1.8, -6.5), 1.9, 1.5), ellipsoid(34, 1.7, -6.5, 2.4, 1.6, 1.8)], 1.5), ramps, None, 0, None)
    b.add(blend([limb((16, 3, 4), (36, 1.8, 4), 1.9, 1.5), ellipsoid(37, 1.8, 4, 2.4, 1.6, 1.8)], 1.5), (TAN_FAR,), None, 0, "far")
    b.add(chain([(-23, 8, 0), (-28, 4, -2), (-26, 2.6, -6), (-17, 3, -9)], [2.4, 2.4, 2.1, 1.1], soft=1.5), (COAL,), None, 0.1, None)
    b.reach, b.shadow_drop = (-30, 38), 3
    return b


FRAMES = {"dog_idle_0": lambda: dog(STAND), "dog_idle_1": lambda: dog(STAND, (24, 38.4), breath=0.5, tail=((-26, 24), (-28.6, 17), (-32.5, 13)))}
FRAMES.update({f"dog_walk_{i}": lambda i=i: walk(i) for i in range(8)})
FRAMES.update({f"dog_run_{i}": lambda i=i: run(i) for i in range(6)})
FRAMES.update({f"dog_eat_{i}": lambda i=i: eat(i) for i in range(2)})
FRAMES.update({f"dog_sleep_{i}": lambda i=i: sleep(i) for i in range(2)})

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    names = sys.argv[2:] or list(FRAMES)
    with ThreadPoolExecutor(6) as pool:
        for name, im in zip(names, pool.map(lambda n: FRAMES[n]().render(), names)):
            save(im, f"{out}/{name}.png", pivot=(round(MIDDLE / WIDTH, 4), round((HEIGHT - GROUND) / HEIGHT, 4)))
