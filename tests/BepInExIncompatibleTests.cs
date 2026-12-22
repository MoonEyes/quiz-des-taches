using System.IO;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
    [Collection("installateur")]
    public class BepInExIncompatibleTests
    {
        [Fact]
        public void Un_BepInEx_5_est_refuse_sans_rien_toucher()
        {
            using var jeu = new FauxJeu();
            System.IO.Directory.CreateDirectory(jeu.Chemin("BepInEx/core"));
            File.WriteAllText(jeu.Chemin("BepInEx/core/BepInEx.Preloader.dll"), "5");
            File.WriteAllText(jeu.Chemin("winhttp.dll"), "5");

            Assert.Equal(2, Installation.Installer(jeu.Dossier, null).Code);
            Assert.False(jeu.Existe("BepInEx/plugins"));
            Assert.False(jeu.Existe("BepInEx/quiz-des-taches.txt"));
        }

        [Fact]
        public void Un_BepInEx_6_IL2CPP_deja_present_est_garde()
        {
            using var jeu = new FauxJeu();
            System.IO.Directory.CreateDirectory(jeu.Chemin("BepInEx/core"));
            File.WriteAllText(jeu.Chemin("BepInEx/core/BepInEx.Unity.IL2CPP.dll"), "autre mod");
            File.WriteAllText(jeu.Chemin("winhttp.dll"), "autre mod");

            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            Assert.Equal("autre mod", File.ReadAllText(jeu.Chemin("winhttp.dll")));
            Assert.True(jeu.Existe("BepInEx/plugins/AmongQuiz.dll"));
        }
    }
}
