# ZZZ_XinMod_UL · 源码开发与维护手册

> **这份文档给接手的人看**：模组是怎么写的、每个模块落在哪、怎么编译、怎么加新功能、哪里会踩坑。
> 模组目录里的那份 `README.md` 只做介绍（玩家向），实现细节全在这里。
> 最后更新：2026-11-08　｜　当前模组版本：2.13.66（Hub v2.6.0 / 血月 v2.0.0）

---

## 0. 三十秒速查

| 项 | 值 |
|---|---|
| 游戏根 | `E:\Steam\steamapps\common\7 Days To Die` |
| 模组目录（只放产物） | `Mods\ZZZ_XinMod_UL` |
| 工作区（源码 + 文档） | `D:\我的资料\Agent工作区\七日杀MOD制作工作区` |
| 编译器 | `C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe`（**没有 .NET SDK，`dotnet build` 必失败**） |
| Harmony | `Mods\0_TFP_Harmony\0Harmony.dll`（**不在** Managed 目录） |
| 游戏日志 | `C:\Users\<用户>\AppData\Roaming\7DaysToDie\logs\output_log_client__*.txt` |
| 权威规范 | 工作区 `7DTD-MOD-SPEC.md`（铁律）+ `MEMORY.md`（索引/坑位/工作清单） |

**改代码的固定节奏**：工作区改源码 → 工作区跑 build 脚本 → 产物落进模组 → 反编译核对 → 重启看日志版本号。

---

## 1. 环境与工具链

