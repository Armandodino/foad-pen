// =====================================================================
//  Foad Pen : bulle de la classe virtuelle
//
//  Programme à part (FoadPen.exe /classe), lancé à l'ouverture de Windows :
//  il marche même si la barre de Foad Pen est fermée, et reste invisible
//  tant qu'aucune classe n'est ouverte.
//
//  Quand l'enseignant réduit BigBlueButton, une petite bulle apparaît en
//  haut de l'écran. Elle s'ouvre pour montrer qui lève la main, qui parle
//  et les messages reçus, puis se rétracte toute seule. Un clic dessus
//  ouvre l'historique de la séance.
//
//  La page BigBlueButton (plugin « ujlog-suivi ») envoie ces informations
//  par une liaison WebSocket interne au PC (127.0.0.1) :
//  rien ne passe par Internet, aucun autre ordinateur ne peut s'y connecter
//  et seuls les sites autorisés (réglage « classe_sites ») sont acceptés.
//
//  Messages : « cle=valeur&cle=valeur », valeurs encodées comme dans une URL.
//    reçus   t=classe  id  nom
//            t=etat    actif=0|1  mi/mn/mc = mains levées  pi/pn/pc = paroles
//            t=alerte  g=main|message|info  id  nom  c=couleur  x=texte  force
//                      vu=1 : l'enseignant était sur la page, à noter sans bulle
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
using System.Diagnostics;
using System.Reflection;

namespace FoadPen
{
    /// <summary>Un étudiant tel que BigBlueButton l'affiche (nom et couleur d'avatar).</summary>
    public class ClassUser
    {
        public string Id, Name, Color;
        public DateTime Seen;
    }

    /// <summary>Un événement de la classe : main, parole, message ou info.</summary>
    public class ClassEvent
    {
        public string Kind, Id, Name, Color, Text;
        public DateTime Time = DateTime.Now;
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
    //  Le programme à part : FoadPen.exe /classe
    // ------------------------------------------------------------------
    public static class ClassProcess
    {
        public const string WindowTitle = "Foad Pen - bulle de la classe";
        const string Instance = "FoadPen_Classe_Instance", Example = "FoadPen_Classe_Exemple", Quit = "FoadPen_Classe_Fermer", Linked = "FoadPen_Classe_Reliee";

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);

        public static bool Enabled
        {
            get { return Settings.Get("classe_bulles", Installed ? "1" : "0") == "1"; }
            set { Settings.Set("classe_bulles", value ? "1" : "0"); if (value) Ensure(); else Signal(Quit); }
        }

