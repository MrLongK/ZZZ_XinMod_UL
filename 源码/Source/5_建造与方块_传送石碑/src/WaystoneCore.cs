// WaystoneCore.cs -- pure data layer for the waystone teleport network.
//
// Deliberately free of any Unity / Assembly-CSharp dependency so that it can be
// compiled and unit-tested on the desktop CLR (see tools\WaystoneTests.cs).
// Everything that touches the game (blocks, XUi, teleporting) lives in
// WaystoneMod.cs instead.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;

namespace ULWaystone
{
    /// <summary>One named destination: the block position of a placed waystone.</summary>
    public class WaystoneEntry
    {
        public string Name;
        public int X;
        public int Y;
        public int Z;

        /// <summary>
        /// v3.1.0: the stone the player explicitly marked as home. The recall charm
        /// always prefers it, because the player who took the trouble to say "this
        /// is home" meant it. At most one entry carries this flag.
        /// </summary>
        public bool Home;

        public WaystoneEntry()
        {
            Name = WaystoneCore.DefaultName;
        }

        public WaystoneEntry(string _name, int _x, int _y, int _z)
        {
            Name = _name;
            X = _x;
            Y = _y;
            Z = _z;
        }

        /// <summary>Stable identity of a waystone = its block position.</summary>
        public string Key
        {
            get
            {
                return X.ToString(CultureInfo.InvariantCulture)
                     + "/" + Y.ToString(CultureInfo.InvariantCulture)
                     + "/" + Z.ToString(CultureInfo.InvariantCulture);
            }
        }

        public WaystoneEntry Clone()
        {
            WaystoneEntry c = new WaystoneEntry(Name, X, Y, Z);
            c.Home = Home;
            return c;
        }

        public override string ToString()
        {
            return Name + " [" + Key + "]";
        }
    }

    /// <summary>Pure helpers: name normalisation, distance, XML round-trip.</summary>
    public static class WaystoneCore
    {
        /// <summary>Longest name a player may register.</summary>
        public const int MaxNameLength = 30;

        /// <summary>Hard cap on registered waystones per save (keeps the save file sane).</summary>
        public const int MaxEntries = 48;

        public const string DefaultName = "未命名石碑";

        /// <summary>
        /// v3.6.0: how many pages the menu needs for a given number of entries.
        /// Zero entries still gets one page, so the menu always has something to
        /// show and the header always reads "1 / 1". perPage is the row count the
        /// layout was verified against (WaystoneGui.Rows = 8).
        /// </summary>
        public static int PageCount(int _count, int _perPage)
        {
            if (_perPage <= 0)
            {
                return 1;
            }
            if (_count <= 0)
            {
                return 1;
            }
            return (_count + _perPage - 1) / _perPage;
        }

        /// <summary>
        /// v3.6.0: keep a page index inside [0, PageCount-1]. Called at the end of
        /// every rebuild, which is what pulls the view back when the last entry of
        /// the last page is deleted or dug up -- the menu must never park on an
        /// empty page.
        /// </summary>
        public static int ClampPage(int _page, int _count, int _perPage)
        {
            int pages = PageCount(_count, _perPage);
            if (_page < 0)
            {
                return 0;
            }
            if (_page > pages - 1)
            {
                return pages - 1;
            }
            return _page;
        }

