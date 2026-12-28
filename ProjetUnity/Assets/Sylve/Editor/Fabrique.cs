using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Sylve.Editeur
{
    internal static partial class Fabrique
    {
        public const string Scene="Assets/Sylve/Scenes/Clairiere.unity";
        const string Art="Assets/Sylve/Art/";
        static Texture2D Texture(string nom)
        {
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Textures/"+nom+".png");
            if(!t) throw new InvalidDataException("Texture manquante "+nom);
            return t;
        }
        static Color Hex(string code)
        {
            if(!ColorUtility.TryParseHtmlString("#"+code,out Color col))throw new FormatException(code);
            return col;
        }
        static Material Creer(string nom,string shader="Standard",string teinte="ffffff")
        {
            var sh=Shader.Find(shader);
            if(!sh) throw new Exception("Shader introuvable "+shader);
            var mat=new Material(sh){name=nom};
            if(mat.HasProperty("_Color"))mat.SetColor("_Color",Hex(teinte));
            if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.21f);
            mat.enableInstancing=shader!="Sylve/Ciel" && shader!="Sylve/Ombre douce";
            return Geometrie.Sauver(mat,Art+"Matieres/"+nom+".mat");
        }
        static Material Matiere(string nom,bool lumineux)
        {
            var m=Creer(nom);
            m.mainTexture=Texture(nom+"_Teinte");
            m.SetTexture("_BumpMap",Texture(nom+"_Normale"));m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale",.87f);
            m.SetTexture("_MetallicGlossMap",Texture(nom+"_Surface"));m.EnableKeyword("_METALLICGLOSSMAP");
            m.SetFloat("_GlossMapScale",.88f);
            if(lumineux)
            {
                m.EnableKeyword("_EMISSION");m.SetTexture("_EmissionMap",Texture(nom+"_Lueur"));
                m.SetColor("_EmissionColor",Color.white*.85f);
                m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }
        static Material Brut(string nom,float force,float variation)
        {
            var m=Creer(nom,"Sylve/Sol");
            m.mainTexture=Texture(nom+"_Teinte");m.SetTexture("_BumpMap",Texture(nom+"_Normale"));
            m.SetFloat("_Force",force);m.SetFloat("_Nuance",variation);
            return m;
        }
        static GameObject Prefab(GameObject g,string nom)
        {
            var a=PrefabUtility.SaveAsPrefabAsset(g,Art+nom+".prefab");
            Object.DestroyImmediate(g);
            return a;
        }
        static void ConstruirePlateforme(RessourcesSylve r)
        {
            var p=new GameObject("Plateforme");
            var d=new Geometrie();d.Disque(5.045f,0,3.8f);d.Installer(p.transform,"Sol circulaire",r.sol,true,false);
            var e=new Geometrie();
            e.Anneau(4.93f,.217f,.003f);
            e.Anneau(5.035f,.032f,.001f,-.062f);
            e.Installer(p.transform,"Bord mousse",r.sapin,false,false);
            var c=new Geometrie();
            c.Anneau(4.955f,.100f,.004f);
            c.Anneau(4.778f,.021f,.003f);
            c.Installer(p.transform,"Cercle ivoire",r.ivoire,false,false);
            var b=new Geometrie();
            b.Anneau(4.864f,.019f,.004f);
            for(int i=0;i<48;i++)
            {
                var t=Geometrie.Tour(i*2*Mathf.PI/48);
                var g=Vector3.Cross(t,Vector3.up);
                float h=i%4==0?.112f:.046f;
                var m=t*4.74f+Vector3.up*.005f;
                int a=b.Point(m+t*h,Vector2.zero,Color.white);
                b.Point(m+g*.029f,Vector2.right,Color.white);
                b.Point(m-t*h,Vector2.one,Color.white);
                b.Point(m-g*.029f,Vector2.up,Color.white);
                b.Quad(a,a+3,a+2,a+1);
            }
            b.Installer(p.transform,"Incrustations",r.laiton,false,false);
            r.plateforme=Prefab(p,"Plateforme");
            var tache=new Geometrie();tache.Tache(Vector3.zero,1,1,1);
            r.tache=Geometrie.Sauver(tache.Faire("Appui",true),Art+"Maillages/Appui.asset");
            var cible=new GameObject("Cible");
            var boule=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(boule.GetComponent<Collider>());
            boule.transform.SetParent(cible.transform,false);
            boule.transform.localPosition=Vector3.up*.63f;
            boule.transform.localScale=Vector3.one*.357f;
            boule.name="Graine ambrée";
            var mr=boule.GetComponent<MeshRenderer>();mr.sharedMaterial=r.orbe;mr.receiveShadows=false;
            var cercles=new Geometrie();
            cercles.Anneau(.362f,.056f,.008f,0,76);cercles.Anneau(.435f,.012f,.008f,0,76);
            cercles.Installer(cible.transform,"Zone objectif",r.halo,false,false);
            var filet=new Geometrie();filet.Anneau(.234f,.017f,0,0,76);
            var bande=filet.Installer(cible.transform,"Orbite",r.halo,false,false);
            bande.transform.localPosition=Vector3.up*.625f;
            bande.transform.localRotation=Quaternion.Euler(14,32,19);
            var ombre=Geometrie.Afficher(cible.transform,"Ombre",r.tache,r.ombre,false);
            ombre.transform.localScale=new Vector3(.26f,1,.26f);
            ombre.transform.localPosition=Vector3.up*.0025f;
            r.cible=Prefab(cible,"Cible");
        }
        static RessourcesSylve Palette()
        {
            foreach(var rep in new[]{"Matieres","Maillages"})
                if(!AssetDatabase.IsValidFolder(Art+rep))AssetDatabase.CreateFolder(Art.TrimEnd('/'),rep);
            var r=ScriptableObject.CreateInstance<RessourcesSylve>();
            r.name="Palette";
            r.modele=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Sylve.fbx");
            r.peau=Matiere("Peau",false);r.couronne=Matiere("Couronne",true);
            r.sol=Brut("Terre",.42f,.26f);r.prairie=Brut("Prairie",.61f,.48f);
            r.roche=Brut("Roche",.82f,.24f);r.ecorce=Brut("Ecorce",.76f,0);
            r.flore=Creer("Sous-bois","Sylve/Feuillage");
            r.flore.mainTexture=Texture("Flore_Decoupe");
            r.feuilles=Creer("Canopée","Sylve/Feuillage");
            r.feuilles.mainTexture=r.flore.mainTexture;
            r.feuilles.SetFloat("_Rebond",.22f);
            r.ciel=Creer("Ciel","Sylve/Ciel");
            r.ombre=Creer("Contact","Sylve/Ombre douce","351b0d8c");
            r.ivoire=Creer("Ivoire","Standard","fff1c8");
            r.sapin=Creer("Pin","Standard","394c3c");
            r.laiton=Creer("Laiton","Standard","d1a153");
            r.orbe=Creer("Graine","Standard","ff8415");
            r.orbe.SetFloat("_Glossiness",.68f);
            r.orbe.SetFloat("_Metallic",.09f);
            r.orbe.SetColor("_EmissionColor",new Color(.72f,.195f,.008f));
            r.orbe.EnableKeyword("_EMISSION");
            r.halo=Creer("Cible","Standard","ef6105");
            r.halo.SetColor("_EmissionColor",new Color(.74f,.088f,.003f));
            r.halo.EnableKeyword("_EMISSION");
            ConstruirePlateforme(r);
            return Geometrie.Sauver(r,"Assets/Sylve/Resources/Palette.asset");
        }
        public static void Jour(RessourcesSylve r)
        {
            var lum=new GameObject("Soleil • matin").AddComponent<Light>();
            lum.type=LightType.Directional;
            lum.color=Hex("fff0d6");lum.intensity=1.08f;
            lum.transform.rotation=Quaternion.Euler(43,32,0);
            lum.shadows=LightShadows.Soft;lum.shadowStrength=.78f;
            lum.shadowBias=.075f;lum.shadowNormalBias=.21f;lum.shadowNearPlane=.15f;
            RenderSettings.sun=lum;
            var reflet=new GameObject("Lumière du ciel").AddComponent<Light>();
            reflet.type=LightType.Directional;
            reflet.color=Hex("daeeff");reflet.intensity=.48f;
            reflet.transform.rotation=Quaternion.Euler(24,-133,0);
            reflet.shadows=LightShadows.None;
            RenderSettings.skybox=r.ciel;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=Hex("b8d5f1");
            RenderSettings.ambientEquatorColor=Hex("b7c8b0");
            RenderSettings.ambientGroundColor=Hex("b29773");
            RenderSettings.ambientIntensity=.8f;
            RenderSettings.reflectionIntensity=.39f;
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=Hex("d7e3cf");
            RenderSettings.fogDensity=.010f;
        }
        public static void Performance(bool leger) => Simulation.Performance(leger);
        public static Camera Objectif()
        {
            var cam=new GameObject("Caméra de tournage").AddComponent<Camera>();
            cam.tag="MainCamera";
            cam.clearFlags=CameraClearFlags.Skybox;
            cam.fieldOfView=42;
            cam.nearClipPlane=.028f;cam.farClipPlane=168;
            cam.allowHDR=true;cam.allowMSAA=true;
            var lens=cam.gameObject.AddComponent<Optique>();
            lens.shader=Shader.Find("Hidden/Sylve/Optique");
            cam.renderingPath=RenderingPath.Forward;
            cam.useOcclusionCulling=false;
            return cam;
        }
        [MenuItem("Sylve/Recréer la clairière et ses matières")]
        public static void Preparer()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Performance(false);
            var r=Palette();
            Jour(r);
            var foret=new GameObject("Clairière • lisière");
            new Lisiere().Creer(foret.transform,r);
            var ap=new GameObject("Aperçu de l'arène");
            var pad=(GameObject)PrefabUtility.InstantiatePrefab(r.plateforme,ap.transform);
            Vector3 p=Vector3.forward*Terrains.Rayon(16);
            pad.transform.localPosition=p;
            var rep=(GameObject)PrefabUtility.InstantiatePrefab(r.cible,ap.transform);
            rep.transform.position=p+new Vector3(1.91f,0,-.35f);
            var peau=new Peau(r,ap.transform);
            peau.PoserPourControle(p+Vector3.left*.74f,Quaternion.Euler(0,164,0),0);
            var cam=Objectif();
            cam.transform.position=p+new Vector3(2.84f,1.32f,-5.7f);
            cam.transform.LookAt(p+Vector3.up*.84f);
            AjouterJeu(ap,cam,r);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(s,Scene);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
            AssetDatabase.SaveAssets();
            Debug.Log("SYLVE | Scène créée");
        }
        static partial void AjouterJeu(GameObject apercu,Camera cam,RessourcesSylve r);
    }
}
