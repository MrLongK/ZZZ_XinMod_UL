using System;
using System.Collections.Generic;

namespace ULWaystone
{
    /// <summary>
    /// Hub provider, contract v1.
    /// The control-centre (Hub) side never references this assembly at compile time:
    /// it scans the loaded AppDomains for a type whose simple name is WaystoneHubApi.
    /// Therefore every member below is public static, takes and returns only
    /// int / bool / string, and swallows every exception into a safe value
    /// (false / "" / 0 / -1) so a broken provider can never break the Hub window.
    /// </summary>
    public static class WaystoneHubApi
    {
        private const int SafeIndex = -1;

        private static int curIndex = -1;
        private static string lastMessage = "";

        private static List<WaystoneEntry> Ways
        {
            get { return WaystoneStore.All; }
        }

        private static int CurrentIndexOfTarget()
        {
            int idx = WaystoneGui.GuiTargetIndex;
            if (idx >= 0 && idx < Ways.Count)
            {
                return idx;
            }
            return SafeIndex;
        }

        /// <summary>Fills lastMessage with the reason of a refused action.</summary>
        private static bool Fail(string _why)
        {
            lastMessage = (_why == null || _why.Length == 0) ? "操作失败" : _why;
            return false;
        }

        private static string SafeName(int _i)
        {
            List<WaystoneEntry> list = Ways;
            if (_i < 0 || _i >= list.Count)
            {
                return "";
            }
            WaystoneEntry e = list[_i];
            if (e == null || e.Name == null)
            {
                return "";
            }
            return e.Name;
        }

        private static int SafeCoord(int _i, int _axis)
        {
            List<WaystoneEntry> list = Ways;
            if (_i < 0 || _i >= list.Count)
            {
                return 0;
            }
            WaystoneEntry e = list[_i];
            if (e == null)
            {
                return 0;
            }
            switch (_axis)
            {
                case 0: return e.X;
                case 1: return e.Y;
                default: return e.Z;
            }
        }

        private static WaystoneEntry EntryAt(int _i)
        {
            List<WaystoneEntry> list = Ways;
            if (_i < 0 || _i >= list.Count)
            {
                return null;
            }
            return list[_i];
        }

        /// <summary>True when the waystone module is loaded and usable right now.</summary>
        public static bool Available()
        {
            try
            {
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Number of registered waystones.</summary>
        public static int Count()
        {
            try
            {
                return Ways.Count;
            }
            catch
            {
                return 0;
            }
        }

        public static string Name(int i)
        {
            try
            {
                return SafeName(i);
            }
            catch
            {
                return "";
            }
        }

        public static int X(int i)
        {
            try
            {
                return SafeCoord(i, 0);
            }
            catch
            {
                return 0;
            }
        }

        public static int Y(int i)
        {
            try
            {
                return SafeCoord(i, 1);
            }
            catch
            {
                return 0;
            }
        }

        public static int Z(int i)
        {
            try
            {
                return SafeCoord(i, 2);
            }
            catch
            {
                return 0;
            }
        }

        public static bool Home(int i)
        {
            try
            {
                WaystoneEntry e = EntryAt(i);
                return e != null && e.Home;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Marks the waystone at (x,y,z) as the current one and remembers the player,
        /// so teleport / rename / home act on it. It does NOT open the in-world panel:
        /// a Hub caller wants the Hub tab, not a second window on top of it.
        /// </summary>
        public static bool Enter(int x, int y, int z)
        {
            try
            {
                string why;
                if (!WaystoneGui.HubEnter(x, y, z, out why))
                {
                    return Fail(why);
                }
                curIndex = CurrentIndexOfTarget();
                return true;
            }
            catch (Exception ex)
            {
                lastMessage = "进入石碑失败：" + ex.Message;
                Log.Out("[ULWaystone] hub Enter failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>Index of the waystone the last Enter pointed at (-1 when none).</summary>
        public static int CurrentIndex()
        {
            try
            {
                int idx = CurrentIndexOfTarget();
                curIndex = idx;
                return idx;
            }
            catch
            {
                return SafeIndex;
            }
        }

        /// <summary>Rename the current waystone; an empty name falls back to the default name.</summary>
        public static bool Rename(string name)
        {
            try
            {
                string why;
                if (!WaystoneGui.HubRename(name, out why))
                {
                    return Fail(why);
                }
                curIndex = CurrentIndexOfTarget();
                lastMessage = "改名成功：" + SafeName(curIndex);
                return true;
            }
            catch (Exception ex)
            {
                lastMessage = "改名失败：" + ex.Message;
                Log.Out("[ULWaystone] hub Rename failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>Teleport the player to that waystone (or the current one when i is out of range).</summary>
        public static bool Teleport(int i)
        {
            try
            {
                int idx = (i >= 0 && i < Ways.Count) ? i : CurrentIndexOfTarget();
                string why;
                string name;
                if (!WaystoneGui.HubTeleport(idx, out why, out name))
                {
                    return Fail(why);
                }
                lastMessage = "已传送到 " + name;
                return true;
            }
            catch (Exception ex)
            {
                lastMessage = "传送失败：" + ex.Message;
                Log.Out("[ULWaystone] hub Teleport failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>Make that waystone the home stone (at most one home at a time).</summary>
        public static bool SetHome(int i)
        {
            try
            {
                int idx = (i >= 0 && i < Ways.Count) ? i : CurrentIndexOfTarget();
                string why;
                string name;
                if (!WaystoneGui.HubSetHome(idx, out why, out name))
                {
                    return Fail(why);
                }
                lastMessage = "已设为家：" + name;
                return true;
            }
            catch (Exception ex)
            {
                lastMessage = "设为家失败：" + ex.Message;
                Log.Out("[ULWaystone] hub SetHome failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>Remove that waystone from the network.</summary>
        public static bool Remove(int i)
        {
            try
            {
                int idx = (i >= 0 && i < Ways.Count) ? i : CurrentIndexOfTarget();
                string why;
                string name;
                if (!WaystoneGui.HubRemove(idx, out why, out name))
                {
                    return Fail(why);
                }
                curIndex = CurrentIndexOfTarget();
                lastMessage = "已移出网络：" + name;
                return true;
            }
            catch (Exception ex)
            {
                lastMessage = "移出网络失败：" + ex.Message;
                Log.Out("[ULWaystone] hub Remove failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>One-line summary for the Hub page header.</summary>
        public static string Status()
        {
            try
            {
                List<WaystoneEntry> list = Ways;
                int here = CurrentIndexOfTarget();
                int home = SafeIndex;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && list[i].Home)
                    {
                        home = i;
                        break;
                    }
                }
                string s = "已注册：" + list.Count + " ";
                if (here >= 0)
                {
                    s += "当前位于：" + list[here].X + ", " + list[here].Z + " ";
                }
                s += "家：" + ((home >= 0) ? SafeName(home) : "未设置");
                return s;
            }
            catch
            {
                return "";
            }
        }

        /// <summary>Human readable result of the last action, "" before anything happened.</summary>
        public static string LastMessage()
        {
            try
            {
                return (lastMessage == null) ? "" : lastMessage;
            }
            catch
            {
                return "";
            }
        }
    }
}