        /// <summary>
        /// Trim / collapse whitespace / drop control and XML-hostile characters,
        /// clamp to MaxNameLength. An empty result falls back to DefaultName.
        /// </summary>
        public static string NormalizeName(string _raw)
        {
            if (_raw == null)
            {
                return DefaultName;
            }

            StringBuilder sb = new StringBuilder(MaxNameLength);
            bool lastWasSpace = false;

            for (int i = 0; i < _raw.Length && sb.Length < MaxNameLength; i++)
            {
                char c = _raw[i];

                // Tested before IsControl on purpose: tab / newline / CR are both
                // control and whitespace, and they must act as word separators
                // ("A\tB" -> "A B"), not vanish and glue words together.
                if (char.IsWhiteSpace(c))
                {
                    if (sb.Length == 0 || lastWasSpace)
                    {
                        continue;
                    }
                    lastWasSpace = true;
                    sb.Append(' ');
                    continue;
                }
                // remaining control characters are dropped outright
                if (char.IsControl(c))
                {
                    continue;
                }
                // keep the generated XML well formed no matter what the player types
                if (c == '<' || c == '>' || c == '&' || c == '"' || c == '\'')
                {
                    continue;
                }

                lastWasSpace = false;
                sb.Append(c);
            }

            string s = sb.ToString().Trim();
            return s.Length == 0 ? DefaultName : s;
        }

