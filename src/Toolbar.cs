// =====================================================================
//  Foad Pen — barre d'outils, panneaux (formes, maths, schémas, tableau,
//  cours, couleurs) et barre de navigation des pages.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

namespace FoadPen
{
    /// <summary>Panneau flottant ouvert à côté de la barre d'outils.</summary>
    public class Flyout : FloatWindow
    {
        public readonly string Key;
        public Action OnShow;

        public Flyout(string key, string title, UIElement content) : base(true)
        {
            Key = key;
            StackPanel sp = new StackPanel();
            TextBlock t = Ui.Text(title, 13, Brushes.White, true);
            t.Margin = new Thickness(6, 2, 6, 6);
            sp.Children.Add(t);
            sp.Children.Add(content);
            Content = Ui.Panel(sp);
        }

        public void ShowBeside(Toolbar bar, FrameworkElement anchor)
        {
            if (OnShow != null) OnShow();
            if (!IsVisible) { Left = -20000; Top = -20000; Show(); }
            UpdateLayout();
            Rect wa = SystemParameters.WorkArea;
            Point a = new Point(bar.Left, bar.Top + 60);
            try { a = bar.ToDip(anchor.PointToScreen(new Point(0, 0))); } catch (Exception) { }
            double w = ActualWidth, h = ActualHeight;
            double left = bar.Left + bar.ActualWidth - 14;
            if (left + w > wa.Right + 10) left = bar.Left - w + 14;
            double top = a.Y - 30;
            if (top + h > wa.Bottom) top = wa.Bottom - h;
            if (top < wa.Top) top = wa.Top;
            Left = left;
            Top = top;
        }
    }

    public class Toolbar : FloatWindow
    {
        const double PanelWidth = 174;     // 3 boutons par ligne

        readonly Overlay ov;
        IconButton mouseBtn, shapesBtn, haloBtn, spotBtn, boardBtn, hideBtn, clearBtn, mathBtn, schemaBtn, coursBtn;
        readonly Dictionary<Tool, IconButton> toolBtns = new Dictionary<Tool, IconButton>();
        readonly List<Border> colorDots = new List<Border>();
        Border customDot;
        readonly List<KeyValuePair<double, Border>> sizeDots = new List<KeyValuePair<double, Border>>();
        StackPanel body;
        TextBlock status;
        Border fullPanel, tabPanel, lockHost, tabToolHost;
        bool tabMode, flashing, userMoved, locked;
        DateTime lastActivity = DateTime.Now;
        readonly DispatcherTimer idleTimer = new DispatcherTimer();
        FloatWindow toast;
        TextBlock toastText;
        readonly DispatcherTimer toastTimer = new DispatcherTimer();
        const double IdleSeconds = 12;
        Border updateBanner, tabBadge;
        TextBlock updateText;
        readonly DispatcherTimer flashTimer = new DispatcherTimer();

        readonly Dictionary<string, Flyout> flyouts = new Dictionary<string, Flyout>();
        Flyout openFlyout;
        FormulaEditor editor;
        HelpWindow help;
        Action refreshBoardFlyout;

        static readonly Brush DotBorder = Ui.B(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF));

