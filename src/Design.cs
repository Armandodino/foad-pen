// =====================================================================
//  Foad Pen : composants visuels des fenêtres (thème clair)
//  Fenêtre à coins arrondis, boutons, touches de clavier, tuiles d'icônes.
// =====================================================================
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace FoadPen
{
    public static class Theme
    {
        public static readonly Brush Ink = Ui.B("#1D2A30");
        public static readonly Brush Body = Ui.B("#3B4A51");
        public static readonly Brush Muted = Ui.B("#6B7A80");
        public static readonly Brush Faint = Ui.B("#97A4A9");
        public static readonly Brush Line = Ui.B("#E2E8E5");
        public static readonly Brush Side = Ui.B("#F3F7F5");
        public static readonly Brush SideHover = Ui.B("#E9F0EC");
        public static readonly Brush SideActive = Ui.B("#DFF3E8");
        public static readonly Brush AccentDark = Ui.B("#08804A");
        public static readonly Brush AccentHover = Ui.B("#0B9A52");
        public static readonly Brush AccentSoft = Ui.B("#E6F6EE");
        public static readonly Brush CardBg = Ui.B("#FFFFFF");
        public static readonly Brush CardHover = Ui.B("#F8FBF9");
        public static readonly Brush Tip = Ui.B("#FFF8E6");
        public static readonly Brush TipLine = Ui.B("#F2D98C");

        public static TextBlock Title(string s)
        {
            TextBlock t = Ui.Text(s, 24, Ink, true);
            t.Margin = new Thickness(0, 0, 0, 4);
            return t;
        }

        public static TextBlock Lead(string s)
        {
            TextBlock t = Ui.Text(s, 14, Muted, false);
            t.TextWrapping = TextWrapping.Wrap;
            t.LineHeight = 21;
            t.Margin = new Thickness(0, 0, 0, 16);
            return t;
        }

        public static TextBlock Heading(string s)
        {
            TextBlock t = Ui.Text(s, 13, Muted, true);
            t.Margin = new Thickness(0, 18, 0, 10);
            return t;
        }

        public static TextBlock Para(string s)
        {
            TextBlock t = Ui.Text(s, 13.5, Body, false);
            t.TextWrapping = TextWrapping.Wrap;
            t.LineHeight = 21;
            t.Margin = new Thickness(0, 0, 0, 10);
            return t;
        }

        /// <summary>Tuile carrée arrondie contenant une icône.</summary>
        public static Border IconTile(string icon, double size)
        {
            Border b = new Border();
            b.Width = size;
            b.Height = size;
            b.CornerRadius = new CornerRadius(size * 0.26);
            b.Background = AccentSoft;
            FrameworkElement ic = Ui.Icon(icon, size * 0.52, AccentDark);
            ic.HorizontalAlignment = HorizontalAlignment.Center;
            ic.VerticalAlignment = VerticalAlignment.Center;
            b.Child = ic;
            return b;
        }

        /// <summary>Carte blanche bordée.</summary>
        public static Border Card(UIElement child, Thickness padding)
        {
            Border b = new Border();
            b.Background = CardBg;
            b.BorderBrush = Line;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(12);
            b.Padding = padding;
            b.Child = child;
            return b;
        }

        /// <summary>Carte « outil » : tuile + nom + description.</summary>
        public static Border Feature(string icon, string name, string text)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            Border tile = IconTile(icon, 38);
            tile.VerticalAlignment = VerticalAlignment.Top;
            tile.Margin = new Thickness(0, 0, 14, 0);
            g.Children.Add(tile);
            StackPanel sp = new StackPanel();
            sp.Children.Add(Ui.Text(name, 14, Ink, true));
            TextBlock d = Ui.Text(text, 12.5, Muted, false);
            d.TextWrapping = TextWrapping.Wrap;
            d.LineHeight = 17;
            d.Margin = new Thickness(0, 3, 0, 0);
            sp.Children.Add(d);
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);
            return Card(g, new Thickness(14, 10, 14, 10));
        }

        /// <summary>Encadré « astuce ».</summary>
        public static Border TipBox(string text)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            FrameworkElement ic = Ui.Icon("info", 18, Ui.B("#B7791F"));
            ic.VerticalAlignment = VerticalAlignment.Top;
            ic.Margin = new Thickness(0, 1, 10, 0);
            g.Children.Add(ic);
            TextBlock t = Ui.Text(text, 13, Ui.B("#6B4E12"), false);
            t.TextWrapping = TextWrapping.Wrap;
            t.LineHeight = 20;
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            Border b = new Border();
            b.Background = Tip;
            b.BorderBrush = TipLine;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(10);
            b.Padding = new Thickness(14, 11, 14, 11);
            b.Margin = new Thickness(0, 14, 0, 0);
            b.Child = g;
            return b;
        }

        /// <summary>Touche de clavier dessinée.</summary>
        public static Border Key(string text)
        {
            Border b = new Border();
            b.Background = Ui.B("#F7F9F8");
            b.BorderBrush = Ui.B("#C9D2CE");
            b.BorderThickness = new Thickness(1, 1, 1, 2.5);
            b.CornerRadius = new CornerRadius(5);
            b.Padding = new Thickness(7, 1, 7, 2);
            b.Margin = new Thickness(0, 0, 4, 0);
            b.MinWidth = 26;
            TextBlock t = Ui.Text(text, 12, Ink, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            b.Child = t;
            return b;
        }

        public static StackPanel Keys(params string[] keys)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            foreach (string k in keys) sp.Children.Add(Key(k));
            return sp;
        }

        /// <summary>Petit morceau de code (syntaxe des formules).</summary>
        public static Border Code(string text)
        {
            Border b = new Border();
            b.Background = Ui.B("#F1F4F3");
            b.CornerRadius = new CornerRadius(5);
            b.Padding = new Thickness(7, 2, 7, 3);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            TextBlock t = Ui.Text(text, 12.5, Ui.B("#0B6B3E"), false);
            t.FontFamily = new FontFamily("Consolas, Courier New");
            b.Child = t;
            return b;
        }

        static Border ButtonBase(string text, string icon, Brush bg, Brush hover, Brush fg, Brush border, Action click)
        {
            Border b = new Border();
            b.Background = bg;
            b.BorderBrush = border;
            b.BorderThickness = new Thickness(border == null ? 0 : 1);
            b.CornerRadius = new CornerRadius(8);
            b.Padding = new Thickness(16, 9, 16, 9);
            b.Cursor = Cursors.Hand;
            b.HorizontalAlignment = HorizontalAlignment.Left;
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.HorizontalAlignment = HorizontalAlignment.Center;
            if (icon != null)
            {
                FrameworkElement ic = Ui.Icon(icon, 16, fg);
                ic.Margin = new Thickness(0, 0, 8, 0);
                ic.VerticalAlignment = VerticalAlignment.Center;
                sp.Children.Add(ic);
            }
            TextBlock t = Ui.Text(text, 13, fg, true);
            t.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(t);
            b.Child = sp;
            b.MouseEnter += delegate { b.Background = hover; };
            b.MouseLeave += delegate { b.Background = bg; };
            Ui.OnClick(b, click);
            return b;
        }

        public static Border Primary(string text, string icon, Action click)
        {
            return ButtonBase(text, icon, Ui.Accent, AccentHover, Brushes.White, null, click);
        }

        public static Border Secondary(string text, string icon, Action click)
        {
            return ButtonBase(text, icon, Brushes.White, Ui.B("#F1F5F3"), Ink, Ui.B("#D3DCD8"), click);
        }

        public static StackPanel Row(params UIElement[] items)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            foreach (UIElement e in items)
            {
                FrameworkElement fe = e as FrameworkElement;
                if (fe != null && sp.Children.Count > 0) fe.Margin = new Thickness(10, 0, 0, 0);
                sp.Children.Add(e);
            }
            return sp;
        }
    }

    /// <summary>
    /// Fenêtre claire à coins arrondis et ombre portée, déplaçable,
    /// fermée par Échap ou par sa croix.
    /// </summary>
    public class CardWindow : Window
    {
        public readonly Border Shell;
        readonly Grid layers = new Grid();

        public CardWindow(double width, double height)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            ImageSource logo = Ui.Logo(true);
            if (logo != null) Icon = logo;
            Width = width + 32;
            if (height > 0) Height = height + 32;
            else SizeToContent = SizeToContent.Height;

            Shell = new Border();
            Shell.Margin = new Thickness(16);
            Shell.CornerRadius = new CornerRadius(14);
            Shell.Background = Brushes.White;
            Shell.BorderBrush = Ui.B("#D9E0DD");
            Shell.BorderThickness = new Thickness(1);
            DropShadowEffect sh = new DropShadowEffect();
            sh.BlurRadius = 26;
            sh.ShadowDepth = 5;
            sh.Direction = 270;
            sh.Opacity = 0.22;
            Shell.Effect = sh;
            Shell.Child = layers;
            // coins arrondis effectifs pour le contenu (barre latérale, bandeaux…)
            layers.SizeChanged += delegate
            {
                layers.Clip = new RectangleGeometry(new Rect(0, 0, layers.ActualWidth, layers.ActualHeight), 13, 13);
            };
            Content = Shell;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); };
        }

        public void SetBody(UIElement body)
        {
            layers.Children.Insert(0, body);
        }

        /// <summary>En bas à droite de l'écran, comme une notification, à côté de la barre d'outils si elle est là.</summary>
        public void PlaceBottomRight(Overlay ov)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -20000;
            Action place = delegate
            {
                Rect wa = SystemParameters.WorkArea;
                bool bar = ov != null && ov.Bar != null && ov.Bar.Left > wa.Left + wa.Width / 2;
                double right = bar ? Math.Min(ov.Bar.Left + 12, wa.Right) : wa.Right;
                Left = Math.Max(wa.Left, right - ActualWidth);
                Top = Math.Max(wa.Top, wa.Bottom - ActualHeight - 4);
            };
            Loaded += delegate { place(); };
        }

        /// <summary>Croix de fermeture en haut à droite.</summary>
        public void AddClose()
        {
            Border b = new Border();
            b.Width = 34;
            b.Height = 34;
            b.CornerRadius = new CornerRadius(8);
            b.Background = Brushes.Transparent;
            b.Cursor = Cursors.Hand;
            b.ToolTip = "Fermer (Échap)";
            b.HorizontalAlignment = HorizontalAlignment.Right;
            b.VerticalAlignment = VerticalAlignment.Top;
            b.Margin = new Thickness(0, 12, 12, 0);
            FrameworkElement ic = Ui.Icon("close", 16, Theme.Muted);
            ic.HorizontalAlignment = HorizontalAlignment.Center;
            ic.VerticalAlignment = VerticalAlignment.Center;
            b.Child = ic;
            b.MouseEnter += delegate { b.Background = Ui.B("#EEF2F0"); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            Ui.OnClick(b, Close);
            layers.Children.Add(b);
        }

        /// <summary>Rend une zone utilisable pour déplacer la fenêtre.</summary>
        public void MakeDraggable(UIElement area)
        {
            area.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch (Exception) { } }
            };
        }
    }
}
