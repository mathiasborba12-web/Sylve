using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Sylve
{
    // Instruments activés uniquement par le fichier de diagnostic. La mesure
    // chronométrée exclut le changement de plan et les captures PNG.
    public sealed class ControleTournage : MonoBehaviour
    {
        [NonSerialized]public Simulation jeu;
        readonly StringBuilder texte=new StringBuilder();
        int echecs;
        Cadrage c;
        RenderTexture cible;
        void LateUpdate()
        {
            if(cible && c!=null)c.cam.Render();
        }
        void OnDestroy()
        {
            if(cible)
            {
                if(c.cam)c.cam.targetTexture=null;
                cible.Release();Destroy(cible);
            }
        }
        string Fichier(string nom)=>jeu.journal.Fichier(nom);
        void Ligne(string s){texte.AppendLine(s); Debug.Log("SYLVE | "+s);}
        void Test(bool ok,string s)
        {
            Ligne((ok?"OK    ":"ECHEC ")+s);
            if(!ok)echecs++;
        }
        void Photo(string nom)
        {
            StartCoroutine(Capturer(nom));
        }
        IEnumerator Capturer(string nom)
        {
            if(cible && jeu.options.parcoursFixe>0)c.cam.Render();
            else yield return new WaitForEndOfFrame();
            var cam=c.cam;
            var ancien=RenderTexture.active;
            if(cible)RenderTexture.active=cible;
            var m=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            m.ReadPixels(new Rect(0,0,m.width,m.height),0,0);
            m.Apply();
            RenderTexture.active=ancien;
            bool Affichable() => m.GetPixel(m.width/2,m.height/2).maxColorComponent>.012f ||
                m.GetPixel(m.width/3,m.height/3).maxColorComponent>.012f;
            Test(Affichable(),"contenu visible pour "+nom);
            if(nom=="Vue7"||nom=="Etages")
            {
                // Vérifier l'ordre des vignettes dans les pixels du lecteur, en
                // plus des masques de rendu et des coordonnées de la caméra.
                int trouves=0,silhouettes=0;
                foreach(var a in jeu.arenes)
                {
                    var v=c.cam.WorldToViewportPoint(a.liasse.position);
                    float u=.5f+(v.x-.5f)*c.Colonnes/c.Lignes;
                    int x=(int)((a.etage%c.Colonnes+u)*m.width/c.Colonnes);
                    int y=(int)((c.Lignes-1-a.etage/c.Colonnes+v.y)*m.height/c.Lignes);
                    bool papier=false;
                    for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++)
                    {
                        var px=m.GetPixel(x+i,y+j);
                        papier|=px.g>.22f&&px.g>px.r*1.14f&&px.g>px.b*1.04f;
                    }
                    if(papier)trouves++;
                    v=c.cam.WorldToViewportPoint(a.corps.thorax.T.position);
                    u=.5f+(v.x-.5f)*c.Colonnes/c.Lignes;
                    x=(int)((a.etage%c.Colonnes+u)*m.width/c.Colonnes);
                    y=(int)((c.Lignes-1-a.etage/c.Colonnes+v.y)*m.height/c.Lignes);
                    bool mousse=false;
                    for(int i=-3;i<=3;i++)for(int j=-3;j<=3;j++)
                    {
                        var px=m.GetPixel(x+i,y+j);
                        mousse|=px.r<.52f&&px.g<.62f&&px.g>.05f&&px.g>px.r*.92f&&px.b<.42f;
                    }
                    if(mousse)silhouettes++;
                }
                Test(trouves>=jeu.arenes.Length*.8f,$"{trouves}/{jeu.arenes.Length} liasses détectées dans leur case sur {nom}");
                Test(silhouettes>=jeu.arenes.Length*.85f,$"{silhouettes}/{jeu.arenes.Length} silhouettes détectées à la position du corps sur {nom}");
            }
            File.WriteAllBytes(Fichier(nom+".png"),m.EncodeToPNG());
            Destroy(m);
        }
        int Couverts()
        {
            int visibles=0;
            foreach(var a in jeu.arenes)
            {
                if(!a.cible.gameObject.activeInHierarchy)continue;
                var v=c.cam.WorldToViewportPoint(a.corps.Position);
                if(c.Ensemble)v.x=.5f+(v.x-.5f)*c.Colonnes/c.Lignes;
                if(v.z>0&&v.x>.01f&&v.x<.99f&&v.y>.01f&&v.y<.99f)visibles++;
            }
            return visibles;
        }
        IEnumerator Mesurer(int vue,bool rapide=false)
        {
            var code=(KeyCode)((int)KeyCode.F1+vue-1);
            c.Touche(code);
            Test(c.plan==vue,"raccourci "+code+" • "+Cadrage.Noms[vue]);
            if(vue==5)
            {
                var p=c.cam.transform.position;
                c.Voler(new Vector3(1.05f,2.4f,-3.6f),-9,15);
                Test(Vector3.Distance(p,c.cam.transform.position)>3,"translation libre");
            }
            yield return new WaitForSecondsRealtime(.8f);
            if(vue==3||vue==4)
            {
                float limite=Time.unscaledTime+3;
                while((jeu.Suivie.regles.Temps<.19f||jeu.Suivie.regles.Temps>.47f)&&Time.unscaledTime<limite)
                    yield return null;
            }
            int visibles=Couverts();
            if(vue==1)Test(visibles==jeu.Groupe.Effectif(jeu.Etage),"tous les bassins cadrés dans l'anneau");
            if(vue==7)Test(visibles==jeu.arenes.Length&&c.optique.ensemble,"tous les étages dans la mosaïque");
            if(vue==2 && jeu.Groupe.Effectif(jeu.Etage)>=12)Test(visibles>=2,"plusieurs bassins dans le panoramique");
            Photo((rapide?"Vitesse":"Vue")+vue);
            yield return new WaitForSecondsRealtime(.75f);
            var chronos=new List<double>();
            long pas=jeu.tours;
            double reseau=jeu.commandesMs,moteur=jeu.physiqueMs,bilans=jeu.bilansMs;
            long compteur=c.optique.images;
            double depart=Time.realtimeSinceStartupAsDouble;
            double avant=depart;
            while(avant-depart<4)
            {
                yield return null;
                double t=Time.realtimeSinceStartupAsDouble;
                chronos.Add(t-avant);avant=t;
            }
            double duree=avant-depart;
            chronos.Sort();
            int n=chronos.Count;
            Test(c.optique.images-compteur>=n-1,"rendu de la caméra actif sur "+(c.optique.images-compteur)+" images");
            var p99=chronos[Math.Min(n-1,(int)(n*.99))]*1e3;
            var p50=chronos[n/2]*1e3;
            double vitesse=(jeu.tours-pas)*Regles.Dt/duree;
            Ligne(FormattableString.Invariant($"F{vue} x{jeu.vitesse} | {visibles} bassins cadrés | {n} images en {duree:F3} s | {n/duree:F1} i/s | médiane {p50:F2} ms | p99 {p99:F2} ms | simulation x{vitesse:F3}"));
            Test(jeu.tours>pas,"physique active pendant le plan");
            double k=1.0/Math.Max(1,jeu.tours-pas);
            Ligne(FormattableString.Invariant($"Par pas • commandes {(jeu.commandesMs-reseau)*k:F2} ms • PhysX {(jeu.physiqueMs-moteur)*k:F2} ms • bilans {(jeu.bilansMs-bilans)*k:F2} ms"));
        }
        // Planche de contrôle hors écran. Seules les peaux déjà tirées sont
        // photographiées. Aucun remplacement de personnage en simulation.
        IEnumerator Planche()
        {
            var liste=new SortedDictionary<int,Peau>();
            var effectifs=new int[5];
            foreach(var arene in jeu.arenes)
            {
                var p=arene.peau;
                liste[p.portrait]=p;
                effectifs[p.portrait+1]++;
                p.objet.SetActive(false);
                arene.cible.gameObject.SetActive(false);
            }
            Ligne("Tirages (neutre, A, B, C, D) • "+string.Join(" ",effectifs));
            var repere=jeu.arenes[0].repere;
            var centre=repere.position;
            var face=-repere.forward;
            var droite=Vector3.Cross(Vector3.up,-face);
            var positions=new List<Vector3>();
            var sujets=new List<Peau>();
            int i=0;
            foreach(var ligne in liste)
            {
                var p=ligne.Value;
                p.objet.transform.SetParent(null,true);
                p.objet.SetActive(true);
                foreach(var t in p.objet.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer=Cadrage.Couche(0);
                float rang=i-(liste.Count-1)*.5f;
                var sol=centre+droite*rang*.88f;
                p.PoserPourControle(sol,Quaternion.LookRotation(face-droite*rang*.075f),0);
                positions.Add(sol);sujets.Add(p);
                i++;
            }
            void Cadre(Vector3 vise,float recul,float altitude,float fov,float decale=0)
            {
                c.cam.transform.position=vise+face*recul+Vector3.up*altitude+droite*decale;
                c.cam.transform.LookAt(vise);
                c.cam.fieldOfView=fov;
                c.cam.cullingMask=(c.cam.cullingMask&0x00ffffff)|(1<<Cadrage.Couche(0))|(1<<Cadrage.Piste(0));
                c.optique.distance=recul;
                c.optique.ouverture=1.1f;
            }
            Cadre(centre+Vector3.up*.852f,5.22f,.30f,22.9f);
            yield return Capturer("Costumes");
            Cadre(centre+Vector3.up*1.282f,4.85f,.28f,21.8f);
            yield return Capturer("Equipe");
            for(int j=0;j<sujets.Count;j++)
            {
                Cadre(positions[j]+Vector3.up*1.416f,1.53f,.065f,25.6f,-.21f);
                yield return Capturer("Portrait-"+sujets[j].portrait);
                Cadre(positions[j]+Vector3.up*1.416f,1.32f,.065f,25.6f,.87f);
                yield return Capturer("Profil-"+sujets[j].portrait);
            }
        }
        void VerifierLiasses()
        {
            var reference=jeu.arenes[0].liasse.GetComponent<MeshFilter>().sharedMesh;
            bool ok=reference && reference.vertexCount>0;
            foreach(var a in jeu.arenes)
            {
                var t=a.liasse;
                ok &= t && t.parent==a.cible && t.name==Liasse.Nom && t.gameObject.activeSelf &&
                    t.GetComponent<MeshRenderer>().enabled &&
                    t.GetComponent<MeshFilter>().sharedMesh==reference &&
                    a.cible.GetComponentInChildren<Collider>(true)==null &&
                    a.cible.GetComponentInChildren<Rigidbody>(true)==null &&
                    (t.position-a.parcours.cible-Vector3.up*Liasse.Hauteur).sqrMagnitude<.000001f;
            }
            Test(ok,$"{jeu.arenes.Length} liasses au centre des cibles • maillage partagé, sans collision");
        }
        IEnumerator Start()
        {
            c=jeu.cadrage;
            Ligne($"Unity {Application.unityVersion} • {SystemInfo.graphicsDeviceName} • {SystemInfo.processorType}");
            Ligne($"Joueur Windows • {Screen.width} x {Screen.height} • {(jeu.options.leger?"léger":"détaillé")} • {jeu.arenes.Length} arènes • observation sans apprentissage • VSync {QualitySettings.vSyncCount}");
            if(jeu.options.horsEcran)
            {
                cible=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                cible.antiAliasing=QualitySettings.antiAliasing;
                cible.Create();
                c.cam.enabled=false;
                c.cam.targetTexture=cible;
                Ligne("Rendu hors écran de chaque image, sans présentation ni interface.");
            }
            else Ligne("Rendu dans la fenêtre du lecteur.");
            VerifierLiasses();
            if(cible && jeu.options.parcoursFixe>0)
            {
                var distribution=Array.ConvertAll(jeu.arenes,a=>a.peau.portrait);
                Ligne("Distribution • "+string.Join(",",distribution));
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--planche")>=0)
                {
                    yield return Planche();
                    File.WriteAllText(Fichier("Tournage.txt"),texte.ToString());
                    jeu.Fermer(echecs>0?3:0);
                    yield break;
                }
                // Prise de contrôle de l’observation figée dans le lecteur.
                // Les numéros désignent des centièmes de seconde simulée.
                foreach(int n in new[]{10,45,150,210,230,245,262,271,300,380})
                {
                    while(jeu.tours<n)yield return null;
                    var a=jeu.Suivie;
                    var r=a.regles;
                    Ligne(FormattableString.Invariant($"Photo {n} • arène {a.indice+1} • épisode {a.episode} • {r.Temps:F2} s • distance {r.Distance:F3} m • sol {r.TempsCorps:F2} s • avancée au sol {r.AvanceAuSol:F3} m"));
                    yield return Capturer("Prise-"+n);
                }
                VerifierLiasses();
                Test(Array.TrueForAll(jeu.arenes,a=>a.peau.portrait==distribution[a.indice]),"Apparence stable pendant les épisodes");
                File.WriteAllText(Fichier("Tournage.txt"),texte.ToString());
                jeu.Fermer(echecs>0?3:0);
                yield break;
            }
            yield return new WaitForSecondsRealtime(1.0f);
            int Sommets(Arene a)=>a.peau.epiderme.sharedMesh.vertexCount+a.peau.masque.sharedMesh.vertexCount;
            c.Choisir(4);
            yield return null;
            int complets=Sommets(jeu.Suivie);
            int corpsComplets=jeu.Suivie.peau.epiderme.sharedMesh.vertexCount;
            if(jeu.Groupe.etages>1)
            {
                c.Choisir(7);
                yield return null;
                yield return null;
                int distants=Sommets(jeu.Suivie);
                Test(distants>500&&distants<complets,$"maillages de survol • {distants} sommets par agent contre {complets} de près");
            }
            bool recouvre=true,cibles=true,sols=true,tous=true;
            foreach(var a in jeu.arenes)
            {
                recouvre&=(a.peau.Pivot("Tete").position-a.corps.tete.T.position).magnitude<.001f;
                cibles&=a.cible&&a.cible.gameObject.activeInHierarchy&&a.liasse.gameObject.activeInHierarchy;
                tous&=a.peau.epiderme.enabled&&a.peau.masque.enabled&&a.regles!=null;
                sols&=Corps.Distance(a.cible.position,a.repere.position)<5;
                var monde=a.repere.gameObject.scene.GetPhysicsScene();
                sols&=monde.IsValid() && a.corps.bassin.corps.gameObject.scene.GetPhysicsScene()==monde;
                foreach(var b in jeu.arenes)
                {
                    if(a==b)continue;
                    if(a.etage!=b.etage)
                    {
                        sols&=monde!=b.repere.gameObject.scene.GetPhysicsScene();
                        continue;
                    }
                    sols &= Physics.GetIgnoreLayerCollision(a.repere.gameObject.layer,b.repere.gameObject.layer);
                    sols &= Vector3.Distance(a.repere.position,b.repere.position)>10.15f;
                }
            }
            Test(tous&&recouvre,"les peaux et masques suivent les squelettes physiques");
            Test(cibles&&sols,"cibles individuelles, couches isolées et plateformes disjointes");
            var controle=new Mesh();
            int nb=0;
            float ecart=0;
            foreach(var a in jeu.arenes)
            {
                var r=a.peau.epiderme;
                r.BakeMesh(controle);
                foreach(var v in controle.vertices)
                {
                    if(!float.IsFinite(v.x+v.y+v.z))throw new Exception("Épiderme invalide en mouvement");
                    nb++;
                }
                foreach(var membre in a.corps.membres)
                    ecart=Mathf.Max(ecart,Vector3.Distance(a.peau.Pivot(membre.plan.nom).position,membre.T.position));
            }
            Destroy(controle);
            Test(nb>0 && ecart<.002f,$"{nb} sommets de peau finis en mouvement • écart maximal squelette/peau {ecart*1000:F3} mm");
            c.Touche(KeyCode.F4);
            if(jeu.Groupe.etages>1)
            {
                long t=jeu.tours;
                for(int e=0;e<jeu.Groupe.etages;e++)
                {
                    yield return null;
                    bool ok=jeu.Etage==e&&jeu.Suivie.peau.epiderme.sharedMesh.vertexCount==corpsComplets&&
                        jeu.Suivie.peau.epiderme.sharedMesh.blendShapeCount==8&&jeu.Suivie.peau.masque.sharedMesh.vertexCount>1000;
                    foreach(var a in jeu.arenes)
                    {
                        ok&=a.cible.gameObject.activeInHierarchy==(a.etage==e);
                        ok&=a.corps.bassin.corps.gameObject.activeInHierarchy;
                        if(a.etage==e)ok&=(a.peau.Pivot("Tete").position-a.corps.tete.T.position).magnitude<.002f;
                    }
                    Test(ok,$"étage {e+1} affiché seul, tous les squelettes actifs");
                    c.Touche(KeyCode.UpArrow);
                }
                c.Touche(KeyCode.PageDown);
                Test(jeu.Etage==jeu.Groupe.etages-1&&jeu.tours>t,"boucle des étages sans pause");
                c.Touche(KeyCode.F2);
                yield return new WaitForSecondsRealtime(.32f);
                Test(jeu.Etage==jeu.Groupe.etages-1,"le panoramique reste sur l'étage choisi");
                c.Touche(KeyCode.PageUp);
                c.Touche(KeyCode.F4);
                yield return null;
            }
            jeu.masquer=false;jeu.details=true;
            jeu.graphiques=false;c.Touche(KeyCode.G);Test(jeu.graphiques,"G active les courbes");
            yield return new WaitForSecondsRealtime(.3f);
            Photo(cible?"Suivi":"Pedagogie");
            yield return new WaitForSecondsRealtime(.25f);
            c.Touche(KeyCode.I);Test(!jeu.details,"I masque le détail");c.Touche(KeyCode.I);
            c.Touche(KeyCode.H);Test(jeu.masquer&&jeu.Suivie.cible.gameObject.activeInHierarchy,"H masque l'interface et conserve la cible");
            int depart=jeu.suivi;
            long debut=jeu.tours;
            c.Touche(KeyCode.RightArrow);Test(jeu.suivi==(depart+1)%jeu.arenes.Length,"flèche droite");
            yield return new WaitForSecondsRealtime(.16f);
            c.Touche(KeyCode.LeftArrow);Test(jeu.suivi==depart&&jeu.tours>debut,"flèche gauche sans arrêt du groupe");
            c.Touche(KeyCode.Space);debut=jeu.tours;
            yield return new WaitForSecondsRealtime(.12f);
            Test(jeu.tours==debut,"pause en observation");
            c.Touche(KeyCode.Space);
            c.Touche(KeyCode.P);Test(!c.tourne,"arrêt du panoramique");c.Touche(KeyCode.P);
            bool avant=c.profondeur;
            c.Touche(KeyCode.F6);Test(c.profondeur!=avant,"profondeur de champ");c.Touche(KeyCode.F6);
            c.Touche(KeyCode.Home);
            jeu.ChangerVitesse(1);
            for(int i=1;i<=5;i++)yield return Mesurer(i);
            c.Touche(KeyCode.F1);c.Touche(KeyCode.T);
            yield return new WaitForSecondsRealtime(.3f);
            Photo("Zenith");
            Test(Couverts()==jeu.Groupe.Effectif(jeu.Etage),"vue verticale complète");c.Touche(KeyCode.T);
            if(jeu.Groupe.etages>1)
            {
                yield return Mesurer(7);
                c.Touche(KeyCode.T);
                yield return new WaitForSecondsRealtime(.20f);
                Photo("Etages");
                yield return new WaitForSecondsRealtime(.3f);
                c.Touche(KeyCode.T);
                c.OuvrirTuile(.98f,.95f);
                yield return null;
                Test(c.plan==1&&jeu.Etage==jeu.Groupe.etages-1&&!c.optique.ensemble,"clic sur la dernière vue et retour à un seul étage");
                c.Touche(KeyCode.F7);
                c.Touche(KeyCode.F7);
                Test(c.plan==1,"F7 revient au plan précédent");
                bool avances=true;
                foreach(var a in jeu.arenes)avances&=a.episode>1;
                Test(avances,"chaque arène a recommencé, même hors champ");
            }
            c.Touche(KeyCode.V);Test(jeu.vitesse==2,"accélération 2");
            c.Touche(KeyCode.V);Test(jeu.vitesse==5,"accélération 5");
            yield return Mesurer(1,true);
            c.Touche(KeyCode.V);Test(jeu.vitesse==10,"accélération 10");
            c.Touche(KeyCode.V);Test(jeu.vitesse==1,"retour à vitesse réelle");
            Ligne("Épisodes achevés = "+jeu.journal.termines+" • contrôles en échec = "+echecs);
            File.WriteAllText(Fichier("Tournage.txt"),texte.ToString());
            if(echecs>0)jeu.Fermer(3);else c.Touche(KeyCode.F10);
        }
    }
}
