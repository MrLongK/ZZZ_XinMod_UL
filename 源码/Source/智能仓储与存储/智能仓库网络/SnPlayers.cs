using System;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// 玩家身份取值的统一入口。
    /// 注意：persistentPlayerData 是 EntityPlayerLocal 的字段（不是 EntityPlayer），
    /// 服务端处理远端玩家时更不该依赖它 —— 所以一律走 GameManager.persistentPlayers。
    /// </summary>
    internal static class SnPlayers
    {
        internal static PersistentPlayerData GetPpd(EntityPlayer player)
        {
            if (player == null) return null;
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.persistentPlayers == null) return null;
                return gm.persistentPlayers.GetPlayerDataFromEntityID(player.entityId);
            }
            catch
            {
                return null;
            }
        }

        internal static PlatformUserIdentifierAbs GetId(EntityPlayer player)
        {
            PersistentPlayerData ppd = GetPpd(player);
            return ppd == null ? null : ppd.PrimaryId;
        }

        internal static PersistentPlayerList GetList()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                return gm == null ? null : gm.GetPersistentPlayerList();
            }
            catch
            {
                return null;
            }
        }
    }
}
