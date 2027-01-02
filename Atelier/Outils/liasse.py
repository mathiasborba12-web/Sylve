"""Construit la liasse fictive de Sylve. Lancer avec le Python de développement.
Le motif est dessiné ici sans police ni illustration externe. Le même maillage
sert à la prévisualisation Unity et au lecteur Windows déjà compilé.
"""
import math
import re
import struct
from pathlib import Path
from PySide6.QtCore import QByteArray
from PySide6.QtGui import QPainter, QImage
from PySide6.QtSvg import QSvgRenderer

racine = Path(__file__).resolve().parents[2]
assets = racine / "ProjetUnity/Assets"
art = assets / "Sylve/Art"
texture = art / "Textures/Liasse.png"
maillage = art / "Maillages/Liasse.asset"
materiau = art / "Matieres/Liasse.mat"
compact = assets / "StreamingAssets/Liasse.bytes"
guid_mesh = "94f6525f9e5541f598d2265f3706a8c3"
guid_tex  = "1fecb4f7bd4f4aa48d53f5bf5f4e3e54"
guid_mat  = "003d5582a0d04ae4b5051b19cb3070ab"
guid_flux = "e788c417c5414596b1171706d61ef0e1"

def atlas():
    # Recto et verso, tranche de papier, ruban du dessus et retour du ruban.
    svg = ['''<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 1024 1024">
<defs>
 <linearGradient id="papier" x1="0%" y1="0%" x2="95%" y2="100%">
  <stop offset="0" stop-color="#ecffbc"/><stop offset="0.58" stop-color="#87e78f"/><stop offset="1" stop-color="#bef498"/>
 </linearGradient>
 <linearGradient id="ruban" x1="0%" y1="0%" x2="100%" y2="0%">
  <stop offset="0" stop-color="#e99219"/><stop offset="0.18" stop-color="#ffd53a"/><stop offset="0.45" stop-color="#ffe787"/><stop offset="0.84" stop-color="#ffbf18"/><stop offset="1" stop-color="#ee901d"/>
 </linearGradient>
</defs>
<rect width="1024" height="1024" fill="#abe0a2"/>
<rect width="1024" height="528" fill="url(#papier)"/>
<rect x="14" y="14" width="996" height="484" rx="14" fill="#113e33"/>
<rect x="26" y="26" width="972" height="460" rx="12" fill="#28915a"/>
<path d="M92 46H932Q932 96 980 104V408Q932 416 932 466H92Q92 416 44 408V104Q92 96 92 46Z"
 fill="url(#papier)" stroke="#d4ffa9" stroke-width="8"/>
<path d="M109 65H915Q922 105 960 117V395Q922 407 915 447H109Q102 407 64 395V117Q102 105 109 65Z"
 fill="none" stroke="#1b854f" stroke-width="5"/>''']
    for i in range(-10,11):
        y = 256+i*18
        svg.append(f'<path d="M76 {y} Q215 {y-24} 318 {y+1} T571 {y} T822 {y-2} Q885 {y-6} 948 {y}" fill="none" stroke="#54b979" stroke-width="2"/>')
    # Grandes marques de valeur lisibles en vue de trois quarts.
    for cx in (244,780):
        svg.append(f'<g transform="translate({cx},256)">')
        for i in range(24):
            svg.append(f'<ellipse rx="159" ry="134" transform="rotate({i*7.5})" fill="none" stroke="#278958" stroke-width="3"/>')
        svg.append('''<circle r="140" fill="#07593f" stroke="#e9ffad" stroke-width="6"/>
<circle r="127" fill="none" stroke="#5dd38c" stroke-width="4"/>
<path d="M0 -103V103" stroke="#edffb3" stroke-width="15"/>
<path d="M45 -52 C12 -90 -64 -68 -48 -25 C-40 1 43 -7 49 30 C57 79 -22 89 -53 49"
 stroke="#efffc0" stroke-linecap="round" fill="none" stroke-width="30"/>
</g>''')
    for x,y in ((35,31),(907,31),(35,434),(907,434)):
        svg.append(f'<g transform="translate({x},{y})"><rect rx="8" width="82" height="47" fill="#0b533f"/><path d="M8 16L17 11V37" fill="none" stroke="#edffb3" stroke-width="6"/>')
        for u in (38,63):
            svg.append(f'<ellipse cx="{u}" cy="24" rx="8" ry="13" fill="none" stroke="#edffb3" stroke-width="6"/>')
        svg.append('</g>')
    # Les strates de papier se prolongent sur tous les chants, même de profil.
    for i,cl in enumerate(("#277355","#c6e8aa","#edffd0","#83ba82","#99ce98","#eef4be",
                            "#6ba378","#ceecab","#c4eaae","#497f5a","#d8f6c2","#e8ffc5",
                            "#84bf90","#cced9e","#a1d694","#538c68","#ecffc7","#8bc599",
                            "#c0db95","#e0ffce","#649b74","#b0df9e","#549c69","#134f36")):
        svg.append(f'<rect y="{544+i*8}" width="1024" height="8" fill="{cl}"/>')
    for x in (20,354,688):
        svg.append(f'<g transform="translate({x},760)"><rect width="316" height="264" fill="url(#ruban)"/>')
        for a,b,col in ((6,14,"#d57412"),(25,11,"#fff1a5"),(281,11,"#fff1a5"),(296,14,"#d57412")):
            svg.append(f'<rect x="{a}" width="{b}" height="264" fill="{col}"/>')
        if x==20:
            svg.append('''<g transform="translate(158,132) scale(1.0,0.33)">
<circle r="105" fill="#eb9010" stroke="#fff1a5" stroke-width="9"/>
<circle r="89" fill="#fcb92c" stroke="#c77916" stroke-width="6"/>
<path d="M0 66C-10 14 -75 28 -65 -32 Q-15 -32 0 30 Q15 -32 65 -32 C75 28 10 14 0 66Z M0 4 Q-34 -32 0 -69 Q34 -32 0 4Z" fill="#fff3a1"/>
</g>''')
        if x==688:
            svg.append('<path d="M0 186L316 132V145L0 199Z" fill="#c77719"/>')
        svg.append('</g>')
    svg.append('</svg>')
    rendu=QSvgRenderer(QByteArray(''.join(svg).encode('utf-8')))
    assert rendu.isValid()
    feuille=QImage(1024,1024,QImage.Format_RGB32)
    feuille.fill(0)
    peintre=QPainter(feuille)
    rendu.render(peintre)
    peintre.end()
    assert feuille.save(str(texture),'PNG')

