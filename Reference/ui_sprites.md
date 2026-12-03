# IMGUI 能力边界核实（Phase 1 · 只读情报）

- 结论口径：每条的「已验证」＝有本仓库 file:line 或本次命令输出作证；「未验证」＝只有机制推断或需进游戏实测。
- 核实对象是**我们自己的 IMGUI 自绘面板**（`MonoBehaviour + OnGUI`），**不是 XUI sprite 库**（Phase0 已定案）。
- 关键文件：`源码\Source\控制中心\HubUi.cs`、`源码\Source\控制中心\ui\HubIcons.cs`、`源码\Source\控制中心\Hub.cs`、`源码\Source\DecompileCache\Assembly-CSharp.decompiled.cs`（下称 `dec`）、游戏目录 `E:\Steam\steamapps\common\7 Days To Die`。

## 0. 结论摘要

| 能力 | 结论 | 依据类型 |
| --- | --- | --- |
| (a) 自生成 Texture2D 当贴图 | 可行，且已在用（圆角/环/图标全是内存纹理） | 已验证 |
| (b) 原版 / UL 的 XUI atlas（UIAtlas） | 可行：`Resources.Load<UIAtlas>` + `FindObjectsOfTypeAll<UIAtlas>()` + `spriteList` 拿名字与材质；**原版 sprite 名不能离线枚举**，只能运行时遍历 | 已验证（API 面）/ 未验证（实际取图成功率与 UV 换算精度） |
| (c) `Resources.Load` | 可行（原版就这么取 SymbolAtlas），但本项目只打包 DLL、没有自己的 Resources 资产 | 已验证 |
| (d) 文件系统直接读 PNG | 可行，原版 `UIAtlasFromFolder` 就是 `SdFile.ReadAllBytes` + `Texture2D.LoadImage`，sprite 名＝文件名 | 已验证 |
| 真实 sprite 名清单 | 仅能 dump 文件系统型图集（Mod 侧）；原版无法枚举 | 已验证（Mod 侧 dump）/ 无法枚举（原版） |
| tooltip | 原生 `GUI.tooltip` 可用，但**必须自己画**；原版 IMGUI 已有先例 | 已验证 |
| 动效 | 无内建 tween，但项目已有每帧插值先例（Hub 淡入） | 已验证 |
| 文本度量 | `CalcSize / CalcHeight` 精确可用且已在用；`CalcScreenSize` 项目内未用 | 已验证 / 未验证（后者） |
| 像素与缩放 | `GUI.matrix` 缩放下 1 设计像素＝非整数屏幕像素；需自行量化 Scale 或把矩形对齐 `1/Scale` 网格 | 机制推断（部分有代码证据） |
| 红线 | 四个面板全是 MonoBehaviour＋OnGUI，无 XUI 绘制依赖 ⇒ 不改 windows.xml/styles.xml 天然满足 | 已验证 |

## 1. 取图能力（IMGUI 里能用的纹理来源）

### (a) 我们自己程序生成的 Texture2D —— 可行（已验证）
- 范式已在役：`控制中心\HubUi.cs:390` `SolidTex`、`:400` `RoundTex(int radius)`（`:403` 建 `radius*2+4` 见方纹理、`:427-429` 用距离场算 `alpha = Clamp01(radius - dist + 0.5)` 逐像素反锯齿、`:433` `Apply()`）、`:444` `RingTex(int radius,int bw)`（同心环挖空）、`:940` `RingTexFor`。
- 描边框＝九宫格：`:791` `val.border = new RectOffset(radius+1, radius+1, radius+1, radius+1)`；`:847` 注释「改为真像素九宫格 —— 走 `GUI.Box` + `GUIStyle.border`（`RoundStyle`，border=radius+1）」；绘制入口 `:1042` `RoundBox(Rect r, int radius, Color fill, Color border, float borderW)`、`:886` `StrokeRound`、`:1007` `DecorationLayer`。
- 图标同理且更成熟：`ui\HubIcons.cs:39` `private const int Size = 40;`（注释「绘制时缩到 28px，留 1.4 倍余量够反锯齿」）、`:18` 「归一化坐标 [-1,1]，用 4×4 超采样求覆盖率生成反锯齿 alpha」、`:51` `Icon(HubIcon kind, Rect r, Color c)` → `:58` `GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true)`；`:3-4` 注释明确「本模组只打包 DLL，不额外分发 png/资源包」。
- 限制：分辨率固定（`Size=40` 会被拉伸到 28px + 矩阵缩放后的实际像素，非整数时插值）。

