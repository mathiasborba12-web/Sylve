"""Entraînement PPO en temps réel et points de reprise. Appelé par le lanceur."""
from __future__ import annotations

import csv
import json
import math
import os
import platform
import time
from pathlib import Path

import numpy as np
import torch

from commun import charger, publier, date, identifiant, ecrire, bareme_enregistre, verifier_effectif, PALIERS, LIBRE, REGLES
from liaison import ouvrir_unity, avancer
from ppo import Exploration, optimiser
from reseau import configurer, ouvrir, enregistrer, INITIAL, DIMENSIONS, PPO


def espacer(n):
    return f"{n:,}".replace(",", " ")


def sauvegarder(exp, dossier, pi, adam, decisions, maj, cursus, etiquette):
    racine = exp / "modeles" / (f"{decisions:012d}-" + identifiant())
    fiche = dict(etiquette=etiquette, decisions=int(decisions), maj=int(maj), etape=cursus["etape"],
                 cree=date(), session=dossier.name, episodes=sum(cursus["episodes"]))
    enregistrer(racine.with_suffix(".pt"), pi, adam, decisions, maj, cursus)
    pi.exporter(racine.with_suffix(".sylve"))
    # Seule la fiche JSON rend le point de reprise visible dans le catalogue.
    publier(racine.with_suffix(".json"), fiche)
    print(etiquette, racine.name, flush=True)
    return racine.with_suffix(".pt")


def cursus_depart(cursus, demande):
    """Une branche libre saute l’équilibre, même à partir du cerveau vierge."""
    version = demande.get("regles", 2)
    if version==LIBRE:
        return {**cursus, "etape": 2, "historique": cursus["historique"] if demande["reprise"] else []}
    if version==REGLES and not demande["reprise"]:
        return {**cursus, "historique": []}
    return cursus


