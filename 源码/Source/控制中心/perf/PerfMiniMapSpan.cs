// 小地图（AlwaysMiniMap，装成 Mods\ZZZZ_左上角小地图）在屏幕上的实际矩形。
// 目的：帧率条要与小地图同宽、贴在小地图上边，就得知道小地图在哪、多大。
// Xui 渲染方式下：位置/大小以 Config\XUi\windows.xml 的 windowMiniMap 为准；
// 读不到就退回它 config.xml 里的 OffsetX / OffsetY / Size / ScaleWithResolution。
// 开机读一次缓存；面板上有按钮可以重新读。
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Hub.Perf
{
    internal static class PerfMiniMapSpan
    {
        // 小地图 mod 的目录名（2026-10 整合后小地图已并入 ZZ_界面显示；其余为历史/兼容名字）
        private static readonly string[] ModNames = new string[]
        {
            "ZZ_界面显示", "ZZZZ_左上角小地图", "ZZZ_左上角小地图", "ZZZZ_AlwaysMiniMap", "AlwaysMiniMap"
        };

        private static bool _tried;
        private static float _x, _y, _w, _h;
        private static float _scale = 1f;
        private static string _source = "默认值";
        private static string _folder = "";

        internal static string Source { get { return _source; } }
        internal static string Folder { get { return _folder; } }
        internal static float Scale { get { return _scale; } }

        /// <summary>拿到小地图的屏幕矩形（左上角原点、像素）。读不到配置就用默认值。</summary>
        internal static bool TryGet(out float _ox, out float _oy, out float _ow, out float _oh)
        {
            if (!_tried) { _tried = true; Load(); }
            _ox = _x;
            _oy = _y;
            _ow = _w;
            _oh = _h;
            return _w > 16f;
        }

        /// <summary>让小地图下次询问时重新读配置（面板上改了 config.xml 后用）。</summary>
        internal static void Forget()
        {
            _tried = false;
        }

        /// <summary>面板按钮用：立刻重读一次小地图配置。</summary>
        internal static void Reload()
        {
            Forget();
            float x, y, w, h;
            TryGet(out x, out y, out w, out h);
        }

        private static void Load()
        {
            // 默认值与小地图 mod 的出厂配置一致：左上角 10,10，320 像素，跟着分辨率放大
            float size = 320f;
            float offX = 10f;
            float offY = 10f;
            bool scaleWith = true;
            float winW = 0f;
            float winH = 0f;
            bool haveWindow = false;
            _source = "默认值（没找到小地图配置）";
            _folder = "";

            try
            {
                string mods = Path.Combine(Application.dataPath, "..", "Mods");
                for (int i = 0; i < ModNames.Length; i++)
                {
                    string dir = Path.Combine(mods, ModNames[i]);
                    string cfg = Path.Combine(dir, "config.xml");
                    if (!File.Exists(cfg)) continue;
                    string raw = File.ReadAllText(cfg, Encoding.UTF8);
                    offX = PerfOverlayLayout.ReadNumber(raw, "OffsetX", offX);
                    offY = PerfOverlayLayout.ReadNumber(raw, "OffsetY", offY);
                    size = PerfOverlayLayout.ReadNumber(raw, "Size", size);
                    scaleWith = PerfOverlayLayout.ReadFlag(raw, "ScaleWithResolution", scaleWith);
                    _folder = ModNames[i];
                    _source = ModNames[i] + "\\config.xml";

                    // 关键：Xui 渲染方式下，小地图窗口的位置/大小其实是
                    // Config\XUi\windows.xml 说了算（config.xml 的 OffsetX/OffsetY 只管
                    // 自绘的 Overlay 模式），所以能读到窗口定义就以它为准。
                    string win = Path.Combine(dir, "Config", "XUi", "windows.xml");
                    if (File.Exists(win))
                    {
                        string wraw = File.ReadAllText(win, Encoding.UTF8);
                        float wx, wy, ww, wh;
                        if (PerfOverlayLayout.ReadWindowRect(wraw, "windowMiniMap", out wx, out wy, out ww, out wh))
                        {
                            offX = wx;
                            offY = wy;
                            winW = ww;
                            winH = wh;
                            haveWindow = true;
                            _source = ModNames[i] + "\\Config\\XUi\\windows.xml";
                        }
                    }
                    break;
                }
            }
            catch (Exception)
            {
                // 读配置失败不该影响帧率条显示，用默认值继续
            }

            float scale = scaleWith ? Mathf.Max(1f, Screen.height / 1080f) : 1f;
            _scale = scale;
            _x = offX * scale;
            _y = offY * scale;
            if (haveWindow && winW > 16f)
            {
                // windows.xml 给的是整个窗口（已经含每边 4 像素边框）
                _w = winW * scale;
                _h = winH * scale;
            }
            else
            {
                // config.xml 只给贴图尺寸，窗口 = 贴图 Size + 每边 4 像素边框；NGUI 按屏幕高度整体缩放
                _w = (size + 8f) * scale;
                _h = _w;
            }
        }
    }
}
