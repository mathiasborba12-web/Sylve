using UnityEngine;

namespace Sylve
{
    // Caméras purement visuelles. Les transformations des agents, les cibles et
    // les statistiques ne dépendent jamais du plan choisi.
    public sealed class Cadrage
    {
        public readonly Simulation jeu;
        public readonly Camera cam;
        public readonly Optique optique;
        public readonly MaillagesAeriens survol=new MaillagesAeriens();
        public static readonly string[] Noms={"","Anneau","Panoramique","Appuis","Trois quarts","Libre","","Tous les étages"};
        public int plan {get;private set;}
        public Quaternion orientationLiasse {get;private set;}=Quaternion.identity;
        public bool Ensemble => plan==7;
        public int Colonnes => jeu.Groupe.etages==4?2:jeu.Groupe.etages;
        public int Lignes => jeu.Groupe.etages==4?2:1;
        public static int Couche(int etage) => 24+etage;
        public static int Piste(int etage) => 28+etage;
        int Masque(int etage) => decor | (1<<Couche(etage)) | (1<<Piste(etage));
        readonly int decor;
        readonly CameraClearFlags fond;
        Camera vignette;
        RenderTexture mosaique;
        // Les anneaux ont au plus deux tailles, même si on ouvre quatre étages.
        readonly RenderTexture[] clairieres=new RenderTexture[2];
        float focaleFond;
        bool verticalFond;
        int retour=1;
        Vector3 positionLibre;
        Quaternion orientationLibre;
        public bool tourne=true, pause, zenith, profondeur;
        public float zoom=1;
        float lacet,inclinaison,angle;
        Vector3 lisse;
        float cadrageBas;
        int dernierEpisode=-1;
        bool coupe;
        readonly float brume;
        public Cadrage(Simulation simulation)
        {
            jeu=simulation;
            cam=jeu.cameraJeu;
            optique=cam.GetComponent<Optique>();
            decor=cam.cullingMask&~(255<<Couche(0));
            fond=cam.clearFlags;
            brume=RenderSettings.fogDensity;
            profondeur=!jeu.options.leger;
            Choisir(jeu.options.camera);
        }
        public void Recentrer()
        {
            coupe=true;
            angle=360f*jeu.Groupe.Place(jeu.suivi)/jeu.Groupe.Effectif(jeu.Etage);
            if(plan==5)
            {
                var t=jeu.Suivie.repere;
                cam.transform.position=t.position-t.forward*4.8f+Vector3.up*1.72f;
                cam.transform.LookAt(t.position+Vector3.up*.83f);
                Orienter();
            }
        }
        void Orienter()
        {
            var a=cam.transform.eulerAngles;
            inclinaison=Mathf.DeltaAngle(0,a.x);lacet=a.y;
        }
        public void Choisir(int n)
        {
            if(n==7 && jeu.Groupe.etages==1)n=1;
            if(n!=7)n=Mathf.Clamp(n,1,5);
            if(n==7 && plan>0 && !Ensemble)
            {
                retour=plan;
                if(plan==5)
                {
                    positionLibre=cam.transform.position;
                    orientationLibre=cam.transform.rotation;
                }
            }
            if(n==5&&Ensemble&&retour==5)cam.transform.SetPositionAndRotation(positionLibre,orientationLibre);
            bool conserver=plan!=0&&n==5;
            plan=n;
            zoom=1;
            if(conserver) Orienter();
            else Recentrer();
            coupe=true;
        }
        public static readonly KeyCode[] Raccourcis={KeyCode.F1,KeyCode.F2,KeyCode.F3,KeyCode.F4,KeyCode.F5,
            KeyCode.RightArrow,KeyCode.LeftArrow,KeyCode.H,KeyCode.I,KeyCode.G,KeyCode.V,KeyCode.P,KeyCode.T,
            KeyCode.F6,KeyCode.F7,KeyCode.Home,KeyCode.Space,KeyCode.F10,
            KeyCode.UpArrow,KeyCode.DownArrow,KeyCode.PageUp,KeyCode.PageDown};
        public void Touche(KeyCode touche)
        {
            if(Ensemble&&(touche==KeyCode.I||touche==KeyCode.G))
            {
                Choisir(1);
                jeu.masquer=false;
                if(touche==KeyCode.G)jeu.graphiques=true;
                else jeu.details=true;
                return;
            }
            switch(touche)
            {
                case KeyCode.F1: Choisir(1);break;
                case KeyCode.F2: Choisir(2);break;
                case KeyCode.F3: Choisir(3);break;
                case KeyCode.F4: Choisir(4);break;
                case KeyCode.F5: Choisir(5);break;
                case KeyCode.F7: if(jeu.Groupe.etages>1)Choisir(Ensemble?retour:7);break;
                case KeyCode.UpArrow: case KeyCode.PageUp: jeu.AllerEtage(jeu.Etage+1);break;
                case KeyCode.DownArrow: case KeyCode.PageDown: jeu.AllerEtage(jeu.Etage-1);break;
                case KeyCode.RightArrow: jeu.Suivre(1);break;
                case KeyCode.LeftArrow: jeu.Suivre(-1);break;
                case KeyCode.H: jeu.masquer=!jeu.masquer; break;
                case KeyCode.G: jeu.graphiques=!jeu.graphiques; if(jeu.masquer){jeu.masquer=false;jeu.graphiques=true;}break;
                case KeyCode.I: jeu.details=!jeu.details; if(jeu.masquer){jeu.masquer=false;jeu.details=true;}break;
                case KeyCode.V: jeu.ChangerVitesse(jeu.vitesse==1?2:jeu.vitesse==2?5:jeu.vitesse==5?10:1);break;
                case KeyCode.P: tourne=!tourne;break;
                case KeyCode.T: zenith=!zenith;break;
                case KeyCode.F6: profondeur=!profondeur;break;
                case KeyCode.Space: if(!jeu.Apprendre)pause=!pause;break;
                case KeyCode.Home: zoom=1; Recentrer();break;
                case KeyCode.F10: jeu.DemanderArret();break;
            }
        }
        public void Commandes()
        {
            if(jeu.options.diagnostic)return;
            foreach(KeyCode k in Raccourcis)if(Input.GetKeyDown(k))Touche(k);
            if(Ensemble && Input.GetMouseButtonDown(0))
                OuvrirTuile(Input.mousePosition.x/Screen.width,1-Input.mousePosition.y/Screen.height);
            zoom=Mathf.Clamp(zoom*Mathf.Pow(.88f,Input.mouseScrollDelta.y),.36f,1.58f);
        }
        public void OuvrirTuile(float x,float y)
        {
            if(!Ensemble||x<0||x>=1||y<0||y>=1)return;
            jeu.AllerEtage((int)(y*Lignes)*Colonnes+(int)(x*Colonnes));
            Choisir(1);
        }
        public void Voler(Vector3 mouvement,float cap,float tangage)
        {
            if(plan!=5)return;
            lacet+=cap;
            inclinaison=Mathf.Clamp(inclinaison+tangage,-89.5f,89.5f);
            Vector3 p=cam.transform.position+cam.transform.right*mouvement.x+
                cam.transform.forward*mouvement.z+Vector3.up*mouvement.y;
            p.y=Mathf.Clamp(p.y,.08f,100);
            cam.transform.position=p;
        }
        // La cible peut désormais se trouver de chaque côté de la créature.
        // Fixer l'angle pour toute la tentative, en évitant les superpositions.
        public static Vector3 DirectionSuivi(Parcours trajet,Vector3 interieur)
        {
            var face=trajet.face*Vector3.forward;
            var profil=Vector3.Cross(Vector3.up,face);
            if(Vector3.Dot(profil,interieur)<0)profil=-profil;
            var choix=profil*.82f+face*.575f;
            if(Vector3.Dot(choix,interieur)<-.15f)choix=profil*.82f-face*.575f;
            var axe=(trajet.cible-trajet.depart).normalized;
            float alignement=Vector3.Dot(choix,axe);
            if(Mathf.Abs(alignement)>.78f)
            {
                var lat=Vector3.Cross(Vector3.up,axe);
                if(Vector3.Dot(lat,choix+interieur*.5f)<0)lat=-lat;
                choix=axe*(Mathf.Sign(alignement)*.76f)+lat*.65f;
            }
            return choix.normalized;
        }
        public static void Suivi(Parcours trajet,Vector3 interieur,Vector3 bassin,float aspect,
                                  out Vector3 position,out Vector3 vise)
        {
            var milieu=(bassin+trajet.cible)*.5f;
            float longueur=Vector3.Distance(bassin,trajet.cible);
            float recul=Mathf.Max(4.22f+.88f*Mathf.Max(0,longueur-1.35f),
                (longueur+.51f)*1.78f/Mathf.Min(1,aspect/(16f/9f)));
            position=milieu+DirectionSuivi(trajet,interieur)*recul+Vector3.up*1.41f;
            vise=milieu+Vector3.up*.845f;
        }
        public void Placer()
        {
            var a=jeu.Suivie;
            if(a.regles==null)return;
            float dt=Mathf.Min(.08f,Time.unscaledDeltaTime);
            var haut=Vector3.up;
            var centre=a.repere.position;
            var corps=a.corps.Position;
            var face=a.parcours.face*Vector3.forward;
            var profil=Vector3.Cross(haut,face);
            if(Vector3.Dot(profil,a.repere.forward)>0)profil=-profil;
            float rayon=jeu.terrains.rayon;
            float ouverture=0;
            Vector3 p=cam.transform.position;
            Vector3 vise=centre;
            float fov=40;
            bool aerien=plan==1||Ensemble;
            RenderSettings.fogDensity=aerien?.0023f:plan==2?.0072f:brume;
            cam.nearClipPlane=aerien?1.5f:plan==2?.35f:.044f;
            cam.cullingMask=Ensemble?0:Masque(jeu.Etage);
            cam.clearFlags=Ensemble?CameraClearFlags.SolidColor:fond;
            // Une coupe volontaire est instantanée. Le suivi amortit les secousses
            // du bassin et garde les pieds dans le champ lors des changements d'appui.
            var plat=new Vector3(corps.x,0,corps.z);
            if(coupe||dernierEpisode!=a.episode||Vector3.Distance(lisse,plat)>2.6f)lisse=plat;
            else lisse=Vector3.Lerp(lisse,plat,1-Mathf.Exp(-12f*dt));
            // Suivre doucement la descente du bassin. La caméra ne participe
            // ni à la physique ni aux observations reçues par le réseau.
            float sol=a.regles.libre ? Mathf.InverseLerp(.72f,.24f,corps.y-centre.y) : 0f;
            cadrageBas=coupe||dernierEpisode!=a.episode ? sol : Mathf.Lerp(cadrageBas,sol,1-Mathf.Exp(-9f*dt));
            dernierEpisode=a.episode;
            switch(plan)
            {
                case 1:
                case 7:
                    float r=rayon+5.25f;
                    float distance=2.1f*r;
                    float h=zenith?0:Ensemble&&Colonnes==3?.31f:.47f;
                    p=distance*new Vector3(0,Mathf.Sqrt(1-h*h),-h);
                    vise=Vector3.back*(zenith?0:r*.21f);
                    float aspect=Ensemble ? cam.aspect*Lignes/Colonnes : cam.aspect;
                    fov=2*Mathf.Atan(.536f/Mathf.Min(1,aspect))*Mathf.Rad2Deg;
                    break;
                case 2:
                    if(tourne&&!pause)
                    {
                        angle=Mathf.Repeat(angle+dt*6,360);
                        int nombre=jeu.Groupe.Effectif(jeu.Etage);
                        jeu.suivi=jeu.Groupe.Debut(jeu.Etage)+Mathf.RoundToInt(angle/360*nombre)%nombre;
                    }
                    p=haut*Mathf.Clamp(rayon*.365f,5.6f,11.5f);
                    vise=Quaternion.Euler(0,angle,0)*Vector3.forward*rayon+haut*.80f;
                    fov=2*Mathf.Atan(Mathf.Min(10.8f,rayon*.38f)/rayon)*Mathf.Rad2Deg;
                    break;
                case 3:
                    p=lisse+profil*(2.54f+.44f*cadrageBas)+haut*(.36f+.15f*cadrageBas);
                    vise=lisse+face*.12f+haut*(.525f-.105f*cadrageBas);
                    fov=29.2f;ouverture=1.1f;
                    break;
                case 4:
                    Suivi(a.parcours,-a.repere.forward,lisse,cam.aspect,out p,out vise);
                    vise-=haut*(.43f*cadrageBas);
                    fov=34.5f;ouverture=1.03f;
                    break;
                case 5:
                    if(!jeu.options.diagnostic)
                    {
                        bool rotation=Input.GetMouseButton(1);
                        float vitesse=Input.GetKey(KeyCode.LeftShift)?14f:Input.GetKey(KeyCode.LeftControl)?.72f:4.2f;
                        float droite=(Input.GetKey(KeyCode.D)?1:0)-((Input.GetKey(KeyCode.Q)||Input.GetKey(KeyCode.A))?1:0);
                        float avant=((Input.GetKey(KeyCode.Z)||Input.GetKey(KeyCode.W))?1:0)-(Input.GetKey(KeyCode.S)?1:0);
                        float vertical=(Input.GetKey(KeyCode.E)?1:0)-(Input.GetKey(KeyCode.C)?1:0);
                        Voler(dt*vitesse*Vector3.ClampMagnitude(new Vector3(droite,vertical,avant),1),
                            rotation?Input.GetAxisRaw("Mouse X")*2.7f:0,rotation?-Input.GetAxisRaw("Mouse Y")*2.7f:0);
                        p=cam.transform.position;
                    }
                    var orientation=Quaternion.Euler(inclinaison,lacet,0);
                    vise=p+orientation*Vector3.forward*Mathf.Max(.55f,Vector3.Distance(p,corps));
                    ouverture=.68f;
                    fov=45;
                    break;
            }
            if(plan==3||plan==4)
            {
                float y=p.y; p.y=0;
                p=Vector3.ClampMagnitude(p,34.45f);p.y=y;
            }
            cam.transform.position=p;
            cam.transform.rotation=aerien&&zenith?Quaternion.Euler(90,0,0):Quaternion.LookRotation(vise-p,haut);
            cam.fieldOfView=Mathf.Clamp(fov*zoom,9f,94);
            optique.distance=Vector3.Distance(p,vise);
            optique.ouverture=profondeur?ouverture:0;
            coupe=false;
            orientationLiasse=Liasse.Orientation(cam.transform);
        }

