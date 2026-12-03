using System;
using HarmonyLib;
using UnityEngine;

namespace XinCompass
{
    /// <summary>
    /// 指针实时转向：挂在原版 ItemAction.OnHoldingUpdate（每帧、手持物品时回调）。
    ///
    /// 这条 API 链是原版自己在用的（ItemActionLauncher 火箭筒靠 get_model + FindInChilds 找发射口）：
    ///   ItemActionData.invData.model        → 手持模型根节点
    ///   Extensions.FindInChilds(t, "needle", true) → 找到指针子节点
    ///
    /// v1.4.1 起：角度改为「盘面坐标系」求解，不再用「世界方位角 - 玩家 yaw」的旧口径。
    ///   旧口径的问题：TickPose 把模型根冻结成 Euler(RaisePitch=-70 / IdlePitch=-22, 0, 0)，
    ///   盘面是倾斜的，而针仍按「绕局部 Z 转一个世界 yaw 差角」求解 —— 等于假设盘面水平；
    ///   倾斜后世界水平方向投到盘面上的分量被压缩 cos(70°)≈0.34 ⇒ 指错方向，走动时偏差随 yaw 变 ⇒ 绕圈。
    ///   （旧注释里 shell_Compass rotation=(270,0,0) 那条推导的前提已被 TickPose 覆盖，属过期注释，已删。）
    ///
    /// 新口径（每帧）：
    ///   n = 盘面朝外方向 = 针父节点（模型根）的 up
    ///   d = (目标-玩家) 在水平面上的投影，再去掉 n 分量（投到盘面内）
    ///   needle.rotation = LookRotation(d, n)，再绕 n 套 OffsetDeg 标定角
    ///   d 退化（目标几乎在法线方向）时退回旧口径兜底
    /// 平滑：世界方向向量时间常数平滑 + 世界空间限速 Slerp（RotateTowards），不瞬移。
    ///
    /// ⚠ NeedleAxis 需游戏内实测确认（见文件内 FAQ 注释）。
    /// </summary>
    internal static class CompassNeedle
    {
        const string TargetItem = "xinCompass";
        const string NeedleNode = "needle";

        /// <summary>实测发现指向系统性偏一个固定角度时，这里补（默认 0；方向反了给 180）。</summary>
        internal static float OffsetDeg = 0f;

        /// <summary>
        /// 指针模型里「指向」的那个局部轴。v1.4.6 起：由 ProbeModel 在运行期按 Renderer.localBounds 最长分量自动探测，
        /// 也可用控制台 `ore axis x|y|z` 现场改（NeedleAxis 与 LookRotation 的局部 +Z 之间的固定旋转在 Round 求解里套用）。
        /// ⚠ 若进游戏后指针指向第 4 象限（差 90°），改成 X 或 Z；差 180° 保持本轴把 OffsetDeg 设 180（`ore needle 180`）。
        /// </summary>
        internal static Vector3 NeedleAxis = new Vector3(0f, 0f, 1f);

        /// <summary>方向平滑时间常数（1/s，越大越跟手）。</summary>
        const float SmoothRate = 10f;
        /// <summary>世界空间限速（度/秒），防止每帧瞬移抖动。</summary>
        const float MaxDegPerSec = 720f;


        static bool _firstAnnounced;
        static int _missLoggedForAngle;
        static bool _modelProbed;

