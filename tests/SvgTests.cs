// =====================================================================
//  Foad Pen : tests de l'import SVG (réutilisations <use>, signalements).
//
//  Programme séparé (tests\SvgTests.exe), compilé par tests\tester-svg.bat.
//  Il ne lance pas Foad Pen, n'ouvre aucune fenêtre, n'écrit aucun fichier
//  et ne fait AUCUN accès réseau : les références externes des fichiers de
//  test pointent vers des adresses qui ne doivent jamais être chargées.
//
//  1. Préparation (XML seul) : <use> remplacés, cycles, profondeur, volume,
//     références externes ou introuvables, symboles, inventaire.
//  2. Schémas intégrés : rien ne change, rien n'est signalé.
//  3. Sous Windows : dessin réel (le cercle de <defs> est bien peint),
//     pastille présente seulement quand quelque chose manque.
// =====================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
#if !NO_WPF
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
#endif

namespace FoadPen.Tests
{
    public static class SvgTests
    {
        static int passed, failed;

        const string Head = "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" viewBox=\"0 0 200 100\">";

        // le cas observé : un cercle dans <defs>, réutilisé par <use>
        public const string DefsUse = Head +
            "<rect width=\"200\" height=\"100\" fill=\"#f4f4f4\"/>" +
            "<defs><circle id=\"c\" cx=\"0\" cy=\"0\" r=\"30\" fill=\"#d01010\"/></defs>" +
            "<use href=\"#c\" x=\"60\" y=\"50\"/></svg>";

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("== 1. Préparation des <use> et inventaire (XML seul)");
            Expansion();
            Console.WriteLine("== 1b. CSS, <switch>, <svg> imbriqué, lignes de texte, flèches, dégradés, filtres, images");
            Features();
            Console.WriteLine("== 2. Schémas intégrés : inchangés, rien de signalé");
            string dir = args.Length > 0 ? args[0] : Path.Combine("assets", "schemas");
            BuiltIn(dir);
#if !NO_WPF
            Console.WriteLine("== 3. Dessin réel (WPF, sans fenêtre)");
            Rendering(dir);
#endif
            Console.WriteLine();
            Console.WriteLine(failed == 0 ? "RÉSULTAT : " + passed + " vérifications réussies."
                                          : "RÉSULTAT : " + failed + " échec(s), " + passed + " réussite(s).");
            return failed == 0 ? 0 : 1;
        }

        static void Check(bool ok, string what, string why)
        {
            if (ok) { passed++; return; }
            failed++;
            Console.WriteLine("  ÉCHEC  " + what);
            Console.WriteLine("         " + why);
        }

        static XmlDocument Prepare(string svg, out SvgReport r)
        {
            r = new SvgReport();
            XmlDocument doc = SvgExpand.LoadSafe(svg);
            SvgPrepare.Run(doc, r);
            return doc;
        }

        static int Count(XmlDocument d, string tag) { return d.SelectNodes("//*[local-name()='" + tag + "']").Count; }

        static bool Has(SvgReport r, string part) { return r.Issues.Any(i => i.Contains(part)); }

        /// <summary>Éléments rendus (hors defs, symbol...) d'un type donné.</summary>
        static List<XmlElement> Rendered(XmlDocument d, string tag)
        {
            List<XmlElement> l = new List<XmlElement>();
            Collect(d.DocumentElement, tag, l);
            return l;
        }

        static void Collect(XmlElement e, string tag, List<XmlElement> l)
        {
            foreach (XmlNode n in e.ChildNodes)
            {
                XmlElement el = n as XmlElement;
                if (el == null || SvgExpand.NonRendered.Contains(el.LocalName)) continue;
                if (el.LocalName == tag) l.Add(el);
                Collect(el, tag, l);
            }
        }

