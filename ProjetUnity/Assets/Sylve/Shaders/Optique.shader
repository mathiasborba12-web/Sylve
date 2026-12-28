Shader "Hidden/Sylve/Optique"
{
    Properties { _MainTex("Source",2D)="black"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Douce;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _MainTex_TexelSize,_Douce_TexelSize;
        float _Distance,_Ouverture,_Exposition;
        float profondeur(float2 p)
        {
            #if UNITY_UV_STARTS_AT_TOP
            if(_MainTex_TexelSize.y<0)p.y=1-p.y;
            #endif
            float d=SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,p);
            return LinearEyeDepth(d);
        }
        // Cercle de confusion uniquement au-delà de la mise au point, pour garder
        // le personnage et ses pieds lisibles quand la cible passe au premier plan.
        float flou(float d)
        {
            return saturate((1-(_Distance+.42)/max(d,.02))*_Ouverture);
        }
        half4 reduction(v2f_img i):SV_Target
        {
            float2 h=abs(_MainTex_TexelSize.xy)*.5;
            half3 col=tex2D(_MainTex,i.uv+h).rgb+tex2D(_MainTex,i.uv-h).rgb;
            col+=tex2D(_MainTex,i.uv+float2(-h.x,h.y)).rgb+tex2D(_MainTex,i.uv+float2(h.x,-h.y)).rgb;
            return half4(col*.25,flou(profondeur(i.uv)));
        }
        half4 diaphragme(v2f_img i):SV_Target
        {
            half4 centre=tex2D(_MainTex,i.uv);
            if(centre.a<.025) return centre;
            float2 rayon=abs(_MainTex_TexelSize.xy)*(_ScreenParams.y/540.)*centre.a*3.1;
            float2 v=float2(.93,.37);
            half4 somme=half4(centre.rgb,1.);
            UNITY_UNROLL
            for(int j=0;j<20;j++)
            {
                v=mul(float2x2(-.73737,-.67549,.67549,-.73737),v);
                float2 p=i.uv+rayon*sqrt((j+.5)/20.)*v;
                half4 c=tex2D(_MainTex,p);
                half w=saturate(c.a*4);
                somme+=half4(c.rgb*w,w);
            }
            return half4(somme.rgb/somme.a,centre.a);
        }
        half4 finition(v2f_img i):SV_Target
        {
            float d=profondeur(i.uv);
            half3 c=tex2D(_MainTex,i.uv).rgb;
            float f=flou(d);
            float2 fl=abs(_MainTex_TexelSize.xy)*f*1.35;
            half3 diffuse=(tex2D(_Douce,i.uv+fl).rgb+tex2D(_Douce,i.uv-fl).rgb+
                tex2D(_Douce,i.uv+float2(-fl.x,fl.y)).rgb+tex2D(_Douce,i.uv+float2(fl.x,-fl.y)).rgb)*.25;
            c=lerp(c,diffuse,smoothstep(.03,.34,f));
            // Occlusion de proximité légère. Les écarts de profondeur importants
            // sont écartés pour ne pas entourer la silhouette d'un halo noir.
            if(d<15 && f<.5)
            {
                float2 rayon=abs(_MainTex_TexelSize.xy)*clamp(54/max(d,.01),3,18);
                float2 u=float2(.90,.435);
                half occlusion=0;
                UNITY_UNROLL
                for(int j=0;j<8;j++)
                {
                    float dz=d-profondeur(i.uv+rayon*u*(j%2==0?1.:.54));
                    occlusion+=smoothstep(.007,.048,dz)*(1-smoothstep(.07,.31,dz));
                    u=mul(float2x2(.7071,-.7071,.7071,.7071),u);
                }
                c*=1-.052*occlusion*(1-smoothstep(.22,.50,f))*(1-smoothstep(11.,15.,d));
            }
            c*=_Exposition;
            // Épaule douce pour l'ivoire du cercle et les reflets intenses.
            c=max(0,c-.004);
            half pic=max(c.r,max(c.g,c.b));
            if(pic>.69)
            {
                half x=pic-.69;
                c*=(.69+.31*x/(x+.31))/pic;
            }
            half gris=dot(c,half3(.2126,.7152,.0722));
            c=lerp(gris.xxx,c,1.04);
            float2 p=i.uv-.5;
            c*=1-.39*dot(p,p);
            return half4(max(0,c),1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment reduction
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment diaphragme
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment finition
            #pragma target 3.0
            ENDCG
        }
    }
    Fallback Off
}
