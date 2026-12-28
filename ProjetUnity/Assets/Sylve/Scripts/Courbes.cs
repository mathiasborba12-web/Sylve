using UnityEngine;
using System;
using System.Collections.Generic;

namespace Sylve
{
    // L'écran G utilise les 96 derniers points de la session. Une valeur par
    // fin d'épisode et une moyenne sur les 32 dernières fins, toutes arènes réunies.
    // Les CSV, eux, conservent la totalité des données pour le lanceur.
    public sealed class Courbes : IDisposable
    {
        public const int Memoire=96, Fenetre=32;
        struct Echantillon
        {
            public float sol,score,metres,secondes;
        }
        readonly Queue<Echantillon> fenetre=new Queue<Echantillon>(Fenetre+1);
        public readonly Serie[] series={new Serie(),new Serie(),new Serie()};
        public int nombre {get; private set;}
        public void Ajouter(float sol,float score,float metres,float secondes)
        {
            fenetre.Enqueue(new Echantillon{sol=sol,score=score,metres=metres,secondes=secondes});
            if(fenetre.Count>Fenetre)fenetre.Dequeue();
            float temps=0,points=0,chemin=0,duree=0;
            foreach(var e in fenetre)
            {
                temps+=e.sol;points+=e.score;chemin+=e.metres;duree+=e.secondes;
            }
            series[0].Ajouter(temps/fenetre.Count);
            series[1].Ajouter(points/fenetre.Count);
            series[2].Ajouter(duree>1e-5f?chemin/duree:float.NaN);
            nombre++;
        }
        public void Dispose()
        {
            foreach(var s in series)s.Dispose();
        }
        public sealed class Serie : IDisposable
        {
            const int L=540,H=118;
            readonly List<float> valeurs=new List<float>(Memoire+1);
            Texture2D texture;
            Color32[] pixels;
            bool sale;
            public float dernier => valeurs.Count==0?float.NaN:valeurs[valeurs.Count-1];
            public float min,max;
            public bool disponible;
            public void Ajouter(float valeur)
            {
                valeurs.Add(valeur);
                if(valeurs.Count>Memoire)valeurs.RemoveAt(0);
                sale=true;
            }
            public Texture2D Tracer()
            {
                if(!sale)return texture;
                sale=false;
                min=float.PositiveInfinity;max=float.NegativeInfinity;
                foreach(float v in valeurs)
                {
                    if(float.IsNaN(v))continue;
                    min=Mathf.Min(v,min);max=Mathf.Max(v,max);
                }
                disponible=min<=max;
                if(!disponible)return null;
                if(!texture)
                {
                    texture=new Texture2D(L,H,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp};
                    pixels=new Color32[L*H];
                }
                Array.Clear(pixels,0,pixels.Length);
                float echelle=Mathf.Max(.10f,max-min);
                float y0=(max+min-echelle)*.5f;
                void Marquer(int x,int y,float a)
                {
                    if(x<0||x>=L||y<0||y>=H||a<=0)return;
                    int indice=y*L+x;
                    byte op=(byte)(Mathf.Min(a,1)*255);
                    if(op>pixels[indice].a)pixels[indice]=new Color32(255,255,255,op);
                }
                int ancreX=-1;
                float ancreY=0;
                for(int i=0;i<valeurs.Count;i++)
                {
                    float v=valeurs[i];
                    if(float.IsNaN(v)){ancreX=-1;continue;}
                    int x=5+i*(L-11)/Math.Max(1,valeurs.Count-1);
                    float y=6+(v-y0)*(H-13)/echelle;
                    if(ancreX>=0)
                    {
                        int n=Math.Max(x-ancreX,Mathf.CeilToInt(Mathf.Abs(y-ancreY)));
                        for(int j=0;j<=n;j++)
                        {
                            float t=j/(float)n;
                            float xx=Mathf.Lerp(ancreX,x,t),yy=Mathf.Lerp(ancreY,y,t);
                            for(int dx=(int)xx-2;dx<=(int)xx+3;dx++)
                            for(int dy=(int)yy-2;dy<=(int)yy+3;dy++)
                                Marquer(dx,dy,2.4f-Mathf.Sqrt((xx-dx)*(xx-dx)+(yy-dy)*(yy-dy)));
                        }
                    }
                    if(i==valeurs.Count-1||ancreX<0)
                    {
                        for(int dx=-5;dx<=5;dx++)for(int dy=-5;dy<=5;dy++)
                            Marquer(x+dx,(int)y+dy,4.7f-Mathf.Sqrt(dx*dx+dy*dy));
                    }
                    ancreX=x;ancreY=y;
                }
                texture.SetPixels32(pixels);texture.Apply(false,false);
                return texture;
            }
            public void Dispose(){if(texture)UnityEngine.Object.Destroy(texture);}
        }
    }
}
