"""Boucle PPO compacte pour une seule politique continue partagée.

Chaque ligne correspond à une décision d'un agent, pas à une image vidéo.
La table suite[t, i] désigne le même épisode à l'instant suivant, ou -1.
"""
from __future__ import annotations

import math

import numpy as np
import torch

from reseau import PPO


class Exploration:
    """Essais aléatoires et mémoire de trajectoires du palier Premiers pas.

    Le bruit est extérieur à la politique. PPO conserve la commande brute et sa
    vraie log-probabilité. En observation libre, l'acteur seul choisit ses angles.
    """
    axes = (13, 16, 24, 27)  # flexion de hanche et de genou, gauche puis droite
    parametres = dict(ecart=.80, proportion=.74, correlation=-.94, bruit_normal=.40,
                      duree_min=3, duree_max=9, memoire=8, reprise_bruit=.95, seuil=32)

    def __init__(self, n, poids):
        self.bruit = torch.zeros((n,4))
        self.niveau = torch.zeros((n,1))
        self.restant = torch.zeros(n,dtype=torch.long)
        self.loin = torch.zeros(n,dtype=torch.bool)
        self.vol = torch.zeros((n,2),dtype=torch.bool)
        self.reception = torch.zeros(n,dtype=torch.bool)
        self.doubles = []
        self.depart = torch.ones(n,dtype=torch.bool)
        self.prix = poids["reussite"]
        self.traces = [[] for _ in range(n)]
        self.meilleurs = []
        self.nombre = self.ajouts = self.iterations = self.doubles_total = 0

    @torch.no_grad()
    def appliquer(self, obs, brut, actions):
        pas = obs[:,45] > .5
        if not pas.any():
            return actions
        debut = self.depart & pas
        param = self.parametres
        if debut.any():
            poids = param["proportion"]/(1+.08*min(self.nombre,60))
            self.niveau[debut] = param["ecart"]*(torch.rand(int(debut.sum()),1)<poids).float()
            self.loin[debut] = obs[debut,25]*6>.74
        if self.nombre>=param["seuil"]:
            # Réouvrir l'exploration sur les parcours longs après le premier
            # contact observé. Les deux jambes gardent la même loi centrée.
            self.vol |= obs[:,[35,43]]>.12
            pose=(self.vol & (obs[:,[34,42]]>0)).any(dim=-1)
            retour=pas & pose & self.loin & ~self.reception
            if retour.any():
                p=.7/(1+.08*min(self.doubles_total,50))
                self.reception[retour]=True
                self.restant[retour]=0
                self.niveau[retour]=param["reprise_bruit"]*(torch.rand(int(retour.sum()),1)<p).float()
        masque = (self.restant <= 0) & pas
        n = int(masque.sum())
        if n:
            tirage = torch.randn((n,4))
            # Des variations centrées et opposées favorisent l'exploration
            # des flexions sans imposer de pied d'appui, de sens ou de cadence.
            r = param["correlation"]
            tirage[:,::2] = math.sqrt(1-r*r)*tirage[:,::2]+r*tirage[:,1::2]
            self.bruit[masque] = tirage
            self.restant[masque] = torch.randint(param["duree_min"],param["duree_max"]+1,(n,))
        self.restant-=1
        actions[:,self.axes] = torch.tanh(brut[:,self.axes] + self.niveau*pas[:,None]*self.bruit)
        return actions

    def suivre(self, suite, obs, actions, gains):
        # Une fin locale peut déplacer toutes les lignes du lot suivant.
        s = torch.as_tensor(suite, dtype=torch.long)
        actifs = s>=0
        self.depart.fill_(True)
        self.depart[s[actifs]]=False
        for valeurs in (self.bruit,self.niveau,self.restant,self.loin,self.vol,self.reception):
            valeurs[s[actifs]]=valeurs[actifs]
            valeurs[self.depart]=0
        if self.prix<1 or not (obs[:,45]>.5).any():
            return
        suivantes=[[] for _ in self.traces]
        o, a = obs.numpy(),actions.numpy()
        for i,j in enumerate(suite.tolist()):
            if o[i,45]<.5:
                continue
            trace=self.traces[i]
            trace.append((o[i].copy(),a[i].copy(),float(gains[i])))
            if j>=0:
                suivantes[j]=trace
            elif (gains[i]>.65*self.prix and o[i,25]*6<=.39 and len(trace)>=4):
                # La récompense terminale, le score total et la proximité
                # doivent tous être favorables. Exclusivement des essais vécus.
                score=sum(c[2] for c in trace)
                if score<=0:
                    continue
                x=torch.from_numpy(np.stack([c[0] for c in trace]))
                cible=torch.from_numpy(np.stack([c[1] for c in trace]))
                long = trace[0][0][25]*6>.74
                if long:
                    self.doubles_total+=1
                memoire=self.doubles if long else self.meilleurs
                memoire.append((score,x,cible))
                memoire.sort(key=lambda t:-t[0])
                del memoire[self.parametres["memoire"]:]
                self.nombre+=1
                self.ajouts+=1
        self.traces=suivantes

    def revoir(self, pi, adam, etape):
        # Apprentissage supervisé auxiliaire des commandes effectivement
        # essayées. L'acteur ne reçoit ni trajectoire écrite ni modèle externe.
        if etape!=1 or not (self.meilleurs or self.doubles):
            return 0
        # Un succès isolé à deux pas ne doit pas remplacer les exemples à un pas.
        liste=self.meilleurs+self.doubles[:4]
        x=torch.cat([e[1] for e in liste])
        cible=torch.cat([e[2] for e in liste])
        n=100 if self.ajouts and self.nombre<=2 else (24 if self.ajouts and self.nombre<10 else 8)
        self.ajouts=0
        for _ in range(n):
            ecart=torch.tanh(pi.acteur(x))-cible
            perte=.5*ecart.square().sum(dim=-1).mean()
            adam.zero_grad(set_to_none=True)
            perte.backward()
            torch.nn.utils.clip_grad_norm_(pi.acteur.parameters(), PPO["gradient"],error_if_nonfinite=True)
            adam.step()
        self.iterations+=n
        return n


