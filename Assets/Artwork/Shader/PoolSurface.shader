Shader "Banana/Pool Surface"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Surface { float4 clip : SV_POSITION; float3 world : TEXCOORD0; };
            Surface Vert(float4 position : POSITION)
            {
                Surface o;
                o.world = TransformObjectToWorld(position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Surface i) : SV_Target
            {
                float2 p = i.world.xz;
                float t = _Time.y;
                float2 waves = sin(p * float2(1.35, 1.8) + t * float2(1.15, -1.32)
                    + 0.75 * cos(p.yx * 1.13 - t));
                waves += 0.4 * sin(p.yx * 3.24 + waves + t * 1.8);
                float3 n = normalize(float3(0.105 * waves.x, 1, 0.105 * waves.y));
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float rim = pow(saturate(1 - abs(dot(n, view))), 3);
                float shine = pow(saturate(dot(reflect(-view, n), normalize(float3(0.3,0.9,0.1)))), 65);
                half3 tint = lerp(half3(0.012,0.31,0.48), half3(0.27,0.74,0.88), rim);
                return half4(tint + 0.028 * (waves.x + waves.y) + 0.45 * shine, 0.58 + 0.32 * rim);
            }
            ENDHLSL
        }
    }
}
