Shader "OnlyClimb/World/Sky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.2, 0.45, 0.85, 1)
        _HorizonColor ("Horizon", Color) = (0.7, 0.8, 0.9, 1)
        _BottomColor ("Bottom", Color) = (0.3, 0.1, 0.05, 1)
        _HorizonSharpness ("Horizon Sharpness", Float) = 0.45
        _SunDir ("Sun Dir", Vector) = (0, 0.5, 0.8, 0)
        _SunColor ("Sun Color", Color) = (1, 0.9, 0.7, 1)
        _SunSize ("Sun Size", Float) = 0.035
        _SunGlow ("Sun Glow", Float) = 0.5
        _MoonColor ("Moon Color", Color) = (0.75, 0.82, 1, 1)
        _Stars ("Stars", Float) = 0
        _StarDensity ("Star Density", Float) = 220
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _TopColor, _HorizonColor, _BottomColor, _SunColor, _MoonColor;
            float4 _SunDir;
            float _HorizonSharpness, _SunSize, _SunGlow, _Stars, _StarDensity;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash(float3 p)
            {
                return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;

                float up = pow(saturate(y), _HorizonSharpness);
                float3 col = lerp(_HorizonColor.rgb, _TopColor.rgb, up);
                float down = saturate(-y * 3.5);
                col = lerp(col, _BottomColor.rgb, down * step(y, 0));

                float3 sd = normalize(_SunDir.xyz);
                float s = dot(d, sd);
                float sun = smoothstep(cos(_SunSize), cos(_SunSize * 0.7), s);
                float glow = pow(saturate(s), 12) * _SunGlow + pow(saturate(s), 180) * _SunGlow * 2;
                float aboveSun = saturate(sd.y * 6 + 0.6);
                col += _SunColor.rgb * (sun * 6 + glow) * aboveSun;

                float m = dot(d, -sd);
                float moon = smoothstep(cos(0.025), cos(0.02), m);
                col += _MoonColor.rgb * (moon * 1.5 + pow(saturate(m), 60) * 0.15) * _Stars;

                float3 p = d * _StarDensity;
                float3 cell = floor(p);
                float h = hash(cell);
                float3 f = frac(p) - 0.5;
                float star = step(0.986, h) * smoothstep(0.22, 0.0, length(f));
                star *= 0.55 + 0.45 * sin(_Time.y * (2 + h * 4) + h * 60);
                col += star * _Stars * saturate(y * 5) * float3(0.9, 0.95, 1);

                return float4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
