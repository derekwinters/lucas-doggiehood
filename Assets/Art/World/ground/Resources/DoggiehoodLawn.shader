Shader "Doggiehood/Lawn"
{
    // #808: the approved lawn (#801, look C with edge set 1) on the built-in render pipeline.
    //
    // - Variant pick: each 3 m world cell's UV0 already points into its variant's slot of the
    //   8-cell atlas. Core picks the variant from the cell's world coordinates when it builds
    //   the tile mesh (LawnCells, LawnMeshData), so the shader just samples UV0.
    // - Macro tint: a 211 m multiplier map sampled in world space (world XZ / period), stored as
    //   0.5 x the multiplier (dh_ground_tex.py), so the shader doubles it.
    // - Mow stripes (dh_mow_stripes.py): up to 4 lots per tile, each two vectors set per tile by
    //   the world (LawnStripeLot): the lawn rectangle (centre x, z; half x, z on the world axes)
    //   and the wave (stripe normal x, z; stripe width; strength). Strength 0 is exactly an
    //   unmowed lawn, and outside a lot's rectangle the lawn never changes.
    Properties
    {
        _MainTex ("Lawn atlas (colour)", 2D) = "white" {}
        _BumpMap ("Lawn atlas (normal)", 2D) = "bump" {}
        _MacroTex ("Macro tint (0.5 x multiplier)", 2D) = "gray" {}
        _MacroPeriod ("Macro period (m)", Float) = 211
        _Glossiness ("Smoothness", Range(0, 1)) = 0.05
        _StripeAmplitude ("Stripe amplitude (rgb)", Vector) = (0.1125, 0.0975, 0.165, 0)
        _StripeSharpness ("Stripe edge sharpness", Float) = 6
        _StripeEdgeFade ("Stripe mask soft edge (m)", Float) = 0.05
        _StripeLotCount ("Striped lots on this tile", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        // At most one lot per tile quadrant (LawnStripes.MaxLotsPerTile).
        #define MAX_STRIPE_LOTS 4
        // The macro map stores half the multiplier.
        #define MACRO_SCALE 2.0
        // A stripe fades out as it narrows from 2 * MIN_STRIPE_PIXELS to MIN_STRIPE_PIXELS on screen,
        // and its light/dark edge is never sharper than about one pixel (README: aliasing check).
        #define MIN_STRIPE_PIXELS 2.0
        #define MIN_DERIVATIVE 1e-5
        // An unused lot slot has width 0: never divide by it.
        #define MIN_STRIPE_WIDTH 1e-3

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MacroTex;
        float _MacroPeriod;
        half _Glossiness;
        float4 _StripeAmplitude;
        float _StripeSharpness;
        float _StripeEdgeFade;
        float _StripeLotCount;
        float4 _StripeRect[MAX_STRIPE_LOTS];
        float4 _StripeWave[MAX_STRIPE_LOTS];

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
        };

        // dh_mow_stripes.multiplier's signed amount at a world point: wave(s) x mask x strength.
        float StripeAmount(float4 rect, float4 wave, float2 world)
        {
            float2 d = world - rect.xy;
            float2 inside = saturate((rect.zw - abs(d)) / _StripeEdgeFade);
            float2 edge = inside * inside * (3.0 - 2.0 * inside);
            float width = max(wave.z, MIN_STRIPE_WIDTH);
            float s = dot(d, wave.xy);
            float pixel = max(fwidth(s), MIN_DERIVATIVE);
            float sharpness = min(_StripeSharpness, width / (UNITY_PI * pixel));
            float w = clamp(sharpness * sin(UNITY_PI * s / width), -1.0, 1.0);
            float fade = saturate((width / pixel - MIN_STRIPE_PIXELS) / MIN_STRIPE_PIXELS);
            return w * edge.x * edge.y * wave.w * fade;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 albedo = tex2D(_MainTex, IN.uv_MainTex).rgb;
            albedo *= tex2D(_MacroTex, IN.worldPos.xz / _MacroPeriod).rgb * MACRO_SCALE;

            float3 stripes = 1.0;
            [unroll]
            for (int i = 0; i < MAX_STRIPE_LOTS; i++)
            {
                float inUse = step(i + 0.5, _StripeLotCount);
                stripes *= 1.0 + _StripeAmplitude.rgb * (inUse * StripeAmount(_StripeRect[i], _StripeWave[i], IN.worldPos.xz));
            }

            o.Albedo = albedo * stripes;
            o.Normal = UnpackNormalmapRGorAG(tex2D(_BumpMap, IN.uv_MainTex));
            o.Metallic = 0.0;
            o.Smoothness = _Glossiness;
            o.Alpha = 1.0;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