        // ------------------------------------------------------------------
        static void Expansion()
        {
            SvgReport r;
            XmlDocument d;

            // cas observé
            d = Prepare(DefsUse, out r);
            Check(r.IsEmpty, "defs + use", "signalement inattendu : " + string.Join(" | ", r.Issues));
            Check(Count(d, "use") == 0, "defs + use", "un <use> reste dans le document");
            List<XmlElement> circles = Rendered(d, "circle");
            Check(circles.Count == 1, "defs + use", circles.Count + " cercle(s) affichable(s) au lieu de 1");
            if (circles.Count == 1)
            {
                XmlElement g = (XmlElement)circles[0].ParentNode;
                Check(g.LocalName == "g" && g.GetAttribute("transform") == "translate(60,50)", "defs + use",
                      "position du <use> mal reportée : <" + g.LocalName + " transform=\"" + g.GetAttribute("transform") + "\">");
                Check(!circles[0].HasAttribute("id"), "defs + use", "la copie garde l'identifiant (doublon)");
            }

            // ancienne écriture xlink:href, transformation et style hérités du <use>
            d = Prepare(Head + "<defs><circle id=\"c\" r=\"5\"/></defs>" +
                        "<use xlink:href=\"#c\" transform=\"scale(2)\" x=\"10\" fill=\"blue\"/></svg>", out r);
            circles = Rendered(d, "circle");
            Check(r.IsEmpty && circles.Count == 1, "xlink:href", "non suivi : " + string.Join(" | ", r.Issues));
            if (circles.Count == 1)
            {
                XmlElement g = (XmlElement)circles[0].ParentNode;
                Check(g.GetAttribute("transform") == "scale(2) translate(10,0)", "xlink:href",
                      "ordre des transformations : " + g.GetAttribute("transform"));
                Check(g.GetAttribute("fill") == "blue", "xlink:href", "le style du <use> n'est pas transmis");
            }

            // réutilisation d'un groupe, et <use> dans un élément réutilisé (2 niveaux)
            d = Prepare(Head + "<defs><rect id=\"r\" width=\"4\" height=\"4\"/>" +
                        "<g id=\"pair\"><use href=\"#r\"/><use href=\"#r\" x=\"10\"/></g></defs>" +
                        "<use href=\"#pair\"/><use href=\"#pair\" y=\"20\"/></svg>", out r);
            Check(r.IsEmpty && Rendered(d, "rect").Count == 4, "groupe réutilisé",
                  Rendered(d, "rect").Count + " rectangle(s) au lieu de 4 ; " + string.Join(" | ", r.Issues));
            Check(Rendered(d, "use").Count == 0, "groupe réutilisé", "un <use> imbriqué n'a pas été remplacé");

            // références externes : jamais chargées, signalées
            foreach (string ext in new[] { "autre.svg#c", "https://exemple.invalid/x.svg#c", "file:///C:/Windows/win.ini#a", "data:image/svg+xml,<svg/>" })
            {
                d = Prepare(Head + "<use href=\"" + System.Security.SecurityElement.Escape(ext) + "\"/></svg>", out r);
                Check(Has(r, "référence externe non chargée"), "référence externe " + ext, "non signalée : " + string.Join(" | ", r.Issues));
                Check(Count(d, "use") == 0 && Count(d, "g") == 0, "référence externe " + ext, "quelque chose a été ajouté au dessin");
            }

            // introuvable, vide, vers un élément non affichable
            d = Prepare(Head + "<use href=\"#absent\"/><use/><defs><linearGradient id=\"lg\"/></defs><use href=\"#lg\"/></svg>", out r);
            Check(Has(r, "introuvable : #absent"), "référence introuvable", string.Join(" | ", r.Issues));
            Check(Has(r, "sans référence"), "<use> vide", string.Join(" | ", r.Issues));
            Check(Has(r, "non affichable : <linearGradient>"), "<use> vers un dégradé", string.Join(" | ", r.Issues));

            // cycles : vers soi-même, vers un ancêtre, et cycle croisé a -> b -> a
            d = Prepare(Head + "<use id=\"u\" href=\"#u\"/></svg>", out r);
            Check(Has(r, "") && !r.IsEmpty, "use vers lui-même", "non signalé");
            d = Prepare(Head + "<g id=\"a\"><circle r=\"1\"/><use href=\"#a\"/></g></svg>", out r);
            Check(Has(r, "circulaire coupée : #a") && Rendered(d, "circle").Count == 1, "use vers un ancêtre",
                  Rendered(d, "circle").Count + " cercle(s) ; " + string.Join(" | ", r.Issues));
            d = Prepare(Head + "<defs><g id=\"a\"><use href=\"#b\"/></g><g id=\"b\"><circle r=\"1\"/><use href=\"#a\"/></g></defs>" +
                        "<use href=\"#a\"/></svg>", out r);
            Check(Has(r, "circulaire"), "cycle a -> b -> a", "non signalé : " + string.Join(" | ", r.Issues));
            Check(Rendered(d, "circle").Count == 1, "cycle a -> b -> a", Rendered(d, "circle").Count + " cercle(s) au lieu de 1");

            // profondeur : une chaîne de 30 réutilisations s'arrête à 16 niveaux
            string chain = Head + "<defs><circle id=\"n0\" r=\"1\"/>";
            for (int k = 1; k <= 30; k++) chain += "<g id=\"n" + k + "\"><use href=\"#n" + (k - 1) + "\"/></g>";
            chain += "</defs><use href=\"#n30\"/></svg>";
            d = Prepare(chain, out r);
            Check(Has(r, "trop imbriquées"), "profondeur", "non signalée : " + string.Join(" | ", r.Issues));
            Check(Rendered(d, "circle").Count == 0, "profondeur", "la chaîne a été suivie au-delà de la limite");

            // volume : 8 niveaux de 10 réutilisations = 10^8 cercles ; arrêt à 20 000 éléments copiés
            string bomb = Head + "<defs><circle id=\"b0\" r=\"1\"/>";
            for (int k = 1; k <= 8; k++)
            {
                bomb += "<g id=\"b" + k + "\">";
                for (int j = 0; j < 10; j++) bomb += "<use href=\"#b" + (k - 1) + "\"/>";
                bomb += "</g>";
            }
            bomb += "</defs><use href=\"#b8\"/></svg>";
            DateTime t0 = DateTime.Now;
            d = Prepare(bomb, out r);
            double secs = (DateTime.Now - t0).TotalSeconds;
            int total = d.DocumentElement.SelectNodes("//*").Count;
            Check(Has(r, "trop lourd"), "volume", "non signalé : " + string.Join(" | ", r.Issues));
            Check(total < SvgExpand.MaxCopiedNodes * 2, "volume", total + " éléments dans le document");
            Check(secs < 10, "volume", "préparation trop longue : " + secs.ToString("0.0") + " s");

            // symbole avec viewBox, affiché dans une zone 40×20 (centré, proportions gardées)
            d = Prepare(Head + "<symbol id=\"s\" viewBox=\"0 0 10 10\"><rect width=\"10\" height=\"10\"/></symbol>" +
                        "<use href=\"#s\" x=\"5\" y=\"5\" width=\"40\" height=\"20\"/></svg>", out r);
            List<XmlElement> rects = Rendered(d, "rect");
            Check(r.IsEmpty && rects.Count == 1, "symbole", rects.Count + " rectangle(s) ; " + string.Join(" | ", r.Issues));
            if (rects.Count == 1)
            {
                XmlElement g = (XmlElement)rects[0].ParentNode.ParentNode;
                Check(g.GetAttribute("transform") == "translate(5,5) translate(10,0) scale(2,2) translate(0,0)", "symbole",
                      "mise à l'échelle : " + g.GetAttribute("transform"));
            }
            Check(SvgExpand.ViewBoxTransform(new double[] { 0, 0, 10, 10 }, 40, 20, "none") == "translate(0,0) scale(4,2) translate(0,0)",
                  "preserveAspectRatio none", SvgExpand.ViewBoxTransform(new double[] { 0, 0, 10, 10 }, 40, 20, "none"));
            Check(SvgExpand.ViewBoxTransform(new double[] { 0, 0, 10, 10 }, 40, 20, "xMinYMin slice") == "translate(0,0) scale(4,4) translate(0,0)",
                  "preserveAspectRatio xMinYMin slice", SvgExpand.ViewBoxTransform(new double[] { 0, 0, 10, 10 }, 40, 20, "xMinYMin slice"));

            // inventaire : ce qui reste non affiché est signalé ; ce qui est désormais rendu ne l'est plus
            d = Prepare(Head +
                "<style>.a{fill:red}</style>" +
                "<defs><linearGradient id=\"lg\"><stop offset=\"0\" stop-color=\"red\"/><stop offset=\"1\" stop-color=\"blue\"/></linearGradient>" +
                "<clipPath id=\"cp\"><rect width=\"5\" height=\"5\"/></clipPath>" +
                "<filter id=\"blur\"><feGaussianBlur stdDeviation=\"2\"/></filter>" +
                "<filter id=\"complexe\"><feTurbulence/><feDisplacementMap/></filter>" +
                "<mask id=\"mk\"><rect width=\"5\" height=\"5\" fill=\"white\"/></mask></defs>" +
                "<rect class=\"a\" width=\"5\" height=\"5\" fill=\"url(#lg)\"/>" +
                "<circle r=\"3\" style=\"clip-path:url(#cp)\"/>" +
                "<rect width=\"5\" height=\"5\" filter=\"url(#blur)\"/>" +
                "<rect width=\"5\" height=\"5\" filter=\"url(#complexe)\"/>" +
                "<rect width=\"5\" height=\"5\" mask=\"url(#mk)\"/>" +
                "<line x2=\"5\" stroke=\"black\" marker-end=\"url(#absente)\"/>" +
                "<rect width=\"5\" height=\"5\" fill=\"url(autre.svg#g)\"/>" +
                "<image href=\"photo.png\" width=\"5\" height=\"5\"/>" +
                "<image href=\"data:image/svg+xml;base64,PHN2Zy8+\" width=\"5\" height=\"5\"/>" +
                "<foreignObject width=\"5\" height=\"5\"/>" +
                "<text>a<tspan x=\"0\" dy=\"10\">b</tspan></text></svg>", out r);
            foreach (string part in new[] { "filtre complexe", "masque", "introuvable : #absente", "externe non chargée : autre.svg#g",
                                            "image externe non chargée : photo.png", "image SVG intégrée", "<foreignObject>" })
                Check(Has(r, part), "inventaire : " + part, "non signalé ; signalé : " + string.Join(" | ", r.Issues));
            foreach (string part in new[] { "CSS", "dégradé", "découpe", "tspan", "#blur", "#lg", "#cp", "linearGradient", "clipPath" })
                Check(!Has(r, part), "inventaire : " + part, "signalé à tort : " + string.Join(" | ", r.Issues));

            // fichier sans problème : rien de signalé ; fichier non XML : erreur nette (pas de dessin vide silencieux)
            Prepare(Head + "<rect width=\"5\" height=\"5\" fill=\"none\" stroke=\"red\"/></svg>", out r);
            Check(r.IsEmpty, "fichier simple", "signalement inattendu : " + string.Join(" | ", r.Issues));
            bool threw = false;
            try { Prepare("<svg><rect></svg>", out r); } catch (XmlException) { threw = true; }
            Check(threw, "fichier mal formé", "accepté sans erreur");
            // entité externe : jamais résolue
            // entité externe déclarée dans le fichier : jamais résolue (la DTD est ignorée,
            // l'entité reste inconnue et le fichier est refusé). Aucun fichier n'est lu.
            string xxe = "<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY x SYSTEM \"file:///C:/Windows/win.ini\">]>" + Head + "<text>&x;</text></svg>";
            string leaked = null;
            try { leaked = Prepare(xxe, out r).OuterXml; } catch (XmlException) { }
            Check(leaked == null || !leaked.Contains("[fonts]"), "entité externe", "contenu externe lu");
        }