        internal static void Tick(ItemActionData _actionData)
        {
            if (_actionData == null) return;
            ItemInventoryData inv = _actionData.invData;
            if (inv == null) return;

            ItemValue iv = inv.itemValue;
            if (iv == null) return;
            ItemClass ic = iv.ItemClass;
            if (ic == null || ic.GetItemName() != TargetItem) return;

            Transform model = inv.model;
            if (model == null) return;

            // 第一次拿在手上时把手上那个模型自述一遍：它是不是我们的 prefab、有几个渲染件、指针在不在
            if (!_modelProbed) ProbeModel(model);

            // 手持姿态：平时微立起来（低头能看到盘面），左键（项目既有 Primary 键）按住时
            // 举到眼前放大，看清指针。姿态独立于"有没有目标"，所以放在 HasTarget 判断之前。
            try { TickPose(inv, model); } catch { }

            if (!CompassScan.HasTarget) return;

            Transform needle = model.FindInChilds(NeedleNode, true);
            if (needle == null)
            {
                // 找不到指针节点只提醒一次，避免刷屏
                if (model.GetInstanceID() != _missLoggedForAngle)
                {
                    _missLoggedForAngle = model.GetInstanceID();
                    XinLog.Warn(" 手持模型里找不到子节点 \"" + NeedleNode + "\"，指针不会转（模型根：" + model.name + "）");
                }
                return;
            }

            Entity holder = inv.holdingEntity;
            if (holder == null) return;

            Vector3 p = holder.position;
            float dx = CompassScan.TargetWorld.x - p.x;
            float dz = CompassScan.TargetWorld.z - p.z;

            // 站在矿脉正上方时方位角没有意义，保持上一帧角度
            if (dx * dx + dz * dz < 0.0001f) return;

            // 目标的世界方位（正北=0、顺时针）—— 只用于日志与兜底口径
            float bearing = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;

            // v1.4.6：法线来源优先「盘面网格 shell_Compass」——模型根被 TickPose 冻结成 Euler(负 pitch,0,0)，
            // 它的 up 才是盘面朝外；针的父节点在举起时被重挂到相机，不再等于盘面
            Transform faceT = needle.FindInChilds("shell_Compass", true);
            if (faceT == null) faceT = needle.parent != null ? needle.parent : model;
            Vector3 flat = new Vector3(dx, 0f, dz).normalized;

            Vector3 n = Vector3.up;
            Vector3 d = flat;
            float nPitch = 0f;
            bool solved = false;
            try
            {
                // ① 盘面法线 n：模型根被 TickPose 固定为 Euler(-70/-22, 0, 0)，其 up 即「盘面朝外」
                n = faceT.up;
                if (n.sqrMagnitude < 1e-6f) n = Vector3.up;
                n.Normalize();
                nPitch = 90f - Vector3.Angle(n, Vector3.up);

                // ② 世界水平方向 → 投到盘面内（去掉 n 分量）
                d = flat - n * Vector3.Dot(flat, n);
                if (d.sqrMagnitude > 1e-4f)
                {
                    d.Normalize();
                    solved = true;
                }
            }
            catch { }

            if (solved)
            {
                // ③ 平滑：当前针轴 → 世界方向 d（时间常数）
                float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);
                float k = 1f - Mathf.Exp(-SmoothRate * dt);
                Vector3 curAxis = needle.rotation * NeedleAxis;
                if (curAxis.sqrMagnitude < 1e-6f || Vector3.Dot(curAxis, d) < 0f)
                    curAxis = d;                       // 首次 / 反向时不做 180° 绕圈插值
                Vector3 blended = Vector3.Slerp(curAxis, d, k);
                // v1.4.7：过渡帧的 blended 可能带 n 分量（curAxis 是世界姿态换算来的）——
                // 先投到盘面内，避免 LookRotation 把 up 正交化成「n 的投影」导致指针斜插盘面；∥n 时退回目标 d
                Vector3 b = Vector3.ProjectOnPlane(blended, n);
                if (b.sqrMagnitude < 1e-4f) b = d;

                // ④ 盘面坐标系求解：指向轴对齐 b，up 取盘面法线 n，再绕 n 套标定角
                Quaternion look = Quaternion.LookRotation(b, n) * Quaternion.FromToRotation(NeedleAxis, Vector3.forward);
                Quaternion target = Quaternion.AngleAxis(OffsetDeg, n) * look;

                // ⑤ 世界空间限速，一帧最多 MaxDegPerSec*dt 度
                needle.rotation = Quaternion.RotateTowards(needle.rotation, target, Mathf.Max(1f, MaxDegPerSec * dt - 0.01f));

                if (!_firstAnnounced)
                {
                    _firstAnnounced = true;
                    LogNeedleEvidence(needle, model, faceT, n, nPitch);
                    _residualCheckAt = Time.time + 1f;   // 姿态限速追赶一帧后再补残差
                    XinLog.Info(" 已生效：手持指南针的指针开始转向（盘面坐标系求解；目标 " + CompassScan.TargetChinese
                        + "，方位 " + Mathf.Round(bearing) + "°，盘面法线仰角 " + Mathf.Round(nPitch) + "°，指向轴 " + NeedleAxis.ToString() + "，偏移 " + OffsetDeg + "°）");
                }
                if (_residualCheckAt > 0f && Time.time >= _residualCheckAt)
                {
                    LogNeedleResidual(needle, d, n, model);
                    _residualCheckAt = 0f;
                }

                return;
            }

