"""Créer une copie de sources propre dans un dossier vide, sans pousser sur GitHub."""
from pathlib import Path
import json,re,hashlib,struct,sys,os
from fabriquer import composants, RACINE, SRC
from zipfile import ZipFile,ZIP_DEFLATED

def portable_fbx(data):
    """Les chemins absolus du logiciel 3D ne font pas partie du maillage.
    Garder les tailles de champs du FBX binaire et les offsets de tous les
    nœuds. Le dossier Art est le seul concerné. Unity associe les .mat par GUID.
    """
    patch=bytearray(data)
    for m in re.finditer(rb'(?i)[a-z]:[\\/]users[\\/]',data):
        i=m.start()
        n=struct.unpack_from("<I",data,i-4)[0]
        if data[i-5:i-4]!=b"S" or n>1000:raise ValueError("Élément FBX inattendu")
        chemin=data[i:i+n].replace(b"/",b"\\")
        nom=chemin.split(b"\\")[-1]
        fin=b"Textures\\"+nom
        if not (RACINE/"ProjetUnity/Assets/Sylve/Art/Textures"/nom.decode("utf-8")).is_file():
            if not (RACINE/"Atelier/Textures"/nom.decode("utf-8")).is_file():
                raise ValueError("Texture absente")
            fin=b"..\\..\\..\\..\\Atelier\\Textures\\"+nom
        if (n-len(fin))%2:fin=b"..\\Art\\"+fin
        debut=b".\\"*((n-len(fin))//2)
        assert len(debut+fin)==n
        patch[i:i+n]=debut+fin
    assert len(data)==len(patch)
    return bytes(patch)

def exporter(cible,accueil):
    cible=cible.resolve()
    if cible.exists() and any(cible.iterdir()):raise FileExistsError("Choisir un nouveau répertoire d'export.")
    cible.mkdir(exist_ok=True,parents=True)
    total=0
    def ajouter(nom,contenu):
        nonlocal total
        p=cible/nom
        if not p.resolve().is_relative_to(cible):raise ValueError(nom)
        if p.exists():raise FileExistsError(nom)
        if len(contenu)>=100*1024*1024:raise ValueError("Fichier à déplacer vers Releases "+nom)
        if re.search(rb"(?i)([a-z]:[\\/]users[\\/]|-----BEGIN (RSA |OPENSSH |EC )?PRIVATE KEY-----)",contenu):
            raise ValueError("Vérifier la confidentialité de "+nom)
        if str(Path.home()).lower().encode('utf-16le') in contenu.lower():raise ValueError(nom)
        p.parent.mkdir(parents=True,exist_ok=True)
        p.write_bytes(contenu);total+=len(contenu)
    for dossier in ["ProjetUnity/Assets","ProjetUnity/Packages","ProjetUnity/ProjectSettings","Distribution"]:
        for f in sorted((RACINE/dossier).rglob("*")):
            if not f.is_file() or "__pycache__" in f.parts or f.suffix.lower() in [".pyc",".log",".tmp",".bak"]:continue
            if f.name.lower() in ["desktop.ini","thumbs.db"]:continue
            assert not f.is_symlink() and f.resolve().is_relative_to(RACINE)
            nom=f.relative_to(RACINE).as_posix()
            data=f.read_bytes()
            if nom.endswith("Art/Sylve.fbx"):data=portable_fbx(data)
            ajouter(nom,data)
    for nom in ["Atelier/Outils/liasse.py","Atelier/Textures/Peau_Rugosite.png","Atelier/Textures/Couronne_Rugosite.png",
                "Entrainement/requirements.txt","Entrainement/versions.txt","Tests/Passation.py","Tests/Deplacement.py",
                "Ouvrir Unity.cmd","Recompiler.cmd"]:
        ajouter(nom,(RACINE/nom).read_bytes())
    for p,nom in composants(cible,False):
        if nom.startswith("Entrainement/") or nom.startswith("Apercus/") or nom in ["Lancer.cmd","Documentation/Visages.md"]:
            ajouter(nom,p.read_bytes())
    g=(SRC/"Accueil.md").read_text(encoding="utf-8").replace("Licences/NOTICE.md","Distribution/Notices/NOTICE.md")
    ajouter("GUIDE.md",g.encode("utf-8"))
    ajouter("README.md",accueil.read_bytes())
    git=(RACINE/".gitignore").read_text(encoding="utf-8-sig")
    git+="\nLivraison/\nPassation-NSI/\n*.mp4\n*.zip\n*.glb\n*.blend\n*.exe\n*.sylve.tmp\n*.key\n*.pem\n.env\n"
    ajouter(".gitignore",git.encode("utf-8"))
    ajouter(".gitattributes",b"* text=auto\n*.sylve binary\n*.bytes binary\n*.fbx binary\n*.pt binary\n*.ico binary\n*.cmd text eol=crlf\n")
    print("Sources",len([f for f in cible.rglob('*') if f.is_file()]),"fichiers",total,"octets")
    for f in cible.rglob("*.md"):
        # Accueil.md est installé sous le nom GUIDE.md à la racine.
        # Ses liens sont validés par fabriquer.emballer dans le paquet.
        if 'Notices' in f.parts or f==cible/"Distribution/Accueil.md":continue
        for url in re.findall(r"\]\(([^)]+)\)",f.read_text(encoding="utf-8-sig")):
            if url.startswith(('https://','http://','#')):continue
            assert (f.parent/url).exists(),(f,url)
    return cible

if __name__=="__main__":
    if len(sys.argv)!=3:raise SystemExit("depot.py répertoire-vide page-README.md")
    exporter(Path(sys.argv[1]),Path(sys.argv[2]))
