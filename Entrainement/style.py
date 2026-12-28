"""Présentation du lanceur français, dessinée localement avec Qt."""
from datetime import datetime
from PySide6.QtCore import Qt, QRectF, QPointF, QSize
from PySide6.QtGui import (QColor, QFont, QIcon, QPainter, QPainterPath, QPen, QPixmap, QLinearGradient)
from PySide6.QtWidgets import (QWidget, QFrame, QHBoxLayout, QVBoxLayout, QLabel, QPushButton,
                               QComboBox, QScrollArea, QSizePolicy)

VERT, PIN, ENCRE, SOURD, AMBRE = "#126f58", "#143a30", "#182f29", "#62736b", "#bb5a28"
PAPIER = "#f4f6f1"
STYLE = r"""
* {font-family:"Segoe UI";font-size:14px;color:#182f29;outline:0;}
QMainWindow,QDialog,QWidget#page,QWidget#feuille,QScrollArea,QStackedWidget {background:#f4f6f1;border:none;}
QScrollArea>QWidget>QWidget {background:#f4f6f1;}
QFrame#rail {background:#12362f;border:0;}
QComboBox#tenue {background:#e5f3e7;color:#143a30;border:1px solid #8cc4a5;font-size:13px;font-weight:600;min-height:17px;}
QFrame#carte,QFrame#graphique {background:#ffffff;border:1px solid #dfe6dc;border-radius:16px;}
QFrame#barre {background:#fff;border:0;border-top:1px solid #dce5dc;}
QFrame#separateur {background:#e5ebe3;border:none;}
QFrame#nuance {background:#e8f2e9;border-radius:11px;}
QFrame#actif {background:#1e4a3e;border:1px solid #366055;border-radius:12px;}
QLabel {background:transparent;border:none;}
QLabel#marque {font-family:'Segoe UI Semibold';font-size:30px;color:#f5faef;}
QLabel#surTitre {font-size:11px;letter-spacing:1.55px;font-weight:600;color:#94c2b1;}
QLabel#entete {font-family:'Segoe UI Semibold';font-size:31px;letter-spacing:-.7px;}
QLabel#titre {font-family:'Segoe UI Semibold';font-size:19px;}
QLabel#petit {font-size:13px;color:#61756d;}
QLabel#doux {font-size:14px;color:#65756d;}
QLabel#fort {font-weight:600;font-size:14px;}
QLabel#nom {font-family:'Segoe UI Semibold';font-size:15px;}
QLabel#positif,QLabel#negatif {font-size:11px;letter-spacing:.95px;font-weight:700;color:#207a5e;}
QLabel#negatif {color:#b05528;}
QLabel#railDoux {font-size:13px;color:#acc9be;}
QLabel#railBlanc {font-family:'Segoe UI Semibold';font-size:15px;color:#f6faf1;}
QLabel#accent {font-size:13px;font-weight:600;color:#146850;}
QLabel#pavillon {font-size:12px;font-weight:600;color:#1b7155;background:#e4f3e8;border-radius:11px;padding:4px 11px;}
QLabel#attention {font-size:13px;color:#994922;}
QPushButton {background:#fff;font-weight:600;border:1px solid #d6e0d7;border-radius:9px;padding:8px 14px;min-height:18px;}
QPushButton:hover {background:#f0f7f1;border-color:#94b1a1;}
QPushButton:pressed {background:#dcece3;}
QPushButton:focus {border:1px solid #3b8f74;}
QPushButton#nav {font-size:15px;text-align:left;background:transparent;border:0;padding:13px 15px;color:#d0e0d9;border-radius:9px;}
QPushButton#nav:hover {background:#1c463b;}
QPushButton#nav:checked {background:#295648;color:#f5fff0;}
QPushButton#primaire {background:#126f58;color:white;border:1px solid #126f58;padding:11px 16px;font-size:15px;}
QPushButton#primaire:hover {background:#095842;}
QPushButton#primaire:pressed {background:#064a3a;}
QPushButton#second {background:#e8f2e9;border:1px solid #e8f2e9;color:#14684e;}
QPushButton#second:hover {background:#daebdf;}
QPushButton#danger {background:#fee8db;color:#973d21;border:1px solid #f6d5bd;padding:9px 14px;}
QPushButton#danger:hover {background:#ffd6bf;}
QPushButton#petit {font-size:13px;padding:5px 9px;}
QPushButton#bas {font-size:13px;background:transparent;border:0;padding:7px 3px;color:#bee0d0;text-align:left;}
QPushButton#bas:hover {color:#fff;}
QPushButton#icone {padding:2px 6px;border:0;background:#f0f4ee;color:#4f7163;font-weight:600;font-size:14px;}
QPushButton#icone:hover {background:#e1eee4;}
QPushButton#choix {padding:7px 11px;border:1px solid #dce5da;background:#fff;color:#5f7268;font-size:13px;}
QPushButton#choix:checked {border-color:#b8d5c7;background:#e0f0e5;color:#14664e;}
QPushButton:disabled,QPushButton#primaire:disabled,QPushButton#second:disabled {background:#e2e8e1;color:#839189;border-color:#e2e8e1;}
QLineEdit,QComboBox,QSpinBox,QDoubleSpinBox {font-size:14px;min-height:20px;padding:8px 10px;border:1px solid #d3ded5;border-radius:8px;background:#fcfdfb;selection-background-color:#20785c;}
QComboBox {padding-right:26px;}
QComboBox::drop-down {width:23px;border:0;}
QComboBox::down-arrow {image:url(__FLECHE__);width:12px;height:7px;}
QComboBox QAbstractItemView {selection-background-color:#def0e4;selection-color:#195b46;background:#fff;border:1px solid #cfdcd2;padding:4px;outline:0;}
QComboBox QAbstractItemView::item {padding:6px;min-height:20px;}
QLineEdit:focus,QComboBox:focus,QSpinBox:focus,QDoubleSpinBox:focus {border-color:#419876;background:#fff;}
QLineEdit:disabled,QComboBox:disabled,QSpinBox:disabled,QDoubleSpinBox:disabled {background:#f2f4ef;color:#78867d;}
QDoubleSpinBox#chiffre {font-weight:600;min-height:15px;padding:4px 5px;color:#14674d;background:#edf6ef;border:1px solid #dcece0;}
QDoubleSpinBox#cout {font-weight:600;min-height:15px;padding:4px 5px;color:#a34825;background:#fff4ea;border:1px solid #f6e5d7;}
QSlider {min-height:19px;}
QSlider::groove:horizontal {border:0;height:5px;border-radius:2px;background:#e7ece6;}
QSlider::sub-page:horizontal {background:#369474;border-radius:2px;}
QSlider::handle:horizontal {background:white;border:3px solid #237c61;width:11px;margin:-6px 0;border-radius:8px;}
QSlider#cout::sub-page:horizontal {background:#d88b51;}
QSlider#cout::handle:horizontal {border-color:#c9713b;}
QSlider::sub-page:horizontal:disabled,QSlider#cout::sub-page:horizontal:disabled {background:#a2afa5;}
QSlider::handle:horizontal:disabled,QSlider#cout::handle:horizontal:disabled {border-color:#a2afa5;}
QScrollBar:vertical {width:10px;background:transparent;margin:3px 1px;}
QScrollBar::handle:vertical {background:#c9d6cb;border-radius:4px;min-height:32px;}
QScrollBar::add-line:vertical,QScrollBar::sub-line:vertical {height:0;}
QScrollBar::add-page:vertical,QScrollBar::sub-page:vertical {background:transparent;}
QToolTip {color:#fff;background:#1a3b33;padding:5px;border:none;}
QCheckBox {spacing:8px;}
QCheckBox::indicator {width:16px;height:16px;border:1px solid #b9cbbf;border-radius:4px;background:white;}
QCheckBox::indicator:checked {background:#176e56;border-color:#176e56;image:url(__COCHE__);}
QCheckBox::indicator:disabled {background:#e8eee8;border-color:#dbe3db;}
QTextBrowser {border:none;background:#fff;padding:22px;border-radius:12px;font-size:15px;}
QProgressBar {color:#165a46;min-height:6px;max-height:6px;background:#e5e9e4;border-radius:3px;}
QProgressBar::chunk {background:#29936f;border-radius:3px;}
"""


