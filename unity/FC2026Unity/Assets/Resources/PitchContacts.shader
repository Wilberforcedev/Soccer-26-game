Shader "Soccer/PitchContacts"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 data : TEXCOORD0;
            };

            Varyings vert(float4 vertex : POSITION, float4 data : TEXCOORD0)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.data = data;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                half r = length(input.data.xy);
                half shadow = saturate(1.0h - r * r);
                half ring = input.data.w * (1.0h - smoothstep(0.035h, 0.095h, abs(r - 0.86h)));
                half3 rgb = lerp(half3(0.015h, 0.04h, 0.055h), half3(0.1h, 0.93h, 1.0h), ring);
                return fixed4(rgb, max(ring * 0.95h, shadow * shadow * input.data.z));
            }
            ENDCG
        }
    }
}
