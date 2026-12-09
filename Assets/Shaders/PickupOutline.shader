Shader "Stealth/PickupOutline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (1, 0.88, 0.25, 1)
        _OutlineWidth ("Outline Width", Range(0.001, 0.12)) = 0.028
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On
            ZTest LEqual
            Offset 1, 1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _OutlineWidth;
            fixed4 _OutlineColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 normalOS = normalize(v.normal);
                float4 vertex = v.vertex;
                vertex.xyz += normalOS * _OutlineWidth;
                o.pos = UnityObjectToClipPos(vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return _OutlineColor;
            }
            ENDCG
        }
    }

    FallBack Off
}
