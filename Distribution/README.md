# Construire Sylve pour Windows x64

Le lecteur et les dépendances d’exécution sont réunis dans l’exécutable de la version. Cette page sert à reconstruire cet exécutable. Les versions et empreintes d’une reconstruction peuvent différer.

## Préparer l’environnement de développement

Il faut Windows x64, l’éditeur Unity **6000.3.31f1** avec la cible Windows Mono, .NET Framework 4.8 et son compilateur C#, puis un environnement Python x64 complet de type Conda. Le petit environnement d’exécution installé chez l’élève ne contient pas les outils de construction. Depuis la racine des sources dans PowerShell, utilise un environnement neuf.

```powershell
conda create --prefix "$PWD\.env" --channel conda-forge python=3.10.12 pip
$env:PATH = "$PWD\.env;$PWD\.env\Library\bin;$PWD\.env\Scripts;$env:PATH"
& .\.env\python.exe -m pip install --requirement .\Entrainement\versions.txt
& .\.env\python.exe -m pip check
```

Les commandes ci-dessus nécessitent Internet. Ouvre `ProjetUnity` dans Unity Hub, vérifie les versions des paquets et attends la fin des importations. Ferme l’éditeur, puis lance `Recompiler.cmd`. Le projet contient déjà les maillages, textures et données de costume nécessaires. La reconstruction des fichiers Blender ne fait pas partie de cette procédure.

## Vérifier et assembler

```powershell
& .\.env\python.exe -X utf8 .\Tests\Passation.py
& .\.env\python.exe -X utf8 .\Tests\Deplacement.py
& .\.env\python.exe -X utf8 .\Distribution\fabriquer.py
```

Les deux tests utilisent des poids figés. Le premier ouvre le lecteur hors écran. Le second contrôle la communication locale avec un lecteur et avec plusieurs lecteurs en Turbo. L’outil d’assemblage prépare les deux archives dans `.cache/Installation`, puis produit l’installateur, son inventaire, son empreinte et les tailles dans `Livraison`. Pour une variante sans les quatre portraits du dossier StreamingAssets, ajoute `--neutre` à la commande de fabrication. Réexamine les licences des dépendances après chaque changement de version.

## Contrôle hors du projet

Le paramètre `--verifier` prend le chemin d’un dossier qui n’existe pas. Le programme extrait les ressources, crée un raccourci dans un bureau de test et exécute le contrôle local sans ouvrir de fenêtre. Le code de retour attendu vaut 0. Le rapport est dans `Donnees/Sessions/controle-installation.json`. Le mode normal installe pour l’utilisateur courant.

La préparation du dépôt utilise une copie séparée, avec un README propre à la version et une sélection explicite des fichiers. Pour régénérer cette copie, exécute `Distribution/depot.py` avec un dossier vide puis le chemin du README. L’export exclut les historiques personnels et les caches et rend portables les chemins de textures du seul FBX. L’application compilée se distribue séparément dans une version GitHub. Les composants tiers restent soumis à leurs propres licences.
