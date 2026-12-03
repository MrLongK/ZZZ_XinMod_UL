// v2.9.7：页签图标（程序生成纹理 + GUI.color 上色，与 HubUi.RoundTex / RingTex 同一套路）。
//
// 为什么不放图标文件：本模组只打包 DLL，不额外分发 png/资源包；所有图案在内存里画成
// 32 位 alpha 纹理（白 alpha + 上色），既不需要美术资源，也不受 DPI 缩放影响（绘制时再拉伸到 28px）。
//
// 图标语义（任务书未指定，按页签含义自拟）：
//   0 仓库网络   = 集装箱分格（4 格箱体 + 中缝）
//   1 银行       = 硬币轮廓（圆环）+ 中间横槽
//   2 生涯       = 五角星（实心）
//   3 性能       = 仪表半圆 + 指针
//   4 开关与热键 = 拨杆槽 + 圆钮
//   5 音量       = 喇叭 + 两道声波弧
//   6 日志       = 纸页 + 3 横线
//   7 传送网络   = 拱门 + 向右箭头
//   8 矿脉指南针 = 圆盘 + 菱形指北针
//   9 宠物护卫   = 脚垫三角 + 3 条趾线（唯一按风格指南 §3 的 28px 画布 / 线宽 2 / ≤3 图元 / 线间距 ≥3px 画的「线性细描」图标，
//                  见 Specs\ui_style_guide.md §3；前 9 枚是 v2.9.7 的解析体块，线宽/留白复核在 Phase 3 后续批次做）
//
// 每种图案都是一个 Inside(kind,u,v) 解析判定（真=该点属于图案），
// 归一化坐标 [-1,1]，用 4×4 超采样求覆盖率生成反锯齿 alpha，再由 Icon() 一次性画到矩形里。
using System;
using UnityEngine;

namespace Hub.Ui
{
    public enum HubIcon
    {
        StorageNet = 0,   // 仓库网络：集装箱分格
        Bank = 1,         // 银行：硬币 + 横槽
        Career = 2,       // 生涯：五角星
        Performance = 3,  // 性能：仪表 + 指针
        Switches = 4,     // 开关与热键：拨杆 + 圆钮
        Volume = 5,       // 音量：喇叭 + 声波
        Log = 6,          // 日志：纸页 + 横线
        Waystone = 7,     // 传送网络：拱门 + 箭头
        Compass = 8,      // 矿脉指南针：圆盘 + 指北针
        Pet = 9           // 宠物护卫：脚垫三角 + 3 条趾线
    }

    public static class HubIcons
    {
        private const int Size = 40;          // 纹理边长（绘制时缩到 28px，留 1.4 倍余量够反锯齿）
        private static readonly Texture2D[] s_tex = new Texture2D[10];   // v2.9.9：+ Pet
        private static bool s_ready;

        /// <summary>按页签序号取图标（越界返回 StorageNet，绝不抛异常）。</summary>
        public static HubIcon Of(int tab)
        {
            if (tab < 0 || tab > 9) return HubIcon.StorageNet;   // v2.9.9：0..9 共 10 枚
            return (HubIcon)tab;
        }

        /// <summary>把图案画进矩形（内部自动拉伸到缩放后的像素尺寸）。</summary>
        public static void Icon(HubIcon kind, Rect r, Color c)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            Texture2D t = Tex(kind);
            if (t == null) return;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        private static Texture2D Tex(HubIcon kind)
        {
            int i = (int)kind;
            if (i < 0 || i >= s_tex.Length) return null;
            if (s_ready && s_tex[i] != null) return s_tex[i];
            try
            {
                s_tex[i] = Build(i);
                s_ready = true;
                return s_tex[i];
            }
            catch (Exception) { return null; }   // 图形生成失败也绝不把异常抛到绘制路径
        }

