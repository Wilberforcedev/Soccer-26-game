Shader "Soccer/GoalMesh"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 grid : TEXCOORD0;
            };

            Varyings vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.grid = uv;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                // Filter thin cords over the footprint of one screen pixel.
                float2 distanceToCord = abs(frac(input.grid + 0.5) - 0.5);
                float2 footprint = max(fwidth(input.grid), 0.001);
                float2 cordStart = max(-0.045, distanceToCord - 0.5 * footprint);
                float2 cordEnd = min(0.045, distanceToCord + 0.5 * footprint);
                float2 coverage = saturate((cordEnd - cordStart) / footprint);
                // At a distance, blend toward the average cord width to keep the net from shimmering.
                coverage = lerp(coverage, float2(0.09, 0.09), saturate(footprint * 2.0 - 1.0));
                float opacity = 1.0 - (1.0 - coverage.x) * (1.0 - coverage.y);
                return fixed4(0.91, 0.96, 1.0, opacity * 0.82);
            }
            ENDCG
        }
    }
}
