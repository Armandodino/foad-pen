import math, random
from svglib import *

import os
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "schemas") + os.sep


# ---------------------------------------------------------------- 5. Strahler
def strahler():
    s = Svg("Hiérarchisation de Strahler")
    s.title_bar("Hiérarchisation du réseau — méthode de Strahler")
    W = {1: (2.5, "#64B5F6"), 2: (5, "#1E88E5"), 3: (8, "#1565C0"), 4: (11, "#0D47A1")}
    segs = [  # (points, ordre)
        ([(360, 520), (368, 470), (360, 430)], 4),
        ([(360, 430), (300, 390), (255, 330)], 3),
        ([(360, 430), (420, 380), (468, 320)], 3),
        ([(255, 330), (215, 270), (190, 200)], 2),
        ([(255, 330), (305, 270), (318, 205)], 2),
        ([(190, 200), (160, 150), (150, 100)], 1),
        ([(190, 200), (215, 150), (240, 108)], 1),
        ([(318, 205), (300, 150), (290, 110)], 1),
        ([(318, 205), (350, 160), (368, 118)], 1),
        ([(468, 320), (440, 250), (430, 190)], 2),
        ([(468, 320), (530, 270), (560, 205)], 2),
        ([(430, 190), (405, 140), (412, 100)], 1),
        ([(430, 190), (465, 145), (482, 108)], 1),
        ([(560, 205), (540, 150), (548, 108)], 1),
        ([(560, 205), (605, 160), (628, 125)], 1),
        ([(226, 286), (180, 300), (140, 312)], 1),   # affluent d'ordre 1 sur un ordre 2
        ([(510, 288), (565, 300), (610, 296)], 1),
        ([(395, 405), (440, 440), (480, 452)], 1),   # 1 sur ordre 3
        ([(363, 480), (300, 492), (250, 486)], 1),   # 1 sur ordre 4
    ]
    B = [(360, 532), (220, 470), (120, 330), (120, 160), (200, 76), (380, 68), (560, 80), (660, 150), (650, 320), (540, 460)]
    s.path(smooth(B, closed=True), fill="#F1F8E9", stroke=RED, sw=2.5, dash="10 6")
    for pts, o in sorted(segs, key=lambda t: t[1]):
        w, c = W[o]
        s.path(smooth(pts), stroke=c, sw=w)
    for pts, o in segs:
        mx, my = pts[1]
        r = 11
        s.circle(mx, my, r, fill="#FFFFFF", stroke=W[o][1], sw=2)
        s.text(mx, my + 5, str(o), size=13, anchor="middle", weight="bold", fill=W[o][1])
    s.circle(360, 520, 8, fill="#FFFFFF", stroke="#0D47A1", sw=3)
    s.text(374, 546, "Exutoire", size=14, weight="bold", fill="#0D47A1")
    # règles
    x, y = 590, 380
    s.rect(x, y, 196, 160, fill="#FFFFFF", stroke="#B0BEC5", sw=1, rx=8)
    s.text(x + 12, y + 24, "Règles", size=15, weight="bold")
    rules = ["Source : ordre 1", "1 + 1 → 2", "2 + 1 → 2", "2 + 2 → 3", "n + n → n + 1", "n + m → max(n, m)"]
    for i, r in enumerate(rules):
        s.text(x + 16, y + 48 + 20 * i, r, size=14)
    s.legend(14, 400, [("line", W[1][1], "Ordre 1"), ("line", W[2][1], "Ordre 2"),
                       ("line", W[3][1], "Ordre 3"), ("line", W[4][1], "Ordre 4")], w=150, title="Ordres")
    s.save(OUT + "05_strahler.svg")


