"""Vérifier la leçon et le rendu sur disque sans lancer de mise à jour des poids."""
from pathlib import Path
import sys, tempfile, hashlib, csv, subprocess, time, os, re
from unittest.mock import patch
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/"Entrainement"))
from PySide6.QtCore import Qt
from lanceur import application, Fenetre
from commun import charger, publier, ecrire, arguments_unity, APPLI, COURSE, LIBRE, REGLES
from reperes import points_arrivee, diagnostic_libre
import commun

def observer(d,fige=False):
    args=[str(APPLI),*arguments_unity(d,1280,720),"-batchmode","-job-worker-count","2"]
    if fige:args.append("--planche")
    p=subprocess.Popen(args,cwd=APPLI.parent,env=dict(os.environ,SYLVE_TENUE="serie"),
                       creationflags=getattr(subprocess,"CREATE_NO_WINDOW",0))
    essai=None
    try:
        until=time.monotonic()+80
        while p.poll() is None and time.monotonic()<until:
            if not fige and (d/"episodes.csv").is_file():
                with (d/"episodes.csv").open("r",encoding="utf-8-sig",newline="") as f:
                    essai=next((x for x in csv.DictReader(f) if x.get("arene")=="16" and x.get("episode")=="1" and x.get("progression_au_sol_m")), None)
                if essai:break
            time.sleep(.15)
    finally:
        if p.poll() is None:
            ecrire(d/"STOP","Fin du contrôle")
            p.wait(30)
    assert p.returncode==0,(d/"Unity.log").read_text(encoding="utf-8-sig",errors="replace")[-1500:]
    if (d/"Tournage.txt").is_file():
        rapport=(d/"Tournage.txt").read_text(encoding="utf-8-sig")
        assert "liasses au centre des cibles" in rapport and "ECHEC " not in rapport
    if fige:
        data=(d/"Tournage.txt").read_text(encoding="utf-8-sig")
        tirages=list(map(int,re.search(r"Distribution • ([0-9,-]+)",data)[1].split(",")))
        assert len(tirages)==64 and all(n in range(4) for n in tirages)
        print("64 agents, tirage indépendant", [tirages.count(i) for i in range(4)])
        for k in set(tirages):assert (d/("Portrait-"+str(k)+".png")).stat().st_size>5000
        assert (d/"Costumes.png").stat().st_size>8000
    else:
        assert essai
    return essai

def main():
    app=application()
    w=Fenetre()
    w.setAttribute(Qt.WA_DontShowOnScreen)
    w.timer.stop()
    w.resize(1350,845)
    w.show()
    w.page(2)
    app.processEvents()
    w.erreur=lambda e: (_ for _ in ()).throw(AssertionError(str(e)))
    p=w.projection
    for temps,cibles,n in [(.10,(15.70,14.40),4),(.40,(14.80,12.60),3)]:
        poids=dict(COURSE,temps=temps)
        assert tuple(round(points_arrivee(t,poids),2) for t in (3,6))==cibles
        assert diagnostic_libre(poids)[1]==n
    print("Scores à 3 et 6 secondes validés")
    for j in range(w.tenue.count()):
        w.tenue.setCurrentIndex(j)
        assert p.image.apparence==w.tenue.currentData() and not p.image.source.isNull()
    w.tenue.setCurrentIndex(0)
    with tempfile.TemporaryDirectory(prefix="sylve-nsi-") as tmp, patch.object(commun,"SESSIONS",Path(tmp)),patch.object(w,"lancer") as lancer:
        p.chute.click()
        p.lancer.click()
        vieux=charger(lancer.call_args.args[1]/"session.json")
        assert vieux["regles"]==2 and vieux["etape"]==0 and vieux["poids"]["temps"]==1.54 and vieux["vitesse"]==.25
        for i,compte in enumerate([0,688128,2998272,14546560],1):
            p.etapes.activated.emit(i)
            assert p.choix.currentData()["decisions"]==compte
            assert p.vue.camera.currentData()==1 and p.vue.vitesse.currentData()==5
        p.parcours32.click()
        bilan=[]
        for exercice in (2,LIBRE):
            if exercice==LIBRE:p.palier.setCurrentIndex(p.palier.findData(exercice))
            p.lancer.click()
            assert lancer.call_args.args[0]=="observer"
            d=lancer.call_args.args[1]
            opt=charger(d/"session.json")
            assert opt["regles"]==(REGLES if exercice==2 else LIBRE)
            assert opt["etape"]==2 and opt["parcoursFixe"]==32 and opt["arenes"]==16 and opt["exploration"]==0 and opt["graine"]==1507
            assert opt["camera"]==4 and opt["vitesse"]==.25
            opt.update(vitesse=1)
            publier(d/"session.json",opt)
            if exercice==2:
                fichier=Path(opt["modele"])
                sha=hashlib.sha256(fichier.read_bytes()).digest()
            else:assert Path(opt["modele"])==fichier
            bilan.append(observer(d))
        a,b=bilan
        assert a["issue"]=="Chute" and b["issue"]=="Reussite"
        assert int(b['pas'])==0 and float(b['progression_au_sol_m'])>4.0
        assert all(a[k]==b[k] for k in ("arene","x0","z0","cap_deg","xc","zc","distance_depart_m"))
        print("Même départ n° 32",a["issue"],a["duree_s"],b["issue"],b["duree_s"],b["pas"],b["progression_au_sol_m"])
        if w.tenue.currentData()=="serie":
            p.vue.arenes.setCurrentIndex(p.vue.arenes.findData(64))
            p.lancer.click()
            d=lancer.call_args.args[1]
            opt=charger(d/'session.json')
            opt.update(diagnostic=True,horsEcran=True,vitesse=1,parcoursFixe=1)
            publier(d/"session.json",opt)
            observer(d,True)
        assert hashlib.sha256(fichier.read_bytes()).digest()==sha
    w.close()
    print("Aucun apprentissage. Aucune sauvegarde de réseau modifiée.")

if __name__=="__main__":main()
