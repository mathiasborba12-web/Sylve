using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;
using System.Text;
using System.Linq;
using Object=UnityEngine.Object;

namespace Sylve.Editeur
{
    internal static partial class Fabrique
    {
        public static void ConstruireEtPhotographier(){Preparer();Photographier();}
        public static void Photographier()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
            Performance(false);
            var r=Resources.Load<RessourcesSylve>("Palette");
            var ap=GameObject.Find("Aperçu de l'arène");
            var cam=Camera.main;
            Object.DestroyImmediate(ap.transform.Find("Sylve").gameObject);
            var modele=new Peau(r,ap.transform);
            var source=Vector3.forward*Terrains.Rayon(16)+Vector3.left*.74f;
            var cap=Quaternion.Euler(0,164,0);
            string dossier=Path.GetFullPath("../Apercus/Unity");
            Directory.CreateDirectory(dossier);
            var s=new StringBuilder("Unity "+Application.unityVersion+" • "+SystemInfo.graphicsDeviceName+"\n");
            s.AppendLine("Ces poses servent au contrôle de la peau, sans commande de marche.");
            var cible=ap.transform.Cast<Transform>().First(t=>t.name=="Cible");
            var optique=cam.GetComponent<Optique>();
            var peau=Instantane(modele.epiderme);
            var tete=Instantane(modele.masque);
            // Pendant une exécution batch, plusieurs prises ont lieu dans la même
            // frame. On photographie les sommets calculés par Unity pour chaque pose.
            Mesh Instantane(SkinnedMeshRenderer sk)
            {
                var support=new GameObject("Épreuve");
                support.transform.SetParent(sk.transform,false);
                var m=new Mesh();
                support.AddComponent<MeshFilter>().sharedMesh=m;
                support.AddComponent<MeshRenderer>().sharedMaterials=sk.sharedMaterials;
                sk.enabled=false;
                return m;
            }
            void Vue(string nom,Vector3 origine,Vector3 vise,float angle,int w=1600,int h=900)
            {
                cam.transform.position=source+origine;
                cam.transform.LookAt(source+vise);
                cam.fieldOfView=angle;
                optique.distance=Vector3.Distance(origine,vise);
                optique.ouverture=optique.distance<4?1.4f:.85f;
                VersPNG(cam,Path.Combine(dossier,nom+".png"),w,h);
                s.AppendLine(nom+" "+w+" × "+h+" | caméra "+cam.transform.position+" angle "+angle);
            }
            void Controler(float flexion)
            {
                modele.PoserPourControle(source,cap,flexion);
                modele.epiderme.BakeMesh(peau);
                modele.masque.BakeMesh(tete);
                peau.RecalculateBounds();
                tete.RecalculateBounds();
                Physics.SyncTransforms();
                var verts=peau.vertices;
                float min=9;
                var tr=modele.epiderme.transform;
                foreach(var v in verts)
                {
                    if(!float.IsFinite(v.x+v.y+v.z)) throw new System.Exception("Sommet non fini.");
                    min=Mathf.Min(min,tr.TransformPoint(v).y);
                }
                s.AppendLine($"Flexion {flexion:F2} | {verts.Length} sommets de peau finis | point bas {min:F5} m");
            }
            Controler(0);
            Vue("01-Debout-large",new Vector3(3.65f,2.13f,-6.32f),new Vector3(.74f,.74f,.04f),37);
            Vue("02-Debout-portrait",new Vector3(-.25f,1.53f,-1.69f),new Vector3(.018f,1.327f,0),34);
            Vue("03-Debout-face",new Vector3(1.04f,1.085f,-3.38f),new Vector3(.08f,.915f,0),33);
            Controler(.5f);Controler(1);
            Vue("04-Flexion-large",new Vector3(-3.64f,1.72f,-5.7f),new Vector3(.72f,.60f,-.2f),34);
            Vue("05-Flexion-profil",new Vector3(-2.55f,.65f,-1.27f),new Vector3(0,.728f,0),34);
            Vue("06-Flexion-appuis",new Vector3(-1.38f,.46f,-1.17f),new Vector3(.02f,.382f,.00f),30);
            Vue("07-Flexion-epaule",new Vector3(1.47f,1.14f,-.84f),new Vector3(0,1.06f,-.06f),31);
            Controler(0);
            Vue("08-Arene",new Vector3(1.3f,4.75f,-8.60f),new Vector3(.69f,.12f,-.6f),46);
            File.WriteAllText(Path.GetFullPath("../Tests/Rapports/Deformations.txt"),s.ToString());
            Object.DestroyImmediate(peau);Object.DestroyImmediate(tete);
            Debug.Log("SYLVE | Huit épreuves de contrôle dans "+dossier);
            if(!Application.isBatchMode)EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
        }
        public static void VersPNG(Camera cam,string fichier,int w,int h)
        {
            var ancienne=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
            var tex=new Texture2D(w,h,TextureFormat.RGB24,false,false);
            var prev=cam.targetTexture;
            try
            {
                cam.targetTexture=rt;
                cam.aspect=w/(float)h;
                cam.Render();
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,w,h),0,0);
                tex.Apply();
                File.WriteAllBytes(fichier,tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture=prev;cam.ResetAspect();
                RenderTexture.active=ancienne;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);
            }
        }
    }
}