# ---------------------------------------------------------------- 6. Profil en long
def profil_long():
    s = Svg("Profil en long d'un cours d'eau")
    s.title_bar("Profil en long d'un cours d'eau")
    X0, Y0, X1, Ytop = 90, 480, 740, 110
    sx = (X1 - X0) / 100.0
    sy = (Y0 - Ytop) / 1000.0
    frame(s, X0, Y0, X1, Ytop, [(X0 + d * sx, str(d)) for d in range(20, 101, 20)],
          [(Y0 - a * sy, str(a)) for a in range(200, 1001, 200)], "Distance à la source (km)", "Altitude (m)")
    alt = lambda d: 880 * math.exp(-d / 22.0) + 40 * (1 - d / 100.0)
    pts = [(X0 + d * sx, Y0 - alt(d) * sy) for d in [i * 0.5 for i in range(0, 201)]]
    s.polygon(pts + [(X1, Y0), (X0, Y0)], fill="#D7CCC8")
    s.polyline(pts, stroke=RIVER, sw=4)
    for d in (18, 55):
        s.line(X0 + d * sx, Ytop + 30, X0 + d * sx, Y0, stroke="#78909C", sw=1.5, dash="6 5")
    zones = [(9, "Cours supérieur", "(amont) — érosion"), (36.5, "Cours moyen", "transport"), (77, "Cours inférieur", "(aval) — dépôt")]
    for d, a, b in zones:
        s.text(X0 + d * sx, 112, a, size=15, anchor="middle", weight="bold", fill="#4E342E")
        s.text(X0 + d * sx, 130, b, size=13, anchor="middle", fill="#6D4C41")
    s.circle(X0, Y0 - alt(0) * sy, 6, fill=RIVER)
    s.text(104, 156, "Source (920 m)", size=14, weight="bold", fill=RIVER)
    s.circle(X1, Y0 - alt(100) * sy, 6, fill=RIVER)
    s.text(X1, Y0 - 62, "Embouchure", size=14, anchor="end", weight="bold", fill=RIVER)
    s.text(X1, Y0 - 46, "(niveau de base)", size=13, anchor="end", fill=RIVER)
    # tangentes (pente)
    for d, lab in ((8, "pente forte"), (80, "pente faible")):
        a0 = alt(d); da = (alt(d + 0.5) - alt(d - 0.5))
        x, y = X0 + d * sx, Y0 - a0 * sy
        k = -da * sy / (sx)
        L = 60
        s.line(x - L, y - k * L, x + L, y + k * L, stroke=RED, sw=2, dash="7 5")
        s.circle(x, y, 4, fill=RED)
        s.text(x + 14 if d < 50 else x - 70, y - 12 if d < 50 else y - 22, lab, size=13, fill=RED, weight="bold")
    s.text(430, 430, "Profil concave", size=16, weight="bold", fill="#5D4037", style="italic")
    s.save(OUT + "06_profil_en_long.svg")


# ---------------------------------------------------------------- 7. Polygones de Thiessen
def thiessen():
    s = Svg("Polygones de Thiessen")
    s.title_bar("Pluie moyenne — polygones de Thiessen")
    B = [(380, 500), (280, 470), (190, 400), (150, 300), (170, 200), (240, 130), (350, 95),
         (470, 100), (580, 140), (640, 220), (650, 320), (610, 410), (510, 470)]
    poly = sample_smooth(B, closed=True, steps=10)
    G = [("P1", 255, 215, 1180), ("P2", 405, 160, 1310), ("P3", 560, 205, 1260), ("P4", 245, 360, 1050),
         ("P5", 410, 300, 1150), ("P6", 575, 345, 1090), ("P7", 410, 440, 980)]
    cols = ["#E3F2FD", "#FFF3E0", "#E8F5E9", "#F3E5F5", "#FFFDE7", "#E0F7FA", "#FCE4EC"]
    cells = []
    for i, (n, x, y, p) in enumerate(G):
        cell = poly[:]
        for j, (_, x2, y2, _) in enumerate(G):
            if i == j:
                continue
            a, b = x2 - x, y2 - y
            c = (x2 * x2 + y2 * y2 - x * x - y * y) / 2.0
            cell = clip_halfplane(cell, a, b, c)
        cells.append(cell)
        s.polygon(cell, fill=cols[i], stroke="#78909C", sw=1.5, dash="6 4")
    s.path(smooth(B, closed=True), stroke=RED, sw=3, dash="12 6")
    tot = sum(area(c) for c in cells)
    pm = sum(area(c) * g[3] for c, g in zip(cells, G)) / tot
    for c, (n, x, y, p) in zip(cells, G):
        s.polygon([(x, y - 10), (x - 9, y + 6), (x + 9, y + 6)], fill="#1565C0")
        s.text(x, y + 24, "%s = %d mm" % (n, p), size=13, anchor="middle", weight="bold")
        cx, cy = centroid(c)
        s.text(x, y + 40, "A = %d %%" % round(100 * area(c) / tot), size=12, anchor="middle", fill="#546E7A")
    s.rect(160, 508, 480, 44, fill="#FFFFFF", stroke="#B0BEC5", sw=1, rx=8)
    s.text(400, 528, "P moyenne = Σ (Ai × Pi) / Σ Ai", size=16, anchor="middle", weight="bold", fill=DBLUE)
    s.text(400, 546, "Exemple : P moyenne ≈ %d mm" % round(pm), size=13, anchor="middle", fill="#37474F")
    s.legend(636, 70, [("tri", "#1565C0", "Pluviomètre"), ("dash", "#78909C", "Médiatrice"),
                       ("dash", RED, "Limite du bassin")], w=156, title="Légende")
    s.save(OUT + "07_thiessen.svg")
    return pm


