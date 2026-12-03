Shader "ShiftRush/Print Photo Blur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Photo", 2D) = "white" {}
        _Blur ("Blur radius", Range(0, 0.03)) = 0.0045
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct input { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct varying { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Blur;
            varying vert(input i)
            {
                varying o;
                o.position = UnityObjectToClipPos(i.vertex);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }
            fixed4 frag(varying i) : SV_Target
            {
                float2 d = float2(_Blur, _Blur * _MainTex_TexelSize.z / _MainTex_TexelSize.w);
                fixed4 c = tex2D(_MainTex, i.uv) * 4;
                c += tex2D(_MainTex, i.uv + float2(d.x, 0)) * 2;
                c += tex2D(_MainTex, i.uv - float2(d.x, 0)) * 2;
                c += tex2D(_MainTex, i.uv + float2(0, d.y)) * 2;
                c += tex2D(_MainTex, i.uv - float2(0, d.y)) * 2;
                c += tex2D(_MainTex, i.uv + d);
                c += tex2D(_MainTex, i.uv - d);
                c += tex2D(_MainTex, i.uv + float2(d.x, -d.y));
                c += tex2D(_MainTex, i.uv + float2(-d.x, d.y));
                return c * (1.0 / 16.0) * i.color;
            }
            ENDCG
        }
    }
}