            // ── 兜底：盘面几乎朝上 / 目标几乎在法线上时 d 退化 ──
            // v1.4.6：兜底不再用局部 Z 欧拉（那是另一个平面，目标贴近投影轴时会突跳换面）——
            // 直接保持上一帧姿态，等主分支重新可解再继续（needle.rotation 不动）。

            if (!_firstAnnounced)
            {
                _firstAnnounced = true;
                XinLog.Info(" 已生效：手持指南针的指针开始转向（盘面退化 → 保持上一帧姿态不换平面；目标 "
                    + CompassScan.TargetChinese + "，方位 " + Mathf.Round(bearing) + "°）");
            }
        }

        internal static void Reset()
        {
            // v1.4.7：重进世界 / 重新拿指南针时允许重新取证、重新探测轴、重新打姿态日志
            _firstAnnounced = false;
            _evidenceLogged = false;
            _evidResidualLogged = false;
            _modelProbed = false;
            _poseLogged = false;
        }

        // ── 手持姿态：平时微立起来，按住左键（项目既有 Primary 键）举到眼前放大 ────
        // 为什么不靠 prefab：第一人称手部挂点由 HoldType 决定，物品模型是"平躺"进手心的，
        // 平视只能看到一条边。这里在运行时改模型自身的局部变换，不重建资源、不新增按键。
        const float RaiseScaleMul = 2.4f;
        const float IdlePitch = -22f;   // 平时：盘面朝玩家上方 22°，低头即可看到
        const float RaisePitch = -70f;  // 举起：盘面正对眼睛偏上

        // 举起时的位置：z 是离眼睛的距离，y 抬高让表离开画面下缘、也不被手挡在盘面上
        // （2026-11-14 二次微调：0.06 → 0.02，整体下移到画面中部）
        static readonly Vector3 RaiseLocalPos = new Vector3(0f, 0.02f, 0.30f);

        // 平时把表从手心里"抬出来"：只加一点点上移，位置以引擎给的初始值为基准
        static readonly Vector3 IdleOffset = new Vector3(0f, 0.03f, 0f);

        static bool _raised;
        static Transform _posedModel;
        static Transform _origParent;
        static Vector3 _origLocalPos = Vector3.zero;
        static Vector3 _idleLocalPos = Vector3.zero;
        static bool _idleCaptured;
        static Quaternion _origLocalRot = Quaternion.identity;
        static Vector3 _origLocalScale = Vector3.one;
        static bool _poseLogged;