        public Toolbar(Overlay o) : base(true)
        {
            ov = o;
            Title = Info.Name;
            // À l'ouverture, la barre se place sur le bord droit de l'écran principal.
            Rect wa = SystemParameters.WorkArea;
            Left = wa.Right - (PanelWidth + 34);
            Top = wa.Top + Math.Max(6, (wa.Height - 660) / 2);
            Loaded += delegate { DockRight(); };
            // Au démarrage de Windows, la barre des tâches peut apparaître après Foad Pen :
            // on se recale tant que l'utilisateur n'a pas déplacé la barre lui-même.
            SystemParameters.StaticPropertyChanged += delegate(object s, System.ComponentModel.PropertyChangedEventArgs e)
            {
                if (e.PropertyName == "WorkArea" && !userMoved) Dispatcher.BeginInvoke(new Action(DockRight));
            };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { if (!userMoved) Dispatcher.BeginInvoke(new Action(DockRight)); };

            flashTimer.Interval = TimeSpan.FromSeconds(4);
            flashTimer.Tick += delegate { flashTimer.Stop(); flashing = false; Refresh(); };

            locked = Settings.Get("barre_verrouillee", "0") == "1";
            StackPanel main = new StackPanel();
            main.Width = PanelWidth;
            fullPanel = Ui.Panel(main);
            tabPanel = BuildTab();
            tabPanel.Visibility = Visibility.Collapsed;
            Grid layers = new Grid();
            layers.Children.Add(fullPanel);
            layers.Children.Add(tabPanel);
            Content = layers;
            main.Children.Add(BuildHeader());

            // Rétraction automatique après quelques secondes sans utilisation (sauf si verrouillée)
            PreviewMouseDown += delegate { Touch(); };
            PreviewStylusDown += delegate { Touch(); };
            MouseMove += delegate { Touch(); };
            idleTimer.Interval = TimeSpan.FromSeconds(1);
            idleTimer.Tick += delegate { CheckIdle(); };
            idleTimer.Start();
            toastTimer.Interval = TimeSpan.FromSeconds(3.5);
            toastTimer.Tick += delegate { toastTimer.Stop(); if (toast != null) toast.Hide(); };

            WrapPanel quick = Wrap();
            mouseBtn = Btn("mouse", "Souris", "Mode souris : utiliser les applications, l'encre reste affichée" + ov.KeyHint("dessin_souris"), false, delegate { ov.SetMouseMode(true); });
            quick.Children.Add(mouseBtn);
            quick.Children.Add(ToolBtn(Tool.Pen, "pen", "Stylo", "Stylo : écrire / dessiner" + ov.KeyHint("dessin_souris")));
            quick.Children.Add(ToolBtn(Tool.Highlighter, "highlighter", "Surligneur", "Surligneur" + ov.KeyHint("surligneur")));
            main.Children.Add(quick);

            body = new StackPanel();
            main.Children.Add(body);

            WrapPanel tools = Wrap();
            tools.Children.Add(ToolBtn(Tool.Laser, "laser", "Laser", "Pointeur laser : l'encre disparaît toute seule" + ov.KeyHint("laser")));
            tools.Children.Add(ToolBtn(Tool.Eraser, "eraser", "Gomme", "Gomme (touchez un texte, une formule ou un schéma pour l'enlever)" + ov.KeyHint("gomme")));
            tools.Children.Add(ToolBtn(Tool.Select, "select", "Sélection", "Sélection : entourez, refermez la boucle et déplacez sans lever le doigt"));
            shapesBtn = Btn("arrow", "Formes", "Formes : ligne, flèche, rectangle, cercle, repère…", true, null);
            shapesBtn.Click += delegate { ToggleFlyout("formes", shapesBtn); };
            tools.Children.Add(shapesBtn);
            tools.Children.Add(ToolBtn(Tool.Text, "text", "Texte", "Texte : touchez l'écran puis tapez. Entrée = valider, Maj+Entrée = nouvelle ligne" + ov.KeyHint("texte")));
            mathBtn = Btn("maths", "Maths", "Symboles et formules mathématiques", true, null);
            mathBtn.Click += delegate { ToggleFlyout("maths", mathBtn); };
            tools.Children.Add(mathBtn);
            schemaBtn = Btn("schema", "Schémas", "Schémas prêts : bassin versant, cycle de l'eau, hydrogramme, aquifères…", true, null);
            schemaBtn.Click += delegate { ToggleFlyout("schemas", schemaBtn); };
            tools.Children.Add(schemaBtn);
            tools.Children.Add(Btn("image", "Image", "Insérer une image ou un schéma depuis un fichier", false, PickImage));
            haloBtn = Btn("halo", "Halo", "Halo jaune autour du curseur" + ov.KeyHint("halo"), false, delegate { ov.ToggleHalo(); });
            tools.Children.Add(haloBtn);
            body.Children.Add(tools);

            body.Children.Add(Ui.Separator());
            body.Children.Add(BuildColors());
            body.Children.Add(BuildSizes());
            body.Children.Add(Ui.Separator());

            WrapPanel actions = Wrap();
            actions.Children.Add(Btn("undo", "Annuler", "Annuler" + ov.KeyHint("annuler"), false, delegate { ov.Undo(); }));
            actions.Children.Add(Btn("redo", "Rétablir", "Rétablir" + ov.KeyHint("retablir"), false, delegate { ov.Redo(); }));
            clearBtn = Btn("trash", "Effacer", "Effacer la page (ou la sélection)" + ov.KeyHint("tout_effacer"), false, delegate { ov.ClearPage(); });
            actions.Children.Add(clearBtn);
            boardBtn = Btn("board", "Tableau", "Tableau blanc : 16 pages, fonds quadrillé, millimétré…" + ov.KeyHint("tableau"), true, null);
            boardBtn.Click += delegate { ToggleFlyout("tableau", boardBtn); };
            actions.Children.Add(boardBtn);
            hideBtn = Btn("eye", "Masquer", "Masquer / afficher les annotations" + ov.KeyHint("masquer"), false, delegate { ov.ToggleInk(); });
            actions.Children.Add(hideBtn);
            actions.Children.Add(Btn("camera", "Capture", "Capture d'écran annotée → Bureau › Foad Pen › Captures" + ov.KeyHint("capture"), false, delegate { ov.Capture(); }));
            coursBtn = Btn("book", "Cours", "Nouveau, ouvrir, enregistrer, exporter les pages", true, null);
            coursBtn.Click += delegate { ToggleFlyout("cours", coursBtn); };
            actions.Children.Add(coursBtn);
            spotBtn = Btn("spotlight", "Projecteur", "Projecteur : assombrit l'écran sauf autour du curseur" + ov.KeyHint("projecteur"), false, delegate { ov.ToggleSpot(); });
            actions.Children.Add(spotBtn);
            actions.Children.Add(Btn("help", "Aide", "Aide, raccourcis, vérification et à propos", false, ShowHelp));
            body.Children.Add(actions);

            updateBanner = new Border();
            updateBanner.CornerRadius = new CornerRadius(8);
            updateBanner.Background = Ui.Accent;
            updateBanner.Padding = new Thickness(8, 6, 8, 7);
            updateBanner.Margin = new Thickness(2, 6, 2, 0);
            updateBanner.Cursor = Cursors.Hand;
            updateBanner.Visibility = Visibility.Collapsed;
            StackPanel ub = new StackPanel();
            ub.Orientation = Orientation.Horizontal;
            FrameworkElement uic = Ui.Icon("update", 16, Brushes.White);
            uic.Margin = new Thickness(0, 0, 7, 0);
            ub.Children.Add(uic);
            updateText = Ui.Text("", 11.5, Brushes.White, true);
            updateText.VerticalAlignment = VerticalAlignment.Center;
            ub.Children.Add(updateText);
            updateBanner.Child = ub;
            Ui.OnClick(updateBanner, delegate { Updater.Propose(ov); });
            main.Children.Add(updateBanner);

            status = Ui.Text("", 10, Ui.Muted, false);
            status.TextWrapping = TextWrapping.Wrap;
            status.TextAlignment = TextAlignment.Center;
            status.Margin = new Thickness(2, 4, 2, 2);
            main.Children.Add(status);
        }

        // ------------------------------------------------------------ construction
        IconButton Btn(string icon, string caption, string tip, bool flyout, Action click)
        {
            IconButton b = new IconButton(icon, caption, tip, flyout);
            if (click != null) b.Click += delegate { CloseFlyout(); click(); };
            return b;
        }

        IconButton ToolBtn(Tool t, string icon, string caption, string tip)
        {
            IconButton b = Btn(icon, caption, tip, false, delegate { ov.SelectTool(t); });
            toolBtns[t] = b;
            return b;
        }

        static WrapPanel Wrap()
        {
            WrapPanel w = new WrapPanel();
            w.Width = PanelWidth;
            w.HorizontalAlignment = HorizontalAlignment.Center;
            return w;
        }

        UIElement BuildHeader()
        {
            Grid header = new Grid();
            header.Background = Brushes.Transparent;
            header.Cursor = Cursors.SizeAll;
            header.ToolTip = "Glisser pour déplacer la barre";
            header.Margin = new Thickness(0, 0, 0, 4);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            ImageSource logo = Ui.Logo(true);
            if (logo != null)
            {
                Image img = new Image();
                img.Source = logo;
                img.Width = 30;
                img.Height = 30;
                img.Margin = new Thickness(0, 0, 5, 0);
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                header.Children.Add(img);
            }
            TextBlock t1 = Ui.Text(Info.Name, 13.5, Brushes.White, true);
            t1.VerticalAlignment = VerticalAlignment.Center;
            t1.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(t1, 1);
            header.Children.Add(t1);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            lockHost = SmallBtn(locked ? "lock" : "unlock", "", ToggleLock);
            buttons.Children.Add(lockHost);
            buttons.Children.Add(SmallBtn("collapse", "Réduire la barre sur le bord de l'écran", Collapse));
            buttons.Children.Add(SmallBtn("close", "Quitter Foad Pen (les annotations sont gardées)" + ov.KeyHint("quitter"), delegate { ov.Quit(); }));
            Grid.SetColumn(buttons, 2);
            Grid.SetColumnSpan(buttons, 2);
            header.Children.Add(buttons);
            UpdateLock();
            header.MouseLeftButtonDown += delegate
            {
                CloseFlyout();
                double l = Left, t = Top;
                try { DragMove(); } catch (Exception) { }
                if (Math.Abs(Left - l) > 2 || Math.Abs(Top - t) > 2) userMoved = true;
            };
            return header;
        }

