Shader "SkyFX/MeteorRock"
{
    Properties
    {
        _Noise ("Noise", 2D) = "gray" {}
        _RockA ("Rock A", Color) = (0.07, 0.06, 0.055, 1)
        _RockB ("Rock B", Color) = (0.27, 0.22, 0.18, 1)
        _Hot ("Hot", Color) = (1, 0.36, 0.06, 1)
        _Core ("Core", Color) = (1, 0.82, 0.5, 1)
        _Heat ("Heat", Range(0, 3)) = 1
        _Dir ("Direction", Vector) = (0, -1, 0, 0)
        _Tile ("Tile", Float) = 1.3
        _FogMix ("Fog Mix", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"

            sampler2D _Noise;
            float4 _RockA, _RockB, _Hot, _Core, _Dir;
            float _Heat, _Tile, _FogMix;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 op : TEXCOORD0;
                float3 on : TEXCOORD1;
                float3 wn : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.op = v.vertex.xyz;
                o.on = v.normal;
                o.wn = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float4 Tri(float3 p, float3 n)
            {
                float3 w = pow(abs(n), 4);
                w /= (w.x + w.y + w.z);
                return tex2D(_Noise, p.yz) * w.x + tex2D(_Noise, p.zx) * w.y + tex2D(_Noise, p.xy) * w.z;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                float3 on = normalize(i.on);
                float4 a = Tri(i.op * _Tile, on);
                float4 b = Tri(i.op * _Tile * 3.1 + 0.37, on);
                float3 albedo = lerp(_RockA.rgb, _RockB.rgb, saturate(a.r * 0.8 + b.r * 0.5 - 0.25));
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float3 light = _LightColor0.rgb * saturate(dot(n, l)) + ShadeSH9(float4(n, 1));
                float face = saturate(dot(n, normalize(_Dir.xyz)) * 0.5 + 0.5);
                float front = face * face * face;
                float crack = smoothstep(0.6, 0.88, a.g) + smoothstep(0.7, 0.95, b.g) * 0.7;
                float flick = 0.8 + 0.2 * sin(_Time.y * 7 + i.op.x * 5 + i.op.y * 3);
                float3 hot = lerp(_Hot.rgb, _Core.rgb, front * front);
                float3 emis = hot * (crack * (0.25 + 3.2 * front) + front * front * front * 3.0) * _Heat * flick;
                float3 col = albedo * light * (1 - front * 0.75 * saturate(_Heat)) + emis;
                float3 fogged = col;
                UNITY_APPLY_FOG(i.fogCoord, fogged);
                col = lerp(col, fogged, _FogMix);
                return float4(col, 1);
            }
            ENDCG
        }
    }
}
