r"""Prépare un installateur Windows autonome à partir du projet et de son Python x64.
    .env\python.exe Distribution\fabriquer.py [--neutre]
"""
from pathlib import Path
import argparse,hashlib,os,zipfile,subprocess,json,shutil,sys,re
from collections import defaultdict
from moteur import ecrire,creer

SRC=Path(__file__).resolve().parent
RACINE=SRC.parent
CSC=Path(os.environ["SystemRoot"])/"Microsoft.NET/Framework64/v4.0.30319/csc.exe"
ICO=RACINE/"Entrainement/Sylve.ico"

def empreinte(p):
    h=hashlib.sha256()
    with p.open("rb") as f:
        for buf in iter(lambda:f.read(1024*1024),b""):h.update(buf)
    return h.hexdigest()

def compile_exe(p,src,ajoute=()):
    commande=[str(CSC),"/nologo","/optimize+","/debug-","/codepage:65001","/platform:x64",
        "/target:winexe","/win32icon:"+str(ICO),"/out:"+str(p),
        "/r:System.Windows.Forms.dll","/r:System.Drawing.dll","/r:System.Core.dll","/r:System.dll",
        "/r:Microsoft.CSharp.dll",*ajoute,*map(str,src)]
    subprocess.run(commande,check=True,creationflags=subprocess.CREATE_NO_WINDOW)

def composants(temp,neutre):
    for p in (RACINE/"Application").rglob("*"):
        if not p.is_file():continue
        rel=p.relative_to(RACINE)
        if p.suffix.lower() in ('.log','.tmp','.pdb','.mdb','.bak','.dmp','.zip') or p.name.lower() in ('desktop.ini','thumbs.db'):continue
        if 'StreamingAssets' in rel.parts:
            if p.name!='Costume.bytes' and (neutre or 'DistributionLocale' not in rel.parts or p.name not in
               ['Portrait0.bytes','Portrait1.bytes','Portrait2.bytes','Portrait3.bytes','CREDITS.md']):continue
        if any(s in ('CrashDumps','Logs','Profiling') or s.endswith('_DoNotShip') for s in rel.parts):continue
        yield p,rel.as_posix()
    for nom in ("apprentissage.py","calcul.py","coche.svg","commun.py","comparaison.py","controle_local.py",
        "demarrage.pyw","fleche.svg","graphiques.py","Initial.pt","lanceur.py","liaison.py","ppo.py",
        "projection.py","reglages.py","reperes.py","reseau.py","style.py","suivi.py","Sylve.ico","turbo.py"):
        yield RACINE/"Entrainement"/nom,"Entrainement/"+nom
    for nom in ["PremierPas","DeuxPas","AuSol","ChuteExpress","DepartLibre","Decouverte","ApresTrois","Libre32"]:
        for ext in (".json",".sylve"):
            n="Apercus/NSI/"+nom+ext
            yield RACINE/n,n
    for nom in ("Squelette.png","Cerveau.png"):
        n="Apercus/NSI/"+nom
        yield RACINE/n,n
    for nom in ("Cibles-aleatoires","Vue2","Vue3","Cible-trois-quarts","Vue5","Vue7","Vue7-2","Vue7-3","Libre-F3","Libre-F4"):
        n="Apercus/Tournage/"+nom+".png"
        yield RACINE/n,n
    for style in (("Neutre",) if neutre else ("Neutre","Costume")):
        for nom in ("F1","F2","F3","F4","F5","F7-2","F7-3","F7-4","Libre-F3","Libre-F4"):
            n="Apercus/"+style+"/"+nom+".jpg"
            yield RACINE/n,n
    for p in (SRC/"Notices").rglob("*"):
        if p.is_file() and p.name.lower() not in ("desktop.ini","thumbs.db"):
            yield p,"Licences/"+p.relative_to(SRC/"Notices").as_posix()
    n="ProjetUnity/Assets/Sylve/Resources/Initial.bytes"
    yield RACINE/n,n
    yield temp/"Sylve NSI.exe","Sylve NSI.exe"
    if not neutre:
        yield RACINE/"Documentation/Visages.md","Documentation/Visages.md"
    yield RACINE/"Lancer.cmd","Lancer.cmd"

