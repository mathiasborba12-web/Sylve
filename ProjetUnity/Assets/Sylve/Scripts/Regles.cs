using System;
using System.Collections.Generic;

namespace Sylve
{
    // Les coefficients sont lus une seule fois à l'ouverture de la session.
    [Serializable]
    public sealed class Coefficients
    {
        public float equilibre = 1.0f, progression = 3.0f, velocite = .50f, reussite = 6.0f;
        public float chute = 2.0f, glissement = 0.45f, effort = 0.08f, temps = 0.05f;
        // Les sessions antérieures au bonus d’orientation valent zéro.
        // Paramètre de session lu par Simulation. Le format de la scène
        // existante reste inchangé pour les lecteurs Windows déjà distribués.
        [NonSerialized] public float face;
        public float Appliquer(Bilan b) =>
            equilibre * b.equilibre + progression * b.progression + reussite * b.reussite
            - chute * b.chute - glissement * b.glissement - effort * b.effort + velocite * b.velocite
            - temps * b.temps + face * b.face;
    }

    [Serializable]
    public class Options
    {
        public const int ParEtage=16, MaxArenes=4*ParEtage;
        // Variante de tâche, distincte du cursus de marche et des barèmes historiques.
        public const int ReglesLibres=4;
        public bool Libre => regles==ReglesLibres;
        [NonSerialized] public int parcoursFixe; // Observation uniquement, de 1 à 48.
        public string mode = "observer", nom = "Premiers appuis", dossier = "", modele = "";
        public int arenes = ParEtage, graine = 1701, etape = 0, essais = 48, camera = 4;
        public int regles, premierAgent, groupeTurbo;
        public long decisionsDepart;
        public float vitesse = 1, exploration = 0.35f;
        public bool leger, sansInterface, pedagogie = true, graphiques, sansRendu, diagnostic, horsEcran;
        public Coefficients poids = new Coefficients();
        public int[] historique = Array.Empty<int>();
        public int[] episodes = Array.Empty<int>();
        public int[] parEtape = Array.Empty<int>();
    }

    // Répartir les agents à une unité près pour éviter un étage presque vide.
    // Les identifiants globaux restent consécutifs, y compris si l'effectif change.
    public sealed class Repartition
    {
        public readonly int total, etages;
        public Repartition(int nb)
        {
            if(nb<1 || nb>Options.MaxArenes)throw new ArgumentOutOfRangeException(nameof(nb));
            total=nb;
            etages=(nb+Options.ParEtage-1)/Options.ParEtage;
        }
        public int Debut(int etage) => etage*(total/etages)+Math.Min(etage,total%etages);
        public int Effectif(int etage) => Debut(etage+1)-Debut(etage);
        public int Etage(int indice)
        {
            for(int e=1;e<etages;e++)if(indice<Debut(e))return e-1;
            return etages-1;
        }
        public int Place(int indice) => indice-Debut(Etage(indice));
        public int Correspondant(int indice,int etage) => Debut(etage)+Math.Min(Place(indice),Effectif(etage)-1);
    }

    [Serializable]
    public struct Bilan
    {
        public float equilibre, progression, velocite, reussite, chute, glissement, effort, temps, face;
        public static Bilan operator +(Bilan x, Bilan y) => new Bilan
        {
            equilibre=x.equilibre+y.equilibre, progression=x.progression+y.progression,
            reussite=x.reussite+y.reussite, chute=x.chute+y.chute,
            glissement=x.glissement+y.glissement, effort=x.effort+y.effort,
            velocite=x.velocite+y.velocite, temps=x.temps+y.temps, face=x.face+y.face
        };
    }

    public enum Fin { Aucune, Reussite, Chute, Sortie, Temps, Blocage }
    public struct Mesure
    {
        public float distance, rayon, hautBassin, hautTete, verticalite, vitesseChute;
        public float glisse, effort, vitessePlane, cheminPieds;
        public float vitesseAvant, vitesseLaterale, vitesseVerticale, orientation, amorce;
        public float angleCible, angleOrigine;
        public int pas;
        public bool appui, contactCorps;
    }

