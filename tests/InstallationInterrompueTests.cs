using System.IO;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
    [Collection("installateur")]
    public class InstallationInterrompueTests
    {
        static readonly string[] Attendus =
        {
            "winhttp.dll", "doorstop_config.ini", "dotnet/coreclr.dll", "BepInEx/core/0Harmony.dll",
            "BepInEx/core/BepInEx.Unity.IL2CPP.dll", "BepInEx/plugins/AmongQuiz.dll"
        };

        [Theory]
        [InlineData("/dotnet", 1)]          // avant BepInEx/core
        [InlineData("/BepInEx/core", 2)]    // au milieu de BepInEx/core
        [InlineData("/BepInEx/plugins", 1)] // après la pose de BepInEx
        public void La_relance_termine_la_pose_et_la_desinstallation_retire_tout(string coupure, int passage)
        {
            using var jeu = new FauxJeu();
            int vus = 0;
            QuizDesTaches.Directory.Panne = c => c.EndsWith(coupure) && ++vus == passage;
            Assert.Throws<IOException>(() => Installation.Installer(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;

            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);
            foreach (var f in Attendus) Assert.True(jeu.Existe(f), f);

            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);
            foreach (var f in new[] { "winhttp.dll", "BepInEx", "dotnet" }) Assert.False(jeu.Existe(f), f);
        }
    }
}
