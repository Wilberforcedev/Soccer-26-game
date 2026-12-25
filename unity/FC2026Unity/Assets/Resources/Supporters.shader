Shader "Soccer/Supporters"
{
    Properties
    {
        _MainTex ("Stand palette", 2D) = "white" {}
        _HomeKit ("Home shirts", Color) = (1,1,1,1)
        _AwayKit ("Away shirts", Color) = (0.1,0.3,0.8,1)
        _Goal ("Scoring team and level time", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half4 _HomeKit, _AwayKit;
            float4 _Goal;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half light : TEXCOORD1;
            };

            Varyings vert(float4 vertex : POSITION, float3 normal : NORMAL,
                          float2 uv : TEXCOORD0, float4 fan : TEXCOORD1)
            {
                Varyings o;
                if (fan.y > 0.0)
                {
                    float phase = fan.x * 6.283185;
                    float age = _Time.y - _Goal.y - fan.x * 0.28;
                    float wave = smoothstep(0.0, 0.18, age) * (1.0 - smoothstep(1.7, 2.8, age));
                    float cheer = wave * saturate(_Goal.x * fan.z);
                    float sway = sin(_Time.y * 2.1 + phase);
                    float bounce = abs(sin(age * 6.0));
                    vertex.x += sway * (0.025 + 0.06 * cheer + 0.035 * fan.w);
                    vertex.y += (0.018 + 0.015 * fan.w) * sway
                              + cheer * (0.18 + 0.21 * bounce + 0.1 * fan.w);
                }
                o.position = UnityObjectToClipPos(vertex);
                o.uv = uv;
                o.light = 0.68h + 0.32h * saturate(dot(normal, half3(-0.33h, 0.83h, -0.45h)));
                return o;
            }

            fixed4 frag(Varyings i) : SV_Target
            {
                half3 color = tex2D(_MainTex, i.uv).rgb;
                float swatch = floor(i.uv.x * 16.0);
                if (swatch == 4.0) color = _HomeKit.rgb;
                if (swatch == 5.0) color = _AwayKit.rgb;
                return fixed4(color * i.light, 1.0);
            }
            ENDCG
        }
    }
}