def police(taille, gras=False):
    f = QFont("Segoe UI")
    if gras:
        f.setWeight(QFont.DemiBold)
    f.setPixelSize(taille)
    return f


def logo(taille=84):
    pm = QPixmap(taille, taille)
    pm.fill(Qt.transparent)
    p = QPainter(pm)
    p.setRenderHint(QPainter.Antialiasing)
    p.scale(taille/64., taille/64.)
    p.setPen(Qt.NoPen)
    for signe in (-1, 1):
        p.save()
        p.translate(32, 0)
        p.scale(signe, 1)
        for i, couleur in enumerate(("#78bc7d", "#a2d87d", "#dded96")):
            p.setBrush(QColor(couleur))
            f = QPainterPath(QPointF(0, 49-i*6))
            f.cubicTo(16, 51-i*8, 29-i*5, 37-i*9, 29-i*9, 19-i*8)
            f.cubicTo(14-i*4, 22-i*6, -2, 33-i*11, 0, 49-i*6)
            p.drawPath(f)
        p.restore()
    coeur = QPainterPath(QPointF(32, 60))
    coeur.cubicTo(26, 51, 9, 40, 16, 27)
    coeur.cubicTo(20, 19, 28, 22, 32, 25)
    coeur.cubicTo(37, 22, 44, 19, 48, 27)
    coeur.cubicTo(55, 40, 38, 51, 32, 60)
    p.setPen(QPen(QColor("#ffcf7e"), 2.8))
    p.setBrush(QColor("#103c31"))
    p.drawPath(coeur)
    p.setPen(QPen(QColor("#ffbf59"), 3.2, Qt.SolidLine, Qt.RoundCap))
    p.drawLine(23, 33, 28, 39)
    p.drawLine(41, 33, 36, 39)
    p.setBrush(QColor("#55dfca"))
    p.setPen(Qt.NoPen)
    p.drawEllipse(QPointF(32, 15), 3.3, 5.)
    p.end()
    return pm