def emballer(temp,neutre):
    fichier=temp/"Sylve.zip"
    table=[]
    compile_exe(temp/"Sylve NSI.exe",[SRC/"Lanceur.cs"])
    sources=list(composants(temp,neutre))
    noms=[n for _,n in sources]
    if not neutre:
        assert all('Application/Sylve_Data/StreamingAssets/DistributionLocale/Portrait%d.bytes'%i in noms for i in range(4))
    assert "Application/Sylve_Data/StreamingAssets/Costume.bytes" in noms
    assert len(set(s.lower() for s in noms))==len(noms)
    acc=(SRC/"Accueil.md").read_text(encoding="utf-8")
    # Accueil.md est placé à la racine du paquet sous le nom GUIDE.md.
    acc=acc.replace("](../Documentation/", "](Documentation/").replace("](../Apercus/", "](Apercus/")
    acc=acc.replace("](Notices/NOTICE.md)", "](Licences/NOTICE.md)")
    if neutre:
        acc=re.sub(r"Dans la barre de gauche,.+", "Dans la barre de gauche, choisis **Tête blanche** ou **Sylve végétal**. Le calcul en Turbo ignore les apparences.",acc)
        assert not any('DistributionLocale' in n or '/Costume/' in n for n in noms)
    for lien in re.findall(r"\]\(([^)]+)\)",acc):
        assert lien in noms or lien.startswith("https://"),lien
    prive=[s.encode(enc).lower() for enc in ['utf-8','utf-16le'] for s in [str(Path.home()),Path.home().as_posix()]]
    with zipfile.ZipFile(fichier.with_suffix(".nouveau"),"w") as z:
        for p,nom in sorted(sources,key=lambda x:x[1]):
            if not p.resolve().is_relative_to(RACINE) and not p.resolve().is_relative_to(temp):raise RuntimeError(nom)
            data=p.read_bytes()
            if any(val in data.lower() for val in prive):raise ValueError("Chemin de profil local trouvé dans "+nom)
            if nom.startswith("Apercus/NSI/") and nom.endswith(".json"):
                assert not any(k in json.loads(data.decode('utf-8-sig')) for k in ("chemin","session","origine","dossier"))
            ecrire(z,nom,data,table)
        ecrire(z,"GUIDE.md",acc.encode('utf-8'),table)
        ecrire(z,"installation.sylve-nsi",b"Sylve NSI 1.0\n",table)
    os.replace(fichier.with_suffix(".nouveau"),fichier)
    desc=dict(octets=fichier.stat().st_size,installe=sum(x[1] for x in table),sha256=empreinte(fichier),fichiers=table)
    (temp/"Sylve.json").write_text(json.dumps(desc),encoding='utf-8')
    return desc

