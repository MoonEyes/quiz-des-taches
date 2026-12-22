using AmongQuiz;
using Xunit;

public class ArbitreBuzzerAffichageTests
{
    [Fact]
    public void AffichageMasqueHorsMancheOuDesactive()
    {
        var a = new ArbitreBuzzer(() => 1000);
        Assert.Equal((false, false, false, (string)null), a.EtatAffichage(true, "A"));

        a.OuvrirManche(1);
        Assert.Equal((true, false, true, (string)null), a.EtatAffichage(true, "A"));
        Assert.False(a.EtatAffichage(true, "").BoutonActif);
        a.Buzz("A", "Alice", 1);
        Assert.Equal((false, false, false, (string)null), a.EtatAffichage(false, "B"));

        a.FermerManche();
        Assert.Equal((false, false, false, (string)null), a.EtatAffichage(true, "B"));
    }

    [Fact]
    public void AffichageNommeLePremierSansConsommerLEcheance()
    {
        long maintenant = 1000;
        var a = new ArbitreBuzzer(() => maintenant);
        a.OuvrirManche(1);
        a.Buzz("A", "Alice", 1);
        maintenant += 100;
        a.Buzz("B", "Bob", 1);
        Assert.Equal((true, true, false, "Alice a buzzé"), a.EtatAffichage(true, "A"));
        Assert.Equal((true, true, false, "Alice a buzzé"), a.EtatAffichage(true, "B"));

        maintenant = 10999;
        Assert.True(a.EtatAffichage(true, "B").Verrouille);
        maintenant = 11000;
        Assert.Equal((true, false, false, (string)null), a.EtatAffichage(true, "A"));
        Assert.Equal((true, false, true, (string)null), a.EtatAffichage(true, "B"));
        Assert.True(a.Tick()); // Lire l'affichage ne doit pas consommer la transition.
        Assert.Equal((true, false, false, (string)null), a.EtatAffichage(true, "A"));
        Assert.False(a.Tick());
    }

    [Fact]
    public void MancheComplete_AliceLaissePasserSonTour_BobPrendLaMain()
    {
        long maintenant = 1000;
        var a = new ArbitreBuzzer(() => maintenant);
        a.OuvrirManche(1);

        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("A", "Alice", 1));
        maintenant += 100;
        Assert.Equal(ResultatBuzz.Verrouille, a.Buzz("B", "Bob", 1));
        Assert.Equal((true, true, false, "Alice a buzzé"), a.EtatAffichage(true, "A"));
        Assert.Equal((true, true, false, "Alice a buzzé"), a.EtatAffichage(true, "B"));
        Assert.False(a.Repondre("B", 1));
        Assert.Equal("A", a.GagnantId);

        maintenant = 11000; // 10 s après le buzz d'Alice
        Assert.Equal(ResultatBuzz.DejaPasse, a.Buzz("A", "Alice", 1));
        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("B", "Bob", 1));
        Assert.Equal((true, true, false, "Bob a buzzé"), a.EtatAffichage(true, "A"));
        Assert.True(a.Repondre("B", 1));
    }

    [Fact]
    public void AffichageSuitLaReponsePuisLaNouvelleManche()
    {
        var a = new ArbitreBuzzer(() => 1000);
        a.OuvrirManche(1);
        a.Buzz("A", "Alice", 1);
        a.Repondre("A", 1);
        Assert.Equal((true, false, false, (string)null), a.EtatAffichage(true, "A"));
        Assert.Equal((true, false, true, (string)null), a.EtatAffichage(true, "B"));

        a.OuvrirManche(2);
        Assert.Equal((true, false, true, (string)null), a.EtatAffichage(true, "A"));
    }
}
