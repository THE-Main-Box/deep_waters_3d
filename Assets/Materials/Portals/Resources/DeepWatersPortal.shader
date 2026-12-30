Shader "Hidden/DeepWaters/Portal"
{
    Properties { _PortalMap("Destination",2D)="black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+5" "RenderType"="Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float3 p:POSITION):SV_POSITION
            {
                float4 pos=TransformObjectToHClip(p);
                #if UNITY_REVERSED_Z
                    pos.z=min(pos.z,pos.w*UNITY_NEAR_CLIP_VALUE);
                #else
                    pos.z=max(pos.z,pos.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return pos;
            }
        ENDHLSL
        Pass
        {
            // Stop the observer's liquid path at the aperture even with a URP depth prepass.
            Tags { "LightMode"="DepthOnly" }
            Cull Off ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            half4 DepthFrag():SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_PortalMap);
            SAMPLER(sampler_PortalMap);
            half4 Frag(float4 p:SV_POSITION):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(p);
                return half4(SAMPLE_TEXTURE2D(_PortalMap,sampler_PortalMap,uv).rgb,1);
            }
            ENDHLSL
        }
    }
}
