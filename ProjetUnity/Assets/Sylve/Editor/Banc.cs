using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.IO;
using System.Text;
using System.Linq;
namespace Sylve.Editeur
{
    internal static class Banc
    {
        const string EnCours="Sylve.ControleDeScene";
        const string EnAttente="Sylve.AttenteImport";
        static double debut;

        [InitializeOnLoadMethod]
        static void RejoindreControle()
        {
            if(!Application.isBatchMode)return;
            if(SessionState.GetBool(EnAttente,false))
            {
                debut=EditorApplication.timeSinceStartup;
                EditorApplication.update-=ApresOuverture;
                EditorApplication.update+=ApresOuverture;
                return;
            }
            if(!SessionState.GetBool(EnCours,false))return;
            debut=EditorApplication.timeSinceStartup;
            EditorApplication.update-=Observer;
            EditorApplication.update+=Observer;
        }

        // Exercice de la scène enregistrée dans le mode Play de l'éditeur.
        // La méthode est invoquée uniquement par le banc de tests en mode batch.
        public static void Clairiere()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Contrôle réservé au mode batch.");
            Fabrique.Ouvrir();
            // Laisser les rappels différés de l'éditeur (index de recherche et
            // importation) se terminer avant le changement de domaine de Play.
            SessionState.SetBool(EnAttente,true);
            RejoindreControle();
        }

        static void ApresOuverture()
        {
            if(EditorApplication.isUpdating || EditorApplication.isCompiling ||
                EditorApplication.timeSinceStartup-debut<2)return;
            EditorApplication.update-=ApresOuverture;
            SessionState.EraseBool(EnAttente);
            SessionState.SetBool(EnCours,true);
            RejoindreControle();
            EditorApplication.EnterPlaymode();
        }

        static void Observer()
        {
            var rapport=new StringBuilder();
            int code=0;
            try
            {
                if(EditorApplication.timeSinceStartup-debut>70)
                    throw new TimeoutException("Le contrôle de la clairière a dépassé le délai.");
                if(!EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode)return;
                var jeu=UnityEngine.Object.FindFirstObjectByType<Simulation>();
                if(!jeu || jeu.tours<350)return;
                void Verifier(bool test,string message)
                {
                    if(!test)throw new InvalidOperationException(message);
                    rapport.AppendLine("OK  "+message);
                }
                rapport.AppendLine($"Unity {Application.unityVersion} • Play Mode • {SceneManager.GetActiveScene().path}");
                Verifier(SceneManager.GetActiveScene().path==Fabrique.Scene,"scène Clairiere ouverte");
                Verifier(!jeu.Apprendre&&!jeu.Comparer && jeu.reseau!=null,"réseau local figé, aucune liaison d'apprentissage");
                Verifier(!jeu.apercu.activeInHierarchy && jeu.arenes.Length==16,"aperçu désactivé et 16 arènes actives");
                Verifier(jeu.arenes.All(a=>a.peau!=null && a.cible.gameObject.activeInHierarchy && !a.fermee && a.agent==null),
                    "16 personnages et cibles, sans agent connecté à Python");
                Verifier(jeu.cameraJeu.enabled && jeu.cadrage.plan==4,"caméra de trois quarts active");
                Verifier(jeu.journal.termines>0 && jeu.decisions>0,"épisodes achevés sous gravité et commandes du modèle initial");
                rapport.AppendLine($"{jeu.tours} pas physiques, {jeu.decisions} décisions, {jeu.journal.termines} épisodes");
            }
            catch(Exception e) {code=3;rapport.AppendLine(e.ToString());}
            SessionState.EraseBool(EnCours);
            EditorApplication.update-=Observer;
            Debug.Log("SYLVE | "+rapport);
            var fichier=Path.GetFullPath("../Tests/Rapports/Scene.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier,rapport.ToString());
            EditorApplication.Exit(code);
        }

        public static void Mannequin()
        {
            if(!Application.isBatchMode) throw new System.InvalidOperationException("Utiliser le script de test en mode batch.");
            var s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Vérification PhysX").AddComponent<ControlePhysique>();
            EditorSceneManager.SaveScene(s, "Assets/Sylve/Scenes/BancPhysique.unity");
            Debug.Log("SYLVE | Ouverture du banc PhysX en Play Mode");
            EditorApplication.EnterPlaymode();
        }
    }
}
