// Tường sáng của vòng bo: các vạch đứng, dải sáng chạy lên, mờ dần ở đáy và đỉnh. Hiện cả hai mặt, cộng sáng.
Shader "OnlyClimb/FX/ZoneWall"
{
    Properties
    {
        _Color ("Color", Color) = (0.2, 0.85, 1, 1)
        _Tiles ("Vertical Line Count", Float) = 60
        _Intensity ("Intensity", Float) = 1.4
        _Pulse ("Pulse", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Tiles;
            float _Intensity;
            float _Pulse;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y;

                float lines = pow(0.5 + 0.5 * sin(i.uv.x * _Tiles * 6.2831853), 6.0);
                float bands = 0.5 + 0.5 * sin(i.uv.y * 60.0 - t * 1.6);
                float edge = smoothstep(0.0, 0.12, i.uv.y) * (1.0 - smoothstep(0.75, 1.0, i.uv.y));

                float a = (0.10 + 0.18 * bands + 0.45 * lines) * edge;
                a *= 1.0 + _Pulse * (0.5 + 0.5 * sin(t * 9.0));

                return fixed4(_Color.rgb * _Intensity, saturate(a) * _Color.a);
            }
            ENDCG
        }
    }
}