- 游戏 **V2.6**，大修 **Undead Legacy 2.7**；**实现基准是原版**，UL 只是兼容目标（代码只引 `Assembly-CSharp`，不引 `UndeadLegacy.dll`）
- BepInEx **5.4.23.5**：`BepInEx\core\BepInEx.dll` + `BepInEx\core\0Harmony.dll`(2.9)
- 反编译：ILSpyCmd 9.1.0（`C:\Users\Administrator\.workbuddy\binaries\tools\ilspycmd\9.1.0\ilspycmd.dll`）——**遇中文路径会静默失败，先把 DLL 复制到 ASCII 路径再编**
- 现成的反编译产物在 `工作区\artifacts\`：`assembly_csharp_full.txt`（约 72 万行，全量）、`源码\\Source\\_decomp\full\`（按类拆好的单文件）、`源码\\Source\\_decomp\UndeadLegacy.decompiled.cs`

### csc 引用组合（两个模板，直接抄）

**A. 原生 mod DLL（IModApi 路线）**
```
mscorlib  System  System.Core  netstandard  Assembly-CSharp
UnityEngine.dll  UnityEngine.CoreModule.dll  LogLibrary  + Mods\0_TFP_Harmony\0Harmony.dll
```

**B. BepInEx 插件**
```
A 的全部  +  BepInEx\core\BepInEx.dll  +  BepInEx\core\0Harmony.dll
按需：UnityEngine.InputLegacyModule.dll（用 Input）、UnityEngine.PhysicsModule.dll（用 Physics）、Newtonsoft.Json.dll
```

- **CS0012 的真因是漏引 `netstandard.dll`**，不是"不能引 CoreModule"
- 用 `Input` 必须加 `InputLegacyModule`；`AnimationEvent` 要 `UnityEngine.AnimationModule`
- 老 csc（.NET Framework 版）只到 C#5：不能用 `nameof` / `out var` / 模式匹配（Roslyn 版没这个限制，本项目都用 Roslyn）

---

## 2. 三种 DLL 形态：决定放哪、怎么写入口

| 形态 | 入口写法 | 放哪 | 谁加载 |
|---|---|---|---|
| **原生 mod DLL** | `public class XxxInit : IModApi` + `InitMod(Mod _modInstance)` | **模组根目录** | 游戏 `Mod.LoadAssemblies()` |
| **BepInEx 插件** | `[BepInPlugin] public class XxxInit : BaseUnityPlugin` | **`BepInEx\plugins\`**（模组里的 `plugins\` 只是打包源，不入此目录不生效） | BepInEx 预加载器 |
| **XML 补丁** | `<append xpath=...>` | `Config\`，**文件名必须与原版同名** | 游戏 XML patch |

三条引擎硬约束（决定了为什么全塞一个文件夹）：

1. `Mod.LoadAssemblies()` 用 `SdDirectory.GetFiles(Path)`，**只扫 mod 根目录、不递归** → 原生 DLL 不能放子目录
2. XML 补丁必须在 `Config\` 根且**与原版同名**（`items.xml`/`buffs.xml`…），自造文件名静默不加载
3. `ModManager` **只扫 `Mods\` 的一级目录** → 整合模组内部不能再嵌套独立 mod

**`IModApi` 必须真实现**：只写同名 `InitMod` 方法不算，游戏用 `typeof(IModApi).IsAssignableFrom(type)` 判定；漏了的话日志是 `No ModAPI found in mod DLLs`，所有补丁静默不生效。

---

## 3. 功能 → 源码 → 产物 → 配置 对照表

| 功能 | 源码（工作区） | 产物 | 配置 | 形态 |
|---|---|---|---|---|
| **控制中心 Hub v2.6.0** | `源码\\Source\控制中心\` → `Hub.cs`(212 KB) / `HubUi.cs`(自绘控件库) / `HubKeys.cs` / `HubSwitches.cs` / `HubStorageNet.cs` / `perf\`(8 个) | `2_Hub.dll`（模组根） | `2_Hub.cfg` | 原生 mod DLL |
| **血月激励与宠物 v2.0.0** | `源码\\Source\血月激励与宠物\` → `CareerCore.cs`(入口/配置/判定/4 补丁) / `CareerGrowth.cs`(成长·称号·专精) / `CareerRewards.cs`(12 步流水线) / `PetSystem.cs` / `DawnEvents.cs` / `CareerApi.cs`(跨 DLL 接口) | `plugins\XinBloodMoonCareer.dll` + `BepInEx\plugins\` | `BloodMoonCareer.cfg` | BepInEx 插件 |
| **随机事件系统 v1.2.0** | `源码\\Source\随机事件系统\` → `XinRandomEvents.cs`(调度) / `RandomEventsImpl1.cs`(事件 A) / `RandomEventsImpl2.cs`(事件 B) | `plugins\XinRandomEvents.dll` | `XinRandomEvents.cfg` | BepInEx 插件 |
| **空仓自动换弹 v1.0.0** | `源码\\Source\空仓自动换弹\` → `EmptyReloadQoL.cs` | `4_EmptyReloadQoL.dll`（**模组根**） | `4_EmptyReloadQoL.cfg` | 原生 mod DLL（`EmptyReloadQoLInit : IModApi`） |
| **收枪自动补弹 v1.0.0** | `源码\\Source\自动补弹\` → `AutoMagRefill.cs`（入口/配置/状态机/3 补丁）/ `build_automagrefill.ps1` / `autodeploy_automagrefill.ps1` | `4_AutoMagRefill.dll`（模组根） | `4_AutoMagRefill.cfg` | 原生 mod DLL（`AutoMagRefillInit : IModApi`） |
| **僵尸掉落速收 v1.0.0** | `源码\\Source\僵尸掉落速收\` → `LootPickup.cs`（只扫实体表）/ `check_lootpickup_redline.ps1`（红线自检）/ `build_lootpickup.ps1` / `autodeploy_lootpickup.ps1` | `6_XinLootPickup.dll`（模组根） | `6_XinLootPickup.cfg` + Hub 热键表 | 原生 mod DLL |
| **配件品质化显示**（纯配置，无 DLL） | `源码\\Source\配件品质化显示\` → `gen_quality_display.py`（幂等生成器） | `Config\item_modifiers.xml`（+35 DisplayType/+116 display_value）、`Config\ui_display.xml`（+35 段）、`Config\Localization.txt`（+11 键/35 条描述尾注） | — | XML 配置 |
| 旧 v1.0.1（已停用） | `源码\\Source\_disabled_v101\血月奖励\` | —（DLL 已改名 `.disabled_v101`） | — | 历史参考 |
| **实体降载桥接 v1.0.0** | `源码\\Source\实体降载桥接\` → `EntityLodBridge.cs`（5 个 Hub 开关反射登记 + 血月自动豁免）/ `build.ps1` | `10-002_EntityLodBridge.dll` → `BepInEx\plugins\`（真加载）+ `Mods\ZZZ_XinMod_UL\plugins\`（副本，同 md5） | 无独立 cfg（开关状态在 Hub 面板） | BepInEx 插件（`xin.entitylod.bridge`） |

> **其余功能的源码不在本目录**：`AutoFuel` / `BlockRegen` / `TurretTuner` / `TraderOverhaul` / `XinStorageNet` / `AlwaysMiniMap` / `CorpseCleanup` 等
> 在历史工作区 `C:\Users\Administrator\Documents\deepseek-harness\莘禹的工作区\` 或
> `其他文件\\参考归档\\其他文件\\参考归档\\ZZZ_XinMod_UL_参考归档_20261104\Source\`。要改它们先确认哪份是当前版本的源码（对比 DLL 时间戳与版本常量）。

**每个 build 脚本的位置**：与源码同目录，文件名 `build.ps1` / `build_xxx.ps1`（`控制中心` 的较特殊，源码与输出先 stage 到 ASCII 临时目录）。

---

## 4. 编译与部署纪律（最容易被忽略的一节）

### 4.1 编译

```powershell
cd "<工作区>\Source\<功能名>"
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

