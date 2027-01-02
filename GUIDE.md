# Prendre en main Sylve

Ouvre **Sylve NSI** sur le Bureau. Le lanceur permet de revoir des exemples ou de lancer une expérience personnelle. Le programme utilise ton processeur. Il fonctionne sans inscription.

La cible est une liasse de billets verts cerclée d’un ruban doré. Le cercle au sol indique le point à rejoindre. La distance est mesurée horizontalement entre le bassin et le centre du cercle. La liasse ne bloque aucun mouvement.

## Comparer deux règles sur le même départ

Dans la barre de gauche, choisis **4 visages · 25 %**, **Tête blanche** ou **Sylve végétal**. Un nouveau tirage a lieu au lancement pour chaque agent. Le visage reste fixe entre les épisodes d’une même session. Le calcul en Turbo ignore les apparences. [Crédits des modèles 3D](Documentation/Visages.md)

1. Dans **Observation**, choisis **Chute express** et lance la scène. L’ancien modèle tombe très tôt. Appuie sur **F10** pour revenir.
2. Clique sur **Parcours 32**. Garde **Cibles variées**, **Aucune variation** et 16 agents. La caméra suit le premier essai de l’arène 16. Laisse la scène se dérouler puis reviens avec **F10**.
3. Change seulement **Exercice → Déplacement libre** et relance. Le modèle a appris en mode libre. La première règle interrompt l’épisode lors de la chute. En libre il peut poursuivre jusqu’à la cible. Les temps sont exprimés en secondes simulées.
4. Le menu **Étapes × 5** rejoue quatre sauvegardes de la même expérience. Chaque choix prépare une prise sans interface. La scène est figée au niveau sélectionné, le réseau n’apprend pas pendant la relecture.

Pour tester un coefficient sans attendre, ouvre **Entraînement → De zéro → Déplacement libre**, puis le profil **Libre · Au plus vite**. Compare les points estimés pour trois et six secondes avec **Temps** à 0,10 puis 0,40 pt/s. Le curseur prépare une nouvelle expérience. Il ne réécrit pas le modèle observé. Remets 0,10 avant de lancer ton propre essai.


## Lancer un premier entraînement

1. Choisis **Entraînement → De zéro**. Sélectionne **Déplacement libre** pour viser la liasse sans imposer de posture ou la marche pour exiger des pas validés. Un modèle à zéro ne sait pas encore se déplacer.
2. Donne un nom à ton expérience. Commence avec un petit groupe, par exemple huit agents, puis augmente le nombre si ton ordinateur le permet. Pour filmer, choisis une vitesse avec rendu. **Turbo** accélère le calcul sans afficher Unity. Le lanceur garde les courbes.
3. Lance l’entraînement. Les coefficients sont fixés pour toute la séance. Utilise l’arrêt du lanceur et attends la fin de la sauvegarde. **Reprendre** conserve les coefficients. **Créer une branche** permet de les modifier sans écrire dans l’expérience d’origine.
4. Dans **Courbes**, regarde la fréquence des réussites, le temps au sol, les points et la vitesse. Les points ne sont comparables que pour des barèmes identiques. Pour départager deux modèles, utilise les mêmes conditions dans **Comparaison**.

## Filmer

Les touches **F1** et **F2** montrent le groupe. **F3** suit les jambes. **F4** garde la cible à l’image. **F5** donne une caméra libre. **F7** montre la mosaïque avec plusieurs étages. Appuie sur **H** pour masquer l’interface, **I** pour les détails, **G** pour les courbes, **Espace** pour la pause et **F10** pour quitter la scène. Les flèches gauche et droite changent d’agent.

## Retrouver ses fichiers

**Mes données** ouvre le dossier des expériences, profils, comparaisons et sessions. Les fichiers d’une séance grandissent avec le nombre d’agents et la fréquence des sauvegardes. Contrôle l’espace libre avant de laisser tourner longtemps. Les versions du logiciel sont séparées de ce dossier. Pour désinstaller, ferme Sylve, retire le raccourci et le dossier de programme correspondant sous `versions`. Garde `Donnees` pour retrouver tes expériences. Aucune entrée dans le PATH système n’est nécessaire.

[Logiciels et licences](Distribution/Notices/NOTICE.md) · [Structure du réseau](Apercus/NSI/Cerveau.png) · [Squelette](Apercus/NSI/Squelette.png)
