Shader "Hidden/DeepWaters/Sonar"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, Zero One
        HLSLINCLUDE
        #include "UnityCG.cginc"
        float4 _Palette[6], _Player, _Heading, _Map, _Age, _Lens, _Style;
        float4 _Band, _Fades, _Modulation, _Pulse, _Cone, _RingTint;
        float _Rings;
        float4 _DepthCues;
        float3 _Center, _Right, _Up, _SphereOrigin, _SphereAxis;
        struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR0; };
        // World coordinates in units of sonar range. Compact view remains orthographic.
        float3 projectEcho(float3 p)
        {
            float z = dot(p, cross(_Right, _Up)) + _Lens.x;
            float scale = _Lens.x > 0 ? _Lens.y / max(z, 0.01) : 1;
            return float3(float2(dot(p, _Right), dot(p, _Up)) * scale, scale);
        }
        float4 clipPosition(float2 p)
        {
            #if UNITY_UV_STARTS_AT_TOP
            p.y = -p.y;
            #endif
            return float4(p, 0.5, 1);
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            Output vert(float3 position : POSITION, float4 data : TEXCOORD0, float4 offset : TEXCOORD1)
            {
                Output o;
                float3 delta = position - _Center;
                float distance01 = length(delta) / _Map.x;
                bool voxel = data.x == 0;
                o.uv = voxel ? float2(0,0) : sign(data.xy);
                float sizeScale = 1 - _DepthCues.w * smoothstep(0,1,distance01);
                float altitude = sign(delta.y)*saturate((abs(delta.y)-_DepthCues.z)/_DepthCues.y);
                delta += offset.xyz * _Style.y * sizeScale;
                float3 projected = projectEcho(delta / _Map.x);
                o.pos = clipPosition(projected.xy + o.uv * _Map.y * sizeScale * clamp(projected.z, 0.6, 3));
                o.color = _Palette[(int)data.w];
                float life = data.w == 3 || data.w == 4 ? _Age.z : _Age.y;
                float arrival = data.z + offset.w;
                float fade = _Age.x >= arrival ? 1 : 0;
                if (life > 0)
                {
                    float age = max(0,_Age.x-arrival);
                    life = max(0,life-offset.w);
                    float2 times = min(_Fades.xy,1e18);
                    times *= min(1,life / max(1e-7,times.x+times.y));
                    if (times.x>0) fade *= saturate(age/times.x);
                    if (times.y>0) fade *= saturate((life-age)/times.y);
                }
                float3 factors = saturate(float3(length(delta.xz)/_Map.x,distance01,abs(delta.y)/_Map.x));
                float3 weights = 1 - factors*_Modulation.xyz;
                float contrast = altitude*_DepthCues.x;
                o.color.rgb *= 1 + min(0,contrast);
                o.color.rgb = lerp(o.color.rgb, max(o.color.r,max(o.color.g,o.color.b)).xxx, max(0,contrast)*.75);
                o.color.rgb *= _Style.z * abs(data.y);
                o.color.a *= _Map.z*fade*max(_Modulation.w, weights.x*weights.y*weights.z);
                if (_Band.w > 0 && (position.y-_Center.y<_Band.x || position.y-_Center.y>_Band.y)) o.color.a *= _Band.z;
                if (distance01 > 1.0001) o.color.a = 0;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                clip(1 - dot(i.uv, i.uv));
                return i.color;
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            Output vert(uint id : SV_VertexID)
            {
                Output o;
                o.uv = float2((id << 1) & 2, id & 2) * 2 - 1;
                o.pos = clipPosition(o.uv);
                o.color = _Player;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float2 p = i.uv / _Style.x;
                float2 h = length(_Heading.xy) > 0.001 ? normalize(_Heading.xy) : float2(0,1);
                float y = dot(p,h), x = abs(dot(p,float2(h.y,-h.x)));
                if (length(p) < 0.25 || (y > 0.32 && x < (1-y)*0.46)) return i.color;
                if (_Style.w > 0) discard;
                p = i.uv;
                float2 grid = abs(frac(p * 4 + 0.5) - 0.5);
                float alpha = min(grid.x,grid.y) < 0.012 ? 0.14 * _Map.w : 0;
                if (_Rings > 0 && length(p)<1)
                {
                    float steps = length(p)*_Map.x/_Rings;
                    if (steps>0.5 && abs(steps-round(steps)) < 0.005*_Map.x/_Rings) alpha=max(alpha,0.42);
                }
                if (abs(length(p) - 0.99) < 0.005) alpha = 0.65;
                return float4(0.19,0.8,0.88,alpha);
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ringVert
            #pragma fragment ringFrag
            Output ringVert(uint id : SV_VertexID)
            {
                Output o;
                o.uv = float2((id << 1) & 2, id & 2)*2-1;
                o.pos = clipPosition(o.uv);
                o.color = _RingTint;
                return o;
            }
            float4 ringFrag(Output i) : SV_Target
            {
                if (_Lens.x > 0)
                {
                    // Ray/sphere intersection in the same virtual camera used for the echoes.
                    float3 forward = cross(_Right,_Up);
                    float3 dir = normalize(forward*_Lens.y + _Right*i.uv.x + _Up*i.uv.y);
                    float3 center = _SphereOrigin + forward*_Lens.x;
                    float radius3D = _Pulse.z/_Map.x;
                    float along = dot(center,dir);
                    float det = radius3D*radius3D - dot(center,center) + along*along;
                    clip(det);
                    float halfSpan = sqrt(max(0,det));
                    float3 nearHit = (along-halfSpan)*dir-center;
                    float3 farHit = (along+halfSpan)*dir-center;
                    bool front = along>halfSpan && dot(nearHit,_SphereAxis)>=radius3D*_Cone.z;
                    bool back = along+halfSpan>0 && dot(farHit,_SphereAxis)>=radius3D*_Cone.z;
                    if (!front && !back) discard;
                    float rim = 1-saturate(halfSpan/max(radius3D,1e-6));
                    float glow = 0.08+0.92*pow(rim,3);
                    return float4(i.color.rgb,i.color.a*glow);
                }
                clip(1-dot(i.uv,i.uv));
                float2 p = i.uv*_Map.x-_Pulse.xy;
                float d = length(p);
                float radius = _Pulse.z;
                // Outer horizontal silhouette of the 3D cone, including a vertical aim.
                float a = dot(p/max(d,1e-6),_Cone.xy);
                float c = _Cone.z;
                if (a < c)
                {
                    float b2 = saturate(1-dot(_Cone.xy,_Cone.xy));
                    float m = a*a+b2;
                    if (m<c*c || m<1e-7) discard;
                    float projected = (a*c+sqrt(max(0,b2*(m-c*c)))) / m;
                    if (projected<=0) discard;
                    radius *= saturate(projected);
                }
                float edge = abs(d-radius)/_Pulse.w;
                clip(1-edge);
                float coverage = _Cone.w>0 ? 1-smoothstep(1-_Cone.w,1,edge) : 1;
                return float4(i.color.rgb,i.color.a*coverage);
            }
            ENDHLSL
        }
    }
}
