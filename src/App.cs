// =====================================================================
//  Foad Pen — outil d'annotation et tableau numérique pour les cours
//  en ligne de la FOAD de l'Université Jean Lorougnon Guédé (UJLoG).
//
//  © 2026 FOAD – Université Jean Lorougnon Guédé (UJLoG).
//  Conception et développement : Armando ANZAN.
//
//  C# 5 / WPF, compilable avec le csc.exe livré avec Windows
//  (.NET Framework 4.x) : voir compiler.bat.
// =====================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

[assembly: AssemblyTitle("Foad Pen")]
[assembly: AssemblyProduct("Foad Pen")]
[assembly: AssemblyDescription("Annotation à l'écran et tableau numérique pour les cours en ligne - FOAD UJLoG")]
[assembly: AssemblyCompany("FOAD - Université Jean Lorougnon Guédé (UJLoG)")]
[assembly: AssemblyCopyright("© 2026 Armando ANZAN. Logiciel libre, licence MIT.")]
[assembly: AssemblyVersion("2.6.0.0")]
[assembly: AssemblyFileVersion("2.6.0.0")]

namespace FoadPen
{
    public static class Info
    {
        public const string Name = "Foad Pen";
        public const string Version = "2.6.0";
        public const string Author = "Armando ANZAN";
        public const string Owner = "FOAD – Université Jean Lorougnon Guédé (UJLoG)";
        public const string Copyright = "© 2026 Armando ANZAN. Logiciel libre sous licence MIT, conçu pour la FOAD de l'UJLoG.";
        public const string SourceUrl = "https://github.com/Armandodino/foad-pen";
    }

    // ------------------------------------------------------------------
    public static class Paths
    {
        public static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        public static string Root { get { return System.IO.Path.Combine(Desktop, "Foad Pen"); } }
        public static string Captures { get { return System.IO.Path.Combine(Root, "Captures"); } }
        public static string Cours { get { return System.IO.Path.Combine(Root, "Cours"); } }
        public static string MesSchemas { get { return System.IO.Path.Combine(Root, "Mes schémas"); } }
        public static string Data { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FoadPen"); } }
        public static string Session { get { return System.IO.Path.Combine(Data, "session.foadpen"); } }
        public static string Keys { get { return System.IO.Path.Combine(Data, "raccourcis.txt"); } }
        public static string LogFile { get { return System.IO.Path.Combine(Data, "erreurs.log"); } }

        public static string Ensure(string dir)
        {
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static void EnsureAll()
        {
            try
            {
                Ensure(Captures);
                Ensure(Cours);
                string mine = Ensure(MesSchemas);
                string readme = System.IO.Path.Combine(mine, "LISEZ-MOI.txt");
                if (!File.Exists(readme))
                    File.WriteAllText(readme,
                        "Déposez ici vos propres schémas (fichiers .svg, .png ou .jpg).\r\n" +
                        "Ils apparaîtront dans Foad Pen, bouton « Schémas », rubrique « Mes schémas ».\r\n");
                Ensure(Data);
            }
            catch (Exception ex) { Log.Error("Création des dossiers", ex); }
        }

        public static void Open(string dir)
        {
            try { Ensure(dir); System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\""); }
            catch (Exception ex) { Log.Error("Ouverture du dossier", ex); }
        }
    }

    /// <summary>Réglages mémorisés (%APPDATA%\FoadPen\reglages.txt).</summary>
    public static class Settings
    {
        static Dictionary<string, string> values;
        static string FilePath { get { return System.IO.Path.Combine(Paths.Data, "reglages.txt"); } }

        static void Load()
        {
            if (values != null) return;
            values = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (Exception ex) { Log.Error("Réglages", ex); }
        }

        public static string Get(string key, string def)
        {
            Load();
            string v;
            return values.TryGetValue(key, out v) ? v : def;
        }

        public static void Set(string key, string value)
        {
            Load();
            values[key] = value;
            try
            {
                Paths.Ensure(Paths.Data);
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, string> kv in values) lines.Add(kv.Key + " = " + kv.Value);
                File.WriteAllLines(FilePath, lines.ToArray());
            }
            catch (Exception ex) { Log.Error("Réglages", ex); }
        }
    }

