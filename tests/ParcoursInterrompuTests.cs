using System.IO;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
    // Les reprises réunies : une pose coupée puis reprise, ensuite un retrait coupé puis relancé.
    [Collection("installateur")]
    public class ParcoursInterrompuTests
    {
        static void Couper(string fin, int passage)
        {
            int vus = 0;
            QuizDesTaches.Directory.Panne = c => c.EndsWith(fin) && ++vus == passage;
        }

        [Theory]
        [InlineData("/dotnet", 1, "/BepInEx")]
        [InlineData("/dotnet", 1, "/dotnet")]
        [InlineData("/BepInEx/core", 2, "/BepInEx")]
        [InlineData("/BepInEx/core", 2, "/dotnet")]
        [InlineData("/BepInEx/plugins", 1, "/BepInEx")]
        [InlineData("/BepInEx/plugins", 1, "/dotnet")]
        public void Pose_coupee_reprise_puis_retrait_coupe_relance(string coupurePose, int passage, string coupureRetrait)
        {
            using var jeu = new FauxJeu();
            Couper(coupurePose, passage);
            Assert.Throws<IOException>(() => Installation.Installer(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;

            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            Assert.DoesNotContain("pose=en_cours", File.ReadAllText(jeu.Chemin("BepInEx/quiz-des-taches.txt")));

            Couper(coupureRetrait, 1);
            Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;

            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);
            Assert.Equal(new[] { jeu.Chemin("Among Us.exe") }, System.IO.Directory.GetFileSystemEntries(jeu.Dossier));
        }

        // Le témoin remis après un retrait coupé doit garder « pose=en_cours », sinon la pose n'est plus reprise.
        [Theory]
        [InlineData("/BepInEx")]
        [InlineData("/dotnet")]
        public void Retrait_coupe_d_une_pose_interrompue_puis_nouvelle_installation(string coupureRetrait)
        {
            using var jeu = new FauxJeu();
            Couper("/BepInEx/plugins", 1);
            Assert.Throws<IOException>(() => Installation.Installer(jeu.Dossier, null));
            Couper(coupureRetrait, 1);
            Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;

            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            Assert.True(jeu.Existe("winhttp.dll"));
            Assert.True(jeu.Existe("BepInEx/core/BepInEx.Unity.IL2CPP.dll"));
            Assert.True(jeu.Existe("BepInEx/plugins/AmongQuiz.dll"));
        }
    }
}
