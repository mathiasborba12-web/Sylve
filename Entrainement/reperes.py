"""Incitations du barème et fréquence constatée. Aucune extrapolation du succès futur."""
from __future__ import annotations

from collections import deque
from pathlib import Path
from commun import LIBRE


def cout_temps(secondes, tarif):
    """Points retirés pour la durée simulée, avant les autres termes du score."""
    return secondes * tarif


def points_arrivee(secondes, p):
    """Exemple du lanceur pour une arrivée après trois mètres de progression."""
    gains = 3*p["progression"] + (3/secondes)*p["velocite"] + p["reussite"]
    return gains - cout_temps(secondes, p["temps"])


def diagnostic_libre(p):
    def arrivee(t):
        return points_arrivee(t, p)
    tests = [
        (p["progression"]>0, "Le rapprochement n’apporte aucun signal avant l’arrivée."),
        (p["reussite"]>0, "Ajoute un bonus pour distinguer l’arrivée d’un arrêt près de la liasse."),
        (arrivee(3)>arrivee(6), "Active Vélocité ou Temps pour récompenser une arrivée plus rapide."),
        (p["chute"]>=12*p["temps"], "Une sortie rapide peut coûter moins que l’attente. Augmente le coût de sortie."),
    ]
    n = sum(ok for ok,_ in tests)
    etat = "Favorable" if n==4 else "Fragile" if n==3 else "Risqué"
    texte = next((msg for ok,msg in tests if not ok),
                 f"À 3 m de trajet, arriver en 3 s au lieu de 6 s rapporte {arrivee(3)-arrivee(6):.2f} pt de plus.".replace(".", ",",1))
    aide = ("Exemple avec un départ à 3,38 m du centre de la cible\n"
            f"Arrivée en 3 s  ·  {arrivee(3):+.2f} pt\n"
            f"Arrivée en 6 s  ·  {arrivee(6):+.2f} pt\n"
            f"Immobilité pendant 12 s  ·  {-12*p['temps']:+.2f} pt\n"
            "Marcher, rouler ou ramper sur le même trajet en autant de temps donne le même score").replace(".", ",")
    return etat,n,texte,aide


def diagnostic(p, version=3):
    """Quatre vérifications explicables, exprimées dans les points de la simulation."""
    if version==LIBRE:
        return diagnostic_libre(p)
    if version < 3:
        return "Barème historique", None, "Crée une branche pour tester les nouvelles règles.", (
            "La reprise conserve le calcul d’origine. Les épisodes restent consultables dans Courbes.")
    eq, t, chute = p["equilibre"], p.get("temps", 0), p["chute"]
    face = p.get("face", 0.)
    # Immobilité parfaite au palier 1 jusqu’au blocage, sans perte de qualité.
    repos = -.24*eq*sum(max(0., min(1., (i/100-.60)/.55)) for i in range(1,261))/100 - 2.6*t
    # Cas de référence, en 2 s avec 2 pas, 40 cm crédités, vélocité pondérée 0,20,
    # 0,10 s d'inactivité équivalente, 5 cm de glissement excédentaire, effort intégré 0,04.
    marche = (.40*p["progression"] + .20*p["velocite"] + .40*face + (1.40-.024)*eq - .05*p["glissement"]
              - .04*p["effort"] - 2*t)
    # Une chute au premier instant coûte au minimum le tarif de chute et le temps écoulé.
    tests = [
        (.75*eq > t, "Le temps annule le gain de stabilité. Réduis le tarif par seconde."),
        (-chute-.01*t < repos and chute >= 1.4*eq+.15*face, "Une chute peut rester rentable. Augmente son coût ou réduis les bonus."),
        (p["progression"] > 0 and marche > 0, "Deux pas rapportent trop peu. Augmente la progression ou réduis les coûts."),
        (p["reussite"] > 0 and marche+p["reussite"] > 0, "Valorise l’arrivée en augmentant la réussite."),
    ]
    n = sum(ok for ok, _ in tests)
    etat = "Favorable" if n == 4 else "Fragile" if n == 3 else "Risqué"
    raison = next((msg for ok,msg in tests if not ok), "Deux pas rapportent des points. Chuter coûte plus cher qu’attendre.")
    aide = ("Quatre vérifications du barème, sans prédiction de réussite\n"
            f"Stabilité maximale hors bonus  ·  {.75*eq-t:+.2f} pt/s\n"
            f"Immobilité durant 2,6 s  ·  {repos:+.2f} pt\n"
            f"Chute immédiate, au mieux  ·  {-chute-.01*t:+.2f} pt\n"
            f"Pivot de 90° vers la cible, provisoire  ·  {face*.5:+.2f} pt\n"
            f"Deux pas de face, 40 cm en 2 s  ·  {marche:+.2f} pt\n"
            f"Même trajet avec arrivée validée  ·  {marche+p['reussite']:+.2f} pt").replace(".", ",")
    return etat, n, raison, aide


