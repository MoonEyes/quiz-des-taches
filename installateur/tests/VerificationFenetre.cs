using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace QuizDesTaches
{
    static class VerificationFenetre
    {
        static readonly Version VersionLocale = new Version(Programme.VersionDuMod);
        static readonly string TagSuivant = "v" + new Version(VersionLocale.Major, VersionLocale.Minor, checked(VersionLocale.Build + 1)).ToString(3);

        static void Check(bool b, string m) { if (!b) throw new Exception(m); }
        static string Json(string tag)
        {
            return "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"Installer-Quiz-des-taches.exe\",\"state\":\"uploaded\"}]}";
        }

        static void Cas(string nom, Func<string, string> fake, bool attendu)
        {
            int ui = Thread.CurrentThread.ManagedThreadId;
            int fond = ui;
            using (var f = new Fenetre(v => { fond = Thread.CurrentThread.ManagedThreadId; return fake(v); }, () => null))
            {
                f.ShowInTaskbar = false;
                f.Opacity = 0;
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(-32000, -32000);
                f.Show();
                var chrono = Stopwatch.StartNew();
                while (!f.VerificationMiseAJourTerminee && chrono.ElapsedMilliseconds < 5000)
                {
                    Application.DoEvents();
                    Thread.Sleep(10);
                }
                Check(f.VerificationMiseAJourTerminee, nom + ": timeout");
                Check(fond != ui, nom + ": worker non asynchrone");
                var b = f.Controls.OfType<Button>().Single(x => x.Text == "Voir la mise à jour");
                Check(b.Visible == attendu, nom + ": visibilité");
                var indication = f.Controls.OfType<Label>().SingleOrDefault(x => x.Text.StartsWith(TagSuivant + " disponible"));
                Check(attendu ? indication != null && indication.Visible : indication == null, nom + ": indication");
                Check(f.Controls.OfType<Button>().Single(x => x.Text == "Installer").Enabled &&
                    f.Controls.OfType<Button>().Single(x => x.Text == "Désinstaller").Enabled, nom + ": UX bloquée");
                f.Close();
                Console.WriteLine("PASS " + nom);
            }
        }

        [STAThread]
        static int Main()
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Cas("a jour", v => MiseAJour.TagDisponible(Json("v" + Programme.VersionDuMod), v), false);
                Cas("hors ligne", v => { throw new WebException("offline fixture"); }, false);
                Cas("nouvelle", v => MiseAJour.TagDisponible(Json(TagSuivant), v), true);
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                return 1;
            }
        }
    }
}
