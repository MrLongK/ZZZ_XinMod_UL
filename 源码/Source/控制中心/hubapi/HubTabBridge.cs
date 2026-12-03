// Hub 两个新页签（传送网络 / 矿脉指南针）的跨 DLL 适配层 + 对外公开入口。
//
// 契约 v1.1（Lead 冻结，三方一字不差）：
//   · provider 类型简单名固定 WaystoneHubApi / CompassHubApi，命名空间不限；
//   · Hub 侧定位：扫 AppDomain 已加载程序集，程序集简单名含 ULWaystone / XinCompass，
//     再在里面找简单名匹配的顶部类型（typeof(...).IsNested == false）；
//   · 成员全部 public static，参数与返回值只用 int / bool / string，不暴露自定义类型；
//   · provider 内部自己 try/catch，异常返回安全值 —— 本层再包一层只是保险：
//     反射失败 / 方法缺失 / provider 抛异常，一律降级成 false / "" / 0 并记进 LastError，绝不外抛。
//
// 性能：只在「首次」和「上次没找到」时解析 Type + MethodInfo；解析成功后缓存，
//   每帧只走缓存里的 MethodInfo.Invoke（与 Hub 现有的 CareerBridge / StorageNet 同一套路）。
// 注意：MethodInfo.Invoke 会把被调方法的异常包成 TargetInvocationException —— 也要接住。
using System;
using System.Collections.Generic;
using System.Reflection;

namespace Hub.Api
{
    /// <summary>一次反射解析的结果：拿到 provider 类型就 IsUsable=true，否则 Reason 说明为什么没有。</summary>
    public sealed class TabProvider
    {
        public string AsmHint = "";       // "ULWaystone" / "XinCompass"
        public Type Type;
        public bool Rescan;               // 上次没找到 ⇒ 下一帧允许再扫一次（模块后加载也能接上）
        public string LastError = "";

        private readonly Dictionary<string, MethodInfo> _m = new Dictionary<string, MethodInfo>(24);

        public bool IsUsable { get { return Type != null; } }

        /// <summary>名字无重载的参数类型表；签名与契约不一致的，这里返回 null，调用处降到安全值。</summary>
        public MethodInfo M(string name, params Type[] args)
        {
            if (args == null) args = new Type[0];
            string key = name + "|";
            foreach (Type t in args) key += t.Name + ",";
            MethodInfo mi;
            if (_m.TryGetValue(key, out mi)) return mi;
            mi = null;
            if (Type != null)
            {
                try { mi = Type.GetMethod(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy, null, args, null); }
                catch (Exception) { mi = null; }
            }
            _m[key] = mi;
            return mi;
        }

        private static readonly Type[] None = new Type[0];
        private static readonly Type[] T1 = new Type[] { typeof(int) };
        private static readonly Type[] I3 = new Type[] { typeof(int), typeof(int), typeof(int) };
        private static readonly Type[] TS = new Type[] { typeof(string) };

        public bool B(string name)
        {
            MethodInfo mi = M(name, None);
            if (mi == null || mi.ReturnType != typeof(bool)) return false;
            try { object v = mi.Invoke(null, null); return v is bool && (bool)v; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return false; }
        }

        public bool B1(string name, int a)
        {
            MethodInfo mi = M(name, T1);
            if (mi == null || mi.ReturnType != typeof(bool)) return false;
            try { object v = mi.Invoke(null, new object[] { a }); return v is bool && (bool)v; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return false; }
        }

        public bool B3(string name, int a, int b, int c)
        {
            MethodInfo mi = M(name, I3);
            if (mi == null || mi.ReturnType != typeof(bool)) return false;
            try { object v = mi.Invoke(null, new object[] { a, b, c }); return v is bool && (bool)v; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return false; }
        }

        public int I(string name)
        {
            MethodInfo mi = M(name, None);
            if (mi == null || mi.ReturnType != typeof(int)) return 0;
            try { object v = mi.Invoke(null, null); return v is int ? (int)v : 0; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return 0; }
        }

        public int I1(string name, int a)
        {
            MethodInfo mi = M(name, T1);
            if (mi == null || mi.ReturnType != typeof(int)) return 0;
            try { object v = mi.Invoke(null, new object[] { a }); return v is int ? (int)v : 0; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return 0; }
        }

        public float F(string name)
        {
            MethodInfo mi = M(name, None);
            if (mi == null || mi.ReturnType != typeof(float)) return 0f;
            try { object v = mi.Invoke(null, null); return v is float ? (float)v : 0f; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return 0f; }
        }

        public string S(string name)
        {
            MethodInfo mi = M(name, None);
            if (mi == null || mi.ReturnType != typeof(string)) return "";
            try { object v = mi.Invoke(null, null); return v is string ? (string)v : ""; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return ""; }
        }

        public string S1(string name, int a)
        {
            MethodInfo mi = M(name, T1);
            if (mi == null || mi.ReturnType != typeof(string)) return "";
            try { object v = mi.Invoke(null, new object[] { a }); return v is string ? (string)v : ""; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return ""; }
        }

        public bool BoolS(string name, string s)
        {
            MethodInfo mi = M(name, TS);
            if (mi == null || mi.ReturnType != typeof(bool)) return false;
            try { object v = mi.Invoke(null, new object[] { s }); return v is bool && (bool)v; }
            catch (Exception e) { LastError = name + " 调用失败: " + e.Message; return false; }
        }
    }

    /// <summary>两个页签 provider 的定位与缓存（HubTabBridge.Ensure 每帧调用一次，不做重活）。</summary>
    public static class HubTabBridge
    {
        public static readonly TabProvider Waystone = Scan("WaystoneHubApi", "ULWaystone");
        public static readonly TabProvider Compass = Scan("CompassHubApi", "XinCompass");

        /// <summary>找 provider 类型：程序集简单名含 asmHint ⇒ 里面简单名等于 typeName 的非嵌套类型。</summary>
        private static TabProvider Scan(string typeName, string asmHint)
        {
            TabProvider p = new TabProvider();
            p.AsmHint = asmHint;
            ScanInto(p, typeName);
            return p;
        }

        private static void ScanInto(TabProvider p, string typeName)
        {
            p.Type = null;
            try
            {
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                foreach (Assembly a in asms)
                {
                    string an;
                    try { an = a.GetName().Name; }
                    catch (Exception) { continue; }
                    if (an == null || !an.Contains(p.AsmHint)) continue;
                    Type[] ts;
                    try { ts = a.GetTypes(); }
                    catch (Exception) { continue; }     // ReflectionTypeLoadException 之类：换下一个程序集
                    foreach (Type t in ts)
                    {
                        if (t == null || t.IsNested || t.Name != typeName) continue;
                        p.Type = t;
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                p.LastError = "扫描 " + p.AsmHint + " 失败: " + e.Message;
            }
        }

        /// <summary>每帧调一次：只在「还没解析」或「上次没找到」时重新扫（每帧最多一次 AppDomain 遍历）。</summary>
        public static void Ensure()
        {
            EnsureOne(Waystone, "WaystoneHubApi");
            EnsureOne(Compass, "CompassHubApi");
        }

        private static void EnsureOne(TabProvider p, string typeName)
        {
            if (p.IsUsable) return;
            ScanInto(p, typeName);      // 没找到就每帧重扫一次（模块后加载也能在不重启 Hub 的情况下接上），代价只有一次程序集遍历
            p.Rescan = p.Type == null;  // 只作状态标记，供页签知道自己为什么缺席
        }
    }
}