        /// <summary>Case décochée dans l'installateur : la bulle reste éteinte, sauf si on l'active dans l'aide.</summary>
        static bool Installed
        {
            get
            {
                try { return (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\FoadPen", "BulleClasse", "1") as string) != "0"; }
                catch (Exception) { return true; }
            }
        }

        public static bool Running
        {
            get
            {
                try { using (Mutex.OpenExisting(Instance)) return true; }
                catch (Exception) { return false; }
            }
        }

        public static bool Connected
        {
            get
            {
                try { using (EventWaitHandle e = EventWaitHandle.OpenExisting(Linked)) return e.WaitOne(0); }
                catch (Exception) { return false; }
            }
        }

        /// <summary>Lance la bulle si elle ne tourne pas déjà.</summary>
        public static void Ensure()
        {
            if (!Enabled || Running) return;
            try { Process.Start(Assembly.GetExecutingAssembly().Location, "/classe"); }
            catch (Exception ex) { Log.Error("Lancement de la bulle de la classe", ex); }
        }

        public static void ShowExample() { Ensure(); Signal(Example); }

        static void Signal(string name)
        {
            // le programme vient peut-être d'être lancé : on lui laisse le temps de démarrer
            Thread t = new Thread(delegate()
            {
                for (int i = 0; i < 25; i++)
                {
                    try { using (EventWaitHandle e = EventWaitHandle.OpenExisting(name)) { e.Set(); return; } }
                    catch (WaitHandleCannotBeOpenedException) { if (name == Quit) return; Thread.Sleep(200); }
                    catch (Exception) { return; }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        /// <summary>Le calque et le tableau de Foad Pen restent derrière la bulle.</summary>
        public static void KeepOnTop()
        {
            IntPtr h = FindWindow(null, WindowTitle);
            if (h != IntPtr.Zero && IsWindowVisible(h)) Native.BringTop(h);
        }

        public static void Run()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, Instance, out created))
            {
                if (!created || !Enabled) return;
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
                {
                    Log.Error("Bulle de la classe", e.Exception);
                    e.Handled = true;
                };
                EventWaitHandle example = new EventWaitHandle(false, EventResetMode.AutoReset, Example);
                EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, Quit);
                EventWaitHandle linked = new EventWaitHandle(false, EventResetMode.ManualReset, Linked);
                ClassBubble bubble = new ClassBubble(app.Dispatcher, linked);
                app.Startup += delegate { bubble.Start(); Updater.StartAutomaticChecks(null); };
                Thread t = new Thread(delegate()
                {
                    while (WaitHandle.WaitAny(new WaitHandle[] { example, quit }) == 0) app.Dispatcher.BeginInvoke(new Action(bubble.Demo));
                    app.Dispatcher.BeginInvoke(new Action(delegate { app.Shutdown(); }));
                });
                t.IsBackground = true;
                t.Start();
                app.Run();
                bubble.Stop();
            }
        }
    }

    // ------------------------------------------------------------------
    //  La bulle
    // ------------------------------------------------------------------
    public class ClassBubble
    {
        // couleurs de BigBlueButton
        static readonly Brush Dark = Ui.B("#06172A"), Gray = Ui.B("#4E5A66"), Blue = Ui.B("#0F70D7"), BlueHover = Ui.B("#0C57A7"),
            Teal = Ui.B("#008081"), Red = Ui.B("#DF2721"), Border1 = Ui.B("#DCE4EC"), Off = Ui.B("#F3F6F9"), Fresh = Ui.B("#E5F0FB"), Pale = Ui.B("#9FB0C2");
        const double Wide = 440;
        const int GroupFrom = 3;            // à partir de 3 mains ou 3 messages : une seule bulle avec la liste
        const int MaxJournal = 300;

        readonly ClassLink link = new ClassLink();
        readonly Dispatcher ui;
        readonly EventWaitHandle linked;
        readonly DispatcherTimer tick = new DispatcherTimer(), retry = new DispatcherTimer();
        ClassLink.Client source;
        bool active, demo;
        DateTime demoEnd;
        string classId = "", className = "";
        List<ClassUser> hands = new List<ClassUser>();
        readonly List<ClassUser> voices = new List<ClassUser>();
        readonly List<Card> cards = new List<Card>();
        readonly List<ClassEvent> journal = new List<ClassEvent>();      // le plus récent en premier
        readonly Dictionary<string, DateTime> fresh = new Dictionary<string, DateTime>(), spoke = new Dictionary<string, DateTime>();
        int unread;

        FloatWindow win;
        WrapPanel pills;
        StackPanel stack;
        Grid panel;                          // historique ouvert (null = fermé)
        ScrollViewer panelScroll;
        string filter = "", pillsKey = "";

        class Card
        {
            public string Kind;              // main, message, info, mains, messages
            public string Id = "";
            public readonly List<ClassEvent> Events = new List<ClassEvent>();
            public Grid View = new Grid();
            public DateTime End;
            public bool Hover;
        }

        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);

        public ClassBubble(Dispatcher dispatcher, EventWaitHandle linkedEvent)
        {
            ui = dispatcher;
            linked = linkedEvent;
            tick.Interval = TimeSpan.FromMilliseconds(250);
            tick.Tick += delegate { Tick(); };
            retry.Interval = TimeSpan.FromSeconds(10);
            retry.Tick += delegate { Listen(); };
            link.Received += delegate(ClassLink.Client c, Dictionary<string, List<string>> m) { ui.BeginInvoke(new Action(delegate { Handle(c, m); })); };
            link.Gone += delegate(ClassLink.Client c) { ui.BeginInvoke(new Action(delegate { Gone(c); })); };
        }

        public void Start() { Listen(); }

        void Listen()
        {
            try { link.Start(); retry.Stop(); }
            catch (Exception ex)
            {
                if (!retry.IsEnabled) Log.Error("Bulle de la classe : port " + ClassLink.Port + " occupé, nouvel essai toutes les 10 s", ex);
                retry.Start();
            }
        }

        public void Stop() { link.Stop(); }

        void Gone(ClassLink.Client c)
        {
            if (link.ClientCount == 0) linked.Reset();
            if (source != c) return;
            source = null;
            if (!demo) Retire();
        }

        /// <summary>Plus rien à l'écran : l'enseignant est revenu dans la classe, ou elle est finie.</summary>
        void Retire()
        {
            active = false;
            demo = false;
            hands.Clear();
            voices.Clear();
            cards.Clear();
            panel = null;
            if (stack != null) stack.Children.Clear();
            unread = 0;
            Draw();
        }

        // ---------------------------------------------------------------- messages reçus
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

        void Handle(ClassLink.Client from, Dictionary<string, List<string>> m)
        {
            linked.Set();
            string t = One(m, "t");
            if (t == "classe")
            {
                string id = One(m, "id");
                if (id != classId) { classId = id; journal.Clear(); spoke.Clear(); }
                className = Clean(One(m, "nom"), 60);
            }
            else if (t == "etat")
            {
                bool on = One(m, "actif") == "1";
                if (demo) { if (!on) return; Retire(); }                 // l'exemple s'efface devant une vraie classe réduite
                if (!on && source != null && source != from) return;     // une autre salle ouverte, à l'arrière-plan
                source = from;
                List<ClassUser> talking = Users(m, "p");
                foreach (ClassUser v in talking) Spoke(v);
                if (!on) { Retire(); return; }
                active = true;
                hands = Users(m, "m");
                foreach (ClassUser v in talking)
                {
                    ClassUser old = voices.FirstOrDefault(x => x.Id == v.Id);
                    if (old != null) old.Seen = DateTime.MaxValue; else { v.Seen = DateTime.MaxValue; voices.Add(v); }
                }
                foreach (ClassUser v in voices) if (v.Seen == DateTime.MaxValue && !talking.Any(x => x.Id == v.Id)) v.Seen = DateTime.Now;
                HandsChanged();
            }
            else if (t == "alerte")
            {
                ClassEvent e = new ClassEvent { Kind = One(m, "g"), Id = One(m, "id"), Name = Clean(One(m, "nom"), 80), Color = One(m, "c"), Text = Clean(One(m, "x"), 280) };
                bool force = One(m, "force") == "1";
                if (e.Kind == "main" || e.Kind == "message") Note(e);
                if (force || (active && One(m, "vu") != "1")) Show(e);
            }
        }

        void Note(ClassEvent e)
        {
            journal.Insert(0, e);
            if (journal.Count > MaxJournal) journal.RemoveAt(journal.Count - 1);
            if (panel != null) FillPanel();
        }

        /// <summary>Une prise de parole est notée une fois, pas à chaque respiration.</summary>
        void Spoke(ClassUser v)
        {
            DateTime last;
            if (!spoke.TryGetValue(v.Id, out last) || (DateTime.Now - last).TotalSeconds > 45)
                Note(new ClassEvent { Kind = "parole", Id = v.Id, Name = v.Name, Color = v.Color, Text = "a pris la parole" });
            spoke[v.Id] = DateTime.Now;
        }

        void HandsChanged()
        {
            foreach (Card c in cards.ToList())
            {
                if (c.Kind == "main" && !hands.Any(x => x.Id == c.Id)) Remove(c);
                else if (c.Kind == "mains") { if (hands.Count == 0) Remove(c); else FillCard(c); }
            }
            if (panel != null) FillPanel();
            Draw();
        }

        void Lower(ClassUser u)
        {
            if (demo) { hands.Remove(u); HandsChanged(); }
            else if (source != null) source.Send("t=baisser&id=" + Uri.EscapeDataString(u.Id));
        }

        // ---------------------------------------------------------------- bulles qui s'ouvrent
        void Show(ClassEvent e)
        {
            EnsureWindow();
            if (e.Kind == "main") fresh[e.Id] = DateTime.Now;
            if (panel != null) return;                       // l'historique est ouvert : tout s'y ajoute déjà
            if (e.Kind == "message") unread++;
            string group = e.Kind == "main" ? "mains" : (e.Kind == "message" ? "messages" : null);
            Card g = group == null ? null : cards.FirstOrDefault(c => c.Kind == group);
            List<Card> singles = cards.Where(c => c.Kind == e.Kind && c.Id != e.Id).ToList();
            foreach (Card c in cards.Where(c => c.Kind == e.Kind && c.Id == e.Id).ToList()) Remove(c);
            bool many = group == "mains" ? hands.Count >= GroupFrom : group != null && singles.Count + 1 >= GroupFrom;
            bool isNew = g == null;
            if (isNew)
            {
                g = new Card();
                g.Kind = many ? group : e.Kind;
                g.Id = many ? "" : e.Id;
                if (many) foreach (Card c in singles) { g.Events.AddRange(c.Events); Remove(c); }
                Hoverable(g);
                cards.Add(g);
                stack.Children.Add(g.View);
            }
            g.Events.Add(e);
            if (e.Kind == "message") fresh[e.Id] = DateTime.Now;
            g.End = DateTime.Now.AddSeconds(g.Kind == group ? 15 : (e.Kind == "main" ? 10 : Math.Min(14, 7 + e.Text.Length / 25.0)));
            FillCard(g);
            Draw();
            if (isNew) Appear(g.View);
        }

        void Remove(Card c)
        {
            cards.Remove(c);
            if (stack != null) stack.Children.Remove(c.View);
        }

        static void Appear(FrameworkElement view)
        {
            TranslateTransform tr = new TranslateTransform(0, -14);
            view.RenderTransform = tr;
            DoubleAnimation move = new DoubleAnimation(-14, 0, TimeSpan.FromMilliseconds(220));
            move.EasingFunction = new QuadraticEase();
            tr.BeginAnimation(TranslateTransform.YProperty, move);
            view.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }

        /// <summary>La bulle se rétracte vers la pastille.</summary>
        void Retract(Card c)
        {
            cards.Remove(c);
            Grid v = c.View;
            v.IsHitTestVisible = false;
            ScaleTransform sc = new ScaleTransform(1, 1);
            v.LayoutTransform = sc;
            Duration d = new Duration(TimeSpan.FromMilliseconds(200));
            DoubleAnimation fade = new DoubleAnimation(1, 0, d);
            fade.Completed += delegate { if (stack != null) stack.Children.Remove(v); };
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0, d));
            v.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        void Tick()
        {
            DateTime now = DateTime.Now;
            bool changed = false;
            foreach (Card c in cards.Where(c => !c.Hover && c.End < now).ToList()) { Retract(c); changed = true; }
            changed |= voices.RemoveAll(v => v.Seen != DateTime.MaxValue && (now - v.Seen).TotalSeconds > 2.5) > 0;
            if (demo && panel == null && now > demoEnd) { journal.Clear(); Retire(); return; }
            if (changed) Draw();
            else if (win != null && win.IsVisible) Native.BringTop(win.Hwnd);
        }

