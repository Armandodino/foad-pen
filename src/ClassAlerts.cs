// =====================================================================
//  Foad Pen : bulles de la classe virtuelle
//
//  Quand l'enseignant réduit BigBlueButton, de petites bulles en haut de
//  l'écran montrent qui lève la main, qui parle et les messages reçus.
//
//  La page BigBlueButton (plugin « ujlog-suivi ») envoie ces informations
//  à Foad Pen par une liaison WebSocket interne au PC (127.0.0.1) :
//  rien ne passe par Internet, aucun autre ordinateur ne peut s'y connecter
//  et seuls les sites autorisés (réglage « classe_sites ») sont acceptés.
//
//  Messages : « cle=valeur&cle=valeur », valeurs encodées comme dans une URL.
//    reçus   t=etat    actif=0|1  mi/mn/mc = mains levées  pi/pn/pc = paroles
//            t=alerte  g=main|message|info  id  nom  c=couleur  x=texte  force
//    envoyés t=bonjour v=version   t=baisser id=identifiant
// =====================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace FoadPen
{
    /// <summary>Un étudiant tel que BigBlueButton l'affiche (nom et couleur d'avatar).</summary>
    public class ClassUser
    {
        public string Id, Name, Color;
        public DateTime Seen;
    }

    public class ClassAlert
    {
        public string Kind, Id, Name, Color, Text;
        public bool Force;
    }

    // ------------------------------------------------------------------
    //  Liaison avec la page BigBlueButton
    // ------------------------------------------------------------------
    public class ClassLink
    {
        public const int Port = 47615;
        const int MaxFrame = 32 * 1024, MaxClients = 4;
        const string DefaultSites = "https://classevirtuelle-ujlog.online";

        public event Action<ClassLink.Client, Dictionary<string, List<string>>> Received;
        public event Action<ClassLink.Client> Gone;

        TcpListener listener;
        readonly List<Client> clients = new List<Client>();

        public class Client
        {
            public TcpClient Tcp;
            public Stream Stream;
            readonly object gate = new object();

            public void Send(string text) { Frame(1, Encoding.UTF8.GetBytes(text)); }

            public void Frame(int op, byte[] data)
            {
                try
                {
                    byte[] head = data.Length < 126 ? new byte[] { (byte)(0x80 | op), (byte)data.Length }
                        : new byte[] { (byte)(0x80 | op), 126, (byte)(data.Length >> 8), (byte)data.Length };
                    lock (gate) { Stream.Write(head, 0, head.Length); Stream.Write(data, 0, data.Length); }
                }
                catch (Exception) { }
            }
        }

        public int ClientCount { get { lock (clients) return clients.Count; } }
        public bool Listening { get { return listener != null; } }

        public void Start()
        {
            if (listener != null) return;
            TcpListener l = new TcpListener(IPAddress.Loopback, Port);
            l.ExclusiveAddressUse = true;
            l.Start();
            listener = l;
            Thread t = new Thread(delegate()
            {
                while (true)
                {
                    TcpClient c;
                    try { c = l.AcceptTcpClient(); }
                    catch (Exception) { return; }   // arrêt
                    Thread ct = new Thread(delegate() { Serve(c); });
                    ct.IsBackground = true;
                    ct.Start();
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public void Stop()
        {
            if (listener == null) return;
            try { listener.Stop(); } catch (Exception) { }
            listener = null;
            lock (clients) foreach (Client c in clients) try { c.Tcp.Close(); } catch (Exception) { }
        }

        public void Broadcast(string text)
        {
            Client[] all;
            lock (clients) all = clients.ToArray();
            foreach (Client c in all) c.Send(text);
        }

        static bool Allowed(string origin)
        {
            if (string.IsNullOrEmpty(origin)) return false;
            return Settings.Get("classe_sites", DefaultSites).Split(new char[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(s => s.Trim().TrimEnd('/').Equals(origin.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        void Serve(TcpClient tcp)
        {
            Client me = new Client();
            bool accepted = false;
            try
            {
                tcp.NoDelay = true;
                tcp.ReceiveTimeout = 5000;
                tcp.SendTimeout = 3000;
                me.Tcp = tcp;
                me.Stream = tcp.GetStream();
                Dictionary<string, string> h = ReadHeaders(me.Stream);
                string key, origin, upgrade;
                h.TryGetValue("sec-websocket-key", out key);
                h.TryGetValue("origin", out origin);
                h.TryGetValue("upgrade", out upgrade);
                if (key == null || upgrade == null || !upgrade.Equals("websocket", StringComparison.OrdinalIgnoreCase) || !Allowed(origin))
                {
                    byte[] no = Encoding.ASCII.GetBytes("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    me.Stream.Write(no, 0, no.Length);
                    return;
                }
                lock (clients)
                {
                    if (clients.Count >= MaxClients) return;
                    clients.Add(me);
                }
                accepted = true;
                string answer;
                using (SHA1 sha = SHA1.Create())
                    answer = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key.Trim() + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                byte[] ok = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + answer + "\r\n\r\n");
                me.Stream.Write(ok, 0, ok.Length);
                me.Send("t=bonjour&v=" + Info.Version);
                tcp.ReceiveTimeout = 90000;   // la page donne signe de vie toutes les 20 s
                while (true)
                {
                    int b0 = ReadByte(me.Stream), b1 = ReadByte(me.Stream);
                    int op = b0 & 0x0F;
                    long len = b1 & 0x7F;
                    if (len == 126) len = (ReadByte(me.Stream) << 8) | ReadByte(me.Stream);
                    else if (len == 127) return;
                    if ((b1 & 0x80) == 0 || len > MaxFrame || (b0 & 0x80) == 0) return;   // non masqué, trop long ou fragmenté
                    byte[] mask = ReadAll(me.Stream, 4), data = ReadAll(me.Stream, (int)len);
                    for (int i = 0; i < data.Length; i++) data[i] ^= mask[i & 3];
                    if (op == 8) { me.Frame(8, new byte[0]); return; }
                    if (op == 9) { me.Frame(10, data); continue; }
                    if (op != 1) continue;
                    if (Received != null) Received(me, Parse(Encoding.UTF8.GetString(data)));
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { Log.Error("Classe virtuelle", ex); }
            finally
            {
                lock (clients) clients.Remove(me);
                try { tcp.Close(); } catch (Exception) { }
                if (accepted && Gone != null) Gone(me);
            }
        }

        static Dictionary<string, string> ReadHeaders(Stream s)
        {
            StringBuilder sb = new StringBuilder();
            while (sb.Length < 16384)
            {
                sb.Append((char)ReadByte(s));
                int n = sb.Length;
                if (n >= 4 && sb[n - 1] == '\n' && sb[n - 2] == '\r' && sb[n - 3] == '\n') break;
            }
            Dictionary<string, string> h = new Dictionary<string, string>();
            foreach (string line in sb.ToString().Split('\n'))
            {
                int c = line.IndexOf(':');
                if (c > 0) h[line.Substring(0, c).Trim().ToLowerInvariant()] = line.Substring(c + 1).Trim();
            }
            return h;
        }

        static int ReadByte(Stream s)
        {
            int b = s.ReadByte();
            if (b < 0) throw new IOException("fin");
            return b;
        }

        static byte[] ReadAll(Stream s, int n)
        {
            byte[] d = new byte[n];
            int at = 0;
            while (at < n)
            {
                int r = s.Read(d, at, n - at);
                if (r <= 0) throw new IOException("fin");
                at += r;
            }
            return d;
        }

        public static Dictionary<string, List<string>> Parse(string text)
        {
            Dictionary<string, List<string>> d = new Dictionary<string, List<string>>();
            foreach (string part in text.Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq);
                List<string> l;
                if (!d.TryGetValue(k, out l)) d[k] = l = new List<string>();
                if (l.Count < 50) l.Add(Uri.UnescapeDataString(part.Substring(eq + 1)));
            }
            return d;
        }
    }

    // ------------------------------------------------------------------
    //  Les bulles
    // ------------------------------------------------------------------
    public class ClassAlerts
    {
        // couleurs de BigBlueButton
        static readonly Brush Dark = Ui.B("#06172A"), Gray = Ui.B("#4E5A66"), Blue = Ui.B("#0F70D7"), BlueHover = Ui.B("#0C57A7"),
            Teal = Ui.B("#008081"), Border1 = Ui.B("#DCE4EC"), Off = Ui.B("#F3F6F9"), Fresh = Ui.B("#E5F0FB");
        const double Wide = 440;
        const int MaxCards = 3;
        const int GroupFrom = 3;            // à partir de 3 mains levées : une seule bulle avec la liste
        const double RowHeight = 38;

        readonly ClassLink link = new ClassLink();
        readonly Dispatcher ui;
        readonly DispatcherTimer tick = new DispatcherTimer();
        ClassLink.Client source;
        bool active;
        List<ClassUser> hands = new List<ClassUser>(), voices = new List<ClassUser>();
        readonly List<Card> cards = new List<Card>();

        FloatWindow win;
        WrapPanel pills;
        StackPanel stack;
        string pillsKey = "";

        class Card
        {
            public ClassAlert Alert;
            public FrameworkElement View;
            public DateTime End;
            public bool Hover, Pinned;          // Pinned : liste ouverte par l'enseignant, elle reste jusqu'à ce qu'il la ferme
        }

        List<ClassUser> demoHands;
        readonly Dictionary<string, DateTime> fresh = new Dictionary<string, DateTime>();   // mains tout juste levées
        Card Group { get { return cards.FirstOrDefault(c => c.Alert.Kind == "groupe"); } }

        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);

        public ClassAlerts(Dispatcher dispatcher)
        {
            ui = dispatcher;
            tick.Interval = TimeSpan.FromMilliseconds(250);
            tick.Tick += delegate { Tick(); };
            link.Received += delegate(ClassLink.Client c, Dictionary<string, List<string>> m) { ui.BeginInvoke(new Action(delegate { Handle(c, m); })); };
            link.Gone += delegate(ClassLink.Client c) { ui.BeginInvoke(new Action(delegate { if (source == c) { source = null; Reset(); } })); };
        }

        public static bool Enabled
        {
            get { return Settings.Get("classe_bulles", "1") == "1"; }
            set { Settings.Set("classe_bulles", value ? "1" : "0"); }
        }

        public bool Connected { get { return link.ClientCount > 0; } }
        public bool Listening { get { return link.Listening; } }
        public FloatWindow Window { get { return win; } }
        public bool HiddenFromSharing { get; private set; }

        public void Start()
        {
            if (!Enabled) return;
            try { link.Start(); }
            catch (Exception ex) { Log.Error("Bulles de la classe virtuelle", ex); }
        }

        public void Stop()
        {
            link.Stop();
            source = null;
            Reset();
        }

        void Reset()
        {
            active = false;
            hands.Clear();
            voices.Clear();
            cards.Clear();
            if (stack != null) stack.Children.Clear();
            Draw();
        }

        public void KeepOnTop() { if (win != null && win.IsVisible) Native.BringTop(win.Hwnd); }

        static string One(Dictionary<string, List<string>> m, string k)
        {
            List<string> l;
            return m.TryGetValue(k, out l) && l.Count > 0 ? l[0] : "";
        }

        static string Clean(string s, int max)
        {
            s = new string((s ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            return s.Length > max ? s.Substring(0, max - 1) + "…" : s;
        }

        static List<ClassUser> Users(Dictionary<string, List<string>> m, string p)
        {
            List<string> ids, names, colors;
            List<ClassUser> r = new List<ClassUser>();
            if (!m.TryGetValue(p + "i", out ids) || !m.TryGetValue(p + "n", out names)) return r;
            m.TryGetValue(p + "c", out colors);
            for (int i = 0; i < ids.Count && i < names.Count; i++)
                r.Add(new ClassUser { Id = ids[i], Name = Clean(names[i], 80), Color = colors != null && i < colors.Count ? colors[i] : "", Seen = DateTime.Now });
            return r;
        }

        public void Handle(ClassLink.Client from, Dictionary<string, List<string>> m)
        {
            string t = One(m, "t");
            if (t == "etat")
            {
                bool on = One(m, "actif") == "1";
                if (!on && source != null && source != from) return;   // une autre salle ouverte, à l'arrière-plan
                source = from;
                if (!on && active) { cards.Clear(); if (stack != null) stack.Children.Clear(); }
                active = on;
                hands = Users(m, "m");
                foreach (ClassUser v in Users(m, "p"))
                {
                    ClassUser old = voices.FirstOrDefault(x => x.Id == v.Id);
                    if (old != null) old.Seen = DateTime.MaxValue; else { v.Seen = DateTime.MaxValue; voices.Add(v); }
                }
                HashSet<string> now = new HashSet<string>(Users(m, "p").Select(x => x.Id));
                foreach (ClassUser v in voices) if (!now.Contains(v.Id) && v.Seen == DateTime.MaxValue) v.Seen = DateTime.Now;
                // main baissée : sa bulle s'en va
                foreach (Card c in cards.Where(c => c.Alert.Kind == "main" && !c.Alert.Force && !hands.Any(x => x.Id == c.Alert.Id)).ToList()) Remove(c);
                Card gr = Group;
                if (gr != null && !gr.Alert.Force) { if (hands.Count == 0) Remove(gr); else FillGroup(gr); }
                Draw();
            }
            else if (t == "alerte")
            {
                Show(new ClassAlert { Kind = One(m, "g"), Id = One(m, "id"), Name = Clean(One(m, "nom"), 80), Color = One(m, "c"), Text = Clean(One(m, "x"), 280), Force = One(m, "force") == "1" });
            }
        }

        public void Show(ClassAlert a)
        {
            if (!active && !a.Force) return;
            EnsureWindow();
            if (a.Kind == "main" && !a.Force)
            {
                fresh[a.Id] = DateTime.Now;
                if (hands.Count >= GroupFrom) { ShowGroup(false, false); return; }
            }
            Card same = cards.FirstOrDefault(c => a.Kind == "main" && c.Alert.Kind == "main" && c.Alert.Id == a.Id);
            if (same != null) Remove(same);
            while (cards.Count >= MaxCards) Remove(cards.FirstOrDefault(c => c.Alert.Kind != "main") ?? cards[0]);
            Card n = new Card();
            n.Alert = a;
            n.End = DateTime.Now.AddSeconds(a.Kind == "main" ? 10 : Math.Min(14, 7 + a.Text.Length / 25.0));   // un long message reste plus longtemps
            n.View = BuildCard(n);
            cards.Add(n);
            stack.Children.Add(n.View);
            Draw();
            Appear(n.View);
        }

        static void Appear(FrameworkElement view)
        {
            TranslateTransform tr = new TranslateTransform(0, -14);
            view.RenderTransform = tr;
            QuadraticEase ease = new QuadraticEase();
            DoubleAnimation move = new DoubleAnimation(-14, 0, TimeSpan.FromMilliseconds(220));
            move.EasingFunction = ease;
            tr.BeginAnimation(TranslateTransform.YProperty, move);
            view.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }

        /// <summary>Plusieurs mains levées : une seule bulle, avec tous les noms par ordre d'arrivée.</summary>
        void ShowGroup(bool pinned, bool demo)
        {
            EnsureWindow();
            Card g = Group;
            if (g != null && g.Alert.Force != demo) { Remove(g); g = null; }
            foreach (Card c in cards.Where(c => c.Alert.Kind == "main").ToList()) Remove(c);
            bool isNew = g == null;
            if (isNew)
            {
                g = new Card();
                g.Alert = new ClassAlert { Kind = "groupe", Id = "groupe", Name = "", Text = "", Force = demo };
                g.View = new Grid();
                while (cards.Count >= MaxCards) Remove(cards[0]);
                cards.Insert(0, g);
                stack.Children.Insert(0, g.View);
            }
            g.Pinned |= pinned;
            g.End = DateTime.Now.AddSeconds(15);
            FillGroup(g);
            Draw();
            if (isNew) Appear(g.View);
        }

        void ToggleGroup()
        {
            Card g = Group;
            if (g != null) { Remove(g); Draw(); } else ShowGroup(true, false);
        }

        void FillGroup(Card c)
        {
            bool demo = c.Alert.Force;
            List<ClassUser> l = demo ? demoHands : hands;
            StackPanel rows = new StackPanel();
            FrameworkElement last = null;
            for (int i = 0; i < l.Count; i++)
            {
                ClassUser u = l[i];
                DateTime when;
                bool recent = fresh.TryGetValue(u.Id, out when) && (DateTime.Now - when).TotalSeconds < 10;
                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock no = Ui.Text((i + 1).ToString(), 12.5, Gray, false);
                no.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(no);
                Border av = new Border();
                av.Width = 26; av.Height = 26;
                av.CornerRadius = new CornerRadius(13);
                av.Background = UserBrush(u.Color);
                av.Margin = new Thickness(0, 0, 9, 0);
                TextBlock ini = Ui.Text(Initials(u.Name), 10.5, Brushes.White, true);
                ini.HorizontalAlignment = HorizontalAlignment.Center;
                ini.VerticalAlignment = VerticalAlignment.Center;
                av.Child = ini;
                Grid.SetColumn(av, 1);
                row.Children.Add(av);
                TextBlock name = Ui.Text(u.Name, 13.5, Dark, true);
                name.VerticalAlignment = VerticalAlignment.Center;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.ToolTip = u.Name;
                Grid.SetColumn(name, 2);
                row.Children.Add(name);
                Border low = LowerButton(u.Name, delegate
                {
                    if (demo) { demoHands.Remove(u); if (demoHands.Count == 0) { Remove(c); Draw(); } else FillGroup(c); }
                    else Lower(u.Id);
                });
                low.Padding = new Thickness(10, 3, 10, 4);
                Grid.SetColumn(low, 3);
                row.Children.Add(low);
                Border line = new Border();
                line.Height = RowHeight;
                line.CornerRadius = new CornerRadius(5);
                line.Padding = new Thickness(8, 0, 6, 0);
                line.Background = recent ? Fresh : Brushes.Transparent;
                line.Child = row;
                rows.Children.Add(line);
                if (recent) last = line;
            }
            ScrollViewer sv = new ScrollViewer();
            sv.MaxHeight = RowHeight * 6.5;     // au-delà de 6 noms, la liste défile (la demi-ligne le montre)
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.PanningMode = PanningMode.VerticalOnly;
            sv.Content = rows;

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Margin = new Thickness(8, 0, 0, 4);
            head.Children.Add(Dot("hand", Blue, 26));
            TextBlock title = Ui.Text(l.Count + (l.Count > 1 ? " mains levées" : " main levée"), 14.5, Dark, true);
            title.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(title, 1);
            head.Children.Add(title);
            Border x = CloseButton(c);
            Grid.SetColumn(x, 2);
            head.Children.Add(x);
            StackPanel body = new StackPanel();
            body.Children.Add(head);
            body.Children.Add(sv);

            Grid host = (Grid)c.View;
            host.Children.Clear();
            Shell(host, body, new Thickness(6, 7, 8, 8));
            if (c.Alert.Id.Length > 0)
            {
                c.Alert.Id = "";                // une seule fois : la bulle est redessinée à chaque changement
                Hoverable(host, c);
            }
            if (last != null)
            {
                FrameworkElement target = last;
                sv.Loaded += delegate { target.BringIntoView(); };
            }
        }

        void Lower(string id)
        {
            if (source != null) source.Send("t=baisser&id=" + Uri.EscapeDataString(id));
        }

        /// <summary>Exemple, depuis l'aide de Foad Pen.</summary>
        public void Demo()
        {
            demoHands = new List<ClassUser>
            {
                new ClassUser { Id = "ex1", Name = "KOUAMÉ Awa", Color = "#7B1FA2" },
                new ClassUser { Id = "ex2", Name = "TRAORÉ Issa", Color = "#AD1457" },
                new ClassUser { Id = "ex3", Name = "N'GUESSAN Kouadio", Color = "#4527A0" },
                new ClassUser { Id = "ex4", Name = "KONÉ Fatou", Color = "#00695C" },
            };
            fresh["ex4"] = DateTime.Now;
            ShowGroup(false, true);
            Show(new ClassAlert { Kind = "message", Id = "ex5", Name = "YAO Serge", Color = "#0277BD", Text = "Monsieur, pouvez-vous reprendre la deuxième formule ?", Force = true });
        }

        void Remove(Card c)
        {
            if (c == null) return;
            cards.Remove(c);
            if (stack != null) stack.Children.Remove(c.View);
        }

        void Tick()
        {
            DateTime now = DateTime.Now;
            bool changed = false;
            foreach (Card c in cards.Where(c => !c.Hover && !c.Pinned && c.End < now).ToList()) { Remove(c); changed = true; }
            changed |= voices.RemoveAll(v => v.Seen != DateTime.MaxValue && (now - v.Seen).TotalSeconds > 2.5) > 0;
            if (changed) Draw();
        }

        // ---------------------------------------------------------------- dessin
        void EnsureWindow()
        {
            if (win != null) return;
            win = new FloatWindow(true);
            win.Title = "Foad Pen - bulles de la classe";
            win.SizeToContent = SizeToContent.Height;
            win.Width = Wide + 24;
            win.UseLayoutRounding = true;
            win.SourceInitialized += delegate
            {
                // Windows 10 (2004) et 11 : les étudiants ne voient pas les bulles pendant un partage d'écran
                // (réglage classe_visible_partage = 1 pour les montrer, par exemple dans un tutoriel vidéo)
                if (Settings.Get("classe_visible_partage", "0") == "1") return;
                try { HiddenFromSharing = SetWindowDisplayAffinity(new System.Windows.Interop.WindowInteropHelper(win).Handle, 0x11); }
                catch (Exception) { }
            };
            StackPanel root = new StackPanel();
            root.Margin = new Thickness(12, 0, 12, 12);
            pills = new WrapPanel();
            pills.HorizontalAlignment = HorizontalAlignment.Center;
            stack = new StackPanel();
            root.Children.Add(pills);
            root.Children.Add(stack);
            win.Content = root;
        }

        void Draw()
        {
            bool showPills = active && (hands.Count > 0 || voices.Count > 0);
            if (!showPills && cards.Count == 0)
            {
                tick.Stop();
                if (pills != null) { pills.Children.Clear(); pillsKey = ""; }
                if (win != null && win.IsVisible) win.Hide();
                return;
            }
            EnsureWindow();
            string key = !showPills ? "" : string.Join("|", hands.Select(h => h.Id + h.Name)) + "#" + string.Join("|", voices.Select(v => v.Id + v.Name));
            if (key != pillsKey)
            {
                pillsKey = key;
                pills.Children.Clear();
                if (showPills)
                {
                    if (hands.Count > 0) pills.Children.Add(HandPill());
                    foreach (ClassUser v in voices.Take(3)) pills.Children.Add(VoicePill(v));
                }
            }
            if (!win.IsVisible)
            {
                win.Left = (SystemParameters.PrimaryScreenWidth - win.Width) / 2;
                win.Top = 6;
                win.Show();
            }
            tick.Start();
            Native.BringTop(win.Hwnd);
        }

        static Brush UserBrush(string color)
        {
            if (color != null && color.Length == 7 && color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit)) return Ui.B(color);
            return Blue;
        }

        static string Initials(string name)
        {
            string[] w = (name ?? "").Split(new char[] { ' ', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) return "?";
            return (w.Length == 1 ? w[0].Substring(0, Math.Min(2, w[0].Length)) : w[0].Substring(0, 1) + w[1].Substring(0, 1)).ToUpper();
        }

        static Effect Shadow(double blur, double opacity)
        {
            DropShadowEffect s = new DropShadowEffect();
            s.BlurRadius = blur;
            s.ShadowDepth = 2;
            s.Direction = 270;
            s.Opacity = opacity;
            return s;
        }

        static Border Pill(Brush bg, UIElement icon, string text)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.Children.Add(icon);
            TextBlock t = Ui.Text(text, 13.5, Brushes.White, true);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.MaxWidth = 250;
            sp.Children.Add(t);
            Border b = new Border();
            b.Background = bg;
            b.CornerRadius = new CornerRadius(15);
            b.Padding = new Thickness(4, 4, 13, 4);
            b.Margin = new Thickness(4, 6, 4, 4);
            b.Child = sp;
            b.Effect = Shadow(8, 0.3);
            return b;
        }

        static Border Dot(string icon, Brush bg, double size)
        {
            Border d = new Border();
            d.Width = size;
            d.Height = size;
            d.CornerRadius = new CornerRadius(size / 2);
            d.Background = bg;
            d.Margin = new Thickness(0, 0, 8, 0);
            FrameworkElement ic = Ui.Icon(icon, size * 0.62, Brushes.White);
            ic.HorizontalAlignment = HorizontalAlignment.Center;
            ic.VerticalAlignment = VerticalAlignment.Center;
            d.Child = ic;
            return d;
        }

        Border HandPill()
        {
            string text = hands[0].Name + (hands.Count > 1 ? "  +" + (hands.Count - 1) : "");
            Border b = Pill(Dark, Dot("hand", Blue, 22), text);
            b.ToolTip = "Mains levées, par ordre d'arrivée :\n" + string.Join("\n", hands.Select((h, i) => (i + 1) + ". " + h.Name)) + "\n\nToucher pour ouvrir la liste";
            b.Cursor = Cursors.Hand;
            Ui.OnClick(b, ToggleGroup);
            return b;
        }

        Border VoicePill(ClassUser v)
        {
            Border b = Pill(UserBrush(v.Color), Dot("mic", Teal, 22), v.Name);
            b.ToolTip = v.Name + " parle";
            return b;
        }

        FrameworkElement BuildCard(Card c)
        {
            ClassAlert a = c.Alert;
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // avatar rond aux initiales de l'étudiant, avec le signe de l'événement
            Grid av = new Grid();
            av.Width = 42;
            av.Height = 40;
            av.Margin = new Thickness(0, 0, 10, 0);
            Border round = new Border();
            round.Width = 36;
            round.Height = 36;
            round.CornerRadius = new CornerRadius(18);
            round.Background = UserBrush(a.Color);
            round.HorizontalAlignment = HorizontalAlignment.Left;
            round.VerticalAlignment = VerticalAlignment.Top;
            TextBlock ini = Ui.Text(Initials(a.Name), 13.5, Brushes.White, true);
            ini.HorizontalAlignment = HorizontalAlignment.Center;
            ini.VerticalAlignment = VerticalAlignment.Center;
            round.Child = ini;
            av.Children.Add(round);
            Border sign = Dot(a.Kind == "main" ? "hand" : (a.Kind == "message" ? "chat" : "check"), a.Kind == "main" ? Blue : Teal, 20);
            sign.Margin = new Thickness(0);
            sign.BorderBrush = Brushes.White;
            sign.BorderThickness = new Thickness(1.5);
            sign.HorizontalAlignment = HorizontalAlignment.Right;
            sign.VerticalAlignment = VerticalAlignment.Bottom;
            av.Children.Add(sign);
            g.Children.Add(av);

            StackPanel tx = new StackPanel();
            tx.VerticalAlignment = VerticalAlignment.Center;
            TextBlock name = Ui.Text(a.Name, 14, Dark, true);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            tx.Children.Add(name);
            TextBlock d = Ui.Text(a.Kind == "main" ? "a levé la main" : a.Text, 13, Gray, false);
            d.TextWrapping = TextWrapping.Wrap;
            d.TextTrimming = TextTrimming.CharacterEllipsis;
            d.LineHeight = 17;
            d.MaxHeight = 52;
            tx.Children.Add(d);
            Grid.SetColumn(tx, 1);
            g.Children.Add(tx);

            if (a.Kind == "main")
            {
                Border low = LowerButton(a.Name, delegate
                {
                    if (!a.Force) Lower(a.Id);
                    Remove(c);
                    Draw();
                });
                low.Margin = new Thickness(10, 0, 0, 0);
                Grid.SetColumn(low, 2);
                g.Children.Add(low);
            }

            Border x = CloseButton(c);
            Grid.SetColumn(x, 3);
            g.Children.Add(x);

            Grid host = new Grid();
            Shell(host, g, new Thickness(12, 9, 8, 9));
            Hoverable(host, c);
            return host;
        }

        static void Shell(Grid host, UIElement body, Thickness padding)
        {
            Border b = new Border();
            b.Background = Brushes.White;
            b.BorderBrush = Border1;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(8);
            b.Padding = padding;
            b.Margin = new Thickness(0, 6, 0, 2);
            b.Child = body;
            // l'ombre est sur un calque séparé : le texte reste net
            Border shade = new Border();
            shade.Background = Brushes.White;
            shade.CornerRadius = new CornerRadius(8);
            shade.Margin = b.Margin;
            shade.Effect = Shadow(12, 0.28);
            host.Children.Add(shade);
            host.Children.Add(b);
        }

        /// <summary>Tant que la souris est dessus, la bulle ne disparaît pas.</summary>
        static void Hoverable(FrameworkElement e, Card c)
        {
            e.MouseEnter += delegate(object s, MouseEventArgs a) { if (a.StylusDevice == null) c.Hover = true; };
            e.MouseLeave += delegate { c.Hover = false; DateTime min = DateTime.Now.AddSeconds(3); if (c.End < min) c.End = min; };
        }

        static Border LowerButton(string who, Action click)
        {
            Border low = new Border();
            low.Background = Blue;
            low.CornerRadius = new CornerRadius(4);
            low.Padding = new Thickness(12, 6, 12, 7);
            low.VerticalAlignment = VerticalAlignment.Center;
            low.Cursor = Cursors.Hand;
            low.ToolTip = "Baisser la main de " + who;
            low.Child = Ui.Text("Baisser", 13, Brushes.White, true);
            low.MouseEnter += delegate { low.Background = BlueHover; };
            low.MouseLeave += delegate { low.Background = Blue; };
            Ui.OnClick(low, click);
            return low;
        }

        Border CloseButton(Card c)
        {
            Border x = new Border();
            x.Width = 28;
            x.Height = 28;
            x.CornerRadius = new CornerRadius(4);
            x.Background = Brushes.Transparent;
            x.Margin = new Thickness(6, 0, 0, 0);
            x.Cursor = Cursors.Hand;
            x.ToolTip = "Fermer";
            FrameworkElement ix = Ui.Icon("close", 13, Gray);
            ix.HorizontalAlignment = HorizontalAlignment.Center;
            ix.VerticalAlignment = VerticalAlignment.Center;
            x.Child = ix;
            x.MouseEnter += delegate { x.Background = Off; };
            x.MouseLeave += delegate { x.Background = Brushes.Transparent; };
            Ui.OnClick(x, delegate { Remove(c); Draw(); });
            return x;
        }
    }
}
