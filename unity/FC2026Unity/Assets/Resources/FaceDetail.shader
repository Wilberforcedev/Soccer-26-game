Shader "Soccer/FaceDetail"
{
    Properties
    {
        _MainTex ("Portrait", 2D) = "white" {}
        _FaceRect ("UV centre and size", Vector) = (0.5, 0.5, 0.76, 0.88)
        _Skin ("Skin", Color) = (1, 1, 1, 1)
        _Reference ("Portrait midtone", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard
        #pragma target 3.0

        sampler2D _MainTex;
        float4 _FaceRect;
        half4 _Skin, _Reference;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input input, inout SurfaceOutputStandard output)
        {
            float2 facePosition = input.uv_MainTex * 2.0 - 1.0;
            half mask = 1.0h - smoothstep(0.68h, 0.99h, dot(facePosition, facePosition));
            // Crop background and ears. Blend the cheeks into the head material.
            half3 portrait = tex2D(_MainTex, _FaceRect.xy + facePosition * (0.5 * _FaceRect.zw)).rgb;
            // A pixel matching the reference midtone should reproduce the skin colour exactly.
            half3 detail = portrait / max(_Reference.rgb, 0.02h);
            output.Albedo = saturate(_Skin.rgb * lerp(half3(1, 1, 1), detail, mask));
            output.Smoothness = 0.22h;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
