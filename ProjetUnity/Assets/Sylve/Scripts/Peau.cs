using System;
using System.IO;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Sylve
{
    // Dans la mosaïque, une créature mesure à peine une dizaine de pixels.
    // Regrouper les sommets proches, en respectant les zones d'UV et l'os
    // dominant. Le squelette, ses poids et les textures viennent du même FBX.
    public sealed class MaillagesAeriens : IDisposable
    {
        readonly Dictionary<Mesh,Mesh> copies=new Dictionary<Mesh,Mesh>();
        public Mesh Obtenir(Mesh source)
        {
            if(copies.TryGetValue(source,out var copie))return copie;
            var positions=source.vertices;
            var normales=source.normals;
            var uv=source.uv;
            var tangentes=source.tangents;
            var poids=source.boneWeights;
            var cellules=new Dictionary<(Vector3Int,int,int,int),int>();
            var sommets=new List<int>();
            var indices=new int[positions.Length];
            for(int i=0;i<positions.Length;i++)
            {
                var cle=(Vector3Int.RoundToInt(positions[i]*25),poids[i].boneIndex0,
                         Mathf.FloorToInt(uv[i].x*16),Mathf.FloorToInt(uv[i].y*8));
                if(!cellules.TryGetValue(cle,out int n))
                {
                    n=sommets.Count;
                    cellules.Add(cle,n);
                    sommets.Add(i);
                }
                indices[i]=n;
            }
            int[] faces=source.triangles;
            var triangles=new List<int>();
            for(int i=0;i<faces.Length;i+=3)
            {
                int a=indices[faces[i]],b=indices[faces[i+1]],c=indices[faces[i+2]];
                if(a==b||b==c||a==c)continue;
                triangles.Add(a);triangles.Add(b);triangles.Add(c);
            }
            copie=new Mesh {name=source.name+" • vue aérienne"};
            copie.SetVertices(sommets.ConvertAll(i=>positions[i]));
            copie.SetNormals(sommets.ConvertAll(i=>normales[i]));
            copie.SetUVs(0,sommets.ConvertAll(i=>uv[i]));
            if(tangentes.Length==positions.Length)copie.SetTangents(sommets.ConvertAll(i=>tangentes[i]));
            copie.bindposes=source.bindposes;
            copie.boneWeights=sommets.ConvertAll(i=>poids[i]).ToArray();
            copie.SetTriangles(triangles,0);
            copie.bounds=source.bounds;
            copies.Add(source,copie);
            return copie;
        }
        public void Dispose()
        {
            foreach(var m in copies.Values)Object.Destroy(m);
            copies.Clear();
        }
    }

    // Adaptation de l'armature FBX. Les pivots PhysX et Blender viennent du même tableau
    // en mètres. Seuls les os graphiques reçoivent ces rotations et les clés correctives.
    public sealed class Peau
    {
        public readonly GameObject objet;
        readonly Transform[] os;
        readonly Quaternion[] alignement;
        readonly List<(int indice,int membre,float gain)> corrections=new List<(int,int,float)>();
        readonly SkinnedMeshRenderer peauDetail,masqueDetail;
        SkinnedMeshRenderer peauSurvol,masqueSurvol;
        public SkinnedMeshRenderer epiderme=>lointain?peauSurvol:peauDetail;
        public SkinnedMeshRenderer masque=>lointain?masqueSurvol:masqueDetail;
        bool lointain;
        readonly Transform[] taches=new Transform[3];
        public readonly Dictionary<string,int> index=new Dictionary<string,int>();
        public Transform Pivot(string nom)=>os[index[nom]];
        // La peau et le rig sont inchangés. Cette coque remplace le rendu de
        // la couronne après import. Aucun transform ni volume physique ajouté.
        static Mesh coqueBlanche;
        static Material porcelaine;
        static Mesh moule;
        static void TeteBlanche(SkinnedMeshRenderer rendu,Material ivoire)
        {
            var reference=rendu.sharedMesh;
            if(!coqueBlanche || moule!=reference)
            {
                int tete=Array.FindIndex(rendu.bones,t=>t && t.name=="Tete");
                if(tete<0)throw new InvalidOperationException("Ancrage de la tête absent.");
                var espace=rendu.worldToLocalMatrix;
                // Une seule pièce, lisse et sans traits. Diamètre de la boîte
                // de collision d'origine conservé. Même profil dans Blender.
                const int N=56,M=32;
                var points=new List<Vector3>();
                var faces=new List<int>();
                var coords=new List<Vector2>();
                var influence=new List<BoneWeight>();
                var blanc=new BoneWeight{boneIndex0=tete,weight0=1f};
                void Ajouter(int i,int j)
                {
                    float t=(float)j/M, phi=(t-.5f)*Mathf.PI;
                    float h=Mathf.Sin(phi),r=Mathf.Cos(phi);
                    float a=2*Mathf.PI*i/N;
                    float menton=Mathf.SmoothStep(0,1,Mathf.Clamp01((h+1)/1.20f));
                    var v=new Vector3(.116f*r*(.77f+.23f*menton)*Mathf.Sin(a),
                        1.533f+.148f*h,.009f-.009f*h+.123f*r*(.85f+.15f*menton)*Mathf.Cos(a));
                    points.Add(espace.MultiplyPoint3x4(v));
                    coords.Add(new Vector2(.5f+v.x/.26f,t));
                    influence.Add(blanc);
                }
                Ajouter(0,0);
                for(int j=1;j<M;j++)for(int i=0;i<N;i++)Ajouter(i,j);
                Ajouter(0,M);
                int Index(int i,int j)=>j==0?0:j==M?points.Count-1:1+N*(j-1)+i%N;
                void Face(int a,int b,int c)
                {
                    if(a==b||b==c||c==a)return;
                    faces.Add(a);faces.Add(b);faces.Add(c);
                }
                for(int j=0;j<M;j++)for(int i=0;i<N;i++)
                {
                    int a=Index(i,j),b=Index(i+1,j),c=Index(i+1,j+1),d=Index(i,j+1);
                    Face(a,b,c);Face(a,c,d);
                }
                coqueBlanche=new Mesh{name="Sylve • porcelaine blanche"};
                coqueBlanche.SetVertices(points);
                coqueBlanche.SetUVs(0,coords);
                coqueBlanche.SetTriangles(faces,0);
                coqueBlanche.bindposes=reference.bindposes;
                coqueBlanche.boneWeights=influence.ToArray();
                coqueBlanche.RecalculateNormals();
                coqueBlanche.RecalculateBounds();
                moule=reference;
            }
            if(!porcelaine)
            {
                porcelaine=new Material(ivoire){name="Porcelaine mate",color=new Color(.97f,.975f,.985f,1)};
                porcelaine.mainTexture=null;
                porcelaine.SetFloat("_Metallic",0);
                porcelaine.SetFloat("_Glossiness",.27f);
                porcelaine.SetFloat("_GlossyReflections",0);
            }
            rendu.sharedMesh=coqueBlanche;
            rendu.sharedMaterial=porcelaine;
        }
        // Cache partagé entre toutes les arènes. Les deux rendus réutilisent
        // l'armature et les matrices de liaison du FBX. Aucune donnée PhysX ici.
        static Mesh habit, patron;
        static Color32[] palette;
        static readonly Material[] tenues=new Material[5];
        static readonly Mesh[] visages=new Mesh[4];
        static readonly Material[] traits=new Material[4];
        static readonly Color32[] carnations=new Color32[4];
        static readonly string local=Path.Combine(Application.streamingAssetsPath,"DistributionLocale");
        static bool? disponible;
        public readonly int portrait=-1;
        static string Fichier(int i)=>Path.Combine(local,"Portrait"+i+".bytes");
        static bool PossedeSerie()
        {
            if(disponible.HasValue)return disponible.Value;
            bool ok=true;
            for(int i=0;i<4;i++)ok&=File.Exists(Fichier(i));
            disponible=ok;
            return ok;
        }
        // Un octet indépendant pour chaque agent. Les deux bits de poids
        // faible codent quatre cas de même probabilité. Aucun effet sur les
        // tirages des cibles, le bruit des moteurs ou le générateur Unity.
        internal static int Tirage()=>Guid.NewGuid().ToByteArray()[0]&3;
        static Vector3 Point(BinaryReader b)=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        static Color32 Teinte(BinaryReader b)=>new Color32(b.ReadByte(),b.ReadByte(),b.ReadByte(),255);
        static void LireEntete(BinaryReader b,string signature,out int n,out int f)
        {
            if(System.Text.Encoding.ASCII.GetString(b.ReadBytes(8))!=signature)
                throw new InvalidDataException("Version de tenue inconnue.");
            n=b.ReadInt32(); f=b.ReadInt32();
            if(n<3||n>65534||f<1||f>150000)throw new InvalidDataException("Maillage invalide.");
        }
        static int[] Triangles(BinaryReader b,int n,int f)
        {
            var indices=new int[f*3];
            for(int i=0;i<indices.Length;i++)
            {
                int k=b.ReadInt32();
                if(k<0||k>=n)throw new InvalidDataException("Triangle hors du maillage.");
                indices[i]=k;
            }
            return indices;
        }
        static Material Tissu(Material ivoire,Texture2D t,string nom,float brillant)
        {
            var m=new Material(ivoire){name=nom,color=Color.white,mainTexture=t};
            m.mainTextureScale=Vector2.one;
            m.mainTextureOffset=Vector2.zero;
            m.SetFloat("_Metallic",0);
            m.SetFloat("_Glossiness",brillant);
            m.SetFloat("_GlossyReflections",0);
            return m;
        }
        static void Tailler(SkinnedMeshRenderer rendu)
        {
            var reference=rendu.sharedMesh;
            var espace=rendu.worldToLocalMatrix;
            using var b=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"Costume.bytes")));
            LireEntete(b,"SYLCOST1",out int n,out int f);
            palette=new Color32[16];
            for(int i=0;i<16;i++)palette[i]=Teinte(b);
            var positions=new Vector3[n];var uv=new Vector2[n];var influence=new BoneWeight[n];
            var plans=Anatomie.Lire().segments;
            var bones=rendu.bones;
            var conversion=Array.ConvertAll(plans,s=>Array.FindIndex(bones,t=>t && t.name==s.nom));
            for(int i=0;i<n;i++)
            {
                positions[i]=espace.MultiplyPoint3x4(Point(b));
                uv[i]=new Vector2((b.ReadByte()+.5f)/16,.5f);
                int a=conversion[b.ReadByte()],c=conversion[b.ReadByte()];
                float v=b.ReadSingle();
                if(a<0||c<0||!(v>=0&&v<=1))throw new InvalidDataException("Influences du costume incohérentes.");
                influence[i]=v<.5f ? new BoneWeight{boneIndex0=a,weight0=1-v,boneIndex1=c,weight1=v}
                                   : new BoneWeight{boneIndex0=c,weight0=v,boneIndex1=a,weight1=1-v};
            }
            var m=new Mesh{name="Sylve • costume"};
            m.vertices=positions;
            m.uv=uv;
            m.triangles=Triangles(b,n,f);
            m.bindposes=reference.bindposes;
            m.boneWeights=influence;
            m.RecalculateNormals();
            m.RecalculateBounds();
            // Mêmes corrections de volume que sur la peau, appliquées aux
            // sommets du tissu selon les influences du genou, du coude, etc.
            foreach(string cote in new[]{"G","D"})
                foreach(string nom in new[]{"Genou","Coude","Hanche","Epaule"})
                {
                    int nb=b.ReadInt32();
                    if(nb<1||nb>n)throw new InvalidDataException("Correction de volume invalide.");
                    var deltas=new Vector3[n];
                    for(int i=0;i<nb;i++)
                        deltas[b.ReadInt32()]=espace.MultiplyVector(new Vector3(0,b.ReadSingle(),b.ReadSingle()));
                    m.AddBlendShapeFrame(nom+cote,100,deltas,null,null);
                }
            patron=reference;
            habit=m;
        }
        static void Habiller(SkinnedMeshRenderer rendu,Material ivoire,int i)
        {
            if(!habit||patron!=rendu.sharedMesh)Tailler(rendu);
            if(!tenues[i+1])
            {
                var t=new Texture2D(16,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                var tons=(Color32[])palette.Clone();
                if(i>=0)
                {
                    var carnation=carnations[i];
                    tons[6]=carnation;
                    tons[14]=new Color32((byte)(carnation.r*.64f),(byte)(carnation.g*.62f),(byte)(carnation.b*.60f),255);
                }
                t.SetPixels32(tons);
                t.Apply(false,true);
                tenues[i+1]=Tissu(ivoire,t,"Drap bleu nuit",.23f);
            }
            rendu.sharedMesh=habit;
            rendu.sharedMaterial=tenues[i+1];
        }
        static void LirePortrait(SkinnedMeshRenderer rendu,Material ivoire,int i)
        {
            using var b=new BinaryReader(File.OpenRead(Fichier(i)));
            LireEntete(b,"SYLHEAD1",out int n,out int f);
            int k=b.ReadInt32();
            if(k<1||k>3)throw new InvalidDataException("Matières du portrait invalides.");
            carnations[i]=Teinte(b);
            var images=new Texture2D[k];
            for(int j=0;j<k;j++)
            {
                int taille=b.ReadInt32();
                if(taille<16||taille>24000000)throw new InvalidDataException("Taille de texture invalide.");
                images[j]=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!images[j].LoadImage(b.ReadBytes(taille)))throw new InvalidDataException("Texture du portrait illisible.");
            }
            var atlas=new Texture2D(2,2,TextureFormat.RGBA32,true){name="Portrait "+i,wrapMode=TextureWrapMode.Clamp,anisoLevel=4,filterMode=FilterMode.Trilinear};
            var cases=atlas.PackTextures(images,4,2048,false);
            foreach(var image in images) Object.Destroy(image);
            if(cases==null||cases.Length!=k)throw new InvalidDataException("Atlas du portrait illisible.");
            atlas.Apply(true,true);
            int tete=Array.FindIndex(rendu.bones,t=>t && t.name=="Tete");
            if(tete<0)throw new InvalidDataException("Ancrage de la tête absent.");
            var espace=rendu.worldToLocalMatrix;
            var influence=new BoneWeight[n];
            var v=new Vector3[n];var nm=new Vector3[n];var uv=new Vector2[n];
            for(int j=0;j<n;j++)
            {
                v[j]=espace.MultiplyPoint3x4(Point(b));
                nm[j]=espace.MultiplyVector(Point(b)).normalized;
                float u=b.ReadSingle(),w=b.ReadSingle();
                var rect=cases[b.ReadByte()];
                uv[j]=new Vector2(rect.x+rect.width*u,rect.y+rect.height*w);
                influence[j]=new BoneWeight{boneIndex0=tete,weight0=1f};
            }
            var m=new Mesh{name="Sylve • portrait "+i};
            m.vertices=v;m.uv=uv;m.normals=nm;
            m.triangles=Triangles(b,n,f);
            m.bindposes=rendu.sharedMesh.bindposes;
            m.boneWeights=influence;
            m.RecalculateBounds();
            visages[i]=m;
            traits[i]=Tissu(ivoire,atlas,"Portrait "+i,.19f);
        }
        static void Coiffer(SkinnedMeshRenderer rendu,Material ivoire,int i)
        {
            if(!visages[i])LirePortrait(rendu,ivoire,i);
            rendu.sharedMesh=visages[i];
            rendu.sharedMaterial=traits[i];
        }
        public Peau(RessourcesSylve r, Transform parent)
        {
            objet=Object.Instantiate(r.modele);
            objet.name="Sylve";
            var anim=objet.GetComponent<Animator>();
            if(anim) anim.enabled=false;
            foreach(var sk in objet.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(sk.name=="Epiderme") {peauDetail=sk;sk.sharedMaterial=r.peau;}
                else {masqueDetail=sk; sk.sharedMaterial=r.couronne;}
                sk.shadowCastingMode=ShadowCastingMode.On;
                sk.receiveShadows=true;
                sk.updateWhenOffscreen=true;
                sk.quality=SkinQuality.Bone4;
                sk.skinnedMotionVectors=false;
                sk.localBounds=new Bounds(new Vector3(0,0,0),Vector3.one*6);
            }
            if(!epiderme || !masque) throw new InvalidOperationException("Import du personnage incomplet.");
            var plans=Anatomie.Lire().segments;
            os=new Transform[plans.Length];
            alignement=new Quaternion[os.Length];
            var ts=objet.GetComponentsInChildren<Transform>(true);
            for(int i=0;i<plans.Length;i++)
            {
                var s=plans[i];
                var t=Array.Find(ts,u=>u.name==s.nom);
                if(!t || Vector3.Distance(t.position,s.p)>.001f)
                    throw new InvalidOperationException("Vérifier l'ancre du FBX "+s.nom);
                index[s.nom]=i; os[i]=t; alignement[i]=t.rotation;
            }
            string style=Environment.GetEnvironmentVariable("SYLVE_TENUE");
            if(style!="plante" && File.Exists(Path.Combine(Application.streamingAssetsPath,"Costume.bytes")))
            {
                try
                {
                    if(style!="blanc" && PossedeSerie())
                    {
                        portrait=Tirage();
                        Coiffer(masqueDetail,r.ivoire,portrait);
                    }
                    else TeteBlanche(masqueDetail,r.ivoire);
                    Habiller(peauDetail,r.ivoire,portrait);
                }
                catch(Exception e)
                {
                    // En cas de modèle local inexploitable, garder la séance jouable.
                    Debug.LogWarning("Tenue de tournage indisponible • "+e);
                    portrait=-1;
                    TeteBlanche(masqueDetail,r.ivoire);
                    if(habit)Habiller(peauDetail,r.ivoire,-1);
                }
            }
            for(int j=0;j<epiderme.sharedMesh.blendShapeCount;j++)
            {
                string nom=epiderme.sharedMesh.GetBlendShapeName(j);
                string cle=nom.Replace("Genou","Tibia").Replace("Coude","AvantBras").Replace("Hanche","Cuisse").Replace("Epaule","Bras");
                if(index.TryGetValue(cle,out int n))correctifs(j,n,nom);
            }
            void correctifs(int j,int n,string nom)
            {
                float seuil=nom.StartsWith("Hanche")?85f:nom.StartsWith("Epaule")?78f:100f;
                corrections.Add((j,n,seuil));
            }
            objet.transform.SetParent(parent,false);
            for(int i=0;i<3;i++)
            {
                var o=new GameObject("Contact "+(i+1));
                o.transform.SetParent(objet.transform,false);
                o.AddComponent<MeshFilter>().sharedMesh=r.tache;
                var m=o.AddComponent<MeshRenderer>();m.sharedMaterial=r.ombre;
                m.shadowCastingMode=ShadowCastingMode.Off;m.receiveShadows=false;
                taches[i]=o.transform;
            }
        }
        void Ombres()
        {
            for(int i=0;i<2;i++)
            {
                var p=Pivot(i==0?"PiedG":"PiedD");
                var v=p.position+Rotation(i==0?"PiedG":"PiedD")*new Vector3(0,-.107f,.06f);
                float valeur=Mathf.Clamp01(1-v.y*3.1f);
                var ombre=taches[i];
                ombre.position=new Vector3(v.x,.0021f,v.z);
                ombre.rotation=Quaternion.Euler(0,Rotation(i==0?"PiedG":"PiedD").eulerAngles.y,0);
                ombre.localScale=new Vector3(.17f,1,.28f)*valeur;
            }
            Vector3 b=Pivot("Bassin").position;
            taches[2].position=new Vector3(b.x,.002f,b.z);
            taches[2].localScale=new Vector3(.47f,1,.32f);
        }
        Quaternion Rotation(string nom)
        {
            int i=index[nom];
            return os[i].rotation*Quaternion.Inverse(alignement[i]);
        }
        // Chaque rendu conserve son propre tampon de sommets, même si on
        // passe du gros plan à la mosaïque deux images de suite.
        static SkinnedMeshRenderer PourSurvol(SkinnedMeshRenderer source,MaillagesAeriens maillages)
        {
            var o=new GameObject("Survol"){layer=source.gameObject.layer};
            o.transform.SetParent(source.transform,false);
            var r=o.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh=maillages.Obtenir(source.sharedMesh);
            r.sharedMaterial=source.sharedMaterial;
            r.bones=source.bones;
            r.rootBone=source.rootBone;
            r.quality=SkinQuality.Bone4;
            r.localBounds=new Bounds(Vector3.zero,Vector3.one*16);
            r.skinnedMotionVectors=false;
            r.updateWhenOffscreen=true;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            return r;
        }
        public void Suivre(Corps c,MaillagesAeriens survol=null)
        {
            if(lointain!=(survol!=null))
            {
                if(!peauSurvol)
                {
                    peauSurvol=PourSurvol(peauDetail,survol);
                    masqueSurvol=PourSurvol(masqueDetail,survol);
                }
                lointain=survol!=null;
                peauDetail.enabled=masqueDetail.enabled=!lointain;
                peauSurvol.enabled=masqueSurvol.enabled=lointain;
            }
            os[0].position=c.Position;
            for(int i=0;i<os.Length;i++) os[i].rotation=c.membres[i].T.rotation*alignement[i];
            if(!lointain)foreach(var x in corrections)
            {
                var m=c.membres[x.membre];
                float f=Mathf.Clamp01(Quaternion.Angle(Quaternion.identity,m.T.localRotation)/x.gain);
                epiderme.SetBlendShapeWeight(x.indice,100*f*f);
            }
            Ombres();
        }

        // Épreuve statique de déformation pour l'éditeur et le diagnostic hors écran.
        // Cette pose n'est utilisée par aucun agent.
        public void PoserPourControle(Vector3 sol,Quaternion cap,float flexion)
        {
            var plans=Anatomie.Lire().segments;
            var rotations=new Quaternion[plans.Length];
            os[0].position=sol+cap*plans[0].p;
            for(int i=0;i<plans.Length;i++)
            {
                string nom=plans[i].nom;
                Quaternion rel=Quaternion.identity;
                float angle=nom.StartsWith("Cuisse")?-53:nom.StartsWith("Tibia")?83:nom.StartsWith("Pied")?-30:
                    nom=="Lombaires"?18:nom=="Thorax"?8:nom=="Tete"?-19:
                    nom.StartsWith("Bras")?-45:nom.StartsWith("AvantBras")?-36:nom.StartsWith("Main")?7:0;
                rel=Quaternion.Euler(angle*flexion,0,0);
                rotations[i]=(i==0?cap:rotations[index[plans[i].parent]])*rel;
                os[i].rotation=rotations[i]*alignement[i];
            }
            os[0].position+=sol+cap*plans[index["PiedG"]].p-Pivot("PiedG").position;
            foreach(var x in corrections)
            {
                int i=x.membre;
                float f=Mathf.Clamp01(Quaternion.Angle(rotations[index[plans[i].parent]],rotations[i])/x.gain);
                epiderme.SetBlendShapeWeight(x.indice,100*f*f);
            }
            Ombres();
        }
    }
}