⚠ **build 脚本里禁止用 `Split-Path -Parent (Split-Path -Parent $PSScriptRoot)` 推模组路径** —— 源码已经不在模组内，这样算出来是工作区根。一律写硬编码：

```powershell
$GAME   = "E:\Steam\steamapps\common\7 Days To Die"
$MODDIR = "$GAME\Mods\ZZZ_XinMod_UL"
$OUT    = "$MODDIR\plugins\Xxx.dll"            # 原生 DLL 则写 $MODDIR\Xxx.dll
$DEPLOY = "$GAME\BepInEx\plugins\Xxx.dll"      # 仅 BepInEx 插件需要
```

### 4.2 部署（游戏正在运行时）

游戏运行中 `Mods\` / `BepInEx\plugins\` 的 DLL 被**文件锁**独占，覆盖会 `Permission denied`：

1. 新 DLL 先落成 `<名字>.dll.new`（引擎只加载 `*.dll`，`.new` 不会被加载）
2. 起一个后台等待任务（看门狗）：轮询 `7DaysToDie.exe`，进程退出后「备份旧件 → 覆盖 → 删 `.new` → 记 SHA256」
3. **完成判据 = 重启后日志里出现新版本号**，不是"文件替换了"。这条踩过三次返工。

### 4.3 验证三步

1. **日志**：`grep` 自己的 `[标签] v版本 已加载` + 相关"已挂载"行 + 无 `Exception`
2. **反编译**：`ilspycmd -t 类名 <新DLL>` 确认新方法/版本常量在位
3. **XML**：用 `ElementTree.parse`（python）过一遍改过的 XML，不要肉眼看

---

## 5. 跨 DLL 通信：只能反射

Hub、血月、仓库网络、银行分属不同程序集，**互相不能引用**（任一方缺失就崩）。

```csharp
// 调用方（Hub 侧）
var t = System.Type.GetType("BloodMoonCareerApi, XinBloodMoonCareer", false);
var m = t.GetMethod("GetTitleRows", BindingFlags.Public | BindingFlags.Static);
var rows = m.Invoke(null, null) as string[];
```

规则：

1. **程序集名 = csc `-out` 的文件名**。部署时改名（如 `Hub.dll` → `2_Hub.dll`）**不影响元数据里的程序集名**，反射仍按原名找
2. **只传基础类型**（`string[]` / `bool` / 数值），不要跨程序集传自定义类
3. **反射结果只在成功时缓存，失败必须下次重试** —— Hub 由游戏 Mod API 加载、BepInEx 插件另一条链路，谁先谁后不保证；缓存了 `null` 会导致面板永久显示"未加载"（这里踩过）
4. 缺件时必须**显示占位文案而不是抛异常**

现有对接口：`源码\\Source\血月激励与宠物\CareerApi.cs` 的 `BloodMoonCareerApi`（4 个静态方法）。

---

## 6. 怎么加一个新功能（照这个顺序做）

**Phase 0 · 核实**（不核实就写 = 赌）
- 引擎行为 → 反编译查 `artifacts\assembly_csharp_full.txt` / `源码\\Source\\_decomp\full\`
- XML 能力 → 查原版 `Data\Config\*.xml` 有没有那个节点/属性
- 所有 item / buff / block 的 `name` **必须回原版 XML 核**（本项目踩过：规格里给的 `rawMeat`/`rottenFlesh`/`blueberries` 全是错的，真名是 `foodRawMeat`/`foodRottingFlesh`/`foodCropBlueberries`）

**Phase 1 · 选手段**
- L1 = XML XPath（默认）→ L2 = C# Harmony（L1 确实做不到才升）
- 判定要写出来：为什么 L1 做不到，别凭"感觉复杂"

**Phase 2 · 写代码** → 工作区 `源码\\源码\\源码\\源码\\Source\<中文功能名>\`

**Phase 3 · 写 build.ps1** → 复制现有脚本改 `$srcs`，输出路径硬编码

**Phase 4 · 编译 → 部署 → 反编译核对**（见第 4 节）

**Phase 5 · 收尾**
- 配置项进 `.cfg`（热键必须是配置项，改键不用重编译）
- 本地化进 `Config\Localization.txt`（19 列 CSV，**描述里不能有 ASCII 逗号**）
- 文档写工作区 `其他文件\\历史文档\\其他文件\\历史文档\\其他文件\\历史文档\\docs\<功能名>\`
- 模组 `README.md` 功能清单补一行（只写玩家向描述）
- 更新 `7DTD-MOD-SPEC.md` 事实库与 `MEMORY.md` 工作清单

---

## 7. 各模块实现摘要（想改哪里看这里）

### 7.1 控制中心 Hub（`2_Hub.dll`，原生 mod DLL）

- **自绘 IMGUI 面板**（不用 XUi）：`HubRenderer` 负责绘制、`HubUi` 是控件库（Button/TabsVertical/BeginScroll/...）
- 面板打开时必须：① 弹出鼠标光标 ② 锁视角 ③ 冻结人物移动 —— 全靠 `vp_FPInput`（`MouseCursorForced` / `AllowGameplayInput` / `m_MoveVector`）+ `vp_Utility.LockCursor`，不需要改 XUi
- **页签机制**：`TabLabels`（显示名数组）+ `TabOrder`（显示序 → 页面编号）+ OnGUI 里 `if (page == N) DrawXxx()`。**加页签三步**：两个数组各补一项（必须等长）+ 分发加分支。`HubCfg.UiTab` 用 `TabLabels.Length - 1` 夹紧，自动适配
- 当前页面编号：`0=开关与热键  1=性能  2=生涯  3=银行  4=仓库网络`
- 「生涯」页（v2.6.0 新增）三个子页签通过 `BloodMoonBridge` 反射血月系统

### 7.2 血月激励与宠物（`XinBloodMoonCareer.dll`，BepInEx 插件）

- **判定核心**：`BloodMoonActive` 的 true→false 跳变即黎明；参与时长按世界时间增量累加（单机退出世界冻结 ⇒ 休息不扣）
- **12 步黎明流水线**在 `CareerRewards.RunDawnPipeline`，顺序固定
- **属性成长**：只存次数 N，7 条常驻 buff + `@$cvar` 绑定，每次 N 变就全量重写 CVar（不增量累加、不漂移）
- **buff 三处同时显示**（左下 HUD / 人物状态栏 / tooltip）：靠 `<display_value value="$cvar">` + `<display_value_key>`，**绝不能写 `display_value_format="time"`**（会把数值当秒数渲染）
- **专精伤害**不走 buff，走 `EntityAlive.DamageEntity` 的 Prefix 改 `ref int _strength`
- **宠物**：`SetAttackTarget` 指定目标 + `moveHelper.SetMoveTo` 跟随 + `SetPosition` 传送；丧尸优先级在 `SetAttackTarget` Prefix 里重定向
- 4 个补丁点：`QuestEventManager.EntityKilled` / `EntityAlive.DamageEntity` / `ItemActionRanged.ExecuteAction` / `EntityAlive.SetAttackTarget`

### 7.3 随机事件系统（`XinRandomEvents.dll`）

- 每日 06:00 调度 + 概率门 + 权重抽选 + 冷却 + 每日上限；血月日及次日黑名单
- 事件实现分散在 `RandomEventsImpl1/2.cs`，统一 `IRandomEvent` 接口（`Start/Update/Terminate/Serialize`）
- 状态文件 `RandomEvents.json`（`.tmp` + `.bak` 原子写）
- 事件在左下 HUD 与人物状态栏的条目靠 `buffs.xml` 里的 marker buff + `SetCustomVar` 每秒刷新

### 7.4 空仓自动换弹（`4_EmptyReloadQoL.dll`）

- 两个补丁：`ItemActionRanged.ExecuteAction` Prefix（记靶标）+ `Entity.PlayOneShot` Prefix（精确吞掉空仓音效）
- 核心结论：**不要用 `Prefix return false` 拦掉整个 ExecuteAction**，会连带丢掉卡壳/禁用/水下/耐久反馈与节流

---

## 8. 坑位 Top 12（踩过，别重复）

1. **`ModInfo.xml` 的 `Name` 只能是 `0-9a-zA-Z_-`**，含空格/中文/单引号 → 整份模组被 ignoring，所有补丁一条不执行
2. **XML 补丁未命中是静默的**（只打一条 warning）→ 交付必须让你去看日志
3. **`<set>` 是整体替换子节点**，不是合并；改物品属性要在 append 的 item 块里写同名 property
4. **任何带 `effect_group` 的物品必须写 `tiered="false"`**，否则不可堆叠、界面按品质显示
5. **原生 DLL 只能放模组根**（不递归扫子目录）；**BepInEx 插件必须进 `BepInEx\plugins\`**
6. **`IModApi` 没实现接口 → 补丁静默不生效**（日志 `No ModAPI found`）
7. **游戏运行时 DLL 被锁** → 只能 `.new` + 看门狗；**完成判据是日志版本号**
8. **csc 漏引 `netstandard.dll` → CS0012**（不是"不能引 CoreModule"）
9. **`Localization.txt` 是 19 列 CSV**，描述里出现 ASCII 逗号会串列
10. **`Inventory.AddItem` 只有 `ItemStack` 重载**（没有 `(ItemValue,int)`）；扣物品在 `Bag.DecItem`
11. **build 脚本不能用 `Split-Path` 推模组路径**（源码在工作区，会算错成工作区根）
12. **反射结果不许缓存 `null`**（加载顺序不保证，会把"未加载"永久锁死）

---

## 9. 待实测 / 未完成（接手时先看这里）

| 项 | 现状 |
|---|---|
| `XinBloodMoonCareer.dll` v2.0.0 + Hub v2.6.0 | **已编译部署，未实机验证**。要看日志 `[BloodMoonCareer] v2.0.0 已加载` / `[Hub] 已加载 v2.6.0`（页签串含「生涯」） |
| 宠物「战友保护」 | 只拦 `SetAttackTarget` 路径，范围伤害型陷阱挡不住 |
| 挑战模式的丧尸强化 | 走 `buffXinBmChallenge`，血月结束后 buff 残留（下次进游戏消失） |
| 驯服心形粒子 | 未实现（找不到稳定粒子 API） |
| 专精武器归类 | 靠命名前缀（`gun*`/`melee*`/含 `Bow`），UL 自研枪若命名不规范会归不到类 |
| 其它历史模块 | 各自的"待实测"项见 `工作区\docs\README_ZZZ_XinMod_UL.md`（1646 行历史详档）与 `MEMORY.md` 第 6.2 节 |

---

## 10. 代码与文档约定

- **注释只写"为什么"，不写"是什么"**：结论 + 反编译行号/文件证据，例如
  `// StepSound 每帧都调，缓存失败会刷屏（Assembly-CSharp:12345）`