        static void TickPose(ItemInventoryData inv, Transform model)
        {
            EntityPlayerLocal p = null;
            try { p = inv.holdingEntity as EntityPlayerLocal; } catch { }
            if (p == null || model == null) return;
            try { if (p.IsDead()) { RestorePose(); return; } } catch { }

            // 换了物品 / 重新装备 → 先把上一份还原
            if (_posedModel != null && _posedModel != model) RestorePose();

            bool want = false;
            try
            {
                want = p.playerInput != null && p.playerInput.Primary != null && p.playerInput.Primary.IsPressed;
            }
            catch { }
            if (CompassGui.IsOpen) want = false;   // 开着选矿窗口时不抢左键

            if (want != _raised)
            {
                if (want) EnterPose(p, model);
                else RestorePose();
            }

            if (!_idleCaptured && !_raised)
            {
                _idleCaptured = true;
                _idleLocalPos = model.localPosition;
            }

            if (_raised)
            {
                model.localPosition = RaiseLocalPos;
                model.localRotation = Quaternion.Euler(RaisePitch, 0f, 0f);
                model.localScale = _origLocalScale * RaiseScaleMul;
            }
            else
            {
                // 平时：盘面立起 22°，并把表从手心里往上抬一点，让盘面露出来
                // （可以偏小、细节不清，但方向要能看见）
                model.localPosition = _idleLocalPos + IdleOffset;
                model.localRotation = Quaternion.Euler(IdlePitch, 0f, 0f);
            }
        }

        static void EnterPose(EntityPlayerLocal p, Transform model)
        {
            if (p.cameraTransform == null) return;
            _origParent = model.parent;
            _origLocalPos = model.localPosition;
            _origLocalRot = model.localRotation;
            _origLocalScale = model.localScale;

            model.SetParent(p.cameraTransform, false);
            model.localPosition = RaiseLocalPos;
            model.localRotation = Quaternion.Euler(RaisePitch, 0f, 0f);
            model.localScale = _origLocalScale * RaiseScaleMul;

            _posedModel = model;
            _raised = true;
            if (!_poseLogged)
            {
                _poseLogged = true;
                XinLog.Info(" 已生效：按住左键把指南针举到眼前（放大 " + RaiseScaleMul + " 倍，盘面正对视线）");
            }
        }

        static void RestorePose()
        {
            Transform m = _posedModel;
            _posedModel = null;
            _raised = false;
            if (m == null) return;
            try
            {
                m.SetParent(_origParent, false);
                m.localPosition = _idleLocalPos + IdleOffset;
                m.localRotation = Quaternion.Euler(IdlePitch, 0f, 0f);
                m.localScale = _origLocalScale;
            }
            catch { }
        }

