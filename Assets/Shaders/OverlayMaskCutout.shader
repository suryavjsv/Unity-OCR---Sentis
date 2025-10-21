Shader "UI/OverlayMaskCutout"
{
    Properties
    {
        _Color("Tint", Color) = (0,0,0,0.6)
        _Rect("Cutout Rect", Vector) = (0.5,0.5,0.3,0.1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t { float4 vertex : POSITION; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            fixed4 _Color;
            float4 _Rect; // x=centerX, y=centerY, z=halfWidth, w=halfHeight

            v2f vert(appdata_t v) { v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

            fixed4 frag(v2f i) : SV_Target
            {
                // normalized UV 0..1
                float2 uv = i.uv;
                // rectangle bounds
                float2 minR = float2(_Rect.x - _Rect.z, _Rect.y - _Rect.w);
                float2 maxR = float2(_Rect.x + _Rect.z, _Rect.y + _Rect.w);

                // check if inside the hole
                bool inside = (uv.x > minR.x && uv.x < maxR.x && uv.y > minR.y && uv.y < maxR.y);
                if (inside) discard; // make transparent hole

                return _Color;
            }
            ENDCG
        }
    }
}