    // Calcul isolé de la scène, également exercé par les tests de contre-exemples.
    public sealed class Regles
    {
        public const int Hertz=100, Periode=5, Confirmation=35;
        public const float Dt=1f/Hertz, Rayon=5f, Proche=0.38f, VitesseReference=1.5f;
        public static readonly int[] Durees = {4,8,12};
        public static readonly string[] Titres = {"Équilibre","Premiers pas","Cibles variées"};
        public readonly int niveau;
        public readonly bool tempsHistorique;
        public readonly bool marche, libre;
        public int contactsCorps { get; private set; }
        public float TempsCorps => contactsCorps*Dt;
        public float AvanceAuSol { get; private set; }
        public int Limite => marche && niveau==0 ? 2 : Durees[niveau];
        public const float VitesseMarche=.65f;
        int derniersPas, dernierAppui;
        float meilleureVitesse, meilleureApproche, transfert;
        public readonly float angleDepart;
        public float AngleCible { get; private set; }
        public float Pivot { get; private set; }
        public float MeilleurPivot { get; private set; }
        public float DansAxe { get; private set; }
        float recordCredit, trajetAligne;
        // Une courte confirmation permet de distinguer un pivot maîtrisé
        // d’un passage à travers le bon angle pendant une rotation continue.
        int instantsFace;
        float pivotConfirme;
        public const int MaintienCap=20;
        public const float Cone=20f, SortieCone=45f, PartConfirmee=.15f;
        public bool CibleCourte => marche && niveau==1 && depart<=.74f;
        public int PasNecessaires => CibleCourte ? 1 : 2;
        public readonly float depart;
        public int tours, stables, maintien;
        public Fin fin;
        public float Distance, Credit, DernierDelta;
        public float VitesseVersCible => DernierDelta/Dt;
        float avanceMax, avancePonderee;
        public float Progression => depart-Distance;
        public Bilan total;
        public float Temps => tours*Dt;
        public float Stabilite => stables / (float)Math.Max(tours,1);
        public Regles(int niveau, float distance, bool tempsHistorique=false, bool marche=false, float angleDepart=0, bool libre=false)
        {
            this.libre=libre;
            this.niveau=libre?2:niveau;
            this.tempsHistorique=!libre && tempsHistorique;
            this.marche=!libre && marche;
            depart=Distance=distance;
            this.angleDepart=AngleCible=angleDepart;
        }
        static float Sat(float x) => Math.Max(0, Math.Min(1,x));

        // Écart horizontal du bassin et de la cible. La tête et les mouvements
        // verticaux ne suffisent pas à obtenir ce bonus. 0° de face, 180° de dos.
        public static float EcartCap(float avantX,float avantZ,float cibleX,float cibleZ)
        {
            if(avantX*avantX+avantZ*avantZ<.00001f || cibleX*cibleX+cibleZ*cibleZ<.000001f)return 180;
            double croix=(double)avantX*cibleZ-(double)avantZ*cibleX;
            double scalaire=(double)avantX*cibleX+(double)avantZ*cibleZ;
            return (float)(Math.Atan2(Math.Abs(croix),scalaire)*(180.0/Math.PI));
        }

        // Les points sont des différences de crédit, jamais un salaire par seconde.
        // Un pivot se voit immédiatement, même avant le premier pas. Les mètres
        // supplémentaires doivent provenir de vrais appuis en direction de la balle.
        void FaceCible(Mesure m,bool porte,ref Bilan b)
        {
            AngleCible=m.angleCible;
            porte=porte && fin!=Fin.Chute && fin!=Fin.Sortie;
            float metres=Math.Max(0,Credit);
            // Comparer aussi au rayon de départ. Se déplacer latéralement sans
            // tourner le bassin ne donne pas les points du pivot. Une fois dans
            // la zone d’arrivée, il n’y a plus à poursuivre une direction instable.
            if(m.distance>Proche)
            {
                float rapprochement=angleDepart-Math.Max(m.angleCible,m.angleOrigine);
                float valeur=Sat(rapprochement/180f);
                Pivot=porte?valeur:Math.Min(Pivot,valeur);
                MeilleurPivot=Math.Max(MeilleurPivot,Pivot);
                if(porte && m.angleCible<=Cone && m.vitessePlane<1.15f)
                {
                    if(++instantsFace>=MaintienCap)
                        pivotConfirme=Math.Max(pivotConfirme,PartConfirmee*Pivot);
                }
                else instantsFace=0;
                // Une rotation du bassin pendant la chute ne doit pas annuler
                // le cap tenu en appui. En revanche, repartir à plus de 45°
                // en appui l’annule. Les passages répétés ne s’additionnent pas.
                if(porte && m.angleCible>SortieCone)pivotConfirme=0;
                Pivot=Math.Max(Pivot,pivotConfirme);
            }
            if(metres>recordCredit)
            {
                // Credit ne peut augmenter qu’en appui stable. Ne compter qu’une
                // fois chaque nouveau mètre, même en cas d’aller-retour.
                float cos=Math.Max(0,(float)Math.Cos(AngleCible*(Math.PI/180.0)));
                trajetAligne+=(metres-recordCredit)*cos*cos;
                recordCredit=metres;
            }
            DansAxe=recordCredit>0?trajetAligne*Sat(metres/recordCredit):0;
            // Même si le pas suivant échoue, reconnaître un vrai pivot tenu.
            // Le solde est nul en sortie. Une chute annule tout le trajet.
            // À l’arrêt, il faut 10 cm crédités pour conserver la prime entière.
            if(fin==Fin.Sortie)Pivot=DansAxe=0;
            else if(fin!=Fin.Aucune)Pivot=Math.Max(pivotConfirme,Pivot*Sat(metres/.10f));
            b.face=(Pivot+DansAxe)-total.face;
        }

