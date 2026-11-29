# Petit générateur SVG limité au sous-ensemble que Foad Pen sait afficher :
# rect, circle, ellipse, line, polyline, polygon, path, text, g(translate)
import math
from xml.sax.saxutils import escape

INK = "#263238"
BLUE = "#1E88E5"
DBLUE = "#0D47A1"
RIVER = "#1565C0"
RED = "#D32F2F"
BROWN = "#8D6E63"


def f(v):
    s = ("%.1f" % v).rstrip("0").rstrip(".")
    return "0" if s == "-0" else s


class Svg:
    def __init__(self, title, w=800, h=560, bg="#FFFFFF"):
        self.title, self.w, self.h = title, w, h
        self.items = []
        if bg:
            self.rect(0, 0, w, h, fill=bg)

    def _attrs(self, **kw):
        out = []
        for k, v in kw.items():
            if v is None:
                continue
            k = k.rstrip("_").replace("_", "-")
            out.append('%s="%s"' % (k, escape(str(v), {'"': "&quot;"})))
        return " ".join(out)

    def add(self, tag, **kw):
        self.items.append("<%s %s/>" % (tag, self._attrs(**kw)))

    def rect(self, x, y, w, h, fill="none", stroke=None, sw=None, rx=None, **kw):
        self.add("rect", x=f(x), y=f(y), width=f(w), height=f(h), rx=rx, fill=fill, stroke=stroke, stroke_width=sw, **kw)

    def circle(self, cx, cy, r, fill="none", stroke=None, sw=None, **kw):
        self.add("circle", cx=f(cx), cy=f(cy), r=f(r), fill=fill, stroke=stroke, stroke_width=sw, **kw)

    def ellipse(self, cx, cy, rx, ry, fill="none", stroke=None, sw=None, **kw):
        self.add("ellipse", cx=f(cx), cy=f(cy), rx=f(rx), ry=f(ry), fill=fill, stroke=stroke, stroke_width=sw, **kw)

    def line(self, x1, y1, x2, y2, stroke=INK, sw=2, dash=None, cap="round", **kw):
        self.add("line", x1=f(x1), y1=f(y1), x2=f(x2), y2=f(y2), stroke=stroke, stroke_width=sw,
                 stroke_dasharray=dash, stroke_linecap=cap, **kw)

    def polyline(self, pts, stroke=INK, sw=2, dash=None, fill="none", **kw):
        self.add("polyline", points=" ".join("%s,%s" % (f(x), f(y)) for x, y in pts), fill=fill,
                 stroke=stroke, stroke_width=sw, stroke_dasharray=dash, stroke_linecap="round", stroke_linejoin="round", **kw)

    def polygon(self, pts, fill="none", stroke=None, sw=None, dash=None, **kw):
        self.add("polygon", points=" ".join("%s,%s" % (f(x), f(y)) for x, y in pts), fill=fill,
                 stroke=stroke, stroke_width=sw, stroke_dasharray=dash, stroke_linejoin="round", **kw)

    def path(self, d, fill="none", stroke=None, sw=None, dash=None, **kw):
        self.add("path", d=d, fill=fill, stroke=stroke, stroke_width=sw, stroke_dasharray=dash,
                 stroke_linecap="round", stroke_linejoin="round", **kw)

    def text(self, x, y, s, size=15, anchor="start", weight=None, fill=INK, style=None):
        a = self._attrs(x=f(x), y=f(y), font_size=size, text_anchor=anchor, font_weight=weight, font_style=style, fill=fill)
        self.items.append("<text %s>%s</text>" % (a, escape(s)))

    def title_bar(self, s, sub=None):
        self.text(24, 38, s, size=24, weight="bold", fill="#1B5E20")
        if sub:
            self.text(24, 60, sub, size=14, fill="#546E7A", style="italic")

    def arrow(self, x1, y1, x2, y2, color=DBLUE, sw=3, head=12, dash=None):
        ang = math.atan2(y2 - y1, x2 - x1)
        bx, by = x2 - head * 0.8 * math.cos(ang), y2 - head * 0.8 * math.sin(ang)
        self.line(x1, y1, bx, by, stroke=color, sw=sw, dash=dash)
        self.arrowhead(x2, y2, ang, color, head)

    def arrowhead(self, x, y, ang, color, head=12):
        sp = math.pi / 7
        p1 = (x - head * math.cos(ang - sp), y - head * math.sin(ang - sp))
        p2 = (x - head * math.cos(ang + sp), y - head * math.sin(ang + sp))
        self.polygon([(x, y), p1, p2], fill=color)

    def curve_arrow(self, pts, color=DBLUE, sw=3, head=12, dash=None):
        self.path(smooth(pts), stroke=color, sw=sw, dash=dash)
        (x1, y1), (x2, y2) = pts[-2], pts[-1]
        self.arrowhead(x2, y2, math.atan2(y2 - y1, x2 - x1), color, head)

    def dim_arrow(self, x1, x2, y, label, color=INK, size=14):
        """Double flèche horizontale de cote avec étiquette."""
        self.line(x1 + 6, y, x2 - 6, y, stroke=color, sw=1.5)
        self.arrowhead(x1, y, math.pi, color, 9)
        self.arrowhead(x2, y, 0, color, 9)
        self.text((x1 + x2) / 2, y - 6, label, size=size, anchor="middle", fill=color)

    def legend(self, x, y, entries, w=230, title="Légende"):
        h = 30 + 24 * len(entries)
        self.rect(x, y, w, h, fill="#FFFFFF", stroke="#B0BEC5", sw=1, rx=8, fill_opacity="0.92")
        self.text(x + 12, y + 21, title, size=14, weight="bold")
        for i, (kind, color, label) in enumerate(entries):
            yy = y + 42 + 24 * i
            if kind == "line":
                self.line(x + 12, yy - 5, x + 44, yy - 5, stroke=color, sw=3)
            elif kind == "dash":
                self.line(x + 12, yy - 5, x + 44, yy - 5, stroke=color, sw=3, dash="8 5")
            elif kind == "thin":
                self.line(x + 12, yy - 5, x + 44, yy - 5, stroke=color, sw=1.5)
            elif kind == "box":
                self.rect(x + 14, yy - 13, 28, 16, fill=color, stroke="#78909C", sw=1)
            elif kind == "dot":
                self.circle(x + 28, yy - 5, 6, fill="#FFFFFF", stroke=color, sw=3)
            elif kind == "tri":
                self.polygon([(x + 28, yy - 13), (x + 20, yy + 1), (x + 36, yy + 1)], fill=color)
            self.text(x + 54, yy, label, size=13)

    def save(self, path):
        body = "\n".join(self.items)
        svg = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d">\n'
               '<title>%s</title>\n%s\n</svg>\n') % (self.w, self.h, self.w, self.h, escape(self.title), body)
        open(path, "w", encoding="utf-8").write(svg)
        return svg


