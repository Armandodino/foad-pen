import math, random
from svglib import *

import os
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "schemas") + os.sep


# ---------------------------------------------------------------- 9. Coupe géologique
def coupe_geologique():
    random.seed(9)
    s = Svg("Coupe géologique avec faille", bg="#E3F2FD")
    s.title_bar("Coupe géologique — couches et faille normale")
    topo = lambda x: 170 + 40 * math.sin(x / 120.0) + 25 * math.sin(x / 47.0 + 1)
    # limites de couches (pendage vers le NE = vers la droite)
    bounds = [lambda x, k=k: 150 + 90 * k + 0.16 * x for k in range(4)]
    names = [("Grès", "#F6D776"), ("Argiles", "#B0BEC5"), ("Calcaires", "#ECEFF1"), ("Socle granitique", "#F8BBD0")]
    # faille : de (430, 520) à (360, 150)
    fx = lambda y: 360 + (y - 150) * (70.0 / 370.0)
    a, b = 370.0, -70.0   # normale de la droite (x - fx(y)) -> a*x + b*y <= c pour la gauche
    c = a * 360 + b * 150
    throw = 55
    xs = list(range(0, 801, 5))
    polys = []
    for block in ("G", "D"):
        off = 0 if block == "G" else throw
        for i, (nm, col) in enumerate(names):
            top = [(x, topo(x) if i == 0 else max(topo(x), bounds[i](x) + off)) for x in xs]
            if i + 1 < len(bounds):
                bot = [(x, max(topo(x), bounds[i + 1](x) + off)) for x in xs]
            else:
                bot = [(x, 560) for x in xs]
            poly = top + bot[::-1]
            if block == "G":
                poly = clip_halfplane(poly, a, b, c)
            else:
                poly = clip_halfplane(poly, -a, -b, -c)
            if len(poly) > 2:
                polys.append((poly, i))
                s.polygon(poly, fill=col)
    # textures
    for poly, i in polys:
        xs_ = [p[0] for p in poly]; ys_ = [p[1] for p in poly]
        x0, x1, y0, y1 = min(xs_), max(xs_), min(ys_), max(ys_)
        if i == 0:
            for _ in range(160):
                x, y = random.uniform(x0, x1), random.uniform(y0, y1)
                if inside((x, y), poly):
                    s.circle(x, y, 1.4, fill="#A1887F")
        elif i == 1:
            for y in range(int(y0) + 6, int(y1), 10):
                for x in range(int(x0), int(x1), 24):
                    xx = x + (y % 20)
                    if inside((xx, y), poly) and inside((xx + 12, y + 2), poly):
                        s.line(xx, y, xx + 12, y + 2, stroke="#78909C", sw=1.2)
        elif i == 2:
            for row, y in enumerate(range(int(y0) + 4, int(y1), 16)):
                for x in range(int(x0), int(x1), 32):
                    xx = x + (16 if row % 2 else 0)
                    if inside((xx, y), poly) and inside((xx + 30, y + 14), poly):
                        s.rect(xx, y, 30, 14, fill="none", stroke="#90A4AE", sw=1)
        else:
            for y in range(int(y0) + 10, int(y1), 22):
                for x in range(int(x0), int(x1), 26):
                    xx = x + (13 if (y // 22) % 2 else 0)
                    if inside((xx, y), poly):
                        s.line(xx - 4, y, xx + 4, y, stroke="#AD1457", sw=1.5)
                        s.line(xx, y - 4, xx, y + 4, stroke="#AD1457", sw=1.5)
    # topographie
    s.polyline([(x, topo(x)) for x in xs], stroke="#558B2F", sw=4)
    # faille
    yf = 150
    while yf < 540 and yf < topo(fx(yf)) - 25: yf += 2
    s.line(fx(yf), yf, fx(540), 540, stroke=RED, sw=4)
    s.arrow(fx(300) - 22, 270, fx(300) - 22, 230, color=RED, sw=3)
    s.arrow(fx(300) + 22, 300, fx(300) + 22, 340, color=RED, sw=3)
    s.text(fx(470) + 16, 470, "Faille normale", size=15, weight="bold", fill=RED)
    # orientation
    s.text(30, 100, "SO", size=17, weight="bold")
    s.text(770, 100, "NE", size=17, weight="bold", anchor="end")
    s.line(80, 95, 720, 95, stroke=INK, sw=1.5, dash="2 4")
    # pendage
    x0, y0 = 600, bounds[1](600) + throw
    s.line(x0 - 90, y0, x0, y0, stroke=INK, sw=1.5, dash="5 4")
    s.path("M %s %s A 60 60 0 0 1 %s %s" % (f(x0 - 60), f(y0), f(x0 - 60 * math.cos(math.atan(0.16))), f(y0 - 60 * math.sin(math.atan(0.16)))), stroke=INK, sw=1.5)
    s.text(x0 - 150, y0 - 6, "pendage ≈ 9°", size=13, weight="bold")
    s.legend(14, 400, [("box", names[0][1], "Grès"), ("box", names[1][1], "Argiles"),
                       ("box", names[2][1], "Calcaires"), ("box", names[3][1], "Socle granitique")], w=170)
    s.line(640, 540, 760, 540, stroke=INK, sw=3, cap="butt")
    s.text(640, 530, "0", size=12, anchor="middle"); s.text(760, 530, "500 m", size=12, anchor="middle")
    s.save(OUT + "09_coupe_geologique.svg")


# ---------------------------------------------------------------- 10. Repère orthonormé
def repere():
    s = Svg("Repère gradué")
    X0, Y0 = 80, 500
    step = 44
    for i in range(0, 15):
        s.line(X0 + i * step, Y0, X0 + i * step, Y0 - 10 * step, stroke="#E3F2FD" if i % 2 else "#BBDEFB", sw=1)
    for j in range(0, 11):
        s.line(X0, Y0 - j * step, X0 + 14 * step, Y0 - j * step, stroke="#E3F2FD" if j % 2 else "#BBDEFB", sw=1)
    frame(s, X0, Y0, X0 + 14 * step, Y0 - 10 * step, [(X0 + i * step, str(i)) for i in range(1, 15)],
          [(Y0 - j * step, str(j)) for j in range(1, 11)], "x", "y", grid=False)
    s.text(X0 - 12, Y0 + 20, "O", size=15, weight="bold", anchor="end")
    s.save(OUT + "10_repere.svg")


# ---------------------------------------------------------------- 11. Courbe de tarage
def tarage():
    random.seed(11)
    s = Svg("Courbe de tarage")
    s.title_bar("Courbe de tarage d'une station hydrométrique")
    X0, Y0, X1, Ytop = 90, 480, 720, 110
    sx = (X1 - X0) / 3.0
    sy = (Y0 - Ytop) / 200.0
    frame(s, X0, Y0, X1, Ytop, [(X0 + h * sx, ("%.1f" % h).replace(".", ",")) for h in [0.5 * k for k in range(1, 7)]],
          [(Y0 - q * sy, str(q)) for q in range(40, 201, 40)], "Hauteur H (m)", "Débit Q (m³/s)")
    a, H0, b = 40.0, 0.3, 1.6
    Q = lambda h: a * (h - H0) ** b if h > H0 else 0
    pts = [(X0 + h * sx, Y0 - Q(h) * sy) for h in [H0 + 0.02 * k for k in range(0, 136)]]
    s.polyline(pts, stroke=DBLUE, sw=4)
    for h in [0.45, 0.6, 0.8, 1.0, 1.15, 1.4, 1.6, 1.85, 2.1, 2.35, 2.6, 2.8]:
        q = Q(h) * random.uniform(0.9, 1.1)
        s.circle(X0 + h * sx, Y0 - q * sy, 6, fill="#FFFFFF", stroke=RED, sw=2.5)
    s.line(X0 + H0 * sx, Y0, X0 + H0 * sx, Y0 - 30, stroke="#6A1B9A", sw=2)
    s.text(X0 + H0 * sx + 6, Y0 - 34, "H₀ (débit nul)", size=13, fill="#6A1B9A", weight="bold")
    s.rect(120, 130, 330, 70, fill="#FFFFFF", stroke="#B0BEC5", sw=1, rx=8)
    s.text(140, 160, "Q = a · (H − H₀)ᵇ", size=20, weight="bold", fill=DBLUE)
    s.text(140, 184, "ajustée sur les jaugeages (points)", size=13, fill="#455A64")
    s.legend(520, 380, [("line", DBLUE, "Courbe de tarage"), ("dot", RED, "Jaugeage")], w=190)
    s.save(OUT + "11_courbe_tarage.svg")


# ---------------------------------------------------------------- 12. Bilan hydrologique
def bilan():
    s = Svg("Bilan hydrologique", bg="#E3F2FD")
    s.title_bar("Bilan hydrologique d'un bassin versant")
    # sol
    ground = [(0, 300), (120, 260), (260, 285), (420, 310), (600, 335), (800, 345)]
    gp = sample_smooth(ground, steps=12)
    s.polygon(gp + [(800, 560), (0, 560)], fill="#A1887F")
    s.polygon([(0, 420), (800, 450), (800, 500), (0, 470)], fill="#90CAF9")
    s.path(smooth(ground), stroke="#558B2F", sw=7)
    # nuage + pluie
    for dx, dy, r in [(-50, 8, 30), (-15, -10, 40), (30, 0, 34), (64, 12, 24), (8, 16, 30)]:
        s.circle(220 + dx, 105 + dy, r, fill="#FFFFFF")
    for i in range(8):
        x = 170 + i * 15
        s.line(x, 150, x - 10, 185, stroke=BLUE, sw=2)
    s.arrow(220, 190, 220, 255, color=DBLUE, sw=5, head=18)
    s.text(250, 222, "P  précipitations", size=18, weight="bold", fill=DBLUE)
    # ETR
    for x in (470, 510, 550):
        s.curve_arrow([(x, 300), (x - 8, 260), (x + 8, 220), (x, 170)], color="#2E7D32", sw=3)
    s.text(580, 200, "ETR", size=20, weight="bold", fill="#2E7D32")
    s.text(580, 222, "évapotranspiration réelle", size=13, fill="#2E7D32")
    # ruissellement
    s.curve_arrow([(130, 248), (300, 270), (480, 300), (700, 330)], color=DBLUE, sw=5, head=18)
    s.text(600, 300, "R  ruissellement", size=17, weight="bold", fill=DBLUE)
    s.text(712, 380, "→ Q à l'exutoire", size=14, weight="bold", fill="#FFFFFF", anchor="middle") if False else None
    # infiltration
    for x in (300, 360):
        s.arrow(x, 300, x, 410, color="#FFFFFF", sw=4, head=16)
    s.text(380, 372, "I  infiltration", size=17, weight="bold", fill="#FFFFFF")
    s.text(40, 452, "ΔS  variation des réserves (sol, nappes, lacs)", size=16, weight="bold", fill=DBLUE)
    s.rect(150, 500, 500, 46, fill="#FFFFFF", stroke="#1565C0", sw=2, rx=10)
    s.text(400, 532, "P = ETR + R + I + ΔS", size=24, weight="bold", fill=DBLUE, anchor="middle")
    s.save(OUT + "12_bilan_hydrologique.svg")


# ---------------------------------------------------------------- 13. Profil topographique
def profil_topo():
    s = Svg("Profil topographique")
    s.title_bar("Courbes de niveau et profil topographique A–B")
    # carte (haut)
    s.rect(80, 70, 640, 230, fill="#F1F8E9", stroke="#B0BEC5", sw=1)
    levels = [(100, 300, 185, 190, 100), (200, 318, 182, 148, 80), (300, 336, 180, 108, 60), (400, 352, 178, 68, 42), (500, 362, 176, 30, 20)]
    for alt, cx, cy, rx, ry in levels:
        s.ellipse(cx, cy, rx, ry, stroke="#8D6E63", sw=2)
        s.text(cx + 0.35 * rx, cy - ry + 13, str(alt), size=12, fill="#6D4C41", anchor="middle")
    s.ellipse(600, 230, 70, 38, stroke="#8D6E63", sw=2)
    s.text(600, 224, "100", size=12, fill="#6D4C41", anchor="middle")
    s.ellipse(600, 230, 32, 16, stroke="#8D6E63", sw=2)
    s.text(600, 235, "200", size=11, fill="#6D4C41", anchor="middle")
    yl = 190
    s.line(100, yl, 700, yl, stroke=RED, sw=3)
    s.text(92, yl + 5, "A", size=18, weight="bold", fill=RED, anchor="end")
    s.text(708, yl + 5, "B", size=18, weight="bold", fill=RED)
    # intersections
    inter = []
    for alt, cx, cy, rx, ry in levels:
        t = 1 - ((yl - cy) / ry) ** 2
        if t > 0:
            dx = rx * math.sqrt(t)
            inter += [(cx - dx, alt), (cx + dx, alt)]
    for alt, cx, cy, rx, ry in [(100, 600, 230, 70, 38), (200, 600, 230, 32, 16)]:
        t = 1 - ((yl - cy) / ry) ** 2
        if t > 0:
            dx = rx * math.sqrt(t)
            inter += [(cx - dx, alt), (cx + dx, alt)]
    inter.sort()
    # profil (bas)
    X0, Y0, Ytop = 100, 520, 330
    sy = (Y0 - Ytop) / 600.0
    for a in range(0, 601, 100):
        y = Y0 - a * sy
        s.line(X0, y, 700, y, stroke="#ECEFF1", sw=1)
        s.text(X0 - 8, y + 4, str(a), size=12, anchor="end", fill="#455A64")
    s.line(X0, Y0, 700, Y0, stroke=INK, sw=2)
    s.line(X0, Y0, X0, Ytop - 10, stroke=INK, sw=2)
    s.text(X0 - 4, Ytop - 16, "Altitude (m)", size=13, weight="bold")
    for x, a in inter:
        s.line(x, yl, x, Y0 - a * sy, stroke="#90A4AE", sw=1, dash="4 4")
        s.circle(x, Y0 - a * sy, 4, fill=RED)
    prof = [(100, 60)] + [(x, a) for x, a in inter if x < 560] + [(368, 540)]
    prof = sorted(prof)
    peak_i = [x for x, a in prof].index(368)
    pts = [(100, 60)] + inter
    pts.append((368, 540))
    pts.append((700, 50))
    pts = sorted(pts)
    pp = [(x, Y0 - a * sy) for x, a in pts]
    s.path(smooth(pp, t=0.25), stroke="#5D4037", sw=3.5)
    s.text(92, Y0 + 20, "A", size=16, weight="bold", fill=RED, anchor="end")
    s.text(708, Y0 + 20, "B", size=16, weight="bold", fill=RED)
    s.text(400, 550, "On reporte chaque intersection A–B / courbe de niveau à son altitude", size=13, anchor="middle", fill="#455A64")
    s.save(OUT + "13_profil_topographique.svg")


if __name__ == "__main__":
    coupe_geologique(); repere(); tarage(); bilan(); profil_topo()