        // ------------------------------------------------------------------
        static XmlElement One(XmlDocument d, string xpath) { return d.SelectSingleNode(xpath) as XmlElement; }

        static void Features()
        {
            SvgReport r;
            XmlDocument d;

            // CSS : type, .classe, #id, priorité, style="" gagnant, sélecteurs non pris en charge
            d = Prepare(Head + "<style>/* c */ rect{fill:green} .a{fill:red;stroke:black} #b{fill:blue !important} g .x{fill:pink}" +
                        " @import url(x.css); @media print{rect{fill:gray}}</style>" +
                        "<rect id=\"r1\" class=\"a\" width=\"1\" height=\"1\"/><rect id=\"b\" class=\"a\" width=\"1\" height=\"1\"/>" +
                        "<rect id=\"r3\" width=\"1\" height=\"1\"/><rect id=\"r4\" class=\"a\" style=\"fill:yellow\" width=\"1\" height=\"1\"/></svg>", out r);
            Check(One(d, "//*[@id='r1']").GetAttribute("fill") == "red", "CSS classe", One(d, "//*[@id='r1']").GetAttribute("fill"));
            Check(One(d, "//*[@id='r1']").GetAttribute("stroke") == "black", "CSS classe (trait)", One(d, "//*[@id='r1']").GetAttribute("stroke"));
            Check(One(d, "//*[@id='b']").GetAttribute("fill") == "blue", "CSS #id prioritaire", One(d, "//*[@id='b']").GetAttribute("fill"));
            Check(One(d, "//*[@id='r3']").GetAttribute("fill") == "green", "CSS type", One(d, "//*[@id='r3']").GetAttribute("fill"));
            Check(SvgPrepare.Prop(One(d, "//*[@id='r4']"), "fill") == "yellow", "style=\"\" gagne sur CSS", SvgPrepare.Prop(One(d, "//*[@id='r4']"), "fill"));
            Check(Has(r, "sélecteur CSS non pris en charge") && Has(r, "@import") && Has(r, "@media"), "CSS : limites signalées", string.Join(" | ", r.Issues));
            Check(One(d, "//*[@id='r3']").GetAttribute("fill") != "gray", "CSS @media", "règle @media appliquée");

            // <switch> à la draw.io : foreignObject écarté, texte de secours affiché
            d = Prepare(Head + "<switch><foreignObject requiredFeatures=\"http://www.w3.org/TR/SVG11/feature#Extensibility\" width=\"5\" height=\"5\"/>" +
                        "<text x=\"1\" y=\"9\">Bassin</text></switch></svg>", out r);
            Check(r.IsEmpty && Count(d, "switch") == 0 && Rendered(d, "text").Count == 1 && Rendered(d, "foreignObject").Count == 0, "switch",
                  string.Join(" | ", r.Issues));

            // <svg> imbriqué : placé, mis à l'échelle, découpé
            d = Prepare(Head + "<svg id=\"in\" x=\"10\" y=\"20\" width=\"40\" height=\"20\" viewBox=\"0 0 10 10\"><circle r=\"5\"/></svg>" +
                        "<svg x=\"5\" overflow=\"visible\"><rect width=\"1\" height=\"1\"/></svg></svg>", out r);
            Check(r.IsEmpty && Rendered(d, "svg").Count == 0, "svg imbriqué", string.Join(" | ", r.Issues));
            XmlElement outer = One(d, "//*[@id='in']");
            Check(outer != null && outer.LocalName == "g" && outer.GetAttribute("clip-path").StartsWith("url(#fp-svgclip-"), "svg imbriqué : découpe",
                  outer == null ? "groupe absent" : outer.OuterXml);
            if (outer != null)
            {
                XmlElement inner = (XmlElement)outer.FirstChild;
                Check(inner.GetAttribute("transform") == "translate(10,20) translate(10,0) scale(2,2) translate(0,0)", "svg imbriqué : placement",
                      inner.GetAttribute("transform"));
                XmlElement cr = One(d, "//*[@id='" + outer.GetAttribute("clip-path").Substring(5).TrimEnd(')') + "']/*");
                Check(cr != null && cr.GetAttribute("x") == "10" && cr.GetAttribute("width") == "40", "svg imbriqué : zone découpée",
                      cr == null ? "absente" : cr.OuterXml);
            }
            Check(Rendered(d, "rect").Count == 1 && ((XmlElement)Rendered(d, "rect")[0].ParentNode).GetAttribute("clip-path") == "",
                  "svg imbriqué overflow visible", "découpé à tort");

            // texte sur plusieurs lignes
            d = Prepare(Head + "<text x=\"5\" y=\"10\" font-size=\"10\" fill=\"navy\">Titre<tspan x=\"5\" dy=\"1.5em\">ligne 2</tspan>" +
                        "<tspan x=\"5\" dy=\"15\" font-weight=\"bold\">ligne 3</tspan></text></svg>", out r);
            List<XmlElement> lines = Rendered(d, "text");
            Check(r.IsEmpty && lines.Count == 3, "lignes de texte", lines.Count + " ligne(s) ; " + string.Join(" | ", r.Issues));
            if (lines.Count == 3)
            {
                Check(lines[0].InnerText == "Titre" && lines[1].InnerText == "ligne 2" && lines[2].InnerText == "ligne 3", "lignes de texte : contenu",
                      string.Join(" / ", lines.Select(l => l.InnerText)));
                Check(lines[1].GetAttribute("y") == "25" && lines[2].GetAttribute("y") == "40", "lignes de texte : hauteurs (1.5em de 10 = 15)",
                      lines[1].GetAttribute("y") + " ; " + lines[2].GetAttribute("y"));
                Check(lines[2].GetAttribute("font-weight") == "bold" && lines[1].GetAttribute("fill") == "navy", "lignes de texte : styles",
                      lines[2].OuterXml);
            }
            Prepare(Head + "<text>un <tspan font-weight=\"bold\">mot</tspan> gras</text></svg>", out r);
            Check(Has(r, "style d'un mot"), "mot en gras dans une ligne", "non signalé");

            // pointes de flèche
            const string Arrow = "<defs><marker id=\"fl\" viewBox=\"0 0 10 10\" refX=\"10\" refY=\"5\" markerWidth=\"6\" markerHeight=\"6\" orient=\"auto\">" +
                                 "<path d=\"M0 0 L10 5 L0 10 z\"/></marker></defs>";
            d = Prepare(Head + Arrow + "<line x1=\"0\" y1=\"0\" x2=\"0\" y2=\"50\" stroke=\"black\" stroke-width=\"2\" marker-end=\"url(#fl)\"/></svg>", out r);
            List<XmlElement> heads = Rendered(d, "path");
            Check(r.IsEmpty && heads.Count == 1, "flèche sur une ligne", heads.Count + " pointe(s) ; " + string.Join(" | ", r.Issues));
            if (heads.Count == 1)
            {
                XmlElement g = (XmlElement)heads[0].ParentNode;
                Check(g.GetAttribute("transform") == "translate(0,50) rotate(90) scale(2) translate(-6,-3) translate(0,0) scale(0.6,0.6) translate(0,0)",
                      "flèche : position, orientation, épaisseur", g.GetAttribute("transform"));
                Check(g.GetAttribute("fill") == "black" && g.GetAttribute("stroke") == "none", "flèche : couleurs par défaut", g.OuterXml);
            }
            d = Prepare(Head + Arrow + "<g marker-start=\"url(#fl)\" marker-mid=\"url(#fl)\" marker-end=\"url(#fl)\">" +
                        "<polyline points=\"0,0 10,0 10,10 20,10\" fill=\"none\" stroke=\"red\"/></g></svg>", out r);
            Check(r.IsEmpty && Rendered(d, "path").Count == 4, "flèches héritées d'un groupe, sur 4 sommets", Rendered(d, "path").Count + " pointe(s)");
            d = Prepare(Head + Arrow + "<path d=\"M0 0 C 0 10 10 10 10 0\" marker-end=\"url(#fl)\" stroke=\"black\"/></svg>", out r);
            heads = Rendered(d, "path").Where(p => p.ParentNode.LocalName == "g").ToList();
            Check(heads.Count == 1 && ((XmlElement)heads[0].ParentNode).GetAttribute("transform").Contains("rotate(-90)"),
                  "flèche au bout d'une courbe (tangente)", heads.Count == 0 ? "absente" : ((XmlElement)heads[0].ParentNode).GetAttribute("transform"));
            List<SvgPrepare.Vertex> vs = SvgPrepare.PathVertices("M0 0 l10 0 v10 h-10 z");
            Check(vs.Count == 5 && vs[1].X == 10 && vs[2].Y == 10 && vs[4].X == 0 && vs[4].Y == 0, "sommets d'un tracé relatif fermé",
                  string.Join(" ", vs.Select(v => "(" + v.X + "," + v.Y + ")")));
            Check(Math.Abs(vs[1].In - 0) < 1e-9 && Math.Abs(vs[1].Out - 90) < 1e-9, "directions aux sommets", vs[1].In + " / " + vs[1].Out);

            // dégradés : héritage par href, pourcentages, bornes
            d = SvgExpand.LoadSafe(Head + "<defs><linearGradient id=\"base\" gradientUnits=\"userSpaceOnUse\" x2=\"50%\">" +
                                   "<stop offset=\"20%\" style=\"stop-color:#ff0000;stop-opacity:0.5\"/><stop offset=\"0.1\" stop-color=\"blue\"/></linearGradient>" +
                                   "<linearGradient id=\"fils\" href=\"#base\" x1=\"10\" spreadMethod=\"reflect\"/>" +
                                   "<radialGradient id=\"rad\" cx=\"30%\"><stop offset=\"1\" stop-color=\"green\"/></radialGradient></defs></svg>");
            Dictionary<string, XmlElement> ids = SvgPrepare.Index(d);
            SvgPrepare.Gradient gr = SvgPrepare.ReadGradient(ids["fils"], ids, 200, 100);
            Check(gr.UserSpace && gr.X1 == 10 && gr.X2 == 100 && gr.Spread == "reflect" && gr.Stops.Count == 2, "dégradé hérité",
                  "unités " + gr.UserSpace + ", x1 " + gr.X1 + ", x2 " + gr.X2 + ", " + gr.Stops.Count + " arrêt(s)");
            if (gr.Stops.Count == 2)
                Check(gr.Stops[0].Offset == 0.2 && gr.Stops[0].Opacity == 0.5 && gr.Stops[0].Color == "#ff0000" && gr.Stops[1].Offset == 0.2,
                      "arrêts du dégradé", gr.Stops[0].Offset + " " + gr.Stops[0].Color + " " + gr.Stops[0].Opacity + " ; " + gr.Stops[1].Offset);
            SvgPrepare.Gradient rg = SvgPrepare.ReadGradient(ids["rad"], ids, 200, 100);
            Check(rg.Radial && !rg.UserSpace && rg.Cx == 0.3 && rg.Fx == 0.3 && rg.R == 0.5, "dégradé radial", rg.Cx + " " + rg.Fx + " " + rg.R);
            d = SvgExpand.LoadSafe(Head + "<defs><linearGradient id=\"a\" href=\"#b\"/><linearGradient id=\"b\" href=\"#a\"/></defs></svg>");
            ids = SvgPrepare.Index(d);
            Check(SvgPrepare.ReadGradient(ids["a"], ids, 1, 1).Stops.Count == 0, "dégradés qui se citent en boucle", "boucle infinie ou arrêts inventés");

            // filtres
            Func<string, SvgPrepare.FilterInfo> filt = delegate(string body)
            {
                XmlDocument fd = SvgExpand.LoadSafe(Head + "<filter id=\"f\">" + body + "</filter></svg>");
                return SvgPrepare.ReadFilter(SvgPrepare.Index(fd)["f"]);
            };
            SvgPrepare.FilterInfo fi = filt("<feGaussianBlur stdDeviation=\"3\"/>");
            Check(fi != null && !fi.Shadow && fi.Sigma == 3, "filtre flou", fi == null ? "non reconnu" : "σ " + fi.Sigma);
            fi = filt("<feDropShadow dx=\"2\" dy=\"4\" stdDeviation=\"1\" flood-color=\"navy\" flood-opacity=\"0.4\"/>");
            Check(fi != null && fi.Shadow && fi.Dy == 4 && fi.Color == "navy" && fi.Opacity == 0.4, "filtre ombre portée", fi == null ? "non reconnu" : fi.Color);
            fi = filt("<feGaussianBlur in=\"SourceAlpha\" stdDeviation=\"2\"/><feOffset dx=\"3\" dy=\"3\"/><feMerge><feMergeNode/><feMergeNode in=\"SourceGraphic\"/></feMerge>");
            Check(fi != null && fi.Shadow && fi.Dx == 3 && fi.Sigma == 2, "filtre ombre classique", fi == null ? "non reconnu" : "ok");
            Check(filt("<feTurbulence/>") == null, "filtre complexe", "reconnu à tort");

            // images intégrées
            string err;
            byte[] png = SvgPrepare.DecodeDataImage("data:image/png;base64,iVBORw0KGgo=", out err);
            Check(png != null && png.Length == 8 && err == null, "image intégrée : décodage", err);
            Check(SvgPrepare.DecodeDataImage("https://exemple.invalid/a.png", out err) == null && err.Contains("externe"), "image web", err);
            Check(SvgPrepare.DecodeDataImage("C:\\Users\\a.png", out err) == null && err.Contains("externe"), "image fichier local", err);
            Check(SvgPrepare.DecodeDataImage("data:image/png;base64,@@@", out err) == null && err.Contains("illisible"), "image intégrée abîmée", err);
        }

