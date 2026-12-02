// Antjam "boyalı / cartoony" görüntü filtresi (el boyaması guaj/oyun kitabı havası):
//  1) Kuwahara: renkleri küçük fırça lekelerine düzleştirir, kenarları korur (hafif titrek fırça kenarı).
//  2) Ton: yumuşak kademeli ışık (posterize), gölgeler soğuk renge kayar, doygunluk artar.
//  3) Kontur: derinlik kenarlarında siyah değil, pikselin kendi renginin koyusu (çizgi film çizgisi).
//  4) Hava perspektifi: uzak yerler açık maviye solar. 5) Kâğıt/tuval dokusu.
// PainterlyPostFX.cs kullanır. Resources altında: build'e her zaman dahil.
Shader "Hidden/Antjam/PainterlyPostFX"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile __ KUWA_SMALL
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float _Radius, _Wobble;
            float _Levels, _Posterize, _Saturation;
            fixed4 _ShadowTint, _HighlightTint;
            float _OutlineStrength, _OutlineThreshold, _OutlineWidth;
            fixed4 _HazeColor;
            float _HazeStart, _HazeDensity, _HazeMax;
            float _Paper, _Amount;
            float _Exposure, _Contrast, _Soften;
            fixed4 _Tint;

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }

            // 4 çeyrek Kuwahara: en düşük varyanslı çeyreğin ortalaması (fırça lekesi)
            fixed3 Kuwahara(float2 uv, float2 px, int r)
            {
                float3 m[4] = { float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0) };
                float3 s[4] = { float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0) };
                #ifdef KUWA_SMALL
                const int R = 2;   // küçük fırça: 36 örnek (optimizasyon)
                #else
                const int R = 3;   // 64 örnek
                #endif
                [unroll] for (int y = -R; y <= 0; y++)
                [unroll] for (int x = -R; x <= 0; x++)
                {
                    float3 c0 = tex2Dlod(_MainTex, float4(uv + float2(x, y) * px, 0, 0)).rgb;
                    float3 c1 = tex2Dlod(_MainTex, float4(uv + float2(-x, y) * px, 0, 0)).rgb;
                    float3 c2 = tex2Dlod(_MainTex, float4(uv + float2(x, -y) * px, 0, 0)).rgb;
                    float3 c3 = tex2Dlod(_MainTex, float4(uv + float2(-x, -y) * px, 0, 0)).rgb;
                    m[0] += c0; s[0] += c0 * c0;
                    m[1] += c1; s[1] += c1 * c1;
                    m[2] += c2; s[2] += c2 * c2;
                    m[3] += c3; s[3] += c3 * c3;
                }
                const float n = (R + 1) * (R + 1);
                float best = 1e9; float3 col = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float3 mean = m[k] / n;
                    float3 var3 = abs(s[k] / n - mean * mean);
                    float v = var3.r + var3.g + var3.b;
                    if (v < best) { best = v; col = mean; }
                }
                return col;
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                fixed4 src = tex2D(_MainTex, uv);
                float2 texel = _MainTex_TexelSize.xy;

                // Fırça: örnekleme hafif titrek (el çizimi kenar), leke boyu ekran çözünürlüğüne göre
                float2 wob = (float2(vnoise(uv * 90.0), vnoise(uv * 90.0 + 17.3)) - 0.5) * _Wobble;
                float2 px = texel * _Radius;
                fixed3 col = Kuwahara(uv + wob * texel * 2.0, px, 3);

                // Ton: kademeli ışık + soğuk gölge + sıcak ışık + doygunluk
                float lum = dot(col, float3(0.299, 0.587, 0.114));
                float stepped = floor(lum * _Levels + 0.5) / _Levels;
                float soft = lerp(lum, stepped, _Posterize);
                col *= (soft + 0.001) / (lum + 0.001);
                float l2 = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(l2.xxx, col, _Saturation);
                col = lerp(col * _ShadowTint.rgb * 1.6, col, smoothstep(0.05, 0.55, l2));      // gölgeler soğuk
                col = lerp(col, col * _HighlightTint.rgb * 1.15, smoothstep(0.65, 1.0, l2));   // ışıklar sıcak

                // Derinlik
                float rawC = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
                float dC = LinearEyeDepth(rawC);
                bool sky = Linear01Depth(rawC) > 0.995;

                // Kontur: derinlik kenarı (göreli fark), siyah değil pikselin koyusu
                float2 o = texel * _OutlineWidth;
                float dL = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv - float2(o.x, 0)));
                float dR = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv + float2(o.x, 0)));
                float dD = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv - float2(0, o.y)));
                float dU = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv + float2(0, o.y)));
                float edge = max(max(abs(dL - dC), abs(dR - dC)), max(abs(dD - dC), abs(dU - dC))) / max(dC, 0.1);
                float outl = smoothstep(_OutlineThreshold, _OutlineThreshold * 2.5, edge) * (1.0 - saturate((dC - 60.0) / 80.0));
                fixed3 ink = col * 0.35 * _ShadowTint.rgb * 1.6;
                col = lerp(col, ink, outl * _OutlineStrength * (1.0 - _Soften * 0.6));

                // Renk düzeni (görünüm ön ayarları): pozlama, kontrast, genel ton
                col = ((col * _Exposure) - 0.5) * _Contrast + 0.5;
                col *= _Tint.rgb;

                // Hava perspektifi: uzaklar açık maviye solar (gökyüzüne dokunma)
                if (!sky)
                {
                    float haze = (1.0 - exp(-max(0.0, dC - _HazeStart) * _HazeDensity)) * _HazeMax;
                    col = lerp(col, _HazeColor.rgb, haze);
                }

                // Kâğıt/tuval dokusu
                float paper = vnoise(uv * float2(_ScreenParams.x, _ScreenParams.y) * 0.35) * 0.6 + vnoise(uv * 240.0) * 0.4;
                col *= 1.0 + (paper - 0.5) * _Paper;

                // Yumuşaklık: kenarlar hafif karışır, parlak yerler hafif parlar, siyahlar biraz açılır (fazla keskin olmasın)
                if (_Soften > 0.001)
                {
                    float2 so = texel * (1.5 + 2.5 * _Soften) * max(1.0, _Radius * 0.6);
                    fixed3 blur = (tex2Dlod(_MainTex, float4(uv + float2(so.x, so.y), 0, 0)).rgb + tex2Dlod(_MainTex, float4(uv + float2(-so.x, so.y), 0, 0)).rgb
                                 + tex2Dlod(_MainTex, float4(uv + float2(so.x, -so.y), 0, 0)).rgb + tex2Dlod(_MainTex, float4(uv - so, 0, 0)).rgb) * 0.25;
                    col = lerp(col, (col + blur) * 0.5, _Soften * 0.7);
                    col += max(blur - 0.62, 0.0) * _Soften * 0.5;
                    col = lerp(col, col * 0.94 + 0.05, _Soften * 0.5);
                }

                return fixed4(lerp(src.rgb, saturate(col), _Amount), src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
