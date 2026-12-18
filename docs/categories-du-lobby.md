# Catégories du quiz dans le lobby Among Us

## Inventaire vérifiable

À la révision `5711140f39110bb278024f78da63849d28d7c7b1`, le mod n’expose aucun libellé ni identifiant de catégorie. Cela ne signifie pas que le site n’en possède pas.

- La [banque locale](../src/questions.json) contient 12 questions, dont les seuls champs sont `q`, `choix` et `bonne`. Ne pas déduire une catégorie du texte.
- Le [client du mod](../src/Plugin.cs) ne stocke aucune catégorie dans son modèle `Question`. Il ouvre la session solo via `POST /api/solo` et lit l’énoncé et les réponses, sans lire de catégorie. Aucun appel n’a été effectué pour ce cadrage.

## Règles à valider avant l’implémentation

L’hôte choisit dans le lobby. Toutes les catégories sont cochées au départ. Si l’hôte les décoche toutes, une partie peut démarrer et utilise toutes les catégories.

Cas d’acceptation : si « Sport » est une catégorie du catalogue, décocher cette seule catégorie doit exclure toutes les questions Sport, y compris si le mod doit utiliser sa banque de secours. « Sport » est un exemple de comportement, pas une catégorie vérifiée.

## Prérequis

Il manque un catalogue versionné (identifiants et libellés) et une correspondance vérifiable entre les catégories et les questions distantes et locales. Avec un filtre actif, si la banque de secours ne contient aucune question admissible, le comportement à afficher reste à décider : ne pas annuler silencieusement le filtre.

Ce cadrage ne modifie ni le mod, ni le site, ni l’API.
