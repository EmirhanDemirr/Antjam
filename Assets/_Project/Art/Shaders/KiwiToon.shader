// Antjam kiwi: Standard aydınlatma + el boyaması parlaklıklar (sadece kuşlar, M_Birdie).
//  - Işık alan yerlerde (kafa üstü, göğüs) kırık fırça kenarlı açık kırmızı parlama lekeleri.
//  - Işık alan kenarda ince parlak kontur (rim).
// Parlamalar ana yönlü ışığa (güneş) göre hareket eder. Doku, normal map ve diğer Standard ayarları korunur.
Shader "Antjam/KiwiToon"
{
    Properties
    {
        _Color ("Renk", Color) = (1, 1, 1, 1)
        _MainTex ("Renk dokusu", 2D) = "white" {}
        _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal gücü", Float) = 1
        _Glossiness ("Parlaklık (Standard)", Range(0, 1)) = 0.3
        _Metallic ("Metalik", Range(0, 1)) = 0

        [Header(Boyali parlaklik)]
        _HighlightColor ("Parlama rengi", Color) = (1, 0.85, 0.8, 1)
        _HighlightSize ("Parlama boyu", Range(0, 1)) = 0.12
        _HighlightStrength ("Parlama gücü", Range(0, 2)) = 0.4
        _StrokeScale ("Fırça darbesi sıklığı", Float) = 9
        _StrokeBreak ("Fırça kırıklığı", Range(0, 1)) = 0.55
        _RimColor ("Kenar ışığı rengi", Color) = (1, 0.88, 0.84, 1)
        _RimWidth ("Kenar ışığı genişliği", Range(0, 1)) = 0.18
        _RimStrength ("Kenar ışığı gücü", Range(0, 2)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300

        CGPROGRAM
        #pragma surface surf KiwiToon fullforwardshadows
        #pragma target 3.0
        #include "UnityPBSLighting.cginc"
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap;
        fixed4 _Color, _HighlightColor, _RimColor;
        half _BumpScale, _Glossiness, _Metallic;
        half _HighlightSize, _HighlightStrength, _StrokeScale, _StrokeBreak, _RimWidth, _RimStrength;

        struct Input { float2 uv_MainTex; float3 worldPos; };

        struct SurfaceOutputKiwi
        {
            fixed3 Albedo; float3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha;
            half Stroke;   // fırça kırıklığı maskesi (0..1)
        };

        float hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float noise3(float3 x)
        {
            float3 i = floor(x), f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(hash3(i), hash3(i + float3(1,0,0)), f.x), lerp(hash3(i + float3(0,1,0)), hash3(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(hash3(i + float3(0,0,1)), hash3(i + float3(1,0,1)), f.x), lerp(hash3(i + float3(0,1,1)), hash3(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        SurfaceOutputStandard ToStandard(SurfaceOutputKiwi s)
        {
            SurfaceOutputStandard o;
            o.Albedo = s.Albedo; o.Normal = s.Normal; o.Emission = s.Emission; o.Metallic = s.Metallic;
            o.Smoothness = s.Smoothness; o.Occlusion = s.Occlusion; o.Alpha = s.Alpha;
            return o;
        }

        half4 LightingKiwiToon(SurfaceOutputKiwi s, half3 viewDir, UnityGI gi)
        {
            half4 c = LightingStandard(ToStandard(s), viewDir, gi);
            half3 n = normalize(s.Normal);
            half3 l = normalize(gi.light.dir);
            half3 h = normalize(l + viewDir);
            half ndl = saturate(dot(n, l));
            half lightAmt = dot(gi.light.color, half3(0.333, 0.333, 0.333));

            // Fırça lekesi parlama: sert kenarlı, kırık (stroke maskesiyle bölünür)
            half nh = dot(n, h);
            half edge = lerp(0.97, 0.78, _HighlightSize);
            half spot = smoothstep(edge, edge + 0.02, nh + (s.Stroke - 0.5) * 0.08 * _StrokeBreak);
            spot *= smoothstep(0.25, 0.45, s.Stroke + (1.0 - _StrokeBreak) * 0.5);
            // Beyaz eklemek yerine kuşun kendi renginin açık tonuna karışır (patlamasın)
            half3 lightTone = saturate(s.Albedo * 1.45 + _HighlightColor.rgb * 0.12) * _HighlightColor.rgb;
            c.rgb = lerp(c.rgb, max(c.rgb, lightTone * saturate(lightAmt)), saturate(spot * _HighlightStrength * ndl));

            // Kenar ışığı: ışık alan tarafın silüetinde ince çizgi
            half rim = 1.0 - saturate(dot(n, viewDir));
            half rimLine = smoothstep(1.0 - _RimWidth, 1.0 - _RimWidth + 0.08, rim) * smoothstep(0.0, 0.35, ndl);
            half3 rimTone = saturate(s.Albedo * 1.35 + 0.05) * _RimColor.rgb * saturate(lightAmt);
            c.rgb = lerp(c.rgb, max(c.rgb, rimTone), saturate(rimLine * _RimStrength * (0.6 + 0.4 * s.Stroke)));
            return c;
        }

        void LightingKiwiToon_GI(SurfaceOutputKiwi s, UnityGIInput data, inout UnityGI gi)
        {
            LightingStandard_GI(ToStandard(s), data, gi);
        }

        void surf(Input IN, inout SurfaceOutputKiwi o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_MainTex), _BumpScale);
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Occlusion = 1;
            o.Alpha = c.a;
            o.Emission = 0;
            // Fırça darbesi: nesne uzayında uzun, eğik çizgiler (kuş dönse de parlama aynı yerde kırılır)
            float3 op = mul(unity_WorldToObject, float4(IN.worldPos, 1)).xyz;
            float3 sp = op * _StrokeScale;
            o.Stroke = noise3(float3(sp.x * 0.35 + sp.y * 0.9, sp.y * 0.25, sp.z * 0.35 - sp.x * 0.4)) * 0.75 + noise3(sp * 2.3) * 0.25;
        }
        ENDCG
    }
    FallBack "Standard"
}