### (b) 原版 / UL 的 XUI atlas（`Data\UIAtlases\*`、`Mods\<模组>\UIAtlases\*`）—— 可行，但需运行时反射（已验证 API 面）
- 类型：`UIAtlas`（NGUI 基类，`UIAtlas.spriteList` 为 `List<UISpriteData>`）。`NGUI.dll` 元数据 ASCII 扫描（命令见 §9）命中 `GetSprite=1`、`spriteList=2`、`UISpriteData=3`、`spriteMaterial=2`、`SetAtlas=1`；该 dll 物理存在于 `7DaysToDie_Data\Managed\NGUI.dll`（393728 B）。
- **取 atlas 对象**（两条路，都有原版先例）：
  - `dec:472329` `Resources.Load<UIAtlas>("GUI/Prefabs/SymbolAtlas");`、`:472330` `.../ControllerArtAtlas`；
  - `dec:472331` `UIAtlas[] array = Resources.FindObjectsOfTypeAll<UIAtlas>();`（遍历全部已加载 atlas，`:472334` 取 `array[i].gameObject.name` 当图集名）。
- **取 sprite 名与矩形**：`dec:494189` `foreach (UISpriteData sprite in atlase.Atlas.spriteList)`；`dec:496812` `uIAtlas.spriteList = list;`（`spriteList` 可写，public）。
- **sprite 名 → 所属图集**：`dec:494143` `public UIAtlas GetAtlasForSprite(string _spriteName)`（`MultiSourceAtlasManager`，内部 `Dictionary<string, BaseAtlas> atlasesForSprites` `:494141`）；图集管理器全局登记表 `dec:203195` `public static readonly Dictionary<string, AtlasManagerEntry> atlasManagers`、`:203474` `public static MultiSourceAtlasManager GetAtlasManager(string _name)`；Mod 图集名＝子目录名（`:203398` `mod.Path + "/UIAtlases"`、`:203419` `Path.GetFileName(text)`）。
- **取纹理**：`dec:472342` `component.spriteMaterial.shader`（`spriteMaterial` 是公开属性）；纹理即该材质的 `mainTexture`（**未验证**，NGUI `UIAtlas` 还提供 `texture` 字段，具体取名方式需实测）。
- **在 IMGUI 里画图集区域**：`GUI.DrawTextureWithTexCoords(rect, tex, uvRect)` —— 原版自用先例 `dec:1152` `GUI.DrawTextureWithTexCoords(new Rect(sX, sY + 22, sWidth + 2, 7f), texSlideB, new Rect(...), alphaBlend: true)`。UV 需自行由 `UISpriteData` 的 x/y/width/height 换算（**UISpriteData 具体字段名未验证**，只验证了类型名与列表存在）。
- 结论：**可行 / 需反射绕路**（`UIAtlas` 与 `UISpriteData` 在 NGUI.dll，不在我们的程序集里；要写 `Type.GetType("UISpriteData, NGUI")` 或反射取 `spriteMaterial`）。**不可行的是离线枚举原版 sprite 名**：`Data\` 目录下无 `UIAtlases`（实测只有 Addressables/Bluffs/Bundles/Config/ItemIcons/Music/Prefabs/Stamps/UMATextures/Worlds），原版图集在 Resources/Addressables 里，名字只存在于运行时对象。

### (c) `Resources.Load` —— 可行，但对我们没有可用资产（已验证）
- 原版用法：`dec:472329`（`Resources.Load<UIAtlas>`）、`dec:60124` `Resources.Load("GUI/Prefabs/Debug_ProfilerLabel")`、`dec:64143` `Resources.Load("Textures/Environment/Spectrums/default/" + _params[0], typeof(Texture))`。
- 我们自己的先例：`源码\Source\夜视区域限制\ScopeNightVision.cs:240` `Material[] all = Resources.LoadAll<Material>("ScreenEffects/");`（`:22` 注释说明名字即 effect_name）。
- 结论：API 可用、能加载游戏内置资源；但本项目「只打包 DLL」(`ui\HubIcons.cs:3-4`)，自己没有可加载的 png/资源包。

### (d) 文件系统直接读 PNG —— 可行，原版有完整先例（已验证）
- `dec:496693` `public static IEnumerator CreateUiAtlasFromFolder(string _folder, Shader _shader, Action<UIAtlas> _resultHandler)`：`:496699` `SdDirectory.GetFiles(_folder)` → `:496714` 判 `.png/.jpg` → `:496716-496718` `new Texture2D(1,1,TextureFormat.ARGB32,false)` + `texture2D.LoadImage(SdFile.ReadAllBytes(text))` → `:496720-496721` `icons[fileNameWithoutExtension] = texture2D`（**sprite 名＝文件名**）→ `:496751` 读 `_folder + "/settings.xml"` 自定义九宫格边距 → `:496752` `createUiAtlasFromTextures(...)` 打图集（`:496780` `PackTextures`）。
- 转储开关：`:496781` 只有启动参数 `exportcustomatlases` 存在时才 `:496783` `SdFile.WriteAllBytes(_dumpFolder + "/" + _name + "_atlas.png", texture2D.EncodeToPNG())`。
- 结论：`UIAtlasFromFolder` 是 `public class`（`:496691`），可反射调用；也可以绕开它——`System.IO.File.ReadAllBytes` + `Texture2D.LoadImage` 是 Unity 原生 API，我们的 DLL 可直接用（`Texture2D` 已在 `HubUi.cs:392` 等处使用）。

## 2. 真实 sprite 名清单（仅限本次命令 dump 出来的）

- 命令（可复现，工作目录＝游戏根）：
  `Get-ChildItem -LiteralPath 'Mods\UndeadLegacy\UIAtlases' | % { $d=$_.FullName; $f=Get-ChildItem -LiteralPath $d -Include *.png,*.jpg -File; '{0} files={1} settings={2}' -f $_.Name,$f.Count,(Test-Path ($d+'\settings.xml')) }`
  `Get-ChildItem -LiteralPath 'Mods\UndeadLegacy\UIAtlases\UIAtlas' -Filter *.png | Select-Object -First 16 -ExpandProperty BaseName`
- 结果（子目录＝一张图集，名＝目录名；`files` 为该目录 png 数，本次实测）：

| 图集目录 | png 数 | settings.xml |
| --- | --- | --- |
| ItemIconAtlas | 1443 | 无 |
| ItemIconAtlasGrey | 30 | 无 |
| UIActiveItems | 152 | 无 |
| UIAltAtlas | 35 | 无 |
| UIAtlas | 728 | 无 |
| UIBackground | 162 | 无 |
| UIScrollTab | 56 | 无 |
| UISkills | 20 | 无 |
| UIStack | 47 | 无 |

- 样例 sprite 名（来自上表 `UIAtlas` 目录、本次命令输出）：`block_hp_round`、`npcTraderEllen`、`npcTraderEthan`、`npcTraderHagen`、`npcTraderLogan`、`npcTraderMaxton`、`npcTraderRaiden`、`npcTraderRyan`、`rotate_left`、`rotate_right`、`soft_cursor`、`speedometerGauge`、`Subquake_toolbelt`、`symbol_3_dots`、`symbol_a`、`symbol_ac`。
- 原版 sprite 名：**无法枚举**（`Data\` 无 `UIAtlases` 目录；须进游戏后反射 `Resources.FindObjectsOfTypeAll<UIAtlas>()` → 打印 `atlas.spriteList` 才能枚举，前置条件即「必须有一帧运行中的游戏会话」）。
- 本文件不写任何未经命令 dump 的 sprite 名。

## 3. tooltip（IMGUI 下的可行做法）

- **原生机制存在，但只负责「记录悬停内容」，不负责画**：原版 IMGUI 先例 `dec:496524-496531`：
  `if (!string.IsNullOrEmpty(GUI.tooltip)) { Vector3 mousePosition = Input.mousePosition; mousePosition.y = Screen.height - mousePosition.y; mousePosition /= num2; mousePosition.y -= 20f; GUI.Label(new Rect(mousePosition.x, mousePosition.y, 100f, 20f), GUI.tooltip ?? "", guiStyleTooltipLabel); }`
  —— 说明 1) `GUI.tooltip` 在 player 构建里确实会被填充；2) 坐标要 `/ num2`（当前矩阵缩放系数，`:496507-496510` 算出 `num2` 并设 `GUI.matrix`），否则鼠标与文字错位；3) 拉框固定 100×20（不适配长文案）。样式定义 `dec:495246` `public static GUIStyle guiStyleTooltipLabel;`、`:495460` `wordWrap=false; clipping=TextClipping.Overflow`。**已验证**。
- 我们的现状：`HubUi.cs:1118` `internal static Vector2 MousePos()`、`:1136-1140` `public static bool Hover(Rect r)`（`Event.current != null && r.Contains(MousePos())`）；`:1459-1465` 已有一个「悬停即贴行内显示」的简易提示：`if (Paint && flag && !string.IsNullOrEmpty(tip))` → `CalcW(tip, _barText)` → `GUI.Label` 画在开关左侧（**不是浮层、不跟随鼠标、不做边界翻转**）。`:1413` 签名 `ToggleRow(Rect row, string title, string desc, bool value, bool available, string unavailableTip = "", int icon = -1, string tip = "")`。
  纠正一处 brief 误差：`HubUi.cs` 全文 grep `tooltip|Tooltip` = **0 命中**；brief 里的「`HubUi.cs:1462` 现有悬停提示」实际是 `:1459-1465` 的这段内联提示（`:1462` 只是它的 `Rect` 局部变量声明）。
- 三项各自需要什么：
  - **延迟显示**：无内建，需自持计时（静态字段 + `Time.unscaledDeltaTime` 累加，写法直接照 `Hub.cs:1244-1247`）；已用 `Hover()` 可得「鼠标进入时刻」。**未验证**（未实测）。
  - **跟随鼠标**：`MousePos()` 直接给屏幕坐标 → 再 `/ Scale` 换到设计坐标即可（同 `dec:528` 做法）。**已验证（机制）**。
  - **边界翻转**：无内建，需自己比较 `rect.xMax + tipW` 与 `ViewSize.x`（`HubUi.cs:209` `ViewSize` 已提供缩放后的视口尺寸）后改锚点。**未验证（需实现）**。
- 小结：tooltip **必须自绘**（XUI 那套 tooltip 是窗口体系，见 §7），原生 `GUI.tooltip` 只省掉「谁被悬停」的判定，不省绘制。

## 4. 动效（IMGUI 无内建 tween）

- 可用手段：`Time.realtimeSinceStartup` / `Time.unscaledDeltaTime` / `Mathf.MoveTowards` / `Mathf.Lerp` / `Mathf.SmoothStep`（`控制中心` 内 grep `SmoothStep` = 0 命中，尚无使用者）。
- **已有每帧插值先例（已验证）**：`Hub.cs:1214` `private void Update()` 内 `:1243-1247`：
  `// 淡入（关闭不淡出：ShowPanel=false 时 OnGUI 直接早退，保证零开销）`
  `float dt = Time.unscaledDeltaTime; float target = HubCfg.ShowPanel ? 1f : 0f; float step = dt / 0.15f; _fade = Mathf.MoveTowards(_fade, target, step);`
  状态存**实例字段**：`:1095` `private float _fade; // 淡入进度 0~1（关闭状态恒为 0）`；绘制侧 `:1597-1598` `float a = HubCfg.ShowPanel ? Mathf.Max(0.25f, _fade) : Mathf.Clamp01(_fade);`。
  第二个先例（角度平滑）：`源码\Source\矿脉指南针\CompassNeedle.cs:169` `_current = Mathf.LerpAngle(_current, want, Mathf.Clamp(Time.deltaTime * 6f, 0f, 1f));`。
