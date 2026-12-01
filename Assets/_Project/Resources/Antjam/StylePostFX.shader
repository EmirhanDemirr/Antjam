// Antjam sanat yönü: alan derinliği (DOF) + seçici kırmızı (kiwi kırmızı, gerisi siyah-beyaz) + kontrast, vinyet, gren.
// StylePostFX.cs tarafından kullanılır. Resources altında olduğu için build'e her zaman dahil olur.
Shader "Hidden/Antjam/StylePostFX"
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
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float _DofOn, _FocusDistance, _FocusRange, _MaxBlur;
            float _HueWidth, _MinSat, _ColorKeep, _Contrast, _Brightness, _Vignette, _Grain, _RedSat, _RedBright;

            float3 RGBtoHSV(float3 c)
            {
                float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y);
                float e = 1.0e-10;
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
            }

            float CoC(float2 uv)
            {
                float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
                return saturate((abs(d - _FocusDistance) - _FocusRange * 0.25) / _FocusRange);
            }

            fixed4 frag (v2f_img i) : SV_Target
            {
                float3 col = tex2D(_MainTex, i.uv).rgb;

                // --- Alan derinliği: altın açı spirali ile disk bulanıklığı ---
                if (_DofOn > 0.5)
                {
                    float radius = CoC(i.uv) * _MaxBlur;
                    if (radius > 0.5)
                    {
                        float3 acc = col;
                        float wsum = 1.0;
                        [unroll]
                        for (int k = 1; k < 20; k++)
                        {
                            float r = sqrt(k / 20.0) * radius;
                            float a = k * 2.39996;
                            float2 uv2 = i.uv + float2(cos(a), sin(a)) * r * _MainTex_TexelSize.xy;
                            // Örnek, kendi bulanıklığı buraya ulaşıyorsa katkı verir (net kiwinin arkaya taşmasını azaltır)
                            float w = saturate(CoC(uv2) * _MaxBlur - r + 1.0);
                            acc += tex2D(_MainTex, uv2).rgb * w;
                            wsum += w;
                        }
                        col = acc / wsum;
                    }
                }

                // Renk işlemleri gamma uzayında
                #if !defined(UNITY_COLORSPACE_GAMMA)
                col = LinearToGammaSpace(col);
                #endif

                // --- Seçici kırmızı ---
                float3 hsv = RGBtoHSV(col);
                float hueDist = min(hsv.x, 1.0 - hsv.x);
                float keep = (1.0 - smoothstep(_HueWidth * 0.5, _HueWidth, hueDist)) * smoothstep(_MinSat * 0.6, _MinSat, hsv.y) * _ColorKeep;

                float lumRaw = dot(col, float3(0.299, 0.587, 0.114));
                float lum = saturate((lumRaw - 0.5) * _Contrast + 0.5 + _Brightness);
                // Kiwi kırmızısı: doygunluğu artır ve karanlıkta kahveye dönmesin diye biraz aydınlat
                float3 red = saturate(lerp(lumRaw.xxx, col, _RedSat) * _RedBright);
                float3 outc = lerp(col, lerp(lum.xxx, red, keep), _ColorKeep);

                // --- Vinyet ve gren ---
                float2 v = i.uv - 0.5;
                outc *= saturate(1.0 - dot(v, v) * _Vignette);
                float n = frac(sin(dot(i.uv * _ScreenParams.xy + _Time.y * 61.0, float2(12.9898, 78.233))) * 43758.5453);
                outc += (n - 0.5) * _Grain;

                #if !defined(UNITY_COLORSPACE_GAMMA)
                outc = GammaToLinearSpace(saturate(outc));
                #endif
                return fixed4(outc, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
