// Antjam çukur duvarı: yükseklikle değişen renkli tortul katmanlar, katman sınırlarında koyu çizgiler,
// dikey çatlaklar, taneli kaya yüzeyi, raflarda/yukarı bakan yerlerde yosun, dibe doğru kararma, üst kenarda kum.
// Dünya uzayında prosedürel (doku gerekmez). PitGenerator _PitBaseY ve _PitHeight'ı MaterialPropertyBlock ile yazar.
Shader "Antjam/PitCliff"
{
    Properties
    {
        _TopColor ("Üst kenar (kum)", Color) = (0.86, 0.77, 0.58, 1)
        _BandA ("Katman A", Color) = (0.74, 0.55, 0.40, 1)
        _BandB ("Katman B", Color) = (0.62, 0.50, 0.42, 1)
        _BandC ("Katman C (kaya)", Color) = (0.50, 0.50, 0.52, 1)
        _MossColor ("Yosun", Color) = (0.38, 0.56, 0.28, 1)
        _CrackColor ("Çatlak / katman çizgisi", Color) = (0.24, 0.18, 0.16, 1)
        _LayerHeight ("Katman kalınlığı (m)", Float) = 7
        _Moss ("Yosun miktarı", Range(0, 1)) = 0.65
        _BottomDark ("Dipte kararma", Range(0, 1)) = 0.5
        _Grain ("Kaya tanesi", Range(0, 1)) = 0.35
        _Cracks ("Çatlaklar", Range(0, 1)) = 0.7
        _PitBaseY ("Çukur tabanı Y", Float) = 0
        _PitHeight ("Çukur yüksekliği", Float) = 220
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _TopColor, _BandA, _BandB, _BandC, _MossColor, _CrackColor;
        float _LayerHeight, _Moss, _BottomDark, _Grain, _Cracks, _PitBaseY, _PitHeight;

        struct Input { float3 worldPos; float3 worldNormal; };

        float hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

        float noise3(float3 x)
        {
            float3 i = floor(x), f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(hash3(i + float3(0,0,0)), hash3(i + float3(1,0,0)), f.x),
                             lerp(hash3(i + float3(0,1,0)), hash3(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(hash3(i + float3(0,0,1)), hash3(i + float3(1,0,1)), f.x),
                             lerp(hash3(i + float3(0,1,1)), hash3(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 wp = IN.worldPos;
            float y = wp.y - _PitBaseY;
            float t01 = saturate(y / max(1.0, _PitHeight));

            // Dalgalı katmanlar
            float warp = noise3(wp * 0.03) * 4.0 + noise3(wp * 0.11) * 1.2;
            float layer = (y + warp) / _LayerHeight;
            float idx = floor(layer);
            float fr = frac(layer);
            float pick = frac(idx * 0.6180339);        // katmana sözde-rastgele renk
            fixed3 col = pick < 0.34 ? _BandA.rgb : (pick < 0.67 ? _BandB.rgb : _BandC.rgb);
            // katmanın içinde hafif ton geçişi (alt koyu, üst açık)
            col *= lerp(0.88, 1.06, fr);

            // Kaya tanesi
            float g = noise3(wp * 0.9) * 0.65 + noise3(wp * 3.3) * 0.35;
            col *= 1.0 + (g - 0.5) * _Grain;

            // Katman sınırı: ince koyu çizgi
            float seam = 1.0 - smoothstep(0.0, 0.07, min(fr, 1.0 - fr));
            col = lerp(col, _CrackColor.rgb, seam * 0.55);

            // Dikey çatlaklar (yarık)
            float c = 1.0 - abs(noise3(wp * float3(0.32, 0.045, 0.32)) * 2.0 - 1.0);
            float crack = smoothstep(0.9, 0.985, c) * _Cracks;
            col = lerp(col, _CrackColor.rgb, crack * 0.8);

            // Yosun: yukarı bakan yüzeylerde (raf üstleri) ve aşağılarda daha çok
            float up = saturate((IN.worldNormal.y - 0.2) / 0.45);
            float mossN = smoothstep(0.35, 0.65, noise3(wp * 0.25) + (1.0 - t01) * 0.25);
            float moss = saturate(up * mossN * _Moss * 1.4);
            col = lerp(col, _MossColor.rgb * (0.85 + g * 0.3), moss);

            // Üst kenar: açık kum
            float top = smoothstep(0.86, 0.97, t01 + (g - 0.5) * 0.04);
            col = lerp(col, _TopColor.rgb * (0.9 + g * 0.2), top);

            // Dibe doğru kararma: derin bir çukurun dibinde olma hissi
            col *= lerp(1.0 - _BottomDark, 1.0, smoothstep(0.0, 0.55, t01));

            o.Albedo = col;
            o.Metallic = 0;
            o.Smoothness = lerp(0.06, 0.18, moss);
        }
        ENDCG
    }
    FallBack "Standard"
}
