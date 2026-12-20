// =====================================================================
//  Foad Pen : tests de l'éditeur visuel de formules.
//
//  Programme séparé (tests\FormulaTests.exe), compilé par tests\tester.bat.
//  Il ne lance pas Foad Pen, n'ouvre aucune fenêtre et n'écrit aucun
//  fichier : ni la séance, ni les réglages, ni le dossier du Bureau.
//
//  1. Fidélité : relire puis réécrire chaque formule redonne le même texte.
//  2. Réécriture complète : tout réécrire (comme après modification) garde
//     la même structure, et, sous Windows, le même dessin au pixel près.
//  3. Construction en cases : poser une fraction, un exposant, une racine...
//     produit le LaTeX attendu ; défaire une structure garde son contenu.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Linq;
#if !NO_WPF
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
#endif

namespace FoadPen.Tests
{
    public static class FormulaTests
    {
        static int passed, failed;
        static readonly List<string> notes = new List<string>();

        [STAThread]
        public static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            List<string> cases = Library.Formulas.Select(f => f[2]).ToList();
            cases.AddRange(Extra);

            Console.WriteLine("== 1. Fidélité : relire puis réécrire sans modifier (" + cases.Count + " formules)");
            foreach (string c in cases)
            {
                FRow r = FormulaParser.Parse(c);
                Check(r.Write() == c, c, "texte réécrit différent : " + r.Write());
            }
            foreach (string c in cases)
            {
                FRow r = FormulaParser.Parse(c);
                r.Dirty = true;
                foreach (FNode n in r.Items) foreach (FRow sub in n.Rows()) sub.Dirty = true;
                Check(r.Write() == c, c, "assemblage des morceaux différent : " + r.Write());
            }

            Console.WriteLine("== 2. Réécriture complète (comme après une modification)");
            int full = 0, withRaw = 0;
            foreach (string c in cases)
            {
                FRow r = FormulaParser.Parse(c);
                if (FormulaOps.HasRaw(r)) withRaw++; else full++;
                string sig = FormulaOps.Signature(r);
                FormulaOps.TouchAll(r);
                string rewritten = r.Write();
                string sig2 = FormulaOps.Signature(FormulaParser.Parse(rewritten));
                Check(sig == sig2, c, "structure différente après réécriture : " + rewritten);
#if !NO_WPF
                string diff = CompareRender(c, rewritten);
                if (diff != null && LiteralSymbols(c))
                    notes.Add("différence attendue pour « " + c + " » : un symbole tapé directement (Δ) est réécrit en commande (\\Delta), dessinée avec la police mathématique.");
                else
                    Check(diff == null, c, "dessin différent : " + diff + " | réécrit : " + rewritten);
#endif
            }
            notes.Add(full + " formules entièrement éditables en cases, " + withRaw + " avec au moins un bloc intact.");

            Console.WriteLine("== 3. Construction en cases");
            Building();

            Console.WriteLine("== 4. Palette : contenu, doublons, chaque élément posé puis relu");
            Palette();
#if !NO_WPF
            Console.WriteLine("== 5. Éditeur visuel (contrôle WPF créé sans fenêtre) : dépôt dans une case");
            EditorDrop();
#endif

            Console.WriteLine();
            foreach (string n in notes) Console.WriteLine("Note : " + n);
            Console.WriteLine();
            Console.WriteLine(failed == 0 ? "RÉSULTAT : " + passed + " vérifications réussies."
                                          : "RÉSULTAT : " + failed + " échec(s), " + passed + " réussite(s).");
            return failed == 0 ? 0 : 1;
        }

        static readonly string[] Extra =
        {
            "", "x", @"\frac12", @"\frac{a}{b}\frac{c}{d}", @"\frac{\frac{1}{x}}{1+\frac{1}{y}}",
            @"x_i^2", @"x^2_i", @"{a+b}^2", @"\sqrt[3]{x^2+1}", @"\left[ \frac{a}{b} \right]",
            @"\left( x \right.", @"\bar x + \vec{v}", @"1,5\,L + 0,8\quad T", @"a \le b \leq c",
            @"\Delta h", @"\Delta\Delta", @"\{x\}", @"\text{moy} = 3", @"x^", @"}a{", @"\frac{a", @"\sqrt",
            @"Δh = 2", @"\alpha\beta", @"\cdot\cdot x", @"a^{b^{c}}", @"\sum_{i=1}^{n} x_i",
        };

