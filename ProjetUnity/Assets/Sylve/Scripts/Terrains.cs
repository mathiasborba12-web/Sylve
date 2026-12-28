using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sylve
{
    public struct Parcours
    {
        // Le bord extérieur de l'anneau orange est à moins de 45 cm de son centre.
        public const float RayonCible=Regles.Rayon-.60f;
        public Vector3 depart,cible;
        public Quaternion face;
        public int niveau,numero;
        public static Parcours Creer(Transform terrain,Options options,int index,int episode,int niveau)
        {
            if(options.mode=="comparer")
                return Etalon(terrain,options.graine,(episode-1)*options.arenes+index);
            if(options.mode=="observer" && options.parcoursFixe>0)
            {
                // Enchaîner la même prise. À 16 agents le cas sélectionné
                // retrouve également son emplacement de l’épreuve comparative.
                int serie=(options.parcoursFixe-1)/options.arenes;
                return Etalon(terrain,options.graine,(serie*options.arenes+index)%48);
            }
            // Générateur local : recommencer une arène ne consomme aucun tirage
            // d'une autre arène. L'ordre des réinitialisations ne joue aucun rôle.
            // Un pas fixe évite de réutiliser un numéro lorsqu'une session change de taille.
            int n=(episode-1)*Options.MaxArenes+index;
            int cle=unchecked(options.graine*48611 ^ (n+1)*92837111 ^ (n+3)*689287499);
            var rnd=new System.Random(cle);
            float r() => (float)rnd.NextDouble();

            // Tirer d'abord la balle, uniformément en surface dans le disque.
            // La racine carrée évite d'accumuler les cibles au centre.
            float rayon=RayonCible*Mathf.Sqrt(r());
            float cap=360f*r();
            var radial=terrain.rotation*Quaternion.Euler(0,cap,0);
            var but=terrain.position+radial*Vector3.forward*rayon;

            // Choisir le départ sur l'arc qui reste à l'intérieur de l'arène,
            // sans jamais déplacer ni rejeter la cible déjà tirée. Le corps
            // reste près du centre en équilibre et près de la balle aux premiers pas.
            float zone=niveau==0?1.2f:niveau==1?3.85f:3.25f;
            bool proche=options.regles==3&&niveau==1;
            // Une moitié des débuts de marche près de la balle, l'autre
            // moitié à deux appuis ou plus. La balle reste uniforme en surface.
            bool court=proche && r()<.5f;
            float mini=Mathf.Max(niveau==2?2.05f:proche?(court?.53f:.78f):1.05f,rayon-zone);
            float maxi=Mathf.Min(niveau==1?(proche?(court?.65f:1.13f):1.70f):6.10f,rayon+zone);
            float longueur=Mathf.Lerp(mini,maxi,r());
            float cos=rayon>0 ? (rayon*rayon+longueur*longueur-zone*zone)/(2*rayon*longueur) : -1;
            float demiArc=Mathf.Acos(Mathf.Clamp(cos,-1f,1f))*Mathf.Rad2Deg;
            var versBut=radial*Quaternion.Euler(0,(2*r()-1)*demiArc,0);
            var origine=but-versBut*Vector3.forward*longueur;
            var face=niveau==1 ? versBut*Quaternion.Euler(0,(2*r()-1)*(proche?9f:18f),0)
                : terrain.rotation*Quaternion.Euler(0,90+(r()-.5f)*(niveau==0?12:40),0);
            return new Parcours {depart=origine,cible=but,face=face,niveau=niveau,numero=n};
        }

        // Les 48 cas de référence conservent leurs coordonnées historiques pour
        // pouvoir comparer deux sauvegardes, y compris celles d'avant la mise à jour.
        static Parcours Etalon(Transform terrain,int graine,int n)
        {
            var rnd=new System.Random(unchecked(graine*48611+n*18757+11));
            float r() => (float)rnd.NextDouble();
            float[] liste={1.3f,2.4f,3.8f,5.6f};
            float[] caps={-100,-36,12,72,150,-5,45,-145,0,-66,110,24};
            float distance=liste[n%liste.Length];
            float angle=caps[(n/4+3*(n%4))%caps.Length];
            var face=terrain.rotation*Quaternion.Euler(0,90+(r()-.5f)*40,0);
            Vector3 direction=Quaternion.Euler(0,angle,0)*face*Vector3.forward;
            var cote=Vector3.Cross(Vector3.up,direction);
            var origine=terrain.position-direction*(distance*.49f)+cote*((r()-.5f)*1.15f);
            var cible=origine+direction*distance;
            return new Parcours {depart=origine,cible=cible,face=face,niveau=2,numero=n};
        }
    }

    public sealed class Terrains
    {
        public readonly Transform[] reperes;
        public readonly Collider[] sols;
        public readonly float rayon;
        public readonly Repartition groupe;
        readonly PhysicsScene[] mondes;
        readonly Scene[] scenes;
        public readonly PhysicsMaterial peau=Corps.Materiau("Écorce",.46f,.39f);
        public readonly PhysicsMaterial plante=Corps.Materiau("Plante des pieds",1.04f,.86f);
        public readonly PhysicsMaterial terre=Corps.Materiau("Terre stabilisée",.87f,.73f);
        public const int PremiereCouche=8;
        public static float Rayon(int nb) => nb<=3?10.6f:Mathf.Max(11f,5.65f/Mathf.Sin(Mathf.PI/nb));
        public Terrains(Transform parent,int nb,bool controleVisuel=false)
        {
            groupe=new Repartition(nb);
            rayon=controleVisuel?Rayon(Options.ParEtage):Rayon(Math.Min(nb,Options.ParEtage));
            reperes=new Transform[nb]; sols=new Collider[nb];
            // Chaque étage a son propre monde PhysX. Les 16 couches peuvent donc
            // être réutilisées aux mêmes coordonnées sans contact entre étages.
            mondes=new PhysicsScene[groupe.etages];
            scenes=new Scene[groupe.etages];
            var racines=new Transform[groupe.etages];
            racines[0]=parent;
            scenes[0]=parent.gameObject.scene;
            mondes[0]=scenes[0].GetPhysicsScene();
            for(int e=1;e<groupe.etages;e++)
            {
                string nom=$"Sylve • Étage {e+1}";
                scenes[e]=SceneManager.CreateScene(nom,new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                mondes[e]=scenes[e].GetPhysicsScene();
                var racine=new GameObject(nom);
                SceneManager.MoveGameObjectToScene(racine,scenes[e]);
                racines[e]=racine.transform;
            }
            for(int i=0;i<groupe.Effectif(0);i++)
                for(int j=0;j<i;j++)Physics.IgnoreLayerCollision(PremiereCouche+i,PremiereCouche+j,true);
            for(int i=0;i<nb;i++)
            {
                int etage=groupe.Etage(i), place=groupe.Place(i);
                int couche=PremiereCouche+place;
                var t=new GameObject($"Arène {i+1:00}") { layer=couche }.transform;
                t.SetParent(racines[etage],false);
                t.localRotation=Quaternion.Euler(0,360f*place/groupe.Effectif(etage),0);
                t.localPosition=t.localRotation*Vector3.forward*rayon;
                var sol=t.gameObject.AddComponent<BoxCollider>();
                sol.center=new Vector3(0,-.10f,0); sol.size=new Vector3(10.95f,.2f,10.95f);
                sol.sharedMaterial=terre; sol.contactOffset=.003f;
                reperes[i]=t; sols[i]=sol;
            }
        }
        public Corps CreerCorps(int i) => new Corps(reperes[i],sols[i],reperes[i].gameObject.layer,peau,plante);
        public void Simuler()
        {
            foreach(var monde in mondes)monde.Simulate(Regles.Dt);
        }
        public void Fermer()
        {
            for(int e=1;e<scenes.Length;e++)
                if(scenes[e].IsValid()&&scenes[e].isLoaded)SceneManager.UnloadSceneAsync(scenes[e]);
        }
    }

    public sealed class Statistiques
    {
        public int appuis,contacts,instantMarche;
        public float dureeAppuis,distanceMarchee,glisseMetres;
        readonly int[] appuiEnCours=new int[2];
        Vector3 precedente;
        int dernierPas,tempsSansPas;
        float portion;
        int temps;
        public Statistiques(Vector3 depart) { precedente=depart; }
        public void Lire(Corps corps,Mesure m) =>
            Lire(corps.Position,corps.foulees[0].sol,corps.foulees[1].sol,m);
        public void Lire(Vector3 position,bool gauche,bool droite,Mesure m)
        {
            for(int i=0;i<2;i++)
            {
                if(i==0?gauche:droite) appuiEnCours[i]++;
                else ConclureAppui(i);
            }
            if(m.appui) contacts++;
            glisseMetres+=m.glisse*Regles.Dt;
            // Une portion est comptée une seule fois, à la pose du pied suivant.
            // N'inclut ni les chutes ni les déplacements sans pas validé.
            tempsSansPas++;
            if(m.hautBassin>.67f && m.verticalite>.76f && m.glisse<.30f && !m.contactCorps
                && m.hautTete>1.18f && m.vitesseChute<1.3f && m.appui)
            {
                portion+=Corps.Distance(precedente,position);
                temps++;
            }
            if(m.pas>dernierPas)
            {
                if(dernierPas>0 && tempsSansPas<=1.5f*Regles.Hertz && temps>=8 && temps>=tempsSansPas*.6f)
                {
                    distanceMarchee+=portion;
                    instantMarche+=temps;
                }
                dernierPas=m.pas; tempsSansPas=0; portion=0; temps=0;
            }
            precedente=position;
        }
        void ConclureAppui(int pied)
        {
            if(appuiEnCours[pied]>=2) { appuis++; dureeAppuis+=appuiEnCours[pied]*Regles.Dt; }
            appuiEnCours[pied]=0;
        }
        public void Finir() { ConclureAppui(0); ConclureAppui(1); }
    }
}
