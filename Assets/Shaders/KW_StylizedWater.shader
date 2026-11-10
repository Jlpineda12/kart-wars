// Kart Wars — stylised water (Nov 4, 2026): depth gradient (turquoise shore -> emerald -> deep teal),
// see-through bottom with refraction, thick wobbly shore foam and a travelling ring, caustics on
// the bottom, sun shadows on the surface, painted glints, sky reflection at grazing angles and a
// bright "window" seen from below. Needs the camera depth + opaque textures (PC_RPAsset has both).
// Masks are baked in Blender (Blender/kw_water_textures.py): R caustics, G foam, B height, A glint.
Shader "KartWars/StylizedWater"
{
    Properties
    {
        _MaskTex ("Masks (R caustics G foam B height A glint)", 2D) = "black" {}
        _NormalTex ("Ripple normal", 2D) = "bump" {}
        _Shallow ("Shallow", Color) = (0.45, 0.95, 0.84, 1)
        _Mid ("Mid", Color) = (0.05, 0.62, 0.55, 1)
        _Deep ("Deep", Color) = (0.02, 0.27, 0.36, 1)
        _Horizon ("Sky reflection", Color) = (0.62, 0.84, 0.95, 1)
        _FoamColor ("Foam", Color) = (1, 0.98, 0.93, 1)
        _ShadowTint ("Shadow on the surface", Color) = (0.42, 0.5, 0.62, 1)
        _DepthMid ("Depth of mid colour (m)", Float) = 2.2
        _DepthDeep ("Depth of deep colour (m)", Float) = 8
        _Clarity ("Bottom visible to (m)", Float) = 3.6
        _Tile ("Ripple tiling (per m)", Float) = 0.055
        _Ripple ("Ripple strength", Float) = 0.5
        _Refract ("Refraction", Float) = 0.035
        _Flow ("Flow (xy, tiles / s)", Vector) = (0.012, 0.007, 0, 0)
        _FoamWidth ("Foam width (m of depth)", Float) = 0.75
        _FoamTile ("Foam tiling (per m)", Float) = 0.13
        _Caustics ("Caustics", Float) = 1.1
        _CausticTile ("Caustic tiling (per m)", Float) = 0.11
        _Glints ("Glints", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Shallow, _Mid, _Deep, _Horizon, _FoamColor, _ShadowTint, _Flow;
                float _DepthMid, _DepthDeep, _Clarity, _Tile, _Ripple, _Refract, _FoamWidth, _FoamTile, _Caustics, _CausticTile, _Glints;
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

            float3 FloorAt(float2 uv, float3 ws, float surfEye)
            {
                float eye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                return _WorldSpaceCameraPos + (ws - _WorldSpaceCameraPos) / surfEye * eye;
            }

            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float t = _Time.y;
                float3 ws = i.ws;
                // per pixel: the sheet is one huge quad, vertex fog would wash it all out
                float fog = lerp(ComputeFogFactor(TransformWorldToHClip(ws).z), 1.0, 0.25);
                float3 toCam = _WorldSpaceCameraPos - ws;
                float dist = length(toCam);
                float3 view = toCam / dist;
                float surfEye = -TransformWorldToView(ws).z;
                float2 suv = GetNormalizedScreenSpaceUV(i.pos);
                float near = 1.0 / (1.0 + dist * 0.012);

                // ripples: two normal layers sliding across each other
                float2 uv1 = ws.xz * _Tile + _Flow.xy * t;
                float2 uv2 = ws.xz * _Tile * 1.83 + float2(-_Flow.y, _Flow.x) * t * 1.4;
                float2 n1 = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv1).rg * 2.0 - 1.0;
                float2 n2 = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv2).rg * 2.0 - 1.0;
                float2 slope = (n1 + n2) * _Ripple * (0.35 + 0.65 * near);
                float3 N = normalize(float3(slope.x, 1.0, slope.y));

                Light sun = GetMainLight(TransformWorldToShadowCoord(ws));
                float lit = sun.shadowAttenuation;
                float3 sunC = sun.color * saturate(sun.direction.y * 1.4 + 0.2);

                if (!front)
                {
                    // from below: Snell's window of bright sky, teal everywhere else, ripple lines
                    float up = saturate(view.y * -1.0);
                    float win = smoothstep(0.55, 0.82, up + slope.x * 0.25);
                    float lines = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, ws.xz * _CausticTile * 0.7 + _Flow.xy * t).r;
                    float3 below = lerp(_Deep.rgb * 1.3, _Shallow.rgb, up * 0.8) + _Shallow.rgb * lines * lines * 0.35;
                    float3 sky = SampleSceneColor(suv + slope * 0.05);
                    float3 under = lerp(below, sky * 0.7 + _Horizon.rgb * 0.75, win);
                    return float4(MixFog(under, fog), 1.0);
                }

                // the real bottom under the refracted ray
                float3 fl = FloorAt(suv, ws, surfEye);
                float depth = max(0.0, ws.y - fl.y);
                float2 ruv = suv + slope * _Refract * saturate(depth * 0.5) * near;
                float3 flR = FloorAt(ruv, ws, surfEye);
                if (flR.y > ws.y) { ruv = suv; flR = fl; }
                float rd = max(0.0, ws.y - flR.y);
                float3 scene = SampleSceneColor(ruv);

                // depth gradient over the visible bottom
                float3 body = lerp(_Shallow.rgb, _Mid.rgb, saturate(rd / _DepthMid));
                body = lerp(body, _Deep.rgb, saturate((rd - _DepthMid) / max(0.01, _DepthDeep - _DepthMid)));
                body *= lerp(_ShadowTint.rgb, 1.0, lit);
                float seen = exp(-rd / max(0.05, _Clarity));
                float3 col = lerp(body, scene * lerp(_Shallow.rgb, 1.0, 0.35), seen * 0.82);

                // caustics dancing on the bottom (two layers, min = thin moving webs)
                float2 cuv = flR.xz * _CausticTile;
                float c1 = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, cuv + float2(0.013, 0.009) * t).r;
                float c2 = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, cuv * 1.37 + float2(-0.011, 0.016) * t).r;
                float caus = min(c1, c2); caus *= caus;
                col += caus * _Caustics * sunC * lit * saturate(rd * 2.0) * exp(-rd / 7.0) * near;

                // sky at grazing angles, sun streak
                float fres = pow(1.0 - saturate(dot(view, N)), 4.0);
                col = lerp(col, _Horizon.rgb * (0.75 + 0.25 * lit), fres * 0.34);
                float3 H = normalize(sun.direction + view);
                float spec = pow(saturate(dot(N, H)), 380.0);
                col += sunC * lit * smoothstep(0.25, 0.75, spec) * 1.6;

                // painted glints scattered over open water
                float g = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, ws.xz * 0.034 + _Flow.xy * t * 2.0).a;
                float gm = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, ws.xz * 0.021 - _Flow.xy * t * 3.0).g;
                col += _FoamColor.rgb * sunC * smoothstep(0.1, 0.5, g) * smoothstep(0.6, 0.72, gm) * _Glints * lit * saturate(rd - 0.4) * 1.4;

                // foam: a thick wobbling band at the shore + a thin ring leaving it
                float f1 = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, ws.xz * _FoamTile + _Flow.xy * t * 1.5).g;
                float f2 = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, ws.xz * _FoamTile * 2.9 - _Flow.yx * t * 2.2).g;
                float wob = saturate(f1 * 0.72 + f2 * 0.28);
                float breathe = 0.5 + 0.5 * sin(t * 0.9 + wob * 5.0);
                float edge = depth + (wob - 0.5) * _FoamWidth * 1.1;
                float band = 1.0 - smoothstep(_FoamWidth * (0.42 + 0.22 * breathe), _FoamWidth * (0.42 + 0.22 * breathe) + 0.05, edge);
                float phase = frac(t * 0.13 + wob * 0.35);
                float ringAt = (0.75 + phase * 2.4) * _FoamWidth;
                float ring = (1.0 - smoothstep(0.0, 0.05 + 0.05 * (1.0 - phase), abs(edge - ringAt))) * (1.0 - phase) * smoothstep(0.42, 0.6, wob);
                float foam = saturate(max(band, ring * 0.9));
                float3 foamLit = _FoamColor.rgb * (lerp(_ShadowTint.rgb, 1.0, lit) * sunC * 0.55 + SampleSH(float3(0, 1, 0)) * 0.75);
                col = lerp(col, foamLit, foam);

                return float4(MixFog(col, fog), 1.0);
            }
            ENDHLSL
        }
    }
}