@torch.no_grad()
def retours(gains, valeurs, suite, derniere, gamma=PPO["gamma"], lissage=PPO["gae"]):
    avantages = torch.empty_like(valeurs)
    avantage_suivant = torch.zeros_like(derniere)
    valeur_suivante = derniere
    for t in range(len(gains)-1, -1, -1):
        ids = suite[t]
        continuer = (ids >= 0).float() * gamma
        lignes = ids.clamp(min=0)
        erreur = gains[t] + continuer * valeur_suivante[lignes] - valeurs[t]
        avantages[t] = erreur + continuer * lissage * avantage_suivant[lignes]
        valeur_suivante, avantage_suivant = valeurs[t], avantages[t]
    return avantages, avantages + valeurs


def optimiser(pi, adam, transitions, prochain):
    obs, brut, logp, val, gains, suite = (torch.stack(seq) for seq in zip(*transitions))
    with torch.no_grad():
        av, cible = retours(gains, val, suite, pi.estimer(prochain))
        av = (av - av.mean()) / (av.std(unbiased=False) + 1e-8)
    obs, brut, logp, val, av, cible = (v.flatten(0, 1) for v in (obs, brut, logp, val, av, cible))
    n = len(av)
    grad_max = 0.
    historiques = []
    for _ in range(PPO["epochs"]):
        divergences = []
        for lot in torch.randperm(n).split(PPO["minilot"]):
            if len(lot) < 8:
                continue
            loi = pi.distribution(obs[lot])
            log_proba = loi.log_prob(brut[lot]).sum(dim=-1)
            difference = log_proba - logp[lot]
            rapport = difference.exp()
            borne = rapport.clamp(1. - PPO["clip"], 1. + PPO["clip"])
            politique = -torch.minimum(rapport * av[lot], borne * av[lot]).mean()
            critique = .5 * (pi.estimer(obs[lot]) - cible[lot]).square().mean()
            entropie = loi.entropy().mean()
            perte = politique + .5 * critique - PPO["entropie"] * entropie
            if not torch.isfinite(perte):
                raise FloatingPointError("La perte du réseau n’est pas finie.")
            adam.zero_grad(set_to_none=True)
            perte.backward()
            grad = torch.nn.utils.clip_grad_norm_(pi.parameters(), PPO["gradient"], error_if_nonfinite=True)
            grad_max = max(grad_max, grad.item())
            adam.step()
            with torch.no_grad():
                pi.log_sigma.clamp_(-2.45, -.25)
                divergence = ((rapport - 1.) - difference).mean().item()
                historiques.append((politique.item(), critique.item(), divergence, entropie.item()))
                divergences.append(divergence)
        if divergences and sum(divergences)/len(divergences) > PPO["divergence"]:
            break
    if not historiques:
        raise ValueError("Lot de transitions trop petit.")
    a, c, kl, h = [sum(v)/len(v) for v in zip(*historiques)]
    if not all(math.isfinite(x) for x in (a, c, kl, h, grad_max)):
        raise FloatingPointError("La mise à jour PPO est invalide.")
    return dict(transitions=n, pas_adam=len(historiques), acteur=a, critique=c, divergence=kl,
                entropie=h, gradient_max=grad_max, recompense_decision=gains.mean().item(),
                fins=int((suite < 0).sum().item()))
