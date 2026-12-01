Shader "Antjam/Painted Meadow"
{
    Properties
    {
        _MainTex ("Brush strokes", 2D) = "white" {}
        _Color ("Meadow", Color) = (0.8,0.94,0.62,1)
        _WaterY ("Water level", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:BendGrass
        sampler2D _MainTex;
        fixed4 _Color;
        float _WaterY;
        struct Input { float3 worldPos; };
        void BendGrass(inout appdata_full v)
        {
            float2 p = mul(unity_ObjectToWorld, v.vertex).xz;
            float wave = sin(dot(p, float2(0.51, 0.32)) + _Time.y * 1.45);
            float ripple = sin(dot(p, float2(-1.21, 0.83)) + _Time.y * 2.05);
            v.vertex.xz += float2(0.91, 0.42) * (0.10 * wave + 0.035 * ripple) * v.texcoord.z;
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 p = i.worldPos.xz;
            fixed3 marks = tex2D(_MainTex, p * 0.28).rgb;
            float broad = tex2D(_MainTex, p * 0.058 + 0.37).g;
            float elevation = i.worldPos.y - _WaterY + (broad - 0.5) * 0.22;
            fixed3 meadow = marks * _Color.rgb * (0.94 + 0.30 * broad);
            fixed3 sand = lerp(fixed3(0.43,0.34,0.19), fixed3(0.85,0.72,0.42), smoothstep(-0.15,0.26,elevation));
            o.Albedo = lerp(sand * (0.8 + 0.38 * marks.g), meadow, smoothstep(0.18,0.51,elevation));
            o.Smoothness = 0.08;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
