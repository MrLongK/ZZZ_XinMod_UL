//  HubSwitches.cs —— 控制中心 · 外部功能开关注册表（v2.1.0 新增）
//  作者：Xinyu莘禹
//  为什么需要它：
//   用户要求「本模组所有 DLL 和 BepInEx 插件的功能开关都进控制中心，统一总控」。
//   此前「功能开关」页签里的开关全是 Hub 自己硬编码的（小地图 / 爆头数字 / 伤害预测 /
//   精确耐久 / POI / 任务僵尸点 / 尸体速清 / Alt 独占），外部 DLL 想加一个开关只能回头
//   改 Hub 源码。本类提供一个登记表：任何功能 DLL 在自己 InitMod 里反射调用
//   `HubSwitches.RegisterExternal(...)` 把自己的一行开关登记进来，面板按登记顺序原样渲染。
//
//  设计约束（与 HubKeys 保持一致，别改）：
//   ① **值不落 Hub 的配置**。Get/Set 委托直接读写目标 DLL 自己的配置类，
//      Hub 只是 UI 代理。理由：开关语义属于功能本身，2_Hub.cfg 里再存一份必然出现
//      「Hub 说开着、DLL 里其实关着」的双写不一致，而且 DLL 缺席时那份值无人消费。
//   ② **DLL 缺席不能崩、也不能让开关消失**。登记项由 DLL 注册，DLL 没加载就没人注册，
//      这一行自然不存在 —— 面板顶部会显示「N 个外部功能已接入」的计数，用户能看出
//      有功能没加载。绝不在 Hub 里硬编码外部 DLL 的名字（那会把 Hub 焊死在具体功能上）。
//   ③ **注册必须幂等**。同一 id 重复注册（例如热重载 / 二次 InitMod）就地更新委托与
//      分类元数据并返回 true，不抛异常、不产生第二行；只有结构变化才递增 Revision。
//   ④ **渲染侧零每帧分配**。Items 直接暴露内部 List，DrawFunctions 只读不改；
//      不用 ToArray()/LINQ，避免面板开着时每帧产生垃圾（性能红线）。
using System;
using System.Collections.Generic;

/// <summary>一条外部功能开关登记项。</summary>
public sealed class HubSwitchItem
{
    /// <summary>稳定标识（日志与去重用，建议 "&lt;功能&gt;.&lt;开关&gt;" 形式）</summary>
    public string Id;
    /// <summary>面板上显示的开关名（中文短名，控制在 10 字内）</summary>
    public string Name;
    /// <summary>面板上显示的简述（一句话说清作用）</summary>
    public string Desc;
    /// <summary>归属方（DLL 名 / 插件名），用于分组与日志</summary>
    public string Owner;
    /// <summary>读当前值。委托直接落到目标 DLL 的配置字段，返回 false 表示当前关闭。</summary>
    public Func<bool> Get;
    /// <summary>写新值。委托内部负责「改字段 + 落盘 + 让新值立即生效」。</summary>
    public Action<bool> Set;
    /// <summary>面板归类；旧6参注册归入“其他功能”。</summary>
    public string Category;
    /// <summary>只用于启动期内容，运行时行为开关不得误标。</summary>
    public bool RequiresRestart;
}

/// <summary>控制中心统一的外部功能开关注册表。</summary>
public static class HubSwitches
{
    private static readonly List<HubSwitchItem> _items = new List<HubSwitchItem>();

    /// <summary>登记/重置的互斥锁：并发或快速重复登记时不得把同一模组叠加进表。</summary>
    private static readonly object _gate = new object();

    /// <summary>外部登记项上限（防异常膨胀；超限直接拒绝并告警）。</summary>
    public const int MaxExternalItems = 96;

    /// <summary>注册表结构代次。Reset 后供 BepInEx 插件低频补登记，不反复刷注册日志。</summary>
    public static int Revision { get; private set; }

    /// <summary>已登记的外部开关（只读遍历；渲染侧直接用，不做拷贝）。</summary>
    public static List<HubSwitchItem> Items { get { return _items; } }

