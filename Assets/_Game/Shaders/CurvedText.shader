// Curved Text - draws the lettering on roadside boards (Unity TextMesh) and bends it exactly like the
// rest of the world (see CurvedWorld.hlsl), so the words stay glued to their boards when the road turns.
// The font texture only holds the letter shapes (alpha); the colour comes from the TextMesh.
Shader "Infinite World/Curved Text"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}   // the font's letter atlas
        _Color ("Text Colour", Color) = (1, 1, 1, 1) // multiplied with the TextMesh colour
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CurvedText"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha // soft letter edges blend with the board behind
            ZWrite Off                      // text never hides things behind it in the depth buffer
            Cull Off                        // readable even if a board is turned around
            Offset -1, -1                   // pulled slightly towards the camera so it never flickers on the board

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Game/Shaders/CurvedWorld.hlsl"

            // The font atlas and its sampler
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // Per-material values, grouped so the SRP batcher can draw many boards quickly
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
            CBUFFER_END

            // What the mesh gives each vertex
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;     // the TextMesh colour
                float2 uv         : TEXCOORD0; // where the letter is in the font atlas
            };

            // What the vertex stage passes to the pixel stage
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                float fogFactor   : TEXCOORD1;
            };

            // Bends the letter's corner like the world around it, then projects it onto the screen
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 bent = CurveObjectPosition(input.positionOS.xyz);
                output.positionCS = TransformObjectToHClip(bent);
                output.color = input.color * _Color;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Colours the pixel: text colour, with the letter shape from the font atlas as transparency
            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                color.a *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                color.rgb = MixFog(color.rgb, input.fogFactor); // far boards fade into the haze like everything else
                return color;
            }
            ENDHLSL
        }
    }
}
