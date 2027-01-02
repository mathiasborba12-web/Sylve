using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Sylve.Editeur
{
    // Vérification sans chargement d'un modèle ni lancement d'une expérience.
    internal static class ControleCibles
    {
        public static void Verifier()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Vérification en mode batch uniquement.");
            var note=new StringBuilder("Positions des cibles • Unity "+Application.unityVersion+"\n");
            void Test(bool ok,string detail) {
                if(!ok)throw new Exception(detail);
            }
            var options=new Options {arenes=Options.MaxArenes,graine=1701,mode="entrainer"};
            var groupe=new Repartition(options.arenes);
            var t=new GameObject("Repère de test").transform;
            var camera=new GameObject("Cadrage de test").AddComponent<Camera>();
            camera.enabled=false;
            camera.aspect=16f/9f;camera.fieldOfView=34.5f;
            float rayon=Terrains.Rayon(Options.ParEtage);
            const int repetitions=512;
            for(int niveau=0;niveau<3;niveau++)
            {
                float min=10,max=0,cibleMax=0,departMax=0,capMax=0,clarté=1;
                double surface=0;
                int[] secteurs=new int[8],bandes=new int[4];
                int cadres=0, visibles=0;
                for(int a=0;a<options.arenes;a++)
                {
                    t.rotation=Quaternion.Euler(0,360f*groupe.Place(a)/groupe.Effectif(groupe.Etage(a)),0);
                    t.position=t.forward*rayon;
                    int[] quarts=new int[4];
                    Vector3 precedent=Vector3.zero;
                    for(int i=1;i<=repetitions;i++)
                    {
                        var p=Parcours.Creer(t,options,a,i,niveau);
                        var cible=t.InverseTransformPoint(p.cible);
                        float r=cible.magnitude;
                        float debut=Vector3.Distance(p.depart,t.position);
                        float d=Vector3.Distance(p.cible,p.depart);
                        float angle=Vector3.Angle(p.face*Vector3.forward,p.cible-p.depart);
                        Test(p.numero==(i-1)*Options.MaxArenes+a && p.niveau==niveau,"identifiant du parcours");
                        Test(r<=4.4001f && debut<=3.8501f && Mathf.Abs(cible.y)<1e-5f,"sortie du disque");
                        Test(d>=1.0499f && d<=6.1001f,"liasse trop près ou trop loin");
                        if(niveau==1)Test(d<=1.7001f && angle<=18.001f,"premiers pas hors cône");
                        if(niveau==2)Test(d>=2.0499f,"cible finale trop proche");
                        Test((p.cible-precedent).sqrMagnitude>1e-10f,"position identique au tirage précédent");
                        precedent=p.cible;
                        if(i%64==0)
                        {
                            var autre=Parcours.Creer(t,options,(a+Options.ParEtage)%options.arenes,i,niveau);
                            var encore=Parcours.Creer(t,options,a,i,niveau);
                            Test(autre.cible!=p.cible && encore.cible==p.cible && encore.depart==p.depart,
                                 "dépendance entre les tirages de deux arènes");
                            options.mode="observer";
                            Test(Parcours.Creer(t,options,a,i,niveau).cible==p.cible,"différence entre modes à graine fixée");
                            options.mode="entrainer";
                        }
                        float fraction=r*r/(Parcours.RayonCible*Parcours.RayonCible);
                        surface+=fraction;
                        bandes[Mathf.Min(3,(int)(4*fraction))]++;
                        int s=Mathf.Min(7,(int)(8*(Mathf.Atan2(cible.x,cible.z)+Mathf.PI)/(2*Mathf.PI)));
                        secteurs[s]++;quarts[s/2]++;
                        min=Mathf.Min(d,min);max=Mathf.Max(d,max);
                        cibleMax=Mathf.Max(r,cibleMax);departMax=Mathf.Max(debut,departMax);capMax=Mathf.Max(angle,capMax);
                        Cadrage.Suivi(p,-t.forward,p.depart,camera.aspect,out Vector3 pos,out Vector3 vise);
                        float y=pos.y;pos.y=0;pos=Vector3.ClampMagnitude(pos,34.45f);pos.y=y;
                        camera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(vise-pos,Vector3.up));
                        bool DansImage(Vector3 point)
                        {
                            var v=camera.WorldToViewportPoint(point);
                            return v.z>0&&v.x>.01f&&v.x<.99f&&v.y>.01f&&v.y<.99f;
                        }
                        if(DansImage(p.depart)&&DansImage(p.depart+Vector3.up*1.83f)
                            &&DansImage(p.cible)&&DansImage(p.cible+Vector3.up*.83f))cadres++;
                        var paquet=camera.WorldToViewportPoint(p.cible+Vector3.up*Liasse.Hauteur);
                        clarté=Mathf.Min(clarté,Mathf.Min(paquet.x,1-paquet.x));
                        if(paquet.x>.2365f && paquet.x<.7635f)visibles++;
                    }
                    Test(quarts.All(x=>x>60),"une arène ne couvre pas les quatre quadrants");
                }
                int total=options.arenes*repetitions;
                double moyenne=surface/total;
                Test(Math.Abs(moyenne-.5)<.025 && bandes.All(n=>Math.Abs(n-total/4)<total*.025)
                    && secteurs.All(n=>Math.Abs(n-total/8)<total*.025),"répartition en surface");
                note.AppendLine($"{Regles.Titres[niveau]} • {total} tirages • cibles jusqu’à {cibleMax:F3} m du centre • départs jusqu’à {departMax:F3} m");
                note.AppendLine($"Distances {min:F3}–{max:F3} m • angle relatif maximal {capMax:F2}° • moyenne du rayon² normalisé {moyenne:F4}");
                note.AppendLine("8 secteurs = "+string.Join(" ",secteurs)+" • 4 bandes de même aire = "+string.Join(" ",bandes));
                note.AppendLine($"F4 au départ • corps et cible dans le cadre {cadres}/{total} • centre de la liasse entre les panneaux {visibles}/{total} • marge x minimale {clarté:F3}");
                Debug.Log("SYLVE | "+note.ToString().Trim().Split('\n').Last());
                Test(cadres==total,"cadrage initial incomplet en F4");
            }
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            UnityEngine.Object.DestroyImmediate(t.gameObject);
            note.AppendLine($"OK • les {options.arenes} arènes couvrent les 4 quadrants à chaque palier, tirages indépendants et reproductibles.");
            File.WriteAllText(Path.GetFullPath("../Tests/Rapports/Cibles.txt"),note.ToString());
            Debug.Log($"SYLVE | {options.arenes*repetitions*3} positions contrôlées");
        }
    }
}
