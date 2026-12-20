// =====================================================================
//  Foad Pen : préparation des fichiers SVG avant affichage.
//
//  1. <use> : chaque réutilisation est remplacée par une copie de l'élément
//     visé (souvent rangé dans <defs> ou <symbol>), dans un groupe qui porte
//     la position, la transformation et les styles du <use>.
//     Prudence :
//       - seules les références internes (#identifiant) sont suivies ; une
//         référence vers un autre fichier ou une adresse web n'est JAMAIS
//         chargée : elle est signalée ;
//       - une référence circulaire est signalée et coupée ;
//       - profondeur (16 niveaux) et volume (20 000 éléments copiés) sont
//         bornés, contre les fichiers piégés qui se démultiplient.
//  2. Inventaire de ce que l'affichage ne sait toujours pas rendre (masque,
//     filtre complexe, image externe...) : rien n'est omis sans être signalé.
//  Les autres préparations (CSS, flèches, texte multiligne...) : SvgPrepare.cs.
//
//  Aucune dépendance WPF : ce fichier se teste seul.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;

namespace FoadPen
{
    /// <summary>Ce qui n'a pas pu être affiché, sans doublon, dans l'ordre de découverte.</summary>
    public class SvgReport
    {
        public readonly List<string> Issues = new List<string>();
        public void Add(string issue) { if (!Issues.Contains(issue)) Issues.Add(issue); }
        public bool IsEmpty { get { return Issues.Count == 0; } }
    }

    public static class SvgExpand
    {
        public const int MaxDepth = 16;
        public const int MaxCopiedNodes = 20000;
        const string XLinkNs = "http://www.w3.org/1999/xlink";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Éléments jamais dessinés directement (seulement par référence, ou pas du tout).</summary>
        public static readonly HashSet<string> NonRendered = new HashSet<string>(new string[] {
            "defs", "title", "desc", "metadata", "style", "script", "symbol", "clipPath", "mask",
            "linearGradient", "radialGradient", "pattern", "marker", "filter", "sodipodi:namedview", "namedview" });

        /// <summary>Éléments que l'affichage sait dessiner ou parcourir.</summary>
        public static readonly HashSet<string> Supported = new HashSet<string>(new string[] {
            "svg", "g", "a", "rect", "circle", "ellipse", "line", "polyline", "polygon", "path", "text", "use", "image", "switch" });

        /// <summary>Lecture sûre : pas de DTD, aucune ressource externe résolue.</summary>
        public static XmlDocument LoadSafe(string svg)
        {
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            XmlReaderSettings rs = new XmlReaderSettings();
            rs.DtdProcessing = DtdProcessing.Ignore;
            rs.XmlResolver = null;
            using (XmlReader xr = XmlReader.Create(new System.IO.StringReader(svg ?? ""), rs)) doc.Load(xr);
            return doc;
        }

        // ==================================================================
        //  <use>
        // ==================================================================
        /// <summary>Remplace les &lt;use&gt; ; garde l'index des identifiants pour d'autres passes.</summary>
        public class UseExpander
        {
            internal readonly Dictionary<string, XmlElement> Ids = new Dictionary<string, XmlElement>();
            internal readonly SvgReport Report;
            internal readonly XmlDocument Doc;
            internal int Copied;
            internal double RootW = 800, RootH = 600;

            public UseExpander(XmlDocument doc, SvgReport report)
            {
                Doc = doc;
                Report = report;
                XmlElement root = doc.DocumentElement;
                if (root == null) return;
                SvgPrepare.RootSize(root, out RootW, out RootH);
                foreach (XmlNode n in root.SelectNodes("//*[@id]"))
                {
                    XmlElement el = (XmlElement)n;
                    string id = el.GetAttribute("id");
                    if (Ids.ContainsKey(id)) report.Add("identifiant en double : #" + id + " (le premier est utilisé)");
                    else Ids[id] = el;
                }
            }

