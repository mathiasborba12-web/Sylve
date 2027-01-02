"""Profils de coefficients et formulaire de lancement."""
from __future__ import annotations

from pathlib import Path
from PySide6.QtCore import Qt
from PySide6.QtWidgets import (QAbstractSpinBox, QButtonGroup, QCheckBox, QDoubleSpinBox, QGridLayout,
        QInputDialog, QLineEdit, QProgressBar, QSlider, QSpinBox, QVBoxLayout, QWidget)

from commun import (CAMERAS, COEFFICIENTS, DEFAUTS, MARCHE, LIBRE, REGLES, COURSE, SANS_POSTURE, pour_objectif, PROFILS, PAR_ETAGE, MAX_ARENES, repartition, charger, publier,
                    date, slug, nom_valide, identifiant, valider, preparer_experience)
from style import bloc, lib, bouton, combo, ligne, separateur, page, fmt
from reperes import diagnostic, points_arrivee


class ConfigVue:
    def __init__(self, observation=False):
        self.arenes = combo()
        self.arenes.setAccessibleName("Nombre d’agents et d’étages")
        # Afficher les quatre étages complets en tête, puis les autres effectifs.
        tailles = list(range(PAR_ETAGE, MAX_ARENES + 1, PAR_ETAGE))
        tailles.extend(n for n in range(1, MAX_ARENES + 1) if n % PAR_ETAGE)
        for n in tailles:
            etages = len(repartition(n))
            self.arenes.addItem(f"{n} agent{'s' if n>1 else ''}   ·   {etages} étage{'s' if etages>1 else ''}", n)
        self.arenes.insertSeparator(MAX_ARENES // PAR_ETAGE)
        self.vitesse = combo([("× 1   Temps réel", 1), ("× 2", 2), ("× 5", 5), ("× 10", 10)])
        if observation:
            self.vitesse.addItem("× 0,25   Ralenti", .25)
        else:
            self.vitesse.addItem("Turbo   ·   sans rendu", 0)
            self.vitesse.setToolTip("Turbo utilise jusqu’à six simulations en parallèle. Les courbes restent visibles dans Sylve.")
        self.camera = combo([(f"F{i}   {x}", i) for i, x in enumerate(CAMERAS, 1)])
        self.camera.setCurrentIndex(3)
        self.arenes.currentIndexChanged.connect(self.adapter_groupe)
        self.adapter_groupe()
        self.rendu = combo([("Détaillé   ·   1 600 × 900", (1600, 900, False)),
                            ("Détaillé   ·   1 920 × 1 080", (1920, 1080, False)),
                            ("Léger   ·   1 600 × 900", (1600, 900, True)),
                            ("Léger   ·   1 280 × 720", (1280, 720, True))])
        self.ihm = QCheckBox("Afficher les données à l’écran")
        self.ihm.setChecked(not observation)
        self.graph = QCheckBox("Courbes dans Unity  ·  G")
        self.graph.setChecked(not observation)
        self.graph.setEnabled(self.ihm.isChecked())
        self.ihm.toggled.connect(self.adapter_vitesse)
        self.vitesse.currentIndexChanged.connect(self.adapter_vitesse)

    def adapter_vitesse(self):
        rendu = self.vitesse.currentData()!=0
        for w in (self.camera, self.rendu, self.ihm):
            w.setEnabled(rendu)
        self.graph.setEnabled(rendu and self.ihm.isChecked())
        self.ihm.setText("Afficher les données à l’écran" if rendu else "Turbo  ·  courbes dans le lanceur")
        self.graph.setVisible(rendu)

    def adapter_groupe(self):
        n = self.arenes.currentData()
        if not n:
            return
        tailles = repartition(n)
        etages = len(tailles)
        aide = "Chaque agent dispose d’une arène de 10 m."
        if etages > 1:
            aide += "\nAgents par étage  ·  " + " / ".join(map(str, tailles))
            aide += "\n↑ ↓ pour changer d’étage. F7 pour les voir tous."
            if self.camera.findData(7) < 0:
                self.camera.addItem("F7   Tous les étages", 7)
        elif self.camera.findData(7) >= 0:
            if self.camera.currentData() == 7:
                self.camera.setCurrentIndex(0)
            self.camera.removeItem(self.camera.findData(7))
        self.arenes.setToolTip(aide)

    def ajouter(self, v):
        grille = QGridLayout()
        grille.setSpacing(9)
        for i, (n, champ) in enumerate((("Groupe", self.arenes), ("Vitesse", self.vitesse),
                                        ("Première vue", self.camera), ("Rendu", self.rendu))):
            grille.addWidget(lib(n, "petit"), i, 0)
            grille.addWidget(champ, i, 1)
        grille.setColumnStretch(1, 1)
        v.addLayout(grille)
        v.addWidget(self.ihm)
        v.addWidget(self.graph)

    def valeurs(self):
        l, h, leger = self.rendu.currentData()
        turbo = self.vitesse.currentData()==0
        return dict(arenes=self.arenes.currentData(), vitesse=self.vitesse.currentData() or 1,
                    turbo=turbo, sansRendu=turbo,
                    camera=self.camera.currentData(), largeur=l, hauteur=h, leger=leger,
                    sansInterface=turbo or not self.ihm.isChecked(), graphiques=not turbo and self.graph.isChecked(), pedagogie=True)


class Curseur:
    def __init__(self, definition, cout):
        self.cle, nom, defaut, maximum, aide = definition
        self.barre = QSlider(Qt.Horizontal)
        self.barre.setObjectName("cout" if cout else "gain")
        self.barre.setRange(0, round(maximum*100))
        self.barre.setPageStep(max(1, round(maximum*5)))
        self.barre.setSingleStep(1 if maximum<=2 else 5)
        self.barre.setAccessibleName(nom)
        self.barre.setToolTip(aide+"   •   0 à "+fmt(maximum))
        self.barre.setCursor(Qt.PointingHandCursor)
        self.chiffre = QDoubleSpinBox()
        self.chiffre.setObjectName("cout" if cout else "chiffre")
        self.chiffre.setButtonSymbols(QAbstractSpinBox.NoButtons)
        self.chiffre.setDecimals(2)
        self.chiffre.setSingleStep(self.barre.singleStep()/100)
        self.chiffre.setRange(0, maximum)
        self.chiffre.setFixedWidth(69)
        self.chiffre.setAlignment(Qt.AlignCenter)
        self.chiffre.setAccessibleName("Coefficient "+nom)
        self.chiffre.setToolTip("Valeur du coefficient, saisie directe possible.")
        self.chiffre.valueChanged.connect(lambda x: self.barre.setValue(round(x*100)))
        self.barre.valueChanged.connect(lambda n: self.chiffre.setValue(n/100))
        self.chiffre.setValue(defaut)
        self.boite = QVBoxLayout()
        self.boite.setSpacing(1)
        self.label = label = lib(nom, "nom")
        label.setMinimumWidth(142)
        self.boite.addLayout(ligne(label, (self.barre, 1), self.chiffre, espace=15))
        self.aide = lib(aide, "petit", True)
        self.boite.addWidget(self.aide)

    def visible(self, etat):
        for w in (self.label, self.barre, self.chiffre, self.aide):
            w.setVisible(etat)

    def bloquer(self, etat):
        self.barre.setDisabled(etat)
        self.chiffre.setDisabled(etat)


def profils():
    yield dict(nom="Valeurs par défaut", poids=dict(DEFAUTS), chemin="")
    yield dict(nom="Exemple · Appuis stables", poids={**DEFAUTS, "equilibre":1.30, "glissement":.90}, chemin="appuis")
    yield dict(nom="Exemple · Effort modéré", poids={**DEFAUTS, "effort":.25}, chemin="effort")
    yield dict(nom="Marche vers la liasse", poids=dict(MARCHE), chemin="marche")
    yield dict(nom="Libre · Au plus vite", poids=dict(COURSE), chemin="libre", regles=LIBRE)
    for f in sorted(PROFILS.glob("*.json"), reverse=True):
        info = charger(f)
        if info and "poids" in info:
            yield {**info, "poids": pour_objectif(info["poids"],info.get("regles",REGLES)), "chemin": str(f)}


def remplir_profil(w, prefere=None):
    valeur = prefere if prefere is not None else (w.currentData() or {}).get("chemin")
    w.blockSignals(True)
    w.clear()
    i = 0
    for j, p in enumerate(profils()):
        w.addItem(p["nom"], p)
        if valeur == p["chemin"]:
            i = j
    w.setCurrentIndex(i)
    w.blockSignals(False)


class Experience:
    def __init__(self, fenetre):
        self.parent = fenetre
        self.mode = 0
        self.regles = self.cache_regles = REGLES
        self.actif = False
        self.graine_essai = None
        self.choix = QButtonGroup(fenetre)
        boutons = []
        for i, texte in enumerate(("De zéro", "Reprendre", "Créer une branche")):
            b = bouton(texte, nom="choix")
            b.setCheckable(True)
            self.choix.addButton(b, i)
            boutons.append(b)
        boutons[0].setChecked(True)
        self.choix.idClicked.connect(self.changer_mode)
        entete, modes = bloc("feuille", 0, 5, False)
        for b in boutons:
            modes.addWidget(b)
        self.zone, v = page("Entraînement", "Toutes les créatures entraînent le même réseau de neurones.", entete)
        self.vue = ConfigVue()
        self.nom = QLineEdit()
        self.nom.setMaxLength(48)
        self.nom.setPlaceholderText("Nom de l’expérience")
        self.nom.setText("Premiers appuis")
        self.origine = combo()
        self.origine.currentIndexChanged.connect(self.source)
        self.lancer = bouton("Lancer l’entraînement", self.demarrer, "primaire")
        self.profil = combo()
        self.profil.setMinimumWidth(115)
        self.profil.setPlaceholderText("Réglages personnalisés")
        self.profil.activated.connect(lambda _: self.charger_profil())
        self.retablir = bouton("Réinitialiser", self.defauts, "petit")
        self.marche = bouton("Marche", lambda: self.utiliser(MARCHE), "choix")
        self.libre = bouton("Déplacement libre", self.preparer_libre, "choix")
        self.libre.setToolTip("Aller le plus vite possible vers la liasse. Rester au sol est autorisé.")
        for b in (self.marche, self.libre):
            b.setCheckable(True)
        self.marche.setChecked(True)
        self.marche.setToolTip("Appliquer le profil Marche vers la liasse aux neuf curseurs.")
        self.sauver = bouton("Enregistrer un profil", self.sauver_profil, "petit")
        self.sauver.setToolTip("Sauvegarder les coefficients sous un nouveau nom")
        colonnes = QGridLayout()
        colonnes.setSpacing(17)
        self.coeffs, gauche = bloc(marge=18, espace=4)
        gauche.addLayout(ligne(lib("Objectif", "fort"), self.marche, self.libre, None, self.retablir, espace=5))
        gauche.addLayout(ligne(lib("Profil", "petit"), (self.profil, 1), self.sauver))
        self.consigne, aide = bloc("nuance", 13, 5)
        aide.addWidget(lib("Atteindre la liasse le plus vite possible", "fort", True))
        aide.addWidget(lib("Le bassin a 12 s pour entrer à moins de 38 cm de la liasse. Aucun pas imposé. "
                           "Les mains, les genoux et le torse peuvent toucher le sol.", "doux", True))
        gauche.addWidget(self.consigne)
        self.consigne.hide()
        gauche.addWidget(separateur())
        self.curseurs = {}
        penalite = False
        for j, definition in enumerate(COEFFICIENTS):
            if j == 0 or definition[0] == "chute":
                if definition[0] == "chute":
                    penalite = True
                    gauche.addWidget(separateur())
                gauche.addWidget(lib("GAINS     ·     VERS LA DROITE, PLUS DE POIDS" if j == 0 else
                                     "PÉNALITÉS     ·     VERS LA DROITE, PLUS DE POINTS RETIRÉS",
                                     "positif" if j == 0 else "negatif", True))
            c = Curseur(definition, penalite)
            self.curseurs[c.cle] = c
            gauche.addLayout(c.boite)
            if c.cle not in ("reussite", "temps"):
                gauche.addStretch(1)
        gauche.addStretch(1)
        self.exemple, calcul = bloc("nuance", 12, 4)
        calcul.addWidget(lib("Même trajet de 3 m, toutes postures autorisées", "fort", True))
        self.rapide, self.lent = lib("", "accent", True), lib("", "doux", True)
        calcul.addLayout(ligne((self.rapide,1), (self.lent,1)))
        gauche.addWidget(self.exemple)
        self.exemple.hide()
        gauche.addWidget(lib("Coefficients fixes pendant la session. Sauvegardes automatiques et à l’arrêt.", "petit", True))
        colonnes.addWidget(self.coeffs, 0, 0)
        self.details, droite = bloc(marge=18, espace=6)
        self.details.setMinimumWidth(318)
        droite.addWidget(lib("Expérience", "titre"))
        self.info = lib("", "doux", True)
        droite.addWidget(self.info)
        self.orienter = bouton("Branche · Face à la cible", self.preparer_orientation, "second")
        self.orienter.setToolTip("Reprendre ce cerveau dans une nouvelle expérience avec le bonus à 1,00. L’original reste intact.")
        droite.addWidget(self.orienter)
        self.recette = bouton("Préparer la marche   ·   64 agents", self.preparer_marche, "second")
        self.recette.setToolTip("Charger la branche testée, le profil Marche et le mode Turbo. Tu choisis quand lancer.")
        droite.addWidget(self.recette)
        self.label_source = lib("Point de départ", "fort")
        droite.addWidget(self.label_source)
        droite.addWidget(self.origine)
        droite.addWidget(lib("Nom", "fort"))
        droite.addWidget(self.nom)
        droite.addSpacing(2)
        droite.addWidget(separateur())
        droite.addWidget(lib("Simulation", "titre"))
        self.vue.ajouter(droite)
        droite.addStretch(1)
        self.encart, avis = bloc("nuance", 11, 4)
        self.indice = lib("", "accent", True)
        self.jauge = QProgressBar()
        self.jauge.setFixedHeight(7)
        self.jauge.setRange(0,100)
        self.jauge.setTextVisible(False)
        self.explication = lib("", "petit", True)
        for w in (self.indice, self.jauge, self.explication):
            avis.addWidget(w)
        droite.addWidget(self.encart)
        droite.addWidget(self.lancer)
        colonnes.addWidget(self.details, 0, 1)
        colonnes.setColumnStretch(0, 3)
        colonnes.setColumnStretch(1, 2)
        v.addLayout(colonnes, 1)
        self.cache = dict(DEFAUTS)
        self.nom_libre = self.nom.text()
        for c in self.curseurs.values():
            c.chiffre.valueChanged.connect(self.identifier_profil)
        face = self.curseurs["face"]
        details = ("Paliers de marche. À 1,00, corriger 90° rapporte 0,50 point provisoire.\n"
                   "Un mètre validé dans l’axe rapporte 1 point. Rester de face ne rapporte rien de plus.\n"
                   "10 cm validés confirment le pivot entier. En cas de chute, seul un pivot tenu\n"
                   "à 20° près pendant 0,20 s garde jusqu’à 15 % de sa valeur. 0 désactive le bonus.")
        for w in (face.aide, face.barre, face.chiffre):
            w.setToolTip(details)
        face.chiffre.valueChanged.connect(self.decrire_orientation)
        self.decrire_orientation()
        self.curseurs["temps"].chiffre.valueChanged.connect(self.decrire_temps)
        self.curseurs["chute"].chiffre.valueChanged.connect(self.decrire_temps)
        self.changer_mode(0)

    def ancien_temps(self):
        source = self.origine.currentData() if self.mode == 1 else None
        return bool(source and "temps" not in source["poids"])

    def decrire_orientation(self):
        c = self.curseurs["face"]
        coeff = c.chiffre.value()
        if coeff:
            aide = f"Pivot de 90° +{fmt(coeff*.5)} pt provisoire. Un mètre dans l’axe +{fmt(coeff)} pt."
        elif self.mode==1:
            aide = "Désactivé pour ce modèle. Crée une branche pour l’ajouter."
        else:
            aide = "À zéro, le pivot et la marche de face ne donnent aucun bonus."
        c.aide.setText(aide)

    def decrire_temps(self):
        c = self.curseurs["temps"]
        tarif = c.chiffre.value()
        if self.ancien_temps():
            texte = "Ancien barème. Le coût du temps en marche reste inclus dans Équilibre."
        elif tarif == 0:
            texte = "Désactivé. La durée de l’épisode ne retire aucun point."
        elif self.regles==LIBRE:
            texte = f"Une seconde de plus coûte {fmt(tarif)} pt. En 12 s, le coût total est de {fmt(12*tarif)} pt."
        elif 4*tarif > self.curseurs["chute"].chiffre.value():
            texte = f"En 4 secondes simulées, chaque agent perd {fmt(4*tarif)} pt, plus que pour une chute."
        else:
            texte = f"En 4 secondes simulées, chaque agent perd {fmt(4*tarif)} pt."
        c.aide.setText(texte)

    def valeurs(self):
        valeurs = pour_objectif({k: c.chiffre.value() for k, c in self.curseurs.items()}, self.regles)
        if self.ancien_temps():
            del valeurs["temps"]
        return valeurs

    def utiliser(self, valeurs, regles=REGLES):
        libre = regles==LIBRE
        switch = libre != (self.regles==LIBRE)
        self.regles = LIBRE if libre else REGLES
        self.marche.setChecked(not libre)
        self.libre.setChecked(libre)
        self.consigne.setVisible(libre)
        self.exemple.setVisible(libre)
        if switch:
            if self.mode==0 and self.nom.text() in ("Premiers appuis", "Déplacement libre"):
                self.nom.setText("Déplacement libre" if libre else "Premiers appuis")
            if self.mode==2 and self.origine.currentData():
                base = self.origine.currentData()["nom"][:36]
                if self.nom.text() in (base+" • branche", base+" • Libre"):
                    self.nom.setText(base+(" • Libre" if libre else " • branche"))
            if libre:
                self.graine_essai = None
        textes = {
            "progression": ("Progression", "Chaque mètre gagné rapporte des points. Reculer retire le même gain."),
            "velocite": ("Vélocité", "À l’arrivée, multiplie la vitesse moyenne vers la cible en m/s par ce coefficient."),
            "reussite": ("Liasse atteinte", "Bonus unique dès que le bassin entre dans le cercle de la liasse."),
            "chute": ("Sortie du cercle", "Sortir de l’arène annule l’avance positive et coûte ces points. Tomber est permis."),
            "temps": ("Temps (pt/s)", "Chaque seconde simulée coûte ce nombre de points.")
        }
        for cle, nom, _, maximum, explication in COEFFICIENTS:
            c = self.curseurs[cle]
            c.visible(not libre or cle not in SANS_POSTURE)
            if cle in textes:
                titre, aide = textes[cle] if libre else (nom, explication)
                c.label.setText(titre)
                c.aide.setText(aide)
                c.barre.setAccessibleName(titre)
                c.chiffre.setAccessibleName("Coefficient "+titre)
                c.barre.setToolTip(aide+"   •   0 à "+fmt(maximum))
        for k, valeur in pour_objectif(valeurs, self.regles).items():
            self.curseurs[k].chiffre.setValue(valeur)
        self.identifier_profil()
        self.disponible()

    def identifier_profil(self):
        valeurs = self.valeurs()
        self.evaluer()
        def correspond(p):
            return p and p.get("regles", REGLES)==self.regles and p["poids"]==valeurs
        if not correspond(self.profil.currentData()):
            i = next((i for i in range(self.profil.count())
                      if correspond(self.profil.itemData(i))), -1)
            self.profil.setCurrentIndex(i)

    def charger_profil(self):
        if self.profil.currentData():
            i = self.profil.currentIndex()
            p = self.profil.itemData(i)
            self.utiliser(p["poids"], p.get("regles", REGLES))
            self.profil.setCurrentIndex(i)

    def defauts(self):
        self.utiliser(COURSE if self.regles==LIBRE else DEFAUTS, self.regles)

    def indicateur(self, titre, note, taux, couleur, aide):
        self.indice.setText(titre)
        self.explication.setText(note)
        self.encart.setToolTip(aide)
        self.jauge.setAccessibleName(titre)
        self.jauge.setVisible(taux is not None)
        self.jauge.setValue(round(taux or 0))
        self.jauge.setStyleSheet("QProgressBar{border:0;background:#cddfd4;border-radius:3px;}"
                                 "QProgressBar::chunk{border-radius:3px;background:"+couleur+";}")

    def evaluer(self):
        if self.actif:
            return
        info = self.origine.currentData() if self.mode == 1 else None
        version = info.get("regles", 2) if info else self.regles
        p = self.valeurs()
        if self.regles==LIBRE:
            for secondes, champ in ((3,self.rapide), (6,self.lent)):
                gain = points_arrivee(secondes, p)
                champ.setText(f"En {secondes} s   ·   {fmt(gain)} pts")
        else:
            self.curseurs["velocite"].aide.setText(
                "Ancien calcul de vitesse vers la liasse, plafonné à 1,5 m/s." if version < 3 else COEFFICIENTS[2][-1])
        etat, n, conseil, aide = diagnostic(p, version)
        titre = etat if n is None else f"Barème  ·  {etat}   {n}/4"
        couleur = "#126f58" if n==4 else "#bc7929" if n==3 else "#b74b36"
        self.indicateur(titre, conseil, n*25 if n is not None else None, couleur, aide)

    def bilan_direct(self, frequence):
        taux, titre, aide = frequence.bilan()
        note = ("La marche sera mesurée au prochain palier." if frequence.etape==0
                else "Au moins un pas et 10 cm validés, sans chute ni sortie.")
        if self.regles==LIBRE:
            note = "Bassin à 38 cm de la liasse en 12 s, même au sol."
        self.indicateur(titre, note, taux, "#126f58" if taux else "#bc7929", aide)

    def sauver_profil(self):
        self.parent.enregistrer_profil(self.valeurs(), "Nouveau profil", self.regles)

    def catalogue(self):
        remplir_profil(self.profil)
        self.identifier_profil()
        self.remplir_sources()

    def remplir_sources(self):
        if not hasattr(self.parent, "modeles"):
            return
        modeles = []
        vus = set()
        for m in self.parent.modeles:
            if not m.get("chemin") or self.mode == 1 and m["dossier"] in vus:
                continue
            modeles.append(m)
            vus.add(m["dossier"])
        self.parent.remplir_modele(self.origine, modeles)
        if self.mode != 0:
            self.source()

    def point_teste(self):
        # Cette commande n'apparaît qu'avec le point de départ effectivement testé.
        return next((i for i in range(self.origine.count())
                     if Path(self.origine.itemData(i).get("chemin","")).stem=="000001671312-20261223-141326-236"),-1)

    def nouvelle_branche(self):
        if self.actif or self.mode!=1:
            return
        source = self.origine.currentData()
        if not source:
            return
        self.changer_mode(2)
        index = next((i for i in range(self.origine.count())
                      if self.origine.itemData(i)["chemin"]==source["chemin"]), -1)
        if index < 0:
            self.parent.erreur("La sauvegarde sélectionnée est introuvable.")
            return
        self.origine.setCurrentIndex(index)
        return source

    def preparer_libre(self):
        if self.actif or self.regles==LIBRE:
            self.libre.setChecked(self.regles==LIBRE)
            return
        if self.mode==1 and not self.nouvelle_branche():
            self.libre.setChecked(False)
            return
        self.utiliser(COURSE, LIBRE)

    def preparer_orientation(self):
        source = self.nouvelle_branche()
        if not source:
            return
        self.nom.setText(source["nom"][:30]+" • Orientation")
        self.utiliser(dict(source["poids"], face=DEFAUTS["face"]))
        self.info.setText("Même cerveau et même palier. Tu peux régler le bonus avant de lancer la branche.")

    def preparer_marche(self):
        if self.actif or self.point_teste()<0:
            return
        self.changer_mode(2)
        self.origine.setCurrentIndex(self.point_teste())
        self.nom.setText("Vers la liasse")
        self.utiliser(MARCHE)
        self.vue.arenes.setCurrentIndex(self.vue.arenes.findData(MAX_ARENES))
        self.vue.vitesse.setCurrentIndex(self.vue.vitesse.findData(0))
        self.graine_essai = 242625
        self.info.setText("Branche testée à partir de 1 671 312 décisions. La sauvegarde source reste intacte.")

    def changer_mode(self, mode):
        self.graine_essai = None
        if self.mode == 0 and mode != 0:
            self.cache = self.valeurs()
            self.cache_regles = self.regles
            self.nom_libre = self.nom.text()
        retour = self.mode != 0 and mode == 0
        self.mode = mode
        if retour:
            self.utiliser(self.cache, self.cache_regles)
            self.nom.setText(self.nom_libre)
        self.choix.button(mode).setChecked(True)
        self.origine.setVisible(mode != 0)
        self.label_source.setVisible(mode != 0)
        self.nom.setReadOnly(mode == 1)
        self.remplir_sources()
        self.info.setText((
            "Chaque nouvelle expérience part du même modèle vierge.",
            "La reprise conserve le cerveau, le palier et le barème.",
            "Un nouveau dossier conserve la sauvegarde d’origine. Les coefficients sont modifiables."
        )[mode])
        self.lancer.setText(("Lancer l’entraînement", "Reprendre l’entraînement", "Lancer la branche")[mode])
        self.disponible()

    def source(self):
        if self.graine_essai is not None:
            self.info.setText("La branche reprend le cerveau choisi dans une nouvelle expérience.")
        self.graine_essai = None
        info = self.origine.currentData()
        self.origine.setToolTip(self.origine.currentText())
        if info and self.mode:
            self.utiliser(dict(info["poids"], temps=0.) if self.ancien_temps() else info["poids"],
                          info.get("regles", REGLES))
            self.nom.setText(info["nom"] if self.mode == 1 else (info["nom"][:36]+" • branche"))
            if self.mode == 1:
                racine = Path(info["dossier"])
                params = charger(racine / "sessions" / info.get("session", "") / "session.json")
                if not params:
                    params = charger(racine / "parametres.json", {})
                i = self.vue.arenes.findData(params.get("arenes", PAR_ETAGE))
                self.vue.arenes.setCurrentIndex(max(0, i))
        self.disponible()

    def disponible(self):
        bloque = self.mode == 1 or self.actif
        libre = self.regles==LIBRE
        if libre:
            self.info.setText(("Le cerveau part de zéro. La liasse change de place à chaque essai.",
                               "Déplacement libre. La reprise conserve les réglages de la sauvegarde.",
                               "Le cerveau choisi rejoint les cibles variées sans contrainte de posture.")[self.mode])
        elif not self.graine_essai:
            self.info.setText(("Chaque nouvelle expérience part du même modèle vierge.",
                               "La reprise conserve le cerveau, le palier et le barème.",
                               "La branche reprend le cerveau choisi dans une nouvelle expérience.")[self.mode])
        self.recette.setVisible(not libre and self.mode==0 and self.point_teste()>=0)
        self.recette.setDisabled(self.actif)
        source = self.origine.currentData()
        self.orienter.setVisible(not libre and self.mode==1 and bool(source) and not source["poids"].get("face",0))
        self.orienter.setDisabled(self.actif)
        self.decrire_orientation()
        self.curseurs["temps"].chiffre.setSpecialValueText("Ancien" if self.ancien_temps() else "")
        self.decrire_temps()
        for c in self.curseurs.values():
            c.bloquer(bloque or (libre and c.cle in SANS_POSTURE))
        self.libre.setDisabled(self.actif or (self.mode==1 and (libre or not source)))
        self.libre.setToolTip("Préparer une branche libre depuis cette sauvegarde, sans toucher à l’original."
                              if self.mode==1 and not libre else "Atteindre la liasse le plus vite possible, y compris au sol.")
        self.profil.setDisabled(bloque)
        self.marche.setDisabled(bloque)
        self.retablir.setDisabled(bloque)
        self.sauver.setDisabled(self.actif)
        for w in (self.origine, self.nom, self.vue.arenes, self.vue.vitesse):
            w.setDisabled(self.actif)
        if self.actif:
            for w in (self.vue.camera, self.vue.rendu, self.vue.ihm, self.vue.graph):
                w.setEnabled(False)
        else:
            self.vue.adapter_vitesse()
            self.evaluer()
        for bouton_mode in self.choix.buttons():
            bouton_mode.setDisabled(self.actif)
        self.lancer.setEnabled(not self.actif and (self.mode == 0 or bool(self.origine.currentData())))
        if self.mode and not self.origine.count():
            self.origine.setPlaceholderText("Pas encore de sauvegarde")
        self.lancer.setToolTip("Termine une première expérience pour créer une sauvegarde." if self.mode and not self.origine.count() else "")

    def demarrer(self):
        if self.actif:
            return
        try:
            options = self.vue.valeurs()
            options["regles"] = self.regles
            if self.mode==2 and self.graine_essai is not None:
                options["graine"] = self.graine_essai
            dossier = preparer_experience(self.nom.text(), options, self.valeurs(),
                                          self.origine.currentData() if self.mode else None, self.mode == 1)
            self.parent.lancer("entrainer", dossier)
        except Exception as exc:
            self.parent.erreur(exc)


class Profils:
    def __init__(self, parent):
        self.parent = parent
        self.a, self.b = combo(), combo()
        self.zone, v = page("Profils de réglage", "Chaque profil conserve l’objectif et ses coefficients. Les modèles sont enregistrés séparément.")
        carte, boite = bloc(marge=23, espace=16)
        boite.addLayout(ligne(lib("Comparer deux profils", "titre"), None, bouton("Enregistrer les réglages actuels", parent.experience.sauver_profil, "second")))
        self.table = QGridLayout()
        self.table.setHorizontalSpacing(18)
        self.table.setVerticalSpacing(7)
        self.table.addWidget(lib("Coefficient", "fort"), 0, 0)
        self.table.addLayout(ligne(lib("A", "accent"),(self.a,1)), 0, 1)
        self.table.addLayout(ligne(lib("B", "accent"),(self.b,1)), 0, 2)
        self.table.addWidget(lib("Écart B − A", "fort"), 0, 3)
        self.cellules = []
        self.libelles = []
        for i, (_, nom, *_) in enumerate(COEFFICIENTS):
            self.table.addWidget(separateur(), i*2+1, 0, 1, 4)
            self.libelles.append(lib(nom, "nom"))
            self.table.addWidget(self.libelles[-1], i*2+2, 0)
            trio = [lib("", "doux"), lib("", "doux"), lib("", "fort")]
            for j, c in enumerate(trio):
                self.table.addWidget(c, i*2+2, j+1)
            self.cellules.append(trio)
            self.table.setRowMinimumHeight(i*2+2, 33)
        for j, k in enumerate((3, 4, 4, 2)):
            self.table.setColumnStretch(j, k)
        boite.addLayout(self.table)
        self.appliquer = bouton("Utiliser A", self.charger, "primaire")
        boite.addLayout(ligne(bouton("Inverser A et B", self.inverser), bouton("Dupliquer A", self.dupliquer), None, self.appliquer))
        v.addWidget(carte)
        self.legende = lib("", "doux", True)
        v.addWidget(self.legende)
        v.addStretch(1)
        self.a.currentIndexChanged.connect(self.comparer)
        self.b.currentIndexChanged.connect(self.comparer)

    def actualiser(self, nouveau=None):
        debut=self.b.count()==0
        remplir_profil(self.a, nouveau)
        remplir_profil(self.b)
        if debut:self.b.setCurrentIndex(1)
        self.comparer()

    def inverser(self):
        i, j = self.a.currentIndex(), self.b.currentIndex()
        self.a.setCurrentIndex(j)
        self.b.setCurrentIndex(i)

    def comparer(self):
        if not self.a.currentData() or not self.b.currentData():
            return
        objectifs = [s.currentData().get("regles")==LIBRE for s in (self.a,self.b)]
        noms = ["Déplacement libre" if x else "Marche" for x in objectifs]
        note = ("Les règles diffèrent. Les valeurs de vitesse et de chute ne sont pas directement comparables."
                if sum(objectifs)==1 else "Pour tester les deux profils, crée une branche par profil depuis le même cerveau.")
        self.legende.setText(f"A · {noms[0]}       B · {noms[1]}      {note}")
        for titre, trio, (cle, nom, *_) in zip(self.libelles, self.cellules, COEFFICIENTS):
            titre.setText("Sortie du cercle" if cle=="chute" and all(objectifs) else nom)
            a, b = (s.currentData()["poids"][cle] for s in (self.a, self.b))
            trio[0].setText(fmt(a))
            trio[1].setText(fmt(b))
            trio[2].setText(("+" if b>a else "")+fmt(b-a))
            trio[2].setStyleSheet("color:"+("#146f54" if b>a else "#b4512d" if b<a else "#859489"))
            for j,libre in enumerate(objectifs):
                if libre and cle in SANS_POSTURE:
                    trio[j].setText("Sans effet")
                    trio[2].setText("—")
            if sum(objectifs)==1 and cle in ("velocite","chute"):
                trio[2].setText("—")

    def dupliquer(self):
        p = self.a.currentData()
        self.parent.enregistrer_profil(p["poids"], p["nom"][:38]+" • copie", p.get("regles",REGLES))

    def charger(self):
        exp = self.parent.experience
        if exp.mode == 1:
            exp.changer_mode(0)
        exp.profil.setCurrentIndex(self.a.currentIndex())
        exp.charger_profil()
        self.parent.page(0)
