using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using InnerNet;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace AmongQuiz;

[BepInPlugin(Id, "Quiz des tâches", "0.6.0")]
[BepInProcess("Among Us.exe")]
public class Plugin : BasePlugin
{
    public const string Id = "fr.amongquiz";
    public Harmony Harmony { get; } = new(Id);
    public static ManualLogSource Journal;

    public override void Load()
    {
        Journal = Log;
        SiteApi.Adresse = Config.Bind("Questions", "Adresse", "https://www.quiz-club.fr",
            "Site qui fournit les questions (API du mode solo, en invité). Vide = questions du mod seulement.").Value.Trim().TrimEnd('/');
        Questions.Charger();
        ClassInjector.RegisterTypeInIl2Cpp<QuizOverlay>();
        AddComponent<QuizOverlay>();
        Harmony.PatchAll();
        Log.LogInfo($"Quiz des tâches chargé : questions {(SiteApi.Actif ? "du site" : "locales")}, {Questions.Toutes.Count} locales en repli.");
    }
}

// Tampon de mod exigé par la politique d'Innersloth : affiché en haut à droite, partout.
[HarmonyPatch(typeof(ModManager), nameof(ModManager.LateUpdate))]
public static class TamponDeMod
{
    public static void Prefix(ModManager __instance) => __instance.ShowModStamp();
}

// Tant qu'une question attend sa réponse, aucun bouton du jeu ne reçoit de clic (ni la tâche cachée
// dessous, ni sa croix) : il faut répondre.
[HarmonyPatch(typeof(PassiveButtonManager), nameof(PassiveButtonManager.Update))]
public static class BloquerLesClicsSousLeQuiz
{
    public static bool Prefix() => !QuizOverlay.QuestionEnAttente();
}

// Règle 6 : en ligne, le quiz n'est permis qu'à celui qui a CRÉÉ la partie (pas à un invité devenu hôte
// après le départ de l'hôte, dont la valeur « publique » n'est pas sûre).
public static class Createur
{
    public static bool JAiCreeLaPartie;

    public static IEnumerable<System.Reflection.MethodBase> Methodes(string nom)
    {
        foreach (var t in new[] { typeof(InnerNetClient), typeof(AmongUsClient) })
            foreach (var m in AccessTools.GetDeclaredMethods(t))
                if (m.Name == nom) yield return m;
    }
}

[HarmonyPatch]
public static class QuandJeCreeUnePartie
{
    public static IEnumerable<System.Reflection.MethodBase> TargetMethods() => Createur.Methodes("HostGame");
    public static void Postfix() => Createur.JAiCreeLaPartie = true;
}

[HarmonyPatch]
public static class QuandJeRejoinsUnePartie
{
    // Pas JoinGame : l'hôte rejoint aussi sa propre partie avec. Seules les vraies entrées « partie d'un autre ».
    public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach (var nom in new[] { "CoJoinOnlinePublicGame", "CoJoinOnlineGameFromListing", "CoJoinOnlineGameFromCode", "CoJoinOnlineGameDirect" })
            foreach (var m in Createur.Methodes(nom)) yield return m;
    }
    public static void Postfix() { Createur.JAiCreeLaPartie = false; SignalDeLHote.HoteQuiAutorise = -1; }
}

[HarmonyPatch]
public static class QuandJeMeDeconnecte
{
    public static IEnumerable<System.Reflection.MethodBase> TargetMethods() => Createur.Methodes("DisconnectInternal");
    public static void Postfix() { Createur.JAiCreeLaPartie = false; SignalDeLHote.HoteQuiAutorise = -1; }
}

// Les invités ne savent pas de façon sûre si le lobby est public : c'est l'hôte créateur d'un lobby privé
// qui le leur dit, par une ligne dans le chat (pas de message réseau maison, que l'anti-triche pourrait refuser).
public static class SignalDeLHote
{
    public const string Active = "[Quiz des tâches] Questions activées pour les joueurs qui ont le mod.";
    public const string Desactive = "[Quiz des tâches] Questions désactivées : la partie est publique.";
    public static int HoteQuiAutorise = -1; // ClientId de l'hôte qui a annoncé un lobby privé ; -1 = personne
}

[HarmonyPatch(typeof(ChatController), nameof(ChatController.AddChat))]
public static class EcouterLHote
{
    public static void Postfix(PlayerControl sourcePlayer, string chatText)
    {
        var client = AmongUsClient.Instance;
        if (client == null || client.AmHost || sourcePlayer == null || sourcePlayer.OwnerId != client.HostId) return;
        if (chatText == SignalDeLHote.Active) SignalDeLHote.HoteQuiAutorise = client.HostId;
        else if (chatText == SignalDeLHote.Desactive) SignalDeLHote.HoteQuiAutorise = -1;
    }
}