def avance(ligne):
    return (ligne["issue"] not in ("Chute", "Sortie") and int(ligne["pas"]) >= 1
            and min(float(ligne["progression_m"]), float(ligne["credit_m"])) >= .10)


class Frequence:
    """Fenêtre indépendante du lissage des courbes. Ignorer les fins tardives de l'ancien palier."""
    def __init__(self, etape=-1, libre=False):
        self.etape = etape
        self.libre = libre
        self.valeurs = deque(maxlen=200)

    def ajouter(self, ligne):
        niveau = int(ligne["etape"])
        if niveau < self.etape:
            return
        if niveau > self.etape:
            self.valeurs.clear()
            self.etape = niveau
        if niveau > 0 and "credit_m" not in ligne:
            return
        self.libre = int(ligne.get("regles") or 0)==LIBRE
        if self.libre or niveau==0:
            self.valeurs.append(int(ligne["issue"]=="Reussite"))
        else:
            self.valeurs.append(min(2,int(ligne["pas"])) if avance(ligne) else 0)

    @property
    def doubles(self):
        return list(self.valeurs)[-100:].count(2)

    def bilan(self):
        liste = list(self.valeurs)
        n = min(len(liste), 100)
        if not n:
            return None, ("En attente des premiers essais libres" if self.libre else "En attente des premiers épisodes du palier"), ""
        ok = sum(map(bool,liste[-n:]))
        taux = 100*ok/n
        nom = "Équilibre réussi" if self.etape == 0 else "Avancée vers la liasse"
        aide = ("Pendant l’équilibre, seule la stabilité est évaluée. La marche sera mesurée au palier suivant."
                if self.etape == 0 else "Au moins un pas et 10 cm de rapprochement validés en fin d’épisode, sans chute ni sortie.")
        if self.libre:
            nom = "Cibles atteintes"
            aide = "Le bassin est entré à 38 cm de la liasse avant la fin des 12 s. Aucun pas ni appui imposé."
        texte = f"{nom}  ·  {taux:.0f} %  ({ok}/{n})"
        if len(liste)==200:
            variation = ok-sum(map(bool,liste[:100]))
            texte += f"   ·   {variation:+d} pt" + ("s" if abs(variation) > 1 else "")
        aide += ("\nFréquence sur les 100 derniers épisodes du palier ou sur les épisodes disponibles."
                 "\nL’écart compare les deux derniers groupes de 100. Les essais partagent un cerveau qui évolue.")
        return taux, texte, aide


def derniers(dossier, etape=-1, libre=False):
    """Accès borné à la fin du journal en direct, même après des millions d’épisodes."""
    f = Frequence(etape, libre)
    try:
        with (Path(dossier)/"episodes.csv").open("rb") as source:
            titre = source.readline()
            if not titre.endswith(b"\n"):
                return f
            debut = source.tell()
            taille = source.seek(0, 2)
            source.seek(max(debut, taille-160_000))
            if source.tell()>debut:
                source.readline()
            lignes = source.read().split(b"\n")[:-1]
            noms = titre.decode("utf-8-sig").strip().split(",")
            for x in lignes[-260:]:
                try:
                    f.ajouter(dict(zip(noms, x.decode().strip().split(","), strict=True)))
                except (KeyError, ValueError):
                    continue
    except OSError:
        pass
    return f
