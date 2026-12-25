// =====================================================================
//  Foad Pen : fenêtres d'aide, éditeur de formule et vérification.
// =====================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FoadPen
{
    // ------------------------------------------------------------------
    //  Aide : barre latérale + pages
    // ------------------------------------------------------------------
    public class HelpWindow : CardWindow
    {
        class NavItem
        {
            public Border Box;
            public TextBlock Label;
            public Border IconHost;
            public string Icon;
            public Func<UIElement> Build;
        }

        readonly Overlay ov;
        readonly ContentControl page = new ContentControl();
        readonly ScrollViewer scroll = new ScrollViewer();
        readonly List<NavItem> nav = new List<NavItem>();

        public HelpWindow(Overlay o) : base(980, Math.Min(690, SystemParameters.WorkArea.Height - 40))
        {
            ov = o;
            Title = "Aide de Foad Pen";

            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(272) });
            root.ColumnDefinitions.Add(new ColumnDefinition());

            // ---- barre latérale
            Border side = new Border();
            side.Background = Theme.Side;
            side.BorderBrush = Theme.Line;
            side.BorderThickness = new Thickness(0, 0, 1, 0);
            side.Padding = new Thickness(16, 22, 16, 18);
            DockPanel sd = new DockPanel();
            side.Child = sd;

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.Margin = new Thickness(6, 0, 0, 26);
            ImageSource logo = Ui.Logo(true);
            if (logo != null)
            {
                Image im = new Image();
                im.Source = logo;
                im.Width = 42; im.Height = 42;
                im.Margin = new Thickness(0, 0, 12, 0);
                RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
                brand.Children.Add(im);
            }
            StackPanel bt = new StackPanel();
            bt.VerticalAlignment = VerticalAlignment.Center;
            bt.Children.Add(Ui.Text(Info.Name, 18, Theme.Ink, true));
            bt.Children.Add(Ui.Text("Version " + Info.Version, 12, Theme.Muted, false));
            brand.Children.Add(bt);
            DockPanel.SetDock(brand, Dock.Top);
            sd.Children.Add(brand);

            StackPanel foot = new StackPanel();
            Border check = Theme.Primary("Vérifier le fonctionnement", "check", delegate { SelfTest.RunAndShow(ov, this); });
            check.HorizontalAlignment = HorizontalAlignment.Stretch;
            check.Padding = new Thickness(10, 9, 10, 9);   // le libellé tient en entier dans la barre latérale
            foot.Children.Add(check);
            Border folder = Theme.Secondary("Dossier Foad Pen", "folder", delegate { Paths.Open(Paths.Root); });
            folder.HorizontalAlignment = HorizontalAlignment.Stretch;
            folder.Padding = new Thickness(10, 9, 10, 9);
            folder.Margin = new Thickness(0, 8, 0, 0);
            foot.Children.Add(folder);
            DockPanel.SetDock(foot, Dock.Bottom);
            sd.Children.Add(foot);

            StackPanel list = new StackPanel();
            AddNav(list, "mouse", "Prise en main", PageStart);
            AddNav(list, "pen", "Les outils", PageTools);
            AddNav(list, "maths", "Mathématiques", PageMaths);
            AddNav(list, "schema", "Schémas", PageSchemas);
            AddNav(list, "board", "Tableau et cours", PageBoard);
            AddNav(list, "hand", "Classe virtuelle", PageClass);
            AddNav(list, "keyboard", "Raccourcis", PageKeys);
            AddNav(list, "info", "À propos", PageAbout);
            sd.Children.Add(list);
            MakeDraggable(side);
            root.Children.Add(side);

            // ---- contenu
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            scroll.PanningMode = PanningMode.VerticalOnly;
            scroll.Padding = new Thickness(40, 28, 44, 24);
            scroll.Content = page;
            Grid.SetColumn(scroll, 1);
            root.Children.Add(scroll);

            SetBody(root);
            AddClose();
            ShowPage(0);
        }

        void AddNav(StackPanel list, string icon, string label, Func<UIElement> build)
        {
            NavItem n = new NavItem();
            n.Icon = icon;
            n.Build = build;
            n.Box = new Border();
            n.Box.CornerRadius = new CornerRadius(8);
            n.Box.Padding = new Thickness(12, 9, 12, 9);
            n.Box.Margin = new Thickness(0, 0, 0, 2);
            n.Box.Cursor = Cursors.Hand;
            n.Box.Background = Brushes.Transparent;
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            n.IconHost = new Border();
            n.IconHost.Margin = new Thickness(0, 0, 12, 0);
            sp.Children.Add(n.IconHost);
            n.Label = Ui.Text(label, 13.5, Theme.Body, false);
            n.Label.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(n.Label);
            n.Box.Child = sp;
            int index = nav.Count;
            n.Box.MouseEnter += delegate { if (n.Box.Background != Theme.SideActive) n.Box.Background = Theme.SideHover; };
            n.Box.MouseLeave += delegate { if (n.Box.Background != Theme.SideActive) n.Box.Background = Brushes.Transparent; };
            Ui.OnClick(n.Box, delegate { ShowPage(index); });
            nav.Add(n);
            list.Children.Add(n.Box);
        }

        public void ShowPage(int index)
        {
            for (int i = 0; i < nav.Count; i++)
            {
                bool on = i == index;
                NavItem n = nav[i];
                n.Box.Background = on ? Theme.SideActive : Brushes.Transparent;
                n.Label.Foreground = on ? Theme.AccentDark : Theme.Body;
                n.Label.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
                n.IconHost.Child = Ui.Icon(n.Icon, 18, on ? Theme.AccentDark : Theme.Muted);
            }
            try { page.Content = nav[index].Build(); }
            catch (Exception ex) { Log.Error("Aide", ex); page.Content = Theme.Para("Cette page n'a pas pu s'afficher : " + ex.Message); }
            scroll.ScrollToTop();
        }

        static UniformGrid Grid2(int columns)
        {
            UniformGrid g = new UniformGrid();
            g.Columns = columns;
            g.Margin = new Thickness(0, 0, -10, 0);
            return g;
        }

        static UIElement Cell(UIElement e)
        {
            FrameworkElement fe = e as FrameworkElement;
            if (fe != null) fe.Margin = new Thickness(0, 0, 10, 10);
            return e;
        }

        // ------------------------------------------------------- pages
        UIElement PageStart()
        {
            StackPanel s = new StackPanel();
            s.Children.Add(Theme.Title("Prise en main"));
            s.Children.Add(Theme.Lead("Foad Pen permet d'écrire par-dessus n'importe quelle application ou sur un tableau blanc, au doigt, au stylet ou à la souris."));
            UniformGrid steps = Grid2(3);
            steps.Children.Add(Cell(Step("1", "Choisissez un outil", "Stylo, surligneur, formes, texte… La barre se trouve à droite de l'écran.")));
            steps.Children.Add(Cell(Step("2", "Écrivez", "Par-dessus PowerPoint, un PDF, le navigateur ou la visioconférence.")));
            steps.Children.Add(Cell(Step("3", "Revenez à la souris", "Le bouton Souris rend la main aux applications. L'encre reste affichée.")));
            s.Children.Add(steps);
            s.Children.Add(Theme.Heading("LA BARRE D'OUTILS"));
            s.Children.Add(Theme.Para("Faites-la glisser par son titre pour la déplacer. Après 12 secondes sans utilisation, elle se rétracte en un petit onglet sur le bord de l'écran : touchez-le pour la rouvrir. Le cadenas la garde ouverte."));
            s.Children.Add(Theme.Para("Les boutons marqués d'un petit triangle ouvrent un panneau : Formes, Maths, Schémas, Tableau et Cours."));
            s.Children.Add(Theme.TipBox("Foad Pen ne prend pas le clavier : pendant que vous écrivez sur un diaporama, les flèches et la télécommande continuent de faire avancer PowerPoint."));
            return s;
        }

        static UIElement Step(string n, string title, string text)
        {
            StackPanel sp = new StackPanel();
            Border num = new Border();
            num.Width = 30; num.Height = 30;
            num.CornerRadius = new CornerRadius(15);
            num.Background = Ui.Accent;
            num.HorizontalAlignment = HorizontalAlignment.Left;
            TextBlock nt = Ui.Text(n, 14, Brushes.White, true);
            nt.HorizontalAlignment = HorizontalAlignment.Center;
            nt.VerticalAlignment = VerticalAlignment.Center;
            num.Child = nt;
            sp.Children.Add(num);
            TextBlock t = Ui.Text(title, 14, Theme.Ink, true);
            t.Margin = new Thickness(0, 12, 0, 4);
            sp.Children.Add(t);
            TextBlock d = Ui.Text(text, 12.5, Theme.Muted, false);
            d.TextWrapping = TextWrapping.Wrap;
            d.LineHeight = 18;
            sp.Children.Add(d);
            return Theme.Card(sp, new Thickness(16, 16, 16, 16));
        }

        UIElement PageTools()
        {
            StackPanel s = new StackPanel();
            s.Children.Add(Theme.Title("Les outils"));
            s.Children.Add(Theme.Lead("Tout ce qui est posé à l'écran peut être annulé, déplacé ou effacé."));
            string[][] tools =
            {
                new[] { "mouse", "Souris", "Rend la main aux applications. L'encre reste visible." },
                new[] { "pen", "Stylo", "Écriture fluide, sensible à la pression du stylet." },
                new[] { "highlighter", "Surligneur", "Trait large et transparent pour mettre en valeur." },
                new[] { "laser", "Laser", "Pour montrer : le trait s'efface seul." },
                new[] { "eraser", "Gomme", "Efface la zone touchée, ou l'objet touché." },
                new[] { "select", "Sélection", "Entourez : en refermant la boucle sans lever le doigt, le contenu suit aussitôt. Un toucher choisit un élément." },
                new[] { "shapes", "Formes", "Lignes, flèches, rectangle, ellipse, triangle, repère." },
                new[] { "text", "Texte", "Touchez puis tapez. Entrée pour valider." },
                new[] { "halo", "Halo", "Un cercle jaune suit le curseur." },
                new[] { "spotlight", "Projecteur", "Assombrit l'écran sauf autour du curseur." },
                new[] { "eye", "Masquer", "Cache les annotations sans les perdre." },
                new[] { "camera", "Capture", "Image de l'écran annoté, rangée sur le Bureau." },
            };
            UniformGrid g = Grid2(2);
            foreach (string[] t in tools) g.Children.Add(Cell(Theme.Feature(t[0], t[1], t[2])));
            s.Children.Add(g);
            return s;
        }

        UIElement PageMaths()
        {
            StackPanel s = new StackPanel();
            s.Children.Add(Theme.Title("Mathématiques"));
            s.Children.Add(Theme.Lead("Symboles, formules prêtes et éditeur de formule, depuis le bouton Maths de la barre."));
            int symbols = Library.SymbolGroups.Sum(sg => sg.Split('|')[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length);
            UniformGrid stats = Grid2(3);
            stats.Children.Add(Cell(Stat(Library.Formulas.Length.ToString(), "formules prêtes")));
            stats.Children.Add(Cell(Stat(symbols.ToString(), "symboles")));
            stats.Children.Add(Cell(Stat(Library.Formulas.Select(f => f[0]).Distinct().Count().ToString(), "domaines")));
            s.Children.Add(stats);

            WrapPanel chips = new WrapPanel();
            chips.Margin = new Thickness(0, 4, 0, 0);
            foreach (IGrouping<string, string[]> grp in Library.Formulas.GroupBy(f => f[0]))
            {
                Border c = new Border();
                c.Background = Theme.AccentSoft;
                c.CornerRadius = new CornerRadius(14);
                c.Padding = new Thickness(12, 5, 12, 6);
                c.Margin = new Thickness(0, 0, 8, 8);
                c.Child = Ui.Text(grp.Key + "  ·  " + grp.Count(), 12.5, Theme.AccentDark, true);
                chips.Children.Add(c);
            }
            s.Children.Add(chips);

            s.Children.Add(Theme.Heading("ÉCRIRE UNE FORMULE"));
            s.Children.Add(Theme.Para("L'éditeur utilise une écriture proche de LaTeX. L'aperçu se met à jour pendant la saisie et la formule se pose ensuite comme un objet."));
            string[][] syntax =
            {
                new[] { @"\frac{a}{b}", "fraction" }, new[] { @"x^{2}", "puissance" },
                new[] { @"H_{0}", "indice" }, new[] { @"\sqrt{A}", "racine" },
                new[] { @"\sum_{i=1}^{n}", "somme" }, new[] { @"\int_{a}^{b}", "intégrale" },
                new[] { @"\bar{P}", "moyenne" }, new[] { @"\Delta h", "lettres grecques" },
            };
            UniformGrid g = Grid2(2);
            foreach (string[] x in syntax)
            {
                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                Border code = Theme.Code(x[0]);
                code.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(code);
                Viewbox vb = new Viewbox();
                vb.Height = 30;
                vb.HorizontalAlignment = HorizontalAlignment.Left;
                vb.Child = MathRender.Build(x[0], Color.FromRgb(0x1D, 0x2A, 0x30), 30);
                Grid.SetColumn(vb, 1);
                row.Children.Add(vb);
                TextBlock lab = Ui.Text(x[1], 12.5, Theme.Muted, false);
                lab.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(lab, 2);
                row.Children.Add(lab);
                row.Margin = new Thickness(0, 0, 16, 10);
                g.Children.Add(row);
            }
            s.Children.Add(g);
            s.Children.Add(Theme.Heading("MODIFIER UNE FORMULE POSÉE"));
            s.Children.Add(Theme.Para("Touchez la formule avec l'outil Sélection, puis le bouton « Modifier la formule » qui apparaît au-dessus (ou touchez-la deux fois). L'éditeur s'ouvre avec la formule : changez les lettres, les valeurs ou la structure, puis « Mettre à jour la formule ». Elle est remplacée au même endroit et à la même taille ; Ctrl+Z revient à l'ancienne."));
            Border open = Theme.Primary("Ouvrir l'éditeur de formule", "maths", delegate { Close(); if (ov.Bar != null) ov.Bar.OpenEditor(null); });
            open.Margin = new Thickness(0, 8, 0, 0);
            s.Children.Add(open);
            return s;
        }

        static UIElement Stat(string value, string label)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(Ui.Text(value, 26, Theme.AccentDark, true));
            sp.Children.Add(Ui.Text(label, 12.5, Theme.Muted, false));
            return Theme.Card(sp, new Thickness(16, 10, 16, 12));
        }

        UIElement PageSchemas()
        {
            StackPanel s = new StackPanel();
            s.Children.Add(Theme.Title("Schémas"));
            s.Children.Add(Theme.Lead("Des schémas pédagogiques prêts à l'emploi, que l'on complète ensuite à main levée. Touchez un aperçu pour l'insérer."));
            List<KeyValuePair<string, string>> all = Toolbar.BuiltinSchemas();
            UniformGrid thumbs = Grid2(3);
            foreach (KeyValuePair<string, string> kv in all.Take(3))
            {
                string svg = kv.Value;
                StackPanel sp = new StackPanel();
                Border img = new Border();
                img.Height = 118;
                img.CornerRadius = new CornerRadius(8);
                img.Background = Brushes.White;
                Viewbox vb = new Viewbox();
                try { vb.Child = SvgRender.Render(svg); } catch (Exception ex) { Log.Error("Aperçu schéma", ex); }
                img.Child = vb;
                sp.Children.Add(img);
                TextBlock t = Ui.Text(SvgRender.Title(svg), 12.5, Theme.Ink, true);
                t.Margin = new Thickness(2, 8, 0, 0);
                t.TextTrimming = TextTrimming.CharacterEllipsis;
                sp.Children.Add(t);
                Border card = Theme.Card(sp, new Thickness(8, 8, 8, 10));
                card.Cursor = Cursors.Hand;
                card.MouseEnter += delegate { card.BorderBrush = Ui.Accent; };
                card.MouseLeave += delegate { card.BorderBrush = Theme.Line; };
                Ui.OnClick(card, delegate { Close(); ov.InsertElement("svg", svg, 640); });
                thumbs.Children.Add(Cell(card));
            }
            s.Children.Add(thumbs);
            s.Children.Add(Theme.Heading("TOUS LES SCHÉMAS"));
            UniformGrid names = Grid2(2);
            foreach (KeyValuePair<string, string> kv in all)
            {
                string svg = kv.Value;
                StackPanel row = new StackPanel();
                row.Orientation = Orientation.Horizontal;
                row.Margin = new Thickness(0, 0, 10, 7);
                row.Cursor = Cursors.Hand;
                row.Background = Brushes.Transparent;
                System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse();
                dot.Width = 6; dot.Height = 6;
                dot.Fill = Ui.Accent;
                dot.Margin = new Thickness(2, 0, 10, 0);
                dot.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(dot);
                TextBlock t = Ui.Text(SvgRender.Title(svg), 13, Theme.Body, false);
                row.Children.Add(t);
                row.MouseEnter += delegate { t.Foreground = Theme.AccentDark; };
                row.MouseLeave += delegate { t.Foreground = Theme.Body; };
                Ui.OnClick(row, delegate { Close(); ov.InsertElement("svg", svg, 640); });
                names.Children.Add(row);
            }
            s.Children.Add(names);
            s.Children.Add(Theme.TipBox("Vos propres schémas (.svg, .png, .jpg) se déposent dans Bureau › Foad Pen › Mes schémas. Ils apparaissent dans le panneau Schémas."));
            return s;
        }

        UIElement PageBoard()
        {
            StackPanel s = new StackPanel();
            s.Children.Add(Theme.Title("Tableau et cours"));
            s.Children.Add(Theme.Lead("Un tableau de 16 pages pour développer une démonstration, et des cours que l'on enregistre et que l'on rouvre."));
            UniformGrid g = Grid2(2);
            g.Children.Add(Cell(Theme.Feature("pages", "16 pages", "Les flèches en bas du tableau passent d'une page à l'autre. Touchez le numéro pour les voir toutes.")));
            g.Children.Add(Cell(Theme.Feature("board", "7 fonds", "Blanc, quadrillé, ligné, millimétré, pointillé, ardoise ou noir, page par page.")));
            g.Children.Add(Cell(Theme.Feature("save", "Enregistrer un cours", "L'écran et les 16 pages dans un seul fichier, à rouvrir au cours suivant.")));
            g.Children.Add(Cell(Theme.Feature("export", "Exporter les pages", "Une image par page, prête à être partagée avec les apprenants.")));
            s.Children.Add(g);
            s.Children.Add(Theme.Heading("OÙ SONT MES FICHIERS"));
            string[][] places =
            {
                new[] { "camera", "Captures d'écran", "Bureau › Foad Pen › Captures" },
                new[] { "book", "Cours et pages exportées", "Bureau › Foad Pen › Cours" },
                new[] { "schema", "Schémas personnels", "Bureau › Foad Pen › Mes schémas" },
            };
            foreach (string[] p in places)
            {
                Grid row = new Grid();
                row.Margin = new Thickness(0, 0, 0, 8);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                FrameworkElement ic = Ui.Icon(p[0], 18, Theme.Muted);
                ic.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(ic);
                TextBlock a = Ui.Text(p[1], 13.5, Theme.Ink, false);
                a.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(a, 1);
                row.Children.Add(a);
                Border c = Theme.Code(p[2]);
                Grid.SetColumn(c, 2);
                row.Children.Add(c);
                s.Children.Add(row);
            }
            s.Children.Add(Theme.TipBox("Tout est aussi gardé automatiquement : en rouvrant Foad Pen, vous retrouvez vos annotations. Cours › Nouveau cours repart d'une page blanche."));
            return s;
        }

        UIElement PageKeys()
        {
            StackPanel s = new StackPanel();
            s.Children.Add(Theme.Title("Raccourcis"));
            s.Children.Add(Theme.Lead("Ils fonctionnent même quand une autre application est au premier plan."));
            UniformGrid g = Grid2(2);
            foreach (string[] d in Overlay.KeyDefs)
            {
                string label = ov.KeyLabel(d[0]);
                if (label == "PGDN") label = "Page ↓";
                else if (label == "PGUP") label = "Page ↑";
                Grid row = new Grid();
                row.Margin = new Thickness(0, 0, 18, 0);
                row.Height = 38;
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                StackPanel keys = label == "—" ? Theme.Keys("non défini") : Theme.Keys("Ctrl", "Maj", label);
                keys.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(keys);
                string text = d[2];
                int par = text.IndexOf(" (", StringComparison.Ordinal);
                if (par > 0) text = text.Substring(0, par);
                TextBlock t = Ui.Text(text, 13, Theme.Body, false);
                t.VerticalAlignment = VerticalAlignment.Center;
                t.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(t, 1);
                row.Children.Add(t);
                Border line = new Border();
                line.BorderBrush = Theme.Line;
                line.BorderThickness = new Thickness(0, 0, 0, 1);
                Grid.SetColumnSpan(line, 2);
                row.Children.Add(line);
                g.Children.Add(row);
            }
            s.Children.Add(g);
            if (ov.FailedHotkeys.Count > 0)
                s.Children.Add(Theme.TipBox("Ces touches sont déjà utilisées par une autre application : Ctrl+Maj+" + string.Join(", ", ov.FailedHotkeys) + ". Choisissez-en d'autres."));
            Border edit = Theme.Secondary("Modifier les raccourcis", "edit", delegate
            {
                try { System.Diagnostics.Process.Start("notepad.exe", "\"" + Paths.Keys + "\""); }
                catch (Exception ex) { Log.Error("Notepad", ex); }
                MessageBox.Show(this, "Changez les touches dans le fichier qui vient de s'ouvrir, enregistrez-le, puis redémarrez Foad Pen.", Info.Name);
            });
            edit.Margin = new Thickness(0, 18, 0, 0);
            s.Children.Add(edit);
            return s;
        }

        UIElement PageClass()
        {
            StackPanel s = new StackPanel();
            s.Children.Add(Theme.Title("Classe virtuelle"));
            s.Children.Add(Theme.Lead("Vous réduisez BigBlueButton pour montrer un PDF ou écrire au tableau ? Une petite bulle en haut de l'écran vous dit ce qui se passe en classe. Elle marche même si Foad Pen est fermé."));
            UniformGrid g = Grid2(2);
            g.Children.Add(Cell(Theme.Feature("hand", "Main levée", "Le nom de l'étudiant et un bouton pour baisser sa main. Le nom reste dans la bulle tant que la main est levée.")));
            g.Children.Add(Cell(Theme.Feature("mic", "Prise de parole", "Le nom de celui qui parle, tant qu'il parle.")));
            g.Children.Add(Cell(Theme.Feature("chat", "Messages", "Le nom et le texte, puis le nombre de messages non lus dans la bulle.")));
            g.Children.Add(Cell(Theme.Feature("users", "Historique", "La bulle se rétracte toute seule. Touchez-la pour revoir qui est intervenu ; glissez-la pour la déplacer.")));
            s.Children.Add(g);
            bool on = ClassProcess.Enabled;
            s.Children.Add(Theme.Heading(!on ? "BULLE DÉSACTIVÉE" : (ClassProcess.Connected ? "BULLE ACTIVÉE, CLASSE RELIÉE" : "BULLE ACTIVÉE, AUCUNE CLASSE OUVERTE")));
            StackPanel buttons = on
                ? Theme.Row(Theme.Primary("Voir un exemple", "eye", ClassProcess.ShowExample),
                            Theme.Secondary("Désactiver la bulle", null, delegate { ClassProcess.Enabled = false; page.Content = PageClass(); }))
                : Theme.Row(Theme.Primary("Activer la bulle", null, delegate { ClassProcess.Enabled = true; page.Content = PageClass(); }));
            s.Children.Add(buttons);
            s.Children.Add(Theme.TipBox("La première fois, Chrome demande si la classe virtuelle peut accéder aux applications de cet appareil : choisissez « Autoriser »."));
            return s;
        }

        UIElement PageAbout()
        {
            StackPanel s = new StackPanel();
            s.HorizontalAlignment = HorizontalAlignment.Center;
            s.Margin = new Thickness(0, 6, 0, 0);
            ImageSource logo = Ui.Logo();
            if (logo != null)
            {
                Image im = new Image();
                im.Source = logo;
                im.Width = 118; im.Height = 118;
                RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
                s.Children.Add(im);
            }
            Center(s, Info.Name, 28, Theme.Ink, true, new Thickness(0, 14, 0, 0));
            Center(s, "Version " + Info.Version, 13, Theme.Faint, false, new Thickness(0, 2, 0, 12));
            Center(s, "Annotation à l'écran et tableau numérique pour les cours en ligne de la FOAD, Université Jean Lorougnon Guédé.", 14, Theme.Body, false, new Thickness(60, 0, 60, 22));

            StackPanel who = new StackPanel();
            who.HorizontalAlignment = HorizontalAlignment.Center;
            TextBlock role = Ui.Text("CONCEPTION ET DÉVELOPPEMENT", 11, Theme.Faint, true);
            role.HorizontalAlignment = HorizontalAlignment.Center;
            who.Children.Add(role);
            TextBlock name = Ui.Text(Info.Author, 18, Theme.Ink, true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 4, 0, 0);
            who.Children.Add(name);
            Border card = Theme.Card(who, new Thickness(40, 14, 40, 16));
            card.HorizontalAlignment = HorizontalAlignment.Center;
            s.Children.Add(card);

            Center(s, Info.Copyright, 12, Theme.Muted, false, new Thickness(0, 24, 0, 2));
            Center(s, "Windows 10 et 11  ·  .NET Framework 4", 11.5, Theme.Faint, false, new Thickness(0, 0, 0, 18));
            // boutons sur une ou deux lignes selon la largeur, jamais coupés
            WrapPanel b = new WrapPanel();
            foreach (UIElement btn in new UIElement[] {
                Theme.Primary("Rechercher une mise à jour", "update", delegate { Updater.CheckNow(ov); }),
                Theme.Secondary("Code source", "book", delegate
                {
                    try { System.Diagnostics.Process.Start(Info.SourceUrl); }
                    catch (Exception ex) { Log.Error("Code source", ex); }
                }),
                Theme.Secondary("Journal des erreurs", "info", delegate
                {
                    try
                    {
                        if (!File.Exists(Paths.LogFile)) { MessageBox.Show(this, "Aucune erreur n'a été enregistrée.", Info.Name); return; }
                        System.Diagnostics.Process.Start("notepad.exe", "\"" + Paths.LogFile + "\"");
                    }
                    catch (Exception ex) { Log.Error("Journal", ex); }
                }) })
            {
                FrameworkElement fe = (FrameworkElement)btn;
                fe.Margin = new Thickness(5, 0, 5, 10);
                b.Children.Add(btn);
            }
            b.HorizontalAlignment = HorizontalAlignment.Center;
            s.Children.Add(b);
            return s;
        }

        static void Center(StackPanel s, string text, double size, Brush b, bool bold, Thickness margin)
        {
            TextBlock t = Ui.Text(text, size, b, bold);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.TextAlignment = TextAlignment.Center;
            t.TextWrapping = TextWrapping.Wrap;
            t.LineHeight = size * 1.5;
            t.Margin = margin;
            s.Children.Add(t);
        }
    }

    // ------------------------------------------------------------------
    //  Éditeur de formule
    // ------------------------------------------------------------------
    public class FormulaEditor : CardWindow
    {
        readonly Overlay ov;
        readonly TextBox input = new TextBox();
        readonly Border preview = new Border();
        readonly FormulaVisualEditor visual = new FormulaVisualEditor();
        bool visualMode = true;
        Border field, tabVisual, tabText;
        FrameworkElement textPalette, visualPalette;
        TextBlock rawNote;

        public readonly FrameworkElement Target;

        public FormulaEditor(Overlay o) : this(o, null) { }

        public FormulaEditor(Overlay o, FrameworkElement target) : base(760, 0)
        {
            ov = o;
            Target = target;
            Title = target != null ? "Modifier la formule" : "Éditeur de formule";
            StackPanel s = new StackPanel();

            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            head.Margin = new Thickness(0, 0, 0, 22);
            Border tile = Theme.IconTile("maths", 44);
            tile.Margin = new Thickness(0, 0, 14, 0);
            head.Children.Add(tile);
            StackPanel ht = new StackPanel();
            ht.VerticalAlignment = VerticalAlignment.Center;
            ht.Children.Add(Ui.Text(target != null ? "Modifier la formule" : "Éditeur de formule", 20, Theme.Ink, true));
            ht.Children.Add(Ui.Text(target != null ? "Changez les lettres, les valeurs ou la structure : la formule est remplacée sur place"
                                                   : "Tapez dans les cases ; fraction, puissance, racine d'un toucher", 13, Theme.Muted, false));
            head.Children.Add(ht);
            MakeDraggable(head);
            s.Children.Add(head);

            // deux façons d'écrire la même formule : en cases (visuel) ou en texte LaTeX
            StackPanel tabs = new StackPanel();
            tabs.Orientation = Orientation.Horizontal;
            tabs.Margin = new Thickness(0, 0, 0, 10);
            tabVisual = ModeTab("Visuel (cases)", delegate { SetMode(true); });
            tabText = ModeTab("Texte (LaTeX)", delegate { SetMode(false); });
            tabs.Children.Add(tabVisual);
            tabs.Children.Add(tabText);
            s.Children.Add(tabs);

            visual.Changed += delegate
            {
                input.Text = visual.Latex;      // l'aperçu suit par input.TextChanged
                UpdateRawNote();
            };
            visual.Submit += Insert;
            s.Children.Add(visual);
            rawNote = Ui.Text("Les blocs grisés (∑, ln, texte…) se modifient dans l'onglet Texte.", 12, Theme.Muted, false);
            rawNote.Margin = new Thickness(2, 6, 0, 0);
            s.Children.Add(rawNote);

            field = new Border();
            field.CornerRadius = new CornerRadius(10);
            field.BorderBrush = Theme.Line;
            field.BorderThickness = new Thickness(1.5);
            field.Background = Ui.B("#FBFCFC");
            input.BorderThickness = new Thickness(0);
            input.Background = Brushes.Transparent;
            input.FontFamily = new FontFamily("Consolas, Courier New");
            input.FontSize = 17;
            input.Foreground = Theme.Ink;
            input.Padding = new Thickness(12, 10, 12, 10);
            input.Text = "";
            input.TextChanged += delegate { UpdatePreview(); };
            input.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Return) { Insert(); e.Handled = true; } };
            input.GotKeyboardFocus += delegate { field.BorderBrush = Ui.Accent; };
            input.LostKeyboardFocus += delegate { field.BorderBrush = Theme.Line; };
            field.Child = input;
            s.Children.Add(field);

            TextBlock h1 = Theme.Heading("INSÉRER");
            h1.Margin = new Thickness(0, 18, 0, 8);
            s.Children.Add(h1);
            visualPalette = visual.BuildPalette();
            s.Children.Add(visualPalette);
            WrapPanel tpl = new WrapPanel();
            textPalette = tpl;
            foreach (string[] t in Library.Templates)
            {
                string code = t[1];
                Border b = new Border();
                b.Background = Ui.B("#F1F5F3");
                b.CornerRadius = new CornerRadius(7);
                b.Padding = new Thickness(10, 5, 10, 6);
                b.Margin = new Thickness(0, 0, 6, 6);
                b.Cursor = Cursors.Hand;
                b.ToolTip = code;
                b.Child = Ui.Text(t[0], 12.5, Theme.Ink, false);
                b.MouseEnter += delegate { b.Background = Theme.SideActive; };
                b.MouseLeave += delegate { b.Background = Ui.B("#F1F5F3"); };
                Ui.OnClick(b, delegate { InsertCode(code); });
                tpl.Children.Add(b);
            }
            s.Children.Add(tpl);

            TextBlock h2 = Theme.Heading("APERÇU");
            h2.Margin = new Thickness(0, 14, 0, 8);
            s.Children.Add(h2);
            preview.Background = Ui.B("#FAFCFB");
            preview.BorderBrush = Theme.Line;
            preview.BorderThickness = new Thickness(1);
            preview.CornerRadius = new CornerRadius(12);
            // petit écran (ex. 1024×576) : aperçu plus bas pour garder la place utile
            bool small = SystemParameters.WorkArea.Height < 760;
            preview.Height = small ? 110 : 170;
            preview.Padding = new Thickness(16);
            s.Children.Add(preview);

            StackPanel foot = Theme.Row(
                Theme.Secondary("Fermer", null, Close),
                Theme.Primary(target != null ? "Mettre à jour la formule" : "Insérer la formule", "check", Insert));
            foot.HorizontalAlignment = HorizontalAlignment.Right;

            // Le contenu défile ; les boutons restent toujours visibles en bas,
            // et la fenêtre ne dépasse jamais la hauteur utile de l'écran.
            s.Margin = new Thickness(30, 26, 30, 12);
            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = s;
            Border footBar = new Border();
            footBar.BorderBrush = Theme.Line;
            footBar.BorderThickness = new Thickness(0, 1, 0, 0);
            footBar.Background = Brushes.White;
            footBar.Padding = new Thickness(30, 12, 30, 16);
            footBar.Child = foot;
            Grid body = new Grid();
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.Children.Add(scroll);
            Grid.SetRow(footBar, 1);
            body.Children.Add(footBar);
            MaxHeight = SystemParameters.WorkArea.Height;
            SetBody(body);
            AddClose();
            SetMode(true);
            Loaded += delegate
            {
                if (visualMode) visual.FocusEnd();
                else { input.Focus(); input.CaretIndex = input.Text.Length; }
                UpdatePreview();
            };
        }

        Border ModeTab(string text, Action click)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(8);
            b.Padding = new Thickness(14, 6, 14, 7);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.Cursor = Cursors.Hand;
            b.Child = Ui.Text(text, 13, Theme.Ink, true);
            Ui.OnClick(b, click);
            return b;
        }

        void SetMode(bool visualOn)
        {
            if (visualOn && !visualMode) visual.Load(input.Text);   // le texte a pu changer dans l'onglet Texte
            visualMode = visualOn;
            visual.Visibility = visualOn ? Visibility.Visible : Visibility.Collapsed;
            visualPalette.Visibility = visualOn ? Visibility.Visible : Visibility.Collapsed;
            field.Visibility = visualOn ? Visibility.Collapsed : Visibility.Visible;
            textPalette.Visibility = visualOn ? Visibility.Collapsed : Visibility.Visible;
            tabVisual.Background = visualOn ? Theme.SideActive : Ui.B("#F1F5F3");
            tabText.Background = visualOn ? Ui.B("#F1F5F3") : Theme.SideActive;
            UpdateRawNote();
            if (IsLoaded)
            {
                if (visualOn) visual.FocusEnd();
                else { input.Focus(); input.CaretIndex = input.Text.Length; }
            }
        }

        void UpdateRawNote()
        {
            if (rawNote != null) rawNote.Visibility = visualMode && visual.HasRawBlocks ? Visibility.Visible : Visibility.Collapsed;
        }

        public void SetFormula(string latex)
        {
            input.Text = latex;
            input.CaretIndex = input.Text.Length;
            if (visualMode) { visual.Load(latex); visual.FocusEnd(); }
            UpdateRawNote();
        }

        void InsertCode(string code)
        {
            int at = input.SelectionStart;
            input.SelectedText = code;
            input.SelectionLength = 0;
            int caret = at + code.Length;
            int brace = code.IndexOf("{}", StringComparison.Ordinal);
            if (code.StartsWith("^{") || code.StartsWith("_{")) caret = at + 2;
            else if (brace >= 0) caret = at + brace + 1;
            input.CaretIndex = Math.Min(caret, input.Text.Length);
            input.Focus();
        }

        Color PreviewColor()
        {
            Color c = ov.PenColor;
            double lum = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
            return lum > 200 ? Color.FromRgb(0x1D, 0x2A, 0x30) : c;
        }

        void UpdatePreview()
        {
            Viewbox v = new Viewbox();
            v.StretchDirection = StretchDirection.DownOnly;
            v.Child = MathRender.Build(input.Text, PreviewColor(), 46);
            preview.Child = v;
        }

        void Insert()
        {
            if (visualMode) input.Text = visual.Latex;
            if (input.Text.Trim().Length == 0) return;
            if (Target != null) ov.ReplaceFormula(Target, input.Text);
            else ov.InsertElement("math", Ui.Hex(ov.PenColor) + "\u001F" + input.Text, 0);
            Close();   // sinon la fenêtre cacherait la formule posée au centre de l'écran
        }
    }

    /// <summary>Petite annonce affichée une seule fois, à la première ouverture après une mise à jour.</summary>
    public class NewsWindow : CardWindow
    {
        const string Key = "nouveaute_vue", Current = "2.5.0";   // à changer pour annoncer une autre nouveauté

        public static void ShowOnce(Overlay ov)
        {
            if (Settings.Get(Key, "") == Current) return;
            DispatcherTimer t = new DispatcherTimer();
            t.Interval = TimeSpan.FromSeconds(2);                // la barre d'outils s'installe d'abord
            t.Tick += delegate
            {
                t.Stop();
                try { new NewsWindow(ov).Show(); }
                catch (Exception ex) { Log.Error("Annonce des nouveautés", ex); }
            };
            t.Start();
        }

        NewsWindow(Overlay ov) : base(430, 0)
        {
            Title = "Nouveautés de Foad Pen";
            ShowActivated = false;                               // ne prend pas le clavier à PowerPoint ou au navigateur
            if (ov.Bar != null) Owner = ov.Bar;
            StackPanel s = new StackPanel();
            s.Margin = new Thickness(24, 22, 24, 20);
            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            head.Margin = new Thickness(0, 0, 30, 14);
            Border tile = Theme.IconTile("hand", 44);
            tile.Margin = new Thickness(0, 0, 13, 0);
            head.Children.Add(tile);
            StackPanel ht = new StackPanel();
            ht.VerticalAlignment = VerticalAlignment.Center;
            ht.Children.Add(Ui.Text("Nouveau dans Foad Pen " + Info.Version, 12.5, Theme.AccentDark, true));
            ht.Children.Add(Ui.Text("La bulle de la classe virtuelle", 18, Theme.Ink, true));
            head.Children.Add(ht);
            s.Children.Add(head);
            MakeDraggable(head);
            s.Children.Add(Theme.Para("Vous réduisez BigBlueButton pour montrer un PDF ou écrire au tableau ? Une petite bulle en haut de l'écran vous dit qui lève la main, qui parle et qui vous écrit."));
            foreach (string[] l in new[] {
                new[] { "users", "Touchez la bulle pour revoir toutes les interventions." },
                new[] { "eyeoff", "Elle se rétracte toute seule, et marche même si Foad Pen est fermé." },
                new[] { "check", "La première fois, si Chrome demande l'accès aux applications de l'appareil, choisissez « Autoriser »." } })
            {
                Grid row = new Grid();
                row.Margin = new Thickness(0, 0, 0, 9);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                FrameworkElement ic = Ui.Icon(l[0], 17, Theme.AccentDark);
                ic.HorizontalAlignment = HorizontalAlignment.Left;
                ic.VerticalAlignment = VerticalAlignment.Top;
                ic.Margin = new Thickness(0, 1, 0, 0);
                row.Children.Add(ic);
                TextBlock t = Ui.Text(l[1], 13, Theme.Body, false);
                t.TextWrapping = TextWrapping.Wrap;
                t.LineHeight = 19;
                Grid.SetColumn(t, 1);
                row.Children.Add(t);
                s.Children.Add(row);
            }
            TextBlock where = Ui.Text("Elle s'affiche dans les classes virtuelles où la FOAD l'a activée.", 12.5, Theme.Muted, false);
            where.TextWrapping = TextWrapping.Wrap;
            where.Margin = new Thickness(0, 3, 0, 0);
            s.Children.Add(where);
            StackPanel foot = Theme.Row(Theme.Secondary("Voir un exemple", "eye", ClassProcess.ShowExample), Theme.Primary("J'ai compris", null, Close));
            foot.HorizontalAlignment = HorizontalAlignment.Right;
            foot.Margin = new Thickness(0, 18, 0, 0);
            s.Children.Add(foot);
            SetBody(s);
            AddClose();
            PlaceBottomRight(ov);
            Closed += delegate { Settings.Set(Key, Current); };
        }
    }

    public static class SelfTest
    {
        public static List<string> Run(Overlay ov)
        {
            List<string> r = new List<string>();
            bool wasBoard = ov.BoardOn, wasMouse = ov.MouseMode;
            int wasIndex = ov.BoardIndex;
            Tool wasTool = ov.CurrentTool;

            Check(r, "Dossiers sur le Bureau (Foad Pen › Captures, Cours, Mes schémas)", delegate
            {
                Paths.EnsureAll();
                string f = Path.Combine(Paths.Captures, "_test_" + Guid.NewGuid().ToString("N") + ".tmp");
                bool created = false;
                try { using (FileStream fs = new FileStream(f, FileMode.CreateNew, FileAccess.Write)) { created = true; fs.WriteByte(1); } }
                finally { if (created) File.Delete(f); }
                return Paths.Root;
            });
            Check(r, "Raccourcis clavier", delegate
            {
                int ok = Overlay.KeyDefs.Count(d => ov.KeyLabel(d[0]) != "—");
                if (ov.FailedHotkeys.Count > 0) throw new Warning(ok + " actifs ; déjà pris ailleurs : Ctrl+Maj+" + string.Join(", ", ov.FailedHotkeys));
                return ok + " raccourcis actifs";
            });
            Check(r, "Polices (Segoe UI, Cambria Math)", delegate
            {
                HashSet<string> names = new HashSet<string>(Fonts.SystemFontFamilies.Select(f => f.Source), StringComparer.OrdinalIgnoreCase);
                List<string> missing = new string[] { "Segoe UI", "Cambria Math", "Cambria" }.Where(n => !names.Contains(n)).ToList();
                if (missing.Count > 0) throw new Warning("absentes : " + string.Join(", ", missing) + " (police de remplacement utilisée)");
                return "présentes";
            });
            Check(r, "Bibliothèque de formules", delegate
            {
                int n = 0;
                foreach (string[] f in Library.Formulas)
                {
                    FrameworkElement e = MathRender.Build(f[2], Colors.Black, 40);
                    if (e.Width < 20 || e.Height < 20) throw new Exception("rendu vide : " + f[1]);
                    n++;
                }
                MathRender.Build(@"\frac{1}{", Colors.Black, 40);
                return n + " formules affichées (et saisie incomplète tolérée)";
            });
            Check(r, "Schémas intégrés", delegate
            {
                List<KeyValuePair<string, string>> l = Toolbar.BuiltinSchemas();
                if (l.Count == 0) throw new Exception("aucun schéma intégré (compilation sans le dossier assets ?)");
                foreach (KeyValuePair<string, string> kv in l)
                {
                    Canvas c = SvgRender.Render(kv.Value);
                    if (c.Children.Count < 5) throw new Exception("schéma vide : " + kv.Key);
                }
                return l.Count + " schémas affichés";
            });
            Check(r, "Mes schémas", delegate
            {
                int n = Directory.Exists(Paths.MesSchemas) ? Directory.GetFiles(Paths.MesSchemas).Count(f => !f.EndsWith(".txt")) : 0;
                return n + " fichier(s) personnel(s)";
            });
            Check(r, "Éléments (texte, formule, schéma)", delegate
            {
                Overlay.CreateElement("text", "#FF000000\u001F32\u001FEssai");
                Overlay.CreateElement("math", "#FF000000\u001F" + @"\bar{P} = \frac{\sum A_i P_i}{\sum A_i}");
                List<KeyValuePair<string, string>> l = Toolbar.BuiltinSchemas();
                if (l.Count > 0) Overlay.CreateElement("svg", l[0].Value);
                return "créés";
            });
            Check(r, "Tableau : 16 pages et 7 fonds", delegate
            {
                for (int i = 0; i < Overlay.BgNames.Length; i++) if (Overlay.BgBrush(i) == null) throw new Exception("fond " + i);
                for (int i = 0; i < Overlay.PageCount; i++) ov.GoToPage(i);
                ov.GoToPage(0);
                return "pages parcourues";
            });
            Check(r, "Outils (stylo, surligneur, laser, gomme, sélection, formes, texte)", delegate
            {
                foreach (Tool t in Enum.GetValues(typeof(Tool))) ov.SelectTool(t);
                return Enum.GetValues(typeof(Tool)).Length + " outils activés";
            });
            Check(r, "Image d'une page (export)", delegate
            {
                BitmapSource bs = ov.RenderCurrentPage();
                if (bs.PixelWidth < 100) throw new Exception("image vide");
                using (MemoryStream ms = new MemoryStream())
                {
                    PngBitmapEncoder enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(bs));
                    enc.Save(ms);
                }
                return bs.PixelWidth + " × " + bs.PixelHeight + " px";
            });
            Check(r, "Enregistrement / réouverture d'un cours", delegate
            {
                Overlay sample = new Overlay(true);
                try
                {
                    sample.Ink.Strokes.Add(new System.Windows.Ink.Stroke(new System.Windows.Input.StylusPointCollection { new System.Windows.Input.StylusPoint(20, 20), new System.Windows.Input.StylusPoint(100, 100) }));
                    string s1 = sample.Serialize();
                    string tmp = Path.Combine(Path.GetTempPath(), "foadpen_test_" + Guid.NewGuid().ToString("N") + ".foadpen");
                    string back;
                    bool created = false;
                    try { using (FileStream fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write)) { created = true; using (StreamWriter w = new StreamWriter(fs, Encoding.UTF8)) w.Write(s1); } back = File.ReadAllText(tmp, Encoding.UTF8); }
                    finally { if (created) File.Delete(tmp); }
                    if (back != s1) throw new Exception("fichier différent après relecture");
                    string before = Summary(sample);
                    sample.Deserialize(back);
                    string after = Summary(sample);
                    if (before != after) throw new Exception("contenu différent après réouverture (" + before + " / " + after + ")");
                    sample.Deserialize(string.Join("\n", back.Split('\n').Where(x => !x.StartsWith("INK|")).ToArray()));   // comme un cours venu d'un Mac
                    if (Summary(sample) != before) throw new Exception("contenu différent au format du Mac (" + before + " / " + Summary(sample) + ")");
                    return "identique après réouverture, aussi au format du Mac (" + before + ")";
                } finally { sample.Close(); }
            });
            string exchange = Environment.GetEnvironmentVariable("FOADPEN_COURS_MAC");   // essais automatiques : vrai cours enregistré sur un Mac
            if (!string.IsNullOrEmpty(exchange)) Check(r, "Cours enregistré sur un Mac", delegate
            {
                Overlay other = new Overlay(true);
                try
                {
                    other.Deserialize(File.ReadAllText(exchange, Encoding.UTF8));
                    string found = Summary(other);
                    File.WriteAllText(exchange + ".windows", other.Serialize(), new UTF8Encoding(false));
                    return found;
                } finally { other.Close(); }
            });
            Check(r, "Capture d'écran", delegate
            {
                BitmapSource bs = Native.CaptureScreen();
                if (bs.PixelWidth < 100 || bs.PixelHeight < 100) throw new Exception("capture vide");
                return bs.PixelWidth + " × " + bs.PixelHeight + " px";
            });
            Check(r, "Bulle de la classe virtuelle", delegate
            {
                if (!ClassProcess.Enabled) return "désactivée par l'utilisateur";
                if (!ClassProcess.Running) { ClassProcess.Ensure(); throw new Warning("elle ne tournait pas, elle vient d'être relancée"); }
                return ClassProcess.Connected ? "active, classe reliée" : "active, aucune classe ouverte";
            });
            Check(r, "Halo et projecteur", delegate
            {
                ov.ToggleHalo(); ov.ToggleHalo();
                ov.ToggleSpot(); ov.ToggleSpot();
                return "affichés puis retirés";
            });

            try
            {
                ov.SwitchPage(wasBoard, wasIndex);
                ov.CurrentTool = wasTool;
                ov.SetMouseMode(wasMouse);
            }
            catch (Exception ex) { Log.Error("Fin de vérification", ex); }
            return r;
        }

        static string Summary(Overlay ov)
        {
            ov.Serialize();   // synchronise la page courante
            int strokes = 0, points = 0, elems = 0;
            for (int i = -1; i < Overlay.PageCount; i++)
            {
                Page p = i < 0 ? ov.Screen : ov.Board[i];
                strokes += p.Strokes.Count;
                foreach (Stroke st in p.Strokes) points += st.StylusPoints.Count;
                elems += p.Elements.Count;
            }
            return strokes + " traits, " + points + " points, " + elems + " objets";
        }

        class Warning : Exception
        {
            public Warning(string m) : base(m) { }
        }

        static void Check(List<string> r, string name, Func<string> test)
        {
            try { r.Add("✔  " + name + " : " + test()); }
            catch (Warning w) { r.Add("⚠  " + name + " : " + w.Message); }
            catch (Exception ex)
            {
                Log.Error("Vérification " + name, ex);
                r.Add("✘  " + name + " : " + ex.Message);
            }
        }

        public static void RunAndShow(Overlay ov, Window owner = null)
        {
            List<string> lines = Run(ov);
            int bad = lines.Count(l => l.StartsWith("✘"));
            int warn = lines.Count(l => l.StartsWith("⚠"));
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Info.Name + " " + Info.Version + ", vérification du " + DateTime.Now.ToString("dd/MM/yyyy à HH:mm"));
            sb.AppendLine("Windows : " + Environment.OSVersion + "  ·  .NET " + Environment.Version);
            sb.AppendLine();
            foreach (string l in lines) sb.AppendLine(l);
            sb.AppendLine();
            sb.AppendLine(bad == 0 ? (warn == 0 ? "RÉSULTAT : contrôles automatiques réussis." : "RÉSULTAT : contrôles terminés, avec " + warn + " remarque(s).") : "RÉSULTAT : " + bad + " problème(s) détecté(s).");
            string report = sb.ToString();
            bool reportSaved = false;
            string reportName = "verification-" + Guid.NewGuid().ToString("N") + ".txt";
            try { using (FileStream fs = new FileStream(Path.Combine(Paths.Ensure(Paths.Root), reportName), FileMode.CreateNew, FileAccess.Write)) using (StreamWriter writer = new StreamWriter(fs, Encoding.UTF8)) { writer.Write(report); } reportSaved = true; }
            catch (Exception ex) { Log.Error("Rapport", ex); }

            CardWindow w = new CardWindow(660, 0);
            w.Title = "Vérification de Foad Pen";
            StackPanel s = new StackPanel();
            s.Margin = new Thickness(30, 26, 30, 24);

            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            head.Margin = new Thickness(0, 0, 0, 18);
            Brush tone = bad > 0 ? Ui.B("#C62828") : (warn > 0 ? Ui.B("#B7791F") : Ui.Accent);
            Brush soft = bad > 0 ? Ui.B("#FDECEC") : (warn > 0 ? Ui.B("#FFF5DE") : Theme.AccentSoft);
            Border badge = new Border();
            badge.Width = 48; badge.Height = 48;
            badge.CornerRadius = new CornerRadius(24);
            badge.Background = soft;
            FrameworkElement bi = Ui.Icon(bad > 0 ? "close" : (warn > 0 ? "info" : "check"), 24, tone);
            bi.HorizontalAlignment = HorizontalAlignment.Center;
            bi.VerticalAlignment = VerticalAlignment.Center;
            badge.Child = bi;
            badge.Margin = new Thickness(0, 0, 14, 0);
            head.Children.Add(badge);
            StackPanel ht = new StackPanel();
            ht.VerticalAlignment = VerticalAlignment.Center;
            ht.Children.Add(Ui.Text(bad > 0 ? bad + " point(s) à corriger" : (warn > 0 ? "Contrôles terminés, avec " + warn + " remarque(s)" : "Contrôles automatiques réussis"), 20, Theme.Ink, true));
            ht.Children.Add(Ui.Text(reportSaved ? "Rapport : Bureau / Foad Pen / " + reportName : "Rapport non enregistré", 12.5, Theme.Muted, false));
            head.Children.Add(ht);
            w.MakeDraggable(head);
            s.Children.Add(head);

            StackPanel list = new StackPanel();
            foreach (string l in lines)
            {
                string kind = l.Substring(0, 1);
                string rest = l.Substring(1).Trim();
                int sep = rest.IndexOf(" : ", StringComparison.Ordinal);
                string name = sep > 0 ? rest.Substring(0, sep) : rest;
                string detail = sep > 0 ? rest.Substring(sep + 3) : "";
                Brush c = kind == "✘" ? Ui.B("#C62828") : (kind == "⚠" ? Ui.B("#B7791F") : Ui.Accent);
                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                FrameworkElement ic = Ui.Icon(kind == "✘" ? "close" : (kind == "⚠" ? "info" : "check"), 18, c);
                ic.VerticalAlignment = VerticalAlignment.Top;
                ic.Margin = new Thickness(0, 1, 0, 0);
                row.Children.Add(ic);
                StackPanel tx = new StackPanel();
                tx.Children.Add(Ui.Text(name, 13.5, Theme.Ink, true));
                if (detail.Length > 0)
                {
                    TextBlock d = Ui.Text(detail, 12.5, Theme.Muted, false);
                    d.TextWrapping = TextWrapping.Wrap;
                    tx.Children.Add(d);
                }
                Grid.SetColumn(tx, 1);
                row.Children.Add(tx);
                Border b = new Border();
                b.BorderBrush = Theme.Line;
                b.BorderThickness = new Thickness(0, 0, 0, 1);
                b.Padding = new Thickness(0, 9, 0, 9);
                b.Child = row;
                list.Children.Add(b);
            }
            ScrollViewer sv = new ScrollViewer();
            sv.MaxHeight = Math.Min(430, SystemParameters.WorkArea.Height - 260);
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.PanningMode = PanningMode.VerticalOnly;
            sv.Content = list;
            s.Children.Add(sv);

            StackPanel foot = Theme.Row(
                Theme.Secondary("Copier le rapport", null, delegate { try { Clipboard.SetText(report); } catch (Exception) { } }),
                Theme.Primary("Fermer", null, w.Close));
            foot.HorizontalAlignment = HorizontalAlignment.Right;
            foot.Margin = new Thickness(0, 20, 0, 0);
            s.Children.Add(foot);
            w.SetBody(s);
            w.AddClose();
            if (owner != null && owner.IsLoaded) w.Owner = owner;
            else if (ov.Bar != null) w.Owner = ov.Bar;
            w.Show();
            w.Activate();
            if (ov.Bar != null) ov.Bar.Flash(bad == 0 ? "Vérification : contrôles automatiques réussis" : "Vérification : " + bad + " point(s) à corriger");
        }
    }
}
