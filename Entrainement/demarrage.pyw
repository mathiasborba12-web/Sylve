"""Affiche aussi les erreurs de dépendances lorsque pythonw n'a pas de console."""
import sys
import traceback
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from commun import SESSIONS as dossier
dossier.mkdir(exist_ok=True, parents=True)
with (dossier / "lanceur.log").open("a", encoding="utf-8", buffering=1) as log:
    sys.stderr = sys.stdout = log
    try:
        from lanceur import demarrer
        code = demarrer()
    except Exception as exc:
        traceback.print_exc()
        import ctypes
        ctypes.windll.user32.MessageBoxW(None, str(exc)+"\n\nDétail dans "+str(dossier / "lanceur.log"), "Sylve", 16)
        code = 1
sys.exit(code)
