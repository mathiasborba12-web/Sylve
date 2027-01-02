using System;
using System.IO;
using UnityEngine;

namespace Sylve
{
    // La cible physique est le point du parcours. Seul cet enfant est orienté
    // vers le cadre, sans toucher à la position ni au tirage d'une arène.
    public static class Liasse
    {
        public const float Hauteur=.63f;
        public const string Nom="Liasse de billets";
        static Mesh papier;
        static Material encre;

        // Le préfabriqué du projet contient déjà le maillage. Le lecteur Windows
        // antérieur utilise la même géométrie depuis sa ressource compacte, comme
        // pour le costume et les portraits. Un seul chargement pour tout le groupe.
        static void Lire(Material basePapier)
        {
            using var b=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"Liasse.bytes")));
            if(System.Text.Encoding.ASCII.GetString(b.ReadBytes(8))!="SYLBANK1")
                throw new InvalidDataException("Format de liasse invalide.");
            int n=b.ReadInt32(),tri=b.ReadInt32(),taille=b.ReadInt32();
            if(n<3||n>65535||tri<1||tri>100000||taille<32||taille>4194304||
               b.BaseStream.Length!=20L+taille+n*32L+tri*6L)
                throw new InvalidDataException("Données de liasse incomplètes.");
            var t=new Texture2D(2,2,TextureFormat.RGBA32,true){
                name="Billets • papier et ceinture",wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Trilinear,anisoLevel=6
            };
            if(!t.LoadImage(b.ReadBytes(taille),true))throw new InvalidDataException("Impression des billets illisible.");
            var v=new Vector3[n];var normales=new Vector3[n];var uv=new Vector2[n];
            Vector3 Lire3()=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            for(int i=0;i<n;++i)
            {
                v[i]=Lire3();normales[i]=Lire3();uv[i]=new Vector2(b.ReadSingle(),b.ReadSingle());
            }
            var indices=new int[tri*3];
            for(int j=0;j<indices.Length;++j)
            {
                indices[j]=b.ReadUInt16();
                if(indices[j]>=n)throw new InvalidDataException("Sommet de la liasse absent.");
            }
            papier=new Mesh{name="Liasse",vertices=v,normals=normales,uv=uv,triangles=indices};
            papier.RecalculateBounds();
            encre=new Material(basePapier){name="Liasse",mainTexture=t,color=Color.white};
            encre.SetFloat("_Glossiness",.12f);
            encre.SetFloat("_Metallic",0);
        }

        public static Transform Installer(Transform cible,Material ivoire)
        {
            var objet=cible.Find(Nom);
            if(!objet)
            {
                if(!papier||!encre)Lire(ivoire);
                var orbite=cible.Find("Orbite");
                if(orbite)orbite.gameObject.SetActive(false);
                objet=cible.Find("Graine ambrée");
                if(!objet)throw new InvalidDataException("Support de cible manquant.");
                objet.name=Nom;
                objet.GetComponent<MeshFilter>().sharedMesh=papier;
                objet.GetComponent<MeshRenderer>().sharedMaterial=encre;
            }
            objet.localPosition=Vector3.up*Hauteur;
            objet.localScale=Vector3.one;
            objet.GetComponent<MeshRenderer>().receiveShadows=false;
            var ombre=cible.Find("Ombre");
            if(ombre)ombre.localScale=new Vector3(.38f,1,.29f);
            return objet;
        }

        // La face imprimée reste lisible même pour le profil au ras du sol.
        // On réduit l'inclinaison en vue de dessus, sans modifier la taille.
        public static Quaternion Orientation(Transform camera)
        {
            var avant=Vector3.Cross(camera.right,Vector3.up);
            var cap=avant.sqrMagnitude>.0001f ? Quaternion.LookRotation(avant) : Quaternion.identity;
            float plongee=Mathf.Clamp01(-camera.forward.y);
            return cap*Quaternion.Euler(Mathf.Lerp(-42f,-5f,plongee),-19f,3.5f);
        }
    }
}