def smooth(pts, closed=False, t=0.5):
    """Catmull-Rom -> Bézier cubiques (chemin lisse passant par les points)."""
    n = len(pts)
    if n < 2:
        return ""
    P = pts[:]
    d = "M %s %s" % (f(P[0][0]), f(P[0][1]))
    rng = range(n if closed else n - 1)
    for i in rng:
        p0 = P[(i - 1) % n] if (closed or i > 0) else P[i]
        p1 = P[i]
        p2 = P[(i + 1) % n]
        p3 = P[(i + 2) % n] if (closed or i + 2 < n) else p2
        c1 = (p1[0] + (p2[0] - p0[0]) * t / 3, p1[1] + (p2[1] - p0[1]) * t / 3)
        c2 = (p2[0] - (p3[0] - p1[0]) * t / 3, p2[1] - (p3[1] - p1[1]) * t / 3)
        d += " C %s %s %s %s %s %s" % (f(c1[0]), f(c1[1]), f(c2[0]), f(c2[1]), f(p2[0]), f(p2[1]))
    if closed:
        d += " Z"
    return d


def sample_smooth(pts, closed=False, steps=20):
    """Points échantillonnés le long de la courbe lisse (pour tests/découpes)."""
    n = len(pts)
    out = []
    rng = range(n if closed else n - 1)
    for i in rng:
        p0 = pts[(i - 1) % n] if (closed or i > 0) else pts[i]
        p1, p2 = pts[i], pts[(i + 1) % n]
        p3 = pts[(i + 2) % n] if (closed or i + 2 < n) else p2
        for k in range(steps):
            s = k / steps
            s2, s3 = s * s, s * s * s
            x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * s + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * s2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * s3)
            y = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * s + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * s2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * s3)
            out.append((x, y))
    if not closed:
        out.append(pts[-1])
    return out


