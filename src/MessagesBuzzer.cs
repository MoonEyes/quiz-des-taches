using System;
using System.Buffers.Binary;
using System.Text;

namespace AmongQuiz;

// Les quatre messages du buzzer et leur format en octets. Code pur : aucun envoi, aucune
// dépendance au jeu ni à Unity. Le transport (quel canal du jeu, quand envoyer) reste à écrire.
public abstract record MessageBuzzer
{
    private protected MessageBuzzer() { }
}

// Hôte vers tous. NE PORTE JAMAIS LA BONNE RÉPONSE : tout client pourrait la lire dans le message.
// Seul le site la connaît et ne la rend qu'après la réponse. N'ajouter ici aucun champ qui la donne.
public sealed record Manche(
    int Numero, int Rang, string Enonce, string ChoixA, string ChoixB, string ChoixC, string ChoixD) : MessageBuzzer;

// Joueur vers hôte. L'identité du joueur doit venir du transport, pas du message (falsifiable).
public sealed record Buzz(int Numero) : MessageBuzzer;

// Joueur vers hôte. Lettre de 'A' à 'D'.
public sealed record Reponse(int Numero, char Lettre) : MessageBuzzer;

// Hôte vers tous. Le gagnant suit ArbitreBuzzer (GagnantId, GagnantNom, RestantMs) :
// verrouillé exactement quand GagnantId est présent ; libre, le nom est nul et le temps vaut 0.
public sealed record Etat(
    int Numero, string GagnantId, string GagnantNom, bool Verrouille, long RestantMs) : MessageBuzzer;

// Format : [version][type][corps]. Entiers sur 4 octets en petit-boutiste. Texte : longueur en
// octets sur 2 octets, puis UTF-8. Texte facultatif : un octet de présence (0 ou 1), puis le texte.
//   Manche   numéro, rang, énoncé, choix A, B, C, D
//   Buzz     numéro
//   Réponse  numéro, lettre (1 octet ASCII)
//   État     numéro, verrouillé (0 ou 1), temps restant en ms, id facultatif, nom facultatif
public static class CodecBuzzer
{
    // Version et types sont propres à CE format, à l'intérieur de nos octets.
    // CE NE SONT PAS des identifiants RPC du jeu : ne jamais les passer au jeu comme tels.
    public const byte VersionFormat = 1;
    const byte TypeManche = 1;
    const byte TypeBuzz = 2;
    const byte TypeReponse = 3;
    const byte TypeEtat = 4;

    // Limites des textes en octets UTF-8, pas en caractères.
    public const int EnonceMaxOctets = 1000;
    public const int ChoixMaxOctets = 200;
    public const int IdMaxOctets = 128;
    public const int NomMaxOctets = 64;

    // Message complet : une manche dont tous les textes sont à leur limite, le plus grand cas possible.
    public const int TailleMaxOctets = 2 + 4 + 4 + (2 + EnonceMaxOctets) + 4 * (2 + ChoixMaxOctets);

    // Strict : lève sur un texte invalide au lieu de le remplacer en silence.
    static readonly UTF8Encoding Utf8 = new(false, true);

    // Lève ArgumentException pour tout message que Decoder refuserait.
    public static byte[] Encoder(MessageBuzzer message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        string defaut = Defaut(message);
        if (defaut != null) throw new ArgumentException(defaut, nameof(message));

        var e = new Ecrivain();
        e.Octet(VersionFormat);
        switch (message)
        {
            case Manche m:
                e.Octet(TypeManche);
                e.Entier(m.Numero);
                e.Entier(m.Rang);
                e.Texte(m.Enonce);
                e.Texte(m.ChoixA);
                e.Texte(m.ChoixB);
                e.Texte(m.ChoixC);
                e.Texte(m.ChoixD);
                break;
            case Buzz b:
                e.Octet(TypeBuzz);
                e.Entier(b.Numero);
                break;
            case Reponse r:
                e.Octet(TypeReponse);
                e.Entier(r.Numero);
                e.Octet((byte)r.Lettre);
                break;
            case Etat s:
                e.Octet(TypeEtat);
                e.Entier(s.Numero);
                e.Booleen(s.Verrouille);
                e.Entier((int)s.RestantMs);
                e.TexteFacultatif(s.GagnantId);
                e.TexteFacultatif(s.GagnantNom);
                break;
        }
        return e.Fini();
    }

    // Faux, sans exception et avec un message nul, pour tout ce qui n'est pas exactement un message valide.
    public static bool Decoder(byte[] octets, out MessageBuzzer message)
    {
        message = null;
        if (octets == null || octets.Length > TailleMaxOctets) return false;

        var l = new Lecteur(octets);
        if (!l.Octet(out byte version) || version != VersionFormat) return false;
        if (!l.Octet(out byte type) || !l.Entier(out int numero)) return false;

        MessageBuzzer lu;
        switch (type)
        {
            case TypeManche:
                if (!l.Entier(out int rang) || !l.Texte(EnonceMaxOctets, out string enonce)
                    || !l.Texte(ChoixMaxOctets, out string a) || !l.Texte(ChoixMaxOctets, out string b)
                    || !l.Texte(ChoixMaxOctets, out string c) || !l.Texte(ChoixMaxOctets, out string d)) return false;
                lu = new Manche(numero, rang, enonce, a, b, c, d);
                break;
            case TypeBuzz:
                lu = new Buzz(numero);
                break;
            case TypeReponse:
                if (!l.Octet(out byte lettre)) return false;
                lu = new Reponse(numero, (char)lettre);
                break;
            case TypeEtat:
                if (!l.Booleen(out bool verrouille) || !l.Entier(out int restant)
                    || !l.TexteFacultatif(IdMaxOctets, out string id)
                    || !l.TexteFacultatif(NomMaxOctets, out string nom)) return false;
                lu = new Etat(numero, id, nom, verrouille, restant);
                break;
            default:
                return false;
        }

        if (!l.Termine || Defaut(lu) != null) return false;
        message = lu;
        return true;
    }

