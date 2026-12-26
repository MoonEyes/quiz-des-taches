using AmongQuiz;
using Xunit;

public class ArbitreBuzzerTests
{
    long maintenant = 1000;
    ArbitreBuzzer Nouveau()
    {
        var a = new ArbitreBuzzer(() => maintenant);
        a.OuvrirManche(1);
        return a;
    }

    [Fact]
    public void DeuxBuzzA100ms_SeulLePremierGagneEtSonNomEstAffiche()
    {
        var a = Nouveau();
        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("A", "Alice", 1));
        maintenant += 100;
        Assert.Equal(ResultatBuzz.Verrouille, a.Buzz("B", "Bob", 1));
        Assert.Equal("A", a.GagnantId);
        Assert.Equal("Alice", a.GagnantNom);
        Assert.False(a.Repondre("B", 1));
        Assert.True(a.EstVerrouille);
    }

    [Fact]
    public void OrdreDeReceptionInverse_LeGagnantChange()
    {
        var a = Nouveau();
        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("B", "Bob", 1));
        Assert.Equal(ResultatBuzz.Verrouille, a.Buzz("A", "Alice", 1));
        Assert.Equal("Bob", a.GagnantNom);
    }

    [Fact]
    public void MemeMillisecondeDansLaFile_L_OrdreDeReceptionTranche()
    {
        var a = Nouveau();
        a.Recevoir("A", "Alice", 1);
        a.Recevoir("B", "Bob", 1);
        var r = a.Traiter();
        Assert.Equal(2, r.Count);
        Assert.Equal(("A", ResultatBuzz.Gagne), r[0]);
        Assert.Equal(("B", ResultatBuzz.Verrouille), r[1]);
    }

    [Fact]
    public void ReponseDuGagnant_LeveLeVerrou_EtLuiNeRebuzzePas()
    {
        var a = Nouveau();
        a.Buzz("A", "Alice", 1);
        Assert.True(a.Repondre("A", 1));
        Assert.False(a.EstVerrouille);
        Assert.Equal(ResultatBuzz.DejaPasse, a.Buzz("A", "Alice", 1));
        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("B", "Bob", 1));
    }

    [Fact]
    public void ApresDixSecondes_LeVerrouTombe_EtLeJoueurNeRebuzzePas()
    {
        var a = Nouveau();
        a.Buzz("A", "Alice", 1);
        maintenant += 9999;
        Assert.True(a.EstVerrouille);
        Assert.Equal(1, a.RestantMs);
        maintenant += 1;
        Assert.True(a.Tick());
        Assert.False(a.EstVerrouille);
        Assert.Equal(ResultatBuzz.DejaPasse, a.Buzz("A", "Alice", 1));
        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("B", "Bob", 1));
    }

    [Theory]
    [InlineData("statut")]
    [InlineData("id")]
    [InlineData("nom")]
    [InlineData("temps")]
    public void LireLeVerrouALaLimite_NeConsommePasLaTransition(string lecture)
    {
        var a = Nouveau();
        a.Buzz("A", "Alice", 1);
        maintenant += ArbitreBuzzer.DureeVerrouParDefautMs;
        switch (lecture)
        {
            case "statut": Assert.False(a.EstVerrouille); break;
            case "id": Assert.Null(a.GagnantId); break;
            case "nom": Assert.Null(a.GagnantNom); break;
            case "temps": Assert.Equal(0L, a.RestantMs); break;
        }
        Assert.True(a.Tick());
        Assert.False(a.Tick());
        Assert.Equal(ResultatBuzz.DejaPasse, a.Buzz("A", "Alice", 1));
    }

    [Fact]
    public void ReponseTardiveApresLaFinDuVerrou_NeChangeRien()
    {
        var a = Nouveau();
        a.Buzz("A", "Alice", 1);
        a.Buzz("B", "Bob", 1);
        maintenant += 10000;
        Assert.False(a.Repondre("A", 1));
        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("B", "Bob", 1));
        Assert.Equal("B", a.GagnantId);
    }

    [Fact]
    public void MancheSuivante_RemetTousLesCompteursAZero()
    {
        var a = Nouveau();
        a.Buzz("A", "Alice", 1);
        a.OuvrirManche(2);
        Assert.False(a.EstVerrouille);
        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("A", "Alice", 2));
    }

    [Fact]
    public void BuzzDUneMancheClose_EstIgnore()
    {
        var a = Nouveau();
        a.OuvrirManche(2);
        Assert.Equal(ResultatBuzz.MancheInconnue, a.Buzz("A", "Alice", 1));
        a.FermerManche();
        Assert.Equal(ResultatBuzz.MancheInconnue, a.Buzz("A", "Alice", 2));
        Assert.False(a.EstVerrouille);
    }

    [Fact]
    public void GagnantDeconnecte_LeVerrouTombe()
    {
        var a = Nouveau();
        a.Buzz("A", "Alice", 1);
        Assert.False(a.JoueurParti("B"));
        Assert.True(a.JoueurParti("A"));
        Assert.Equal(ResultatBuzz.Gagne, a.Buzz("B", "Bob", 1));
    }

    [Fact]
    public void SansMancheOuverte_RienNEstAccepte()
    {
        var a = new ArbitreBuzzer(() => maintenant);
        Assert.Equal(ResultatBuzz.MancheInconnue, a.Buzz("A", "Alice", 0));
    }

    [Fact]
    public void JoueurPartiAvantTraitement_UnAutreBuzzGagne()
    {
        var a = Nouveau();
        a.Recevoir("A", "Alice", 1);
        a.Recevoir("B", "Bob", 1);
        Assert.False(a.JoueurParti("A")); // aucun verrou n'a dû être levé
        var r = a.Traiter();
        Assert.Single(r);
        Assert.Equal(("B", ResultatBuzz.Gagne), r[0]);
        Assert.Equal("B", a.GagnantId);
    }

    [Fact]
    public void JoueurPartiEnAttente_TousSesBuzzSontRetiresSansChangerOrdre()
    {
        var a = Nouveau();
        a.Buzz("A", "Alice", 1);
        a.Recevoir("B", "Bob", 1);
        a.Recevoir("C", "Camille", 1);
        a.Recevoir("B", "Bob", 1);
        a.Recevoir("D", "Denis", 1);
        Assert.False(a.JoueurParti("B"));
        Assert.Equal("A", a.GagnantId);
        Assert.True(a.Repondre("A", 1));
        var r = a.Traiter();
        Assert.Equal(2, r.Count);
        Assert.Equal(("C", ResultatBuzz.Gagne), r[0]);
        Assert.Equal(("D", ResultatBuzz.Verrouille), r[1]);
    }

    [Fact]
    public void GagnantParti_SesBuzzEnAttenteSontRetiresEtLeVerrouTombe()
    {
        var a = Nouveau();
        a.Buzz("A", "Alice", 1);
        a.Recevoir("A", "Alice", 1);
        a.Recevoir("B", "Bob", 1);
        Assert.True(a.JoueurParti("A")); // retour historique : le gagnant a perdu le verrou
        Assert.False(a.EstVerrouille);
        var r = a.Traiter();
        Assert.Single(r);
        Assert.Equal(("B", ResultatBuzz.Gagne), r[0]);
    }

    [Fact]
    public void DepartSansBuzzNeChangePasLOrdreEtNeFermePasLaManche()
    {
        var a = Nouveau();
        a.Recevoir("A", "Alice", 1);
        a.Recevoir("B", "Bob", 1);
        Assert.False(a.JoueurParti("C"));
        var r = a.Traiter();
        Assert.Equal(2, r.Count);
        Assert.Equal(("A", ResultatBuzz.Gagne), r[0]);
        Assert.Equal(("B", ResultatBuzz.Verrouille), r[1]);
    }
}