// Les boutons de la carte de sabotage (ButtonBehavior) lisent la souris eux-mêmes, hors PassiveButtonManager :
// eux aussi attendent la réponse.
[HarmonyPatch(typeof(ButtonBehavior), nameof(ButtonBehavior.Update))]
public static class BloquerLesSabotagesSousLeQuiz
{
    public static bool Prefix() => !QuizOverlay.QuestionEnAttente();
}

[HarmonyPatch(typeof(ButtonBehavior), nameof(ButtonBehavior.ReceiveClick))]
public static class BloquerLesSabotagesSousLeQuizAuClic
{
    public static bool Prefix() => !QuizOverlay.QuestionEnAttente();
}

public class Question
{
    public string q { get; set; }
    public string[] choix { get; set; }
    public int bonne { get; set; }   // -1 : inconnue (question du site : le serveur la garde jusqu'à la réponse)
    public int rang = -1;            // rang dans la partie solo du site
    public bool duSite;
    public long? msRestants;         // temps décidé par le site ; null = sans chrono
}

// Questions locales : repli quand le site ne répond pas (ou si l'adresse est vide dans la config).
public static class Questions
{
    public static List<Question> Toutes = new();
    private static readonly System.Random Hasard = new();
    private static readonly List<int> DejaPosees = new();

    public static void Charger()
    {
        try
        {
            using var flux = typeof(Questions).Assembly.GetManifestResourceStream("questions.json");
            if (flux == null)
            {
                Plugin.Journal.LogError("questions.json introuvable dans le mod : aucune question locale.");
                return;
            }
            using var lecteur = new StreamReader(flux);
            Toutes = JsonSerializer.Deserialize<List<Question>>(lecteur.ReadToEnd()) ?? new();
            Toutes.RemoveAll(x => x == null || x.q == null || x.choix == null || x.choix.Length != 4 || x.bonne < 0 || x.bonne > 3);
        }
        catch (Exception e)
        {
            Toutes = new();
            Plugin.Journal.LogError($"questions.json illisible, aucune question locale : {e.Message}");
        }
    }

    // Tire une question pas encore posée ; quand tout est passé, on recommence.
    public static Question Suivante()
    {
        if (Toutes.Count == 0) return null;
        if (DejaPosees.Count >= Toutes.Count) DejaPosees.Clear();
        int i;
        do { i = Hasard.Next(Toutes.Count); } while (DejaPosees.Contains(i));
        DejaPosees.Add(i);
        return Toutes[i];
    }
}

// Questions du site, par l'API du mode solo, en invité (aucun compte, aucune donnée du joueur envoyée) :
//   POST /api/solo                    → { jeton } : une partie de 10 questions
//   GET  /api/solo/<jeton>            → la question en cours, SANS la bonne réponse ; la première lecture
//                                       démarre son temps dans la base (millisecondes_restantes, null = sans chrono)
//   POST /api/solo/<jeton>/repondre   → { juste, bonne_lettre } : la base juge, puis seulement rend la réponse
// Le site borne déjà les invités (100 parties par heure et par adresse).
public static class SiteApi
{
    public static string Adresse = "";
    public static bool Actif => !string.IsNullOrWhiteSpace(Adresse);

    private static readonly HttpClient Http = CreerClient();
    private static readonly SemaphoreSlim UnAppelALaFois = new(1, 1);
    private static string jeton;