        Border SmallBtn(string icon, string tip, Action click)
        {
            Border b = new Border();
            b.Width = 26;
            b.Height = 28;
            b.CornerRadius = new CornerRadius(6);
            b.Background = Brushes.Transparent;
            b.Cursor = Cursors.Hand;
            b.ToolTip = tip;
            b.Child = Ui.Icon(icon, 16, Brushes.White);
            b.MouseEnter += delegate { b.Background = Ui.Hover; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            Ui.OnClick(b, click);
            return b;
        }

        UIElement BuildColors()
        {
            WrapPanel colors = Wrap();
            string[] hex = { "#000000", "#FFFFFF", "#9E9E9E", "#6D4C41", "#E53935", "#EC407A", "#FB8C00", "#FDD835",
                             "#C0CA33", "#43A047", "#00897B", "#00ACC1", "#29B6F6", "#1E88E5", "#3949AB", "#8E24AA" };
            string[] names = { "Noir", "Blanc", "Gris", "Marron", "Rouge", "Rose", "Orange", "Jaune",
                               "Vert clair", "Vert", "Sarcelle", "Cyan", "Bleu ciel", "Bleu", "Indigo", "Violet" };
            for (int i = 0; i < hex.Length; i++)
            {
                Color c = (Color)ColorConverter.ConvertFromString(hex[i]);
                Border dot = Dot(names[i]);
                dot.Background = Ui.B(c);
                dot.Tag = c;
                Border me = dot;
                Ui.OnClick(dot, delegate { CloseFlyout(); ov.SetColor((Color)me.Tag); });
                colors.Children.Add(dot);
            }
            customDot = Dot("Autre couleur…");
            customDot.Background = Ui.Hover;
            TextBlock plus = Ui.Text("+", 14, Brushes.White, true);
            plus.HorizontalAlignment = HorizontalAlignment.Center;
            plus.VerticalAlignment = VerticalAlignment.Center;
            plus.Margin = new Thickness(0, -3, 0, 0);
            customDot.Child = plus;
            Ui.OnClick(customDot, delegate { ToggleFlyout("couleurs", customDot); });
            colors.Children.Add(customDot);
            colors.Margin = new Thickness(0, 2, 0, 2);
            return colors;
        }

        Border Dot(string tip)
        {
            Border dot = new Border();
            dot.Width = 23;
            dot.Height = 23;
            dot.Margin = new Thickness(2.5);
            dot.CornerRadius = new CornerRadius(12);
            dot.Cursor = Cursors.Hand;
            dot.ToolTip = tip;
            colorDots.Add(dot);
            return dot;
        }

        UIElement BuildSizes()
        {
            WrapPanel sizes = Wrap();
            double[] widths = { 2.5, 5, 10 };
            double[] diam = { 6, 11, 17 };
            string[] names = { "Fin", "Moyen", "Épais" };
            for (int i = 0; i < widths.Length; i++)
            {
                Border cell = new Border();
                cell.Width = 54;
                cell.Height = 30;
                cell.Margin = new Thickness(2);
                cell.CornerRadius = new CornerRadius(6);
                cell.Cursor = Cursors.Hand;
                cell.Background = Brushes.Transparent;
                cell.ToolTip = "Épaisseur (et taille du texte) : " + names[i];
                Ellipse el = new Ellipse();
                el.Width = diam[i];
                el.Height = diam[i];
                el.Fill = Brushes.White;
                cell.Child = el;
                double w = widths[i];
                Ui.OnClick(cell, delegate { CloseFlyout(); ov.SetSize(w); });
                sizeDots.Add(new KeyValuePair<double, Border>(w, cell));
                sizes.Children.Add(cell);
            }
            return sizes;
        }

        // ------------------------------------------------------------ panneaux
        /// <summary>Place la barre sur le bord droit de l'écran principal, centrée en hauteur.</summary>
        public void DockRight()
        {
            if (!IsLoaded) return;
            UpdateLayout();
            Rect area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth + 4;
            Top = area.Top + Math.Max(0, (area.Height - ActualHeight) / 2);
        }

        public void OpenBoardPanel()
        {
            if (openFlyout != null && openFlyout.Key == "tableau") return;
            Expand();
            ToggleFlyout("tableau", boardBtn);
        }

        public void CloseFlyout()
        {
            if (openFlyout != null) { openFlyout.Hide(); openFlyout = null; Touch(); }
        }

        public void KeepFlyoutOnTop()
        {
            if (openFlyout != null) Native.BringTop(openFlyout.Hwnd);
        }

        void ToggleFlyout(string key, FrameworkElement anchor)
        {
            if (openFlyout != null && openFlyout.Key == key) { CloseFlyout(); return; }
            CloseFlyout();
            Flyout f;
            if (!flyouts.TryGetValue(key, out f))
            {
                try { f = CreateFlyout(key); }
                catch (Exception ex) { Log.Error("Panneau " + key, ex); Flash("Panneau indisponible : " + ex.Message); return; }
                f.Owner = this;
                f.PreviewMouseDown += delegate { Touch(); };
                f.PreviewStylusDown += delegate { Touch(); };
                flyouts[key] = f;
            }
            openFlyout = f;
            f.ShowBeside(this, anchor);
        }

        Flyout CreateFlyout(string key)
        {
            switch (key)
            {
                case "formes": return new Flyout(key, "Formes", BuildShapes());
                case "maths": return BuildMathFlyout();
                case "schemas": return BuildSchemaFlyout();
                case "tableau": return BuildBoardFlyout();
                case "cours": return new Flyout(key, "Cours", BuildCours());
                case "couleurs": return new Flyout(key, "Autre couleur", BuildPalette());
            }
            throw new ArgumentException(key);
        }

        UIElement BuildShapes()
        {
            WrapPanel w = Wrap();
            object[][] shapes =
            {
                new object[] { Tool.Line, "line", "Ligne" }, new object[] { Tool.Arrow, "arrow", "Flèche" },
                new object[] { Tool.DoubleArrow, "darrow", "Double" }, new object[] { Tool.Dashed, "dashed", "Pointillés" },
                new object[] { Tool.Rect, "rect", "Rectangle" }, new object[] { Tool.Ellipse, "ellipse", "Ellipse" },
                new object[] { Tool.Triangle, "triangle", "Triangle" }, new object[] { Tool.Axes, "axes", "Repère" },
            };
            foreach (object[] s in shapes)
            {
                Tool t = (Tool)s[0];
                IconButton b = new IconButton((string)s[1], (string)s[2], "Glisser pour tracer : " + ((string)s[2]).ToLowerInvariant(), false);
                b.Click += delegate { CloseFlyout(); ov.SelectTool(t); };
                w.Children.Add(b);
            }
            return w;
        }

        static Border Chip(string text, Action click)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(6);
            b.Padding = new Thickness(10, 5, 10, 5);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.Background = Ui.Hover;
            b.Cursor = Cursors.Hand;
            b.Child = Ui.Text(text, 12, Brushes.White, true);
            Ui.OnClick(b, click);
            return b;
        }

