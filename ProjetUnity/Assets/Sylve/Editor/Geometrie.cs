using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using Object=UnityEngine.Object;

namespace Sylve.Editeur
{
    internal sealed class Geometrie
    {
        readonly List<Vector3> pos=new List<Vector3>(),norm=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<Color32> teintes=new List<Color32>();
        readonly List<int> indices=new List<int>();
        public int Count => pos.Count;
        public int Point(Vector3 p,Vector2 u,Color c,Vector3 n=default)
        {
            pos.Add(p); uv.Add(u); teintes.Add(c); norm.Add(n);
            return pos.Count-1;
        }
        public void Tri(int i,int j,int k) {indices.Add(i);indices.Add(j);indices.Add(k);}
        public void Quad(int a,int b,int c,int d) {Tri(a,b,c);Tri(a,c,d);}
        public static Vector3 Tour(float t)=>new Vector3(Mathf.Sin(t),0,Mathf.Cos(t));
        public void Disque(float r,float h,float tuile,int nb=160)
        {
            int o=Point(Vector3.up*h,new Vector2(.5f,.5f),Color.white,Vector3.up);
            for(int i=0;i<nb;i++)
            {
                var p=Tour(Mathf.PI*2*i/nb)*r;
                Point(p+Vector3.up*h,new Vector2(.5f+p.x/tuile,.5f+p.z/tuile),Color.white,Vector3.up);
            }
            for(int i=0;i<nb;i++)Tri(o,o+1+i,o+1+(i+1)%nb);
        }
        public void Anneau(float r,float largeur,float h,float dh=0,int nb=160)
        {
            int deb=Count;
            for(int i=0;i<=nb;i++)
            {
                var dir=Tour(Mathf.PI*2*i/nb);
                Point(dir*(r-largeur/2)+Vector3.up*h,new Vector2(i/8f,0),Color.white);
                Point(dir*(r+largeur/2)+Vector3.up*(h+dh),new Vector2(i/8f,1),Color.white);
                if(i==0)continue;
                int a=deb+2*(i-1);Quad(a,a+1,a+3,a+2);
            }
        }
        public void Tache(Vector3 p,float x,float z,float a)
        {
            var c=new Color(1,1,1,a);
            int i=Count;
            Point(p+new Vector3(-x,0,-z),new Vector2(0,0),c,Vector3.up);
            Point(p+new Vector3(-x,0,z),new Vector2(0,1),c,Vector3.up);
            Point(p+new Vector3(x,0,z),new Vector2(1,1),c,Vector3.up);
            Point(p+new Vector3(x,0,-z),new Vector2(1,0),c,Vector3.up);
            Quad(i,i+1,i+2,i+3);
        }
        public void Tronc(Vector3 a,Vector3 b,float ra,float rb,Color co,int n=7)
        {
            Vector3 z=(b-a).normalized;
            Vector3 x=Vector3.Cross(z,Mathf.Abs(z.x)>.95f?Vector3.right:Vector3.forward).normalized;
            Vector3 y=Vector3.Cross(z,x);
            float l=(b-a).magnitude;
            for(int i=0;i<=n;i++)
            {
                float t=2*Mathf.PI*i/n;
                var normal=x*Mathf.Cos(t)+y*Mathf.Sin(t);
                int j=Point(a+normal*ra,new Vector2((float)i/n,0),co,normal);
                Point(b+normal*rb,new Vector2((float)i/n,l/3),co,normal);
                if(i>0)Quad(j-2,j,j+1,j-1);
            }
        }
        // Un rameau ou une touffe, avec normales de houppier pour un éclairage doux.
        public void Touffe(Vector3 p,Vector3 v,Vector3 largeur,Color teinte,int tuile,Vector3 normale)
        {
            int col=tuile%3, ligne=tuile/3;
            var bas=new Vector2((col+.007f)/3,1-(ligne+.994f)/2);
            var haut=new Vector2((col+.993f)/3,1-(ligne+.006f)/2);
            var n=normale.normalized;
            var demi=largeur*.5f;
            int k=Count;
            Point(p-demi,bas,teinte*.55f,n);
            Point(p+demi,new Vector2(haut.x,bas.y),teinte*.55f,n);
            Point(p+demi+v,haut,teinte,n);
            Point(p-demi+v,new Vector2(bas.x,haut.y),teinte,n);
            Quad(k,k+1,k+2,k+3);
        }
        public Mesh Faire(string nom,bool normales=false)
        {
            var m=new Mesh {name=nom};
            if(Count>65530)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(pos);m.SetUVs(0,uv);m.SetColors(teintes);
            m.SetTriangles(indices,0,true);
            if(normales)m.SetNormals(norm);else m.RecalculateNormals();
            m.RecalculateTangents();m.RecalculateBounds();
            return m;
        }
        public static T Sauver<T>(T a,string chemin) where T:Object
        {
            var prec=AssetDatabase.LoadAssetAtPath<T>(chemin);
            if(prec!=null)
            {
                EditorUtility.CopySerialized(a,prec);
                EditorUtility.SetDirty(prec);
                Object.DestroyImmediate(a);return prec;
            }
            AssetDatabase.CreateAsset(a,chemin);
            return a;
        }
        public static GameObject Afficher(Transform t,string nom,Mesh m,Material mat,bool ombres=true)
        {
            var go=new GameObject(nom);
            go.transform.SetParent(t,false);
            go.AddComponent<MeshFilter>().sharedMesh=m;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
            if(!ombres)r.shadowCastingMode=ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return go;
        }
        public GameObject Installer(Transform t,string nom,Material mat,bool normales=false,bool ombres=true)
        {
            var m=Sauver(Faire(nom,normales),"Assets/Sylve/Art/Maillages/"+nom+".asset");
            return Afficher(t,nom,m,mat,ombres);
        }
    }
}
