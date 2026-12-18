# Catégories du quiz choisies par l'hôte dans le lobby (cadrage, issue #5)

Cadrage seulement : aucun code du mod n'est modifié. Les numéros de ligne sont ceux de `src/Plugin.cs` à la révision `5711140` (0.6.1, branche `main`).

## Règle décidée par Benjamin (18/12)

- Le joueur qui héberge la partie choisit les catégories dans le lobby.
- Toutes les catégories sont cochées par défaut.
- Aucune cochée : la partie se lance avec toutes (jamais de blocage du lancement).
- Exemple de partie qui sert de critère de test : l'hôte décoche « Sport », lance la partie, aucune question de sport n'est tirée.

## 1. Les catégories disponibles

### Ce que le mod sait aujourd'hui : aucune

- Le modèle `Question` n'a pas de champ catégorie (`src/Plugin.cs:117-125`).
- Les 12 questions de secours n'ont que `q`, `choix`, `bonne` (`src/questions.json`, lignes 2 à 13).
- La partie solo est ouverte sans paramètre : `Http.PostAsync($"{Adresse}/api/solo", Json(new { }), ...)` (`src/Plugin.cs:194`).
- La question est lue champ par champ (`src/Plugin.cs:217-236`) : le mod ne lit ni ne garde le champ `theme`.

### Ce que l'API appelée expose (lu dans le dépôt du site, Breizhae/Quiz-Club, révision `73fd2ef`)

- `POST /api/solo` n'accepte aucun filtre : la route appelle `commencer_partie_solo` avec la seule empreinte du visiteur (`app/api/solo/route.ts:34-36`). Le tirage prend des questions de tous les quiz non archivés (`supabase/0346_quiz_du_jour_et_solo_invites.sql:526-531`).
- `GET /api/solo/<jeton>` rend déjà un champ `theme` dans l'objet `question` (`supabase/0359_solo_sans_chrono.sql:99`). C'est donc lisible sans changer le site, mais seulement après le tirage.
- Un thème est le texte du titre du quiz avant le dernier tiret long (`public.theme_du_titre`, `supabase/0077_theme_des_questions_aleatoires.sql:77-85`). La liste n'est pas une énumération fermée : elle suit les quiz de la base.
- La liste publique des thèmes est la page `https://www.quiz-club.fr/themes`, alimentée par `themes_vitrine()` (`supabase/0357_bibliotheque_des_themes.sql:34`, appelée par `app/themes/charger.ts:35`). Aucune route JSON ne la sert.

### Relevé du 18/12/2026 sur la page /themes (non versionné, à rejouer avant de coder)

133 thèmes regroupés en 12 familles : Cinéma et séries, Jeux et jeux vidéo, Musique et danse, Histoire et mythes, Frissons, Sciences et nature, Géographie, Mangas et BD, Arts et lettres, Culture générale, Sport et loisirs, Cuisine.

Point qui compte pour l'exemple : **« Sport » n'est pas un thème.** Il existe une famille « Sport et loisirs » qui contient aussi Automobile et transports, Aviation, Chevaux et équitation ; et des thèmes précis comme Football ou Jeux Olympiques. Les 133 thèmes ne tiennent pas dans un lobby ; les 12 familles, si. En revanche la famille d'un thème n'apparaît que sur la page HTML, pas dans la réponse de `GET /api/solo/<jeton>`.

## 2. L'endroit du lobby où l'hôte choisit

Le mod n'a aujourd'hui aucun écran de lobby : son seul écran est `QuizOverlay.OnGUI` (`src/Plugin.cs:714`), tracé en IMGUI par-dessus le jeu. Le lobby appartient au jeu, que le mod ne modifie pas.

Proposition :

- Panneau « Catégories du quiz » dessiné par `QuizOverlay.OnGUI`, visible seulement dans le lobby (aucun `ShipStatus.Instance`, comme le test de `src/Plugin.cs:463`) et seulement pour l'hôte (`Createur.JAiCreeLaPartie` et `AmongUsClient.Instance.AmHost`, déjà utilisés par `QuizAutorise`, `src/Plugin.cs:303-310`).
- Les autres joueurs voient la sélection en lecture seule.
- Toutes les cases cochées à l'ouverture ; l'état est gardé en mémoire de l'hôte, pas dans la config.

À vérifier sur une installation du jeu (non faisable ici : le jeu n'est pas installé sur ce poste, `BepInEx\interop` absent) : l'état « lobby » côté jeu (classe `LobbyBehaviour`, et `GameStartManager` pour le bouton Démarrer). Ces noms ne figurent nulle part dans le code du mod aujourd'hui.

## 3. Où le filtre se branche

- Point unique : `SiteApi.ProchaineQuestion` (`src/Plugin.cs:200-241`), appelé par `DemanderUneQuestion` (`src/Plugin.cs:426-437`).
- Filtrer côté mod après tirage (lire `theme` à la ligne 217 et passer la question si elle est exclue, comme le fait déjà la ligne 221 pour une question écoulée) est possible sans toucher au site, mais mauvais : une partie solo n'a que 10 questions et la boucle de 4 essais (`src/Plugin.cs:207`) s'épuise vite si l'hôte décoche beaucoup de thèmes.
- La bonne forme est un filtre côté site, à la création de la partie (`src/Plugin.cs:194`) : changement dans le dépôt Quiz Club, hors de ce dépôt.
- Aucune catégorie cochée : le mod n'envoie aucun filtre, comme aujourd'hui (corps vide).
- Questions de secours : sans catégorie, elles ne peuvent pas respecter un filtre actif. Proposition : filtre actif et site muet, la tâche se ferme sans pénalité (comme `src/Plugin.cs:575`), au lieu de poser une question hors filtre.

## 4. Transmission de la sélection aux autres joueurs

Chaque joueur équipé tire ses propres questions (jeton unique par processus, `src/Plugin.cs:180`). Pour que le choix de l'hôte s'applique à tous, il faut le leur envoyer. Or le mod n'envoie rien aux autres joueurs (`src/Plugin.cs:299-301`, README « Le mod n'envoie rien aux autres joueurs »), et un message dans le chat a déjà fait expulser l'hôte. Le canal à utiliser reste à choisir dans le code ; il est partagé avec le buzzer (voir `docs/buzzer-multijoueur.md`, issue #6).

## 5. Critère de test (reprise de l'exemple de l'issue)

1. Lobby ouvert par l'hôte : toutes les catégories sont cochées.
2. L'hôte décoche « Sport » (la famille « Sport et loisirs », ou les thèmes sportifs, selon la réponse ci-dessous) et lance la partie.
3. Sur au moins 30 questions posées à l'hôte et à un invité, aucune n'a un `theme` de cette catégorie (le champ est rendu par `GET /api/solo/<jeton>`, donc vérifiable dans le journal du mod).
4. Cas limite : l'hôte décoche tout et lance : la partie démarre, aucun filtre envoyé, questions de toutes catégories.
5. Cas limite : site muet avec « Sport » décoché : aucune question de secours n'est posée, la tâche se ferme sans pénalité.

## Question pour Benjamin

Le lobby propose les 12 familles (Sport et loisirs, Cuisine, …) ou les 133 thèmes (Football, Cuisine du monde, …) ? Je propose les 12 familles ; cela demande que Quiz Club expose la famille de chaque thème.
