using System;
using System.IO;
using System.Text;
using System.Globalization;
using UnityEngine;

namespace Sylve
{
    // Fichiers locaux lisibles pendant que le joueur tourne. Une ligne par
    // tentative terminée. Les essais interrompus ne sont pas assimilés à des chutes.
    public sealed class Journal : IDisposable
    {
        public const string Colonnes="decision,arene,episode,essai,etape,x0,z0,cap_deg,xc,zc,limite_s,issue,duree_s,distance_depart_m,distance_finale_m,progression_m,credit_m,score,equilibre,progression,reussite,chute,glissement,effort,pas,appuis,duree_appuis_s,temps_au_sol_s,temps_stable_s,marche_m,marche_s,glisse_m,velocite,temps,face,angle_depart_deg,angle_fin_deg,pivot_pts,axe_pts,pivot_deg,regles,corps_au_sol_s,progression_au_sol_m";
        static readonly Encoding Utf8=new UTF8Encoding(false);
        readonly string dossier;
        readonly StreamWriter lignes;
        readonly Simulation jeu;
        public int termines;
        int dernierBilan;
        DateTime lu;
        float dernier=-1;
        public Journal(Simulation simulation)
        {
            jeu=simulation;
            dossier=jeu.options.dossier;
            if(string.IsNullOrEmpty(dossier))return;
            Directory.CreateDirectory(dossier);
            lignes=new StreamWriter(new FileStream(Fichier("episodes.csv"),FileMode.CreateNew,
                FileAccess.Write,FileShare.ReadWrite|FileShare.Delete),Utf8){AutoFlush=true};
            lignes.WriteLine(Colonnes);
        }
        public string Fichier(string nom)=>Path.Combine(dossier,nom);
        public bool Cloture=>lignes!=null&&File.Exists(Fichier("CLOTURE"));
        // En Turbo, le lanceur agrège les fins d'épisode des différents
        // lecteurs. Un changement de palier ne réinitialise aucun autre corps.
        public void LirePalierCommun()
        {
            if(jeu.cursus.etape<2 && File.Exists(Fichier("PALIER-2")))jeu.cursus.etape=2;
            else if(jeu.cursus.etape==0 && File.Exists(Fichier("PALIER-1")))jeu.cursus.etape=1;
        }
        public void SynchroniserCursus()
        {
            if(jeu.options.groupeTurbo==0&&lignes!=null&&termines!=dernierBilan)
            {
                Ecrire(Fichier("cursus.json"),JsonUtility.ToJson(jeu.cursus));
                dernierBilan=termines;
            }
        }
        public void Terminer(Arene a)
        {
            termines++;
            if(lignes==null)return;
            var p=a.parcours;
            var d=a.repere.InverseTransformPoint(p.depart);
            var t=a.repere.InverseTransformPoint(p.cible);
            float cap=(Quaternion.Inverse(a.repere.rotation)*p.face).eulerAngles.y;
            var r=a.regles;
            var s=a.stats;
            var b=r.total;
            var w=jeu.options.poids;
            var opt=jeu.options;
            long decisions=jeu.decisions;
            if(opt.groupeTurbo>0)decisions=opt.decisionsDepart+(decisions-opt.decisionsDepart)/opt.arenes*opt.groupeTurbo;
            var tab=new object[]{decisions,a.indice+opt.premierAgent+1,a.episode,p.numero,r.niveau,
               d.x,d.z,cap,t.x,t.z,r.Limite,r.fin,r.Temps,r.depart,r.Distance,
               r.Progression,r.Credit,a.Score,w.equilibre*b.equilibre,w.progression*b.progression,
               w.reussite*b.reussite,-w.chute*b.chute,-w.glissement*b.glissement,-w.effort*b.effort,
               a.corps.pas,s.appuis,s.dureeAppuis,s.contacts*Regles.Dt,r.stables*Regles.Dt,
               s.distanceMarchee,s.instantMarche*Regles.Dt,s.glisseMetres,w.velocite*b.velocite,-w.temps*b.temps,
               w.face*b.face,r.marche&&r.niveau>0?r.angleDepart.ToString("G9",CultureInfo.InvariantCulture):"",
               r.marche&&r.niveau>0?r.AngleCible.ToString("G9",CultureInfo.InvariantCulture):"",
               w.face*r.Pivot,w.face*r.DansAxe,
               r.marche&&r.niveau>0?(180f*r.MeilleurPivot).ToString("G9",CultureInfo.InvariantCulture):"",
               opt.regles,r.TempsCorps,r.AvanceAuSol};
            lignes.WriteLine(string.Join(",",Array.ConvertAll(tab,v=>v is float f?
                f.ToString("G9",CultureInfo.InvariantCulture):Convert.ToString(v,CultureInfo.InvariantCulture))));
        }
        public static void Ecrire(string chemin,string texte)
        {
            string temp=chemin+".part";
            File.WriteAllText(temp,texte,Utf8);
            for(int i=0;;i++)
            {
                try
                {
                    if(File.Exists(chemin)) File.Replace(temp,chemin,null);
                    else File.Move(temp,chemin);
                    return;
                }
                catch(IOException) when(i<4) { System.Threading.Thread.Sleep(3); }
            }
        }
        [Serializable] sealed class Etat
        {
            public float vitesse, frequence, reel, duree, reussite;
            public long decisions;
            public int episode, arene, etape, termines, etage, etages, arenes;
            public string statut;
        }
        public void MettreAJour(bool final=false)
        {
            if(lignes==null)return;
            float instant=Time.realtimeSinceStartup;
            if(!final && instant-dernier<.35f)return;
            dernier=instant;
            var etat=new Etat
            {
                duree=jeu.tours*Regles.Dt,frequence=jeu.ips,reel=jeu.ratio,vitesse=jeu.vitesse,
                decisions=jeu.decisions,episode=jeu.Suivie?.episode??0,arene=jeu.suivi+1,
                etage=jeu.Etage+1,etages=jeu.Groupe.etages,arenes=jeu.arenes.Length,
                etape=jeu.cursus.etape,termines=termines,reussite=jeu.cursus.Taux,
                statut=final?"fermé":"actif"
            };
            Ecrire(Fichier("cursus.json"),JsonUtility.ToJson(jeu.cursus));
            Ecrire(Fichier("direct.json"),JsonUtility.ToJson(etat));
            if(final)return;
            if(!jeu.Apprendre && File.Exists(Fichier("STOP")))jeu.Fermer();
            string cmd=Fichier("vitesse.txt");
            if(File.Exists(cmd) && File.GetLastWriteTimeUtc(cmd)!=lu)
            {
                try
                {
                    lu=File.GetLastWriteTimeUtc(cmd);
                    if(float.TryParse(File.ReadAllText(cmd), NumberStyles.Float, CultureInfo.InvariantCulture, out float vitesse)
                       && (vitesse==1 || vitesse==2 || vitesse==5 || vitesse==10 || (vitesse==.25f && jeu.options.mode=="observer")))
                        jeu.ChangerVitesse(vitesse);
                }
                catch(IOException){lu=default;}
            }
        }
        public void DemanderArret()
        {
            if(lignes!=null) File.WriteAllText(Fichier("STOP"),"Fin souhaitée",Utf8);
        }
        public void Dispose()
        {
            if(lignes==null)return;
            lignes.Dispose();
            MettreAJour(true);
        }
    }
}
