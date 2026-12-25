using System.IO;
using System.Diagnostics;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
    public sealed class LinuxRetraitFactAttribute : FactAttribute
    {
        public LinuxRetraitFactAttribute()
        {
            if (!System.OperatingSystem.IsLinux()) Skip = "Test de lien POSIX ; jonction Windows à vérifier séparément.";
        }
    }

    public sealed class WindowsRetraitFactAttribute : FactAttribute
    {
        public WindowsRetraitFactAttribute()
        {
            if (!System.OperatingSystem.IsWindows()) Skip = "Jonction NTFS : requiert Windows.";
        }
    }

    [Collection("installateur")]
    public class RetraitFichiersEtrangersTests
    {
        [Theory]
        [InlineData("BepInEx/core/tiers.txt")]
        [InlineData("BepInEx/cache/tiers.txt")]
        [InlineData("dotnet/tiers.txt")]
        [InlineData("BepInEx/plugins/sous-dossier/AmongQuiz.dll")]
        public void Un_fichier_non_attribue_conserve_le_chargeur(string relatif)
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            var fichier = jeu.Chemin(relatif);
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, "tiers");
            var avant = File.ReadAllBytes(jeu.Chemin("winhttp.dll"));

            var r = Installation.Desinstaller(jeu.Dossier, null);

            Assert.Equal(0, r.Code);
            Assert.Contains("gardé", r.Message);
            Assert.Equal("tiers", File.ReadAllText(fichier));
            Assert.Equal(avant, File.ReadAllBytes(jeu.Chemin("winhttp.dll")));
            Assert.False(jeu.Existe("BepInEx/plugins/AmongQuiz.dll"));
            Assert.False(jeu.Existe("BepInEx/quiz-des-taches.txt"));
        }

        [Fact]
        public void Sans_ajout_le_chargeur_est_retire()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);
            Assert.Equal(new[] { jeu.Chemin("Among Us.exe") },
                System.IO.Directory.GetFileSystemEntries(jeu.Dossier));
        }

        [Fact]
        public void Une_licence_modifiee_n_est_pas_supprimee()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            var fichier = jeu.Chemin("BepInEx/LICENCE-BepInEx.txt");
            File.WriteAllText(fichier, "licence modifiee");
            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);
            Assert.Equal("licence modifiee", File.ReadAllText(fichier));
            Assert.True(jeu.Existe("winhttp.dll"));
        }

        [Fact]
        public void Un_fichier_identifie_mais_remplace_avant_sa_suppression_est_preserve()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            var fichier = jeu.Chemin("winhttp.dll");
            var empreinte = Installation.EmpreinteRetrait(jeu.Dossier, fichier);
            File.WriteAllText(fichier, "nouveau chargeur");
            Assert.Throws<IOException>(() => Installation.SupprimerVerifie(jeu.Dossier, fichier, empreinte));
            Assert.Equal("nouveau chargeur", File.ReadAllText(fichier));
        }

        [Fact]
        public void Un_temoin_recree_par_un_autre_programme_n_est_pas_ecrase()
        {
            using var jeu = new FauxJeu();
            var fichier = jeu.Chemin("BepInEx/quiz-des-taches.txt");
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, "nouveau temoin");
            Assert.False(Installation.RetablirTemoinAbsent(jeu.Dossier, fichier, new byte[] { 1, 2, 3 }));
            Assert.Equal("nouveau temoin", File.ReadAllText(fichier));
        }

        [Fact]
        public void Une_absence_autorisee_ne_supprime_pas_un_nouveau_fichier()
        {
            using var jeu = new FauxJeu();
            var fichier = jeu.Chemin("winhttp.dll");
            Assert.Null(Installation.EmpreinteRetrait(jeu.Dossier, fichier));
            File.WriteAllText(fichier, "nouveau");
            Assert.Throws<IOException>(() => Installation.SupprimerVerifie(jeu.Dossier, fichier, null));
            Assert.Equal("nouveau", File.ReadAllText(fichier));
        }

        [LinuxRetraitFact]
        public void Un_lien_vers_un_dossier_exterieur_bloque_le_retrait()
        {
            using var jeu = new FauxJeu();
            using var exterieur = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            var lien = jeu.Chemin("BepInEx/core/lien");
            var fichier = exterieur.Chemin("tiers.txt");
            File.WriteAllText(fichier, "hors du jeu");
            System.IO.Directory.CreateSymbolicLink(lien, exterieur.Dossier);
            try
            {
                Assert.Equal(2, Installation.Desinstaller(jeu.Dossier, null).Code);
                Assert.Equal("hors du jeu", File.ReadAllText(fichier));
                Assert.True(jeu.Existe("BepInEx/plugins/AmongQuiz.dll"));
            }
            finally
            {
                System.IO.Directory.Delete(lien, false);
            }
        }

        [Fact]
        public void Un_remplacement_pendant_le_dialogue_refuse_le_retrait_entier()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            var fichier = jeu.Chemin("winhttp.dll");
            var temoin = jeu.Chemin("BepInEx/quiz-des-taches.txt");
            var dll = jeu.Chemin("BepInEx/plugins/AmongQuiz.dll");
            byte[] avantTemoin = File.ReadAllBytes(temoin), avantDll = File.ReadAllBytes(dll);
            System.Windows.Forms.MessageBox.AvantReponse = () => File.WriteAllText(fichier, "chargeur remplace");
            Assert.Equal(2, Installation.Desinstaller(jeu.Dossier, null).Code);
            Assert.Equal("chargeur remplace", File.ReadAllText(fichier));
            Assert.Equal(avantTemoin, File.ReadAllBytes(temoin));
            Assert.Equal(avantDll, File.ReadAllBytes(dll));
        }

        [Fact]
        public void Le_flux_complet_preserve_un_fichier_connu_remplace_avant_son_controle_final()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            var fichier = Path.GetFullPath(jeu.Chemin("winhttp.dll"));
            var temoin = jeu.Chemin("BepInEx/quiz-des-taches.txt");
            byte[] avant = File.ReadAllBytes(temoin);
            int appels = 0;
            Installation.AvantSuppressionVerifie = chemin =>
            {
                if (Path.GetFullPath(chemin) != fichier) return;
                appels++;
                File.WriteAllText(fichier, "chargeur remplace tard");
            };
            var erreur = Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            Installation.AvantSuppressionVerifie = null;
            Assert.Equal(1, appels);
            Assert.Contains("Un fichier a changé", erreur.Message);
            Assert.Equal("chargeur remplace tard", File.ReadAllText(fichier));
            Assert.Equal(avant, File.ReadAllBytes(temoin));
        }

        [Fact]
        public void Le_flux_complet_necrase_pas_un_temoin_recree_apres_sa_suppression()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            var temoin = jeu.Chemin("BepInEx/quiz-des-taches.txt");
            int appels = 0;
            QuizDesTaches.Directory.Panne = c =>
            {
                if (c != jeu.Chemin("dotnet").Replace('\\', '/')) return false;
                Assert.False(File.Exists(temoin));
                appels++;
                System.IO.Directory.CreateDirectory(Path.GetDirectoryName(temoin));
                File.WriteAllText(temoin, "temoin autre outil");
                return true;
            };
            var erreur = Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;
            Assert.Equal(1, appels);
            Assert.Contains("panne provoquée", erreur.Message);
            Assert.Equal("temoin autre outil", File.ReadAllText(temoin));
        }

        [WindowsRetraitFact]
        public void Une_jonction_ntfs_vers_un_dossier_exterieur_bloque_le_retrait()
        {
            using var jeu = new FauxJeu();
            using var exterieur = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            // mklink lit « / » comme une option : lui donner un chemin Windows normalisé.
            string lien = Path.GetFullPath(jeu.Chemin("BepInEx/core/jonction")), cible = exterieur.Dossier;
            string fichier = exterieur.Chemin("tiers.txt");
            File.WriteAllText(fichier, "hors du jeu");
            // Deux dossiers fictifs générés par FauxJeu ; ne pas passer de chemin non sûr à cmd.
            foreach (string chemin in new[] { lien, cible })
                Assert.DoesNotContain(chemin, c => "%!\"&|<>^".Contains(c));
            var lancement = new ProcessStartInfo(Path.Combine(System.Environment.SystemDirectory, "cmd.exe")) {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            foreach (string arg in new[] { "/d", "/v:off", "/c", "mklink", "/J", lien, cible })
                lancement.ArgumentList.Add(arg);
            try
            {
                using (var proc = Process.Start(lancement))
                {
                    Assert.NotNull(proc);
                    if (!proc.WaitForExit(5000))
                    {
                        proc.Kill();
                        proc.WaitForExit(2000);
                        throw new IOException("Création de la jonction fictive expirée.");
                    }
                    Assert.Equal(0, proc.ExitCode);
                }
                Assert.True((File.GetAttributes(lien) & FileAttributes.ReparsePoint) != 0);
                Assert.Equal(2, Installation.Desinstaller(jeu.Dossier, null).Code);
                Assert.Equal("hors du jeu", File.ReadAllText(fichier));
                Assert.True(jeu.Existe("BepInEx/plugins/AmongQuiz.dll"));
            }
            finally
            {
                if (System.IO.Directory.Exists(lien)) System.IO.Directory.Delete(lien, false);
            }
        }

        [Fact]
        public void Un_fichier_arrive_pendant_le_retrait_ne_peut_pas_etre_efface_par_le_dossier()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            string fichier = jeu.Chemin("dotnet/tiers.txt");
            QuizDesTaches.Directory.Panne = c =>
            {
                if (c != jeu.Chemin("dotnet").Replace('\\', '/')) return false;
                File.WriteAllText(fichier, "tiers arrive");
                return false;
            };
            Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;
            Assert.Equal("tiers arrive", File.ReadAllText(fichier));
            Assert.True(jeu.Existe("BepInEx/quiz-des-taches.txt"));
            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);
            Assert.Equal("tiers arrive", File.ReadAllText(fichier));
        }
    }
}
