Shader "Hidden/DeepWaters/Sonar"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, Zero One
        HLSLINCLUDE
        #include "UnityCG.cginc"
        float4 _Palette[5], _Player, _Heading, _Map, _Age, _Lens;
        float3 _Center, _Right, _Up;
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
            Output vert(float3 position : POSITION, float4 data : TEXCOORD0)
            {
                Output o;
                float3 delta = position - _Center;
                float distance01 = length(delta) / _Map.x;
                o.uv = sign(data.xy);
                float3 projected = projectEcho(delta / _Map.x);
                o.pos = clipPosition(projected.xy + o.uv * _Map.y * clamp(projected.z, 0.6, 3));
                o.color = _Palette[(int)data.w];
                float life = data.w >= 3 ? _Age.z : _Age.y;
                float fade = life > 0 ? saturate(1 - (_Age.x - data.z) / max(life, 0.001)) : 1;
                o.color.a *= abs(data.x) * _Map.z * fade * saturate(1 - distance01 * _Age.w);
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
                float2 p = i.uv;
                float2 h = _Heading.xy / max(0.001, length(_Heading.xy));
                float y = dot(p,h), x = abs(dot(p,float2(h.y,-h.x)));
                if (length(p) < 0.019 || (y > 0.028 && x < (0.095-y)*0.46)) return i.color;
                float2 grid = abs(frac(p * 4 + 0.5) - 0.5);
                float alpha = min(grid.x,grid.y) < 0.012 ? 0.14 * _Map.w : 0;
                if (abs(length(p) - 0.99) < 0.005) alpha = 0.65;
                return float4(0.19,0.8,0.88,alpha);
            }
            ENDHLSL
        }
    }
}
