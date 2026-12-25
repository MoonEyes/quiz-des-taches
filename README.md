# Quiz des tâches — mod gratuit pour Among Us

Quand tu ouvres une tâche, une question de culture générale s'affiche à la place du mini-jeu.
**Bonne réponse** : la tâche s'ouvre et se joue normalement. **Mauvaise réponse** ou temps écoulé : elle se ferme, réessaie plus tard.

> This mod is not affiliated with Among Us or Innersloth LLC, and the content contained therein is not endorsed or otherwise sponsored by Innersloth LLC.

## Installer (1 minute)

1. Télécharge **`Installer-Quiz-des-taches.exe`** dans la [dernière version](../../releases/latest).
2. Ferme Among Us.
3. Double-clique sur l'installateur.
   Si Windows affiche « Windows a protégé votre ordinateur » : clique sur **Informations complémentaires**, puis **Exécuter quand même** (l'installateur n'est pas signé).
4. Clique sur **Installer**.
5. Lance Among Us depuis Steam. Le premier lancement prend 1 à 2 minutes : c'est normal.

**Désinstaller** : relance l'installateur et clique sur **Désinstaller**. Si cet installateur a posé BepInEx, il est retiré avec ce qu'il a créé lui-même au lancement du jeu (journaux, cache, `interop`, `unity-libs`), et le jeu redevient comme à l'origine. Si d'autres fichiers ont été ajoutés dans ses dossiers (autre mod, fichier personnel) ou si ses fichiers ont changé, seul ce mod est retiré et BepInEx reste.

**Mettre à jour** : si une version stable plus récente est disponible, le bouton **Voir la mise à jour** ouvre sa page GitHub officielle. Télécharge puis lance le nouvel installateur. La vérification est facultative et ne bloque pas l'installation hors ligne.

## Où ça marche

- Among Us **2026.12.1**, version **Steam** sur PC Windows. Une mise à jour du jeu peut casser le mod.
- En partie locale, en Entraînement, ou dans un lobby privé **que tu as créé**. Le quiz ne s'active **jamais en partie publique**.
- En ligne, **dans un lobby privé**, chaque joueur qui a le mod a les questions (l'hôte n'a pas besoin du mod, sauf pour la manche buzzer ci-dessous). Un joueur entré par la liste des parties publiques n'a jamais le quiz. Le mod n'envoie rien aux autres joueurs.
- Imposteurs : une question à chaque ouverture de la carte de sabotage. Bonne réponse : ils sabotent tant que la carte reste ouverte. Mauvaise : la carte se ferme.
- Pas de question pour réparer un sabotage, ni sur les portes, les caméras ou l'admin.

## D'où viennent les questions

Du site [Quiz Club](https://www.quiz-club.fr), par l'API publique de son mode solo, en invité : aucun compte, aucune donnée du joueur (le site voit l'adresse IP de l'appel, comme pour tout visiteur, et n'en garde qu'une empreinte pour limiter le débit). Le site garde la bonne réponse et décide du temps (30 s en général) ; il ne la rend qu'après ta réponse.
Si Quiz Club ne répond pas en 4 secondes ou renvoie une erreur, le mod indique que le site est indisponible et ferme la tâche sans la valider. Il ne propose pas de questions de secours. Si le site ne répond plus pendant la vérification, la tâche se ferme sans pénalité.

L'adresse se règle dans `BepInEx\config\fr.amongquiz.cfg` (clé `Adresse`, section `[Questions]`) ; si l’adresse est vide, le quiz est indisponible. Elle n'est jamais affichée en jeu.

## Règles du projet

1. Gratuit, sans aucune fonction payante.
2. Aucune publicité dans le mod : ni lien, ni offre, ni prix affichés en jeu.
3. L'avertissement ci-dessus, et le tampon de mod affiché en jeu (`ModManager.ShowModStamp()`), comme l'exige la [politique des mods d'Innersloth](https://innersloth.com/modpolicy.php).
4. On distribue le mod seul (avec BepInEx), jamais le jeu.
5. Le site d'où viennent les questions est nommé sur cette page, par transparence ; il n'est jamais affiché en jeu.
6. Jamais en partie publique.

## Pour les développeurs

**Après un clone : double-clique sur `Installer.bat`** (Among Us fermé). Il fait tout, en sautant ce qui est déjà fait :
trouve le jeu dans Steam, télécharge l'archive BepInEx (empreinte vérifiée), installe le SDK .NET 8 avec winget si besoin,
pose BepInEx dans le jeu, le lance une fois pour générer `BepInEx\interop` puis le referme, compile et installe le mod,
et construit `dist\Installer-Quiz-des-taches.exe`. Jeu ailleurs : `Installer.bat "D:\chemin\vers\Among Us"`.

Le détail des étapes, à la main :

- Mod : C# net6.0, [BepInEx](https://github.com/BepInEx/BepInEx) 6.0.0-be.793 (Unity.IL2CPP, win-x64), sans Reactor. On compile contre les bibliothèques que BepInEx génère depuis le jeu installé (`BepInEx\interop`, après un premier lancement avec BepInEx) :
  ```powershell
  dotnet build src\AmongQuiz.csproj -c Release -p:GameDir="C:\chemin\vers\Among Us"
  ```
- Installateur : C# 5, compilé par le `csc` de .NET Framework 4 fourni avec Windows (aucun runtime à installer chez le joueur). Il embarque l'archive officielle `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793+dbc82f0.zip` ([builds.bepinex.dev](https://builds.bepinex.dev/projects/bepinex_be)), à placer dans `installateur\externe\` sous le nom `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793.zip` (SHA-256 `5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4`, vérifié à la construction) :
  ```powershell
  .\installateur\construire.ps1
  ```

## Licences

- Ce mod : [MIT](LICENSE).
- BepInEx 6.0.0-be.793, inclus sans modification dans l'installateur : [LGPL-2.1](installateur/externe/LICENCE-BepInEx.txt). Source : https://github.com/BepInEx/BepInEx

## Buzzer (en cours, désactivé par défaut)

Manche collective lancée par l'hôte, qui arbitre : le premier buzz verrouille les autres, son nom s'affiche à tous, le verrou tombe après sa réponse ou au bout de 10 secondes. **L'hôte doit avoir le mod** pour ce mode. Réglage `Buzzer` / `Actif` (faux par défaut) dans le fichier de configuration de BepInEx. Pour l'instant, la logique d'arbitrage, l'état d'affichage (`src/ArbitreBuzzer.cs`) et le format des messages (`src/MessagesBuzzer.cs`) existent, avec leurs tests hors du jeu (`dotnet test tests`) ; l'envoi des messages entre joueurs et l'interface en jeu ne sont pas encore branchés. Voir l'issue #6.
