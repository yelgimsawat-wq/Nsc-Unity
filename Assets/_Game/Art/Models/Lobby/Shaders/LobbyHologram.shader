Shader "Nsc/Lobby/Hologram"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (0.31,0.85,1,1)
        [HDR] _EmissionColor("Emission", Color) = (0.43,1.19,1.4,1)
        _Brightness("Brightness", Range(0,4)) = 1
        _Opacity("Hologram Opacity", Range(0,1)) = 0.58
        _SpinSpeed("Earth Rotation (radians/sec)", Range(-1,1)) = 0.22
        _OrbitSpeed("Orbit Rotation (radians/sec)", Range(-3,3)) = 1.5708
        _HoverAmplitude("Hover (metres)", Range(0,0.15)) = 0.06
        _HoverSpeed("Hover Speed", Range(0,4)) = 1.4
        _ScanDensity("Scan Line Density", Range(2,60)) = 18
        _ScanSpeed("Scan Speed", Range(0,5)) = 1.2
        _RimPower("Rim Power", Range(0.5,6)) = 2.2
        _BeamOpacity("Projection Light", Range(0,0.8)) = 0.28
        [HideInInspector] _PreviewTime("Preview Time", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "HologramForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _EmissionColor;
                float _Brightness, _Opacity, _SpinSpeed, _OrbitSpeed, _HoverAmplitude, _HoverSpeed;
                float _ScanDensity, _ScanSpeed, _RimPower;
                float _PreviewTime;
                float _BeamOpacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 mask : COLOR;
                float2 centreXY : TEXCOORD2;
                float2 centreZ : TEXCOORD3;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 mask : TEXCOORD2;
                float2 beamUV : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                // R is the hologram mask; G encodes ocean/land/grid/orbit/beam.
                float hologram = step(0.5, input.mask.r);
                float time = _PreviewTime >= 0 ? _PreviewTime : _Time.y;
                float role = input.mask.g * 4.0;
                float earth = hologram * (1.0-step(2.5,role));
                float orbit = hologram*step(2.5,role)*(1.0-step(3.5,role));
                float3 centre = float3(input.centreXY, input.centreZ.x);
                float3 relative = input.positionOS.xyz-centre;
                float angle = time*(_SpinSpeed*earth+_OrbitSpeed*orbit*(input.mask.b*2.0-1.0));
                float s, c;
                sincos(angle,s,c);
                relative.xz = float2(c*relative.x+s*relative.z,-s*relative.x+c*relative.z);
                float3 normal = input.normalOS;
                normal.xz = float2(c*normal.x+s*normal.z,-s*normal.x+c*normal.z);
                float3 position = centre+relative;
                position.y += earth*_HoverAmplitude*sin(time*_HoverSpeed);
                output.positionWS = TransformObjectToWorld(position);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normal);
                output.mask = float2(hologram,role);
                output.beamUV = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 normal = normalize(input.normalWS);
                float time = _PreviewTime >= 0 ? _PreviewTime : _Time.y;
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float rim = pow(1.0-saturate(dot(normal,view)),_RimPower);
                float scan = 0.5+0.5*sin((input.positionWS.y-time*_ScanSpeed)*_ScanDensity);
                float fine = 0.82+0.18*step(0,sin(input.positionWS.y*120-time*7));
                float ocean = 1.0-step(0.5,input.mask.y);
                float wire = step(1.5,input.mask.y);
                float alpha = lerp(0.65+0.35*scan,(0.07+rim*0.42)/0.58,ocean);
                alpha = saturate(lerp(alpha,0.85/0.58,wire)*fine*_Opacity);
                float pulse = 0.96+0.04*sin(time*2.1);
                float3 color = (_BaseColor.rgb+_EmissionColor.rgb*0.35)*_Brightness;
                float3 hologramColor = color*(0.85+rim*1.4+scan*0.3)*pulse;
                float beam = step(3.5,input.mask.y);
                float softEdge = pow(saturate(dot(normal,view)),1.6);
                float heightFade = 1.0-smoothstep(0.72,1.0,input.beamUV.y);
                float flow = 0.92+0.08*sin(input.beamUV.y*5.0-time*2.5);
                float beamAlpha = _BeamOpacity*(_Opacity/0.58)*softEdge*heightFade*flow;
                alpha = lerp(alpha,beamAlpha,beam);
                hologramColor = lerp(hologramColor,color*1.25,beam);
                return half4(lerp(color,hologramColor,input.mask.x),lerp(1.0,alpha,input.mask.x));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