        // Une seule caméra auxiliaire réutilisée par étage. Les vignettes se
        // partagent les pixels de la fenêtre, sans dupliquer la forêt ni la physique.
        public void RendreEnsemble()
        {
            if(!Ensemble)
            {
                if(mosaique)LibererImage();
                return;
            }
            int l=Mathf.Max(1,cam.pixelWidth/Colonnes), h=Mathf.Max(1,cam.pixelHeight/Lignes);
            if(!vignette)
            {
                var o=new GameObject("Vue des étages");
                vignette=o.AddComponent<Camera>();
                vignette.enabled=false;
            }
            if(!mosaique||mosaique.width!=l*Colonnes||mosaique.height!=h*Lignes)
            {
                LibererImage();
                mosaique=new RenderTexture(l*Colonnes,h*Lignes,0,RenderTextureFormat.ARGBHalf);
                mosaique.Create();
                for(int i=0;i<clairieres.Length;i++)
                {
                    if(i==1 && jeu.Groupe.total%jeu.Groupe.etages==0)break;
                    clairieres[i]=new RenderTexture(l,h,0,RenderTextureFormat.ARGBHalf);
                    clairieres[i].Create();
                }
                focaleFond=-1;
                optique.ensemble=mosaique;
            }
            var tuile=RenderTexture.GetTemporary(l,h,24,RenderTextureFormat.ARGBHalf);
            float ombres=QualitySettings.shadowDistance;
            var precedente=RenderTexture.active;
            try
            {
                vignette.CopyFrom(cam);
                vignette.enabled=false;
                vignette.allowMSAA=false;
                vignette.depthTextureMode=DepthTextureMode.None;
                vignette.aspect=(float)l/h;
                vignette.transform.SetPositionAndRotation(cam.transform.position,cam.transform.rotation);
                // Dessiner la forêt et les pistes fixes avec anticrénelage uniquement
                // en cas de nouveau cadrage. Les agents et les liasses restent en direct.
                if(focaleFond!=cam.fieldOfView||verticalFond!=zenith||!clairieres[0].IsCreated())
                {
                    var fixe=RenderTexture.GetTemporary(l,h,24,RenderTextureFormat.ARGBHalf,
                        RenderTextureReadWrite.Default,QualitySettings.antiAliasing);
                    try
                    {
                        vignette.allowMSAA=true;
                        vignette.targetTexture=fixe;
                        vignette.clearFlags=fond;
                        for(int i=0;i<clairieres.Length;i++)
                        {
                            if(!clairieres[i])break;
                            int e=i==0?0:jeu.Groupe.etages-1;
                            vignette.cullingMask=decor|(1<<Piste(e));
                            vignette.Render();
                            Graphics.Blit(fixe,clairieres[i]);
                        }
                    }
                    finally
                    {
                        vignette.targetTexture=null;
                        vignette.allowMSAA=false;
                        RenderTexture.ReleaseTemporary(fixe);
                    }
                    focaleFond=cam.fieldOfView;
                    verticalFond=zenith;
                }
                // En survol, conserver les ombres de contact peintes sous les
                // pieds. Les ombres de la forêt figurent déjà dans l'image fixe.
                QualitySettings.shadowDistance=0;
                vignette.targetTexture=tuile;
                vignette.clearFlags=CameraClearFlags.Depth;
                for(int e=0;e<jeu.Groupe.etages;e++)
                {
                    var arriere=clairieres[jeu.Groupe.Effectif(0)-jeu.Groupe.Effectif(e)];
                    Graphics.CopyTexture(arriere,0,0,tuile,0,0);
                    vignette.cullingMask=1<<Couche(e);
                    vignette.Render();
                    Graphics.CopyTexture(tuile,0,0,0,0,l,h,mosaique,0,0,(e%Colonnes)*l,(Lignes-1-e/Colonnes)*h);
                }
            }
            finally
            {
                RenderTexture.active=precedente;
                QualitySettings.shadowDistance=ombres;
                vignette.targetTexture=null;
                RenderTexture.ReleaseTemporary(tuile);
            }
        }
        void LibererImage()
        {
            if(optique)optique.ensemble=null;
            if(!mosaique)return;
            mosaique.Release();
            Object.Destroy(mosaique);
            mosaique=null;
            for(int i=0;i<clairieres.Length;i++)if(clairieres[i])
            {
                clairieres[i].Release();
                Object.Destroy(clairieres[i]);
                clairieres[i]=null;
            }
        }
        public void Fermer()
        {
            LibererImage();
            survol.Dispose();
            if(vignette)Object.Destroy(vignette.gameObject);
        }
    }
}