def icone(n):
    pm = QPixmap(48, 48)
    pm.fill(Qt.transparent)
    p = QPainter(pm)
    p.setRenderHint(QPainter.Antialiasing)
    p.scale(2, 2)
    p.setPen(QPen(QColor("#b9dfc9"), 1.65, Qt.SolidLine, Qt.RoundCap, Qt.RoundJoin))
    if n == 0:
        p.drawEllipse(QRectF(2.5, 2.5, 19, 19))
        p.drawLine(10, 8, 16, 12); p.drawLine(10, 16, 16, 12); p.drawLine(10, 8, 10, 16)
    elif n == 1:
        p.drawLine(3, 4, 3, 20); p.drawLine(3, 20, 21, 20)
        p.drawLine(6, 14, 11, 9); p.drawLine(11, 9, 15, 13); p.drawLine(15, 13, 21, 5)
    elif n == 2:
        p.drawRoundedRect(QRectF(2, 6, 14, 13), 3, 3)
        p.drawLine(16, 10, 22, 7); p.drawLine(22, 7, 22, 18); p.drawLine(16, 15, 22, 18)
    elif n == 3:
        p.drawRoundedRect(QRectF(3, 3, 7, 18), 1.8, 1.8)
        p.drawRoundedRect(QRectF(14, 3, 7, 18), 1.8, 1.8)
        p.drawLine(5, 16, 8, 16); p.drawLine(16, 11, 19, 11)
    else:
        for i, pos in enumerate((8, 16, 11)):
            y = 5+7*i
            p.drawLine(3, y, pos-3, y); p.drawLine(pos+3, y, 21, y)
            p.drawEllipse(QPointF(pos, y), 2.5, 2.5)
    p.end()
    return QIcon(pm)


def lib(texte, nom="", wrap=False):
    w = QLabel(texte)
    w.setTextFormat(Qt.PlainText)
    w.setObjectName(nom)
    if wrap:
        w.setWordWrap(True)
    return w


def bouton(texte, action=None, nom=""):
    w = QPushButton(texte)
    w.setCursor(Qt.PointingHandCursor)
    w.setObjectName(nom)
    if action:
        w.clicked.connect(lambda: action())
    return w


def combo(items=()):
    w = QComboBox()
    w.setSizePolicy(QSizePolicy.Expanding, QSizePolicy.Fixed)
    w.setMinimumContentsLength(4)
    w.setSizeAdjustPolicy(QComboBox.AdjustToMinimumContentsLengthWithIcon)
    w.setMaxVisibleItems(16)
    w.setCursor(Qt.PointingHandCursor)
    for x in items:
        if isinstance(x, tuple):
            w.addItem(*x)
        else:
            w.addItem(x)
    return w


def bloc(nom="carte", marge=22, espace=10, vertical=True):
    cadre = QFrame()
    cadre.setObjectName(nom)
    boite = (QVBoxLayout if vertical else QHBoxLayout)(cadre)
    boite.setContentsMargins(marge, marge, marge, marge)
    boite.setSpacing(espace)
    return cadre, boite


def ligne(*contenu, espace=10):
    h = QHBoxLayout()
    h.setSpacing(espace)
    h.setContentsMargins(0, 0, 0, 0)
    for item in contenu:
        if item is None:
            h.addStretch(1)
        elif isinstance(item, tuple):
            h.addWidget(*item)
        else:
            h.addWidget(item)
    return h


def separateur():
    t = QFrame()
    t.setObjectName("separateur")
    t.setFixedHeight(1)
    return t


def page(titre, description, droite=None):
    zone = QScrollArea()
    zone.setWidgetResizable(True)
    zone.setHorizontalScrollBarPolicy(Qt.ScrollBarAlwaysOff)
    zone.setFrameShape(QFrame.NoFrame)
    w, v = bloc("feuille", 0, 18)
    v.setContentsMargins(30, 21, 30, 25)
    zone.setWidget(w)
    titres = QVBoxLayout()
    titres.setSpacing(3)
    titres.addWidget(lib(titre, "entete"))
    titres.addWidget(lib(description, "doux", True))
    h = QHBoxLayout()
    h.addLayout(titres, 1)
    if droite:
        h.addWidget(droite, 0, Qt.AlignVCenter)
    v.addLayout(h)
    return zone, v


def fmt(valeur, chiffres=2):
    if valeur is None:
        return "—"
    return f"{valeur:,.{chiffres}f}".replace(",", " ").replace(".", ",")


def horodatage(iso, court=False, secondes=False):
    date = datetime.fromisoformat(iso)
    return date.strftime(("%d/%m" if court else "%d/%m/%Y")+("  ·  %H:%M:%S" if secondes else " %H:%M"))


def mises_a_jour(n):
    return fmt(n, 0)+(" mise à jour" if n==1 else " mises à jour")
