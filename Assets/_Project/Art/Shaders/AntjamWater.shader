// Antjam göl suyu: girdaba doğru dönen spiral dalgalar, ortaya doğru derinleşen renk, kıyıda köpük.
// Opak (StylePostFX alan derinliği ve siyah-beyaz filtre suya da uygulansın). Dünya uzayında prosedürel, doku gerekmez.
// Lake.cs mesh'e teğet verir ve _Radius / _Center değerlerini MaterialPropertyBlock ile yazar.
Shader "Antjam/Water"
{
    Properties
    {
        _ShallowColor ("Kıyı rengi", Color) = (0.30, 0.31, 0.32, 1)
        _DeepColor ("Orta (girdap) rengi", Color) = (0.02, 0.025, 0.03, 1)
        _FoamColor ("Köpük rengi", Color) = (0.9, 0.9, 0.9, 1)
        _ShoreRadius ("Shoreline", Float) = 25
        _Radius ("Göl yarıçapı (m)", Float) = 22
        _Smoothness ("Parlaklık", Range(0, 1)) = 0.94
        _WaveScale ("Dalga sıklığı", Float) = 0.45
        _WaveStrength ("Dalga gücü", Range(0, 3)) = 1.1
        _SwirlSpeed ("Girdap dönüş hızı", Float) = 0.35
        _SwirlArms ("Spiral kol sayısı", Float) = 5
        _SwirlTwist ("Spiral kıvrımı", Float) = 5
        _SwirlStrength ("Spiral belirginliği", Range(0, 1)) = 0.55
        _FoamWidth ("Kıyı köpüğü genişliği (m)", Float) = 2.2
        _ShoreFoam ("Kıyı çizgisi köpüğü", Range(0, 1)) = 0.9
        _ShoreFoamWidth ("Kıyı köpük bandı (m)", Float) = 2.0
        _ShoreFoamSpacing ("Kıyı dalgası aralığı (m)", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _ShallowColor, _DeepColor, _FoamColor;
        float _ShoreRadius, _ShoreFoam, _ShoreFoamWidth, _ShoreFoamSpacing;
        float _Radius, _Smoothness, _WaveScale, _WaveStrength, _SwirlSpeed, _SwirlArms, _SwirlTwist, _SwirlStrength, _FoamWidth;
        float4 _Center; // dünya uzayında göl merkezi (Lake yazar); w=0 ise nesne orijini kullanılır

        struct Input { float3 worldPos; };

        float2 hash2(float2 p)
        {
            p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
            return -1.0 + 2.0 * frac(sin(p) * 43758.5453123);
        }

        // Gradyan gürültü (-1..1)
        float gnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(dot(hash2(i), f), dot(hash2(i + float2(1, 0)), f - float2(1, 0)), u.x),
                        lerp(dot(hash2(i + float2(0, 1)), f - float2(0, 1)), dot(hash2(i + float2(1, 1)), f - float2(1, 1)), u.x), u.y);
        }

        float2 rot(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

        // Girdap akışındaki dalga yüksekliği: içe doğru hızlanan dönüş + iki gürültü katmanı + spiral kollar
        float height(float2 p, out float arms)
        {
            float r = length(p) + 1e-3;
            float t = _Time.y;
            float spin = t * _SwirlSpeed * (1.0 + 10.0 / (r + 3.0)); // merkeze yakın daha hızlı
            float2 q = rot(p, spin);
            float h = gnoise(q * _WaveScale + float2(t * 0.15, 0)) * 0.6
                    + gnoise(q * _WaveScale * 2.3 - float2(0, t * 0.22)) * 0.3
                    + gnoise(p * _WaveScale * 5.0 + t * 0.4) * 0.1;
            float ang = atan2(p.y, p.x);
            float s = ang * _SwirlArms + log(r) * _SwirlTwist - t * _SwirlSpeed * 6.0;
            arms = pow(saturate(0.5 + 0.5 * sin(s)), 3.0);
            float fade = smoothstep(0.0, 3.0, r) * (1.0 - smoothstep(_Radius * 0.6, _Radius, r));
            arms *= fade;
            return h + arms * 0.8 * _SwirlStrength;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 c = _Center.w > 0.5 ? _Center.xyz : mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
            float2 p = IN.worldPos.xz - c.xz;
            float r = length(p);

            float arms, a1, a2;
            float h = height(p, arms);
            const float e = 0.15;
            float hx = height(p + float2(e, 0), a1);
            float hz = height(p + float2(0, e), a2);
            float2 grad = float2(hx - h, hz - h) / e * _WaveStrength * 0.35;
            // Teğet uzayı: x = dünya X, y = dünya Z, z = yukarı (Lake mesh teğetleri buna göre)
            o.Normal = normalize(float3(-grad.x, -grad.y, 1.0));

            float depth01 = smoothstep(_Radius * 0.95, 0.0, r); // 1 = merkez
            fixed3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, pow(depth01, 0.7));
            col += arms * 0.12 * _SwirlStrength * (1.0 - depth01 * 0.5);   // spiral kollarda açık çizgiler

            // Kıyı köpüğü: kıyı çizgisi boyunca kırık kırık
            float foamBand = smoothstep(_Radius - _FoamWidth, _Radius, r) * (1.0 - smoothstep(_Radius + 1.0, _Radius + 3.0, r));
            float foamNoise = saturate(gnoise(p * 1.7 + _Time.y * 0.3) * 0.5 + 0.5);
            float foam = saturate(foamBand * smoothstep(0.35, 0.65, foamNoise + foamBand * 0.3));
            float shore = smoothstep(_ShoreRadius - 2.0, _ShoreRadius + 0.2, r + (foamNoise - 0.5) * 0.5);
            col = lerp(col, fixed3(0.46, 0.51, 0.30), shore * 0.83);
            col = lerp(col, _FoamColor.rgb, foam * 0.24);

            // Kıyı köpüğü (gerçek kıyı çizgisi _ShoreRadius boyunca): kıyıyı izleyen dalgalı köpük şeridi,
            // kıyıya doğru gelip sönen ince dalga köpükleri ve kıyıya yakın kabarcıklar.
            float t = _Time.y;
            float n1 = saturate(gnoise(p * 2.3 + t * 0.25) * 0.5 + 0.5);
            float n2 = saturate(gnoise(p * 7.0 - t * 0.6) * 0.5 + 0.5);
            float edge = (_ShoreRadius - r) + (n1 - 0.5) * 0.6;           // >0: su tarafı, kıyıya uzaklık (m)
            float inWater = step(0.0, edge);
            float line1 = smoothstep(0.0, 0.18, edge) * (1.0 - smoothstep(0.3, 0.8, edge));
            float wave = sin((edge + t * 0.55) * 6.2832 / _ShoreFoamSpacing);   // kıyıya doğru ilerler
            float lap = smoothstep(0.7, 0.95, wave) * (1.0 - smoothstep(0.4, _ShoreFoamWidth, edge)) * smoothstep(0.3, 0.6, n1) * inWater;
            float bubbles = smoothstep(0.7, 0.78, n2) * (1.0 - smoothstep(0.2, _ShoreFoamWidth * 0.8, edge)) * inWater;
            float shoreFoam = saturate(line1 * 0.95 + lap * 0.75 + bubbles * 0.7) * _ShoreFoam;
            col = lerp(col, _FoamColor.rgb, shoreFoam);

            o.Albedo = col;
            o.Metallic = 0;
            o.Smoothness = lerp(_Smoothness, 0.35, max(foam, shoreFoam));
        }
        ENDCG
    }
    FallBack "Standard"
}
