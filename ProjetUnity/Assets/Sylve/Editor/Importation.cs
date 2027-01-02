using UnityEditor;
using UnityEngine;
using System.IO;
using System.Text;
using System.Linq;

namespace Sylve.Editeur
{
    internal sealed class Importation : AssetPostprocessor
    {
        const string Art="Assets/Sylve/Art/";
        void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith(Art+"Textures/"))return;
            var imp=(TextureImporter)assetImporter;
            imp.textureType=assetPath.Contains("_Normale") ? TextureImporterType.NormalMap:TextureImporterType.Default;
            imp.sRGBTexture=!assetPath.Contains("_Surface") && !assetPath.Contains("_Normale");
            imp.npotScale=TextureImporterNPOTScale.None;
            imp.filterMode=FilterMode.Trilinear;
            imp.anisoLevel=6; imp.mipmapEnabled=true;
            imp.maxTextureSize=4096;
            imp.alphaIsTransparency=false;
            imp.wrapMode=assetPath.EndsWith("/Liasse.png") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.textureCompression=TextureImporterCompression.CompressedHQ;
            imp.compressionQuality=60;
            imp.mipMapsPreserveCoverage=assetPath.Contains("_Decoupe");
            if(imp.mipMapsPreserveCoverage) imp.alphaTestReferenceValue=.43f;
        }
        void OnPreprocessModel()
        {
            if(assetPath!=Art+"Sylve.fbx")return;
            var imp=(ModelImporter)assetImporter;
            imp.animationType=ModelImporterAnimationType.Generic;
            imp.importAnimation=false;
            imp.importBlendShapes=true;
            imp.importCameras=false; imp.importLights=false;
            imp.importNormals=ModelImporterNormals.Import;
            imp.importTangents=ModelImporterTangents.CalculateMikk;
            imp.importBlendShapeNormals=ModelImporterNormals.Calculate;
            imp.materialImportMode=ModelImporterMaterialImportMode.None;
            imp.isReadable=true;
            imp.addCollider=false;
            imp.useFileScale=true;
            imp.globalScale=1f;
            imp.sortHierarchyByName=false;
            imp.optimizeGameObjects=false;
            imp.meshCompression=ModelImporterMeshCompression.Off;
        }
        public static void Mesurer()
        {
            AssetDatabase.ImportAsset(Art+"Sylve.fbx",ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Sylve.fbx");
            var o=Object.Instantiate(prefab);
            var s=new StringBuilder("FBX • Unity "+Application.unityVersion+"\n");
            foreach(var t in o.GetComponentsInChildren<Transform>())
                s.AppendLine(t.name+" "+t.position.ToString("F4")+"  échelle "+t.lossyScale.ToString("F3"));
            foreach(var r in o.GetComponentsInChildren<Renderer>(true))
                s.AppendLine(r.name+" rendu • "+r.GetType().Name);
            foreach(var r in o.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m=r.sharedMesh;
                s.AppendLine($"{r.name} peau • {m.vertexCount} sommets • {m.triangles.Length/3} triangles • {r.bones.Length} os • {m.blendShapeCount} correctifs");
                for(int i=0;i<m.blendShapeCount;i++)s.AppendLine(m.GetBlendShapeName(i));
            }
            s.AppendLine("Clips = "+AssetDatabase.LoadAllAssetsAtPath(Art+"Sylve.fbx").OfType<AnimationClip>().Count());
            File.WriteAllText(Path.GetFullPath("../Tests/Rapports/Importation.txt"),s.ToString());
            if(o.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length!=2)
                throw new System.Exception("Peau ou masque non lié à l'armature.");
            Object.DestroyImmediate(o);
            Debug.Log("SYLVE | Import FBX contrôlé");
        }
    }
}
