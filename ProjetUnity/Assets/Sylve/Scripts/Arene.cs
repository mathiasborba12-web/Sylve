using UnityEngine;
using System;
using Object=UnityEngine.Object;

namespace Sylve
{
    public sealed class Arene
    {
        public readonly int indice,etage;
        readonly GameObject visuel;
        public readonly Transform repere, cible;
        public readonly Transform liasse;
        public readonly Corps corps;
        public readonly Peau peau;
        public readonly Apprenant agent;
        public readonly float[] commandes=new float[Corps.Actions];
        public readonly Simulation jeu;
        public Regles regles;
        public Statistiques stats;
        public Parcours parcours;
        public bool fermee,commandeRecue,decisionLocale;
        public int episode,attente;
        public Fin dernierResultat;
        public float dernierScore, instantFin=-10;
        public float Score=>regles==null?0:jeu.options.poids.Appliquer(regles.total);

        System.Random hasard;
        public Arene(Simulation simulation, int id)
        {
            jeu=simulation;
            indice=id;
            etage=jeu.Groupe.Etage(id);
            repere=jeu.terrains.reperes[id];
            corps=jeu.terrains.CreerCorps(id);
            if(!jeu.options.sansRendu)
            {
                visuel=new GameObject("Décor et personnage");
                visuel.transform.SetParent(repere,false);
                var piste=Object.Instantiate(jeu.palette.plateforme,visuel.transform,false);
                cible=Object.Instantiate(jeu.palette.cible,visuel.transform,false).transform;
                liasse=Liasse.Installer(cible,jeu.palette.ivoire);
                peau=new Peau(jeu.palette,visuel.transform);
                foreach(var t in visuel.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer=Cadrage.Couche(etage);
                foreach(var t in piste.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer=Cadrage.Piste(etage);
            }
            if(jeu.Apprendre)agent=Apprenant.Creer(this);
            else Repartir();
        }
        public void Repartir()
        {
            episode=jeu.cursus.episodes[indice]+1;
            if(jeu.options.groupeTurbo>0)jeu.journal.LirePalierCommun();
            parcours=Parcours.Creer(repere,jeu.options,indice+jeu.options.premierAgent,episode,jeu.cursus.etape);
            if(jeu.Comparer && parcours.numero>=jeu.options.essais)
            {
                fermee=true;
                corps.Desactiver();
                return;
            }
            hasard=new System.Random(unchecked(jeu.options.graine*17539+parcours.numero*4297+1));
            if(cible)cible.position=parcours.cible;
            corps.Replacer(parcours.depart,parcours.face);
            float angle=Corps.EcartCap(corps.bassin.T.forward,parcours.cible-parcours.depart);
            regles=new Regles(parcours.niveau,Corps.Distance(parcours.depart,parcours.cible),
                jeu.TempsHistorique,jeu.options.regles==3,angle,jeu.options.Libre);
            stats=new Statistiques(parcours.depart);
            commandeRecue=false;
            attente=0;
        }
        public float[] Observer() => corps.Observer(repere.position,parcours.cible,regles);
        public void Commander()
        {
            corps.Agir(commandes);
            commandeRecue=true;
        }
        // Au premier tick du prochain intervalle de décision, une arène terminée
        // change d'épisode. Aucune autre arène n'est replacée.
        public void DebutIntervalle()
        {
            decisionLocale=false;
            commandeRecue=false;
            if(fermee)return;
            if(regles!=null&&regles.fin!=Fin.Aucune)
            {
                if(attente>0) {attente--;return;}
                if(jeu.Apprendre)agent.EndEpisode();
                else Repartir();
            }
            if(fermee)return;
            if(!jeu.Apprendre)
            {
                Observer();
                decisionLocale=true;
            }
        }
        // Seuls des tableaux de nombres et l'aléa propre à cette arène sont
        // utilisés ici. Toutes les lectures et écritures PhysX restent sur Unity.
        public void Evaluer()
        {
            if(decisionLocale)jeu.reseau.Evaluer(corps.vue,commandes,jeu.options.exploration,hasard);
        }
        public void ApresPhysique()
        {
            if(fermee||regles==null||regles.fin!=Fin.Aucune)return;
            Mesure m=corps.Mesurer(repere.position,parcours.cible,regles.marche&&regles.niveau>0,parcours.depart);
            stats.Lire(corps,m);
            Bilan changement=regles.Avancer(m);
            if(jeu.Apprendre)agent.AddReward(jeu.options.poids.Appliquer(changement));
            if(regles.fin==Fin.Aucune)return;
            stats.Finir();
            dernierResultat=regles.fin;
            dernierScore=Score;
            if(regles.libre)
                jeu.courbes.Ajouter(regles.TempsCorps,dernierScore,regles.Progression,regles.Temps);
            else
                jeu.courbes.Ajouter(stats.contacts*Regles.Dt,dernierScore,stats.distanceMarchee,stats.instantMarche*Regles.Dt);
            instantFin=Time.unscaledTime;
            jeu.cursus.episodes[indice]=episode;
            if(jeu.Apprendre&&jeu.options.groupeTurbo==0)jeu.cursus.Consigner(regles);
            // En projection, laisser la gravité finir la chute avant la reprise.
            // Aucune mesure, action ni récompense pendant ce court délai visuel.
            if(!jeu.Apprendre&&!jeu.Comparer && regles.fin==Fin.Chute)attente=11;
            jeu.journal.Terminer(this);
        }
        public void Afficher(bool visible=true)
        {
            // Le rendu seul s'endort. Le squelette physique et l'agent restent actifs.
            if(!visuel)return;
            if(visuel.activeSelf!=visible)visuel.SetActive(visible);
            if(visible && !fermee && regles!=null)
            {
                liasse.rotation=jeu.cadrage.orientationLiasse;
                peau.Suivre(corps,jeu.cadrage.Ensemble?jeu.cadrage.survol:null);
            }
        }
    }
}
