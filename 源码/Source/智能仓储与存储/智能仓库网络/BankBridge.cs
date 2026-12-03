using System;
using System.Reflection;

namespace XinStorageNet
{
    /// <summary>
    /// 智能倾倒 → 银行 的跨 DLL 桥（v1.2.19 新增，Bug5：倾倒时货币自动转银行）。
    ///
    /// 为什么用反射而不是编译期引用 8_XinBank.dll：
    ///   本模组的统一架构是「Hub / StorageNet 不允许编译期引用兄弟 DLL」—— 任一功能 DLL
    ///   缺席（玩家删掉了银行、或银行加载失败）时，仓储必须照常工作（见 StorageNetApi 顶部注释、
    ///   HubStorageNet.cs 的 SnHub）。XinBank 的 BankOps / BankStore 全部是 internal static，
    ///   且类在**全局命名空间**（FullName 就是 "BankOps"），所以这里用 NonPublic|Static 反射。
    ///
    /// 钱的安全口径（不自己另写一套，避免与银行对账逻辑漂移）：
    ///   直接反射调用银行既有的 BankOps.DepositAll(EntityPlayerLocal)。它内部已经是
    ///   「CountCoin 前快照 → bag/inventory DecItem 扣币 → CountCoin 后快照 → 按差额 BankStore.Add」，
    ///   返回 long 实际存入数；重复调用也不会凭空生钱（差额对账）。本桥只负责找到它、调它、报结果。
    ///
    /// 失败策略：8_XinBank.dll 不在 / 类改名 / 签名变更 → Available=false，倾倒时货币原样留在背包，
    ///   只记一次日志，绝不抛异常打断倾倒（与 SnHub 同一失败哲学：缺自研依赖不崩、不丢物）。
    /// </summary>
    internal static class BankBridge
    {
        private static bool _probed;          // 是否已做过类型探测（无论成败，只探一次）
        private static bool _available;
        private static MethodInfo _mDepositAll;
        private static MethodInfo _mGetBalance;
        private static bool _missWarned;

        // ---- 货币类型（自己识别，不依赖银行；原版 API，纯原版也能跑）----
        // 关键时序同 BankOps.CoinType：InitMod 阶段 ItemClass 尚未初始化，GetItem 会返回 type=-1。
        // 所以失败不锁定，每次访问都重试；进游戏后自然成功。
        private static int _coinType = -2;     // -2 未探测 / -1 暂不可用（重试）/ >=0 真实 type

        /// <summary>银行反射是否可用。</summary>
        internal static bool Available
        {
            get
            {
                EnsureProbed();
                return _available;
            }
        }

        private static void EnsureProbed()
        {
            if (_probed) return;
            _probed = true;
            try
            {
                Type bankOps = null;
                Type bankStore = null;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    // BankOps / BankStore 在全局命名空间，FullName 不含点。
                    if (bankOps == null)
                    {
                        Type t = asm.GetType("BankOps", false);
                        if (t != null) bankOps = t;
                    }
                    if (bankStore == null)
                    {
                        Type t = asm.GetType("BankStore", false);
                        if (t != null) bankStore = t;
                    }
                    if (bankOps != null && bankStore != null) break;
                }

                const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Static;
                if (bankOps != null)
                {
                    _mDepositAll = bankOps.GetMethod("DepositAll", F, null,
                        new[] { typeof(EntityPlayerLocal) }, null);
                }
                if (bankStore != null)
                {
                    _mGetBalance = bankStore.GetMethod("Get", F, null,
                        new[] { typeof(int) }, null);
                }

                _available = _mDepositAll != null;   // 余额查询只是锦上添花，缺了不影响存款
                if (_available)
                {
                    SnLog.Info("银行桥接成功：倾倒时货币（"
                        + (TraderInfo.CurrencyItem ?? "?") + "）将自动存入银行（BankOps.DepositAll）。");
                }
                else if (!_missWarned)
                {
                    _missWarned = true;
                    SnLog.Info("未找到银行 BankOps.DepositAll（8_XinBank.dll 未加载？）"
                        + "——倾倒时货币会保留在背包，不会丢失，也不会进箱子。");
                }
            }
            catch (Exception e)
            {
                _available = false;
                SnLog.Warn("银行桥接探测异常（货币保留在背包）：" + e.Message);
            }
        }

