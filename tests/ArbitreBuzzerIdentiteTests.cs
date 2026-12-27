using AmongQuiz;
using Xunit;

namespace AmongQuiz.Tests
{
    // Arbitre pur : aucune identité réelle, aucun transport ni partie.
    public class ArbitreBuzzerIdentiteTests
    {
        long maintenant = 1000;

        ArbitreBuzzer Nouveau()
        {
            var a = new ArbitreBuzzer(() => maintenant);
            a.OuvrirManche(1);
            return a;
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("\t\r\n")]
        public void BuzzInvalide_NePrendPasLeVerrou(string id)
        {
            var a = Nouveau();
            Assert.Equal(ResultatBuzz.JoueurInvalide, a.Buzz(id, "Fictif", 1));
            Assert.False(a.EstVerrouille);
            Assert.False(a.EtatAffichage(true, id).BoutonActif);
            Assert.Equal(ResultatBuzz.Gagne, a.Buzz("A", "A fictif", 1));
            Assert.Equal(ResultatBuzz.Verrouille, a.Buzz("B", "B fictif", 1));
            Assert.Equal("A", a.GagnantId);
        }

        [Fact]
        public void FileIgnoreIdentitesBlanches_EtGardeLOrdreValide()
        {
            var a = Nouveau();
            a.Recevoir(null, "Invalide", 1);
            a.Recevoir(" A ", "A fictif", 1);
            a.Recevoir("", "Invalide", 1);
            a.Recevoir("\t", "Invalide", 1);
            a.Recevoir("B", "B fictif", 1);
            var r = a.Traiter();
            Assert.Equal(2, r.Count);
            Assert.Equal((" A ", ResultatBuzz.Gagne), r[0]); // identité opaque, jamais normalisée
            Assert.Equal(("B", ResultatBuzz.Verrouille), r[1]);
            Assert.Equal(" A ", a.GagnantId);
        }

        [Fact]
        public void BuzzInvalide_NeVidePasLaFileDesJoueursLegitimes()
        {
            var a = Nouveau();
            a.Recevoir("A", "A fictif", 1);
            Assert.Equal(ResultatBuzz.JoueurInvalide, a.Buzz("", "Invalide", 1));
            Assert.False(a.EstVerrouille);
            var r = a.Traiter();
            Assert.Single(r);
            Assert.Equal(("A", ResultatBuzz.Gagne), r[0]);
        }

        [Fact]
        public void BuzzInvalide_NeConsommePasLaFinDuVerrou()
        {
            var a = Nouveau();
            Assert.Equal(ResultatBuzz.Gagne, a.Buzz("A", "A fictif", 1));
            maintenant += ArbitreBuzzer.DureeVerrouParDefautMs;
            Assert.Equal(ResultatBuzz.JoueurInvalide, a.Buzz(" ", "Invalide", 1));
            Assert.True(a.Tick());
            Assert.Equal(ResultatBuzz.DejaPasse, a.Buzz("A", "A fictif", 1));
            Assert.False(a.EstVerrouille);
        }
    }
}
