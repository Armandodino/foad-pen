// =====================================================================
//  Foad Pen : mises à jour automatiques
//
//  L'application lit un petit fichier « manifeste » publié en ligne par la
//  FOAD (adresse dans miseajour.url, installé à côté de FoadPen.exe) :
//
//      version=2.3
//      url=https://exemple/FoadPen_Setup_2.3.exe
//      sha256=<empreinte SHA-256 du programme d'installation>
//      notes=Ce qui change dans cette version
//
//  Si la version publiée est plus récente, une annonce apparaît en bas à
//  droite de l'écran, même quand Foad Pen est fermé (c'est alors la bulle de
//  la classe virtuelle, toujours lancée, qui la montre).
//  Un clic télécharge l'installation, vérifie son empreinte, puis la lance
//  en mode silencieux : elle remplace l'ancienne version sans désinstaller
//  et relance Foad Pen. Cours, captures et réglages sont conservés.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace FoadPen
{
    public class UpdateInfo
    {
        public Version Version;
        public string Url, Sha256, Notes;
    }

    public static class Updater
    {
        public static UpdateInfo Available;
        static bool busy;
        static DispatcherTimer timer;
        static UpdateWindow window;
        static DateTime notBefore = DateTime.MinValue;           // « Plus tard » : on n'insiste pas avant

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder name, int max);

        /// <summary>Adresse du manifeste : fichier miseajour.url à côté de l'exécutable, sinon réglage.</summary>
        public static string ManifestUrl
        {
            get
            {
                try
                {
                    string f = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "miseajour.url");
                    if (File.Exists(f))
                        foreach (string line in File.ReadAllLines(f))
                        {
                            string l = line.Trim();
                            if (l.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return l;
                        }
                }
                catch (Exception ex) { Log.Error("Adresse de mise à jour", ex); }
                string s = Settings.Get("url_mise_a_jour", "");
                return s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? s : "";
            }
        }

        public static bool Configured { get { return ManifestUrl.Length > 0; } }

        public static Version Current
        {
            get { return Assembly.GetExecutingAssembly().GetName().Version; }
        }

        /// <summary>
        /// Vérification 10 s après le démarrage, puis tous les quarts d'heure (toutes les minutes tant qu'Internet ne répond pas).
        /// ov = null : appel du programme de la bulle, qui se tait quand Foad Pen est ouvert et s'en charge lui-même.
        /// </summary>
        public static void StartAutomaticChecks(Overlay ov)
        {
            if (!Configured) return;
            Dispatcher d = Dispatcher.CurrentDispatcher;
            DateTime next = DateTime.Now.AddSeconds(10);
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(5);
            timer.Tick += delegate
            {
                if (DateTime.Now >= next && !busy)
                {
                    next = DateTime.Now.AddMinutes(15);
                    Look(d, delegate(UpdateInfo info, string error)
                    {
                        if (error != null) next = DateTime.Now.AddMinutes(1);
                        else if (info != null && ov != null && ov.Bar != null) ov.Bar.ShowUpdate(info);
                    });
                }
                if (ov == null && window != null && !busy && Program.MainRunning) window.Close();   // Foad Pen vient de s'ouvrir, il prend le relais
                if (Available != null && window == null && !busy && DateTime.Now >= notBefore && (ov != null || !Program.MainRunning) && !Teaching) Propose(ov);
            };
            timer.Start();
        }

        /// <summary>Une classe virtuelle est ouverte ou un diaporama PowerPoint est affiché : l'annonce attend la fin.</summary>
        static bool Teaching
        {
            get
            {
                if (ClassProcess.Connected) return true;
                foreach (Window w in Application.Current.Windows) if (w is NewsWindow && w.IsVisible) return true;   // une seule annonce à la fois
                StringBuilder name = new StringBuilder(64);
                GetClassName(GetForegroundWindow(), name, 64);
                return name.ToString() == "screenClass";
            }
        }

        /// <summary>Interroge le manifeste en arrière-plan ; info = null si Foad Pen est à jour.</summary>
        static void Look(Dispatcher d, Action<UpdateInfo, string> done)
        {
            string url = ManifestUrl;
            busy = true;
            Thread t = new Thread(delegate()
            {
                UpdateInfo info = null;
                string error = null;
                try { info = Fetch(url); }
                catch (Exception ex) { error = ex.Message; }
                d.BeginInvoke(new Action(delegate
                {
                    busy = false;
                    if (info != null && info.Version > Current) Available = info; else info = null;
                    done(info, error);
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        /// <summary>Bouton « Rechercher une mise à jour ».</summary>
        public static void CheckNow(Overlay ov)
        {
            if (busy) return;
            if (!Configured)
            {
                MessageBox.Show(ov.Bar, "Aucune adresse de mise à jour n'est configurée sur ce poste.", Info.Name);
                return;
            }
            Look(ov.Dispatcher, delegate(UpdateInfo info, string error)
            {
                if (info != null)
                {
                    if (ov.Bar != null) ov.Bar.ShowUpdate(info);
                    Propose(ov);
                }
                else MessageBox.Show(ov.Bar, error != null
                    ? "Impossible de joindre le serveur de mise à jour.\n\n" + error
                    : "Foad Pen est à jour (version " + Info.Version + ").", Info.Name);
            });
        }

        static void EnableTls()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch (Exception) { }   // TLS 1.2
        }

        static UpdateInfo Fetch(string url)
        {
            EnableTls();
            string text;
            using (WebClient wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers[HttpRequestHeader.UserAgent] = "FoadPen/" + Info.Version;
                wc.Headers[HttpRequestHeader.CacheControl] = "no-cache";
                text = wc.DownloadString(url);
            }
            Dictionary<string, string> kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq > 0 && !line.StartsWith("#")) kv[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            UpdateInfo info = new UpdateInfo();
            string v;
            if (!kv.TryGetValue("version", out v)) throw new InvalidDataException("manifeste sans version");
            info.Version = new Version(v.Split('.').Length == 2 ? v + ".0.0" : (v.Split('.').Length == 3 ? v + ".0" : v));
            if (!kv.TryGetValue("url", out info.Url) || !info.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("adresse de téléchargement absente ou non sécurisée");
            kv.TryGetValue("sha256", out info.Sha256);
            kv.TryGetValue("notes", out info.Notes);
            return info;
        }

        /// <summary>Annonce en bas à droite de l'écran : un clic installe la mise à jour.</summary>
        public static void Propose(Overlay ov)
        {
            if (Available == null || busy) return;
            if (window != null) { window.Activate(); return; }
            window = new UpdateWindow(ov, Available);
            window.Closed += delegate { window = null; notBefore = DateTime.Now.AddHours(3); };
            window.Show();
        }

        public static string Short(Version v) { return v.Build > 0 ? v.ToString(3) : v.ToString(2); }

        /// <summary>Télécharge, vérifie l'empreinte, puis lance l'installation silencieuse. failed est appelé en cas d'échec.</summary>
        public static void Install(Overlay ov, UpdateInfo info, Action<int> progress, Action<string> failed)
        {
            if (busy) return;
            busy = true;
            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FoadPen_Setup_" + Short(info.Version) + ".exe");
            Dispatcher d = Dispatcher.CurrentDispatcher;
            Thread t = new Thread(delegate()
            {
                string error = null;
                try
                {
                    EnableTls();
                    HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(info.Url);
                    rq.UserAgent = "FoadPen/" + Info.Version;
                    rq.Timeout = 30000;
                    rq.ReadWriteTimeout = 30000;
                    using (WebResponse rs = rq.GetResponse())
                    using (Stream from = rs.GetResponseStream())
                    using (FileStream to = File.Create(file))
                    {
                        byte[] buffer = new byte[32768];
                        long done = 0, total = rs.ContentLength;
                        int n, last = -1;
                        while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            to.Write(buffer, 0, n);
                            done += n;
                            int pc = total > 0 ? (int)(done * 100 / total) : 0;
                            if (pc != last) { last = pc; d.BeginInvoke(new Action(delegate { progress(pc); })); }
                        }
                    }
                    if (!string.IsNullOrEmpty(info.Sha256) && !Sha256(file).Equals(info.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(file);
                        throw new InvalidDataException("le fichier téléchargé est altéré (empreinte différente)");
                    }
                }
                catch (Exception ex) { error = ex.Message; Log.Error("Téléchargement de mise à jour", ex); }
                d.BeginInvoke(new Action(delegate
                {
                    busy = false;
                    if (error == null)
                    {
                        try
                        {
                            // Foad Pen était fermé : seule la bulle est relancée, la barre d'outils ne s'ouvre pas toute seule
                            Process.Start(file, ov != null || Program.MainRunning ? "/S /relancer" : "/S");
                            if (ov != null) ov.Quit();
                            return;                             // l'installateur ferme lui-même le programme de la bulle
                        }
                        catch (Exception ex) { error = ex.Message; Log.Error("Lancement de la mise à jour", ex); }
                    }
                    failed(error);
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        public static string Sha256(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(file))
            {
                byte[] h = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder();
                foreach (byte b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    /// <summary>L'annonce « Mise à jour disponible », en bas à droite de l'écran.</summary>
    public class UpdateWindow : CardWindow
    {
        public UpdateWindow(Overlay ov, UpdateInfo info) : base(400, 0)
        {
            Title = "Mise à jour de Foad Pen";
            ShowActivated = false;                               // ne prend pas le clavier au logiciel en cours
            if (ov != null && ov.Bar != null) Owner = ov.Bar;
            StackPanel s = new StackPanel();
            s.Margin = new Thickness(22, 20, 22, 18);
            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            head.Margin = new Thickness(0, 0, 30, 12);
            Border tile = Theme.IconTile("update", 42);
            tile.Margin = new Thickness(0, 0, 13, 0);
            head.Children.Add(tile);
            StackPanel ht = new StackPanel();
            ht.VerticalAlignment = VerticalAlignment.Center;
            ht.Children.Add(Ui.Text("Mise à jour disponible", 18, Theme.Ink, true));
            ht.Children.Add(Ui.Text("Foad Pen " + Updater.Short(info.Version) + " (vous avez la " + Info.Version + ")", 12.5, Theme.Muted, false));
            head.Children.Add(ht);
            s.Children.Add(head);
            MakeDraggable(head);
            if (!string.IsNullOrEmpty(info.Notes)) s.Children.Add(Theme.Para(info.Notes.Replace("\\n", "\n")));
            TextBlock state = Ui.Text("Cela prend quelques secondes. Vos cours, captures et réglages sont conservés.", 12.5, Theme.Muted, false);
            state.TextWrapping = TextWrapping.Wrap;
            s.Children.Add(state);
            FrameworkElement go = null, later = null;
            go = Theme.Primary("Mettre à jour maintenant", "update", delegate
            {
                go.IsEnabled = later.IsEnabled = false;
                go.Opacity = later.Opacity = 0.5;
                state.Foreground = Theme.Muted;
                state.Text = "Téléchargement…";
                Updater.Install(ov, info,
                    delegate(int pc) { state.Text = pc < 100 ? "Téléchargement : " + pc + " %" : "Installation. Foad Pen se relance tout seul."; },
                    delegate(string error)
                    {
                        go.IsEnabled = later.IsEnabled = true;
                        go.Opacity = later.Opacity = 1;
                        state.Foreground = Ui.B("#B42318");
                        state.Text = "La mise à jour n'a pas pu se faire. Vérifiez votre connexion Internet, puis réessayez.\n(" + error + ")";
                    });
            });
            later = Theme.Secondary("Plus tard", null, Close);
            StackPanel foot = Theme.Row(later, go);
            foot.HorizontalAlignment = HorizontalAlignment.Right;
            foot.Margin = new Thickness(0, 16, 0, 0);
            s.Children.Add(foot);
            SetBody(s);
            AddClose();
            PlaceBottomRight(ov);
        }
    }
}
