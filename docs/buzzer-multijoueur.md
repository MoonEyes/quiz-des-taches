# Buzzer multijoueur (cadrage)

Le mod affiche déjà les questions dans `QuizOverlay`. Sa source distante ouvre une partie solo ; elle ne synchronise ni la question ni le buzzer. Le mode individuel reste inchangé. Pour une manche collective entre joueurs équipés du mod, l’hôte distribue la même question et un identifiant de manche. L’overlay affiche le bouton « Buzzer », puis le pseudo du gagnant à tous.

## Arbitrage proposé

L’hôte accepte la première demande reçue pour la manche et verrouille immédiatement le buzzer. Il identifie le joueur par l’expéditeur, annonce son pseudo à tous et n’accepte que sa réponse. Les clics des autres ne sont pas mis en attente. L’hôte libère le verrou après la réponse ou après 10 secondes sans réponse et diffuse le nouvel état.

Chaque attribution possède son identifiant : un clic dupliqué, une réponse tardive ou un ancien minuteur ne doit pas déverrouiller le buzzer suivant. L’ordre ne dépend pas des horloges des clients.

## Recette proposée, non exécutée

1. Deux joueurs buzzent à 100 ms d’intervalle : le premier reçu par l’hôte est seul autorisé à répondre, et son pseudo apparaît dans les deux vues. Inverser les arrivées et vérifier que le gagnant change.
2. Vérifier la libération après la réponse, puis au bout de 10 secondes sans réponse. Une réponse tardive après réattribution ne doit rien modifier.

Repères à la révision `5711140f39110bb278024f78da63849d28d7c7b1` : [client de session solo](../src/Plugin.cs) et [configuration du mod](../README.md). Aucun changement du mod ou appel au site dans ce cadrage.
