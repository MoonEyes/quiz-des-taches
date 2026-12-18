# Buzzer multijoueur dans le mod (cadrage, issue #6)

Cadrage seulement : aucun code du mod n'est modifié. Les numéros de ligne sont ceux de `src/Plugin.cs` à la révision `5711140` (0.6.1, branche `main`).

## Comportement décidé par Benjamin (18/12)

- Le premier joueur qui buzze bloque les autres.
- Son nom s'affiche à tous.
- Le verrou tombe après sa réponse, ou au bout de 10 secondes sans réponse.
- Exemple de partie qui sert de critère de test : deux joueurs buzzent à 0,1 s d'écart, seul le premier peut répondre et son nom s'affiche.

## 1. Ce qui existe aujourd'hui

- **Aucun buzzer, aucune manche collective.** Le mot n'apparaît pas dans le code. Chaque joueur reçoit sa propre question quand il ouvre une tâche (`src/Plugin.cs:484-501`) ou la carte de sabotage (`src/Plugin.cs:510-516`), tirée dans sa partie solo personnelle (jeton unique par processus, `src/Plugin.cs:180`).
- **Aucun message réseau entre joueurs.** Le seul trafic du mod est du HTTPS vers le site des questions (`POST /api/solo`, `GET /api/solo/<jeton>`, `POST /api/solo/<jeton>/repondre`, `src/Plugin.cs:194,210,256`). Le code dit qu'il n'envoie rien aux autres joueurs (`src/Plugin.cs:299-301`) et le README aussi ; un message dans le chat a déjà fait expulser l'hôte.
- **Le mod n'est pas requis chez l'hôte** (README, « l'hôte n'a pas besoin du mod »). Un buzzer arbitré par l'hôte change cette règle : il faudrait que l'hôte ait le mod.
- **Qui est l'hôte** : `AmongUsClient.Instance.AmHost` et `Createur.JAiCreeLaPartie` (`src/Plugin.cs:59-101, 303-310`).

## 2. Message réseau qui porte l'événement

Aucun message du mod ne le porte aujourd'hui : il faut en créer un. Proposition de trois messages, tous passant par l'hôte :

| Message | Sens | Contenu |
|---|---|---|
| Manche | hôte vers tous | numéro de manche, `rang`, énoncé, quatre choix (jamais la bonne réponse) |
| Buzz | joueur vers hôte | numéro de manche |
| État | hôte vers tous | numéro de manche, gagnant (nom, identifiant), verrouillé ou non, fin du verrou |

Le joueur qui répond envoie sa lettre à l'hôte ; l'hôte appelle `SiteApi.Repondre(rang, lettre)` (`src/Plugin.cs:244-268`), seul juge de la bonne réponse (le site ne la rend qu'après), puis diffuse le verdict et lève le verrou.

Reste à choisir dans le jeu le vrai support du message (RPC personnalisé du jeu, via `MessageWriter`, ou autre). Ce n'est ni écrit ni vérifié : le jeu n'est pas installé sur ce poste, donc `BepInEx\interop` est absent et les noms de classes du jeu ne peuvent pas être confirmés ici. Risque connu : un client sans le mod qui reçoit un message inconnu peut se déconnecter ou expulser (cas du chat, `src/Plugin.cs:299-301`). À tester à deux postes avant tout code de jeu.

## 3. Où ça se branche dans le code

- **Affichage** : `QuizOverlay.OnGUI` (`src/Plugin.cs:714`), qui dessine déjà la question et les quatre choix. Ajouter un bouton « Buzzer » (touche Espace) et la ligne « X a buzzé ».
- **État du buzzer** : à côté de `question`, `repondu`, `verification` (`src/Plugin.cs:279-282`) ; `QuestionEnAttente` (`src/Plugin.cs:313`) doit rester vrai pendant une manche, car il bloque les clics sous le quiz (`src/Plugin.cs:51-55, 105-115`).
- **Boucle** : `QuizOverlay.Update` (`src/Plugin.cs:446`) : poser la manche reçue et, pour l'hôte, le chrono de 10 s (même principe que `finQuestion`, `src/Plugin.cs:421, 552`). Les messages reçus arrivent hors fil Unity : passer par `AuFilPrincipal` (`src/Plugin.cs:296, 448-452`), comme les réponses du site.
- **Réponse** : `QuizOverlay.Repondre` (`src/Plugin.cs:561-576`) ne s'exécute plus que pour le gagnant ; les autres joueurs sont gelés pendant le verrou.
- **Autorisation** : `QuizAutorise` (`src/Plugin.cs:303-310`) reste la porte : jamais en partie publique.

## 4. Arbitrage et cas limites

- **Ordre d'arrivée chez l'hôte, pas d'horloge client.** Les horloges des joueurs ne sont pas comparables. Conséquence acceptée : à 0,1 s d'écart, un joueur à forte latence peut perdre contre un joueur qui a buzzé après lui ; on le dit aux joueurs.
- **Un seul gagnant par manche.** Le buzz suivant reçoit « verrouillé » ; les buzz tardifs d'une manche close sont ignorés (numéro de manche).
- **10 s** : le chrono part à l'attribution et tourne chez l'hôte ; à son terme la réponse vaut « pas de réponse » (comme `Repondre(-1)`, `src/Plugin.cs:552`) et le verrou tombe. Le joueur qui a laissé passer son tour ne peut pas rebuzzer sur cette question (proposition).
- **Gagnant déconnecté** : l'hôte lève le verrou.
- **Hôte qui part** : manche abandonnée sans pénalité.

## 5. Critère de test (reprise de l'exemple de l'issue)

1. Manche posée à A et B.
2. A buzze, B buzze 0,1 s plus tard : l'écran de A et de B affiche le nom de A, le bouton de B est grisé, seul A peut répondre.
3. Inverser l'ordre d'arrivée chez l'hôte : le gagnant change.
4. A répond : le verrou tombe, la manche suivante est ouverte aux deux.
5. A buzze et ne répond pas : à 10 s le verrou tombe, B peut buzzer.
6. Une réponse de A arrivée après la fin du verrou ne change rien.

## Question pour Benjamin

Le buzzer s'ajoute-t-il comme une manche collective lancée par l'hôte (même question à tous les joueurs équipés, en plus des questions individuelles des tâches), et l'hôte doit-il donc avoir le mod ? Je propose oui.