            /// <summary>Tout le document.</summary>
            public void ExpandAll()
            {
                XmlElement root = Doc.DocumentElement;
                if (root == null) return;
                HashSet<string> active = new HashSet<string>();
                string rootId = root.GetAttribute("id");
                if (rootId.Length > 0) active.Add(rootId);
                ExpandIn(root, this, active, 0);
            }

            /// <summary>Un morceau ajouté après coup (contenu d'une pointe de flèche...).</summary>
            public void Expand(XmlElement container)
            {
                ExpandIn(container, this, new HashSet<string>(), 1);
            }
        }

        /// <summary>Remplace tous les &lt;use&gt; affichables par des copies de leur cible.</summary>
        public static void ExpandUses(XmlDocument doc, SvgReport report)
        {
            new UseExpander(doc, report).ExpandAll();
        }

        static void ExpandIn(XmlElement container, UseExpander ctx, HashSet<string> active, int depth)
        {
            List<XmlElement> children = new List<XmlElement>();
            foreach (XmlNode n in container.ChildNodes) { XmlElement e = n as XmlElement; if (e != null) children.Add(e); }
            foreach (XmlElement child in children)
            {
                string tag = child.LocalName;
                if (NonRendered.Contains(tag)) continue;
                if (tag == "use") { ReplaceUse(child, ctx, active, depth); continue; }
                string id = child.GetAttribute("id");
                bool pushed = id.Length > 0 && active.Add(id);   // une référence vers un ancêtre serait circulaire
                ExpandIn(child, ctx, active, depth);
                if (pushed) active.Remove(id);
            }
        }

        static string Href(XmlElement use)
        {
            string h = use.GetAttribute("href", XLinkNs);
            if (string.IsNullOrEmpty(h)) h = use.GetAttribute("href");
            return (h ?? "").Trim();
        }

        static void Drop(XmlElement use, UseExpander ctx, string issue)
        {
            ctx.Report.Add(issue);
            if (use.ParentNode != null) use.ParentNode.RemoveChild(use);
        }

        static void ReplaceUse(XmlElement use, UseExpander ctx, HashSet<string> active, int depth)
        {
            string href = Href(use);
            if (href.Length == 0) { Drop(use, ctx, "<use> sans référence : ignoré"); return; }
            if (!href.StartsWith("#"))
            {
                // autre fichier, adresse web, data: ... jamais chargé
                Drop(use, ctx, "référence externe non chargée : " + Short(href));
                return;
            }
            string id = href.Substring(1);
            XmlElement target;
            if (!ctx.Ids.TryGetValue(id, out target)) { Drop(use, ctx, "référence introuvable : #" + id); return; }
            if (active.Contains(id)) { Drop(use, ctx, "référence circulaire coupée : #" + id); return; }
            if (depth >= MaxDepth) { Drop(use, ctx, "réutilisations trop imbriquées (plus de " + MaxDepth + " niveaux) : arrêt"); return; }
            string ttag = target.LocalName;
            if (ttag != "symbol" && (NonRendered.Contains(ttag) || !Supported.Contains(ttag)))
            {
                Drop(use, ctx, "<use> vers un élément non affichable : <" + ttag + ">");
                return;
            }
            int n = CountNodes(target);
            if (ctx.Copied + n > MaxCopiedNodes)
            {
                Drop(use, ctx, "schéma trop lourd : réutilisations arrêtées après " + MaxCopiedNodes + " éléments copiés");
                return;
            }
            ctx.Copied += n;

            // groupe porteur : styles et transformation du <use>, puis décalage x, y
            XmlDocument doc = use.OwnerDocument;
            XmlElement g = doc.CreateElement("g", use.NamespaceURI);
            foreach (XmlAttribute a in use.Attributes)
            {
                string ln = a.LocalName;
                if (ln == "x" || ln == "y" || ln == "width" || ln == "height" || ln == "href" || ln == "id" || a.Prefix == "xmlns" || ln == "xmlns") continue;
                g.SetAttribute(a.LocalName, a.Value);
            }
            double x = Len(use.GetAttribute("x"), 0, ctx.RootW), y = Len(use.GetAttribute("y"), 0, ctx.RootH);
            string t = use.GetAttribute("transform");
            if (x != 0 || y != 0) t = (t + " translate(" + F(x) + "," + F(y) + ")").Trim();

            XmlElement copy = (XmlElement)target.CloneNode(true);
            copy.RemoveAttribute("id");
            XmlElement content = copy;
            if (ttag == "symbol")
            {
                // un symbole se dessine comme un groupe, mis à l'échelle de son viewBox
                XmlElement sg = doc.CreateElement("g", copy.NamespaceURI);
                foreach (XmlAttribute a in copy.Attributes)
                {
                    string ln = a.LocalName;
                    if (ln == "viewBox" || ln == "preserveAspectRatio" || ln == "x" || ln == "y" || ln == "width" || ln == "height" ||
                        ln == "refX" || ln == "refY" || ln == "id" || a.Prefix == "xmlns" || ln == "xmlns") continue;
                    sg.SetAttribute(a.LocalName, a.Value);
                }
                while (copy.FirstChild != null) sg.AppendChild(copy.FirstChild);
                double[] vb = Nums(target.GetAttribute("viewBox"));
                if (vb.Length == 4 && vb[2] > 0 && vb[3] > 0)
                {
                    double w = Len(use.GetAttribute("width"), ctx.RootW, ctx.RootW);
                    double h = Len(use.GetAttribute("height"), ctx.RootH, ctx.RootH);
                    t = (t + " " + ViewBoxTransform(vb, w, h, target.GetAttribute("preserveAspectRatio"))).Trim();
                }
                content = sg;
            }
            if (t.Length > 0) g.SetAttribute("transform", t);
            g.AppendChild(content);
            use.ParentNode.ReplaceChild(g, use);

            active.Add(id);
            ExpandIn(g, ctx, active, depth + 1);
            active.Remove(id);
        }