        /// <summary>Vrai si la formule contient un symbole tapé directement (Δ) plutôt qu'en commande (\Delta).</summary>
        static bool LiteralSymbols(string latex)
        {
            foreach (char ch in latex) if (ch > 127 && MathRender.SymbolCommand(ch.ToString()) != null) return true;
            return false;
        }

        static void Check(bool ok, string formula, string why)
        {
            if (ok) { passed++; return; }
            failed++;
            Console.WriteLine("  ÉCHEC  " + formula);
            Console.WriteLine("         " + why);
        }

        static void Expect(string what, string got, string want)
        {
            Check(got == want, what, "obtenu « " + got + " », attendu « " + want + " »");
        }

        // ------------------------------------------------------------------
        static void Building()
        {
            // Q = [fraction] : numérateur Δh, dénominateur L
            FRow r = FormulaParser.Parse("");
            FText t = r.FirstText();
            t.Display = "Q = "; t.Touch();
            FFrac f = new FFrac();
            FormulaOps.InsertAt(t, t.Display.Length, t.Display.Length, f, true);
            Fill(f.Num, "Δh");
            Fill(f.Den, "L");
            Expect("fraction posée puis remplie", r.Write(), @"Q = \frac{\Delta h}{L}");

            // fraction vide : deux cases vides
            r = FormulaParser.Parse("");
            FormulaOps.InsertAt(r.FirstText(), 0, 0, new FFrac(), true);
            Expect("fraction vide", r.Write(), @"\frac{}{}");

            // fraction autour d'une sélection
            r = FormulaParser.Parse("");
            t = r.FirstText(); t.Display = "a+b"; t.Touch();
            f = new FFrac();
            FormulaOps.InsertAt(t, 0, 3, f, true);
            Fill(f.Den, "2");
            Expect("fraction autour de la sélection", r.Write(), @"\frac{a+b}{2}");

            // fraction dans une fraction
            r = FormulaParser.Parse("");
            f = new FFrac();
            FormulaOps.InsertAt(r.FirstText(), 0, 0, f, true);
            FFrac inner = new FFrac();
            FormulaOps.InsertAt(f.Num.FirstText(), 0, 0, inner, true);
            Fill(inner.Num, "1"); Fill(inner.Den, "x"); Fill(f.Den, "2");
            Expect("fraction imbriquée", r.Write(), @"\frac{\frac{1}{x}}{2}");

            // exposant, indice, racine, parenthèses
            r = FormulaParser.Parse("");
            t = r.FirstText(); t.Display = "x"; t.Touch();
            FScript sc = new FScript(); sc.Sup = new FRow();
            FormulaOps.InsertAt(t, 1, 1, sc, false);
            Fill(sc.Sup, "2");
            Expect("exposant", r.Write(), @"x^{2}");

            r = FormulaParser.Parse("");
            FSqrt q = new FSqrt(); q.Index = new FRow();
            FormulaOps.InsertAt(r.FirstText(), 0, 0, q, true);
            Fill(q.Index, "3"); Fill(q.Body, "x");
            Expect("racine n-ième", r.Write(), @"\sqrt[3]{x}");

            r = FormulaParser.Parse("");
            FParen p = new FParen();
            FormulaOps.InsertAt(r.FirstText(), 0, 0, p, true);
            Fill(p.Body, "a+b");
            Expect("parenthèses", r.Write(), @"\left( a+b \right)");

            // modifier un seul morceau d'une formule existante : le reste est recopié à l'identique
            string src = @"t_c = \frac{4\sqrt{A} + 1,5\,L}{0,8\sqrt{H_{\text{moy}} - H_{\text{min}}}}";
            r = FormulaParser.Parse(src);
            FText left = r.FirstText();
            left.Display = left.Display.Replace("t", "T"); left.Touch();
            Expect("une seule case modifiée", r.Write(), src.Replace("t_c", "T_c"));

            // défaire une fraction garde son contenu
            r = FormulaParser.Parse(@"\frac{a}{b}");
            FormulaOps.Dissolve(r.Items.OfType<FFrac>().First());
            Expect("fraction défaite", r.Write(), "ab");

            // supprimer une structure
            r = FormulaParser.Parse(@"x + \sqrt{2} + y");
            FormulaOps.Remove(r.Items.OfType<FSqrt>().First());
            Expect("racine supprimée", r.Write(), "x +  + y");

            // accolades tapées dans une case : échappées
            r = FormulaParser.Parse("");
            t = r.FirstText(); t.Display = "{x}"; t.Touch();
            Expect("accolades échappées", r.Write(), @"\{x\}");

            // texte avec symboles et espaces fines
            r = FormulaParser.Parse("");
            t = r.FirstText(); t.Display = "a ≤ b · c\u2009d"; t.Touch();
            Expect("symboles réécrits en commandes", r.Write(), @"a \leq b \cdot c\,d");
        }

