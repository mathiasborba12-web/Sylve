"""Interface de bureau française de Sylve. Lancement par Lancer.cmd."""
from __future__ import annotations

import os
import subprocess
import sys
import time
import traceback
from pathlib import Path

from PySide6.QtCore import Qt, QTimer, QSize, QLocale, QUrl, QLockFile
from PySide6.QtGui import QDesktopServices, QIcon
from PySide6.QtWidgets import (QApplication, QButtonGroup, QMainWindow, QStackedWidget, QVBoxLayout,
                               QWidget, QInputDialog, QMessageBox, QDialog, QTextBrowser, QSizePolicy)

from commun import (RACINE, DONNEES, PROFILS, EXPERIENCES, SESSIONS, APPLI, REGLES, LIBRE, pour_objectif, valider, lire, ecrire, charger, publier,
                    arguments_unity, catalogue, date, slug, nom_valide, identifiant)
from style import bloc, lib, ligne, bouton, combo, logo, icone, fmt, STYLE, horodatage, mises_a_jour
from graphiques import Tableau
from reperes import derniers
from reglages import Experience, Profils, profils, remplir_profil
from projection import Observation, Comparaison


def application():
    app = QApplication.instance() or QApplication(sys.argv)
    app.setStyle("Fusion")
    app.setApplicationName("Sylve")
    app.setOrganizationName("Atelier NSI")
    QLocale.setDefault(QLocale(QLocale.French, QLocale.France))
    app.setWindowIcon(QIcon(logo(192)))
    app.setStyleSheet(STYLE.replace("__FLECHE__", (RACINE / "Entrainement" / "fleche.svg").as_posix())
                           .replace("__COCHE__", (RACINE / "Entrainement" / "coche.svg").as_posix()))
    return app


