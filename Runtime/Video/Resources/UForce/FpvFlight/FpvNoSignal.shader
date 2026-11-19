// The FPV video with no signal: Interceptor Drones' static at full loss (EffectsRawImage noise and stripes) under its
// analog interference (FpvSignalRadius). Drawn by FpvVideoNoSignal.Render into a video output when no drone sends a picture.
Shader "Hidden/UForce/FPV Flight/No Signal"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "black" {}
        _Intensity ("Intensity", Range(0, 1)) = 1
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            // integer hash of the analog interference
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "Packages/com.uforce.fpv-flight/Runtime/Video/Shaders/FpvAnalogInterference.hlsl"

            float _Intensity;
            sampler2D _OsdTex;
            float4 _OsdTex_TexelSize;
            float _OsdOn;

            // The widest OSD alpha around a pixel, within a radius in OSD pixels: where the OSD's dark edge goes.
            float FpvOsdEdge(float2 uv, float radius)
            {
                float2 step = _OsdTex_TexelSize.xy * radius;
                float edge = 0.0;
                edge = max(edge, tex2D(_OsdTex, uv + float2(step.x, 0.0)).a);
                edge = max(edge, tex2D(_OsdTex, uv - float2(step.x, 0.0)).a);
                edge = max(edge, tex2D(_OsdTex, uv + float2(0.0, step.y)).a);
                edge = max(edge, tex2D(_OsdTex, uv - float2(0.0, step.y)).a);
                edge = max(edge, tex2D(_OsdTex, uv + step * 0.7071).a);
                edge = max(edge, tex2D(_OsdTex, uv - step * 0.7071).a);
                edge = max(edge, tex2D(_OsdTex, uv + float2(step.x, -step.y) * 0.7071).a);
                edge = max(edge, tex2D(_OsdTex, uv + float2(-step.x, step.y) * 0.7071).a);
                return edge;
            }

            float FpvRand(float2 co)
            {
                return frac(sin(dot(co.xy, float2(12.9898, 78.233))) * 43758.5453);
            }

            fixed4 Frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                // Full loss in FpvVideoCamera: speed 10, stripe frequency 30, stripe intensity 0.1.
                float noise = FpvRand(uv * (_Time.y * 10.0 + 1.0));
                float stripe = saturate(sin(uv.y * 30.0 + _Time.y * 10.0)) * 0.1;
                float3 color = noise + stripe;

                float2 interference = FpvAnalogInterference(uv, 1.0, 60.0);
                color = lerp(color, interference.xxx, interference.y * 0.5);
                color = saturate(color) * _Intensity;

                // The goggles' own OSD over the static: premultiplied alpha, clean and at full brightness, with a dark
                // edge, since white text is lost in bright static.
                float osdOn = saturate(_OsdOn);
                float radius = max(1.5, _OsdTex_TexelSize.w / 540.0);
                float edge = max(FpvOsdEdge(uv, radius), FpvOsdEdge(uv, radius * 2.0) * 0.6);
                color *= 1.0 - 0.9 * edge * osdOn;
                float4 osd = tex2D(_OsdTex, uv) * osdOn;
                color = color * (1.0 - osd.a) + osd.rgb;
                return fixed4(color, 1.0);
            }
            ENDCG
        }
    }
}
