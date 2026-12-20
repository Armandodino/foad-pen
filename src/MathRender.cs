// =====================================================================
//  Foad Pen — moteur de rendu de formules (sous-ensemble de LaTeX)
//  \frac \sqrt[n]{} ^ _ \sum \int \prod \lim \left( \right) \bar \vec \hat
//  \text{} lettres grecques, opérateurs, relations, fonctions (log, ln, sin…)
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FoadPen
{
    public class MBox
    {
        public double W, A, D;            // largeur, hauteur au-dessus et au-dessous de la ligne de base
        public GeometryGroup G;

        public MBox()
        {
            G = new GeometryGroup();
            G.FillRule = FillRule.Nonzero;
        }

        public void Add(Geometry g, double dx, double dy)
        {
            if (dx == 0 && dy == 0) { G.Children.Add(g); return; }
            GeometryGroup gg = new GeometryGroup();
            gg.FillRule = FillRule.Nonzero;
            gg.Children.Add(g);
            gg.Transform = new TranslateTransform(dx, dy);
            G.Children.Add(gg);
        }

        public void Add(MBox b, double dx, double dy) { Add(b.G, dx, dy); }

        public static MBox Space(double w)
        {
            MBox b = new MBox();
            b.W = w;
            return b;
        }
    }

    public static class MathRender
    {
        static readonly FontFamily MathFont = new FontFamily("Cambria Math, Cambria, Times New Roman");
        static readonly FontFamily TextFont = new FontFamily("Cambria, Cambria Math, Times New Roman");
        static readonly Typeface Upright = new Typeface(TextFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Italic = new Typeface(TextFont, FontStyles.Italic, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Symbol = new Typeface(MathFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        // nom -> caractère, classe (ord, bin, rel, open, close, punct, op)
        static readonly Dictionary<string, string[]> Symbols = new Dictionary<string, string[]>();
        static readonly HashSet<string> Functions = new HashSet<string>(new string[] {
            "log", "ln", "exp", "sin", "cos", "tan", "cot", "sinh", "cosh", "tanh", "arcsin", "arccos", "arctan",
            "max", "min", "lim", "sup", "inf", "det", "dim", "deg", "arg", "ker", "erf", "sgn" });
        static readonly HashSet<string> LimitFunctions = new HashSet<string>(new string[] { "lim", "max", "min", "sup", "inf" });

        static MathRender()
        {
            string[] greek = {
                "alpha","α","beta","β","gamma","γ","delta","δ","epsilon","ϵ","varepsilon","ε","zeta","ζ","eta","η",
                "theta","θ","vartheta","ϑ","iota","ι","kappa","κ","lambda","λ","mu","μ","nu","ν","xi","ξ","pi","π",
                "rho","ρ","sigma","σ","tau","τ","upsilon","υ","phi","ϕ","varphi","φ","chi","χ","psi","ψ","omega","ω",
                "Gamma","Γ","Delta","Δ","Theta","Θ","Lambda","Λ","Xi","Ξ","Pi","Π","Sigma","Σ","Upsilon","Υ",
                "Phi","Φ","Psi","Ψ","Omega","Ω" };
            for (int i = 0; i < greek.Length; i += 2) Symbols[greek[i]] = new string[] { greek[i + 1], "ord" };
            string[] other = {
                "pm","±","bin", "mp","∓","bin", "times","×","bin", "cdot","·","bin", "div","÷","bin", "ast","∗","bin",
                "cup","∪","bin", "cap","∩","bin", "circ","∘","bin",
                "leq","≤","rel", "le","≤","rel", "geq","≥","rel", "ge","≥","rel", "neq","≠","rel", "ne","≠","rel",
                "approx","≈","rel", "simeq","≃","rel", "sim","∼","rel", "equiv","≡","rel", "propto","∝","rel",
                "ll","≪","rel", "gg","≫","rel", "to","→","rel", "rightarrow","→","rel", "leftarrow","←","rel",
                "Rightarrow","⇒","rel", "Leftarrow","⇐","rel", "Leftrightarrow","⇔","rel", "iff","⇔","rel",
                "mapsto","↦","rel", "in","∈","rel", "notin","∉","rel", "subset","⊂","rel", "supset","⊃","rel",
                "subseteq","⊆","rel", "perp","⊥","rel", "parallel","∥","rel",
                "infty","∞","ord", "partial","∂","ord", "nabla","∇","ord", "forall","∀","ord", "exists","∃","ord",
                "emptyset","∅","ord", "angle","∠","ord", "degree","°","ord", "prime","′","ord", "ldots","…","ord",
                "cdots","⋯","ord", "dots","…","ord", "hbar","ℏ","ord", "ell","ℓ","ord", "Re","ℜ","ord", "Im","ℑ","ord",
                "langle","⟨","open", "rangle","⟩","close", "lbrace","{","open", "rbrace","}","close",
                "percent","%","ord", "permil","‰","ord" };
            for (int i = 0; i < other.Length; i += 3) Symbols[other[i]] = new string[] { other[i + 1], other[i + 2] };
        }

        // ---- utilisé par l'éditeur visuel (FormulaModel.cs) ----
        static Dictionary<string, string> reverseSymbols;

        /// <summary>Caractère d'un symbole nommé : "Delta" -> "Δ", sinon null.</summary>
        public static string SymbolChar(string name)
        {
            string[] v;
            return name != null && Symbols.TryGetValue(name, out v) ? v[0] : null;
        }

        /// <summary>Nom de commande d'un caractère : "Δ" -> "Delta", sinon null (le nom le plus long quand il y en a plusieurs).</summary>
        public static string SymbolCommand(string ch)
        {
            if (reverseSymbols == null)
            {
                Dictionary<string, string> r = new Dictionary<string, string>();
                foreach (KeyValuePair<string, string[]> kv in Symbols)
                {
                    string cur;
                    if (!r.TryGetValue(kv.Value[0], out cur) || kv.Key.Length > cur.Length) r[kv.Value[0]] = kv.Key;
                }
                reverseSymbols = r;
            }
            string name;
            return ch != null && reverseSymbols.TryGetValue(ch, out name) ? name : null;
        }

        // ------------------------------------------------------------------
        public static FrameworkElement Build(string latex, Color color, double size)
        {
            MBox b;
            try { b = new Parser(latex ?? "").Parse(size); }
            catch (Exception) { b = TextBox("formule invalide", size * 0.6, false); }
            if (b.W <= 0) b = TextBox(" ", size, false);
            double pad = size * 0.15;
            Path p = new Path();
            b.G.Freeze();
            p.Data = b.G;
            SolidColorBrush br = new SolidColorBrush(color);
            br.Freeze();
            p.Fill = br;
            Canvas c = new Canvas();
            c.Width = Math.Max(1, b.W + 2 * pad);
            c.Height = Math.Max(1, b.A + b.D + 2 * pad);
            Canvas.SetLeft(p, pad);
            Canvas.SetTop(p, pad + b.A);
            c.Children.Add(p);
            return c;
        }

        // ---------------------------- primitives ---------------------------
        static FormattedText Ft(string s, Typeface tf, double size)
        {
#pragma warning disable 618
            return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, size, Brushes.Black);
#pragma warning restore 618
        }

        public static MBox TextBox(string s, double size, bool italic)
        {
            return Glyphs(s, italic ? Italic : Upright, size, italic);
        }

        static MBox Glyphs(string s, Typeface tf, double size, bool italic)
        {
            if (string.IsNullOrEmpty(s)) return MBox.Space(0);
            FormattedText ft = Ft(s, tf, size);
            Geometry g = ft.BuildGeometry(new Point(0, -ft.Baseline));
            MBox b = new MBox();
            b.Add(g, 0, 0);
            b.W = ft.WidthIncludingTrailingWhitespace + (italic ? size * 0.05 : 0);
            Rect r = g.Bounds;
            if (r.IsEmpty) { b.A = size * 0.45; b.D = 0; }
            else
            {
                b.A = Math.Max(-r.Top, size * 0.45);
                b.D = Math.Max(r.Bottom, 0);
            }
            return b;
        }

        static double Axis(double size) { return 0.25 * size; }
        static double Rule(double size) { return Math.Max(1.0, 0.055 * size); }

        static MBox Frac(MBox num, MBox den, double size)
        {
            double axis = Axis(size), t = Rule(size), gap = 0.13 * size, pad = 0.12 * size;
            double w = Math.Max(num.W, den.W) + 2 * pad;
            MBox b = new MBox();
            double numBase = -(axis + t / 2 + gap + num.D);
            double denBase = -axis + t / 2 + gap + den.A;
            b.Add(num, (w - num.W) / 2, numBase);
            b.Add(den, (w - den.W) / 2, denBase);
            b.Add(new RectangleGeometry(new Rect(pad * 0.4, -axis - t / 2, w - pad * 0.8, t)), 0, 0);
            b.W = w;
            b.A = -numBase + num.A;
            b.D = denBase + den.D;
            return b;
        }

        static MBox Sqrt(MBox c, MBox idx, double size)
        {
            double t = Rule(size), g = 0.12 * size;
            double top = -(c.A + g + t);
            double bot = c.D + 0.1 * size;
            double h = bot - top;
            double rw = 0.5 * size;
            double x0 = idx != null ? Math.Max(0, idx.W - 0.2 * size) : 0;
            StreamGeometry sg = new StreamGeometry();
            using (StreamGeometryContext ctx = sg.Open())
            {
                ctx.BeginFigure(new Point(x0, top + 0.6 * h), false, false);
                ctx.LineTo(new Point(x0 + 0.14 * size, top + 0.52 * h), true, true);
                ctx.LineTo(new Point(x0 + 0.3 * size, bot), true, true);
                ctx.LineTo(new Point(x0 + rw, top + t / 2), true, true);
                ctx.LineTo(new Point(x0 + rw + c.W + 0.1 * size, top + t / 2), true, true);
            }
            Pen pen = new Pen(Brushes.Black, t);
            pen.LineJoin = PenLineJoin.Round;
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Flat;
            MBox b = new MBox();
            b.Add(sg.GetWidenedPathGeometry(pen), 0, 0);
            b.Add(c, x0 + rw + 0.06 * size, 0);
            if (idx != null) b.Add(idx, 0, top + 0.5 * h - idx.D - 0.05 * size);
            b.W = x0 + rw + c.W + 0.16 * size;
            b.A = Math.Max(-top + t, idx != null ? -(top + 0.5 * h - idx.D - 0.05 * size) + idx.A : 0);
            b.D = bot + t / 2;
            return b;
        }

        static MBox Scripts(MBox b, MBox sup, MBox sub, double size, bool limits)
        {
            MBox r = new MBox();
            if (limits)
            {
                double w = Math.Max(b.W, Math.Max(sup != null ? sup.W : 0, sub != null ? sub.W : 0));
                r.Add(b, (w - b.W) / 2, 0);
                r.A = b.A; r.D = b.D;
                if (sup != null)
                {
                    double y = -(b.A + 0.12 * size + sup.D);
                    r.Add(sup, (w - sup.W) / 2, y);
                    r.A = -y + sup.A;
                }
                if (sub != null)
                {
                    double y = b.D + 0.12 * size + sub.A;
                    r.Add(sub, (w - sub.W) / 2, y);
                    r.D = y + sub.D;
                }
                r.W = w;
                return r;
            }
            double u = 0, v = 0;
            if (sup != null) u = Math.Max(0.42 * size, b.A - 0.28 * size);
            if (sub != null) v = Math.Max(0.2 * size, b.D + 0.08 * size);
            if (sup != null && sub != null)
            {
                double gapNow = (v - sub.A) - (-u + sup.D);
                double need = 0.12 * size;
                if (gapNow < need) v += need - gapNow;
            }
            r.Add(b, 0, 0);
            r.A = b.A; r.D = b.D;
            double extra = 0;
            if (sup != null)
            {
                r.Add(sup, b.W + 0.03 * size, -u);
                r.A = Math.Max(r.A, u + sup.A);
                extra = Math.Max(extra, sup.W + 0.03 * size);
            }
            if (sub != null)
            {
                r.Add(sub, b.W, v);
                r.D = Math.Max(r.D, v + sub.D);
                extra = Math.Max(extra, sub.W);
            }
            r.W = b.W + extra + 0.04 * size;
            return r;
        }

        static MBox BigOp(string ch, double size, bool integral)
        {
            double gs = integral ? 1.55 * size : 1.35 * size;
            FormattedText ft = Ft(ch, Symbol, gs);
            Geometry g = ft.BuildGeometry(new Point(0, -ft.Baseline));
            Rect r = g.Bounds;
            MBox b = new MBox();
            if (r.IsEmpty) { b.W = gs * 0.6; b.A = gs * 0.5; return b; }
            double dy = -Axis(size) - (r.Top + r.Height / 2);
            b.Add(g, -r.Left + 0.05 * size, dy);
            b.W = r.Width + (integral ? 0.25 : 0.15) * size;
            b.A = -(r.Top + dy);
            b.D = r.Bottom + dy;
            return b;
        }

        static MBox Delim(string ch, double half, double size)
        {
            MBox b = new MBox();
            if (ch == "." || ch == "") { b.W = 0.08 * size; return b; }
            FormattedText ft = Ft(ch, Symbol, size);
            Geometry g = ft.BuildGeometry(new Point(0, 0));
            Rect r = g.Bounds;
            if (r.IsEmpty) { b.W = 0.3 * size; return b; }
            double H = 2 * half;
            double sy = Math.Max(1.0, H / r.Height);
            double sx = Math.Min(1.7, 1 + (sy - 1) * 0.22);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(new TranslateTransform(-r.Left, -(r.Top + r.Height / 2)));
            tg.Children.Add(new ScaleTransform(sx, sy));
            tg.Children.Add(new TranslateTransform(0.06 * size, -Axis(size)));
            GeometryGroup gg = new GeometryGroup();
            gg.FillRule = FillRule.Nonzero;
            gg.Children.Add(g);
            gg.Transform = tg;
            b.Add(gg, 0, 0);
            b.W = r.Width * sx + 0.12 * size;
            double hh = r.Height * sy / 2;
            b.A = hh + Axis(size);
            b.D = hh - Axis(size);
            return b;
        }

        static MBox Fenced(string l, MBox c, string rgt, double size)
        {
            double axis = Axis(size);
            double half = Math.Max(Math.Max(c.A - axis, c.D + axis) + 0.08 * size, 0.5 * size);
            MBox L = Delim(l, half, size), R = Delim(rgt, half, size);
            MBox b = new MBox();
            b.Add(L, 0, 0);
            b.Add(c, L.W + 0.04 * size, 0);
            b.Add(R, L.W + c.W + 0.08 * size, 0);
            b.W = L.W + c.W + R.W + 0.08 * size;
            b.A = Math.Max(c.A, Math.Max(L.A, R.A));
            b.D = Math.Max(c.D, Math.Max(L.D, R.D));
            return b;
        }

        static MBox Accent(string kind, MBox c, double size)
        {
            double t = Rule(size);
            double y = -(c.A + 0.1 * size);
            MBox b = new MBox();
            b.Add(c, 0, 0);
            double x1 = c.W * 0.08, x2 = c.W * 0.92 - 0.04 * size;
            if (x2 - x1 < 0.3 * size) { double m = (x1 + x2) / 2; x1 = m - 0.17 * size; x2 = m + 0.17 * size; }
            Pen pen = new Pen(Brushes.Black, t);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;
            StreamGeometry sg = new StreamGeometry();
            double top = y;
            using (StreamGeometryContext ctx = sg.Open())
            {
                if (kind == "vec")
                {
                    top = y - 0.1 * size;
                    ctx.BeginFigure(new Point(x1, y), false, false);
                    ctx.LineTo(new Point(x2, y), true, true);
                    ctx.BeginFigure(new Point(x2 - 0.14 * size, y - 0.1 * size), false, false);
                    ctx.LineTo(new Point(x2, y), true, true);
                    ctx.LineTo(new Point(x2 - 0.14 * size, y + 0.1 * size), true, true);
                }
                else if (kind == "hat")
                {
                    double m = (x1 + x2) / 2;
                    top = y - 0.12 * size;
                    ctx.BeginFigure(new Point(m - 0.18 * size, y + 0.02 * size), false, false);
                    ctx.LineTo(new Point(m, y - 0.12 * size), true, true);
                    ctx.LineTo(new Point(m + 0.18 * size, y + 0.02 * size), true, true);
                }
                else if (kind == "underline")
                {
                    double yy = c.D + 0.1 * size;
                    ctx.BeginFigure(new Point(0, yy), false, false);
                    ctx.LineTo(new Point(c.W, yy), true, true);
                }
                else if (kind == "dot")
                {
                    double m = (x1 + x2) / 2;
                    ctx.BeginFigure(new Point(m, y), false, false);
                    ctx.LineTo(new Point(m + 0.01, y), true, true);
                    pen = new Pen(Brushes.Black, t * 2.2);
                    pen.StartLineCap = PenLineCap.Round;
                    pen.EndLineCap = PenLineCap.Round;
                }
                else
                {
                    ctx.BeginFigure(new Point(x1, y), false, false);
                    ctx.LineTo(new Point(x2, y), true, true);
                }
            }
            b.Add(sg.GetWidenedPathGeometry(pen), 0, 0);
            b.W = c.W;
            b.A = kind == "underline" ? c.A : Math.Max(c.A, -top + t);
            b.D = kind == "underline" ? c.D + 0.1 * size + t : c.D;
            return b;
        }

        // ------------------------------ analyseur ---------------------------
        class Item
        {
            public MBox Box;
            public string Cls = "ord";
            public MBox Sup, Sub;
            public bool Limits;
        }

        class Parser
        {
            readonly string s;
            int i;
            int depth;

            public Parser(string text) { s = text; }

            public MBox Parse(double size) { return Row(size, '\0', false); }

            bool AtCmd(string name)
            {
                if (i >= s.Length || s[i] != '\\') return false;
                int n = name.Length;
                if (i + 1 + n > s.Length || string.CompareOrdinal(s, i + 1, name, 0, n) != 0) return false;
                return i + 1 + n >= s.Length || !char.IsLetter(s[i + 1 + n]);
            }

            void SkipSpaces()
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            }

            MBox Row(double size, char stop, bool untilRight)
            {
                if (++depth > 60) throw new InvalidOperationException("trop imbriqué");
                List<Item> items = new List<Item>();
                while (i < s.Length)
                {
                    char ch = s[i];
                    if (stop != '\0' && ch == stop) { i++; break; }
                    if (ch == '}' && stop != '}') { i++; continue; }
                    if (untilRight && AtCmd("right")) break;
                    if (ch == '^' || ch == '_')
                    {
                        i++;
                        if (items.Count == 0) { Item e = new Item(); e.Box = MBox.Space(0); items.Add(e); }
                        Item last = items[items.Count - 1];
                        MBox arg = Arg(Math.Max(size * 0.7, 6));
                        if (ch == '^') last.Sup = arg; else last.Sub = arg;
                        continue;
                    }
                    Item it = Atom(size);
                    if (it != null) items.Add(it);
                }
                depth--;
                return Assemble(items, size);
            }

            MBox Arg(double size)
            {
                SkipSpaces();
                if (i >= s.Length) return MBox.Space(0);
                if (s[i] == '{') { i++; return Row(size, '}', false); }
                Item it = Atom(size);
                return it != null ? it.Box : MBox.Space(0);
            }

            string ReadName()
            {
                int st = i;
                if (i < s.Length && char.IsLetter(s[i]))
                {
                    while (i < s.Length && char.IsLetter(s[i])) i++;
                }
                else if (i < s.Length) i++;
                return s.Substring(st, i - st);
            }

            string ReadRawGroup()
            {
                SkipSpaces();
                if (i >= s.Length || s[i] != '{') return "";
                int lvl = 0;
                StringBuilder sb = new StringBuilder();
                i++;
                while (i < s.Length)
                {
                    char c = s[i++];
                    if (c == '{') lvl++;
                    else if (c == '}') { if (lvl == 0) break; lvl--; }
                    sb.Append(c);
                }
                return sb.ToString();
            }

            string ReadDelim()
            {
                SkipSpaces();
                if (i >= s.Length) return ".";
                if (s[i] == '\\')
                {
                    i++;
                    string n = ReadName();
                    if (n == "{" || n == "lbrace") return "{";
                    if (n == "}" || n == "rbrace") return "}";
                    if (n == "langle") return "⟨";
                    if (n == "rangle") return "⟩";
                    if (n == "|" || n == "Vert") return "‖";
                    if (n == "vert") return "|";
                    if (n == "lfloor") return "⌊";
                    if (n == "rfloor") return "⌋";
                    if (n == "lceil") return "⌈";
                    if (n == "rceil") return "⌉";
                    return ".";
                }
                return s[i++].ToString();
            }

            Item Make(MBox b, string cls)
            {
                Item it = new Item();
                it.Box = b;
                it.Cls = cls;
                return it;
            }

            Item Atom(double size)
            {
                char ch = s[i];
                if (char.IsWhiteSpace(ch)) { i++; return null; }
                if (ch == '{') { i++; return Make(Row(size, '}', false), "ord"); }
                if (ch == '\\') { i++; return Command(ReadName(), size); }
                if (char.IsDigit(ch) || ((ch == '.' || ch == ',') && i + 1 < s.Length && char.IsDigit(s[i + 1]) && i > 0 && char.IsDigit(s[i - 1])))
                {
                    int st = i;
                    while (i < s.Length && (char.IsDigit(s[i]) || ((s[i] == '.' || s[i] == ',') && i + 1 < s.Length && char.IsDigit(s[i + 1])))) i++;
                    return Make(TextBox(s.Substring(st, i - st), size, false), "ord");
                }
                i++;
                if (char.IsLetter(ch))
                {
                    bool it = char.IsLower(ch) || (ch < 128);
                    if (ch >= 0x391 && ch <= 0x3A9) it = false;   // majuscules grecques droites
                    return Make(TextBox(ch.ToString(), size, it), "ord");
                }
                switch (ch)
                {
                    case '+': return Make(Glyphs("+", Symbol, size, false), "bin");
                    case '-': return Make(Glyphs("−", Symbol, size, false), "bin");
                    case '−': return Make(Glyphs("−", Symbol, size, false), "bin");
                    case '*': return Make(Glyphs("·", Symbol, size, false), "bin");
                    case '×': case '÷': case '±': case '·': return Make(Glyphs(ch.ToString(), Symbol, size, false), "bin");
                    case '=': case '<': case '>': case '≤': case '≥': case '≠': case '≈': case '→': case '⇒': case '∝': case '≡':
                        return Make(Glyphs(ch.ToString(), Symbol, size, false), "rel");
                    case ':': return Make(Glyphs(":", Upright, size, false), "rel");
                    case ',': case ';': return Make(Glyphs(ch.ToString(), Upright, size, false), "punct");
                    case '(': case '[': return Make(Glyphs(ch.ToString(), Symbol, size, false), "open");
                    case ')': case ']': case '!': return Make(Glyphs(ch.ToString(), Symbol, size, false), "close");
                    case '\'': return Make(Glyphs("′", Symbol, size, false), "ord");
                    case '~': return Make(MBox.Space(0.3 * size), "ord");
                    case '&': return null;
                }
                return Make(Glyphs(ch.ToString(), Symbol, size, false), "ord");
            }

            Item Command(string name, double size)
            {
                switch (name)
                {
                    case "frac": case "dfrac": case "tfrac":
                    {
                        double fs = depth > 1 ? size * 0.8 : size * 0.9;
                        MBox n = Arg(fs);
                        MBox d = Arg(fs);
                        return Make(Frac(n, d, size), "ord");
                    }
                    case "sqrt":
                    {
                        SkipSpaces();
                        MBox idx = null;
                        if (i < s.Length && s[i] == '[') { i++; idx = Row(size * 0.55, ']', false); }
                        MBox c = Arg(size);
                        return Make(Sqrt(c, idx, size), "ord");
                    }
                    case "left":
                    {
                        string l = ReadDelim();
                        MBox c = Row(size, '\0', true);
                        string r = ".";
                        if (AtCmd("right")) { i += 6; r = ReadDelim(); }
                        return Make(Fenced(l, c, r, size), "ord");
                    }
                    case "right": ReadDelim(); return null;
                    case "bar": case "overline": return Make(Accent("bar", Arg(size), size), "ord");
                    case "vec": case "overrightarrow": return Make(Accent("vec", Arg(size), size), "ord");
                    case "hat": case "widehat": return Make(Accent("hat", Arg(size), size), "ord");
                    case "dot": return Make(Accent("dot", Arg(size), size), "ord");
                    case "underline": return Make(Accent("underline", Arg(size), size), "ord");
                    case "text": case "mathrm": case "textrm": case "mbox": case "operatorname": case "textup":
                        return Make(TextBox(ReadRawGroup(), size, false), "ord");
                    case "textit": case "mathit":
                        return Make(TextBox(ReadRawGroup(), size, true), "ord");
                    case "mathbf": case "boldsymbol": case "mathcal": case "mathbb": case "displaystyle": case "textstyle":
                        return Make(Arg(size), "ord");
                    case "quad": return Make(MBox.Space(size), "space");
                    case "qquad": return Make(MBox.Space(2 * size), "space");
                    case ",": return Make(MBox.Space(0.17 * size), "space");
                    case ":": case ">": return Make(MBox.Space(0.22 * size), "space");
                    case ";": return Make(MBox.Space(0.28 * size), "space");
                    case " ": return Make(MBox.Space(0.25 * size), "space");
                    case "!": return Make(MBox.Space(-0.12 * size), "space");
                    case "\\": return Make(MBox.Space(0.5 * size), "space");
                    case "{": case "}": case "%": case "$": case "#": case "&": case "_":
                        return Make(Glyphs(name, Upright, size, false), name == "{" ? "open" : (name == "}" ? "close" : "ord"));
                    case "sum": return Op("∑", size, true, false);
                    case "prod": return Op("∏", size, true, false);
                    case "bigcup": return Op("⋃", size, true, false);
                    case "bigcap": return Op("⋂", size, true, false);
                    case "int": return Op("∫", size, false, true);
                    case "iint": return Op("∬", size, false, true);
                    case "iiint": return Op("∭", size, false, true);
                    case "oint": return Op("∮", size, false, true);
                }
                if (Functions.Contains(name))
                {
                    Item f = Make(TextBox(name, size, false), "fn");
                    f.Limits = LimitFunctions.Contains(name);
                    return f;
                }
                string[] sym;
                if (Symbols.TryGetValue(name, out sym))
                {
                    bool italic = sym[1] == "ord" && sym[0].Length == 1 && char.IsLower(sym[0][0]) && char.IsLetter(sym[0][0]);
                    MBox b = italic ? TextBox(sym[0], size, true) : Glyphs(sym[0], Symbol, size, false);
                    return Make(b, sym[1]);
                }
                return Make(TextBox("\\" + name, size, false), "ord");
            }

            Item Op(string ch, double size, bool limits, bool integral)
            {
                Item it = Make(BigOp(ch, size, integral), "op");
                it.Limits = limits;
                return it;
            }

            MBox Assemble(List<Item> items, double size)
            {
                MBox row = new MBox();
                double x = 0;
                string prev = null;
                for (int k = 0; k < items.Count; k++)
                {
                    Item it = items[k];
                    MBox b = it.Box;
                    if (it.Sup != null || it.Sub != null)
                        b = Scripts(b, it.Sup, it.Sub, size, it.Limits);
                    string cls = it.Cls;
                    if (cls == "bin" && (prev == null || prev == "bin" || prev == "rel" || prev == "open" || prev == "punct" || prev == "op"))
                        cls = "ord";
                    if (cls == "bin" && k == items.Count - 1) cls = "ord";
                    double sp = 0;
                    if (prev != null && cls != "space" && prev != "space")
                    {
                        if (cls == "rel" || prev == "rel") sp = 0.28 * size;
                        else if (cls == "bin" || prev == "bin") sp = 0.22 * size;
                        else if (prev == "punct") sp = 0.17 * size;
                        else if (prev == "fn" && cls != "open") sp = 0.17 * size;
                        else if (prev == "op") sp = 0.08 * size;
                        else if (cls == "fn" || cls == "op") sp = 0.12 * size;
                    }
                    x += sp;
                    row.Add(b, x, 0);
                    x += b.W;
                    row.A = Math.Max(row.A, b.A);
                    row.D = Math.Max(row.D, b.D);
                    prev = cls;
                }
                row.W = Math.Max(0, x);
                return row;
            }
        }
    }
}
