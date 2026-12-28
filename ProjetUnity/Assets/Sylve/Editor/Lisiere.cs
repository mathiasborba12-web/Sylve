using UnityEngine;
using System;
using static Sylve.Editeur.Geometrie;

namespace Sylve.Editeur
{
    internal sealed class Lisiere
    {
        readonly System.Random rnd=new System.Random(247115);
        float R(float min=0,float max=1)=>Mathf.Lerp(min,max,(float)rnd.NextDouble());
        Vector3 Radial() => Tour(R(0,6.283185f));
        Vector3 U=>Vector3.up;
        static Color Teinte(float r,float g,float b,float gain=1) => new Color(r*gain,g*gain,b*gain,1);
        Geometrie bois, cimes, fourres, pierres, ombres;
        const float DEBUT=35.1f;
        float Hauteur(Vector3 p)
        {
            float d=Mathf.Max(0,p.magnitude-DEBUT);
            float n=Mathf.PerlinNoise(p.x*.081f+31,p.z*.081f+67);
            return -.026f + Mathf.Min(1,d*.22f)*(.18f+n*.6f)+Mathf.Max(0,d-8)*(.08f+n*.18f);
        }
        Vector3 Planter(Vector3 p) {p.y=0; p.y=Hauteur(p);return p;}
        public void Creer(Transform racine,RessourcesSylve r)
        {
            var prairie=new Geometrie();
            const int nc=144;
            for(int j=0;j<=56;j++)
            {
                float rayon=j<=40?j:40+(j-40)*3f;
                for(int i=0;i<nc;i++)
                {
                    var p=Planter(Tour(Mathf.PI*2*i/nc)*rayon);
                    float ombre=Mathf.SmoothStep(1,.32f,Mathf.InverseLerp(33,50,rayon));
                    float patch=Mathf.PerlinNoise(p.x*.097f+92,p.z*.097f+12);
                    float z=Mathf.PerlinNoise(p.x*.26f+5,p.z*.26f+17);
                    var col=Color.Lerp(Teinte(.52f,.75f,.63f),Teinte(1f,.98f,.79f),patch)*ombre*(.65f+z*.40f);
                    var courbure=new Vector2(Mathf.PerlinNoise(p.x*.095f+18,p.z*.091f+32),
                        Mathf.PerlinNoise(p.z*.12f,p.x*.092f+12));
                    int k=prairie.Point(p,new Vector2(p.x,p.z)*.204f+courbure*.57f,col,Vector3.up);
                    if(j==0)continue;
                    int l=i==nc-1?k+1-nc:k+1;
                    prairie.Quad(k-nc,k,l,l-nc);
                }
            }
            prairie.Installer(racine,"Prairie",r.prairie,true,false);
            for(int secteur=0;secteur<8;secteur++)
            {
                var t=new GameObject($"Bosquet {secteur+1:00}").transform;
                t.SetParent(racine,false);
                bois=new Geometrie();cimes=new Geometrie();fourres=new Geometrie();pierres=new Geometrie();ombres=new Geometrie();
                float a0=2*Mathf.PI*secteur/8f;
                Vector3 Place(float a,float b) => Planter(Tour(a0+R(0,Mathf.PI/4))*R(a,b));
                for(int i=0;i<16;i++)
                {
                    var p=Place(37,44);
                    if(i%3==0) Conifere(p,R(8.7f,15.2f));
                    else Feuillu(p,R(6.7f,12f),i%4!=3);
                }
                for(int i=0;i<32;i++)
                {
                    var p=Place(44,63);
                    if(i%3!=1)Conifere(p,R(10,21),true);
                    else Feuillu(p,R(8,16),false,true);
                }
                for(int i=0;i<10;i++)
                {
                    var p=Place(35.85f,40.5f);
                    float e=R(.54f,1.65f);
                    Roche(p,e);
                    for(int j=0;j<4;j++)Roche(Planter(p+Radial()*R(.54f,1.37f)*e),R(.19f,.60f)*e);
                }
                for(int i=0;i<36;i++) Arbuste(Place(36,45),R(.65f,2.1f));
                for(int i=0;i<54;i++) Fougere(Place(35.25f,40.8f),R(.39f,1.16f));
                for(int i=0;i<820;i++)
                {
                    var p=Place(34.85f,41.8f);
                    float tige=R(.16f,.74f)*Mathf.Clamp((p.magnitude-34.6f)*.74f,.44f,1);
                    var cote=Radial();
                    int v=i%11==0?4:3;
                    var col=Teinte(1,.84f,.47f,R(.76f,1.18f));
                    if(v==4)
                    {
                        tige+=.26f;
                        col=i%3==0?Teinte(1,.81f,.15f):Teinte(1,1,1);
                    }
                    fourres.Touffe(p-U*.062f,U*tige+cote*tige*.12f,cote*(tige*1.72f),col,v,U+cote*.21f);
                }
                string id=(secteur+1).ToString("00");
                bois.Installer(t,"Troncs "+id,r.ecorce,true);
                cimes.Installer(t,"Cimes "+id,r.feuilles,true);
                fourres.Installer(t,"Fougeres "+id,r.flore,true,false);
                pierres.Installer(t,"Granite "+id,r.roche);
                ombres.Installer(t,"Ombres "+id,r.ombre,true,false);
            }
        }
        void Roche(Vector3 p,float e)
        {
            int nx=12,ny=8;
            float w=e*R(.87f,1.42f),h=e*R(.53f,1.32f),d=e*R(.76f,1.22f);
            float graine=R(2,247),ton=R(.60f,1.05f);
            int k=pierres.Count;
            for(int j=0;j<=ny;j++)
            {
                float a=Mathf.PI*(j/(float)ny-.5f);
                for(int i=0;i<nx;i++)
                {
                    Vector3 u=Tour(2*Mathf.PI*i/nx)*Mathf.Cos(a)+U*Mathf.Sin(a);
                    float bruit=Mathf.PerlinNoise(graine+u.x+u.y,u.z*1.7f+graine);
                    float carre(float v)=>Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),.77f);
                    var v=new Vector3(carre(u.x)*w+.20f*u.y*e,carre(u.y)*h,carre(u.z)*d)*(.8f+.38f*bruit);
                    var co=Color.Lerp(Teinte(.68f,.754f,.86f)*ton,Teinte(.32f,.51f,.116f),
                        Mathf.SmoothStep(0,1,(u.y+bruit-.82f)*2.1f))*(.46f+.5f*Mathf.Clamp01(u.y+.2f));
                    int ix=pierres.Point(p+v,new Vector2(v.x+v.z*.45f,v.y+v.z*.61f)/1.44f,co);
                    if(j==0)continue;
                    int l=(i+1)%nx+j*nx+k;
                    pierres.Quad(ix-nx,l-nx,l,ix);
                }
            }
            ombres.Tache(p+U*.012f,1.72f*w,1.72f*d,1);
        }
        void Fougere(Vector3 p,float e)
        {
            float a=R(0,3.14f);
            for(int i=0;i<10;i++)
            {
                var d=Tour(a+i*2.39f);
                float y=R(.33f,.92f);
                var b=e*(d*(1.12f-y*.7f)+U*y);
                fourres.Touffe(p-U*.038f,b,Vector3.Cross(d,U)*e*.78f,Teinte(.72f,.96f,.56f,R(.7f,1.13f)),2,U+d*.74f);
            }
            ombres.Tache(p+U*.012f,e,e,.64f);
        }
        void Arbuste(Vector3 p,float r)
        {
            float ton=R(.48f,1.02f);
            for(int i=0;i<18;i++)
            {
                var d=Radial();
                var v=Vector3.Cross(d,U);
                var b=d*R(.17f,.83f)+U*R(.42f,1.04f);
                fourres.Touffe(p+b*r*.15f,b*r,v*r*R(.73f,1.38f),Teinte(.7f,.87f,.62f,ton),5,U+d*.82f);
            }
            ombres.Tache(p+U*.02f,r*1.16f,r*1.16f,.94f);
        }
        void Conifere(Vector3 p,float h,bool loin=false)
        {
            float r=h*R(.116f,.218f);
            var col=loin?Teinte(.18f,.31f,.29f):Teinte(.41f,.59f,.48f);
            float a=R(0,6.3f);
            bois.Tronc(p-U*.24f,p+h*U,.016f*h,.02f,Teinte(.42f,.38f,.34f),7);
            int etages=loin?9:13;
            for(int i=0;i<etages;i++)
            {
                float t=(float)i/etages;
                float y=Mathf.Lerp(.16f,.97f,t)*h;
                float l=(1.03f-t)*r*R(.87f,1.10f)+.20f;
                for(int j=0;j<(loin?5:9);j++)
                {
                    a+=2.412f;
                    Vector3 direction=Tour(a);
                    var bout=l*(direction*R(.87f,1.15f)-U*R(.19f,.71f))+U*.21f;
                    var axe=Vector3.Cross(direction,U);
                    if(!loin && i<7)bois.Tronc(p+U*y,p+U*y+bout*.84f,.042f,.01f,Teinte(.40f,.35f,.31f),4);
                    cimes.Touffe(p+U*y,bout,axe*l*R(.82f,1.34f),col*R(.72f,1.19f),1,U+direction*.75f);
                    if(j%2==0)cimes.Touffe(p+U*(y-.18f),bout*.91f,(axe+U*.8f)*l*.96f,col*.85f,1,U+direction*.98f);
                }
            }
            ombres.Tache(p+U*.015f,r*1.75f,r*1.75f,1);
        }
        void Feuillu(Vector3 p,float h,bool clair,bool loin=false)
        {
            var biais=Radial()*R(.22f,1.1f);
            var haut=p+U*h+biais;
            var col=clair?Teinte(.98f,1,.97f):Teinte(.42f,.39f,.35f);
            float r=h*R(.012f,.026f);
            var a=p+U*h*.36f+biais*.18f;
            bois.Tronc(p-U*.27f,a,r*1.47f,r*.86f,col,9);
            bois.Tronc(a,haut,r*.89f,r*.1f,col);
            float lum=R(.70f,1.0f)*(loin?.68f:1);
            var teinte=Color.Lerp(Teinte(.46f,.68f,.39f),Teinte(.98f,.90f,.30f),R())*lum;
            int n=loin?6:9;
            for(int i=0;i<n;i++)
            {
                float t=(i+R(0,.29f))/n;
                var d=Tour(i*2.4f+R(-.25f,.25f));
                var baseRameau=Vector3.Lerp(a,haut,t*.91f);
                var mi=baseRameau+U*h*.13f+d*h*R(.067f,.144f);
                var extr=mi+d*h*R(.07f,.136f)*(1.2f-t)+U*h*R(.043f,.142f);
                bois.Tronc(baseRameau,mi,r*.60f,r*.27f,col,5);
                bois.Tronc(mi,extr,r*.28f,.013f,col,5);
                float diam=h*R(.148f,.275f);
                for(int j=0;j<(loin?9:19);j++)
                {
                    var branche=Radial();var cote=Vector3.Cross(branche,U);
                    var pousse=branche*R(.38f,1.2f)+U*R(-.33f,1.08f);
                    var depart=extr+diam*(cote*R(-.36f,.36f)+U*R(-.32f,.26f));
                    var axe=Vector3.Lerp(cote,U,R(.09f,.64f)).normalized;
                    cimes.Touffe(depart-pousse*diam*.45f,pousse*diam,axe*diam*R(1.05f,1.72f),
                        teinte*R(.66f,1.17f),0,U+pousse*.65f);
                }
            }
            ombres.Tache(p+U*.02f,r*10,r*10,.85f);
        }
    }
}
