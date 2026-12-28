"""Présentation des modèles, prise de vue et comparaison à conditions communes."""
from pathlib import Path
from PySide6.QtCore import Qt, QRectF
from PySide6.QtGui import QPixmap, QPainter, QPainterPath, QColor
from PySide6.QtWidgets import QButtonGroup, QFrame, QGridLayout, QSizePolicy, QProgressBar

from commun import (CAMERAS, PALIERS, LIBRE, RACINE, COMPARAISONS, PAR_ETAGE, charger, repartition,
                    preparer_observation, preparer_comparaison)
from style import bloc, lib, bouton, combo, ligne, separateur, page, fmt, horodatage, mises_a_jour
from reglages import ConfigVue


class Image(QFrame):
    def __init__(self):
        super().__init__()
        self.setMinimumSize(250, 165)
        self.setSizePolicy(QSizePolicy.Expanding, QSizePolicy.Expanding)
        self.source = QPixmap()
        self.numero = None
        self.apparence = None
        self.libre = False

    def charger(self, numero, etages=1, libre=False, style="plante"):
        if self.numero == (numero, etages) and self.apparence==style and self.libre==libre:
            return
        self.numero = (numero, etages)
        self.apparence = style
        self.libre = libre
        photos = RACINE / "Apercus" / "Tournage"
        image = {1:"Cibles-aleatoires.png", 4:"Cible-trois-quarts.png"}.get(numero, f"Vue{numero}.png")
        if libre and numero in (3,4):
            image = f"Libre-F{numero}.png"
        elif numero==7 and etages in (2,3):
            image = f"Vue7-{etages}.png"
        variante = RACINE / "Apercus" / ("Costume" if style=="serie" else "Neutre")
        suffixe = f"-{etages}" if numero==7 else ""
        prefixe = "Libre-" if libre and numero in (3,4) else ""
        prise = variante / f"{prefixe}F{numero}{suffixe}.jpg"
        self.source = QPixmap(str(prise if style!="plante" and prise.is_file() else photos/image))
        if self.source.isNull():
            self.source = QPixmap(str(photos/f"Vue{numero}.png"))
        self.update()

    def paintEvent(self, ev):
        p = QPainter(self)
        p.setRenderHint(QPainter.SmoothPixmapTransform)
        p.setRenderHint(QPainter.Antialiasing)
        r = QRectF(self.rect())
        if not self.source.isNull():
            largeur = min(r.width(), r.height()*self.source.width()/self.source.height())
            hauteur = largeur*self.source.height()/self.source.width()
            r = QRectF((self.width()-largeur)*.5, (self.height()-hauteur)*.5, largeur, hauteur)
            clip = QPainterPath()
            clip.addRoundedRect(r, 12, 12)
            p.setClipPath(clip)
            p.drawPixmap(r, self.source, QRectF(self.source.rect()))
        else:
            p.fillRect(r, QColor("#e6eee4"))
        p.end()


