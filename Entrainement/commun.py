"""Contrats de fichier du lanceur. Aucun import de Torch ou d'Unity dans l'interface."""
from __future__ import annotations

import json
import math
import os
import re
import time
import unicodedata
from datetime import datetime
from pathlib import Path

RACINE = Path(__file__).resolve().parents[1]
APPLI = RACINE / "Application" / "Sylve.exe"
# Une installation côte à côte garde les apprentissages hors de la version.
INSTALLE = (RACINE / "installation.sylve-nsi").is_file() and RACINE.parent.name == "versions"
DONNEES = RACINE.parents[1] / "Donnees" if INSTALLE else RACINE
EXPERIENCES = DONNEES / "Experiences"
SESSIONS = DONNEES / "Sessions"
COMPARAISONS = DONNEES / "Comparaisons"
PROFILS = DONNEES / "Profils"
VIERGE = RACINE / "ProjetUnity" / "Assets" / "Sylve" / "Resources" / "Initial.bytes"
PALIERS = ("Équilibre", "Premiers pas", "Cibles variées")
CAMERAS = ("Anneau", "Panoramique", "Profil des jambes", "Trois quarts", "Caméra libre")
PAR_ETAGE = 16
MAX_ARENES = 4 * PAR_ETAGE
REGLES = 3
LIBRE = 4  # Variante sans contrainte de posture, jamais un quatrième palier du cursus.


def verifier_effectif(n):
    if type(n) is not int or not 1 <= n <= MAX_ARENES:
        raise ValueError(f"Le nombre d’agents doit être compris entre 1 et {MAX_ARENES}.")
    return n


def repartition(n):
    etages = (verifier_effectif(n) + PAR_ETAGE - 1) // PAR_ETAGE
    taille, reste = divmod(n, etages)
    return tuple(taille + (i < reste) for i in range(etages))


COEFFICIENTS = (
    ("equilibre", "Équilibre", 1., 3., "Renforce la stabilité et pénalise les postures penchées."),
    ("progression", "Progression", 3., 9., "Valorise chaque mètre gagné vers la cible avec des pas."),
    ("velocite", "Vélocité", .50, 3., "Valorise une allure proche de 0,65 m/s en direction de la liasse."),
    ("face", "Face à la cible", 1., 3., "Récompense le pivot du bassin puis les pas dans l’axe de la liasse."),
    ("reussite", "Réussite", 6., 18., "Augmente le bonus lorsque l’objectif du palier est atteint."),
    ("chute", "Chute ou sortie", 2., 8., "Retire plus de points à la chute ou à la sortie du cercle."),
    ("glissement", "Glissement", .45, 2., "Pénalise davantage le dérapage des pieds en appui."),
    ("effort", "Effort articulaire", .08, .60, "Pénalise davantage les moteurs proches de leur limite."),
    ("temps", "Temps (pt/s)", .05, 2., "Points retirés à chaque agent par seconde simulée, à tous les paliers."),
)
DEFAUTS = {cle: defaut for cle, _, defaut, *_ in COEFFICIENTS}
MARCHE = dict(equilibre=1., progression=4., velocite=1.8, face=1., reussite=4.,
              chute=1.6, glissement=.15, effort=.04, temps=.04)

COURSE = dict(equilibre=0., progression=2., velocite=2., face=0., reussite=8.,
              chute=4., glissement=0., effort=0., temps=.10)
SANS_POSTURE = frozenset(("equilibre", "face", "glissement", "effort"))


def pour_objectif(poids, regles):
    """Les coefficients sans effet sont aussi à zéro dans les profils et les journaux."""
    p = valider(poids)
    if regles==LIBRE:
        for cle in SANS_POSTURE:
            p[cle] = 0.
    return p


def date():
    return datetime.now().astimezone().isoformat(timespec="seconds")


def identifiant():
    return datetime.now().strftime("%Y%m%d-%H%M%S-%f")[:-3]