    private static HttpClient CreerClient()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("AmongQuiz/0.6");
        return h;
    }

    private static StringContent Json(object corps) =>
        new(JsonSerializer.Serialize(corps), Encoding.UTF8, "application/json");

    private static async Task<string> NouvellePartie(CancellationToken annuler)
    {
        using var r = await Http.PostAsync($"{Adresse}/api/solo", Json(new { }), annuler);
        r.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("jeton").GetString();
    }

    public static async Task<Question> ProchaineQuestion()
    {
        // Délai GLOBAL de 5 s (verrou compris), pas 6 s par appel : le joueur ne reste jamais longtemps voilé.
        using var delai = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await UnAppelALaFois.WaitAsync(delai.Token);
        try
        {
            for (int essai = 0; essai < 4; essai++)
            {
                jeton ??= await NouvellePartie(delai.Token);
                using var r = await Http.GetAsync($"{Adresse}/api/solo/{jeton}", delai.Token);
                if (r.StatusCode == HttpStatusCode.NotFound) { jeton = null; continue; } // partie effacée (24 h)
                r.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
                var racine = doc.RootElement;
                if (racine.TryGetProperty("termine", out var fini) && fini.ValueKind == JsonValueKind.True) { jeton = null; continue; }

                var q = racine.GetProperty("question");
                long? ms = racine.TryGetProperty("millisecondes_restantes", out var m) && m.ValueKind == JsonValueKind.Number
                    ? m.GetInt64() : null;
                int rang = q.GetProperty("rang").GetInt32();
                if (ms is <= 500) { await RepondreSansVerrou(rang, -1, delai.Token); continue; } // déjà écoulée : on passe à la suivante

                var texte = q.GetProperty("question").GetString();
                var choix = new[]
                {
                    q.GetProperty("answer_a").GetString(), q.GetProperty("answer_b").GetString(),
                    q.GetProperty("answer_c").GetString(), q.GetProperty("answer_d").GetString(),
                };
                if (string.IsNullOrWhiteSpace(texte) || Array.Exists(choix, string.IsNullOrWhiteSpace))
                    throw new Exception("question incomplète renvoyée par le site");
                return new Question
                {
                    q = texte,
                    choix = choix,
                    bonne = -1, rang = rang, duSite = true, msRestants = ms,
                };
            }
            throw new Exception("pas de question disponible après 4 essais");
        }
        finally { UnAppelALaFois.Release(); }
    }

    // choix -1 = pas de réponse (temps écoulé, ou tâche quittée avant de répondre).
    public static async Task<(bool juste, int bonne)> Repondre(int rang, int choix)
    {
        using var delai = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await UnAppelALaFois.WaitAsync(delai.Token);
        try { return await RepondreSansVerrou(rang, choix, delai.Token); }
        finally { UnAppelALaFois.Release(); }
    }

    private static async Task<(bool juste, int bonne)> RepondreSansVerrou(int rang, int choix, CancellationToken annuler)
    {
        if (jeton == null) throw new Exception("aucune partie en cours sur le site");
        string lettre = choix < 0 ? "" : ((char)('A' + choix)).ToString();
        using var r = await Http.PostAsync($"{Adresse}/api/solo/{jeton}/repondre", Json(new { rang, lettre }), annuler);
        r.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var racine = doc.RootElement;
        bool juste = racine.TryGetProperty("juste", out var j) && j.ValueKind == JsonValueKind.True;
        int bonne = -1;
        if (racine.TryGetProperty("bonne_lettre", out var b) && b.ValueKind == JsonValueKind.String)
        {
            var s = b.GetString();
            if (!string.IsNullOrEmpty(s)) bonne = char.ToUpperInvariant(s[0]) - 'A';
        }
        return (juste, bonne is >= 0 and <= 3 ? bonne : -1);
    }
}

// Une question s'affiche quand on ouvre une tâche normale (jamais un sabotage, une porte, les caméras…).
// Pendant la question, la tâche est gelée (son Update est coupé) et cachée par un voile.
// Bonne réponse : la tâche se dégèle et se joue normalement.
// Mauvaise réponse ou temps écoulé : la tâche se ferme, on pourra réessayer en la rouvrant. Pas de bouton Passer.
public class QuizOverlay : MonoBehaviour
{
    public QuizOverlay(IntPtr ptr) : base(ptr) { }

    private static Question question;
    private static bool chargement;     // question du site demandée, pas encore arrivée
    private static bool repondu;        // le joueur a répondu (ou le temps s'est écoulé)
    private static bool verification;   // réponse envoyée au site, verdict attendu
    private int choix = -1;             // -1 = temps écoulé
    private bool juste, connexionPerdue;
    private int tour;                   // invalide les réponses du site arrivées trop tard
    private float decideA, dureeAffichee, finQuestion = -1f, dureeQuestion, debutChargement;
    private const float AttenteMaxDuSite = 4f;
    private Minigame jeuSuivi;          // le mini-jeu ouvert que l'on surveille
    private PlayerTask tacheSuivie;     // sa tâche, une fois trouvée
    private float ouvertA;              // quand il s'est ouvert
    private const float AttenteMaxDeLaTache = 1f; // la tâche peut n'être connue que quelques images plus tard
    private readonly List<MonoBehaviour> jeuxGeles = new(); // conteneur + écran intérieur (Airship), ou carte de sabotage
    private bool carteEnCours;          // la question en cours est celle de la carte de sabotage
    private bool carteOuverteAvant;     // carte de sabotage ouverte à l'image précédente
    private readonly HashSet<(uint, int)> etapesReussies = new(); // (PlayerTask.Id, étape) : une question par étape, pas deux pour la même
    private static readonly ConcurrentQueue<Action> AuFilPrincipal = new(); // Unity ne se touche que sur son fil
    private const float DureeSiJuste = 1.2f, DureeSiFaux = 2.4f;

    // Jamais en partie publique. En ligne : le créateur d'un lobby privé, qui connaît l'état public/privé
    // de façon sûre, et les invités à qui il l'a annoncé dans le chat, tant qu'il reste l'hôte.
    private static bool QuizAutorise()
    {
        var client = AmongUsClient.Instance;
        if (client == null) return false;
        if (client.NetworkMode == NetworkModes.LocalGame || client.NetworkMode == NetworkModes.FreePlay) return true;
        if (Createur.JAiCreeLaPartie && client.AmHost && !client.IsGamePublic) return true;
        return !client.AmHost && SignalDeLHote.HoteQuiAutorise >= 0 && client.HostId == SignalDeLHote.HoteQuiAutorise;
    }

