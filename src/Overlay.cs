// =====================================================================
//  Foad Pen — calque d'annotation plein écran, tableau à 16 pages,
//  outils, annuler/rétablir, éléments (texte, formules, schémas, images),
//  capture, export, mémorisation des séances.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

namespace FoadPen
{
    public enum Tool { Pen, Highlighter, Laser, Eraser, Select, Line, Arrow, DoubleArrow, Dashed, Rect, Ellipse, Triangle, Axes, Text }

    public class Change
    {
        public readonly Action Undo, Redo;
        public Change(Action undo, Action redo) { Undo = undo; Redo = redo; }
    }

    public class Page
    {
        public readonly StrokeCollection Strokes = new StrokeCollection();
        public List<UIElement> Elements = new List<UIElement>();
        public readonly Stack<Change> UndoStack = new Stack<Change>();
        public readonly Stack<Change> RedoStack = new Stack<Change>();
        public int Bg;
    }

    /// <summary>Description d'un élément posé (pour l'enregistrement).</summary>
    public class ElementInfo
    {
        public readonly string Kind, Data;
        public ElementInfo(string kind, string data) { Kind = kind; Data = data; }
    }

    public class Overlay : Window
    {
        public const int PageCount = 16;
        public static readonly string[] BgNames = { "Blanc", "Quadrillé", "Ligné", "Millimétré", "Pointillé", "Ardoise", "Noir" };

        public InkCanvas Ink;
        public Toolbar Bar;
        public IntPtr Hwnd;
        public Tool CurrentTool = Tool.Pen;
        public Tool LastShape = Tool.Arrow;
        public bool MouseMode = true;
        public bool BoardOn;
        public int BoardIndex;
        public bool InkHidden;
        public bool HaloOn, SpotOn;
        public Color PenColor = Colors.Black;   // couleur au lancement : noir
        public double PenSize = 5;
        public List<string> FailedHotkeys = new List<string>();
        public bool RunSelfTestOnStart;
        public bool StartedAtBoot;

        public readonly Page Screen = new Page();
        public readonly Page[] Board = new Page[PageCount];

        CursorHalo halo;
        Spotlight spot;
        bool replaying;
        readonly Dictionary<Stroke, KeyValuePair<StrokeCollection, DateTime>> laser = new Dictionary<Stroke, KeyValuePair<StrokeCollection, DateTime>>();
        readonly DispatcherTimer laserTimer = new DispatcherTimer();
        readonly DispatcherTimer topmostTimer = new DispatcherTimer();
        readonly DispatcherTimer autosaveTimer = new DispatcherTimer();

        Point shapeStart;
        List<Stroke> shapeStrokes;
        TextBox editingBox;
        UIElement editingOriginal;
        DateTime lastInsert = DateTime.MinValue;
        int cascade;
        Canvas navLayer;
        Border boardNav, navPrev, navNext;
        TextBlock navLabel;
        List<object[]> selSnapshot;

        // sélection au lasso : en refermant la boucle sans lever le doigt, le contenu suit le geste
        List<Point> lassoPts;
        double lassoLen;
        Polyline lassoLine;
        Rectangle moveBox;
        bool lassoMoving;
        Point moveLast;
        List<Stroke> moveStrokes;
        List<UIElement> moveElems;
        readonly Dictionary<string, Cursor> cursorCache = new Dictionary<string, Cursor>();
        static readonly Color SelColor = Color.FromRgb(0x1E, 0x88, 0xE5);

        static readonly Brush NearlyTransparent = Ui.B(Color.FromArgb(1, 0, 0, 0));
        static Brush[] bgBrushes;

        public Page Cur { get { return BoardOn ? Board[BoardIndex] : Screen; } }

