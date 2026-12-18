# Draws original covers for the sample titles of the documentation (no real posters), one file per item id.
import hashlib, math, random, uuid, sys, os
import cairocffi as cairo

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
W, H = 400, 600


def gid(name):
    return uuid.UUID(bytes_le=hashlib.md5(name.encode()).digest()).hex


def rgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def grad(c, y0, y1, a, b):
    g = cairo.LinearGradient(0, y0, 0, y1)
    g.add_color_stop_rgb(0, *rgb(a))
    g.add_color_stop_rgb(1, *rgb(b))
    c.set_source(g)


def title(c, text, colour, font='Anton', size=58, y=None, weight=cairo.FONT_WEIGHT_NORMAL, top=False):
    c.select_font_face(font, cairo.FONT_SLANT_NORMAL, weight)
    words = text.upper().split() if font == 'Anton' else text.split()
    lines, cur = [], ''
    c.set_font_size(size)
    for w in words:
        t = (cur + ' ' + w).strip()
        if c.text_extents(t)[2] > W - 56 and cur:
            lines.append(cur)
            cur = w
        else:
            cur = t
    lines.append(cur)
    lh = size * 1.02
    y0 = (60 + size) if top else (y or H - 48 - lh * (len(lines) - 1))
    c.set_source_rgb(*rgb(colour))
    for i, l in enumerate(lines):
        xb, _, ew, *_ = c.text_extents(l)
        c.move_to((W - ew) / 2 - xb, y0 + i * lh)
        c.show_text(l)


def stars(c, n, seed, ymax=H, alpha=.8):
    r = random.Random(seed)
    for _ in range(n):
        c.set_source_rgba(1, 1, 1, r.random() * alpha)
        c.arc(r.random() * W, r.random() * ymax, r.random() * 1.4 + .3, 0, 2 * math.pi)
        c.fill()


def interstellar(c, name):
    grad(c, 0, H, '#03040a', '#0d1b33'); c.paint(); stars(c, 160, 1)
    g = cairo.RadialGradient(200, 260, 10, 200, 260, 120)
    g.add_color_stop_rgb(0, *rgb('#fff1d0')); g.add_color_stop_rgb(.35, *rgb('#f3a64a')); g.add_color_stop_rgba(1, 0, 0, 0, 0)
    c.set_source(g); c.arc(200, 260, 120, 0, 2 * math.pi); c.fill()
    c.set_source_rgb(0, 0, 0); c.arc(200, 260, 48, 0, 2 * math.pi); c.fill()
    c.save(); c.translate(200, 260); c.scale(1, .22); c.set_line_width(9); c.set_source_rgba(1, .8, .5, .9); c.arc(0, 0, 150, 0, 2 * math.pi); c.stroke(); c.restore()
    title(c, name, '#e8eef8', size=60)


def stranger(c, name):
    grad(c, 0, H, '#08090f', '#1c0b14'); c.paint(); stars(c, 60, 2, 260, .5)
    for i, x in enumerate([40, 110, 170, 260, 330, 380]):
        c.set_source_rgb(*rgb('#05060a')); c.move_to(x - 30, 470); c.line_to(x, 180 + (i * 37) % 90); c.line_to(x + 30, 470); c.fill()
    c.set_source_rgb(*rgb('#05060a')); c.rectangle(0, 440, W, H); c.fill()
    for dx in (-1, 1):
        g = cairo.LinearGradient(200, 420, 200 + dx * 160, 300)
        g.add_color_stop_rgba(0, 1, .95, .8, .55); g.add_color_stop_rgba(1, 1, .95, .8, 0)
        c.set_source(g); c.move_to(200, 430); c.line_to(200 + dx * 200, 300); c.line_to(200 + dx * 120, 260); c.fill()
    c.set_source_rgb(*rgb('#d7263d')); c.arc(200, 430, 7, 0, 2 * math.pi); c.fill()
    title(c, name, '#ff4d5e', font='Crimson Text', size=62, weight=cairo.FONT_WEIGHT_BOLD, top=True)


