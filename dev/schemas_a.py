import math, random
from svglib import *

import os
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "schemas") + os.sep


# ---------------------------------------------------------------- 1. Bassin versant
def bassin_versant():
    s = Svg("Bassin versant (vue en plan)")
    s.title_bar("Bassin versant — vue en plan", "Toute l'eau tombée dans le périmètre converge vers l'exutoire")
    B = [(400, 492), (335, 468), (262, 425), (214, 352), (198, 270), (222, 190), (285, 130), (375, 100),
         (465, 106), (548, 140), (603, 205), (618, 285), (592, 365), (532, 430), (462, 474)]
    poly = sample_smooth(B, closed=True, steps=16)
    s.path(smooth(B, closed=True), fill="#EEF6EA")
    # courbes de niveau (avec V pointant vers l'amont au passage des cours d'eau)
    levels = [(440, "300 m"), (375, "400 m"), (305, "500 m"), (238, "600 m"), (172, "700 m")]
    for yb, lab in levels:
        pts = []
        for i in range(0, 241):
            x = 160 + i * 2.2
            y = yb + 18 * math.sin((x - 160) / 95.0)
            y -= 34 * math.exp(-((x - 412) / 26.0) ** 2)          # vallée principale
            y -= 16 * math.exp(-((x - 300) / 22.0) ** 2) if yb < 330 else 0
            y -= 16 * math.exp(-((x - 520) / 22.0) ** 2) if yb < 330 else 0
            pts.append((x, y))
        run = []
        for p in pts:
            if inside(p, poly):
                run.append(p)
            elif run:
                if len(run) > 3:
                    s.polyline(run, stroke="#A1887F", sw=1.6)
                run = []
        if len(run) > 3:
            s.polyline(run, stroke="#A1887F", sw=1.6)
        lx = 255 if yb > 300 else 300
        ly = yb + 18 * math.sin((lx - 160) / 95.0) - 4
        if inside((lx, ly + 4), poly):
            s.text(lx, ly, lab, size=12, fill="#6D4C41", anchor="middle")
    # réseau hydrographique
    main = [(432, 128), (424, 172), (442, 220), (416, 268), (428, 318), (404, 368), (413, 424), (400, 492)]
    s.path(smooth(main), stroke=RIVER, sw=5)
    tribs = [
        [(262, 205), (300, 238), (338, 268), (380, 286), (420, 296)],
        [(568, 190), (540, 236), (498, 276), (452, 302), (424, 318)],
        [(238, 355), (290, 370), (340, 384), (382, 392), (408, 398)],
        [(582, 332), (536, 366), (482, 398), (440, 414), (411, 420)],
    ]
    for t in tribs:
        s.path(smooth(t), stroke=BLUE, sw=3)
    small = [[(300, 150), (305, 190), (318, 252)], [(355, 140), (338, 200), (330, 262)],
             [(510, 140), (522, 195), (530, 246)], [(250, 290), (282, 332), (322, 380)],
             [(560, 280), (540, 330), (520, 376)]]
    for t in small:
        s.path(smooth(t), stroke="#64B5F6", sw=2)
    # ligne de partage des eaux
    s.path(smooth(B, closed=True), stroke=RED, sw=3.5, dash="12 7")
    # sommets
    for (x, y, alt) in [(375, 100, "812 m"), (548, 140, "765 m"), (222, 190, "694 m")]:
        s.polygon([(x, y - 9), (x - 8, y + 5), (x + 8, y + 5)], fill="#5D4037")
        s.text(x - 12 if x < 300 else x, y - 14, alt, size=12, anchor="middle", fill="#5D4037", weight="bold")
    # exutoire
    s.circle(400, 492, 9, fill="#FFFFFF", stroke=RIVER, sw=4)
    s.text(418, 520, "Exutoire", size=16, weight="bold", fill=RIVER)
    # étiquettes
    s.text(436, 124, "Source", size=14, fill=RIVER, style="italic")
    s.line(620, 250, 680, 230, stroke=RED, sw=1.5)
    s.text(684, 226, "Ligne de partage", size=14, fill=RED, weight="bold")
    s.text(684, 244, "des eaux", size=14, fill=RED, weight="bold")
    s.line(431, 345, 680, 330, stroke=RIVER, sw=1.2)
    s.text(684, 326, "Cours d'eau", size=14, fill=RIVER)
    s.text(684, 344, "principal", size=14, fill=RIVER)
    s.line(560, 360, 680, 400, stroke=BLUE, sw=1.2)
    s.text(684, 405, "Affluent", size=14, fill=BLUE)
    s.text(540, 300, "Bassin", size=17, weight="bold", fill="#2E7D32", anchor="middle")
    s.text(540, 320, "versant", size=17, weight="bold", fill="#2E7D32", anchor="middle")
    # nord + échelle
    s.polygon([(740, 72), (728, 108), (740, 100), (752, 108)], fill=INK)
    s.text(740, 66, "N", size=16, weight="bold", anchor="middle")
    s.line(650, 530, 770, 530, stroke=INK, sw=3, cap="butt")
    s.rect(650, 524, 60, 6, fill=INK)
    for x, l in [(650, "0"), (710, "0,5"), (770, "1 km")]:
        s.text(x, 518, l, size=12, anchor="middle")
    s.legend(18, 412, [("dash", RED, "Ligne de partage des eaux"), ("line", RIVER, "Cours d'eau"),
                       ("thin", "#A1887F", "Courbe de niveau"), ("dot", RIVER, "Exutoire")], w=210)
    s.save(OUT + "01_bassin_versant.svg")