        /// <summary>Horizontal (XZ) distance between two block positions, rounded.</summary>
        public static int Distance(int _x1, int _y1, int _z1, int _x2, int _y2, int _z2)
        {
            double dx = (double)_x1 - _x2;
            double dz = (double)_z1 - _z2;
            return (int)Math.Round(Math.Sqrt(dx * dx + dz * dz), MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// v3.4.0: is a block column close enough to the player that its chunk is
        /// certain to be loaded? WaystoneMod uses this to decide whether a
        /// waystone block is worth reading back from the world at all -- a block
        /// in an unloaded chunk reads back as air, which used to make every
        /// distant waystone look torn down and the recall charm do nothing.
        /// Plain XZ compare, inclusive on the edge, no square root.
        /// </summary>
        public static bool IsNear(int _x, int _z, float _px, float _pz, float _radius)
        {
            double dx = (double)_px - _x;
            double dz = (double)_pz - _z;
            return (dx * dx + dz * dz) <= (double)_radius * _radius;
        }

        /// <summary>Escape a string for use inside a double-quoted XML attribute.</summary>
        public static string EscapeAttr(string _s)
        {
            if (string.IsNullOrEmpty(_s))
            {
                return string.Empty;
            }
            StringBuilder sb = new StringBuilder(_s.Length + 8);
            for (int i = 0; i < _s.Length; i++)
            {
                char c = _s[i];
                switch (c)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&apos;"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>Render the whole store as the on-disk XML document.</summary>
        public static string Serialize(List<WaystoneEntry> _list)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<waystones version=\"1\">\n");

            if (_list != null)
            {
                for (int i = 0; i < _list.Count; i++)
                {
                    WaystoneEntry e = _list[i];
                    if (e == null)
                    {
                        continue;
                    }
                    sb.Append("  <waystone name=\"").Append(EscapeAttr(e.Name));
                    sb.Append("\" x=\"").Append(e.X.ToString(CultureInfo.InvariantCulture));
                    sb.Append("\" y=\"").Append(e.Y.ToString(CultureInfo.InvariantCulture));
                    sb.Append("\" z=\"").Append(e.Z.ToString(CultureInfo.InvariantCulture));
                    if (e.Home)
                    {
                        sb.Append("\" home=\"1");
                    }
                    sb.Append("\" />\n");
                }
            }

            sb.Append("</waystones>\n");
            return sb.ToString();
        }

        /// <summary>
        /// Parse the store document. Malformed entries are skipped rather than
        /// throwing, so a hand-edited save file can never brick the mod.
        /// </summary>
        public static List<WaystoneEntry> Deserialize(string _xml)
        {
            List<WaystoneEntry> result = new List<WaystoneEntry>();
            if (string.IsNullOrEmpty(_xml))
            {
                return result;
            }

            XmlDocument doc = new XmlDocument();
            doc.LoadXml(_xml);

            XmlNodeList nodes = doc.SelectNodes("/waystones/waystone");
            if (nodes == null)
            {
                return result;
            }

            for (int i = 0; i < nodes.Count && result.Count < MaxEntries; i++)
            {
                XmlNode n = nodes[i];
                if (n.Attributes == null)
                {
                    continue;
                }

                XmlAttribute ax = n.Attributes["x"];
                XmlAttribute ay = n.Attributes["y"];
                XmlAttribute az = n.Attributes["z"];
                if (ax == null || ay == null || az == null)
                {
                    continue;
                }

                int x, y, z;
                if (!int.TryParse(ax.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out x)) continue;
                if (!int.TryParse(ay.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out y)) continue;
                if (!int.TryParse(az.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) continue;

                XmlAttribute an = n.Attributes["name"];
                WaystoneEntry entry = new WaystoneEntry(NormalizeName(an == null ? null : an.Value), x, y, z);

                // v3.1.0. An old save file simply has no home attribute, which reads
                // as "no home set" -- exactly the pre-3.1.0 behaviour.
                XmlAttribute ah = n.Attributes["home"];
                entry.Home = ah != null && (ah.Value == "1" || ah.Value.Equals("true", StringComparison.OrdinalIgnoreCase));

                result.Add(entry);
            }

            return result;
        }

        /// <summary>Index of the entry at this exact position, or -1.</summary>
        public static int IndexOf(List<WaystoneEntry> _list, int _x, int _y, int _z)
        {
            if (_list == null)
            {
                return -1;
            }
            for (int i = 0; i < _list.Count; i++)
            {
                WaystoneEntry e = _list[i];
                if (e != null && e.X == _x && e.Y == _y && e.Z == _z)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Last two components of a position, used for disambiguation.</summary>
        private static string ShortPos(WaystoneEntry _e)
        {
            return "(" + _e.X.ToString(CultureInfo.InvariantCulture)
                 + "," + _e.Z.ToString(CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>First name in the list that equals <paramref name="_base"/>.</summary>
        private static bool NameTaken(List<WaystoneEntry> _list, string _candidate, WaystoneEntry _ignore)
        {
            for (int i = 0; i < _list.Count; i++)
            {
                WaystoneEntry e = _list[i];
                if (e == null || object.ReferenceEquals(e, _ignore))
                {
                    continue;
                }
                if (string.Equals(e.Name, _candidate, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Register (or re-register) a waystone. Existing entry at the same position
        /// gets renamed in place, so the list order stays stable for the player.
        /// </summary>
        public static void Set(List<WaystoneEntry> _list, int _x, int _y, int _z, string _rawName)
        {
            if (_list == null)
            {
                return;
            }

            string name = NormalizeName(_rawName);
            int idx = IndexOf(_list, _x, _y, _z);

            if (idx >= 0)
            {
                WaystoneEntry e = _list[idx];
                e.Name = name;
                e.Name = MakeUnique(_list, e, name);
                return;
            }

            if (_list.Count >= MaxEntries)
            {
                return;
            }

            WaystoneEntry added = new WaystoneEntry(name, _x, _y, _z);
            added.Name = MakeUnique(_list, added, name);
            _list.Add(added);
        }

        /// <summary>Remove the waystone at a position. Returns true when one was removed.</summary>
        public static bool Remove(List<WaystoneEntry> _list, int _x, int _y, int _z)
        {
            int idx = IndexOf(_list, _x, _y, _z);
            if (idx < 0)
            {
                return false;
            }
            _list.RemoveAt(idx);
            return true;
        }

        /// <summary>
        /// Append " (2)", " (3)", ... when another waystone already uses this name,
        /// so the teleport list never shows two identical labels.
        /// </summary>
        public static string MakeUnique(List<WaystoneEntry> _list, WaystoneEntry _ignore, string _name)
        {
            if (_list == null || !NameTaken(_list, _name, _ignore))
            {
                return _name;
            }

            for (int n = 2; n < 1000; n++)
            {
                string candidate = _name + " (" + n.ToString(CultureInfo.InvariantCulture) + ")";
                if (candidate.Length > MaxNameLength)
                {
                    candidate = _name;
                }
                if (!NameTaken(_list, candidate, _ignore))
                {
                    return candidate;
                }
            }
            return _name + " " + ShortPos(_ignore);
        }
    }
}