    // Hôte créateur d'un lobby privé en ligne : annonce le quiz dans le chat du lobby, de nouveau à chaque
    // arrivée (le chat n'est pas rejoué aux nouveaux), et le retire si le lobby devient public.
    private bool annonce;
    private int joueursAuLobby;
    private float annoncerA = -1f;
    private const float AttenteDuNouveauVenu = 2f; // le temps qu'il charge le lobby et son chat

    private void AnnoncerAuxInvites()
    {
        var client = AmongUsClient.Instance;
        var moi = PlayerControl.LocalPlayer;
        if (client == null || moi == null || client.NetworkMode != NetworkModes.OnlineGame || !client.AmHost || !Createur.JAiCreeLaPartie)
        {
            annonce = false; joueursAuLobby = 0; annoncerA = -1f;
            return;
        }
        if (client.IsGamePublic)
        {
            if (annonce) moi.RpcSendChat(SignalDeLHote.Desactive);
            annonce = false; annoncerA = -1f;
            return;
        }
        if (LobbyBehaviour.Instance == null) return; // en partie, le chat ne s'ouvre qu'en réunion : on annonce au lobby
        int n = PlayerControl.AllPlayerControls.Count;
        if ((!annonce || n > joueursAuLobby) && annoncerA < 0f) annoncerA = Time.time + AttenteDuNouveauVenu;
        joueursAuLobby = n;
        if (annoncerA >= 0f && Time.time >= annoncerA)
        {
            moi.RpcSendChat(SignalDeLHote.Active);
            annonce = true; annoncerA = -1f;
        }
    }

    // Tant que la question n'est pas tranchée, les boutons du jeu ne reçoivent rien.
    public static bool QuestionEnAttente() => chargement || (question != null && (!repondu || verification));

    private static bool ChatOuvert()
    {
        var hud = HudManager.Instance;
        return hud != null && hud.Chat != null && hud.Chat.IsOpenOrOpening;
    }

    // La tâche d'un mini-jeu : sur l'écran ouvert, sur son conteneur, sinon par la console utilisée
    // (poubelles Airship/Fungle, guimauves : MyTask n'est pas toujours rempli là où on regarde).
    private static PlayerTask TacheDe(Minigame racine, Minigame instance)
    {
        var joueur = PlayerControl.LocalPlayer;
        foreach (var m in new[] { instance, racine })
        {
            if (m == null) continue;
            if (m.MyTask != null) return m.MyTask;
            var console = m.Console;
            if (console != null && joueur != null)
            {
                var t = console.FindTask(joueur);
                if (t != null) return t;
            }
        }
        return null;
    }

    // Une tâche normale à soi : pas un sabotage, pas une porte, pas les caméras ni l'admin (pas de tâche).
    private static bool EstUneTacheNormale(PlayerTask tache)
    {
        if (tache == null) return false;
        if (tache.TryCast<SabotageTask>() != null) return false;
        return tache.TryCast<NormalPlayerTask>() != null;
    }

    // Tâche à plusieurs étapes (télécharger puis envoyer, carburant, ordures…) : chaque étape a sa question.
    private static (uint, int) Etape(PlayerTask tache) => (tache.Id, tache.TryCast<NormalPlayerTask>()?.TaskStep ?? 0);

    // Plus d'Update : la tâche ne lit plus ni souris, ni clavier, ni manette. Son animation d'ouverture
    // (coroutine) continue : on ne touche pas à sa position.
    private void Geler(MonoBehaviour jeu)
    {
        if (jeu == null || jeuxGeles.Contains(jeu)) return;
        jeu.enabled = false;
        jeuxGeles.Add(jeu);
    }

    private void Degeler()
    {
        foreach (var jeu in jeuxGeles)
            if (jeu != null) jeu.enabled = true;
        jeuxGeles.Clear();
    }

    private static bool SeFerme(Minigame jeu) => jeu.amClosing != Minigame.CloseState.None;

    // Les tâches à plusieurs écrans (Airship) ouvrent un écran intérieur : on suit toujours le conteneur.
    private static Minigame Racine(Minigame jeu)
    {
        if (jeu == null) return null;
        var parent = jeu.MultistageMinigameParent;
        return parent != null ? parent : jeu;
    }

    // Lance une tâche en arrière-plan ; son résultat est appliqué sur le fil de Unity, et ignoré
    // si entre-temps la question a changé (tour différent).
    private void EnArrierePlan<T>(Task<T> tache, Action<T> siReussi, Action siEchec, Action<T> siPerime = null)
    {
        int t = tour;
        tache.ContinueWith(fin => AuFilPrincipal.Enqueue(() =>
        {
            if (t != tour)
            {
                if (fin.IsCompletedSuccessfully) siPerime?.Invoke(fin.Result);
                return;
            }
            if (fin.IsCompletedSuccessfully) siReussi(fin.Result);
            else
            {
                Plugin.Journal.LogWarning($"Site injoignable : {fin.Exception?.GetBaseException().Message}");
                siEchec();
            }
        }));
    }

