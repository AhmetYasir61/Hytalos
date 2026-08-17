// FireWing anime toon shader.
//
// Written by hand (no third-party shader code) so the whole stack stays ours and
// license-free. It is deliberately pipeline-agnostic: instead of hooking HDRP's Lit
// framework it consumes an art-directed key light published as global shader values by
// FireWing.Rendering.FWSunDriver. That is how most shipped anime games light characters
// anyway — the character light is separate from the world sun — and it means the same
// shader compiles under HDRP, URP and the built-in pipeline.
//
// Passes:
//   1. OUTLINE  inverted-hull, width compensated for distance and FOV
//   2. TOON     stepped diffuse ramp + specular step + rim + emissive
Shader "FireWing/AnimeToon"
{
    Properties
    {
        [Header(Base)]
        _BaseMap        ("Base Map", 2D) = "white" {}
        _BaseColor      ("Base Color", Color) = (1,1,1,1)
        _ShadeColor     ("Shade Color", Color) = (0.62,0.60,0.72,1)

        [Header(Toon Ramp)]
        _RampMap        ("Ramp (optional)", 2D) = "white" {}
        [Toggle(_USE_RAMP)] _UseRamp ("Use Ramp Texture", Float) = 0
        _ShadeThreshold ("Shade Threshold", Range(-1,1)) = 0.1
        _ShadeSoftness  ("Shade Softness", Range(0.001,0.5)) = 0.03
        _SecondShade    ("Second Shade Step", Range(0,1)) = 0.35
        _SecondShadeColor ("Second Shade Color", Color) = (0.45,0.43,0.58,1)

        [Header(Specular)]
        _SpecColor2     ("Specular Color", Color) = (1,1,1,1)
        _SpecThreshold  ("Specular Threshold", Range(0,1)) = 0.85
        _SpecSoftness   ("Specular Softness", Range(0.001,0.2)) = 0.01
        _SpecIntensity  ("Specular Intensity", Range(0,2)) = 0.4

        [Header(Rim)]
        _RimColor       ("Rim Color", Color) = (1,1,1,1)
        _RimPower       ("Rim Power", Range(0.5,16)) = 5
        _RimIntensity   ("Rim Intensity", Range(0,2)) = 0.5

        [Header(Outline)]
        _OutlineColor   ("Outline Color", Color) = (0.08,0.06,0.10,1)
        _OutlineWidth   ("Outline Width (mm)", Range(0,10)) = 1.2
        _OutlineTintFromBase ("Tint Outline From Base", Range(0,1)) = 0.35

        [Header(Emission)]
        _EmissionMap    ("Emission", 2D) = "black" {}
        _EmissionColor  ("Emission Color", Color) = (0,0,0,1)

        [Header(Alpha)]
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff         ("Cutoff", Range(0,1)) = 0.5
    }

    SubShader
    {
        // "HDRenderPipeline" makes HDRP pick this SubShader; the ForwardOnly LightMode
        // gets it drawn in the forward pass. URP/built-in fall through to the same code.
        Tags
        {
            "RenderPipeline" = "HDRenderPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "UnityCG.cginc"

        // Published once per frame by FWSunDriver.
        float4 _FWSunDirection;   // xyz = direction TO the light, normalized
        float4 _FWSunColor;       // rgb = colour * intensity
        float4 _FWAmbient;        // rgb = flat ambient fill

        sampler2D _BaseMap;      float4 _BaseMap_ST;
        sampler2D _RampMap;
        sampler2D _EmissionMap;

        float4 _BaseColor, _ShadeColor, _SecondShadeColor;
        float  _ShadeThreshold, _ShadeSoftness, _SecondShade;
        float4 _SpecColor2;
        float  _SpecThreshold, _SpecSoftness, _SpecIntensity;
        float4 _RimColor;
        float  _RimPower, _RimIntensity;
        float4 _OutlineColor;
        float  _OutlineWidth, _OutlineTintFromBase;
        float4 _EmissionColor;
        float  _Cutoff;
        ENDHLSL

        // ------------------------------------------------------------------ OUTLINE
        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode" = "ForwardOnly" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                // Smoothed normals baked into vertex colour let hard-edged meshes
                // produce a continuous outline. Falls back to the real normal when
                // the mesh has no colours (colour defaults to white -> 1,1,1).
                float4 color  : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 smoothed = v.color.rgb * 2.0 - 1.0;
                float3 n = (dot(smoothed, smoothed) > 0.01) ? normalize(smoothed) : v.normal;

                float4 viewPos = mul(UNITY_MATRIX_MV, v.vertex);
                float3 viewNormal = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, n));

                // Scale by view depth so the outline keeps a constant pixel width, and
                // by the projection's y scale so FOV changes do not change line weight.
                float depthScale = abs(viewPos.z) / max(UNITY_MATRIX_P[1][1], 0.0001);
                viewPos.xyz += viewNormal * (_OutlineWidth * 0.001 * depthScale);

                o.pos = mul(UNITY_MATRIX_P, viewPos);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 base = tex2D(_BaseMap, i.uv) * _BaseColor;
                #ifdef _ALPHATEST_ON
                    clip(base.a - _Cutoff);
                #endif
                float3 col = lerp(_OutlineColor.rgb, _OutlineColor.rgb * base.rgb, _OutlineTintFromBase);
                return float4(col, 1);
            }
            ENDHLSL
        }

        // --------------------------------------------------------------------- TOON
        Pass
        {
            Name "TOON"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _USE_RAMP
            #pragma shader_feature_local _ALPHATEST_ON

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float2 uv       : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNrm : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNrm = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 base = tex2D(_BaseMap, i.uv) * _BaseColor;
                #ifdef _ALPHATEST_ON
                    clip(base.a - _Cutoff);
                #endif

                float3 N = normalize(i.worldNrm);
                float3 L = normalize(_FWSunDirection.xyz);
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 H = normalize(L + V);

                float ndl = dot(N, L);

                #ifdef _USE_RAMP
                    // Ramp texture drives the whole shadow gradient (VRM/MMD style).
                    float3 lit = tex2D(_RampMap, float2(saturate(ndl * 0.5 + 0.5), 0.5)).rgb;
                    float3 shaded = lerp(_ShadeColor.rgb, float3(1,1,1), lit);
                #else
                    // Two hard steps: core shadow, then a deeper occlusion band.
                    float step1 = smoothstep(_ShadeThreshold - _ShadeSoftness,
                                             _ShadeThreshold + _ShadeSoftness, ndl);
                    float t2 = _ShadeThreshold - _SecondShade;
                    float step2 = smoothstep(t2 - _ShadeSoftness, t2 + _ShadeSoftness, ndl);

                    float3 shaded = lerp(_SecondShadeColor.rgb, _ShadeColor.rgb, step2);
                    shaded = lerp(shaded, float3(1,1,1), step1);
                #endif

                float3 diffuse = base.rgb * shaded * (_FWSunColor.rgb + _FWAmbient.rgb);

                // Stepped specular — a hard highlight shape, not a Blinn falloff.
                float ndh = saturate(dot(N, H));
                float spec = smoothstep(_SpecThreshold - _SpecSoftness,
                                        _SpecThreshold + _SpecSoftness, ndh);
                // Specular only exists where the surface is lit.
                spec *= saturate(ndl * 4.0);
                float3 specular = spec * _SpecIntensity * _SpecColor2.rgb * _FWSunColor.rgb;

                // Rim biased toward the light side so it reads as a bounce, not a glow.
                float rim = pow(1.0 - saturate(dot(N, V)), _RimPower);
                rim *= saturate(ndl * 0.5 + 0.5);
                float3 rimLight = rim * _RimIntensity * _RimColor.rgb;

                float3 emission = tex2D(_EmissionMap, i.uv).rgb * _EmissionColor.rgb;

                return float4(diffuse + specular + rimLight + emission, base.a);
            }
            ENDHLSL
        }
    }

    // Non-HDRP fallback: the same SubShader body without the pipeline tag.
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        UsePass "FireWing/AnimeToon/OUTLINE"
        UsePass "FireWing/AnimeToon/TOON"
    }

    CustomEditor ""
    Fallback "Diffuse"
}
