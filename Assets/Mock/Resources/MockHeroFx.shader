// 必殺技の間、主人公にもかける効果。主人公と同じ絵を同じ所に重ねて描く。
// _Mode 0=光を浴びる / 1=黒い影絵（白い背景の上） / 2=白い影絵（黒い背景の上）
Shader "DeadOrDie/Mock/HeroFx"
{
    Properties
    {
        [PerRendererData] _MainTex ("主人公の絵", 2D) = "black" {}
        _Mode ("Mode", Float) = 0
        _K ("強さ", Float) = 1
        _Size ("絵の大きさと足元", Vector) = (1,1,0.5,0)
        _Light ("光の根元と向き", Vector) = (0,0,1,0)
        _Range ("光の届く長さ", Float) = 1.5
        _Snap ("一撃の瞬間の画面", 2D) = "black" {}
        _Behind ("後ろの明暗を見て輪郭を引く", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Snap); SAMPLER(sampler_Snap);
            float _Mode, _K, _Range, _Behind;
            float4 _Size, _Light;   // _Size.xy=絵の大きさ（ユニット） _Size.zw=足元の位置（0〜1）。_Light は足元からの位置（ユニット）。絵は右向き

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 screen : TEXCOORD1; };

            static const float3 White = float3(1.0, 0.93, 0.97);
            static const float3 Pink = float3(1.0, 0.34, 0.72);
            static const float3 Black = float3(0.03, 0.0, 0.03);

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.screen = TransformWorldToView(TransformObjectToWorld(v.positionOS.xyz)).xy / unity_OrthoParams.xy * 0.5 + 0.5;
                o.uv = v.uv;
                return o;
            }

            float Alpha(float2 uv)
            {
                float2 inside = step(0.0, uv) * step(uv, 1.0);
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 1.0).a * inside.x * inside.y;
            }

            float Tone(float3 c) { return sqrt(dot(c, float3(0.30, 0.55, 0.15))); }     // 目で見た明るさ

            float Dark(float2 uv)
            {
                float4 s = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 2.0);
                return Tone(s.rgb) * s.a;                                               // 絵の外は暗いとみなす（輪郭を欠けさせない）
            }

            // 影絵。まわりより暗い細い線だけを残し、あとは1色で塗りつぶす。behind=後ろが光で抜けている所
            float4 Ink(float2 uv, float2 dx, float2 dy, float behind)
            {
                float4 s = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dx, dy);
                float l = Tone(s.rgb), around = 0.2 * Dark(uv), hole = 1.0;
                [unroll] for (int i = 0; i < 8; i++)
                {
                    float2 o; sincos(i * 0.7853982, o.y, o.x);
                    around += 0.1 * Dark(uv + o * 0.034 / _Size.xy);
                    hole = min(hole, Alpha(uv + o * 0.026 / _Size.xy));
                }
                float ink = smoothstep(0.08, 0.16, around - l * s.a);
                float eye = smoothstep(0.10, 0.25, s.b - s.r) * smoothstep(0.25, 0.45, s.g);
                float3 dark = lerp(Black, White * 1.25, ink);
                dark = lerp(dark, float3(0.35, 1.7, 2.1), eye);                         // 目だけは光る
                float rim = 1.0 - hole;                                                 // 体の輪郭のすぐ内側
                if (_Mode < 1.5) return float4(lerp(dark, White * 1.25, rim * behind), 1.0) * s.a;   // 黒い光に重なる所は、輪郭を白く抜く

                // 黒い背景では白黒を裏返す。光から離れた所は黒い影になり、輪郭だけが白く残る
                float2 pos = (uv - _Size.zw) * _Size.xy - _Light.xy;
                float lit = smoothstep(-0.04, 0.04, l - lerp(0.96, 0.30, smoothstep(-2.7, -0.5, pos.x)));
                float3 bright = lerp(Black, White * 1.25, max(lit * (1.0 - ink) * (1.0 - rim * behind), rim * (1.0 - lit) * (1.0 - behind)));
                return float4(lerp(bright, dark, step(0.0, dot(pos, _Light.zw))), 1.0) * s.a;    // つばから先の剣は白い光の中にあるので、黒いまま見せる
            }

            // 光を浴びた体。光の来る側の縁が白く光り、光から離れた所は影に沈む
            float4 Bathe(float2 uv)
            {
                float4 s = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float2 pos = (uv - _Size.zw) * _Size.xy, to = _Light.xy + _Light.zw * 0.7 - pos;
                float2 dir = to / max(length(to), 0.001);
                float near = exp(-length(_Light.xy - pos) / _Range);
                float thin = 0.0, soft = 0.0;                                           // 縁の細い光と、その内側のやわらかい光
                [unroll] for (int i = 1; i <= 5; i++)
                {
                    thin += 0.2 * (1.0 - Alpha(uv + dir * 0.013 * i / _Size.xy));
                    soft += 0.2 * (1.0 - Alpha(uv + dir * 0.045 * i / _Size.xy));
                }
                float shade = 0.66 * (1.0 - near) * _K;
                float3 c = shade * float3(0.090, 0.008, 0.062);
                c += _K * (smoothstep(0.15, 0.9, thin) * (0.62 + 0.90 * near) * White + soft * (0.16 + 0.60 * near) * Pink);
                c += _K * near * near * Tone(s.rgb) * float3(0.42, 0.24, 0.35);        // 手元の近くは、装甲そのものが照り返す
                return float4(c, shade) * s.a;
            }

            float4 frag(Varyings i) : SV_Target
            {
                if (_Mode < 0.5) return Bathe(i.uv);
                float behind = _Behind * smoothstep(0.10, 0.16, dot(SAMPLE_TEXTURE2D(_Snap, sampler_Snap, i.screen).rgb, float3(0.30, 0.55, 0.15)));  // MockSuper の白黒と同じ境目
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                const float2 at[4] = { float2(-0.125, -0.375), float2(0.375, -0.125), float2(0.125, 0.375), float2(-0.375, 0.125) };
                float4 c = 0.0;
                [unroll] for (int n = 0; n < 4; n++) c += 0.25 * Ink(i.uv + dx * at[n].x + dy * at[n].y, dx * 0.7, dy * 0.7, behind);   // 線がぎざぎざにならないように、1画素を4か所で見る
                return c * _K;
            }
            ENDHLSL
        }
    }
}
