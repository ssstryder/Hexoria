// The sea around the island. Waves move the points of the mesh and every facet is shaded flat, like the Blender models.
Shader "Hexoria/Ocean"
{
    Properties
    {
        _DeepColor("Deep water", Color) = (0.075, 0.250, 0.375, 1)
        _WaterColor("Open water", Color) = (0.115, 0.355, 0.475, 1)
        _ShallowColor("Shallow water", Color) = (0.235, 0.590, 0.640, 1)
        _FoamColor("Foam", Color) = (0.875, 0.950, 0.945, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.72
        _GlintColor("Glint of the sun", Color) = (0.10, 0.19, 0.20, 1)
        _Glint("Glint starts at", Range(0.9, 1)) = 0.985
        [Header(Waves)]
        _WaveHeight("Height (m)", Range(0, 0.1)) = 0.032
        _WaveScale("Waves per metre, times 2 pi", Range(0.5, 8)) = 2.6
        _WaveSpeed("Speed", Range(0, 4)) = 1.15
        [Header(Shore)]
        _ShallowWidth("Width of the shallows (m)", Range(0, 2)) = 0.6
        _FoamReach("Surf starts this far out (m)", Range(0.05, 2)) = 0.55
        _FoamSpacing("Between two lines of surf (m)", Range(0.05, 1)) = 0.24
        _FoamSpeed("Lines per second", Range(0, 1)) = 0.16
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "HexoriaOcean.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float shore : TEXCOORD1;
                nointerpolation half2 facet : TEXCOORD2; // shallowness and tone, one value per triangle
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = WaterPosition(input);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.shore = input.shore.x;
                float2 p = output.positionWS.xz;
                float patches = Noise(p * 1.3 + _HexoriaSeaTime * 0.05);
                output.facet.x = 1 - smoothstep(0.25, 1.0, input.shore.x / max(0.01, _ShallowWidth * (0.7 + 0.8 * patches)));
                output.facet.y = 0.6 * Noise(p * 0.55 - _HexoriaSeaTime * 0.03) + 0.4 * Hash(floor(p * 53.0));
                return output;
            }

            // Lines of surf that roll in, break up on the way and fade out to sea.
            half Surf(float2 p, float shore)
            {
                float broken = Noise(p * 5.0), wobble = Noise(p * 2.1 + 7.0);
                float along = shore / _FoamSpacing + _HexoriaSeaTime * _FoamSpeed + wobble * 1.1;
                float near = 1 - saturate(shore / _FoamReach);
                float width = 0.30 * near * near * smoothstep(0.25, 0.75, broken + near * 0.35);
                float edge = max(fwidth(along), 1e-4), at = abs(frac(along) - 0.5);
                half roll = (1 - smoothstep(width - edge, width + edge, at)) * step(0.01, width);
                // The water line itself, moving up and down the sand.
                float wash = 0.035 + 0.030 * sin(_HexoriaSeaTime * 0.9 + wobble * 9.0), soft = max(fwidth(shore), 1e-4);
                half line_ = 1 - smoothstep(wash - soft, wash + soft, shore);
                return saturate(max(roll, line_)) * step(-0.3, shore);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 normal = FacetNormal(input.positionWS);
                SurfaceData surface = (SurfaceData)0;
                half3 water = lerp(_DeepColor.rgb, _WaterColor.rgb, input.facet.y);
                water = lerp(water, _ShallowColor.rgb, input.facet.x * 0.85);
                half foam = Surf(input.positionWS.xz, input.shore);
                surface.albedo = lerp(water, _FoamColor.rgb, foam * 0.85);
                surface.smoothness = lerp(_Smoothness, 0.1, foam);
                surface.occlusion = 1;
                surface.alpha = 1;

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normal;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(normal);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                data.preExposureMultiplier = GetPreExposureMultiplier();

                half4 color = UniversalFragmentPBR(data, surface, false, false, false, false, true, false, true);
                // The sun lights up a facet now and then. A full highlight would turn whole patches of flat facets grey.
                Light sun = GetMainLight(data.shadowCoord);
                half glint = smoothstep(_Glint, 1.0, dot(normal, normalize(sun.direction + data.viewDirectionWS)));
                color.rgb += glint * _GlintColor.rgb * sun.color * sun.shadowAttenuation * (1 - foam);
                color.rgb = BlendDistanceFog(color.rgb, input.positionCS);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "HexoriaOcean.hlsl"
            float4 Vertex(Attributes input) : SV_POSITION { return TransformWorldToHClip(WaterPosition(input)); }
            half4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "HexoriaOcean.hlsl"
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = WaterPosition(input);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }
            half4 Fragment(Varyings input) : SV_Target { return half4(FacetNormal(input.positionWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
