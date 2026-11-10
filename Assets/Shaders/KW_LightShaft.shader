// Soft sun shaft under water: an additive quad, brightest at the top, fading to the sides and bottom.
Shader "KartWars/LightShaft"
{
    Properties
    {
        _MaskTex ("Masks", 2D) = "black" {}
        _Color ("Colour", Color) = (0.55, 0.95, 0.9, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off Cull Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.pos = TransformWorldToHClip(o.ws); o.uv = i.uv; return o; }
            float4 frag(V i) : SV_Target
            {
                float side = sin(i.uv.x * PI); side *= side;
                float wave = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, float2(i.uv.x * 0.6 + i.ws.x * 0.02 + _Time.y * 0.02, 0.3)).g;
                float a = side * i.uv.y * i.uv.y * smoothstep(0.25, 0.75, wave);
                // fades when seen edge-on or from very close
                float near = saturate(distance(_WorldSpaceCameraPos, i.ws) / 12.0);
                return float4(_Color.rgb * a * 0.32 * near, 1.0);
            }
            ENDHLSL
        }
    }
}
