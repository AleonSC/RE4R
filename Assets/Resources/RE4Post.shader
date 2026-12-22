// Film look for the player camera (driven by RE4PostFx): ambient occlusion, bloom, filmic tonemap, colour grade,
// vignette and grain. Works in Gamma and Linear projects: everything below is done on linear colour.
Shader "Hidden/RE4/Post"
{
    Properties { _MainTex ("", 2D) = "black" {} }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex, _BloomTex, _AOTex;
    float4 _MainTex_TexelSize;
    sampler2D_float _CameraDepthTexture;

    float4 _Threshold;      // x: where bloom starts, y: soft knee
    float _Spread;          // blur radius of the bloom upsample
    float4 _AOView;         // xy: tan(half fov) across / up, z: radius (m), w: strength
    float2 _BlurDir;
    float _BloomAmount, _Exposure, _White, _Saturation, _Contrast, _Vignette, _Grain, _Seed, _FogDensity;
    float4 _ShadowTint, _LightTint;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

    v2f vert (appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    float3 ToLinear (float3 c)
    {
        #ifdef UNITY_COLORSPACE_GAMMA
            c = GammaToLinearSpace(c);
        #endif
        return c;
    }

    float Luma (float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

    float Hash (float2 p)
    {
        float3 q = frac(float3(p.xyx) * 0.1031);
        q += dot(q, q.yzx + 33.33);
        return frac((q.x + q.y) * q.z);
    }

    // ---- Bloom ----

    float3 Down (float2 uv)
    {
        float2 d = _MainTex_TexelSize.xy;
        float3 c = tex2D(_MainTex, uv).rgb * 4.0;
        c += tex2D(_MainTex, uv + d * float2(-1, -1)).rgb;
        c += tex2D(_MainTex, uv + d * float2( 1, -1)).rgb;
        c += tex2D(_MainTex, uv + d * float2(-1,  1)).rgb;
        c += tex2D(_MainTex, uv + d * float2( 1,  1)).rgb;
        return c / 8.0;
    }

    float4 fragPrefilter (v2f i) : SV_Target
    {
        float2 d = _MainTex_TexelSize.xy;
        float3 sum = 0;
        float w = 0;
        // Weighting by brightness keeps single hot pixels (specular glints) from flickering.
        for (int k = 0; k < 4; k++)
        {
            float2 o = float2(k & 1, k >> 1) * 2.0 - 1.0;
            float3 c = min(ToLinear(max(tex2D(_MainTex, i.uv + d * o).rgb, 0)), 40);
            float m = max(c.r, max(c.g, c.b));
            float soft = clamp(m - _Threshold.x + _Threshold.y, 0, 2 * _Threshold.y);
            soft = soft * soft / (4 * _Threshold.y + 1e-4);
            c *= max(soft, m - _Threshold.x) / max(m, 1e-4);
            float q = 1.0 / (1.0 + max(c.r, max(c.g, c.b)));
            sum += c * q;
            w += q;
        }
        return float4(sum / w, 1);
    }

    float4 fragDown (v2f i) : SV_Target { return float4(Down(i.uv), 1); }

    // _BloomTex: this level's own image, _MainTex: the wider blur from the level below.
    float4 fragUp (v2f i) : SV_Target
    {
        float2 d = _MainTex_TexelSize.xy * _Spread;
        float3 c = tex2D(_MainTex, i.uv).rgb * 4.0;
        c += tex2D(_MainTex, i.uv + float2(-d.x, 0)).rgb * 2.0;
        c += tex2D(_MainTex, i.uv + float2( d.x, 0)).rgb * 2.0;
        c += tex2D(_MainTex, i.uv + float2(0, -d.y)).rgb * 2.0;
        c += tex2D(_MainTex, i.uv + float2(0,  d.y)).rgb * 2.0;
        c += tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb;
        c += tex2D(_MainTex, i.uv + float2( d.x, -d.y)).rgb;
        c += tex2D(_MainTex, i.uv + float2(-d.x,  d.y)).rgb;
        c += tex2D(_MainTex, i.uv + float2( d.x,  d.y)).rgb;
        return float4(c / 16.0 + tex2D(_BloomTex, i.uv).rgb, 1);
    }

    // ---- Ambient occlusion: soft dark where surfaces meet ----

    float2 DepthUV (float2 uv)
    {
        #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0) uv.y = 1.0 - uv.y;
        #endif
        return uv;
    }

    float EyeZ (float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(DepthUV(uv), 0, 0))); }

    float3 ViewPos (float2 uv, float z) { return float3((uv * 2.0 - 1.0) * _AOView.xy * z, z); }

    float4 fragAO (v2f i) : SV_Target
    {
        float z = EyeZ(i.uv);
        float zCode = saturate(z / 60.0);
        // Not on the weapon in your hands, not in the distance.
        float fade = saturate((z - 0.8) * 2.5) * saturate((55.0 - z) / 15.0);
        if (fade <= 0) return float4(1, zCode, 0, 1);

        float3 p = ViewPos(i.uv, z);
        float2 t = abs(_MainTex_TexelSize.xy) * 2.0;
        float3 r = ViewPos(i.uv + float2(t.x, 0), EyeZ(i.uv + float2(t.x, 0))) - p;
        float3 l = p - ViewPos(i.uv - float2(t.x, 0), EyeZ(i.uv - float2(t.x, 0)));
        float3 u = ViewPos(i.uv + float2(0, t.y), EyeZ(i.uv + float2(0, t.y))) - p;
        float3 b = p - ViewPos(i.uv - float2(0, t.y), EyeZ(i.uv - float2(0, t.y)));
        float3 n = normalize(cross(abs(r.z) < abs(l.z) ? r : l, abs(u.z) < abs(b.z) ? u : b));
        if (dot(n, p) > 0) n = -n;

        float2 rad = min(_AOView.z / (_AOView.xy * z) * 0.5, float2(0.12, 0.2));
        float turn = Hash(floor(i.uv / t)) * 6.2831853;
        float occ = 0;
        const int N = 12;
        for (int k = 0; k < N; k++)
        {
            float f = (k + 0.5) / N, a = turn + k * 2.3999632, s, c;
            sincos(a, s, c);
            float2 q = i.uv + float2(c, s) * f * rad;
            float3 v = ViewPos(q, EyeZ(q)) - p;
            float vv = dot(v, v), R = _AOView.z * _AOView.z;
            float w = saturate(1.0 - vv / R);
            occ += w * w * saturate((dot(v, n) - 0.012 * z * 0.25 - 0.01) / sqrt(vv + 1e-4));
        }
        float ao = saturate(1.0 - occ * _AOView.w * 2.6 / N);
        return float4(lerp(1.0, ao, fade), zCode, 0, 1);
    }

    float4 fragAOBlur (v2f i) : SV_Target
    {
        float2 c = tex2D(_MainTex, i.uv).rg;
        float sum = c.r * 0.3, w = 0.3;
        for (int k = 1; k <= 3; k++)
        {
            float g = 0.3 - k * 0.07;
            for (int s = -1; s <= 1; s += 2)
            {
                float2 q = tex2D(_MainTex, i.uv + _BlurDir * _MainTex_TexelSize.xy * (k * s)).rg;
                float e = g * saturate(1.0 - abs(q.g - c.g) * 60.0 / (0.05 + c.g * 4.0));
                sum += q.r * e;
                w += e;
            }
        }
        return float4(sum / w, c.g, 0, 1);
    }

    // ---- Final image ----

    // Linear in the shadows, long soft shoulder: a torch on a white wall keeps its shape instead of clipping.
    float3 Shoulder (float3 x) { return x * (1.0 + x / (_White * _White)) / (1.0 + x); }

    float4 fragFinal (v2f i) : SV_Target
    {
        float3 c = min(ToLinear(max(tex2D(_MainTex, i.uv).rgb, 0)), 60);

        float2 ao = tex2D(_AOTex, i.uv).rg;
        float lum = Luma(c);
        // Strongest in ambient light and murk-free distance; direct light mostly fills corners in.
        float shade = lerp(ao.r, 1.0, 0.65 * saturate(lum * 1.5));
        c *= lerp(1.0, shade, exp(-_FogDensity * ao.g * 60.0));

        c += tex2D(_BloomTex, i.uv).rgb * _BloomAmount;
        c *= _Exposure;

        // Tonemap: part per channel (hot colours whiten), part on brightness (hue holds)
        float l = max(Luma(c), 1e-5);
        c = lerp(c * (Shoulder(l.xxx) / l), Shoulder(c), 0.65);

        // Grade: tinted shadows and highlights, saturation, contrast around mid grey
        l = Luma(c);
        float hi = smoothstep(0.0, 0.35, l);
        c *= lerp(_ShadowTint.rgb, _LightTint.rgb, hi);
        c = max(lerp(l.xxx, c, _Saturation), 0);

        float2 v = (i.uv - 0.5) * float2(1.05, 1.0);
        c *= 1.0 - _Vignette * smoothstep(0.12, 0.62, dot(v, v) * 1.7);

        float3 g = LinearToGammaSpace(saturate(c));
        g = saturate(lerp(g, g * g * (3.0 - 2.0 * g), _Contrast * smoothstep(0.02, 0.5, Luma(g))));
        // Grain, fading out in the highlights; it also hides banding in the dark.
        float2 px = floor(i.uv * _ScreenParams.xy);
        float n = Hash(px + _Seed * 61.7) + Hash(px + 91.3 + _Seed * 37.1) - 1.0;
        g = saturate(g + n * _Grain * (1.0 - 0.75 * Luma(g)));

        #ifndef UNITY_COLORSPACE_GAMMA
            g = GammaToLinearSpace(g);
        #endif
        return float4(g, 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass { CGPROGRAM   // 0: bright parts, half size
            #pragma vertex vert
            #pragma fragment fragPrefilter
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM   // 1: bloom down
            #pragma vertex vert
            #pragma fragment fragDown
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM   // 2: bloom up
            #pragma vertex vert
            #pragma fragment fragUp
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM   // 3: ambient occlusion
            #pragma vertex vert
            #pragma fragment fragAO
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM   // 4: occlusion blur
            #pragma vertex vert
            #pragma fragment fragAOBlur
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM   // 5: final
            #pragma vertex vert
            #pragma fragment fragFinal
            #pragma target 3.0
            ENDCG }
    }
    Fallback Off
}