    private void Oublier()
    {
        // Question du site quittée sans réponse : on la clôt au site, sinon la suivante démarrerait déjà entamée.
        if (question != null && question.duSite && !repondu)
        {
            var rang = question.rang;
            _ = SiteApi.Repondre(rang, -1).ContinueWith(_ => { });
        }
        Degeler();
        question = null;
        chargement = repondu = verification = connexionPerdue = carteEnCours = false;
        finQuestion = -1f;
        tour++;
    }

    private void Demarrer(Question q)
    {
        question = q;
        repondu = verification = connexionPerdue = false;
        choix = -1;
        if (q.msRestants.HasValue)
        {
            dureeQuestion = q.msRestants.Value / 1000f;
            finQuestion = Time.time + dureeQuestion;
        }
        else finQuestion = -1f;
    }

    private void DemanderUneQuestion(MonoBehaviour jeu)
    {
        Geler(jeu);
        if (!SiteApi.Actif) { DemarrerLocale(); return; }
        chargement = true;
        debutChargement = Time.time;
        EnArrierePlan(SiteApi.ProchaineQuestion(),
            q => { chargement = false; Demarrer(q); },
            () => { chargement = false; DemarrerLocale(); },
            // Tâche quittée (ou chargement abandonné) avant l'arrivée : on clôt cette question au site.
            q => _ = SiteApi.Repondre(q.rang, -1).ContinueWith(_ => { }));
    }

    private void DemarrerLocale()
    {
        var q = Questions.Suivante();
        if (q == null) { Oublier(); return; }
        Demarrer(q);
    }