        private static Texture2D Build(int kind)
        {
            Texture2D t = new Texture2D(Size, Size, TextureFormat.ARGB32, false);
            Color32[] px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float cov = 0f;
                    for (int sy = 0; sy < 4; sy++)
                    {
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float u = ((x + (sx + 0.5f) * 0.25f) / Size) * 2f - 1f;
                            float v = ((y + (sy + 0.5f) * 0.25f) / Size) * 2f - 1f;
                            cov += Inside(kind, u, -v) ? 1f : 0f;   // 纹理 y 轴朝上 ⇒ 采样时取反
                        }
                    }
                    cov /= 16f;
                    byte a = (byte)(Mathf.Clamp01(cov) * 255f);
                    px[y * Size + x] = new Color32(255, 255, 255, a);
                }
            }
            t.SetPixels32(px);
            t.Apply();
            t.hideFlags = HideFlags.HideAndDontSave;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        /// <summary>图案解析式：u,v 是归一化到 [-1,1] 的坐标（v 向上为正）。返回 true 表示该点属于图案。</summary>
        private static bool Inside(int kind, float u, float v)
        {
            switch (kind)
            {
                case 0:   // 仓库：三摞货格（库房剖面）—— 一个外框 + 两道横隔，共 3 图元，线条同宽
                    {
                        float ax = Mathf.Abs(u), ay = Mathf.Abs(v);
                        if (ax > 0.66f || ay > 0.66f) return false;
                        if (Mathf.Max(ax, ay) >= 0.54f) return true;           // 图元 1：外框
                        if (Mathf.Abs(ay - 0.18f) <= 0.06f) return true;       // 图元 2：上横隔
                        return Mathf.Abs(ay + 0.18f) <= 0.06f;                 // 图元 3：下横隔
                    }
                case 1:   // 硬币：外圆环 + 中心实心点 + 方孔标记（3 图元，和仓库的矩形撇清）
                    {
                        float d = Mathf.Sqrt(u * u + v * v);
                        if (Mathf.Abs(d - 0.68f) <= 0.12f) return true;        // 图元 1：外圆环
                        if (d <= 0.16f) return true;                           // 图元 2：中心点
                        return Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) >= 0.3f && Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) <= 0.4f; // 图元 3：方框（四边，0 角方孔）
                    }
                case 2:   // 五角星：只画空心轮廓（中心留空，和外框/圆环类图案区分得开）
                    {
                        float ang = Mathf.Atan2(v, u) + Mathf.PI * 0.5f;   // 让一个角朝上
                        float r = Mathf.Sqrt(u * u + v * v);
                        float seg = Mathf.PI * 2f / 5f;
                        float k = ang - seg * Mathf.Floor((ang + seg * 0.5f) / seg);
                        float lim = 0.86f * Mathf.Cos(Mathf.PI / 5f) / Mathf.Max(0.2f, Mathf.Cos(k));
                        return r >= Mathf.Min(0.86f, lim) - 0.13f && r <= Mathf.Min(0.86f, lim);
                    }
                case 3:   // 仪表：上半圆弧 + 指针 + 轴心
                    {
                        float d = Mathf.Sqrt(u * u + v * v);
                        if (v >= -0.05f && Mathf.Abs(d - 0.76f) <= 0.1f) return true;
                        if (Mathf.Abs(v) <= 0.06f && Mathf.Abs(u) <= 0.1f) return true;
                        return u >= 0f && v >= 0f && d <= 0.7f && Mathf.Abs(u * 0.6f + v * 0.8f) <= 0.055f;
                    }
                case 4:   // 拨杆槽（左侧实心 + 右侧空心槽）+ 圆钮（右侧实心圆）
                    {
                        if (Mathf.Abs(v) <= 0.13f && u >= -0.84f && u <= 0.84f)
                        {
                            bool inKnob = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + v * v) <= 0.32f;
                            if (!inKnob) return true;                          // 槽体（圆钮位置挖空）
                        }
                        return Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + v * v) <= 0.3f;
                    }
                case 5:   // 喇叭 + 两道声波弧
                    {
                        bool cone = u >= -0.85f && u <= -0.1f && Mathf.Abs(v) <= 0.12f + (u + 0.85f) * 0.85f;
                        if (cone) return true;
                        float d = Mathf.Sqrt((u + 0.1f) * (u + 0.1f) + v * v);
                        if (Mathf.Abs(d - 0.42f) <= 0.075f && u > -0.1f && u <= 0.32f) return true;
                        return Mathf.Abs(d - 0.72f) <= 0.075f && u > -0.1f && u <= 0.62f;
                    }
                case 6:   // 纸页：外框 + 3 条横线
                    {
                        float ax = Mathf.Abs(u), ay = Mathf.Abs(v);
                        if (ax > 0.58f || ay > 0.76f) return false;
                        if (ax >= 0.46f || ay >= 0.64f) return true;                 // 页框
                        for (int i = 0; i < 3; i++)                                   // 三条横线（去掉 u 越界的情况）
                            if (Mathf.Abs(v - (0.34f - (float)i * 0.34f)) <= 0.055f && ax <= 0.3f) return true;
                        return false;
                    }
                case 7:   // 拱门 + 向右箭头
                    {
                        float d = Mathf.Sqrt(u * u + (v - 0.12f) * (v - 0.12f));
                        if (d <= 0.72f && d >= 0.5f && v >= 0.12f) return true;                     // 拱
                        if (Mathf.Abs(Mathf.Abs(u) - 0.61f) <= 0.11f && v >= -0.72f && v <= 0.12f) return true;   // 立柱
                        if (u >= -0.1f && u <= 0.6f && Mathf.Abs(v + 0.4f) <= 0.07f) return true;   // 箭杆
                        return u >= 0.45f && u <= 0.88f && Mathf.Abs(v + 0.4f) <= (0.9f - u);        // 箭头
                    }
                case 8:   // 矿脉指南针：圆盘 + 菱形指北针
                    {
                        float d = Mathf.Sqrt(u * u + v * v);
                        if (Mathf.Abs(d - 0.82f) <= 0.1f) return true;
                        return Mathf.Abs(u) / 0.2f + Mathf.Abs(v) / 0.7f <= 1f;
                    }
                default:  // 9 宠物护卫：脚垫三角 + 3 条趾线（风格指南 §3 线性细描：28 设计 px 画布、线宽 2、只用描边不用面）
                    {
                        const float halo = 0.036f;                            // 1 设计 px = 2/28 ≈ 0.0714（[-1,1] 横跨 28px），2px 描边每侧 1px
                        if (v >= -0.55f && v <= -0.55f + halo && Mathf.Abs(u) <= 0.57f) return true;   // 图元 1 的底线（2px 粗）
                        float ty = (0.24f - v) / 0.79f;                       // 0 = 顶点，1 = 底边（上窄下宽）
                        if (ty >= 0f && ty <= 1f && Mathf.Abs(u) <= 0.6f * ty)
                            return true;
                        // 图元 2：3 条趾线（竖线，自三角顶点上方 3px 呼吸位起，最短 3px、间距 3px）
                        for (int i = 0; i < 3; i++)
                        {
                            float cx = (float)(i - 1) * 0.4f;                  // 横坐标 -0.4 / 0 / +0.4 ⇒ 相邻间距 0.4 ≈ 5.6px
                            float top = 0.62f - 0.09f * Mathf.Abs((float)(i - 1));   // 中间略长（0.62 / 0.53）
                            if (Mathf.Abs(u - cx) <= 0.085f && v >= 0.3f && v <= top) return true;
                        }
                        return false;
                    }
            }
        }
    }
}
