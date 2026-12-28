"""Pont ML-Agents local. La simulation et l'entraîneur s'exécutent sur la même machine."""
from __future__ import annotations

import socket
from concurrent.futures import ThreadPoolExecutor

import grpc
import numpy as np
from mlagents_envs.base_env import ActionTuple
from mlagents_envs.environment import UnityEnvironment
from mlagents_envs.rpc_communicator import (
    RpcCommunicator, UnityToExternalServicerImplementation, add_UnityToExternalProtoServicer_to_server,
)

from commun import APPLI, arguments_unity


class LiaisonLocale(RpcCommunicator):
    def create_server(self):
        # L'API du paquet conserve les échanges ML-Agents. Pour un atelier local,
        # on limite explicitement le point d'écoute à la boucle locale IPv4.
        self.check_port(self.port)
        self.server = grpc.server(ThreadPoolExecutor(max_workers=3))
        self.unity_to_external = UnityToExternalServicerImplementation()
        add_UnityToExternalProtoServicer_to_server(self.unity_to_external, self.server)
        if self.server.add_insecure_port(f"127.0.0.1:{self.port}") != self.port:
            raise OSError("Impossible de réserver le port local pour ML-Agents.")
        self.server.start()
        self.is_open = True


class UnityLocale(UnityEnvironment):
    @staticmethod
    def _get_communicator(worker_id, base_port, timeout_wait):
        return LiaisonLocale(worker_id, base_port, timeout_wait)


def lecteur_entrainement():
    """L'ancien chargeur gRPC de Unity convertit le chemin de sa DLL via l'API ANSI.

    Le chemin court du répertoire d'installation suffit. Ne pas raccourcir
    Sylve.exe ni Sylve_Data, et garder les données en Unicode.
    """
    import os
    from pathlib import Path
    if os.name!="nt" or str(APPLI).isascii():
        return APPLI
    import ctypes
    from ctypes import wintypes
    chemin=ctypes.WinDLL("kernel32", use_last_error=True).GetShortPathNameW
    chemin.argtypes=(wintypes.LPCWSTR,wintypes.LPWSTR,wintypes.DWORD)
    chemin.restype=wintypes.DWORD
    parent=str(APPLI.parents[1])
    taille=chemin(parent,None,0)
    if taille:
        tampon=ctypes.create_unicode_buffer(taille)
        n=chemin(parent,tampon,taille)
        if 0<n<taille:
            cible=Path(tampon.value)/APPLI.parent.name/APPLI.name
            if str(cible).isascii() and cible.is_file() and cible.samefile(APPLI):
                return cible
    raise OSError("Unity a besoin d’un chemin de programme sans accent sur ce disque. "
                  "Dans l’installateur, choisis un dossier accessible sans accent. "
                  "Les noms des expériences peuvent garder leurs accents.")


def ouvrir_unity(dossier, config):
    if config.get("turbo"):
        from turbo import Groupe
        groupe = Groupe(dossier, config)
        return groupe, groupe.unites[0].nom, groupe.observations()
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    supplement = arguments_unity(dossier, config.get("largeur", 1600), config.get("hauteur", 900))
    if config.get("groupeTurbo"):
        supplement += ["-job-worker-count", "2"]
    env = UnityLocale(file_name=str(lecteur_entrainement()), base_port=port, seed=config["graine"],
                      timeout_wait=60, no_graphics=config.get("sansRendu", False),
                      additional_args=supplement, log_folder=str(dossier))
    try:
        env.reset()
        noms = list(env.behavior_specs)
        if len(noms) != 1 or not noms[0].startswith("Sylve?"):
            raise ValueError(f"Un comportement Sylve était attendu, obtenu {noms}.")
        spec = env.behavior_specs[noms[0]]
        formes = [x.shape for x in spec.observation_specs]
        if formes != [(138,)] or spec.action_spec.continuous_size != 30 or spec.action_spec.discrete_size:
            raise ValueError(f"Dimensions ML-Agents incorrectes. Observations {formes}, actions {spec.action_spec}.")
        dec, _ = env.get_steps(noms[0])
        if len(dec) != config["arenes"] or not np.isfinite(dec.obs[0]).all():
            raise ValueError("Nombre d’agents incorrect ou observation invalide.")
        return env, noms[0], dec
    except BaseException:
        env.close()
        raise


def successeurs(ids, suivants, fins):
    """Les lignes d'Unity peuvent changer d'ordre après une fin locale.

    Retourne la récompense et la ligne suivante pour chaque décision précédente.
    -1 coupe le retour et le bootstrap au bon épisode, même en cas de fins simultanées.
    """
    ordinaires = {int(i): j for j, i in enumerate(suivants.agent_id)}
    termines = {int(i): j for j, i in enumerate(fins.agent_id)}
    n = len(ids)
    if len(ordinaires) != n or len(set(map(int, ids))) != n:
        raise RuntimeError("Il manque des décisions synchronisées.")
    gains = np.empty(n, dtype=np.float32)
    suite = np.empty(n, dtype=np.int64)
    for j, cle in enumerate(ids):
        i = int(cle)
        if i in termines:
            gains[j] = fins.reward[termines[i]]
            suite[j] = -1
        elif i in ordinaires:
            suite[j] = ordinaires[i]
            gains[j] = suivants.reward[suite[j]]
        else:
            raise RuntimeError(f"L'agent ML-Agents {i} a disparu sans fin d’épisode.")
    if not np.isfinite(gains).all() or not np.isfinite(suivants.obs[0]).all():
        raise FloatingPointError("Signal Unity non fini.")
    return gains, suite


def avancer(env, nom, decisions, actions):
    if hasattr(env,"pas"):
        return env.pas(actions)
    if actions.shape != (len(decisions), 30) or not np.isfinite(actions).all():
        raise ValueError("Commandes du réseau invalides.")
    env.set_actions(nom, ActionTuple(continuous=actions))
    env.step()
    suivantes, fins = env.get_steps(nom)
    gains, suite = successeurs(decisions.agent_id, suivantes, fins)
    return suivantes, gains, suite
