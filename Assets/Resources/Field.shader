Shader "FluxSwarm/Field"
{
    Properties { _MainTex ("Alpha mask", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct V { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct F { float4 vertex : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            F vert(V v) { F o; o.vertex = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv=v.uv; return o; }
            fixed4 frag(F i) : SV_Target { i.color.a *= tex2D(_MainTex,i.uv).a; return i.color; }
            ENDCG
        }
    }
}
