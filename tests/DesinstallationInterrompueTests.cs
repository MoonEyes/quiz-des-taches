using System.IO;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
    [Collection("installateur")]
    public class DesinstallationInterrompueTests
    {
        [Theory]
        [InlineData("/BepInEx")]
        [InlineData("/dotnet")]
        public void Une_desinstallation_coupee_se_relance(string bloque)
        {
            using var jeu = new FauxJeu();
            Assert.Equal(0, Installation.Installer(jeu.Dossier, null).Code);

            int vus = 0; // la suppression échoue une fois ; la suite n'est pas bloquée
            QuizDesTaches.Directory.Panne = c => c.EndsWith(bloque) && ++vus == 1;
            Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            QuizDesTaches.Directory.Panne = null;

            Assert.Equal(0, Installation.Desinstaller(jeu.Dossier, null).Code);
            foreach (var f in new[] { "winhttp.dll", "BepInEx", "dotnet" }) Assert.False(jeu.Existe(f), f);
        }
    }
}
