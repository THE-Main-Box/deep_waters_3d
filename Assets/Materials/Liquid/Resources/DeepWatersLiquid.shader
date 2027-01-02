Shader "Hidden/DeepWaters/Liquid"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

        int _RegionCount, _RegionIndex;
        float4 _EntryPlane;
        float4 _CenterY[16], _Box[16], _Axis[16], _Optics[16], _WaterFog[16], _Tint[16];
        float4 _Surface, _Glint, _Waves, _WaveDir;

        float3 ScenePoint(float2 uv)
        {
            float z=SampleSceneDepth(uv);
            // An oblique projection can put the clear-depth plane behind the eye.
            // Recover the sky ray from the near plane instead of unprojecting infinity.
            if (any(_EntryPlane.xyz != 0) && z == UNITY_RAW_FAR_CLIP_VALUE)
            {
                float3 nearWorld=ComputeWorldSpacePosition(uv,UNITY_NEAR_CLIP_VALUE,UNITY_MATRIX_I_VP);
                return _WorldSpaceCameraPos + normalize(nearWorld-_WorldSpaceCameraPos)*_ProjectionParams.z;
            }
            #if !UNITY_REVERSED_Z
                z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
            #endif
            return ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
        }

        float3 LocalVector(int i,float3 v)
        {
            float2 x=_Axis[i].xy;
            return float3(dot(v.xz,x),v.y,dot(v.xz,float2(-x.y,x.x)));
        }

        #if defined(LIQUID_DYNAMIC)
        TEXTURE2D(_LiquidHeights);
        SAMPLER(sampler_LiquidHeights);
        float4 _HeightRect[16], _HeightTexel;

        float Elevation(int i,float2 localXZ)
        {
            float4 rect=_HeightRect[i];
            if (rect.z==0) return 0;
            float2 uv=saturate(.5+.5*localXZ/_Box[i].xz);
            return SAMPLE_TEXTURE2D_LOD(_LiquidHeights,sampler_LiquidHeights,rect.xy+rect.zw*uv,0).r;
        }
        #endif

        // Interseção limitada ao segmento entre olho e fragmento opaco.
        float2 Interval(int i,float3 eye,float3 ray,float distanceToPixel)
        {
            float3 p=LocalVector(i,eye-_CenterY[i].xyz);
            float3 d=LocalVector(i,ray);
            float3 inv=(step(0,d)*2-1)/max(abs(d),1e-7);
            float3 a=(-_Box[i].xyz-p)*inv, b=(_Box[i].xyz-p)*inv;
            float3 lo=min(a,b), hi=max(a,b);
            #if defined(LIQUID_DYNAMIC)
            if (_HeightRect[i].z>0)
            {
                float start=max(0,max(lo.x,lo.z)), end=min(distanceToPixel,min(hi.x,hi.z));
                if (d.y>=0) start=max(start,a.y);
                else end=min(end,a.y);
                if (start>=end) return 0;
                // Uma travessia por região. Refinar a interseção pela altura local.
                float3 u=p+d*start, v=p+d*end;
                float du=u.y-_Box[i].y-Elevation(i,u.xz);
                float dv=v.y-_Box[i].y-Elevation(i,v.xz);
                if (du>0 && dv>0) return 0;
                if (du<=0 && dv<=0) return float2(start,end);
                float hit=lerp(start,end,saturate(du/(du-dv)));
                if (abs(d.y)>.15)
                    hit=clamp((_Box[i].y+Elevation(i,p.xz+d.xz*hit)-p.y)/d.y,start,end);
                return du>0 ? float2(hit,end) : float2(start,hit);
            }
            #endif
            return float2(max(0,Max3(lo.x,lo.y,lo.z)),min(distanceToPixel,Min3(hi.x,hi.y,hi.z)));
        }

        float4 Medium(int i,float meters)
        {
            float4 fog=_WaterFog[i], tint=_Tint[i];
            float t=exp(-meters*fog.a);
            float w=tint.a*(1-exp(-meters*.25));
            return float4(fog.rgb*(1-t)+tint.rgb*w*t,t*(1-w)*exp(-meters*_Optics[i].z));
        }

        // RGB aditivo e transmissão escalar, compostos uma única vez com o destino.
        float4 Transmission(float3 world, bool shadeSurface=true)
        {
            float3 eye=_WorldSpaceCameraPos;
            float len=length(world-eye);
            float3 ray=(world-eye)/max(len,1e-6);
            float along=dot(_EntryPlane.xyz,ray);
            if(along>1e-5)
            {
                float start=clamp(-dot(_EntryPlane,float4(eye,1))/along,0,len);
                eye+=start*ray;
                len-=start;
            }
            float2 span=Interval(0,eye,ray,len);
            int chosen=0;
            float dist=max(0,span.y-span.x);
            int endpoint=0;
            float4 path=float4(0,0,0,1);
            #if defined(LIQUID_MULTIPLE)
            {
                // Ordenar só intervalos atingidos. Usar o líquido mais próximo, com desempate por prioridade.
                float2 hits[16];
                int ids[16];
                int n=0;
                [loop] for (int i=0;i<_RegionCount;i++)
                {
                    float2 h=Interval(i,eye,ray,len);
                    if (h.y<=h.x) continue;
                    int k=n;
                    [loop] while(k>0)
                    {
                        if (hits[k-1].x<=h.x) break;
                        hits[k]=hits[k-1]; ids[k]=ids[k-1]; k--;
                    }
                    hits[k]=h; ids[k]=i; n++;
                }
                if (n==0) return float4(0,0,0,1);
                chosen=ids[0];
                dist=0;
                float end=0;
                [loop] for (int j=0;j<n;j++)
                {
                    int id=ids[j];
                    if (_Box[id].w!=_Box[chosen].w) continue;
                    float meters=hits[j].y-max(hits[j].x,end);
                    if (meters<=0) continue;
                    float4 segment=Medium(id,meters);
                    path.rgb+=path.a*segment.rgb;
                    path.a*=segment.a;
                    dist+=meters;
                    if (hits[j].y>end) { end=hits[j].y; endpoint=id; }
                }
                span.y=end;
            }
            #else
            path=Medium(0,dist);
            #endif
            if (dist<=0) return float4(0,0,0,1);
            float4 p=_Optics[endpoint];
            float level=_CenterY[endpoint].w;
            #if defined(LIQUID_DYNAMIC)
            level+=Elevation(endpoint,LocalVector(endpoint,world-_CenterY[endpoint].xyz).xz);
            #endif
            float depth=span.y>=len ? max(0,level-world.y) : 0;
            if(shadeSurface) path.a*=max(p.y,exp(-depth*p.x));
            return path;
        }
        ENDHLSL

        Pass
        {
            Name "Transmission"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_local _ LIQUID_MULTIPLE
            #pragma multi_compile_local _ LIQUID_DYNAMIC
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(uint id:SV_VertexID):SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
            float4 Frag(float4 pos:SV_POSITION):SV_Target
            {
                return Transmission(ScenePoint(GetNormalizedScreenSpaceUV(pos)));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Free surface"
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_local _ LIQUID_MULTIPLE
            #pragma multi_compile_local _ LIQUID_DYNAMIC
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };

            // Wind-relative bands, from long swells to ripples. World coordinates keep
            // the phase continuous across adjacent patches and portal cameras.
            static const float4 Along=float4(.089,.137,.246,.935);
            static const float4 Across=float4(.011,-.079,.301,-.355);
            static const float4 Weight=float4(.48,.29,.17,.06);
            float4 Phase(float2 xz)
            {
                float2 d=_WaveDir.xy;
                return TWO_PI*_Waves.y*(dot(xz,d)*Along+dot(xz,float2(-d.y,d.x))*Across
                    -_Time.y*_Waves.z*float4(.146,.21,.343,.61));
            }
            float4 BandLimit(float4 cycles)
            {
                return 1-smoothstep(.2,.49,cycles);
            }
            Varyings Vert(float3 vertex:POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(vertex);
                #if defined(LIQUID_DYNAMIC)
                o.world.y+=Elevation(_RegionIndex,vertex.xz*_Box[_RegionIndex].xz*2);
                #endif
                if (_Waves.x>0)
                {
                    float4 cycles=_WaveDir.z*_Waves.y*sqrt(Along*Along+Across*Across);
                    o.world.y+=_Waves.x*dot(sin(Phase(o.world.xz)),Weight*BandLimit(cycles));
                }
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }
            float4 Frag(Varyings input, FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target
            {
                float3 world=input.world;
                float2 uv=GetNormalizedScreenSpaceUV(input.pos);
                float3 eye=_WorldSpaceCameraPos;
                float3 opaque=ScenePoint(uv);
                clip(dot(opaque-world,world-eye));
                float y=_CenterY[_RegionIndex].w;
                #if defined(LIQUID_MULTIPLE)
                [loop] for(int i=0;i<_RegionCount;i++)
                {
                    if (i==_RegionIndex) continue;
                    float3 local=LocalVector(i,float3(world.x,y,world.z)-_CenterY[i].xyz);
                    if (any(abs(local.xz)>_Box[i].xz)) continue;
                    if (abs(_CenterY[i].w-y)<.0001 && _Axis[i].z>0 && i<_RegionIndex) discard;
                    if (local.y>=-_Box[i].y && local.y<_Box[i].y-.0001) discard;
                }
                #endif
                float3 n=float3(0,1,0);
                #if defined(LIQUID_DYNAMIC)
                int r=_RegionIndex;
                if (_HeightRect[r].z>0)
                {
                    float2 p=LocalVector(r,world-_CenterY[r].xyz).xz;
                    float2 h=2*_Box[r].xz*_HeightTexel.xy/_HeightRect[r].zw;
                    float2 slope=float2(Elevation(r,p+float2(h.x,0))-Elevation(r,p-float2(h.x,0)),
                        Elevation(r,p+float2(0,h.y))-Elevation(r,p-float2(0,h.y)))/(2*h);
                    float2 right=_Axis[r].xy;
                    n.xz=-(right*slope.x+float2(-right.y,right.x)*slope.y)*_Waves.w;
                    y+=Elevation(r,LocalVector(r,eye-_CenterY[r].xyz).xz);
                }
                #endif
                if (_Waves.x>0)
                {
                    float2 d=_WaveDir.xy;
                    float4 phase=Phase(world.xz);
                    float4 cycles=max(abs(ddx(phase)),abs(ddy(phase)))/TWO_PI;
                    float4 gradient=cos(phase)*Weight*BandLimit(cycles);
                    float2 slope=float2(dot(gradient,Along),dot(gradient,Across))*(_Waves.x*TWO_PI*_Waves.y*_Waves.w);
                    n.xz=-slope.x*d-slope.y*float2(-d.y,d.x);
                }
                n=normalize(n)*IS_FRONT_VFACE(front,1,-1);
                float3 v=normalize(eye-world);
                float f=.035+.965*pow(1-saturate(dot(n,v)),5);
                float3 reflected=reflect(-v,n);
                Light sun=GetMainLight();
                float3 env=max(0,SampleSH(reflected));
                // Gradiente do horizonte iluminado mesmo sem uma sonda de reflexão local.
                env+=sun.color*lerp(float3(.4,.58,.67),float3(.04,.14,.25),saturate(abs(reflected.y)*1.6));
                float3 color=_Surface.rgb+env*f*_Glint.x;
                color+=sun.color*pow(saturate(dot(reflected,sun.direction)),96)*_Glint.y*saturate(dot(n,sun.direction));
                float alpha=_Surface.a;
                if (eye.y<y)
                {
                    float4 path=Transmission(world);
                    color=path.rgb+path.a*color;
                }
                if (_Glint.z>0)
                {
                    float2 shifted=saturate(uv+n.xz*_Glint.z);
                    float3 back=ScenePoint(shifted);
                    if (dot(back-world,world-eye)>0)
                    {
                        float4 path=Transmission(back);
                        color=lerp(path.rgb+path.a*SampleSceneColor(shifted),color,alpha);
                        alpha=1;
                    }
                }
                return float4(color,alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Portal transmission"
            ZClip Off
            ZTest Equal ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_local _ LIQUID_MULTIPLE
            #pragma multi_compile_local _ LIQUID_DYNAMIC
            #pragma vertex PortalVertex
            #pragma fragment PortalFragment
            TEXTURE2D(_PortalMap);
            SAMPLER(sampler_PortalMap);
            struct PortalPoint { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
            PortalPoint PortalVertex(float3 p:POSITION)
            {
                PortalPoint o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformObjectToHClip(p);
                return o;
            }
            half4 PortalFragment(PortalPoint input):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(input.pos);
                float4 path=Transmission(input.world,false);
                return half4(path.rgb+path.a*SAMPLE_TEXTURE2D(_PortalMap,sampler_PortalMap,uv).rgb,1);
            }
            ENDHLSL
        }
    }
}
