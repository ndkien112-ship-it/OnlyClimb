// Shader UI cho nút Shop: nền dung nham chảy + viền vàng bo góc + vệt sáng quét + hiệu ứng hover.
// Mode 0 = khung nút (Button), Mode 1 = icon (tô sáng theo hình bóng của sprite).
Shader "OnlyClimb/UI/LavaButton"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _Mode ("Mode (0 = Button, 1 = Icon)", Float) = 0
        _Hover ("Hover", Range(0,1)) = 0
        _Shape ("Icon Shape (Mode 2): 0 coin, 1 gem, 2 clock, 3 skull", Float) = 0

        _Aspect ("Aspect (width / height)", Float) = 1
        _Radius ("Corner Radius", Range(0.02,0.5)) = 0.24
        _BorderWidth ("Border Width", Range(0.01,0.2)) = 0.055
        _ColDark ("Lava Dark", Color) = (0.22,0.03,0.03,1)
        _ColMid ("Lava Mid", Color) = (0.86,0.2,0.05,1)
        _ColHot ("Lava Hot", Color) = (1,0.72,0.12,1)
        _BorderLight ("Border Light", Color) = (1,0.9,0.4,1)
        _BorderDark ("Border Dark", Color) = (0.62,0.25,0.04,1)
        _FlowSpeed ("Flow Speed", Float) = 0.3
        _ShineSpeed ("Shine Speed", Float) = 0.5

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _Mode;
            float _Hover;
            float _Shape;
            float _Aspect;
            float _Radius;
            float _BorderWidth;
            fixed4 _ColDark;
            fixed4 _ColMid;
            fixed4 _ColHot;
            fixed4 _BorderLight;
            fixed4 _BorderDark;
            float _FlowSpeed;
            float _ShineSpeed;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            // Khoảng cách có dấu tới hình chữ nhật bo góc (âm = bên trong)
            float sdRoundBox(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - halfSize + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float sdSegment(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * vnoise(p);
                    p *= 2.03;
                    a *= 0.5;
                }
                return v;
            }

            // Vệt sáng chéo quét qua định kỳ
            float shine(float2 uv)
            {
                float t = frac(_Time.y * _ShineSpeed * 0.4);
                float pos = lerp(-0.6, 1.8, t);
                float diag = uv.x * 0.8 + uv.y * 0.6;
                return smoothstep(0.14, 0.0, abs(diag - pos));
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                fixed4 result;

                if (_Mode > 2.5)
                {
                    // ---------- KHUNG KÍNH TỐI (HUD): viền sáng, nền trong mờ ----------
                    float2 gp = (uv - 0.5) * float2(_Aspect, 1.0);
                    float gd = sdRoundBox(gp, float2(0.5 * _Aspect, 0.5), _Radius);
                    float gaa = max(fwidth(gd), 0.0005);
                    float gShape = 1.0 - smoothstep(-gaa, gaa, gd);
                    float gBorder = smoothstep(-_BorderWidth - gaa, -_BorderWidth + gaa, gd);

                    float3 fill = lerp(float3(0.03, 0.025, 0.05), float3(0.11, 0.075, 0.13), uv.y);
                    fill += float3(0.45, 0.05, 0.05) * _Hover;   // _Hover dùng làm "nháy đỏ"
                    fill += smoothstep(0.55, 1.0, uv.y) * 0.07;  // vệt bóng nhẹ phía trên

                    float3 gBorderCol = lerp(_BorderDark.rgb, _BorderLight.rgb, saturate(uv.y * 1.1));
                    gBorderCol *= 1.0 + _Hover * 0.5;

                    float3 gcol = lerp(fill, gBorderCol, gBorder);
                    gcol += shine(uv) * 0.10;

                    float ga = lerp(0.78, 1.0, gBorder);
                    result = fixed4(gcol * IN.color.rgb, gShape * ga * IN.color.a);
                }
                else if (_Mode > 1.5)
                {
                    // ---------- BIỂU TƯỢNG VẼ BẰNG TOÁN: coin / gem / clock / skull ----------
                    float2 p = uv - 0.5;
                    float aa = max(fwidth(uv.x), 0.002);
                    float3 c = float3(1, 1, 1);
                    float d = 1.0;

                    if (_Shape < 0.5)
                    {
                        // ĐỒNG XU VÀNG
                        float r = length(p);
                        d = r - 0.44;
                        c = lerp(float3(1.0, 0.60, 0.08), float3(1.0, 0.92, 0.42), uv.y);
                        c = lerp(c, float3(0.72, 0.38, 0.04), smoothstep(-0.08, -0.05, d));
                        float ring = abs(r - 0.31) - 0.02;
                        c = lerp(c, float3(0.78, 0.42, 0.05), 1.0 - smoothstep(0.0, aa * 1.5, ring));
                        float hl = smoothstep(0.035, 0.0, abs((p.x - p.y) * 0.7071 + 0.10)) * step(r, 0.29);
                        c += hl * 0.35;
                        c += (1.0 - smoothstep(0.28, 0.30, r)) * 0.06;
                    }
                    else if (_Shape < 1.5)
                    {
                        // KIM CƯƠNG XANH
                        d = ((abs(p.x) / 0.36 + abs(p.y) / 0.44) - 1.0) * 0.3;
                        float ang = atan2(p.y, p.x);
                        float seg = floor((ang + 3.14159) / 1.0472);
                        float shade = 0.75 + 0.35 * frac(seg * 0.381);
                        c = lerp(float3(0.10, 0.55, 0.95), float3(0.55, 0.95, 1.0), uv.y) * shade;
                        float ln = 1.0 - smoothstep(0.0, aa * 1.5, abs(p.y - 0.10) - 0.008);
                        c = lerp(c, float3(0.85, 1.0, 1.0), ln * 0.6 * step(abs(p.x) / 0.36 + abs(p.y) / 0.44, 1.0));
                        c += smoothstep(0.07, 0.0, length(p - float2(-0.12, 0.17))) * 0.7;
                    }
                    else if (_Shape < 2.5)
                    {
                        // ĐỒNG HỒ (kim phút quay)
                        float r = length(p);
                        d = r - 0.44;
                        c = lerp(float3(1.0, 0.98, 0.90), float3(0.95, 0.90, 0.80), 1.0 - uv.y);
                        c = lerp(c, float3(0.95, 0.55, 0.08), smoothstep(-0.085, -0.055, d));
                        float a = _Time.y * 2.0;
                        float2 dirM = float2(sin(a), cos(a));
                        float2 dirH = float2(sin(a / 12.0 + 1.0), cos(a / 12.0 + 1.0));
                        float dm = sdSegment(p, float2(0, 0), dirM * 0.28) - 0.025;
                        float dh = sdSegment(p, float2(0, 0), dirH * 0.18) - 0.032;
                        float hand = 1.0 - smoothstep(0.0, aa * 1.5, min(dm, dh));
                        c = lerp(c, float3(0.25, 0.12, 0.05), hand);
                        float tk = (1.0 - smoothstep(0.0, aa * 1.5, max(abs(p.x) - 0.014, abs(abs(p.y) - 0.32) - 0.03)))
                                 + (1.0 - smoothstep(0.0, aa * 1.5, max(abs(p.y) - 0.014, abs(abs(p.x) - 0.32) - 0.03)));
                        c = lerp(c, float3(0.4, 0.2, 0.05), saturate(tk));
                        c = lerp(c, float3(0.25, 0.12, 0.05), 1.0 - smoothstep(0.0, aa * 1.5, r - 0.04));
                    }
                    else
                    {
                        // ĐẦU LÂU
                        float dHead = length(p - float2(0.0, 0.07)) - 0.31;
                        float dJaw = sdRoundBox(p - float2(0.0, -0.24), float2(0.17, 0.13), 0.05);
                        d = min(dHead, dJaw);
                        c = lerp(float3(0.92, 0.88, 0.78), float3(1.0, 0.98, 0.92), uv.y);
                        c = lerp(c, float3(0.72, 0.66, 0.55), smoothstep(-0.05, -0.02, d));
                        float eyes = min(length(p - float2(-0.125, 0.05)) - 0.085, length(p - float2(0.125, 0.05)) - 0.085);
                        float nose = length(p - float2(0.0, -0.075)) - 0.03;
                        float holes = min(eyes, nose);
                        c = lerp(c, float3(0.14, 0.05, 0.07), 1.0 - smoothstep(0.0, aa * 1.5, holes));
                        float teeth = (1.0 - smoothstep(0.0, aa * 1.5, abs(abs(p.x) - 0.06) - 0.008)) * step(p.y, -0.19) * step(-0.36, p.y);
                        c = lerp(c, float3(0.5, 0.42, 0.35), teeth * 0.8);
                    }

                    float shapeA = 1.0 - smoothstep(-aa, aa, d);
                    result = fixed4(c * IN.color.rgb, shapeA * IN.color.a);
                }
                else if (_Mode > 0.5)
                {
                    // ---------- ICON: tô sáng theo hình bóng sprite ----------
                    fixed4 tex = tex2D(_MainTex, uv) + _TextureSampleAdd;
                    float lum = dot(tex.rgb, float3(0.3, 0.59, 0.11));

                    float3 c = lerp(float3(1.0, 0.78, 0.30), float3(1.0, 0.97, 0.85), uv.y);
                    c *= lerp(0.82, 1.08, saturate(lum * 2.5)); // giữ lại chút chi tiết của icon gốc
                    c += shine(uv) * 0.35;
                    c *= 1.0 + _Hover * 0.15;

                    result = fixed4(c * IN.color.rgb, tex.a * IN.color.a);
                }
                else
                {
                    // ---------- KHUNG NÚT ----------
                    // Tính theo đơn vị chiều cao để nút chữ nhật vẫn có góc tròn và viền đều
                    float2 p = (uv - 0.5) * float2(_Aspect, 1.0);
                    float d = sdRoundBox(p, float2(0.5 * _Aspect, 0.5), _Radius);
                    float aa = max(fwidth(d), 0.0005);

                    float shape = 1.0 - smoothstep(-aa, aa, d);
                    float borderMask = smoothstep(-_BorderWidth - aa, -_BorderWidth + aa, d);

                    // Dung nham chảy: fbm bị xoắn bởi fbm khác, trôi lên trên theo thời gian
                    float t = _Time.y * _FlowSpeed;
                    float2 q = float2(uv.x * _Aspect, uv.y) * 3.0;
                    float warp = fbm(q * 1.5 + t * 0.5);
                    float n = fbm(q + float2(0.0, -t) + warp * 1.2);

                    float heat = saturate(n * 1.45 + (1.0 - uv.y) * 0.22 + _Hover * 0.22);
                    float3 lava = lerp(_ColDark.rgb, _ColMid.rgb, smoothstep(0.2, 0.6, heat));
                    lava = lerp(lava, _ColHot.rgb, smoothstep(0.6, 0.95, heat));

                    // Tối dần về phía viền để có chiều sâu, và vệt bóng ở nửa trên
                    float edgeDark = smoothstep(-0.28, -_BorderWidth, d);
                    lava *= 1.0 - edgeDark * 0.35;
                    lava += smoothstep(0.5, 1.0, uv.y) * smoothstep(-0.02, -0.2, d) * 0.12;

                    // Viền vàng bóng, nhấp nháy nhẹ
                    float pulse = 0.88 + 0.12 * sin(_Time.y * 2.5);
                    float3 border = lerp(_BorderDark.rgb, _BorderLight.rgb, saturate(uv.y * 1.1)) * pulse;

                    float3 col = lerp(lava, border, borderMask);
                    col += shine(uv) * (0.30 + _Hover * 0.25);
                    col *= 1.0 + _Hover * 0.12;

                    result = fixed4(col * IN.color.rgb, shape * IN.color.a);
                }

                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - 0.001);
                #endif

                return result;
            }
            ENDCG
        }
    }
}
