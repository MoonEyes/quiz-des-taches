# Buzzer multijoueur dans le mod (cadrage, issue #6)

État au 22/12/2026 : la logique pure est écrite et testée hors du jeu, **le réseau et l'écran ne sont pas branchés**.

- Livré : l'arbitre (`src/ArbitreBuzzer.cs`, #9) et l'état d'affichage (`EtatAffichage`, même fichier, #12).
- Ajouté avec cette mise à jour : le format des messages en octets (`src/MessagesBuzzer.cs`), sans aucun envoi.
- Pas fait : lancer une manche, transporter les messages entre joueurs, dessiner le bouton et le nom. Le réglage `Buzzer` / `Actif` (faux par défaut) crée l'arbitre, mais rien ne l'appelle.

Les numéros de ligne sont ceux de `src/Plugin.cs` à la révision `5711140` (0.6.1), celle du cadrage ; ils ont bougé depuis. Pour les relire : `git show 5711140:src/Plugin.cs`.

## Comportement décidé par Benjamin (18/12)

- Le premier joueur qui buzze bloque les autres.
- Son nom s'affiche à tous.
- Le verrou tombe après sa réponse, ou au bout de 10 secondes sans réponse.
- Exemple de partie qui sert de critère de test : deux joueurs buzzent à 0,1 s d'écart, seul le premier peut répondre et son nom s'affiche.

## 1. Ce qui existe dans le jeu aujourd'hui

- **Aucun buzzer visible, aucune manche collective.** `src/Plugin.cs` ne contient que le réglage et la création de l'arbitre. Chaque joueur reçoit sa propre question quand il ouvre une tâche (`src/Plugin.cs:484-501`) ou la carte de sabotage (`src/Plugin.cs:510-516`), tirée dans sa partie solo personnelle (jeton unique par processus, `src/Plugin.cs:180`).
- **Aucun message réseau entre joueurs.** Le seul trafic du mod est du HTTPS vers le site des questions (`POST /api/solo`, `GET /api/solo/<jeton>`, `POST /api/solo/<jeton>/repondre`, `src/Plugin.cs:194,210,256`). Le code dit qu'il n'envoie rien aux autres joueurs (`src/Plugin.cs:299-301`) et le README aussi ; un message dans le chat a déjà fait expulser l'hôte.
- **Le mod n'est pas requis chez l'hôte pour les questions individuelles.** Il l'est pour la manche buzzer, que l'hôte arbitre (décision du 18/12, reprise dans le README).
- **Qui est l'hôte** : `AmongUsClient.Instance.AmHost` et `Createur.JAiCreeLaPartie` (`src/Plugin.cs:59-101, 303-310`).

## 2. Message réseau qui porte l'événement

Le mod n'envoie encore aucun message aux autres joueurs. Le contenu de quatre messages, tous passant par l'hôte, est défini dans `src/MessagesBuzzer.cs` (écriture et lecture en octets) :

| Message | Sens | Contenu |
|---|---|---|
| Manche | hôte vers tous | numéro de manche, `rang`, énoncé, quatre choix (jamais la bonne réponse) |
| Buzz | joueur vers hôte | numéro de manche |
| Réponse | joueur vers hôte | numéro de manche, lettre choisie |
| État | hôte vers tous | numéro de manche, gagnant (nom, identifiant), verrouillé ou non, temps restant du verrou |

