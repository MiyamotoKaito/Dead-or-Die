// 氷のホログラム。R=芯と縁の白い光、A=青い発光。
// 赤と青を少しずらして色ずれを出し、走査線と、ときどき行ごとに横へずれるノイズを足して、加算で重ねる。
Shader "DeadOrDie/Mock/HoloIce"
{
    Properties
    {
        [PerRendererData] _MainTex ("Shape", 2D) = "white" {}
        _Split ("Color Split", Float) = 0.012
        _Glitch ("Glitch", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _Split, _Glitch;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float2 world : TEXCOORD1; };

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                o.color = v.color;
                o.world = w.xy;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                // 行ごとのずれ（時間でランダムに入れ替わる）
                float row = floor(i.world.y * 9.0);
                float tick = floor(_Time.y * 24.0);
                float r = Hash(row * 7.1 + tick);
                uv.x += (r > 0.9 ? (Hash(row + tick * 3.3) - 0.5) * 0.08 : 0.0) * _Glitch;

                float2 off = float2(_Split, _Split * 0.6);
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half aR = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + off).a;
                half aB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - off).a;

                half3 tint = i.color.rgb;
                half3 glow = tint * c.a * 0.9;
                // 縁だけに赤と青の色ずれ
                glow.r += saturate(aR - c.a) * 0.9;
                glow.b += saturate(aB - c.a) * 1.1;
                glow.g += saturate(aB - c.a) * 0.25;
                half3 core = c.r.xxx * half3(0.9, 0.97, 1.0) * 1.6;
                half scan = 0.82 + 0.18 * sin(i.world.y * 140.0 + _Time.y * 30.0);
                half3 col = (glow + core) * scan;
                return half4(col * i.color.a, 0);
            }
            ENDHLSL
        }
    }
}
