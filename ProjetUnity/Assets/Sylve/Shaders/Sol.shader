Shader "Sylve/Sol"
{
    Properties
    {
        _MainTex("Pigment", 2D) = "white" {}
        _BumpMap("Relief", 2D) = "bump" {}
        _Color("Teinte",Color)=(1,1,1,1)
        _Force("Intensité du relief",Range(0,2))=.72
        _Nuance("Deuxième échelle",Range(0,1))=.26
        _Lisse("Brillance",Range(0,1))=.13
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "Queue"="Geometry"}
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        #pragma multi_compile_instancing
        sampler2D _MainTex, _BumpMap;
        float _Force,_Lisse,_Nuance;
        half4 _Color;
        struct Input {float2 uv_MainTex; float4 color:COLOR;};
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 uv=i.uv_MainTex;
            float2 rot=float2(uv.x*.78-uv.y*.63,uv.x*.63+uv.y*.78);
            half3 tex=tex2D(_MainTex,uv).rgb;
            half3 patchColor=tex2D(_MainTex,rot*.29+.27).rgb;
            float3 n = UnpackNormal(tex2D(_BumpMap,uv));
            o.Albedo=lerp(tex,patchColor,_Nuance)*i.color.rgb*_Color.rgb;
            n.xy*=_Force;
            o.Normal=normalize(n);
            o.Smoothness=_Lisse;
            o.Metallic=0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