    public static class Log
    {
        public static void Error(string where, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Paths.Data);
                File.AppendAllText(Paths.LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  [" + where + "]  " + ex + "\r\n\r\n");
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------
    public static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int index, int value);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20;
        public const int WS_EX_TOOLWINDOW = 0x80;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const uint MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000;
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10;
        public const int WM_HOTKEY = 0x0312;
        public const int SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        public static void AddExStyle(IntPtr h, int flags)
        {
            if (h != IntPtr.Zero) SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | flags);
        }
        public static void RemoveExStyle(IntPtr h, int flags)
        {
            if (h != IntPtr.Zero) SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) & ~flags);
        }
        public static void BringTop(IntPtr h)
        {
            if (h != IntPtr.Zero)
                SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        /// <summary>Capture de tout le bureau (tous écrans), calques compris.</summary>
        public static BitmapSource CaptureScreen()
        {
            int x = GetSystemMetrics(76), y = GetSystemMetrics(77);
            int w = GetSystemMetrics(78), h = GetSystemMetrics(79);
            IntPtr screen = GetDC(IntPtr.Zero);
            IntPtr mem = CreateCompatibleDC(screen);
            IntPtr bmp = CreateCompatibleBitmap(screen, w, h);
            IntPtr old = SelectObject(mem, bmp);
            try
            {
                BitBlt(mem, 0, 0, w, h, screen, x, y, SRCCOPY | CAPTUREBLT);
                SelectObject(mem, old);
                BitmapSource bs = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bs.Freeze();
                return bs;
            }
            finally
            {
                DeleteObject(bmp);
                DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }

    // ------------------------------------------------------------------
    public static class Program
    {
        const string Instance = "FoadPen_UJLoG_Instance";

        /// <summary>La barre d'outils de Foad Pen est ouverte.</summary>
        public static bool MainRunning
        {
            get
            {
                try { using (Mutex.OpenExisting(Instance)) return true; }
                catch (Exception) { return false; }
            }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            // la bulle de la classe virtuelle : programme à part, sans barre d'outils
            if (args.Any(a => a.Equals("/classe", StringComparison.OrdinalIgnoreCase))) { ClassProcess.Run(); return; }
            bool created;
            Mutex mutex = new Mutex(true, Instance, out created);
            if (!created)
            {
                MessageBox.Show("Foad Pen est déjà ouvert (barre d'outils à l'écran).", Info.Name);
                return;
            }
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                if (ex != null) Log.Error("Erreur fatale", ex);
            };
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            Overlay ov = new Overlay();
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                Log.Error("Erreur interceptée", e.Exception);
                e.Handled = true;
                try { if (ov.Bar != null) ov.Bar.Flash("Une erreur a été évitée (voir l'aide › journal)."); } catch { }
            };
            bool selfTest = false;
            foreach (string a in args)
            {
                if (a.Equals("/test", StringComparison.OrdinalIgnoreCase)) selfTest = true;
                if (a.Equals("/demarrage", StringComparison.OrdinalIgnoreCase)) ov.StartedAtBoot = true;
            }
            ov.RunSelfTestOnStart = selfTest;
            app.Run(ov);
            GC.KeepAlive(mutex);
        }
    }

    // ------------------------------------------------------------------
    //  Thème et contrôles communs
    // ------------------------------------------------------------------
    public static class Ui
    {
        public static readonly Color AccentColor = Color.FromRgb(0x0D, 0xAA, 0x5B);   // vert FOAD
        public static readonly Brush Accent = B(AccentColor);
        public static readonly Brush PanelBg = B(Color.FromArgb(0xF4, 0x1E, 0x24, 0x2E));
        public static readonly Brush PanelBorder = B(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF));
        public static readonly Brush Hover = B(Color.FromRgb(0x3A, 0x43, 0x52));
        public static readonly Brush Caption = B(Color.FromRgb(0xD8, 0xDE, 0xE9));
        public static readonly Brush Muted = B(Color.FromRgb(0xA9, 0xB4, 0xC6));
        public static readonly Brush Sep = B(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));

        public static Brush B(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static Brush B(string hex)
        {
            return B((Color)ColorConverter.ConvertFromString(hex));
        }

        public static string Hex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", c.A, c.R, c.G, c.B);
        }

        static readonly Dictionary<string, Geometry> geoCache = new Dictionary<string, Geometry>();

        public static Geometry IconGeometry(string name)
        {
            Geometry g;
            if (geoCache.TryGetValue(name, out g)) return g;
            string d;
            if (!IconData.Paths.TryGetValue(name, out d)) d = IconData.Paths["help"];
            g = Geometry.Parse(d);
            if (g.CanFreeze) g.Freeze();
            geoCache[name] = g;
            return g;
        }

        public static FrameworkElement Icon(string name, double size, Brush stroke)
        {
            Path p = new Path();
            p.Data = IconGeometry(name);
            p.Stroke = stroke;
            p.StrokeThickness = 1.8;
            p.StrokeStartLineCap = PenLineCap.Round;
            p.StrokeEndLineCap = PenLineCap.Round;
            p.StrokeLineJoin = PenLineJoin.Round;
            Canvas c = new Canvas();
            c.Width = 24;
            c.Height = 24;
            c.Children.Add(p);
            Viewbox v = new Viewbox();
            v.Width = size;
            v.Height = size;
            v.Child = c;
            return v;
        }

        public static TextBlock Text(string s, double size, Brush fg, bool bold)
        {
            TextBlock t = new TextBlock();
            t.Text = s;
            t.FontSize = size;
            t.Foreground = fg;
            t.FontFamily = new FontFamily("Segoe UI");
            if (bold) t.FontWeight = FontWeights.SemiBold;
            return t;
        }

        public static Border Separator()
        {
            Border s = new Border();
            s.Height = 1;
            s.Margin = new Thickness(4, 5, 4, 5);
            s.Background = Sep;
            return s;
        }

        public static Border Panel(UIElement child)
        {
            Border root = new Border();
            root.CornerRadius = new CornerRadius(14);
            root.Background = PanelBg;
            root.BorderBrush = PanelBorder;
            root.BorderThickness = new Thickness(1);
            root.Padding = new Thickness(6);
            root.Margin = new Thickness(10);
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.BlurRadius = 14;
            shadow.ShadowDepth = 2;
            shadow.Opacity = 0.5;
            root.Effect = shadow;
            root.Child = child;
            return root;
        }

        /// <summary>Logo complet (macaron UJLoG) pour les grandes tailles.</summary>
        public static ImageSource Logo() { return Logo(false); }

        /// <summary>small = macaron recadré, lisible dans la barre d'outils.</summary>
        public static ImageSource Logo(bool small)
        {
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(small ? "FoadPen.logo_small.png" : "FoadPen.logo.png");
                if (s == null) return null;
                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = s;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch (Exception ex) { Log.Error("Logo", ex); return null; }
        }

        public static void SavePng(BitmapSource bs, string file)
        {
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bs));
            using (FileStream fs = File.Create(file)) enc.Save(fs);
        }

        /// <summary>Clic fiable souris, stylet et doigt (le tactile est promu en souris par WPF).</summary>
        public static void OnClick(UIElement e, Action a)
        {
            bool pressed = false;
            e.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs ev) { pressed = true; ev.Handled = true; };
            e.MouseLeave += delegate { pressed = false; };
            e.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev)
            {
                if (pressed) { pressed = false; a(); }
                ev.Handled = true;
            };
        }
    }

    /// <summary>Bouton plat, gros et tactile : icône vectorielle + légende.</summary>
    public class IconButton : Border
    {
        bool selected, hover;
        public event Action Click;
        public TextBlock Caption;
        readonly Border iconHost;
        readonly Path flyoutMark;
        string iconName;

        public IconButton(string icon, string caption, string tip, bool flyout)
        {
            Width = 54;
            Height = 54;
            Margin = new Thickness(2);
            CornerRadius = new CornerRadius(8);
            Background = Brushes.Transparent;
            Cursor = Cursors.Hand;
            ToolTip = tip;
            Grid g = new Grid();
            StackPanel sp = new StackPanel();
            sp.VerticalAlignment = VerticalAlignment.Center;
            iconHost = new Border();
            iconHost.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(iconHost);
            Caption = Ui.Text(caption, 10, Ui.Caption, false);
            Caption.Margin = new Thickness(0, 3, 0, 0);
            Caption.HorizontalAlignment = HorizontalAlignment.Center;
            Caption.TextTrimming = TextTrimming.CharacterEllipsis;
            Caption.MaxWidth = 52;
            sp.Children.Add(Caption);
            g.Children.Add(sp);
            if (flyout)
            {
                flyoutMark = new Path();
                flyoutMark.Data = Geometry.Parse("M0 6 L6 6 L6 0 Z");
                flyoutMark.Fill = Ui.Muted;
                flyoutMark.HorizontalAlignment = HorizontalAlignment.Right;
                flyoutMark.VerticalAlignment = VerticalAlignment.Bottom;
                flyoutMark.Margin = new Thickness(0, 0, 4, 4);
                g.Children.Add(flyoutMark);
            }
            Child = g;
            SetIcon(icon, Brushes.White);
            // pas de survol au doigt : sinon le bouton reste surligné après un toucher
            MouseEnter += delegate(object s, MouseEventArgs e) { if (e.StylusDevice == null) { hover = true; Paint(); } };
            MouseLeave += delegate { hover = false; Paint(); };
            Ui.OnClick(this, delegate { hover = false; Paint(); if (Click != null) Click(); });
        }

        public void SetIcon(string icon, Brush color)
        {
            iconName = icon;
            iconHost.Child = Ui.Icon(icon, 22, color);
        }

        public string IconName { get { return iconName; } }

        public bool Selected
        {
            get { return selected; }
            set { selected = value; Paint(); }
        }

        void Paint()
        {
            Background = selected ? Ui.Accent : (hover ? Ui.Hover : Brushes.Transparent);
        }
    }

    /// <summary>Fenêtre flottante sombre, toujours au premier plan, qui ne prend pas le focus.</summary>
    public class FloatWindow : Window
    {
        public IntPtr Hwnd;
        readonly bool noActivate;

        public FloatWindow(bool noActivate)
        {
            this.noActivate = noActivate;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = !noActivate;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            FontFamily = new FontFamily("Segoe UI");
            SourceInitialized += delegate
            {
                Hwnd = new WindowInteropHelper(this).Handle;
                Native.AddExStyle(Hwnd, Native.WS_EX_TOOLWINDOW | (this.noActivate ? Native.WS_EX_NOACTIVATE : 0));
            };
        }

        /// <summary>Convertit des pixels écran en unités WPF pour cette fenêtre.</summary>
        public Point ToDip(Point px)
        {
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null) return src.CompositionTarget.TransformFromDevice.Transform(px);
            return px;
        }
    }
}
