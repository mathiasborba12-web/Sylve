"""Construit le moteur d'exécution Windows x64 de Sylve, sans le profil de travail."""
import csv
import hashlib
import json
import os
import re
import sys
import zipfile
from pathlib import Path
from importlib import metadata


def empreinte(p):
    h = hashlib.sha256()
    with Path(p).open("rb") as f:
        for b in iter(lambda: f.read(1024*1024), b""):
            h.update(b)
    return h.hexdigest()


def selectionner(r):
    parts=r.parts
    if any(n.lower() in ("__pycache__",".git",".svn","test","tests","testing_data","examples",".pytest_cache") for n in parts):
        return False
    if r.suffix.lower() in (".lib",".pdb",".pyc",".pyo",".o",".obj",".a",".ipynb",".tmp",".bat",".cmd",".ps1",".h",".hpp",".cuh",".exp",".ilk",".log"):
        return False
    if len(parts)==1:
        return r.name in ("python.exe","pythonw.exe","LICENSE_PYTHON.txt") or r.suffix.lower()==".dll"
    path=r.as_posix()
    if parts[0]=="DLLs":
        return r.suffix.lower() in (".pyd",".dll") and not r.name.startswith(("_tkinter","_test"))
    if path.startswith("Library/bin/"):
        return r.suffix.lower()==".dll" and r.name not in ("tcl86t.dll","tk86t.dll")
    if parts[0]!="Lib":
        return False
    if parts[1]!="site-packages":
        return parts[1] not in ("ensurepip","idlelib","tkinter","turtledemo","venv","lib2to3","pydoc_data") and not r.name.endswith("._pth")
    if len(parts)<3:
        return False
    pkg=parts[2]
    low=pkg.lower()
    if low.endswith(".dist-info"):
        name=re.sub(r'-[0-9].*$','',low).replace("-","_")
        return name in FOURNIS and r.name not in ("direct_url.json","RECORD","REQUESTED","INSTALLER")
    if pkg=="PySide6":
        if len(parts)==4:
            return (r.name in ("Qt6Core.dll","Qt6Gui.dll","Qt6Widgets.dll","Qt6Svg.dll","Qt6Network.dll","Qt6OpenGL.dll",
                      "QtCore.pyd","QtWidgets.pyd","QtGui.pyd","QtSvg.pyd","pyside6.abi3.dll","qt.conf","QtNetwork.pyd")
                    or r.suffix in (".py",".txt",".json"))
        return (parts[3] in ("support","licenses","LICENSES") or
                (parts[3]=="plugins" and r.name in ("qwindows.dll","qmodernwindowsstyle.dll","qwindowsvistastyle.dll","qminimal.dll","qoffscreen.dll","qsvg.dll","qico.dll","qjpeg.dll","qsvgicon.dll")))
    if pkg in ("torch","functorch","torchgen"):
        return parts[3] not in ("include","share","bin","test","tools") and r.suffix.lower() not in (".pyi",".cpp",".c",".cmake",".cmake.in")
    if pkg=="numpy" and "include" in parts:
        return False
    if pkg=="shiboken6" and "include" in parts:
        return False
    if pkg in MODULES:
        return r.suffix.lower() not in (".pyi", ".cpp",".c",".cc",".cmake",".pth") and r.name!="direct_url.json"
    return False


FOURNIS = set("torch numpy sympy mpmath networkx filelock fsspec jinja2 markupsafe typing_extensions cloudpickle pillow gym gym_notices pyyaml pettingzoo mlagents_envs grpcio six protobuf packaging pyside6_essentials shiboken6 setuptools".split())
MODULES = set("numpy sympy mpmath networkx filelock fsspec jinja2 markupsafe typing_extensions.py cloudpickle PIL gym gym_notices yaml _yaml pettingzoo mlagents_envs grpc six.py google packaging shiboken6 setuptools pkg_resources _distutils_hack".split())


def ecrire(z, nom, contenu, inventaire):
    info=zipfile.ZipInfo(nom,(2026,12,28,0,0,0))
    info.compress_type=zipfile.ZIP_DEFLATED
    info.external_attr=0o644<<16
    z.writestr(info,contenu,compresslevel=5)
    inventaire.append((nom,len(contenu),hashlib.sha256(contenu).hexdigest()))


def creer(env, dest):
    if sys.version_info[:3]!=(3,10,12) or sys.platform!="win32":
        raise RuntimeError("Utiliser le Python 3.10.12 x64 du projet.")
    assert Path(sys.executable).parent.resolve()==env.resolve()
    dest.mkdir(parents=True,exist_ok=True)
    inventaire=[]
    versions={}
    for n in sorted(FOURNIS):
        d=metadata.distribution(n)
        versions[d.metadata["Name"]]=d.version
    archives=dest/"Moteur.zip"
    origine=str(env.parent).replace("/","\\")
    prive=[str(Path.home()).encode("utf-8").lower(),str(Path.home()).replace("\\","/").encode("utf-8").lower()]
    collisions=[]
    with zipfile.ZipFile(archives.with_suffix(".nouveau"),"w") as z:
        for f in sorted(env.rglob("*")):
            r=f.relative_to(env)
            if not f.is_file() or not selectionner(r):
                continue
            assert f.resolve().is_relative_to(env)
            b=f.read_bytes()
            if any(v in b.lower() for v in prive) and not f.suffix.lower() in (".exe",".pyd",".dll"):
                collisions.append(str(r))
            ecrire(z,".env/"+r.as_posix(),b,inventaire)
        ecrire(z,".env/python310._pth",b".\r\nDLLs\r\nLib\r\nLib\\site-packages\r\n..\\Entrainement\r\nimport site\r\n",inventaire)
        ecrire(z,"Licences/Versions-execution.json",(json.dumps({"Python":"3.10.12",**versions},indent=2)+"\n").encode(),inventaire)
    if collisions:
        raise RuntimeError("Vérifier ces chemins avant publication "+str(collisions[:8]))
    os.replace(archives.with_suffix(".nouveau"),archives)
    meta=dict(octets=archives.stat().st_size,installe=sum(x[1] for x in inventaire),sha256=empreinte(archives),fichiers=inventaire)
    (dest/"Moteur.json").write_text(json.dumps(meta,ensure_ascii=False),encoding="utf-8")
    print("Moteur",len(inventaire),"fichiers,",meta["installe"],"octets,",meta["octets"],"compressés.",flush=True)
    print("Chemin interne le plus long",max(map(lambda x:len(x[0]),inventaire)))


if __name__=="__main__":
    creer(Path(sys.prefix).resolve(),Path(sys.argv[1]).resolve())