- 会不会停更（已验证）：面板关闭且淡出完成时 `OnGUI` **直接早退**——`Hub.cs:1582` 与 `:1590` `if (!HubCfg.ShowPanel && _fade <= 0.01f) return;`。⇒ 任何「只靠 OnGUI 帧回调推进」的动画在关闭后将冻结；推进入口必须放在 `Update()`（或在早退条件之前）。`Event` 空闲时 OnGUI 仍会按帧重绘（Unity IMGUI 行为，**未验证**本项目实测值）。
- 缓动曲线：可自写 `Mathf.SmoothStep`/`Mathf.Clamp01(t*t*(3-2*t))`；无先例。

## 5. 文本度量（能否用度量代替估算）

- **`GUIStyle.CalcSize / CalcHeight` 精确可用，且项目里已在用（已验证）**：
  - `HubUi.cs:1271` `return style.CalcSize(new GUIContent(text)).x;`（即 `CalcW(text, style)` 封装）；
  - `HubUi.cs:1243` `float num = st.CalcHeight(new GUIContent(text), width);`
  - `HubUi.cs:1343` `_smallWrap.CalcHeight(...)`；`HubUi.cs:1675-1706`（`:1684` `val3.CalcSize(val4).x - num - num2`、`:1706` `val3.CalcHeight(val4, r.width)`）；
  - `控制中心\perf\PerfHost.cs:194` `float textW = _center.CalcSize(new GUIContent(text)).x;`
  - 性能纪律：`Hub.cs:3814-3815` 注释「按引用比较即可：只有数值文本真的换了一个实例时才做一次 `CalcSize`，避免每帧 `new GUIContent` 造成的 OnGUI 期分配（性能红线）」。
