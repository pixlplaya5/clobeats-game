Shader "Hidden/Clobeats/TVStatic"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Intensity;
            float _ScanlineStrength;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float2 pixel = floor(uv * _ScreenParams.xy);
                float frame = floor(_Time.y * 30.0);
                float noise = frac(sin(dot(pixel + frame, float2(12.9898, 78.233))) * 43758.5453);
                float scanline = step(1.0, fmod(pixel.y, 2.0));

                color.rgb += (noise - 0.5) * _Intensity;
                color.rgb *= 1.0 - scanline * _ScanlineStrength * 0.25;
                return color;
            }
            ENDHLSL
        }
    }
}
