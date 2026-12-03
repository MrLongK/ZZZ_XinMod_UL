// 帧率条摆位（纯逻辑，不依赖 Unity，离线单测能直接测）：
//   · 文字永远居中 —— 这是画的时候的事，这里只算矩形
//   · 「小地图上方 / 小地图下方」两个锚点：帧率条与小地图【同宽】、左右边缘对齐，
//     紧贴小地图的上边/下边（留 4 像素缝），所以看起来像小地图的标题栏。
//   · 其余锚点（左上/正上/右上/左下/正下/右下）保持固定宽度，跟小地图无关。
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Hub.Perf
{
    internal static class PerfOverlayLayout
    {
        internal const float BarHeight = 26f;      // 帧率条高度（像素）
        internal const float BarWidth = 430f;      // 不跟小地图时的固定宽度
        internal const float MinBarWidth = 220f;   // 小地图宽度异常时的下限
        internal const float Gap = 4f;             // 与小地图之间的缝
        internal const float Edge = 14f;           // 贴屏幕边时的留白

        internal const string AnchorMiniMapAbove = "小地图上方";
        internal const string AnchorMiniMapBelow = "小地图下方";

        internal static bool IsCustom(string _anchor)
        {
            return Same(_anchor, "Custom");
        }

        internal static bool IsMiniMapAbove(string _anchor)
        {
            return Same(_anchor, AnchorMiniMapAbove) || Same(_anchor, "MiniMapAbove");
        }

        internal static bool IsMiniMapBelow(string _anchor)
        {
            return Same(_anchor, AnchorMiniMapBelow) || Same(_anchor, "MiniMapBelow");
        }

        internal static bool IsMiniMapAnchor(string _anchor)
        {
            return IsMiniMapAbove(_anchor) || IsMiniMapBelow(_anchor);
        }

        private static bool Same(string _text, string _want)
        {
            if (_text == null) return false;
            return string.Equals(_text.Trim(), _want, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 算出帧率条的屏幕位置（左上角为原点，单位像素）。宽度不再在这里算 ——
        /// 由调用方按文本内容实测后传入 _barW（「宽度随内容自适应」）。
        /// _mmOk=false 表示读不到小地图的位置与大小，此时按普通锚点摆放。
        /// </summary>
        internal static void Place(string _anchor, float _screenW, float _screenH, float _barW,
                                   bool _mmOk, float _mmX, float _mmY, float _mmW, float _mmH,
                                   float _offX, float _offY,
                                   out float _x, out float _y)
        {
            float x, y;

            if (IsCustom(_anchor))
            {
                // 拖动摆过位置：两个偏移量就是绝对坐标；宽度由内容决定
                x = _offX;
                y = _offY;
            }
            else if (IsMiniMapAbove(_anchor) && _mmOk)
            {
                // 左边缘对齐小地图左边、紧贴上方，保留「标题栏」观感
                x = _mmX;
                y = _mmY - BarHeight - Gap;
            }
            else if (IsMiniMapBelow(_anchor) && _mmOk)
            {
                x = _mmX;
                y = _mmY + _mmH + Gap;
            }
            else
            {
                if (Same(_anchor, "TopLeft")) { x = Edge; y = Edge; }
                else if (Same(_anchor, "TopRight")) { x = _screenW - _barW - Edge; y = Edge; }
                else if (Same(_anchor, "BottomLeft")) { x = Edge; y = _screenH - BarHeight - Edge; }
                else if (Same(_anchor, "BottomCenter")) { x = (_screenW - _barW) * 0.5f; y = _screenH - BarHeight - Edge; }
                else if (Same(_anchor, "BottomRight")) { x = _screenW - _barW - Edge; y = _screenH - BarHeight - Edge; }
                else { x = (_screenW - _barW) * 0.5f; y = Edge; }   // TopCenter
            }
            x += _offX;
            y += _offY;

            x = Clamp(x, 0f, Max(0f, _screenW - _barW));
            y = Clamp(y, 0f, Max(0f, _screenH - BarHeight));
            _x = x;
            _y = y;
        }

        private static float Clamp(float _v, float _min, float _max)
        {
            if (_v < _min) return _min;
            if (_v > _max) return _max;
            return _v;
        }

        private static float Max(float _a, float _b)
        {
            return _a > _b ? _a : _b;
        }

        // 小地图 config.xml 的读取（小地图 mod 的位置/大小就写在里面）

        internal static float ReadNumber(string _raw, string _key, float _def)
        {
            if (string.IsNullOrEmpty(_raw) || string.IsNullOrEmpty(_key)) return _def;
            Match m = Regex.Match(_raw, "<" + _key + "\\s*>\\s*([-+0-9.eE]+)\\s*<\\s*/\\s*" + _key + "\\s*>");
            if (!m.Success) return _def;
            float v;
            if (float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return _def;
        }

        internal static bool ReadFlag(string _raw, string _key, bool _def)
        {
            if (string.IsNullOrEmpty(_raw) || string.IsNullOrEmpty(_key)) return _def;
            Match m = Regex.Match(_raw, "<" + _key + "\\s*>\\s*([A-Za-z]+)\\s*<\\s*/\\s*" + _key + "\\s*>");
            if (!m.Success) return _def;
            string v = m.Groups[1].Value;
            if (string.Equals(v, "true", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(v, "false", StringComparison.OrdinalIgnoreCase)) return false;
            return _def;
        }

        /// <summary>
        /// 从 Config/XUi/windows.xml 里读某个窗口的真实位置与大小（UI 单位，1080p 基准）。
        /// 只认 anchor="LeftTop" 且 pos 的 y 写成负数（往下）的窗口 —— 小地图就是这种；
        /// 读不到或格式不认识时返回 false，调用方自然退回 config.xml 的 OffsetX/OffsetY。
        /// </summary>
        internal static bool ReadWindowRect(string _raw, string _windowName,
            out float _x, out float _y, out float _w, out float _h)
        {
            _x = 0f; _y = 0f; _w = 0f; _h = 0f;
            if (string.IsNullOrEmpty(_raw) || string.IsNullOrEmpty(_windowName)) return false;
            Match m = Regex.Match(_raw,
                "<window\\s+[^>]*name=\"" + Regex.Escape(_windowName) + "\"[^>]*>",
                RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            string tag = m.Value;
            if (!Same(Attr(tag, "anchor"), "LeftTop")) return false;
            string pos = Attr(tag, "pos");
            if (string.IsNullOrEmpty(pos)) return false;
            string[] parts = pos.Split(',');
            if (parts.Length < 2) return false;
            float px, py, pw, ph;
            if (!TryFloat(parts[0], out px) || !TryFloat(parts[1], out py)) return false;
            if (!TryFloat(Attr(tag, "width"), out pw) || !TryFloat(Attr(tag, "height"), out ph)) return false;
            if (pw <= 16f || ph <= 16f) return false;
            _x = px;
            _y = py < 0f ? -py : py;      // windows.xml 里 y 是负数（往下），换算成屏幕坐标
            _w = pw;
            _h = ph;
            return true;
        }

        private static string Attr(string _tag, string _name)
        {
            Match m = Regex.Match(_tag, _name + "\\s*=\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        private static bool TryFloat(string _raw, out float _v)
        {
            _v = 0f;
            if (string.IsNullOrEmpty(_raw)) return false;
            return float.TryParse(_raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out _v);
        }
    }
}