        static void BuiltIn(string dir)
        {
            if (!Directory.Exists(dir)) { Check(false, "schémas intégrés", "dossier introuvable : " + dir); return; }
            string[] files = Directory.GetFiles(dir, "*.svg");
            Check(files.Length >= 13, "schémas intégrés", files.Length + " fichier(s) trouvé(s)");
            foreach (string f in files)
            {
                string svg = File.ReadAllText(f, System.Text.Encoding.UTF8);
                SvgReport r;
                XmlDocument before = SvgExpand.LoadSafe(svg);
                XmlDocument after = Prepare(svg, out r);     // toutes les étapes de préparation
                Check(r.IsEmpty, Path.GetFileName(f), "signalement inattendu : " + string.Join(" | ", r.Issues));
                Check(before.OuterXml == after.OuterXml, Path.GetFileName(f), "le document a été modifié par la préparation");
            }
        }

#if !NO_WPF
        // ------------------------------------------------------------------
        static void Rendering(string dir)
        {
            SvgReport r;
            Canvas c = SvgRender.Render(DefsUse, out r);
            Check(r.IsEmpty, "dessin defs + use", "signalement inattendu");
            Color center = Pixel(c, 60, 50), background = Pixel(c, 170, 20);
            Check(center.R > 150 && center.G < 80 && center.B < 80, "dessin defs + use",
                  "le centre du cercle n'est pas rouge : " + center);
            Check(background.R > 200 && background.G > 200, "dessin defs + use", "fond inattendu : " + background);
            Check(!c.Children.OfType<Border>().Any(), "dessin defs + use", "pastille affichée à tort");

            // quelque chose manque : pastille visible + détail
            c = SvgRender.Render(Head + "<rect width=\"50\" height=\"50\" fill=\"url(#g)\"/><use href=\"x.svg#a\"/></svg>", out r);
            Check(c.Children.OfType<Border>().Count() == 1, "pastille", "pastille absente alors que " + r.Issues.Count + " point(s) manquent");
            Check(c.ToolTip is string && ((string)c.ToolTip).Contains("référence externe"), "pastille", "détail absent de la bulle d'aide");

            // dégradé rouge -> bleu de gauche à droite
            c = SvgRender.Render(Head + "<defs><linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"#ff0000\"/><stop offset=\"1\" stop-color=\"#0000ff\"/>" +
                                 "</linearGradient></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/></svg>", out r);
            Color left = Pixel(c, 5, 50), right = Pixel(c, 195, 50);
            Check(r.IsEmpty && left.R > 200 && left.B < 60 && right.B > 200 && right.R < 60, "dessin : dégradé", left + " / " + right);

            // découpe en cercle d'un grand rectangle vert
            c = SvgRender.Render(Head + "<defs><clipPath id=\"k\"><circle cx=\"100\" cy=\"50\" r=\"30\"/></clipPath></defs>" +
                                 "<rect width=\"200\" height=\"100\" fill=\"#00a000\" clip-path=\"url(#k)\"/></svg>", out r);
            Color inside = Pixel(c, 100, 50), corner = Pixel(c, 5, 5);
            Check(r.IsEmpty && inside.G > 120 && corner.A < 30, "dessin : découpe", inside + " / " + corner);

            // motif de bandes verticales noir / blanc de 10 unités
            c = SvgRender.Render(Head + "<defs><pattern id=\"p\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\">" +
                                 "<rect width=\"10\" height=\"20\" fill=\"black\"/><rect x=\"10\" width=\"10\" height=\"20\" fill=\"white\"/></pattern></defs>" +
                                 "<rect width=\"200\" height=\"100\" fill=\"url(#p)\"/></svg>", out r);
            Color dark = Pixel(c, 45, 50), light = Pixel(c, 55, 50);
            Check(r.IsEmpty && dark.R < 60 && light.R > 200, "dessin : motif", dark + " / " + light);

            // image intégrée : un PNG rouge fabriqué ici, jamais lu sur le disque
            WriteableBitmap wb = new WriteableBitmap(4, 4, 96, 96, PixelFormats.Bgra32, null);
            byte[] red = new byte[4 * 4 * 4];
            for (int k = 0; k < red.Length; k += 4) { red[k + 2] = 255; red[k + 3] = 255; }
            wb.WritePixels(new Int32Rect(0, 0, 4, 4), red, 16, 0);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(wb));
            string b64;
            using (MemoryStream ms = new MemoryStream()) { enc.Save(ms); b64 = Convert.ToBase64String(ms.ToArray()); }
            c = SvgRender.Render(Head + "<image x=\"20\" y=\"20\" width=\"60\" height=\"60\" href=\"data:image/png;base64," + b64 + "\"/></svg>", out r);
            Color img = Pixel(c, 50, 50);
            Check(r.IsEmpty && img.R > 200 && img.G < 60, "dessin : image intégrée", img.ToString());