        Flyout BuildMathFlyout()
        {
            StackPanel root = new StackPanel();
            root.Width = 430;
            StackPanel tabs = new StackPanel();
            tabs.Orientation = Orientation.Horizontal;
            tabs.Margin = new Thickness(4, 0, 4, 8);
            Border symTab = null, frmTab = null;
            ScrollViewer symView = new ScrollViewer(), frmView = new ScrollViewer();
            foreach (ScrollViewer sv in new ScrollViewer[] { symView, frmView })
            {
                sv.MaxHeight = Math.Min(470, SystemParameters.WorkArea.Height - 120);
                sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                sv.PanningMode = PanningMode.VerticalOnly;
            }
            Action<bool> showSym = null;
            symTab = Chip("Symboles", delegate { showSym(true); });
            frmTab = Chip("Formules", delegate { showSym(false); });
            showSym = delegate(bool sym)
            {
                symView.Visibility = sym ? Visibility.Visible : Visibility.Collapsed;
                frmView.Visibility = sym ? Visibility.Collapsed : Visibility.Visible;
                symTab.Background = sym ? Ui.Accent : Ui.Hover;
                frmTab.Background = sym ? Ui.Hover : Ui.Accent;
            };
            tabs.Children.Add(symTab);
            tabs.Children.Add(frmTab);
            tabs.Children.Add(Chip("Éditeur de formule…", delegate { CloseFlyout(); OpenEditor(null); }));
            root.Children.Add(tabs);

            // Symboles
            StackPanel syms = new StackPanel();
            TextBlock hint = Ui.Text("Pendant une saisie de texte, le symbole est ajouté au texte ; sinon il est posé à l'écran.", 11, Ui.Muted, false);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(4, 0, 4, 6);
            syms.Children.Add(hint);
            foreach (string g in Library.SymbolGroups)
            {
                string[] parts = g.Split('|');
                TextBlock h = Ui.Text(parts[0], 11, Ui.Muted, true);
                h.Margin = new Thickness(4, 6, 0, 2);
                syms.Children.Add(h);
                WrapPanel wp = new WrapPanel();
                foreach (string s in parts[1].Split(' '))
                {
                    if (s.Length == 0) continue;
                    string sym = s;
                    Border b = new Border();
                    b.MinWidth = 38;
                    b.Height = 36;
                    b.Margin = new Thickness(2);
                    b.Padding = new Thickness(4, 0, 4, 0);
                    b.CornerRadius = new CornerRadius(6);
                    b.Background = Brushes.Transparent;
                    b.Cursor = Cursors.Hand;
                    TextBlock tx = Ui.Text(sym, sym.Length > 2 ? 13 : 19, Brushes.White, false);
                    tx.FontFamily = new FontFamily("Cambria Math, Segoe UI Symbol, Segoe UI");
                    tx.HorizontalAlignment = HorizontalAlignment.Center;
                    tx.VerticalAlignment = VerticalAlignment.Center;
                    b.Child = tx;
                    b.MouseEnter += delegate { b.Background = Ui.Hover; };
                    b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
                    Ui.OnClick(b, delegate { InsertSymbol(sym); });
                    wp.Children.Add(b);
                }
                syms.Children.Add(wp);
            }
            symView.Content = syms;
            root.Children.Add(symView);

            // Formules
            StackPanel frm = new StackPanel();
            TextBlock hint2 = Ui.Text("Toucher une formule pour la poser · clic droit pour la modifier dans l'éditeur.", 11, Ui.Muted, false);
            hint2.TextWrapping = TextWrapping.Wrap;
            hint2.Margin = new Thickness(4, 0, 4, 6);
            frm.Children.Add(hint2);
            string cat = null;
            foreach (string[] f in Library.Formulas)
            {
                if (f[0] != cat)
                {
                    cat = f[0];
                    TextBlock h = Ui.Text(cat, 13, Ui.Accent, true);
                    h.Margin = new Thickness(4, 10, 0, 4);
                    frm.Children.Add(h);
                }
                string latex = f[2];
                Border item = new Border();
                item.CornerRadius = new CornerRadius(8);
                item.Padding = new Thickness(8, 4, 8, 6);
                item.Margin = new Thickness(0, 1, 0, 1);
                item.Background = Brushes.Transparent;
                item.Cursor = Cursors.Hand;
                item.ToolTip = latex;
                StackPanel sp = new StackPanel();
                sp.Children.Add(Ui.Text(f[1], 11, Ui.Caption, false));
                Viewbox vb = new Viewbox();
                vb.MaxHeight = 50;
                vb.MaxWidth = 390;
                vb.HorizontalAlignment = HorizontalAlignment.Left;
                vb.StretchDirection = StretchDirection.DownOnly;
                vb.Child = MathRender.Build(latex, Colors.White, 26);
                sp.Children.Add(vb);
                item.Child = sp;
                item.MouseEnter += delegate { item.Background = Ui.Hover; };
                item.MouseLeave += delegate { item.Background = Brushes.Transparent; };
                Ui.OnClick(item, delegate { CloseFlyout(); ov.InsertElement("math", Ui.Hex(ov.PenColor) + "\u001F" + latex, 0); });
                item.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { CloseFlyout(); OpenEditor(latex); e.Handled = true; };
                frm.Children.Add(item);
            }
            frmView.Content = frm;
            root.Children.Add(frmView);
            showSym(false);
            return new Flyout("maths", "Mathématiques", root);
        }

        void InsertSymbol(string sym)
        {
            if (ov.IsEditingText) ov.InsertInText(sym);
            else ov.InsertElement("text", Ui.Hex(ov.PenColor) + "\u001F" + "48" + "\u001F" + sym, 0);
        }

        public void OpenEditor(string latex) { OpenEditor(latex, null); }

        /// <summary>Ouvre l'éditeur ; avec une formule posée en cible, il la modifie au lieu d'en ajouter une.</summary>
        public void OpenEditor(string latex, FrameworkElement target)
        {
            if (editor == null || !editor.IsLoaded || editor.Target != target)
            {
                if (editor != null && editor.IsLoaded) editor.Close();
                editor = new FormulaEditor(ov, target);
                editor.Owner = this;
            }
            if (latex != null) editor.SetFormula(latex);
            editor.Show();
            editor.Activate();
        }

        // schémas intégrés (ressources) : nom de ressource -> contenu
        static List<KeyValuePair<string, string>> builtinSchemas;

