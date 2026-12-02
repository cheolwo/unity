// 홍달 · Synty 아틀라스(차 · 사람)를 디오라마 빛에 맞춰 그린다(2026-12-01). 해 방향은 굽기 도구의 TO_LIGHT와 같다. 인스턴싱.
Shader "Hongdal/Synty"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float light : TEXCOORD1; };
            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                float3 n = normalize(UnityObjectToWorldNormal(v.normal));
                float3 l = normalize(float3(-0.56, 0.75, -0.22));
                o.light = 0.56 + 0.44 * saturate(dot(n, l)) + 0.05 * n.y;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                c.rgb *= i.light;
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
