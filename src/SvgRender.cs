// =====================================================================
//  Foad Pen — affichage de schémas SVG (sous-ensemble courant)
//  rect, circle, ellipse, line, polyline, polygon, path, text, g, image
//  intégrée, use, symbol, svg imbriqué, switch, CSS simple, texte multiligne,
//  pointes de flèche (SvgExpand.cs, SvgPrepare.cs : préparation en XML),
//  dégradés, motifs, découpes (clip-path), flou et ombre portée.
//  attributs ou style="", transform (translate, scale, rotate, matrix)
//  Ce qui n'est pas pris en charge est signalé sur le schéma (pastille).
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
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
            public Geometry Clip;                       // découpe en cours, dans l'espace du Canvas
            public SvgPrepare.FilterInfo Filter;        // flou ou ombre portée
            public Matrix FilterM = Matrix.Identity;

            public St Clone() { return (St)MemberwiseClone(); }
        }

        /// <summary>Contexte d'un dessin : index des identifiants, signalements, garde-fous.</summary>
        class Ctx
        {
            public Dictionary<string, XmlElement> Ids;
            public SvgReport Report;
            public double RootW, RootH;
            public int PatternDepth;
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
            SvgReport report;
            return Render(svg, out report);
        }

        /// <summary>
        /// Construit le Canvas et dit ce qui n'a pas pu être affiché. Si quelque chose
        /// manque, une pastille « Schéma incomplet » est posée sur le dessin (détail en
        /// bulle d'aide) : rien n'est omis en silence.
        /// </summary>
        public static Canvas Render(string svg, out SvgReport report)
        {
            report = new SvgReport();
            XmlDocument doc = SvgExpand.LoadSafe(svg);
            Ctx ctx = new Ctx();
            ctx.Report = report;
            // CSS, <use>, <switch>, <svg> imbriqués, lignes de texte, flèches ; puis inventaire
            ctx.Ids = SvgPrepare.Run(doc, report);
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
            ctx.RootW = vw;
            ctx.RootH = vh;
            St st = new St();
            st.M = new Matrix(1, 0, 0, 1, -vx, -vy);
            Walk(root, c, st, ctx);
            if (!report.IsEmpty) AddWarning(c, vw, report);
            return c;
        }

        /// <summary>Pastille visible en haut à gauche du schéma, détail en bulle d'aide.</summary>
        static void AddWarning(Canvas c, double vw, SvgReport report)
        {
            double fs = Math.Max(8, vw / 48);
            Border b = new Border();
            b.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF3, 0xCD));
            b.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x9A, 0x06));
            b.BorderThickness = new Thickness(Math.Max(1, fs / 12));
            b.CornerRadius = new CornerRadius(fs / 3);
            b.Padding = new Thickness(fs / 2, fs / 5, fs / 2, fs / 4);
            TextBlock t = new TextBlock();
            t.Text = "⚠ Schéma incomplet : " + report.Issues.Count + (report.Issues.Count > 1 ? " points non affichés" : " point non affiché");
            t.FontFamily = Font;
            t.FontSize = fs;
            t.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x4A, 0x00));
            b.Child = t;
            b.ToolTip = "Ce schéma contient des éléments que Foad Pen ne sait pas afficher :\n• " + string.Join("\n• ", report.Issues);
            Canvas.SetLeft(b, fs / 2);
            Canvas.SetTop(b, fs / 2);
            c.Children.Add(b);
            c.ToolTip = b.ToolTip;
        }

        static void Walk(XmlElement e, Canvas c, St parent, Ctx ctx)
        {
            foreach (XmlNode n in e.ChildNodes)
            {
                XmlElement el = n as XmlElement;
                if (el == null) continue;
                string tag = el.LocalName;
                if (SvgExpand.NonRendered.Contains(tag)) continue;     // jamais dessinés directement
                St st = parent.Clone();
                Apply(el, st);
                try
                {
                    XmlElement clip = ClipOf(el, ctx);
                    ApplyFilter(el, st, ctx);
                    if (tag == "g" || tag == "a" || tag == "svg" || tag == "switch")
                    {
                        // découpe d'un groupe : dans l'espace du groupe (taille relative : signalée par l'inventaire)
                        if (clip != null && clip.GetAttribute("clipPathUnits").Trim() != "objectBoundingBox")
                            st.Clip = Intersect(st.Clip, ClipGeometry(clip, st.M, Rect.Empty, ctx));
                        Walk(el, c, st, ctx);
                        continue;
                    }
                    if (tag == "text") { AddText(el, c, st, clip, ctx); continue; }
                    if (tag == "image") { AddImage(el, c, st, clip, ctx); continue; }
                    bool fillable;
                    Geometry g = ShapeGeometry(el, tag, out fillable);
                    if (g == null) continue;
                    Rect box = g.Bounds;                 // boîte de la forme, avant transformation
                    GeometryGroup gg = new GeometryGroup();
                    gg.FillRule = FillRule.Nonzero;
                    gg.Children.Add(g);
                    if (!st.M.IsIdentity) gg.Transform = new MatrixTransform(st.M);
                    gg.Freeze();
                    Path p = new Path();
                    p.Data = gg;
                    if (fillable) p.Fill = Paint(st.Fill, st.FOp * st.Op, box, st.M, ctx);
                    Brush sb = Paint(st.Stroke, st.SOp * st.Op, box, st.M, ctx);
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
                    Finish(p, st, clip, box, ctx, Matrix.Identity);
                    c.Children.Add(p);
                }
                catch (Exception) { ctx.Report.Add("élément illisible ignoré : <" + tag + ">"); }
            }
        }

        /// <summary>Géométrie d'une forme simple, dans son propre repère (null si ce n'en est pas une).</summary>
        static Geometry ShapeGeometry(XmlElement el, string tag, out bool fillable)
        {
            fillable = true;
            switch (tag)
            {
                case "rect":
                {
                    double x = Num(el, "x"), y = Num(el, "y"), w = Num(el, "width"), h = Num(el, "height");
                    double rx = Num(el, "rx"), ry = Num(el, "ry");
                    if (rx > 0 && ry == 0) ry = rx;
                    if (ry > 0 && rx == 0) rx = ry;
                    return w > 0 && h > 0 ? new RectangleGeometry(new Rect(x, y, w, h), rx, ry) : null;
                }
                case "circle":
                {
                    double r = Num(el, "r");
                    return new EllipseGeometry(new Point(Num(el, "cx"), Num(el, "cy")), r, r);
                }
                case "ellipse":
                    return new EllipseGeometry(new Point(Num(el, "cx"), Num(el, "cy")), Num(el, "rx"), Num(el, "ry"));
                case "line":
                    fillable = false;
                    return new LineGeometry(new Point(Num(el, "x1"), Num(el, "y1")), new Point(Num(el, "x2"), Num(el, "y2")));
                case "polyline":
                case "polygon":
                {
                    double[] v = Nums(el.GetAttribute("points"));
                    if (v.Length < 4) return null;
                    StreamGeometry sg = new StreamGeometry();
                    sg.FillRule = FillRule.Nonzero;
                    using (StreamGeometryContext ctx = sg.Open())
                    {
                        ctx.BeginFigure(new Point(v[0], v[1]), true, tag == "polygon");
                        for (int k = 2; k + 1 < v.Length; k += 2) ctx.LineTo(new Point(v[k], v[k + 1]), true, true);
                    }
                    return sg;
                }
                case "path":
                {
                    string d = el.GetAttribute("d");
                    return string.IsNullOrEmpty(d) ? null : Geometry.Parse("F1 " + d);
                }
            }
            return null;
        }

        /// <summary>Découpe et effet d'un élément dessiné. local : repère de l'élément -> Canvas.</summary>
        static void Finish(UIElement u, St st, XmlElement clip, Rect box, Ctx ctx, Matrix local)
        {
            Geometry cg = st.Clip;
            if (clip != null) cg = Intersect(cg, ClipGeometry(clip, st.M, box, ctx));
            if (cg != null)
            {
                if (!local.IsIdentity && local.HasInverse)
                {
                    // la découpe est dans l'espace du Canvas ; l'élément a sa propre transformation
                    Matrix inv = local;
                    inv.Invert();
                    GeometryGroup w = new GeometryGroup();
                    w.Children.Add(cg);
                    w.Transform = new MatrixTransform(inv);
                    w.Freeze();
                    cg = w;
                }
                u.Clip = cg;
            }
            if (st.Filter != null) u.Effect = MakeEffect(st.Filter, st.FilterM);
        }

        static void AddText(XmlElement el, Canvas c, St st, XmlElement clip, Ctx ctx)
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
            Rect box = g.Bounds;
            GeometryGroup gg = new GeometryGroup();
            gg.FillRule = FillRule.Nonzero;
            gg.Children.Add(g);
            if (!st.M.IsIdentity) gg.Transform = new MatrixTransform(st.M);
            gg.Freeze();
            Path p = new Path();
            p.Data = gg;
            p.Fill = Paint(st.Fill, st.FOp * st.Op, box, st.M, ctx) ?? (st.Fill == "none" ? null : Brushes.Black);
            if (p.Fill == null) return;
            Finish(p, st, clip, box, ctx, Matrix.Identity);
            c.Children.Add(p);
        }

        /// <summary>Image intégrée au fichier (data:image/...;base64). Rien n'est lu ailleurs.</summary>
        static void AddImage(XmlElement el, Canvas c, St st, XmlElement clip, Ctx ctx)
        {
            string href = el.GetAttribute("href", "http://www.w3.org/1999/xlink");
            if (string.IsNullOrEmpty(href)) href = el.GetAttribute("href");
            string err;
            byte[] data = SvgPrepare.DecodeDataImage(href, out err);
            if (data == null) return;                   // déjà signalé par l'inventaire
            BitmapImage bi = new BitmapImage();
            try
            {
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = new System.IO.MemoryStream(data);
                bi.EndInit();
                bi.Freeze();
            }
            catch (Exception) { ctx.Report.Add("image intégrée illisible : non affichée"); return; }
            double nw = bi.PixelWidth, nh = bi.PixelHeight;
            if (nw <= 0 || nh <= 0) return;
            double x = Num(el, "x"), y = Num(el, "y");
            double w = Len(el.GetAttribute("width"), nw), h = Len(el.GetAttribute("height"), nh);
            if (w <= 0 || h <= 0) return;
            string par = el.GetAttribute("preserveAspectRatio");
            double sx, sy, tx, ty;
            SvgPrepare.ViewBoxNumbers(new double[] { 0, 0, nw, nh }, w, h, par, out sx, out sy, out tx, out ty);
            Image im = new Image();
            im.Source = bi;
            im.Stretch = Stretch.Fill;
            im.Width = nw * sx;
            im.Height = nh * sy;
            Matrix local = new Matrix(1, 0, 0, 1, x + tx, y + ty);
            local = Matrix.Multiply(local, st.M);
            im.RenderTransform = new MatrixTransform(local);
            Canvas.SetLeft(im, 0);
            Canvas.SetTop(im, 0);
            if (st.Op < 1) im.Opacity = Math.Max(0, st.Op);
            St s2 = st;
            if ((par ?? "").Trim().EndsWith("slice"))
            {
                // l'image déborde de sa zone : découpée à x, y, largeur, hauteur
                s2 = st.Clone();
                Geometry zone = new RectangleGeometry(new Rect(x, y, w, h), 0, 0, new MatrixTransform(st.M));
                s2.Clip = Intersect(s2.Clip, zone);
            }
            Finish(im, s2, clip, new Rect(x, y, w, h), ctx, local);
            c.Children.Add(im);
        }

        // ------------------------------------------------------ découpes
        static XmlElement ClipOf(XmlElement el, Ctx ctx)
        {
            string v = SvgPrepare.Prop(el, "clip-path");
            if (v.Length == 0 || v == "none") return null;
            return SvgPrepare.Target(v, ctx.Ids, ctx.Report, "clipPath");
        }

        /// <summary>Zone de découpe dans l'espace du Canvas. Vide si la découpe ne contient aucune forme.</summary>
        static Geometry ClipGeometry(XmlElement cp, Matrix m, Rect box, Ctx ctx)
        {
            Matrix basis = m;
            if (cp.GetAttribute("clipPathUnits").Trim() == "objectBoundingBox")
            {
                if (box.IsEmpty || box.Width <= 0 || box.Height <= 0) return null;
                basis = Matrix.Multiply(new Matrix(box.Width, 0, 0, box.Height, box.X, box.Y), m);
            }
            string own = cp.GetAttribute("transform");
            if (!string.IsNullOrEmpty(own)) basis = Matrix.Multiply(ParseTransform(own), basis);
            GeometryGroup all = new GeometryGroup();
            all.FillRule = FillRule.Nonzero;
            foreach (XmlNode n in cp.ChildNodes)
            {
                XmlElement el = n as XmlElement;
                if (el == null) continue;
                if (el.LocalName == "text" || el.LocalName == "use")
                {
                    ctx.Report.Add("découpe faite d'un texte ou d'un <use> : cette partie de la découpe est ignorée");
                    continue;
                }
                bool f;
                Geometry g = ShapeGeometry(el, el.LocalName, out f);
                if (g == null) continue;
                Matrix t = basis;
                string ct = el.GetAttribute("transform");
                if (!string.IsNullOrEmpty(ct)) t = Matrix.Multiply(ParseTransform(ct), t);
                GeometryGroup w = new GeometryGroup();
                w.Children.Add(g);
                w.Transform = new MatrixTransform(t);
                all.Children.Add(w);
            }
            all.Freeze();
            return all;     // aucune forme : tout est masqué, comme dans un navigateur
        }

        static Geometry Intersect(Geometry a, Geometry b)
        {
            if (b == null) return a;
            if (a == null) return b;
            Geometry r = Geometry.Combine(a, b, GeometryCombineMode.Intersect, null);
            r.Freeze();
            return r;
        }

        // ------------------------------------------------------- filtres
        static void ApplyFilter(XmlElement el, St st, Ctx ctx)
        {
            string v = SvgPrepare.Prop(el, "filter");
            if (v.Length == 0 || v == "none") return;
            XmlElement f = SvgPrepare.Target(v, ctx.Ids, ctx.Report, "filter");
            if (f == null) return;
            SvgPrepare.FilterInfo fi = SvgPrepare.ReadFilter(f);
            if (fi == null) return;                     // déjà signalé par l'inventaire
            st.Filter = fi;
            st.FilterM = st.M;
        }

        static Effect MakeEffect(SvgPrepare.FilterInfo fi, Matrix m)
        {
            double scale = Math.Sqrt(Math.Abs(m.Determinant));
            if (scale <= 0) scale = 1;
            if (!fi.Shadow)
            {
                BlurEffect b = new BlurEffect();
                b.Radius = Math.Max(0, fi.Sigma * 3 * scale);
                return b;
            }
            DropShadowEffect d = new DropShadowEffect();
            Vector off = m.Transform(new Vector(fi.Dx, fi.Dy));
            d.ShadowDepth = off.Length;
            double dir = Math.Atan2(-off.Y, off.X) * 180 / Math.PI;
            d.Direction = (dir + 360) % 360;
            d.BlurRadius = Math.Max(0, fi.Sigma * 3 * scale);
            Color col = ParseColor(fi.Color);
            d.Color = Color.FromRgb(col.R, col.G, col.B);
            d.Opacity = Math.Max(0, Math.Min(1, fi.Opacity * col.A / 255.0));
            return d;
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

        static Brush Paint(string v, double opacity, Rect box, Matrix m, Ctx ctx)
        {
            if (string.IsNullOrEmpty(v) || v == "none" || v == "transparent") return null;
            if (v.StartsWith("url("))
            {
                int close = v.IndexOf(')');
                string fallback = close >= 0 ? v.Substring(close + 1).Trim() : "";
                XmlElement t = SvgPrepare.Target(v, ctx.Ids, ctx.Report, null);
                Brush b = null;
                if (t != null && (t.LocalName == "linearGradient" || t.LocalName == "radialGradient"))
                    b = MakeGradient(SvgPrepare.ReadGradient(t, ctx.Ids, ctx.RootW, ctx.RootH), opacity, m);
                else if (t != null && t.LocalName == "pattern")
                    b = PatternBrush(t, opacity, box, m, ctx);
                if (b == null && fallback.Length > 0) return Paint(fallback, opacity, box, m, ctx);   // url(#x) couleur-de-secours
                return b;
            }
            Color col = ParseColor(v);
            if (opacity < 1) col.A = (byte)Math.Round(col.A * Math.Max(0, opacity));
            SolidColorBrush sb = new SolidColorBrush(col);
            sb.Freeze();
            return sb;
        }

        static Color ParseColor(string v)
        {
            try
            {
                v = (v ?? "").Trim();
                if (v == "currentColor") return Colors.Black;
                if (v.StartsWith("rgb"))
                {
                    string inner = v.Substring(v.IndexOf('(') + 1).TrimEnd(')');
                    double[] n = Nums(inner);
                    bool pct = inner.Contains("%");
                    Func<double, byte> ch = delegate(double x) { return (byte)Math.Max(0, Math.Min(255, Math.Round(pct ? x * 2.55 : x))); };
                    Color c = Color.FromRgb(ch(n[0]), ch(n[1]), ch(n[2]));
                    if (v.StartsWith("rgba") && n.Length > 3) c.A = (byte)Math.Round(255 * Math.Max(0, Math.Min(1, n[3])));
                    return c;
                }
                return (Color)ColorConverter.ConvertFromString(v);
            }
            catch (Exception) { return Colors.Black; }
        }

        // ------------------------------------------------------ dégradés
        static Brush MakeGradient(SvgPrepare.Gradient gr, double opacity, Matrix m)
        {
            if (gr.Stops.Count == 0) return null;                   // dégradé vide : rien n'est peint
            opacity = Math.Max(0, Math.Min(1, opacity));
            GradientStopCollection sc = new GradientStopCollection();
            foreach (SvgPrepare.GradientStop s in gr.Stops)
            {
                Color col = ParseColor(s.Color);
                col.A = (byte)Math.Round(col.A * s.Opacity * opacity);
                sc.Add(new GradientStop(col, s.Offset));
            }
            if (gr.Stops.Count == 1)
            {
                SolidColorBrush one = new SolidColorBrush(sc[0].Color);
                one.Freeze();
                return one;
            }
            GradientBrush b;
            if (gr.Radial)
            {
                RadialGradientBrush rb = new RadialGradientBrush(sc);
                rb.Center = new Point(gr.Cx, gr.Cy);
                rb.GradientOrigin = new Point(double.IsNaN(gr.Fx) ? gr.Cx : gr.Fx, double.IsNaN(gr.Fy) ? gr.Cy : gr.Fy);
                rb.RadiusX = gr.R;
                rb.RadiusY = gr.R;
                b = rb;
            }
            else b = new LinearGradientBrush(sc, new Point(gr.X1, gr.Y1), new Point(gr.X2, gr.Y2));
            b.SpreadMethod = gr.Spread == "reflect" ? GradientSpreadMethod.Reflect : (gr.Spread == "repeat" ? GradientSpreadMethod.Repeat : GradientSpreadMethod.Pad);
            Matrix gt = string.IsNullOrEmpty(gr.Transform) ? Matrix.Identity : ParseTransform(gr.Transform);
            if (gr.UserSpace)
            {
                b.MappingMode = BrushMappingMode.Absolute;
                b.Transform = new MatrixTransform(Matrix.Multiply(gt, m));
            }
            else
            {
                b.MappingMode = BrushMappingMode.RelativeToBoundingBox;
                if (!gt.IsIdentity) b.RelativeTransform = new MatrixTransform(gt);
            }
            b.Freeze();
            return b;
        }

        // -------------------------------------------------------- motifs
        static Brush PatternBrush(XmlElement pat, double opacity, Rect box, Matrix m, Ctx ctx)
        {
            if (ctx.PatternDepth >= 3) { ctx.Report.Add("motif dans un motif sur plus de 3 niveaux : ignoré"); return null; }
            // réglages et contenu, éventuellement hérités d'un autre motif (href)
            List<XmlElement> chain = new List<XmlElement>();
            HashSet<XmlElement> seen = new HashSet<XmlElement>();
            for (XmlElement cur = pat; cur != null && chain.Count < 16 && seen.Add(cur) && cur.LocalName == "pattern"; )
            {
                chain.Add(cur);
                string link = cur.GetAttribute("href", "http://www.w3.org/1999/xlink");
                if (string.IsNullOrEmpty(link)) link = cur.GetAttribute("href");
                XmlElement next = null;
                if (link != null && link.StartsWith("#")) ctx.Ids.TryGetValue(link.Substring(1), out next);
                cur = next;
            }
            Func<string, string> attr = delegate(string name)
            {
                foreach (XmlElement e in chain) if (e.HasAttribute(name)) return e.GetAttribute(name).Trim();
                return "";
            };
            XmlElement content = chain.FirstOrDefault(e => e.ChildNodes.OfType<XmlElement>().Any());
            if (content == null) return null;
            bool userUnits = attr("patternUnits") == "userSpaceOnUse";
            double x, y, w, h;
            if (userUnits)
            {
                x = SvgPrepare.Len(attr("x"), 0, ctx.RootW); y = SvgPrepare.Len(attr("y"), 0, ctx.RootH);
                w = SvgPrepare.Len(attr("width"), 0, ctx.RootW); h = SvgPrepare.Len(attr("height"), 0, ctx.RootH);
            }
            else
            {
                if (box.IsEmpty) return null;
                x = box.X + Frac(attr("x")) * box.Width; y = box.Y + Frac(attr("y")) * box.Height;
                w = Frac(attr("width")) * box.Width; h = Frac(attr("height")) * box.Height;
            }
            if (w <= 0 || h <= 0) return null;          // motif de taille nulle : rien n'est peint

            St ps = new St();
            double[] vb = Nums(attr("viewBox"));
            if (vb.Length == 4 && vb[2] > 0 && vb[3] > 0)
            {
                double sx, sy, tx, ty;
                SvgPrepare.ViewBoxNumbers(vb, w, h, attr("preserveAspectRatio"), out sx, out sy, out tx, out ty);
                ps.M = Matrix.Multiply(new Matrix(1, 0, 0, 1, -vb[0], -vb[1]), new Matrix(sx, 0, 0, sy, tx, ty));
            }
            else if (attr("patternContentUnits") == "objectBoundingBox" && !box.IsEmpty)
                ps.M = new Matrix(box.Width, 0, 0, box.Height, 0, 0);
            Apply(content, ps);
            Canvas tile = new Canvas();
            tile.Width = w;
            tile.Height = h;
            tile.ClipToBounds = true;
            ctx.PatternDepth++;
            try { Walk(content, tile, ps, ctx); }
            finally { ctx.PatternDepth--; }

            VisualBrush vbr = new VisualBrush(tile);
            vbr.TileMode = TileMode.Tile;
            vbr.Stretch = Stretch.Fill;
            vbr.Viewbox = new Rect(0, 0, w, h);
            vbr.ViewboxUnits = BrushMappingMode.Absolute;
            vbr.Viewport = new Rect(x, y, w, h);
            vbr.ViewportUnits = BrushMappingMode.Absolute;
            string pt = attr("patternTransform");
            Matrix t = string.IsNullOrEmpty(pt) ? Matrix.Identity : ParseTransform(pt);
            vbr.Transform = new MatrixTransform(Matrix.Multiply(t, m));
            if (opacity < 1) vbr.Opacity = Math.Max(0, opacity);
            return vbr;
        }

        static double Frac(string v)
        {
            v = (v ?? "").Trim();
            if (v.Length == 0) return 0;
            double n = SvgPrepare.Number(v, 0);
            return v.EndsWith("%") ? n / 100 : n;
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
