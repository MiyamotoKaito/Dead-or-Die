// 必殺技の画面いっぱいの演出。カメラの前に置いた板1枚に描く。1を超える明るさだけが Bloom でにじむ。
// _Mode 0=集中線 / 1=流れる線 / 2=カットイン / 3=剣からあふれる光 / 4=白黒の一瞬 / 5=白い光 / 6=立ちのぼる線 / 7=光の柱
Shader "DeadOrDie/Mock/Super"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        [NoScaleOffset] _Face ("カットインの絵", 2D) = "black" {}
        [NoScaleOffset] _Eyes ("目のアップの絵", 2D) = "black" {}
        [NoScaleOffset] _Snap ("一撃の瞬間の画面", 2D) = "black" {}
        _Mode ("Mode", Float) = 0
        _T ("始まってからのフレーム", Float) = 0
        _Len ("長さ（フレーム）", Float) = 60
        _Beat ("カットインの1拍目の長さ", Float) = 16
        _K ("強さ", Float) = 1
        _Aspect ("画面の縦横比", Float) = 1.7778
        _Dir ("向き", Float) = 1
        _P ("Params", Vector) = (0,0,0,0)
        _Q ("剣先とつば", Vector) = (0,0,0,0)
        _R ("あふれる光の補い", Vector) = (0,0,0,0)
        _Flash ("上から重ねる白", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Face); SAMPLER(sampler_Face);
            TEXTURE2D(_Eyes); SAMPLER(sampler_Eyes);
            TEXTURE2D(_Snap); SAMPLER(sampler_Snap);
            float _Mode, _T, _Len, _Beat, _K, _Aspect, _Dir, _Flash;
            float4 _P, _Q, _R;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            static const float3 White = float3(1.0, 0.93, 0.97);
            static const float3 Pink = float3(1.0, 0.34, 0.72);
            static const float3 Deep = float3(0.62, 0.08, 0.40);

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
            float Line(float d, float w) { return 1.0 - smoothstep(w * 0.5, w * 1.5, abs(d)); }
            float2 Turn(float2 p, float a) { float s, c; sincos(a, s, c); return float2(c * p.x + s * p.y, c * p.y - s * p.x); }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            // 周りから中心へ細い光が集まる。d=中心からの位置
            float3 Focus(float2 d)
            {
                float r = length(d), a = atan2(d.y, d.x);
                float3 c = 0.0;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float n = 64.0 + 41.0 * i;
                    float u = a / TWO_PI * n + i * 3.7;
                    float id = floor(u), h = Hash(id + i * 91.0), h2 = Hash(id * 1.7 + 5.0 + i);
                    float ph = frac(_T * lerp(0.030, 0.070, h2) + h);            // 0=外で生まれる 1=中心に着く
                    float head = lerp(2.6, 0.12, ph * ph), len = lerp(1.1, 0.22, ph);
                    float s = saturate((r - head) / len);
                    float on = step(head, r) * step(r, head + len) * step(0.5, h);
                    float w = (0.0022 + 0.0040 * h2) * n / (TWO_PI * max(r, 0.04)); // どこでも同じ太さに見せる
                    c += on * Line(frac(u) - 0.5, w) * pow(1.0 - s, 1.4) * smoothstep(0.0, 0.15, ph) * lerp(Pink * 1.1, White * 2.2, h2);
                }
                return c * _K;
            }

            // 進む向きと反対へ流れる線。真ん中はキャラが見えるように空けておく
            float3 Speed(float2 p)
            {
                float edge = smoothstep(0.12, 1.0, abs(p.y + 0.05));
                float3 c = float3(0.060, 0.006, 0.042) * (0.35 + edge);
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float rows = 26.0 + 21.0 * i, v = p.y * 0.5 + 0.5;
                    float id = floor(v * rows), h = Hash(id + 17.0 * i), h2 = Hash(id * 2.3 + 3.0 + i);
                    float u = frac(p.x * _Dir * lerp(0.10, 0.24, h2) + _T * lerp(0.05, 0.13, h) + h * 13.0);
                    float body = smoothstep(0.0, 0.05, u) * pow(saturate(1.0 - u), 2.5);
                    c += step(0.66, h) * Line(frac(v * rows) - 0.5, 0.05 + 0.13 * h2) * body * edge * lerp(Pink * 0.8, White * 1.7, h2 * h2);
                }
                return c * _K;
            }

            // 足元から立ちのぼる細い線。_P.x=中心 _P.y=床の高さ _P.z=広がり
            float3 Rise(float2 p)
            {
                float3 c = 0.0;
                float dx = (p.x - _P.x) / _P.z, near = exp(-dx * dx * 2.0);
                [unroll] for (int i = 0; i < 2; i++)
                {
                    float n = 15.0 + 11.0 * i, u = p.x * n + i * 5.3;
                    float id = floor(u), h = Hash(id + 31.0 * i), h2 = Hash(id * 3.1 + i);
                    float v = frac((p.y - _P.y) * lerp(0.30, 0.55, h2) - _T * lerp(0.022, 0.050, h) + h * 7.0);
                    float body = smoothstep(1.0, 0.96, v) * pow(v, 5.0);             // 上が頭、下へ尾を引く
                    c += step(0.35, h) * Line(frac(u) - 0.5 + 0.3 * (h2 - 0.5), 0.030 + 0.035 * h2) * body * lerp(Pink * 1.2, White * 2.2, h2);
                }
                return c * near * smoothstep(_P.y, _P.y + 0.1, p.y);
            }

            // 剣のまわりの光。_Q.xy=剣先 _Q.zw=つば
            float3 Blade(float2 p)
            {
                float2 a = p - _Q.xy, b = _Q.zw - _Q.xy;
                float d = length(a - b * saturate(dot(a, b) / max(dot(b, b), 0.0001)));
                float beat = 0.88 + 0.12 * sin(_T * 0.9);
                return (exp(-d / 0.022) * White * 1.5 + exp(-d / 0.11) * Pink * 0.75 + exp(-d / 0.40) * Deep * 0.35) * beat;
            }

            // 帯に沿って流れる線
            float3 Streaks(float2 q)
            {
                float3 c = 0.0;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float rows = 16.0 + 23.0 * i;
                    float id = floor(q.y * rows), k = Hash(id + 13.0 * i), k2 = Hash(id * 1.9 + 7.0 * i);
                    float u = frac(q.x * _Dir * lerp(0.12, 0.26, k2) + _T * lerp(0.030, 0.085, k) + k * 11.0);
                    float body = smoothstep(0.0, 0.04, u) * pow(saturate(1.0 - u), 1.6);
                    c += step(0.50, k) * Line(frac(q.y * rows) - 0.5, 0.12 + 0.30 * k2) * body * lerp(Pink * 0.55, White * 1.15, k2 * k2);
                }
                return c;
            }

            // 帯の中を流れる背景。q.x=帯に沿う向き q.y=帯を横切る向き
            float3 BandBack(float2 q, float h)
            {
                float across = q.y / max(h, 0.001);
                float3 c = lerp(float3(0.085, 0.010, 0.080), float3(0.70, 0.13, 0.42), smoothstep(-1.5, 1.6, q.x * _Dir + q.y * 0.6));
                c += float3(0.55, 0.12, 0.35) * exp(-dot(q - float2(0.05, 0.0), q - float2(0.05, 0.0)) * 1.6);
                return (c + Streaks(q)) * (1.0 - 0.45 * across * across);
            }

            // 帯の縁の光。over=角の手前には線を引かない
            float3 BandEdge(float2 q, float h, float over, float outer)
            {
                float dy = abs(q.y) - h;
                return step(0.004, h) * over * (exp(-abs(dy) / 0.006) * White * 2.6 + exp(-abs(dy) / 0.05) * Pink * 0.55 + Line(dy - 0.055, 0.006) * Pink * 1.2 * outer);
            }

            // 横に長い光の針
            float Needle(float2 e, float len, float w)
            {
                float s = saturate(1.0 - abs(e.x) / len);
                return exp(-pow(e.y / (w * s * s + 0.0012), 2.0)) * s;
            }

            // 1拍目。細い帯に目だけが映り、暗い顔の中で目に光が入る。帯は2拍目と逆に傾ける
            float4 Eyes(float2 p)
            {
                const float px = 2.0 / 1080.0;
                float open = 1.0 - pow(1.0 - saturate((_T + 1.0) / 6.0), 4.0);
                float h = 0.35 * open;
                float2 q = Turn(p, -0.19 * _Dir);
                q.y += 0.02;
                float inside = 1.0 - smoothstep(h - px, h + px, abs(q.y));
                float2 f = float2(q.x * _Dir - (pow(1.0 - saturate((_T + 1.0) / 8.0), 3.0) * 1.1 - 0.004 * _T), q.y);
                float2 uv = (Turn(f, 0.17) + float2(0.02, 0.02)) / (float2(2.0, 1.0) * (0.97 - 0.003 * _T)) * 0.5 + 0.5;
                float3 c = SAMPLE_TEXTURE2D(_Eyes, sampler_Eyes, uv).rgb;
                float lamp = smoothstep(0.45, 0.80, c.g) * smoothstep(0.02, 0.15, c.b - c.r);       // 目と宝石
                float fire = smoothstep(4.0, 6.0, _T), flare = fire * exp(-max(_T - 6.0, 0.0) * 0.22);
                c *= lerp(lerp(0.55, 1.9, fire), lerp(0.10, 1.15 + 1.1 * flare, fire), lamp);
                c += Streaks(q) * 0.03;
                float3 cyan = float3(0.45, 0.95, 1.0);
                float2 e1 = f - float2(-0.496, 0.008), e2 = f - float2(0.637, -0.123);
                float reach = lerp(0.3, 1.9, saturate((_T - 4.0) / 4.0));
                c += cyan * flare * (Needle(e1, reach, 0.018) * 3.0 + Needle(e2, reach * 0.7, 0.012) * 2.2 + exp(-dot(e1, e1) / 0.03) * 0.7 + exp(-dot(e2, e2) / 0.02) * 0.5);
                float3 col = c * inside + BandEdge(q, h, 1.0, 1.0) + exp(-abs(q.y) / 0.012) * White * 3.0 * saturate(1.0 - _T / 3.0) + Focus(p) * 0.45 * (1.0 - inside);
                return float4(col, max(inside, 0.985 * saturate((_T + 2.0) / 3.0)));                 // 帯の外は沈める
            }

            // 顔の横の位置。右から滑り込み、止まってもゆっくり動き、最後は左へ抜ける
            float FaceX(float t, float len)
            {
                return pow(1.0 - saturate((t - 1.0) / 9.0), 3.0) * 3.4 - 0.0022 * (t - 10.0) - 2.5 * pow(saturate((t - len + 7.0) / 7.0), 1.5);
            }

            // 2拍目。帯が大きく開いて顔が滑り込む。_P.xy=絵の中の目の位置（0〜1） _P.z=絵の縦横比
            float4 CutIn(float2 p)
            {
                if (_T < _Beat) return Eyes(p);
                const float px = 2.0 / 1080.0;
                float t = _T - _Beat, len = _Len - _Beat;
                float open = 1.0 - pow(1.0 - saturate((t + 1.0) / 7.0), 4.0);
                float shut = saturate((t - len + 7.0) / 7.0);
                shut = shut * shut * shut;
                float h = lerp(0.235, 0.60, open) * (1.0 + 0.14 * sin(saturate((t - 3.0) / 9.0) * PI)) * (1.0 - shut);
                p += float2(sin(t * 2.3), cos(t * 2.9)) * 0.016 * exp(-t * 0.28);     // 開いた勢いで揺れる
                float2 q = Turn(p, 0.17 * _Dir);
                q.y += 0.03;
                float inside = 1.0 - smoothstep(h - px, h + px, abs(q.y));
                float3 col = BandBack(q, h) * inside + Focus(p) * 0.45 * (1.0 - inside) * (1.0 - shut);
                float alpha = inside;

                // 顔。速く動く間は横へ流して写す（絵の端が真っすぐ切れて見えないように）
                float zoom = 1.28 + 0.0011 * t, row = Hash(floor(q.y * 540.0));
                float x0 = FaceX(t, len), x1 = FaceX(t - 1.0, len);
                x1 = lerp(x0, x1, smoothstep(0.01, 0.06, abs(x1 - x0)));
                float2 at = p - float2((x0 - 0.02) * _Dir, 0.345 + x0 * 0.17);
                at.x *= _Dir;                                                      // 左向きのときは絵を裏返す
                float4 face = 0.0;
                int n = abs(x1 - x0) > 0.004 ? 24 : 1;
                [loop] for (int i = 0; i < n; i++)
                {
                    float dx = (x1 - x0) * (i + row) / n;
                    float2 uv = (at - float2(dx, dx * 0.17)) / (float2(_P.z, 1.0) * zoom) * 0.5 + 0.5;
                    float4 s = SAMPLE_TEXTURE2D_LOD(_Face, sampler_Face, uv, 0) * step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
                    s.rgb *= s.a;                                                  // 透明な所の色は使わない
                    float horns = smoothstep(0.232, 0.246, uv.x) * step(uv.x, 0.77); // 角と頭だけは帯の上へはみ出す
                    float top = h + 0.9 * horns * open * (1.0 - shut);
                    face += s * (1.0 - smoothstep(top - px, top + px, q.y));
                }
                float cut = smoothstep(-h - px, -h + px, q.y) * step(0.001, h);
                face *= cut / n;
                float lit = 1.0 + 1.2 * exp(-max(t - 5.0, 0.0) * 0.30);            // 入ってきた瞬間だけ白く飛ぶ
                col = col * (1.0 - face.a) + face.rgb * lit;
                alpha = max(alpha, face.a);

                // 目の光。横に長い針が一瞬走り、そのあとも目が光り続ける
                float2 e = at - (_P.xy - 0.5) * 2.0 * float2(_P.z, 1.0) * zoom;
                float te = t - 11.0, burst = exp(-max(te, 0.0) * 0.10), reach = lerp(0.25, 1.5, saturate(te / 4.0));
                float needle = Needle(e, reach, 0.016 * burst) + Needle(e.yx, reach * 0.30, 0.010 * burst) * 0.8;
                float halo = exp(-dot(e, e) / 0.05) * 0.35 + exp(-dot(e, e) / 0.004) * 0.8;
                col += step(0.0, te) * (1.0 - shut) * cut * float3(0.45, 0.95, 1.0) * (needle * 2.6 * smoothstep(0.02, 0.35, burst) + halo * (0.45 + 1.6 * burst));

                col += BandEdge(q, h, 1.0 - face.a * step(0.0, q.y), 1.0 - shut);
                // 閉じるときは1本の光になる
                col += exp(-abs(q.y) / 0.010) * White * 3.0 * smoothstep(0.55, 0.95, shut) + exp(-abs(q.y) / 0.08) * Pink * smoothstep(0.4, 1.0, shut);
                float flash = saturate(1.0 - t / 4.0) * 0.85;                       // 開いた瞬間の白
                col = lerp(col, White * 1.6, flash);
                alpha = max(max(alpha, flash), 0.985 * (1.0 - shut));                // 帯の外は沈める
                return float4(col, alpha);
            }

            float Noise(float x)
            {
                float i = floor(x), f = frac(x);
                return lerp(Hash(i), Hash(i + 1.0), f * f * (3.0 - 2.0 * f));
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n = i.x + i.y * 57.0;
                return lerp(lerp(Hash(n), Hash(n + 1.0), f.x), lerp(Hash(n + 57.0), Hash(n + 58.0), f.x), f.y);
            }

            // 剣からあふれる光。つばを根元にして、剣の向きへ噴き出し続ける。長さはどれも世界の長さ。
            // _P.xy=つばの位置 _P.z=1ユニットの長さ _P.w=床の高さ
            // _Q.x=剣の向き _Q.y=先の方が剣から遅れる角度 _Q.z=太さ _Q.w=届いた長さ
            // _R.x=根元が剣から離れた長さ _R.y=振ったあとに残る扇の広さ _R.z=0で体の奥 1で体の手前 _R.w=巻き付く帯の強さ
            float3 Beam(float2 p)
            {
                float2 d = (p - _P.xy) / _P.z;
                d.x *= _Dir;
                float fy = (_P.w - _P.y) / _P.z;
                float3 c = _R.z < 0.5 ? exp(-abs(d.y - fy) / 0.07) * exp(-d.x * d.x / 7.0) * White * 0.9 * saturate(_Q.z) : 0.0; // 足元の照り返し
                float depth = fy - d.y;                                             // 床から下の深さ
                d.y = max(d.y, fy);                                                 // 床の明るさは、床の線の上での光の近さで決める
                float r = length(d);
                float2 q = Turn(d, _Q.x + _Q.y * smoothstep(1.0, 7.0, r));         // q.x=光に沿う向き q.y=横切る向き
                float side = step(0.0, q.y), x = max(q.x, _R.x), y = length(float2(q.y, q.x - x)); // 根元は丸く閉じる

                // 太さ。つばから先へ開き、縁は炎のようにちぎれながら流れる
                float open = lerp(min(1.0, 0.60 / _Q.z), 1.0, smoothstep(0.0, 3.0 + 0.8 * _Q.z, x));
                float n = Noise(x * 0.50 - _T * 0.40 + side * 17.0) + 0.60 * Noise(x * 1.30 - _T * 0.95 + side * 31.0) + 0.35 * Noise(x * 3.20 - _T * 2.00 + side * 47.0);
                n = lerp(0.85, n, smoothstep(0.0, 1.5, x - _R.x));                 // 根元は上下で同じ太さにそろえる
                float head = saturate((_Q.w - x - 1.2 * n) / 2.5), away = saturate(_R.x * 2.0), root = lerp(1.0, saturate((x - _R.x) / 6.0), away);
                float w0 = _Q.z * open * sqrt(head) * sqrt(root), w = max(w0 * 0.88 + (n - 0.85) * 0.40 * min(w0, 1.3), 0.0005);
                float live = smoothstep(0.01, 0.08, w0), v = y / w, e = max(y - w, 0.0);

                // 床には、ぼんやりした照り返しだけを落とす。床の絵は奥の板より手前にあるので、手前の板に描く
                if (depth > 0.0) return _R.z * _K * exp(-e / 1.1) * saturate(head * 3.0) * lerp(1.0, smoothstep(0.0, 7.0, q.x - _R.x), away) * (exp(-depth / 0.22) * Pink * 0.45 + exp(-depth / 0.95) * Deep * 0.85);

                if (_R.z < 0.5)
                {
                    float body = live * (1.0 - smoothstep(0.96, 1.0 + 0.02 / w, v));
                    // 中の濃淡。芯は白く、縁へ行くほど桜色。濃い所と薄い所が流れていく
                    float flow = 0.6 * Noise2(float2(q.x * 0.30 - _T * 0.34, q.y / w * 2.4)) + 0.4 * Noise2(float2(q.x * 0.80 - _T * 0.70, q.y / w * 6.0 + 9.0));
                    float heat = flow * 1.05 + 0.34 * (1.0 - v * v) - 0.20;
                    c += body * lerp(Pink * 0.80, float3(0.96, 0.78, 0.89), smoothstep(0.24, 0.92, heat));
                    // 中を走る筋。白い筋と桜色の筋が、ちがう速さで流れる
                    [unroll] for (int i = 0; i < 3; i++)
                    {
                        float rows = 9.0 + 8.0 * i, s = (q.y / w * 0.5 + 0.5) * rows;
                        float id = floor(s), k = Hash(id + 13.0 * i), k2 = Hash(id * 1.9 + 7.0 * i);
                        float u = frac(q.x * lerp(0.05, 0.12, k2) - _T * lerp(0.045, 0.110, k) + k * 11.0);
                        float hit = Line(frac(s) - 0.5, 0.12 + 0.28 * k2) * smoothstep(1.0, 0.94, u) * pow(u, 1.6) * body;
                        c = lerp(c, Pink * 0.88, step(k, 0.52) * hit * 0.88);
                        c += step(0.62, k) * hit * White * 0.9;
                    }
                    c += live * exp(-abs(y - w) / 0.035) * White * 1.4;
                    c += (exp(-e / 0.20) * Pink * 0.70 + exp(-e / 1.30) * Deep * 0.75) * live * saturate(head * 3.0) * lerp(1.0, smoothstep(0.0, 7.0, q.x - _R.x), away);
                    // 縁から飛び散って、流れに運ばれる光
                    [unroll] for (int m = 0; m < 2; m++)
                    {
                        float s = q.y * (2.6 + 1.9 * m), id = floor(s), k = Hash(id * 1.3 + 29.0 * m), k2 = Hash(id * 2.7 + 5.0 + m);
                        float u = frac(q.x * lerp(0.09, 0.16, k2) - _T * lerp(0.07, 0.13, k) + k * 7.0);
                        c += step(0.35, k) * Line(frac(s) - 0.5 + 0.5 * (k2 - 0.5), 0.045 + 0.05 * k2) * smoothstep(1.0, 0.98, u) * smoothstep(0.84, 0.98, u) * step(w, y) * exp(-e / 0.9) * live * smoothstep(0.3, 2.0, q.x - _R.x) * lerp(Pink * 1.6, White * 2.2, k2);
                    }
                    // 振ったあとに残る扇。通り過ぎた所ほど薄い
                    if (_R.y > 0.001)
                    {
                        float over = atan2(q.y, q.x), s = r * 2.6, id = floor(s), k = Hash(id * 1.7 + 3.0);
                        float gone = over < 0.0 ? 0.0 : exp(-over / (_R.y * lerp(0.45, 1.25, k))) * smoothstep(2.3, 1.2, over);
                        c += gone * smoothstep(1.2, 4.5, r) * (Deep * 0.75 + Pink * 0.55 * k + step(0.45, k) * Line(frac(s) - 0.5, 0.05 + 0.20 * k * k) * White * 1.5);
                    }
                }
                else                                                                // 剣と敵の上にもうっすら光をかぶせる。剣そのものはもっと光らせる
                {
                    c += live * exp(-y / (0.10 + 0.55 * w)) * float3(1.0, 0.72, 0.88) * 0.15;
                    c += live * exp(-q.y * q.y / 0.05) * smoothstep(0.0, 0.5, q.x) * smoothstep(2.6, 1.2, q.x) * White * 0.16;
                }

                // 光に巻き付く帯。奥を通る所は体の奥、手前を通る所は体の手前に描く
                [unroll] for (int j = 0; j < 4; j++)
                {
                    float a = x * (0.80 + 0.17 * j) - _T * (0.42 + 0.06 * j) + j * 1.9, wide = _Q.z * open * (1.04 + 0.07 * j);
                    float front = smoothstep(-0.25, 0.25, cos(a) * (_R.z < 0.5 ? -1.0 : 1.0)), gap = abs(q.y - wide * sin(a));
                    c += _R.w * live * front * smoothstep(0.8, 2.6, q.x) * (exp(-gap / (0.018 + 0.006 * j)) * White * 1.6 + exp(-gap / 0.12) * Pink * 0.45);
                }
                return c * _K;
            }

            // 一撃の瞬間を白と黒だけにする。_P.x=1 で白い背景 0 で黒い背景
            float4 TwoTone(float2 p, float2 uv)
            {
                float3 s = SAMPLE_TEXTURE2D(_Snap, sampler_Snap, uv).rgb;
                float l = dot(s, float3(0.30, 0.55, 0.15));
                float ink = smoothstep(0.10, 0.16, l);
                float slash = smoothstep(0.55, 0.85, l);
                float3 a = lerp(float3(1.35, 1.25, 1.30), float3(0.03, 0.0, 0.03), ink);       // 白い背景に黒い影
                a = lerp(a, Pink * 1.2, slash);
                float3 b = lerp(float3(0.02, 0.0, 0.02), float3(1.2, 1.1, 1.15), ink);
                b = lerp(b, White * 2.4, slash);
                return float4(lerp(b, a, _P.x), 1.0);
            }

            // 爆発のあと、床から光の柱が中心から外へ順に立つ。_P.xy=中心の床の位置 _P.z=1ユニットの長さ
            float3 Pillars(float2 p)
            {
                float x = (p.x - _P.x) / _P.z, y = (p.y - _P.y) / _P.z;            // 世界の長さに直す
                float3 c = 0.0;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float gap = 1.45 + 0.85 * i, u = x / gap + 0.37 * i;
                    float id = floor(u), h = Hash(id * 1.3 + 5.0 + 17.0 * i), h2 = Hash(id * 2.9 + 3.0 + i);
                    float mid = (id + 0.5 + (h - 0.5) * 0.5 - 0.37 * i) * gap;
                    float t = _T - abs(mid) * 1.25 - 3.0 * i;                      // 遠いほど遅れて立つ
                    float on = step(0.0, t), live = exp(-max(t, 0.0) * 0.10);
                    float w = 0.012 + (0.05 + 0.34 * h2 * h2 * h2) * live * saturate((t + 1.0) / 3.0);
                    float tall = lerp(4.5, 10.0, h) * (1.0 - exp(-(max(t, 0.0) + 1.0) * 0.45));
                    float d = abs(x - mid), up = saturate(1.0 - y / tall);
                    float core = 1.0 - smoothstep(w * 0.55 * up, w * up + 0.012, d);
                    c += on * (sqrt(up) * core * White * 2.4 + up * up * exp(-d / (w * 1.6 + 0.02)) * Pink * 0.75) * smoothstep(0.03, 0.30, live);
                }
                float wide = 1.0 + _T * 0.55;
                c += exp(-abs(y) / 0.10) * exp(-x * x / (wide * wide)) * White * 2.2 * exp(-_T * 0.07);   // 床を走る光
                c += exp(-y / 2.6) * exp(-x * x / (wide * wide * 1.4)) * Deep * 0.8 * exp(-_T * 0.06);     // 照り返し
                return c * _K * step(0.0, y);
            }

            // 画面を覆う光。白から桜色へ変わりながら消える
            float3 Fade(float k) { return lerp(Pink * 0.75, White * 1.8, k) * k; }

            float4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0 * float2(_Aspect, 1.0);
                if (_Mode < 0.5) return float4(max(Focus(p - _P.xy), 0.0), 0.0);
                if (_Mode < 1.5) return float4(max(Speed(p), 0.0), 0.0);
                if (_Mode < 2.5) return CutIn(p);
                if (_Mode < 3.5) return float4(max(Beam(p), 0.0) * (1.0 - _Flash) + Fade(_Flash), _Flash);
                if (_Mode < 4.5) return TwoTone(p, i.uv);
                if (_Mode < 5.5) return float4(Fade(_K), _K);
                if (_Mode > 6.5) return float4(max(Pillars(p), 0.0), 0.0);
                return float4(max((Rise(p) + Blade(p) * _K) * _K + Focus(p - (_Q.xy + _Q.zw) * 0.5) * _R.x, 0.0), 0.0);   // _R.x=集まる光の強さ
            }
            ENDHLSL
        }
    }
}
