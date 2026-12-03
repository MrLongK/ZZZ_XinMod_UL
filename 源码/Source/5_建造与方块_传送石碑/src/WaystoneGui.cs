using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using Audio;
using InControl;
using System.Reflection;
using UnityEngine;
using XMLData.Item;

namespace ULWaystone
{
	public class WaystoneGui : MonoBehaviour
	{
	private const string Tag = "[ULWaystone] ";

	// UI notes: this GUI draws with the raw IMGUI toolkit of 7 Days To Die
	// (GUI.Label / GUI.Button / GUI.DrawTexture). Every colour token maps 1:1 to the
	// control-centre Hub palette; the pagination controls stay inside the title band
	// (y+12 .. y+38, x+18 .. x+262) so they never overlap the list area (y+76 .. y+302)
	// or the naming band that starts at y+448. The page indicator is drawn once, next
	// to the pager buttons -- the title line must not repeat it.
	public const int Rows = 8;

	private const float PageBtnH = 26f;

	private const float PrevW = 62f;

	private const float NextW = 62f;

	private const float PageTextW = 104f;

	private const float WinW = 660f;

	private const float WinH = 540f;

	private const string FieldControlName = "ULWaystoneNameField";

	private const int RadiusSm = 8;

	private const int RadiusMd = 13;

	private static GameObject host;

	private static WaystoneGui instance;

	private static Vector3i target;

	private static bool hasTarget;

	/// <summary>Block the in-world menu is currently pointed at (hub contract readers).</summary>
	public static int GuiTargetX
	{
		get { return hasTarget ? target.x : 0; }
	}

	public static int GuiTargetY
	{
		get { return hasTarget ? target.y : 0; }
	}

	public static int GuiTargetZ
	{
		get { return hasTarget ? target.z : 0; }
	}

	/// <summary>Index of the pointed-at block inside the store list (-1 when absent).</summary>
	public static int GuiTargetIndex
	{
		get { return hasTarget ? WaystoneCore.IndexOf(WaystoneStore.All, target.x, target.y, target.z) : -1; }
	}

	private bool visible;

	private EntityPlayerLocal player;

	private string nameInput = "";

	private string statusLine = "";

	private string[] rowLabel = new string[8];

	private int[] rowEntry = new int[8];

	private int rowCount;

	private string titleLine = "";

	private GUIStyle styleTitle;

	private GUIStyle styleLabel;

	private GUIStyle styleSmall;

	private GUIStyle styleStatus;

	private GUIStyle styleField;

	private GUIStyle styleBox;

	private static GUIStyle styleButton;

	private static GUIStyle styleStatus2;
	private static GUIStyle styleBtnLabel;

	private bool stylesReady;

	private int page;

	private int pageCount = 1;

	private static readonly Dictionary<int, Font> cjkFonts = new Dictionary<int, Font>();

	private static readonly Color ColCard = new Color(0.094f, 0.113f, 0.141f, 0.98f);

	private static readonly Color ColRow = new Color(0.106f, 0.125f, 0.153f, 1f);

	private static readonly Color ColRowHover = new Color(0.157f, 0.184f, 0.22f, 1f);

	private static readonly Color ColRowActive = new Color(0.196f, 0.231f, 0.275f, 1f);

	private static readonly Color ColRowOff = new Color(0.086f, 0.102f, 0.125f, 1f);

	private static readonly Color ColTextDim = new Color(0.545f, 0.596f, 0.659f, 1f);

	private static readonly Color ColTextFaint = new Color(0.4f, 0.447f, 0.502f, 1f);

	private static readonly Color ColRowEdit = new Color(0.145f, 0.196f, 0.243f, 1f);

	private static readonly Color ColAccent = new Color(0.247f, 0.714f, 0.910f, 1f);

	private static readonly Color ColAccentSoft = new Color(0.247f, 0.714f, 0.910f, 0.16f);

	private static readonly Color ColPanel = new Color(0.031f, 0.040f, 0.052f, 0.94f);

	private static readonly Color ColLine = new Color(0.145f, 0.168f, 0.196f, 1f);

	private static readonly Color ColText = new Color(0.902f, 0.929f, 0.953f, 1f);

	private static readonly Color ColDanger = new Color(0.973f, 0.318f, 0.286f, 1f);

	private static Texture2D texWhite;

	private static Texture2D texRoundSm;

	private static Texture2D texRoundMd;

	private static Texture2D texRoundXs;

	private static Texture2D texRoundLg;

	private static GUIStyle boxSm;

	private static GUIStyle boxMd;

	private static GUIStyle boxLg;

	private static GUIStyle boxXs;

	public static bool IsOpen
	{
		get
		{
			if ((object)instance != (UnityEngine.Object)null)
			{
				return instance.visible;
			}
			return false;
		}
	}

	private static List<WaystoneEntry> Entries
{
    get { return WaystoneStore.All; }
}
	private bool PrevEnabled
{
    get { return page > 0; }
}

	private bool NextEnabled
{
    get { return page + 1 < WaystoneCore.PageCount(Entries.Count, 8); }
}


	public static void EnsureHost()
	{
		if (!((object)host != (UnityEngine.Object)null))
		{
			host = new GameObject("ULWaystoneGuiHost");
			UnityEngine.Object.DontDestroyOnLoad((UnityEngine.Object)host);
			((UnityEngine.Object)host).hideFlags = (HideFlags)52;
			instance = host.AddComponent<WaystoneGui>();
			Log.Out("[ULWaystone] gui host created");
		}
	}

	public static void Open(Vector3i _pos, EntityPlayerLocal _player)
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		if (!RuntimeMenuAllowed())
		{
			Close();
			return;
		}
		EnsureHost();
		target = _pos;
		hasTarget = true;
		if ((object)instance != (UnityEngine.Object)null)
		{
			instance.player = _player;
			instance.OnOpened();
		}
	}