        public static List<KeyValuePair<string, string>> BuiltinSchemas()
        {
            if (builtinSchemas != null) return builtinSchemas;
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>();
            Assembly asm = Assembly.GetExecutingAssembly();
            foreach (string n in asm.GetManifestResourceNames().OrderBy(x => x))
            {
                if (!n.StartsWith("FoadPen.schemas.") || !n.EndsWith(".svg")) continue;
                using (Stream s = asm.GetManifestResourceStream(n))
                using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                    l.Add(new KeyValuePair<string, string>(n, r.ReadToEnd()));
            }
            builtinSchemas = l;
            return l;
        }

        Border SchemaCard(string title, FrameworkElement thumb, Action click)
        {
            Border card = new Border();
            card.Width = 150;
            card.Margin = new Thickness(3);
            card.Padding = new Thickness(4);
            card.CornerRadius = new CornerRadius(8);
            card.Background = Brushes.Transparent;
            card.Cursor = Cursors.Hand;
            card.ToolTip = title;
            StackPanel sp = new StackPanel();
            Border white = new Border();
            white.Background = Brushes.White;
            white.CornerRadius = new CornerRadius(4);
            white.Height = 96;
            white.Child = thumb;
            sp.Children.Add(white);
            TextBlock t = Ui.Text(title, 11, Ui.Caption, false);
            t.TextWrapping = TextWrapping.Wrap;
            t.MaxHeight = 30;
            t.Margin = new Thickness(0, 3, 0, 0);
            sp.Children.Add(t);
            card.Child = sp;
            card.MouseEnter += delegate { card.Background = Ui.Hover; };
            card.MouseLeave += delegate { card.Background = Brushes.Transparent; };
            Ui.OnClick(card, click);
            return card;
        }

        Flyout BuildSchemaFlyout()
        {
            StackPanel root = new StackPanel();
            root.Width = 486;
            ScrollViewer sv = new ScrollViewer();
            sv.MaxHeight = Math.Min(520, SystemParameters.WorkArea.Height - 120);
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.PanningMode = PanningMode.VerticalOnly;
            StackPanel inner = new StackPanel();
            sv.Content = inner;
            TextBlock h1 = Ui.Text("Géosciences et hydrologie", 13, Ui.Accent, true);
            h1.Margin = new Thickness(4, 0, 0, 4);
            inner.Children.Add(h1);
            WrapPanel grid = new WrapPanel();
            foreach (KeyValuePair<string, string> kv in BuiltinSchemas())
            {
                string svg = kv.Value;
                string title = SvgRender.Title(svg);
                if (string.IsNullOrEmpty(title)) title = kv.Key;
                FrameworkElement thumb;
                try
                {
                    Viewbox v = new Viewbox();
                    v.Child = SvgRender.Render(svg);
                    thumb = v;
                }
                catch (Exception ex) { Log.Error("Schéma " + title, ex); continue; }
                grid.Children.Add(SchemaCard(title, thumb, delegate { CloseFlyout(); ov.InsertElement("svg", svg, 640); }));
            }
            inner.Children.Add(grid);
            TextBlock h2 = Ui.Text("Mes schémas  (Bureau › Foad Pen › Mes schémas)", 13, Ui.Accent, true);
            h2.Margin = new Thickness(4, 10, 0, 4);
            inner.Children.Add(h2);
            WrapPanel mine = new WrapPanel();
            inner.Children.Add(mine);
            root.Children.Add(sv);
            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.Margin = new Thickness(4, 8, 4, 2);
            buttons.Children.Add(Chip("Ouvrir le dossier « Mes schémas »", delegate { CloseFlyout(); Paths.Open(Paths.MesSchemas); }));
            buttons.Children.Add(Chip("Insérer un fichier…", delegate { CloseFlyout(); PickImage(); }));
            root.Children.Add(buttons);
            Flyout f = new Flyout("schemas", "Schémas", root);
            f.OnShow = delegate { FillMine(mine); };
            return f;
        }

        void FillMine(WrapPanel mine)
        {
            mine.Children.Clear();
            try
            {
                if (!Directory.Exists(Paths.MesSchemas)) Paths.EnsureAll();
                string[] files = Directory.GetFiles(Paths.MesSchemas)
                    .Where(x => new[] { ".svg", ".png", ".jpg", ".jpeg", ".bmp", ".gif" }.Contains(System.IO.Path.GetExtension(x).ToLowerInvariant()))
                    .OrderBy(x => x).Take(60).ToArray();
                foreach (string file in files)
                {
                    string fl = file;
                    FrameworkElement thumb;
                    try
                    {
                        if (fl.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                        {
                            Viewbox v = new Viewbox();
                            v.Child = SvgRender.Render(File.ReadAllText(fl, Encoding.UTF8));
                            thumb = v;
                        }
                        else
                        {
                            BitmapImage bi = new BitmapImage();
                            bi.BeginInit();
                            bi.CacheOption = BitmapCacheOption.OnLoad;
                            bi.DecodePixelWidth = 200;
                            bi.UriSource = new Uri(fl);
                            bi.EndInit();
                            Image im = new Image();
                            im.Source = bi;
                            thumb = im;
                        }
                    }
                    catch (Exception ex) { Log.Error("Vignette " + fl, ex); continue; }
                    mine.Children.Add(SchemaCard(System.IO.Path.GetFileNameWithoutExtension(fl), thumb, delegate { CloseFlyout(); ov.InsertImageFile(fl); }));
                }
                if (files.Length == 0)
                {
                    TextBlock t = Ui.Text("Aucun fichier pour l'instant : déposez vos .svg, .png ou .jpg dans ce dossier.", 11, Ui.Muted, false);
                    t.TextWrapping = TextWrapping.Wrap;
                    t.Margin = new Thickness(6, 0, 6, 0);
                    t.Width = 460;
                    mine.Children.Add(t);
                }
            }
            catch (Exception ex) { Log.Error("Mes schémas", ex); }
        }

        void PickImage()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Title = "Insérer une image ou un schéma";
            dlg.Filter = "Images et schémas|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.svg|Tous les fichiers|*.*";
            try { dlg.InitialDirectory = Paths.Ensure(Paths.MesSchemas); } catch (Exception) { }
            if (dlg.ShowDialog(this) == true) ov.InsertImageFile(dlg.FileName);
        }

