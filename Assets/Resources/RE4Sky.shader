// Sky for both times of day (set up by RE4TimeOfDay): gradient, drifting clouds lit from behind by the sun or moon,
// the disc itself, and stars. The horizon colour matches the fog, so far streets melt into it.
Shader "RE4/Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.01, 0.015, 0.03, 1)
        _Horizon ("Horizon", Color) = (0.05, 0.07, 0.1, 1)
        _CloudLit ("Cloud, lit", Color) = (0.2, 0.25, 0.33, 1)
        _CloudDark ("Cloud, dark", Color) = (0.03, 0.04, 0.06, 1)
        _Disc ("Sun / moon", Color) = (0.9, 0.95, 1, 1)
        _DiscDir ("Direction to it", Vector) = (0.3, 0.5, 0.5, 0)
        _DiscSize ("Radius (radians)", Float) = 0.03
        _DiscPower ("Brightness", Float) = 2
        _Glow ("Glow round it", Float) = 0.6
        _Cover ("Cloud cover", Range(0, 1)) = 0.5
        _Stars ("Stars", Float) = 1
        _Craters ("Moon markings", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Zenith, _Horizon, _CloudLit, _CloudDark, _Disc, _DiscDir;
            float _DiscSize, _DiscPower, _Glow, _Cover, _Stars, _Craters;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float3 Lin (float4 c)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                    return GammaToLinearSpace(c.rgb);
                #else
                    return c.rgb;
                #endif
            }

            float Hash (float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm (float2 p)
            {
                float s = 0, a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    s += Noise(p) * a;
                    p = float2(p.x * 1.6 + p.y * 1.2, p.y * 1.6 - p.x * 1.2) + 17.3;
                    a *= 0.5;
                }
                return s / 0.96875;
            }

            float Cover (float2 p) { return smoothstep(1.0 - _Cover, 1.45 - _Cover * 0.8, Fbm(p) * 1.35); }

            float Stars (float3 d)
            {
                // Cells on the cube face the direction falls on
                float3 a = abs(d);
                float2 p = a.y >= a.x && a.y >= a.z ? d.xz / a.y : a.x >= a.z ? d.zy / a.x + 7.0 : d.xy / a.z + 13.0;
                p *= 90.0;
                float2 id = floor(p), f = frac(p) - 0.5;
                float h = Hash(id);
                if (h < 0.93) return 0;
                float2 o = (float2(Hash(id + 3.1), Hash(id + 7.7)) - 0.5) * 0.6;
                float size = 0.10 + 0.06 * Hash(id + 1.3);
                return smoothstep(size, 0.0, length(f - o)) * pow((h - 0.93) / 0.07, 3.0);
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir), sun = normalize(_DiscDir.xyz);
                float up = max(d.y, 0.0);
                float3 horizon = Lin(_Horizon), disc = Lin(_Disc);
                float3 sky = lerp(horizon, Lin(_Zenith), 1.0 - pow(1.0 - up, 3.0));

                float s = dot(d, sun);
                float ang = acos(clamp(s, -1.0, 1.0));
                float near = exp(-ang * 7.0), wide = exp(-ang * 2.2);

                // Two sheets of cloud on a flat ceiling, drifting; edges toward the light glow.
                float2 p = d.xz / (up + 0.12);
                float t = _Time.y * 0.006;
                float c = Cover(p * 0.55 + float2(t, t * 0.4));
                c = saturate(c + 0.35 * Cover(p * 1.7 + float2(t * 2.1, -t) + 40.0));
                float2 toward = normalize(sun.xz + 1e-4) * 0.35;
                float edge = saturate(c - Cover((p + toward) * 0.55 + float2(t, t * 0.4)) * 0.75);
                float far = smoothstep(0.0, 0.22, up);   // clouds thin into the haze at the horizon
                c *= far;

                // The light in the sky
                float moon = smoothstep(_DiscSize, _DiscSize * 0.93, ang);
                float3 face = disc;
                if (_Craters > 0.0 && moon > 0.0)
                {
                    float3 rx = normalize(cross(float3(0, 1, 0), sun)), ry = cross(sun, rx);
                    float2 q = float2(dot(d, rx), dot(d, ry)) / _DiscSize;
                    face *= lerp(1.0, (0.55 + 0.6 * smoothstep(0.3, 0.65, Fbm(q * 1.6 + 5.0))) * (0.55 + 0.45 * sqrt(saturate(1.0 - dot(q, q)))), _Craters);
                }
                float3 col = sky;
                col += Stars(d) * _Stars * smoothstep(0.02, 0.35, up) * (1.0 - moon) * (1.0 - wide * 0.8);
                col = lerp(col, face * _DiscPower, moon);
                col += disc * _Glow * (near * 0.5 + wide * 0.12);

                float3 cloud = lerp(Lin(_CloudDark), Lin(_CloudLit), saturate(edge * 0.8 + wide * 0.75));
                cloud += disc * _Glow * near * 0.9 * (1.0 - c * 0.6);
                col = lerp(col, cloud, c * lerp(0.94, 0.8, near));

                col = lerp(horizon, col, smoothstep(-0.02, 0.10, d.y));   // below and at the horizon: just haze
                #ifdef UNITY_COLORSPACE_GAMMA
                    col = LinearToGammaSpace(col);
                #endif
                return float4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