À brancher : à la réception d'une Réponse du gagnant, l'hôte appelle `SiteApi.Repondre(rang, lettre)` (`src/Plugin.cs:244-268`), seul juge de la bonne réponse (le site ne la rend qu'après), puis lève le verrou et diffuse l'État. Aucun des quatre messages ne porte le verdict : comment l'annoncer à tous reste à définir.

Reste à choisir le support dans le jeu. Le canal est celui du jeu (décision du 20/12), mais son point d'entrée (RPC personnalisé via `MessageWriter`, ou autre) n'est ni écrit ni vérifié : le jeu n'est pas installé sur ce poste, donc `BepInEx\interop` est absent et les noms de classes du jeu ne peuvent pas être confirmés ici. Risque connu : un client sans le mod qui reçoit un message inconnu peut se déconnecter ou expulser (cas du chat, `src/Plugin.cs:299-301`). À tester à deux postes avant de livrer un code réseau.

## 3. Où ça se branchera dans le code

- **Affichage** : `QuizOverlay.OnGUI` (`src/Plugin.cs:714`), qui dessine déjà la question et les quatre choix. Ajouter un bouton « Buzzer » (touche Espace) et la ligne « X a buzzé » ; `ArbitreBuzzer.EtatAffichage` donne déjà le texte et dit si le bouton est actif.
- **État du buzzer** : à côté de `question`, `repondu`, `verification` (`src/Plugin.cs:279-282`) ; `QuestionEnAttente` (`src/Plugin.cs:313`) doit rester vrai pendant une manche, car il bloque les clics sous le quiz (`src/Plugin.cs:51-55, 105-115`).
- **Boucle** : `QuizOverlay.Update` (`src/Plugin.cs:446`) : poser la manche reçue et, pour l'hôte, le chrono de 10 s (même principe que `finQuestion`, `src/Plugin.cs:421, 552`). Les messages reçus arrivent hors fil Unity : passer par `AuFilPrincipal` (`src/Plugin.cs:296, 448-452`), comme les réponses du site.
- **Réponse** : `QuizOverlay.Repondre` (`src/Plugin.cs:561-576`) ne s'exécute plus que pour le gagnant ; les autres joueurs sont gelés pendant le verrou.
- **Autorisation** : `QuizAutorise` (`src/Plugin.cs:303-310`) reste la porte : jamais en partie publique.

## 4. Arbitrage et cas limites

L'arbitre (`src/ArbitreBuzzer.cs`) applique l'ordre d'arrivée, le gagnant unique, les 10 s et la levée du verrou, avec leurs tests ; les appels depuis le jeu et l'envoi de « pas de réponse » au site restent à écrire.

- **Ordre d'arrivée chez l'hôte, pas d'horloge client.** Les horloges des joueurs ne sont pas comparables. Conséquence acceptée : à 0,1 s d'écart, un joueur à forte latence peut perdre contre un joueur qui a buzzé après lui ; on le dit aux joueurs.
- **Un seul gagnant par manche.** Le buzz suivant reçoit « verrouillé » ; les buzz tardifs d'une manche close sont ignorés (numéro de manche).
- **10 s** : le chrono part à l'attribution et tourne chez l'hôte ; à son terme la réponse vaut « pas de réponse » (comme `Repondre(-1)`, `src/Plugin.cs:552`) et le verrou tombe. Le joueur qui a eu le verrou ne peut pas rebuzzer sur cette manche, qu'il ait répondu ou non.
- **Gagnant déconnecté** : l'hôte lève le verrou (`JoueurParti`).
- **Hôte qui part** : manche abandonnée sans pénalité (`FermerManche`).

## 5. Critère de test (reprise de l'exemple de l'issue)

La logique est vérifiée hors du jeu par `dotnet test tests`. À l'écran et entre deux postes, rien n'est encore vérifié.

1. Manche posée à A et B.
2. A buzze, B buzze 0,1 s plus tard : l'écran de A et de B affiche le nom de A, le bouton de B est grisé, seul A peut répondre.
3. Inverser l'ordre d'arrivée chez l'hôte : le gagnant change.
4. A répond : le verrou tombe ; à l'ouverture de la manche suivante, les deux peuvent buzzer.
5. A buzze et ne répond pas : à 10 s le verrou tombe, B peut buzzer.
6. Une réponse de A arrivée après la fin du verrou ne change rien.

## Décisions de Benjamin

- **18/12/2026** : le buzzer est une manche collective lancée par l'hôte, qui arbitre. L'hôte doit donc avoir le mod.
- **20/12/2026** : les messages passent par le canal du jeu, sans relais réseau Quiz Club. Les questions viennent toujours du site.
- **20/12/2026** : aucun identifiant RPC inventé, aucun message envoyé aux serveurs officiels.
