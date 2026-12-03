Shader "Hidden/ShiftRush/Track Photo Print"
{
    Properties { _MainTex ("Photo", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 d = abs(_MainTex_TexelSize.xy) * 1.5;
                fixed4 c = tex2D(_MainTex, i.uv) * 4;
                c += tex2D(_MainTex, i.uv + float2(d.x, 0)) * 2;
                c += tex2D(_MainTex, i.uv - float2(d.x, 0)) * 2;
                c += tex2D(_MainTex, i.uv + float2(0, d.y)) * 2;
                c += tex2D(_MainTex, i.uv - float2(0, d.y)) * 2;
                c += tex2D(_MainTex, i.uv + d);
                c += tex2D(_MainTex, i.uv - d);
                c += tex2D(_MainTex, i.uv + float2(d.x, -d.y));
                c += tex2D(_MainTex, i.uv + float2(-d.x, d.y));
                return c * (0.86 / 16.0) + fixed4(.028, .012, .008, .14);
            }
            ENDCG
        }
    }
}