- **`CalcScreenSize`**：项目内 grep = 0 命中，**未验证**其在 `GUI.matrix` 下的返回值（按 Unity 语义应会把矩阵缩放计入，需实测）。
- 字体来源：全部 `new GUIStyle(GUI.skin.label / GUI.skin.textField / GUI.skin.box / GUI.skin.button)` 派生，**未自建 `Font`**：`HubUi.cs:299/304/309/314/325/329/333/347/361/366/371/376`；`WaystoneGui.cs:555-561/682/741`；`CompassGui.cs:854/896-901`。游戏本身的 XUI 字体走 `xui.GetUIFontByName("ReferenceFont")`（`dec:396694`、`dec:401649`），与 IMGUI 的 `GUI.skin` 无关；`dec` 内 grep `GUI.skin` 只有 `new GUIStyle(GUI.skin.*)` 的读取，**没有赋值 `GUI.skin.font`** 的痕迹（**未验证**：中文显示究竟靠 Unity 内置动态字体的系统字体回退，还是皮肤已被别处设过——需实测打印 `GUI.skin.font.name`）。
- 结论：**「文字不再挤压」可以用度量解决**（`CalcSize` 取宽、`CalcHeight(width)` 取高，都是本项目现成封装）。

## 6. 像素与缩放（`GUI.matrix` 下 1px 线与圆角的抖动）

