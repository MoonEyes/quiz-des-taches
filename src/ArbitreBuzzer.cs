using System;
using System.Collections.Generic;

namespace AmongQuiz;

public enum ResultatBuzz
{
    Gagne,          // premier buzz de la manche : verrou posé à son nom
    Verrouille,     // un autre joueur détient déjà le verrou
    DejaPasse,      // ce joueur a déjà eu son tour sur cette manche
    MancheInconnue, // aucune manche en cours, ou numéro périmé
    JoueurInvalide // identité absente ou blanche, pas un refus d'authentification
}

// Arbitre du buzzer, tenu par l'hôte. Classe pure : aucune dépendance au jeu ni à Unity,
// l'horloge est injectée. Les buzz sont traités dans l'ordre de réception chez l'hôte
// (pas d'horloge client), l'égalité de millisecondes est donc tranchée par cet ordre.
public sealed class ArbitreBuzzer
{
    public const int DureeVerrouParDefautMs = 10000;

    readonly Func<long> horlogeMs;
    readonly int dureeVerrouMs;
    readonly object verrou = new();
    readonly Queue<BuzzRecu> file = new();
    readonly HashSet<string> dejaPasses = new();

    int mancheCourante = -1;
    bool mancheOuverte;
    string gagnantId;
    string gagnantNom;
    long finVerrouMs;

    sealed class BuzzRecu
    {
        public string JoueurId;
        public string Nom;
        public int Manche;
        public ResultatBuzz Resultat;
    }

    public ArbitreBuzzer(Func<long> horlogeMs, int dureeVerrouMs = DureeVerrouParDefautMs)
    {
        if (horlogeMs == null) throw new ArgumentNullException(nameof(horlogeMs));
        if (dureeVerrouMs <= 0) throw new ArgumentOutOfRangeException(nameof(dureeVerrouMs));
        this.horlogeMs = horlogeMs;
        this.dureeVerrouMs = dureeVerrouMs;
    }

    public int Manche { get { lock (verrou) return mancheCourante; } }
    // Appelé sous verrou : observer une échéance ne consomme pas la transition de Tick.
    bool VerrouActif() => gagnantId != null && horlogeMs() < finVerrouMs;

    public bool EstVerrouille { get { lock (verrou) return VerrouActif(); } }
    public string GagnantId { get { lock (verrou) return VerrouActif() ? gagnantId : null; } }
    public string GagnantNom { get { lock (verrou) return VerrouActif() ? gagnantNom : null; } }

    // Millisecondes restantes avant la chute du verrou, 0 si libre.
    public long RestantMs
    {
        get
        {
            lock (verrou)
            {
                return gagnantId == null ? 0 : Math.Max(0, finVerrouMs - horlogeMs());
            }
        }
    }

    // Le gagnant et la durée doivent décrire le même instant, même à la
    // dernière milliseconde. Seul Tick ou une action consomme l'expiration.
    public Etat InstantaneEtat()
    {
        lock (verrou)
        {
            if (!mancheOuverte) return null;
            long restant = gagnantId == null ? 0 : finVerrouMs - horlogeMs();
            return restant > 0
                ? new Etat(mancheCourante, gagnantId, gagnantNom, true, restant)
                : new Etat(mancheCourante, null, null, false, 0);
        }
    }

    // Projection atomique pour l'affichage : ne consomme pas la transition observée par Tick().
    public (bool Visible, bool Verrouille, bool BoutonActif, string Texte)
        EtatAffichage(bool actif, string joueurId)
    {
        lock (verrou)
        {
            if (!actif || !mancheOuverte) return (false, false, false, null);

            bool encoreVerrouille = VerrouActif();
            if (encoreVerrouille) return (true, true, false, $"{gagnantNom} a buzzé");

            // À l'échéance, le dernier gagnant compte comme déjà passé sans modifier l'arbitre.
            bool peutBuzzer = !string.IsNullOrWhiteSpace(joueurId)
                && joueurId != gagnantId && !dejaPasses.Contains(joueurId);
            return (true, false, peutBuzzer, null);
        }
    }

    // Ouvre une manche : efface le verrou, la file et la liste des joueurs déjà passés.
    public void OuvrirManche(int numero)
    {
        lock (verrou)
        {
            mancheCourante = numero;
            mancheOuverte = true;
            file.Clear();
            Liberer();
            dejaPasses.Clear();
        }
    }