def entrainer(dossier: Path, statut):
    configurer()
    from mlagents_envs import __version__ as version_ml
    demande = charger(dossier / "demande.json")
    exp = dossier.parent.parent
    params = charger(exp / "parametres.json")
    demande["poids"] = bareme_enregistre(demande["poids"])
    if (demande["poids"] != bareme_enregistre(params["poids"])
            or demande.get("regles", 2) != params.get("regles", 2)):
        raise ValueError("La configuration demandée ne correspond pas à cette expérience.")
    n = verifier_effectif(demande["arenes"])
    verification = bool(demande.get("verification", False))
    statut("Préparation du réseau")
    source = Path(demande["origine"]) if demande["origine"] else INITIAL
    pi, adam, depart = ouvrir(source)
    exploration = Exploration(n, demande["poids"]) if demande.get("regles", 2) == REGLES else None
    if exploration:
        pi.bruit_marche = exploration.parametres["bruit_normal"]
    decisions = d0 = int(depart["decisions"])
    maj = maj0 = int(depart["mises_a_jour"])
    cursus = cursus_depart(depart["cursus"], demande)
    derniere_etape = cursus["etape"]
    effectif = sum(cursus["episodes"])
    spec = {**demande, **cursus, "decisionsDepart": decisions, "dimensions": list(DIMENSIONS),
            "ppo": PPO, "python": platform.python_version(), "torch": str(torch.__version__),
            "mlagents_envs": version_ml, "numpy": str(np.__version__)}
    if exploration:
        spec["essais_flexion"] = exploration.parametres
    publier(dossier / "session.json", spec)
    derniere = source
    if not demande["reprise"]:
        derniere = sauvegarder(exp, dossier, pi, adam, decisions, maj, cursus,
                               "État initial" if decisions == 0 else "Début de branche")
    baseline = torch.nn.utils.parameters_to_vector(pi.acteur.parameters()).detach().clone()
    statut("Connexion à Unity", decisions=decisions, maj=maj)
    env, nom, dec = ouvrir_unity(dossier, spec)
    nb_fins = 0
    vmax = activite = 0.
    mini_obs, maxi_obs = math.inf, -math.inf
    somme_gains = 0.
    debut = dernier_temps = time.monotonic()
    dernier_compteur = decisions
    derniere_publication = 0.
    arret = dossier / "STOP"
    facteur_pas = 1.
    fichier_ppo = dossier / "mises-a-jour.csv"
    file = fichier_ppo.open("w", encoding="utf-8", newline="")
    csv_ppo = None
    erreur = None
    try:
        # L'API resynchronise les agents à chaque échange, mais conserve les fins
        # individuelles. Aucun reset global n'est demandé au cours de l'entraînement.
        while not arret.exists():
            lot = []
            for t in range(PPO["horizon"]):
                if arret.exists():
                    break
                x = torch.from_numpy(dec.obs[0].copy())
                actions, brut, logp, valeurs = pi.prendre(x)
                if exploration:
                    actions = exploration.appliquer(x, brut, actions)
                suivante, gains, suite = avancer(env, nom, dec, actions.numpy())
                if exploration:
                    exploration.suivre(suite, x, actions, gains)
                lot.append((x, brut, logp, valeurs, torch.from_numpy(gains), torch.from_numpy(suite)))
                nb_fins += int(np.sum(suite < 0))
                somme_gains += float(gains.sum())
                decisions += n
                vmax = max(vmax, float(actions.abs().max()))
                activite += float(actions.abs().sum())
                mini_obs = min(mini_obs, float(x.min()))
                maxi_obs = max(maxi_obs, float(x.max()))
                dec = suivante
                maintenant = time.monotonic()
                if maintenant - derniere_publication >= .55:
                    statut("Entraînement", decisions=decisions, maj=maj, episodes=nb_fins,
                           debit=(decisions-d0)/max(.001, maintenant-debut), sauvegarde=str(derniere))
                    derniere_publication = maintenant
            if len(lot)*n >= 64:
                # Ramener les variations brusques de la politique vers la
                # divergence cible de PPO une fois les premiers succès obtenus.
                ajuste = exploration and exploration.nombre>=exploration.parametres["seuil"]
                actif = int(dec.obs[0][:,44:47].mean(axis=0).argmax())
                taux = PPO["apprentissage"]*(facteur_pas if ajuste and actif==1 else 1.)
                for groupe in adam.param_groups:
                    groupe["lr"]=taux
                bilan = optimiser(pi, adam, lot, torch.from_numpy(dec.obs[0].copy()))
                if exploration:
                    bilan["taux_ppo"] = taux
                    for groupe in adam.param_groups:
                        groupe["lr"]=PPO["apprentissage"]
                    if ajuste and actif==1:
                        rapport = PPO["divergence"]/max(1e-8,bilan["divergence"])
                        facteur_pas = max(.12,min(1.,facteur_pas*min(1.1,math.sqrt(rapport))))
                    bilan["revisions"] = exploration.revoir(pi,adam,actif)
                    bilan["bons_essais"] = exploration.nombre
                    bilan["deux_pas"] = exploration.doubles_total
                maj += 1
                ligne = dict(decisions=decisions, mise_a_jour=maj, **bilan)
                if csv_ppo is None:
                    csv_ppo = csv.DictWriter(file, fieldnames=list(ligne))
                    csv_ppo.writeheader()
                csv_ppo.writerow(ligne)
                file.flush()
            if not lot:
                break
            if spec.get("turbo"):
                env.publier(force=True)
            cursus = charger(dossier / "cursus.json", cursus)
            changement = derniere_etape != cursus["etape"]
            maintenant = time.monotonic()
            if verification and maj-maj0 >= 3:
                ecrire(arret, "Fin du contrôle après trois lots PPO")
            if not arret.exists() and (verification or changement or
                    decisions-dernier_compteur >= PPO["sauvegarde"] or
                    maintenant-dernier_temps >= PPO["sauvegarde_secondes"]):
                etiquette = "Palier · " + PALIERS[cursus["etape"]] if changement else "Intermédiaire"
                derniere = sauvegarder(exp, dossier, pi, adam, decisions, maj, cursus, etiquette)
                dernier_compteur, dernier_temps = decisions, maintenant
                derniere_etape = cursus["etape"]
    except Exception as exc:
        # Une fermeture de la fenêtre peut interrompre l'échange en cours.
        # F10 et le bouton du lanceur sont les commandes d'arrêt recommandées.
        if not (arret.exists() and type(exc).__name__ in {
                "UnityCommunicatorStoppedException", "UnityEnvironmentException", "UnityTimeOutException"}):
            erreur = exc
    finally:
        file.close()
        statut("Sauvegarde en cours", decisions=decisions, maj=maj)
        ecrire(dossier / "CLOTURE", "Échanges terminés")
        try:
            env.close()
        except Exception as exc:
            if erreur is None and not arret.exists():
                erreur = exc
        cursus = charger(dossier / "cursus.json", cursus)
        if all(bool(torch.isfinite(p).all()) for p in pi.parameters()):
            derniere = sauvegarder(exp, dossier, pi, adam, decisions, maj, cursus,
                                   "Dernier état valide" if erreur else "Arrêt")
    if erreur:
        raise erreur
    if (dossier / "erreur-unity.txt").exists():
        raise RuntimeError((dossier / "erreur-unity.txt").read_text(encoding="utf-8"))
    # Relecture du checkpoint et de l'état d'Adam, sans nouvelle itération.
    relue, optimiseur, point = ouvrir(derniere)
    param = torch.nn.utils.parameters_to_vector(pi.acteur.parameters()).detach()
    param_relu = torch.nn.utils.parameters_to_vector(relue.acteur.parameters()).detach()
    ecart = (param_relu-param).abs().max().item()
    variation = torch.linalg.vector_norm(param-baseline).item()
    if ecart != 0. or point["decisions"] != decisions or point["mises_a_jour"] != maj:
        raise RuntimeError("Échec du contrôle de relecture.")
    resultat = dict(comportement=nom, dimensions=list(DIMENSIONS), arenes=n,
                    decisions_depart=d0, decisions_fin=decisions, decisions=decisions-d0,
                    episodes_recus=nb_fins, episodes_unity=sum(cursus["episodes"])-effectif,
                    mises_a_jour=maj-maj0, mises_a_jour_cumulees=maj, secondes=round(time.monotonic()-debut, 3),
                    observation_min=mini_obs if decisions>d0 else None,
                    observation_max=maxi_obs if decisions>d0 else None, action_max_abs=vmax,
                    action_moyenne_abs=activite/max(1, (decisions-d0)*DIMENSIONS[-1]),
                    somme_recompenses=somme_gains, variation_norme_acteur=variation, ecart_relecture=ecart,
                    tenseurs_adam_recharges=len(optimiseur.state),
                    modele=str(derniere), verification=verification, etape=cursus["etape"])
    if exploration:
        resultat.update(bons_essais=exploration.nombre, revisions=exploration.iterations,
                        deux_pas=exploration.doubles_total)
    publier(dossier / "bilan.json", resultat)
    if verification:
        if not (maj > maj0 and variation > 0 and vmax > 0 and len(optimiseur.state) > 0 and nb_fins > 0
                and nb_fins == resultat["episodes_unity"]):
            raise RuntimeError("Vérifier le bilan technique de l'entraînement court.")
    statut("Modèle sauvegardé", termine=True, decisions=decisions, maj=maj,
           episodes=nb_fins, sauvegarde=str(derniere))
