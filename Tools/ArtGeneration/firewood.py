"""Дровница: рама и крышка собраны из пикселей ящика художника, поленья уложены внутрь.

Верх-частокол (поленья, уходящие вглубь) дважды читался забором, поэтому сверху крышка.
"""
import math

from PIL import Image

from draw import Canvas, SHADOW

BOX = "Assets/Sprites/Furniture/Buildable/big_box.png"
WIDER = 36   # на столько пикселей дровница шире ящика
INSIDE = 43  # высота проёма
LID = 21     # высота крышки

# (диаметр, тон, трещина). Полено ложится в самую низкую свободную ямку
LOGS=[(17,0,0),(14,1,0),(19,0,1),(13,1,0),(12,0,0),
      (13,0,0),(18,1,0),(11,0,0),(16,1,1),(15,0,0),
      (12,1,0),(17,0,0),(14,1,0),(11,0,0),(16,1,0),(13,0,0),(12,1,0),(10,0,0),(9,1,0),(9,0,0)]
FACES=(("9c6f41","8a6138","75502d"),("b0854f","a07443","84592f"))
BARK,EDGE,RIM="5c3f24","3b2817","7d5833"


def stretch(box, y0, y1, at):
    """Удлиняет доску, повторяя один ровный столбец: пиксели остаются квадратными."""
    part = box.crop((0, y0, box.width, y1))
    out = Image.new("RGBA", (box.width + WIDER, y1 - y0))
    out.paste(part.crop((0, 0, at, y1 - y0)), (0, 0))
    for i in range(WIDER):
        out.paste(part.crop((at, 0, at + 1, y1 - y0)), (at + i, 0))
    out.paste(part.crop((at, 0, box.width, y1 - y0)), (at + WIDER, 0))
    return out


def woodpile():
    box = Image.open(BOX).convert("RGBA")
    box = box.crop(box.getbbox())
    c = Canvas(96, 80)

    def put(src, x, y):
        for j in range(src.height):
            for i in range(src.width):
                p = src.getpixel((i, j))
                if p[3] == 255:
                    c.dot(x + i, y + j, "%02x%02x%02x" % p[:3])

    top, base = LID, LID + INSIDE
    ground = base + 9
    for a, b, y0, y1 in ((0, 57 + WIDER, top + 6, ground), (2, 56 + WIDER, ground + 1, ground + 1),
                         (4, 40, ground + 2, ground + 2)):
        c.rect(a, y0, b, y1, SHADOW)
    xl, xr = 11, 45 + WIDER
    c.rect(xl, top, xr, base, "362617")

    done=[]
    def rest(x,r):
        y=base-r
        for ox,oy,o in done:
            reach=r+o-.9
            if abs(x-ox)<reach: y=min(y,oy-math.sqrt(reach**2-(x-ox)**2))
        return y
    def draw_log(cx,cy,d,tone,crack):
        r=d/2; light,mid,ring=FACES[tone]
        kx,ky=cx+(d%3-1)*.8,cy+(d%2)*.8
        for y in range(int(cy-r)-1,int(cy+r)+2):
            for x in range(int(cx-r)-1,int(cx+r)+2):
                dx,dy=x+.5-cx,y+.5-cy; q=math.hypot(dx,dy)
                if q>r or not(xl<=x<=xr and top<=y<base): continue
                k=math.hypot(x+.5-kx,y+.5-ky)
                if q>r-1: col=EDGE if dy>r*.3 else BARK
                elif q>r-1.9 and dx+dy>r*.5: col=RIM
                elif d>=14 and abs(k-r*.45)<.5: col=ring
                elif k<.9: col=ring
                else: col=light if dx+dy<r*.4 else mid
                c.dot(x,y,col)
        if crack:
            for k in range(1,int(r)-1): c.dot(int(kx)+k,int(ky)-k//2,ring)
    for d,tone,crack in LOGS:
        r=d/2; spots=[xl+r+k*.5 for k in range(int((xr+1-xl-d)*2)+1)]
        cx=max(spots,key=lambda x:(round(rest(x,r),1),-x)); cy=rest(cx,r)
        if cy-r<top-r*.7: continue
        done.append((cx,cy,r)); draw_log(cx,cy,d,tone,crack)

    # Тень от крышки, как у ящика
    c.rect(xl, top, xr, top + 3, "44301d")
    c.rect(xl, top, xr, top, "362617")
    for y in range(INSIDE):
        row = 40 + y if y < 3 else 50
        put(box.crop((4, row, 11, row + 1)), 4, top + y)
        put(box.crop((45, row, 54, row + 1)), 45 + WIDER, top + y)
    put(stretch(box, 62, 72, 35), 0, base - 1)
    put(stretch(box, 18, 39, 41), 0, 0)
    c.has_top = True
    c.save("woodpile")
