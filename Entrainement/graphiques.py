"""Graphiques du lanceur. Toutes les valeurs viennent des journaux Unity."""
from __future__ import annotations

import math
from pathlib import Path

from PySide6.QtCore import Qt, QRectF, QPointF, Signal, QTimer
from PySide6.QtGui import QPainter, QPainterPath, QColor, QPen, QLinearGradient, QPixmap, QFontMetrics
from PySide6.QtWidgets import (QFrame, QGridLayout, QProgressBar, QSizePolicy, QVBoxLayout, QHBoxLayout,
                               QDialog, QFileDialog, QToolTip, QWidget)
from commun import RACINE, PALIERS, liste_experiences, ecrire, identifiant
from style import bloc, lib, bouton, combo, ligne, police, fmt, page, VERT, ENCRE, SOURD, horodatage
from suivi import Historique, MESURES, PAR_CLE

COULEURS = ("#217a66", "#b46525", "#3276a6", "#775ba0", "#2c867e", "#647e2f",
            "#3276a6", "#c6613e", "#217a66", "#775ba0", "#316f9d", "#217a66",
            "#326daa", "#177561", "#955d25", "#69559d")


def sauver_image(widget, chemin):
    pm = QPixmap(widget.width()*2, widget.height()*2)
    pm.setDevicePixelRatio(2.)
    pm.fill(QColor("#f4f6f1"))
    widget.render(pm)
    if not pm.save(str(chemin), "PNG"):
        raise OSError("Impossible d’enregistrer le PNG.")


def compact(x):
    if abs(x) > 999999:
        return fmt(x/1e6, 1)+" M"
    if abs(x) > 9999:
        return fmt(x/1e3, 1)+" k"
    return fmt(x, 0)


