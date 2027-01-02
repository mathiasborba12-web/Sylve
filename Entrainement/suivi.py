"""Lecture incrémentale des fins d'épisode, pendant l'entraînement et après l'arrêt."""
from __future__ import annotations

import csv
import io
import math
from collections import deque
from pathlib import Path
from reperes import Frequence
from commun import charger, LIBRE

MESURES = (
    ("sol", "Temps au sol", "s", "Durée par épisode avec au moins un pied au sol. Un double appui compte une seule fois."),
    ("points", "Points par épisode", "pts", "Somme moyenne des récompenses et pénalités, selon les coefficients de l’expérience."),
    ("vitesse", "Vitesse de marche", "m/s", "Trajet horizontal du bassin divisé par la durée entre appuis alternés validés. Sans segment mesurable, la courbe reste vide."),
    ("chute", "Temps avant chute", "s", "Durée jusqu’à la chute, uniquement pour les épisodes terminés par une chute."),
    ("appui", "Durée d’un appui", "s", "Durée de contact moyenne d’un pied, sur les deux pieds. Les contacts d’une seule trame physique sont ignorés."),
    ("succes", "Réussite", "%", "Pourcentage d’épisodes qui remplissent le critère du palier en cours."),
    ("progres", "Distance gagnée", "m", "Distance de départ moins distance finale, même si l’agent tombe. Indépendant du coefficient de progression."),
    ("taux_chute", "Fréquence des chutes", "%", "Part des épisodes achevés par une chute. Les sorties de cercle sont séparées dans le journal."),
    ("stable", "Temps stable", "s", "Temps moyen debout en appui avec buste redressé, sans vitesse de chute ni glissade importante."),
    ("pas", "Pas par épisode", "pas", "Nombre moyen de pas distincts validés par les deux capteurs de pied."),
    ("pivot", "Pivot vers la cible", "°", "Meilleure correction de cap du bassin en appui, en moyenne par épisode de marche. Même un pivot suivi d’une chute est mesuré. Une cible déjà en face laisse peu d’angle à corriger."),
    ("face", "Face à la cible", "pts", "Points conservés pour le pivot et la marche de face, en moyenne par épisode de marche. Une chute annule le trajet et laisse au plus 15 % du pivot confirmé."),
    ("approche", "Vitesse d’approche", "m/s", "Distance nette gagnée par le bassin divisée par le temps simulé, tous essais compris. Le recul donne une vitesse négative."),
    ("arrivee", "Temps d’arrivée", "s", "Durée moyenne des essais réussis vers la liasse. La courbe reste vide tant qu’aucune cible n’a été atteinte."),
    ("corps", "Corps au sol", "s", "Durée moyenne avec au moins une partie du corps autre qu’un pied au contact du sol. Les contacts simultanés ne comptent qu’une fois."),
    ("avance_sol", "Avancée au sol", "m", "Rapprochement net du bassin pendant les contacts hors pieds, par épisode. Un choc ou une glissade comptent aussi. Vérifie le mouvement dans Observation."),
)
PAR_CLE = {m[0]: m[1:] for m in MESURES}


def extraire(ligne):
    f = lambda cle: float(ligne[cle])
    chute = int(ligne["issue"] == "Chute")
    cap = int(ligne.get("pivot_deg") not in (None, "") and ligne.get("face") not in (None, ""))
    sol = int(ligne.get("corps_au_sol_s") not in (None, "") and ligne.get("progression_au_sol_m") not in (None, ""))
    arrive = int(ligne["issue"]=="Reussite" and int(ligne["etape"])>0)
    valeurs = (f("temps_au_sol_s"), f("score"), f("marche_m"), f("marche_s"),
               chute*f("duree_s"), chute, f("duree_appuis_s"), f("appuis"),
               int(ligne["issue"] == "Reussite"), f("progression_m"), f("temps_stable_s"), f("pas"),
               f("pivot_deg") if cap else 0., f("face") if cap else 0., cap,
               f("duree_s"), f("corps_au_sol_s") if sol else 0.,
               f("progression_au_sol_m") if sol else 0., sol, arrive*f("duree_s"), arrive)
    if not all(map(math.isfinite, valeurs)):
        raise ValueError("Mesure non finie dans le journal.")
    return int(ligne["decision"]), int(ligne["etape"]), valeurs