    // Ferme la manche (hôte parti, manche abandonnée) : les buzz suivants sont ignorés.
    public void FermerManche()
    {
        lock (verrou)
        {
            mancheOuverte = false;
            file.Clear();
            Liberer();
        }
    }

    // Met un buzz dans la file, dans l'ordre de réception. Rien n'est décidé avant Traiter().
    public void Recevoir(string joueurId, string nom, int manche)
    {
        // Sans identité, une demande ne peut pas obtenir ni libérer un verrou.
        // Le futur transport doit toujours authentifier l'identité valide.
        if (string.IsNullOrWhiteSpace(joueurId)) return;
        lock (verrou)
            file.Enqueue(new BuzzRecu { JoueurId = joueurId, Nom = nom, Manche = manche });
    }

    // Vide la file dans l'ordre et rend le résultat de chaque buzz.
    public IReadOnlyList<(string JoueurId, ResultatBuzz Resultat)> Traiter()
    {
        lock (verrou)
        {
            Expirer();
            var sortie = new List<(string, ResultatBuzz)>();
            while (file.Count > 0)
            {
                var b = file.Dequeue();
                sortie.Add((b.JoueurId, Decider(b)));
            }
            return sortie;
        }
    }

    // Raccourci : reçoit un buzz et le traite aussitôt.
    public ResultatBuzz Buzz(string joueurId, string nom, int manche)
    {
        // Ne pas vider la file ni consommer une échéance pour ce buzz invalide.
        if (string.IsNullOrWhiteSpace(joueurId)) return ResultatBuzz.JoueurInvalide;
        lock (verrou)
        {
            Recevoir(joueurId, nom, manche);
            ResultatBuzz dernier = ResultatBuzz.MancheInconnue;
            foreach (var r in Traiter()) dernier = r.Resultat;
            return dernier;
        }
    }

    // Réponse du gagnant : seul lui lève le verrou. Faux si ce n'est pas lui, si la manche est
    // périmée ou si le verrou est déjà tombé (réponse tardive, sans effet).
    public bool Repondre(string joueurId, int manche)
    {
        lock (verrou)
        {
            Expirer();
            if (!mancheOuverte || manche != mancheCourante || gagnantId == null || gagnantId != joueurId)
                return false;
            Liberer();
            return true;
        }
    }

    // Gagnant déconnecté : l'hôte lève le verrou. Faux s'il n'était pas le gagnant.
    public bool JoueurParti(string joueurId)
    {
        lock (verrou)
        {
            Expirer();
            // Un buzz reçu avant le départ mais encore en file n'a plus de joueur à servir.
            // Replacer seulement les autres buzz, dans le même ordre de réception.
            int nombre = file.Count;
            for (int i = 0; i < nombre; i++)
            {
                BuzzRecu b = file.Dequeue();
                if (b.JoueurId != joueurId) file.Enqueue(b);
            }
            if (gagnantId == null || gagnantId != joueurId) return false;
            Liberer();
            return true;
        }
    }

    // À appeler à chaque image : fait tomber le verrou au bout du délai. Vrai s'il vient de tomber.
    public bool Tick()
    {
        lock (verrou) return Expirer();
    }

    ResultatBuzz Decider(BuzzRecu b)
    {
        if (!mancheOuverte || b.Manche != mancheCourante) return ResultatBuzz.MancheInconnue;
        if (gagnantId != null) return ResultatBuzz.Verrouille;
        if (dejaPasses.Contains(b.JoueurId)) return ResultatBuzz.DejaPasse;
        gagnantId = b.JoueurId;
        gagnantNom = b.Nom;
        finVerrouMs = horlogeMs() + dureeVerrouMs;
        return ResultatBuzz.Gagne;
    }

    bool Expirer()
    {
        if (gagnantId == null || horlogeMs() < finVerrouMs) return false;
        Liberer();
        return true;
    }

    // Le joueur qui a eu le verrou ne rebuzze pas sur cette manche, qu'il ait répondu ou non.
    void Liberer()
    {
        if (gagnantId != null) dejaPasses.Add(gagnantId);
        gagnantId = null;
        gagnantNom = null;
        finVerrouMs = 0;
    }
}