    // Règles de contenu, communes aux deux sens pour qu'ils ne divergent pas. Nul si le message est valide.
    static string Defaut(MessageBuzzer message)
    {
        switch (message)
        {
            case Manche m:
                if (m.Numero < 0) return "numéro de manche négatif";
                if (m.Rang < 0) return "rang négatif";
                return DefautTexte(m.Enonce, EnonceMaxOctets, "énoncé")
                    ?? DefautTexte(m.ChoixA, ChoixMaxOctets, "choix A")
                    ?? DefautTexte(m.ChoixB, ChoixMaxOctets, "choix B")
                    ?? DefautTexte(m.ChoixC, ChoixMaxOctets, "choix C")
                    ?? DefautTexte(m.ChoixD, ChoixMaxOctets, "choix D");
            case Buzz b:
                return b.Numero < 0 ? "numéro de manche négatif" : null;
            case Reponse r:
                if (r.Numero < 0) return "numéro de manche négatif";
                return r.Lettre is < 'A' or > 'D' ? "lettre hors de A à D" : null;
            case Etat s:
                if (s.Numero < 0) return "numéro de manche négatif";
                if (s.RestantMs is < 0 or > int.MaxValue) return "temps restant hors limites";
                if (s.Verrouille != (s.GagnantId != null)) return "verrou et gagnant incohérents";
                if (!s.Verrouille) return s.GagnantNom != null || s.RestantMs != 0 ? "nom ou temps restant sans verrou" : null;
                return DefautTexte(s.GagnantId, IdMaxOctets, "identifiant du gagnant")
                    ?? (s.GagnantNom == null ? null : DefautTexte(s.GagnantNom, NomMaxOctets, "nom du gagnant"));
            default:
                return "type de message inconnu";
        }
    }

    static string DefautTexte(string texte, int maxOctets, string champ)
    {
        if (string.IsNullOrWhiteSpace(texte)) return $"{champ} vide";
        try
        {
            return Utf8.GetByteCount(texte) > maxOctets ? $"{champ} trop long ({maxOctets} octets au plus)" : null;
        }
        catch (EncoderFallbackException)
        {
            return $"{champ} non encodable en UTF-8";
        }
    }

    // Écrit un message déjà validé : aucun dépassement possible.
    sealed class Ecrivain
    {
        readonly byte[] tampon = new byte[TailleMaxOctets];
        int position;

        public void Octet(byte valeur) => tampon[position++] = valeur;

        public void Booleen(bool valeur) => Octet(valeur ? (byte)1 : (byte)0);

        public void Entier(int valeur)
        {
            BinaryPrimitives.WriteInt32LittleEndian(tampon.AsSpan(position), valeur);
            position += 4;
        }

        public void Texte(string texte)
        {
            int longueur = Utf8.GetBytes(texte, 0, texte.Length, tampon, position + 2);
            BinaryPrimitives.WriteUInt16LittleEndian(tampon.AsSpan(position), (ushort)longueur);
            position += 2 + longueur;
        }

        public void TexteFacultatif(string texte)
        {
            Booleen(texte != null);
            if (texte != null) Texte(texte);
        }

        public byte[] Fini() => tampon.AsSpan(0, position).ToArray();
    }

    // Chaque lecture vérifie les octets restants avant de lire ou d'allouer, et rend faux sinon.
    ref struct Lecteur
    {
        ReadOnlySpan<byte> reste;

        public Lecteur(byte[] octets) => reste = octets;

        public bool Termine => reste.IsEmpty;

        public bool Octet(out byte valeur)
        {
            valeur = 0;
            if (reste.IsEmpty) return false;
            valeur = reste[0];
            reste = reste[1..];
            return true;
        }

        public bool Booleen(out bool valeur)
        {
            bool lu = Octet(out byte brut) && brut <= 1;
            valeur = lu && brut == 1;
            return lu;
        }

        public bool Entier(out int valeur)
        {
            if (!BinaryPrimitives.TryReadInt32LittleEndian(reste, out valeur)) return false;
            reste = reste[4..];
            return true;
        }

        public bool Texte(int maxOctets, out string texte)
        {
            texte = null;
            if (!BinaryPrimitives.TryReadUInt16LittleEndian(reste, out ushort longueur)) return false;
            if (longueur > maxOctets || longueur > reste.Length - 2) return false;
            try
            {
                texte = Utf8.GetString(reste.Slice(2, longueur));
            }
            catch (DecoderFallbackException)
            {
                return false;
            }
            reste = reste[(2 + longueur)..];
            return true;
        }

        public bool TexteFacultatif(int maxOctets, out string texte)
        {
            texte = null;
            return Booleen(out bool present) && (!present || Texte(maxOctets, out texte));
        }
    }
}