class Trace(QFrame):
    ouvrir = Signal(str)

    def __init__(self, cle, grande=False):
        super().__init__()
        self.setMouseTracking(True)
        self.setObjectName("graphique")
        self.setMinimumSize(204, 198 if not grande else 355)
        self.setSizePolicy(QSizePolicy.Expanding, QSizePolicy.Expanding)
        self.grande = grande
        self.libre = False
        self.experience = ""
        self.lissage = 32
        self.valeurs = []
        self.survol = -1
        self.graph = QRectF()
        self.changer(cle)
        if not grande:
            self.setCursor(Qt.PointingHandCursor)

    def changer(self, cle):
        self.cle = cle
        self.nom, self.unite, self.explication = PAR_CLE[cle]
        self.couleur = QColor(COULEURS[list(PAR_CLE).index(cle)])
        self.setToolTip(self.explication + ("" if self.grande else "\nCliquer pour agrandir."))
        self.survol = -1
        self.update()

    def alimenter(self, valeurs):
        self.valeurs = valeurs
        self.update()

    def mousePressEvent(self, e):
        if e.button() == Qt.LeftButton and not self.grande:
            self.ouvrir.emit(self.cle)

    def mouseMoveEvent(self, e):
        if self.graph.contains(e.position()) and self.valeurs:
            part = (e.position().x()-self.graph.left())/self.graph.width()
            self.survol = round(part*(len(self.valeurs)-1))
        else:
            self.survol = -1
        self.update()

    def leaveEvent(self, e):
        self.survol = -1
        self.update()

    def paintEvent(self, e):
        super().paintEvent(e)
        p = QPainter(self)
        p.setRenderHint(QPainter.Antialiasing)
        w, h = self.width(), self.height()
        grand = self.grande
        marge = 28 if grand else 17
        g = QRectF(74 if grand else 53, 114 if grand else 82,
                   w-(113 if grand else 77), h-(173 if grand else 123))
        self.graph = g
        def texte(x, y, l, hauteur, s, taille, couleur, gras=False, align=Qt.AlignLeft):
            p.setFont(police(taille, gras))
            p.setPen(QColor(couleur))
            p.drawText(QRectF(x, y, l, hauteur), align | Qt.AlignVCenter, s)
        points = self.valeurs
        lecture = points[self.survol] if 0 <= self.survol < len(points) else points[-1] if points else {}
        cible = lecture.get(self.cle)
        texte(marge, 13, w-2*marge, 26, self.nom, 21 if grand else 15, ENCRE, True)
        # Les premiers pivots confirmés pèsent parfois moins de 0,01 point.
        chiffres = 4 if self.cle=="face" and cible is not None and 0<abs(cible)<.1 else 2
        lum = fmt(cible, 1 if self.unite in ("%", "°") else chiffres)
        texte(marge, 36 if not grand else 45, w-2*marge, 49 if grand else 33,
              lum+(" "+self.unite if cible is not None else ""), 34 if grand else 25, self.couleur, True)
        if grand and lecture:
            largeur = int(w*.54)
            titre = QFontMetrics(police(15, True)).elidedText(self.experience, Qt.ElideRight, largeur)
            texte(w-marge-largeur, 14, largeur, 25, titre, 15, ENCRE, True, Qt.AlignRight)
            details = ("Déplacement libre" if self.libre else PALIERS[lecture["etape"]])+"   ·   "+fmt(lecture["decision"], 0)+" décisions"
            texte(w-marge-largeur, 41, largeur, 20, details, 14, SOURD, False, Qt.AlignRight)
            fenetre = "Valeurs par épisode" if self.lissage==1 else f"Moyenne glissante sur {self.lissage} épisodes"
            texte(w-marge-largeur, 63, largeur, 20, fenetre, 13, SOURD, False, Qt.AlignRight)
        if not grand:
            texte(w-47, 13, 30, 25, "↗", 16, "#87a095", False, Qt.AlignRight)
        visibles = [ligne[self.cle] for ligne in points if ligne[self.cle] is not None]
        if not visibles:
            vide = "En attente des épisodes"
            if points:
                vide = {"vitesse": "Aucun segment mesurable", "chute": "Aucune chute", "appui": "Aucun contact mesuré",
                        "pivot": "Aucun cap mesuré",
                        "face": "Bonus non mesuré", "arrivee": "Aucune cible atteinte",
                        "corps": "Contact non mesuré", "avance_sol": "Contact non mesuré"}.get(self.cle, "Données insuffisantes")
            p.setPen(QPen(QColor("#e6ebe7"), 1, Qt.DashLine))
            p.drawLine(QPointF(marge, g.bottom()), QPointF(w-marge, g.bottom()))
            texte(marge, g.center().y()-19, w-2*marge, 29, vide, 15 if grand else 13, SOURD, False, Qt.AlignCenter)
            p.end()
            return
        y0, y1 = min(visibles), max(visibles)
        if self.unite == "%":
            y0, y1 = 0., 100.
        else:
            seuil = .001 if self.cle=="face" and 0<y1<.1 else .10
            marge_y = max((y1-y0)*.13, seuil/4, abs(y1)*.025)
            y0 -= marge_y
            y1 += marge_y
            if self.cle not in ("points", "progres", "approche", "avance_sol"):
                y0 = max(0., y0)
                y1 = max(y1, seuil)
        precision = 0 if self.unite == "%" or y1-y0 >= 15 else 2 if y1-y0 < 1.4 else 1
        if self.cle=="face" and y1-y0<.10:
            precision = 4 if y1-y0<.01 else 3
        n = len(points)
        def x(i):
            return g.left()+g.width()*i/max(1,n-1)
        def y(v):
            return g.bottom()-g.height()*(v-y0)/(y1-y0)
        traits = 4 if grand or g.height()>150 else 2
        for j in range(traits+1):
            v = y0+(y1-y0)*j/traits
            p.setPen(QPen(QColor("#e5ebe6"), 1, Qt.SolidLine if j == 0 else Qt.DashLine))
            p.drawLine(QPointF(g.left(), y(v)), QPointF(g.right(), y(v)))
            texte(6, y(v)-10, g.left()-14, 20, fmt(v, precision), 13 if grand else 11, SOURD, False, Qt.AlignRight)
        if y0 < 0 < y1:
            p.setPen(QPen(QColor("#afc3b9"), 1))
            p.drawLine(QPointF(g.left(), y(0)), QPointF(g.right(), y(0)))
        # Des épisodes anciens peuvent finir après le début du palier suivant.
        # On indique chaque nouveau palier une seule fois.
        if grand:
            palier = points[0]["etape"]
            fin_label = -1
            for i, ligne_d in enumerate(points):
                if ligne_d["etape"]<=palier:
                    continue
                palier = ligne_d["etape"]
                p.setPen(QPen(QColor("#819e91"), 1, Qt.DashLine))
                p.drawLine(QPointF(x(i),g.top()),QPointF(x(i),g.bottom()))
                debut = min(x(i)+4,g.right()-103)
                if debut>fin_label:
                    texte(debut,g.top()-23,107,21,PALIERS[palier],12,VERT,True)
                    fin_label = debut+105
        haut = QColor(self.couleur)
        haut.setAlpha(46)
        bas = QColor(self.couleur)
        bas.setAlpha(2)
        degrad = QLinearGradient(0, g.top(), 0, g.bottom())
        degrad.setColorAt(0, haut)
        degrad.setColorAt(1, bas)
        morceaux, portion = [], []
        for j, ligne_d in enumerate(points):
            v = ligne_d[self.cle]
            if v is None:
                if portion:
                    morceaux.append(portion)
                portion = []
                continue
            portion.append(QPointF(x(j), y(v)))
        if portion:
            morceaux.append(portion)
        for morceau in morceaux:
            courbe = QPainterPath(morceau[0])
            for point in morceau[1:]:
                courbe.lineTo(point)
            aire = QPainterPath(courbe)
            aire.lineTo(morceau[-1].x(), g.bottom())
            aire.lineTo(morceau[0].x(), g.bottom())
            aire.closeSubpath()
            p.fillPath(aire, degrad)
            p.setPen(QPen(self.couleur, 2.5 if grand else 2., Qt.SolidLine, Qt.RoundCap, Qt.RoundJoin))
            p.drawPath(courbe)
            if len(morceau) == 1:
                p.setBrush(self.couleur)
                p.drawEllipse(morceau[0], 1.7, 1.7)
                p.setBrush(Qt.NoBrush)
        index = self.survol if 0 <= self.survol < n else n-1
        if self.survol >= 0:
            p.setPen(QPen(self.couleur, 1, Qt.DashLine))
            p.drawLine(QPointF(x(index), g.top()), QPointF(x(index), g.bottom()))
        if cible is not None:
            p.setPen(QPen(QColor("white"), 1.5))
            p.setBrush(self.couleur)
            p.drawEllipse(QPointF(x(index), y(cible)), 4.1, 4.1)
        base = g.bottom()+10
        texte(g.left()-12, base, 72, 22, compact(points[0]["episode"]), 12, SOURD)
        if n>1:
            texte(w-90, base, 76, 22, compact(points[-1]["episode"]), 12, SOURD, False, Qt.AlignRight)
        axe = "Épisodes" if self.survol < 0 else "Ép. "+(fmt(lecture["episode"],0) if grand else compact(lecture["episode"]))
        texte(0, base, w, 22, axe, 12, SOURD, False, Qt.AlignCenter)
        p.end()


