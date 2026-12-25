using System.Diagnostics;
using System.IO;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
    // Les trois motifs du refus de #29 : après un lancement, lien au-dessus du jeu, retrait interrompu.
    [Collection("installateur")]
    public class RefusRetraitTests
    {
        static void Ecrire(FauxJeu jeu, string relatif)
        {
            string fichier = jeu.Chemin(relatif);
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, "produit");
        }

        // Noms relevés dans les sources de BepInEx dbc82f0 et Il2CppInterop.
        static readonly string[] Produits = {
            "BepInEx/config/BepInEx.cfg",
            "BepInEx/LogOutput.log",
            "BepInEx/LogOutput.1.log",
            "BepInEx/ErrorLog.log",
            "BepInEx/cache/chainloader_typeloader.dat",
            "BepInEx/interop/Assembly-CSharp.dll",
            "BepInEx/interop/assembly-hash.txt",
            "BepInEx/interop/MethodAddressToToken.db",
            "BepInEx/interop/MethodXrefScanCache.db",
            "BepInEx/unity-libs/UnityEngine.CoreModule.dll",
            "BepInEx/unity-libs/2022.3.44.zip",
        };

        [Fact]
        public void Apres_un_lancement_le_chargeur_est_retire_en_entier()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            foreach (var f in Produits) Ecrire(jeu, f);

            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);

            Assert.Equal(new[] { jeu.Chemin("Among Us.exe") },
                System.IO.Directory.GetFileSystemEntries(jeu.Dossier));
        }

        [Theory]
        [InlineData("BepInEx/config/autre.cfg")]
        [InlineData("BepInEx/LogOutput.perso.log")]
        [InlineData("BepInEx/cache/notes.dat")]
        [InlineData("BepInEx/interop/notes.txt")]
        [InlineData("BepInEx/interop/sous-dossier/a.dll")]
        [InlineData("BepInEx/unity-libs/sauvegarde.zip")]
        public void Un_ajout_parmi_les_produits_garde_le_chargeur(string relatif)
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            foreach (var f in Produits) Ecrire(jeu, f);
            Ecrire(jeu, relatif);

            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);

            Assert.True(jeu.Existe(relatif));
            Assert.True(jeu.Existe("winhttp.dll"));
            foreach (var f in Produits) Assert.True(jeu.Existe(f), f);
        }

        [Fact]
        public void Les_produits_d_un_chargeur_pose_par_un_autre_ne_sont_pas_retires()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            File.WriteAllText(jeu.Chemin("BepInEx/quiz-des-taches.txt"), "bepinex_pose_par_installateur=non");
            foreach (var f in Produits) Ecrire(jeu, f);

            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);

            foreach (var f in Produits) Assert.True(jeu.Existe(f), f);
        }

        // Jonction NTFS sous Windows (sans droit particulier), lien symbolique ailleurs.
        static void Lier(string lien, string cible)
        {
            if (!System.OperatingSystem.IsWindows())
            {
                System.IO.Directory.CreateSymbolicLink(lien, cible);
                return;
            }
            foreach (string chemin in new[] { lien, cible })
                Assert.DoesNotContain(chemin, c => "%!\"&|<>^".Contains(c));
            var lancement = new ProcessStartInfo(Path.Combine(System.Environment.SystemDirectory, "cmd.exe")) {
                UseShellExecute = false, CreateNoWindow = true
            };
            foreach (string arg in new[] { "/d", "/v:off", "/c", "mklink", "/J", lien, cible })
                lancement.ArgumentList.Add(arg);
            using var proc = Process.Start(lancement);
            Assert.True(proc.WaitForExit(5000));
            Assert.Equal(0, proc.ExitCode);
        }

        [Theory]
        [InlineData(false)] // le dossier du jeu est lui-même un lien
        [InlineData(true)]  // un parent du dossier du jeu est un lien
        public void Un_lien_au_dessus_du_jeu_n_empeche_pas_la_desinstallation(bool parent)
        {
            using var jeu = new FauxJeu();
            using var ailleurs = new FauxJeu();
            string lien = ailleurs.Chemin("lien");
            Lier(lien, parent ? Path.GetDirectoryName(jeu.Dossier) : jeu.Dossier);
            try
            {
                string dossier = parent ? Path.Combine(lien, Path.GetFileName(jeu.Dossier)) : lien;
                Assert.Equal(0, Installation.Installer(dossier, null).Code);

                var r = Installation.Desinstaller(dossier, null);

                Assert.Equal(0, r.Code);
                Assert.Equal(new[] { jeu.Chemin("Among Us.exe") },
                    System.IO.Directory.GetFileSystemEntries(jeu.Dossier));
            }
            finally
            {
                System.IO.Directory.Delete(lien, false);
            }
        }

        [Fact]
        public void Un_retrait_interrompu_dit_ce_qui_est_retire_et_ce_qui_reste()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            QuizDesTaches.Directory.Panne = c => c.EndsWith("/dotnet");

            string message = Actions.Executer(false, jeu.Dossier, new Fenetre(), false, out int code);

            Assert.Equal(2, code);
            Assert.Contains("interrompue", message);
            Assert.Contains("Retiré : ", message);
            Assert.Contains("AmongQuiz.dll", message);
            Assert.Contains("Reste : ", message);
            Assert.Contains("relance", message);
        }

        [Fact]
        public void Une_interruption_pendant_le_retrait_du_mod_est_annoncee_aussi()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            Ecrire(jeu, "BepInEx/config/fr.amongquiz.cfg");
            string reglage = Path.GetFullPath(jeu.Chemin("BepInEx/config/fr.amongquiz.cfg"));
            Installation.AvantSuppressionVerifie = c =>
            {
                if (Path.GetFullPath(c) == reglage) File.WriteAllText(reglage, "change");
            };

            string message = Actions.Executer(false, jeu.Dossier, new Fenetre(), false, out int code);

            Assert.Equal(2, code);
            Assert.Contains("Retiré : AmongQuiz.dll", message);
            Assert.Contains("fr.amongquiz.cfg", message.Substring(message.IndexOf("Reste : ")));
            Assert.True(jeu.Existe("winhttp.dll"));
        }

        sealed class Fenetre : System.Windows.Forms.IWin32Window { }
    }
}
