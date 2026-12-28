Shader "Sylve/Feuillage"
{
    Properties {
        _MainTex("Espèces",2D)="white"{}
        _Color("Teinte",Color)=(1,1,1,1)
        _Cutoff("Découpe",Range(.1,.9))=.46
        _Rebond("Transmission",Range(0,.8))=.19
    }
    SubShader
    {
        Tags {"RenderType"="TransparentCutout" "Queue"="AlphaTest" "IgnoreProjector"="True"}
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert alphatest:_Cutoff addshadow fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        half4 _Color;
        half _Rebond;
        struct Input {float2 uv_MainTex;float4 color:COLOR;};
        void surf (Input i,inout SurfaceOutput o)
        {
            fixed4 leaf=tex2D(_MainTex,i.uv_MainTex);
            o.Albedo=leaf.rgb*_Color.rgb*i.color.rgb;
            o.Emission=o.Albedo*_Rebond;
            o.Alpha=leaf.a;
        }
        ENDCG
    }
    Fallback "Transparent/Cutout/VertexLit"
}
