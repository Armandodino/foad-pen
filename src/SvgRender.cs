// =====================================================================
//  Foad Pen — affichage de schémas SVG (sous-ensemble courant)
//  rect, circle, ellipse, line, polyline, polygon, path, text, g
//  attributs ou style="", transform (translate, scale, rotate, matrix)
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Xml;

namespace FoadPen
{
    public static class SvgRender
    {
        class St
        {
            public string Fill = "black", Stroke = "none", Dash = null, Cap = "butt", Join = "miter", Anchor = "start";
            public string Weight = "normal", FStyle = "normal";
            public double Sw = 1, Op = 1, FOp = 1, SOp = 1, FontSize = 16;
            public Matrix M = Matrix.Identity;

            public St Clone() { return (St)MemberwiseClone(); }
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly FontFamily Font = new FontFamily("Segoe UI, Arial");

        public static string Title(string svg)
        {
            Match m = Regex.Match(svg ?? "", "<title>(.*?)</title>", RegexOptions.Singleline);
            return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value.Trim()) : "";
        }

        /// <summary>Construit un Canvas de la taille du viewBox du SVG.</summary>
        public static Canvas Render(string svg)
        {
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            XmlReaderSettings rs = new XmlReaderSettings();
            rs.DtdProcessing = DtdProcessing.Ignore;
            rs.XmlResolver = null;
            using (XmlReader xr = XmlReader.Create(new System.IO.StringReader(svg), rs)) doc.Load(xr);
            XmlElement root = doc.DocumentElement;
            double vx = 0, vy = 0, vw = 0, vh = 0;
            string vb = root.GetAttribute("viewBox");
            if (!string.IsNullOrEmpty(vb))
            {
                double[] v = Nums(vb);
                if (v.Length == 4) { vx = v[0]; vy = v[1]; vw = v[2]; vh = v[3]; }
            }
            if (vw <= 0) vw = Len(root.GetAttribute("width"), 800);
            if (vh <= 0) vh = Len(root.GetAttribute("height"), 600);
            Canvas c = new Canvas();
            c.Width = vw;
            c.Height = vh;
            c.ClipToBounds = true;
            St st = new St();
            st.M = new Matrix(1, 0, 0, 1, -vx, -vy);
            Walk(root, c, st);
            return c;
        }

