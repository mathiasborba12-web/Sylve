"""Test sans apprentissage de l'objectif libre et du pont ML-Agents, seul et en Turbo."""
import csv
from pathlib import Path
import sys
import time

import numpy as np
import torch

racine = Path(__file__).resolve().parents[1]
sys.path.insert(0,str(racine/"Entrainement"))
from commun import charger, publier, ecrire, DEFAUTS, COURSE, LIBRE, SANS_POSTURE
from liaison import ouvrir_unity, avancer
from reseau import ouvrir, configurer
from suivi import Historique
from reperes import derniers
from apprentissage import cursus_depart


def recevoir(d, acteur, etat, turbo, nombre):
    d.mkdir(parents=True)
    opt = dict(mode="entrainer", dossier=str(d), nom="Test de déplacement libre",
               vitesse=1, sansRendu=True, turbo=turbo, regles=LIBRE, arenes=nombre, graine=88339,
               poids=COURSE, reprise=False)
    opt.update(cursus_depart(etat["cursus"],opt))
    assert opt["etape"]==2 and opt["historique"]==[] and etat["cursus"]["etape"]==0
    publier(d/"session.json", opt)
    env, nom, dec = ouvrir_unity(d, opt)
    comptes, fins = {}, []
    positif = negatif = 0
    try:
        with torch.no_grad():
            for _ in range(248):
                ids = dec.agent_id
                x = torch.from_numpy(dec.obs[0])
                assert x.shape==(nombre,138) and torch.isfinite(x).all()
                assert np.all(x.numpy()[:,46]==1.) and not np.any(x.numpy()[:,44:46])
                actions = torch.tanh(acteur.acteur(x)).numpy()
                dec, gains, suite = avancer(env, nom, dec, actions)
                positif += np.sum(gains>.00001)
                negatif += np.sum(gains<-.00001)
                for i, agent in enumerate(ids):
                    comptes[agent] = comptes.get(agent,0.)+float(gains[i])
                    if suite[i]<0:
                        fins.append(comptes.pop(agent))
        if turbo:
            env.publier(force=True)
    finally:
        ecrire(d/"CLOTURE","Fin du contrôle")
        env.close()
    with (d/"episodes.csv").open(encoding="utf-8-sig") as f:
        lignes = list(csv.DictReader(f))
    assert positif and negatif and len(lignes)==len(fins)>=nombre
    assert {int(x["arene"]) for x in lignes}==set(range(1,nombre+1))
    for x in lignes:
        assert x["etape"]=="2" and x["regles"]==str(LIBRE)
        assert x["issue"] in ("Reussite","Temps","Sortie") and x["pivot_deg"]==""
        assert not any(abs(float(x[k]))>.000001 for k in SANS_POSTURE)
        assert abs(sum(float(x[k]) for k in DEFAUTS)-float(x["score"]))<.00005
        assert abs(float(x["temps"])+.1*float(x["duree_s"]))<.00001
        assert 0<=float(x["corps_au_sol_s"])<=float(x["duree_s"])+.0001
        if x["issue"]=="Temps":
            assert float(x["duree_s"])==12. and float(x["chute"])==float(x["velocite"])==0.
            assert abs(float(x["credit_m"])-float(x["progression_m"]))<.00001
        if x["issue"]=="Reussite":
            assert float(x["distance_finale_m"])<=.38001 and float(x["reussite"])==8.
            assert abs(float(x["velocite"])-2*(float(x["distance_depart_m"])-.38)/float(x["duree_s"]))<.0001
        if x["issue"]=="Sortie":
            assert float(x["chute"])==-4 and float(x["credit_m"])<=0
    assert any(float(x["corps_au_sol_s"])>5 and x["issue"]=="Temps" for x in lignes)
    assert any(float(x["progression_au_sol_m"])>0 for x in lignes)
    valeurs = [float(x["score"]) for x in lignes]
    erreur = np.max(np.abs(np.sort(valeurs)-np.sort(fins)))
    assert erreur<.0001
    h = Historique(d,len(lignes))
    assert h.actualiser()==len(lignes) and h.mauvais==0 and h.frequence.libre
    def moy(k):
        return np.mean([float(x[k]) for x in lignes])
    r=h.dernier
    assert abs(r["corps"]-moy("corps_au_sol_s"))<.00001
    assert abs(r["avance_sol"]-moy("progression_au_sol_m"))<.00001
    assert abs(r["approche"]-moy("progression_m")/moy("duree_s"))<.00001
    assert abs(r["points"]-np.mean(valeurs))<.00001
    if not any(x["issue"]=="Reussite" for x in lignes):
        assert r["arrivee"] is None
    assert "Cibles atteintes" in derniers(d,2).bilan()[1]
    assert charger(d/"cursus.json")["etape"]==2
    mode = "Turbo" if turbo else "Lecteur unique"
    return (f"{mode} • {nombre} agents • {248*nombre} décisions • {len(lignes)} fins. "
            f"Contact moyen hors pieds {r['corps']:.3f} s. "
            f"Écart absolu maximal entre ML-Agents et le score journalisé {erreur:.7g} pt.")


if __name__=="__main__":
    configurer()
    acteur, _, etat=ouvrir()
    avant=torch.nn.utils.parameters_to_vector(acteur.parameters()).detach().clone()
    base=racine/".cache"/("deplacement-"+str(time.time_ns()))
    rapport=[]
    for turbo, n in ((False,8),(True,16),(True,64)):
        texte=recevoir(base/str(n),acteur,etat,turbo,n)
        print(texte,flush=True)
        rapport.append(texte)
    assert torch.equal(avant,torch.nn.utils.parameters_to_vector(acteur.parameters()).detach())
    rapport.append("Acteur vierge figé. Aucun apprentissage. Aucune sauvegarde de modèle.")
    ecrire(racine/"Tests/Rapports/Deplacement.txt","\n".join(rapport)+"\n")