# Repère de Unity en mètres. L'origine correspond au point visé par la caméra.
def forme():
    points, faces = [], []
    def surface(cols, rows, position, recto, inverse=False):
        x1,y1,x2,y2=recto
        debut=len(points)
        for j in range(rows+1):
            v=j/rows
            for i in range(cols+1):
                u=i/cols
                uv=((x1+u*(x2-x1))/1024,1-(y2+v*(y1-y2))/1024)
                points.append((*position(u,v),*uv))
        for j in range(rows):
            for i in range(cols):
                a=debut+j*(cols+1)+i
                b=a+cols+1
                for tr in ((a,b,b+1),(a,b+1,a+1)):
                    faces.append(tr[::-1] if inverse else tr)
    # Quatre paquets légèrement décalés. La bande comprime le milieu
    # tandis que les coins libres se soulèvent de quelques millimètres.
    recto=(3,3,1021,509)
    tranche=(6,545,1018,734)
    large,prof=.338,.166
    details=[(-.082,-.042,-.015,-.004),(-.042,-.002,.012,.003),
             (-.002,.038,-.007,.001),(.038,.076,.014,-.001),
             (.076,.081,-.009,.003),(.081,.085,.003,0)]
    for i,(bas,haut,angle,dx) in enumerate(details):
        sinus,cosinus=math.sin(angle),math.cos(angle)
        def billet(u,v,h):
            x=(2*u-1)*large
            z=(2*v-1)*prof
            bord=(abs(x)/large)**2
            y=h*(1+.11*bord)+.007*bord + (.011 if i>=4 else .005)*u**4*v**2
            return (x*cosinus+z*sinus+dx,y,z*cosinus-x*sinus)
        # Chaque rangée de papier possède un léger biseau sur sa tranche.
        edge=tranche if i<4 else (6,563,1018,574)
        surface(10,1,lambda u,v:billet(u,0,bas+(haut-bas)*v),edge)
        surface(10,1,lambda u,v:billet(u,1,bas+(haut-bas)*v),edge,True)
        surface(4,1,lambda u,v:billet(1,u,bas+(haut-bas)*v),edge)
        surface(4,1,lambda u,v:billet(0,u,bas+(haut-bas)*v),edge,True)
        surface(10,4,lambda u,v:billet(u,v,haut),recto)
        surface(10,4,lambda u,v:billet(u,v,bas),recto,True)
    # Le bracelet passe sur la face, puis autour des quatre arêtes.
    # Chaque arc a sa propre normale et son propre morceau de la texture.
    def bande(u):return .118*(u-.5)
    chemin=[(-.161,.094),(.161,.094),(.171,.09),(.175,.083),
            (.175,-.082),(.171,-.088),(.16,-.092),(-.16,-.092),
            (-.171,-.088),(-.175,-.082),(-.175,.083),(-.171,.09),(-.161,.094)]
    for i,((z0,h0),(z1,h1)) in enumerate(zip(chemin,chemin[1:])):
        patch=(21,765,334,1019) if i==0 else (690,765,1001,1019) if i==6 else (355,765,668,1019)
        surface(1,1,lambda u,v:(bande(u),h0+(h1-h0)*v,z0+(z1-z0)*v),patch)
    return points,faces

