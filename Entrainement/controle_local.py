"""Vérification locale du paquet, sans session d’apprentissage ni connexion distante."""
import sys
import json
import traceback
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from commun import SESSIONS, RACINE, INSTALLE

def verifier():
    import torch, numpy, grpc
    import apprentissage, liaison, turbo, comparaison, calcul, ppo
    from PySide6.QtCore import Qt
    from lanceur import application, Fenetre
    from reseau import ouvrir, configurer, INITIAL
    from reperes import points_arrivee
    from commun import COURSE, LIBRE, APPLI, VIERGE
    assert APPLI.is_file() and VIERGE.is_file() and INITIAL.is_file()
    assert liaison.lecteur_entrainement().samefile(APPLI)
    assert abs(points_arrivee(3,COURSE)-15.70)<1e-6
    assert abs(points_arrivee(6,COURSE)-14.40)<1e-6
    app=application()
    w=Fenetre()
    w.setAttribute(Qt.WA_DontShowOnScreen)
    w.timer.stop()
    w.resize(1350,845)
    w.show()
    w.page(2)
    app.processEvents()
    p=w.projection
    p.chute.click()
    assert p.choix.currentData()["prise"]=="ChuteExpress"
    p.parcours32.click()
    assert p.palier.currentData()==2 and p.parcours.currentData()==32 and p.bruit.currentData()==0
    p.palier.setCurrentIndex(p.palier.findData(LIBRE))
    assert p.parcours.currentData()==32 and not p.image.source.isNull()
    for i in range(1,5):
        p.etapes.activated.emit(i)
        assert p.vue.vitesse.currentData()==5 and p.vue.camera.currentData()==1
    w.experience.preparer_libre()
    tenues=[w.tenue.itemData(i) for i in range(w.tenue.count())]
    for i in range(5):
        w.page(i)
        app.processEvents()
        assert w.pile.currentWidget().horizontalScrollBar().maximum()==0
    w.close()
    # La création d'Adam vérifie les modules optionnels chargés tardivement
    # par PyTorch. Ne jamais appeler step, backward ou lancer un apprentissage.
    configurer()
    modele, optim, etat=ouvrir()
    assert etat["decisions"]==0 and optim is not None
    with torch.no_grad():
        y=modele.acteur(torch.zeros((16,138)))
        assert y.shape==(16,30) and torch.isfinite(y).all()
    return dict(ok=True,python=sys.version.split()[0],torch=torch.__version__,numpy=numpy.__version__,
                grpc=grpc.__version__,tenues=tenues,installe=INSTALLE,interface=app.platformName())

if __name__=="__main__":
    SESSIONS.mkdir(parents=True,exist_ok=True)
    try:
        reponse=verifier()
    except Exception:
        reponse=dict(ok=False,erreur=traceback.format_exc())
    (SESSIONS/"controle-installation.json").write_text(json.dumps(reponse,indent=2,ensure_ascii=False),encoding="utf-8")
    print(reponse)
    raise SystemExit(0 if reponse["ok"] else 1)
