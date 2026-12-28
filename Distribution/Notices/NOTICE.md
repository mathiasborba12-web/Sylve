# Sylve NSI · contenus livrés

Le fichier regroupe le lecteur Windows de Sylve, le lanceur, des exemples de réseaux figés, les bibliothèques nécessaires au calcul sur processeur ainsi que leurs avis. L’éditeur Unity, Blender, Python système et un compte GitHub ne sont pas requis pour exécuter ce fichier. Le lecteur et Python communiquent sur l’ordinateur local.

Les têtes des quatre modèles 3D bénéficient de crédits et de liens propres dans le guide et dans le dossier du lecteur. Les autres œuvres et bibliothèques conservent leurs licences respectives. Ce paquet n’accorde aucune licence globale sur les composants tiers.

## Où trouver les avis

- La liste des versions Python embarquées se trouve dans `Licences/Versions-execution.json`. Le texte de la licence Python se trouve dans `.env/LICENSE_PYTHON.txt`. Les avis des bibliothèques Python sont conservés dans les dossiers `.dist-info` de `.env/Lib/site-packages`. Le dossier `Licences/Natif` réunit les fichiers des bibliothèques fournies par conda-forge, dont les runtimes Visual C++ et OpenSSL.
- Les avis pour ML-Agents, Protobuf, Mono et les modules Unity se trouvent dans `Licences`. [ML-Agents](https://github.com/Unity-Technologies/ml-agents/tree/release_22) · [PyTorch](https://github.com/pytorch/pytorch/tree/v2.8.0) · [NumPy](https://github.com/numpy/numpy/tree/v1.23.5) · [Unity](https://unity.com/legal). Le lecteur provient d’Unity 6000.3.31f1.
- PySide6 Essentials, Shiboken et les modules Qt utilisés sont chargés dynamiquement. Ils restent remplaçables séparément dans `.env/Lib/site-packages`. Les textes LGPLv3 et GPLv3 figurent dans `Licences/Qt`. Aucun droit de modifier ou de déboguer les bibliothèques libres n’est restreint par Sylve. Les sources correspondant à Qt 6.8.3 et à Qt for Python 6.8.3 se trouvent sur les serveurs officiels [Qt](https://download.qt.io/archive/qt/6.8/6.8.3/single/) et [Qt for Python](https://download.qt.io/official_releases/QtForPython/pyside6/PySide6-6.8.3-src/).
- [SQLite](https://sqlite.org/copyright.html) · [gRPC](https://github.com/grpc/grpc/tree/v1.48.2) · [Microsoft DirectML](https://github.com/microsoft/DirectML) · [Python 3.10.12](https://www.python.org/downloads/release/python-31012/).

La date, la taille et la composition des séances dépendent de l’utilisation. Aucune séance personnelle, aucun identifiant de connexion et aucun poids d’optimiseur provenant des essais de l’élève ne sont inclus. Un état initial standard et des copies de démonstration en lecture seule permettent de démarrer et d’observer localement.
