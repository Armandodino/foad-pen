// =====================================================================
//  Foad Pen : éditeur visuel de formules (cases éditables).
//
//  La formule est montrée en cases : une fraction a une case au numérateur
//  et une au dénominateur, un exposant sa petite case, etc. On tape
//  directement dans les cases, sans accolades. Les modèles (fraction,
//  puissance, racine...) se posent d'un toucher ou par glisser-déposer.
//
//  L'éditeur ne stocke rien lui-même : il lit et produit le même texte
//  LaTeX que l'éditeur texte (voir FormulaModel.cs).
// =====================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FoadPen
{
    public class FormulaVisualEditor : Border
    {
        /// <summary>La formule a changé (texte ou structure).</summary>
        public event Action Changed;
        /// <summary>Touche Entrée : insérer la formule.</summary>
        public event Action Submit;

        const double BaseSize = 26;
        static readonly FontFamily SlotFont = new FontFamily("Cambria Math, Cambria, Times New Roman");
        static readonly Brush InkBrush = Ui.B("#1D2A30");
        static readonly Brush ChipBrush = Ui.B("#EEF2F0");
        static readonly Brush PendingBrush = Ui.B("#FDE3E3");
        static readonly Brush DashBrush = Ui.B("#93A9A0");

        FRow root = FormulaParser.Parse("");
        readonly Dictionary<FText, TextBox> boxes = new Dictionary<FText, TextBox>();
        readonly Dictionary<FNode, Border> frames = new Dictionary<FNode, Border>();
        readonly Dictionary<TextBox, Rectangle> dashes = new Dictionary<TextBox, Rectangle>();
        List<FText> order = new List<FText>();
        FText focusText;
        FNode pendingDelete;
        FText undoArmedFor;
        readonly List<string> undo = new List<string>();
        bool building;
        readonly ContentControl host = new ContentControl();
        readonly TextBlock hint;
        System.Windows.Controls.Primitives.Popup ghost;

        public FormulaVisualEditor()
        {
            Background = Ui.B("#FBFCFC");
            CornerRadius = new CornerRadius(10);
            BorderBrush = Theme.Line;
            BorderThickness = new Thickness(1.5);
            Padding = new Thickness(14, 10, 14, 10);
            MinHeight = 110;
            Cursor = Cursors.IBeam;

            Grid g = new Grid();
            ScrollViewer sv = new ScrollViewer();
            sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            sv.VerticalAlignment = VerticalAlignment.Center;
            host.HorizontalAlignment = HorizontalAlignment.Left;
            host.VerticalAlignment = VerticalAlignment.Center;
            host.Focusable = false;
            sv.Content = host;
            hint = Ui.Text("Tapez la formule ici, puis posez une fraction, une puissance… d'un toucher ou en la faisant glisser.", 14, Theme.Faint, false);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.IsHitTestVisible = false;
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.Margin = new Thickness(26, 0, 0, 0);
            g.Children.Add(sv);
            g.Children.Add(hint);
            Child = g;

            // la molette fait défiler la fenêtre, pas la zone de saisie (qui ne défile qu'en largeur)
            sv.PreviewMouseWheel += delegate(object o, MouseWheelEventArgs e)
            {
                UIElement up = Parent as UIElement;
                if (e.Handled || up == null) return;
                e.Handled = true;
                MouseWheelEventArgs fwd = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta);
                fwd.RoutedEvent = UIElement.MouseWheelEvent;
                fwd.Source = this;
                up.RaiseEvent(fwd);
            };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                // toucher hors des cases : curseur à la fin de la formule
                FText last = root.LastText();
                if (last != null) FocusText(last, last.Display.Length);
                e.Handled = true;
            };
            Rebuild(null, 0);
        }

        // ------------------------------------------------------------------
        public string Latex { get { return root.Write(); } }

        /// <summary>Vrai si la formule contient des blocs à modifier dans l'onglet Texte.</summary>
        public bool HasRawBlocks { get { return FormulaOps.HasRaw(root); } }

        public void Load(string latex)
        {
            root = FormulaParser.Parse(latex ?? "");
            undo.Clear();
            undoArmedFor = null;
            pendingDelete = null;
            FText last = root.LastText();
            Rebuild(last, last != null ? last.Display.Length : 0);
        }

        public void FocusEnd()
        {
            FText last = root.LastText();
            if (last != null) FocusText(last, last.Display.Length);
        }

        void RaiseChanged()
        {
            hint.Visibility = root.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
            if (Changed != null) Changed();
        }

        void PushUndo()
        {
            string cur = root.Write();
            if (undo.Count == 0 || undo[undo.Count - 1] != cur) undo.Add(cur);
            if (undo.Count > 100) undo.RemoveAt(0);
        }

        public void Undo()
        {
            if (undo.Count == 0) return;
            string prev = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            root = FormulaParser.Parse(prev);
            undoArmedFor = null;
            pendingDelete = null;
            FText last = root.LastText();
            Rebuild(last, last != null ? last.Display.Length : 0);
            RaiseChanged();
        }

        // ------------------------------------------------------------------
        //  Construction de l'affichage
        // ------------------------------------------------------------------
        void Rebuild(FText focus, int caret)
        {
            building = true;
            boxes.Clear();
            frames.Clear();
            dashes.Clear();
            host.Content = BuildRow(root, BaseSize);
            order = FormulaOps.Texts(root);
            building = false;
            hint.Visibility = root.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
            if (focus != null) FocusText(focus, caret);
        }

        void FocusText(FText t, int caret)
        {
            focusText = t;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                TextBox tb;
                if (!boxes.TryGetValue(t, out tb)) return;
                tb.Focus();
                Keyboard.Focus(tb);
                tb.Select(Math.Max(0, Math.Min(caret, tb.Text.Length)), 0);
            }));
        }

        StackPanel BuildRow(FRow row, double size)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.VerticalAlignment = VerticalAlignment.Center;
            bool placeholder = row.Owner != null && row.IsEmpty;
            foreach (FNode n in row.Items) sp.Children.Add(BuildNode(n, size, placeholder));
            return sp;
        }

        UIElement BuildNode(FNode n, double size, bool placeholder)
        {
            FText t = n as FText;
            if (t != null) return Slot(t, size, placeholder);

            FFrac f = n as FFrac;
            if (f != null)
            {
                double s2 = Math.Max(13, size * 0.86);
                StackPanel v = new StackPanel();
                v.VerticalAlignment = VerticalAlignment.Center;
                FrameworkElement num = BuildRow(f.Num, s2);
                FrameworkElement den = BuildRow(f.Den, s2);
                num.HorizontalAlignment = HorizontalAlignment.Center;
                den.HorizontalAlignment = HorizontalAlignment.Center;
                Rectangle line = new Rectangle();
                line.Height = Math.Max(1.3, size * 0.055);
                line.Fill = InkBrush;
                line.HorizontalAlignment = HorizontalAlignment.Stretch;
                line.Margin = new Thickness(0, 2, 0, 2);
                v.Children.Add(num);
                v.Children.Add(line);
                v.Children.Add(den);
                return Frame(n, v, new Thickness(3, 0, 3, 0));
            }

            FScript sc = n as FScript;
            if (sc != null)
            {
                double s2 = Math.Max(11, size * 0.62);
                Grid g = new Grid();
                g.VerticalAlignment = VerticalAlignment.Center;
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                FrameworkElement top = sc.Sup != null ? (FrameworkElement)BuildRow(sc.Sup, s2) : Spacer(size * 0.45);
                FrameworkElement bottom = sc.Sub != null ? (FrameworkElement)BuildRow(sc.Sub, s2) : Spacer(size * 0.45);
                top.VerticalAlignment = VerticalAlignment.Bottom;
                bottom.VerticalAlignment = VerticalAlignment.Top;
                top.HorizontalAlignment = HorizontalAlignment.Left;
                bottom.HorizontalAlignment = HorizontalAlignment.Left;
                Grid.SetRow(bottom, 1);
                g.Children.Add(top);
                g.Children.Add(bottom);
                return Frame(n, g, new Thickness(1, 0, 1, 0));
            }

            FSqrt q = n as FSqrt;
            if (q != null)
            {
                Grid g = new Grid();
                g.VerticalAlignment = VerticalAlignment.Center;
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                if (q.Index != null)
                {
                    FrameworkElement idx = BuildRow(q.Index, Math.Max(10, size * 0.5));
                    idx.VerticalAlignment = VerticalAlignment.Top;
                    idx.Margin = new Thickness(0, 0, -2, 0);
                    g.Children.Add(idx);
                }
                Viewbox rad = Stretchy("√", size * 0.55);
                Grid.SetColumn(rad, 1);
                g.Children.Add(rad);
                Border body = new Border();
                body.BorderBrush = InkBrush;
                body.BorderThickness = new Thickness(0, Math.Max(1.3, size * 0.055), 0, 0);
                body.Padding = new Thickness(3, 3, 2, 0);
                body.Child = BuildRow(q.Body, size);
                Grid.SetColumn(body, 2);
                g.Children.Add(body);
                return Frame(n, g, new Thickness(2, 0, 2, 0));
            }

            FParen p = n as FParen;
            if (p != null)
            {
                Grid g = new Grid();
                g.VerticalAlignment = VerticalAlignment.Center;
                for (int k = 0; k < 3; k++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Viewbox l = Stretchy(Delim(p.Left), size * 0.38);
                FrameworkElement body = BuildRow(p.Body, size);
                body.Margin = new Thickness(2, 0, 2, 0);
                Viewbox r = Stretchy(Delim(p.Right), size * 0.38);
                Grid.SetColumn(body, 1);
                Grid.SetColumn(r, 2);
                g.Children.Add(l);
                g.Children.Add(body);
                g.Children.Add(r);
                return Frame(n, g, new Thickness(1, 0, 1, 0));
            }

            FAccent ac = n as FAccent;
            if (ac != null)
            {
                StackPanel v = new StackPanel();
                v.VerticalAlignment = VerticalAlignment.Center;
                FrameworkElement body = BuildRow(ac.Body, size);
                body.HorizontalAlignment = HorizontalAlignment.Center;
                FrameworkElement mark = AccentMark(ac.Cmd, size);
                if (ac.Cmd == "underline") { v.Children.Add(body); v.Children.Add(mark); }
                else { v.Children.Add(mark); v.Children.Add(body); }
                return Frame(n, v, new Thickness(1, 0, 1, 0));
            }

            FGroup grp = n as FGroup;
            if (grp != null) return Frame(n, BuildRow(grp.Body, size), new Thickness(0));

            // bloc intact : affiché tel que rendu, modifiable dans l'onglet Texte
            FRaw raw = n as FRaw;
            Border chip = new Border();
            chip.Background = ChipBrush;
            chip.CornerRadius = new CornerRadius(4);
            chip.Padding = new Thickness(2, 1, 2, 1);
            chip.VerticalAlignment = VerticalAlignment.Center;
            chip.Child = MathRender.Build(raw != null ? raw.Raw : "", Color.FromRgb(0x1D, 0x2A, 0x30), size * 0.85);
            chip.ToolTip = "Bloc à modifier dans l'onglet Texte : " + (raw != null ? raw.Raw : "");
            return Frame(n, chip, new Thickness(1, 0, 1, 0));
        }

        Border Frame(FNode n, UIElement content, Thickness margin)
        {
            Border b = new Border();
            b.Child = content;
            b.Margin = margin;
            b.CornerRadius = new CornerRadius(4);
            b.Background = n == pendingDelete ? PendingBrush : Brushes.Transparent;
            b.VerticalAlignment = VerticalAlignment.Center;
            frames[n] = b;
            return b;
        }

        static FrameworkElement Spacer(double h)
        {
            Border b = new Border();
            b.Height = h;
            b.Width = 1;
            return b;
        }

        static Viewbox Stretchy(string ch, double width)
        {
            TextBlock tb = new TextBlock();
            tb.Text = ch.Length == 0 ? " " : ch;
            tb.FontFamily = SlotFont;
            tb.FontSize = 30;
            tb.Foreground = InkBrush;
            Viewbox v = new Viewbox();
            v.Stretch = Stretch.Fill;
            v.Width = width;
            v.VerticalAlignment = VerticalAlignment.Stretch;
            v.Child = tb;
            v.IsHitTestVisible = false;
            return v;
        }

        static string Delim(string d)
        {
            switch (d)
            {
                case "\\{": case "\\lbrace": return "{";
                case "\\}": case "\\rbrace": return "}";
                case "\\langle": return "⟨";
                case "\\rangle": return "⟩";
                case "\\|": case "\\Vert": return "‖";
                case "\\vert": return "|";
                case "\\lfloor": return "⌊";
                case "\\rfloor": return "⌋";
                case "\\lceil": return "⌈";
                case "\\rceil": return "⌉";
                case ".": return "";
            }
            return d.StartsWith("\\") ? "" : d;
        }

        static FrameworkElement AccentMark(string cmd, double size)
        {
            if (cmd == "bar" || cmd == "overline" || cmd == "underline")
            {
                Rectangle r = new Rectangle();
                r.Height = Math.Max(1.3, size * 0.055);
                r.Fill = InkBrush;
                r.HorizontalAlignment = HorizontalAlignment.Stretch;
                r.Margin = new Thickness(1, 1, 1, 1);
                return r;
            }
            TextBlock tb = new TextBlock();
            tb.Text = cmd == "vec" || cmd == "overrightarrow" ? "→" : (cmd == "dot" ? "·" : "^");
            tb.FontFamily = SlotFont;
            tb.FontSize = size * 0.55;
            tb.Foreground = InkBrush;
            tb.HorizontalAlignment = HorizontalAlignment.Center;
            tb.Margin = new Thickness(0, 0, 0, -size * 0.2);
            return tb;
        }

        // ------------------------------------------------------------------
        //  Cases de texte
        // ------------------------------------------------------------------
        FrameworkElement Slot(FText t, double size, bool placeholder)
        {
            TextBox tb = new TextBox();
            tb.Text = t.Display;
            tb.Tag = t;
            tb.FontFamily = SlotFont;
            tb.FontSize = size;
            tb.Foreground = Theme.Ink;
            tb.Background = Brushes.Transparent;
            tb.BorderThickness = new Thickness(0);
            tb.Padding = new Thickness(0);
            tb.VerticalAlignment = VerticalAlignment.Center;
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.MinWidth = placeholder ? size * 0.9 : Math.Max(4, size * 0.18);
            tb.AcceptsReturn = false;
            boxes[t] = tb;

            tb.GotKeyboardFocus += delegate { focusText = t; };
            tb.TextChanged += delegate { if (!building) OnTextChanged(tb, t); };
            tb.PreviewTextInput += delegate(object s, TextCompositionEventArgs e)
            {
                if (e.Text == "^") { e.Handled = true; InsertModel("pow"); }
                else if (e.Text == "_") { e.Handled = true; InsertModel("sub"); }
            };
            tb.PreviewKeyDown += delegate(object s, KeyEventArgs e) { OnKey(tb, t, e); };

            if (!placeholder) return tb;
            Grid g = new Grid();
            g.VerticalAlignment = VerticalAlignment.Center;
            Rectangle dash = new Rectangle();
            dash.Stroke = DashBrush;
            dash.StrokeThickness = 1.2;
            dash.StrokeDashArray = new DoubleCollection(new double[] { 3, 2 });
            dash.RadiusX = 3;
            dash.RadiusY = 3;
            dash.IsHitTestVisible = false;
            dash.Visibility = t.Display.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            dashes[tb] = dash;
            g.Children.Add(dash);
            g.Children.Add(tb);
            return g;
        }

        void OnTextChanged(TextBox tb, FText t)
        {
            if (tb.Text.IndexOf('^') >= 0 || tb.Text.IndexOf('_') >= 0)
            {
                // collé depuis ailleurs : ces signes se posent avec les boutons Puissance et Indice
                int c = tb.CaretIndex;
                tb.Text = tb.Text.Replace("^", "").Replace("_", "");
                tb.CaretIndex = Math.Min(c, tb.Text.Length);
                return;
            }
            if (undoArmedFor != t) { PushUndo(); undoArmedFor = t; }
            t.Display = tb.Text;
            t.Touch();
            Rectangle dash;
            if (dashes.TryGetValue(tb, out dash)) dash.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            ClearPending();
            RaiseChanged();
        }

        void OnKey(TextBox tb, FText t, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            bool atStart = tb.SelectionLength == 0 && tb.CaretIndex == 0;
            bool atEnd = tb.SelectionLength == 0 && tb.CaretIndex == tb.Text.Length;
            switch (e.Key)
            {
                case Key.Return:
                    e.Handled = true;
                    if (Submit != null) Submit();
                    return;
                case Key.Z:
                    if (ctrl) { e.Handled = true; Undo(); }
                    return;
                case Key.Back:
                    if (atStart) { e.Handled = true; BackFrom(t); }
                    return;
                case Key.Delete:
                    if (atEnd) { e.Handled = true; DeleteAfter(t); }
                    return;
                case Key.Left:
                    if (atStart) { e.Handled = MoveSlot(t, -1); }
                    break;
                case Key.Right:
                    if (atEnd) { e.Handled = MoveSlot(t, 1); }
                    break;
                case Key.Tab:
                    e.Handled = MoveSlot(t, shift ? -1 : 1);
                    break;
                case Key.Up:
                    e.Handled = MoveVertical(t, true);
                    break;
                case Key.Down:
                    e.Handled = MoveVertical(t, false);
                    break;
            }
            ClearPending();
        }

        bool MoveSlot(FText t, int dir)
        {
            int k = order.IndexOf(t) + dir;
            if (k < 0 || k >= order.Count) return false;
            FocusText(order[k], dir > 0 ? 0 : order[k].Display.Length);
            return true;
        }

        /// <summary>Haut/Bas : numérateur et dénominateur, exposant et indice.</summary>
        bool MoveVertical(FText t, bool up)
        {
            FRow r = t.Parent;
            while (r != null && r.Owner != null)
            {
                FFrac f = r.Owner as FFrac;
                if (f != null)
                {
                    if (!up && r == f.Num) { FocusText(f.Den.FirstText(), 0); return true; }
                    if (up && r == f.Den) { FocusText(f.Num.FirstText(), 0); return true; }
                }
                FScript sc = r.Owner as FScript;
                if (sc != null && sc.Sup != null && sc.Sub != null)
                {
                    if (!up && r == sc.Sup) { FocusText(sc.Sub.FirstText(), 0); return true; }
                    if (up && r == sc.Sub) { FocusText(sc.Sup.FirstText(), 0); return true; }
                }
                r = r.Owner.Parent;
            }
            return false;
        }

        // ------------------------------------------------------------------
        //  Suppression : un premier appui colore la structure, le second la retire
        // ------------------------------------------------------------------
        void SetPending(FNode n)
        {
            ClearPending();
            pendingDelete = n;
            Border b;
            if (frames.TryGetValue(n, out b)) b.Background = PendingBrush;
        }

        void ClearPending()
        {
            if (pendingDelete == null) return;
            Border b;
            if (frames.TryGetValue(pendingDelete, out b)) b.Background = Brushes.Transparent;
            pendingDelete = null;
        }

        void BackFrom(FText t)
        {
            FRow row = t.Parent;
            int idx = row.Items.IndexOf(t);
            if (idx > 0)
            {
                FNode prev = row.Items[idx - 1];
                if (pendingDelete != prev) { SetPending(prev); return; }
                PushUndo();
                FText before = idx >= 2 ? row.Items[idx - 2] as FText : null;
                int caret = before != null ? before.Display.Length : 0;
                pendingDelete = null;
                FormulaOps.Remove(prev);
                Rebuild(before ?? row.FirstText(), caret);
                RaiseChanged();
                return;
            }
            FNode owner = row.Owner;
            if (owner == null) return;
            if (pendingDelete != owner) { SetPending(owner); return; }
            // second appui au début d'une case : on défait la structure en gardant son contenu
            PushUndo();
            FRow outer = owner.Parent;
            int at = outer.Items.IndexOf(owner);
            FText left = at > 0 ? outer.Items[at - 1] as FText : null;
            int pos = left != null ? left.Display.Length : 0;
            pendingDelete = null;
            FText target = FormulaOps.Dissolve(owner);
            Rebuild(left ?? target, pos);
            RaiseChanged();
        }

        void DeleteAfter(FText t)
        {
            FRow row = t.Parent;
            int idx = row.Items.IndexOf(t);
            if (idx < 0 || idx >= row.Items.Count - 1) return;
            FNode next = row.Items[idx + 1];
            if (pendingDelete != next) { SetPending(next); return; }
            PushUndo();
            int caret = t.Display.Length;
            pendingDelete = null;
            FormulaOps.Remove(next);
            Rebuild(t, caret);
            RaiseChanged();
        }

        // ------------------------------------------------------------------
        //  Insertion des modèles et des symboles
        // ------------------------------------------------------------------
        FText CurrentText(out TextBox tb)
        {
            FText t = focusText;
            if (t == null || !boxes.ContainsKey(t)) t = root.LastText();
            tb = boxes[t];
            return t;
        }

        /// <summary>Pose un modèle (fraction, puissance...) au curseur de la case active.</summary>
        public void InsertModel(string key)
        {
            if (key.StartsWith("sym:")) { InsertSymbol(key.Substring(4)); return; }
            TextBox tb;
            FText t = CurrentText(out tb);
            int start = Math.Min(tb.SelectionStart, tb.Text.Length);
            int end = Math.Min(start + tb.SelectionLength, tb.Text.Length);
            string before = root.Write();
            FText focus;
            int caret;
            if (!FormulaPlacement.Place(t, start, end, key, out focus, out caret)) return;
            if (undo.Count == 0 || undo[undo.Count - 1] != before) undo.Add(before);
            undoArmedFor = null;
            ClearPending();
            Rebuild(focus, caret);
            RaiseChanged();
        }

        public void InsertSymbol(string sym)
        {
            TextBox tb;
            CurrentText(out tb);
            int start = Math.Min(tb.SelectionStart, tb.Text.Length);
            tb.SelectedText = sym;      // passe par TextChanged : le modèle suit
            tb.Select(start + sym.Length, 0);
            tb.Focus();
        }

        // ------------------------------------------------------------------
        //  Palette : un toucher pose l'élément au curseur ; un glisser le dépose
        //  dans la case visée. Le glisser est fait à la main (capture de la
        //  souris), sans le glisser-déposer de Windows, pour se comporter de la
        //  même façon à la souris et au doigt.
        // ------------------------------------------------------------------
        public FrameworkElement BuildPalette()
        {
            StackPanel s = new StackPanel();
            TextBlock how = Ui.Text("Touchez un élément pour le poser au curseur, ou faites-le glisser dans une case.", 12, Theme.Muted, false);
            how.Margin = new Thickness(0, 0, 0, 8);
            s.Children.Add(how);

            WrapPanel tabs = new WrapPanel();
            tabs.Margin = new Thickness(0, 0, 0, 8);
            ContentControl page = new ContentControl();
            page.Focusable = false;
            List<Border> tabBorders = new List<Border>();
            for (int g = 0; g < FormulaPalette.Groups.Length; g++)
            {
                WrapPanel items = new WrapPanel();
                foreach (string[] m in FormulaPalette.Groups[g]) items.Children.Add(Tile(m[0], m[1], m[2], m[1].StartsWith("sym:")));
                Border tab = new Border();
                tab.CornerRadius = new CornerRadius(6);
                tab.Padding = new Thickness(10, 4, 10, 5);
                tab.Margin = new Thickness(0, 0, 4, 4);
                tab.Cursor = Cursors.Hand;
                tab.Background = Brushes.Transparent;     // toute la pastille réagit au toucher
                tab.Child = Ui.Text(FormulaPalette.GroupNames[g], 12, Theme.Ink, true);
                tabBorders.Add(tab);
                WrapPanel content = items;
                Border self = tab;
                Ui.OnClick(tab, delegate
                {
                    page.Content = content;
                    foreach (Border t in tabBorders) t.Background = t == self ? Theme.SideActive : Brushes.Transparent;
                });
                tabs.Children.Add(tab);
                if (g == 0) { page.Content = items; tab.Background = Theme.SideActive; }
            }
            s.Children.Add(tabs);
            s.Children.Add(page);
            return s;
        }

        Border Tile(string label, string key, string tip, bool symbol)
        {
            Border b = new Border();
            Brush normal = Ui.B("#F1F5F3");
            b.Background = normal;
            b.CornerRadius = new CornerRadius(7);
            b.Padding = symbol ? new Thickness(8, 3, 8, 4) : new Thickness(10, 5, 10, 6);
            b.Margin = new Thickness(0, 0, 6, 6);
            b.MinWidth = symbol ? 36 : 0;
            b.MinHeight = 32;
            b.Cursor = Cursors.Hand;
            b.ToolTip = (tip ?? label) + ". Touchez pour poser, ou faites glisser dans une case.";
            TextBlock tx = Ui.Text(label, symbol ? 17 : 12.5, Theme.Ink, false);
            tx.HorizontalAlignment = HorizontalAlignment.Center;
            tx.VerticalAlignment = VerticalAlignment.Center;
            if (symbol) tx.FontFamily = SlotFont;
            b.Child = tx;
            b.MouseEnter += delegate { b.Background = Theme.SideActive; };
            b.MouseLeave += delegate { if (!b.IsMouseCaptured) b.Background = normal; };

            Point down = new Point();
            bool pressed = false, dragging = false;
            b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e)
            {
                pressed = true;
                dragging = false;
                down = e.GetPosition(b);
                b.CaptureMouse();       // garde la main jusqu'au relâchement, même hors de la tuile
                e.Handled = true;       // ne vole pas le curseur de la case active
            };
            b.MouseMove += delegate(object o, MouseEventArgs e)
            {
                if (!pressed) return;
                if (!dragging)
                {
                    Vector d = e.GetPosition(b) - down;
                    if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance * 2 &&
                        Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance * 2) return;
                    dragging = true;
                    ShowGhost(label);
                }
                MoveGhost(e);
                int caret;
                TextBox target = SlotAt(e.GetPosition(this), out caret);
                if (target != null) { target.Focus(); target.Select(caret, 0); }
            };
            b.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e)
            {
                if (!pressed) return;
                bool wasDragging = dragging;
                pressed = false;
                dragging = false;
                b.ReleaseMouseCapture();
                b.Background = normal;
                HideGhost();
                e.Handled = true;
                if (!wasDragging) { InsertModel(key); return; }
                int caret;
                TextBox target = SlotAt(e.GetPosition(this), out caret);
                if (target == null) return;     // lâché hors de la zone de saisie : rien n'est posé
                InsertModelAt((FText)target.Tag, caret, key);
            };
            b.LostMouseCapture += delegate
            {
                if (!pressed) return;           // relâchement normal : déjà traité
                pressed = false;
                dragging = false;
                b.Background = normal;
                HideGhost();
            };
            return b;
        }

        /// <summary>Pose un élément dans une case précise, à une position précise (dépôt d'un glisser).</summary>
        public void InsertModelAt(FText t, int caret, string key)
        {
            TextBox tb;
            if (t == null || !boxes.TryGetValue(t, out tb)) return;
            focusText = t;
            tb.Select(Math.Max(0, Math.Min(caret, tb.Text.Length)), 0);
            InsertModel(key);
        }

        void ShowGhost(string label)
        {
            Window w = Window.GetWindow(this);
            if (w == null) return;
            Border g = new Border();
            g.Background = Ui.Accent;
            g.CornerRadius = new CornerRadius(7);
            g.Padding = new Thickness(10, 4, 10, 5);
            g.Opacity = 0.9;
            g.IsHitTestVisible = false;
            g.Child = Ui.Text(label, 14, Brushes.White, true);
            ghost = new System.Windows.Controls.Primitives.Popup();
            ghost.AllowsTransparency = true;
            ghost.IsHitTestVisible = false;
            ghost.Placement = System.Windows.Controls.Primitives.PlacementMode.Relative;
            ghost.PlacementTarget = w.Content as UIElement;
            ghost.Child = g;
            ghost.IsOpen = true;
        }

        void MoveGhost(MouseEventArgs e)
        {
            if (ghost == null || ghost.PlacementTarget == null) return;
            Point p = e.GetPosition(ghost.PlacementTarget);
            ghost.HorizontalOffset = p.X + 14;
            ghost.VerticalOffset = p.Y + 12;
        }

        void HideGhost()
        {
            if (ghost == null) return;
            ghost.IsOpen = false;
            ghost = null;
        }

        /// <summary>
        /// Case visée par un point de la zone de saisie : la case sous le point, sinon la
        /// plus proche (les cases vides sont petites). Null si le point est hors de la zone.
        /// </summary>
        TextBox SlotAt(Point p, out int caret)
        {
            caret = 0;
            if (p.X < 0 || p.Y < 0 || p.X > ActualWidth || p.Y > ActualHeight) return null;
            TextBox tb = null;
            DependencyObject d = InputHitTest(p) as DependencyObject;
            while (d != null && d != this && !(d is TextBox && ((TextBox)d).Tag is FText))
                d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            tb = d as TextBox;
            if (tb == null)
            {
                double best = double.MaxValue;
                foreach (TextBox c in boxes.Values)
                {
                    if (!c.IsVisible) continue;
                    Rect r;
                    try { r = c.TransformToAncestor(this).TransformBounds(new Rect(c.RenderSize)); }
                    catch (InvalidOperationException) { continue; }
                    double dx = Math.Max(0, Math.Max(r.Left - p.X, p.X - r.Right));
                    double dy = Math.Max(0, Math.Max(r.Top - p.Y, p.Y - r.Bottom));
                    double dist = dx * dx + dy * dy;
                    if (dist < best) { best = dist; tb = c; }
                }
                if (tb == null) return null;
            }
            caret = CaretAt(tb, TranslatePoint(p, tb));
            return tb;
        }

        static int CaretAt(TextBox tb, Point pt)
        {
            if (tb.Text.Length == 0) return 0;
            if (pt.X <= 0) return 0;
            if (pt.X >= tb.ActualWidth) return tb.Text.Length;
            int k = tb.GetCharacterIndexFromPoint(pt, true);
            if (k < 0) return tb.Text.Length;
            // au-delà du milieu du caractère visé : on pose après lui
            Rect lead = tb.GetRectFromCharacterIndex(k, false);
            Rect trail = tb.GetRectFromCharacterIndex(k, true);
            int caret = pt.X > (lead.X + trail.X) / 2 ? k + 1 : k;
            return Math.Max(0, Math.Min(caret, tb.Text.Length));
        }
    }
}