        /// <summary>
        /// v1.4.6：运行期探测指针的「指向轴」—— 取指针本件（或其子 MeshFilter/MeshRenderer）localBounds 的最长分量。
        /// 探不到就回退 +Z（= LookRotation 的 +Z，最省事的约定），绝不抛异常。
        /// </summary>
        static void ProbeNeedleAxis(Transform nd)
        {
            try
            {
                Renderer rd = nd.GetComponent<Renderer>();
                if (rd == null) rd = nd.GetComponentInChildren<Renderer>(true);
                if (rd == null)
                {
                    NeedleAxis = Vector3.forward;
                    XinLog.Info(" 指针轴探测：指针节点没有 Renderer，回退 +Z");
                    return;
                }
                Vector3 bs = rd.localBounds.size;
                // v1.4.7：先按缩放折算尺寸（子节点 localBounds 不在 nd 坐标系里，lossyScale 逐轴取比值），
                // 再把「本地最长轴方向」经世界转回 nd 本地 —— 渲染件自带旋转（如 shell_Compass (270,0,0)）时必须折算
                Transform rt = rd.transform;
                while (rt != null && rt.parent != null && rt != nd)
                {
                    Vector3 ps = rt.parent.lossyScale;
                    var mine = new Vector3(
                        Mathf.Approximately(rt.lossyScale.x, 0f) ? 1f : Mathf.Abs(rt.lossyScale.x),
                        Mathf.Approximately(rt.lossyScale.y, 0f) ? 1f : Mathf.Abs(rt.lossyScale.y),
                        Mathf.Approximately(rt.lossyScale.z, 0f) ? 1f : Mathf.Abs(rt.lossyScale.z));
                    bs.x *= Mathf.Abs(ps.x) / mine.x;
                    bs.y *= Mathf.Abs(ps.y) / mine.y;
                    bs.z *= Mathf.Abs(ps.z) / mine.z;
                    rt = rt.parent;
                    if (rt == nd) break;
                }
                Vector3 aLocal = Vector3.forward;
                if (bs.x >= bs.y && bs.x >= bs.z) aLocal = Vector3.right;
                else if (bs.y >= bs.z) aLocal = Vector3.up;
                // 渲染件本地轴 → 世界方向 → needle 本地方向（同一向量换了两次坐标系）
                Vector3 aWorld = rd.transform.rotation * aLocal;
                Vector3 aInNeedle = nd.InverseTransformDirection(aWorld);
                if (aInNeedle.sqrMagnitude < 1e-8f) aInNeedle = aLocal;
                aInNeedle.Normalize();
                float ax = Mathf.Abs(aInNeedle.x), ay = Mathf.Abs(aInNeedle.y), az = Mathf.Abs(aInNeedle.z);
                Vector3 axis = ax >= ay && ax >= az ? Vector3.right : (ay >= az ? Vector3.up : Vector3.forward);
                NeedleAxis = axis;
                XinLog.Info(" 指针轴探测：渲染件 " + rd.transform.name + " localBounds=" + bs.ToString("F4")
                    + " / 世界方向=" + aWorld.normalized.ToString("F3")
                    + " / needle 本地方向=" + aInNeedle.ToString("F3")
                    + " → NeedleAxis=" + axis.ToString() + "（可用 `ore axis x|y|z` 现场改）");
            }
            catch (Exception e)
            {
                NeedleAxis = Vector3.forward;
                XinLog.Warn(" 指针轴探测异常，回退 +Z：" + e.Message);
            }
        }

        static bool _evidenceLogged;
        static bool _evidResidualLogged;
        static float _residualCheckAt = 0f;

        /// <summary>v1.4.7：姿态稳定一帧后打一条残差日志（期望方向 d、当前针轴、夹角、n 与 model.up 的符号）。</summary>
        static void LogNeedleResidual(Transform needle, Vector3 d, Vector3 n, Transform model)
        {
            if (_evidResidualLogged) return;
            _evidResidualLogged = true;
            try
            {
                Vector3 axis = needle.rotation * NeedleAxis;
                if (axis.sqrMagnitude < 1e-8f) axis = needle.forward;
                axis.Normalize();
                float ang = Vector3.Angle(axis, d);
                float dotModel = model != null ? Vector3.Dot(n, model.up) : 0f;
                XinLog.Info(" 指针取证（一次性·残差）· 期望 d = " + d.ToString("F3")
                    + " / 当前针轴 = " + axis.ToString("F3")
                    + " / 夹角 = " + Mathf.Round(ang * 10f) / 10f + "°"
                    + " / Dot(n, model.up) = " + (dotModel >= 0f ? "+" : "-") + Mathf.Abs(dotModel).ToString("F3"));
            }
            catch (Exception e) { XinLog.Warn(" 指针残差日志异常：" + e.Message); }
        }