	public static void Close()
	{
		if ((object)instance != (UnityEngine.Object)null)
		{
			instance.visible = false;
			instance.SetGameplayInput(true);
			ModalRelease();
		}
		Cursor.lockState = (CursorLockMode)1;
		Cursor.visible = false;
	}

	private const string ModalId = "waystone.panel";
	private static bool modalProbed;
	private static bool modalOk;
	private static System.Reflection.MethodInfo modalTouch;
	private static System.Reflection.MethodInfo modalRelease;
	private static System.Reflection.MethodInfo modalClaim;

	private static void ModalProbe()
	{
		if (modalProbed)
		{
			return;
		}
		modalProbed = true;
		Type type = null;
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		for (int i = 0; i < assemblies.Length; i++)
		{
			type = assemblies[i].GetType("ModalUiRegistry", false);
			if (type != null)
			{
				break;
			}
		}
		if (type == null)
		{
			return;
		}
		BindingFlags bindingFlags = BindingFlags.Public | BindingFlags.Static;
		modalTouch = type.GetMethod("Touch", bindingFlags);
		modalRelease = type.GetMethod("Release", bindingFlags);
		modalClaim = type.GetMethod("ClaimEsc", bindingFlags);
		modalOk = modalTouch != null && modalRelease != null;
	}

	private static void ModalTouch()
	{
		ModalProbe();
		if (!modalOk)
		{
			return;
		}
		try
		{
			modalTouch.Invoke(null, new object[1] { ModalId });
		}
		catch (Exception)
		{
		}
	}

	private static void ModalRelease()
	{
		ModalProbe();
		if (!modalOk)
		{
			return;
		}
		try
		{
			modalRelease.Invoke(null, new object[1] { ModalId });
		}
		catch (Exception)
		{
		}
	}

	private static bool ClaimEsc()
	{
		ModalProbe();
		if (modalClaim == null)
		{
			return true;
		}
		try
		{
			return (bool)modalClaim.Invoke(null, new object[1] { ModalId });
		}
		catch (Exception)
		{
			return true;
		}
	}

	private void OnOpened()
	{
		visible = true;
		nameInput = "";
		page = 0;
		AutoRegister();
		RebuildRows();
		Cursor.lockState = (CursorLockMode)0;
		Cursor.visible = true;
		SetGameplayInput(false);
		Log.Out("[ULWaystone] gui open at " + target.ToString() + "; rows=" + rowCount + "; input locked");
	}

	private void Update()
	{
		if (visible && !RuntimeMenuAllowed())
		{
			Close();
			return;
		}
		if (visible) ModalTouch(); else ModalRelease();
		ApplyCursor();
		ApplyInputLock();
	}

	private void LateUpdate()
	{
		ApplyCursor();
		ApplyInputLock();
	}

	private void OnDestroy()
	{
		if (visible)
		{
			visible = false;
			SetGameplayInput(true);
		}
		ModalRelease();
	}

	private void ApplyInputLock()
	{
		if (visible)
		{
			SetGameplayInput(false);
		}
	}

	private void SetGameplayInput(bool enabledInput)
	{
		if ((object)player == (UnityEngine.Object)null)
		{
			return;
		}
		PlayerActionsLocal playerInput = player.playerInput;
		if (playerInput == null)
		{
			return;
		}
		if (((PlayerActionSet)playerInput).Enabled != enabledInput)
		{
			((PlayerActionSet)playerInput).Enabled = enabledInput;
		}
		if (!enabledInput)
		{
			if (playerInput.Look != null)
			{
				((TwoAxisInputControl)playerInput.Look).ClearInputState();
			}
			if (playerInput.Move != null)
			{
				((TwoAxisInputControl)playerInput.Move).ClearInputState();
			}
		}
	}

	private void ApplyCursor()
	{
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		if (visible)
		{
			if ((int)Cursor.lockState != 0)
			{
				Cursor.lockState = (CursorLockMode)0;
			}
			if (!Cursor.visible)
			{
				Cursor.visible = true;
			}
		}
	}

	private void AutoRegister()
	{
		if (RuntimeMenuAllowed() && hasTarget)
		{
			List<WaystoneEntry> entries = Entries;
			if (WaystoneCore.IndexOf(entries, target.x, target.y, target.z) < 0)
			{
				WaystoneCore.Set(entries, target.x, target.y, target.z, null);
				WaystoneStore.Save();
			Log.Out("[ULWaystone] auto-registered waystone at " + target.ToString() + "");
			}
		}
	}

	private void RebuildRows()
	{
		List<WaystoneEntry> entries = Entries;
		pageCount = WaystoneCore.PageCount(entries.Count, 8);
		page = WaystoneCore.ClampPage(page, entries.Count, 8);
		rowCount = 0;
		for (int i = 0; i < 8; i++)
		{
			rowLabel[i] = "";
			rowEntry[i] = -1;
		}
		int num = page * 8;
		int num2 = num + 8;
		if (num2 > entries.Count)
		{
			num2 = entries.Count;
		}
		for (int j = num; j < num2; j++)
		{
			WaystoneEntry waystoneEntry = entries[j];
			rowEntry[rowCount] = j;
			rowLabel[rowCount] = (waystoneEntry.Home ? ("[" + Localization.Get("ulmWaystoneHomeMark", false) + "] ") : "") + waystoneEntry.Name + "   (" + waystoneEntry.X + ", " + waystoneEntry.Z + ")";
			rowCount++;
		}
		string text = (hasTarget ? ("   " + Localization.Get("ulmWaystoneHere", false) + ": " + target.x + ", " + target.z) : "");
		string text2 = "   " + Localization.Get("ulmWaystoneNoHome", false);
		for (int k = 0; k < entries.Count; k++)
		{
			if (entries[k] != null && entries[k].Home)
			{
				text2 = "   " + Localization.Get("ulmWaystoneHomeMark", false) + ": " + entries[k].Name;
				break;
			}
		}
		statusLine = Localization.Get("ulmWaystoneCount", false) + ": " + entries.Count + text + text2;
		titleLine = Localization.Get("ulmWaystoneTitle", false);
	}