def regrouper(temp,sortie,neutre=False):
    a,b=[json.loads((temp/(nom+".json")).read_text(encoding="utf-8")) for nom in ("Moteur","Sylve")]
    for nom,fic in [("Moteur",a),("Sylve",b)]:
        chemin=temp/(nom+".zip")
        assert fic["sha256"]==empreinte(chemin) and fic["octets"]==chemin.stat().st_size
    noms=[nom for nom,n,h in a['fichiers']+b['fichiers']]
    assert len(set(s.lower() for s in noms))==len(noms)
    longueur=max(map(len,noms))
    ident="1.0-"+hashlib.sha256((a['sha256']+b['sha256']).encode('ascii')).hexdigest()[:10]
    total=a["installe"]+b["installe"]
    source=temp/"Paquet.cs"
    source.write_text(f'''internal static class Paquet {{
        internal const string Numero="{ident}";
        internal const string EmpreinteMoteur="{a['sha256']}", EmpreinteJeu="{b['sha256']}";
        internal const long Moteur={a['octets']}L,Jeu={b['octets']}L;
        internal const long TailleMoteur={a['installe']}L,TailleJeu={b['installe']}L,Total={total}L;
        internal const int Chemin={longueur};
    }}''',encoding="utf-8")
    sortie.mkdir(parents=True,exist_ok=True)
    suffixe="-neutre" if neutre else ""
    nom="Sylve-NSI-1.0-Windows-x64"+suffixe
    exe=temp/(nom+".exe")
    # Le fichier .ico d'origine contient déjà le logo PNG en plusieurs résolutions.
    import struct
    raw=ICO.read_bytes()
    entetes=[struct.unpack_from('<BBBBHHII',raw,6+16*i) for i in range(struct.unpack_from('<H',raw,4)[0])]
    dim,_,_,_,_,_,nb,debut=next(t for t in entetes if t[0]==128)
    assert raw[debut:debut+4]==b"\x89PNG"
    (temp/"Sylve.png").write_bytes(raw[debut:debut+nb])
    compile_exe(exe,[SRC/"Installation.cs",source],["/r:System.IO.Compression.dll","/r:System.IO.Compression.FileSystem.dll",
        "/resource:"+str(temp/"Sylve.png")+",Sylve.png","/resource:"+str(temp/"Moteur.zip")+",Moteur.zip","/resource:"+str(temp/"Sylve.zip")+",Sylve.zip"])
    destination=sortie/exe.name
    sha=empreinte(exe)
    taille=exe.stat().st_size
    assert a['octets']+b['octets']<taille<2**31
    shutil.copyfile(exe,destination.with_suffix(".nouveau"))
    os.replace(destination.with_suffix(".nouveau"),destination)
    assert empreinte(destination)==sha
    def famille(n):
        if n.startswith(".env/Lib/site-packages/torch"):return "PyTorch CPU"
        if n.startswith((".env/Lib/site-packages/PySide6",".env/Lib/site-packages/shiboken6")):return "Qt et PySide6"
        if n.startswith(".env/Lib/site-packages/"):return "Autres paquets Python"
        if n.startswith(".env/"):return "Python et bibliothèques natives"
        if 'DistributionLocale/' in n or n.startswith("Apercus/Costume/"):return "Quatre apparences et aperçus associés"
        if 'Application/' in n:return "Simulation Unity et scène"
        if 'Apercus/' in n:return "Démonstrations et autres illustrations"
        if 'Licences/' in n:return "Notices et versions"
        return "Lanceur, guide et modèle initial"
    groupes=defaultdict(lambda:dict(compresse=0,installe=0,fichiers=0))
    compresse=0
    for zn in ['Moteur.zip','Sylve.zip']:
        with zipfile.ZipFile(temp/zn) as z:
            for i in z.infolist():
                g=groupes[famille(i.filename)]
                g["compresse"]+=i.compress_size;g["installe"]+=i.file_size;g["fichiers"]+=1
                compresse+=i.compress_size
            if zn=='Moteur.zip':versions=json.loads(z.read('Licences/Versions-execution.json'))
    assert sum(g['installe'] for g in groupes.values())==total
    detail=dict(version=ident,fichier=destination.name,architecture="Windows x64",telechargement=taille,
                supplement=0,installe=total,sha256=sha,compte=len(noms),programme_et_index=taille-compresse,
                moteur_archive=a['octets'],application_archive=b['octets'],groupes=groupes,versions=versions)
    (sortie/(nom+".sha256")).write_text(sha+"  "+destination.name+"\n",encoding='ascii')
    (sortie/("Contenu"+suffixe+".json")).write_text(json.dumps(detail,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    (sortie/("Inventaire"+suffixe+".tsv")).write_text('Chemin\tOctets\tSHA256\n'+
        ''.join(f"{n}\t{x}\t{h}\n" for n,x,h in sorted(a['fichiers']+b['fichiers'])),encoding='utf-8-sig')
    print(destination.name,taille,"octets à télécharger,",total,"octets installés,",len(noms),"fichiers")
    print("SHA256",sha)
    return detail

if __name__=="__main__":
    p=argparse.ArgumentParser(description="Assembler Sylve pour Windows x64")
    p.add_argument("--neutre",action="store_true",help="Ne pas joindre les quatre portraits")
    p.add_argument("--cache",type=Path,default=RACINE/".cache/Installation")
    p.add_argument("--sortie",type=Path,default=RACINE/"Livraison")
    p.add_argument("--garder-moteur",action="store_true",help="Réutiliser le paquet moteur déjà vérifié")
    args=p.parse_args()
    temp=args.cache.resolve()
    temp.mkdir(exist_ok=True,parents=True)
    if not args.garder_moteur:creer(Path(sys.prefix).resolve(),temp)
    emballer(temp,args.neutre)
    regrouper(temp,args.sortie.resolve(),args.neutre)
