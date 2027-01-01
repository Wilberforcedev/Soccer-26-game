Shader "Soccer/CareerPortrait"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Region ("UV origin and size", Vector) = (0, 0, 1, 1)
        _Skin ("Skin", Color) = (1, 1, 1, 1)
        _Reference ("Portrait midtone", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Region;
            half4 _Skin, _Reference;

            half4 frag(v2f_img input) : SV_Target
            {
                float2 uv = _Region.xy + input.uv * _Region.zw;
                half3 portrait = tex2D(_MainTex, uv).rgb;
                // Match the selected skin tone while retaining the original shading.
                half3 tintedPortrait = saturate(portrait * _Skin.rgb / max(_Reference.rgb, 0.02h));
                // Round the corners in thumbnail coordinates so changing atlas cells cannot move the mask.
                float2 cornerOffset = max(abs(input.uv - 0.5) - 0.33, 0.0);
                return half4(tintedPortrait, 1.0 - smoothstep(0.14, 0.17, length(cornerOffset)));
            }
            ENDCG
        }
    }
}