- 现状（已验证）：
  - `HubUi.cs:227-242` `Begin()`：`:230` `float autoScale = Mathf.Min(0.94f * Screen.width / 1600f, 0.88f * Screen.height / 900f);`、`:231` `Scale = ScaleFor(HubCfg.UiScaleMode, autoScale)`、`:239` `GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Scale, Scale, 1f));`；`:249` `End()` 复位 `identity`。
  - `HubUi.cs:254-262` `ScaleFor`：手动百分比 `int/100`，`Mathf.Clamp(num, 0.5f, 2f)`。
  - 由此算出的实际缩放（`min(0.94W/1600, 0.88H/900)`，未取整）：1920×1080 → **1.056**；2560×1440 → **1.408**；1366×768 → **0.751**；3840×2160 → 2.112（被 `:261` clamp 到 2.0）。
- 推论（**机制推断，未实测**）：
  - 1 设计像素的描边（`HubUi.cs:1425` `RoundBox(row, 13, fill, border, 1f)`、`:1054-1057` 内环按 `borderW` 内缩）在 1920×1080 落在 **1.056 屏幕像素**、在 1366×768 落在 **0.751**，都不是整数 ⇒ 边线会出现「有的地方 1px、有的地方 2px」或整体发灰。
  - 圆角反锯齿：`RoundTex` 的 alpha 是 `:427-429` 距离场逐像素算的 1px 过渡带；经矩阵缩放到非整数倍后由纹理双线性重采样（项目只设 `wrapMode = Clamp`：`:396/435/482/504/576/613/673/738`、`ui\HubIcons.cs:102`，**未设 `filterMode`** → 默认 Bilinear），过渡带被拉宽或压窄 ⇒ 视觉上「糊一点」或「阶梯」。**未验证**（需截图像素比对）。
- 整数像素对齐的现有做法（已验证）：
  - `HubUi.cs:267-268` `float num = Mathf.Round((viewSize.x - 1600f) * 0.5f);` / `Mathf.Round((viewSize.y - 900f) * 0.5f);`（面板居中偏移取整）；
  - `:300-372` 所有 `fontSize = Mathf.RoundToInt(...)`；
  - `ui\HubIcons.cs:39` 纹理 40px → 绘制 28px（1.4 倍超采样）。
  - 尚未做的：把 `Scale` 量化（如 1/4 步进或整数倍）、或把矩形坐标对齐到 `1/Scale` 网格（`Mathf.Round(x * Scale) / Scale`）——`控制中心` 内 grep 无此写法，**未验证**其为有效手段（纯推论）。

## 7. 红线澄清：改这些面板是否天然满足「不新建/不修改原版与 UL 的 windows.xml / styles.xml」