        /// <summary>Exemple, depuis l'aide de Foad Pen.</summary>
        public void Demo()
        {
            if (active && !demo) return;                     // une vraie classe est affichée
            Retire();
            journal.Clear();
            demo = active = true;
            demoEnd = DateTime.Now.AddSeconds(40);
            string[][] who = { new[] { "ex1", "KOUAMÉ Awa", "#7B1FA2" }, new[] { "ex2", "TRAORÉ Issa", "#AD1457" }, new[] { "ex3", "N'GUESSAN Kouadio", "#4527A0" }, new[] { "ex4", "KONÉ Fatou", "#00695C" } };
            foreach (string[] w in who) hands.Add(new ClassUser { Id = w[0], Name = w[1], Color = w[2] });
            ClassUser v = new ClassUser { Id = "ex5", Name = "YAO Serge", Color = "#0277BD", Seen = DateTime.Now.AddSeconds(12) };
            voices.Add(v);
            Note(new ClassEvent { Kind = "parole", Id = v.Id, Name = v.Name, Color = v.Color, Text = "a pris la parole" });
            foreach (string[] w in who) { ClassEvent e = new ClassEvent { Kind = "main", Id = w[0], Name = w[1], Color = w[2], Text = "a levé la main" }; Note(e); Show(e); }
            string[][] says = { new[] { "KONÉ Fatou", "#00695C", "Bonjour Monsieur" }, new[] { "YAO Serge", "#0277BD", "Pouvez-vous reprendre la deuxième formule ?" }, new[] { "KOUAMÉ Awa", "#7B1FA2", "On vous entend très bien." } };
            for (int i = 0; i < says.Length; i++)
            {
                ClassEvent e = new ClassEvent { Kind = "message", Id = "exm" + i, Name = says[i][0], Color = says[i][1], Text = says[i][2] };
                Note(e);
                Show(e);
            }
        }

