Shader "ShiftRush/Story Intro Frame"
{
    Properties
    {
        _MainTex ("Subject silhouette", 2D) = "black" {}
        _Thickness ("Frame thickness", Float) = 0.125
        _Slope ("Diagonal rise", Float) = 0.34
        _Accent ("Diagonal accent", Color) = (1,0.1,0.05,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Matte"
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.pos = TransformObjectToHClip(p.xyz);
                o.uv = uv;
                return o;
            }
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _Thickness, _Slope;
            half4 _Accent;
            half4 frag(V i) : SV_Target
            {
                float2 uv = i.uv;
                float shift = (uv.x - .5) * _Slope;
                float edge = max(_Thickness + shift - uv.y, uv.y - (1 - _Thickness + shift));
                float border = smoothstep(-fwidth(edge), fwidth(edge), edge);
                float ink = 1 - saturate(abs(edge) * 550);
                float2 maskUV = uv;
                #if UNITY_UV_STARTS_AT_TOP
                    maskUV.y = 1 - maskUV.y;
                #endif
                float cutout = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, maskUV).a;
                return half4(_Accent.rgb * ink * _Accent.a, border * (1 - cutout));
            }
            ENDHLSL
        }
    }
}
