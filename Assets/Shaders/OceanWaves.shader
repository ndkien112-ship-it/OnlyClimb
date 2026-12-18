Shader "OnlyClimb/Ocean"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.01, 0.08, 0.16, 1)
        _Shallow ("Scatter", Color) = (0.03, 0.36, 0.42, 1)
        _Foam ("Foam", Color) = (0.93, 0.97, 1, 1)
        _Smooth ("Smoothness", Range(0, 1)) = 0.92
        _WaveA ("Wave A (dirX dirZ steep length)", Vector) = (1, 0.35, 0.16, 42)
        _WaveB ("Wave B", Vector) = (0.35, 1, 0.13, 23)
        _WaveC ("Wave C", Vector) = (-0.7, 0.55, 0.09, 11)
        _WaveD ("Wave D", Vector) = (0.25, -1, 0.07, 17)
        _WaveE ("Wave E", Vector) = (-0.45, -0.9, 0.06, 31)
        _Speed ("Speed", Float) = 1
        _FoamStart ("Foam Height", Float) = 0.75
        _Fresnel ("Fresnel Power", Float) = 4
        _Detail ("Detail Ripples", Range(0, 1)) = 0.55
        _Horizon ("Horizon", Color) = (0.5, 0.66, 0.78, 1)
        _SeaFade ("Wave Fade small(xy) big(zw)", Vector) = (220, 380, 480, 680)
        _SkyFade ("Horizon Fade Start End", Vector) = (450, 1900, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow
        #pragma target 3.0

        fixed4 _Deep, _Shallow, _Foam, _Horizon;
        float4 _SeaFade, _SkyFade;
        half _Smooth, _Detail;
        float4 _WaveA, _WaveB, _WaveC, _WaveD, _WaveE;
        float _Speed, _FoamStart, _Fresnel;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float waveH;
            INTERNAL_DATA
        };

        float3 Gerstner(float4 w, float3 p, inout float3 t, inout float3 b)
        {
            float k = 6.28318 / w.w;
            float c = sqrt(9.8 / k) * _Speed;
            float2 d = normalize(w.xy);
            float f = k * (dot(d, p.xz) - c * _Time.y);
            float a = w.z / k;
            float s = sin(f);
            float co = cos(f);
            t += float3(-d.x * d.x * w.z * s, d.x * w.z * co, -d.x * d.y * w.z * s);
            b += float3(-d.x * d.y * w.z * s, d.y * w.z * co, -d.y * d.y * w.z * s);
            return float3(d.x * a * co, a * s, d.y * a * co);
        }

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float3 t = float3(1, 0, 0);
            float3 b = float3(0, 0, 1);
            float dist = distance(wp.xz, _WorldSpaceCameraPos.xz);
            float fs = 1 - smoothstep(_SeaFade.x, _SeaFade.y, dist);
            float fb = 1 - smoothstep(_SeaFade.z, _SeaFade.w, dist);
            float4 a = _WaveA; a.z *= fb;
            float4 bb = _WaveB; bb.z *= fb;
            float4 c = _WaveC; c.z *= fs;
            float4 d = _WaveD; d.z *= fs;
            float4 e = _WaveE; e.z *= fb;
            float3 p = wp;
            p += Gerstner(a, wp, t, b);
            p += Gerstner(bb, wp, t, b);
            p += Gerstner(c, wp, t, b);
            p += Gerstner(d, wp, t, b);
            p += Gerstner(e, wp, t, b);
            float3 n = normalize(cross(b, t));
            v.vertex.xyz = mul(unity_WorldToObject, float4(p, 1)).xyz;
            v.normal = normalize(mul((float3x3)unity_WorldToObject, n));
            v.tangent = float4(normalize(mul((float3x3)unity_WorldToObject, normalize(t))), -1);
            o.waveH = p.y - wp.y;
        }

        float2 Ripple(float2 p, float2 dir, float len, float amp, float spd)
        {
            float k = 6.28318 / len;
            float2 d = normalize(dir);
            float f = k * dot(d, p) - _Time.y * spd * sqrt(9.8 * k);
            return d * (amp * k * cos(f));
        }

        float Noise2(float2 p)
        {
            return sin(p.x * 0.31 + sin(p.y * 0.17) * 2.1) * sin(p.y * 0.23 + sin(p.x * 0.13) * 1.7);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 xz = IN.worldPos.xz;
            float dist = distance(xz, _WorldSpaceCameraPos.xz);
            float far = smoothstep(_SkyFade.x, _SkyFade.y, dist);
            float near = 1 - smoothstep(_SeaFade.z, _SeaFade.w, dist);
            float close = 1 - smoothstep(30, 260, dist);

            float2 g = 0;
            g += Ripple(xz, float2(0.8, 0.6), 3.7, 0.05, 1);
            g += Ripple(xz, float2(-0.5, 0.9), 2.3, 0.035, 1);
            g += Ripple(xz, float2(0.95, -0.3), 1.6, 0.025, 1);
            g += Ripple(xz, float2(-0.2, -1), 1.1, 0.018, 1);
            g += Ripple(xz, float2(0.6, 0.2), 6.1, 0.07, 1);
            g *= _Detail * (0.25 + 0.75 * close) * near;
            o.Normal = normalize(float3(-g.x, -g.y, 1));

            float3 wn = normalize(WorldNormalVector(IN, o.Normal));
            float3 vd = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float fres = pow(1 - saturate(dot(vd, wn)), _Fresnel);

            float h = IN.waveH;
            float n1 = Noise2(xz * 1.0) * 0.5 + Noise2(xz * 2.7 + 13.1) * 0.3 + Noise2(xz * 6.3 - 7.7) * 0.2;
            float lace = saturate(n1 * 1.6 + 0.45);
            float crest = smoothstep(_FoamStart, _FoamStart + 0.6, h + n1 * 0.25);
            float foam = crest * lace * near;

            float scatter = saturate(h * 0.45 + 0.25) * (1 - fres);
            float3 col = lerp(_Deep.rgb, _Shallow.rgb, scatter);
            col = lerp(col, _Deep.rgb * 0.6, fres * 0.5);
            col = lerp(col, _Foam.rgb, foam * 0.9);
            col = lerp(col, _Horizon.rgb, far * 0.85);
            o.Albedo = col;
            o.Smoothness = lerp(lerp(_Smooth, 0.3, foam), 0.6, far);
            o.Metallic = 0;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
