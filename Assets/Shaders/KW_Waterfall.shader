// Kart Wars — waterfall sheet (Blender/kw_fauna.py, v runs down the fall): foam streaks racing down,
// frayed edges, white at the lip and the foot. Masks: Blender/kw_water_textures.py.
Shader "KartWars/Waterfall"
{
    Properties
    {
        _MaskTex ("Masks", 2D) = "black" {}
        _Deep ("Water", Color) = (0.2, 0.62, 0.72, 1)
        _Foam ("Foam", Color) = (1, 1, 1, 1)
        _Speed ("Speed", Float) = 0.75
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Foam; float _Speed;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
            V vert(A i)
            {
                V o; o.pos = TransformObjectToHClip(i.p.xyz); o.uv = i.uv;
                o.fog = ComputeFogFactor(o.pos.z); return o;
            }
            float4 frag(V i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float a = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, float2(i.uv.x * 0.9, i.uv.y * 0.22 - t * 0.42)).g;
                float b = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, float2(i.uv.x * 2.3 + 0.3, i.uv.y * 0.4 - t * 0.7)).g;
                float streak = smoothstep(0.42, 0.66, a * 0.65 + b * 0.35);
                float edge = min(i.uv.x, 1.0 - i.uv.x) * 2.0;
                float fray = smoothstep(0.0, 0.32, edge - (1.0 - b) * 0.22);
                float white = saturate(streak + smoothstep(0.12, 0.0, i.uv.y) + smoothstep(0.86, 1.0, i.uv.y));
                float3 col = lerp(_Deep.rgb, _Foam.rgb, white);
                return float4(MixFog(col, i.fog), fray * (0.82 + 0.18 * white));
            }
            ENDHLSL
        }
    }
}
