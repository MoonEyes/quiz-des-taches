using System.IO;
using QuizDesTaches;
using Xunit;

namespace AmongQuiz.Tests
{
    // Suite du bilan #28/#29 : le message ne doit pas annoncer une reprise impossible.
    // FauxJeu et panne simulée : aucun jeu réel, aucune modification du mécanisme de retrait.
    [Collection("installateur")]
    public class MessageRetraitPartielTests
    {
        [Theory]
        [InlineData("BepInEx/plugins/AmongQuiz.dll", true)]
        [InlineData("BepInEx/config/fr.amongquiz.cfg", false)]
        public void Le_message_tient_compte_du_mod_encore_present(string bloque, bool reprisePossible)
        {
            using var jeu = new FauxJeu();
            System.IO.Directory.CreateDirectory(jeu.Chemin("BepInEx/plugins"));
            System.IO.Directory.CreateDirectory(jeu.Chemin("BepInEx/config"));
            System.IO.Directory.CreateDirectory(jeu.Chemin("BepInEx/core"));
            File.WriteAllText(jeu.Chemin("winhttp.dll"), "chargeur fictif tiers");
            File.WriteAllText(jeu.Chemin("BepInEx/core/tiers.txt"), "fictif tiers");
            File.WriteAllText(jeu.Chemin("BepInEx/plugins/AmongQuiz.dll"), "mod fictif");
            File.WriteAllText(jeu.Chemin("BepInEx/config/fr.amongquiz.cfg"), "configuration fictive");

            string fichierBloque = Path.GetFullPath(jeu.Chemin(bloque));
            Installation.AvantSuppressionVerifie = chemin =>
            {
                if (Path.GetFullPath(chemin) == fichierBloque)
                    throw new IOException("blocage fictif");
            };

            var erreur = Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            Installation.AvantSuppressionVerifie = null;
            Assert.Contains("blocage fictif", erreur.Message);
            Assert.Contains("Reste :", erreur.Message);
            Assert.Equal(reprisePossible, jeu.Existe("BepInEx/plugins/AmongQuiz.dll"));
            Assert.True(jeu.Existe("BepInEx/config/fr.amongquiz.cfg"));
            Assert.Equal("chargeur fictif tiers", File.ReadAllText(jeu.Chemin("winhttp.dll")));
            Assert.Equal("fictif tiers", File.ReadAllText(jeu.Chemin("BepInEx/core/tiers.txt")));

            if (reprisePossible)
                Assert.Contains("relance « Désinstaller »", erreur.Message);
            else
            {
                Assert.DoesNotContain("relance « Désinstaller »", erreur.Message);
                Assert.Contains("« Installer », puis « Désinstaller »", erreur.Message);
                Assert.DoesNotContain("BepInEx", erreur.Message.Substring(erreur.Message.IndexOf("Reste :")));
                Assert.Equal(1, Installation.Desinstaller(jeu.Dossier, null).Code);
                Assert.True(jeu.Existe("BepInEx/config/fr.amongquiz.cfg"));
            }
        }

        [Fact]
        public void Le_bilan_nomme_le_temoin_reste_en_place()
        {
            using var jeu = new FauxJeu();
            foreach (var d in new[] { "plugins", "config", "core" }) System.IO.Directory.CreateDirectory(jeu.Chemin("BepInEx/" + d));
            File.WriteAllText(jeu.Chemin("winhttp.dll"), "chargeur fictif tiers");
            File.WriteAllText(jeu.Chemin("BepInEx/core/tiers.txt"), "fictif tiers");
            File.WriteAllText(jeu.Chemin("BepInEx/plugins/AmongQuiz.dll"), "mod fictif");
            File.WriteAllText(jeu.Chemin("BepInEx/quiz-des-taches.txt"), "témoin fictif");
            string temoin = Path.GetFullPath(jeu.Chemin("BepInEx/quiz-des-taches.txt"));
            Installation.AvantSuppressionVerifie = chemin =>
            {
                if (Path.GetFullPath(chemin) == temoin) throw new IOException("blocage fictif");
            };
            var erreur = Assert.Throws<IOException>(() => Installation.Desinstaller(jeu.Dossier, null));
            Installation.AvantSuppressionVerifie = null;
            Assert.True(File.Exists(temoin));
            Assert.DoesNotContain("Reste : aucun fichier", erreur.Message);
            string reste = erreur.Message.Substring(erreur.Message.IndexOf("Reste :"));
            Assert.Contains("quiz-des-taches.txt", reste);
            Assert.DoesNotContain("BepInEx", reste); // dossier partagé : ne jamais le donner à supprimer
        }
    }
}