        // ------------------------------------------------------------------
        static void Palette()
        {
            List<string> keys = FormulaPalette.AllKeys().ToList();
            List<string> dup = keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Check(dup.Count == 0, "palette", "éléments en double : " + string.Join(" ", dup));
            Check(FormulaPalette.Groups.Length == FormulaPalette.GroupNames.Length, "palette", "onglets et groupes ne correspondent pas");

            // éléments indispensables demandés
            foreach (string need in new[] { "frac", "pow", "sub", "sqrt", "lim", "sum", "int", "deriv", "pderiv", "abs",
                                            "sym:∞", "sym:∂", "sym:∇", "sym:→", "sym:≤", "sym:≥", "sym:≠", "sym:±" })
                Check(keys.Contains(need), "palette", "élément manquant : " + need);
            for (int n = 0; n <= 9; n++) Check(keys.Contains("sym:" + n), "palette", "chiffre manquant : " + n);
            const string greekLower = "αβγδεζηθικλμνξπρστυφχψω";
            const string greekUpper = "ΓΔΘΛΞΠΣΥΦΨΩ";   // les autres majuscules s'écrivent comme les latines
            foreach (char g in greekLower + greekUpper)
            {
                Check(keys.Contains("sym:" + g), "palette", "lettre grecque manquante : " + g);
                Check(MathRender.SymbolCommand(g.ToString()) != null, "palette", "lettre grecque sans commande : " + g);
            }

            // chaque élément : posé dans une formule vide, réécrit, relu à l'identique
            foreach (string key in keys)
            {
                FRow r = FormulaParser.Parse("");
                FText focus; int caret;
                bool ok = FormulaPlacement.Place(r.FirstText(), 0, 0, key, out focus, out caret);
                Check(ok, key, "élément refusé par l'éditeur");
                if (!ok) continue;
                Check(focus != null && FormulaOps.Texts(r).Contains(focus), key, "curseur placé hors de la formule");
                string latex = r.Write();
                Check(latex.Length > 0, key, "rien n'a été écrit");
                FRow back = FormulaParser.Parse(latex);
                Check(back.Write() == latex, key, "relecture différente : " + back.Write());
                Check(FormulaOps.Signature(back) == FormulaOps.Signature(r), key,
                      "structure relue différente : " + FormulaOps.Signature(back) + " / " + FormulaOps.Signature(r));
                if (key.StartsWith("sym:"))
                {
                    // un symbole tapé reste le même symbole quand on rouvre la formule
                    string sym = key.Substring(4);
                    Check(string.Concat(FormulaOps.Texts(back).Select(t => t.Display)) == sym, key, "symbole relu différent : " + latex);
                }
            }

            // ce qui avait été signalé : poser une puissance dans un numérateur rempli, puis vide
            FRow f = FormulaParser.Parse(@"\frac{Q}{A}");
            FFrac fr = f.Items.OfType<FFrac>().First();
            FText fx; int fc;
            FormulaPlacement.Place(fr.Num.FirstText(), 1, 1, "pow", out fx, out fc);
            Fill(fx.Parent, "2");
            Expect("puissance dans un numérateur rempli", f.Write(), @"\frac{Q^{2}}{A}");
            f = FormulaParser.Parse(@"\frac{}{A}");
            fr = f.Items.OfType<FFrac>().First();
            FormulaPlacement.Place(fr.Num.FirstText(), 0, 0, "pow", out fx, out fc);
            Expect("puissance dans un numérateur vide", f.Write(), @"\frac{^{}}{A}");

            // limite : la case sous lim est déjà amorcée, on tape la valeur
            f = FormulaParser.Parse("");
            FormulaPlacement.Place(f.FirstText(), 0, 0, "lim", out fx, out fc);
            Check(fc == fx.Display.Length, "lim", "curseur pas à la fin de « x→ »");
            fx.Display += "0"; fx.Touch();
            Expect("limite", f.Write(), @"\lim_{x\rightarrow0}");
            f = FormulaParser.Parse("");
            FormulaPlacement.Place(f.FirstText(), 0, 0, "deriv", out fx, out fc);
            fx.Display += "y"; fx.Touch();
            Expect("dérivée", f.Write(), @"\frac{dy}{dx}");
            f = FormulaParser.Parse("");
            FormulaPlacement.Place(f.FirstText(), 0, 0, "abs", out fx, out fc);
            Fill(fx.Parent, "x");
            Expect("valeur absolue", f.Write(), @"\left| x \right|");
            f = FormulaParser.Parse("");
            FormulaPlacement.Place(f.FirstText(), 0, 0, "fn:ln", out fx, out fc);
            fx.Display = "x"; fx.Touch();
            Expect("fonction ln", f.Write(), @"\ln x");
            f = FormulaParser.Parse("12");
            FormulaPlacement.Place(f.FirstText(), 1, 1, "sym:,", out fx, out fc);
            Expect("chiffres et virgule", f.Write(), "1,2");
            Check(!FormulaPlacement.Place(FormulaParser.Parse("").FirstText(), 0, 0, "inconnu", out fx, out fc), "clé inconnue", "acceptée");
        }

#if !NO_WPF
        static void EditorDrop()
        {
            FormulaVisualEditor ed = new FormulaVisualEditor();
            FrameworkElement pal = ed.BuildPalette();
            Check(pal != null, "palette", "palette non construite");

            ed.Load(@"\frac{Q}{A}");
            Expect("rouverture en cases", ed.Latex, @"\frac{Q}{A}");
            ed.InsertModelAt(NumText(ed), 1, "pow");
            Expect("dépôt de Puissance après Q", ed.Latex, @"\frac{Q^{}}{A}");

            ed.Load(@"\frac{}{A}");
            ed.InsertModelAt(NumText(ed), 0, "pow");
            Expect("dépôt de Puissance dans un numérateur vide", ed.Latex, @"\frac{^{}}{A}");

            ed.Load(@"\frac{Q}{A}");
            ed.InsertModelAt(NumText(ed), 0, "sym:π");
            Expect("dépôt d'un symbole", ed.Latex, @"\frac{\pi Q}{A}");

            ed.Load(@"x");
            ed.InsertModelAt(FirstText(ed), 1, "frac");
            ed.Undo();
            Expect("annulation", ed.Latex, "x");
        }

