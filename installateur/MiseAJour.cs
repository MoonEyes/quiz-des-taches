using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace QuizDesTaches
{
    static class MiseAJour
    {
        const string Api = "https://api.github.com/repos/MoonEyes/quiz-des-taches/releases/latest";
        const string Page = "https://github.com/MoonEyes/quiz-des-taches/releases/tag/";
        const string NomInstallateur = "Installer-Quiz-des-taches.exe";
        const int TailleMax = 128 * 1024;
        const int DelaiMs = 4000;

        static Version VersionStable(string tag)
        {
            Version version;
            if (tag == null || tag.Length > 40 ||
                !Regex.IsMatch(tag, @"\Av?(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z"))
                return null;
            return Version.TryParse(tag.TrimStart('v'), out version) ? version : null;
        }

        public static string PageOfficielle(string tag)
        {
            return VersionStable(tag) == null ? null : Page + tag;
        }

        // L'API est l'unique source de métadonnées ; aucune URL renvoyée par la réponse n'est utilisée.
        public static string TagDisponible(string json, string versionLocale)
        {
            var locale = VersionStable(versionLocale);
            if (locale == null || String.IsNullOrEmpty(json) || json.Length > TailleMax) return null;
            try
            {
                var lecteur = new JavaScriptSerializer { MaxJsonLength = TailleMax, RecursionLimit = 16 };
                var release = lecteur.DeserializeObject(json) as Dictionary<string, object>;
                object tagBrut, draft, prerelease, assets;
                if (release == null || !release.TryGetValue("tag_name", out tagBrut) ||
                    !release.TryGetValue("draft", out draft) || !(draft is bool) || (bool)draft ||
                    !release.TryGetValue("prerelease", out prerelease) || !(prerelease is bool) || (bool)prerelease ||
                    !release.TryGetValue("assets", out assets)) return null;

                string tag = tagBrut as string;
                var distante = VersionStable(tag);
                var liste = assets as IEnumerable;
                if (distante == null || distante.CompareTo(locale) <= 0 || liste == null) return null;
                foreach (var element in liste)
                {
                    var fichier = element as Dictionary<string, object>;
                    object nom, etat;
                    if (fichier != null && fichier.TryGetValue("name", out nom) &&
                        NomInstallateur.Equals(nom) && fichier.TryGetValue("state", out etat) &&
                        "uploaded".Equals(etat)) return tag;
                }
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return null;
        }

        public static string Chercher(string versionLocale)
        {
            // Le csc .NET 4 ne connaît pas le nom de l'énumération TLS 1.2.
            // Les anciens Framework n'activent pas automatiquement cette version nécessaire à GitHub.
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            var requete = (HttpWebRequest)WebRequest.Create(Api);
            requete.AllowAutoRedirect = false;
            requete.UseDefaultCredentials = false;
            requete.UserAgent = "Quiz-des-taches-installer";
            requete.Accept = "application/vnd.github+json";
            requete.Timeout = DelaiMs;
            requete.ReadWriteTimeout = DelaiMs;
            var chrono = Stopwatch.StartNew();
            using (var reponse = (HttpWebResponse)requete.GetResponse())
            {
                if (reponse.StatusCode != HttpStatusCode.OK || reponse.ContentLength > TailleMax) return null;
                using (var flux = reponse.GetResponseStream())
                using (var buffer = new MemoryStream())
                {
                    var bloc = new byte[4096];
                    if (flux == null) return null;
                    while (true)
                    {
                        if (chrono.ElapsedMilliseconds > DelaiMs) return null;
                        int lus = flux.Read(bloc, 0, bloc.Length);
                        if (chrono.ElapsedMilliseconds > DelaiMs || buffer.Length + lus > TailleMax) return null;
                        if (lus == 0) break;
                        buffer.Write(bloc, 0, lus);
                    }
                    return TagDisponible(Encoding.UTF8.GetString(buffer.ToArray()), versionLocale);
                }
            }
        }
    }
}