def budapest(c, name):
    grad(c, 0, H, '#f6c6cf', '#e99aab'); c.paint()
    c.set_source_rgb(*rgb('#c4566e')); c.rectangle(70, 170, 260, 260); c.fill()
    c.set_source_rgb(*rgb('#f3e3d3'))
    for r in range(4):
        for k in range(5):
            c.rectangle(88 + k * 48, 190 + r * 56, 30, 36); c.fill()
    c.set_source_rgb(*rgb('#7b2d43')); c.move_to(60, 170); c.line_to(200, 110); c.line_to(340, 170); c.fill()
    c.set_source_rgb(*rgb('#a33b55')); c.rectangle(0, 430, W, H); c.fill()
    title(c, name, '#fff6ef', font='Crimson Text', size=50, weight=cairo.FONT_WEIGHT_BOLD)


def breaking(c, name):
    grad(c, 0, 420, '#f2c14e', '#f7e3a1'); c.paint()
    c.set_source_rgb(*rgb('#c98a3a')); c.move_to(0, 400); c.curve_to(120, 360, 260, 420, W, 380); c.line_to(W, H); c.line_to(0, H); c.fill()
    c.set_source_rgb(*rgb('#3a3126')); c.rectangle(110, 330, 180, 70); c.fill(); c.rectangle(250, 345, 60, 55); c.fill()
    c.set_source_rgb(*rgb('#f7e3a1')); c.rectangle(130, 345, 40, 22); c.fill(); c.rectangle(185, 345, 40, 22); c.fill()
    c.set_source_rgb(*rgb('#1d1812'))
    for x in (145, 270): c.arc(x, 402, 14, 0, 2 * math.pi); c.fill()
    c.set_source_rgb(*rgb('#2f6b3b')); c.rectangle(0, 470, W, 130); c.fill()
    title(c, name, '#f6f2e6', size=62)


def gladiator(c, name):
    grad(c, 0, H, '#7a3b12', '#e8a04c'); c.paint()
    c.set_source_rgb(*rgb('#4a2209'))
    for k in range(5):
        x = 20 + k * 76
        c.rectangle(x, 200, 60, 260); c.fill()
    c.set_source_rgb(*rgb('#e8a04c'))
    for k in range(5):
        x = 20 + k * 76
        c.arc(x + 30, 260, 22, math.pi, 0); c.rectangle(x + 8, 260, 44, 120); c.fill()
    c.set_source_rgb(*rgb('#2a1204')); c.rectangle(0, 460, W, H); c.fill()
    title(c, name, '#ffe3b8', size=64)


def prestige(c, name):
    grad(c, 0, H, '#081a1c', '#123a3c'); c.paint()
    c.set_source_rgb(*rgb('#050b0c')); c.rectangle(140, 210, 120, 150); c.fill(); c.save(); c.translate(200, 360); c.scale(1, .2); c.arc(0, 0, 110, 0, 2 * math.pi); c.restore(); c.fill()
    r = random.Random(5)
    for _ in range(90):
        a = r.random() * math.pi * 2; d = 30 + r.random() * 150
        c.set_source_rgba(.75, .95, 1, r.random()); c.arc(200 + math.cos(a) * d, 170 + math.sin(a) * d * .7, r.random() * 2.2 + .5, 0, 2 * math.pi); c.fill()
    title(c, name, '#d8f3f1', font='Crimson Text', size=64, weight=cairo.FONT_WEIGHT_BOLD)