            // flèche au bout d'une ligne
            c = SvgRender.Render(Head + "<defs><marker id=\"fl\" viewBox=\"0 0 10 10\" refX=\"10\" refY=\"5\" markerWidth=\"6\" markerHeight=\"6\" orient=\"auto\">" +
                                 "<path d=\"M0 0 L10 5 L0 10 z\" fill=\"#0000ff\"/></marker></defs>" +
                                 "<line x1=\"10\" y1=\"50\" x2=\"150\" y2=\"50\" stroke=\"#0000ff\" stroke-width=\"2\" marker-end=\"url(#fl)\"/></svg>", out r);
            Color tip = Pixel(c, 146, 53);
            Check(r.IsEmpty && tip.B > 150, "dessin : pointe de flèche", tip.ToString());

            // flou : pas d'erreur, la forme reste visible
            c = SvgRender.Render(Head + "<defs><filter id=\"f\"><feGaussianBlur stdDeviation=\"2\"/></filter></defs>" +
                                 "<rect x=\"50\" y=\"20\" width=\"60\" height=\"60\" fill=\"black\" filter=\"url(#f)\"/></svg>", out r);
            Check(r.IsEmpty && Pixel(c, 80, 50).A > 200, "dessin : flou", Pixel(c, 80, 50).ToString());

            // schémas intégrés : aucune pastille
            foreach (string f in Directory.GetFiles(dir, "*.svg"))
            {
                c = SvgRender.Render(File.ReadAllText(f, System.Text.Encoding.UTF8), out r);
                Check(!c.Children.OfType<Border>().Any(), Path.GetFileName(f), "pastille sur un schéma intégré");
            }
        }

        static Color Pixel(Canvas c, int x, int y)
        {
            c.Measure(new Size(c.Width, c.Height));
            c.Arrange(new Rect(0, 0, c.Width, c.Height));
            int w = (int)c.Width, h = (int)c.Height;
            RenderTargetBitmap bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(c);
            byte[] px = new byte[4];
            bmp.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0);
            return Color.FromArgb(px[3], px[2], px[1], px[0]);
        }
#endif
    }
}