def nom_valide(nom):
    nom = " ".join(nom.split()).strip(" .")
    if len(nom) > 48 or not nom:
        raise ValueError("Donne un nom de 1 à 48 caractères.")
    if any(c in nom for c in r'\/:*?"<>|') or any(ord(c) < 32 for c in nom):
        raise ValueError("Utilise un nom sans caractères réservés par Windows.")
    return nom


def slug(nom):
    nom = unicodedata.normalize("NFKD", nom_valide(nom)).encode("ascii", "ignore").decode()
    return re.sub("[^A-Za-z0-9]+", "-", nom).strip("-") or "Sylve"


def valider(poids):
    # Les profils et branches sont modifiables. Proposer le nouveau tarif
    # s'il manque, en conservant la vélocité nulle des premiers modèles.
    # Un ancien profil, une reprise ou un exemple sans "face" conserve son score.
    poids = {"velocite": 0., "face": 0., "temps": DEFAUTS["temps"], **poids}
    resultat = {}
    for cle, nom, _, maximum, _ in COEFFICIENTS:
        valeur = float(poids[cle])
        if not math.isfinite(valeur) or not 0 <= valeur <= maximum:
            raise ValueError(f"{nom} hors plage.")
        resultat[cle] = round(valeur, 3)
    return resultat


def bareme_enregistre(poids):
    """Conserver le calcul d'origine en reprise et en observation.

    Avant le curseur Temps, la marche intégrait un coût dans Équilibre.
    Unity distingue l'absence de la clé d'un zéro choisi explicitement.
    """
    resultat = valider(poids)
    if "temps" not in poids:
        del resultat["temps"]
    return resultat


def lire(fichier, defaut=None):
    try:
        return Path(fichier).read_text(encoding="utf-8-sig")
    except (OSError, UnicodeError):
        return defaut


def charger(fichier, defaut=None):
    try:
        return json.loads(lire(fichier, ""))
    except (TypeError, ValueError):
        return defaut


def ecrire(fichier, texte):
    fichier = Path(fichier)
    fichier.parent.mkdir(parents=True, exist_ok=True)
    temp = fichier.with_name(fichier.name + f".{os.getpid()}.part")
    temp.write_text(texte, encoding="utf-8")
    for n in range(10):
        try:
            os.replace(temp, fichier)
            return
        except PermissionError:
            if n == 9:
                raise
            time.sleep(.015)


