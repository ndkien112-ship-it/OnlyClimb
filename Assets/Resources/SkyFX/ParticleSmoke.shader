Shader "SkyFX/ParticleSmoke"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Lit ("Lit", Range(0, 1)) = 0.75
        _FogMix ("Fog Mix", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Lit, _FogMix;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float3 light : TEXCOORD1; UNITY_FOG_COORDS(2) };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                float3 sky = ShadeSH9(float4(0, 1, 0, 1));
                float sun = saturate(_WorldSpaceLightPos0.y * 2 + 0.3);
                o.light = lerp(float3(1, 1, 1), sky * 0.9 + _LightColor0.rgb * 0.55 * sun, _Lit);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.rgb *= i.light;
                fixed4 f = c;
                UNITY_APPLY_FOG(i.fogCoord, f);
                c.rgb = lerp(c.rgb, f.rgb, _FogMix);
                return c;
            }
            ENDCG
        }
    }
}