        /// <summary>
        /// 当前商人货币物品的 type（原版 TraderInfo.CurrencyItem，UL/原版均为 casinoCoin）。
        /// 失败返回 -1（调用方据此"不把任何东西当货币"，宁可不动也不误伤）。
        /// </summary>
        internal static int CoinType
        {
            get
            {
                if (_coinType < 0)
                {
                    _coinType = -1;
                    try
                    {
                        string name = TraderInfo.CurrencyItem;
                        if (!string.IsNullOrEmpty(name))
                        {
                            ItemValue iv = ItemClass.GetItem(name);
                            if (iv != null && iv.type >= 0) _coinType = iv.type;
                        }
                    }
                    catch
                    {
                        _coinType = -1;
                    }
                }
                return _coinType;
            }
        }

        /// <summary>
        /// 精确判定某堆是不是货币。**只用 ItemClass type 全等比较，禁用名称 Contains**
        /// （否则 casinoCoin / casinoCoinCoupon 之类会被一锅端）。拿不到货币类型时恒 false。
        /// </summary>
        internal static bool IsCoin(ItemStack st)
        {
            if (st == null || st.IsEmpty()) return false;
            int t = CoinType;
            return t >= 0 && st.itemValue.type == t;
        }

        /// <summary>
        /// 把玩家背包+工具带的实体币全部存入银行（反射 BankOps.DepositAll）。
        /// 返回实际存入数量（0 = 没币可存 / 银行不可用）。bankMissing=true 表示银行 DLL 缺席
        /// （调用方据此决定不弹"已存银行"提示，货币其实仍在背包）。
        /// </summary>
        internal static long DepositAllCoins(EntityPlayerLocal player, out bool bankMissing)
        {
            bankMissing = false;
            EnsureProbed();
            if (!_available || _mDepositAll == null || player == null)
            {
                bankMissing = true;
                return 0L;
            }
            try
            {
                object ret = _mDepositAll.Invoke(null, new object[] { player });
                long actual = (ret is long) ? (long)ret : 0L;
                if (actual > 0L)
                    SnLog.Info("倾倒联动银行：实体币已存入 " + actual + "，账户余额 " + GetBalance(player.entityId));
                return actual < 0L ? 0L : actual;
            }
            catch (Exception e)
            {
                // 反射目标内部异常包在 TargetInvocationException 里，取底层消息便于排查。
                SnLog.Warn("倾倒联动银行存款失败（货币保留在背包）："
                    + (e.InnerException != null ? e.InnerException.Message : e.Message));
                bankMissing = true;
                return 0L;
            }
        }

        /// <summary>查账户余额（反射 BankStore.Get）。失败返回 -1（提示里不显示余额）。</summary>
        internal static long GetBalance(int entityId)
        {
            EnsureProbed();
            if (_mGetBalance == null) return -1L;
            try
            {
                object ret = _mGetBalance.Invoke(null, new object[] { entityId });
                return (ret is long) ? (long)ret : -1L;
            }
            catch
            {
                return -1L;
            }
        }

        /// <summary>
        /// 数玩家背包 + 工具带里的实体币总数（与银行 BankOps.CountCoin 同口径，
        /// 不受仓储 IncludeToolbelt 影响——存钱就该存全部的币）。拿不到货币类型返回 0。
        /// </summary>
        internal static long CountPlayerCoins(EntityPlayerLocal player)
        {
            if (player == null || CoinType < 0) return 0L;
            try
            {
                ItemValue coin = ItemClass.GetItem(TraderInfo.CurrencyItem);
                if (coin == null) return 0L;
                long n = 0L;
                if (player.bag != null) n += player.bag.GetItemCount(coin);
                if (player.inventory != null) n += player.inventory.GetItemCount(coin);
                return n;
            }
            catch
            {
                return 0L;
            }
        }
    }
}