# ---------------------------------------------------------------- 2. Cycle de l'eau
def cycle_eau():
    s = Svg("Le cycle de l'eau", bg="#E3F2FD")
    s.title_bar("Le cycle de l'eau")
    # soleil
    s.circle(720, 80, 30, fill="#FFCA28")
    for k in range(12):
        a = k * math.pi / 6
        s.line(720 + 38 * math.cos(a), 80 + 38 * math.sin(a), 720 + 50 * math.cos(a), 80 + 50 * math.sin(a), stroke="#FFB300", sw=3)
    # mer
    s.rect(560, 330, 240, 230, fill="#64B5F6")
    for y in (350, 372):
        s.path("M 575 %d Q 590 %d 605 %d T 635 %d T 665 %d T 695 %d T 725 %d T 755 %d T 785 %d" % (y, y - 7, y, y, y, y, y, y, y),
               stroke="#E3F2FD", sw=2)
    # terrain (sol)
    ground = [(0, 220), (60, 150), (120, 95), (175, 150), (240, 240), (330, 300), (450, 318), (560, 332)]
    gpts = sample_smooth(ground, steps=12)
    s.polygon(gpts + [(560, 560), (0, 560)], fill="#A1887F")
    s.path(smooth(ground), stroke="#558B2F", sw=8)
    s.polygon([(78, 128), (120, 95), (150, 122), (132, 118), (118, 128), (100, 120)], fill="#FFFFFF")  # neige
    # nappe et roche
    s.polygon([(0, 455), (560, 470), (560, 520), (0, 505)], fill="#90CAF9")
    s.polygon([(0, 505), (560, 520), (560, 560), (0, 560)], fill="#6D4C41")
    # rivière
    s.path(smooth([(150, 132), (200, 205), (260, 262), (360, 305), (470, 322), (562, 334)]), stroke=RIVER, sw=5)
    # arbre
    s.rect(436, 262, 10, 50, fill="#5D4037")
    s.circle(441, 248, 26, fill="#43A047")
    s.circle(424, 262, 16, fill="#388E3C")
    s.circle(458, 262, 16, fill="#388E3C")
    # nuages
    for cx, cy, k in [(300, 105, 1.0), (560, 140, 0.8)]:
        for dx, dy, r in [(-38, 8, 24), (-10, -8, 32), (24, 0, 28), (52, 10, 20), (8, 14, 26)]:
            s.circle(cx + dx * k, cy + dy * k, r * k, fill="#FFFFFF", stroke="#B0BEC5", sw=1)
        for dx, dy, r in [(-38, 8, 23), (-10, -8, 31), (24, 0, 27), (52, 10, 19), (8, 14, 25)]:
            s.circle(cx + dx * k, cy + dy * k, r * k, fill="#FFFFFF")
    # pluie
    for i in range(9):
        x = 250 + i * 12
        s.line(x, 140, x - 14, 185, stroke="#1E88E5", sw=2)
        s.line(x - 4, 195, x - 16, 232, stroke="#1E88E5", sw=2)
    # flèches
    for x in (620, 670, 720):
        s.curve_arrow([(x, 320), (x - 8, 280), (x + 6, 240), (x - 6, 200)], color=DBLUE, sw=2.5)
    s.text(672, 196, "Évaporation", size=16, weight="bold", fill=DBLUE, anchor="middle")
    s.curve_arrow([(530, 150), (470, 120), (380, 110)], color="#546E7A", sw=2.5, dash="7 5")
    s.text(405, 72, "Condensation", size=16, weight="bold", fill="#37474F")
    s.rect(244, 170, 124, 24, fill="#FFFFFF", rx=6, fill_opacity="0.9")
    s.text(306, 188, "Précipitations", size=16, weight="bold", fill=DBLUE, anchor="middle")
    s.curve_arrow([(441, 214), (433, 190), (447, 168), (440, 150)], color="#2E7D32", sw=2.5)
    s.text(462, 196, "Évapotranspiration", size=15, weight="bold", fill="#2E7D32")
    s.curve_arrow([(205, 236), (255, 280), (320, 300)], color=DBLUE, sw=3)
    s.text(60, 330, "Ruissellement", size=16, weight="bold", fill="#FFFFFF")
    for x in (300, 350):
        s.arrow(x, 330, x, 440, color="#0277BD", sw=3)
    s.text(365, 400, "Infiltration", size=16, weight="bold", fill="#FFFFFF")
    s.arrow(150, 485, 540, 494, color=DBLUE, sw=3)
    s.text(70, 480, "Nappe", size=14, weight="bold", fill=DBLUE)
    s.text(200, 545, "Écoulement souterrain", size=16, weight="bold", fill="#FFFFFF")
    s.text(640, 470, "Océan / mer", size=17, weight="bold", fill="#FFFFFF")
    s.text(108, 84, "Neige, glace", size=13, fill="#37474F", anchor="middle")
    s.save(OUT + "02_cycle_eau.svg")


