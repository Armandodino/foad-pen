// =====================================================================
//  Foad Pen : préparation SVG, suite (XML pur, sans WPF, testable seul).
//
//  Transforme ce que l'affichage ne dessine pas directement en éléments
//  simples, ou lit les réglages dont le dessin a besoin :
//    - styles CSS (<style>) appliqués aux éléments ;
//    - <switch> : la première variante affichable est gardée ;
//    - <svg> imbriqués : groupe placé, mis à l'échelle et découpé ;
//    - texte sur plusieurs lignes (<tspan> positionnés) : une ligne par texte ;
//    - pointes de flèche (marker-start / mid / end) : copiées aux sommets ;
//    - dégradés (lecture, héritage href), filtres simples, images intégrées.
//  Rien n'est chargé depuis un autre fichier ou depuis le réseau.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace FoadPen
{
    public static class SvgPrepare
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public const int MaxMarkers = 5000;
        public const int MaxImageBytes = 15 * 1024 * 1024;

        /// <summary>Toutes les étapes, dans l'ordre. Renvoie l'index des identifiants.</summary>
        public static Dictionary<string, XmlElement> Run(XmlDocument doc, SvgReport report)
        {
            ApplyCss(doc, report);
            SvgExpand.UseExpander uses = new SvgExpand.UseExpander(doc, report);
            uses.ExpandAll();
            ResolveSwitches(doc, report);
            FlattenNestedSvg(doc, report);
            SplitTextLines(doc, report);
            AddMarkers(doc, report, uses);
            SvgExpand.Scan(doc, report);
            return Index(doc);
        }

        public static Dictionary<string, XmlElement> Index(XmlDocument doc)
        {
            Dictionary<string, XmlElement> ids = new Dictionary<string, XmlElement>();
            if (doc.DocumentElement == null) return ids;
            foreach (XmlNode n in doc.DocumentElement.SelectNodes("//*[@id]"))
            {
                XmlElement e = (XmlElement)n;
                string id = e.GetAttribute("id");
                if (!ids.ContainsKey(id)) ids[id] = e;
            }
            return ids;
        }

        /// <summary>Éléments du rendu (hors defs, symbol...), en profondeur, sans le document racine.</summary>
        static List<XmlElement> RenderTree(XmlElement root)
        {
            List<XmlElement> l = new List<XmlElement>();
            Collect(root, l);
            return l;
        }

        static void Collect(XmlElement e, List<XmlElement> l)
        {
            foreach (XmlNode n in e.ChildNodes)
            {
                XmlElement el = n as XmlElement;
                if (el == null || SvgExpand.NonRendered.Contains(el.LocalName)) continue;
                l.Add(el);
                Collect(el, l);
            }
        }

        // ==================================================================
        //  CSS : sélecteurs simples (type, .classe, #id, combinés, listes, *)
        // ==================================================================
        class Rule { public int Spec, Order; public List<KeyValuePair<string, string>> Decls; public string Type; public List<string> Classes; public string Id; }

        public static void ApplyCss(XmlDocument doc, SvgReport report)
        {
            XmlElement root = doc.DocumentElement;
            if (root == null) return;
            StringBuilder css = new StringBuilder();
            foreach (XmlNode n in root.SelectNodes("//*[local-name()='style']")) css.Append(n.InnerText).Append('\n');
            if (css.Length == 0) return;
            List<Rule> rules = ParseCss(css.ToString(), report);
            if (rules.Count == 0) return;
            foreach (XmlNode n in root.SelectNodes("//*"))
            {
                XmlElement e = (XmlElement)n;
                if (e.LocalName == "style") continue;
                string[] cls = e.GetAttribute("class").Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                string id = e.GetAttribute("id");
                IEnumerable<Rule> hits = rules.Where(r =>
                    (r.Type == null || r.Type == "*" || r.Type == e.LocalName) &&
                    (r.Id == null || r.Id == id) &&
                    r.Classes.All(c => cls.Contains(c)))
                    .OrderBy(r => r.Spec).ThenBy(r => r.Order);
                // ordre de priorité : attribut < règle CSS < style="" (lu en dernier au dessin)
                foreach (Rule r in hits)
                    foreach (KeyValuePair<string, string> d in r.Decls) e.SetAttribute(d.Key, d.Value);
            }
        }

        static List<Rule> ParseCss(string text, SvgReport report)
        {
            List<Rule> rules = new List<Rule>();
            text = Regex.Replace(text, @"/\*.*?\*/", " ", RegexOptions.Singleline);
            int i = 0, order = 0;
            while (i < text.Length)
            {
                int open = text.IndexOf('{', i);
                int at = text.IndexOf('@', i);
                if (at >= 0 && (open < 0 || at < open))
                {
                    // règle @ : @import (jamais chargé), @media, @font-face... ignorées
                    int semi = text.IndexOf(';', at);
                    string name = Regex.Match(text.Substring(at), @"^@[\w-]+").Value;
                    if (name == "@import") report.Add("feuille de style externe (@import) non chargée");
                    else if (name != "@font-face" && name != "@charset") report.Add("règles CSS " + name + " ignorées");
                    if (open >= 0 && (semi < 0 || open < semi)) i = SkipBlock(text, open);
                    else i = semi < 0 ? text.Length : semi + 1;
                    continue;
                }
                if (open < 0) break;
                int close = text.IndexOf('}', open);
                if (close < 0) break;
                string selectors = text.Substring(i, open - i);
                List<KeyValuePair<string, string>> decls = new List<KeyValuePair<string, string>>();
                foreach (string part in text.Substring(open + 1, close - open - 1).Split(';'))
                {
                    int k = part.IndexOf(':');
                    if (k <= 0) continue;
                    string prop = part.Substring(0, k).Trim().ToLowerInvariant();
                    string val = part.Substring(k + 1).Replace("!important", "").Trim();
                    if (prop.Length > 0 && val.Length > 0) decls.Add(new KeyValuePair<string, string>(prop, val));
                }
                foreach (string raw in selectors.Split(','))
                {
                    string sel = raw.Trim();
                    if (sel.Length == 0) continue;
                    Match m = Regex.Match(sel, @"^(\*|[A-Za-z][\w-]*)?((?:[.#][\w-]+)*)$");
                    if (!m.Success) { report.Add("sélecteur CSS non pris en charge, ignoré : " + Short(sel)); continue; }
                    Rule r = new Rule();
                    r.Type = m.Groups[1].Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : null;
                    r.Classes = new List<string>();
                    foreach (Match p in Regex.Matches(m.Groups[2].Value, @"([.#])([\w-]+)"))
                    {
                        if (p.Groups[1].Value == ".") r.Classes.Add(p.Groups[2].Value);
                        else r.Id = p.Groups[2].Value;
                    }
                    r.Spec = (r.Id != null ? 100 : 0) + r.Classes.Count * 10 + (r.Type != null && r.Type != "*" ? 1 : 0);
                    r.Order = order++;
                    r.Decls = decls;
                    rules.Add(r);
                }
                i = close + 1;
            }
            return rules;
        }

        static int SkipBlock(string text, int open)
        {
            int depth = 0;
            for (int k = open; k < text.Length; k++)
            {
                if (text[k] == '{') depth++;
                else if (text[k] == '}') { depth--; if (depth == 0) return k + 1; }
            }
            return text.Length;
        }

        // ==================================================================
        //  <switch> : première variante affichable
        // ==================================================================
        public static void ResolveSwitches(XmlDocument doc, SvgReport report)
        {
            foreach (XmlElement sw in RenderTree(doc.DocumentElement).Where(e => e.LocalName == "switch").ToList())
            {
                if (sw.ParentNode == null) continue;
                XmlElement chosen = null;
                foreach (XmlNode n in sw.ChildNodes)
                {
                    XmlElement c = n as XmlElement;
                    if (c == null || !SvgExpand.Supported.Contains(c.LocalName)) continue;
                    if (c.GetAttribute("requiredExtensions").Trim().Length > 0) continue;
                    chosen = c;
                    break;
                }
                XmlElement g = doc.CreateElement("g", sw.NamespaceURI);
                foreach (XmlAttribute a in sw.Attributes) if (!IsNs(a)) g.SetAttribute(a.LocalName, a.Value);
                if (chosen != null) g.AppendChild(chosen);
                else report.Add("<switch> sans variante affichable : ignoré");
                sw.ParentNode.ReplaceChild(g, sw);
            }
        }

        // ==================================================================
        //  <svg> imbriqué : groupe placé (x, y), mis à l'échelle (viewBox) et découpé
        // ==================================================================
        public static void FlattenNestedSvg(XmlDocument doc, SvgReport report)
        {
            XmlElement root = doc.DocumentElement;
            double rw, rh;
            RootSize(root, out rw, out rh);
            int k = 0;
            foreach (XmlElement sv in RenderTree(root).Where(e => e.LocalName == "svg").Reverse().ToList())
            {
                if (sv.ParentNode == null) continue;
                double x = Len(sv.GetAttribute("x"), 0, rw), y = Len(sv.GetAttribute("y"), 0, rh);
                double w = Len(sv.GetAttribute("width"), rw, rw), h = Len(sv.GetAttribute("height"), rh, rh);
                XmlElement inner = doc.CreateElement("g", sv.NamespaceURI);
                foreach (XmlAttribute a in sv.Attributes)
                {
                    string ln = a.LocalName;
                    if (IsNs(a) || ln == "x" || ln == "y" || ln == "width" || ln == "height" || ln == "viewBox" ||
                        ln == "preserveAspectRatio" || ln == "id" || ln == "overflow") continue;
                    inner.SetAttribute(ln, a.Value);
                }
                string t = (x != 0 || y != 0) ? "translate(" + F(x) + "," + F(y) + ")" : "";
                double[] vb = Nums(sv.GetAttribute("viewBox"));
                if (vb.Length == 4 && vb[2] > 0 && vb[3] > 0)
                    t = (t + " " + SvgExpand.ViewBoxTransform(vb, w, h, sv.GetAttribute("preserveAspectRatio"))).Trim();
                if (t.Length > 0) inner.SetAttribute("transform", t);
                while (sv.FirstChild != null) inner.AppendChild(sv.FirstChild);

                XmlElement result = inner;
                string overflow = sv.GetAttribute("overflow").Trim();
                if (overflow != "visible" && overflow != "auto" && w > 0 && h > 0)
                {
                    // découpe de la zone du svg imbriqué, dans l'espace de son parent
                    string cid;
                    do cid = "fp-svgclip-" + (k++); while (doc.GetElementById(cid) != null || root.SelectSingleNode("//*[@id='" + cid + "']") != null);
                    XmlElement clip = doc.CreateElement("clipPath", root.NamespaceURI);
                    clip.SetAttribute("id", cid);
                    XmlElement rect = doc.CreateElement("rect", root.NamespaceURI);
                    rect.SetAttribute("x", F(x)); rect.SetAttribute("y", F(y));
                    rect.SetAttribute("width", F(w)); rect.SetAttribute("height", F(h));
                    clip.AppendChild(rect);
                    Defs(doc).AppendChild(clip);
                    XmlElement outer = doc.CreateElement("g", sv.NamespaceURI);
                    outer.SetAttribute("clip-path", "url(#" + cid + ")");
                    string sid = sv.GetAttribute("id");
                    if (sid.Length > 0) outer.SetAttribute("id", sid);
                    outer.AppendChild(inner);
                    result = outer;
                }
                sv.ParentNode.ReplaceChild(result, sv);
            }
        }

        static XmlElement Defs(XmlDocument doc)
        {
            XmlElement root = doc.DocumentElement;
            foreach (XmlNode n in root.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.LocalName == "defs") return e;
            }
            XmlElement d = doc.CreateElement("defs", root.NamespaceURI);
            root.InsertBefore(d, root.FirstChild);
            return d;
        }

        // ==================================================================
        //  Texte sur plusieurs lignes : chaque <tspan> positionné devient un <text>
        // ==================================================================
        public static void SplitTextLines(XmlDocument doc, SvgReport report)
        {
            foreach (XmlElement text in RenderTree(doc.DocumentElement).Where(e => e.LocalName == "text").ToList())
            {
                if (text.ParentNode == null) continue;
                bool multi = false, inlineStyle = false;
                foreach (XmlNode n in text.SelectNodes(".//*[local-name()='tspan']"))
                {
                    XmlElement ts = (XmlElement)n;
                    if (ts.HasAttribute("x") || ts.HasAttribute("y") || ts.HasAttribute("dy")) multi = true;
                    else if (HasPresentation(ts)) inlineStyle = true;
                }
                if (inlineStyle) report.Add("style d'un mot à l'intérieur d'une ligne (<tspan>) : ligne affichée d'un seul style");
                if (!multi) continue;

                double fs = FontSize(text, 16);
                double x0 = Len(First(text.GetAttribute("x")), 0, 0), y0 = Len(First(text.GetAttribute("y")), 0, 0);
                double curX = x0, curY = y0;
                List<XmlElement> lines = new List<XmlElement>();
                XmlElement line = NewLine(doc, text, curX, curY);
                foreach (XmlNode n in text.ChildNodes)
                {
                    XmlElement ts = n as XmlElement;
                    if (ts == null) { if (n.NodeType == XmlNodeType.Text || n.NodeType == XmlNodeType.CDATA) line.AppendChild(doc.CreateTextNode(n.Value)); continue; }
                    if (ts.LocalName != "tspan") { line.AppendChild(doc.CreateTextNode(ts.InnerText)); continue; }
                    bool newLine = ts.HasAttribute("x") || ts.HasAttribute("y") || ts.HasAttribute("dy");
                    if (newLine)
                    {
                        double tfs = FontSize(ts, fs);
                        if (ts.HasAttribute("x")) curX = Len(First(ts.GetAttribute("x")), curX, 0);
                        if (ts.HasAttribute("y")) curY = Len(First(ts.GetAttribute("y")), curY, 0);
                        if (ts.HasAttribute("dx")) curX += Em(First(ts.GetAttribute("dx")), tfs);
                        if (ts.HasAttribute("dy")) curY += Em(First(ts.GetAttribute("dy")), tfs);
                        if (line.InnerText.Trim().Length > 0) lines.Add(line);
                        line = NewLine(doc, text, curX, curY);
                        foreach (XmlAttribute a in ts.Attributes)
                        {
                            string ln = a.LocalName;
                            if (IsNs(a) || ln == "x" || ln == "y" || ln == "dx" || ln == "dy" || ln == "id") continue;
                            line.SetAttribute(ln, a.Value);
                        }
                    }
                    line.AppendChild(doc.CreateTextNode(ts.InnerText));
                }
                if (line.InnerText.Trim().Length > 0) lines.Add(line);
                XmlNode parent = text.ParentNode;
                foreach (XmlElement l in lines) parent.InsertBefore(l, text);
                parent.RemoveChild(text);
            }
        }

        static XmlElement NewLine(XmlDocument doc, XmlElement text, double x, double y)
        {
            XmlElement l = doc.CreateElement("text", text.NamespaceURI);
            foreach (XmlAttribute a in text.Attributes)
            {
                string ln = a.LocalName;
                if (IsNs(a) || ln == "x" || ln == "y" || ln == "dx" || ln == "dy" || ln == "id") continue;
                l.SetAttribute(ln, a.Value);
            }
            l.SetAttribute("x", F(x));
            l.SetAttribute("y", F(y));
            return l;
        }

        static readonly string[] PresentationNames = { "fill", "stroke", "font-weight", "font-style", "font-size", "font-family", "style", "class", "text-decoration" };
        static bool HasPresentation(XmlElement e) { return PresentationNames.Any(p => e.HasAttribute(p)); }

        static double FontSize(XmlElement e, double def)
        {
            string v = Prop(e, "font-size");
            return v.Length > 0 ? Len(v, def, def) : def;
        }

        static double Em(string v, double fs)
        {
            v = (v ?? "").Trim();
            double n = Len(v, 0, 0);
            return v.EndsWith("em") ? n * fs : n;
        }

        static string First(string list)
        {
            string[] p = (list ?? "").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            return p.Length > 0 ? p[0] : "";
        }

        // ==================================================================
        //  Pointes de flèche (marker-start, marker-mid, marker-end)
        // ==================================================================
        public struct Vertex
        {
            public double X, Y, In, Out;    // angles d'arrivée et de départ, en degrés
            public bool HasIn, HasOut;
        }

        public static void AddMarkers(XmlDocument doc, SvgReport report, SvgExpand.UseExpander uses)
        {
            Dictionary<string, XmlElement> ids = Index(doc);
            int placed = 0;
            foreach (XmlElement el in RenderTree(doc.DocumentElement).ToList())
            {
                string tag = el.LocalName;
                if (tag != "path" && tag != "line" && tag != "polyline" && tag != "polygon") continue;
                string ms = Inherited(el, "marker-start"), mm = Inherited(el, "marker-mid"), me = Inherited(el, "marker-end");
                string all = Inherited(el, "marker");
                if (ms.Length == 0) ms = all;
                if (mm.Length == 0) mm = all;
                if (me.Length == 0) me = all;
                if (ms.Length == 0 && mm.Length == 0 && me.Length == 0) continue;
                List<Vertex> v = Vertices(el);
                if (v.Count == 0) continue;
                double sw = Len(Inherited(el, "stroke-width"), 1, 1);
                XmlNode after = el;
                for (int k = 0; k < v.Count; k++)
                {
                    string url = k == 0 ? ms : (k == v.Count - 1 ? me : mm);
                    if (url.Length == 0) continue;
                    if (placed >= MaxMarkers) { report.Add("trop de pointes de flèche : arrêt après " + MaxMarkers); return; }
                    XmlElement marker = Target(url, ids, report, "marker");
                    if (marker == null) continue;
                    XmlElement g = PlaceMarker(doc, el, marker, v[k], k == 0, k == v.Count - 1, sw);
                    el.ParentNode.InsertAfter(g, after);
                    after = g;
                    placed++;
                    uses.Expand(g);     // un <use> dans la pointe de flèche
                }
            }
        }

        static XmlElement PlaceMarker(XmlDocument doc, XmlElement el, XmlElement marker, Vertex vx, bool start, bool end, double sw)
        {
            string orient = marker.GetAttribute("orient").Trim();
            double angle = 0;
            if (orient == "auto" || orient == "auto-start-reverse")
            {
                if (start && !vx.HasIn) angle = vx.Out;
                else if (end && !vx.HasOut) angle = vx.In;
                else angle = Bisect(vx.In, vx.Out);
                if (orient == "auto-start-reverse" && start) angle += 180;
            }
            else angle = Len(orient, 0, 0);
            double mw = Len(marker.GetAttribute("markerWidth"), 3, 3), mh = Len(marker.GetAttribute("markerHeight"), 3, 3);
            double refX = Len(marker.GetAttribute("refX"), 0, 0), refY = Len(marker.GetAttribute("refY"), 0, 0);
            double sx = 1, sy = 1, tx = 0, ty = 0, vbx = 0, vby = 0;
            double[] vb = Nums(marker.GetAttribute("viewBox"));
            if (vb.Length == 4 && vb[2] > 0 && vb[3] > 0)
            {
                ViewBoxNumbers(vb, mw, mh, marker.GetAttribute("preserveAspectRatio"), out sx, out sy, out tx, out ty);
                vbx = vb[0]; vby = vb[1];
            }
            double rx = sx * (refX - vbx) + tx, ry = sy * (refY - vby) + ty;
            bool strokeUnits = marker.GetAttribute("markerUnits").Trim() != "userSpaceOnUse";

            StringBuilder t = new StringBuilder();
            string own = el.GetAttribute("transform").Trim();
            if (own.Length > 0) t.Append(own).Append(' ');
            t.Append("translate(").Append(F(vx.X)).Append(',').Append(F(vx.Y)).Append(')');
            if (angle != 0) t.Append(" rotate(").Append(F(angle)).Append(')');
            if (strokeUnits && sw != 1) t.Append(" scale(").Append(F(sw)).Append(')');
            t.Append(" translate(").Append(F(-rx)).Append(',').Append(F(-ry)).Append(')');
            if (sx != 1 || sy != 1 || tx != 0 || ty != 0 || vbx != 0 || vby != 0)
                t.Append(" translate(").Append(F(tx)).Append(',').Append(F(ty)).Append(") scale(").Append(F(sx)).Append(',').Append(F(sy))
                 .Append(") translate(").Append(F(-vbx)).Append(',').Append(F(-vby)).Append(')');

            // le contenu d'une pointe ne prend pas les couleurs du trait : valeurs SVG par défaut
            XmlElement g = doc.CreateElement("g", el.NamespaceURI);
            g.SetAttribute("fill", "black");
            g.SetAttribute("stroke", "none");
            g.SetAttribute("stroke-width", "1");
            g.SetAttribute("opacity", "1");
            g.SetAttribute("stroke-dasharray", "none");
            foreach (XmlAttribute a in marker.Attributes)
            {
                string ln = a.LocalName;
                if (IsNs(a) || ln == "id" || ln == "viewBox" || ln == "preserveAspectRatio" || ln == "refX" || ln == "refY" ||
                    ln == "markerWidth" || ln == "markerHeight" || ln == "markerUnits" || ln == "orient" || ln == "overflow" || ln == "transform") continue;
                g.SetAttribute(ln, a.Value);
            }
            g.SetAttribute("transform", t.ToString());
            foreach (XmlNode n in marker.ChildNodes)
            {
                XmlNode c = n.CloneNode(true);
                XmlElement ce = c as XmlElement;
                if (ce != null) { ce.RemoveAttribute("id"); ce.RemoveAttribute("marker-start"); ce.RemoveAttribute("marker-mid"); ce.RemoveAttribute("marker-end"); ce.RemoveAttribute("marker"); }
                g.AppendChild(c);
            }
            return g;
        }

        static double Bisect(double a, double b)
        {
            double d = b - a;
            while (d > 180) d -= 360;
            while (d <= -180) d += 360;
            return a + d / 2;
        }

        /// <summary>Sommets d'une forme, avec les directions d'arrivée et de départ.</summary>
        public static List<Vertex> Vertices(XmlElement el)
        {
            List<double[]> pts = new List<double[]>();
            switch (el.LocalName)
            {
                case "line":
                    pts.Add(new[] { Len(el.GetAttribute("x1"), 0, 0), Len(el.GetAttribute("y1"), 0, 0) });
                    pts.Add(new[] { Len(el.GetAttribute("x2"), 0, 0), Len(el.GetAttribute("y2"), 0, 0) });
                    return FromPoints(pts, false);
                case "polyline":
                case "polygon":
                {
                    double[] v = Nums(el.GetAttribute("points"));
                    for (int k = 0; k + 1 < v.Length; k += 2) pts.Add(new[] { v[k], v[k + 1] });
                    return FromPoints(pts, el.LocalName == "polygon");
                }
                case "path":
                    return PathVertices(el.GetAttribute("d"));
            }
            return new List<Vertex>();
        }

        static List<Vertex> FromPoints(List<double[]> p, bool closed)
        {
            List<Vertex> l = new List<Vertex>();
            if (p.Count < 2) return l;
            if (closed) p.Add(p[0]);
            for (int k = 0; k < p.Count; k++)
            {
                Vertex v = new Vertex();
                v.X = p[k][0]; v.Y = p[k][1];
                if (k > 0) { v.In = Ang(p[k - 1], p[k]); v.HasIn = true; }
                if (k < p.Count - 1) { v.Out = Ang(p[k], p[k + 1]); v.HasOut = true; }
                l.Add(v);
            }
            if (closed && l.Count > 2)
            {
                // sommet de fermeture : départ du premier segment, arrivée du dernier
                Vertex f = l[0]; f.In = l[l.Count - 1].In; f.HasIn = true; l[0] = f;
                Vertex z = l[l.Count - 1]; z.Out = l[0].Out; z.HasOut = true; l[l.Count - 1] = z;
            }
            return l;
        }

        static double Ang(double[] a, double[] b) { return Math.Atan2(b[1] - a[1], b[0] - a[0]) * 180 / Math.PI; }
        static double Ang(double ax, double ay, double bx, double by) { return Math.Atan2(by - ay, bx - ax) * 180 / Math.PI; }

        /// <summary>Sommets d'un tracé : M L H V C S Q T A Z, absolus et relatifs.</summary>
        public static List<Vertex> PathVertices(string d)
        {
            List<Vertex> l = new List<Vertex>();
            if (string.IsNullOrEmpty(d)) return l;
            MatchCollection tok = Regex.Matches(d, @"[MmLlHhVvCcSsQqTtAaZz]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?");
            int i = 0;
            char cmd = ' ';
            double cx = 0, cy = 0, sx = 0, sy = 0, lcx = 0, lcy = 0;   // point courant, début du sous-tracé, dernier point de contrôle
            char prev = ' ';
            Func<double> num = delegate { return double.Parse(tok[i++].Value, NumberStyles.Float, Inv); };
            Func<bool> hasNum = delegate { return i < tok.Count && !char.IsLetter(tok[i].Value[0]); };
            int guard = 0;
            while (i < tok.Count && guard++ < 200000)
            {
                if (char.IsLetter(tok[i].Value[0])) { cmd = tok[i].Value[0]; i++; }
                else if (cmd == ' ') break;
                bool rel = char.IsLower(cmd);
                char C = char.ToUpperInvariant(cmd);
                double ox = rel ? cx : 0, oy = rel ? cy : 0;
                try
                {
                    switch (C)
                    {
                        case 'M':
                        {
                            double x = num() + ox, y = num() + oy;
                            AddVertex(l, x, y, double.NaN, double.NaN, true);
                            cx = sx = x; cy = sy = y;
                            cmd = rel ? 'l' : 'L';      // les paires suivantes sont des L
                            break;
                        }
                        case 'L': { double x = num() + ox, y = num() + oy; Seg(l, cx, cy, x, y, cx, cy, x, y); cx = x; cy = y; break; }
                        case 'H': { double x = num() + ox; Seg(l, cx, cy, x, cy, cx, cy, x, cy); cx = x; break; }
                        case 'V': { double y = num() + oy; Seg(l, cx, cy, cx, y, cx, cy, cx, y); cy = y; break; }
                        case 'C':
                        {
                            double x1 = num() + ox, y1 = num() + oy, x2 = num() + ox, y2 = num() + oy, x = num() + ox, y = num() + oy;
                            Seg(l, cx, cy, x1, y1, x2, y2, x, y); lcx = x2; lcy = y2; cx = x; cy = y; break;
                        }
                        case 'S':
                        {
                            double x1 = (prev == 'C' || prev == 'S') ? 2 * cx - lcx : cx, y1 = (prev == 'C' || prev == 'S') ? 2 * cy - lcy : cy;
                            double x2 = num() + ox, y2 = num() + oy, x = num() + ox, y = num() + oy;
                            Seg(l, cx, cy, x1, y1, x2, y2, x, y); lcx = x2; lcy = y2; cx = x; cy = y; break;
                        }
                        case 'Q':
                        {
                            double x1 = num() + ox, y1 = num() + oy, x = num() + ox, y = num() + oy;
                            Seg(l, cx, cy, x1, y1, x1, y1, x, y); lcx = x1; lcy = y1; cx = x; cy = y; break;
                        }
                        case 'T':
                        {
                            double x1 = (prev == 'Q' || prev == 'T') ? 2 * cx - lcx : cx, y1 = (prev == 'Q' || prev == 'T') ? 2 * cy - lcy : cy;
                            double x = num() + ox, y = num() + oy;
                            Seg(l, cx, cy, x1, y1, x1, y1, x, y); lcx = x1; lcy = y1; cx = x; cy = y; break;
                        }
                        case 'A':
                        {
                            num(); num(); num(); num(); num();      // rayons, rotation, drapeaux : direction approchée par la corde
                            double x = num() + ox, y = num() + oy;
                            Seg(l, cx, cy, cx, cy, x, y, x, y); cx = x; cy = y; break;
                        }
                        case 'Z':
                            Seg(l, cx, cy, cx, cy, sx, sy, sx, sy);
                            cx = sx; cy = sy;
                            break;
                        default: i++; break;
                    }
                }
                catch (ArgumentOutOfRangeException) { break; }
                catch (FormatException) { break; }
                prev = C;
                if (C == 'Z' && hasNum()) cmd = 'L';
            }
            return l;
        }

        static void AddVertex(List<Vertex> l, double x, double y, double inAng, double outAng, bool moveTo)
        {
            Vertex v = new Vertex();
            v.X = x; v.Y = y;
            if (!double.IsNaN(inAng)) { v.In = inAng; v.HasIn = true; }
            if (!double.IsNaN(outAng)) { v.Out = outAng; v.HasOut = true; }
            l.Add(v);
        }

        /// <summary>Segment du point courant vers (x, y), avec ses points de contrôle (direction de départ et d'arrivée).</summary>
        static void Seg(List<Vertex> l, double cx, double cy, double c1x, double c1y, double c2x, double c2y, double x, double y)
        {
            if (c1x == cx && c1y == cy) { c1x = c2x; c1y = c2y; }
            if (c1x == cx && c1y == cy) { c1x = x; c1y = y; }
            if (c2x == x && c2y == y) { c2x = c1x; c2y = c1y; }
            if (c2x == x && c2y == y) { c2x = cx; c2y = cy; }
            double outAng = Ang(cx, cy, c1x, c1y), inAng = Ang(c2x, c2y, x, y);
            if (l.Count > 0) { Vertex last = l[l.Count - 1]; last.Out = outAng; last.HasOut = true; l[l.Count - 1] = last; }
            AddVertex(l, x, y, inAng, double.NaN, false);
        }

        // ==================================================================
        //  Dégradés : lecture complète (héritage par href, unités, arrêts)
        // ==================================================================
        public class GradientStop { public double Offset; public string Color = "black"; public double Opacity = 1; }

        public class Gradient
        {
            public bool Radial, UserSpace;
            public double X1 = 0, Y1 = 0, X2 = 1, Y2 = 0, Cx = 0.5, Cy = 0.5, R = 0.5, Fx = double.NaN, Fy = double.NaN;
            public string Transform = "", Spread = "pad";
            public List<GradientStop> Stops = new List<GradientStop>();
        }

        /// <summary>Lit un dégradé et ses modèles (href), au plus 16 niveaux, sans boucle.</summary>
        public static Gradient ReadGradient(XmlElement el, Dictionary<string, XmlElement> ids, double rootW, double rootH)
        {
            List<XmlElement> chain = new List<XmlElement>();
            HashSet<XmlElement> seen = new HashSet<XmlElement>();
            XmlElement cur = el;
            while (cur != null && chain.Count < 16 && seen.Add(cur) && (cur.LocalName == "linearGradient" || cur.LocalName == "radialGradient"))
            {
                chain.Add(cur);
                string h = HrefOf(cur);
                XmlElement next = null;
                if (h.StartsWith("#")) ids.TryGetValue(h.Substring(1), out next);
                cur = next;
            }
            Gradient g = new Gradient();
            g.Radial = el.LocalName == "radialGradient";
            Func<string, string> attr = delegate(string name)
            {
                foreach (XmlElement c in chain) if (c.HasAttribute(name)) return c.GetAttribute(name);
                return "";
            };
            g.UserSpace = attr("gradientUnits").Trim() == "userSpaceOnUse";
            g.Transform = attr("gradientTransform");
            string sp = attr("spreadMethod").Trim();
            if (sp == "reflect" || sp == "repeat") g.Spread = sp;
            double w = g.UserSpace ? rootW : 1, h2 = g.UserSpace ? rootH : 1, diag = g.UserSpace ? Math.Sqrt((rootW * rootW + rootH * rootH) / 2) : 1;
            if (g.Radial)
            {
                g.Cx = Coord(attr("cx"), 0.5 * w, w); g.Cy = Coord(attr("cy"), 0.5 * h2, h2); g.R = Coord(attr("r"), 0.5 * diag, diag);
                g.Fx = Coord(attr("fx"), g.Cx, w); g.Fy = Coord(attr("fy"), g.Cy, h2);
            }
            else
            {
                g.X1 = Coord(attr("x1"), 0, w); g.Y1 = Coord(attr("y1"), 0, h2);
                g.X2 = Coord(attr("x2"), w, w); g.Y2 = Coord(attr("y2"), 0, h2);
            }
            foreach (XmlElement c in chain)
            {
                List<XmlElement> stops = c.ChildNodes.OfType<XmlElement>().Where(s => s.LocalName == "stop").ToList();
                if (stops.Count == 0) continue;
                double last = 0;
                foreach (XmlElement s in stops)
                {
                    GradientStop st = new GradientStop();
                    string off = s.GetAttribute("offset").Trim();
                    st.Offset = off.EndsWith("%") ? Number(off, 0) / 100 : Number(off, 0);
                    st.Offset = Math.Max(last, Math.Min(1, Math.Max(0, st.Offset)));   // croissants, entre 0 et 1
                    last = st.Offset;
                    string col = Prop(s, "stop-color");
                    if (col.Length > 0) st.Color = col;
                    string op = Prop(s, "stop-opacity");
                    if (op.Length > 0) st.Opacity = Math.Max(0, Math.Min(1, Len(op, 1, 1)));
                    g.Stops.Add(st);
                }
                break;
            }
            return g;
        }

        static double Coord(string v, double def, double reference)
        {
            v = (v ?? "").Trim();
            if (v.Length == 0) return def;
            return v.EndsWith("%") ? Number(v, 0) / 100 * reference : Number(v, def);
        }

        // ==================================================================
        //  Filtres : flou simple et ombre portée ; le reste est signalé
        // ==================================================================
        public class FilterInfo { public bool Shadow; public double Sigma, Dx, Dy, Opacity = 1; public string Color = "black"; }

        /// <summary>Reconnaît un flou ou une ombre portée ; null si le filtre est plus complexe.</summary>
        public static FilterInfo ReadFilter(XmlElement f)
        {
            List<XmlElement> fe = f.ChildNodes.OfType<XmlElement>().ToList();
            if (fe.Count == 0) return null;
            Func<string, XmlElement> one = delegate(string n) { return fe.FirstOrDefault(e => e.LocalName == n); };
            FilterInfo r = new FilterInfo();
            if (fe.Count == 1 && fe[0].LocalName == "feGaussianBlur")
            {
                string input = fe[0].GetAttribute("in");
                if (input.Length > 0 && input != "SourceGraphic") return null;
                r.Sigma = Len(First(fe[0].GetAttribute("stdDeviation")), 0, 0);
                return r;
            }
            XmlElement ds = one("feDropShadow");
            if (fe.Count == 1 && ds != null)
            {
                r.Shadow = true;
                r.Dx = Len(ds.GetAttribute("dx"), 2, 2); r.Dy = Len(ds.GetAttribute("dy"), 2, 2);
                r.Sigma = Len(First(ds.GetAttribute("stdDeviation")), 2, 2);
                string c = Prop(ds, "flood-color"); if (c.Length > 0) r.Color = c;
                string o = Prop(ds, "flood-opacity"); if (o.Length > 0) r.Opacity = Len(o, 1, 1);
                return r;
            }
            // ombre « classique » : flou + décalage (+ couleur) fusionnés avec le dessin
            HashSet<string> allowed = new HashSet<string>(new[] { "feGaussianBlur", "feOffset", "feFlood", "feComposite", "feMerge", "feColorMatrix", "feComponentTransfer", "feBlend" });
            if (fe.All(e => allowed.Contains(e.LocalName)) && one("feGaussianBlur") != null && one("feOffset") != null &&
                (one("feMerge") != null || one("feBlend") != null))
            {
                r.Shadow = true;
                r.Sigma = Len(First(one("feGaussianBlur").GetAttribute("stdDeviation")), 0, 0);
                r.Dx = Len(one("feOffset").GetAttribute("dx"), 0, 0); r.Dy = Len(one("feOffset").GetAttribute("dy"), 0, 0);
                XmlElement fl = one("feFlood");
                r.Opacity = 0.5;    // opacité approchée quand elle passe par une matrice de couleur
                if (fl != null)
                {
                    string c = Prop(fl, "flood-color"); if (c.Length > 0) r.Color = c;
                    string o = Prop(fl, "flood-opacity"); if (o.Length > 0) r.Opacity = Len(o, 1, 1);
                }
                return r;
            }
            return null;
        }

        // ==================================================================
        //  Images intégrées (data:image/png;base64,...) : jamais de fichier ni de réseau
        // ==================================================================
        public static byte[] DecodeDataImage(string href, out string error)
        {
            error = null;
            href = (href ?? "").Trim();
            Match m = Regex.Match(href, @"^data:image/(png|jpeg|jpg|gif|bmp);base64,", RegexOptions.IgnoreCase);
            if (!m.Success)
            {
                if (href.StartsWith("data:image/svg", StringComparison.OrdinalIgnoreCase)) error = "image SVG intégrée dans une image : non affichée";
                else if (href.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) error = "image intégrée d'un format non pris en charge : non affichée";
                else error = "image externe non chargée : " + Short(href);
                return null;
            }
            string b64 = href.Substring(m.Length);
            if (b64.Length > MaxImageBytes / 3 * 4 + 8) { error = "image intégrée trop lourde (plus de 15 Mo) : non affichée"; return null; }
            try { return Convert.FromBase64String(Regex.Replace(b64, @"\s+", "")); }
            catch (FormatException) { error = "image intégrée illisible : non affichée"; return null; }
        }

        // ==================================================================
        //  Outils
        // ==================================================================
        /// <summary>Cible d'une référence url(#id) ; signale les références externes ou introuvables.</summary>
        public static XmlElement Target(string url, Dictionary<string, XmlElement> ids, SvgReport report, string expected)
        {
            Match m = Regex.Match(url ?? "", @"url\(\s*['""]?([^'"")]*)['""]?\s*\)");
            if (!m.Success) return null;
            string r = m.Groups[1].Value.Trim();
            if (!r.StartsWith("#")) { report.Add("référence externe non chargée : " + Short(r)); return null; }
            XmlElement t;
            if (!ids.TryGetValue(r.Substring(1), out t)) { report.Add("référence introuvable : " + r); return null; }
            if (expected != null && t.LocalName != expected) { report.Add("référence " + r + " : <" + t.LocalName + "> au lieu de <" + expected + ">"); return null; }
            return t;
        }

        /// <summary>Valeur d'une propriété : style="" d'abord, puis l'attribut.</summary>
        public static string Prop(XmlElement el, string name)
        {
            string style = el.GetAttribute("style");
            if (!string.IsNullOrEmpty(style))
            {
                Match m = Regex.Match(style, @"(?:^|;)\s*" + Regex.Escape(name) + @"\s*:\s*([^;]*)");
                if (m.Success) return m.Groups[1].Value.Trim();
            }
            return el.GetAttribute(name).Trim();
        }

        /// <summary>Propriété héritée : cherchée sur l'élément puis sur ses parents.</summary>
        static string Inherited(XmlElement el, string name)
        {
            for (XmlNode n = el; n is XmlElement; n = n.ParentNode)
            {
                string v = Prop((XmlElement)n, name);
                if (v.Length > 0) return v == "none" ? "" : v;
            }
            return "";
        }

        static string HrefOf(XmlElement e)
        {
            string h = e.GetAttribute("href", "http://www.w3.org/1999/xlink");
            if (string.IsNullOrEmpty(h)) h = e.GetAttribute("href");
            return (h ?? "").Trim();
        }

        public static void RootSize(XmlElement root, out double w, out double h)
        {
            double[] vb = Nums(root.GetAttribute("viewBox"));
            if (vb.Length == 4 && vb[2] > 0 && vb[3] > 0) { w = vb[2]; h = vb[3]; return; }
            w = Len(root.GetAttribute("width"), 800, 800);
            h = Len(root.GetAttribute("height"), 600, 600);
        }

        public static void ViewBoxNumbers(double[] vb, double w, double h, string par, out double sx, out double sy, out double tx, out double ty)
        {
            par = (par ?? "").Trim();
            sx = w / vb[2]; sy = h / vb[3]; tx = 0; ty = 0;
            if (par.StartsWith("none")) return;
            bool slice = par.EndsWith("slice");
            double s = slice ? Math.Max(sx, sy) : Math.Min(sx, sy);
            string align = par.Length >= 8 ? par.Substring(0, 8) : "xMidYMid";
            double fx = align.StartsWith("xMin") ? 0 : (align.StartsWith("xMax") ? 1 : 0.5);
            double fy = align.EndsWith("YMin") ? 0 : (align.EndsWith("YMax") ? 1 : 0.5);
            tx = (w - vb[2] * s) * fx;
            ty = (h - vb[3] * s) * fy;
            sx = sy = s;
        }

        static bool IsNs(XmlAttribute a) { return a.Prefix == "xmlns" || a.LocalName == "xmlns"; }

        static string Short(string s) { return s.Length > 60 ? s.Substring(0, 57) + "..." : s; }

        public static string F(double v) { if (v == 0) v = 0; return v.ToString("0.######", Inv); }

        public static double Len(string s, double def, double reference)
        {
            if (string.IsNullOrEmpty(s)) return def;
            Match m = Regex.Match(s, @"-?\d*\.?\d+(?:[eE][-+]?\d+)?");
            double r;
            if (!m.Success || !double.TryParse(m.Value, NumberStyles.Float, Inv, out r)) return def;
            return s.Trim().EndsWith("%") ? reference * r / 100 : r;
        }

        /// <summary>Premier nombre du texte, sans tenir compte de l'unité.</summary>
        public static double Number(string s, double def)
        {
            double[] n = Nums(s);
            return n.Length > 0 ? n[0] : def;
        }

        public static double[] Nums(string s)
        {
            List<double> l = new List<double>();
            foreach (Match m in Regex.Matches(s ?? "", @"-?\d*\.?\d+(?:[eE][-+]?\d+)?"))
            {
                double r;
                if (double.TryParse(m.Value, NumberStyles.Float, Inv, out r)) l.Add(r);
            }
            return l.ToArray();
        }
    }
}