        static FText NumText(FormulaVisualEditor ed)
        {
            System.Reflection.FieldInfo f = typeof(FormulaVisualEditor).GetField("root", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            FRow root = (FRow)f.GetValue(ed);
            return root.Items.OfType<FFrac>().First().Num.FirstText();
        }

        static FText FirstText(FormulaVisualEditor ed)
        {
            System.Reflection.FieldInfo f = typeof(FormulaVisualEditor).GetField("root", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return ((FRow)f.GetValue(ed)).FirstText();
        }
#endif

        static void Fill(FRow row, string text)
        {
            FText t = row.FirstText();
            t.Display = text;
            t.Touch();
        }

#if !NO_WPF
        // ------------------------------------------------------------------
        //  Compare le dessin de deux formules, au pixel près (rien n'est affiché).
        static string CompareRender(string a, string b)
        {
            if (a == b) return null;
            int wa, ha, wb, hb;
            byte[] pa = Render(a, out wa, out ha);
            byte[] pb = Render(b, out wb, out hb);
            if (wa != wb || ha != hb) return "taille " + wa + "×" + ha + " / " + wb + "×" + hb;
            int d = 0;
            for (int k = 0; k < pa.Length; k++) if (pa[k] != pb[k]) d++;
            return d == 0 ? null : d + " octets de pixels différents";
        }

        static byte[] Render(string latex, out int w, out int h)
        {
            FrameworkElement fe = MathRender.Build(latex, Colors.Black, 40);
            fe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            fe.Arrange(new Rect(fe.DesiredSize));
            w = Math.Max(1, (int)Math.Ceiling(fe.DesiredSize.Width));
            h = Math.Max(1, (int)Math.Ceiling(fe.DesiredSize.Height));
            RenderTargetBitmap bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(fe);
            byte[] px = new byte[w * h * 4];
            bmp.CopyPixels(px, w * 4, 0);
            return px;
        }
#endif
    }
}