def inside(pt, poly):
    x, y = pt
    c = False
    n = len(poly)
    for i in range(n):
        x1, y1 = poly[i]
        x2, y2 = poly[(i + 1) % n]
        if (y1 > y) != (y2 > y):
            xi = x1 + (y - y1) * (x2 - x1) / (y2 - y1)
            if x < xi:
                c = not c
    return c


def clip_halfplane(poly, a, b, c):
    """Garde la partie où a*x + b*y <= c (Sutherland-Hodgman)."""
    out = []
    n = len(poly)
    for i in range(n):
        P, Q = poly[i], poly[(i + 1) % n]
        fp = a * P[0] + b * P[1] - c
        fq = a * Q[0] + b * Q[1] - c
        if fp <= 0:
            out.append(P)
        if (fp <= 0) != (fq <= 0):
            t = fp / (fp - fq)
            out.append((P[0] + t * (Q[0] - P[0]), P[1] + t * (Q[1] - P[1])))
    return out


def area(poly):
    s = 0
    for i in range(len(poly)):
        x1, y1 = poly[i]
        x2, y2 = poly[(i + 1) % len(poly)]
        s += x1 * y2 - x2 * y1
    return abs(s) / 2


def centroid(poly):
    a = 0; cx = 0; cy = 0
    for i in range(len(poly)):
        x1, y1 = poly[i]
        x2, y2 = poly[(i + 1) % len(poly)]
        cr = x1 * y2 - x2 * y1
        a += cr; cx += (x1 + x2) * cr; cy += (y1 + y2) * cr
    a /= 2
    return (cx / (6 * a), cy / (6 * a))


def frame(svg, x0, y0, x1, y1, xticks, yticks, xlab, ylab, grid=True):
    """Repère cartésien : x0,y0 = origine (bas gauche), x1 = fin axe x, y1 = haut axe y.
    xticks / yticks = [(pos_pixel, 'label'), ...]"""
    if grid:
        for px, _ in xticks:
            svg.line(px, y0, px, y1, stroke="#ECEFF1", sw=1)
        for py, _ in yticks:
            svg.line(x0, py, x1, py, stroke="#ECEFF1", sw=1)
    svg.line(x0, y0, x1 + 10, y0, stroke=INK, sw=2)
    svg.line(x0, y0, x0, y1 - 10, stroke=INK, sw=2)
    svg.arrowhead(x1 + 18, y0, 0, INK, 11)
    svg.arrowhead(x0, y1 - 18, -math.pi / 2, INK, 11)
    for px, lab in xticks:
        svg.line(px, y0, px, y0 + 6, stroke=INK, sw=1.5)
        svg.text(px, y0 + 22, lab, size=13, anchor="middle", fill="#455A64")
    for py, lab in yticks:
        svg.line(x0 - 6, py, x0, py, stroke=INK, sw=1.5)
        svg.text(x0 - 10, py + 5, lab, size=13, anchor="end", fill="#455A64")
    svg.text(x1 + 16, y0 + 38, xlab, size=15, anchor="end", weight="bold")
    svg.text(x0 - 4, y1 - 26, ylab, size=15, anchor="start", weight="bold")