- 四个自绘面板确实全是 `MonoBehaviour + OnGUI`（已验证）：
  - `控制中心\Hub.cs:1074` `public class HubRenderer : MonoBehaviour` + `:1542` `private void OnGUI()`；
  - `源码\Source\5_建造与方块_传送石碑\src\WaystoneGui.cs:15` `public class WaystoneGui : MonoBehaviour` + `:1094` `private void OnGUI()`；
  - `源码\Source\矿脉指南针\CompassGui.cs:19` `public class CompassGui : MonoBehaviour` + `:535` `void OnGUI()`;
  - `源码\Source\智能仓储与存储\智能仓库网络\StorageNetUi.cs:24` `internal sealed class StorageNetUiBehaviour : MonoBehaviour` + `:26` `private void OnGUI() { StorageNetUi.Draw(); }`。
- 无 XUI **绘制**依赖（已验证）：`控制中心` 目录 grep `XUi` 的命中全是注释与一个 Harmony 输入拦截——`Hub.cs:4735` `[HarmonyPatch(typeof(XUi), "OnUpdateInput")]`、`:4736` `internal static class Patch_XUi_Input`（`:5131` `harmony.PatchAll(typeof(Patch_XUi_Input))`）。没有任何 XUI 窗口 / `XUiV_Sprite` / `windowManager` 的绘制调用。
- 因此：改这些面板 **不需要**、也 **不应该** 触碰 `windows.xml` / `styles.xml` ⇒ 红线天然满足。**已验证**。
- 反过来：要做到 XUI 级 tooltip / 动效，**必须自绘**（已验证其体系归属）：
  - XUI tooltip 是窗口＋对象：`dec:138241` `windowManager.OpenIfNotOpen("toolTip", _bModal: false);`、`dec:460194-460204` `xui.currentToolTip` / `GameManager.Instance.GameIsFocused && isOver && xui.currentToolTip != null`；
  - IMGUI 侧只有 `GUI.tooltip` + 自绘（`dec:496524-496531`），无 tween。
  - 结论：XUI 级观感要靠「IMGUI 自绘 + 自己的动画/浮层状态机」实现，不能用 XUI 组件搭。

## 8. 未验证清单（明确标注，不含推测）

1. `UIAtlas` 取纹理的确切属性（`spriteMaterial.mainTexture` vs `atlas.texture`），以及 `UISpriteData` 的字段名与 UV 换算精度 —— 需运行时实测。
2. 用 `UIAtlas` 贴图在 IMGUI 中绘制时的九宫格边界（`UISpriteData.border*` 是否存在）——未验证。
3. `GUIStyle.CalcScreenSize` 在 `GUI.matrix` 缩放下的返回值语义 —— 项目内未用，未实测。
4. 中文显示的实际字形来源（`GUI.skin.font` 是谁、是否含 CJK）——未实测打印。
5. `GUI.matrix` 非整数缩放下 1px 描边与圆角 AA 的实际劣化程度 —— 只有机制推断，未做截图像素比对。
6. 「`Scale` 量化 / 矩形对齐 `1/Scale` 网格」是否真能消除抖动 —— 纯推论。
7. tooltip 延迟、边界翻转的实际观感 —— 未实现、未实测。
8. 原版 sprite 名全量清单 —— 无法离线枚举（需运行中会话反射 `spriteList`）。

## 9. 复现命令（本次实际用过的，工作目录按注明）

1. 目录/文件：`Get-ChildItem -LiteralPath '源码\Source' -Recurse -Include *.cs`（找 `HubUi.cs / HubIcons.cs`）
2. 取证：`grep` 模式 `Texture2D\(|RoundTex|RingTex|border|filterMode|wrapMode` 于 `源码\Source\控制中心`；`grep` `tooltip|Tooltip` 于 `HubUi.cs`（0 命中）
3. atlas API：`grep` `UIAtlas|spriteList|LoadAsset|Resources\.Load|GetAtlasForSprite` 于 `源码\Source\DecompileCache\Assembly-CSharp.decompiled.cs`
4. NGUI 元数据：`$b=[IO.File]::ReadAllBytes('7DaysToDie_Data\Managed\NGUI.dll'); $s=[Text.Encoding]::ASCII.GetString($b); [regex]::Matches($s,'GetSprite').Count`（游戏根执行；本次得 1）
5. Mod 图集 dump：`Get-ChildItem -LiteralPath 'Mods\UndeadLegacy\UIAtlases' ...` 与 `...\UIAtlas\*.png | Select-Object -First 16 -ExpandProperty BaseName`（游戏根执行）
6. 红线：`grep` `: MonoBehaviour|OnGUI\(` 与 `XUi` 于 `源码\Source`
