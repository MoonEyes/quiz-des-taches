using System.IO;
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
            var empreinte = Installation.EmpreinteRetrait(fichier);
            File.WriteAllText(fichier, "nouveau chargeur");
            Assert.Throws<IOException>(() => Installation.SupprimerVerifie(fichier, empreinte));
            Assert.Equal("nouveau chargeur", File.ReadAllText(fichier));
        }

        [Fact]
        public void Un_temoin_recree_par_un_autre_programme_n_est_pas_ecrase()
        {
            using var jeu = new FauxJeu();
            var fichier = jeu.Chemin("BepInEx/quiz-des-taches.txt");
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, "nouveau temoin");
            Assert.False(Installation.RetablirTemoinAbsent(fichier, new byte[] { 1, 2, 3 }));
            Assert.Equal("nouveau temoin", File.ReadAllText(fichier));
        }

        [Fact]
        public void Une_absence_autorisee_ne_supprime_pas_un_nouveau_fichier()
        {
            using var jeu = new FauxJeu();
            var fichier = jeu.Chemin("winhttp.dll");
            Assert.Null(Installation.EmpreinteRetrait(fichier));
            File.WriteAllText(fichier, "nouveau");
            Assert.Throws<IOException>(() => Installation.SupprimerVerifie(fichier, null));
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
        public void Un_fichier_arrive_pendant_le_retrait_ne_peut_pas_etre_efface_par_le_dossier()
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            string fichier = jeu.Chemin("dotnet/tiers.txt");
            QuizDesTaches.Directory.Panne = c =>
            {
                if (c != jeu.Chemin("dotnet")) return false;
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