def arrival(c, name):
    grad(c, 0, H, '#aab3b8', '#dfe4e2'); c.paint()
    c.set_source_rgb(*rgb('#3d4448')); c.save(); c.translate(200, 270); c.scale(.42, 1); c.arc(0, 0, 150, 0, 2 * math.pi); c.restore(); c.fill()
    c.set_source_rgba(.95, .96, .96, .55); c.rectangle(0, 300, W, 50); c.fill(); c.rectangle(0, 380, W, 40); c.fill()
    c.set_source_rgb(*rgb('#6e7a73')); c.move_to(0, 470); c.curve_to(140, 440, 260, 480, W, 450); c.line_to(W, H); c.line_to(0, H); c.fill()
    title(c, name, '#20262a', font='Fira Sans', size=60, weight=cairo.FONT_WEIGHT_BOLD)


def darkshow(c, name):
    grad(c, 0, H, '#0c0f0e', '#1d2622'); c.paint()
    c.set_source_rgb(*rgb('#2c3a33')); c.move_to(0, 120); c.line_to(W, 160); c.line_to(W, H); c.line_to(0, H); c.fill()
    g = cairo.RadialGradient(200, 300, 5, 200, 300, 110)
    g.add_color_stop_rgb(0, *rgb('#e9f1e6')); g.add_color_stop_rgb(.25, *rgb('#7e9a88')); g.add_color_stop_rgb(1, *rgb('#0c0f0e'))
    c.set_source(g); c.arc(200, 300, 90, math.pi, 0); c.line_to(290, 400); c.line_to(110, 400); c.fill()
    c.set_source_rgb(0, 0, 0); c.rectangle(194, 340, 12, 40); c.fill(); c.arc(200, 334, 7, 0, 2 * math.pi); c.fill()
    title(c, name, '#e2ece4', size=80)


def moonrise(c, name):
    grad(c, 0, H, '#f2c94c', '#e9a93b'); c.paint()
    c.set_source_rgb(*rgb('#2f6f6b')); c.move_to(0, 380); c.curve_to(120, 330, 280, 360, W, 340); c.line_to(W, H); c.line_to(0, H); c.fill()
    c.set_source_rgb(*rgb('#f6efe0')); c.rectangle(290, 210, 30, 140); c.fill(); c.set_source_rgb(*rgb('#c0392b')); c.rectangle(286, 200, 38, 16); c.fill(); c.rectangle(290, 260, 30, 14); c.fill()
    c.set_source_rgb(*rgb('#c56a1c')); c.move_to(90, 360); c.line_to(140, 300); c.line_to(190, 360); c.fill()
    c.set_source_rgb(*rgb('#fff7da')); c.arc(110, 130, 34, 0, 2 * math.pi); c.fill()
    title(c, name, '#3b2412', font='Crimson Text', size=56, weight=cairo.FONT_WEIGHT_BOLD)


def klaus(c, name):
    grad(c, 0, H, '#0f2a4a', '#3b6a8f'); c.paint(); stars(c, 80, 9, 300)
    c.set_source_rgb(*rgb('#eef4f8')); c.move_to(0, 400); c.curve_to(150, 360, 260, 420, W, 380); c.line_to(W, H); c.line_to(0, H); c.fill()
    c.set_source_rgb(*rgb('#c0392b')); c.rectangle(140, 230, 120, 80); c.fill()
    c.set_source_rgb(*rgb('#f5e6c8')); c.move_to(140, 230); c.line_to(200, 275); c.line_to(260, 230); c.set_line_width(5); c.stroke()
    r = random.Random(3)
    for _ in range(70):
        c.set_source_rgba(1, 1, 1, .8); c.arc(r.random() * W, r.random() * H, r.random() * 2.5 + .8, 0, 2 * math.pi); c.fill()
    title(c, name, '#b3261e', size=78)


def homealone(c, name):
    grad(c, 0, H, '#0b1530', '#23365e'); c.paint(); stars(c, 50, 4, 250)
    c.set_source_rgb(*rgb('#7a2318')); c.rectangle(80, 230, 240, 190); c.fill()
    c.set_source_rgb(*rgb('#3b0f0a')); c.move_to(60, 235); c.line_to(200, 150); c.line_to(340, 235); c.fill()
    c.set_source_rgb(*rgb('#ffd56b'))
    for x, y in ((110, 270), (250, 270), (110, 340), (250, 340)): c.rectangle(x, y, 40, 40); c.fill()
    c.set_source_rgb(*rgb('#eef4f8')); c.rectangle(0, 420, W, H); c.fill()
    title(c, name, '#c0392b', size=58)


