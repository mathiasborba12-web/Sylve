Shader "Sylve/Ciel"
{
    Properties {
        _Horizon("Horizon",Color)=(.95,.927,.77,1)
        _Zenith("Zénith",Color)=(.28,.615,.83,1)
        _Diffuse("Voile",Color)=(.98,.97,.90,1)
    }
    SubShader
    {
        Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Horizon,_Zenith,_Diffuse;
            struct V {float4 p:SV_POSITION; float3 d:TEXCOORD0;};
            V vert(float4 vertex:POSITION){V o;o.p=UnityObjectToClipPos(vertex);o.d=vertex.xyz;return o;}
            float bruit(float2 p){float2 i=floor(p);float2 f=frac(p);f=f*f*(3-2*f);float4 k=frac(sin(dot(i,float2(11.9,83.8))+float4(0,11.9,83.8,95.7))*7981.3);return lerp(lerp(k.x,k.y,f.x),lerp(k.z,k.w,f.x),f.y);}
            fixed4 frag(V i):SV_Target {
                float3 d=normalize(i.d);
                float y=saturate(d.y);
                half3 col=lerp(_Horizon.rgb,_Zenith.rgb,pow(y,.56));
                float2 u=d.xz/(y+.15)*2.1;
                float n=bruit(u)*.6+bruit(u*2.35)*.27+bruit(u*5.7)*.13;
                col=lerp(col,_Diffuse.rgb,smoothstep(.55,.89,n)*.76*smoothstep(.01,.17,y));
                return fixed4(col,1);
            }
            ENDCG
        }
    }
}
