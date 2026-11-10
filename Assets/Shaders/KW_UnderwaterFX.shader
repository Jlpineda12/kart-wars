// Kart Wars — what the sun does under water: moving caustic webs laid on the road of a dive, and soft
// light shafts hanging from the surface. Both additive, in world space. Masks: Blender/kw_water_textures.py.
Shader "KartWars/WaterCaustics"
{
    Properties
    {
        _MaskTex ("Masks", 2D) = "black" {}
        _Color ("Colour", Color) = (0.6, 0.95, 0.9, 1)
        _Tile ("Tiling (per m)", Float) = 0.13
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-70" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float _Tile;
            CBUFFER_END
            struct A { float4 p : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.pos = TransformWorldToHClip(o.ws); return o; }
            float4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float a = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.ws.xz * _Tile + float2(0.03, 0.017) * t).r;
                float b = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.ws.xz * _Tile * 1.41 + float2(-0.021, 0.028) * t).r;
                float c = min(a, b);
                return float4(_Color.rgb * c * c * 0.75, 1.0);
            }
            ENDHLSL
        }
    }
}