        /// <summary>Transformation viewBox -> zone w×h (preserveAspectRatio, « xMidYMid meet » par défaut).</summary>
        public static string ViewBoxTransform(double[] vb, double w, double h, string par)
        {
            par = (par ?? "").Trim();
            double sx = w / vb[2], sy = h / vb[3];
            double tx = 0, ty = 0;
            if (par.StartsWith("none"))
            {
                // échelles indépendantes
            }
            else
            {
                bool slice = par.EndsWith("slice");
                double s = slice ? Math.Max(sx, sy) : Math.Min(sx, sy);
                string align = par.Length >= 8 ? par.Substring(0, 8) : "xMidYMid";
                double fx = align.StartsWith("xMin") ? 0 : (align.StartsWith("xMax") ? 1 : 0.5);
                double fy = align.EndsWith("YMin") ? 0 : (align.EndsWith("YMax") ? 1 : 0.5);
                tx = (w - vb[2] * s) * fx;
                ty = (h - vb[3] * s) * fy;
                sx = sy = s;
            }
            return "translate(" + F(tx) + "," + F(ty) + ") scale(" + F(sx) + "," + F(sy) + ") translate(" + F(-vb[0]) + "," + F(-vb[1]) + ")";
        }

        static int CountNodes(XmlNode n)
        {
            int c = 1;
            foreach (XmlNode k in n.ChildNodes) c += CountNodes(k);
            return c;
        }

        static string Short(string s) { return s.Length > 60 ? s.Substring(0, 57) + "..." : s; }

        // ==================================================================
        //  Inventaire de ce qui ne sera pas affiché
        // ==================================================================
        public static void Scan(XmlDocument doc, SvgReport report)
        {
            XmlElement root = doc.DocumentElement;
            if (root == null) return;
            ScanIn(root, report, SvgPrepare.Index(doc));
        }

