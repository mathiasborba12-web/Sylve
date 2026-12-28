using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Unity.MLAgents;

namespace Sylve
{
    [DefaultExecutionOrder(-200)]
    public sealed class Simulation : MonoBehaviour
    {
        [Header("Scène")]
        public GameObject apercu;
        public Camera cameraJeu;
        public RessourcesSylve palette;
        [Header("Mode Play dans l'éditeur")]
        public Options options=new Options();
        [NonSerialized] public Arene[] arenes;
        [NonSerialized] public Politique reseau;
        [NonSerialized] public Terrains terrains;
        [NonSerialized] public Cursus cursus;
        [NonSerialized] public Journal journal;
        [NonSerialized] public Cadrage cadrage;
        [NonSerialized] public bool masquer,details,graphiques,fermeture;
        [NonSerialized] public readonly Courbes courbes=new Courbes();
        [NonSerialized] public int suivi;
        [NonSerialized] public long tours,decisions;
        [NonSerialized] public float ips,ratio,vitesse;
        public bool Apprendre => options.mode=="entrainer";
        public bool Comparer => options.mode=="comparer";
        public bool TempsHistorique { get; private set; }
        public Arene Suivie => arenes==null?null:arenes[suivi];
        public Repartition Groupe => terrains.groupe;
        public int Etage => Groupe.Etage(suivi);
        double retard,derniereMesure;
        long derniereSimulation;
        int images;
        bool pret,quitter,academy;
        readonly ParallelOptions calcul=new ParallelOptions {MaxDegreeOfParallelism=4};
        [NonSerialized]public double commandesMs,physiqueMs,bilansMs;
        SimulationMode ancienneSimulation;

        public static void Performance(bool leger)
        {
            QualitySettings.vSyncCount=0;
            QualitySettings.antiAliasing=leger?2:4;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowResolution=leger?ShadowResolution.Medium:ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance=leger?36:78;
            QualitySettings.shadowCascades=leger?2:4;
            QualitySettings.shadowCascade4Split=new Vector3(.049f,.164f,.42f);
            QualitySettings.shadowProjection=ShadowProjection.StableFit;
            QualitySettings.pixelLightCount=leger?1:2;
            QualitySettings.skinWeights=SkinWeights.FourBones;
        }
        void Start()
        {
            ancienneSimulation=Physics.simulationMode;
            try { Demarrer(); }
            catch(Exception e) { Echec(e); }
        }
        // Lire le neuvième coefficient sans modifier les données sérialisées
        // de la scène. Un ancien profil sans cette entrée donne exactement 0.
        [Serializable] struct PoidsSession { public float face; }
        [Serializable] struct ReglageSession { public PoidsSession poids; public int parcoursFixe; }

