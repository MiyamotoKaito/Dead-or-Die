// 斬撃とヒットの光。形はすべて計算で描き、加算で重ねる。1を超える明るさだけが Bloom でにじむ。
// _Mode 0=三日月の斬撃 / 1=ヒットの光の針と、とげの輪
Shader "DeadOrDie/Mock/SlashFx"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Mode ("Mode", Float) = 0
        _F ("Frame", Float) = 0
        _Life ("Life", Float) = 14
        _P ("Params", Vector) = (0,0,0,0)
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

            float _Mode, _F, _Life;
            float4 _P;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            // 桜色の大剣の色
            static const float3 White = float3(1.0, 0.93, 0.97), Pink = float3(1.0, 0.34, 0.72), Deep = float3(0.62, 0.08, 0.40);

            float Line(float d, float w) { return 1.0 - smoothstep(w * 0.5, w * 1.5, abs(d)); }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            // レースの縁飾り。u=横の並び、v=0(内)〜1(外)
            float Lace(float u, float v)
            {
                float2 c = float2(frac(u) - 0.5, v);
                float scallop = Line(length(c * float2(1.0, 0.8)) - 0.46, 0.035);
                float inner = Line(length(c * float2(1.0, 0.8)) - 0.32, 0.02);
                float hole = Line(length(float2(c.x, (v - 0.62) * 0.8)) - 0.07, 0.025);
                float thread = Line(frac(u * 2.0) - 0.5, 0.05) * step(0.6, v) * 0.6;
                return saturate(scallop + inner * 0.7 + hole + thread);
            }

            // _P = 始まりの角度, 終わりの角度（ラジアン）, 太さ, 紋様の細かさ
            float3 Arc(float2 p)
            {
                float r = length(p), span = abs(_P.y - _P.x), dir = sign(_P.y - _P.x);
                float d = dir * (atan2(p.y, p.x) - _P.x);
                d -= TWO_PI * floor(d / TWO_PI);
                float k = d / span;
                float inside = step(k, 1.0);
                float t = saturate(_F / _Life);
                float full = step(6.0, span);                                   // 一周する斬撃は端を尖らせない
                float w = _P.z * lerp(pow(saturate(sin(PI * pow(saturate(k), 1.5))), 0.8), 0.75, full);
                w = max(w, 0.001);
                float q = (r - (1.0 - w)) / w;                                  // 0=内側の縁 1=外側の縁
                float body = inside * smoothstep(0.0, 0.06, q) * (1.0 - smoothstep(0.99, 1.01, q));
                float ends = lerp(smoothstep(0.0, 0.10, k) * (1.0 - smoothstep(0.96, 1.0, k)),
                    lerp(1.0, 1.0 - smoothstep(0.80, 1.0, k), smoothstep(2.0, 6.0, _F)), full);

                float sketch = 1.0 - step(2.0, _F);                             // 最初の2Fは薄い下描き
                float flash = (1.0 - sketch) * (1.0 - smoothstep(3.0, 7.0, _F)); // 全体が一気に白く光る
                float fade = 1.0 - smoothstep(0.45, 1.0, t);
                float wipe = smoothstep(t * 1.5 - 0.75, t * 1.5 - 0.45, k + 0.02); // 振り始めの側から消える

                float edge = smoothstep(lerp(0.70, 0.95, t), 1.0, q);           // 外側の太い白。だんだん細くなる
                float halo = inside * exp(-abs(r - 1.0) / 0.035) * (1.0 - smoothstep(1.04, 1.13, r)) * ends;
                float lace = Lace(k * span * _P.w, saturate(q * 1.15));

                float3 c = body * edge * lerp(White * 2.6, Pink * 1.5, smoothstep(0.25, 0.8, t));
                c += body * (White * 1.3 * flash * smoothstep(0.1, 0.9, q) + Pink * 0.20 * smoothstep(0.0, 0.8, q));
                c += body * lace * lerp(Pink * 0.9, Deep * 1.6, t) * (1.0 - flash * 0.7);
                c += halo * Pink * lerp(1.1, 0.3, t);
                return lerp(c * fade * wipe * ends, (body * edge * 0.35 + halo * 0.2) * Pink * ends, sketch);
            }

            // _P.x = 輪の大きさ, _P.y = 針の太さ
            float3 Spark(float2 p)
            {
                float t = saturate(_F / _Life);
                float thin = smoothstep(4.0, 12.0, _F);
                float len = lerp(0.55, 1.0, saturate(_F / 3.0));
                float sx = saturate(1.0 - abs(p.x) / len), sy = saturate(1.0 - abs(p.y) / (len * 0.34));
                float wx = _P.y * lerp(1.0, 0.10, thin) * sx * sx + 0.0015;
                float wy = _P.y * lerp(0.8, 0.0, thin) * sy * sy + 0.0005;
                float needle = exp(-pow(p.y / wx, 2.0)) * smoothstep(0.0, 0.15, sx);
                float cross = exp(-pow(p.x / wy, 2.0)) * smoothstep(0.0, 0.2, sy) * (1.0 - thin);
                float core = exp(-dot(p, p) / 0.004) * (1.0 - smoothstep(3.0, 7.0, _F));

                float g = saturate((_F - 4.0) / (_Life - 4.0));
                float r = length(p), a = atan2(p.y, p.x) + 0.4;
                float R = _P.x * (0.35 + 0.65 * (1.0 - pow(1.0 - g, 3.0)));
                float s = PI / 6.0;
                float tooth = 1.0 - abs(a / s - round(a / s)) * 2.0;             // 12本のとげ
                float big = step(abs(frac(round(a / s) * 0.5)), 0.1);            // 1本おきに長く
                float Ro = R * (1.0 + lerp(0.16, 0.42, big) * pow(saturate(tooth), 3.0));
                float ring = step(4.0, _F) * (Line(r - Ro, 0.010) + Line(r - R * 0.82, 0.006) * 0.7
                    + step(R, r) * step(r, Ro) * 0.30);

                float fade = 1.0 - smoothstep(0.55, 1.0, t);
                float3 c = (needle * 2.8 + cross * 2.0 + core * 2.5) * lerp(White, Pink, thin);
                c += ring * lerp(White * 1.8, Deep * 1.6, smoothstep(0.1, 0.8, g));
                return c * fade;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float3 c;
                if (_Mode < 0.5) c = Arc(p * 1.15);
                else c = Spark(p);
                return half4(max(c, 0.0), 0);
            }
            ENDHLSL
        }
    }
}