        static void ScanIn(XmlElement e, SvgReport report, Dictionary<string, XmlElement> ids)
        {
            foreach (XmlNode n in e.ChildNodes)
            {
                XmlElement el = n as XmlElement;
                if (el == null) continue;
                string tag = el.LocalName;
                if (NonRendered.Contains(tag)) continue;
                CheckAttributes(el, report, ids);
                if (tag == "image")
                {
                    string err;
                    string href = el.GetAttribute("href", XLinkNs);
                    if (string.IsNullOrEmpty(href)) href = el.GetAttribute("href");
                    if (SvgPrepare.DecodeDataImage(href, out err) == null) report.Add(err);
                    continue;
                }
                if (tag == "text") continue;
                if (!Supported.Contains(tag)) { report.Add("élément non pris en charge : <" + tag + ">"); continue; }
                ScanIn(el, report, ids);
            }
        }

        static readonly HashSet<string> Groups = new HashSet<string>(new[] { "g", "a", "svg", "switch" });

        static void CheckAttributes(XmlElement el, SvgReport report, Dictionary<string, XmlElement> ids)
        {
            foreach (string prop in new[] { "fill", "stroke" })
            {
                string v = SvgPrepare.Prop(el, prop);
                if (!v.StartsWith("url(")) continue;
                XmlElement t = SvgPrepare.Target(v, ids, report, null);
                if (t == null) continue;
                if (t.LocalName == "pattern")
                {
                    if (PatternChain(t, ids, "patternContentUnits") == "objectBoundingBox")
                        report.Add("motif dont le contenu suit la taille de la forme : dessiné à sa taille propre");
                }
                else if (t.LocalName != "linearGradient" && t.LocalName != "radialGradient")
                    report.Add("couleur " + v + " : <" + t.LocalName + "> n'est ni un dégradé ni un motif");
            }
            string clip = SvgPrepare.Prop(el, "clip-path");
            if (clip.Length > 0 && clip != "none")
            {
                XmlElement t = SvgPrepare.Target(clip, ids, report, "clipPath");
                if (t != null && Groups.Contains(el.LocalName) && t.GetAttribute("clipPathUnits").Trim() == "objectBoundingBox")
                    report.Add("découpe relative à la taille d'un groupe : ignorée");
            }
            string mask = SvgPrepare.Prop(el, "mask");
            if (mask.Length > 0 && mask != "none") report.Add("masque (mask) ignoré : forme affichée sans fondu");
            string filter = SvgPrepare.Prop(el, "filter");
            if (filter.Length > 0 && filter != "none")
            {
                XmlElement t = SvgPrepare.Target(filter, ids, report, "filter");
                if (t != null && SvgPrepare.ReadFilter(t) == null) report.Add("filtre complexe ignoré (seuls le flou et l'ombre portée sont rendus)");
            }
        }

        static string PatternChain(XmlElement p, Dictionary<string, XmlElement> ids, string attr)
        {
            HashSet<XmlElement> seen = new HashSet<XmlElement>();
            for (int k = 0; p != null && k < 16 && seen.Add(p); k++)
            {
                if (p.HasAttribute(attr)) return p.GetAttribute(attr).Trim();
                string h = p.GetAttribute("href", XLinkNs);
                if (string.IsNullOrEmpty(h)) h = p.GetAttribute("href");
                XmlElement next = null;
                if (h != null && h.StartsWith("#")) ids.TryGetValue(h.Substring(1), out next);
                p = next;
            }
            return "";
        }

        // ------------------------------------------------------------------
        static string F(double v) { if (v == 0) v = 0; return v.ToString("0.######", Inv); }   // jamais "-0"

        /// <summary>Longueur SVG ; "50%" se lit par rapport à la référence donnée.</summary>
        static double Len(string s, double def, double reference)
        {
            if (string.IsNullOrEmpty(s)) return def;
            Match m = Regex.Match(s, @"-?\d*\.?\d+(?:[eE][-+]?\d+)?");
            double r;
            if (!m.Success || !double.TryParse(m.Value, NumberStyles.Float, Inv, out r)) return def;
            return s.Trim().EndsWith("%") ? reference * r / 100 : r;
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