        void Demarrer()
        {
            string[] args=Environment.GetCommandLineArgs();
            int pos=Array.IndexOf(args,"--session");
            if(pos>=0)
            {
                options=new Options();
                // Un ancien fichier sans temps conserve le barème historique.
                // Un zéro explicite désactive entièrement le coût de la durée.
                options.poids.velocite=0;
                options.poids.temps=float.NaN;
                string session=File.ReadAllText(args[pos+1]);
                JsonUtility.FromJsonOverwrite(session,options);
                var supplement=JsonUtility.FromJson<ReglageSession>(session);
                options.poids.face=supplement.poids.face;
                options.parcoursFixe=supplement.parcoursFixe;
                TempsHistorique=float.IsNaN(options.poids.temps);
                if(TempsHistorique)options.poids.temps=0;
            }
            else if(options.mode=="observer")
                options.graine=Environment.TickCount & int.MaxValue;
            if(options.Libre)
            {
                // Aller directement aux cibles variées et neutraliser aussi
                // les anciens coûts si un fichier a été écrit à la main.
                options.etape=2;
                options.poids.equilibre=options.poids.face=options.poids.glissement=options.poids.effort=0;
                TempsHistorique=false;
            }
            if(options.parcoursFixe!=0)
            {
                if(options.mode!="observer" || options.etape!=2 || options.parcoursFixe<1 || options.parcoursFixe>48)
                    throw new InvalidDataException("Le parcours fixe est réservé à l’observation des cibles variées et du déplacement libre.");
                suivi=(options.parcoursFixe-1)%options.arenes;
            }
            if(!float.IsFinite(options.poids.face)||options.poids.face<0||options.poids.face>3)
                throw new InvalidDataException("Face à la cible doit être compris entre 0 et 3.");
            if(!float.IsFinite(options.poids.temps)||options.poids.temps<0||options.poids.temps>2)
                throw new InvalidDataException("La pénalité de temps doit être comprise entre 0 et 2 points par seconde.");
            if(options.arenes<1||options.arenes>Options.MaxArenes||options.etape<0||options.etape>2)
                throw new InvalidDataException("Vérifier le nombre d'arènes et le palier.");
            if(options.groupeTurbo!=0&&(!Apprendre||!options.sansRendu||options.groupeTurbo>Options.MaxArenes||
                options.premierAgent<0||options.premierAgent+options.arenes>options.groupeTurbo))
                throw new InvalidDataException("Répartition Turbo incorrecte.");
            if(!Apprendre&&!Comparer&&options.mode!="observer")throw new InvalidDataException("Mode inconnu.");
            if(Comparer)
            {
                options.exploration=0; options.etape=2; options.sansRendu=true;
                options.episodes=Array.Empty<int>();
            }
            masquer=options.sansInterface;details=options.pedagogie;graphiques=options.graphiques;
            ChangerVitesse(options.vitesse);
            decisions=options.decisionsDepart;
            Application.runInBackground=true;
            Application.targetFrameRate=options.diagnostic||options.sansRendu?-1:120;
            Performance(options.leger);
            Physics.simulationMode=SimulationMode.Script;
            Time.fixedDeltaTime=Regles.Dt;
            apercu.SetActive(false);
            cameraJeu.enabled=!options.sansRendu;
            if(Apprendre)
            {
                var academie=Academy.Instance;
                academie.AutomaticSteppingEnabled=false;
                if(!academie.IsCommunicatorOn)throw new InvalidOperationException("La liaison avec Python n'a pas démarré.");
                academy=true;
                academie.AgentPreStep+=DemanderActions;
            }
            else
            {
                var octets=string.IsNullOrEmpty(options.modele)?Resources.Load<TextAsset>("Initial").bytes:File.ReadAllBytes(options.modele);
                reseau=new Politique(octets);
            }
            cursus=new Cursus(options);
            journal=new Journal(this);
            terrains=new Terrains(transform,options.arenes);
            arenes=new Arene[options.arenes];
            for(int i=0;i<arenes.Length;i++)arenes[i]=new Arene(this,i);
            if(!options.sansRendu)
            {
                cadrage=new Cadrage(this);
                gameObject.AddComponent<Affichage>().jeu=this;
                if(options.diagnostic)gameObject.AddComponent<ControleTournage>().jeu=this;
            }
            derniereMesure=Time.realtimeSinceStartupAsDouble;
            pret=true;
            Debug.Log($"SYLVE | {options.mode} • {options.arenes} arènes • Unity {Application.unityVersion} • {SystemInfo.graphicsDeviceName} • {Screen.width} x {Screen.height}");
        }
        void DemanderActions(int _)
        {
            foreach(var arene in arenes)arene.agent.RequestDecision();
        }
        void Pas()
        {
            double debut=options.diagnostic?Time.realtimeSinceStartupAsDouble:0;
            if(tours%Regles.Periode==0)
            {
                foreach(var arene in arenes)arene.DebutIntervalle();
                if(Apprendre)
                {
                    journal.SynchroniserCursus();
                    Academy.Instance.EnvironmentStep();
                    if(journal.Cloture){Fermer();return;}
                    // Lors de la toute première négociation, Python peut demander une
                    // réinitialisation globale avant d'envoyer sa première commande.
                    if(Academy.Instance.StepCount==0 || !arenes[0].commandeRecue)return;
                }
                else
                {
                    if(Groupe.etages>1)Parallel.For(0,arenes.Length,calcul,i=>arenes[i].Evaluer());
                    else foreach(var arene in arenes)arene.Evaluer();
                    foreach(var arene in arenes)if(arene.decisionLocale)arene.Commander();
                }
                foreach(var arene in arenes)if(arene.commandeRecue&&!arene.fermee)decisions++;
            }
            double moteur=options.diagnostic?Time.realtimeSinceStartupAsDouble:0;
            terrains.Simuler();
            double bilan=options.diagnostic?Time.realtimeSinceStartupAsDouble:0;
            tours++;
            foreach(var arene in arenes)arene.ApresPhysique();
            if(options.diagnostic)
            {
                commandesMs+=(moteur-debut)*1000;
                physiqueMs+=(bilan-moteur)*1000;
                bilansMs+=(Time.realtimeSinceStartupAsDouble-bilan)*1000;
            }
            if(Comparer&&journal.termines>=options.essais)Fermer();
        }
        void Update()
        {
            if(!pret||quitter)return;
            try
            {
                cadrage?.Commandes();
                // Les accélérations changent le nombre de pas par image. Même loi
                // de commande et même pas de 10 ms pour les prises à vitesse réelle.
                if(options.sansRendu)
                {
                    for(int i=0;i<20&&!quitter;i++)Pas();
                }
                else
                {
                    retard=cadrage.pause?0:Math.Min(.24,retard+Math.Min(.075,Time.unscaledDeltaTime)*vitesse);
                    // Si le PC est chargé, rendre une image avant de poursuivre
                    // le rattrapage. Chaque pas garde sa durée et tous ses agents.
                    double limite=Time.realtimeSinceStartupAsDouble+(vitesse==1?.019:.052);
                    while(retard+1e-8>=Regles.Dt&&!quitter)
                    {
                        Pas();
                        retard-=Regles.Dt;
                        if(Groupe.etages>1 && Time.realtimeSinceStartupAsDouble>=limite)
                        {
                            retard=Math.Min(retard,Regles.Dt);
                            break;
                        }
                    }
                    cadrage.Placer();
                    foreach(var arene in arenes)arene.Afficher(cadrage.Ensemble||arene.etage==Etage);
                    cadrage.RendreEnsemble();
                    if(Application.isFocused && Cursor.visible==masquer)Cursor.visible=!masquer;
                }
                images++;
                double maintenant=Time.realtimeSinceStartupAsDouble;
                double duree=maintenant-derniereMesure;
                if(duree>.55)
                {
                    ips=(float)(images/duree);
                    ratio=(float)((tours-derniereSimulation)*Regles.Dt/duree);
                    derniereMesure=maintenant;
                    derniereSimulation=tours;
                    images=0;
                }
                journal.MettreAJour();
            }
            catch(Exception e) {Echec(e);}
        }
        public void ChangerVitesse(float x)
        {
            vitesse=x==10?10:x==5?5:x==2?2:x==.25f && options.mode=="observer"?.25f:1;
            retard=0;
        }
        public void Suivre(int delta)
        {
            suivi=(suivi+arenes.Length+delta)%arenes.Length;
            cadrage.Recentrer();
        }
        public void AllerEtage(int etage)
        {
            if(Groupe.etages==1)return;
            suivi=Groupe.Correspondant(suivi,(etage+Groupe.etages)%Groupe.etages);
            cadrage.Recentrer();
        }
        public void DemanderArret()
        {
            fermeture=true;
            if(Apprendre)journal.DemanderArret();
            else Fermer();
        }
        public void Fermer(int code=0)
        {
            quitter=true;
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
            #else
            Application.Quit(code);
            #endif
        }
        void Echec(Exception e)
        {
            Debug.LogException(e);
            try
            {
                if(!string.IsNullOrEmpty(options.dossier)) Journal.Ecrire(Path.Combine(options.dossier,"erreur-unity.txt"),e.ToString());
            }
            finally { Fermer(3); }
        }
        void OnApplicationQuit()
        {
            quitter=true;
            if(Apprendre&&journal!=null)journal.DemanderArret();
        }
        void OnDestroy()
        {
            if(!options.sansRendu)Cursor.visible=true;
            if(academy&&Academy.IsInitialized)Academy.Instance.AgentPreStep-=DemanderActions;
            journal?.Dispose();
            courbes.Dispose();
            cadrage?.Fermer();
            if(!quitter)terrains?.Fermer();
            Physics.simulationMode=ancienneSimulation;
        }
    }
}