        public Overlay() : this(false) { }
        internal Overlay(bool forSelfTest)
        {
            Title = "Foad Pen - calque";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Background = Brushes.Transparent;
            FitScreens();

            for (int k = 0; k < PageCount; k++) Board[k] = new Page();
            Screen.Strokes.StrokesChanged += OnStrokesChanged;
            foreach (Page p in Board) p.Strokes.StrokesChanged += OnStrokesChanged;

            Ink = new InkCanvas();
            Ink.Background = Brushes.Transparent;
            Ink.EditingMode = InkCanvasEditingMode.None;
            Ink.Strokes = Screen.Strokes;
            Grid root = new Grid();
            root.Children.Add(Ink);
            navLayer = new Canvas();
            BuildBoardNav();
            root.Children.Add(navLayer);
            Content = root;

            Ink.PreviewMouseLeftButtonDown += InkDown;
            Ink.PreviewMouseMove += ShapeMove;
            Ink.PreviewMouseLeftButtonUp += ShapeUp;
            Ink.LostMouseCapture += delegate { EndShape(true); if (lassoPts != null) LassoUp(lassoPts[lassoPts.Count - 1]); };
            Ink.SelectionMoving += delegate { selSnapshot = Snapshot(null); };
            Ink.SelectionResizing += delegate { selSnapshot = Snapshot(null); };
            Ink.SelectionMoved += delegate { PushSnapshotChange(); UpdateEditChip(); };
            Ink.SelectionResized += delegate { PushSnapshotChange(); UpdateEditChip(); };
            Ink.SelectionMoving += delegate { if (editChip != null) editChip.Visibility = Visibility.Collapsed; };
            Ink.SelectionResizing += delegate { if (editChip != null) editChip.Visibility = Visibility.Collapsed; };
            Ink.SelectionChanged += delegate
            {
                Refresh();
                // sélection vidée : on revient au lasso de Foad Pen
                if (CurrentTool == Tool.Select && lassoPts == null)
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (CurrentTool != Tool.Select || MouseMode || lassoPts != null) return;
                        bool any = Ink.GetSelectedStrokes().Count > 0 || Ink.GetSelectedElements().Count > 0;
                        if (!any && Ink.EditingMode == InkCanvasEditingMode.Select) Ink.EditingMode = InkCanvasEditingMode.None;
                        Ink.UseCustomCursor = !any;
                        if (!any) Ink.Cursor = Cursors.Cross;
                    }));
            };
            // toucher hors de la sélection : on la quitte avant que le tableau ne démarre son propre lasso
            Ink.PreviewStylusDown += delegate(object sender, StylusDownEventArgs e)
            {
                if (MouseMode || CurrentTool != Tool.Select || !HasSelection) return;
                if (!SelectionHit(e.GetPosition(Ink))) { ClearSelection(); Ink.EditingMode = InkCanvasEditingMode.None; }
            };
            // écrire ou toucher le tableau referme le panneau ouvert à côté de la barre
            Ink.PreviewMouseDown += delegate { if (Bar != null) Bar.CloseFlyout(); };
            Ink.PreviewStylusDown += delegate { if (Bar != null) Bar.CloseFlyout(); };

            laserTimer.Interval = TimeSpan.FromMilliseconds(40);
            laserTimer.Tick += LaserTick;
            topmostTimer.Interval = TimeSpan.FromSeconds(2);
            topmostTimer.Tick += delegate { KeepOnTop(); };
            autosaveTimer.Interval = TimeSpan.FromMinutes(2);
            autosaveTimer.Tick += delegate { SaveSession(Paths.Session); };

            if (forSelfTest) return;
            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closed += OnClosed;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { Dispatcher.BeginInvoke(new Action(FitScreens)); };
        }

        void FitScreens()
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
        }

        /// <summary>Centre de l'écran principal, en coordonnées du calque.</summary>
        public Point ScreenCenter
        {
            get
            {
                return new Point(SystemParameters.PrimaryScreenWidth / 2 - SystemParameters.VirtualScreenLeft,
                                 SystemParameters.PrimaryScreenHeight / 2 - SystemParameters.VirtualScreenTop);
            }
        }

        void OnSourceInitialized(object sender, EventArgs e)
        {
            Hwnd = new WindowInteropHelper(this).Handle;
            // Le calque ne prend pas le focus : PowerPoint, le navigateur… gardent le clavier.
            Native.AddExStyle(Hwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
            HwndSource.FromHwnd(Hwnd).AddHook(WndProc);
            RegisterHotkeys();
        }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            Paths.EnsureAll();
            bool restored = LoadSession(Paths.Session);
            if (StartedAtBoot && restored)
            {
                // Au démarrage de l'ordinateur, les annotations faites sur l'écran la veille
                // n'ont plus de sens : on ne garde que les pages du tableau.
                ClearScreenLayer();
                restored = HasAnyContent();
            }
            Bar = new Toolbar(this);
            Bar.Owner = this;
            Bar.Show();
            SetMouseMode(true);
            topmostTimer.Start();
            autosaveTimer.Start();
            Updater.StartAutomaticChecks(this);
            ClassProcess.Ensure();
            NewsWindow.ShowOnce(this);
            if (Application.Current != null)
                Application.Current.SessionEnding += delegate { CommitText(); SaveSession(Paths.Session); };
            if (FailedHotkeys.Count > 0)
                Bar.Flash("Raccourcis déjà utilisés ailleurs : Ctrl+Maj+" + string.Join(", ", FailedHotkeys));
            else if (restored)
                Bar.Flash(StartedAtBoot ? "Pages du tableau de la dernière séance conservées" : "Annotations de la dernière séance restaurées");
            if (RunSelfTestOnStart)
                Dispatcher.BeginInvoke(new Action(delegate { SelfTest.RunAndShow(this); }), DispatcherPriority.ApplicationIdle);
        }

        void OnClosed(object sender, EventArgs e)
        {
            CommitText();
            SaveSession(Paths.Session);
            foreach (int id in hotkeys.Keys) Native.UnregisterHotKey(Hwnd, id);
            Application.Current.Shutdown();
        }

        public void KeepOnTop()
        {
            Native.BringTop(Hwnd);
            if (spot != null && SpotOn) Native.BringTop(spot.Hwnd);
            if (halo != null && HaloOn) Native.BringTop(halo.Hwnd);
            if (Bar != null) { Native.BringTop(Bar.Hwnd); Bar.KeepFlyoutOnTop(); }
            ClassProcess.KeepOnTop();
        }

        // ============================ Raccourcis ============================
        public static readonly string[][] KeyDefs =
        {
            new[] { "dessin_souris", "D", "Basculer dessin / souris" },
            new[] { "surligneur", "H", "Surligneur" },
            new[] { "laser", "L", "Pointeur laser (encre qui s'efface)" },
            new[] { "gomme", "E", "Gomme" },
            new[] { "texte", "X", "Texte" },
            new[] { "halo", "U", "Halo autour du curseur" },
            new[] { "projecteur", "J", "Projecteur (assombrit l'écran sauf autour du curseur)" },
            new[] { "annuler", "Z", "Annuler" },
            new[] { "retablir", "Y", "Rétablir" },
            new[] { "tout_effacer", "K", "Tout effacer (page courante)" },
            new[] { "tableau", "B", "Afficher / quitter le tableau" },
            new[] { "page_suivante", "PGDN", "Page suivante du tableau" },
            new[] { "page_precedente", "PGUP", "Page précédente du tableau" },
            new[] { "masquer", "I", "Masquer / afficher les annotations" },
            new[] { "capture", "P", "Capture d'écran" },
            new[] { "quitter", "Q", "Quitter" },
        };
        readonly Dictionary<int, Action> hotkeys = new Dictionary<int, Action>();
        readonly Dictionary<string, string> keyLabels = new Dictionary<string, string>();

        static uint ParseVk(string k)
        {
            k = (k ?? "").Trim().ToUpperInvariant();
            if (k.Length == 1 && ((k[0] >= 'A' && k[0] <= 'Z') || (k[0] >= '0' && k[0] <= '9'))) return k[0];
            if (k == "PGUP" || k == "PAGEUP") return 0x21;
            if (k == "PGDN" || k == "PAGEDOWN") return 0x22;
            int n;
            if (k.Length >= 2 && k[0] == 'F' && int.TryParse(k.Substring(1), out n) && n >= 1 && n <= 12) return (uint)(0x6F + n);
            return 0;
        }

        static Dictionary<string, string> LoadKeyConfig()
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(Paths.Keys))
                {
                    Paths.Ensure(Paths.Data);
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("# Foad Pen - raccourcis clavier (toujours Ctrl + Maj + touche)");
                    sb.AppendLine("# Touche : une lettre A-Z, un chiffre 0-9, F1 à F12, PGUP ou PGDN.");
                    sb.AppendLine("# Enregistrez ce fichier puis redémarrez Foad Pen.");
                    sb.AppendLine();
                    foreach (string[] d in KeyDefs) sb.AppendLine(d[0] + " = " + d[1] + "        # " + d[2]);
                    File.WriteAllText(Paths.Keys, sb.ToString(), Encoding.UTF8);
                }
                foreach (string raw in File.ReadAllLines(Paths.Keys, Encoding.UTF8))
                {
                    string line = raw;
                    int hash = line.IndexOf('#');
                    if (hash >= 0) line = line.Substring(0, hash);
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    map[line.Substring(0, eq).Trim().ToLowerInvariant()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (Exception ex) { Log.Error("Raccourcis", ex); }
            return map;
        }

        void RegisterHotkeys()
        {
            Dictionary<string, Action> act = new Dictionary<string, Action>();
            act["dessin_souris"] = delegate { SetMouseMode(!MouseMode); };
            act["surligneur"] = delegate { SelectTool(Tool.Highlighter); };
            act["laser"] = delegate { SelectTool(Tool.Laser); };
            act["gomme"] = delegate { SelectTool(Tool.Eraser); };
            act["texte"] = delegate { SelectTool(Tool.Text); };
            act["halo"] = ToggleHalo;
            act["projecteur"] = ToggleSpot;
            act["annuler"] = Undo;
            act["retablir"] = Redo;
            act["tout_effacer"] = ClearPage;
            act["tableau"] = ToggleBoard;
            act["page_suivante"] = delegate { if (BoardOn) GoToPage(BoardIndex + 1); };
            act["page_precedente"] = delegate { if (BoardOn) GoToPage(BoardIndex - 1); };
            act["masquer"] = ToggleInk;
            act["capture"] = Capture;
            act["quitter"] = Quit;

            Dictionary<string, string> cfg = LoadKeyConfig();
            int id = 1;
            foreach (string[] d in KeyDefs)
            {
                string key = cfg.ContainsKey(d[0]) ? cfg[d[0]].ToUpperInvariant() : d[1];
                uint vk = ParseVk(key);
                if (vk == 0) { key = d[1]; vk = ParseVk(key); }
                if (Native.RegisterHotKey(Hwnd, id, Native.MOD_CONTROL | Native.MOD_SHIFT | Native.MOD_NOREPEAT, vk))
                {
                    hotkeys[id] = act[d[0]];
                    keyLabels[d[0]] = key;
                }
                else FailedHotkeys.Add(key);
                id++;
            }
        }

        public string KeyHint(string name)
        {
            string k;
            return keyLabels.TryGetValue(name, out k) ? "  (Ctrl+Maj+" + k + ")" : "";
        }

        public string KeyLabel(string name)
        {
            string k;
            return keyLabels.TryGetValue(name, out k) ? k : "—";
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY)
            {
                Action a;
                if (hotkeys.TryGetValue(w.ToInt32(), out a))
                {
                    try { a(); } catch (Exception ex) { Log.Error("Raccourci", ex); }
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        // ============================== Modes ===============================
        public void SetMouseMode(bool on)
        {
            CommitText();
            EndShape(true);
            if (on && BoardOn) SwitchPage(false, BoardIndex);
            MouseMode = on;
            if (on) Native.AddExStyle(Hwnd, Native.WS_EX_TRANSPARENT);
            else Native.RemoveExStyle(Hwnd, Native.WS_EX_TRANSPARENT);
            if (on) { ClearSelection(); Ink.EditingMode = InkCanvasEditingMode.None; }
            else { ShowInk(); ApplyTool(); }
            UpdateBackground();
            KeepOnTop();
            Refresh();
        }

        void UpdateBackground()
        {
            if (BoardOn) Background = BgBrush(Cur.Bg);
            else Background = MouseMode ? Brushes.Transparent : NearlyTransparent;
            RefreshBoardNav();
        }

        void ShowInk()
        {
            if (InkHidden) { InkHidden = false; Ink.Visibility = Visibility.Visible; }
        }

        public void SelectTool(Tool t)
        {
            if (IsShape(t)) LastShape = t;
            CurrentTool = t;
            if (MouseMode) SetMouseMode(false);
            else { ShowInk(); ApplyTool(); Refresh(); }
        }

        public void SetColor(Color c)
        {
            PenColor = c;
            if (editingBox != null) { StyleTextBox(editingBox); Refresh(); return; }
            if (CurrentTool == Tool.Eraser || CurrentTool == Tool.Laser || CurrentTool == Tool.Select) CurrentTool = Tool.Pen;
            if (MouseMode) SetMouseMode(false);
            else { ApplyTool(); Refresh(); }
        }

        public void SetSize(double s)
        {
            PenSize = s;
            if (editingBox != null) { StyleTextBox(editingBox); Refresh(); return; }
            if (MouseMode) SetMouseMode(false);
            else { ApplyTool(); Refresh(); }
        }

        public static bool IsShape(Tool t)
        {
            return t == Tool.Line || t == Tool.Arrow || t == Tool.DoubleArrow || t == Tool.Dashed ||
                   t == Tool.Rect || t == Tool.Ellipse || t == Tool.Triangle || t == Tool.Axes;
        }

        void ApplyTool()
        {
            CommitText();
            if (CurrentTool != Tool.Select) ClearSelection();
            Ink.EditingMode = InkCanvasEditingMode.None;
            Ink.UseCustomCursor = false;
            DrawingAttributes da = new DrawingAttributes();
            da.Color = PenColor;
            da.Width = PenSize;
            da.Height = PenSize;
            da.FitToCurve = true;
            da.IgnorePressure = false;
            da.StylusTip = StylusTip.Ellipse;
            switch (CurrentTool)
            {
                case Tool.Pen:
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = TipCursor(PenColor, PenSize, PenSize, false);
                    break;
                case Tool.Highlighter:
                    da.IsHighlighter = true;
                    da.IgnorePressure = true;
                    da.StylusTip = StylusTip.Rectangle;
                    da.Width = PenSize * 1.6;
                    da.Height = PenSize * 4 + 6;
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = TipCursor(PenColor, da.Width, da.Height, true);
                    break;
                case Tool.Laser:
                    da.Color = Color.FromRgb(255, 30, 30);
                    da.Width = 6; da.Height = 6;
                    da.IgnorePressure = true;
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = TipCursor(da.Color, 8, 8, false);
                    break;
                case Tool.Eraser:
                    double s = PenSize * 5 + 14;
                    Ink.EraserShape = new EllipseStylusShape(s, s);
                    Ink.EditingMode = InkCanvasEditingMode.EraseByPoint;
                    break;
                case Tool.Select:
                    // lasso dessiné par Foad Pen ; le mode Sélection du tableau ne sert qu'une fois l'élément choisi
                    Ink.EditingMode = InkCanvasEditingMode.None;
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = Cursors.Cross;
                    break;
                case Tool.Text:
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = Cursors.IBeam;
                    break;
                default:
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = Cursors.Cross;
                    break;
            }
            Ink.DefaultDrawingAttributes = da;
        }

        public void ToggleInk()
        {
            CommitText();
            InkHidden = !InkHidden;
            Ink.Visibility = InkHidden ? Visibility.Hidden : Visibility.Visible;
            Refresh();
        }

        public void ToggleHalo()
        {
            HaloOn = !HaloOn;
            if (HaloOn)
            {
                if (halo == null) { halo = new CursorHalo(); halo.Owner = this; }
                halo.Show();
                halo.Start();
            }
            else if (halo != null) { halo.Stop(); halo.Hide(); }
            KeepOnTop();
            Refresh();
        }

        public void ToggleSpot()
        {
            SpotOn = !SpotOn;
            if (SpotOn)
            {
                if (spot == null) { spot = new Spotlight(); spot.Owner = this; }
                spot.Show();
                spot.Start();
            }
            else if (spot != null) { spot.Stop(); spot.Hide(); }
            KeepOnTop();
            Refresh();
        }

        public void Quit()
        {
            Close();   // les annotations sont mémorisées et réaffichées au lancement suivant
        }

        void Refresh()
        {
            if (Bar != null) Bar.Refresh();
            RefreshBoardNav();
            // après la mise en page, pour connaître la taille réelle de l'élément sélectionné
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateEditChip));
        }

        // ================= Modifier une formule ou un texte posé =================
        Border editChip;
        FrameworkElement editChipTarget;

        /// <summary>Élément formule ou texte seul dans la sélection, sinon null.</summary>
        FrameworkElement EditableSelection()
        {
            if (!HasSelection || lassoPts != null || Ink.GetSelectedStrokes().Count > 0) return null;
            var els = Ink.GetSelectedElements();
            if (els.Count != 1) return null;
            FrameworkElement fe = els[0] as FrameworkElement;
            ElementInfo info = fe != null ? fe.Tag as ElementInfo : null;
            return info != null && (info.Kind == "math" || info.Kind == "text") ? fe : null;
        }

        /// <summary>Bouton « Modifier » posé juste au-dessus de la formule ou du texte sélectionné.</summary>
        void UpdateEditChip()
        {
            if (navLayer == null) return;
            FrameworkElement target = MouseMode ? null : EditableSelection();
            if (target == null)
            {
                if (editChip != null) editChip.Visibility = Visibility.Collapsed;
                editChipTarget = null;
                return;
            }
            if (editChip == null)
            {
                editChip = new Border();
                editChip.Background = Ui.B("#1E88E5");
                editChip.CornerRadius = new CornerRadius(17);
                editChip.Padding = new Thickness(12, 6, 15, 7);
                editChip.Cursor = Cursors.Hand;
                editChip.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Opacity = 0.3 };
                StackPanel row = new StackPanel();
                row.Orientation = Orientation.Horizontal;
                FrameworkElement ic = Ui.Icon("edit", 17, Brushes.White);
                ic.Margin = new Thickness(0, 0, 7, 0);
                ic.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(ic);
                TextBlock tx = new TextBlock();
                tx.Foreground = Brushes.White;
                tx.FontFamily = new FontFamily("Segoe UI");
                tx.FontSize = 14;
                tx.FontWeight = FontWeights.SemiBold;
                tx.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(tx);
                editChip.Child = row;
                editChip.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) { e.Handled = true; EditSelected(); };
                editChip.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { e.Handled = true; };
                navLayer.Children.Add(editChip);
            }
            ElementInfo info = (ElementInfo)target.Tag;
            ((TextBlock)((StackPanel)editChip.Child).Children[1]).Text = info.Kind == "math" ? "Modifier la formule" : "Modifier le texte";
            editChipTarget = target;
            editChip.Visibility = Visibility.Visible;
            editChip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Rect b = Ink.GetSelectionBounds();
            double x = b.X + b.Width / 2 - editChip.DesiredSize.Width / 2;
            double y = b.Y - editChip.DesiredSize.Height - 22;   // au-dessus des poignées
            if (y < 4) y = b.Bottom + 22;
            Canvas.SetLeft(editChip, Math.Max(4, x));
            Canvas.SetTop(editChip, y);
        }

        void EditSelected()
        {
            FrameworkElement el = editChipTarget;
            if (el == null || !Ink.Children.Contains(el)) return;
            ElementInfo info = el.Tag as ElementInfo;
            if (info == null) return;
            if (info.Kind == "math") EditFormula(el);
            else if (info.Kind == "text")
            {
                ClearSelection();
                CurrentTool = Tool.Text;
                ApplyTool();
                EditText(el, info);
                Refresh();
            }
        }

        /// <summary>Ouvre l'éditeur de formule sur une formule déjà posée.</summary>
        public void EditFormula(FrameworkElement el)
        {
            ElementInfo info = el.Tag as ElementInfo;
            if (info == null || info.Kind != "math" || Bar == null) return;
            string[] f = info.Data.Split('\u001F');
            Bar.OpenEditor(f.Length > 1 ? f[1] : info.Data, el);
        }

        /// <summary>Remplace une formule posée par sa version modifiée, au même endroit et à la même échelle.</summary>
        public void ReplaceFormula(FrameworkElement old, string latex)
        {
            if (old == null || !Ink.Children.Contains(old)) { InsertElement("math", Ui.Hex(PenColor) + "\u001F" + latex, 0); return; }
            ElementInfo info = (ElementInfo)old.Tag;
            string color = info.Data.Split('\u001F')[0];
            Viewbox nv;
            try { nv = (Viewbox)CreateElement("math", color + "\u001F" + latex); }
            catch (Exception ex)
            {
                Log.Error("Formule", ex);
                if (Bar != null) Bar.Flash("Formule illisible : " + ex.Message);
                return;
            }
            Viewbox oldBox = old as Viewbox;
            double scale = 1;
            if (oldBox != null && oldBox.Child != null && old.ActualWidth > 0)
            {
                oldBox.Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (oldBox.Child.DesiredSize.Width > 0) scale = old.ActualWidth / oldBox.Child.DesiredSize.Width;
            }
            nv.Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size nat = nv.Child.DesiredSize;
            if (nat.Width < 1 || nat.Height < 1) nat = new Size(200, 60);
            nv.Width = nat.Width * scale;
            nv.Height = nat.Height * scale;
            double x = InkCanvas.GetLeft(old), y = InkCanvas.GetTop(old);
            InkCanvas.SetLeft(nv, double.IsNaN(x) ? 0 : x);
            InkCanvas.SetTop(nv, double.IsNaN(y) ? 0 : y);
            ClearSelection();
            int at = Ink.Children.IndexOf(old);
            Ink.Children.Remove(old);
            Ink.Children.Insert(Math.Max(0, at), nv);
            Push(ElemChange(new List<UIElement> { nv }, new List<UIElement> { old }));
            CurrentTool = Tool.Select;
            ApplyTool();
            SelectItems(new List<Stroke>(), new List<UIElement> { nv });
            if (Bar != null) Bar.Flash("Formule modifiée");
        }

        // ============================== Pages ===============================
        public static Brush BgBrush(int style)
        {
            if (bgBrushes == null)
            {
                bgBrushes = new Brush[BgNames.Length];
                Brush white = Ui.B(Colors.White);
                bgBrushes[0] = white;
                bgBrushes[1] = Tile(24, 24, "M0 0 L24 0 M0 0 L0 24", "#C9DDF2", 1, null, 0);
                bgBrushes[2] = Tile(32, 32, "M0 31.5 L32 31.5", "#B3CDE8", 1, null, 0);
                bgBrushes[3] = Tile(50, 50, "M5 0 L5 50 M10 0 L10 50 M15 0 L15 50 M20 0 L20 50 M30 0 L30 50 M35 0 L35 50 M40 0 L40 50 M45 0 L45 50 M0 5 L50 5 M0 10 L50 10 M0 15 L50 15 M0 20 L50 20 M0 30 L50 30 M0 35 L50 35 M0 40 L50 40 M0 45 L50 45",
                                    "#FFD9C7", 0.6, "M0 0 L50 0 M0 0 L0 50 M25 0 L25 50 M0 25 L50 25", 1.2);
                bgBrushes[4] = DotTile();
                bgBrushes[5] = Ui.B(Color.FromRgb(0x1F, 0x3B, 0x2D));
                bgBrushes[6] = Ui.B(Color.FromRgb(0x1A, 0x1C, 0x20));
            }
            return bgBrushes[Math.Max(0, Math.Min(style, bgBrushes.Length - 1))];
        }

        static Brush Tile(double w, double h, string d, string color, double thick, string d2, double thick2)
        {
            DrawingGroup dg = new DrawingGroup();
            dg.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, w, h))));
            dg.Children.Add(new GeometryDrawing(null, new Pen(Ui.B(color), thick), Geometry.Parse(d)));
            if (d2 != null) dg.Children.Add(new GeometryDrawing(null, new Pen(Ui.B("#F4A582"), thick2), Geometry.Parse(d2)));
            DrawingBrush b = new DrawingBrush(dg);
            b.TileMode = TileMode.Tile;
            b.Viewport = new Rect(0, 0, w, h);
            b.ViewportUnits = BrushMappingMode.Absolute;
            b.Viewbox = new Rect(0, 0, w, h);
            b.ViewboxUnits = BrushMappingMode.Absolute;
            b.Freeze();
            return b;
        }

        static Brush DotTile()
        {
            DrawingGroup dg = new DrawingGroup();
            dg.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));
            dg.Children.Add(new GeometryDrawing(Ui.B("#9FB0BC"), null, new EllipseGeometry(new Point(12, 12), 1.4, 1.4)));
            DrawingBrush b = new DrawingBrush(dg);
            b.TileMode = TileMode.Tile;
            b.Viewport = new Rect(0, 0, 24, 24);
            b.ViewportUnits = BrushMappingMode.Absolute;
            b.Viewbox = new Rect(0, 0, 24, 24);
            b.ViewboxUnits = BrushMappingMode.Absolute;
            b.Freeze();
            return b;
        }

        // ------------- navigation des pages, intégrée au bas du tableau -------------
        void BuildBoardNav()
        {
            boardNav = new Border();
            boardNav.CornerRadius = new CornerRadius(24);
            boardNav.BorderThickness = new Thickness(1);
            boardNav.Padding = new Thickness(4);
            System.Windows.Media.Effects.DropShadowEffect sh = new System.Windows.Media.Effects.DropShadowEffect();
            sh.BlurRadius = 14;
            sh.ShadowDepth = 1;
            sh.Direction = 270;
            sh.Opacity = 0.16;
            boardNav.Effect = sh;
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            navPrev = NavButton("Page précédente" + KeyHint("page_precedente"), delegate { GoToPage(BoardIndex - 1); });
            navNext = NavButton("Page suivante" + KeyHint("page_suivante"), delegate { GoToPage(BoardIndex + 1); });
            navLabel = new TextBlock();
            navLabel.FontFamily = new FontFamily("Segoe UI");
            navLabel.FontSize = 15;
            navLabel.FontWeight = FontWeights.SemiBold;
            navLabel.MinWidth = 78;
            navLabel.TextAlignment = TextAlignment.Center;
            navLabel.VerticalAlignment = VerticalAlignment.Center;
            Border labelHost = new Border();
            labelHost.Background = Brushes.Transparent;
            labelHost.Cursor = Cursors.Hand;
            labelHost.ToolTip = "Voir toutes les pages";
            labelHost.Child = navLabel;
            Ui.OnClick(labelHost, delegate { if (Bar != null) Bar.OpenBoardPanel(); });
            sp.Children.Add(navPrev);
            sp.Children.Add(labelHost);
            sp.Children.Add(navNext);
            boardNav.Child = sp;
            boardNav.Visibility = Visibility.Collapsed;
            boardNav.SizeChanged += delegate { PlaceBoardNav(); };
            navLayer.Children.Add(boardNav);
        }

        Border NavButton(string tip, Action click)
        {
            Border b = new Border();
            b.Width = 46;
            b.Height = 40;
            b.CornerRadius = new CornerRadius(20);
            b.Background = Brushes.Transparent;
            b.Cursor = Cursors.Hand;
            b.ToolTip = tip;
            b.MouseEnter += delegate { if (b.Opacity > 0.9) b.Background = Cur.Bg >= 5 ? Ui.B(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)) : Ui.B("#ECF0F2"); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            Ui.OnClick(b, delegate { if (b.Opacity > 0.9) click(); });
            return b;
        }

        void RefreshBoardNav()
        {
            if (boardNav == null) return;
            if (!BoardOn) { boardNav.Visibility = Visibility.Collapsed; return; }
            bool dark = Cur.Bg >= 5;
            Brush fg = dark ? Brushes.White : Ui.B("#37474F");
            boardNav.Background = dark ? Ui.B(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF)) : Ui.B(Color.FromArgb(0xF5, 0xFF, 0xFF, 0xFF));
            boardNav.BorderBrush = dark ? Ui.B(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)) : Ui.B("#DCE3E7");
            navLabel.Foreground = fg;
            navLabel.Text = (BoardIndex + 1) + " / " + PageCount;
            navPrev.Child = Centered(Ui.Icon("left", 20, fg));
            navNext.Child = Centered(Ui.Icon("right", 20, fg));
            navPrev.Opacity = BoardIndex > 0 ? 1 : 0.3;
            navNext.Opacity = BoardIndex < PageCount - 1 ? 1 : 0.3;
            navPrev.Background = Brushes.Transparent;
            navNext.Background = Brushes.Transparent;
            boardNav.Visibility = Visibility.Visible;
            PlaceBoardNav();
        }

        static FrameworkElement Centered(FrameworkElement e)
        {
            e.HorizontalAlignment = HorizontalAlignment.Center;
            e.VerticalAlignment = VerticalAlignment.Center;
            return e;
        }

        void PlaceBoardNav()
        {
            if (boardNav == null) return;
            Rect wa = SystemParameters.WorkArea;
            double w = boardNav.ActualWidth > 0 ? boardNav.ActualWidth : 180;
            double h = boardNav.ActualHeight > 0 ? boardNav.ActualHeight : 50;
            Canvas.SetLeft(boardNav, wa.Left + wa.Width / 2 - SystemParameters.VirtualScreenLeft - w / 2);
            Canvas.SetTop(boardNav, wa.Bottom - SystemParameters.VirtualScreenTop - h - 22);
        }

        void ClearScreenLayer()
        {
            if (BoardOn) return;
            Replay(delegate { Screen.Strokes.Clear(); });
            Screen.Elements = new List<UIElement>();
            Screen.UndoStack.Clear();
            Screen.RedoStack.Clear();
            Ink.Children.Clear();
        }

        /// <summary>Change de page : écran (board=false) ou page du tableau.</summary>
        public void SwitchPage(bool board, int index)
        {
            CommitText();
            EndShape(true);
            ClearSelection();
            Page from = Cur;
            from.Elements = Ink.Children.Cast<UIElement>().ToList();
            Ink.Children.Clear();
            BoardOn = board;
            BoardIndex = Math.Max(0, Math.Min(PageCount - 1, index));
            Page to = Cur;
            Ink.Strokes = to.Strokes;
            foreach (UIElement el in to.Elements) Ink.Children.Add(el);
            UpdateBackground();
            Refresh();
        }

        public void ToggleBoard()
        {
            if (BoardOn) SwitchPage(false, BoardIndex);
            else
            {
                if (MouseMode) { MouseMode = false; Native.RemoveExStyle(Hwnd, Native.WS_EX_TRANSPARENT); ShowInk(); ApplyTool(); }
                SwitchPage(true, BoardIndex);
            }
            KeepOnTop();
        }

        public void GoToPage(int index)
        {
            if (index < 0 || index >= PageCount) return;
            if (MouseMode) { MouseMode = false; Native.RemoveExStyle(Hwnd, Native.WS_EX_TRANSPARENT); ShowInk(); ApplyTool(); }
            SwitchPage(true, index);
            KeepOnTop();
        }

        public void SetBoardStyle(int style)
        {
            if (!BoardOn) GoToPage(BoardIndex);
            Cur.Bg = Math.Max(0, Math.Min(style, BgNames.Length - 1));
            UpdateBackground();
            Refresh();
        }

        public bool PageHasContent(int i)
        {
            Page p = Board[i];
            if (BoardOn && i == BoardIndex) return p.Strokes.Count > 0 || Ink.Children.Count > 0;
            return p.Strokes.Count > 0 || p.Elements.Count > 0;
        }

        // ======================== Annuler / Rétablir ========================
        void Replay(Action a)
        {
            replaying = true;
            try { a(); } finally { replaying = false; }
        }

        void Push(Change c)
        {
            Cur.UndoStack.Push(c);
            Cur.RedoStack.Clear();
        }

        Change StrokeChange(StrokeCollection target, List<Stroke> added, List<Stroke> removed)
        {
            return new Change(
                delegate { Replay(delegate { foreach (Stroke s in added) if (target.Contains(s)) target.Remove(s); foreach (Stroke s in removed) if (!target.Contains(s)) target.Add(s); }); },
                delegate { Replay(delegate { foreach (Stroke s in removed) if (target.Contains(s)) target.Remove(s); foreach (Stroke s in added) if (!target.Contains(s)) target.Add(s); }); });
        }

        Change ElemChange(List<UIElement> added, List<UIElement> removed)
        {
            return new Change(
                delegate { foreach (UIElement e in added) Ink.Children.Remove(e); foreach (UIElement e in removed) if (!Ink.Children.Contains(e)) Ink.Children.Add(e); },
                delegate { foreach (UIElement e in removed) Ink.Children.Remove(e); foreach (UIElement e in added) if (!Ink.Children.Contains(e)) Ink.Children.Add(e); });
        }

        static Change Combine(Change a, Change b)
        {
            return new Change(delegate { b.Undo(); a.Undo(); }, delegate { a.Redo(); b.Redo(); });
        }

        void OnStrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
        {
            if (replaying || sender != Ink.Strokes) return;
            List<Stroke> added = new List<Stroke>(), removed = new List<Stroke>();
            bool laserStroke = CurrentTool == Tool.Laser && shapeStrokes == null && e.Removed.Count == 0;
            foreach (Stroke st in e.Added)
            {
                if (laserStroke)
                {
                    laser[st] = new KeyValuePair<StrokeCollection, DateTime>(Ink.Strokes, DateTime.Now);
                    if (!laserTimer.IsEnabled) laserTimer.Start();
                }
                else added.Add(st);
            }
            foreach (Stroke st in e.Removed)
            {
                if (laser.ContainsKey(st)) laser.Remove(st);
                else removed.Add(st);
            }
            if (added.Count == 0 && removed.Count == 0) return;
            Push(StrokeChange(Ink.Strokes, added, removed));
        }

        public void Undo()
        {
            CommitText();
            ClearSelection();
            if (Cur.UndoStack.Count == 0) return;
            Change c = Cur.UndoStack.Pop();
            c.Undo();
            Cur.RedoStack.Push(c);
        }

        public void Redo()
        {
            CommitText();
            ClearSelection();
            if (Cur.RedoStack.Count == 0) return;
            Change c = Cur.RedoStack.Pop();
            c.Redo();
            Cur.UndoStack.Push(c);
        }

        void RemoveItems(List<Stroke> strokes, List<UIElement> elems)
        {
            if (strokes.Count == 0 && elems.Count == 0) return;
            StrokeCollection target = Ink.Strokes;
            Replay(delegate { foreach (Stroke s in strokes) if (target.Contains(s)) target.Remove(s); });
            foreach (UIElement el in elems) Ink.Children.Remove(el);
            Push(Combine(StrokeChange(target, new List<Stroke>(), strokes), ElemChange(new List<UIElement>(), elems)));
        }

        /// <summary>Efface la page courante (ou seulement la sélection s'il y en a une).</summary>
        public void ClearPage()
        {
            CommitText();
            if (HasSelection) { DeleteSelection(); return; }
            List<Stroke> strokes = Ink.Strokes.Where(s => !laser.ContainsKey(s)).ToList();
            RemoveItems(strokes, Ink.Children.Cast<UIElement>().ToList());
        }

        public bool HasSelection
        {
            get { return Ink.EditingMode == InkCanvasEditingMode.Select && (Ink.GetSelectedStrokes().Count > 0 || Ink.GetSelectedElements().Count > 0); }
        }

        public void DeleteSelection()
        {
            List<Stroke> s = Ink.GetSelectedStrokes().ToList();
            List<UIElement> e = Ink.GetSelectedElements().ToList();
            ClearSelection();
            RemoveItems(s, e);
        }

        void ClearSelection()
        {
            try
            {
                if (Ink.GetSelectedStrokes().Count > 0 || Ink.GetSelectedElements().Count > 0)
                    Ink.Select(new StrokeCollection(), new UIElement[0]);
            }
            catch (Exception ex) { Log.Error("Sélection", ex); }
        }

        // instantané (déplacement / redimensionnement de la sélection)
        List<object[]> Snapshot(List<object[]> like)
        {
            List<object[]> l = new List<object[]>();
            if (like == null) return SnapshotOf(Ink.GetSelectedStrokes(), Ink.GetSelectedElements());
            else
            {
                foreach (object[] o in like)
                {
                    Stroke s = o[0] as Stroke;
                    if (s != null) l.Add(new object[] { s, s.StylusPoints.Clone(), s.DrawingAttributes.Clone() });
                    else l.Add(new object[] { o[0], ElemRect((UIElement)o[0]) });
                }
            }
            return l;
        }

        static List<object[]> SnapshotOf(IEnumerable<Stroke> strokes, IEnumerable<UIElement> elems)
        {
            List<object[]> l = new List<object[]>();
            foreach (Stroke s in strokes) l.Add(new object[] { s, s.StylusPoints.Clone(), s.DrawingAttributes.Clone() });
            foreach (UIElement e in elems) l.Add(new object[] { e, ElemRect(e) });
            return l;
        }

        static Rect ElemRect(UIElement e)
        {
            FrameworkElement fe = e as FrameworkElement;
            double w = fe != null ? fe.Width : double.NaN, h = fe != null ? fe.Height : double.NaN;
            return new Rect(InkCanvas.GetLeft(e), InkCanvas.GetTop(e), double.IsNaN(w) ? 0 : w, double.IsNaN(h) ? 0 : h);
        }

        static void Restore(List<object[]> snap)
        {
            foreach (object[] o in snap)
            {
                Stroke s = o[0] as Stroke;
                if (s != null)
                {
                    s.StylusPoints = ((StylusPointCollection)o[1]).Clone();
                    s.DrawingAttributes = ((DrawingAttributes)o[2]).Clone();
                }
                else
                {
                    UIElement e = (UIElement)o[0];
                    Rect r = (Rect)o[1];
                    InkCanvas.SetLeft(e, r.X);
                    InkCanvas.SetTop(e, r.Y);
                    FrameworkElement fe = e as FrameworkElement;
                    if (fe != null)
                    {
                        fe.Width = r.Width > 0 ? r.Width : double.NaN;
                        fe.Height = r.Height > 0 ? r.Height : double.NaN;
                    }
                }
            }
        }

        void PushSnapshotChange()
        {
            if (selSnapshot == null || selSnapshot.Count == 0) return;
            List<object[]> before = selSnapshot, after = Snapshot(selSnapshot);
            selSnapshot = null;
            Push(new Change(delegate { Restore(before); }, delegate { Restore(after); }));
        }

        // ============================ Pointeur laser ============================
        void LaserTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            foreach (Stroke st in laser.Keys.ToList())
            {
                KeyValuePair<StrokeCollection, DateTime> info;
                if (!laser.TryGetValue(st, out info)) continue;
                double age = (now - info.Value).TotalSeconds;
                if (age > 1.4)
                {
                    laser.Remove(st);
                    StrokeCollection owner = info.Key;
                    Replay(delegate { if (owner.Contains(st)) owner.Remove(st); });
                }
                else if (age > 0.8)
                {
                    Color c = st.DrawingAttributes.Color;
                    c.A = (byte)Math.Max(0, 255 * (1 - (age - 0.8) / 0.6));
                    st.DrawingAttributes.Color = c;
                }
            }
            if (laser.Count == 0) laserTimer.Stop();
        }

        // =============================== Texte ===============================
        double TextSize() { return 12 + PenSize * 4; }   // fin 22, moyen 32, épais 52

        void StyleTextBox(TextBox tb)
        {
            Brush b = Ui.B(PenColor);
            tb.Foreground = b;
            tb.CaretBrush = b;
            tb.BorderBrush = b;
            tb.FontSize = TextSize();
        }

        public bool IsEditingText { get { return editingBox != null; } }

        /// <summary>Insère un symbole dans le texte en cours de saisie.</summary>
        public void InsertInText(string s)
        {
            if (editingBox == null) return;
            int at = editingBox.SelectionStart;
            editingBox.SelectedText = s;
            editingBox.SelectionLength = 0;
            editingBox.CaretIndex = at + s.Length;
            editingBox.Focus();
        }

        void StartText(Point p)
        {
            OpenTextBox(new Point(p.X, p.Y - TextSize() * 0.7), null, "", PenColor, TextSize());
        }

        /// <summary>Rouvre un texte déjà posé pour le modifier.</summary>
        void EditText(FrameworkElement el, ElementInfo info)
        {
            string[] f = info.Data.Split('\u001F');
            if (f.Length < 3) return;
            Color c = (Color)ColorConverter.ConvertFromString(f[0]);
            double size = double.Parse(f[1], CultureInfo.InvariantCulture);
            Viewbox v = el as Viewbox;
            if (v != null && v.Child != null && !double.IsNaN(v.Width) && v.ActualWidth > 0)
            {
                v.Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (v.Child.DesiredSize.Width > 0) size *= v.ActualWidth / v.Child.DesiredSize.Width;
            }
            Point at = new Point(InkCanvas.GetLeft(el) - 3, InkCanvas.GetTop(el) - 3);
            Ink.Children.Remove(el);
            OpenTextBox(at, el, f[2], c, Math.Max(10, size));
        }

        void OpenTextBox(Point topLeft, UIElement original, string text, Color color, double fontSize)
        {
            TextBox tb = new TextBox();
            tb.Background = Brushes.Transparent;
            tb.BorderThickness = new Thickness(1);
            tb.FontFamily = new FontFamily("Segoe UI");
            tb.MinWidth = 80;
            tb.Padding = new Thickness(2);
            tb.AcceptsReturn = true;
            StyleTextBox(tb);
            Brush br = Ui.B(color);
            tb.Foreground = br;
            tb.CaretBrush = br;
            tb.BorderBrush = br;
            tb.FontSize = fontSize;
            tb.Text = text;
            tb.CaretIndex = text.Length;
            InkCanvas.SetLeft(tb, topLeft.X);
            InkCanvas.SetTop(tb, topLeft.Y);
            tb.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape || (e.Key == Key.Return && (Keyboard.Modifiers & ModifierKeys.Shift) == 0))
                {
                    CommitText();
                    e.Handled = true;
                }
            };
            tb.LostKeyboardFocus += delegate
            {
                TextBox me = tb;
                Dispatcher.BeginInvoke(new Action(delegate { if (editingBox == me && !me.IsKeyboardFocusWithin) CommitText(); }), DispatcherPriority.Background);
            };
            editingBox = tb;
            editingOriginal = original;
            Ink.Children.Add(tb);
            Native.RemoveExStyle(Hwnd, Native.WS_EX_NOACTIVATE);   // le clavier doit pouvoir arriver ici
            Activate();
            tb.Focus();
            Keyboard.Focus(tb);
            Refresh();
        }

        public void CommitText()
        {
            if (editingBox == null) return;
            TextBox tb = editingBox;
            UIElement original = editingOriginal;
            editingBox = null;
            editingOriginal = null;
            Ink.Children.Remove(tb);
            Native.AddExStyle(Hwnd, Native.WS_EX_NOACTIVATE);
            string txt = tb.Text.TrimEnd();
            Refresh();
            List<UIElement> removed = new List<UIElement>();
            if (original != null) removed.Add(original);
            if (txt.Length == 0)
            {
                if (removed.Count > 0) Push(ElemChange(new List<UIElement>(), removed));
                return;
            }
            Color c = ((SolidColorBrush)tb.Foreground).Color;
            string data = Ui.Hex(c) + "\u001F" + tb.FontSize.ToString(CultureInfo.InvariantCulture) + "\u001F" + txt;
            UIElement el = CreateElement("text", data);
            InkCanvas.SetLeft(el, InkCanvas.GetLeft(tb) + 3);
            InkCanvas.SetTop(el, InkCanvas.GetTop(tb) + 3);
            Ink.Children.Add(el);
            Push(ElemChange(new List<UIElement> { el }, removed));
        }

        // ======================= Éléments (objets posés) =======================
        public static UIElement CreateElement(string kind, string data)
        {
            FrameworkElement content;
            string[] f = data.Split('\u001F');
            switch (kind)
            {
                case "text":
                {
                    TextBlock t = new TextBlock();
                    t.Text = f.Length > 2 ? f[2] : data;
                    t.FontFamily = new FontFamily("Segoe UI");
                    t.Foreground = Ui.B((Color)ColorConverter.ConvertFromString(f[0]));
                    t.FontSize = f.Length > 1 ? double.Parse(f[1], CultureInfo.InvariantCulture) : 32;
                    content = t;
                    break;
                }
                case "math":
                    content = MathRender.Build(f.Length > 1 ? f[1] : data, (Color)ColorConverter.ConvertFromString(f[0]), 48);
                    break;
                case "svg":
                    content = SvgRender.Render(data);
                    break;
                case "img":
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = new MemoryStream(Convert.FromBase64String(data));
                    bi.EndInit();
                    bi.Freeze();
                    Image im = new Image();
                    im.Source = bi;
                    im.Width = bi.PixelWidth;
                    im.Height = bi.PixelHeight;
                    content = im;
                    break;
                }
                default:
                    throw new ArgumentException("Type d'élément inconnu : " + kind);
            }
            Viewbox v = new Viewbox();
            v.Stretch = Stretch.Uniform;
            v.Child = content;
            v.Tag = new ElementInfo(kind, data);
            return v;
        }

        /// <summary>Pose un élément au centre de l'écran, sélectionné pour être déplacé/redimensionné.</summary>
        public void InsertElement(string kind, string data, double width)
        {
            CommitText();
            if (MouseMode) SetMouseMode(false);
            ShowInk();
            UIElement el;
            try { el = CreateElement(kind, data); }
            catch (Exception ex)
            {
                Log.Error("Insertion " + kind, ex);
                if (Bar != null) Bar.Flash("Impossible d'insérer cet élément : " + ex.Message);
                return;
            }
            Viewbox v = (Viewbox)el;
            v.Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size nat = v.Child.DesiredSize;
            if (nat.Width < 1 || nat.Height < 1) nat = new Size(400, 300);
            double w = width > 0 ? width : nat.Width;
            double maxW = SystemParameters.PrimaryScreenWidth * 0.7, maxH = SystemParameters.PrimaryScreenHeight * 0.7;
            double h = w * nat.Height / nat.Width;
            if (w > maxW) { h *= maxW / w; w = maxW; }
            if (h > maxH) { w *= maxH / h; h = maxH; }
            v.Width = w;
            v.Height = h;
            // plusieurs insertions rapprochées : décalage en cascade pour ne pas les superposer
            if ((DateTime.Now - lastInsert).TotalSeconds < 8 && cascade < 8) cascade++; else cascade = 0;
            lastInsert = DateTime.Now;
            double off = cascade * 30;
            Point c = ScreenCenter;
            InkCanvas.SetLeft(v, c.X - w / 2 + off);
            InkCanvas.SetTop(v, c.Y - h / 2 + off);
            Ink.Children.Add(v);
            Push(ElemChange(new List<UIElement> { v }, new List<UIElement>()));
            CurrentTool = Tool.Select;
            ApplyTool();
            SelectItems(new List<Stroke>(), new List<UIElement> { v });
            Refresh();
            if (Bar != null) Bar.Flash(kind == "math" ? "Faites glisser la formule ; « Modifier la formule » pour changer ses données"
                                                      : "Faites glisser l'élément ou ses poignées, puis choisissez un outil");
        }

        public void InsertImageFile(string file)
        {
            try
            {
                string ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".svg") InsertElement("svg", File.ReadAllText(file, Encoding.UTF8), 640);
                else InsertElement("img", Convert.ToBase64String(File.ReadAllBytes(file)), 0);
            }
            catch (Exception ex)
            {
                Log.Error("Image", ex);
                if (Bar != null) Bar.Flash("Image illisible : " + ex.Message);
            }
        }

        UIElement FindElement(object src)
        {
            DependencyObject d = src as DependencyObject;
            while (d != null)
            {
                UIElement u = d as UIElement;
                if (u != null && Ink.Children.Contains(u)) return u;
                d = (d is Visual || d is System.Windows.Media.Media3D.Visual3D) ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return null;
        }

        // ============================ Sélection au lasso ============================
        bool SelectionHit(Point p)
        {
            Rect b = Ink.GetSelectionBounds();
            if (b.IsEmpty) return false;
            b.Inflate(14, 14);   // poignées de redimensionnement comprises
            return b.Contains(p);
        }

        /// <summary>Appui avec l'outil Sélection : vrai si Foad Pen prend le geste en charge.</summary>
        bool SelectDown(Point p)
        {
            if (HasSelection)
            {
                if (SelectionHit(p)) return false;   // déplacement ou redimensionnement par le tableau
                ClearSelection();
            }
            Ink.EditingMode = InkCanvasEditingMode.None;
            lassoPts = new List<Point> { p };
            lassoLen = 0;
            lassoMoving = false;
            lassoLine = new Polyline();
            lassoLine.Stroke = new SolidColorBrush(SelColor);
            lassoLine.StrokeThickness = 2;
            lassoLine.StrokeDashArray = new DoubleCollection(new double[] { 4, 3 });
            lassoLine.Fill = new SolidColorBrush(Color.FromArgb(0x22, SelColor.R, SelColor.G, SelColor.B));
            lassoLine.IsHitTestVisible = false;
            lassoLine.Points.Add(p);
            navLayer.Children.Add(lassoLine);
            Ink.CaptureMouse();
            return true;
        }

        void LassoMove(Point p)
        {
            if (lassoMoving)
            {
                Vector v = p - moveLast;
                moveLast = p;
                MoveItems(moveStrokes, moveElems, v);
                Canvas.SetLeft(moveBox, Canvas.GetLeft(moveBox) + v.X);
                Canvas.SetTop(moveBox, Canvas.GetTop(moveBox) + v.Y);
                return;
            }
            double d = (p - lassoPts[lassoPts.Count - 1]).Length;
            if (d < 2) return;
            lassoLen += d;
            lassoPts.Add(p);
            lassoLine.Points.Add(p);
            // boucle refermée : le contenu entouré suit aussitôt le doigt ou le stylet
            if (lassoLen > 150 && (p - lassoPts[0]).Length < 30)
            {
                List<Stroke> ss; List<UIElement> es;
                HitLasso(lassoPts, out ss, out es);
                if (ss.Count + es.Count == 0) return;
                moveStrokes = ss;
                moveElems = es;
                selSnapshot = SnapshotOf(ss, es);
                lassoMoving = true;
                moveLast = p;
                lassoLine.Visibility = Visibility.Collapsed;
                Rect r = ItemsBounds(ss, es);
                r.Inflate(6, 6);
                moveBox = new Rectangle();
                moveBox.Width = r.Width;
                moveBox.Height = r.Height;
                moveBox.Stroke = new SolidColorBrush(SelColor);
                moveBox.StrokeThickness = 2;
                moveBox.StrokeDashArray = new DoubleCollection(new double[] { 4, 3 });
                moveBox.Fill = new SolidColorBrush(Color.FromArgb(0x18, SelColor.R, SelColor.G, SelColor.B));
                moveBox.IsHitTestVisible = false;
                Canvas.SetLeft(moveBox, r.X);
                Canvas.SetTop(moveBox, r.Y);
                navLayer.Children.Add(moveBox);
            }
        }

        void LassoUp(Point p)
        {
            List<Point> pts = lassoPts;
            lassoPts = null;
            if (lassoLine != null) { navLayer.Children.Remove(lassoLine); lassoLine = null; }
            if (moveBox != null) { navLayer.Children.Remove(moveBox); moveBox = null; }
            if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();
            if (pts == null) return;
            List<Stroke> ss; List<UIElement> es;
            if (lassoMoving)
            {
                lassoMoving = false;
                PushSnapshotChange();
                ss = moveStrokes; es = moveElems;
                moveStrokes = null; moveElems = null;
            }
            else if (lassoLen < 10)
            {
                // simple toucher : l'élément ou le trait touché
                ss = new List<Stroke>(); es = new List<UIElement>();
                IInputElement hit = Ink.InputHitTest(p);
                UIElement el = FindElement(hit);
                if (el != null && el != editingBox) es.Add(el);
                else ss = Ink.Strokes.HitTest(p, 16).Where(s => !laser.ContainsKey(s)).ToList();
            }
            else HitLasso(pts, out ss, out es);
            SelectItems(ss, es);
        }

        void HitLasso(List<Point> pts, out List<Stroke> ss, out List<UIElement> es)
        {
            ss = Ink.Strokes.HitTest(pts, 60).Where(s => !laser.ContainsKey(s)).ToList();
            es = new List<UIElement>();
            if (pts.Count < 3) return;
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(pts[0], true, true);
                c.PolyLineTo(pts.Skip(1).ToList(), true, false);
            }
            foreach (UIElement u in Ink.Children)
            {
                if (u == editingBox) continue;
                Rect r = ElemBounds(u);
                if (g.FillContains(new Point(r.X + r.Width / 2, r.Y + r.Height / 2))) es.Add(u);
            }
        }

        static Rect ElemBounds(UIElement u)
        {
            double x = InkCanvas.GetLeft(u), y = InkCanvas.GetTop(u);
            if (double.IsNaN(x)) x = 0;
            if (double.IsNaN(y)) y = 0;
            return new Rect(x, y, u.RenderSize.Width, u.RenderSize.Height);
        }

        static Rect ItemsBounds(List<Stroke> ss, List<UIElement> es)
        {
            Rect r = Rect.Empty;
            foreach (Stroke s in ss) r.Union(s.GetBounds());
            foreach (UIElement u in es) r.Union(ElemBounds(u));
            return r;
        }

        static void MoveItems(List<Stroke> ss, List<UIElement> es, Vector v)
        {
            Matrix m = Matrix.Identity;
            m.Translate(v.X, v.Y);
            foreach (Stroke s in ss) s.Transform(m, false);
            foreach (UIElement u in es)
            {
                double x = InkCanvas.GetLeft(u), y = InkCanvas.GetTop(u);
                InkCanvas.SetLeft(u, (double.IsNaN(x) ? 0 : x) + v.X);
                InkCanvas.SetTop(u, (double.IsNaN(y) ? 0 : y) + v.Y);
            }
        }

        void SelectItems(List<Stroke> ss, List<UIElement> es)
        {
            if (ss.Count + es.Count == 0) { Refresh(); return; }
            try
            {
                Ink.EditingMode = InkCanvasEditingMode.Select;
                Ink.UseCustomCursor = false;
                Ink.Select(new StrokeCollection(ss), es);
            }
            catch (Exception ex) { Log.Error("Sélection", ex); }
            Refresh();
        }

        // ============================ Curseur du stylo ============================
        /// <summary>Curseur à la couleur et à la taille de la pointe, lisible sur fond clair comme sombre.</summary>
        Cursor TipCursor(Color c, double w, double h, bool flat)
        {
            double scale = 1;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null) scale = src.CompositionTarget.TransformToDevice.M11;
            double tw = Math.Max(w, 4) * scale, th = Math.Max(h, 4) * scale;
            int size = (int)Math.Ceiling(Math.Max(tw, th) + 8 * scale);
            if (size < 16) size = 16;
            if (size > 128) size = 128;
            tw = Math.Min(tw, size - 6); th = Math.Min(th, size - 6);
            string key = c.ToString() + "|" + size + "|" + Math.Round(tw, 1) + "|" + Math.Round(th, 1) + "|" + flat;
            Cursor cur;
            if (cursorCache.TryGetValue(key, out cur)) return cur;
            try
            {
                DrawingVisual dv = new DrawingVisual();
                using (DrawingContext dc = dv.RenderOpen())
                {
                    Point ctr = new Point(size / 2.0, size / 2.0);
                    Rect tip = new Rect(ctr.X - tw / 2, ctr.Y - th / 2, tw, th);
                    Brush fill = new SolidColorBrush(flat ? Color.FromArgb(0xB0, c.R, c.G, c.B) : c);
                    Pen dark = new Pen(new SolidColorBrush(Color.FromArgb(0xC0, 0, 0, 0)), 3 * scale);
                    Pen light = new Pen(Brushes.White, 1.5 * scale);
                    if (flat)
                    {
                        dc.DrawRoundedRectangle(null, dark, tip, 2, 2);
                        dc.DrawRoundedRectangle(fill, light, tip, 2, 2);
                    }
                    else
                    {
                        dc.DrawEllipse(null, dark, ctr, tw / 2, th / 2);
                        dc.DrawEllipse(fill, light, ctr, tw / 2, th / 2);
                    }
                }
                RenderTargetBitmap rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                FormatConvertedBitmap bgra = new FormatConvertedBitmap(rtb, PixelFormats.Bgra32, null, 0);
                byte[] px = new byte[size * size * 4];
                bgra.CopyPixels(px, size * 4, 0);
                cur = new Cursor(new MemoryStream(CurBytes(px, size, size / 2, size / 2)));
            }
            catch (Exception ex)
            {
                Log.Error("Curseur", ex);
                cur = Cursors.Pen;
            }
            cursorCache[key] = cur;
            return cur;
        }

        /// <summary>Fichier .cur (une image 32 bits avec transparence) à partir de pixels BGRA de haut en bas.</summary>
        static byte[] CurBytes(byte[] px, int size, int hx, int hy)
        {
            int maskRow = ((size + 31) / 32) * 4;
            int imgLen = 40 + size * size * 4 + maskRow * size;
            MemoryStream ms = new MemoryStream();
            BinaryWriter w = new BinaryWriter(ms);
            w.Write((short)0); w.Write((short)2); w.Write((short)1);
            w.Write((byte)(size >= 256 ? 0 : size)); w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((short)hx); w.Write((short)hy);
            w.Write(imgLen); w.Write(22);
            w.Write(40); w.Write(size); w.Write(size * 2); w.Write((short)1); w.Write((short)32);
            w.Write(0); w.Write(size * size * 4 + maskRow * size); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = size - 1; y >= 0; y--) w.Write(px, y * size * 4, size * 4);
            w.Write(new byte[maskRow * size]);
            w.Flush();
            return ms.ToArray();
        }

        // ==================== Clics : formes, texte, gomme ====================
        void InkDown(object sender, MouseButtonEventArgs e)
        {
            if (MouseMode) return;
            if (CurrentTool == Tool.Select)
            {
                // double toucher sur une formule ou un texte : modification directe
                if (e.ClickCount >= 2)
                {
                    FrameworkElement hit = FindElement(e.OriginalSource) as FrameworkElement;
                    if (hit == null && HasSelection && SelectionHit(e.GetPosition(Ink))) hit = EditableSelection();
                    ElementInfo info = hit != null ? hit.Tag as ElementInfo : null;
                    if (info != null && (info.Kind == "math" || info.Kind == "text"))
                    {
                        if (lassoPts != null) LassoUp(e.GetPosition(Ink));
                        editChipTarget = hit;
                        EditSelected();
                        e.Handled = true;
                        return;
                    }
                }
                if (SelectDown(e.GetPosition(Ink))) e.Handled = true;
                return;
            }
            if (CurrentTool == Tool.Eraser)
            {
                UIElement el = FindElement(e.OriginalSource);
                if (el != null && el != editingBox)
                {
                    RemoveItems(new List<Stroke>(), new List<UIElement> { el });
                    e.Handled = true;
                }
                return;
            }
            if (CurrentTool == Tool.Text)
            {
                Visual v = e.OriginalSource as Visual;
                if (editingBox != null && v != null && (v == editingBox || editingBox.IsAncestorOf(v))) return;
                if (editingBox != null) CommitText();
                FrameworkElement hit = FindElement(e.OriginalSource) as FrameworkElement;
                ElementInfo info = hit != null ? hit.Tag as ElementInfo : null;
                if (info != null && info.Kind == "text") EditText(hit, info);
                else if (info != null && info.Kind == "math") EditFormula(hit);
                else StartText(e.GetPosition(Ink));
                e.Handled = true;
                return;
            }
            if (!IsShape(CurrentTool)) return;
            shapeStart = e.GetPosition(Ink);
            shapeStrokes = new List<Stroke>();
            UpdateShape(shapeStart);
            Ink.CaptureMouse();
            e.Handled = true;
        }

        void ShapeMove(object sender, MouseEventArgs e)
        {
            if (lassoPts != null) { LassoMove(e.GetPosition(Ink)); e.Handled = true; return; }
            if (shapeStrokes == null) return;
            UpdateShape(e.GetPosition(Ink));
            e.Handled = true;
        }

        void ShapeUp(object sender, MouseButtonEventArgs e)
        {
            if (lassoPts != null) { LassoUp(e.GetPosition(Ink)); e.Handled = true; return; }
            if (shapeStrokes == null) return;
            Point p = e.GetPosition(Ink);
            UpdateShape(p);
            bool tiny = Math.Abs(p.X - shapeStart.X) < 3 && Math.Abs(p.Y - shapeStart.Y) < 3;
            EndShape(tiny);
            e.Handled = true;
        }

        void EndShape(bool discard)
        {
            if (shapeStrokes == null) return;
            List<Stroke> list = shapeStrokes;
            shapeStrokes = null;
            if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();
            StrokeCollection target = Ink.Strokes;
            if (discard)
                Replay(delegate { foreach (Stroke s in list) if (target.Contains(s)) target.Remove(s); });
            else if (list.Count > 0)
                Push(StrokeChange(target, list, new List<Stroke>()));
        }

        void UpdateShape(Point b)
        {
            List<StylusPointCollection> parts = BuildShape(shapeStart, b);
            DrawingAttributes da = new DrawingAttributes();
            da.Color = PenColor;
            da.Width = PenSize;
            da.Height = PenSize;
            da.FitToCurve = false;
            da.IgnorePressure = true;
            StrokeCollection target = Ink.Strokes;
            List<Stroke> old = shapeStrokes;
            List<Stroke> fresh = new List<Stroke>();
            foreach (StylusPointCollection pc in parts) fresh.Add(new Stroke(pc, da.Clone()));
            Replay(delegate
            {
                foreach (Stroke s in old) if (target.Contains(s)) target.Remove(s);
                foreach (Stroke s in fresh) target.Add(s);
            });
            shapeStrokes = fresh;
        }

        static void Add(StylusPointCollection p, double x, double y)
        {
            p.Add(new StylusPoint(Math.Max(0, x), Math.Max(0, y)));
        }

        static void Head(StylusPointCollection p, Point from, Point to, double size)
        {
            double dx = to.X - from.X, dy = to.Y - from.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 2) return;
            double head = Math.Min(Math.Max(16, size * 4), len * 0.6);
            double ang = Math.Atan2(dy, dx), spread = Math.PI / 7;
            Add(p, to.X - head * Math.Cos(ang - spread), to.Y - head * Math.Sin(ang - spread));
            Add(p, to.X, to.Y);
            Add(p, to.X - head * Math.Cos(ang + spread), to.Y - head * Math.Sin(ang + spread));
        }

        List<StylusPointCollection> BuildShape(Point a, Point b)
        {
            List<StylusPointCollection> parts = new List<StylusPointCollection>();
            StylusPointCollection p = new StylusPointCollection();
            double x1 = Math.Min(a.X, b.X), x2 = Math.Max(a.X, b.X), y1 = Math.Min(a.Y, b.Y), y2 = Math.Max(a.Y, b.Y);
            switch (CurrentTool)
            {
                case Tool.Line:
                    Add(p, a.X, a.Y); Add(p, b.X, b.Y);
                    break;
                case Tool.Arrow:
                    Add(p, a.X, a.Y); Add(p, b.X, b.Y);
                    Head(p, a, b, PenSize);
                    break;
                case Tool.DoubleArrow:
                {
                    // tige + pointe droite d'un seul trait, pointe gauche à part : les deux pointes sont identiques
                    Add(p, a.X, a.Y); Add(p, b.X, b.Y);
                    Head(p, a, b, PenSize);
                    StylusPointCollection left = new StylusPointCollection();
                    Head(left, b, a, PenSize);
                    if (left.Count > 0) parts.Add(left);
                    break;
                }
                case Tool.Dashed:
                {
                    double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
                    double dash = 4 * PenSize + 8, gap = 3 * PenSize + 6;
                    if (len < 1) { Add(p, a.X, a.Y); Add(p, b.X, b.Y); break; }
                    for (double t = 0; t < len; t += dash + gap)
                    {
                        double t2 = Math.Min(len, t + dash);
                        StylusPointCollection seg = new StylusPointCollection();
                        Add(seg, a.X + dx * t / len, a.Y + dy * t / len);
                        Add(seg, a.X + dx * t2 / len, a.Y + dy * t2 / len);
                        parts.Add(seg);
                    }
                    return parts;
                }
                case Tool.Rect:
                    Add(p, x1, y1); Add(p, x2, y1); Add(p, x2, y2); Add(p, x1, y2); Add(p, x1, y1);
                    break;
                case Tool.Triangle:
                    Add(p, (x1 + x2) / 2, y1); Add(p, x2, y2); Add(p, x1, y2); Add(p, (x1 + x2) / 2, y1);
                    break;
                case Tool.Axes:
                {
                    // origine = point de départ ; axe x vers b.X, axe y vers b.Y
                    Point ox = new Point(b.X, a.Y), oy = new Point(a.X, b.Y);
                    StylusPointCollection ax = new StylusPointCollection();
                    Add(ax, a.X, a.Y); Add(ax, ox.X, ox.Y); Head(ax, a, ox, PenSize);
                    StylusPointCollection ay = new StylusPointCollection();
                    Add(ay, a.X, a.Y); Add(ay, oy.X, oy.Y); Head(ay, a, oy, PenSize);
                    parts.Add(ax);
                    parts.Add(ay);
                    double sx = Math.Sign(b.X - a.X), sy = Math.Sign(b.Y - a.Y), tick = 6 + PenSize;
                    for (double d = 40; d < Math.Abs(b.X - a.X) - 30; d += 40)
                    {
                        StylusPointCollection tk = new StylusPointCollection();
                        Add(tk, a.X + sx * d, a.Y - tick / 2); Add(tk, a.X + sx * d, a.Y + tick / 2);
                        parts.Add(tk);
                    }
                    for (double d = 40; d < Math.Abs(b.Y - a.Y) - 30; d += 40)
                    {
                        StylusPointCollection tk = new StylusPointCollection();
                        Add(tk, a.X - tick / 2, a.Y + sy * d); Add(tk, a.X + tick / 2, a.Y + sy * d);
                        parts.Add(tk);
                    }
                    return parts;
                }
                default: // Ellipse
                {
                    double cx = (x1 + x2) / 2, cy = (y1 + y2) / 2, rx = (x2 - x1) / 2, ry = (y2 - y1) / 2;
                    for (int i = 0; i <= 72; i++)
                    {
                        double t = 2 * Math.PI * i / 72;
                        Add(p, cx + rx * Math.Cos(t), cy + ry * Math.Sin(t));
                    }
                    break;
                }
            }
            parts.Add(p);
            return parts;
        }

        // ============================== Capture ==============================
        public void Capture()
        {
            CommitText();
            ClearSelection();
            if (Bar != null) { Bar.CloseFlyout(); Bar.Visibility = Visibility.Hidden; }
            navLayer.Visibility = Visibility.Hidden;
            if (halo != null && HaloOn) halo.Visibility = Visibility.Hidden;
            DispatcherTimer t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(300);
            t.Tick += delegate
            {
                t.Stop();
                string msg;
                try
                {
                    BitmapSource bs = Native.CaptureScreen();
                    string file = System.IO.Path.Combine(Paths.Ensure(Paths.Captures), "capture_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png");
                    Ui.SavePng(bs, file);
                    try { Clipboard.SetImage(bs); } catch (Exception ex) { Log.Error("Presse-papiers", ex); }
                    msg = "Capture enregistrée : Bureau › Foad Pen › Captures (et copiée)";
                }
                catch (Exception ex)
                {
                    Log.Error("Capture", ex);
                    msg = "Échec de la capture : " + ex.Message;
                }
                if (Bar != null) Bar.Visibility = Visibility.Visible;
                navLayer.Visibility = Visibility.Visible;
                if (halo != null && HaloOn) halo.Visibility = Visibility.Visible;
                if (Bar != null) Bar.Flash(msg);
            };
            t.Start();
        }

        /// <summary>Image de la page courante (fond + encre + éléments) sur l'écran principal.</summary>
        public BitmapSource RenderCurrentPage()
        {
            Ink.UpdateLayout();
            double w = SystemParameters.PrimaryScreenWidth, h = SystemParameters.PrimaryScreenHeight;
            double ox = -SystemParameters.VirtualScreenLeft, oy = -SystemParameters.VirtualScreenTop;
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRectangle(BoardOn ? BgBrush(Cur.Bg) : Brushes.White, null, new Rect(0, 0, w, h));
                VisualBrush vb = new VisualBrush(Ink);
                vb.ViewboxUnits = BrushMappingMode.Absolute;
                vb.Viewbox = new Rect(ox, oy, w, h);
                vb.ViewportUnits = BrushMappingMode.Absolute;
                vb.Viewport = new Rect(0, 0, w, h);
                vb.Stretch = Stretch.Fill;
                dc.DrawRectangle(vb, null, new Rect(0, 0, w, h));
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Ceiling(w), (int)Math.Ceiling(h), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        /// <summary>Exporte chaque page non vide du tableau en PNG ; renvoie le dossier.</summary>
        public string ExportPages(string folder)
        {
            CommitText();
            bool wasBoard = BoardOn;
            int wasIndex = BoardIndex;
            Paths.Ensure(folder);
            int n = 0;
            try
            {
                for (int i = 0; i < PageCount; i++)
                {
                    if (!PageHasContent(i)) continue;
                    SwitchPage(true, i);
                    Ui.SavePng(RenderCurrentPage(), System.IO.Path.Combine(folder, string.Format("page_{0:00}.png", i + 1)));
                    n++;
                }
            }
            finally
            {
                SwitchPage(wasBoard, wasIndex);
                if (!wasBoard && MouseMode) UpdateBackground();
            }
            if (Bar != null) Bar.Flash(n == 0 ? "Aucune page du tableau n'a de contenu" : n + " page(s) exportée(s) dans " + folder);
            return folder;
        }

        // ===================== Enregistrement des séances =====================
        public string Serialize()
        {
            Page cur = Cur;
            cur.Elements = Ink.Children.Cast<UIElement>().Where(u => u != editingBox).ToList();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("FOADPEN|2");
            for (int i = -1; i < PageCount; i++)
            {
                Page p = i < 0 ? Screen : Board[i];
                List<Stroke> strokes = p.Strokes.Where(s => !laser.ContainsKey(s)).ToList();
                if (strokes.Count == 0 && p.Elements.Count == 0 && p.Bg == 0) continue;
                sb.AppendLine("PAGE|" + (i < 0 ? "ecran" : (i + 1).ToString(CultureInfo.InvariantCulture)) + "|" + p.Bg.ToString(CultureInfo.InvariantCulture));
                if (strokes.Count > 0)
                {
                    using (MemoryStream ms = new MemoryStream())
                    {
                        new StrokeCollection(strokes).Save(ms);
                        sb.AppendLine("INK|" + Convert.ToBase64String(ms.ToArray()));
                    }
                    foreach (Stroke st in strokes) sb.AppendLine(PlainStroke(st));   // les mêmes traits, lisibles par Foad Pen sur Mac
                }
                foreach (UIElement el in p.Elements)
                {
                    FrameworkElement fe = el as FrameworkElement;
                    ElementInfo info = fe != null ? fe.Tag as ElementInfo : null;
                    if (info == null) continue;
                    sb.AppendLine(string.Join("|", new string[] {
                        "EL", info.Kind,
                        Num(InkCanvas.GetLeft(el)), Num(InkCanvas.GetTop(el)), Num(fe.Width), Num(fe.Height),
                        Convert.ToBase64String(Encoding.UTF8.GetBytes(info.Data)) }));
                }
            }
            return sb.ToString();
        }

        /// <summary>Trait en texte : TR|genre|couleur|largeur|hauteur|x,y,pression …  (e : écriture, f : forme, s : surligneur)</summary>
        static string PlainStroke(Stroke st)
        {
            DrawingAttributes da = st.DrawingAttributes;
            StringBuilder sb = new StringBuilder("TR|" + (da.IsHighlighter ? "s" : da.FitToCurve ? "e" : "f") + "|" + Ui.Hex(da.Color) + "|" + Num(da.Width) + "|" + Num(da.Height) + "|");
            bool first = true;
            foreach (StylusPoint q in st.StylusPoints)
            {
                if (!first) sb.Append(' ');
                first = false;
                sb.Append(Num(q.X)).Append(',').Append(Num(q.Y)).Append(',').Append(Num(da.IgnorePressure ? 0.5 : q.PressureFactor));
            }
            return sb.ToString();
        }

        /// <summary>Relit un trait en texte (cours enregistré sur Mac) ; une forme peut y tenir en plusieurs morceaux.</summary>
        static void ReadPlainStroke(string[] f, StrokeCollection target)
        {
            DrawingAttributes da = new DrawingAttributes();
            da.Color = (Color)ColorConverter.ConvertFromString(f[2]);
            da.Width = Math.Max(0.5, ParseNum(f[3]));
            da.Height = Math.Max(0.5, ParseNum(f[4]));
            da.IsHighlighter = f[1] == "s";
            da.StylusTip = da.IsHighlighter ? StylusTip.Rectangle : StylusTip.Ellipse;
            da.FitToCurve = f[1] != "f";
            da.IgnorePressure = f[1] != "e";
            foreach (string part in f[5].Split(';'))
            {
                StylusPointCollection pts = new StylusPointCollection();
                foreach (string q in part.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] v = q.Split(',');
                    if (v.Length < 2) continue;
                    double x = ParseNum(v[0]), y = ParseNum(v[1]), p = v.Length > 2 ? ParseNum(v[2]) : 0.5;
                    if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(p)) continue;
                    pts.Add(new StylusPoint(x, y, (float)Math.Max(0, Math.Min(1, p))));
                }
                if (pts.Count > 0) target.Add(new Stroke(pts, da.Clone()));
            }
        }

        static string Num(double d) { return double.IsNaN(d) ? "NaN" : d.ToString("0.##", CultureInfo.InvariantCulture); }

        static double ParseNum(string s)
        {
            double d;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN;
        }

        public void Deserialize(string text)
        {
            CommitText();
            ClearSelection();
            Ink.Children.Clear();
            Replay(delegate
            {
                for (int i = -1; i < PageCount; i++)
                {
                    Page p = i < 0 ? Screen : Board[i];
                    p.Strokes.Clear();
                    p.Elements = new List<UIElement>();
                    p.UndoStack.Clear();
                    p.RedoStack.Clear();
                    p.Bg = 0;
                }
                Page target = null;
                bool ink = false;   // les traits de Windows (INK) passent avant leur copie en texte (TR)
                foreach (string raw in text.Split('\n'))
                {
                    string line = raw.TrimEnd('\r');
                    string[] f = line.Split('|');
                    try
                    {
                        if (f[0] == "PAGE" && f.Length >= 3)
                        {
                            int idx;
                            ink = false;
                            target = f[1] == "ecran" ? Screen : (int.TryParse(f[1], out idx) && idx >= 1 && idx <= PageCount ? Board[idx - 1] : null);
                            if (target != null) int.TryParse(f[2], out target.Bg);
                        }
                        else if (f[0] == "INK" && target != null && f.Length >= 2)
                        {
                            using (MemoryStream ms = new MemoryStream(Convert.FromBase64String(f[1])))
                                target.Strokes.Add(new StrokeCollection(ms));
                            ink = true;
                        }
                        else if (f[0] == "TR" && target != null && !ink && f.Length >= 6) ReadPlainStroke(f, target.Strokes);
                        else if (f[0] == "EL" && target != null && f.Length >= 7)
                        {
                            UIElement el = CreateElement(f[1], Encoding.UTF8.GetString(Convert.FromBase64String(f[6])));
                            InkCanvas.SetLeft(el, ParseNum(f[2]));
                            InkCanvas.SetTop(el, ParseNum(f[3]));
                            FrameworkElement fe = (FrameworkElement)el;
                            fe.Width = ParseNum(f[4]);
                            fe.Height = ParseNum(f[5]);
                            target.Elements.Add(el);
                        }
                    }
                    catch (Exception ex) { Log.Error("Lecture de séance", ex); }
                }
            });
            Ink.Strokes = Cur.Strokes;
            foreach (UIElement el in Cur.Elements) Ink.Children.Add(el);
            UpdateBackground();
            Refresh();
        }

        public bool HasAnyContent()
        {
            if (Ink.Strokes.Count > 0 || Ink.Children.Count > 0) return true;
            for (int i = -1; i < PageCount; i++)
            {
                Page p = i < 0 ? Screen : Board[i];
                if (p.Strokes.Count > 0 || p.Elements.Count > 0) return true;
            }
            return false;
        }

        public bool SaveSession(string file)
        {
            try
            {
                Paths.Ensure(System.IO.Path.GetDirectoryName(file));
                File.WriteAllText(file, Serialize(), Encoding.UTF8);
                return true;
            }
            catch (Exception ex) { Log.Error("Enregistrement", ex); return false; }
        }

        public bool LoadSession(string file)
        {
            try
            {
                if (!File.Exists(file)) return false;
                string text = File.ReadAllText(file, Encoding.UTF8);
                if (!text.StartsWith("FOADPEN")) return false;
                Deserialize(text);
                return HasAnyContent();
            }
            catch (Exception ex) { Log.Error("Ouverture", ex); return false; }
        }

        public void NewLesson()
        {
            Deserialize("FOADPEN|2\n");
            if (BoardOn) SwitchPage(true, 0);
        }
    }

    // ------------------------------------------------------------------
    //  Halo jaune autour du curseur
    // ------------------------------------------------------------------
    public class CursorHalo : FloatWindow
    {
        const double D = 56;
        readonly DispatcherTimer timer = new DispatcherTimer();

        public CursorHalo() : base(true)
        {
            SizeToContent = SizeToContent.Manual;
            Width = D; Height = D;
            IsHitTestVisible = false;
            Ellipse e = new Ellipse();
            e.Fill = Ui.B(Color.FromArgb(0x60, 0xFF, 0xEB, 0x3B));
            e.Stroke = Ui.B(Color.FromArgb(0xD0, 0xFF, 0xB3, 0x00));
            e.StrokeThickness = 2;
            Content = e;
            SourceInitialized += delegate { Native.AddExStyle(Hwnd, Native.WS_EX_TRANSPARENT); };
            timer.Interval = TimeSpan.FromMilliseconds(15);
            timer.Tick += delegate { Follow(); };
        }

        public void Start() { Follow(); timer.Start(); }
        public void Stop() { timer.Stop(); }

        void Follow()
        {
            Native.POINT p;
            if (!Native.GetCursorPos(out p)) return;
            Point pt = ToDip(new Point(p.X, p.Y));
            Left = pt.X - D / 2;
            Top = pt.Y - D / 2;
        }
    }

    // ------------------------------------------------------------------
    //  Projecteur : assombrit l'écran sauf un disque autour du curseur
    // ------------------------------------------------------------------
    public class Spotlight : FloatWindow
    {
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly EllipseGeometry hole = new EllipseGeometry(new Point(0, 0), 170, 170);

        public Spotlight() : base(true)
        {
            SizeToContent = SizeToContent.Manual;
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            IsHitTestVisible = false;
            Path p = new Path();
            p.Fill = Ui.B(Color.FromArgb(0xB4, 0, 0, 0));
            p.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, Width, Height)), hole);
            Content = p;
            SourceInitialized += delegate { Native.AddExStyle(Hwnd, Native.WS_EX_TRANSPARENT); };
            timer.Interval = TimeSpan.FromMilliseconds(15);
            timer.Tick += delegate { Follow(); };
        }

        public void Start() { Follow(); timer.Start(); }
        public void Stop() { timer.Stop(); }

        void Follow()
        {
            Native.POINT p;
            if (!Native.GetCursorPos(out p)) return;
            Point pt = ToDip(new Point(p.X, p.Y));
            hole.Center = new Point(pt.X - Left, pt.Y - Top);
        }
    }
}
