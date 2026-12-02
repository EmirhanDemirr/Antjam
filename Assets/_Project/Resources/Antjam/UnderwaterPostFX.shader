// Antjam su altı / su çizgisi efekti (kamera su yüzeyini kesince ekran ikiye bölünür):
//  - Üst: normal görüntü. Alt: turkuaz renk, derinlik sisi, hareketli kostik ışık desenleri, ışık huzmeleri, hafif dalgalanma.
//  - Arada dalgalanan parlak su çizgisi ve altında hafif koyu menisküs.
// UnderwaterPostFX.cs kullanır. Resources altında: build'e her zaman dahil.
Shader "Hidden/Antjam/UnderwaterPostFX"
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
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float4 _RayBL, _RayBR, _RayTL, _RayTR;   // kameradan uzak düzlem köşelerine dünya vektörleri
            float _Near01;                            // yakın düzlem / uzak düzlem
            float _WaterY;
            float4 _LakeCenter;                       // xyz merkez, w yarıçap
            fixed4 _TintShallow, _TintDeep, _LineColor;
            float _FogDensity, _CausticStrength, _CausticScale, _RayStrength, _Distort, _LineWidth;

            float WaveH(float2 xz, float t)
            {
                return _WaterY + sin(xz.x * 0.8 + t * 1.6) * 0.035 + sin(xz.y * 1.1 - t * 1.3) * 0.03
                               + sin((xz.x + xz.y) * 2.3 + t * 2.7) * 0.012;
            }

            // İki bükülmüş sinüs ağı: su altında zemine düşen ışık ağı
            float Caustic(float2 p, float t)
            {
                float2 q = p * _CausticScale;
                q += float2(sin(q.y * 1.7 + t * 0.9), sin(q.x * 1.5 - t * 0.8)) * 0.6;
                float a = abs(sin(q.x + t * 0.6) * sin(q.y - t * 0.5));
                float b = abs(sin((q.x + q.y) * 0.7 - t * 0.7) * sin((q.x - q.y) * 0.8 + t * 0.4));
                return pow(saturate(1.0 - min(a, b) * 2.2), 6.0);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 ruv = uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) ruv.y = 1.0 - ruv.y;
                #endif
                float t = _Time.y;
                float3 ray = lerp(lerp(_RayBL.xyz, _RayBR.xyz, ruv.x), lerp(_RayTL.xyz, _RayTR.xyz, ruv.x), ruv.y);

                // Bu pikselin kamera yakın düzlemindeki noktası suyun altında mı?
                float3 nearP = _WorldSpaceCameraPos + ray * _Near01;
                float h = WaveH(nearP.xz, t);
                float s = h - nearP.y;                                    // > 0: su altı
                float inLake = 1.0 - smoothstep(_LakeCenter.w, _LakeCenter.w + 4.0, length(nearP.xz - _LakeCenter.xz));
                float sd = s / max(fwidth(s), 1e-6);                     // su çizgisine piksel uzaklığı
                float under = saturate(sd + 0.5) * inLake;

                fixed4 src = tex2D(_MainTex, uv);

                // Su altı: hafif dalgalanan görüntü
                float2 duv = uv + float2(sin(uv.y * 38.0 + t * 2.1), cos(uv.x * 30.0 + t * 1.7)) * _Distort * under;
                fixed3 col = tex2D(_MainTex, duv).rgb;
                float l01 = Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, duv));
                float3 wp = _WorldSpaceCameraPos + ray * l01;
                float dist = length(ray) * l01;
                float depthBelow = saturate((_WaterY - wp.y) / 8.0);

                // Kostik: suyun altında kalan yüzeylere, yakında ve sığda daha güçlü
                float cz = Caustic(wp.xz, t) * _CausticStrength * step(wp.y, _WaterY)
                         * (1.0 - saturate(dist / 30.0)) * (1.0 - depthBelow * 0.6);

                fixed3 tint = lerp(_TintShallow.rgb, _TintDeep.rgb, saturate(depthBelow * 0.7 + saturate(dist / 40.0) * 0.5));
                fixed3 uw = col * tint * 1.25 + cz * fixed3(0.85, 1.0, 0.95);

                // Derinlik sisi: aşağı bakınca daha koyu
                float fog = 1.0 - exp(-dist * _FogDensity);
                float3 vdir = normalize(ray);
                fixed3 fogCol = lerp(_TintShallow.rgb, _TintDeep.rgb, saturate(-vdir.y * 1.5 + 0.3));
                uw = lerp(uw, fogCol, fog);

                // Işık huzmeleri: yüzeyden aşağı eğik çizgiler
                float sx = (ruv.x + ruv.y * 0.35) * 18.0 + sin(t * 0.4) * 2.0;
                float shafts = pow(saturate(sin(sx + sin(sx * 0.37 + t * 0.6) * 2.0) * 0.5 + 0.5), 6.0)
                             * saturate(1.0 - (h - min(wp.y, h)) / 6.0) * saturate(sd / 40.0);
                uw += shafts * _RayStrength * _TintShallow.rgb;

                fixed3 outc = lerp(src.rgb, uw, under);

                // Su çizgisi: parlak ince çizgi + hemen altında koyu menisküs
                float lineK = 1.0 - smoothstep(_LineWidth * 0.5, _LineWidth, abs(sd));
                float shade = smoothstep(0.0, _LineWidth * 2.0, sd) * (1.0 - smoothstep(_LineWidth * 2.0, _LineWidth * 7.0, sd));
                outc = lerp(outc, outc * 0.7, shade * 0.5 * inLake);
                outc = lerp(outc, _LineColor.rgb, lineK * inLake * _LineColor.a);
                return fixed4(outc, src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
