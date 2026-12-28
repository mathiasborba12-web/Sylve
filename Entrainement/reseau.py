"""Un seul acteur pour toutes les arènes. Ce module ne démarre jamais Unity."""
from __future__ import annotations

import math
import os
import struct
from pathlib import Path

import numpy as np
import torch
from torch import nn

RACINE = Path(__file__).resolve().parents[1]
INITIAL = RACINE / "Entrainement" / "Initial.pt"
UNITY = RACINE / "ProjetUnity" / "Assets" / "Sylve" / "Resources" / "Initial.bytes"
DIMENSIONS = (138, 192, 128, 30)
GRAINE = 1701
FORMAT = 1
# Environ 6,4 s de simulation par lot à 16 arènes.
PPO = dict(gamma=.993, gae=.95, clip=.18, apprentissage=2.5e-4, entropie=.002,
           epochs=4, minilot=256, horizon=128, gradient=.65, divergence=.025,
           decision_hz=20, physique_hz=100, sauvegarde=20000, sauvegarde_secondes=180)


def configurer():
    # Laisser les autres coeurs à la simulation physique et à la capture.
    torch.set_num_threads(2)
    torch.manual_seed(GRAINE)


def perceptron(sorties: int, gain: float):
    a, b, c, _ = DIMENSIONS
    suite = nn.Sequential(nn.Linear(a, b), nn.Tanh(), nn.Linear(b, c), nn.Tanh(), nn.Linear(c, sorties))
    for j in (0, 2, 4):
        nn.init.orthogonal_(suite[j].weight, gain=gain if j == 4 else math.sqrt(2))
        nn.init.zeros_(suite[j].bias)
    return suite


class Politique(nn.Module):
    def __init__(self):
        super().__init__()
        self.acteur = perceptron(DIMENSIONS[-1], .45)
        self.critique = perceptron(1, 1)
        self.log_sigma = nn.Parameter(torch.full((DIMENSIONS[-1],), -.80))
        self.bruit_marche = 1.

    def optimiseur(self):
        return torch.optim.Adam(self.parameters(), lr=PPO["apprentissage"], eps=1.e-5)

    def distribution(self, obs):
        sigma = self.log_sigma.exp()
        if self.bruit_marche!=1.:
            sigma = sigma * (1.-(1.-self.bruit_marche)*obs[...,45:46])
        return torch.distributions.Normal(self.acteur(obs), sigma)

    def estimer(self, obs):
        return self.critique(obs).squeeze(-1)

    @torch.no_grad()
    def prendre(self, obs):
        loi = self.distribution(obs)
        brut = loi.sample()
        # Tanh borne chaque commande. Sa jacobienne s'annule dans le rapport
        # PPO d'une même action, donc on garde aussi la variable avant tanh.
        logp = loi.log_prob(brut).sum(dim=-1)
        return torch.tanh(brut), brut, logp, self.estimer(obs)

    @torch.no_grad()
    def exporter(self, fichier: Path):
        """Format little endian, float32, matrice par lignes puis biais, trois couches."""
        temporaire = fichier.with_suffix(fichier.suffix + ".tmp")
        with temporaire.open("wb") as sortie:
            sortie.write(struct.pack("<8s4I", b"SYLVE001", *DIMENSIONS))
            for parametre in (*self.acteur.parameters(), self.log_sigma):
                sortie.write(parametre.detach().cpu().contiguous().numpy().astype("<f4").tobytes())
        os.replace(temporaire, fichier)


def enregistrer(fichier, politique, optimiseur, decisions, mises_a_jour, cursus):
    etat = dict(format=FORMAT, dimensions=DIMENSIONS, politique=politique.state_dict(),
                optimiseur=optimiseur.state_dict(), decisions=decisions, mises_a_jour=mises_a_jour,
                rng=torch.random.get_rng_state(), cursus=cursus)
    temporaire = fichier.with_suffix(".pt.tmp")
    torch.save(etat, temporaire)
    os.replace(temporaire, fichier)


def ouvrir(fichier=INITIAL):
    etat = torch.load(fichier, weights_only=True, map_location="cpu")
    if etat["format"] != FORMAT or etat["dimensions"] != DIMENSIONS:
        raise ValueError("Format du réseau incompatible avec cette version de Sylve.")
    pi = Politique()
    pi.load_state_dict(etat["politique"])
    if not all(torch.isfinite(p).all().item() for p in pi.parameters()):
        raise ValueError("Cette sauvegarde contient des valeurs non finies.")
    adam = pi.optimiseur()
    adam.load_state_dict(etat["optimiseur"])
    torch.random.set_rng_state(etat["rng"])
    return pi, adam, etat


def initialiser():
    """Création volontaire de la référence, avant la première interaction avec Unity."""
    configurer()
    if not INITIAL.exists():
        pi = Politique()
        enregistrer(INITIAL, pi, pi.optimiseur(), 0, 0,
                    dict(etape=0, historique=[], episodes=[], parEtape=[0, 0, 0]))
    pi, _, etat = ouvrir()
    if etat["decisions"] != 0 or etat["mises_a_jour"] != 0:
        raise ValueError("Le fichier initial n'est plus vierge.")
    pi.exporter(UNITY)
    with torch.no_grad():
        x = torch.linspace(-1., 1., DIMENSIONS[0])
        y = torch.tanh(pi.acteur(x))
        np.savetxt(RACINE / "Tests" / "ActionReference.txt", y.numpy(), fmt="%.9g")
    print("Acteur vierge", DIMENSIONS, "·", sum(p.numel() for p in pi.acteur.parameters()), "paramètres")
    print("Aucune transition et aucune mise à jour.")


if __name__ == "__main__":
    initialiser()
