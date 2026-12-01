// The look of a surveillance camera for the live picture of the main menu's feed (#3663):
// soft, a little blocky like a compressed stream, grainy, washed-out greenish colours, faint
// lines, a vignette and a slight flicker - one blit of each picture the feed camera renders
// (LiveBackdrop.Look), a few texture reads a pixel, no post-processing. _Strength scales all
// of it (MainMenuController).
Shader "PoliticalShift/UI/CctvFeed"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "white" {}
        _Strength ("Strength", Range(0, 1)) = 1
        _Blur ("Softness (texels)", Range(0, 3)) = 0.5
        _Blocks ("Blocks over the height", Float) = 120
        _BlockMix ("Blockiness", Range(0, 1)) = 0.1
        _BlockNoise ("Noise per block", Range(0, 0.2)) = 0.018
        _Grain ("Grain", Range(0, 0.3)) = 0.035
        _Desaturate ("Washed out", Range(0, 1)) = 0.18
        _Tint ("Tint", Color) = (0.96, 1.0, 0.97, 1)
        _Flat ("Flat contrast", Range(0, 0.5)) = 0.07
        _Lines ("Lines over the height", Float) = 360
        _LineDepth ("Line depth", Range(0, 0.3)) = 0.03
        _Vignette ("Vignette", Range(0, 1)) = 0.35
        _Flicker ("Flicker", Range(0, 0.2)) = 0.02

        // What every UI shader takes, so masks and the canvas work as with the default one.
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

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
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            float _Strength, _Blur, _Blocks, _BlockMix, _BlockNoise, _Grain, _Desaturate, _Flat, _Lines, _LineDepth, _Vignette, _Flicker;
            float4 _Tint;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float s = _Strength;
                float2 uv = i.uv;

                // Soft: four reads around the pixel.
                float2 t = _MainTex_TexelSize.xy * (_Blur * s);
                float3 c = (tex2D(_MainTex, uv + float2(t.x, t.y)).rgb + tex2D(_MainTex, uv + float2(-t.x, t.y)).rgb
                    + tex2D(_MainTex, uv + float2(t.x, -t.y)).rgb + tex2D(_MainTex, uv - t).rgb) * 0.25;

                // A little blocky, like a compressed stream: each block leans towards its middle.
                float aspect = _MainTex_TexelSize.z * _MainTex_TexelSize.y;
                float2 blocks = float2(_Blocks * aspect, _Blocks);
                float2 cell = floor(uv * blocks);
                float3 block = tex2D(_MainTex, (cell + 0.5) / blocks).rgb;
                c = lerp(c, block, _BlockMix * s);

                // Noise: the blocks shimmer, the grain crawls - a dozen times a second, like a cheap camera.
                float frame = floor(_Time.y * 12.0);
                c += (hash(cell + frame) - 0.5) * _BlockNoise * s;
                c += (hash(floor(uv * _MainTex_TexelSize.zw) + frame * 1.7) - 0.5) * _Grain * s;

                // Washed out, greenish, flat.
                float luma = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(c, luma.xxx, _Desaturate * s);
                c = lerp(c, c * _Tint.rgb, s);
                c = lerp(c, luma.xxx * 0.5 + 0.25, _Flat * s);

                // Faint lines, a darker rim, a slight flicker.
                c *= 1.0 - _LineDepth * s * (0.5 + 0.5 * sin(uv.y * _Lines * 6.2831853));
                float2 d = uv - 0.5;
                c *= 1.0 - _Vignette * s * dot(d, d) * 1.6;
                c *= 1.0 + (hash(float2(frame, 7.0)) - 0.5) * 2.0 * _Flicker * s;

                // Opaque: it is blitted into the live picture (LiveBackdrop.Look).
                return fixed4(saturate(c), 1.0);
            }
            ENDCG
        }
    }
}