def lotr(c, name):
    grad(c, 0, H, '#f0e2b6', '#9fb57a'); c.paint()
    c.set_source_rgb(*rgb('#5f7f3f')); c.move_to(0, 380); c.curve_to(100, 300, 220, 400, W, 320); c.line_to(W, H); c.line_to(0, H); c.fill()
    c.set_source_rgb(*rgb('#3f5a2a')); c.move_to(0, 450); c.curve_to(150, 400, 260, 470, W, 420); c.line_to(W, H); c.line_to(0, H); c.fill()
    c.set_line_width(14); c.set_source_rgb(*rgb('#c99a2e')); c.arc(200, 190, 62, 0, 2 * math.pi); c.stroke()
    c.set_line_width(4); c.set_source_rgb(*rgb('#ffe9a6')); c.arc(200, 190, 66, 3.6, 5.2); c.stroke()
    c.set_source_rgb(*rgb('#23331a')); c.rectangle(0, 470, W, H); c.fill()
    title(c, name, '#f3e7c4', font='Crimson Text', size=36, weight=cairo.FONT_WEIGHT_BOLD)


DRAW = {
    'Interstellar': interstellar, 'Stranger Things': stranger, 'The Grand Budapest Hotel': budapest, 'Grand Budapest Hotel': budapest,
    'Breaking Bad': breaking, 'Gladiator': gladiator, 'Il gladiatore': gladiator, 'The Prestige': prestige, 'Arrival': arrival,
    'Dark': darkshow, 'Moonrise Kingdom': moonrise, 'Klaus': klaus, 'Home Alone': homealone, "Mamma, ho perso l'aereo": homealone,
    'The Lord of the Rings: The Fellowship of the Ring': lotr, "Il Signore degli Anelli - La compagnia dell'anello": lotr,
}

for name, fn in DRAW.items():
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    c = cairo.Context(s)
    fn(c, name)
    s.write_to_png(f'{OUT}/{gid(name)}.png')

# Wide backdrop for the picture at the top (first pick: The Prestige): a stage with a spotlight
s = cairo.ImageSurface(cairo.FORMAT_RGB24, 1280, 720); c = cairo.Context(s)
grad(c, 0, 720, '#0a1416', '#16302f'); c.paint()
for i in range(14):
    x = i * 92
    g = cairo.LinearGradient(x, 0, x + 92, 0)
    g.add_color_stop_rgb(0, *rgb('#4a0f17')); g.add_color_stop_rgb(.5, *rgb('#8e1d2a')); g.add_color_stop_rgb(1, *rgb('#4a0f17'))
    c.set_source(g); c.rectangle(x, 0, 92, 120 if 3 < i < 10 else 720); c.fill()
g = cairo.RadialGradient(640, 560, 10, 640, 560, 330)
g.add_color_stop_rgba(0, 1, .95, .8, .85); g.add_color_stop_rgba(1, 1, .95, .8, 0)
c.set_source(g); c.move_to(560, 120); c.line_to(720, 120); c.line_to(900, 640); c.line_to(380, 640); c.fill()
c.set_source_rgb(*rgb('#2a1a10')); c.rectangle(0, 620, 1280, 100); c.fill()
c.set_source_rgb(*rgb('#050505')); c.rectangle(615, 470, 50, 70); c.fill(); c.save(); c.translate(640, 540); c.scale(1, .2); c.arc(0, 0, 50, 0, 2 * math.pi); c.restore(); c.fill()
s.write_to_png(f'{OUT}/{gid("The Prestige")}-b.png')
print(len(os.listdir(OUT)))
