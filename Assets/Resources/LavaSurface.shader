Shader "OnlyClimb/World/LavaSurface"
{
    Properties
    {
        _MainTex ("Lava Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 0.42, 0.2, 1)
        _HotColor ("Hot Color", Color) = (1, 0.58, 0.26, 1)
        _Intensity ("Intensity", Float) = 1.6
        _HotIntensity ("Hot Intensity", Float) = 2.5
        _Tile ("World Tile Size", Float) = 40
        _Flow ("Flow", Vector) = (0.012, 0.007, -0.005, 0.009)
        _Dim ("Dim", Float) = 0.8
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Color, _HotColor, _Flow;
            float _Intensity, _HotIntensity, _Tile, _Dim;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.wp.xz / _Tile;
                float3 a = tex2D(_MainTex, uv + _Flow.xy * t).rgb;
                float3 b = tex2D(_MainTex, uv * 0.43 + _Flow.zw * t).rgb;
                float n = tex2D(_MainTex, uv * 0.07 + float2(t * 0.002, -t * 0.0015)).r;

                float3 c = lerp(a, b, 0.45);
                float pulse = 0.8 + 0.35 * sin(t * 0.7 + n * 6.2831);
                c *= _Color.rgb * _Intensity * pulse;
                float hot = pow(saturate(max(a.r, b.r) * 1.05), 5);
                c += _HotColor.rgb * hot * _HotIntensity * pulse;
                c *= lerp(0.55, 1.15, n);
                c *= _Dim;
                c = c / (1.0 + c * 0.12);

                float dist = length(i.wp - _WorldSpaceCameraPos);
                float fog = saturate(dist * unity_FogParams.z + unity_FogParams.w);
                if (unity_FogParams.z == 0 && unity_FogParams.w == 0) fog = 1;
                c = lerp(unity_FogColor.rgb, c, fog);
                return float4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
