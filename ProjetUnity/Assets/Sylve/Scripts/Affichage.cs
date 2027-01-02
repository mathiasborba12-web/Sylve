using UnityEngine;
using System.Globalization;
using System;

namespace Sylve
{
    // Éléments 2D réservés à l'écran. H les supprime en une seule fois.
    public sealed class Affichage : MonoBehaviour
    {
        [NonSerialized]public Simulation jeu;
        Font normal;
        GUIStyle style;
        Texture2D rond;
        static readonly CultureInfo fr=CultureInfo.GetCultureInfo("fr-FR");
        static readonly Color blanc=new Color32(250,250,242,255),doux=new Color32(187,207,197,255),
            miel=new Color32(255,191,97,255),menthe=new Color32(138,230,189,255),
            terre=new Color32(255,153,119,255),nuit=new Color32(12,30,27,234),
            voile=new Color32(12,30,27,211),ligne=new Color32(139,181,164,88);
        static Texture2D Forme(int rayon)
        {
            int t=2*rayon;
            var tex=new Texture2D(t,t,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<t;y++)for(int x=0;x<t;x++)
            {
                float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(rayon,rayon));
                tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(rayon+.45f-d)));
            }
            tex.Apply(false,true);
            return tex;
        }
        void Initialiser()
        {
            normal=Font.CreateDynamicFontFromOSFont("Segoe UI",20);
            style=new GUIStyle(GUI.skin.label)
            {
                padding=new RectOffset(0,0,0,0),margin=new RectOffset(0,0,0,0),
                clipping=TextClipping.Clip,wordWrap=false,richText=false
            };
            rond=Forme(18);
        }
        void OnDestroy()
        {
            if(rond)Destroy(rond);
            if(normal)Destroy(normal);
        }
        void Bloc(float x,float y,float l,float h,Color c,float r=14)
        {
            GUI.DrawTexture(new Rect(x,y,l,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,r);
        }
        void Texte(string s,float x,float y,float l,int taille,Color c,bool fort=false,TextAnchor pos=TextAnchor.MiddleLeft)
        {
            style.font=normal;
            style.fontStyle=fort?FontStyle.Bold:FontStyle.Normal;
            style.fontSize=taille;
            style.normal.textColor=c;
            style.alignment=pos;
            GUI.Label(new Rect(x,y,l,taille+11),s,style);
        }
        static string Pts(float valeur) => Math.Abs(valeur)<.0005f?"0,000":valeur.ToString("+0.000;-0.000",fr);
        void Etages(float l,float h)
        {
            var c=jeu.cadrage;
            float largeur=l/c.Colonnes,hauteur=h/c.Lignes;
            for(int i=1;i<c.Colonnes;i++)Bloc(i*largeur-1,0,2,h,nuit,0);
            if(c.Lignes==2)Bloc(0,hauteur-1,l,2,nuit,0);
            for(int e=0;e<jeu.Groupe.etages;e++)
            {
                float x=(e%c.Colonnes)*largeur+18,y=(e/c.Colonnes)*hauteur+16;
                bool actif=jeu.Etage==e;
                Bloc(x,y,234,41,nuit,12);
                Texte($"Étage {e+1}",x+16,y+7,83,16,actif?miel:blanc,true);
                Texte($"Arènes  {jeu.Groupe.Debut(e)+1:00} – {jeu.Groupe.Debut(e+1):00}",x+96,y+7,135,15,doux);
            }
            float bande=c.Lignes==2?h/2-20:h-57;
            Bloc((l-874)/2,bande,874,40,nuit,12);
            string etat=jeu.fermeture?"Fin et sauvegarde en cours…":c.pause?"Pause":$"{jeu.arenes.Length} agents     × {jeu.vitesse:0.##}";
            Texte(etat+"      •      Clic  Ouvrir un étage       F7  Retour       T  Verticale       H  Masquer",0,bande+6,l,16,blanc,true,TextAnchor.MiddleCenter);
        }
        void Graphiques(float droite)
        {
            var courbes=jeu.courbes;
            float x=droite-346;
            Bloc(x,110,346,502,nuit);
            Texte("Évolution du groupe",x+22,125,302,20,blanc,true);
            Texte("Moyenne sur "+Math.Min(Courbes.Fenetre,courbes.nombre)+" épisodes",x+22,156,302,15,doux);
            void Graphique(int j,string nom,string unite,Color co)
            {
                var serie=courbes.series[j];
                var image=serie.Tracer();
                float y=198+j*123;
                Bloc(x+22,y-8,302,1,ligne,0);
                Texte(nom,x+22,y,201,17,blanc,true);
                string valeur=float.IsNaN(serie.dernier)?"—":serie.dernier.ToString("0.00",fr)+" "+unite;
                Texte(valeur,x+185,y,139,17,co,true,TextAnchor.MiddleRight);
                if(serie.disponible&&image)
                {
                    GUI.color=co;
                    GUI.DrawTexture(new Rect(x+24,y+39,300,65),image);
                    GUI.color=Color.white;
                }
                else Texte(j==2&&courbes.nombre>0?"Aucun pas mesurable":"En attente des épisodes",x+22,y+54,300,15,doux,false,TextAnchor.MiddleCenter);
            }
            Graphique(0,jeu.options.Libre?"Sol hors pieds":"Temps au sol","s",menthe);
            Graphique(1,"Points par épisode","pts",miel);
            Graphique(2,jeu.options.Libre?"Approche":"Vitesse de marche","m/s",new Color32(143,209,255,255));
            int debut=Math.Max(1,courbes.nombre-Courbes.Memoire+1);
            Texte(courbes.nombre>0?$"Épisodes  {debut} – {courbes.nombre}":"Début de session",x+22,569,302,15,doux);
        }
        void OnGUI()
        {
            if(!jeu||jeu.masquer||jeu.Suivie?.regles==null||Event.current.type!=EventType.Repaint)return;
            if(style==null)Initialiser();
            var ancien=GUI.matrix;
            float e=Mathf.Min(Screen.width/1600f,Screen.height/900f);
            float l=Screen.width/e,h=Screen.height/e;
            GUI.matrix=Matrix4x4.Scale(new Vector3(e,e,1));
            var a=jeu.Suivie;
            var r=a.regles;
            var b=r.total;
            var w=jeu.options.poids;
            var c=jeu.cadrage;
            if(c.Ensemble)
            {
                Etages(l,h);
                GUI.matrix=ancien;
                return;
            }
            Bloc(32,32,346,66,nuit);
            GUI.color=jeu.Apprendre?miel:menthe;
            GUI.DrawTexture(new Rect(53,58,14,14),rond);
            GUI.color=Color.white;
            Texte(jeu.Apprendre?"ENTRAÎNEMENT":"OBSERVATION",80,49,164,17,blanc,true);
            Bloc(231,49,1,32,ligne,0);
            Texte($"Arène  {jeu.suivi+1:00}/{jeu.arenes.Length:00}",246,50,128,16,doux,true);
            if(jeu.Groupe.etages>1&&!jeu.fermeture)
            {
                Bloc((l-366)/2,32,366,52,nuit);
                Texte($"↑ ↓   Étage  {jeu.Etage+1}/{jeu.Groupe.etages}",(l-328)/2,44,163,17,menthe,true);
                Bloc(l/2-9,46,1,24,ligne,0);
                Texte("F7   Tous les étages",l/2+8,44,165,16,blanc,true);
            }
            Bloc(l-332,32,300,66,nuit);
            Texte(Cadrage.Noms[c.plan],l-312,49,160,19,blanc,true);
            Texte(c.pause?"Pause":"× "+jeu.vitesse.ToString("0.##",fr),l-158,49,102,19,miel,true,TextAnchor.MiddleRight);
            if(jeu.details)
            {
                Bloc(32,110,346,486,nuit);
                Texte(r.libre?"Déplacement libre":"0"+(r.niveau+1)+"     "+Regles.Titres[r.niveau],54,127,245,r.libre?19:21,menthe,true);
                Texte("Ép. "+a.episode.ToString("N0",fr),228,130,125,16,doux,false,TextAnchor.MiddleRight);
                Texte("SCORE",54,181,130,14,doux,true);
                Texte("DISTANCE",218,181,133,14,doux,true,TextAnchor.MiddleRight);
                Texte(a.Score.ToString("+0.00;-0.00;0.00",fr),53,200,182,32,blanc,true);
                Texte(r.Distance.ToString("0.00",fr)+" m",200,200,152,32,blanc,true,TextAnchor.MiddleRight);
                Bloc(54,257,298,1,ligne,0);
                bool cap=r.marche && w.face>0;
                float Haut(int j) => cap?265+j*28:269+j*31;
                void Liste(int j,string nom,float valeur)
                {
                    float y=Haut(j);
                    Texte(nom,54,y,201,17,doux);
                    Texte(Pts(valeur),245,y,107,17,Math.Abs(valeur)<.0005f?doux:valeur>0?menthe:terre,true,TextAnchor.MiddleRight);
                }
                if(r.libre)
                {
                    Liste(0,"Progression",b.progression*w.progression);
                    Liste(1,"Vitesse à l’arrivée",b.velocite*w.velocite);
                    Liste(2,"Liasse atteinte",b.reussite*w.reussite);
                    Liste(3,"Sortie du cercle",-b.chute*w.chute);
                    Liste(4,"Temps",-b.temps*w.temps);
                    Texte(w.temps.ToString("0.00",fr)+" pt/s",137,Haut(4)+1,105,15,doux);
                    Bloc(54,429,298,1,ligne,0);
                    Texte("Approche",54,438,150,17,doux);
                    Texte(r.VitesseVersCible.ToString("+0.00;-0.00;0.00",fr)+" m/s",183,438,169,17,menthe,true,TextAnchor.MiddleRight);
                    Texte("Sol hors pieds",54,466,158,17,doux);
                    Texte(r.TempsCorps.ToString("0.00",fr)+" s",214,466,138,17,miel,true,TextAnchor.MiddleRight);
                    Texte("Avancée au sol",54,494,158,17,doux);
                    Texte(r.AvanceAuSol.ToString("+0.00;-0.00;0.00",fr)+" m",209,494,143,17,miel,true,TextAnchor.MiddleRight);
                }
                else
                {
                    Liste(0,"Équilibre",b.equilibre*w.equilibre);
                    Liste(1,"Progression",b.progression*w.progression);
                    Liste(2,"Vélocité",b.velocite*w.velocite);
                    Texte(r.VitesseVersCible.ToString("+0.00;-0.00;0.00",fr)+" m/s",137,Haut(2)+1,105,15,doux);
                    int j=3;
                    if(cap)
                    {
                        Liste(j,"Face à la cible",b.face*w.face);
                        string angle=r.niveau==0?"—":r.AngleCible.ToString("0",fr)+"°";
                        Texte(angle,172,Haut(j)+1,65,15,miel,false,TextAnchor.MiddleRight);
                        j++;
                    }
                    Liste(j++,"Réussite",b.reussite*w.reussite);
                    Liste(j++,"Chute ou sortie",-b.chute*w.chute);
                    Liste(j++,"Glissement",-b.glissement*w.glissement);
                    Liste(j++,"Effort excessif",-b.effort*w.effort);
                    if(r.tempsHistorique)
                    {
                        Texte("Temps",54,Haut(j),83,17,doux);
                        Texte(r.niveau==0?"Sans pénalité":"Inclus dans Équilibre",137,Haut(j)+1,215,15,doux,false,TextAnchor.MiddleRight);
                    }
                    else
                    {
                        Liste(j,"Temps",-b.temps*w.temps);
                        Texte(w.temps.ToString("0.00",fr)+" pt/s",137,Haut(j)+1,105,15,doux);
                    }
                }
                Bloc(54,529,298,4,ligne,2);
                Bloc(54,529,Mathf.Max(1,298*r.Temps/r.Limite),4,miel,2);
                Texte(r.Temps.ToString("0.00",fr)+" / "+r.Limite+" s",54,547,148,17,blanc,true);
                string pas=r.marche&&r.niveau>0 ? a.corps.pas+" / "+r.PasNecessaires+" pas" : a.corps.pas+" pas";
                Texte(r.libre?"Rayon  38 cm":pas,208,547,144,16,blanc,true,TextAnchor.MiddleRight);
                if(Time.unscaledTime-a.instantFin<1.10f&&a.dernierResultat!=Fin.Aucune)
                {
                    string fin=a.dernierResultat==Fin.Reussite?"Réussite":a.dernierResultat==Fin.Temps?"Temps écoulé":a.dernierResultat.ToString();
                    Bloc(32,608,346,52,voile);
                    Texte(fin,54,619,190,17,a.dernierResultat==Fin.Reussite?menthe:miel,true);
                    Texte(a.dernierScore.ToString("+0.00;-0.00;0.00",fr)+" pts",221,619,131,17,blanc,true,TextAnchor.MiddleRight);
                }
            }
            if(jeu.graphiques)Graphiques(l-32);
            Bloc(32,h-77,893,45,voile,12);
            Texte("F1–F5  Vues     ← →  Arène     V  Vitesse     I  Détail     G  Courbes     H  Masquer     F10  Terminer",54,h-69,851,16,blanc,true,TextAnchor.MiddleCenter);
            if(c.plan==5||c.plan==2||c.plan==1)
            {
                string aide=c.plan==5?"Clic droit   Orienter      ZQSD   Voler      E / C   Hauteur":c.plan==2?"P   Rotation     •     Molette   Zoom":"T   Vue verticale     •     Molette   Zoom";
                Bloc(l-512,h-77,480,45,voile,12);
                Texte(aide,l-509,h-69,474,15,blanc,true,TextAnchor.MiddleCenter);
            }
            if(jeu.fermeture)
            {
                Bloc((l-360)/2,32,360,62,nuit);
                Texte("Fin et sauvegarde en cours…",(l-354)/2,46,354,20,miel,true,TextAnchor.MiddleCenter);
            }
            GUI.matrix=ancien;
        }
    }
}