class Fenetre(QMainWindow):
    def __init__(self):
        super().__init__()
        self.setWindowTitle("Sylve  •  Apprendre à marcher")
        self.setMinimumSize(1010, 655)
        dispo = QApplication.primaryScreen().availableGeometry()
        self.resize(min(1350, dispo.width()-44), min(845, dispo.height()-55))
        self.mode = ""
        self.turbo = False
        self.dossier = None
        self.processus = None
        self.dernier_dossier = RACINE
        self.sortie = False
        self.instant = 0.
        self.modeles = list(catalogue())
        interieur, conteneur = bloc("page", 0, 0, False)
        self.setCentralWidget(interieur)
        rail, gauche = bloc("rail", 16, 8)
        gauche.setContentsMargins(15, 23, 15, 18)
        rail.setFixedWidth(209)
        conteneur.addWidget(rail)
        picto = lib("")
        picto.setPixmap(logo(50))
        petite = QVBoxLayout()
        petite.setSpacing(0)
        petite.addWidget(lib("Sylve", "marque"))
        petite.addWidget(lib("ATELIER NSI", "surTitre"))
        entete = ligne(picto)
        entete.addLayout(petite)
        entete.addStretch()
        gauche.addLayout(entete)
        gauche.addSpacing(12)
        self.nav = QButtonGroup(self)
        for id, nom in enumerate(("Entraînement", "Courbes", "Observation", "Comparaison", "Profils")):
            b = bouton("  "+nom, nom="nav")
            b.setIcon(icone(id))
            b.setIconSize(QSize(21, 21))
            b.setCheckable(True)
            self.nav.addButton(b, id)
            gauche.addWidget(b)
        self.nav.idClicked.connect(self.page)
        gauche.addStretch(1)
        # L'apparence est transmise au lecteur local par l'environnement.
        # Elle ne voyage jamais avec le réseau ni son état d'optimisation.
        serie = APPLI.parent / "Sylve_Data" / "StreamingAssets" / "DistributionLocale"
        choix = [("Tête blanche", "blanc"), ("Sylve végétal", "plante")]
        if all((serie / f"Portrait{i}.bytes").is_file() for i in range(4)):
            choix.insert(0, ("4 visages · 25 %", "serie"))
        self.tenue = combo(choix)
        self.tenue.setAccessibleName("Personnage dans Unity")
        self.tenue.setToolTip("Un tirage indépendant par agent au lancement. Le visage reste fixe entre les épisodes. Aucun effet sur les calculs en Turbo.")
        self.tenue.setObjectName("tenue")
        gauche.addWidget(lib("PERSONNAGE", "surTitre"))
        gauche.addWidget(self.tenue)
        gauche.addSpacing(3)
        etat, boite = bloc("actif", 14, 7)
        self.statut = lib("Prêt", "railBlanc", True)
        self.precision = lib("Simulation locale", "railDoux", True)
        boite.addWidget(self.statut)
        boite.addWidget(self.precision)
        gauche.addWidget(etat)
        gauche.addSpacing(10)
        gauche.addWidget(bouton("Guide et raccourcis", self.guide, "bas"))
        gauche.addWidget(bouton("Mes données  ↗" if DONNEES!=RACINE else "Dossier du projet  ↗", lambda: self.ouvrir(DONNEES), "bas"))
        droite = QVBoxLayout()
        droite.setSpacing(0)
        conteneur.addLayout(droite, 1)
        self.pile = QStackedWidget()
        droite.addWidget(self.pile, 1)
        self.experience = Experience(self)
        self.tableau = Tableau(self)
        self.projection = Observation(self)
        self.comparaison = Comparaison(self)
        self.profils = Profils(self)
        for p in (self.experience, self.tableau, self.projection, self.comparaison, self.profils):
            self.pile.addWidget(p.zone)
        self.barre, pied = bloc("barre", 12, 12, False)
        pied.setContentsMargins(26, 12, 26, 12)
        self.detail = lib("", "fort", True)
        self.detail.setMinimumWidth(80)
        self.detail.setSizePolicy(QSizePolicy.Ignored, QSizePolicy.Preferred)
        self.vitesse = combo([("× 1   Temps réel", 1), ("× 2", 2), ("× 5", 5), ("× 10", 10)])
        self.vitesse.setFixedWidth(161)
        self.vitesse.activated.connect(self.changer_vitesse)
        self.fin = bouton("Arrêter et sauvegarder", self.arreter, "danger")
        self.ouvrir_dossier = bouton("Dossier  ↗", lambda: self.ouvrir(self.dernier_dossier))
        self.effacer = bouton(" × ", self.barre.hide, "icone")
        pied.addWidget(self.detail, 1)
        pied.addWidget(self.vitesse)
        pied.addWidget(self.ouvrir_dossier)
        pied.addWidget(self.fin)
        pied.addWidget(self.effacer)
        droite.addWidget(self.barre)
        self.barre.hide()
        self.rafraichir()
        self.page(0)
        self.timer = QTimer(self)
        self.timer.timeout.connect(self.actualiser)
        self.timer.start(550)

    def ouvrir(self, dossier):
        chemin = Path(dossier)
        if not QDesktopServices.openUrl(QUrl.fromLocalFile(str(chemin))):
            self.erreur("Impossible d’ouvrir "+str(chemin))

    def erreur(self, erreur):
        QMessageBox.warning(self, "Sylve", str(erreur))

    def guide(self):
        d = QDialog(self)
        d.setWindowTitle("Guide de tournage  •  Sylve")
        place = self.screen().availableGeometry()
        d.resize(min(818,place.width()-32), min(718,place.height()-65))
        v = QVBoxLayout(d)
        texte = QTextBrowser()
        texte.setOpenLinks(False)
        base = QUrl.fromLocalFile(str(RACINE / "GUIDE.md"))
        def afficher(url):
            if url.scheme() in ("https","http"):
                QDesktopServices.openUrl(url)
                return
            chemin = Path(texte.document().baseUrl().resolved(url).toLocalFile()).resolve()
            if not chemin.is_relative_to(RACINE):
                return
            if chemin.suffix.lower()!=".md":
                self.ouvrir(chemin)
                return
            texte.setMarkdown(lire(chemin, "F1 à F5 pour choisir le plan. H masque l’interface. F10 déclenche l’arrêt."))
            texte.document().setBaseUrl(QUrl.fromLocalFile(str(chemin.parent)+os.sep))
            texte.verticalScrollBar().setValue(0)
            retour.setVisible(chemin!=RACINE/"GUIDE.md")
        retour = bouton("Retour au guide", lambda: afficher(base))
        texte.anchorClicked.connect(afficher)
        afficher(base)
        v.addWidget(texte)
        v.addLayout(ligne(retour, None, bouton("Fermer", d.accept, "primaire")))
        d.exec()

    def page(self, i):
        self.pile.setCurrentIndex(i)
        self.nav.button(i).setChecked(True)
        if i == 1:
            self.tableau.liste()
            self.tableau.actualiser()
        elif i in (0, 2, 3) and not self.processus:
            self.modeles = list(catalogue())
            if i == 2:
                self.projection.catalogue()
            elif i == 3:
                self.comparaison.catalogue()
        elif i == 4:
            self.profils.actualiser()

    def rafraichir(self):
        self.modeles = list(catalogue())
        self.experience.catalogue()
        self.tableau.liste()
        self.projection.catalogue()
        self.comparaison.catalogue()
        self.profils.actualiser()

    def remplir_modele(self, w, modeles):
        actuel = (w.currentData() or {}).get("modele")
        w.blockSignals(True)
        w.clear()
        actif = 0
        for i, m in enumerate(modeles):
            texte = ("Libre   ·   " if m.get("regles")==LIBRE else "")+m["nom"]+"   ·   "+fmt(m["decisions"], 0)+" décisions"
            if m.get("chemin"):
                texte += "   ·   "+m["etiquette"]+"   ·   "+horodatage(m["cree"], court=True)
            w.addItem(texte, m)
            w.setItemData(i, texte, Qt.ToolTipRole)
            if actuel == m["modele"]:
                actif = i
        if w.count():
            w.setCurrentIndex(actif)
            w.setToolTip(w.currentText())
        if not w.property("infobulleModele"):
            w.currentTextChanged.connect(w.setToolTip)
            w.setProperty("infobulleModele", True)
        w.blockSignals(False)

    def enregistrer_profil(self, poids, suggere, regles=REGLES):
        nom, ok = QInputDialog.getText(self, "Profil de réglage", "Nom du nouveau profil", text=suggere)
        if not ok:
            return
        try:
            self.ajouter_profil(nom, poids, regles)
        except Exception as exc:
            self.erreur(exc)

    def ajouter_profil(self, nom, poids, regles=REGLES):
        nom = nom_valide(nom)
        if any(p["nom"].casefold() == nom.casefold() for p in profils()):
            raise ValueError("Ce nom de profil existe. Choisis un autre nom pour conserver les deux versions.")
        chemin = PROFILS / (identifiant()+"-"+slug(nom)+".json")
        publier(chemin, dict(nom=nom, cree=date(), regles=regles, poids=pour_objectif(poids, regles)))
        self.profils.actualiser(str(chemin))
        remplir_profil(self.experience.profil, str(chemin) if self.pile.currentIndex() == 0 else None)
        if self.pile.currentIndex() == 0 and self.experience.mode != 1:
            self.experience.charger_profil()
        else:
            self.experience.identifier_profil()
        self.statut.setText("Profil enregistré")
        self.precision.setText(nom)
        return chemin

    def verrouiller(self, actif):
        self.experience.actif = actif
        self.experience.disponible()
        self.projection.lancer.setDisabled(actif)
        self.projection.demo.setDisabled(actif)
        self.projection.double.setDisabled(actif)
        self.projection.sol.setDisabled(actif)
        self.tenue.setDisabled(actif)
        for w in (self.projection.chute, self.projection.parcours32, self.projection.etapes):
            w.setDisabled(actif)
        self.comparaison.actif = actif
        self.comparaison.epreuve.setDisabled(actif)
        self.comparaison.choix_sol.setDisabled(actif)
        self.comparaison.verifier()
        self.profils.appliquer.setDisabled(actif)
        self.profils.zone.setDisabled(actif)

    def lancer(self, mode, dossier):
        if self.processus is not None:
            raise RuntimeError("Une simulation est déjà active.")
        if not APPLI.exists():
            raise FileNotFoundError("Le lecteur Windows manque. Utilise Recompiler.cmd pour le recréer.")
        environnement = dict(os.environ, SYLVE_TENUE=self.tenue.currentData())
        if mode == "observer":
            option = charger(dossier/"session.json")
            args = [str(APPLI), *arguments_unity(dossier, option["largeur"], option["hauteur"])]
            proc = subprocess.Popen(args, cwd=APPLI.parent, env=environnement)
        else:
            option = charger(dossier/"demande.json")
            args = [str(Path(sys.executable).with_name("python.exe")), "-u",
                    str(RACINE/"Entrainement/calcul.py"), mode, str(dossier)]
            with (dossier / "calcul.log").open("w", encoding="utf-8") as journal:
                proc = subprocess.Popen(args, stdout=journal, stderr=subprocess.STDOUT, cwd=RACINE, env=environnement,
                                        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        self.processus = proc
        self.mode = mode
        self.turbo = bool(option.get("turbo"))
        self.dossier = dossier
        self.dernier_dossier = dossier.parent.parent if mode=="entrainer" else dossier
        self.instant = time.monotonic()
        self.verrouiller(True)
        self.statut.setText(dict(entrainer="Entraînement", observer="Observation", comparer="Comparaison")[mode])
        self.precision.setText(option.get("nom", "48 parcours communs"))
        self.detail.setText("Démarrage…")
        ralenti = self.vitesse.findData(.25)
        if mode=="observer" and ralenti<0:
            self.vitesse.addItem("× 0,25   Ralenti", .25)
        elif mode!="observer" and ralenti>=0:
            self.vitesse.removeItem(ralenti)
        self.vitesse.setVisible(mode!="comparer" and not self.turbo)
        self.vitesse.setCurrentIndex(max(0, self.vitesse.findData(option.get("vitesse", 1))))
        self.vitesse.setEnabled(True)
        self.effacer.hide()
        self.fin.show()
        self.fin.setEnabled(True)
        self.fin.setText(dict(entrainer="Arrêter et sauvegarder", observer="Fermer la scène", comparer="Interrompre")[mode])
        self.barre.show()
        if mode == "entrainer":
            self.tableau.liste(dossier.parent.parent)
            self.page(1)

    def changer_vitesse(self):
        if self.processus and self.mode != "comparer":
            ecrire(self.dossier / "vitesse.txt", str(self.vitesse.currentData()))

    def arreter(self):
        if self.processus:
            ecrire(self.dossier / "STOP", "Arrêt demandé depuis le lanceur")
            self.fin.setDisabled(True)
            self.vitesse.setDisabled(True)
            self.detail.setText("Arrêt et sauvegarde en cours…" if self.mode == "entrainer" else "Fermeture en cours…")

    def actualiser(self):
        if self.pile.currentIndex()==1 or self.mode=="entrainer":
            self.tableau.actualiser()
        if self.processus is None:
            return
        d = self.dossier
        code = self.processus.poll()
        etat = charger(d/"etat.json", {})
        direct = charger(d/"direct.json", {})
        if code is not None:
            self.terminer(code, etat)
            return
        if not self.fin.isEnabled():
            return
        if self.mode=="comparer":
            faits = etat.get("faits", 0)
            self.comparaison.progression.setValue(faits)
            self.detail.setText(etat.get("message", "Démarrage")+"   ·   "+str(faits)+" / 96 essais")
        elif direct:
            vitesse = direct.get("vitesse", 1)
            self.vitesse.setCurrentIndex(max(0, self.vitesse.findData(vitesse)))
            ips = fmt(direct["frequence"], 0)
            debit = fmt(direct["reel"], 2)
            if self.mode == "entrainer":
                bilan = derniers(d, direct["etape"], self.experience.regles==LIBRE)
                self.experience.bilan_direct(bilan)
                if self.tableau.selection.currentData()==str(d.parent.parent):
                    self.tableau.bilan(bilan)
            if direct.get("turbo"):
                nb = direct["lecteurs"]
                self.statut.setText(f"Turbo  ·  {direct['arenes']} agents\n{nb} simulation"+("s" if nb>1 else ""))
            elif direct.get("etages", 1) > 1:
                mode = "Entraînement" if self.mode=="entrainer" else "Observation"
                self.statut.setText(f"{mode}\n{direct['arenes']} agents · {direct['etages']} étages")
            chaine = (fmt(etat.get("decisions", direct["decisions"]), 0)+" décisions   ·   "+
                       mises_a_jour(etat.get("maj", 0))) if self.mode=="entrainer" else (
                           "Arène "+str(direct["arene"])+"   ·   Épisode "+str(direct["episode"]))
            mesure = ips+" i/s"
            if self.mode == "entrainer" and (direct.get("debit") or etat.get("debit")):
                mesure = fmt(direct.get("debit") or etat["debit"], 0)+" décisions/s"
            self.detail.setText(chaine+"   ·   "+mesure+"   ·   Réel × "+debit)
        else:
            message = "Démarrage des simulations Turbo…" if self.turbo else "Chargement de la clairière…"
            self.detail.setText(etat.get("message", message))

    def terminer(self, code, etat):
        d, mode = self.dossier, self.mode
        erreur = etat.get("erreur") or lire(d/"erreur-unity.txt")
        if code and not erreur:
            erreur = f"Le processus a renvoyé le code {code}. Consulter les journaux de la session."
        self.processus = None
        self.mode = ""
        self.turbo = False
        self.verrouiller(False)
        self.fin.hide()
        self.vitesse.hide()
        self.effacer.show()
        self.comparaison.progression.hide()
        self.rafraichir()
        if mode=="comparer" and (d/"resultats.json").exists():
            self.comparaison.historique(d)
        if mode=="entrainer":
            self.tableau.liste(d.parent.parent)
            self.tableau.actualiser(force=True)
            modele = etat.get("sauvegarde", "")
            for i, m in enumerate(self.modeles):
                if modele and m["chemin"]==modele:
                    self.projection.choix.setCurrentIndex(i)
                    self.comparaison.a.setCurrentIndex(0)
                    self.comparaison.b.setCurrentIndex(i)
                    break
        libelle = etat.get("message", "Observation terminée")
        self.statut.setText("À vérifier" if erreur else "Prêt")
        self.precision.setText("Voir le journal" if erreur else libelle)
        self.detail.setText("Ouverture du journal conseillée" if erreur else libelle+
                            ("   ·   "+fmt(etat["decisions"], 0)+" décisions" if "decisions" in etat else ""))
        if erreur:
            self.dernier_dossier = d
            self.erreur(str(erreur)[:600]+"\n\n"+str(d))
        if self.sortie:
            QTimer.singleShot(0, self.close)

    def closeEvent(self, ev):
        if self.processus is not None:
            self.sortie = True
            self.arreter()
            ev.ignore()
            return
        ev.accept()


def demarrer():
    app = application()
    SESSIONS.mkdir(exist_ok=True)
    verrou = QLockFile(str(SESSIONS / "lanceur.lock"))
    verrou.setStaleLockTime(0)
    if not verrou.tryLock(0):
        QMessageBox.information(None, "Sylve", "Le lanceur est déjà ouvert. Reviens à la fenêtre Sylve.")
        return 0
    def incident(typ, valeur, pile):
        trace = "".join(traceback.format_exception(typ, valeur, pile))
        ecrire(SESSIONS/"erreur-lanceur.txt", trace)
        QMessageBox.warning(None, "Sylve", str(valeur)+"\n\nDétail dans Sessions/erreur-lanceur.txt")
    sys.excepthook = incident
    w = Fenetre()
    w.show()
    if sys.argv[1:]==["--libre-turbo"]:
        # Demande explicite au démarrage. Même circuit et même arrêt que les boutons.
        e=w.experience
        e.preparer_libre()
        e.vue.arenes.setCurrentIndex(e.vue.arenes.findData(64))
        e.vue.vitesse.setCurrentIndex(e.vue.vitesse.findData(0))
        e.nom.setText("Déplacement libre • Au plus vite")
        QTimer.singleShot(0, e.demarrer)
    retour = app.exec()
    verrou.unlock()
    return retour


if __name__ == "__main__":
    raise SystemExit(demarrer())
