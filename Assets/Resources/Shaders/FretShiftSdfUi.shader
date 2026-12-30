Shader "UI/FretShiftRoundedRectSDF"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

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
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float4 uv0      : TEXCOORD0;
                float4 uv1      : TEXCOORD1;
                float4 uv2      : TEXCOORD2;
                float4 uv3      : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                float4 color         : COLOR;
                float4 uv0           : TEXCOORD0;
                nointerpolation float4 uv1           : TEXCOORD1;
                nointerpolation float4 uv2           : TEXCOORD2;
                nointerpolation float4 uv3           : TEXCOORD3;
                float4 worldPosition : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _Color;
            float4 _TextureSampleAdd;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.uv0 = v.uv0;
                OUT.uv1 = v.uv1;
                OUT.uv2 = v.uv2;
                OUT.uv3 = v.uv3;
                OUT.color = v.color * _Color;
                return OUT;
            }

            // Unpacks two 12-bit integers [0..4095] packed as hi * 4096 + lo
            float2 UnpackPair12(float packedVal)
            {
                float v = floor(packedVal + 0.5);
                float hi = floor(v * (1.0 / 4096.0));
                float lo = v - hi * 4096.0;
                return float2(hi, lo);
            }

            // Unpacks sRGB8888 packed into two 16-bit floats (R*256+G, B*256+A) and converts to active color space
            float4 UnpackColor(float2 rg_ba)
            {
                float v0 = floor(rg_ba.x + 0.5);
                float r = floor(v0 * (1.0 / 256.0));
                float g = v0 - r * 256.0;

                float v1 = floor(rg_ba.y + 0.5);
                float b = floor(v1 * (1.0 / 256.0));
                float a = v1 - b * 256.0;

                float4 c = float4(r, g, b, a) * (1.0 / 255.0);
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = GammaToLinearSpace(c.rgb);
                #endif
                return c;
            }

            // Exact 4-corner rounded box SDF (Inigo Quilez)
            // r = (topRight, bottomRight, topLeft, bottomLeft)
            float sdRoundedBox(float2 p, float2 b, float4 r)
            {
                r.xy = (p.x > 0.0) ? r.xy : r.zw;
                r.x  = (p.y > 0.0) ? r.x  : r.y;
                float2 q = abs(p) - b + r.x;
                return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r.x;
            }

            float4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.uv0.xy;
                float2 halfSize = max(IN.uv1.xy, float2(0.5, 0.5));

                float2 rTR_BR = UnpackPair12(IN.uv1.z) * 0.25;
                float2 rTL_BL = UnpackPair12(IN.uv1.w) * 0.25;
                float maxR = min(halfSize.x, halfSize.y);
                float4 radii = min(float4(rTR_BR.x, rTR_BR.y, rTL_BL.x, rTL_BL.y), maxR.xxxx);

                float4 fillCol1 = UnpackColor(IN.uv2.xy);
                float4 fillCol2 = UnpackColor(IN.uv2.zw);
                float4 borderCol = UnpackColor(IN.uv3.xy);

                float2 borderAndShadow = UnpackPair12(IN.uv3.z);
                float borderThickness = borderAndShadow.x * 0.125;
                float shadowSoftness = borderAndShadow.y * 0.25;

                float2 flagsAndAlpha = UnpackPair12(IN.uv3.w);
                float hiFlags = flagsAndAlpha.x;
                float gradHorizontal = step(2047.5, hiFlags);
                hiFlags -= gradHorizontal * 2048.0;
                float shadowIsGold = step(1023.5, hiFlags);
                float shadowOffQuant = hiFlags - shadowIsGold * 1024.0;
                float shadowOffsetY = shadowOffQuant * 0.25 - 128.0;

                float loFlags = flagsAndAlpha.y;
                float enableDither = step(255.5, loFlags);
                float shadowAlpha = (loFlags - enableDither * 256.0) * (1.0 / 255.0);

                // Gradient interpolation across box
                float gradT;
                if (gradHorizontal > 0.5)
                {
                    gradT = saturate(0.5 + p.x / max(halfSize.x * 2.0, 1.0));
                }
                else
                {
                    gradT = saturate(0.5 + (p.x * 0.28 - p.y * 0.72) / max(halfSize.y * 2.0, 1.0));
                }

                float4 fillBase = lerp(fillCol1, fillCol2, gradT);

                if (enableDither > 0.5)
                {
                    float ign = frac(52.9829189 * frac(dot(IN.vertex.xy, float2(0.06711056, 0.00583715))));
                    fillBase.rgb = saturate(fillBase.rgb + (ign - 0.5) * (1.0 / 255.0));
                }

                float2 clampedUv = IN.uv0.zw;
                float4 texSample = tex2D(_MainTex, clampedUv) + _TextureSampleAdd;
                float4 fillCol = fillBase * texSample;

                // Isotropic Euclidean screen-space derivative for razor-sharp 4K diagonal corners
                float d = sdRoundedBox(p, halfSize, radii);
                float aa = max(length(float2(ddx(d), ddy(d))), 0.55);
                float shapeMask = smoothstep(aa * 0.55, -aa * 0.55, d);

                // Premultiplied body (Border OVER Fill inside shapeMask)
                float4 pmFill = float4(fillCol.rgb * fillCol.a, fillCol.a);
                float4 pmBody = pmFill;

                if (borderThickness > 0.01 && borderCol.a > 0.001)
                {
                    float dInner = d + borderThickness;
                    float borderMix = smoothstep(-aa * 0.55, aa * 0.55, dInner);
                    float4 pmBorder = float4(borderCol.rgb * borderCol.a, borderCol.a);
                    pmBody = pmBorder * borderMix + pmFill * (1.0 - borderCol.a * borderMix);
                }

                pmBody *= shapeMask;

                // Optional smooth SDF drop shadow / warm Studio Gold CTA glow
                float4 pmOut = pmBody;
                if (shadowSoftness > 0.25 && shadowAlpha > 0.002)
                {
                    float dShadow = sdRoundedBox(p - float2(0.0, shadowOffsetY), halfSize, radii);
                    float sNorm = saturate(1.0 - max(dShadow, 0.0) / max(shadowSoftness, 0.001));
                    float sSmooth = sNorm * sNorm * (3.0 - 2.0 * sNorm);
                    float sA = shadowAlpha * sSmooth * sSmooth;

                    float3 shadowRgb = float3(0.0, 0.0, 0.0);
                    if (shadowIsGold > 0.5)
                    {
                        float3 goldSrgb = float3(0.961, 0.737, 0.306); // #F5BC4E
                        #ifndef UNITY_COLORSPACE_GAMMA
                        shadowRgb = GammaToLinearSpace(goldSrgb);
                        #else
                        shadowRgb = goldSrgb;
                        #endif
                    }

                    float4 pmShadow = float4(shadowRgb * sA, sA);
                    pmOut = pmBody + pmShadow * (1.0 - pmBody.a);
                }

                // CanvasGroup alpha, CanvasRenderer tint, and RectMask2D clipping
                float clipAlpha = IN.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                clipAlpha *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                pmOut.rgb *= IN.color.rgb * clipAlpha;
                pmOut.a *= clipAlpha;

                #ifdef UNITY_UI_ALPHACLIP
                clip(pmOut.a - 0.001);
                #endif

                return pmOut;
            }
        ENDCG
        }
    }
}