class Observation:
    def __init__(self, parent):
        self.parent = parent
        self.demo = bouton("Premier pas", self.charger_demo, "second")
        self.demo.setToolTip("Charger l’essai isolé en lecture seule, sans variation. Lance ensuite la scène.")
        self.double = bouton("Deux pas", lambda: self.charger_demo("DeuxPas"), "second")
        self.double.setToolTip("Charger une réussite à deux pas, obtenue avec une variation forte. Essaie le même départ sans variation.")
        self.sol = bouton("Après la chute", lambda: self.charger_demo("AuSol"), "second")
        self.sol.setToolTip("Une prise du même cerveau avec la chute autorisée. Repasse à Cibles variées pour comparer.")
        exemples, outils = bloc("exemples", 0, 7, False)
        self.chute = bouton("Chute express", lambda: self.charger_demo("ChuteExpress"), "second")
        self.chute.setToolTip("Ancien essai Premiers appuis. Observe la vitesse de la chute au ralenti.")
        self.parcours32 = bouton("Parcours 32", lambda: self.charger_demo("Libre32"), "second")
        self.parcours32.setToolTip("Même réseau et même départ. Compare Cibles variées et Déplacement libre.")
        self.etapes = combo([("Étapes × 5", ""),
                            ("Début · 0", "DepartLibre"), ("688 128 décisions", "Decouverte"),
                            ("2 998 272 décisions", "ApresTrois"), ("14 546 560 décisions", "Libre32")])
        self.etapes.setAccessibleName("Étapes de l’entraînement à revoir en accéléré")
        self.etapes.setToolTip("Quatre sauvegardes réelles de la même expérience, rejouées en accéléré sans apprentissage.")
        self.etapes.setFixedWidth(134)
        self.etapes.activated.connect(self.accelerer)
        for outil in (self.chute, self.parcours32, self.etapes):
            outils.addWidget(outil)
        self.zone, v = page("Observation", "Rejoue une sauvegarde sans modifier le réseau.", exemples)
        self.vue = ConfigVue(True)
        self.choix = combo()
        self.palier = combo([("Celui du modèle", -1)] + [(nom, i) for i, nom in enumerate(PALIERS)]
                            + [("Déplacement libre", LIBRE)])
        self.parcours = combo([("Cibles aléatoires", 0)]+[(f"Parcours commun n° {i}", i) for i in range(1,49)])
        self.parcours.setToolTip("Les 48 parcours de Comparaison. Utilise 16 agents et Aucune variation pour comparer les prises.")
        self.lib_parcours = lib("Parcours", "fort")
        self.bruit = combo([("Légère variation", .35), ("Variation forte", 1.), ("Aucune variation", 0.)])
        self.bruit.setToolTip("Des tirages différents autour de la commande moyenne permettent de varier les essais.")
        grille = QGridLayout()
        grille.setSpacing(17)
        cadre, f = bloc(marge=18, espace=9)
        cadre.setMinimumWidth(352)
        f.addWidget(lib("Modèle à observer", "titre"))
        f.addWidget(self.choix)
        self.resume = lib("", "petit", True)
        f.addWidget(self.resume)
        for label, item in (("Exercice", self.palier), ("Variations des actions", self.bruit)):
            f.addWidget(lib(label, "fort"))
            f.addWidget(item)
        f.addLayout(ligne(self.lib_parcours, (self.parcours,1)))
        f.addWidget(separateur())
        f.addWidget(lib("Simulation", "titre"))
        self.vue.ajouter(f)
        f.addStretch()
        self.lancer = bouton("Ouvrir la scène", self.demarrer, "primaire")
        f.addWidget(self.lancer)
        grille.addWidget(cadre, 0, 0)
        droite, contenu = bloc(marge=20, espace=10)
        self.titre = lib("", "titre")
        self.image = Image()
        self.navigation = []
        self.plans = QButtonGroup(parent)
        for i, n in enumerate((1,2,3,4,5,7)):
            b = bouton(f"F{n}", lambda j=i: self.vue.camera.setCurrentIndex(j), "choix")
            b.setCheckable(True)
            self.plans.addButton(b, n)
            b.setToolTip("Tous les étages" if n==7 else CAMERAS[i])
            self.navigation.append(b)
        self.exemple = lib("Aperçu Unity", "petit")
        contenu.addLayout(ligne(self.titre, None, self.exemple))
        contenu.addWidget(self.image, 1)
        contenu.addLayout(ligne(*[(b, 1) for b in self.navigation], espace=6))
        self.legende = lib("", "petit", True)
        contenu.addWidget(self.legende)
        contenu.addWidget(separateur())
        for exemple in (self.demo, self.double, self.sol):
            exemple.setStyleSheet("padding-left: 7px; padding-right: 7px;")
        contenu.addLayout(ligne((self.demo, 1), (self.double, 1), (self.sol, 1), espace=6))
        contenu.addWidget(lib("Pendant la prise", "nom"))
        for touche, effet in (("H", "Masquer toute l’interface et garder la cible"),
                               ("I    /    G", "Détail des points ou courbes du groupe"),
                               ("←   →", "Suivre l’arène précédente ou suivante"),
                               ("V    /    Espace", "Changer la vitesse ou figer l’observation"),
                               ("F10", "Fermer le lecteur")):
            t = lib(touche, "accent")
            t.setMinimumWidth(101)
            contenu.addLayout(ligne(t, (lib(effet, "petit", True), 1)))
        grille.addWidget(droite, 0, 1)
        grille.setColumnStretch(0, 2)
        grille.setColumnStretch(1, 3)
        v.addLayout(grille, 1)
        self.choix.currentIndexChanged.connect(self.changer_modele)
        self.parcours.currentIndexChanged.connect(self.infos)
        self.palier.currentIndexChanged.connect(self.infos)
        self.vue.camera.currentIndexChanged.connect(self.apercu)
        self.parent.tenue.currentIndexChanged.connect(self.apercu)
        self.vue.arenes.currentIndexChanged.connect(self.infos)
        self.apercu()

    def apercu(self):
        plan = self.vue.camera.currentIndex()
        self.navigation[-1].setVisible(self.vue.camera.findData(7)>=0)
        nombre = self.vue.arenes.currentData()
        etages = len(repartition(nombre))
        exercice = self.palier.currentData()
        modele = self.choix.currentData() or {}
        libre = exercice==LIBRE or (exercice==-1 and modele.get("regles")==LIBRE)
        self.image.charger(self.vue.camera.currentData(), etages, libre, self.parent.tenue.currentData())
        taille_exemple = etages*PAR_ETAGE
        self.exemple.setText(f"Exemple à {taille_exemple} agents" if plan==5 and nombre!=taille_exemple else "Aperçu Unity")
        if libre and self.vue.camera.currentData() in (3,4):
            self.exemple.setText("Exemple au sol")
        for i, b in enumerate(self.navigation):
            b.setChecked(i == plan)
        self.titre.setText("Tous les étages" if plan==5 else CAMERAS[plan])
        self.legende.setText((
            "T alterne entre plan oblique et vue verticale. La molette ajuste le zoom.",
            "P arrête ou relance le mouvement depuis le centre. La molette permet de resserrer le cadre.",
            "Suis les genoux et les pieds à hauteur des jambes. F6 règle le flou d’arrière-plan.",
            "Suis le bassin de trois quarts. Utilise la molette pour resserrer le plan.",
            "Clic droit pour orienter, ZQSD pour se déplacer, E et C pour monter ou descendre. Maj accélère.",
            "Clique sur un étage pour l’ouvrir. ↑ et ↓ changent d’étage. F7 affiche à nouveau la mosaïque."
        )[plan])

    def changer_modele(self):
        # En quittant une démonstration, retrouver les règles et les tirages du modèle.
        self.palier.setCurrentIndex(self.palier.findData(-1))
        self.parcours.setCurrentIndex(self.parcours.findData(0))
        self.infos()

    def infos(self):
        m = self.choix.currentData()
        self.choix.setToolTip(self.choix.currentText())
        palier = self.palier.currentData()
        fixe = palier in (2,LIBRE) or (palier==-1 and bool(m) and m["etape"]==2)
        for w in (self.parcours,self.lib_parcours):
            w.setVisible(fixe)
        prise = (m or {}).get("prise")
        if prise=="ChuteExpress":
            self.resume.setText("Premiers appuis · 1 024 chutes sur les 1 024 derniers épisodes, en moyenne après 0,46 s." if palier in (-1, 0)
                                else "Essai historique rejoué avec un exercice différent.")
        elif prise=="Libre32" and fixe and self.parcours.currentData():
            arene = (self.parcours.currentData()-1) % self.vue.arenes.currentData()+1
            autre = "Cibles variées" if palier in (-1, LIBRE) else "Déplacement libre"
            self.resume.setText(f"Arène {arene}, premier essai. Change seulement l’exercice en « {autre} » pour comparer.")
        elif prise in ("DepartLibre", "Decouverte", "ApresTrois", "Libre32"):
            self.resume.setText(f"Relecture · {fmt(m['decisions'],0)} décisions. Aucun apprentissage pendant la prise.")
        elif prise=="AuSol":
            if fixe and self.parcours.currentData()==18 and self.vue.arenes.currentData()==16:
                autre = "Cibles variées" if palier==LIBRE else "Déplacement libre"
                self.resume.setText(f"Premier essai de l’arène 2. Pour comparer le même départ, choisis « {autre} ».")
            else:
                self.resume.setText("Modèle de marche figé. Clique sur Après la chute pour retrouver la prise au ralenti.")
        elif m and m.get("demonstration"):
            if m.get("prise")=="DeuxPas":
                self.resume.setText("Prise choisie en arène 1, épisode 6. Deux pas avec variation forte, chute sans variation.")
            else:
                self.resume.setText("Essai isolé en lecture seule. Départs reproductibles, un pas appris et des chutes.")
        elif m:
            exercice = "Déplacement libre" if m.get("regles")==LIBRE else PALIERS[m["etape"]]
            self.resume.setText(f"{exercice}   ·   {fmt(m['decisions'],0)} décisions   ·   {mises_a_jour(m['maj'])}")

        self.apercu()

    def catalogue(self):
        modeles = list(self.parent.modeles)
        for prise, bouton_prise in (("PremierPas", self.demo), ("DeuxPas", self.double), ("AuSol", self.sol),
                                    ("ChuteExpress", self.chute), ("DepartLibre", None), ("Decouverte", None),
                                    ("ApresTrois", None), ("Libre32", self.parcours32)):
            acteur = RACINE / "Apercus" / "NSI" / (prise + ".sylve")
            fiche = charger(acteur.with_suffix(".json"))
            present = bool(fiche and acteur.is_file())
            if present:
                modeles.append({**fiche, "modele": str(acteur), "demonstration": True, "prise": prise, "chemin": ""})
            if bouton_prise is not None:
                bouton_prise.setVisible(present)
        self.etapes.setVisible(all(any(m.get("prise")==self.etapes.itemData(i) for m in modeles)
                                   for i in range(1, self.etapes.count())))
        self.parent.remplir_modele(self.choix, modeles)
        self.index_demo = {m["prise"]: i for i, m in enumerate(modeles) if m.get("prise")}
        self.infos()

    def accelerer(self, indice):
        prise = self.etapes.itemData(indice)
        self.etapes.setCurrentIndex(0)
        if prise:
            self.charger_demo(prise, rapide=True)

    def charger_demo(self, prise="PremierPas", rapide=False):
        # Le catalogue est déjà actualisé lorsque le volet est ouvert. Inutile
        # de recréer les centaines de lignes pour changer de prise.
        if not hasattr(self, "index_demo"):
            self.catalogue()
        i = self.index_demo.get(prise, -1)
        if i<0:
            return
        self.choix.setCurrentIndex(i)
        if rapide:
            self.preparer_parcours(0)
            self.vue.ihm.setChecked(False)
            self.vue.vitesse.setCurrentIndex(self.vue.vitesse.findData(5))
            self.vue.camera.setCurrentIndex(self.vue.camera.findData(1))
            self.infos()
            return
        if prise in ("AuSol", "Libre32"):
            self.preparer_parcours(self.choix.itemData(i)["parcoursFixe"])
            if prise=="Libre32":
                self.palier.setCurrentIndex(self.palier.findData(2))
            self.infos()
            return
        self.vue.arenes.setCurrentIndex(self.vue.arenes.findData(16))
        self.vue.vitesse.setCurrentIndex(self.vue.vitesse.findData(1))
        self.vue.camera.setCurrentIndex(self.vue.camera.findData(4))
        self.bruit.setCurrentIndex(self.bruit.findData(self.choix.itemData(i).get("variation",0.)))
        self.palier.setCurrentIndex(self.palier.findData(1))
        self.parcours.setCurrentIndex(self.parcours.findData(0))
        self.vue.ihm.setChecked(False)
        self.vue.graph.setChecked(False)
        if prise=="ChuteExpress":
            self.vue.vitesse.setCurrentIndex(self.vue.vitesse.findData(.25))
            self.palier.setCurrentIndex(self.palier.findData(-1))
        self.infos()

    def preparer_parcours(self, numero):
        self.vue.arenes.setCurrentIndex(self.vue.arenes.findData(16))
        self.vue.vitesse.setCurrentIndex(self.vue.vitesse.findData(.25))
        self.vue.camera.setCurrentIndex(self.vue.camera.findData(4))
        self.bruit.setCurrentIndex(self.bruit.findData(0.))
        self.palier.setCurrentIndex(self.palier.findData(LIBRE))
        self.parcours.setCurrentIndex(self.parcours.findData(numero))
        self.vue.ihm.setChecked(True)
        self.vue.graph.setChecked(False)

    def demarrer(self):
        try:
            opt = dict(**self.vue.valeurs(), exploration=self.bruit.currentData())
            palier = self.palier.currentData()
            if not self.parcours.isHidden() and self.parcours.currentData():
                opt["parcoursFixe"] = self.parcours.currentData()
            d = preparer_observation(self.choix.currentData(), opt, None if palier < 0 else palier)
            self.parent.lancer("observer", d)
        except Exception as exc:
            self.parent.erreur(exc)


