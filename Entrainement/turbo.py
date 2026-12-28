"""Lecteurs Unity locaux sans rendu, synchronisés sur les décisions d'un unique acteur."""
from __future__ import annotations

import csv
import os
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from types import SimpleNamespace
import numpy as np
from commun import charger, ecrire, publier, repartition, verifier_effectif, LIBRE, REGLES


def tailles_turbo(n):
    """Au moins huit agents par lecteur sauf petit groupe. Garder du temps pour PPO."""
    verifier_effectif(n)
    k = max(1, min(6, (os.cpu_count() or 2)//2, n // 8))
    return [n // k + int(j < n % k) for j in range(k)]


def consigner(cursus, ligne, version):
    """Même fenêtre et mêmes seuils que Cursus.Consigner, sur l'ensemble des lecteurs."""
    palier = int(ligne["etape"])
    i = int(ligne["arene"])-1
    if not 0 <= i < len(cursus["episodes"]) or int(ligne["episode"]) != cursus["episodes"][i]+1:
        raise RuntimeError("Compteur d’épisodes incohérent dans le groupe Turbo.")
    cursus["episodes"][i] += 1
    cursus["parEtape"][palier] += 1
    if palier != cursus["etape"]:
        return False
    if version == REGLES:
        taille, seuil = (64, .65) if palier == 0 else (128, .50)
    else:
        taille, seuil = (96, .80) if palier == 0 else (128, .65)
    h = cursus["historique"]
    deux = version == REGLES and palier == 1 and float(ligne["distance_depart_m"]) > .74
    h.append((2 if deux else 1) if ligne["issue"] == "Reussite" else 0)
    del h[:-taille]
    assez_de_pas = version != REGLES or palier != 1 or h.count(2) >= 16
    if version != LIBRE and palier < 2 and assez_de_pas and len(h) == taille and sum(map(bool,h)) >= taille * seuil:
        cursus["etape"] += 1
        h.clear()
        return True
    return False


class Groupe:
    def __init__(self, dossier, config):
        self.dossier = Path(dossier)
        self.n = config["arenes"]
        self.tailles = tailles_turbo(self.n)
        self.version = config.get("regles", 0)
        if self.version==LIBRE:
            config = dict(config, etape=2)
        self.debut_decisions = config.get("decisionsDepart", 0)
        episodes = list(config.get("episodes", []))
        episodes.extend([0]*(max(16,self.n)-len(episodes)))
        self.cursus = dict(etape=config.get("etape", 0), historique=list(config.get("historique", [])),
                           episodes=episodes, parEtape=list(config.get("parEtape",[0,0,0])))
        self.tours = self.termines = 0
        self.derniere = 0.
        self.sortie = None
        self.ferme = False
        self.pool = ThreadPoolExecutor(max_workers=len(self.tailles), thread_name_prefix="Sylve")
        self.unites = []
        offset = 0
        for j, taille in enumerate(self.tailles):
            d = self.dossier/"lecteurs"/f"{j+1:02d}"
            d.mkdir(parents=True, exist_ok=True)
            opt = dict(config, dossier=str(d), arenes=taille, premierAgent=offset, groupeTurbo=self.n,
                       turbo=False, sansRendu=True, episodes=episodes[offset:offset+taille], historique=[], parEtape=[0,0,0])
            publier(d/"session.json",opt)
            self.unites.append(SimpleNamespace(d=d,opt=opt,debut=offset,fin=offset+taille,env=None,f=None))
            offset += taille
        try:
            self.executer(self.ouvrir)
            self.sortie = (self.dossier/"episodes.csv").open("x", encoding="utf-8", newline="")
            self.writer = csv.DictWriter(self.sortie,fieldnames=self.unites[0].csv.fieldnames)
            self.writer.writeheader()
            self.sortie.flush()
            self.depart = time.monotonic()
            self.publier(force=True)
        except BaseException:
            self.close()
            raise

    def executer(self, fonction):
        futures = [self.pool.submit(fonction,u) for u in self.unites]
        # Attendre aussi les lecteurs qui ont réussi si l'un échoue au lancement.
        from concurrent.futures import wait
        wait(futures)
        for f in futures:
            f.result()

    @staticmethod
    def ouvrir(u):
        from liaison import ouvrir_unity
        u.env,u.nom,u.dec = ouvrir_unity(u.d,u.opt)
        u.f = (u.d/"episodes.csv").open(encoding="utf-8-sig", newline="")
        u.csv = csv.DictReader(u.f)
        if not u.csv.fieldnames or "score" not in u.csv.fieldnames:
            raise RuntimeError("Le lecteur Turbo n'a pas ouvert son journal.")

    def observations(self):
        return SimpleNamespace(obs=[np.concatenate([u.dec.obs[0] for u in self.unites])],
            agent_id=np.concatenate([u.dec.agent_id.astype(np.int64)*8+j for j,u in enumerate(self.unites)]))

    def pas(self, actions):
        from liaison import avancer
        if actions.shape != (self.n,30):
            raise ValueError("Nombre de commandes incohérent en mode Turbo.")
        def pas_local(u):
            u.dec,u.gains,u.suite = avancer(u.env,u.nom,u.dec,actions[u.debut:u.fin])
            u.suite[u.suite>=0] += u.debut
        self.executer(pas_local)
        self.tours += 1
        lignes = []
        for u in self.unites:
            # Unity vide la ligne avant d'annoncer la fin au prochain échange.
            for _ in range(np.count_nonzero(u.suite < 0)):
                ligne = next(u.csv,None)
                if ligne is None or not u.debut < int(ligne["arene"]) <= u.fin:
                    raise RuntimeError("Épisode Unity absent ou attribué au mauvais groupe.")
                lignes.append(ligne)
        for ligne in lignes:
            if consigner(self.cursus,ligne,self.version):
                for u in self.unites:
                    ecrire(u.d/("PALIER-"+str(self.cursus["etape"])), "Palier commun")
            self.termines += 1
            self.writer.writerow(ligne)
        if lignes:
            self.sortie.flush()
        self.publier()
        return self.observations(), np.concatenate([u.gains for u in self.unites]), np.concatenate([u.suite for u in self.unites])

    def publier(self, force=False):
        maintenant = time.monotonic()
        if not force and maintenant-self.derniere < .4:
            return
        self.derniere = maintenant
        h = self.cursus["historique"]
        duree = self.tours/20.
        temps = max(.001,getattr(self, 'fin', maintenant)-self.depart)
        publier(self.dossier/"cursus.json",self.cursus)
        publier(self.dossier/"direct.json",dict(statut="fermé" if self.ferme else "actif",turbo=True,
            vitesse=1,lecteurs=len(self.tailles),frequence=0,reel=duree/temps,duree=duree,
            reussite=sum(map(bool,h))/max(1,len(h)),decisions=self.debut_decisions+self.tours*self.n,
            episode=self.cursus["episodes"][0]+1,arene=1,etape=self.cursus["etape"],termines=self.termines,
            etage=1,etages=len(repartition(self.n)),arenes=self.n,debit=self.tours*self.n/temps))

    def close(self):
        if self.ferme:
            return
        self.fin = time.monotonic()
        self.ferme=True
        def fermer(u):
            if u.f:
                u.f.close()
            if u.env:
                ecrire(u.d/"CLOTURE","Fin du groupe")
                u.env.close()
                if (u.d/"erreur-unity.txt").exists():
                    raise RuntimeError((u.d/"erreur-unity.txt").read_text(encoding="utf-8-sig"))
        try:
            self.executer(fermer)
        finally:
            self.pool.shutdown(wait=True)
            if self.sortie:
                self.sortie.close()
            if hasattr(self,"depart"):
                self.publier(force=True)