        static void Walk(XmlElement e, Canvas c, St parent)
        {
            foreach (XmlNode n in e.ChildNodes)
            {
                XmlElement el = n as XmlElement;
                if (el == null) continue;
                string tag = el.LocalName;
                if (tag == "defs" || tag == "title" || tag == "desc" || tag == "metadata" || tag == "style" || tag == "clipPath" || tag == "mask" || tag == "symbol") continue;
                St st = parent.Clone();
                Apply(el, st);
                try
                {
                    if (tag == "g" || tag == "a" || tag == "svg") { Walk(el, c, st); continue; }
                    Geometry g = null;
                    bool fillable = true;
                    switch (tag)
                    {
                        case "rect":
                        {
                            double x = Num(el, "x"), y = Num(el, "y"), w = Num(el, "width"), h = Num(el, "height");
                            double rx = Num(el, "rx"), ry = Num(el, "ry");
                            if (rx > 0 && ry == 0) ry = rx;
                            if (ry > 0 && rx == 0) rx = ry;
                            if (w > 0 && h > 0) g = new RectangleGeometry(new Rect(x, y, w, h), rx, ry);
                            break;
                        }
                        case "circle":
                        {
                            double r = Num(el, "r");
                            g = new EllipseGeometry(new Point(Num(el, "cx"), Num(el, "cy")), r, r);
                            break;
                        }
                        case "ellipse":
                            g = new EllipseGeometry(new Point(Num(el, "cx"), Num(el, "cy")), Num(el, "rx"), Num(el, "ry"));
                            break;
                        case "line":
                            g = new LineGeometry(new Point(Num(el, "x1"), Num(el, "y1")), new Point(Num(el, "x2"), Num(el, "y2")));
                            fillable = false;
                            break;
                        case "polyline":
                        case "polygon":
                        {
                            double[] v = Nums(el.GetAttribute("points"));
                            if (v.Length < 4) break;
                            StreamGeometry sg = new StreamGeometry();
                            sg.FillRule = FillRule.Nonzero;
                            using (StreamGeometryContext ctx = sg.Open())
                            {
                                ctx.BeginFigure(new Point(v[0], v[1]), true, tag == "polygon");
                                for (int k = 2; k + 1 < v.Length; k += 2) ctx.LineTo(new Point(v[k], v[k + 1]), true, true);
                            }
                            g = sg;
                            break;
                        }
                        case "path":
                        {
                            string d = el.GetAttribute("d");
                            if (!string.IsNullOrEmpty(d)) g = Geometry.Parse("F1 " + d);
                            break;
                        }
                        case "text":
                            AddText(el, c, st);
                            continue;
                        case "image":
                            continue;
                    }
                    if (g == null) continue;
                    GeometryGroup gg = new GeometryGroup();
                    gg.FillRule = FillRule.Nonzero;
                    gg.Children.Add(g);
                    if (!st.M.IsIdentity) gg.Transform = new MatrixTransform(st.M);
                    gg.Freeze();
                    Path p = new Path();
                    p.Data = gg;
                    if (fillable) p.Fill = Paint(st.Fill, st.FOp * st.Op);
                    Brush sb = Paint(st.Stroke, st.SOp * st.Op);
                    if (sb != null)
                    {
                        double scale = Math.Sqrt(Math.Abs(st.M.Determinant));
                        p.Stroke = sb;
                        p.StrokeThickness = st.Sw * (scale > 0 ? scale : 1);
                        PenLineCap cap = st.Cap == "round" ? PenLineCap.Round : (st.Cap == "square" ? PenLineCap.Square : PenLineCap.Flat);
                        p.StrokeStartLineCap = cap;
                        p.StrokeEndLineCap = cap;
                        p.StrokeLineJoin = st.Join == "round" ? PenLineJoin.Round : (st.Join == "bevel" ? PenLineJoin.Bevel : PenLineJoin.Miter);
                        if (!string.IsNullOrEmpty(st.Dash) && st.Dash != "none")
                        {
                            double[] dv = Nums(st.Dash);
                            if (dv.Length > 0 && st.Sw > 0)
                            {
                                DoubleCollection dc = new DoubleCollection();
                                foreach (double x in dv) dc.Add(Math.Max(0.01, x / st.Sw));
                                if (dc.Count % 2 == 1) foreach (double x in dv) dc.Add(Math.Max(0.01, x / st.Sw));
                                p.StrokeDashArray = dc;
                                p.StrokeDashCap = PenLineCap.Flat;
                            }
                        }
                    }
                    if (p.Fill == null && p.Stroke == null) continue;
                    c.Children.Add(p);
                }
                catch (Exception) { /* élément ignoré */ }
            }
        }

        static void AddText(XmlElement el, Canvas c, St st)
        {
            string txt = el.InnerText;
            if (string.IsNullOrEmpty(txt)) return;
            txt = Regex.Replace(txt, @"\s+", " ").Trim();
            double x = Num(el, "x"), y = Num(el, "y");
            FontWeight fw = (st.Weight == "bold" || st.Weight == "700" || st.Weight == "600" || st.Weight == "800") ? FontWeights.Bold : FontWeights.Normal;
            FontStyle fs = st.FStyle == "italic" ? FontStyles.Italic : FontStyles.Normal;
            Typeface tf = new Typeface(Font, fs, fw, FontStretches.Normal);
#pragma warning disable 618
            FormattedText ft = new FormattedText(txt, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tf, Math.Max(1, st.FontSize), Brushes.Black);
#pragma warning restore 618
            double w = ft.WidthIncludingTrailingWhitespace;
            double ox = st.Anchor == "middle" ? -w / 2 : (st.Anchor == "end" ? -w : 0);
            Geometry g = ft.BuildGeometry(new Point(x + ox, y - ft.Baseline));
            GeometryGroup gg = new GeometryGroup();
            gg.FillRule = FillRule.Nonzero;
            gg.Children.Add(g);
            if (!st.M.IsIdentity) gg.Transform = new MatrixTransform(st.M);
            gg.Freeze();
            Path p = new Path();
            p.Data = gg;
            p.Fill = Paint(st.Fill, st.FOp * st.Op) ?? Brushes.Black;
            c.Children.Add(p);
        }