def publier(fichier, dico):
    ecrire(fichier, json.dumps(dico, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


def choisir_dossier(racine, nom):
    chemin = racine / (identifiant() + "-" + slug(nom))
    chemin.mkdir(parents=True)
    return chemin


def arguments_unity(dossier: Path, largeur=1600, hauteur=900, sans_rendu=False):
    base = ["--session", str(dossier / "session.json"), "-logFile", str(dossier / "Unity.log")]
    if sans_rendu:
        return base + ["-batchmode", "-nographics"]
    return base + ["-force-d3d11", "-screen-fullscreen", "0", "-screen-width", str(largeur),
                   "-screen-height", str(hauteur)]


def liste_experiences():
    resultats = []
    for p in sorted(EXPERIENCES.glob("*/parametres.json"), reverse=True):
        info = charger(p)
        if info and "nom" in info:
            resultats.append((p.parent, info))
    return resultats


def catalogue():
    yield dict(nom="Initial commun", etiquette="Avant apprentissage", decisions=0, etape=0,
               modele=str(VIERGE), chemin="", dossier="", poids=dict(DEFAUTS), maj=0, regles=REGLES)
    for dossier, params in liste_experiences():
        poids = bareme_enregistre(params["poids"])
        for fiche in sorted((dossier / "modeles").glob("*.json"), reverse=True):
            info = charger(fiche)
            if info and fiche.with_suffix(".sylve").exists() and fiche.with_suffix(".pt").exists():
                yield {**info, "nom": params["nom"], "chemin": str(fiche.with_suffix(".pt")),
                       "dossier": str(dossier), "modele": str(fiche.with_suffix(".sylve")),
                       "poids": poids, "regles": params.get("regles", 2)}


def preparer_observation(modele, options, palier=None):
    verifier_effectif(options["arenes"])
    fixe = options.get("parcoursFixe", 0)
    if type(fixe)!=int or not 0<=fixe<=48 or (fixe and (modele["etape"] if palier is None else palier) not in (2,LIBRE)):
        raise ValueError("Le parcours fixe doit être compris entre 1 et 48, en cibles variées ou en déplacement libre.")
    dossier = choisir_dossier(SESSIONS, modele["nom"])
    param = {**options, "nom": modele["nom"], "mode": "observer", "dossier": str(dossier),
             "modele": modele["modele"], "poids": bareme_enregistre(modele["poids"]),
             "etape": modele["etape"] if palier is None else palier, "regles": modele.get("regles", 2),
             "graine": modele["graine"] if modele.get("demonstration") else time.time_ns() % 10000000}
    # Un modèle figé peut aussi être filmé dans l’autre exercice.
    # Aucun fichier du modèle n'est changé par cette substitution.
    if palier==LIBRE or (palier is None and modele.get("regles")==LIBRE):
        p = modele["poids"] if modele.get("regles")==LIBRE else COURSE
        param.update(regles=LIBRE, etape=2, poids=pour_objectif(p,LIBRE))
    elif modele.get("regles")==LIBRE:
        param.update(regles=REGLES, poids=dict(MARCHE))
    if fixe:
        param["graine"] = 1507
    if not fixe and modele.get("demonstration") and modele.get("avantPrise") and palier!=LIBRE:
        # Retrouver la série de tirages de la prise, sans rejouer les essais précédents.
        param["episodes"] = [int(modele["avantPrise"])] * options["arenes"]
    publier(dossier / "session.json", param)
    return dossier


def preparer_experience(nom, options, poids, origine=None, reprendre=False):
    verifier_effectif(options["arenes"])
    nom = nom_valide(nom)
    origine = origine or next(catalogue())
    if reprendre:
        if not origine.get("dossier"):
            raise ValueError("Sélectionne la sauvegarde d’une expérience existante.")
        exp = Path(origine["dossier"])
        params = charger(exp / "parametres.json")
        graine = params.get("graine", 1701)
        regles = params.get("regles", 2)
        poids = bareme_enregistre(params["poids"])
        nom = params["nom"]
        derniere = next((p for p in catalogue() if p["dossier"] == str(exp)), None)
        if not derniere or derniere["chemin"] != origine["chemin"]:
            raise ValueError("Pour repartir d’une sauvegarde antérieure, crée une branche dans une nouvelle expérience.")
    else:
        regles = options.get("regles", REGLES)
        if regles not in (REGLES, LIBRE):
            raise ValueError("Objectif d’entraînement inconnu.")
        poids = pour_objectif(poids, regles)
        graine = int(options.get('graine', time.time_ns() % 2147483647))
        exp = choisir_dossier(EXPERIENCES, nom)
        (exp / "modeles").mkdir()
        publier(exp / "parametres.json", {"nom": nom, "cree": date(), "poids": poids,
                "arenes": options["arenes"], "origine": origine["modele"], "graine": graine,
                "version": 3, "regles": regles})
    dossier = exp / "sessions" / identifiant()
    dossier.mkdir(parents=True)
    config = {**options, "nom": nom, "mode": "entrainer", "graine": graine, "poids": poids,
              "dossier": str(dossier), "origine": origine["chemin"], "reprise": reprendre,
              "cree": date(), "regles": regles}
    publier(dossier / "demande.json", config)
    return dossier


def preparer_comparaison(a, b, libre=None):
    if libre is None:
        libre = any(m.get("regles")==LIBRE for m in (a,b))
    dossier = choisir_dossier(COMPARAISONS, "Comparaison")
    publier(dossier / "demande.json", dict(a=a, b=b, essais=48, graine=1507, arenes=16, cree=date(),
                                           regles=LIBRE if libre else 0))
    return dossier
