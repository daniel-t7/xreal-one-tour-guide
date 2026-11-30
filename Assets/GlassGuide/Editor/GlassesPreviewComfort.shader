Shader "Hidden/GlassGuide/GlassesPreviewComfort"
{
    Properties
    {
        _Color ("Color", Color) = (0.31, 0.88, 0.8, 0.35)
        _Rect ("Rect", Vector) = (0.18, 0.18, 0.64, 0.64)
        _Thickness ("Thickness", Float) = 0.0025
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float4 _Rect;
            float _Thickness;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 minCorner = _Rect.xy;
                float2 maxCorner = _Rect.xy + _Rect.zw;
                bool inside = all(i.uv >= minCorner) && all(i.uv <= maxCorner);
                bool edge = inside && (
                    i.uv.x <= minCorner.x + _Thickness ||
                    i.uv.x >= maxCorner.x - _Thickness ||
                    i.uv.y <= minCorner.y + _Thickness ||
                    i.uv.y >= maxCorner.y - _Thickness);
                return edge ? _Color : fixed4(0f, 0f, 0f, 0f);
            }
            ENDCG
        }
    }
}