class Tableau:
    def __init__(self, fenetre):
        self.parent = fenetre
        self.historique = None
        self.grand = None
        self.valeurs = []
        self.libre = False
        self.selection = combo()
        self.fenetre = combo([(f"{n} épisode"+("s" if n > 1 else ""), n)
                              for n in (1, 8, 16, 32, 48, 64, 128, 512)])
        self.fenetre.setCurrentIndex(self.fenetre.findData(32))
        self.plage = combo([("Toute l’expérience", 0), ("200 derniers", 200), ("1 000 derniers", 1000)])
        self.export = bouton("Exporter les courbes", self.exporter, "second")
        self.orientation = bouton("Orientation", nom="second")
        self.orientation.setCheckable(True)
        self.orientation.setToolTip("Voir le pivot, les points de face et la distance gagnée sur la même période.")
        self.orientation.toggled.connect(self.basculer_orientation)
        outils, actions = bloc("feuille", 0, 7, False)
        actions.addWidget(self.orientation)
        actions.addWidget(self.export)
        self.zone, v = page("Courbes d’évolution", "Toutes les arènes. Clique sur une courbe pour l’agrandir.", outils)
        filtres, f = bloc(marge=15, espace=13, vertical=False)
        for label, item, taille in (("Expérience", self.selection, 5), ("Moyenne glissante", self.fenetre, 2),
                                    ("Période", self.plage, 2)):
            f.addWidget(lib(label, "fort"))
            f.addWidget(item, taille)
        v.addWidget(filtres)
        self.figure, graph = bloc("feuille", 0, 9)
        self.titre = lib("En attente d’une expérience", "nom", True)
        self.etape = lib("Aucune mesure", "pavillon")
        self.total = lib("", "petit", True)
        graph.addLayout(ligne(self.titre, None, self.total, self.etape))
        self.avancee = lib("", "accent", True)
        self.barre = QProgressBar()
        self.barre.setFixedHeight(8)
        self.barre.setTextVisible(False)
        self.barre.setStyleSheet("QProgressBar{border:0;background:#dfe8de;border-radius:4px;}"
                                 "QProgressBar::chunk{border-radius:4px;background:#158164;}")
        self.definition = lib("", "petit", True)
        graph.addLayout(ligne(self.avancee, (self.barre, 1), self.definition, espace=14))
        self.traces = []
        self.grille = QGridLayout()
        self.grille.setSpacing(12)
        for i, (cle, *_) in enumerate(MESURES[:6]):
            trace = Trace(cle)
            trace.ouvrir.connect(self.agrandir)
            self.traces.append(trace)
            self.grille.addWidget(trace, i//3, i%3)
            self.grille.setColumnStretch(i%3, 1)
        graph.addLayout(self.grille, 1)
        self.note = lib("Les points sont calculés à la fin de chaque épisode.", "petit", True)
        graph.addWidget(self.note)
        v.addWidget(self.figure, 1)
        self.selection.currentIndexChanged.connect(self.recharger)
        self.fenetre.currentIndexChanged.connect(self.recharger)
        self.plage.currentIndexChanged.connect(self.afficher)

    def basculer_orientation(self, actif):
        cles = ("pivot", "face", "progres") if actif else ("chute", "appui", "succes")
        for t, cle in zip(self.traces[3:], cles):
            t.changer(cle)
        self.orientation.setText("Vue générale" if actif else "Orientation")
        self.orientation.setToolTip("Retrouver les chutes, les appuis et les réussites." if actif else
                                    "Voir le pivot, les points de face et la distance gagnée sur la même période.")
        self.afficher()

    def liste(self, choisi=None):
        ancien = str(choisi) if choisi else self.selection.currentData()
        self.selection.blockSignals(True)
        self.selection.clear()
        for dossier, params in liste_experiences():
            self.selection.addItem(params["nom"]+"  ·  "+horodatage(params["cree"]), str(dossier))
        i = self.selection.findData(ancien)
        if i >= 0:
            self.selection.setCurrentIndex(i)
        self.selection.blockSignals(False)
        if self.historique is None or str(self.historique.dossier) != self.selection.currentData():
            self.recharger()

    def recharger(self):
        exp = self.selection.currentData()
        self.historique = Historique(exp, self.fenetre.currentData()) if exp else None
        self.actualiser(force=True)

    def actualiser(self, force=False):
        if self.historique:
            if self.historique.actualiser() or force:
                self.afficher()
        elif force:
            self.afficher()

    def bilan(self, frequence):
        taux, texte, aide = frequence.bilan() if frequence else (None, "", "")
        self.avancee.setText(texte)
        self.definition.setText("" if taux is None else
            "Bassin à 38 cm de la liasse en 12 s, même au sol" if frequence.libre else
            "Marche à mesurer au palier suivant" if frequence.etape==0 else
            f"≥ 1 pas et 10 cm sans chute ni sortie   ·   dont {frequence.doubles} avec ≥ 2 pas")
        self.barre.setValue(round(taux or 0))
        self.barre.setAccessibleName(texte)
        for w in (self.avancee,self.barre,self.definition):
            w.setVisible(taux is not None)
            w.setToolTip(aide)

    def afficher(self):
        hist = self.historique
        libre = bool(hist and hist.frequence.libre)
        if self.libre != libre:
            self.libre = libre
            self.orientation.blockSignals(True)
            self.orientation.setChecked(False)
            self.orientation.setText("Orientation")
            self.orientation.setToolTip("Voir le pivot, les points de face et la distance gagnée sur la même période.")
            self.orientation.blockSignals(False)
            self.orientation.setVisible(not libre)
            cles = (("arrivee","points","approche","corps","avance_sol","progres")
                    if libre else tuple(m[0] for m in MESURES[:6]))
            for t, cle in zip(self.traces, cles):
                t.libre = libre
                t.changer(cle)
        self.bilan(hist.frequence if hist else None)
        valeurs = hist.courbe() if hist else []
        if valeurs and self.plage.currentData():
            valeurs = list(hist.recents)[-self.plage.currentData():]
        self.valeurs = valeurs
        for t in self.traces:
            t.alimenter(valeurs)
        if self.grand:
            self.grand.alimenter(valeurs)
        self.export.setEnabled(bool(valeurs))
        self.titre.setText(self.selection.currentText().split("  ·  ")[0] if hist else "Aucun entraînement")
        if valeurs:
            self.etape.setText("Déplacement libre" if libre else PALIERS[valeurs[-1]["etape"]])
            self.total.setText(fmt(hist.n, 0)+" épisodes   ·   "+fmt(hist.total_points, 1)+" points cumulés")
            obs = "   ·   1 point affiché sur "+str(hist.pas) if hist.pas>1 and not self.plage.currentData() else ""
            note = "Un double appui compte une fois. La vitesse exige des pas alternés validés."
            if libre:
                note = "Le temps d’arrivée concerne les réussites. Au sol, seuls les contacts hors pieds comptent."
            elif self.orientation.isChecked():
                note = ("Le pivot indique la meilleure correction de cap. Les points indiquent le bonus conservé."
                        if any(p["pivot"] is not None for p in valeurs) else
                        "Le cap est mesuré pendant la marche dans les nouveaux journaux.")
            self.note.setText("Moyenne sur "+str(min(hist.n, hist.fenetre))+" épisodes au plus"+obs+". "+note)
        else:
            self.total.setText("")
            self.etape.setText("Déplacement libre" if libre else "En attente")
            self.note.setText("Les courbes se remplissent au fil des épisodes terminés. Les valeurs absentes restent vides.")

    def agrandir(self, cle):
        if not self.historique or not self.valeurs:
            return
        dialogue = QDialog(self.parent)
        dialogue.setWindowTitle("Sylve  •  Détail des mesures")
        dialogue.resize(980, 610)
        v = QVBoxLayout(dialogue)
        v.setContentsMargins(23, 23, 23, 23)
        choix = combo([(m[1], m[0]) for m in MESURES])
        choix.setCurrentIndex(choix.findData(cle))
        self.grand = Trace(cle, True)
        self.grand.libre = self.libre
        self.grand.experience = self.titre.text()
        self.grand.lissage = self.fenetre.currentData()
        self.grand.alimenter(self.valeurs)
        explication = lib(PAR_CLE[cle][2], "doux", True)
        def changer():
            self.grand.changer(choix.currentData())
            explication.setText(self.grand.explication)
        def exporter():
            try:
                dossier = self.historique.dossier / "graphiques"
                dossier.mkdir(exist_ok=True)
                chemin = dossier / (self.grand.cle+"-"+identifiant()+".png")
                sauver_image(self.grand, chemin)
                self.parent.ouvrir(dossier)
            except OSError as exc:
                self.parent.erreur(exc)
        choix.currentIndexChanged.connect(changer)
        v.addLayout(ligne((choix, 1), lib(self.titre.text(), "fort"), None,
                          bouton("Enregistrer en PNG", exporter, "second"), bouton("Fermer", dialogue.accept)))
        v.addWidget(self.grand, 1)
        v.addWidget(explication)
        dialogue.exec()
        self.grand = None

    def exporter(self):
        if not self.historique or not self.valeurs:
            return
        try:
            dossier = self.historique.dossier / "graphiques"
            dossier.mkdir(exist_ok=True)
            nom = f"{identifiant()}-moyenne-{self.historique.fenetre}"
            sauver_image(self.figure, dossier / (nom+".png"))
            ecrire(dossier / (nom+".csv"), self.historique.exporter(self.valeurs))
            self.parent.ouvrir(dossier)
        except OSError as exc:
            self.parent.erreur(exc)
