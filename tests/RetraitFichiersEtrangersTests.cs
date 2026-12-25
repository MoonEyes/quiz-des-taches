using System.IO;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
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
