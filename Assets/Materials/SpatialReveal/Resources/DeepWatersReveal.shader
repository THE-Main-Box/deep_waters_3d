Shader "Hidden/DeepWaters/SpatialReveal"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha One, Zero One
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_RadialLimits);
            float4 _DetectionColors[6];
            float _DetectionGain;
            float4 _Shape, _Wave, _Front, _PingTint;
            float3 _Origin, _Axis, _NormalAxis, _Tangent;
            int _PlaneStart;
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(uint id : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id);
            }

            // The CPU and GPU use the same angular cells. No filtering across barriers.
            uint SampleIndex(float3 relative)
            {
                float x = dot(relative, _Tangent);
                float y = dot(relative, _NormalAxis);
                float z = dot(relative, _Axis);
                float polar = atan2(length(float2(x,y)), z);
                clip(_Shape.y - polar + 1e-6);
                int ring = (int)clamp(floor(polar / _Shape.y * _Shape.z), 0, _Shape.z - 1);
                float2 band = LOAD_TEXTURE2D(_RadialLimits, int2(ring, 0)).xy;
                float azimuth = abs(x) + abs(y) < 0.00001 ? 0 : atan2(y, x);
                float sector = floor(frac(azimuth / TWO_PI) * band.y + 0.5);
                return (uint)(band.x + (sector >= band.y ? 0 : sector));
            }

            float4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (depth <= 0) discard;
                #else
                    if (depth >= 1) discard;
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 delta = world - _Origin;
                float radius = length(delta);
                clip(_Shape.x - radius);
                float phase = (_Front.x-radius)/_Wave.x;
                if (phase < 0 || phase >= 1) discard;
                uint index = SampleIndex(delta);
                float4 sampleData = LOAD_TEXTURE2D(_RadialLimits, int2(index % 256, 1 + index / 256));
                float distance3D = length(delta);
                if (sampleData.y <= 0) discard; // Unprocessed or saturated.
                if (sampleData.x < 0) discard;
                float limit = sampleData.y;
                if (_Wave.z > 0)
                {
                    // Extrapolate the sampled plane only locally, never across an unrelated depth layer.
                    uint k = (uint)_PlaneStart + index;
                    float4 plane = LOAD_TEXTURE2D(_RadialLimits, int2(k % 256, k / 256));
                    float incidence = dot(plane.xyz,delta) / max(distance3D, 1e-5);
                    if (incidence < -0.001 && plane.w < 0)
                    {
                        float correction = plane.w / incidence - limit;
                        limit += clamp(correction, -5.0, 5.0);
                    }
                    if (distance3D > limit + _Wave.y) discard;
                }
                bool nearest = sampleData.x >= 0 && abs(distance3D - sampleData.x) <= abs(distance3D - sampleData.y);
                int code = (int)(nearest ? sampleData.z : sampleData.w);
                if (code == 0) discard;
                float4 tint = _PingTint;
                if (code >= 2 && _DetectionGain >= 0)
                {
                    float4 color = _DetectionColors[code-2];
                    tint.rgb = color.rgb*_DetectionGain;
                    tint.a *= color.a;
                }
                float edge = _Front.y > 0 ? smoothstep(0, max(1e-6,_Front.y),phase) : 1;
                float brightness = pow(1-phase,_Front.z);
                return float4(tint.rgb*brightness,tint.a*edge);
            }
            ENDHLSL
        }
    }
}
