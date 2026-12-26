// 「中」4段用の氷の演出。形はすべて計算で描き、加算で重ねる。1を超える明るさだけが Bloom でにじむ。
// _Mode 0=三日月の斬撃 / 1=締めの氷の輪 / 2=ヒットの光の針と雪の輪 / 3=敵にかぶせるノイズ
Shader "DeadOrDie/Mock/IceFx"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Mode ("Mode", Float) = 0
        _F ("Frame", Float) = 0
        _Life ("Life", Float) = 14
        _P ("Params", Vector) = (0,0,0,0)
        _Sakura ("Sakura (0=ice 1=pink)", Float) = 0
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

            float _Mode, _F, _Life, _Sakura;
            float4 _P;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            // 氷の青と、桜色の大剣用の色
            #define White lerp(float3(0.92, 0.98, 1.0), float3(1.0, 0.93, 0.97), _Sakura)
            #define Ice lerp(float3(0.30, 0.72, 1.0), float3(1.0, 0.34, 0.72), _Sakura)
            #define Deep lerp(float3(0.06, 0.22, 0.75), float3(0.62, 0.08, 0.40), _Sakura)

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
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

            // 雪の結晶の枝（6方向）
            float Snow(float2 p)
            {
                float a = atan2(p.y, p.x), r = length(p);
                float s = PI / 3.0;
                a = abs(a - s * round(a / s));
                float2 q = r * float2(cos(a), sin(a));
                float l = Line(q.y, 0.012) * step(q.x, 0.9);
                [unroll] for (int i = 1; i <= 3; i++)
                {
                    float x0 = 0.22 * i;
                    float along = q.x - x0;
                    l += Line(q.y - along * 1.2, 0.018) * step(0.0, along) * step(along, 0.13);
                }
                return saturate(l);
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

                float3 c = body * edge * lerp(White * 2.6, Ice * 1.5, smoothstep(0.25, 0.8, t));
                c += body * (White * 1.3 * flash * smoothstep(0.1, 0.9, q) + Ice * 0.20 * smoothstep(0.0, 0.8, q));
                c += body * lace * lerp(Ice * 0.9, Deep * 1.6, t) * (1.0 - flash * 0.7);
                c += halo * Ice * lerp(1.1, 0.3, t);
                return lerp(c * fade * wipe * ends, (body * edge * 0.35 + halo * 0.2) * Ice * ends, sketch);
            }

            // _P.x = 弾けるフレーム
            float3 Ring(float2 p)
            {
                float r = length(p), a = atan2(p.y, p.x);
                float grow = 1.0 - pow(1.0 - saturate(_F / 4.0), 3.0);
                float R = 0.86 * lerp(0.35, 1.0, grow);
                float cool = smoothstep(3.0, 11.0, _F);
                float charge = smoothstep(_P.x - 5.0, _P.x, _F) * step(_F, _P.x);  // 弾ける直前にもう一度光る
                float after = smoothstep(_P.x, _Life, _F);
                float R2 = R + after * 0.12;
                float ring = Line(r - R2, lerp(0.028, 0.010, cool) * (1.0 - after * 0.6));
                float halo = exp(-abs(r - R2) / 0.05) * 0.5 * (1.0 - smoothstep(0.90, 0.99, r));
                float inDisc = 1.0 - smoothstep(R - 0.02, R, r);
                float reveal = inDisc * smoothstep(3.0, 9.0, _F) * step(r, R * saturate((_F - 2.0) / 7.0) + 0.02);
                float lace = Lace(a / TWO_PI * 24.0, saturate((r - 0.62) / 0.24)) * step(0.62, r);
                float mid = Line(r - 0.60, 0.010) + Line(r - 0.30, 0.008);
                float pat = saturate(Snow(p / 0.62) + lace + mid) * reveal;
                float flick = 0.85 + 0.15 * step(0.3, Hash(floor(_F * 0.5) + 3.0));
                float3 c = ring * lerp(White * 2.2, Ice * 1.6, cool);
                c += halo * Ice * lerp(1.2, 0.5, cool);
                c += pat * (lerp(Ice * 0.85, White * 2.4, charge)) * flick;
                c += inDisc * Deep * (0.14 + 0.5 * charge) * smoothstep(1.0, 5.0, _F);
                return c * (1.0 - after);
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
                float tooth = 1.0 - abs(a / s - round(a / s)) * 2.0;             // 12本の氷のとげ
                float big = step(abs(frac(round(a / s) * 0.5)), 0.1);            // 1本おきに長く
                float Ro = R * (1.0 + lerp(0.16, 0.42, big) * pow(saturate(tooth), 3.0));
                float ring = step(4.0, _F) * (Line(r - Ro, 0.010) + Line(r - R * 0.82, 0.006) * 0.7
                    + step(R, r) * step(r, Ro) * 0.30);

                float fade = 1.0 - smoothstep(0.55, 1.0, t);
                float3 c = (needle * 2.8 + cross * 2.0 + core * 2.5) * lerp(White, Ice, thin);
                c += ring * lerp(White * 1.8, Deep * 1.6, smoothstep(0.1, 0.8, g));
                return c * fade;
            }

            float3 Glitch(float2 uv)
            {
                float tick = floor(_F / 2.0);
                float row = floor(uv.y * 18.0);
                float h = Hash(row * 3.7 + tick * 1.31);
                float shift = h > 0.72 ? (Hash(row + tick * 5.1) - 0.5) * 0.5 : 0.0;
                float x = (uv.x - 0.5) * 1.6 + shift;                            // 絵の外へはみ出す分の余白
                float box = step(abs(x), 0.5);
                float scan = 0.35 + 0.65 * step(0.5, frac(uv.y * 26.0 - _F * 0.12));
                float edge = Line(abs(x) - 0.47, 0.03);
                float bright = h > 0.9 ? 1.6 : 0.55;
                float fade = 1.0 - smoothstep(0.5, 1.0, _F / _Life);
                return box * (Ice * scan * bright + White * edge * 0.9) * fade;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float3 c;
                if (_Mode < 0.5) c = Arc(p * 1.15);
                else if (_Mode < 1.5) c = Ring(p);
                else if (_Mode < 2.5) c = Spark(p);
                else c = Glitch(i.uv);
                return half4(max(c, 0.0), 0);
            }
            ENDHLSL
        }
    }
}
