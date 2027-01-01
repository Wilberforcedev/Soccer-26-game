Shader "Soccer/PitchContacts"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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
                // PitchContacts.Project supplies quad coordinates, shadow strength and selection.
                half4 contact : TEXCOORD0;
            };

            Varyings vert(float4 vertex : POSITION, float4 contact : TEXCOORD0)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.contact = contact;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                half radius = length(input.contact.xy);
                half shadow = saturate(1.0h - radius * radius);
                // The selection flag travels separately from shadow strength, so a faint shadow can still carry a bright ring.
                half ring = input.contact.w * (1.0h - smoothstep(0.035h, 0.095h, abs(radius - 0.86h)));
                half3 color = lerp(half3(0.015h, 0.04h, 0.055h), half3(0.1h, 0.93h, 1.0h), ring);
                return fixed4(color, max(ring * 0.95h, shadow * shadow * input.contact.z));
            }
            ENDCG
        }
    }
}