        // ---------------------------------------------------------------- fenêtre et pastille
        static string PositionFile { get { return System.IO.Path.Combine(Paths.Data, "bulle-classe.txt"); } }

        void EnsureWindow()
        {
            if (win != null) return;
            win = new FloatWindow(true);
            win.Title = ClassProcess.WindowTitle;
            win.SizeToContent = SizeToContent.Height;
            win.Width = Wide + 24;
            win.UseLayoutRounding = true;
            win.SourceInitialized += delegate
            {
                // Windows 10 (2004) et 11 : les étudiants ne voient pas la bulle pendant un partage d'écran
                // (réglage classe_visible_partage = 1 pour la montrer, par exemple dans un tutoriel vidéo)
                if (Settings.Get("classe_visible_partage", "0") == "1") return;
                try { SetWindowDisplayAffinity(new System.Windows.Interop.WindowInteropHelper(win).Handle, 0x11); }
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

        double Clamp(double left)
        {
            double min = SystemParameters.VirtualScreenLeft - 100, max = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - win.Width + 100;
            return Math.Max(min, Math.Min(left, max));
        }

        void Draw()
        {
            if (!active && cards.Count == 0 && panel == null)
            {
                tick.Stop();
                pillsKey = "";
                if (pills != null) pills.Children.Clear();
                if (win != null && win.IsVisible) win.Hide();
                return;
            }
            EnsureWindow();
            string key = "u" + unread + (panel != null ? "p" : "") + string.Join("|", hands.Select(h => h.Id + h.Name)) + "#" + string.Join("|", voices.Select(v => v.Id + v.Name));
            if (key != pillsKey)
            {
                pillsKey = key;
                pills.Children.Clear();
                pills.Children.Add(MainPill());
                foreach (ClassUser v in voices.Take(2)) pills.Children.Add(VoicePill(v));
            }
            if (!win.IsVisible)
            {
                double left = (SystemParameters.PrimaryScreenWidth - win.Width) / 2, saved;
                try
                {
                    if (File.Exists(PositionFile) && double.TryParse(File.ReadAllText(PositionFile), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out saved)) left = saved;
                }
                catch (Exception) { }
                win.Left = Clamp(left);
                win.Top = 6;
                win.Show();
            }
            tick.Start();
            Native.BringTop(win.Hwnd);
        }

        static Border PillShell(Brush bg, UIElement content)
        {
            Border b = new Border();
            b.Background = bg;
            b.CornerRadius = new CornerRadius(15);
            b.Height = 30;
            b.Padding = new Thickness(4, 0, 4, 0);
            b.Margin = new Thickness(4, 6, 4, 4);
            b.Child = content;
            b.Effect = Shadow(8, 0.3);
            return b;
        }

        static TextBlock PillText(string text, double max)
        {
            TextBlock t = Ui.Text(text, 13.5, Brushes.White, true);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.MaxWidth = max;
            return t;
        }

        /// <summary>La bulle rétractée : un rond, puis les mains levées et les messages non lus.</summary>
        Border MainPill()
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            Border dot = Dot("users", Blue, 22);
            dot.Margin = new Thickness(0);
            sp.Children.Add(dot);
            if (hands.Count > 0)
            {
                FrameworkElement ic = Ui.Icon("hand", 15, Brushes.White);
                ic.Margin = new Thickness(9, 0, 5, 0);
                sp.Children.Add(ic);
                sp.Children.Add(PillText(hands[0].Name + (hands.Count > 1 ? "  +" + (hands.Count - 1) : ""), 200));
            }
            if (unread > 0)
            {
                StackPanel n = new StackPanel();
                n.Orientation = Orientation.Horizontal;
                FrameworkElement ic = Ui.Icon("chat", 12, Brushes.White);
                ic.Margin = new Thickness(0, 0, 4, 0);
                n.Children.Add(ic);
                TextBlock tx = PillText(unread > 99 ? "99+" : unread.ToString(), 40);
                tx.FontSize = 12;
                n.Children.Add(tx);
                Border badge = new Border();
                badge.Background = Red;
                badge.CornerRadius = new CornerRadius(10);
                badge.Height = 20;
                badge.Padding = new Thickness(7, 0, 7, 0);
                badge.Margin = new Thickness(9, 0, 0, 0);
                badge.Child = n;
                sp.Children.Add(badge);
            }
            FrameworkElement chev = Ui.Icon(panel != null ? "up" : "down", 12, Pale);
            chev.Margin = new Thickness(8, 0, 6, 0);
            sp.Children.Add(chev);
            Border b = PillShell(Dark, sp);
            b.Cursor = Cursors.Hand;
            b.ToolTip = (panel != null ? "Refermer" : "Voir qui est intervenu") + " (glisser pour déplacer)";
            Draggable(b, TogglePanel);
            return b;
        }

        Border VoicePill(ClassUser v)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.Children.Add(Dot("mic", Teal, 22));
            sp.Children.Add(PillText(v.Name, 190));
            Border b = PillShell(UserBrush(v.Color), sp);
            b.Padding = new Thickness(4, 0, 13, 0);
            b.ToolTip = v.Name + " parle";
            return b;
        }

