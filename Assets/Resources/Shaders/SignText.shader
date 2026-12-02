// 标牌文字专用：比 GUI/Text Shader 多一个 ZTest LEqual，
// 文字会被墙、柜子等实体正确遮挡，不再隔墙可见。
// 仍然不受光照（暗走廊里保持可读），用顶点色上色。
Shader "Maze/SignText"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 动态字体图集只有 alpha 有意义，颜色由 TextMesh 顶点色决定
                fixed a = tex2D(_MainTex, i.uv).a;
                fixed4 c = i.color;
                c.a *= a;
                return c;
            }
            ENDCG
        }
    }

    Fallback "GUI/Text Shader"
}
