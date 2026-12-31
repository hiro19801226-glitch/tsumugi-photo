// つむぎ撮影の背景。画面の下から上へ、2色をなめらかにつなぐ。
// 撮影用カメラの Skybox にだけ使う。シーンのスカイボックスは変えない。
Shader "Hidden/TsumugiPhoto/Background"
{
    Properties
    {
        _TopColor ("Top", Color) = (1, 1, 1, 1)
        _BottomColor ("Bottom", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _TopColor;
            fixed4 _BottomColor;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screen : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = saturate(i.screen.y / i.screen.w);
                #ifdef UNITY_COLORSPACE_GAMMA
                    float3 c = lerp(_BottomColor.rgb, _TopColor.rgb, t);
                #else
                    // Linear のプロジェクトでも、Gamma と同じ見た目のつながり方にする
                    float3 c = GammaToLinearSpace(lerp(LinearToGammaSpace(_BottomColor.rgb), LinearToGammaSpace(_TopColor.rgb), t));
                #endif
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