def mesures(s, n):
    def ratio(a, b):
        return a/b if b > 1e-6 else None
    return dict(sol=s[0]/n, points=s[1]/n, vitesse=ratio(s[2], s[3]), chute=ratio(s[4], s[5]),
                appui=ratio(s[6], s[7]), succes=100*s[8]/n, progres=s[9]/n,
                taux_chute=100*s[5]/n, stable=s[10]/n, pas=s[11]/n,
                pivot=ratio(s[12], s[14]), face=ratio(s[13], s[14]),
                approche=ratio(s[9],s[15]), corps=ratio(s[16],s[18]), avance_sol=ratio(s[17],s[18]),
                arrivee=ratio(s[19],s[20]))


class Historique:
    """Conserve les épisodes récents et une courbe bornée pour les longues expériences.

    La moyenne par appui et la vitesse sont des rapports de sommes, afin qu'un
    très court contact ne pèse pas autant que dix pas. Les CSV restent complets.
    """
    def __init__(self, dossier, fenetre=32):
        self.dossier = Path(dossier)
        self.fenetre = int(fenetre)
        self.recent = deque()
        self.sommes = [0.] * 21
        self.n = 0
        self.fins = 0
        self.total_points = 0.
        self.points = []
        self.recents = deque(maxlen=1000)
        self.dernier = None
        self.positions = {}
        self.entetes = {}
        self.pas = 1
        self.mauvais = 0
        params = charger(self.dossier/"parametres.json", {}) or {}
        self.frequence = Frequence(libre=params.get("regles")==LIBRE)

    def ajouter(self, ligne):
        decision, etape, v = extraire(ligne)
        self.frequence.ajouter(ligne)
        self.n += 1
        self.fins += int(v[5])
        self.total_points += v[1]
        if len(self.recent) == self.fenetre:
            retirer = self.recent.popleft()
            for j, x in enumerate(retirer):
                self.sommes[j] -= x
        self.recent.append(v)
        for j, x in enumerate(v):
            self.sommes[j] += x
        self.dernier = dict(episode=self.n, decision=decision, etape=etape,
                            **mesures(self.sommes, len(self.recent)))
        self.recents.append(self.dernier)
        if self.n % self.pas == 0:
            self.points.append(self.dernier)
        if len(self.points) > 4096:
            self.points = self.points[1::2]
            self.pas *= 2

    def courbe(self):
        if self.dernier is None or self.points and self.points[-1] is self.dernier:
            return self.points
        return [*self.points, self.dernier]

    def actualiser(self, maximum=18000):
        """Ne jamais consommer une ligne partiellement écrite par Unity."""
        avant = self.n
        fichiers = sorted((self.dossier / "sessions").glob("*/episodes.csv"))
        if (self.dossier / "episodes.csv").is_file():
            fichiers.append(self.dossier / "episodes.csv")
        for fichier in fichiers:
            try:
                with fichier.open("rb") as f:
                    if fichier not in self.entetes:
                        titre = f.readline()
                        if not titre.endswith(b"\n"):
                            continue
                        noms = titre.decode("utf-8-sig").strip().split(",")
                        if "score" not in noms or "marche_s" not in noms:
                            continue
                        self.entetes[fichier] = noms
                        self.positions[fichier] = f.tell()
                    else:
                        f.seek(self.positions[fichier])
                    while self.n - avant < maximum:
                        ligne = f.readline()
                        if not ligne.endswith(b"\n"):
                            break
                        self.positions[fichier] = f.tell()
                        try:
                            champs = ligne.decode("utf-8").strip().split(",")
                            self.ajouter(dict(zip(self.entetes[fichier], champs, strict=True)))
                        except (KeyError, UnicodeError, ValueError):
                            self.mauvais += 1
                if self.n - avant >= maximum:
                    break
            except OSError:
                continue
        return self.n - avant

    def exporter(self, valeurs=None):
        tampon = io.StringIO(newline="")
        colonnes = ["episode", "decision", "etape", *PAR_CLE]
        w = csv.DictWriter(tampon, colonnes, lineterminator="\n")
        w.writeheader()
        w.writerows(self.courbe() if valeurs is None else valeurs)
        return tampon.getvalue()
