// Antjam god rays (ekran uzayı hacimsel ışık saçılımı):
//  Pass 0: maske — sadece gökyüzü pikselleri (parlak olanlar) + güneş diski, düşük çözünürlükte.
//  Pass 1: güneşe doğru ışınsal bulanıklık (iki kez uygulanınca uzun ışın demetleri).
//  Pass 2: ışınları sahneye ekle.
// Çukurun duvarları ve ağaçlar gökyüzünü kestiği için ışınlar aradan süzülür. PainterlyPostFX.cs kullanır.
Shader "Hidden/Antjam/GodRays"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _RaysTex;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float4 _SunUV;          // xy güneşin ekran konumu, z en-boy oranı
    fixed4 _SunColor;
    float _Threshold, _SunSize, _Density, _Decay, _Weight, _RayExposure, _Intensity;
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass // 0: maske
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                fixed3 src = tex2D(_MainTex, uv).rgb;
                float sky = step(0.985, Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv)));
                float lum = dot(src, float3(0.299, 0.587, 0.114));
                float bright = smoothstep(_Threshold, 1.0, lum);
                float2 d = (uv - _SunUV.xy) * float2(_SunUV.z, 1.0);
                float disk = pow(saturate(1.0 - length(d) / _SunSize), 2.0);
                return fixed4((src * bright * 0.6 + _SunColor.rgb * disk) * sky, 1.0);
            }
            ENDCG
        }

        Pass // 1: güneşe doğru ışınsal bulanıklık
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            fixed4 frag(v2f_img i) : SV_Target
            {
                const int N = 40;
                float2 uv = i.uv;
                float2 delta = (uv - _SunUV.xy) * _Density / N;
                float illum = 1.0;
                float3 acc = 0;
                [unroll] for (int k = 0; k < N; k++)
                {
                    uv -= delta;
                    acc += tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb * illum * _Weight;
                    illum *= _Decay;
                }
                return fixed4(acc * _RayExposure, 1.0);
            }
            ENDCG
        }

        Pass // 2: sahneye ekle
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 src = tex2D(_MainTex, i.uv);
                fixed3 rays = tex2D(_RaysTex, i.uv).rgb;
                // ekran toplaması: parlak yerler patlamasın
                fixed3 add = rays * _SunColor.rgb * _Intensity;
                return fixed4(1.0 - (1.0 - src.rgb) * (1.0 - saturate(add)), src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
