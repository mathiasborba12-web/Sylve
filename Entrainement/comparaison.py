"""Épreuve commune des politiques figées, sans entraînement ni comparaison par score."""
from __future__ import annotations

import csv
import io
import statistics
import subprocess
import time
from pathlib import Path

from commun import APPLI, arguments_unity, charger, publier, ecrire, DEFAUTS, LIBRE, COURSE

CONDITIONS = ["arene", "etape", "x0", "z0", "cap_deg", "xc", "zc", "limite_s", "distance_depart_m"]


def lire_essais(fichier):
    with Path(fichier).open(encoding="utf-8-sig", newline="") as entree:
        lignes = list(csv.DictReader(entree))
    essais = {int(e["essai"]): e for e in lignes}
    if len(essais) != len(lignes):
        raise ValueError("Un essai a été exécuté plusieurs fois.")
    return essais


def indicateurs(essais):
    v = list(essais.values())
    n = len(v)
    duree = sum(float(x["duree_s"]) for x in v)
    chutes = sum(x["issue"] == "Chute" for x in v)
    succes = sum(x["issue"] == "Reussite" for x in v)
    def moyenne(cle):
        return statistics.fmean(float(e[cle]) for e in v)
    bilan = dict(essais=n, reussites=succes, taux_reussite=100*succes/n,
                progression_m=moyenne("progression_m"), progression_validee_m=moyenne("credit_m"),
                progression_pct=100*statistics.fmean(float(x["progression_m"])/float(x["distance_depart_m"]) for x in v),
                chutes=chutes, chutes_pct=100*chutes/n, chutes_minute=60*chutes/duree,
                sorties=sum(x["issue"] == "Sortie" for x in v), duree_s=duree/n,
                pas=moyenne("pas"), temps_sol_s=moyenne("temps_au_sol_s"))
    if all(int(x.get("regles") or 0)==LIBRE for x in v):
        # Le meilleur rapprochement pendant des contacts est un départ à revoir.
        # Un impact, une glissade ou une roulade peuvent également produire ce gain.
        i, prise = max(essais.items(), key=lambda p:(float(p[1]["progression_au_sol_m"]),-p[0]))
        gain = float(prise["progression_au_sol_m"])
        if gain>=.005:
            bilan["prise_sol"] = dict(parcours=i+1, avance_m=gain, contact_s=float(prise["corps_au_sol_s"]),
                                      issue=prise["issue"])
        bilan.update(arrivee_s=statistics.fmean(float(x["duree_s"]) for x in v if x["issue"]=="Reussite") if succes else None,
                     approche_ms=sum(float(x["progression_m"]) for x in v)/duree,
                     corps_s=moyenne("corps_au_sol_s"), avance_sol_m=moyenne("progression_au_sol_m"))
    return bilan


def apparier(dossier, a, b, nombre):
    if set(a) != set(range(nombre)) or set(b) != set(a):
        raise ValueError("Séries incomplètes. Le bilan ne sera pas calculé.")
    fichier = io.StringIO(newline="")
    sortie = csv.writer(fichier, lineterminator="\n")
    donnees = ["issue", "duree_s", "distance_finale_m", "progression_m", "credit_m", "pas"]
    if all(int(x.get("regles") or 0)==LIBRE for jeu in (a,b) for x in jeu.values()):
        donnees += ["corps_au_sol_s", "progression_au_sol_m"]
    elif any(int(x.get("regles") or 0)==LIBRE for jeu in (a,b) for x in jeu.values()):
        raise ValueError("Les deux modèles doivent passer la même épreuve.")
    sortie.writerow(["essai", *CONDITIONS, *[prefixe+"_"+k for prefixe in "AB" for k in donnees]])
    for i in range(nombre):
        if any(abs(float(a[i][c])-float(b[i][c])) > 1e-5 for c in CONDITIONS):
            raise ValueError(f"Départ, orientation, cible ou durée différents à l’essai {i}.")
        if any(e[i]["etape"] != "2" or int(e[i]["limite_s"]) != 12 or not 0 < float(e[i]["duree_s"]) <= 12.001 for e in (a, b)):
            raise ValueError("Durée ou palier de l’épreuve incorrect.")
        sortie.writerow([i, *[a[i][k] for k in CONDITIONS], *[d[i][k] for d in (a, b) for k in donnees]])
    ecrire(dossier / "paires.csv", fichier.getvalue())
    return indicateurs(a), indicateurs(b)


def comparer(dossier, statut):
    demande = charger(dossier / "demande.json")
    essais = demande["essais"]
    resultats = []
    for i, cle in enumerate(("a", "b")):
        if (dossier / "STOP").exists():
            statut("Comparaison interrompue", termine=True)
            return
        dest = dossier / cle.upper()
        dest.mkdir()
        libre = demande.get("regles")==LIBRE
        config = dict(mode="comparer", dossier=str(dest), modele=demande[cle]["modele"],
                      graine=demande["graine"], essais=essais, arenes=demande["arenes"],
                      etape=2, regles=LIBRE if libre else 0, poids=COURSE if libre else DEFAUTS,
                      exploration=0., sansRendu=True)
        publier(dest / "session.json", config)
        statut("Évaluation du modèle "+cle.upper(), faits=i*essais)
        proc = subprocess.Popen([str(APPLI), *arguments_unity(dest, sans_rendu=True)], cwd=APPLI.parent)
        debut = time.monotonic()
        while proc.poll() is None:
            etat = charger(dest / "direct.json", {})
            statut("Évaluation du modèle "+cle.upper(), faits=i*essais+etat.get("termines", 0))
            if (dossier / "STOP").exists() or time.monotonic() - debut > 240:
                ecrire(dest / "STOP", "Fin")
                try:
                    proc.wait(timeout=10)
                except subprocess.TimeoutExpired:
                    proc.terminate()
                    proc.wait(timeout=15)
                if (dossier / "STOP").exists():
                    statut("Comparaison interrompue", termine=True)
                    return
                raise TimeoutError("Le lecteur n’a pas terminé sa série de comparaison.")
            time.sleep(.25)
        if proc.returncode != 0:
            raise RuntimeError(f"Erreur du lecteur pendant l’évaluation {cle.upper()}. Consulter {dest / 'Unity.log'}.")
        serie = lire_essais(dest / "episodes.csv")
        if any((int(x.get("regles") or 0)==LIBRE)!=libre for x in serie.values()):
            raise ValueError("La règle de comparaison reçue ne correspond pas à la demande.")
        resultats.append(serie)
    a, b = apparier(dossier, *resultats, essais)
    publier(dossier / "resultats.json", dict(a=a, b=b, memes_conditions=True, depart=demande))
    statut("Comparaison terminée", termine=True, faits=2*essais)