# ---------------------------------------------------------------- 3. Hydrogramme de crue
def hydrogramme():
    s = Svg("Hydrogramme de crue")
    s.title_bar("Hydrogramme de crue et hyétogramme")
    X0, Y0, X1, Ytop = 90, 470, 740, 185
    frame(s, X0, Y0, X1, Ytop, [(X0 + i * 65, str(i * 2)) for i in range(1, 10)],
          [(Y0 - i * 52, str(i * 20)) for i in range(1, 6)], "t (h)", "Q (m³/s)", grid=True)
    # hyétogramme inversé en haut
    s.line(X0, 96, X1, 96, stroke="#90A4AE", sw=1.5)
    bars = [(160, 16), (182, 36), (204, 52), (226, 30), (248, 14)]
    for x, h in bars:
        s.rect(x, 96, 22, h, fill="#64B5F6", stroke="#1E88E5", sw=1)
        s.rect(x, 96, 22, h * 0.55, fill="#1565C0")
    s.text(X1, 90, "P (mm/h)", size=14, anchor="end", weight="bold", fill=RIVER)
    s.text(280, 112, "Pluie nette", size=13, fill=RIVER, weight="bold")
    s.text(280, 128, "(foncé) / pluie brute", size=12, fill="#1E88E5")
    # courbe
    Q = [(X0, 420), (160, 419), (205, 417), (225, 400), (250, 340), (300, 228), (330, 205), (360, 222), (420, 300),
         (480, 360), (540, 396), (620, 414), (700, 422), (X1, 424)]
    s.path(smooth(Q) + " L 740 470 L 90 470 Z", fill="#E3F2FD")
    sep = [(205, 416), (560, 404)]
    qpts = sample_smooth(Q, steps=20)
    above = [p for p in qpts if 205 <= p[0] <= 560]
    s.polygon(above + [(560, 404), (205, 416)], fill="#BBDEFB")
    s.line(205, 416, 560, 404, stroke=DBLUE, sw=2, dash="8 6")
    s.path(smooth(Q), stroke=DBLUE, sw=4)
    # pointe
    s.line(X0, 205, 330, 205, stroke=RED, sw=1.5, dash="6 5")
    s.line(330, 205, 330, Y0, stroke=RED, sw=1.5, dash="6 5")
    s.circle(330, 205, 6, fill=RED)
    s.text(342, 196, "Qp : débit de pointe", size=15, weight="bold", fill=RED)
    s.line(215, 96, 215, Y0, stroke="#78909C", sw=1.2, dash="4 4")
    s.text(222, 166, "centre de l'averse", size=11, fill="#546E7A")
    
    # étiquettes
    s.text(306, 300, "Ruissellement", size=14, weight="bold", fill=DBLUE)
    s.text(316, 318, "direct", size=14, weight="bold", fill=DBLUE)
    s.text(320, 448, "Écoulement de base", size=14, weight="bold", fill="#546E7A")
    s.line(270, 290, 236, 300, stroke=INK, sw=1)
    s.text(118, 270, "Courbe de montée", size=13, fill=INK)
    s.text(118, 286, "(concentration)", size=13, fill=INK)
    s.line(445, 330, 480, 300, stroke=INK, sw=1)
    s.text(484, 296, "Courbe de décrue", size=13, fill=INK)
    s.line(640, 416, 650, 376, stroke=INK, sw=1)
    s.text(612, 370, "Tarissement", size=13, fill=INK)
    # cotes de temps
    s.dim_arrow(205, 330, 512, "tm : temps de montée", color="#6A1B9A", size=13)
    s.dim_arrow(205, 560, 545, "tb : temps de base", color="#00695C", size=13)
    s.dim_arrow(215, 330, 238, "tr", color="#E65100", size=13)
    s.text(150, 226, "tr : temps de réponse", size=12, fill="#E65100") if False else None
    s.line(560, 404, 560, 545, stroke="#00695C", sw=1, dash="4 4")
    s.save(OUT + "03_hydrogramme_crue.svg")