class Comparaison:
    MESURES = (("taux_reussite", "Taux de réussite", "%", 1), ("progression_m", "Distance gagnée", "m", 3),
               ("progression_pct", "Part de la distance gagnée", "%", 1),
               ("chutes_pct", "Épisodes terminés par une chute", "%", 1),
               ("chutes_minute", "Chutes par minute simulée", "/ min", 2),
               ("pas", "Pas validés par épisode", "pas", 2),
               ("sorties", "Sorties de cercle", "sur 48", 0))
    MESURES_LIBRES = (MESURES[0], MESURES[1], ("arrivee_s", "Temps d’arrivée si réussite", "s", 2),
                      ("approche_ms", "Vitesse nette d’approche", "m/s", 3),
                      ("corps_s", "Contact au sol hors pieds", "s", 2),
                      ("avance_sol_m", "Avancée pendant ce contact", "m", 3), MESURES[-1])

    def __init__(self, parent):
        self.parent = parent
        self.a, self.b = combo(), combo()
        self.archive = combo()
        self.archive.setMinimumWidth(227)
        self.zone, v = page("Comparaison", "Les deux modèles passent les mêmes 48 essais, sans mise à jour des poids.")
        champs, h = bloc(marge=19, espace=12)
        h.addLayout(ligne(lib("A", "accent"), (self.a, 1), lib("B", "accent"), (self.b, 1)))
        self.lancer = bouton("Comparer les modèles", self.demarrer, "primaire")
        self.epreuve = combo([("Automatique", -1), ("Marche", 0), ("Déplacement libre", LIBRE)])
        self.epreuve.setMinimumWidth(190)
        self.conditions = lib("", "petit", True)
        h.addLayout(ligne(lib("Épreuve", "fort"), self.epreuve, (self.conditions, 1), self.lancer))
        self.progression = QProgressBar()
        self.progression.setRange(0, 96)
        self.progression.setTextVisible(False)
        self.progression.hide()
        h.addWidget(self.progression)
        v.addWidget(champs)
        table, f = bloc(marge=20, espace=12)
        self.fichiers = bouton("Ouvrir les données", self.ouvrir, "petit")
        f.addLayout(ligne(lib("Résultats enregistrés", "titre"), None, self.archive, self.fichiers))
        self.resume = lib("", "petit", True)
        f.addWidget(self.resume)
        g = QGridLayout()
        g.setSpacing(8)
        self.valeurs = {}
        self.libelles = []
        for j, t in enumerate(("Mesure commune", "Modèle A", "Modèle B", "Écart B − A")):
            g.addWidget(lib(t, "fort"), 0, j)
            g.setColumnStretch(j, 2 if not j else 1)
        for i, (k, titre, _, _) in enumerate(self.MESURES):
            g.addWidget(separateur(), i*2+1, 0, 1, 4)
            self.libelles.append(lib(titre, "doux", True))
            g.addWidget(self.libelles[-1], i*2+2, 0)
            for j in range(3):
                w = lib("—", "nom" if j<2 else "petit")
                g.addWidget(w, i*2+2, j+1)
                self.valeurs[k, j] = w
            g.setRowMinimumHeight(i*2+2, 26)
        f.addLayout(g, 1)
        self.choix_sol, actions = bloc("feuille", 0, 8, False)
        actions.addWidget(lib("Plus grande avancée au sol", "fort", True), 1)
        self.revoir = {}
        self.prises = {}
        for cle in ("a","b"):
            b = bouton("", lambda modele=cle: self.revoir_depart(modele), "second")
            self.revoir[cle] = b
            actions.addWidget(b)
        self.choix_sol.hide()
        f.addWidget(self.choix_sol)
        self.explication = lib("", "petit", True)
        f.addWidget(self.explication)
        v.addWidget(table, 1)
        self.archive.currentIndexChanged.connect(self.montrer)
        self.a.currentIndexChanged.connect(self.verifier)
        self.b.currentIndexChanged.connect(self.verifier)
        self.epreuve.currentIndexChanged.connect(self.verifier)
        self.actif = False

    def ouvrir(self):
        if self.archive.currentData():
            self.parent.ouvrir(Path(self.archive.currentData()).parent)

    def catalogue(self):
        self.parent.remplir_modele(self.a, self.parent.modeles)
        self.parent.remplir_modele(self.b, self.parent.modeles)
        if self.a.currentIndex() == self.b.currentIndex() and len(self.parent.modeles) > 1:
            self.b.setCurrentIndex(1)
        self.verifier()
        self.historique()

    def historique(self, nouveau=None):
        choix = str(nouveau / "resultats.json") if nouveau else self.archive.currentData()
        self.archive.blockSignals(True)
        self.archive.clear()
        for f in sorted(COMPARAISONS.glob("*/resultats.json"), reverse=True):
            info = charger(f)
            if info:
                self.archive.addItem(horodatage(info["depart"]["cree"], secondes=True), str(f))
        i = self.archive.findData(choix)
        if i >= 0:
            self.archive.setCurrentIndex(i)
        self.archive.setPlaceholderText("Aucune évaluation")
        if self.archive.count() and self.archive.currentIndex()<0:
            self.archive.setCurrentIndex(0)
        self.archive.blockSignals(False)
        self.montrer()

    def en_libre(self):
        if self.epreuve.currentData()==-1:
            return any((choix.currentData() or {}).get("regles")==LIBRE for choix in (self.a,self.b))
        return self.epreuve.currentData()==LIBRE

    def verifier(self):
        self.conditions.setText("Déplacement libre pour les deux. Sol autorisé, 12 s par cible."
                                if self.en_libre() else "Marche pour les deux. Arrêt à la chute, 12 s par cible.")
        m, n = self.a.currentData(), self.b.currentData()
        ok = bool(m and n and m["modele"] != n["modele"])
        self.lancer.setEnabled(ok and not self.actif)
        self.lancer.setToolTip("Choisis deux sauvegardes distinctes." if not ok else "")

    def revoir_depart(self, cle):
        if self.actif or cle not in self.prises:
            return
        modele, repere = self.prises[cle]
        self.parent.page(2)
        p = self.parent.projection
        choix = p.choix
        i = next((i for i in range(choix.count()) if choix.itemData(i)["modele"]==modele), -1)
        if i<0 or not Path(modele).is_file():
            self.parent.page(3)
            self.parent.erreur("La sauvegarde de cette comparaison est introuvable. Les mesures restent disponibles.")
            return
        choix.setCurrentIndex(i)
        p.preparer_parcours(repere["parcours"])

    def montrer(self):
        self.prises.clear()
        self.choix_sol.hide()
        f = self.archive.currentData()
        self.fichiers.setEnabled(bool(f))
        if not f:
            self.resume.setText("Sélectionne deux versions du modèle pour lancer une comparaison.")
            return
        info = charger(f)
        if not info:
            return
        a, b = info["a"], info["b"]
        def legende(c):
            m = info["depart"][c]
            return f"{c.upper()}   {m['nom']}  ·  {fmt(m['decisions'], 0)} décisions"
        libre = info["depart"].get("regles")==LIBRE
        titre = "Déplacement libre" if libre else "Marche"
        self.resume.setText(titre+"     •     "+legende("a")+"       /       "+legende("b"))
        if libre:
            for cle, bouton_prise in self.revoir.items():
                repere = info[cle].get("prise_sol")
                bouton_prise.setVisible(bool(repere))
                if repere:
                    self.prises[cle] = info["depart"][cle]["modele"], repere
                    bouton_prise.setText(f"Voir {cle.upper()}  ·  n° {repere['parcours']}  ·  +{fmt(repere['avance_m'])} m")
                    bouton_prise.setToolTip(f"{fmt(repere['contact_s'])} s de contact. Préparer ce départ au ralenti en Observation. Le mouvement peut varier.")
            self.choix_sol.setVisible(bool(self.prises))
            self.choix_sol.setDisabled(self.actif)
        self.explication.setText("Temps d’arrivée sur les réussites. Une chute ou une glissade peut faire avancer. Le mouvement peut varier en relecture."
                                 if libre else "La distance gagnée inclut les chutes. Les scores dépendent des coefficients et restent exclus.")
        for j, (k, titre_ligne, unite, dec) in enumerate(self.MESURES_LIBRES if libre else self.MESURES):
            self.libelles[j].setText(titre_ligne)
            cle = self.MESURES[j][0]
            ecart = None if a[k] is None or b[k] is None else b[k]-a[k]
            for i, valeur in enumerate((a[k], b[k], ecart)):
                if valeur is None:
                    self.valeurs[cle,i].setText("—")
                    continue
                suffixe = "pts de %" if i == 2 and unite == "%" else "" if i == 2 and k=="sorties" else unite
                self.valeurs[cle, i].setText(("+" if i==2 and valeur>0 else "")+fmt(valeur, dec)+" "+suffixe)

    def demarrer(self):
        try:
            dossier = preparer_comparaison(self.a.currentData(), self.b.currentData(), self.en_libre())
            self.progression.setValue(0)
            self.progression.show()
            self.parent.lancer("comparer", dossier)
        except Exception as exc:
            self.parent.erreur(exc)
