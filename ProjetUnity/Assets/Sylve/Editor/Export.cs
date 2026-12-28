using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sylve.Editeur
{
    internal static partial class Fabrique
    {
        [MenuItem("Sylve/Ouvrir la clairière")]
        public static void Ouvrir()
        {
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=Scene)
            {
                if(!Application.isBatchMode && !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Scene);
            }
            var jeu=UnityEngine.Object.FindFirstObjectByType<Simulation>();
            if(!jeu || !jeu.cameraJeu || !jeu.palette || !jeu.apercu)
                throw new InvalidDataException("La scène enregistrée est incomplète.");
            Debug.Log($"SYLVE | Scène ouverte {Scene} • {jeu.options.arenes} arènes en mode Play");
        }

        static partial void AjouterJeu(GameObject apercu,Camera cam,RessourcesSylve r)
        {
            var jeu=new GameObject("Sylve • simulation").AddComponent<Simulation>();
            jeu.palette=r;jeu.cameraJeu=cam;jeu.apercu=apercu;
        }
        public static void RegenererEtCompiler()
        {
            Preparer();
            Compiler();
        }
        [MenuItem("Sylve/Compiler le lecteur Windows")]
        public static void Compiler() => CompilerVers("../Application/Sylve.exe");
        // Construire une version séparée pour les contrôles sans toucher au
        // lecteur occupé par une expérience déjà en cours.
        public static void CompilerEssai() => CompilerVers("../.cache/essai-lecteur/Sylve.exe");
        static void CompilerVers(string destination)
        {
            if(!Application.isBatchMode&&!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            PlayerSettings.companyName="Atelier NSI";
            PlayerSettings.productName="Sylve";
            PlayerSettings.bundleVersion="1.0";
            PlayerSettings.defaultScreenWidth=1600;
            PlayerSettings.defaultScreenHeight=900;
            PlayerSettings.runInBackground=true;
            PlayerSettings.resizableWindow=true;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.SplashScreen.show=false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D11});
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            var chemin=Path.GetFullPath(destination);
            Directory.CreateDirectory(Path.GetDirectoryName(chemin));
            AssetDatabase.SaveAssets();
            var rapport=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{Scene},locationPathName=chemin,target=BuildTarget.StandaloneWindows64,
                options=BuildOptions.StrictMode
            });
            var r=rapport.summary;
            Debug.Log($"SYLVE | Compilation {r.result} • {r.totalSize} octets • {r.totalErrors} erreurs • {r.totalWarnings} avertissements");
            if(r.result!=BuildResult.Succeeded)throw new BuildFailedException("Échec du lecteur Windows");
        }
    }
}