- **不写版权声明 / 不标参考来源**（自研与思路改编）；真正逐行借用的第三方代码集中放 `源码\\Source\ThirdParty\` 并保留原声明
- **署名**：源码文件头与文档末尾写 `Xinyu莘禹`；含第三方成果写 `Xinyu莘禹 / 原作者名`
- **文档放工作区** `其他文件\\历史文档\\其他文件\\历史文档\\其他文件\\历史文档\\docs\<功能名>\<日期>_<主题>.md`，模组里只留玩家向 `README.md`
- **每次改动都留证据**：编译产物大小/时间、反编译核对结果、日志原文

---

## 11. 相关文档索引（都在工作区）

| 文档 | 作用 |
|---|---|
| `7DTD-MOD-SPEC.md` | **权威规范**：铁律、XPath 规范、事实库、坑位库（改东西前必读第三节） |
| `MEMORY.md` | 索引 + 环境基线 + 开工协议 + 当前工作清单（第 6.2 节） |
| `其他文件\\历史文档\\docs\README_ZZZ_XinMod_UL.md` | 历史详档（1646 行，19 章，含逐文件说明与功能档案 10.1~10.29） |
| `其他文件\\历史文档\\其他文件\\历史文档\\其他文件\\历史文档\\docs\<功能名>\` | 各功能的实现报告、设计说明、验证清单 |
| `规范\\原规范\\原规范\\原Specs\\Specs\\Specs\\Specs\` | 规格正本（如 `BloodMoonCareerSpec.md`） |
| `Tests\` | 离线单测与实机验收步骤 |
| `artifacts\` | 反编译产物（`assembly_csharp_full.txt`、`源码\\Source\\_decomp\full\`） |
