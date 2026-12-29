using AmongQuiz;
using Xunit;

public class ArbitreBuzzerInstantaneTests
{
    [Fact]
    public void LectureUniqueAuBordDeLEcheanceSansConsommerTick()
    {
        long temps = 0;
        var a = new ArbitreBuzzer(() => temps++);
        a.OuvrirManche(1);
        a.Buzz("A", "Alice", 1);
        temps = 9999;
        Assert.Equal(new Etat(1, "A", "Alice", true, 1), a.InstantaneEtat());
        Assert.Equal(10000L, temps);
        Assert.Equal(new Etat(1, null, null, false, 0), a.InstantaneEtat());
        Assert.True(a.Tick());
        Assert.False(a.Tick());
    }

    [Fact]
    public void InstantaneLisibleParLeCodec()
    {
        var a = new ArbitreBuzzer(() => 42, 350);
        a.OuvrirManche(3);
        a.Buzz("B", "Béa", 3);
        Assert.True(CodecBuzzer.Decoder(CodecBuzzer.Encoder(a.InstantaneEtat()), out var lu));
        Assert.Equal(new Etat(3, "B", "Béa", true, 350), lu);
    }

    [Fact]
    public void AucunEtatHorsMancheNiGagnantReporte()
    {
        var a = new ArbitreBuzzer(() => 0);
        Assert.Null(a.InstantaneEtat());
        a.OuvrirManche(1);
        a.Buzz("A", "Alice", 1);
        a.FermerManche();
        Assert.Null(a.InstantaneEtat());
        a.OuvrirManche(2);
        Assert.Equal(new Etat(2, null, null, false, 0), a.InstantaneEtat());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReponseOuDepartRendLaMain(bool reponse)
    {
        var a = new ArbitreBuzzer(() => 0);
        a.OuvrirManche(1);
        a.Buzz("A", "Alice", 1);
        Assert.True(reponse ? a.Repondre("A", 1) : a.JoueurParti("A"));
        Assert.Equal(new Etat(1, null, null, false, 0), a.InstantaneEtat());
    }
}