    /// <summary>
    /// 登记一个外部功能开关。由功能 DLL 在 InitMod 里反射调用。
    /// </summary>
    /// <param name="id">稳定标识；重复时更新原条目，不新增第二行</param>
    /// <param name="name">面板显示名</param>
    /// <param name="desc">面板简述</param>
    /// <param name="owner">归属 DLL / 插件名</param>
    /// <param name="category">功能分类；空值归入其他功能</param>
    /// <param name="requiresRestart">静态启动内容需重启时为 true</param>
    /// <param name="get">读当前值</param>
    /// <param name="set">写新值（含落盘与生效）</param>
    /// <returns>已新增或就地更新 true；参数非法或超过上限 false</returns>
        public static bool RegisterExternal(string id, string name, string desc, string owner,
                                        Func<bool> get, Action<bool> set)
        {
            return RegisterExternal(id, name, desc, owner, "其他功能", false, get, set);
        }

        public static bool RegisterExternal(string id, string name, string desc, string owner,
                                        string category, bool requiresRestart,
                                        Func<bool> get, Action<bool> set)
        {
            if (string.IsNullOrEmpty(id) || get == null || set == null)
            {
                XinLog.Warn(" 外部功能开关登记被拒绝（参数不完整）：id=" + (id ?? "<null>"));
                return false;
            }
            lock (_gate)
            {
                // v2.3.25：重复 id 改成「就地更新 + 返回 true」。
                // 旧实现直接 return false，而功能 DLL 是靠返回值决定「判键权交不交给 Hub」的
                // （见 CorpseCleanup / StorageNetInit 的注册封装）——返回 false 会让功能侧
                // 以为没接上、保留自己的判键逻辑，同时 Hub 这条又是活的 ⇒ 同一功能被两处驱动（叠加）。
                // 现在与 HubKeys.RegisterExternal 的语义对齐：重复登记 = 已登记（幂等），不产生第二行。
                for (int i = 0; i < _items.Count; i++)
                {
                    if (_items[i].Id != id) continue;
                    HubSwitchItem old = _items[i];
                    old.Get = get;
                    old.Set = set;
                    if (!string.IsNullOrEmpty(name)) old.Name = name;
                    if (!string.IsNullOrEmpty(desc)) old.Desc = desc;
                    if (!string.IsNullOrEmpty(owner)) old.Owner = owner;
                    old.Category = string.IsNullOrEmpty(category) ? "其他功能" : category;
                    old.RequiresRestart = requiresRestart;
                    XinLog.Info(" 外部功能开关重复登记，已就地更新（不产生第二行）：" + old.Name
                        + "（" + old.Owner + " / " + id + "）");
                    return true;
                }

                // 注意：**不要**按 Owner（模组）去重 —— 同一个 DLL 登记多个开关是合法的
                // （XinStorageNet 登记 3 个、CorpseCleanup 登记 3 个），按 Owner 拦会误杀。
                // "不可叠加"指的是**同一个开关 id** 不得产生第二行（上面已就地更新）。

                // 数量上限：登记项异常膨胀时（循环注册 / 热重载风暴）直接拒绝并告警。
                if (_items.Count >= MaxExternalItems)
                {
                    XinLog.Warn(" 外部功能开关登记被拒绝（已达上限 " + MaxExternalItems + " 条）：id=" + id);
                    return false;
                }

                HubSwitchItem it = new HubSwitchItem();
                it.Id = id;
                it.Name = string.IsNullOrEmpty(name) ? id : name;
                it.Desc = desc ?? "";
                it.Owner = owner ?? "?";
                it.Category = string.IsNullOrEmpty(category) ? "其他功能" : category;
                it.RequiresRestart = requiresRestart;
                it.Get = get;
                it.Set = set;
                _items.Add(it);
                Revision++;
                XinLog.Info(" 外部功能开关已接入：" + it.Name + "（" + it.Owner + " / " + id + "）");
                return true;
            }
        }

        /// <summary>
        /// 清空全部外部登记项（热重载 / 换世界后调用，避免旧条目残留）。
        /// 面板渲染侧只读 Items，调用后下一帧自然不再显示这些行。
        /// </summary>
        public static void ResetExternal()
        {
            lock (_gate)
            {
                if (_items.Count == 0) return;
                int n = _items.Count;
                _items.Clear();
                Revision++;
                XinLog.Info(" 外部功能开关登记已重置（清掉 " + n + " 条，防止状态残留）");
            }
        }

    /// <summary>注销一个外部开关（功能卸载 / 热重载时用；普通流程不会调用）。</summary>
    public static void UnregisterExternal(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        lock (_gate)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Id != id) continue;
                _items.RemoveAt(i);
                Revision++;
                XinLog.Info(" 外部功能开关已注销：" + id);
                return;
            }
        }
    }

    /// <summary>已登记数量（面板与日志用）。</summary>
    public static int Count { get { return _items.Count; } }
}