        float PrimeVitesse(bool appuiStable)
        {
            // Une intégrale de la vitesse seule redonnerait la distance.
            // Pondérer chaque nouveau mètre par la vitesse de rapprochement
            // distingue deux marches de même longueur à des allures différentes.
            float avance=depart-Math.Max(Proche,Distance);
            if(avance>avanceMax)
            {
                if(appuiStable)
                    avancePonderee+=(avance-avanceMax)*Sat(VitesseVersCible/VitesseReference);
                avanceMax=avance;
            }
            // Seule la fraction validée par les pas reste acquise. Le recul
            // la réduit, et une chute ou une sortie annule tout le bonus.
            return avanceMax>0 ? avancePonderee*Sat(Credit/avanceMax) : 0;
        }

        // V3. Le rapprochement du bassin et le pied qui se lève donnent un
        // signal avant le premier contact. Seuls les pas vers la cible
        // convertissent cette avance provisoire en progression durable.
        void VersLaBalle(Mesure m, bool porte, float qualite, ref Bilan b)
        {
            float restant=depart-Proche;
            float gain=Math.Min(Progression,restant);
            float plafond=Math.Min(m.pas*.68f,m.cheminPieds*1.35f);
            // Bornage du recul. Une chute arrière ne doit pas masquer tous
            // les indices sur la qualité des appuis qui la précèdent.
            float acquis=Math.Max(-.15f,Math.Min(gain,plafond));
            if(!porte && acquis>Credit)acquis=Credit;
            bool echec=fin==Fin.Chute||fin==Fin.Sortie;
            if(echec)acquis=Math.Min(acquis,0);
            Credit=acquis;
            float traction=Sat(1-(m.glisse-.06f)/.32f);
            float tenue=m.appui && !m.contactCorps ? qualite*traction*Sat((1.45f-m.vitesseChute)/.60f) : 0;
            float attente=(tours-dernierAppui)*Dt;
            float delai=Sat((1.30f-attente)/.60f);
            float avance=0;
            if(fin==Fin.Aucune)
            {
                float bassin=Sat((gain-Math.Max(0,Credit))/.19f)*.035f;
                float pied=Sat(m.amorce/.16f)*.22f;
                avance=(bassin+pied)*tenue*delai;
            }
            b.progression=Credit+avance-total.progression;

            // Vitesse moyenne des segments, face à la balle, sur les nouveaux
            // mètres uniquement. Un aller-retour ne crée pas de nouveaux mètres.
            if(gain>meilleureApproche)
            {
                float v=VitesseMarche;
                float erreur=m.vitesseAvant-v;
                float ecart=erreur*erreur+m.vitesseLaterale*m.vitesseLaterale+
                            .25f*m.vitesseVerticale*m.vitesseVerticale;
                float proche=Sat(1-ecart/(v*v));
                float accord=proche*proche*Sat(.5f+.5f*m.orientation);
                meilleureVitesse+=(gain-meilleureApproche)*accord*tenue;
                meilleureApproche=gain;
            }
            float valide=Math.Max(0,Credit);
            if(fin==Fin.Aucune)valide+=Math.Min(.16f,Math.Max(0,gain-valide))*delai;
            float vitesse=meilleureApproche>0 ? meilleureVitesse*Sat(valide/meilleureApproche) : 0;
            b.velocite=vitesse-total.velocite;
            // Un appui immobile ne suffit plus. Laisser un délai de transfert
            // de charge et le temps de s'arrêter dans le cercle de la balle.
            float inaction=maintien>0?0:Sat((attente-.60f)/.55f);
            b.equilibre=(.24f*(qualite-1)-.24f*inaction)*Dt;
            // Un premier transfert de charge vérifié reçoit au plus 0,40.
            // Seul le rapprochement porté permet de gagner le complément.
            // Aucun cumul sur les allers-retours ou les appuis répétés.
            float pose=.40f*Sat(m.cheminPieds/.08f);
            if(porte && !echec)
            {
                pose+=.65f*Sat(Credit/.15f);
                if(m.pas>=2)pose+=.35f*Sat(Credit/.32f);
            }
            if(m.pas>0 && pose>transfert && !echec)
            {
                b.equilibre+=pose-transfert;
                transfert=pose;
            }
            // Un retour au départ ne doit pas laisser de prime d'appui.
            if(fin!=Fin.Aucune)b.equilibre-=transfert*(1-Sat(gain/.10f));
        }

