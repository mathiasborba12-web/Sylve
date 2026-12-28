using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEngine;
using System.Collections.Generic;

namespace Sylve
{
    // Banc d'essai hors entraînement. Il n'instancie que les colliders du mannequin.
    public sealed class ControlePhysique : MonoBehaviour
    {
        readonly StringBuilder rapport=new StringBuilder();
        int erreurs;
        void Note(string s) {rapport.AppendLine(s); Debug.Log("SYLVE | "+s);}
        void Test(bool ok,string s) {Note((ok?"OK    ":"ECHEC ")+s); if(!ok) erreurs++;}
        void Start()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            try { Essayer(); }
            catch(Exception e) {erreurs++;Note(e.ToString());}
            Note("Contrôles en échec = "+erreurs);
            var sortie=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Tests/Rapports/Physique.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(sortie));
            File.WriteAllText(sortie,rapport.ToString());
            #if UNITY_EDITOR
            if(Application.isBatchMode) UnityEditor.EditorApplication.Exit(erreurs==0?0:3);
            #else
            Application.Quit(erreurs==0?0:3);
            #endif
        }

        void Essayer()
        {
            Note("Unity "+Application.unityVersion+" • mannequin PhysX • pas de réseau");
            Physics.simulationMode=SimulationMode.Script;
            Time.fixedDeltaTime=Regles.Dt;
            var terrain=new Terrains(transform,2);
            var a=terrain.CreerCorps(0);
            var b=terrain.CreerCorps(1);
            Vector3 p=terrain.reperes[0].position, q=terrain.reperes[1].position;
            Test(Physics.GetIgnoreLayerCollision(8,9) && !Physics.GetIgnoreLayerCollision(8,8),"isolation des couches entre arènes");
            Test(a.membres.Length==17 && a.membres.Sum(x=>x.plan.axes.Length)==Corps.Actions &&
                 !a.bassin.corps.immovable,"17 segments et 30 axes, bassin libre");
            Note("Masse en kg = "+a.masse);
            foreach(var m in a.membres)
            {
                bool limites=m.plan.axes.All(x=>(x.axe==0?m.corps.twistLock:x.axe==1?m.corps.swingYLock:m.corps.swingZLock)==ArticulationDofLock.LimitedMotion);
                Test(m.corps.dofCount==(m.plan.axes.Length>1?3:m.plan.axes.Length) && m.corps.useGravity && limites,
                    m.plan.nom+" • axes pilotés "+m.plan.axes.Length+" • masse "+m.corps.mass);
            }
            a.Replacer(p,Quaternion.identity);
            b.Replacer(q,Quaternion.Euler(0,40,0));
            Physics.SyncTransforms();
            Test(a.pieds.All(x=>Math.Abs(x.volume.bounds.min.y)<.005f),"les deux semelles sont initialement au sol "+a.pieds[0].volume.bounds.min.y);
            var neutre=new float[Corps.Actions];
            int doubles=0, simples=0, chutes=0;
            float derive=0,plusBas=2,errMax=0;
            for(int t=0;t<Regles.Hertz*2;t++)
            {
                Physics.Simulate(Regles.Dt);
                Mesure m=a.Mesurer(p,p+Vector3.forward);
                if(a.foulees.All(f=>f.sol)) doubles++;
                if(m.appui) simples++;
                if(m.contactCorps) chutes++;
                derive=Mathf.Max(derive,Corps.Distance(a.Position,p));
                plusBas=Mathf.Min(plusBas,a.Position.y);
                if(t<6||t%30==29) Note($"t={t+1}  bassin={a.Position-p:F4}  haut={m.verticalite:F3}  appui={m.appui}  glisse={m.glisse:F4}  autre contact={m.contactCorps}");
                foreach(var membre in a.membres)
                {
                    if(membre==a.bassin) continue;
                    errMax=Mathf.Max(errMax,Vector3.Distance(membre.T.position,membre.T.parent.TransformPoint(membre.corps.parentAnchorPosition)));
                }
            }
            Note($"Repos sur {Regles.Hertz*2} pas • double appui {doubles}, simple ou double {simples}, autres contacts {chutes}, dérive max {derive:F4} m, min bassin {plusBas:F4} m");
            Test(doubles>=5 && errMax<.01f,"appuis réels et continuité des pivots. Erreur max = "+errMax);
            var avant=b.Position;
            var vitesse=b.bassin.corps.linearVelocity;
            var rot=b.bassin.T.rotation;
            var etat=b.membres.Select(x=>x.T.position).ToArray();
            a.Replacer(p,Quaternion.Euler(0,15,0));
            Physics.SyncTransforms();
            Test(Vector3.Distance(b.Position,avant)<1e-6f && Quaternion.Angle(rot,b.bassin.T.rotation)<.05f &&
                Vector3.Distance(vitesse,b.bassin.corps.linearVelocity)<1e-6f &&
                b.membres.Select((x,i)=>Vector3.Distance(x.T.position,etat[i])).Max()<1e-6f,
                "remise à zéro locale sans modification des positions et vitesse du second mannequin");
            var rng=new System.Random(2026);
            float[] cmd=new float[Corps.Actions];
            var amplitudes=new float[Corps.Actions];
            float depasse=0, picEffort=0, picGlisse=0;
            int tombes=0, pas=0, obs=0, contacts=0, echecAncre=0;
            string pire="";
            float vitesseReset=0;
            const int repetitions=48;
            for(int e=0;e<repetitions;e++)
            {
                var cap=Quaternion.Euler(0,30*e,0);
                a.Replacer(p,cap);
                foreach(var m in a.membres) vitesseReset=Mathf.Max(vitesseReset,m.corps.linearVelocity.magnitude);
                var r=new Regles(0,1.3f);
                var cible=p+cap*Vector3.forward*1.3f;
                if(e<3) Note($"Reset {e} • bassin {a.Position-p:F4} • pied {a.pieds[0].T.position-p:F4}");
                if(Vector3.Distance(a.Position,p+cap*a.bassin.plan.p)>.001f ||
                    Vector3.Distance(a.pieds[0].T.position,p+cap*a.pieds[0].plan.p)>.015f) echecAncre++;
                while(r.fin==Fin.Aucune)
                {
                    if(r.tours%Regles.Periode==0)
                    {
                        for(int j=0;j<cmd.Length;j++) cmd[j]=(float)rng.NextDouble()*2f-1;
                        var entree=a.Observer(p,cible,r);
                        if(entree.Length!=138 || entree.Any(x=>float.IsNaN(x)||float.IsInfinity(x)))
                            throw new Exception("Observation non finie ou de taille incorrecte.");
                        obs++;
                        a.Agir(cmd);
                    }
                    Physics.Simulate(Regles.Dt);
                    var m=a.Mesurer(p,cible);
                    if(m.appui) contacts++;
                    picEffort=Mathf.Max(picEffort,m.effort);
                    picGlisse=Mathf.Max(picGlisse,m.glisse);
                    r.Avancer(m);
                    foreach(var membre in a.membres)
                    {
                        if(membre.plan.axes.Length==0) continue;
                        var pos=membre.corps.jointPosition;
                        for(int j=0;j<membre.plan.axes.Length;j++)
                        {
                            var ax=membre.plan.axes[j];
                            int k=membre.offset+j;
                            float deg=pos[membre.Indice(j)]*Mathf.Rad2Deg;
                            amplitudes[k]=Mathf.Max(amplitudes[k],Mathf.Abs(deg));
                            float ex=Mathf.Max(ax.bas-deg,deg-ax.haut);
                            if(ex>depasse) {depasse=ex;pire=membre.plan.nom+" / "+ax.axe;}
                        }
                    }
                }
                if(r.fin==Fin.Chute)tombes++;
                pas+=a.pas;
                Note($"Essai {e+1:00}  {r.fin}  {r.Temps:F2} s  {a.pas} pas  distance finale {r.Distance:F2} m");
            }
            Note($"Observations {obs}, pas {pas}, contacts {contacts}, chutes {tombes}/{repetitions}, effort max {picEffort:F3}, glissement max {picGlisse:F3} m/s");
            Test(vitesseReset<.001f,"tous les segments au repos après reset, vitesse max = "+vitesseReset);
            Note("Excursions en degrés = "+string.Join(" ",amplitudes.Select(x=>x.ToString("F1"))));
            Test(echecAncre==0,"pivots repositionnés dès le début. Anomalies = "+echecAncre);
            Test(tombes>=1 && contacts>0 && obs>24,"chutes et observations en présence de commandes aléatoires");
            Test(amplitudes.All(x=>x>.3f),"les 30 axes répondent");
            Test(depasse<8f,"dépassement transitoire maximal "+depasse.ToString("F2")+"° "+pire);
            Test(picEffort>0 && picGlisse>0,"les deux pénalités physiques produisent un signal");
            // Pendant cette chute libre du mannequin, tester séparément chaque
            // articulation à deux axes. La cheville n'a pas d'axe Y libre.
            foreach(var m in a.membres.Where(i=>i.plan.axes.Length==2))
            {
                a.Replacer(p+Vector3.up*6,Quaternion.identity);
                Array.Clear(cmd,0,cmd.Length); cmd[m.offset+1]=1;
                for(int t=0;t<45;t++)
                {
                    if(t%Regles.Periode==0) a.Agir(cmd);
                    Physics.Simulate(Regles.Dt);
                }
                var pos=m.corps.jointPosition;
                var xyz=m.T.localEulerAngles;
                float observe=pos[m.Indice(1)]*Mathf.Rad2Deg;
                float reel=Mathf.DeltaAngle(0,xyz[m.plan.axes[1].axe]);
                Note($"{m.plan.nom} • physique [{pos[0]*Mathf.Rad2Deg:F2}, {pos[1]*Mathf.Rad2Deg:F2}, {pos[2]*Mathf.Rad2Deg:F2}]  orientation {xyz:F2}");
                Test(reel>9 && Mathf.Abs(observe-reel)<3.0f,"correspondance observation et axe secondaire de "+m.plan.nom);
            }
            var opt=new Options{arenes=16,mode="comparer",graine=1701};
            bool dedans=true;
            for(int i=0;i<48;i++)
            {
                var sc=Parcours.Creer(terrain.reperes[0],opt,i%16,i/16+1,2);
                dedans &= Corps.Distance(sc.depart,p)<4.4f && Corps.Distance(sc.cible,p)<4.4f;
            }
            Test(dedans,"48 couples départ/cible dans la plateforme");
            TesterMesures();
        }
        void TesterMesures()
        {
            float EssayerPas(int soutien,float h,float glisse,float chemin)
            {
                var pied=new Foule();
                pied.Poser(Vector3.zero);
                for(int t=0;t<20;t++)pied.Lire(false,0,new Vector3(0,t==0?0:h,t*chemin/20),t<soutien);
                return pied.Lire(true,glisse,new Vector3(0,0,chemin),true);
            }
            Test(Mathf.Abs(EssayerPas(20,.04f,0,.24f)-.24f)<.00001f,"transfert d'appui validé sur 24 cm");
            Test(EssayerPas(0,.15f,0,.50f)==0 && EssayerPas(10,.15f,0,.50f)==0,
                 "aucun pas lors d'un saut avec ou sans appui au départ");
            Test(EssayerPas(20,0,0,.24f)==0 && EssayerPas(20,.04f,1.5f,.24f)==0
                && EssayerPas(20,.04f,0,.03f)==0,"rejet du pied traîné, du dérapage et du piétinement");
            // Série étalon. Un mètre en une seconde, appuis alternés par
            // demi-seconde, suivi de la même trajectoire en glissant.
            Statistiques Passer(bool glissade,bool avecPas)
            {
                var s=new Statistiques(Vector3.zero);
                for(int tick=1;tick<=Regles.Hertz;tick++)
                {
                    var m=new Mesure{hautBassin=.91f,hautTete=1.48f,verticalite=1,appui=true,
                        pas=avecPas?tick/50:0, glisse=glissade?1.5f:0};
                    s.Lire(tick*Regles.Dt*Vector3.forward,tick<=50,tick>50,m);
                }
                s.Finir();
                return s;
            }
            var marche=Passer(false,true);
            Test(marche.contacts==100 && marche.appuis==2 && Mathf.Abs(marche.dureeAppuis-1)<.0001f,
                 "série étalon • 1 s au sol, deux appuis de 0,50 s");
            Test(marche.instantMarche==50 && Mathf.Abs(marche.distanceMarchee/(marche.instantMarche*Regles.Dt)-1)<.0001f,
                 "série étalon • 1 m/s entre les deux poses de pied");
            Test(Passer(true,true).instantMarche==0 && Passer(false,false).instantMarche==0,
                 "aucune vitesse de marche pour la glissade ou le mouvement sans pas");
            using(var courbe=new Courbes())
            {
                courbe.Ajouter(1,-2,0,0);
                Test(float.IsNaN(courbe.series[2].dernier),"absence explicite de vitesse si aucun segment valide");
                courbe.Ajouter(2,1,.5f,.5f);
                courbe.Ajouter(3,4,3f,1.5f);
                Test(courbe.series[0].dernier==2 && courbe.series[1].dernier==1 && courbe.series[2].dernier==1.75f,
                     "moyenne des durées et points, vitesse pondérée par le temps");
                for(int i=0;i<32;i++)courbe.Ajouter(4,5,0,0);
                Test(courbe.series[1].dernier==5 && float.IsNaN(courbe.series[2].dernier),
                     "expiration des mesures de plus de 32 épisodes");
            }
        }
    }
}
