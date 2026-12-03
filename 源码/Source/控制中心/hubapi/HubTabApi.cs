// 对外公开入口：让别的插件/热键直接「打开 Hub 面板并切到某个页签」。
//
//   HubApi.RequestTab("waystone");   // 传送网络
//   HubApi.RequestTab("compass");    // 矿脉指南针
//
// v2.9.7：**全局命名空间**，不是 Hub.Api.HubApi —— 外部插件一律用
//   asm.GetType("HubApi", false, false)        // 简单名 == 全名，能命中
// （WaystoneMod.cs:665 就是这么取的；旧版放在 namespace Hub.Api 里，全名是 Hub.Api.HubApi ⇒ 取到 null，
//   于是它只能退回到世界内面板）。改回全局后记得别再给它套 namespace，否则这条又断。
// 行为：先把 HubCfg.ShowPanel 置 true（触发既有 Update 里的收割光标/冻结输入），再切页；
//   组件还没挂载时页签会进 pending 队列，挂载后自动落到目标页。未知 id 只开面板不切页。
using System;

public static class HubApi
{
    public static void RequestTab(string id)
    {
        try
        {
            global::HubRenderer.RequestTab(id);
        }
        catch (Exception)
        {
            // 别的 DLL 在面板还没初始化时点进来：吞掉异常，不要把它弹回调用方
        }
    }
}