	private static Font CjkFontFor(int _size)
	{
		Font value;
		if (cjkFonts.TryGetValue(_size, out value))
		{
			return value;
		}
		string[] array = new string[7] { "Microsoft YaHei", "微软雅黑", "SimHei", "黑体", "SimSun", "宋体", "Arial Unicode MS" };
		for (int i = 0; i < array.Length; i++)
		{
			if (!((object)value == (UnityEngine.Object)null))
			{
				break;
			}
			try
			{
				value = Font.CreateDynamicFontFromOSFont(array[i], _size);
			}
			catch (Exception)
			{
				value = null;
			}
			if ((object)value != (UnityEngine.Object)null)
			{
				Log.Out("[ULWaystone] gui font: " + array[i] + " @" + _size);
			}
		}
		if ((object)value == (UnityEngine.Object)null)
		{
			Log.Out("[ULWaystone] gui font: no CJK font at " + _size + ", text may show as boxes");
		}
		cjkFonts[_size] = value;
		return value;
	}

	private static void ApplyFont(GUIStyle _style, int _size)
	{
		_style.fontSize = _size;
		Font val = CjkFontFor(_size);
		if ((object)val != (UnityEngine.Object)null)
		{
			_style.font = val;
		}
	}

	private static GUIStyle Styled(GUIStyle _base, int _size)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Expected O, but got Unknown
		GUIStyle val = new GUIStyle(_base);
		ApplyFont(val, _size);
		return val;
	}

	private void EnsureStyles()
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Expected O, but got Unknown
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Expected O, but got Unknown
		//IL_008a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0094: Expected O, but got Unknown
		//IL_009f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Expected O, but got Unknown
		//IL_00b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Expected O, but got Unknown
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d3: Expected O, but got Unknown
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Expected O, but got Unknown
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fb: Expected O, but got Unknown
		//IL_018d: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0226: Unknown result type (might be due to invalid IL or missing references)
		//IL_0245: Unknown result type (might be due to invalid IL or missing references)
		//IL_025a: Unknown result type (might be due to invalid IL or missing references)
		//IL_026f: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e3: Expected O, but got Unknown
		if (!stylesReady)
		{
			texWhite = SolidTex(Color.white);
			texRoundSm = RoundTex(8);
			texRoundMd = RoundTex(13);
			texRoundXs = RoundTex(4);
			texRoundLg = RoundTex(18);
			boxXs = RoundStyle(texRoundXs, 4);
			boxSm = RoundStyle(texRoundSm, 8);
			boxMd = RoundStyle(texRoundMd, 13);
			boxLg = RoundStyle(texRoundLg, 18);
			styleBox = new GUIStyle(GUI.skin.label);
			styleTitle = new GUIStyle(GUI.skin.label);
			styleLabel = new GUIStyle(GUI.skin.label);
			styleSmall = new GUIStyle(GUI.skin.label);
			styleStatus = new GUIStyle(GUI.skin.label);
			styleField = new GUIStyle(GUI.skin.textField);
			styleButton = new GUIStyle(GUI.skin.label);
		styleBtnLabel = new GUIStyle(styleButton);
		ApplyFont(styleBtnLabel, 16);
		styleBtnLabel.alignment = (TextAnchor)4;
		styleBtnLabel.normal.textColor = ColTextDim;
			styleStatus2 = new GUIStyle(GUI.skin.label);
			ApplyFont(styleBox, styleBox.fontSize);
			ApplyFont(styleTitle, 20);
			ApplyFont(styleLabel, 16);
			ApplyFont(styleSmall, 13);
			ApplyFont(styleStatus, 14);
			ApplyFont(styleField, 16);
			ApplyFont(styleButton, 14);
			ApplyFont(styleStatus2, 13);
			styleTitle.fontStyle = (FontStyle)1;
			styleTitle.alignment = (TextAnchor)3;
			styleTitle.normal.textColor = ColText;
			styleLabel.alignment = (TextAnchor)3;
			styleLabel.normal.textColor = ColText;
			styleSmall.alignment = (TextAnchor)3;
			styleSmall.normal.textColor = ColTextFaint;
			styleStatus.alignment = (TextAnchor)3;
			styleStatus.wordWrap = true;
			styleStatus.normal.textColor = ColTextDim;
			styleButton.alignment = (TextAnchor)4;
			styleButton.fontStyle = (FontStyle)1;
			styleButton.normal.textColor = ColText;
			styleStatus2.alignment = (TextAnchor)4;
			styleStatus2.normal.textColor = ColTextDim;
			styleField.normal.textColor = ColText;
			styleField.focused.textColor = ColAccent;
			styleField.normal.background = texRoundSm;
			styleField.hover.background = texRoundSm;
			styleField.focused.background = texRoundSm;
			styleField.active.background = texRoundSm;
			styleField.padding = new RectOffset(10, 10, 4, 4);
			stylesReady = true;
		}
	}

	private static Texture2D SolidTex(Color c)
	{
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_000a: Expected O, but got Unknown
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		Texture2D val = new Texture2D(1, 1, (TextureFormat)4, false);
		val.SetPixel(0, 0, c);
		val.Apply();
		((UnityEngine.Object)val).hideFlags = (HideFlags)61;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		((Texture)val).filterMode = (FilterMode)0;
		return val;
	}

	private static Texture2D RoundTex(int radius)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected O, but got Unknown
		//IL_00bc: Unknown result type (might be due to invalid IL or missing references)
		int num = radius * 2 + 4;
		Texture2D val = new Texture2D(num, num, (TextureFormat)4, false);
		((UnityEngine.Object)val).hideFlags = (HideFlags)61;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		((Texture)val).filterMode = (FilterMode)1;
		float num2 = (float)radius + 1.5f;
		float num3 = radius;
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num4 = Mathf.Abs((float)j + 0.5f - num2);
				float num5 = Mathf.Abs((float)i + 0.5f - num2);
				float num8;
				if (num4 > num3 || num5 > num3)
				{
					float num6 = num4 - num3;
					float num7 = num5 - num3;
					num8 = Mathf.Sqrt(num6 * num6 + num7 * num7);
				}
				else
				{
					num8 = 0f;
				}
				float num9 = Mathf.Clamp01(1f - num8);
			// remaining deadband = border + 0 ≤ radius + 1, which the GUIStyle.border samples verbatim
				val.SetPixel(j, i, new Color(1f, 1f, 1f, num9));
			}
		}
		val.Apply();
		return val;
	}

	private static readonly Texture2D[] ringTex = new Texture2D[32];

	private static readonly GUIStyle[] ringStyle = new GUIStyle[32];

	/// <summary>环形纹理：内径 wi、外径 wo，环内 alpha=0（不盖已画文字），边长 wo*2+4（同 RoundTex）。</summary>
	private static Texture2D RingTex(int wi, int wo)
	{
		int num = wo * 2 + 4;
		Texture2D val = new Texture2D(num, num, (TextureFormat)4, false);
		((UnityEngine.Object)val).hideFlags = (HideFlags)61;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		((Texture)val).filterMode = (FilterMode)1;
		float num2 = (float)wo + 1.5f;
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = Mathf.Abs((float)j + 0.5f - num2);
				float num4 = Mathf.Abs((float)i + 0.5f - num2);
				float num5 = Mathf.Max(0f, Mathf.Sqrt(num3 * num3 + num4 * num4) - (float)wi);
				val.SetPixel(j, i, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - num5)));
			}
		}
		val.Apply();
		return val;
	}

	private static GUIStyle RingStyle(Texture2D tex, int wo)
	{
		GUIStyle val = new GUIStyle(GUI.skin.box);
		val.border = new RectOffset(wo + 1, wo + 1, wo + 1, wo + 1);
		val.margin = new RectOffset(0, 0, 0, 0);
		val.padding = new RectOffset(0, 0, 0, 0);
		val.overflow = new RectOffset(0, 0, 0, 0);
		val.normal.background = tex;
		val.hover.background = tex;
		val.active.background = tex;
		val.focused.background = tex;
		return val;
	}

	/// <summary>同心环取档：内径 wi 夹到 [0, wo-1]，纹理边长恒为 (wo+1)*2（等于 border 之和，九宫格零拉伸）。</summary>
	private static GUIStyle PickRingStyle(int wo, int wi)
	{
		if (wo < 1 || wo > 29)
		{
			return null;
		}
		int num = Mathf.Clamp(wi, 0, wo - 1);
		if (ringTex[wo] == null)
		{
			ringTex[wo] = RingTex(num, wo);
			ringStyle[wo] = RingStyle(ringTex[wo], wo);
		}
		return ringStyle[wo];
	}

	/// <summary>同心圆角环：外圈 wo、内圈 wi 的装饰描边，环内透明，画在文字之后再画也不会盖住文字。</summary>
	private static void RoundRing(Rect r, int wo, int wi, Color c)
	{
		if (!((r).width <= 0f) && !((r).height <= 0f) && !(c.a <= 0f))
		{
			int num = ClampRadius(r, wo);
			GUIStyle val = ((num <= 0) ? null : PickRingStyle(num, wi));
			if (val == null)
			{
				Round(r, num, c);
				return;
			}
			Color color = GUI.color;
			GUI.color = c;
			GUI.Box(r, GUIContent.none, val);
			GUI.color = color;
		}
	}

	private static GUIStyle RoundStyle(Texture2D tex, int radius)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected O, but got Unknown
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Expected O, but got Unknown
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Expected O, but got Unknown
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Expected O, but got Unknown
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Expected O, but got Unknown
		GUIStyle val = new GUIStyle(GUI.skin.box);
		val.border = new RectOffset(radius + 1, radius + 1, radius + 1, radius + 1);
		val.normal.background = tex;
		val.hover.background = tex;
		val.active.background = tex;
		val.focused.background = tex;
		val.margin = new RectOffset(0, 0, 0, 0);
		val.padding = new RectOffset(0, 0, 0, 0);
		val.overflow = new RectOffset(0, 0, 0, 0);
		return val;
	}

	private static void Fill(Rect r, Color c)
	{
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		if (!((r).width <= 0f) && !((r).height <= 0f) && !(c.a <= 0f))
		{
			Color color = GUI.color;
			GUI.color = c;
			GUI.DrawTexture(r, (Texture)(object)texWhite);
			GUI.color = color;
		}
	}

	/// <summary>九宫格半径夹紧：2*radius+2 ≤ min(w,h) 才放得下（对齐 HubUi v2.9.0 ClampRadius）。</summary>
	/// <remarks>IL order: ROUND-HELPER</remarks>
	private static int ClampRadius(Rect r, int radius)
	{
		if (r.width <= 0f || r.height <= 0f)
		{
			return 0;
		}
		int cap = Mathf.FloorToInt((Mathf.Min(r.width, r.height) - 2f) * 0.5f);
		return Mathf.Clamp(radius, 0, Mathf.Max(0, cap));
	}

	/// <summary>按夹紧后的半径与矩形尺寸取档（4/8/13/18），尺寸不够则降档。</summary>
	private static GUIStyle PickRoundStyle(Rect r, int effectiveRadius)
	{
		if (effectiveRadius >= 18 && Mathf.Min(r.width, r.height) >= 38f)
		{
			return boxLg;
		}
		if (effectiveRadius >= 13 && Mathf.Min(r.width, r.height) >= 28f)
		{
			return boxMd;
		}
		if (effectiveRadius >= 8 && Mathf.Min(r.width, r.height) >= 18f)
		{
			return boxSm;
		}
		if (Mathf.Min(r.width, r.height) >= 10f)
		{
			return boxXs;
		}
		return null;
	}

	private static void Round(Rect r, int radius, Color c)
	{
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		if (!((r).width <= 0f) && !((r).height <= 0f) && !(c.a <= 0f))
		{
			// 九宫格：走 GUI.Box + GUIStyle.border，四角保持纹理原始像素，中边/心拉伸。
			int effectiveRadius = ClampRadius(r, radius);
			GUIStyle val = ((effectiveRadius <= 0) ? null : PickRoundStyle(r, effectiveRadius));
			if (val == null)
			{
				Color color0 = GUI.color;
				GUI.color = c;
				GUI.DrawTexture(r, (Texture)(object)texWhite);
				GUI.color = color0;
				return;
			}
			Color color = GUI.color;
			GUI.color = c;
			GUI.Box(r, GUIContent.none, val);
			GUI.color = color;
		}
	}

	private static void RoundBox(Rect r, int radius, Color fill, Color border)
	{
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		if (border.a > 0f)
		{
			// 同心环：外圈为边框、环内为填充，两层半径同夹紧、同椭圆，文字后画也不会被盖住。
			int outer = ClampRadius(r, radius);
			RoundRing(r, outer, Mathf.Max(0, outer - 1), border);
			if (fill.a > 0f)
			{
				Rect r2 = default(Rect);
				r2 = new Rect((r).x + 1f, (r).y + 1f, (r).width - 2f, (r).height - 2f);
				Round(r2, ClampRadius(r2, Mathf.Max(0, outer - 1)), fill);
			}
		}
		else
		{
			Round(r, radius, fill);
		}
	}

	private static Color Lift(Color c, float k)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		Color result = Color.Lerp(c, Color.white, Mathf.Clamp01(k));
		result.a = c.a;
		return result;
	}

	private static Color Mix(Color over, Color under)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		Color result = Color.Lerp(under, over, Mathf.Clamp01(over.a));
		result.a = 1f;
		return result;
	}

	private static bool DrawButton(Rect r, string text, bool primary, bool enabled)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		return DrawButton(r, text, primary, enabled, Color.clear);
	}

	private static bool DrawButton(Rect r, string text, bool primary, bool enabled, Color labelTint)
	{
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Invalid comparison between Unknown and I4
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_0108: Unknown result type (might be due to invalid IL or missing references)
		//IL_013f: Unknown result type (might be due to invalid IL or missing references)
		//IL_014f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_0167: Invalid comparison between Unknown and I4
		bool flag = enabled && Event.current != null && (r).Contains(Event.current.mousePosition);
		bool flag2 = enabled && flag && (int)Event.current.type == 0;
		Color fill;
		Color border;
		if (!enabled)
		{
			fill = ColRowOff;
			border = Color.clear;
		}
		else if (primary)
		{
			fill = (flag2 ? Lift(ColAccent, 0.16f) : (flag ? Lift(ColAccent, 0.08f) : ColAccent));
			border = Lift(ColAccent, 0.34f);
		}
		else if (flag2)
		{
			fill = ColRowActive;
			border = ColAccent;
		}
		else if (flag)
		{
			fill = ColRowHover;
			border = ColLine;
		}
		else
		{
			fill = ColRow;
			border = Color.clear;
		}
		RoundBox(r, 8, fill, border);
		Color color = GUI.color;
		if (!enabled)
		{
			GUI.color = ColTextFaint;
		}
		else if (primary)
		{
			GUI.color = new Color(0.055f, 0.082f, 0.106f, 1f);
		}
		else if (labelTint.a > 0f)
		{
			GUI.color = labelTint;
		}
		float num = (flag2 ? 1f : 0f);
		GUI.Label(new Rect((r).x, (r).y + num, (r).width, (r).height), text, styleButton);
		GUI.color = color;
		if (enabled && flag)
		{
			return (int)Event.current.type == 1;
		}
		return false;
	}

	/// <summary>v3 UI：翻页用的紧凑箭头按钮（28×26，小圆角，文字走 styleBtnLabel）。</summary>
	private static bool DrawArrowButton(Rect r, string text, bool enabled)
	{
		bool flag = enabled && Event.current != null && (r).Contains(Event.current.mousePosition);
		bool flag2 = enabled && flag && (int)Event.current.type == 0;
		Color fill;
		Color border;
		if (!enabled)
		{
			fill = ColRowOff;
			border = Color.clear;
		}
		else if (flag2)
		{
			fill = ColRowActive;
			border = ColAccent;
		}
		else if (flag)
		{
			fill = ColRowHover;
			border = ColLine;
		}
		else
		{
			fill = ColRow;
			border = Color.clear;
		}
		RoundBox(r, 8, fill, border);
		Color color = GUI.color;
		if (!enabled)
		{
			GUI.color = ColTextFaint;
		}
		GUI.Label(r, text, styleBtnLabel);
		GUI.color = color;
		if (enabled && flag)
		{
			return (int)Event.current.type == 1;
		}
		return false;
	}

	internal static bool RuntimeMenuAllowed()
	{
#if STANDALONE
		return true;
#else
		if (WaystoneRuntimeConfig.Enabled)
		{
			return WaystoneRuntimeConfig.Menu;
		}
		return false;
#endif
	}

	internal static bool TeleportAllowed()
	{
#if STANDALONE
		return true;
#else
		if (WaystoneRuntimeConfig.Enabled && WaystoneRuntimeConfig.Menu)
		{
			return WaystoneRuntimeConfig.Teleport;
		}
		return false;
#endif
	}

	public static bool RunningMenuAllowed()
	{
		return RuntimeMenuAllowed();
	}

	public static bool RunningRecallAllowed()
	{
#if STANDALONE
		return true;
#else
		if (WaystoneRuntimeConfig.Enabled)
		{
			return WaystoneRuntimeConfig.Recall;
		}
		return false;
#endif
	}

	public static bool RunningTravelAllowed()
	{
#if STANDALONE
		return true;
#else
		if (WaystoneRuntimeConfig.Enabled)
		{
			if (!WaystoneRuntimeConfig.Recall)
			{
				return WaystoneRuntimeConfig.Teleport;
			}
			return true;
		}
		return false;
#endif
	}
	private void TurnPage(int delta)
	{
		int num = WaystoneCore.ClampPage(page + delta, Entries.Count, 8);
		if (num != page)
		{
			page = num;
			RebuildRows();
		}
	}

	private void OnGUI()
	{
		if (visible && !RuntimeMenuAllowed())
		{
			Close();
		}
		else if (visible)
		{
			ApplyCursor();
			try
			{
				DrawWindow();
			}
			catch (Exception ex)
			{
				Log.Out("[ULWaystone] gui draw failed: " + ex.Message);
				visible = false;
				// A draw exception hides the menu without going through Close(),
				// which would leave the modal claim armed and swallow ESC until
				// the registry TTL expires.
				ModalRelease();
			}
		}
	}

	private void DrawWindow()
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Invalid comparison between Unknown and I4
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Invalid comparison between Unknown and I4
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Invalid comparison between Unknown and I4
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0104: Unknown result type (might be due to invalid IL or missing references)
		//IL_0109: Unknown result type (might be due to invalid IL or missing references)
		//IL_010e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_0135: Unknown result type (might be due to invalid IL or missing references)
		//IL_0157: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Invalid comparison between Unknown and I4
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Invalid comparison between Unknown and I4
		//IL_0218: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Invalid comparison between Unknown and I4
		//IL_01da: Unknown result type (might be due to invalid IL or missing references)
		//IL_0278: Unknown result type (might be due to invalid IL or missing references)
		//IL_03fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0401: Unknown result type (might be due to invalid IL or missing references)
		//IL_0424: Unknown result type (might be due to invalid IL or missing references)
		//IL_045a: Unknown result type (might be due to invalid IL or missing references)
		//IL_045f: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0287: Unknown result type (might be due to invalid IL or missing references)
		//IL_0483: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_0465: Unknown result type (might be due to invalid IL or missing references)
		//IL_0295: Unknown result type (might be due to invalid IL or missing references)
		//IL_028e: Unknown result type (might be due to invalid IL or missing references)
		//IL_04f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0530: Unknown result type (might be due to invalid IL or missing references)
		//IL_031f: Unknown result type (might be due to invalid IL or missing references)
		//IL_035a: Unknown result type (might be due to invalid IL or missing references)
		//IL_036c: Unknown result type (might be due to invalid IL or missing references)
		EnsureStyles();
		if (Event.current != null && (int)Event.current.type == 4 && (int)Event.current.keyCode == 27)
		{
			if (ClaimEsc())
			{
				Event.current.Use();
				Close();
				return;
			}
		}
		if (Event.current != null && (int)Event.current.type == 4 && (int)Event.current.keyCode == 280 && GUI.GetNameOfFocusedControl() != "ULWaystoneNameField")
		{
			TurnPage(-1);
			Event.current.Use();
			return;
		}
		if (Event.current != null && (int)Event.current.type == 4 && (int)Event.current.keyCode == 281 && GUI.GetNameOfFocusedControl() != "ULWaystoneNameField")
		{
			TurnPage(1);
			Event.current.Use();
			return;
		}
		float num = ((float)Screen.width - 660f) * 0.5f;
		float num2 = ((float)Screen.height - 540f) * 0.5f;
		Rect r = default(Rect);
		r = new Rect(num, num2, 660f, 540f);
		// 面板真九宫格：半径 18 已由 RoundBox 内部 ClampRadius 夹到 min(w,h)/2-1（540 → 18，不变）
		RoundBox(r, 18, ColPanel, ColLine);
		// 标题条跟着面板走圆角，并左右各内缩 radius - 1，不再方角盖掉面板上沿。
		// 视觉半径比面板 18 小一档：取 13（PickRoundStyle 只有 4/8/13/18 四档，写 17 会被夹到 13，
		// 等价但注释与实际渲染不符）。radius 13 下左右内缩 17/18 不会露出面板底。
		Round(new Rect(num + 18f, num2 + 1f, 624f, 44f), 13, Mix(ColAccentSoft, ColCard));
		Fill(new Rect(num + 1f, num2 + 45f, 658f, 1f), ColLine);
		GUI.Label(new Rect(num + 18f, num2 + 8f, 368f, 28f), titleLine, styleTitle);
		if (pageCount > 1)
		{
			// v3 UI：标题区 x+18..386；翻页三件从 x+398 起，右边界 x+642（窗口内边距 18）
			// 版式（Lead 定的坐标）：Prev(x+398,62×26) / 页码(x+468,104×26) / Next(x+580,62×26)，右边界 642
			float num4 = num + 398f;
			float num5 = num4 + 62f + 8f;
			float num3 = num2 + 12f;
			float numBtn2 = num5 + 104f + 8f;
			if (DrawArrowButton(new Rect(num4, num3, 62f, 26f), "<", PrevEnabled))
			{
				TurnPage(-1);
				return;
			}
			GUI.Label(new Rect(num5, num3, 104f, 26f), Localization.Get("ulmWaystonePage", false).Replace("%1", (page + 1).ToString()).Replace("%2", pageCount.ToString()), styleBtnLabel);
			if (DrawArrowButton(new Rect(numBtn2, num3, 62f, 26f), ">", NextEnabled))
			{
				TurnPage(1);
				return;
			}
		}
		GUI.Label(new Rect(num + 18f, num2 + 46f, 624f, 22f), statusLine, styleStatus);
		float num6 = num2 + 76f;
		Rect r2 = default(Rect);
		for (int i = 0; i < rowCount; i++)
		{
			int index = rowEntry[i];
			r2 = new Rect(num + 16f, num6 - 2f, 628f, 28f);
			bool flag = Event.current != null && (r2).Contains(Event.current.mousePosition);
			Round(r2, 13, flag ? ColRowHover : ColRow);
			GUI.Label(new Rect(num + 22f, num6, 330f, 26f), rowLabel[i], styleLabel);
			if (DrawButton(new Rect(num + 660f - 300f, num6, 84f, 26f), Localization.Get("ulmWaystoneGo", false), true, true))
			{
				DoTeleport(index);
				return;
			}
			if (DrawButton(new Rect(num + 660f - 210f, num6, 84f, 26f), Localization.Get("ulmWaystoneHome", false), false, true))
			{
				DoSetHome(index);
				return;
			}
			if (DrawButton(new Rect(num + 660f - 120f, num6, 96f, 26f), Localization.Get("ulmWaystoneDelete", false), false, true, ColDanger))
			{
				DoDelete(index);
				return;
			}
			num6 += 30f;
		}
		if (rowCount == 0)
		{
			GUI.Label(new Rect(num + 22f, num6, 616f, 26f), Localization.Get("ulmWaystoneEmpty", false), styleLabel);
		}
		float num7 = num2 + 540f - 92f;
		Fill(new Rect(num + 22f, num7 - 32f, 616f, 1f), ColLine);
		GUI.Label(new Rect(num + 22f, num7 - 24f, 616f, 22f), Localization.Get("ulmWaystoneNameHint", false), styleSmall);
		GUI.SetNextControlName("ULWaystoneNameField");
		bool flag2 = GUI.GetNameOfFocusedControl() == "ULWaystoneNameField";
		Color color = GUI.color;
		if (flag2)
		{
			GUI.color = ColRowEdit;
		}
		nameInput = GUI.TextField(new Rect(num + 22f, num7, 360f, 28f), nameInput, 30, styleField);
		GUI.color = color;
		if (DrawButton(new Rect(num + 390f, num7, 120f, 28f), Localization.Get("ulmWaystoneSetName", false), true, true))
		{
			DoSetName();
		}
		else if (DrawButton(new Rect(num + 660f - 130f, num7, 106f, 28f), Localization.Get("ulmWaystoneClose", false), false, true))
		{
			Close();
		}
		else
		{
			GUI.Label(new Rect(num + 22f, num2 + 540f - 50f, 616f, 20f), Localization.Get("ulmWaystoneHint", false), styleSmall);
		}
	}

	// ---------------------------------------------------------------- hub

	// The block interaction that opens the menu is the only place the engine hands
	// the local player over, and the Hub provider contract has no player parameter
	// (contract v1 is int / bool / string only). So the player is attached once at
	// entry and reused by every later Hub action -- teleport in particular needs a
	// live EntityPlayerLocal and cannot be driven from the store list alone.
	private static EntityPlayerLocal sessionPlayer;

	internal static void HubAttachPlayer(EntityPlayerLocal _player)
	{
		sessionPlayer = _player;
	}

	/// <summary>Player attached by the last block interaction, null when there is none.</summary>
	internal static EntityPlayerLocal FindLocalPlayer()
	{
		try
		{
			EntityPlayerLocal p = sessionPlayer;
			if ((object)p == (UnityEngine.Object)null)
			{
				return null;
			}
			return p;
		}
		catch (Exception ex)
		{
			Log.Out("[ULWaystone] local player lookup failed: " + ex.Message);
			return null;
		}
	}
	// Hub provider bridge (WaystoneHubApi, contract v1). The provider never
	// reaches into private state; every action below reuses the exact same
	// implementations the in-world panel uses (DoTeleport / DoSetHome /
	// DoDelete / DoSetName), so a Hub click and a mouse click cannot drift apart.

	internal static bool HubContextAllowed()
	{
		return RuntimeMenuAllowed();
	}

	/// <summary>Point the context at a block and hand it to an active host, without showing the panel.</summary>
	internal static bool HubEnter(int _x, int _y, int _z, out string _why)
	{
		_why = "";
		if (!RuntimeMenuAllowed())
		{
			_why = "传送菜单已在设置里停用";
			return false;
		}
		EnsureHost();
		target = new Vector3i(_x, _y, _z);
		hasTarget = true;
		if ((object)instance == (UnityEngine.Object)null)
		{
			_why = "石碑界面宿主未就绪";
			return false;
		}
		instance.player = FindLocalPlayer();
		instance.AutoRegister();
		Log.Out("[ULWaystone] hub context at " + target.ToString() + "");
	return true;
	}

	internal static bool HubTeleport(int _index, out string _why, out string _name)
	{
		_why = "";
		_name = "";
		List<WaystoneEntry> entries = Entries;
		if (_index < 0 || _index >= entries.Count)
		{
			_why = "没有选中的石碑";
			return false;
		}
		if (!TeleportAllowed())
		{
			_why = "传送已在设置里停用";
			return false;
		}
		EnsureHost();
		WaystoneEntry entry = entries[_index];
		_name = entry.Name;
		if ((object)instance == (UnityEngine.Object)null)
		{
			_why = "石碑界面宿主未就绪";
			return false;
		}
		if ((object)instance.player == (UnityEngine.Object)null)
		{
			_why = "找不到玩家";
			return false;
		}
		if (!MinEventActionULMWaystoneRecall.BlockAlive(instance.player, entry.X, entry.Y, entry.Z))
		{
			Log.Out("[ULWaystone] hub teleport refused: waystone no longer at " + entry.X + ", " + entry.Y + ", " + entry.Z);
			WaystoneCore.Remove(entries, entry.X, entry.Y, entry.Z);
			WaystoneStore.Save();
			instance.RebuildRows();
			_why = "石碑已不存在，已从网络移除";
			return false;
		}
		Vector3 landing = MinEventActionULMWaystoneRecall.FindLanding((WorldBase)(object)((Entity)instance.player).world, entry.X, entry.Y, entry.Z);
		Log.Out("[ULWaystone] hub teleport to " + entry.Name + " " + entry.Key);
		WaystoneGui.Close();
		instance.player.TeleportToPosition(landing, false, (Vector3?)null);
		instance.player = null;
		return true;
	}

	internal static bool HubSetHome(int _index, out string _why, out string _name)
	{
		_why = "";
		_name = "";
		List<WaystoneEntry> entries = Entries;
		if (_index < 0 || _index >= entries.Count)
		{
			_why = "没有选中的石碑";
			return false;
		}
		EnsureHost();
		WaystoneEntry entry = entries[_index];
		_name = entry.Name;
		for (int i = 0; i < entries.Count; i++)
		{
			if (entries[i] != null)
			{
				entries[i].Home = false;
			}
		}
		entry.Home = true;
		WaystoneStore.Save();
		Log.Out("[ULWaystone] hub home set to " + entry.Name + " " + entry.Key);
		if ((object)instance != (UnityEngine.Object)null)
		{
			instance.RebuildRows();
		}
		return true;
	}

	internal static bool HubRemove(int _index, out string _why, out string _name)
	{
		_why = "";
		_name = "";
		List<WaystoneEntry> entries = Entries;
		if (_index < 0 || _index >= entries.Count)
		{
			_why = "没有选中的石碑";
			return false;
		}
		WaystoneEntry entry = entries[_index];
		_name = entry.Name;
		entries.RemoveAt(_index);
		WaystoneStore.Save();
		Log.Out("[ULWaystone] hub removed waystone " + entry.Name + " at " + entry.X + ", " + entry.Y + ", " + entry.Z + "");
		if ((object)instance != (UnityEngine.Object)null)
		{
			instance.RebuildRows();
		}
		return true;
	}

	internal static bool HubRename(string _name, out string _why)
	{
		_why = "";
		if (!RuntimeMenuAllowed())
		{
			_why = "传送菜单已在设置里停用";
			return false;
		}
		EnsureHost();
		if ((object)instance == (UnityEngine.Object)null || !hasTarget)
		{
			_why = "没有选中的石碑";
			return false;
		}
		string text = ((_name == null) ? "" : _name.Trim());
		if (text.Length > 30)
		{
			text = text.Substring(0, 30);
		}
		List<WaystoneEntry> entries = Entries;
		WaystoneCore.Set(entries, target.x, target.y, target.z, (text.Length == 0) ? null : text);
		WaystoneStore.Save();
		Log.Out("[ULWaystone] hub set-name: '" + ((text.Length == 0) ? "<default>" : text) + "' at " + target.ToString() + "");
		instance.nameInput = "";
		instance.RebuildRows();
		return true;
	}

	private void DoTeleport(int index)
	{
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_012f: Unknown result type (might be due to invalid IL or missing references)
		if (!TeleportAllowed())
		{
			return;
		}
		List<WaystoneEntry> entries = Entries;
		if (index < 0 || index >= entries.Count)
		{
			return;
		}
		EntityPlayerLocal val = player;
		if (!((object)val == (UnityEngine.Object)null))
		{
			WaystoneEntry waystoneEntry = entries[index];
			if (!MinEventActionULMWaystoneRecall.BlockAlive(val, waystoneEntry.X, waystoneEntry.Y, waystoneEntry.Z))
			{
				Log.Out("[ULWaystone] teleport refused: waystone no longer at " + waystoneEntry.X + ", " + waystoneEntry.Y + ", " + waystoneEntry.Z);
				entries.RemoveAt(index);
				WaystoneStore.Save();
				GameManager.ShowTooltip(val, Localization.Get("ulmWaystoneGone", false), false, false, 3f);
				RebuildRows();
			}
			else
			{
				Vector3 val2 = MinEventActionULMWaystoneRecall.FindLanding((WorldBase)(object)((Entity)val).world, waystoneEntry.X, waystoneEntry.Y, waystoneEntry.Z);
				Log.Out("[ULWaystone] teleport to " + waystoneEntry.Name + " " + waystoneEntry.Key);
				Manager.PlayInsidePlayerHead("ui_waypoint_add", -1, 0f, false, false);
				Close();
				val.TeleportToPosition(val2, true, (Vector3?)null);
			}
		}
	}

	private void DoSetHome(int index)
	{
		if (!RuntimeMenuAllowed())
		{
			return;
		}
		List<WaystoneEntry> entries = Entries;
		if (index < 0 || index >= entries.Count)
		{
			return;
		}
		WaystoneEntry waystoneEntry = entries[index];
		for (int i = 0; i < entries.Count; i++)
		{
			if (entries[i] != null)
			{
				entries[i].Home = false;
			}
		}
		waystoneEntry.Home = true;
		WaystoneStore.Save();
		Log.Out("[ULWaystone] home set to " + waystoneEntry.Name + " " + waystoneEntry.Key);
		if ((object)player != (UnityEngine.Object)null)
		{
			GameManager.ShowTooltip(player, Localization.Get("ulmWaystoneHomeSet", false), false, false, 3f);
		}
		RebuildRows();
	}

	private void DoDelete(int index)
	{
		if (RuntimeMenuAllowed())
		{
			List<WaystoneEntry> entries = Entries;
			if (index >= 0 && index < entries.Count)
			{
				WaystoneEntry waystoneEntry = entries[index];
				entries.RemoveAt(index);
				WaystoneStore.Save();
				Log.Out("[ULWaystone] removed waystone " + waystoneEntry.Name + " at " + waystoneEntry.X + ", " + waystoneEntry.Y + ", " + waystoneEntry.Z);
				RebuildRows();
			}
		}
	}

	private void DoSetName()
	{
		if (RuntimeMenuAllowed() && hasTarget)
		{
			string text = ((nameInput == null) ? "" : nameInput.Trim());
			if (text.Length == 0)
			{
				text = null;
			}
			List<WaystoneEntry> entries = Entries;
			WaystoneCore.Set(entries, target.x, target.y, target.z, text);
			WaystoneStore.Save();
			Log.Out("[ULWaystone] set-name: '" + ((text == null) ? "<default>" : text) + "' at " + target.ToString() + "");
			nameInput = "";
			RebuildRows();
		}
	}
}
}