        Flyout BuildBoardFlyout()
        {
            StackPanel root = new StackPanel();
            root.Width = 196;
            Border toggle = new Border();
            toggle.CornerRadius = new CornerRadius(8);
            toggle.Padding = new Thickness(8);
            toggle.Cursor = Cursors.Hand;
            TextBlock toggleText = Ui.Text("", 13, Brushes.White, true);
            toggleText.HorizontalAlignment = HorizontalAlignment.Center;
            toggle.Child = toggleText;
            Ui.OnClick(toggle, delegate { ov.ToggleBoard(); RefreshBoardFlyout(); });
            root.Children.Add(toggle);

            TextBlock h = Ui.Text("Fond de la page", 11, Ui.Muted, true);
            h.Margin = new Thickness(2, 10, 0, 4);
            root.Children.Add(h);
            WrapPanel bgs = new WrapPanel();
            List<Border> bgCells = new List<Border>();
            for (int i = 0; i < Overlay.BgNames.Length; i++)
            {
                int style = i;
                Border b = new Border();
                b.Width = 22; b.Height = 22;
                b.Margin = new Thickness(2.5);
                b.CornerRadius = new CornerRadius(4);
                b.Background = Overlay.BgBrush(i);
                b.BorderThickness = new Thickness(1);
                b.Cursor = Cursors.Hand;
                b.ToolTip = Overlay.BgNames[i];
                Ui.OnClick(b, delegate { ov.SetBoardStyle(style); RefreshBoardFlyout(); });
                bgCells.Add(b);
                bgs.Children.Add(b);
            }
            root.Children.Add(bgs);
            TextBlock bgName = Ui.Text("", 11, Ui.Caption, false);
            bgName.Margin = new Thickness(2, 2, 0, 0);
            root.Children.Add(bgName);

            TextBlock h2 = Ui.Text("Pages (16)", 11, Ui.Muted, true);
            h2.Margin = new Thickness(2, 10, 0, 4);
            root.Children.Add(h2);
            WrapPanel pages = new WrapPanel();
            List<Border> pageCells = new List<Border>();
            List<Ellipse> marks = new List<Ellipse>();
            for (int i = 0; i < Overlay.PageCount; i++)
            {
                int idx = i;
                Border b = new Border();
                b.Width = 43; b.Height = 36;
                b.Margin = new Thickness(2);
                b.CornerRadius = new CornerRadius(6);
                b.Cursor = Cursors.Hand;
                b.ToolTip = "Page " + (i + 1);
                Grid g = new Grid();
                TextBlock n = Ui.Text((i + 1).ToString(), 13, Brushes.White, true);
                n.HorizontalAlignment = HorizontalAlignment.Center;
                n.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(n);
                Ellipse mark = new Ellipse();
                mark.Width = 6; mark.Height = 6;
                mark.Fill = Ui.B("#FFCA28");
                mark.HorizontalAlignment = HorizontalAlignment.Right;
                mark.VerticalAlignment = VerticalAlignment.Top;
                mark.Margin = new Thickness(0, 4, 4, 0);
                g.Children.Add(mark);
                b.Child = g;
                Ui.OnClick(b, delegate { ov.GoToPage(idx); RefreshBoardFlyout(); });
                pageCells.Add(b);
                marks.Add(mark);
                pages.Children.Add(b);
            }
            root.Children.Add(pages);
            TextBlock legend = Ui.Text("● = page déjà utilisée", 10, Ui.Muted, false);
            legend.Margin = new Thickness(2, 2, 0, 6);
            root.Children.Add(legend);
            root.Children.Add(Chip("Effacer cette page", delegate { ov.ClearPage(); RefreshBoardFlyout(); }));

            refreshBoardFlyout = delegate
            {
                toggle.Background = ov.BoardOn ? Ui.Hover : Ui.Accent;
                toggleText.Text = ov.BoardOn ? "Revenir à l'écran" : "Afficher le tableau";
                int cur = ov.Board[ov.BoardIndex].Bg;
                for (int i = 0; i < bgCells.Count; i++)
                {
                    bgCells[i].BorderBrush = i == cur ? Ui.Accent : DotBorder;
                    bgCells[i].BorderThickness = new Thickness(i == cur ? 3 : 1);
                }
                bgName.Text = "Fond : " + Overlay.BgNames[cur];
                for (int i = 0; i < pageCells.Count; i++)
                {
                    pageCells[i].Background = (ov.BoardOn && ov.BoardIndex == i) ? Ui.Accent : Ui.Hover;
                    marks[i].Visibility = ov.PageHasContent(i) ? Visibility.Visible : Visibility.Hidden;
                }
            };
            Flyout f = new Flyout("tableau", "Tableau", root);
            f.OnShow = refreshBoardFlyout;
            return f;
        }

        void RefreshBoardFlyout()
        {
            if (refreshBoardFlyout != null) refreshBoardFlyout();
        }

        Border RowBtn(string icon, string text, Action click)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(8);
            b.Padding = new Thickness(8, 7, 12, 7);
            b.Margin = new Thickness(0, 1, 0, 1);
            b.Background = Brushes.Transparent;
            b.Cursor = Cursors.Hand;
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            FrameworkElement ic = Ui.Icon(icon, 20, Brushes.White);
            ic.Margin = new Thickness(0, 0, 10, 0);
            sp.Children.Add(ic);
            TextBlock t = Ui.Text(text, 13, Brushes.White, false);
            t.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(t);
            b.Child = sp;
            b.MouseEnter += delegate { b.Background = Ui.Hover; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            Ui.OnClick(b, delegate { CloseFlyout(); click(); });
            return b;
        }

        UIElement BuildCours()
        {
            StackPanel sp = new StackPanel();
            sp.Width = 250;
            sp.Children.Add(RowBtn("newdoc", "Nouveau cours (tout effacer)", NewLesson));
            sp.Children.Add(RowBtn("folder", "Ouvrir un cours…", OpenLesson));
            sp.Children.Add(RowBtn("save", "Enregistrer le cours…", delegate { SaveLesson(); }));
            sp.Children.Add(RowBtn("export", "Exporter les pages en images", ExportPages));
            sp.Children.Add(RowBtn("folder", "Ouvrir le dossier Foad Pen", delegate { Paths.Open(Paths.Root); }));
            TextBlock t = Ui.Text("Un cours enregistré contient l'écran et les 16 pages du tableau (encre, textes, formules, schémas, images).", 11, Ui.Muted, false);
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(6, 8, 6, 2);
            sp.Children.Add(t);
            return sp;
        }

        bool SaveLesson()
        {
            Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
            dlg.Title = "Enregistrer le cours";
            dlg.Filter = "Cours Foad Pen (*.foadpen)|*.foadpen";
            dlg.FileName = "Cours_" + DateTime.Now.ToString("yyyy-MM-dd_HH'h'mm");
            try { dlg.InitialDirectory = Paths.Ensure(Paths.Cours); } catch (Exception) { }
            if (dlg.ShowDialog(this) != true) return false;
            bool ok = ov.SaveSession(dlg.FileName);
            Flash(ok ? "Cours enregistré : " + System.IO.Path.GetFileName(dlg.FileName) : "Échec de l'enregistrement (voir le journal)");
            return ok;
        }