        // Course libre. Le bassin peut avancer au sol, en appui sur les mains,
        // en roulant, en sautant ou à pied. Aucun test de posture ou de pas.
        Bilan CourseLibre(Mesure m)
        {
            var b=new Bilan();
            if(m.rayon>Rayon)fin=Fin.Sortie;
            else if(Distance<=Proche)fin=Fin.Reussite;
            else if(tours>=Hertz*Limite)fin=Fin.Temps;
            // Une variation signée enlève le gain d’un aller-retour. Arrêter la
            // mesure au bord de la cible évite de payer un dépassement de 10 ms.
            Credit=depart-Math.Max(Proche,Distance);
            if(fin==Fin.Sortie)Credit=Math.Min(0,Credit);
            b.progression=Credit-total.progression;
            b.temps=Temps-total.temps;
            if(fin==Fin.Reussite)
            {
                b.reussite=1;
                // Vitesse moyenne utile jusqu’au premier passage. À départ
                // identique, arriver plus tôt rapporte toujours davantage.
                b.velocite=Math.Max(0,depart-Proche)/Temps;
            }
            if(fin==Fin.Sortie)b.chute=1;
            total+=b;
            return b;
        }

        public Bilan Avancer(Mesure m)
        {
            if(fin!=Fin.Aucune) return default;
            tours++;
            DernierDelta=Distance-m.distance;
            Distance=m.distance;
            // Mesure descriptive indépendante du barème. Un ou plusieurs
            // contacts hors pieds sur la même trame ne comptent qu’une fois.
            if(m.contactCorps){contactsCorps++;AvanceAuSol+=DernierDelta;}
            var b=new Bilan();
            bool tombe=m.contactCorps || m.hautBassin<0.51f || m.hautTete<0.93f || m.verticalite<0.42f;
            bool vertical=m.verticalite>=0.76f && m.hautBassin>0.67f && m.hautTete>1.18f;
            bool porte=vertical && m.appui && m.glisse<0.30f && m.vitesseChute<1.3f;
            if(porte) stables++;
            if(libre)return CourseLibre(m);
            bool aTemps=tours>=Hertz*Limite;
            if(marche && m.pas>derniersPas){derniersPas=m.pas;dernierAppui=tours;}
            if(tombe) fin=Fin.Chute;
            else if(m.rayon>Rayon) fin=Fin.Sortie;
            else if(niveau==0 && aTemps && Stabilite>=0.85f && porte) fin=Fin.Reussite;
            else if(niveau!=0)
            {
                bool arrive=porte && m.distance<=Proche && m.vitessePlane<1.15f
                    && m.pas>=PasNecessaires && m.cheminPieds>=0.55f*(depart-Proche);
                // Quelques centièmes de contact irrégulier ne détruisent
                // pas une réception. Perdre la zone ou se pencher la réinitialise.
                maintien=arrive ? maintien+1 :
                    marche && vertical && m.distance<=Proche && m.vitessePlane<1.15f ?
                    Math.Max(0,maintien-2) : 0;
                if(maintien>=(CibleCourte?20:Confirmation)) fin=Fin.Reussite;
                else if(marche && !arrive && tours-dernierAppui>=(niveau==1?260:380))fin=Fin.Blocage;
            }
            if(aTemps && fin==Fin.Aucune) fin=Fin.Temps;
            float qualite=Sat((m.verticalite-0.50f)*2)*Sat((m.hautBassin-0.52f)/0.31f);
            if(niveau==0)
            {
                // Debout et en appui. Plusieurs secondes de stabilité sont nécessaires.
                b.equilibre=(qualite*(m.appui?1:0.25f)-0.25f)*Dt;
            }
            else if(marche)
            {
                VersLaBalle(m,porte,qualite,ref b);
                FaceCible(m,porte,ref b);
            }
            else
            {
                // Variation du potentiel de distance. Le crédit positif est borné par les
                // déplacements de vrais pieds levés puis reposés en alternance.
                // Le crédit est retiré lors d'une chute, d'une sortie ou d'un recul.
                float plafond=Math.Min(m.pas*0.76f, m.cheminPieds*1.25f);
                float suivant=Math.Min(Progression, plafond);
                if(!porte && suivant>Credit) suivant=Credit;
                if(fin==Fin.Chute || fin==Fin.Sortie) suivant=Math.Min(0,suivant);
                b.progression=suivant-Credit;
                Credit=suivant;
                b.velocite=PrimeVitesse(porte && m.glisse<.10f)-total.velocite;
                // Avant le curseur Temps, la marche incluait un coût fixe dans
                // Équilibre. Seules les sauvegardes de cette époque le conservent.
                b.equilibre=(0.22f*(qualite-1)-(tempsHistorique ? .045f : 0f))*Dt;
            }
            // Part de seconde simulée propre à cette arène. La différence des
            // temps cumulés évite la dérive sur un épisode de 1 200 pas.
            if(!tempsHistorique) b.temps=Temps-total.temps;
            b.effort=Math.Max(0,m.effort)*Dt;
            b.glissement=Math.Max(0,m.glisse-0.025f)*Dt;
            if(fin==Fin.Reussite) b.reussite=1;
            if(fin==Fin.Chute || fin==Fin.Sortie) b.chute=1;
            total+=b;
            return b;
        }
    }