    public void Update()
    {
        while (AuFilPrincipal.TryDequeue(out var action))
        {
            try { action(); }
            catch (Exception e) { Plugin.Journal.LogError($"Quiz : {e.Message}"); }
        }

        AnnoncerAuxInvites();

        // Le site tarde : au bout de 4 s, question locale (la réponse tardive sera ignorée grâce au tour).
        if (chargement && Time.time - debutChargement > AttenteMaxDuSite)
        {
            tour++;
            chargement = false;
            DemarrerLocale();
        }

        // Hors partie : on repart de zéro pour la prochaine.
        if (ShipStatus.Instance == null) etapesReussies.Clear();

        bool actif = question != null || chargement;

        // Par prudence : jamais de voile ni de blocage pendant une réunion.
        if (actif && MeetingHud.Instance != null) { Oublier(); jeuSuivi = null; }

        var instance = Minigame.Instance;
        var jeu = Racine(instance);

        // Le mini-jeu a été fermé (réunion, mort, sabotage, Échap…) ou est en train de se fermer :
        // la question part avec lui.
        // ReferenceEquals : une tâche détruite d'un coup vaut « null » pour Unity, on doit quand même la voir partir.
        if (!ReferenceEquals(jeuSuivi, null) && (jeuSuivi == null || jeu != jeuSuivi || SeFerme(jeuSuivi)))
        {
            Oublier();
            jeuSuivi = null;
            if (jeu != null && SeFerme(jeu)) return;
        }

        // Nouveau mini-jeu ouvert.
        if (jeu != null && jeu != jeuSuivi && !SeFerme(jeu) && MeetingHud.Instance == null)
        {
            jeuSuivi = jeu;
            tacheSuivie = null;
            ouvertA = Time.time;
        }

        // Sa tâche : cherchée à chaque image tant qu'elle n'est pas trouvée (écran intérieur ouvert une image après
        // le conteneur), puis une question si c'est une tâche normale dont cette étape n'est pas déjà réussie.
        if (jeu != null && jeu == jeuSuivi && tacheSuivie == null && question == null && !chargement
            && Time.time - ouvertA < AttenteMaxDeLaTache && !SeFerme(jeu) && MeetingHud.Instance == null)
        {
            tacheSuivie = TacheDe(jeu, instance);
            if (tacheSuivie != null)
            {
                bool demander = QuizAutorise() && EstUneTacheNormale(tacheSuivie) && !etapesReussies.Contains(Etape(tacheSuivie));
                Plugin.Journal.LogInfo($"Tâche ouverte : {tacheSuivie.TaskType} étape {Etape(tacheSuivie).Item2} ({jeu.GetIl2CppType().Name}) : {(demander ? "question" : "pas de question")}");
                if (demander) DemanderUneQuestion(jeu);
            }
        }

        // Imposteur : une question à chaque ouverture de la carte de sabotage. Juste : il sabote tant qu'elle
        // reste ouverte. Faux : elle se ferme. Fermée pendant la question : la question part avec elle.
        var carte = MapBehaviour.Instance;
        bool carteDeSabotage = carte != null && carte.IsOpen && carte.infectedOverlay != null && carte.infectedOverlay.gameObject.activeSelf;
        if (carteEnCours && !carteDeSabotage) Oublier();
        if (carteDeSabotage && !carteOuverteAvant && question == null && !chargement && jeuSuivi == null
            && QuizAutorise() && MeetingHud.Instance == null)
        {
            Plugin.Journal.LogInfo("Carte de sabotage ouverte : question");
            DemanderUneQuestion(carte.infectedOverlay);
            carteEnCours = true;
        }
        carteOuverteAvant = carteDeSabotage;

        actif = question != null || chargement;

        // Écran intérieur d'une tâche à étapes ouvert pendant la question : gelé lui aussi.
        if (actif && !repondu && instance != null && instance != jeu) Geler(instance);

        // Revérifié à chaque image : si la partie devient publique, le quiz disparaît et la tâche revient.
        if (actif && !QuizAutorise()) Oublier();

        if (question == null || verification) return;

        // Après la réponse, on laisse lire le résultat, puis on applique la décision.
        if (repondu)
        {
            if (Time.time < decideA) return;
            var tache = tacheSuivie;
            bool ouvrir = juste, pourLaCarte = carteEnCours;
            Oublier();
            if (pourLaCarte)
            {
                if (!ouvrir && MapBehaviour.Instance != null) MapBehaviour.Instance.Close();
            }
            else if (ouvrir)
            {
                if (tache != null) etapesReussies.Add(Etape(tache));
            }
            else if (jeuSuivi != null && !SeFerme(jeuSuivi))
            {
                jeuSuivi.Close();
            }
            return;
        }

        // Le temps est celui du site : écoulé, c'est une réponse vide (le site la compte fausse).
        if (finQuestion > 0f && Time.time >= finQuestion) { Repondre(-1); return; }

        if (ChatOuvert()) return;
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) Repondre(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) Repondre(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) Repondre(2);
        else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) Repondre(3);
    }

    private void Repondre(int i)
    {
        if (question == null || repondu) return;
        repondu = true;
        choix = i;
        if (!question.duSite)
        {
            Trancher(i >= 0 && i == question.bonne);
            return;
        }
        verification = true;
        var q = question;
        EnArrierePlan(SiteApi.Repondre(q.rang, i),
            verdict => { verification = false; q.bonne = verdict.bonne; Trancher(verdict.juste); },
            () => { verification = false; connexionPerdue = true; Trancher(false); }); // site muet : tâche fermée, sans pénalité
    }

    private void Trancher(bool estJuste)
    {
        juste = estJuste;
        dureeAffichee = juste ? DureeSiJuste : DureeSiFaux;
        decideA = Time.time + dureeAffichee;
    }

    // Couleurs Quiz Club (app/globals.css du site) : nuit, bordure, électrique, cyan, rose. Aucun nom ni lien (règle 5).
    private static readonly Color Nuit = Hex(0x08, 0x08, 0x17);
    private static readonly Color Surface = Hex(0x11, 0x11, 0x26);
    private static readonly Color Bordure = Hex(0x2e, 0x2e, 0x52);
    private static readonly Color Electrique = Hex(0x25, 0x63, 0xeb);
    private static readonly Color ElectriqueClair = Hex(0x3b, 0x82, 0xf6);
    private static readonly Color Cyan = Hex(0x22, 0xd3, 0xee);
    private static readonly Color Rose = Hex(0xf4, 0x72, 0xb6);
    private static readonly Color Gris = Hex(0x8b, 0x8b, 0xae);

    private static Color Hex(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1f);

    // Le constructeur RectOffset(4 entiers) est retiré du jeu : on passe par les propriétés.
    private static RectOffset Marge(int g, int d, int h, int b)
    {
        var o = new RectOffset();
        o.left = g; o.right = d; o.top = h; o.bottom = b;
        return o;
    }

    private Texture2D texVoile, texPanneau, texBouton, texBoutonSurvol, texBoutonAppui, texJuste, texFaux, texEteint,
        texPuce, texPuceSombre, texPiste, texBarreCyan, texBarreRose;
    private GUIStyle voile, piste, barreCyan, barreRose, panneau, boutonNeutre, boutonJuste, boutonFaux, boutonEteint, puce, puceSombre,
        boutonAttente, surtitre, titre, resultat, aide, mention;

    // Rectangle arrondi dessiné pixel par pixel (bord anticrénelé), découpé en 9 morceaux par GUIStyle.border.
    private static Texture2D Arrondi(Color fond, Color bord, int rayon, int epaisseur)
    {
        int t = rayon * 2 + 4;
        var tex = new Texture2D(t, t, TextureFormat.RGBA32, false);
        tex.hideFlags = HideFlags.HideAndDontSave; // survit aux changements de scène
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int py = 0; py < t; py++)
            for (int px = 0; px < t; px++)
            {
                var p = new Vector2(px + 0.5f, py + 0.5f);
                var c = new Vector2(Mathf.Clamp(p.x, rayon, t - rayon), Mathf.Clamp(p.y, rayon, t - rayon));
                float dedans = rayon - Vector2.Distance(p, c); // distance au bord extérieur
                var couleur = epaisseur > 0 ? Color.Lerp(bord, fond, Mathf.Clamp01(dedans - epaisseur + 0.5f)) : fond;
                couleur.a *= Mathf.Clamp01(dedans + 0.5f);
                tex.SetPixel(px, py, couleur);
            }
        tex.Apply();
        return tex;
    }

    private static GUIStyle StyleFond(Texture2D fond, Color texte, int rayon, int taille)
    {
        var s = new GUIStyle(GUI.skin.label)
        {
            fontSize = taille, fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.MiddleLeft,
            border = Marge(rayon + 1, rayon + 1, rayon + 1, rayon + 1),
            padding = Marge(58, 14, 6, 6), // place pour la puce du numéro, à gauche
        };
        s.normal.background = fond;
        s.normal.textColor = texte;
        return s;
    }

    private static GUIStyle Fond(Texture2D tex, int bord)
    {
        var s = new GUIStyle(GUI.skin.box) { border = Marge(bord, bord, bord, bord), padding = Marge(0, 0, 0, 0) };
        s.normal.background = tex;
        return s;
    }

    private static GUIStyle StyleTexte(int taille, FontStyle graisse, Color couleur)
    {
        var s = new GUIStyle(GUI.skin.label) { fontSize = taille, fontStyle = graisse, wordWrap = true, alignment = TextAnchor.MiddleCenter };
        s.normal.textColor = couleur;
        return s;
    }

    private void CreerLesStyles()
    {
        // Recréés si Unity a détruit les textures (retour au menu, déchargement).
        if (titre != null && texPanneau != null && texBouton != null && texVoile != null) return;
        const int r = 12;
        var couleurVoile = Nuit; couleurVoile.a = 0.88f;
        texVoile = Arrondi(couleurVoile, couleurVoile, 1, 0);
        texPanneau = Arrondi(Nuit, Bordure, 18, 2);
        texBouton = Arrondi(Electrique, Electrique, r, 0);
        texBoutonSurvol = Arrondi(Cyan, Cyan, r, 0);
        texBoutonAppui = Arrondi(ElectriqueClair, ElectriqueClair, r, 0);
        texJuste = Arrondi(Cyan, Cyan, r, 0);
        texFaux = Arrondi(Rose, Rose, r, 0);
        texEteint = Arrondi(Surface, Bordure, r, 2);
        var claire = Color.white; claire.a = 0.22f;
        var sombre = Nuit; sombre.a = 0.25f;
        texPuce = Arrondi(claire, claire, 8, 0);
        texPuceSombre = Arrondi(sombre, sombre, 8, 0);
        texPiste = Arrondi(Surface, Surface, 3, 0);
        texBarreCyan = Arrondi(Cyan, Cyan, 3, 0);
        texBarreRose = Arrondi(Rose, Rose, 3, 0);

        // GUI.DrawTexture et Event.current sont retirés de ce jeu (« Method unstripping failed ») :
        // tout se dessine avec GUI.Box / GUI.Label et un fond, et la souris se lit par Input.
        voile = Fond(texVoile, 1);
        piste = Fond(texPiste, 3);
        barreCyan = Fond(texBarreCyan, 3);
        barreRose = Fond(texBarreRose, 3);
        panneau = new GUIStyle(GUI.skin.box) { border = Marge(19, 19, 19, 19) };
        panneau.normal.background = texPanneau;

        boutonNeutre = StyleFond(texBouton, Color.white, r, 19);
        boutonNeutre.hover.background = texBoutonSurvol;
        boutonNeutre.hover.textColor = Nuit;
        boutonNeutre.active.background = texBoutonAppui;
        boutonNeutre.active.textColor = Color.white;
        boutonJuste = StyleFond(texJuste, Nuit, r, 19);
        boutonFaux = StyleFond(texFaux, Nuit, r, 19);
        boutonEteint = StyleFond(texEteint, Gris, r, 19);
        boutonAttente = StyleFond(texBoutonAppui, Color.white, r, 19);

        puce = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, border = Marge(9, 9, 9, 9) };
        puce.normal.background = texPuce;
        puce.normal.textColor = Color.white;
        puceSombre = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, border = Marge(9, 9, 9, 9) };
        puceSombre.normal.background = texPuceSombre;
        puceSombre.normal.textColor = Nuit;

        surtitre = StyleTexte(13, FontStyle.Bold, Cyan);
        titre = StyleTexte(26, FontStyle.Bold, Color.white);
        resultat = StyleTexte(19, FontStyle.Bold, Color.white);
        aide = StyleTexte(14, FontStyle.Normal, Gris);
        mention = StyleTexte(11, FontStyle.Normal, Gris);
    }

    public void OnGUI()
    {
        if (question == null && !chargement) return;
        CreerLesStyles();

        // Voile sur tout l'écran : la tâche gelée derrière ne se voit plus.
        GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "", voile);

        float l = Mathf.Min(680f, Screen.width - 40f), h = 360f;
        var cadre = new Rect((Screen.width - l) / 2f, (Screen.height - h) / 2f, l, h);
        float x = cadre.x, y = cadre.y, m = 28f;
        GUI.Box(cadre, "", panneau);
        GUI.Label(new Rect(x + m, y + 22, l - 2 * m, 18), "RÉPONDS POUR OUVRIR LA TÂCHE", surtitre);
        GUI.Label(new Rect(x + m, y + h - 28, l - 2 * m, 18), "Mod non officiel, non affilié à Among Us ni à Innersloth LLC.", mention);

        if (question == null)
        {
            GUI.Label(new Rect(x + m, y + 140, l - 2 * m, 40), "Chargement de la question…", titre);
            return;
        }

        GUI.Label(new Rect(x + m, y + 46, l - 2 * m, 76), question.q, titre);

        // Pas de bouton « Passer » : il faut répondre (décision du projet, 08/12/2026).
        float bl = (l - 2 * m - 14) / 2f, bh = 56f;
        for (int i = 0; i < 4; i++)
        {
            var r = new Rect(x + m + (i % 2) * (bl + 14), y + 136 + (i / 2) * (bh + 12), bl, bh);
            string texte = question.choix[i];
            bool sombre;
            if (!repondu)
            {
                if (GUI.Button(r, texte, boutonNeutre)) Repondre(i);
                var souris = Input.mousePosition;
                sombre = r.Contains(new Vector2(souris.x, Screen.height - souris.y)); // au survol, le bouton devient cyan
            }
            else if (verification)
            {
                GUI.Label(r, texte, i == choix ? boutonAttente : boutonEteint);
                sombre = false;
            }
            else
            {
                var style = i == question.bonne ? boutonJuste : i == choix ? (juste ? boutonJuste : boutonFaux) : boutonEteint;
                GUI.Label(r, texte, style);
                sombre = i == question.bonne || i == choix;
            }
            // Puce du numéro : la touche du clavier à presser.
            GUI.Label(new Rect(r.x + 12, r.y + (bh - 32) / 2f, 32, 32), (i + 1).ToString(), sombre ? puceSombre : puce);
        }

        float yb = y + 136 + 2 * (bh + 12) + 10;
        var zone = new Rect(x + m + 80, yb + 30, l - 2 * m - 160, 6);
        if (!repondu)
        {
            GUI.Label(new Rect(x + m, yb, l - 2 * m, 24), "Clique sur une réponse ou appuie sur 1, 2, 3, 4", aide);
            // Temps de la question, décidé par le site (rien à afficher pour une question sans chrono).
            if (finQuestion > 0f && dureeQuestion > 0f)
            {
                float reste = Mathf.Clamp01((finQuestion - Time.time) / dureeQuestion);
                GUI.Box(zone, "", piste);
                if (reste > 0.02f) GUI.Box(new Rect(zone.x, zone.y, zone.width * reste, zone.height), "", reste > 0.25f ? barreCyan : barreRose);
            }
        }
        else if (verification)
        {
            GUI.Label(new Rect(x + m, yb, l - 2 * m, 24), "Vérification…", aide);
        }
        else
        {
            string quoi = carteEnCours ? "la carte" : "la tâche";
            string message = connexionPerdue ? $"Site injoignable : {quoi} se ferme, réessaie."
                : juste ? (carteEnCours ? "Bonne réponse ! Tu peux saboter." : "Bonne réponse ! La tâche s'ouvre.")
                : choix < 0 ? $"Temps écoulé. {char.ToUpper(quoi[0])}{quoi[1..]} se ferme, réessaie plus tard."
                : $"Raté. {char.ToUpper(quoi[0])}{quoi[1..]} se ferme, réessaie plus tard.";
            resultat.normal.textColor = juste ? Cyan : connexionPerdue ? Color.white : Rose;
            GUI.Label(new Rect(x + m, yb - 4, l - 2 * m, 28), message, resultat);
            // Minuterie : ce qui reste avant l'ouverture ou la fermeture de la tâche.
            float reste = Mathf.Clamp01((decideA - Time.time) / dureeAffichee);
            GUI.Box(zone, "", piste);
            if (reste > 0.02f) GUI.Box(new Rect(zone.x, zone.y, zone.width * reste, zone.height), "", juste ? barreCyan : barreRose);
        }
    }
}