# ---------------------------------------------------------------- 4. Aquifères libre et captif
def aquiferes():
    random.seed(4)
    s = Svg("Aquifères libre et captif (coupe)", bg="#E3F2FD")
    s.title_bar("Aquifères libre et captif — coupe")
    S = [(0, 172), (90, 152), (190, 196), (300, 250), (420, 280), (560, 298), (700, 310), (800, 315)]
    L1 = [(178, 190), (300, 266), (450, 322), (600, 362), (800, 392)]   # toit des argiles
    L2 = [(178, 190), (300, 306), (450, 366), (600, 410), (800, 446)]   # mur des argiles = toit captif
    L3 = [(0, 300), (178, 318), (300, 376), (450, 432), (600, 474), (800, 512)]
    sp = sample_smooth(S, steps=20)
    def yat(curve, x):
        pts = sample_smooth(curve, steps=30)
        for (xa, ya), (xb, yb) in zip(pts, pts[1:]):
            if xa <= x <= xb:
                return ya + (yb - ya) * (x - xa) / (xb - xa or 1)
        return pts[-1][1] if x > pts[-1][0] else pts[0][1]
    xs = list(range(0, 801, 8))
    sub = [(x, yat(L3, x)) for x in xs] + [(800, 560), (0, 560)]
    s.polygon(sub, fill="#8D6E63")
    capt = [(x, yat(S, x) if x < 178 else yat(L2, x)) for x in xs] + [(x, yat(L3, x)) for x in reversed(xs)]
    s.polygon(capt, fill="#FFE0B2")
    xs2 = [x for x in xs if x >= 178] + [800]
    clay = [(x, yat(L1, x)) for x in xs2] + [(x, yat(L2, x)) for x in reversed(xs2)]
    s.polygon(clay, fill="#B0BEC5")
    xs3 = [x for x in xs if x >= 178]
    sand = [(x, yat(S, x)) for x in xs3] + [(x, yat(L1, x)) for x in reversed(xs3)]
    s.polygon(sand, fill="#FFF59D")
    WT = [(300, 266), (450, 297), (600, 320), (700, 330), (800, 337)]
    xs4 = [x for x in xs if x >= 300]
    sat = [(x, max(yat(WT, x), yat(S, x) + 2)) for x in xs4] + [(x, yat(L1, x)) for x in reversed(xs4)]
    s.polygon(sat, fill="#81D4FA", fill_opacity="0.85")
    # textures
    for i in range(420):
        x, y = random.uniform(4, 796), random.uniform(150, 556)
        if inside((x, y), capt) and not inside((x, y), clay):
            s.circle(x, y, random.uniform(2.2, 4), fill="none", stroke="#A1887F", sw=1)
    for i in range(260):
        x, y = random.uniform(180, 796), random.uniform(190, 400)
        if inside((x, y), sand):
            s.circle(x, y, 1.3, fill="#8D6E63")
    for y in range(200, 440, 9):
        for x in range(190, 800, 26):
            xx = x + (y % 18)
            if inside((xx, y), clay) and inside((xx + 12, y), clay):
                s.line(xx, y, xx + 12, y, stroke="#78909C", sw=1.2)
    s.path(smooth(S), stroke="#558B2F", sw=5)
    s.path(smooth(WT), stroke=BLUE, sw=2.5, dash="10 6")
    # surface piézométrique captive
    s.line(60, 150, 800, 226, stroke=DBLUE, sw=2.5, dash="4 5")
    # pluie sur la zone de recharge
    for i in range(7):
        x = 40 + i * 20
        s.line(x, 78, x - 10, 108, stroke=BLUE, sw=2)
    s.arrow(80, 175, 80, 235, color=DBLUE, sw=3)
    s.arrow(130, 178, 130, 240, color=DBLUE, sw=3)
    # puits ordinaire
    yS = yat(S, 520); yW = yat(WT, 520)
    s.rect(512, yS - 30, 16, yW - yS + 50, fill="#ECEFF1", stroke="#455A64", sw=2)
    s.rect(514, yW, 12, 18, fill=BLUE)
    s.text(520, yS - 38, "Puits", size=14, anchor="middle", weight="bold")
    # puits artésien jaillissant
    yS2 = yat(S, 700); yC = yat(L2, 700) + 18
    s.rect(693, yS2 - 26, 14, yC - yS2 + 26, fill="#ECEFF1", stroke="#455A64", sw=2)
    s.rect(695, yS2 - 24, 10, yC - yS2 + 22, fill=BLUE)
    for dx in (-20, 0, 20):
        s.path("M 700 %s Q %s %s %s %s" % (f(yS2 - 26), f(700 + dx * 0.5), f(yS2 - 70), f(700 + dx * 1.6), f(yS2 - 30)), stroke=BLUE, sw=3)
    s.text(706, yS2 - 112, "Puits artésien", size=14, anchor="middle", weight="bold")
    s.text(706, yS2 - 96, "jaillissant", size=14, anchor="middle", weight="bold")
    # étiquettes
    s.text(24, 70, "Zone de recharge", size=15, weight="bold", fill=DBLUE)
    s.text(352, 200, "Zone non saturée (au-dessus de la nappe)", size=12, fill="#5D4037", style="italic") if False else None
    s.text(560, 290, "Nappe libre", size=14, weight="bold", fill=BLUE) if False else None
    s.text(470, 250, "Aquifère libre (sables)", size=14, weight="bold", fill="#0D47A1")
    s.line(560, 256, 610, 330, stroke="#0D47A1", sw=1.2)
    s.text(300, 336, "Couche imperméable (argiles)", size=14, weight="bold", fill="#263238") if False else None
    s.text(500, 372, "Argiles imperméables", size=13, weight="bold", fill="#263238")
    s.text(500, 446, "Aquifère captif (graviers)", size=15, weight="bold", fill="#BF360C")
    s.text(560, 528, "Substratum imperméable", size=15, weight="bold", fill="#FFFFFF")
    s.text(250, 156, "Surface piézométrique de la nappe captive", size=13, fill=DBLUE, weight="bold")
    s.text(250, 214, "Surface de la nappe libre", size=13, fill=BLUE, weight="bold")
    s.line(380, 220, 420, 290, stroke=BLUE, sw=1.2)
    s.save(OUT + "04_aquiferes.svg")


if __name__ == "__main__":
    bassin_versant(); cycle_eau(); hydrogramme(); aquiferes()