# ---------------------------------------------------------------- 8. Courbe hypsométrique
def hypsometrique():
    s = Svg("Courbe hypsométrique")
    s.title_bar("Courbe hypsométrique d'un bassin versant")
    X0, Y0, X1, Ytop = 100, 480, 600, 110
    amin, amax = 200, 900
    sx = (X1 - X0) / 100.0
    sy = (Y0 - Ytop) / float(amax - amin)
    frame(s, X0, Y0, X1, Ytop, [(X0 + p * sx, str(p)) for p in range(20, 101, 20)],
          [(Y0 - (a - amin) * sy, str(a)) for a in range(300, 901, 100)], "% de la surface située au-dessus", "Altitude (m)")
    H = lambda p: 240 + 610 * (1 - (p / 100.0) ** 0.62) ** 1.35
    pts = [(X0 + p * sx, Y0 - (H(p) - amin) * sy) for p in [i * 0.5 for i in range(0, 201)]]
    s.polygon(pts + [(X1, Y0), (X0, Y0)], fill="#E8F5E9")
    s.polyline(pts, stroke="#2E7D32", sw=4)
    for p, lab, col in ((5, "H5", "#6A1B9A"), (50, "H50", RED), (95, "H95", "#00695C")):
        h = H(p); x = X0 + p * sx; y = Y0 - (h - amin) * sy
        s.line(x, Y0, x, y, stroke=col, sw=1.5, dash="6 4")
        s.line(X0, y, x, y, stroke=col, sw=1.5, dash="6 4")
        s.circle(x, y, 5, fill=col)
        s.text(x + 8 if p < 90 else x - 10, y - 8 if p < 90 else y + 17, "%s = %d m" % (lab, round(h / 5) * 5), size=14 if p < 90 else 13, weight="bold", fill=col, anchor="start" if p < 90 else "end")
    s.text(X0 + 51.5 * sx, Y0 - (H(50) - amin) * sy - 26, "altitude médiane", size=12, fill=RED, style="italic")
    # histogramme des fréquences altimétriques
    s.text(640, 110, "Fréquence", size=14, weight="bold")
    s.text(640, 126, "altimétrique (%)", size=14, weight="bold")
    bands = list(range(amax, amin, -50))
    for top in bands:
        lo = top - 50
        # % de surface entre lo et top (inversion numérique)
        def pct(a):
            lo_p, hi_p = 0.0, 100.0
            for _ in range(40):
                m = (lo_p + hi_p) / 2
                if H(m) > a: lo_p = m
                else: hi_p = m
            return lo_p
        fr = pct(lo) - pct(top)
        y1 = Y0 - (top - amin) * sy; y2 = Y0 - (lo - amin) * sy
        s.rect(640, y1 + 1, fr * 6, y2 - y1 - 2, fill="#A5D6A7", stroke="#66BB6A", sw=1)
        if fr >= 1:
            s.text(644 + fr * 6, y2 - 6, "%d" % round(fr), size=11, fill="#2E7D32")
    s.line(640, Ytop + 30, 640, Y0, stroke=INK, sw=1.5)
    s.text(350, 550, "Dénivelée utile : D = H5 − H95 ;  indice de pente global : Ig = D / L", size=14, anchor="middle", fill="#37474F")
    s.save(OUT + "08_courbe_hypsometrique.svg")


if __name__ == "__main__":
    strahler(); profil_long()
    pm = thiessen()
    import svglib
    hypsometrique()
    print("P moyenne Thiessen:", pm)
