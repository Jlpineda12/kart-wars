// Kart Wars — circuit terrain (Nov 4, 2026). The kit's ground texture broken up with large colour
// patches, rock on the slopes and, on water maps, a painted beach: dry sand above the water line, a
// darker wet band, sea bed below. Same masks as the water (Blender/kw_water_textures.py).
Shader "KartWars/BiomeTerrain"
{
    Properties
    {
        [MainTexture] _BaseMap ("Ground", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _MaskTex ("Masks", 2D) = "gray" {}
        _PatchA ("Patch A", Color) = (0.82, 0.92, 0.72, 1)
        _PatchB ("Patch B", Color) = (1.12, 1.02, 0.8, 1)
        _Rock ("Rock", Color) = (0.42, 0.37, 0.36, 1)
        _Sand ("Beach sand", Color) = (0.93, 0.69, 0.43, 1)
        _Wet ("Wet sand", Color) = (0.62, 0.44, 0.3, 1)
        _Bed ("Sea bed", Color) = (0.86, 0.74, 0.5, 1)
        _WaterY ("Water level (NaN-free: -9999 = none)", Float) = -9999
        _BeachH ("Beach height (m)", Float) = 2.2
        _RockFrom ("Rock from slope", Float) = 0.84
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _BaseColor, _PatchA, _PatchB, _Rock, _Sand, _Wet, _Bed;
                float _WaterY, _BeachH, _RockFrom;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                o.n = TransformObjectToWorldNormal(i.normalOS);
                o.pos = TransformWorldToHClip(o.ws);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                float3 N = normalize(i.n);
                float big = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.ws.xz * 0.0043).g;
                float mid = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.ws.xz * 0.019).g;
                float fine = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.ws.xz * 0.16).b;
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                // hides the tiling: broad patches of colour across the land
                albedo *= lerp(_PatchA.rgb, _PatchB.rgb, smoothstep(0.32, 0.68, big * 0.65 + mid * 0.35));
                // rock on what is too steep to hold soil
                float rock = 1.0 - smoothstep(_RockFrom - 0.05, _RockFrom + 0.05, N.y + (mid - 0.5) * 0.14);
                albedo = lerp(albedo, _Rock.rgb * (0.7 + mid * 0.6), rock);
                if (_WaterY > -9000.0)
                {
                    float h = i.ws.y - _WaterY + (mid - 0.5) * 0.9;
                    float beach = 1.0 - smoothstep(_BeachH * 0.75, _BeachH * 1.15, h);
                    float3 sand = _Sand.rgb * (0.92 + mid * 0.16);
                    float wet = 1.0 - smoothstep(0.12, 0.62, h);
                    sand = lerp(sand, _Wet.rgb, wet);
                    float bed = 1.0 - smoothstep(-0.6, -0.2, h);
                    sand = lerp(sand, _Bed.rgb * (0.85 + fine * 0.3), bed);
                    albedo = lerp(albedo, sand, beach);
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float2 suv = GetNormalizedScreenSpaceUV(i.pos);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(suv);
                float nl = saturate(dot(N, sun.direction) * 0.85 + 0.15);
                float3 light = sun.color * nl * sun.shadowAttenuation * ao.directAmbientOcclusion + SampleSH(N) * ao.indirectAmbientOcclusion;
                return float4(MixFog(albedo * light, i.fog), 1.0);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
