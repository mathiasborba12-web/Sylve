"""Processus de calcul isolé de l'interface. Les chemins sont transmis sans shell."""
import argparse
import os
import sys
import traceback
from pathlib import Path

from commun import charger, publier, date, APPLI, ecrire


def executer(mode, dossier):
    def statut(message, termine=False, **donnees):
        publier(dossier / "etat.json", dict(message=message, termine=termine, heure=date(),
                                            pid=os.getpid(), **donnees))
    try:
        if not APPLI.exists():
            raise FileNotFoundError("Le lecteur manque. Utilise Recompiler.cmd.")
        statut("Démarrage")
        if mode == "entrainer":
            from apprentissage import entrainer
            entrainer(dossier, statut)
        elif mode == "comparer":
            from comparaison import comparer
            comparer(dossier, statut)
        else:
            raise ValueError("Mode inconnu.")
        return 0
    except BaseException as exc:
        detail = traceback.format_exc()
        print(detail, file=sys.stderr, flush=True)
        ecrire(dossier / "erreur.txt", detail)
        statut("Calcul interrompu", termine=True, erreur=str(exc) or type(exc).__name__)
        return 1


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Travail local demandé par le lanceur Sylve.")
    p.add_argument("mode", choices=["entrainer", "comparer"])
    p.add_argument("dossier", type=Path)
    args = p.parse_args()
    raise SystemExit(executer(args.mode, args.dossier.resolve()))