        void OpenLesson()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Title = "Ouvrir un cours";
            dlg.Filter = "Cours Foad Pen (*.foadpen)|*.foadpen";
            try { dlg.InitialDirectory = Paths.Ensure(Paths.Cours); } catch (Exception) { }
            if (dlg.ShowDialog(this) != true) return;
            if (ov.LoadSession(dlg.FileName))
            {
                Flash("Cours ouvert : " + System.IO.Path.GetFileName(dlg.FileName));
                if (!ov.BoardOn && ov.Board.Any(p => p.Strokes.Count > 0 || p.Elements.Count > 0)) ov.GoToPage(0);
            }
            else Flash("Ce fichier ne contient pas de cours lisible");
        }

        void NewLesson()
        {
            if (ov.HasAnyContent())
            {
                MessageBoxResult r = MessageBox.Show(this, "Enregistrer le cours actuel avant de commencer un nouveau cours ?",
                    Info.Name, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (r == MessageBoxResult.Cancel) return;
                if (r == MessageBoxResult.Yes && !SaveLesson()) return;
            }
            ov.NewLesson();
            Flash("Nouveau cours : écran et 16 pages vides");
        }

        void ExportPages()
        {
            string folder = System.IO.Path.Combine(Paths.Cours, "Pages_" + DateTime.Now.ToString("yyyy-MM-dd_HH'h'mm"));
            try
            {
                ov.ExportPages(folder);
                if (Directory.Exists(folder) && Directory.GetFiles(folder).Length > 0) Paths.Open(folder);
            }
            catch (Exception ex) { Log.Error("Export", ex); Flash("Échec de l'export : " + ex.Message); }
        }

        UIElement BuildPalette()
        {
            WrapPanel w = new WrapPanel();
            w.Width = 12 * 26;
            for (int row = 0; row < 6; row++)
            {
                for (int k = 0; k < 12; k++)
                {
                    double hue = k * 30;
                    double light = new double[] { 0.86, 0.72, 0.58, 0.46, 0.34, 0.22 }[row];
                    Color c = Hsl(hue, 0.78, light);
                    w.Children.Add(Swatch(c));
                }
            }
            for (int k = 0; k < 12; k++)
            {
                byte v = (byte)(255 - k * 23);
                w.Children.Add(Swatch(Color.FromRgb(v, v, v)));
            }
            return w;
        }

        Border Swatch(Color c)
        {
            Border b = new Border();
            b.Width = 22; b.Height = 22;
            b.Margin = new Thickness(2);
            b.CornerRadius = new CornerRadius(4);
            b.Background = Ui.B(c);
            b.BorderBrush = DotBorder;
            b.BorderThickness = new Thickness(1);
            b.Cursor = Cursors.Hand;
            Ui.OnClick(b, delegate
            {
                CloseFlyout();
                customDot.Background = Ui.B(c);
                customDot.Tag = c;
                ov.SetColor(c);
            });
            return b;
        }

        static Color Hsl(double h, double s, double l)
        {
            double c = (1 - Math.Abs(2 * l - 1)) * s;
            double x = c * (1 - Math.Abs((h / 60) % 2 - 1));
            double m = l - c / 2;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }

        // ------------------------------------------------------------ divers
        // ------------------------------------------------ rétraction / verrou
        /// <summary>Onglet compact affiché quand la barre est rétractée.</summary>
        Border BuildTab()
        {
            StackPanel sp = new StackPanel();
            sp.Width = 44;
            ImageSource logo = Ui.Logo(true);
            if (logo != null)
            {
                Image img = new Image();
                img.Source = logo;
                img.Width = 42;
                img.Height = 42;
                img.HorizontalAlignment = HorizontalAlignment.Center;
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                sp.Children.Add(img);
            }
            tabToolHost = new Border();
            tabToolHost.Width = 34;
            tabToolHost.Height = 34;
            tabToolHost.CornerRadius = new CornerRadius(17);
            tabToolHost.Margin = new Thickness(0, 8, 0, 4);
            tabToolHost.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(tabToolHost);
            FrameworkElement chev = Ui.Icon("left", 14, Ui.Muted);
            chev.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(chev);
            tabBadge = new Border();
            tabBadge.Width = 30;
            tabBadge.Height = 22;
            tabBadge.CornerRadius = new CornerRadius(11);
            tabBadge.Background = Ui.B("#F59E0B");
            tabBadge.Margin = new Thickness(0, 6, 0, 0);
            tabBadge.HorizontalAlignment = HorizontalAlignment.Center;
            tabBadge.ToolTip = "Mise à jour disponible";
            FrameworkElement upd = Ui.Icon("update", 14, Brushes.White);
            upd.HorizontalAlignment = HorizontalAlignment.Center;
            upd.VerticalAlignment = VerticalAlignment.Center;
            tabBadge.Child = upd;
            tabBadge.Visibility = Visibility.Collapsed;
            sp.Children.Add(tabBadge);
            Border panel = Ui.Panel(sp);
            panel.Cursor = Cursors.Hand;
            panel.ToolTip = "Afficher la barre d'outils Foad Pen";
            panel.ToolTip = "Toucher pour afficher la barre · glisser pour la déplacer";
            // Toucher = déplier ; glisser = déplacer l'onglet (et la barre avec lui)
            panel.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                double l = Left, t = Top;
                try { DragMove(); } catch (Exception) { }
                if (Math.Abs(Left - l) > 4 || Math.Abs(Top - t) > 4) { userMoved = true; Touch(); }
                else Expand();
            };
            return panel;
        }

        void Touch()
        {
            lastActivity = DateTime.Now;
        }

        void CheckIdle()
        {
            if (tabMode || locked || openFlyout != null || IsMouseOver) return;
            if ((DateTime.Now - lastActivity).TotalSeconds >= IdleSeconds) Collapse();
        }

        /// <summary>Rétracte la barre en un petit onglet, en gardant son bord droit en place.</summary>
        public void Collapse()
        {
            if (tabMode) return;
            CloseFlyout();
            double right = Left + ActualWidth, middle = Top + ActualHeight / 2;
            tabMode = true;
            fullPanel.Visibility = Visibility.Collapsed;
            tabPanel.Visibility = Visibility.Visible;
            Refresh();
            UpdateLayout();
            Place(right, middle);
        }

        public void Expand()
        {
            if (!tabMode) return;
            double right = Left + ActualWidth, middle = Top + ActualHeight / 2;
            tabMode = false;
            if (toast != null) toast.Hide();
            tabPanel.Visibility = Visibility.Collapsed;
            fullPanel.Visibility = Visibility.Visible;
            Touch();
            Refresh();
            UpdateLayout();
            Place(right, middle);
        }

        void Place(double right, double middle)
        {
            Rect wa = SystemParameters.WorkArea;
            double l = right - ActualWidth, t = middle - ActualHeight / 2;
            if (!userMoved) { l = wa.Right - ActualWidth + 4; }
            Left = Math.Max(wa.Left - 6, Math.Min(l, wa.Right - ActualWidth + 6));
            Top = Math.Max(wa.Top - 6, Math.Min(t, wa.Bottom - ActualHeight + 6));
        }

        void ToggleLock()
        {
            locked = !locked;
            Settings.Set("barre_verrouillee", locked ? "1" : "0");
            UpdateLock();
            Touch();
            Flash(locked ? "Barre verrouillée : elle reste affichée" : "Barre déverrouillée : elle se rétracte après " + IdleSeconds + " s sans utilisation");
        }

        void UpdateLock()
        {
            if (lockHost == null) return;
            lockHost.Child = Ui.Icon(locked ? "lock" : "unlock", 15, locked ? Ui.Accent : Brushes.White);
            lockHost.ToolTip = locked ? "Barre verrouillée : elle reste affichée (toucher pour déverrouiller)"
                                      : "Verrouiller la barre : elle ne se rétractera plus toute seule";
        }

        void ShowToast(string msg)
        {
            if (toast == null)
            {
                toast = new FloatWindow(true);
                toast.Owner = this;
                toastText = Ui.Text("", 12.5, Brushes.White, false);
                toastText.MaxWidth = 300;
                toastText.TextWrapping = TextWrapping.Wrap;
                Border b = Ui.Panel(toastText);
                b.Padding = new Thickness(12, 8, 12, 9);
                toast.Content = b;
            }
            toastText.Text = msg;
            if (!toast.IsVisible) { toast.Left = -20000; toast.Show(); }
            toast.UpdateLayout();
            toast.Left = Left - toast.ActualWidth + 12;
            toast.Top = Top + (ActualHeight - toast.ActualHeight) / 2;
            Native.BringTop(toast.Hwnd);
            toastTimer.Stop();
            toastTimer.Start();
        }

        void ShowHelp()
        {
            if (help == null || !help.IsLoaded)
            {
                help = new HelpWindow(ov);
                help.Owner = this;
            }
            help.Show();
            help.Activate();
        }

        public void ShowUpdate(UpdateInfo info)
        {
            string v = Updater.Short(info.Version);
            bool known = updateText.Text.Contains(v);
            updateText.Text = "Mettre à jour (" + v + ")";
            updateBanner.ToolTip = "Toucher pour installer la version " + v + " maintenant : sans désinstaller, Foad Pen se relance tout seul";
            updateBanner.Visibility = Visibility.Visible;
            if (tabBadge != null) tabBadge.Visibility = Visibility.Visible;
            if (!known) Flash("Foad Pen " + v + " est disponible : touchez « Mettre à jour » dans la barre");
        }

        public void Flash(string msg)
        {
            if (tabMode) ShowToast(msg);
            flashing = true;
            status.Text = msg;
            flashTimer.Stop();
            flashTimer.Start();
        }

        static string ToolIcon(Tool t)
        {
            switch (t)
            {
                case Tool.Pen: return "pen";
                case Tool.Highlighter: return "highlighter";
                case Tool.Laser: return "laser";
                case Tool.Eraser: return "eraser";
                case Tool.Select: return "select";
                case Tool.Text: return "text";
                default: return ShapeIcon(t);
            }
        }

        public void Refresh()
        {
            if (tabToolHost != null)
            {
                bool colored = !ov.MouseMode && ov.CurrentTool != Tool.Eraser && ov.CurrentTool != Tool.Select && ov.CurrentTool != Tool.Laser;
                tabToolHost.Background = ov.MouseMode ? Ui.Hover : Ui.Accent;
                tabToolHost.BorderBrush = Ui.B(ov.PenColor);
                tabToolHost.BorderThickness = new Thickness(colored ? 2.5 : 0);
                FrameworkElement ic = Ui.Icon(ov.MouseMode ? "mouse" : ToolIcon(ov.CurrentTool), 18, Brushes.White);
                ic.HorizontalAlignment = HorizontalAlignment.Center;
                ic.VerticalAlignment = VerticalAlignment.Center;
                tabToolHost.Child = ic;
            }
            mouseBtn.Selected = ov.MouseMode;
            foreach (KeyValuePair<Tool, IconButton> kv in toolBtns)
                kv.Value.Selected = !ov.MouseMode && ov.CurrentTool == kv.Key;
            bool shape = !ov.MouseMode && Overlay.IsShape(ov.CurrentTool);
            shapesBtn.Selected = shape;
            string shapeIcon = ShapeIcon(ov.LastShape);
            if (shapesBtn.IconName != shapeIcon) shapesBtn.SetIcon(shapeIcon, Brushes.White);
            bool found = false;
            foreach (Border dot in colorDots)
            {
                bool sel = !found && dot.Tag is Color && (Color)dot.Tag == ov.PenColor;
                if (sel) found = true;
                dot.BorderBrush = sel ? (ov.PenColor == Colors.White ? Ui.Accent : Brushes.White) : DotBorder;
                dot.BorderThickness = new Thickness(sel ? 3 : 1);
            }
            foreach (KeyValuePair<double, Border> kv in sizeDots)
                kv.Value.Background = Math.Abs(kv.Key - ov.PenSize) < 0.01 ? Ui.Accent : Brushes.Transparent;
            boardBtn.Selected = ov.BoardOn;
            boardBtn.Caption.Text = ov.BoardOn ? "Page " + (ov.BoardIndex + 1) : "Tableau";
            hideBtn.Selected = ov.InkHidden;
            hideBtn.Caption.Text = ov.InkHidden ? "Afficher" : "Masquer";
            hideBtn.SetIcon(ov.InkHidden ? "eyeoff" : "eye", Brushes.White);
            haloBtn.Selected = ov.HaloOn;
            spotBtn.Selected = ov.SpotOn;
            clearBtn.Caption.Text = ov.HasSelection ? "Suppr. sél." : "Effacer";
            RefreshBoardFlyout();
            if (!flashing)
            {
                if (ov.MouseMode) status.Text = "Mode souris : touchez un outil pour écrire";
                else if (ov.IsEditingText) status.Text = "Saisie du texte : Entrée pour valider";
                else if (ov.BoardOn) status.Text = "Tableau, page " + (ov.BoardIndex + 1) + " sur " + Overlay.PageCount;
                else status.Text = "Mode dessin";
            }
        }

        static string ShapeIcon(Tool t)
        {
            switch (t)
            {
                case Tool.Line: return "line";
                case Tool.DoubleArrow: return "darrow";
                case Tool.Dashed: return "dashed";
                case Tool.Rect: return "rect";
                case Tool.Ellipse: return "ellipse";
                case Tool.Triangle: return "triangle";
                case Tool.Axes: return "axes";
                default: return "arrow";
            }
        }
    }
}
