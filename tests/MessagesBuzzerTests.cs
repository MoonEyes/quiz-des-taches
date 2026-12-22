using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AmongQuiz;
using Xunit;

public class MessagesBuzzerTests
{
    const byte V = CodecBuzzer.VersionFormat;

    static readonly Manche MancheType = new(7, 3, "Où est né l'été ? 🎉", "Été", "Œuf 🥚", "Ça", "日本");
    static readonly Etat EtatVerrouille = new(7, "joueur-é", "Zoé 🚀", true, 9876);
    static readonly Etat EtatLibre = new(7, null, null, false, 0);

    static readonly MessageBuzzer[] Exemples =
    {
        MancheType, new Buzz(7), new Reponse(7, 'C'), EtatVerrouille, EtatLibre,
        new Etat(7, "A", null, true, 0)
    };

    public static IEnumerable<object[]> TousLesExemples() => Exemples.Select(m => new object[] { m });

    static void EstRefuse(byte[] octets)
    {
        Assert.False(CodecBuzzer.Decoder(octets, out var message));
        Assert.Null(message);
    }

    // Copie d'un message valide avec un octet remplacé.
    static byte[] Avec(MessageBuzzer message, int position, byte valeur)
    {
        var octets = CodecBuzzer.Encoder(message);
        octets[position] = valeur;
        return octets;
    }

    [Theory]
    [MemberData(nameof(TousLesExemples))]
    public void AllerRetour_RendLeMemeMessage(MessageBuzzer message)
    {
        Assert.True(CodecBuzzer.Decoder(CodecBuzzer.Encoder(message), out var relu));
        Assert.Equal(message, relu);
    }

    [Fact]
    public void Octets_FormatFigeEtPetitBoutiste()
    {
        Assert.Equal(new byte[] { 1, 2, 4, 3, 2, 1 }, CodecBuzzer.Encoder(new Buzz(0x01020304)));
        Assert.Equal(new byte[] { 1, 3, 5, 0, 0, 0, (byte)'D' }, CodecBuzzer.Encoder(new Reponse(5, 'D')));
        Assert.Equal(
            new byte[] { 1, 4, 5, 0, 0, 0, 1, 0x10, 0x27, 0, 0, 1, 1, 0, (byte)'A', 1, 2, 0, 0xC3, 0xA9 },
            CodecBuzzer.Encoder(new Etat(5, "A", "é", true, 10000)));
        Assert.Equal(
            new byte[]
            {
                1, 1, 5, 0, 0, 0, 2, 0, 0, 0, 1, 0, (byte)'Q',
                1, 0, (byte)'a', 1, 0, (byte)'b', 1, 0, (byte)'c', 1, 0, (byte)'d'
            },
            CodecBuzzer.Encoder(new Manche(5, 2, "Q", "a", "b", "c", "d")));
    }

    [Fact]
    public void NullOuVide_EstRefuse()
    {
        EstRefuse(null);
        EstRefuse(Array.Empty<byte>());
    }

    [Theory]
    [MemberData(nameof(TousLesExemples))]
    public void ChaqueTroncature_EstRefusee(MessageBuzzer message)
    {
        var octets = CodecBuzzer.Encoder(message);
        for (int n = 0; n < octets.Length; n++) EstRefuse(octets[..n]);
    }

    [Theory]
    [MemberData(nameof(TousLesExemples))]
    public void OctetEnTrop_EstRefuse(MessageBuzzer message)
    {
        var octets = CodecBuzzer.Encoder(message);
        EstRefuse(octets.Append((byte)0).ToArray());
        EstRefuse(octets.Append((byte)1).ToArray());
    }

    [Theory]
    [MemberData(nameof(TousLesExemples))]
    public void VersionInconnue_EstRefusee(MessageBuzzer message)
    {
        for (int v = 0; v <= 255; v++)
            if (v != V) EstRefuse(Avec(message, 0, (byte)v));
    }

    [Fact]
    public void TypeInconnu_EstRefuse()
    {
        for (int t = 0; t <= 255; t++)
            if (t < 1 || t > 4) EstRefuse(Avec(new Buzz(7), 1, (byte)t));
    }

    [Theory]
    [InlineData(0xFF, 0xFF, 0xFF)] // jamais permis en UTF-8
    [InlineData(0x80, 0x61, 0x61)] // continuation sans début
    [InlineData(0xC0, 0xAF, 0x61)] // forme trop longue
    [InlineData(0xED, 0xA0, 0x80)] // demi-codet isolé
    [InlineData(0x61, 0xE2, 0x82)] // caractère coupé
    public void Utf8Invalide_EstRefuse(byte a, byte b, byte c)
    {
        var manche = CodecBuzzer.Encoder(new Manche(1, 0, "abc", "a", "b", "c", "d"));
        new[] { a, b, c }.CopyTo(manche, 12);
        EstRefuse(manche);

        var id = CodecBuzzer.Encoder(new Etat(1, "abc", "abc", true, 5));
        new[] { a, b, c }.CopyTo(id, 14);
        EstRefuse(id);

        var nom = CodecBuzzer.Encoder(new Etat(1, "abc", "abc", true, 5));
        new[] { a, b, c }.CopyTo(nom, 20);
        EstRefuse(nom);
    }

