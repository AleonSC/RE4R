// Soft light in the air: adds its colour x texture alpha, fades into the haze and close to the camera.
Shader "RE4/Glow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 0.2)
        _MainTex ("Shape (alpha)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST, _Color;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 tint : COLOR;
                float eye : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.tint = v.color * _Color;
                o.eye = -UnityObjectToViewPos(v.vertex.xyz).z;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float a = tex2D(_MainTex, i.uv).a * i.tint.a * saturate((i.eye - 0.3) / 1.5);
                float4 c = float4(i.tint.rgb * a, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, float4(0, 0, 0, 0));
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
