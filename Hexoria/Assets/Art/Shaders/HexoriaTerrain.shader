// The palette material with wind: everything with a "Sway" UV map from Blender bends. Otherwise it is URP Lit.
Shader "Hexoria/Terrain"
{
    Properties
    {
        [MainTexture] _BaseMap("Palette", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.12
        [HideInInspector] _Metallic("Metallic", Range(0, 1)) = 0
        [HideInInspector] _Cutoff("Cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _BumpScale("Bump", Float) = 1
        [HideInInspector] _OcclusionStrength("Occlusion", Range(0, 1)) = 1
        [HideInInspector] _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        [HideInInspector] _EmissionColor("Emission", Color) = (0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Sway
            #pragma fragment LitPassFragment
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "HexoriaWind.hlsl"

            struct Plant
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 sway : TEXCOORD1; // how far it bends, and its phase
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Sway(Plant plant)
            {
                UNITY_SETUP_INSTANCE_ID(plant);
                Attributes input = (Attributes)0;
                UNITY_TRANSFER_INSTANCE_ID(plant, input);
                float3 world = TransformObjectToWorld(plant.positionOS.xyz);
                float gust = WindGust(world.xz);
                float3 offset = WindOffset(world, plant.sway.x, plant.sway.y, gust);
                input.positionOS = plant.positionOS + float4(TransformWorldToObjectDir(offset, false), 0);
                input.normalOS = plant.normalOS;
                input.texcoord = plant.uv;
                // Bent stalks catch the light, so gusts show as bright bands. The palette runs from shade to light along V.
                input.texcoord.y = clamp(plant.uv.y + plant.sway.x * (gust - 0.5) * _HexoriaWind.z * 4.0, 0.03, 0.97);
                return LitPassVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Sway
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            #include "HexoriaWind.hlsl"

            struct Plant
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 sway : TEXCOORD1; // how far it bends, and its phase
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Sway(Plant plant)
            {
                UNITY_SETUP_INSTANCE_ID(plant);
                Attributes input = (Attributes)0;
                UNITY_TRANSFER_INSTANCE_ID(plant, input);
                float3 world = TransformObjectToWorld(plant.positionOS.xyz);
                float gust = WindGust(world.xz);
                float3 offset = WindOffset(world, plant.sway.x, plant.sway.y, gust);
                input.positionOS = plant.positionOS + float4(TransformWorldToObjectDir(offset, false), 0);
                input.normalOS = plant.normalOS;
                input.texcoord = plant.uv;
                return ShadowPassVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Sway
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            #include "HexoriaWind.hlsl"

            struct Plant
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 sway : TEXCOORD1; // how far it bends, and its phase
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Sway(Plant plant)
            {
                UNITY_SETUP_INSTANCE_ID(plant);
                Attributes input = (Attributes)0;
                UNITY_TRANSFER_INSTANCE_ID(plant, input);
                float3 world = TransformObjectToWorld(plant.positionOS.xyz);
                float gust = WindGust(world.xz);
                float3 offset = WindOffset(world, plant.sway.x, plant.sway.y, gust);
                input.position = plant.positionOS + float4(TransformWorldToObjectDir(offset, false), 0);
                input.texcoord = plant.uv;
                return DepthOnlyVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Sway
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            #include "HexoriaWind.hlsl"

            struct Plant
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 sway : TEXCOORD1; // how far it bends, and its phase
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Sway(Plant plant)
            {
                UNITY_SETUP_INSTANCE_ID(plant);
                Attributes input = (Attributes)0;
                UNITY_TRANSFER_INSTANCE_ID(plant, input);
                float3 world = TransformObjectToWorld(plant.positionOS.xyz);
                float gust = WindGust(world.xz);
                float3 offset = WindOffset(world, plant.sway.x, plant.sway.y, gust);
                input.positionOS = plant.positionOS + float4(TransformWorldToObjectDir(offset, false), 0);
                input.normal = plant.normalOS;
                input.texcoord = plant.uv;
                return DepthNormalsVertex(input);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
