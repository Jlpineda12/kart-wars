// Kart Wars — stylised lava (Nov 4, 2026): dark basalt plates that drift over a glowing river, hot
// seams, slow pulse, white-hot rim where it touches the rock. Uses the depth texture for the rim.
// Masks baked in Blender (Blender/kw_water_textures.py): R cracks, G flow, B fine noise.
Shader "KartWars/StylizedLava"
{
    Properties
    {
        _MaskTex ("Masks (R cracks G flow B noise)", 2D) = "black" {}
        [HDR] _Hot ("White hot", Color) = (9, 4.6, 1.2, 1)
        [HDR] _Glow ("Glow", Color) = (4.5, 0.9, 0.1, 1)
        _Ember ("Ember", Color) = (0.5, 0.05, 0.02, 1)
        _Crust ("Crust", Color) = (0.07, 0.05, 0.06, 1)
        _Tile ("Tiling (per m)", Float) = 0.028
        _Flow ("Flow (xy, tiles / s)", Vector) = (0.006, 0.004, 0, 0)
        _Rim ("Shore rim (m)", Float) = 1.1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Lava"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Hot, _Glow, _Ember, _Crust, _Flow;
                float _Tile, _Rim;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; };

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.ws.xz * _Tile;
                float2 warp = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv * 0.37 + _Flow.xy * t * 0.5).gb - 0.5;
                float crack = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv + warp * 0.12 + _Flow.xy * t).r;
                float crack2 = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv * 2.3 + warp * 0.2 - _Flow.yx * t * 1.6).r;
                float flow = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv * 0.8 + warp * 0.3 + _Flow.xy * t * 2.0).g;
                float pulse = 0.5 + 0.5 * sin(t * 1.1 + flow * 7.0);
                float heat = saturate(pow(crack, 2.2) * 1.15 + crack2 * crack2 * 0.28 + (flow - 0.45) * 0.65 + pulse * 0.1);

                float surfEye = -TransformWorldToView(i.ws).z;
                float2 suv = GetNormalizedScreenSpaceUV(i.pos);
                float eye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float3 fl = _WorldSpaceCameraPos + (i.ws - _WorldSpaceCameraPos) / surfEye * eye;
                float depth = max(0.0, i.ws.y - fl.y);
                heat = saturate(heat + exp(-depth / _Rim) * (0.55 + 0.25 * flow));

                float3 col = lerp(_Crust.rgb * (1.0 + flow * 0.6), _Ember.rgb, smoothstep(0.12, 0.34, heat));
                col = lerp(col, _Glow.rgb, smoothstep(0.32, 0.62, heat));
                col = lerp(col, _Hot.rgb, smoothstep(0.66, 0.96, heat));
                // the sun catches the crust a little, nothing else
                Light sun = GetMainLight();
                col += _Crust.rgb * sun.color * saturate(sun.direction.y) * (1.0 - smoothstep(0.1, 0.3, heat)) * 1.4;
                return float4(MixFog(col, lerp(ComputeFogFactor(TransformWorldToHClip(i.ws).z), 1.0, 0.4)), 1.0);
            }
            ENDHLSL
        }
    }
}
