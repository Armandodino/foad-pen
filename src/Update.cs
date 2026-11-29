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
//  Si la version publiée est plus récente, la barre d'outils le signale.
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

        /// <summary>Vérification discrète 30 s après le démarrage, puis toutes les 6 heures.</summary>
        public static void StartAutomaticChecks(Overlay ov)
        {
            if (!Configured) return;
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(30);
            timer.Tick += delegate
            {
                timer.Interval = TimeSpan.FromHours(6);
                Check(ov, false);
            };
            timer.Start();
        }

        /// <summary>Interroge le manifeste en arrière-plan. manual = afficher aussi « à jour ».</summary>
        public static void Check(Overlay ov, bool manual)
        {
            if (busy) return;
            string url = ManifestUrl;
            if (url.Length == 0)
            {
                if (manual) MessageBox.Show(ov.Bar, "Aucune adresse de mise à jour n'est configurée sur ce poste.", Info.Name);
                return;
            }
            busy = true;
            Dispatcher d = ov.Dispatcher;
            Thread t = new Thread(delegate()
            {
                UpdateInfo info = null;
                string error = null;
                try { info = Fetch(url); }
                catch (Exception ex) { error = ex.Message; Log.Error("Vérification de mise à jour", ex); }
                d.BeginInvoke(new Action(delegate
                {
                    busy = false;
                    if (info != null && info.Version > Current)
                    {
                        Available = info;
                        if (ov.Bar != null) ov.Bar.ShowUpdate(info);
                        if (manual) Propose(ov);
                    }
                    else if (manual)
                    {
                        MessageBox.Show(ov.Bar, error != null
                            ? "Impossible de joindre le serveur de mise à jour.\n\n" + error
                            : "Foad Pen est à jour (version " + Info.Version + ").", Info.Name);
                    }
                }));
            });
            t.IsBackground = true;
            t.Start();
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

        /// <summary>Demande confirmation puis installe la mise à jour disponible.</summary>
        public static void Propose(Overlay ov)
        {
            UpdateInfo info = Available;
            if (info == null || busy) return;
            string msg = "La version " + Short(info.Version) + " de Foad Pen est disponible (version actuelle : " + Info.Version + ").";
            if (!string.IsNullOrEmpty(info.Notes)) msg += "\n\n" + info.Notes.Replace("\\n", "\n");
            msg += "\n\nInstaller maintenant ? Foad Pen se fermera quelques secondes puis se relancera. Vos cours, captures et réglages sont conservés.";
            if (MessageBox.Show(ov.Bar, msg, "Mise à jour de " + Info.Name, MessageBoxButton.YesNo, MessageBoxImage.Information) != MessageBoxResult.Yes) return;
            Download(ov, info);
        }

        static string Short(Version v) { return v.Build > 0 ? v.ToString(3) : v.ToString(2); }

        static void Download(Overlay ov, UpdateInfo info)
        {
            busy = true;
            if (ov.Bar != null) ov.Bar.Flash("Téléchargement de la mise à jour…");
            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FoadPen_Setup_" + Short(info.Version) + ".exe");
            Dispatcher d = ov.Dispatcher;
            Thread t = new Thread(delegate()
            {
                string error = null;
                try
                {
                    EnableTls();
                    using (WebClient wc = new WebClient())
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "FoadPen/" + Info.Version;
                        wc.DownloadFile(info.Url, file);
                    }
                    if (!string.IsNullOrEmpty(info.Sha256))
                    {
                        string got = Sha256(file);
                        if (!got.Equals(info.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            File.Delete(file);
                            throw new InvalidDataException("le fichier téléchargé est altéré (empreinte différente)");
                        }
                    }
                }
                catch (Exception ex) { error = ex.Message; Log.Error("Téléchargement de mise à jour", ex); }
                d.BeginInvoke(new Action(delegate
                {
                    busy = false;
                    if (error != null)
                    {
                        MessageBox.Show(ov.Bar, "La mise à jour n'a pas pu être téléchargée.\n\n" + error, Info.Name);
                        return;
                    }
                    try
                    {
                        Process.Start(file, "/S /relancer");
                        ov.Quit();
                    }
                    catch (Exception ex)
                    {
                        Log.Error("Lancement de la mise à jour", ex);
                        MessageBox.Show(ov.Bar, "La mise à jour n'a pas pu démarrer.\n\n" + ex.Message, Info.Name);
                    }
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
}