        /// <summary>Un toucher ouvre, un glissement déplace la bulle le long du haut de l'écran.</summary>
        void Draggable(Border b, Action click)
        {
            bool down = false, moved = false;
            Native.POINT from = new Native.POINT();
            double left = 0;
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                down = true; moved = false;
                Native.GetCursorPos(out from);
                left = win.Left;
                b.CaptureMouse();
                e.Handled = true;
            };
            b.MouseMove += delegate
            {
                if (!down) return;
                Native.POINT p;
                Native.GetCursorPos(out p);
                double dx = win.ToDip(new Point(p.X, 0)).X - win.ToDip(new Point(from.X, 0)).X;
                if (!moved && Math.Abs(dx) < 6) return;
                moved = true;
                win.Left = Clamp(left + dx);
            };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!down) return;
                down = false;
                b.ReleaseMouseCapture();
                e.Handled = true;
                if (!moved) { click(); return; }
                try { File.WriteAllText(PositionFile, win.Left.ToString(System.Globalization.CultureInfo.InvariantCulture)); } catch (Exception) { }
            };
            b.LostMouseCapture += delegate { down = false; };
        }

        // ---------------------------------------------------------------- historique
        void TogglePanel()
        {
            if (panel != null) { stack.Children.Remove(panel); panel = null; Draw(); return; }
            cards.Clear();
            stack.Children.Clear();
            unread = 0;
            filter = "";
            panelScroll = null;
            panel = new Grid();
            FillPanel();
            stack.Children.Add(panel);
            Draw();
            Appear(panel);
        }

        void FillPanel()
        {
            double offset = panelScroll != null ? panelScroll.VerticalOffset : 0;
            StackPanel list = new StackPanel();
            if (hands.Count > 0 && (filter == "" || filter == "main"))
            {
                list.Children.Add(Section(hands.Count + (hands.Count > 1 ? " mains levées en ce moment" : " main levée en ce moment")));
                AddHands(list);
            }
            List<ClassEvent> l = journal.Where(e => filter == "" || e.Kind == filter).ToList();
            if (l.Count > 0) list.Children.Add(Section("Depuis le début"));
            foreach (ClassEvent e in l) list.Children.Add(EventRow(e, true));
            if (list.Children.Count == 0)
            {
                TextBlock none = Ui.Text(filter == "" ? "Rien pour le moment. Les mains levées, les prises de parole et les messages s'afficheront ici." : "Rien pour le moment.", 13, Gray, false);
                none.TextWrapping = TextWrapping.Wrap;
                none.Margin = new Thickness(8, 10, 8, 12);
                list.Children.Add(none);
            }

            StackPanel tabs = new StackPanel();
            tabs.Orientation = Orientation.Horizontal;
            tabs.Margin = new Thickness(6, 2, 0, 6);
            foreach (string[] f in new[] { new[] { "", "Tout" }, new[] { "main", "Mains" }, new[] { "parole", "Paroles" }, new[] { "message", "Messages" } })
            {
                string id = f[0];
                bool on = filter == id;
                Border tab = new Border();
                tab.CornerRadius = new CornerRadius(13);
                tab.Padding = new Thickness(11, 4, 11, 5);
                tab.Margin = new Thickness(0, 0, 4, 0);
                tab.Background = on ? Blue : Off;
                tab.Cursor = Cursors.Hand;
                tab.Child = Ui.Text(f[1], 12.5, on ? Brushes.White : Gray, true);
                Ui.OnClick(tab, delegate { filter = id; panelScroll = null; FillPanel(); });
                tabs.Children.Add(tab);
            }
            ScrollViewer sv = Scroller(list, Math.Max(180, Math.Min(420, SystemParameters.PrimaryScreenHeight * 0.55)));
            StackPanel body = new StackPanel();
            body.Children.Add(Head("users", className.Length > 0 ? className : "Classe virtuelle", TogglePanel));
            body.Children.Add(tabs);
            body.Children.Add(sv);
            panel.Children.Clear();
            Shell(panel, body, new Thickness(6, 7, 8, 8));
            panelScroll = sv;
            if (offset > 0) sv.ScrollToVerticalOffset(offset);
        }

        static TextBlock Section(string text)
        {
            TextBlock t = Ui.Text(text, 12, Gray, true);
            t.Margin = new Thickness(8, 6, 0, 3);
            return t;
        }

        // ---------------------------------------------------------------- contenu des bulles
        void FillCard(Card c)
        {
            c.View.Children.Clear();
            if (c.Kind == "mains" || c.Kind == "messages")
            {
                StackPanel rows = new StackPanel();
                FrameworkElement last = null;
                if (c.Kind == "mains") last = AddHands(rows);
                else foreach (ClassEvent e in c.Events.Skip(Math.Max(0, c.Events.Count - 50))) { last = EventRow(e, false); rows.Children.Add(last); }
                ScrollViewer sv = Scroller(rows, 247);
                int n = c.Kind == "mains" ? hands.Count : c.Events.Count;
                string title = c.Kind == "mains" ? n + (n > 1 ? " mains levées" : " main levée") : n + " nouveaux messages";
                StackPanel body = new StackPanel();
                body.Children.Add(Head(c.Kind == "mains" ? "hand" : "chat", title, delegate { Retract(c); Draw(); }));
                body.Children.Add(sv);
                Shell(c.View, body, new Thickness(6, 7, 8, 8));
                if (last != null) sv.Loaded += delegate { last.BringIntoView(); };
                return;
            }

            ClassEvent a = c.Events[c.Events.Count - 1];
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
            Border round = Avatar(a.Name, a.Color, 36);
            round.HorizontalAlignment = HorizontalAlignment.Left;
            round.VerticalAlignment = VerticalAlignment.Top;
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
                    ClassUser u = hands.FirstOrDefault(h => h.Id == a.Id);
                    Remove(c);
                    if (u != null) Lower(u);
                    Draw();
                });
                low.Margin = new Thickness(10, 0, 0, 0);
                Grid.SetColumn(low, 2);
                g.Children.Add(low);
            }
            Border x = CloseButton(delegate { Retract(c); Draw(); });
            Grid.SetColumn(x, 3);
            g.Children.Add(x);
            Shell(c.View, g, new Thickness(12, 9, 8, 9));
        }

        /// <summary>Mains levées, numérotées par ordre d'arrivée. Renvoie la dernière ligne toute récente.</summary>
        FrameworkElement AddHands(StackPanel rows)
        {
            FrameworkElement last = null;
            for (int i = 0; i < hands.Count; i++)
            {
                ClassUser u = hands[i];
                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock no = Ui.Text((i + 1).ToString(), 12.5, Gray, false);
                no.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(no);
                Border av = Avatar(u.Name, u.Color, 26);
                av.Margin = new Thickness(0, 0, 9, 0);
                Grid.SetColumn(av, 1);
                row.Children.Add(av);
                TextBlock name = Ui.Text(u.Name, 13.5, Dark, true);
                name.VerticalAlignment = VerticalAlignment.Center;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.ToolTip = u.Name;
                Grid.SetColumn(name, 2);
                row.Children.Add(name);
                Border low = LowerButton(u.Name, delegate { Lower(u); });
                low.Padding = new Thickness(10, 3, 10, 4);
                Grid.SetColumn(low, 3);
                row.Children.Add(low);
                bool recent = Recent(u.Id);
                Border line = Line(row, recent);
                line.Height = 38;
                rows.Children.Add(line);
                if (recent) last = line;
            }
            return last;
        }

        FrameworkElement EventRow(ClassEvent e, bool history)
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Border av = Avatar(e.Name, e.Color, 26);
            av.Margin = new Thickness(0, 1, 9, 0);
            av.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(av);
            StackPanel tx = new StackPanel();
            TextBlock name = Ui.Text(e.Name, 13, Dark, true);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            tx.Children.Add(name);
            TextBlock t = Ui.Text(e.Text, 13, Gray, false);
            t.TextWrapping = TextWrapping.Wrap;
            t.LineHeight = 17;
            tx.Children.Add(t);
            Grid.SetColumn(tx, 1);
            row.Children.Add(tx);
            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Top;
            right.Margin = new Thickness(8, 2, 0, 0);
            if (history)
            {
                FrameworkElement ic = Ui.Icon(e.Kind == "main" ? "hand" : (e.Kind == "parole" ? "mic" : "chat"), 13, e.Kind == "main" ? Blue : Teal);
                ic.Margin = new Thickness(0, 0, 5, 0);
                right.Children.Add(ic);
            }
            right.Children.Add(Ui.Text(e.Time.ToString("HH:mm").Replace(':', 'h'), 12, Gray, false));
            Grid.SetColumn(right, 2);
            row.Children.Add(right);
            Border line = Line(row, !history && Recent(e.Id));
            line.Padding = new Thickness(8, 5, 6, 6);
            return line;
        }

        bool Recent(string id)
        {
            DateTime when;
            return fresh.TryGetValue(id, out when) && (DateTime.Now - when).TotalSeconds < 10;
        }

        static Border Line(UIElement content, bool recent)
        {
            Border line = new Border();
            line.CornerRadius = new CornerRadius(5);
            line.Padding = new Thickness(8, 0, 6, 0);
            line.Background = recent ? Fresh : Brushes.Transparent;
            line.Child = content;
            return line;
        }

        static ScrollViewer Scroller(UIElement content, double max)
        {
            ScrollViewer sv = new ScrollViewer();
            sv.MaxHeight = max;
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.PanningMode = PanningMode.VerticalOnly;
            sv.Content = content;
            return sv;
        }

        static Grid Head(string icon, string text, Action close)
        {
            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Margin = new Thickness(8, 0, 0, 4);
            head.Children.Add(Dot(icon, icon == "chat" ? Teal : Blue, 26));
            TextBlock title = Ui.Text(text, 14.5, Dark, true);
            title.VerticalAlignment = VerticalAlignment.Center;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(title, 1);
            head.Children.Add(title);
            Border x = CloseButton(close);
            Grid.SetColumn(x, 2);
            head.Children.Add(x);
            return head;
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

        static Border Avatar(string name, string color, double size)
        {
            Border av = new Border();
            av.Width = size;
            av.Height = size;
            av.CornerRadius = new CornerRadius(size / 2);
            av.Background = UserBrush(color);
            TextBlock ini = Ui.Text(Initials(name), size > 30 ? 13.5 : 10.5, Brushes.White, true);
            ini.HorizontalAlignment = HorizontalAlignment.Center;
            ini.VerticalAlignment = VerticalAlignment.Center;
            av.Child = ini;
            return av;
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

        /// <summary>Tant que la souris est dessus, la bulle ne se rétracte pas.</summary>
        static void Hoverable(Card c)
        {
            c.View.MouseEnter += delegate(object s, MouseEventArgs a) { if (a.StylusDevice == null) c.Hover = true; };
            c.View.MouseLeave += delegate { c.Hover = false; DateTime min = DateTime.Now.AddSeconds(3); if (c.End < min) c.End = min; };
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

        static Border CloseButton(Action close)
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
            Ui.OnClick(x, close);
            return x;
        }
    }
}
