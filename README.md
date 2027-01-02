# [Télécharger Sylve pour Windows x64 · 348,98 Mo](https://github.com/mathiasborba12-web/Sylve/releases/download/v1.0.1/Sylve-NSI-1.0-Windows-x64.exe)

**953,44 Mo installés** · Prévois environ **1,5 Go libres** et de la place pour tes expériences. Le paquet réunit le lanceur, la simulation Unity, huit exemples à rejouer et un environnement Python avec PyTorch CPU. Installateur non signé, à [vérifier avant ouverture](#verification).

[Version 1.0.1 et sources séparées de Qt](https://github.com/mathiasborba12-web/Sylve/releases/tag/v1.0.1) · [Guide de prise en main](GUIDE.md)

Dans Sylve, tu peux changer le coût du temps, comparer la marche et le déplacement libre sur le même trajet, puis entraîner ton propre réseau.

## Installer et essayer

1. Utilise un PC équipé de Windows x64 récent, avec .NET Framework 4.8 et un pilote graphique Direct3D 11 pour les vues 3D. Le paquet a été testé sur une machine Windows, avec un dossier utilisateur contenant des espaces et des accents. Aucune version macOS, Linux, mobile ou ARM native n’est fournie.
2. Télécharge uniquement **Sylve-NSI-1.0-Windows-x64.exe**. Les archives de code source sont réservées au développement. Vérifie la provenance et la taille de l’exécutable. Le paquet de ce projet scolaire est sans signature de code. Si une protection refuse l’installation, conserve cette protection. Vérifie le fichier avec l’auteur ou l’enseignant.
3. Double-clique sur le fichier puis sélectionne **Installer Sylve**. Choisis ensuite **Ouvrir Sylve** ou le raccourci **Sylve NSI** sur le Bureau. Le logiciel s’installe pour le compte courant. Les résultats restent dans le sous-dossier `Donnees`, séparé de chaque version.
4. Pour revoir un essai, ouvre **Observation → Chute express → Ouvrir la scène**. Appuie sur **F10** pour revenir. La comparaison du parcours 32 est détaillée ci-dessous.
5. Pour entraîner ton réseau, ouvre **Entraînement → De zéro**, sélectionne l’objectif, nomme ton expérience et clique sur **Lancer l’entraînement**. Garde une vitesse avec rendu pour voir les agents. Choisis **Turbo** pour supprimer l’affichage 3D et suivre les courbes. Arrête depuis le lanceur et attends la fin de la sauvegarde.

[Guide et raccourcis](GUIDE.md) · [Crédits des apparences 3D](Documentation/Visages.md) · [Composants et licences](Distribution/Notices/NOTICE.md) · [Construire le programme](Distribution/README.md)

![La liasse de billets et le personnage dans une arène de Sylve](Apercus/Costume/Libre-F4.jpg)

## Refaire l’expérience de la vidéo

1. Ouvre **Entraînement → De zéro** et clique sur **Marche**. Le profil **Marche vers la liasse** règle les neuf curseurs.
2. Mets **Face à la cible** à **0,00**. La mention **Réglages personnalisés** confirme que tu as modifié le profil. Conserve les autres coefficients, dont **Temps** à **0,04 pt/s**.
3. Nomme ton expérience et clique sur **Lancer l’entraînement**. Tu peux commencer avec 16 agents en temps réel. Le film montre des relectures d’un entraînement à 64 agents et à vitesse ×10.
4. Dans **Courbes**, suis le temps avant chute et les réussites. Les trois étapes s’enchaînent automatiquement. L’agent apprend à tenir debout, à faire ses premiers pas puis à rejoindre la liasse. Clique sur **Arrêter et sauvegarder** et attends la confirmation avant de fermer.

La liasse marque le centre de la cible. Son apparence ne change ni les observations du réseau ni le calcul des récompenses. Chaque entraînement peut donner un résultat différent.

## Tester le barème en une minute

Dans **Entraînement → De zéro → Déplacement libre**, vérifie le profil **Libre · Au plus vite**. Lis les points pour un trajet de 3 m, puis règle **Temps (pt/s)** sur **0,40**. Inutile de lancer un entraînement.

| Coût du temps | Arrivée en 3 s | Arrivée en 6 s |
|---|---:|---:|
| 0,10 pt/s | 15,70 pt | 14,40 pt |
| 0,40 pt/s | 14,80 pt | 12,60 pt |

Le tarif augmente de 0,30 point par seconde. En six secondes, cela représente 1,80 point de moins. Rétablis **0,10**. Cet aperçu ne modifie aucun réseau enregistré.

Dans **Observation**, choisis **Parcours 32**. Vérifie **Cibles variées**, **Aucune variation**, **16 agents**, **F4**, **× 0,25** et **Parcours commun n° 32**. Ouvre la scène et relève le résultat du premier essai de l’arène 16. Ferme avec **F10** et change uniquement **Exercice → Déplacement libre**. Rouvre la scène sans recliquer sur le raccourci Parcours 32, qui rétablirait Cibles variées.

Avec les deux règles, le modèle et la position de départ restent identiques. Les récompenses et les conditions de fin changent ensemble. Le bassin doit s’approcher à 38 cm de la cible. En libre, le contact avec le sol est permis. Refais ensuite le test sur le parcours commun n° 8, dans l’arène 8.

<a id="verification"></a>

## Vérifier le fichier avant de l’ouvrir

Dans PowerShell, depuis le répertoire où tu as enregistré le fichier, calcule l’empreinte.

```powershell
Get-FileHash -LiteralPath ".\Sylve-NSI-1.0-Windows-x64.exe" -Algorithm SHA256
```

Compare le résultat au [fichier SHA-256](https://github.com/mathiasborba12-web/Sylve/releases/download/v1.0.1/Sylve-NSI-1.0-Windows-x64.sha256). L’empreinte attendue est `276ab14a1126fc9b4fc3863df21314e4a67ec443e35ff720ce61c5dee0a2e553`. Une concordance permet de vérifier que le fichier correspond à cette copie. L’empreinte ne remplace pas la vérification de la provenance.

## Ce que contient le projet

| Composant | Dans le téléchargement | Après extraction |
|---|---:|---:|
| Python et bibliothèques natives | 14,49 Mo | 40,27 Mo |
| Autres paquets Python | 33,59 Mo | 104,99 Mo |
| Qt et PySide6 | 18,25 Mo | 45,64 Mo |
| PyTorch CPU | 91,30 Mo | 321,43 Mo |
| Notices et versions | 0,16 Mo | 0,34 Mo |
| Quatre apparences et aperçus associés | 15,53 Mo | 16,56 Mo |
| Démonstrations et autres illustrations | 23,81 Mo | 24,00 Mo |
| Simulation Unity et scène | 149,92 Mo | 399,27 Mo |
| Lanceur, guide et modèle initial | 0,75 Mo | 0,94 Mo |
| Installateur et index des archives | 1,18 Mo | Aucun fichier de plus |
| **Total** | **348,98 Mo** | **953,44 Mo** |

Les lignes sont arrondies. Le [manifeste](https://github.com/mathiasborba12-web/Sylve/releases/download/v1.0.1/Contenu.json) détaille les octets et les versions. L’[inventaire](https://github.com/mathiasborba12-web/Sylve/releases/download/v1.0.1/Inventaire.tsv) donne les chemins, tailles et empreintes des 5 976 fichiers extraits.

Le lecteur Unity 6000.3.31f1 simule un corps articulé. Le lanceur est écrit en Python avec PySide6. Un même réseau apprend à partir des tentatives de plusieurs agents. PyTorch CPU réalise le calcul, ML-Agents échange les observations et les actions localement. Passer d’une apparence à l’autre ne change aucun résultat appris.

La version prête à exécuter contient Python 3.10.12 et 24 paquets dont PyTorch 2.8.0+cpu, ML-Agents Environments 1.1.0, NumPy 1.23.5 et PySide6 Essentials 6.8.3. Aucun téléchargement de Unity Hub, Blender, Python ou pilote CUDA n’est prévu pour jouer les exemples ou lancer l’entraînement sur un PC compatible. La compilation des sources est une démarche distincte.

## Bibliothèques et sources séparées

Les fichiers de la version comprennent aussi les archives sources de Qt 6.8.3.

[Qt Base](https://github.com/mathiasborba12-web/Sylve/releases/download/v1.0.1/qtbase-everywhere-src-6.8.3.tar.xz) · [Qt SVG](https://github.com/mathiasborba12-web/Sylve/releases/download/v1.0.1/qtsvg-everywhere-src-6.8.3.tar.xz) · [Qt for Python et Shiboken](https://github.com/mathiasborba12-web/Sylve/releases/download/v1.0.1/pyside-setup-everywhere-src-6.8.3.tar.xz) · [Empreintes des sources](https://github.com/mathiasborba12-web/Sylve/releases/download/v1.0.1/SHA256SUMS.txt)

Ces archives sont facultatives pour utiliser Sylve. Les bibliothèques Qt sont dynamiques et remplaçables. Consulte les [notices et liens des sources](Distribution/Notices/NOTICE.md), les [licences Qt](Distribution/Notices/Qt) et les [crédits des apparences](Documentation/Visages.md). Chaque composant conserve ses conditions de redistribution.
