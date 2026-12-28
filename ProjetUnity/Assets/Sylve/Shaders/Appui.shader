Shader "Sylve/Ombre douce"
{
    Properties { _Color("Ombre",Color)=(.10,.058,.018,.48) }
    SubShader
    {
        Tags {"Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True"}
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Offset -1,-1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct entree {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            struct sortie {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float force:TEXCOORD1;};
            fixed4 _Color;
            sortie vert(entree v) {sortie o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv*2-1;o.force=v.color.a;return o;}
            fixed4 frag(sortie i):SV_Target
            {
                float t=saturate(1-dot(i.uv,i.uv));
                return fixed4(_Color.rgb,_Color.a*t*t*i.force);
            }
            ENDCG
        }
    }
}
