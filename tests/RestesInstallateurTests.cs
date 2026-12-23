using System.IO;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
    // Issue #26 : un autre outil pose son BepInEx après une pose ou un retrait coupé.
    [Collection("installateur")]
    public class RestesInstallateurTests
    {
        static void Couper(string fin, int passage)
        {
            int vus = 0;
            QuizDesTaches.Directory.Panne = c => c.EndsWith(fin) && ++vus == passage;
        }

        static void PoserUnAutreChargeur(FauxJeu jeu)
        {
            System.IO.Directory.CreateDirectory(jeu.Chemin("BepInEx/core"));
            foreach (var f in new[] { "winhttp.dll", "doorstop_config.ini", "BepInEx/core/BepInEx.Preloader.dll" })
                File.WriteAllText(jeu.Chemin(f), "autre outil");
        }

        static void VerifierAutreChargeur(FauxJeu jeu)
        {
            foreach (var f in new[] { "winhttp.dll", "doorstop_config.ini", "BepInEx/core/BepInEx.Preloader.dll" })
                Assert.Equal("autre outil", File.ReadAllText(jeu.Chemin(f)));
        }

        [Theory]
        [InlineData("/dotnet", 1)]
        [InlineData("/BepInEx/core", 2)]
        [InlineData("/BepInEx/plugins", 1)]
        public void La_reprise_n_ecrase_pas_un_autre_chargeur(string coupure, int passage)
        {
            using var jeu = new FauxJeu();
            Couper(coupure, passage);
            Assert.Throws<IOException>(() => Installation.Installer(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;
            PoserUnAutreChargeur(jeu);

            Assert.Equal(2, Installation.Installer(jeu.Dossier, null).Code);
            VerifierAutreChargeur(jeu);
            Assert.False(jeu.Existe("BepInEx/plugins/AmongQuiz.dll"));

            // La sortie annoncée au joueur : « Désinstaller » garde l'autre chargeur.
            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);
            VerifierAutreChargeur(jeu);
            Assert.False(jeu.Existe("BepInEx/quiz-des-taches.txt"));
        }

        [Fact]
        public void La_reprise_reecrit_un_fichier_coupe_en_cours_d_ecriture()
        {
            using var jeu = new FauxJeu();
            Couper("/BepInEx/plugins", 1);
            Assert.Throws<IOException>(() => Installation.Installer(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;
            byte[] entier = File.ReadAllBytes(jeu.Chemin("winhttp.dll"));
            File.WriteAllBytes(jeu.Chemin("winhttp.dll"), entier[..(entier.Length / 2)]);

            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            Assert.Equal(entier, File.ReadAllBytes(jeu.Chemin("winhttp.dll")));
        }

        [Theory]
        [InlineData("/BepInEx")]
        [InlineData("/dotnet")]
        public void Un_nouveau_retrait_garde_le_chargeur_pose_apres_un_retrait_coupe(string bloque)
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            Couper(bloque, 1);
            Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;
            PoserUnAutreChargeur(jeu);

            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);
            VerifierAutreChargeur(jeu);
            Assert.False(jeu.Existe("BepInEx/quiz-des-taches.txt"));
        }

        [Fact]
        public void Le_refus_ne_dit_pas_que_le_mod_est_absent_quand_il_est_la()
        {
            using var jeu = new FauxJeu();
            PoserUnAutreChargeur(jeu);
            System.IO.Directory.CreateDirectory(jeu.Chemin("BepInEx/plugins"));
            File.WriteAllText(jeu.Chemin("BepInEx/plugins/AmongQuiz.dll"), "0.6.3");

            var r = Installation.Installer(jeu.Dossier, null);

            Assert.Equal(2, r.Code);
            Assert.DoesNotContain("n'a pas été installé", r.Message);
            Assert.Contains("n'a pas été mis à jour", r.Message);
            Assert.Equal("0.6.3", File.ReadAllText(jeu.Chemin("BepInEx/plugins/AmongQuiz.dll")));
        }
    }
}