        /// <summary>v1.4.6：一次性取证日志（横向对比 needle 姿态、法线来源与选中法线）。</summary>
        static void LogNeedleEvidence(Transform needle, Transform model, Transform faceT, Vector3 n, float nPitch)
        {
            if (_evidenceLogged) return;
            _evidenceLogged = true;
            try
            {
                string shellUp = "<无>";
                Vector3 shellN = Vector3.zero;
                Transform shell = needle.FindInChilds("shell_Compass", true);
                if (shell != null)
                {
                    Vector3 u = shell.up;
                    shellN = u.sqrMagnitude > 1e-6f ? u.normalized : Vector3.up;
                    shellUp = shellN.ToString("F3") + "（仰角 " + Mathf.Round(90f - Vector3.Angle(shellN, Vector3.up)) + "°）";
                }
                Vector3 pUp = needle.parent != null ? needle.parent.up : Vector3.zero;
                Vector3 mUp = model != null ? model.up : Vector3.zero;
                XinLog.Info(" 指针取证（一次性）· NeedleAxis = " + NeedleAxis.ToString()
                    + " / localEuler = " + needle.localRotation.eulerAngles.ToString("F1")
                    + " / worldUp = " + needle.up.ToString("F3")
                    + " / worldRight = " + needle.right.ToString("F3")
                    + " / worldForward = " + needle.forward.ToString("F3"));
                XinLog.Info(" 指针取证（一次性）· 法线来源 = " + (faceT == null ? "<null>" : faceT.name)
                    + " / 选中 n = " + n.ToString("F3") + "（仰角 " + Mathf.Round(nPitch) + "°）"
                    + " / model.up = " + mUp.ToString("F3")
                    + " / parent.up = " + pUp.ToString("F3")
                    + " / shell_Compass.up = " + shellUp
                    + " / NeedleAxis = " + NeedleAxis.ToString());
            }
            catch (Exception e) { XinLog.Warn(" 指针取证日志异常：" + e.Message); }
        }
        /// <summary>手持模型自述：判断手上那个东西到底是不是 inflate 指南针（还是引擎的皮革兜底）。</summary>
        static void ProbeModel(Transform model)
        {
            _modelProbed = true;
            try
            {
                MeshRenderer[] rs = model.GetComponentsInChildren<MeshRenderer>(true);
                XinLog.Info(" 手持模型自述 · 根节点 = " + model.name
                    + " / 子节点数 = " + (model.childCount)
                    + " / 渲染件 = " + rs.Length
                    + " / 局部缩放 = " + model.localScale.ToString("F3"));

                bool expectsOurs = model.name.IndexOf("xin_compass_prefab", StringComparison.OrdinalIgnoreCase) >= 0
                                   || model.FindInChilds("shell_Compass", true) != null;
                if (!expectsOurs)
                    XinLog.Err(" 手上显示的不是指南针模型（根名 " + model.name
                        + "）。说明引擎取模型时返回了空，走到了它的皮革兜底（ItemClass.CloneModel → leather.fbx）。");

                for (int i = 0; i < rs.Length && i < 12; i++)
                {
                    MeshRenderer r = rs[i];
                    Bounds b = r.bounds;
                    XinLog.Info(" 手持模型自述 · [" + i + "] " + r.transform.name
                        + " 可见=" + r.enabled
                        + " 活动=" + r.gameObject.activeSelf
                        + " 世界包围盒=" + b.size.ToString("F3")
                        + " 中心=" + b.center.ToString("F3")
                        + " 材质=" + (r.sharedMaterial == null ? "<null>" : r.sharedMaterial.name)
                        + " 着色器=" + (r.sharedMaterial == null || r.sharedMaterial.shader == null ? "<null>" : r.sharedMaterial.shader.name));
                }

                Transform nd = model.FindInChilds(NeedleNode, true);
                XinLog.Info(" 手持模型自述 · 指针节点 needle = " + (nd == null ? "<没找到>" : "找到，位置 " + nd.localPosition.ToString("F3")));
                if (nd != null) ProbeNeedleAxis(nd);
            }
            catch (Exception e)
            {
                XinLog.Warn(" 手持模型自述异常：" + e.Message);
            }
        }
    }

    /// <summary>基类 Postfix：子类 override OnHoldingUpdate 时若调用 base，一样会经过这里。</summary>
    [HarmonyPatch(typeof(ItemAction), "OnHoldingUpdate", new Type[] { typeof(ItemActionData) })]
    internal static class Patch_XinCompassNeedle
    {
        static void Postfix(ItemActionData _actionData)
        {
            try { CompassNeedle.Tick(_actionData); } catch { }
        }
    }
}
