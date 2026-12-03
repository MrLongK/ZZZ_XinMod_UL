// Xin/ScopeNvComposite —— 单相机「圈内夜视近似、圈外原画面」合成（内置渲染管线全屏 Pass）
// 用途：BepInEx 插件在玩家相机的 OnRenderImage 里 Graphics.Blit(src, dst, this_mat)
//      · _MainTex = 当前画面（src）
//      · _MaskTex = 圆形遮罩（alpha=1 表示"圈内"）
// 说明：这是"屏幕空间近似"的夜视（提亮 + 去饱和 + 冷绿色调），不是引擎的光照级 NV。
Shader "Xin/ScopeNvComposite"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
        _MaskTex ("Circle Mask", 2D) = "black" {}
        _Brightness ("Brightness", Float) = 2.2
        _Desat ("Desaturate", Float) = 0.8
        _Tint ("Tint", Color) = (0.72, 1.0, 0.78, 1.0)
    }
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
            sampler2D _MaskTex;
            float _Brightness;
            float _Desat;
            float4 _Tint;

            float4 frag (v2f_img i) : SV_Target
            {
                float4 base = tex2D(_MainTex, i.uv);
                float lum = dot(base.rgb, float3(0.299, 0.587, 0.114));
                float3 grey = lum * _Tint.rgb;
                float3 nv = saturate(grey * _Brightness);
                float m = tex2D(_MaskTex, i.uv).a;   // 1 = 圈内
                float3 outc = lerp(base.rgb, nv, saturate(m));
                return float4(outc, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