    [Serializable]
    public sealed class Cursus
    {
        public int etape;
        public int[] historique = Array.Empty<int>();
        public int[] episodes = Array.Empty<int>();
        public int[] parEtape = new int[3];
        readonly bool marche;
        public int Taille => etape==0 ? (marche?64:96) : 128;
        public float Seuil => marche ? (etape==0?.65f:.50f) : (etape==0?.80f:.65f);
        public float Taux
        {
            get {
                int s=0; foreach(int ok in historique) if(ok>0)s++;
                return s/(float)Math.Max(1,historique.Length);
            }
        }
        public Cursus(Options options)
        {
            marche=options.regles==3;
            etape=options.Libre?2:options.etape;
            historique=options.historique ?? Array.Empty<int>();
            // Conserver les compteurs d'une arène même si elle est désactivée
            // entre deux sessions de la même expérience.
            int capacite=Math.Max(Options.ParEtage,Math.Max(options.arenes,options.episodes?.Length??0));
            episodes=new int[Math.Min(Options.MaxArenes,capacite)];
            if(options.episodes!=null) Array.Copy(options.episodes,episodes,Math.Min(episodes.Length,options.episodes.Length));
            if(options.parEtape!=null && options.parEtape.Length==3) Array.Copy(options.parEtape,parEtape,3);
        }
        public bool Consigner(Regles regles)
        {
            parEtape[regles.niveau]++;
            if(regles.niveau!=etape) return false;
            var q=new Queue<int>(historique);
            // 2 représente une réussite sur un parcours qui impose au moins
            // deux pas. Le taux de réussite compte chaque parcours une fois.
            int valide=marche && etape==1 && !regles.CibleCourte ? 2:1;
            q.Enqueue(regles.fin==Fin.Reussite ? valide:0);
            while(q.Count>Taille) q.Dequeue();
            historique=q.ToArray();
            if(etape>=2 || q.Count<Taille || Taux<Seuil) return false;
            if(marche && etape==1 && Array.FindAll(historique,x=>x==2).Length<16)return false;
            etape++;
            historique=Array.Empty<int>();
            return true;
        }
    }
}