def normales(points,faces):
    def unite(n):
        d=math.sqrt(sum(x*x for x in n))
        assert d>1e-12
        return tuple(x/d for x in n)
    def croix(a,b):
        x,y,z=a
        u,v,w=b
        return (y*w-z*v,z*u-x*w,x*v-y*u)
    vect=[[0.,0.,0.] for p in points]
    for i,j,k in faces:
        a,b,c=points[i],points[j],points[k]
        norm=unite(croix([b[l]-a[l] for l in range(3)],[c[l]-a[l] for l in range(3)]))
        for h in (i,j,k):
            for l in range(3):vect[h][l]+=norm[l]
    for p,no in zip(points,vect):
        n=unite(no)
        t=unite(croix((0,0,1) if abs(n[2])<.95 else (0,1,0),n))
        yield (*p[:3],*n,*t,1.,255,255,255,255,*p[3:])

def produire():
    atlas()
    points,faces=forme()
    assert len(points)<65535
    sommets=list(normales(points,faces))
    indices=b''.join(struct.pack('<3H',*f) for f in faces)
    data=b''.join(struct.pack('<10f4B2f',*p) for p in sommets)
    # Mesh Unity 6 sérialisé avec le même schéma que les anneaux de Sylve.
    modele=(art/'Maillages/Zone objectif.asset').read_text(encoding="utf-8-sig")
    for cle,val in [('m_Name','Liasse'),('indexCount',len(faces)*3),('vertexCount',len(points)),
                  ('m_VertexCount',len(points)),('m_DataSize',len(data)),('m_IndexBuffer',indices.hex()),
                  ('_typelessdata',data.hex()),('m_Center','{x: 0, y: 0, z: 0}'),
                  ('m_Extent','{x: 0.35, y: 0.12, z: 0.18}')]:
        modele,n=re.subn(r'(?m)^( +)'+cle+': .*$',lambda m:m.group(1)+cle+': '+str(val),modele)
        assert n==(2 if cle in ['m_Center','m_Extent'] else 1)
    maillage.write_text(modele,encoding='utf-8',newline='\n')
    mat=(art/'Matieres/Ivoire.mat').read_text(encoding='utf-8-sig').replace('m_Name: Ivoire','m_Name: Liasse')
    mat=re.sub(r'(- _MainTex:\n +m_Texture: ).*',lambda m:m[1]+'{fileID: 2800000, guid: '+guid_tex+', type: 3}',mat)
    mat=re.sub(r'- _Color: .*','- _Color: {r: 1, g: 1, b: 1, a: 1}',mat)
    mat=re.sub(r'- _Glossiness: .*','- _Glossiness: 0.12',mat)
    materiau.write_text(mat,encoding='utf-8',newline='\n')
    for p,exemple,guid in ((texture,art/'Textures/Peau_Teinte.png',guid_tex),
                         (materiau,art/'Matieres/Ivoire.mat',guid_mat),
                         (maillage,art/'Maillages/Zone objectif.asset',guid_mesh),
                         (compact,assets/'StreamingAssets/Costume.bytes',guid_flux)):
        desc=Path(str(exemple)+'.meta').read_text(encoding='utf-8-sig')
        desc=re.sub('guid: [0-9a-f]{32}','guid: '+guid,desc,count=1)
        if p==texture:desc=desc.replace('wrapU: 0','wrapU: 1').replace('wrapV: 0','wrapV: 1')
        Path(str(p)+'.meta').write_text(desc,encoding='utf-8',newline='\n')
    # Le lecteur précompilé sait aussi remplacer le visuel de son ancienne
    # scène avec cette ressource autonome, sans dépendance de modélisation.
    png=texture.read_bytes()
    with compact.open('wb') as f:
        f.write(struct.pack('<8siii',b'SYLBANK1',len(points),len(faces),len(png)))
        f.write(png)
        for p in sommets:f.write(struct.pack('<8f',*p[:6],*p[-2:]))
        f.write(indices)
    print(f"Liasse · {len(points)} sommets · {len(faces)} triangles · {compact.stat().st_size} octets")
if __name__=='__main__':produire()
