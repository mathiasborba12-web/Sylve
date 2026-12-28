using UnityEngine;
namespace Sylve
{
    [ExecuteAlways,RequireComponent(typeof(Camera))]
    public sealed class Optique : MonoBehaviour
    {
        public Shader shader;
        [Range(.35f,90)] public float distance=4;
        [Range(0,2)] public float ouverture=1;
        [Range(.5f,1.5f)] public float exposition=1;
        Material mat;
        [System.NonSerialized] public RenderTexture ensemble;
        public long images {get; private set;}
        void OnEnable() {GetComponent<Camera>().depthTextureMode|=DepthTextureMode.Depth;}
        void OnDisable()
        {
            if(mat!=null){if(Application.isPlaying)Destroy(mat);else DestroyImmediate(mat);}
        }
        void OnRenderImage(RenderTexture source,RenderTexture destination)
        {
            images++;
            if(ensemble)source=ensemble;
            if(!shader||!shader.isSupported){Graphics.Blit(source,destination);return;}
            if(!mat)mat=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            mat.SetFloat("_Distance",distance);
            mat.SetFloat("_Ouverture",ouverture);
            mat.SetFloat("_Exposition",exposition);
            if(ouverture<.02f)
            {
                mat.SetTexture("_Douce",source);
                Graphics.Blit(source,destination,mat,2);return;
            }
            var a=RenderTexture.GetTemporary(source.width/2,source.height/2,0,RenderTextureFormat.ARGBHalf);
            var b=RenderTexture.GetTemporary(a.width,a.height,0,RenderTextureFormat.ARGBHalf);
            a.filterMode=b.filterMode=FilterMode.Bilinear;
            Graphics.Blit(source,a,mat,0);
            Graphics.Blit(a,b,mat,1);
            mat.SetTexture("_Douce",b);
            Graphics.Blit(source,destination,mat,2);
            RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b);
        }
    }
}