        // --------------------------------------------------------- styles
        static void Apply(XmlElement el, St st)
        {
            Dictionary<string, string> a = new Dictionary<string, string>();
            foreach (XmlAttribute at in el.Attributes) a[at.LocalName] = at.Value;
            string style;
            if (a.TryGetValue("style", out style))
            {
                foreach (string part in style.Split(';'))
                {
                    int k = part.IndexOf(':');
                    if (k > 0) a[part.Substring(0, k).Trim()] = part.Substring(k + 1).Trim();
                }
            }
            string v;
            if (a.TryGetValue("fill", out v)) st.Fill = v;
            if (a.TryGetValue("stroke", out v)) st.Stroke = v;
            if (a.TryGetValue("stroke-width", out v)) st.Sw = Len(v, st.Sw);
            if (a.TryGetValue("stroke-dasharray", out v)) st.Dash = v;
            if (a.TryGetValue("stroke-linecap", out v)) st.Cap = v;
            if (a.TryGetValue("stroke-linejoin", out v)) st.Join = v;
            if (a.TryGetValue("opacity", out v)) st.Op *= Len(v, 1);
            if (a.TryGetValue("fill-opacity", out v)) st.FOp = Len(v, 1);
            if (a.TryGetValue("stroke-opacity", out v)) st.SOp = Len(v, 1);
            if (a.TryGetValue("font-size", out v)) st.FontSize = Len(v, st.FontSize);
            if (a.TryGetValue("font-weight", out v)) st.Weight = v;
            if (a.TryGetValue("font-style", out v)) st.FStyle = v;
            if (a.TryGetValue("text-anchor", out v)) st.Anchor = v;
            if (a.TryGetValue("transform", out v)) st.M = Matrix.Multiply(ParseTransform(v), st.M);
        }

        static Matrix ParseTransform(string t)
        {
            Matrix m = Matrix.Identity;
            foreach (Match mm in Regex.Matches(t, @"(\w+)\s*\(([^)]*)\)"))
            {
                double[] v = Nums(mm.Groups[2].Value);
                Matrix k = Matrix.Identity;
                switch (mm.Groups[1].Value)
                {
                    case "translate": k.Translate(v.Length > 0 ? v[0] : 0, v.Length > 1 ? v[1] : 0); break;
                    case "scale": k.Scale(v.Length > 0 ? v[0] : 1, v.Length > 1 ? v[1] : (v.Length > 0 ? v[0] : 1)); break;
                    case "rotate":
                        if (v.Length >= 3) k.RotateAt(v[0], v[1], v[2]);
                        else if (v.Length >= 1) k.Rotate(v[0]);
                        break;
                    case "matrix":
                        if (v.Length == 6) k = new Matrix(v[0], v[1], v[2], v[3], v[4], v[5]);
                        break;
                }
                // SVG : les transformations s'appliquent de droite à gauche
                m = Matrix.Multiply(k, m);
            }
            return m;
        }

        static Brush Paint(string v, double opacity)
        {
            if (string.IsNullOrEmpty(v) || v == "none" || v == "transparent") return null;
            if (v.StartsWith("url(")) return null;
            Color col;
            try
            {
                if (v == "currentColor") col = Colors.Black;
                else if (v.StartsWith("rgb"))
                {
                    double[] n = Nums(v.Substring(v.IndexOf('(') + 1).TrimEnd(')'));
                    col = Color.FromRgb((byte)n[0], (byte)n[1], (byte)n[2]);
                }
                else col = (Color)ColorConverter.ConvertFromString(v);
            }
            catch (Exception) { col = Colors.Black; }
            if (opacity < 1) col.A = (byte)Math.Round(col.A * Math.Max(0, opacity));
            SolidColorBrush b = new SolidColorBrush(col);
            b.Freeze();
            return b;
        }

        static double Num(XmlElement el, string name)
        {
            return Len(el.GetAttribute(name), 0);
        }

        static double Len(string s, double def)
        {
            if (string.IsNullOrEmpty(s)) return def;
            Match m = Regex.Match(s, @"-?\d*\.?\d+(?:[eE][-+]?\d+)?");
            double r;
            if (m.Success && double.TryParse(m.Value, NumberStyles.Float, Inv, out r)) return r;
            return def;
        }

        static double[] Nums(string s)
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