    [Fact]
    public void LongueurEnorme_EstRefuseeSansAllouer()
    {
        var manche = CodecBuzzer.Encoder(MancheType);
        manche[10] = 0xFF;
        manche[11] = 0xFF;
        // Longueur permise par la limite, mais supérieure aux octets restants.
        var plausible = CodecBuzzer.Encoder(MancheType);
        plausible[10] = CodecBuzzer.EnonceMaxOctets & 0xFF;
        plausible[11] = CodecBuzzer.EnonceMaxOctets >> 8;

        foreach (var octets in new[] { manche, plausible })
        {
            EstRefuse(octets); // premier passage : compilation à la volée
            long avant = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) CodecBuzzer.Decoder(octets, out _);
            long parAppel = (GC.GetAllocatedBytesForCurrentThread() - avant) / 100;
            Assert.True(parAppel < 500, $"{parAppel} octets alloués par appel");
        }
    }

    [Fact]
    public void TableauPlusGrandQueLaLimite_EstRefuse()
    {
        var octets = new byte[CodecBuzzer.TailleMaxOctets + 1];
        CodecBuzzer.Encoder(MancheType).CopyTo(octets, 0);
        EstRefuse(octets);
    }

    [Fact]
    public void LettreHorsAD_EstRefusee()
    {
        for (int l = 0; l <= 255; l++)
        {
            var octets = Avec(new Reponse(7, 'A'), 6, (byte)l);
            if (l >= 'A' && l <= 'D')
            {
                Assert.True(CodecBuzzer.Decoder(octets, out var relu));
                Assert.Equal(new Reponse(7, (char)l), relu);
            }
            else EstRefuse(octets);
        }
        foreach (char l in new[] { '\0', '@', 'E', 'a', 'é', '\u0141' }) // \u0141 donne 'A' si on tronque à un octet
            Assert.Throws<ArgumentException>(() => CodecBuzzer.Encoder(new Reponse(7, l)));
    }

    [Theory]
    [MemberData(nameof(TousLesExemples))]
    public void NumeroNegatif_EstRefuse(MessageBuzzer message)
        => EstRefuse(Avec(message, 5, 0x80));

    [Fact]
    public void RangOuTempsNegatif_EstRefuse()
    {
        EstRefuse(Avec(MancheType, 9, 0x80));
        EstRefuse(Avec(EtatVerrouille, 10, 0x80));
    }

    [Fact]
    public void BooleenAutreQueZeroOuUn_EstRefuse()
    {
        int presenceNom = 11 + 1 + 2 + "joueur-é".Length + 1; // é prend deux octets
        for (int b = 2; b <= 255; b++)
        {
            EstRefuse(Avec(EtatVerrouille, 6, (byte)b));
            EstRefuse(Avec(EtatVerrouille, 11, (byte)b));
            EstRefuse(Avec(EtatVerrouille, presenceNom, (byte)b));
        }
        // Témoin : c'est bien l'octet de présence du nom, à 0 la suite est en trop.
        Assert.Equal(1, CodecBuzzer.Encoder(EtatVerrouille)[presenceNom]);
    }

    [Fact]
    public void EtatIncoherent_EstRefuseDesDeuxCotes()
    {
        // Octets fabriqués à la main, car l'encodeur refuse de les produire.
        EstRefuse(new byte[] { V, 4, 7, 0, 0, 0, 1, 5, 0, 0, 0, 0, 0 });                        // verrouillé sans gagnant
        EstRefuse(new byte[] { V, 4, 7, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, (byte)'A', 0 });       // gagnant sans verrou
        EstRefuse(new byte[] { V, 4, 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, (byte)'A' });       // nom sans gagnant
        EstRefuse(new byte[] { V, 4, 7, 0, 0, 0, 0, 5, 0, 0, 0, 0, 0 });                        // libre avec du temps restant
        EstRefuse(new byte[] { V, 4, 7, 0, 0, 0, 1, 5, 0, 0, 0, 1, 0, 0, 0 });                  // identifiant vide

        foreach (var etat in new[]
        {
            new Etat(7, null, null, true, 5), new Etat(7, "A", null, false, 0),
            new Etat(7, null, "Alice", false, 0), new Etat(7, null, null, false, 5),
            new Etat(7, "", null, true, 5)
        })
            Assert.Throws<ArgumentException>(() => CodecBuzzer.Encoder(etat));
    }

    [Fact]
    public void ValeursLimites_PassentEtUnDePlusEstRefuse()
    {
        string enonce = new('q', CodecBuzzer.EnonceMaxOctets), choix = new('c', CodecBuzzer.ChoixMaxOctets);
        string id = new('i', CodecBuzzer.IdMaxOctets), nom = new('n', CodecBuzzer.NomMaxOctets);
        var pleine = new Manche(int.MaxValue, int.MaxValue, enonce, choix, choix, choix, choix);
        var etatPlein = new Etat(int.MaxValue, id, nom, true, int.MaxValue);

        AllerRetour_RendLeMemeMessage(pleine);
        AllerRetour_RendLeMemeMessage(etatPlein);
        AllerRetour_RendLeMemeMessage(new Buzz(0));
        AllerRetour_RendLeMemeMessage(new Buzz(int.MaxValue));
        Assert.Equal(CodecBuzzer.TailleMaxOctets, CodecBuzzer.Encoder(pleine).Length);
        Assert.True(CodecBuzzer.Encoder(etatPlein).Length <= CodecBuzzer.TailleMaxOctets);

        foreach (var refuse in new MessageBuzzer[]
        {
            pleine with { Enonce = enonce + "q" }, pleine with { ChoixA = choix + "c" },
            pleine with { ChoixD = choix + "c" }, etatPlein with { GagnantId = id + "i" },
            etatPlein with { GagnantNom = nom + "n" }, etatPlein with { RestantMs = int.MaxValue + 1L },
            // La limite compte des octets : un é en prend deux.
            pleine with { Enonce = enonce[1..] + "é" }
        })
            Assert.Throws<ArgumentException>(() => CodecBuzzer.Encoder(refuse));
    }

    [Fact]
    public void TexteTropLongALaReception_EstRefuse()
    {
        // Nom d'un octet de trop, longueur annoncée exacte : seule la limite peut le refuser.
        int n = CodecBuzzer.NomMaxOctets + 1;
        var octets = new byte[] { V, 4, 7, 0, 0, 0, 1, 5, 0, 0, 0, 1, 1, 0, (byte)'A', 1, (byte)n, (byte)(n >> 8) }
            .Concat(Enumerable.Repeat((byte)'n', n)).ToArray();
        EstRefuse(octets);
    }

    [Fact]
    public void Encodeur_RefuseCeQueLeDecodeurRefuserait()
    {
        Assert.Throws<ArgumentNullException>(() => CodecBuzzer.Encoder(null));
        foreach (var refuse in new MessageBuzzer[]
        {
            new Buzz(-1), new Reponse(-1, 'A'), EtatLibre with { Numero = -1 }, MancheType with { Numero = -1 },
            MancheType with { Rang = -1 }, EtatVerrouille with { RestantMs = -1 },
            MancheType with { Enonce = null }, MancheType with { Enonce = " " },
            MancheType with { ChoixB = null }, MancheType with { ChoixC = "" },
            MancheType with { Enonce = "a\uD800" }, EtatVerrouille with { GagnantNom = "\uDC00b" }
        })
            Assert.Throws<ArgumentException>(() => CodecBuzzer.Encoder(refuse));

        var vide = CodecBuzzer.Encoder(new Manche(1, 0, " a", "a", "b", "c", "d"));
        vide[13] = (byte)' ';
        EstRefuse(vide); // énoncé fait d'espaces, refusé aussi à la réception
    }

    [Fact]
    public void Bruit_NeLeveJamaisEtToutCeQuiPasseSeReencodeALIdentique()
    {
        var hasard = new Random(20261222);
        int acceptes = 0, refuses = 0;
        for (int i = 0; i < 200_000; i++)
        {
            byte[] octets;
            if (i % 2 == 0)
            {
                octets = new byte[hasard.Next(0, 80)];
                hasard.NextBytes(octets);
                // En-tête souvent valide, sinon presque tout s'arrêterait au premier octet.
                if (i % 4 == 0 && octets.Length >= 2) { octets[0] = V; octets[1] = (byte)hasard.Next(1, 5); }
            }
            else
            {
                octets = CodecBuzzer.Encoder(Exemples[hasard.Next(Exemples.Length)]);
                for (int k = hasard.Next(1, 4); k > 0; k--)
                    octets[hasard.Next(octets.Length)] = (byte)hasard.Next(256);
            }

            if (CodecBuzzer.Decoder(octets, out var message))
            {
                acceptes++;
                Assert.Equal(octets, CodecBuzzer.Encoder(message));
            }
            else
            {
                refuses++;
                Assert.Null(message);
            }
        }
        // Le bruit doit avoir exercé les deux issues.
        Assert.True(acceptes > 1000 && refuses > 1000, $"{acceptes} acceptés, {refuses} refusés");
    }

    [Fact]
    public void Manche_NExposeAucunMembreDeBonneReponse()
    {
        const BindingFlags tout = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var permis = new[] { "Numero", "Rang", "Enonce", "ChoixA", "ChoixB", "ChoixC", "ChoixD" };

        // Liste fermée : tout ajout de donnée à Manche fait échouer ce test, quel que soit son nom.
        Assert.Equal(permis.OrderBy(n => n), typeof(Manche).GetProperties(tout)
            .Select(p => p.Name).Where(n => n != "EqualityContract").OrderBy(n => n));
        Assert.Equal(permis.Length, typeof(Manche).GetFields(tout).Length);
        Assert.Empty(typeof(MessageBuzzer).GetFields(tout));

        foreach (var membre in typeof(Manche).GetMembers(tout))
            foreach (var interdit in new[] { "bonne", "reponse", "juste", "correct", "solution", "verdict" })
                Assert.DoesNotContain(interdit, membre.Name, StringComparison.OrdinalIgnoreCase);
    }
}
