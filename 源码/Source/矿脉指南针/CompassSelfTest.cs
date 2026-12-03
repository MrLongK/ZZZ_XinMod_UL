using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace XinCompass
{
    /// <summary>
    /// 资源自检：游戏一启动（InitMod 阶段）就把「模型路径到底被解析成什么、bundle 能不能读、
    /// prefab 里有什么」全部打一遍日志，不需要玩家进世界。
    ///
    /// 为什么必须自检：手上显示的是别的模型时，引擎的兜底规则（ItemClass.CloneModel，AC 178247）
    /// 会换成 @:Other/Items/Crafting/leather.fbx（一块皮革）。所以「手里是别的东西」
    /// 等价于「模型加载返回 null」，而这两条链路（路径解析 / bundle 读取）都不会往日志里写东西。
    /// </summary>
    internal static class CompassSelfTest
    {
        const string BundleRel = "Resources/xin_compass.unity3d";
        const string PrefabName = "xin_compass_prefab";
        static bool _engineLoadFailed;

        internal static void Run(Mod mod)
        {
            try
            {
                string modName = (mod != null && !string.IsNullOrEmpty(mod.Name)) ? mod.Name : "ZZZ_XinMod_UL";
                string modPath = (mod != null) ? mod.Path : null;

                XinLog.Info(" 自检 ── 开始");
                XinLog.Info(" 自检 · Mod.Name = " + modName + " / Mod.Path = " + (modPath ?? "<null>"));

                // ── 1) 游戏把 Meshfile 的 #@modfolder(...) 解析成什么 ──────────
                string raw = "#@modfolder(" + modName + "):" + BundleRel + "?" + PrefabName + ".prefab";
                string patched = ModManager.PatchModPathString(raw);
                XinLog.Info(" 自检 · Meshfile 原文        = " + raw);
                XinLog.Info(" 自检 · PatchModPathString  = " + (patched == null ? "<null>" : patched));

                DataLoader.DataPathIdentifier dpi = DataLoader.ParseDataPathIdentifier(raw);
                XinLog.Info(" 自检 · 解析 Location=" + dpi.Location
                    + " / BundlePath=" + (dpi.BundlePath == null ? "<null>" : dpi.BundlePath)
                    + " / AssetName=" + (dpi.AssetName == null ? "<null>" : dpi.AssetName)
                    + " / FromMod=" + dpi.FromMod);

                // ── 2) 文件实际在不在 ────────────────────────────────────────
                string absMod = ResolveModDir(modPath);
                string[] candidates = new string[]
                {
                    absMod == null ? null : Path.Combine(absMod, "Resources", "xin_compass.unity3d"),
                    Path.Combine(GameIO.GetApplicationPath(), "Mods", modName, "Resources", "xin_compass.unity3d"),
                    Path.Combine(GameIO.GetApplicationPath(), "Data", "Bundles", "Standalone", BundleRel.Replace('/', Path.DirectorySeparatorChar)),
                };
                for (int i = 0; i < candidates.Length; i++)
                {
                    string c = candidates[i];
                    if (c == null) continue;
                    bool has = File.Exists(c);
                    long len = has ? new FileInfo(c).Length : 0L;
                    XinLog.Info(" 自检 · 候选 " + (i + 1) + " " + (has ? "存在 " + len + " B" : "不存在") + " -> " + c);
                }

                // ── 3) 引擎解析出来的路径，落到图上到底有没有这个文件 ──────
                if (patched != null && dpi.IsBundle && dpi.BundlePath != null)
                {
                    string p = dpi.BundlePath;
                    if (!Path.IsPathRooted(p))
                        p = Path.Combine(GameIO.GetApplicationPath(), "Data", "Bundles", "Standalone", p.Replace('/', Path.DirectorySeparatorChar));
                    XinLog.Info(" 自检 · 引擎实际会打开 = " + p + " -> " + (File.Exists(p) ? "存在" : "【不存在】"));
                }

                // ── 4) 引擎自己的加载接口（先测，避免我手动打开 bundle 造成"重复加载"假阴性）
                try
                {
                    DataLoader.PreloadBundle(raw);
                    XinLog.Info(" 自检 · PreloadBundle 已调用");
                    DumpBundleManager();
                }
                catch (Exception e)
                {
                    XinLog.Warn(" 自检 · PreloadBundle 异常：" + e.Message);
                }

                try
                {
                    GameObject go = DataLoader.LoadAsset<GameObject>(raw, false);
                    _engineLoadFailed = (go == null);
                    XinLog.Info(" 自检 · DataLoader.LoadAsset<GameObject> = " + (go == null ? "【null（这就是手上变成皮革的原因）】" : "OK " + go.name));
                    if (go != null) DumpHierarchy(go.transform, 0);
                }
                catch (Exception e)
                {
                    _engineLoadFailed = true;
                    XinLog.Warn(" 自检 · DataLoader.LoadAsset 异常：" + e.Message);
                }

                // ── 5) 只有引擎自己取不到时才手动开 bundle 探内容
                //      （同一 bundle 第二次 LoadFromFile 会被 Unity 拒掉，所以正常情况下不跑这步）
                if (_engineLoadFailed && candidates[0] != null && File.Exists(candidates[0]))
                    ProbeBundle(candidates[0]);

                XinLog.Info(" 自检 ── 结束");
            }
            catch (Exception e)
            {
                XinLog.Err(" 自检异常：" + e.ToString());
            }
        }

        /// <summary>进入世界后跑一次：确认 items.xml 里的物品真的建立起来了、属性对不对。</summary>
        internal static void RunInWorld()
        {
            try
            {
                XinLog.Info(" 物品自检 ── 开始（世界已加载）");
                ItemClass ic = ItemClass.GetItemClass("xinCompass");
                if (ic == null)
                {
                    XinLog.Err(" 物品自检 · 世界里查不到物品 xinCompass —— Config/items.xml 的补丁没有生效");
                    return;
                }
                XinLog.Info(" 物品自检 · xinCompass 已建立"
                    + " / Meshfile=" + (ic.MeshFile == null ? "<null>" : ic.MeshFile)
                    + " / CanHold=" + ic.CanHold()
                    + " / Stack=" + ic.Stacknumber.Value
                    + " / Action0=" + (ic.Actions == null || ic.Actions[0] == null
                        ? "<无（左键不会扔出去）>"
                        : ic.Actions[0].GetType().Name));
            }
            catch (Exception e)
            {
                XinLog.Warn(" 物品自检异常：" + e.Message);
            }
        }

        static void DumpBundleManager()
        {
            AssetBundleManager inst = AssetBundleManager.Instance;
            if (inst == null)
            {
                XinLog.Info(" 自检 · AssetBundleManager.Instance = <null>");
                return;
            }
            FieldInfo f = typeof(AssetBundleManager).GetField(
                "dictAssetBundleRefs",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null)
            {
                XinLog.Info(" 自检 · 反射找不到 dictAssetBundleRefs");
                return;
            }
            System.Collections.IDictionary dict = f.GetValue(inst) as System.Collections.IDictionary;
            if (dict == null)
            {
                XinLog.Info(" 自检 · dictAssetBundleRefs = <null>");
                return;
            }
            XinLog.Info(" 自检 · 已加载 bundle 数 = " + dict.Count);
            foreach (System.Collections.DictionaryEntry kv in dict)
            {
                // key = bundlePath + 版本号"1"
                string k = kv.Key as string;
                string shown = k == null ? "<null>" : (k.Length > 1 ? k.Substring(0, k.Length - 1) : k);
                XinLog.Info(" 自检 · bundle ref key = " + shown);
            }
        }

        static string ResolveModDir(string modPath)
        {
            if (string.IsNullOrEmpty(modPath)) return null;
            string p = modPath.Replace('\\', '/');
            if (Path.IsPathRooted(p)) return p;
            return Path.Combine(GameIO.GetApplicationPath(), p.Replace('/', Path.DirectorySeparatorChar));
        }

        static void ProbeBundle(string file)
        {
            AssetBundle ab = null;
            try
            {
                ab = AssetBundle.LoadFromFile(file);
                if (ab == null)
                {
                    XinLog.Err(" 自检 · AssetBundle.LoadFromFile 返回 null（bundle 打不开/版本不匹配）: " + file);
                    return;
                }
                string[] names = ab.GetAllAssetNames();
                XinLog.Info(" 自检 · bundle 打开成功，asset 数 = " + (names == null ? 0 : names.Length));
                if (names != null)
                    for (int i = 0; i < names.Length; i++) XinLog.Info(" 自检 · asset[" + i + "] = " + names[i]);

                GameObject go = ab.LoadAsset<GameObject>(PrefabName + ".prefab");
                XinLog.Info(" 自检 · bundle.LoadAsset<GameObject>(\"" + PrefabName + ".prefab\") = "
                    + (go == null ? "<null>" : "OK " + go.name));
                if (go != null) DumpHierarchy(go.transform, 0);
            }
            catch (Exception e)
            {
                XinLog.Warn(" 自检 · bundle 探测异常：" + e.Message);
            }
            // 注意：不 Unload，避免把运行时还要用的 bundle 卸掉
        }

        static void DumpHierarchy(Transform t, int depth)
        {
            if (t == null || depth > 6) return;
            string pad = new string(' ', depth * 2);
            string info = pad + "· " + t.name
                + " pos=" + t.localPosition.ToString("F3")
                + " rot=" + t.localEulerAngles.ToString("F1")
                + " scale=" + t.localScale.ToString("F2");
            MeshFilter mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                info += " mesh=" + mf.sharedMesh.name + "(" + (mf.sharedMesh.triangles == null ? 0 : mf.sharedMesh.triangles.Length / 3) + " tris)";
            MeshRenderer mr = t.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                info += " renderer=" + (mr.enabled ? "on" : "off");
                Material m = mr.sharedMaterial;
                if (m == null) info += " material=<null>";
                else info += " mat=" + m.name + " shader=" + (m.shader == null ? "<null>" : m.shader.name);
            }
            XinLog.Info(" 自检 · hier " + info);
            for (int i = 0; i < t.childCount; i++) DumpHierarchy(t.GetChild(i), depth + 1);
        }
    }
}
