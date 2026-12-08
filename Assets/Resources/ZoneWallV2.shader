Shader "Hidden/ZoneWallV2"
{
    Properties
    {
        _Color ("Color", Color) = (0.25, 0.85, 1, 1)
        _Tiles ("Tiles", Float) = 40
        _Pulse ("Pulse", Float) = 0
        _PlayerPos ("Player Feet", Vector) = (0, 0, 0, 0)
        _FadeDist ("Near Fade", Float) = 18
        _Band ("Height Band", Float) = 12
        _Preview ("Preview", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Tiles, _Pulse, _FadeDist, _Band, _Preview;
            float4 _PlayerPos;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wp : TEXCOORD1;
                float3 n : TEXCOORD2;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.n = mul((float3x3)unity_ObjectToWorld, float3(v.vertex.x, 0, v.vertex.z));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y;
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float3 N = normalize(i.n);
                float rim = 1 - abs(dot(N, V));
                rim = rim * rim * rim;

                float dyFeet = i.wp.y - _PlayerPos.y;
                float dyBody = dyFeet - 1.5;
                float band = saturate(1 - abs(dyBody) / _Band);
                band *= band;

                float near = saturate(1 - distance(i.wp.xz, _PlayerPos.xz) / _FadeDist);
                near *= near;

                float ring = exp(-abs(dyFeet - 0.05) / 0.12);
                float ringGlow = exp(-abs(dyFeet) / 0.9) * 0.35;

                if (_Preview > 0.5)
                {
                    float dash = step(0.45, frac(i.uv.x * _Tiles * 0.5 - t * 0.2));
                    float a = (ring * 0.85 + ringGlow * 0.4) * dash + band * rim * 0.03;
                    return fixed4(1, 1, 1, saturate(a));
                }

                float u = i.uv.x * _Tiles;
                float w = i.wp.y * 0.55;
                float2 g = float2(u + w, u - w);
                float2 f = abs(frac(g) - 0.5);
                float grid = smoothstep(0.43, 0.5, max(f.x, f.y));

                float scan = pow(saturate(sin((i.wp.y * 0.3 - t * 0.9) * 6.2831) * 0.5 + 0.5), 14);
                float flow = 0.5 + 0.5 * sin(u * 0.7 + t * 1.5 + i.wp.y * 0.2);

                float a = band * (0.03 + 0.38 * rim)
                        + near * band * (0.06 + 0.55 * grid + 0.35 * scan * flow)
                        + ring + ringGlow;

                float beat = 0.5 + 0.5 * sin(t * 9);
                a *= 1 + _Pulse * (0.5 + 0.7 * beat);

                float3 col = _Color.rgb * (1 + 0.8 * grid * near) + ring * 0.35;
                return fixed4(col, saturate(a));
            }
            ENDCG
        }
    }
    FallBack Off
}
