

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using Hub.Perf;
using UnityEngine;
using UnityEngine.SceneManagement;
internal static class XinLog
{
	internal static readonly bool On = true;
	public static void Info(string msg) { if (!On) return; try { UnityEngine.Debug.Log("[Hub] " + msg); } catch { } }
	public static void Warn(string msg) { if (!On) return; try { UnityEngine.Debug.LogWarning("[Hub] " + msg); } catch { } }
	public static void Err(string msg) { try { UnityEngine.Debug.LogError("[Hub] " + msg); } catch { } }
}


internal static class HubUi
{
	public static readonly Color Accent = new Color(0.247f, 0.714f, 0.91f, 1f);

	public static readonly Color AccentSoft = new Color(0.247f, 0.714f, 0.91f, 0.16f);

	public static readonly Color BgPanel = new Color(0.031f, 0.04f, 0.052f, 0.94f);

	public static readonly Color BgCard = new Color(0.094f, 0.113f, 0.141f, 0.98f);

	public static readonly Color BgRow = new Color(0.106f, 0.125f, 0.153f, 1f);

	public static readonly Color BgRowHover = new Color(0.157f, 0.184f, 0.22f, 1f);

	public static readonly Color BgRowActive = new Color(0.196f, 0.231f, 0.275f, 1f);

	public static readonly Color BgRowOff = new Color(0.086f, 0.102f, 0.125f, 1f);

	public static readonly Color BgRowEdit = new Color(0.145f, 0.196f, 0.243f, 1f);

	public static readonly Color BgTrack = new Color(0.129f, 0.149f, 0.18f, 1f);

	public static readonly Color Line = new Color(0.145f, 0.168f, 0.196f, 1f);

	public static readonly Color Text = new Color(0.902f, 0.929f, 0.953f, 1f);

	public static readonly Color TextDim = new Color(0.545f, 0.596f, 0.659f, 1f);

	public static readonly Color TextFaint = new Color(0.4f, 0.447f, 0.502f, 1f);

	public static readonly Color Ok = new Color(0.247f, 0.725f, 0.314f, 1f);

	public static readonly Color Warn = new Color(0.824f, 0.6f, 0.133f, 1f);

	public static readonly Color Danger = new Color(0.973f, 0.318f, 0.286f, 1f);

	public const float LS = 1.25f;

	public const float PanelW = 1600f;

	public const float PanelH = 900f;

	public const float Pad = 30f;

	public const float TitleH = 65f;

	public const float TabH = 47.5f;

	public const float TabColW = 80f;   // v2.9.14：页签只剩圆形图标（42），列宽收到 80（内容宽 60，图标 52.5 居中，左右各留 3.75）；原 220 是给中文标签留的

	public const float TabRowH = 57.5f;

	public const float TabRowGap = 7.5f;

	public const float RowH = 70f;

	public const float CheckSize = 23.75f;

	public const float Gap = 10f;

	public const int RadiusXs = 4;

	public const int RadiusSm = 8;

	public const int RadiusMd = 13;

	public const int RadiusLg = 18;

	private static bool _begun;

	private static Texture2D _texWhite;

	private static Texture2D _texRoundSm;

	private static Texture2D _texRoundMd;

	private static Texture2D _texRoundLg;

	private static Texture2D _texCheck;

	private static Texture2D _texRoundXs;

	private static Texture2D _texDot;

	private static GUIStyle _boxSm;

	private static GUIStyle _boxMd;

	private static GUIStyle _boxLg;

	private static GUIStyle _boxXs;

	private static GUIStyle _title;

	private static GUIStyle _group;

	private static GUIStyle _rowTitle;

	private static GUIStyle _rowDesc;

	private static GUIStyle _value;

	private static GUIStyle _small;

	private static GUIStyle _barText;

	private static GUIStyle _tabOff;

	private static GUIStyle _tabOn;

	private static GUIStyle _btn;

	private static GUIStyle _rowTitleWrap;

	private static GUIStyle _rowDescWrap;

	public const int IcoNone = -1;

	public const int IcoUi = 0;

	public const int IcoPerf = 1;

	public const int IcoInput = 2;

	private static Texture2D _icoUi;

	private static Texture2D _icoPerf;

	private static Texture2D _icoInput;

	private static Texture2D _icoWarn;

	public const int StNone = -1;

	public const int StOk = 0;

	public const int StLock = 1;

	public const int StRange = 2;

	public const int StUnloaded = 3;

	private static Texture2D _icoLock;

	private static Texture2D _icoRange;

	private static GUIStyle _input;

	private static GUIStyle _inputEdit;

	private static GUIStyle _inputText;

	private static GUIStyle _inputTextEdit;

	private static GUIStyle _smallWrap;

	private static readonly string[] _swCacheText = new string[4];

	private static readonly float[] _swCacheW = new float[4];

	private static readonly float[] _swCacheH = new float[4];

	private static int _swCacheNext;

	private static bool _ready;

	private static readonly Dictionary<string, GUIStyle> s_roundCache = new Dictionary<string, GUIStyle>();

	private static bool s_press;

	private static Rect s_pressRect;

	private static int s_pressFrame = -1;

	private static string s_edit = null;

	private static readonly List<string> s_tabOrder = new List<string>(8);

	private static int s_tabFrame = -1;

	private static string s_commit;

	private static string s_cancel;

	public const float ScrollbarW = 20f;

	private static Texture2D _ringXs;

	private static Texture2D _ringSm;

	private static Texture2D _ringMd;

	private static Texture2D _ringLg;

	private static readonly Dictionary<string, GUIStyle> s_ringCache = new Dictionary<string, GUIStyle>();

	public static float Scale { get; private set; }

	public static bool Ready => _ready;

	public static Vector2 ViewSize
	{
		get
		{
			return new Vector2((float)Screen.width / Mathf.Max(0.01f, Scale), (float)Screen.height / Mathf.Max(0.01f, Scale));
		}
	}

	internal static bool Paint
	{
		get
		{
			Event current = Event.current;
			return current == null || (int)current.type == 7;
		}
	}

	public static bool IsEditingText => s_edit != null;

	public static float Len(float v)
	{
		return v * 1.25f;
	}

	public static void Begin()
	{
		float scale = Scale;
		float autoScale = Mathf.Min(0.94f * (float)Screen.width / 1600f, 0.88f * (float)Screen.height / 900f);
		Scale = ScaleFor(HubCfg.UiScaleMode, autoScale);
		if (!Mathf.Approximately(scale, Scale))
		{
			_swCacheH[0] = 0f;
			_swCacheH[1] = 0f;
			_swCacheH[2] = 0f;
			_swCacheH[3] = 0f;
		}
		GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Scale, Scale, 1f));
		_begun = true;
		Ensure();
	}

	public static void End()
	{
		if (_begun)
		{
			_begun = false;
			GUI.matrix = Matrix4x4.identity;
			GUI.color = Color.white;
		}
	}

	public static float ScaleFor(string mode, float autoScale)
	{
		float num = autoScale;
		if (!string.IsNullOrEmpty(mode) && !string.Equals(mode, "auto", StringComparison.OrdinalIgnoreCase) && int.TryParse(mode, out var result) && result > 0)
		{
			num = (float)result / 100f;
		}
		return Mathf.Clamp(num, 0.5f, 2f);
	}

	public static Rect PanelRect()
	{
		Vector2 viewSize = ViewSize;
		float num = Mathf.Round((viewSize.x - 1600f) * 0.5f);
		float num2 = Mathf.Round((viewSize.y - 900f) * 0.5f);
		return new Rect(num, num2, 1600f, 900f);
	}

	private static void Ensure()
	{
		if (!_ready)
		{
			_ready = true;
			_texWhite = SolidTex(Color.white);
			_texRoundXs = RoundTex(4);
			_texRoundSm = RoundTex(8);
			_texRoundMd = RoundTex(13);
			_texRoundLg = RoundTex(18);
			_texDot = CircleTex(32);
			_icoUi = IconTex(0);
			_icoPerf = IconTex(1);
			_icoInput = IconTex(2);
			_icoWarn = WarnTex(14);
			_icoLock = StatusMaskTex(1);
			_icoRange = StatusMaskTex(2);
			_texCheck = CheckTex(24);
			_ringXs = RingTex(4, 1);
			_ringSm = RingTex(8, 1);
			_ringMd = RingTex(13, 1);
			_ringLg = RingTex(18, 1);
			_boxXs = RoundStyle(_texRoundXs, 4);
			_boxSm = RoundStyle(_texRoundSm, 8);
			_boxMd = RoundStyle(_texRoundMd, 13);
			_boxLg = RoundStyle(_texRoundLg, 18);
			_title = new GUIStyle(GUI.skin.label);
			_title.fontSize = Mathf.RoundToInt(26.25f);
			_title.clipping = (TextClipping)0;
			_title.fontStyle = (FontStyle)1;
			_title.normal.textColor = Text;
			_group = new GUIStyle(GUI.skin.label);
			_group.fontSize = Mathf.RoundToInt(16.25f);
			_group.clipping = (TextClipping)0;
			_group.fontStyle = (FontStyle)1;
			_group.normal.textColor = Accent;
			_rowTitle = new GUIStyle(GUI.skin.label);
			_rowTitle.fontSize = Mathf.RoundToInt(17.5f);
			_rowTitle.normal.textColor = Text;
			_rowTitle.wordWrap = false;
			_rowTitle.clipping = (TextClipping)0;
			_rowDesc = new GUIStyle(GUI.skin.label);
			_rowDesc.fontSize = Mathf.RoundToInt(13.75f);
			_rowDesc.normal.textColor = TextDim;
			_rowDesc.wordWrap = false;
			_rowDesc.clipping = (TextClipping)0;
			_rowTitleWrap = new GUIStyle(_rowTitle);
			_rowTitleWrap.wordWrap = true;
			_rowTitleWrap.clipping = (TextClipping)1;
			_rowDescWrap = new GUIStyle(_rowDesc);
			_rowDescWrap.wordWrap = true;
			_rowDescWrap.clipping = (TextClipping)1;
			_value = new GUIStyle(GUI.skin.label);
			_value.fontSize = Mathf.RoundToInt(15f);
			_value.clipping = (TextClipping)0;
			_value.normal.textColor = Text;
			_small = new GUIStyle(GUI.skin.label);
			_small.fontSize = Mathf.RoundToInt(13.75f);
			_small.clipping = (TextClipping)0;
			_small.normal.textColor = TextFaint;
			_input = new GUIStyle(GUI.skin.textField);
			_input.fontSize = Mathf.RoundToInt(18.75f);
			_input.alignment = (TextAnchor)5;
			_input.padding = new RectOffset(10, 10, 4, 4);
			_input.normal.background = _texRoundSm;
			_input.hover.background = _texRoundSm;
			_input.focused.background = _texRoundSm;
			_input.active.background = _texRoundSm;
			_input.normal.textColor = Text;
			_input.hover.textColor = Text;
			_input.focused.textColor = Accent;
			_input.active.textColor = Accent;
			_inputEdit = new GUIStyle(_input);
			_inputEdit.normal.textColor = Accent;
			_inputText = new GUIStyle(GUI.skin.textField);
			_inputText.fontSize = Mathf.RoundToInt(17.5f);
			_inputText.alignment = (TextAnchor)3;
			_inputText.padding = new RectOffset(10, 10, 4, 4);
			_inputText.normal.background = _texRoundSm;
			_inputText.hover.background = _texRoundSm;
			_inputText.focused.background = _texRoundSm;
			_inputText.active.background = _texRoundSm;
			_inputText.normal.textColor = Text;
			_inputText.hover.textColor = Text;
			_inputText.focused.textColor = Accent;
			_inputText.active.textColor = Accent;
			_inputTextEdit = new GUIStyle(_inputText);
			_inputTextEdit.normal.textColor = Accent;
			_smallWrap = new GUIStyle(GUI.skin.label);
			_smallWrap.fontSize = Mathf.RoundToInt(13.75f);
			_smallWrap.normal.textColor = TextFaint;
			_smallWrap.wordWrap = true;
			_smallWrap.clipping = (TextClipping)1;
			_barText = new GUIStyle(GUI.skin.label);
			_barText.fontSize = Mathf.RoundToInt(13.75f);
			_barText.clipping = (TextClipping)0;
			_barText.alignment = (TextAnchor)5;
			_barText.normal.textColor = Text;
			_tabOff = new GUIStyle(GUI.skin.label);
			_tabOff.fontSize = Mathf.RoundToInt(17.5f);
			_tabOff.clipping = (TextClipping)0;
			_tabOff.alignment = (TextAnchor)4;
			_tabOff.normal.textColor = TextDim;
			_tabOn = new GUIStyle(GUI.skin.label);
			_tabOn.fontSize = Mathf.RoundToInt(17.5f);
			_tabOn.clipping = (TextClipping)0;
			_tabOn.fontStyle = (FontStyle)1;
			_tabOn.alignment = (TextAnchor)4;
			_tabOn.normal.textColor = Color.white;
			_btn = new GUIStyle(GUI.skin.label);
			_btn.fontSize = Mathf.RoundToInt(15f);
			_btn.clipping = (TextClipping)0;
			_btn.alignment = (TextAnchor)4;
			_btn.normal.textColor = Text;
		}
	}

	private static Texture2D SolidTex(Color c)
	{
		Texture2D val = new Texture2D(1, 1, (TextureFormat)4, false);
		val.SetPixel(0, 0, c);
		val.Apply();
		val.hideFlags = HideFlags.HideAndDontSave;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	private static Texture2D RoundTex(int radius)
	{
		int num = radius * 2 + 4;
		Texture2D val = new Texture2D(num, num, (TextureFormat)4, false);
		Color32[] array = new Color32[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = 0f;
				float num3 = 0f;
				if (j < radius)
				{
					num2 = (float)(radius - j) - 0.5f;
				}
				else if (j >= num - radius)
				{
					num2 = (float)(j - (num - radius)) + 0.5f;
				}
				if (i < radius)
				{
					num3 = (float)(radius - i) - 0.5f;
				}
				else if (i >= num - radius)
				{
					num3 = (float)(i - (num - radius)) + 0.5f;
				}
				float num4 = Mathf.Sqrt(num2 * num2 + num3 * num3);
				float num5 = Mathf.Clamp01((float)radius - num4 + 0.5f);
				array[i * num + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num5 * 255f));
			}
		}
		val.SetPixels32(array);
		val.Apply();
		val.hideFlags = HideFlags.HideAndDontSave;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	private static Texture2D RingTex(int radius, int bw)
	{
		int num = radius * 2 + 4;
		Texture2D val = new Texture2D(num, num, (TextureFormat)4, false);
		Color32[] array = new Color32[num * num];
		float num2 = Mathf.Clamp((float)bw, 1f, (float)radius);
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = 0f;
				float num4 = 0f;
				if (j < radius)
				{
					num3 = (float)(radius - j) - 0.5f;
				}
				else if (j >= num - radius)
				{
					num3 = (float)(j - (num - radius)) + 0.5f;
				}
				if (i < radius)
				{
					num4 = (float)(radius - i) - 0.5f;
				}
				else if (i >= num - radius)
				{
					num4 = (float)(i - (num - radius)) + 0.5f;
				}
				float num5 = Mathf.Sqrt(num3 * num3 + num4 * num4);
				float num6 = Mathf.Clamp01((float)radius - num5 + 0.5f);
				float num7 = Mathf.Clamp01((float)radius - num2 - num5 + 0.5f);
				float num8 = Mathf.Clamp01(num6 - num7);
				array[i * num + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num8 * 255f));
			}
		}
		val.SetPixels32(array);
		val.Apply();
		val.hideFlags = HideFlags.HideAndDontSave;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	private static Texture2D CircleTex(int size)
	{
		Texture2D val = new Texture2D(size, size, (TextureFormat)4, false);
		Color32[] array = new Color32[size * size];
		float num = (float)size * 0.5f;
		float num2 = num - 1f;
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				float num3 = Mathf.Sqrt(((float)j + 0.5f - num) * ((float)j + 0.5f - num) + ((float)i + 0.5f - num) * ((float)i + 0.5f - num));
				float num4 = Mathf.Clamp01(num2 - num3 + 0.5f);
				array[i * size + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num4 * 255f));
			}
		}
		val.SetPixels32(array);
		val.Apply();
		val.hideFlags = HideFlags.HideAndDontSave;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	private static void IconFill(Color32[] px, int size, float x0, float y0, float x1, float y1, Color32 c)
	{
		int num = Mathf.RoundToInt(x0);
		int num2 = Mathf.RoundToInt(x1);
		int num3 = Mathf.RoundToInt(y0);
		int num4 = Mathf.RoundToInt(y1);
		for (int i = num3; i <= num4; i++)
		{
			int num5 = size - 1 - i;
			if (num5 < 0 || num5 >= size)
			{
				continue;
			}
			for (int j = num; j <= num2; j++)
			{
				if (j >= 0 && j < size)
				{
					px[num5 * size + j] = c;
				}
			}
		}
	}

	private static void IconLine(Color32[] px, int size, float x0, float y0, float x1, float y1, float w, Color32 c)
	{
		DrawLine(px, size, x0, (float)size - 1f - y0, x1, (float)size - 1f - y1, w, c);
	}

	private static Texture2D IconTex(int kind)
	{
		Texture2D val = new Texture2D(18, 18, (TextureFormat)4, false);
		Color32[] array = new Color32[324];
		Color32 val2 = default;
		val2 = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)0);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = val2;
		}
		Color32 val3 = default;
		val3 = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
		switch (kind)
		{
		case 0:
			IconLine(array, 18, 2.5f, 4f, 15.5f, 4f, 1.7f, val3);
			IconLine(array, 18, 2.5f, 14f, 15.5f, 14f, 1.7f, val3);
			IconLine(array, 18, 2.5f, 4f, 2.5f, 14f, 1.7f, val3);
			IconLine(array, 18, 15.5f, 4f, 15.5f, 14f, 1.7f, val3);
			IconLine(array, 18, 3f, 7.5f, 15f, 7.5f, 1.3f, val3);
			break;
		case 1:
			IconFill(array, 18, 2.5f, 10f, 5.5f, 14f, val3);
			IconFill(array, 18, 7f, 7.5f, 10f, 14f, val3);
			IconFill(array, 18, 11.5f, 4.5f, 14.5f, 14f, val3);
			break;
		default:
			IconLine(array, 18, 2.5f, 5f, 15.5f, 5f, 1.7f, val3);
			IconLine(array, 18, 2.5f, 12f, 15.5f, 12f, 1.7f, val3);
			IconLine(array, 18, 2.5f, 5f, 2.5f, 12f, 1.7f, val3);
			IconLine(array, 18, 15.5f, 5f, 15.5f, 12f, 1.7f, val3);
			IconFill(array, 18, 5f, 7.5f, 6.5f, 9f, val3);
			IconFill(array, 18, 8.5f, 7.5f, 10f, 9f, val3);
			IconFill(array, 18, 12f, 7.5f, 13.5f, 9f, val3);
			IconLine(array, 18, 6f, 10.5f, 12f, 10.5f, 1.3f, val3);
			break;
		}
		val.SetPixels32(array);
		val.Apply();
		val.hideFlags = HideFlags.HideAndDontSave;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	private static Texture2D StatusMaskTex(int kind)
	{
		Texture2D val = new Texture2D(14, 14, (TextureFormat)4, false);
		Color32[] array = new Color32[196];
		Color32 val2 = default;
		val2 = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)0);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = val2;
		}
		Color32 val3 = default;
		val3 = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
		if (kind == 1)
		{
			IconLine(array, 14, 4.5f, 7f, 4.5f, 4f, 1.4f, val3);
			IconLine(array, 14, 4.5f, 4f, 9.5f, 4f, 1.4f, val3);
			IconLine(array, 14, 9.5f, 4f, 9.5f, 7f, 1.4f, val3);
			IconFill(array, 14, 2.5f, 7f, 11.5f, 12.5f, val3);
		}
		else
		{
			IconLine(array, 14, 2.5f, 5f, 2.5f, 2.5f, 1.4f, val3);
			IconLine(array, 14, 2.5f, 2.5f, 5f, 2.5f, 1.4f, val3);
			IconLine(array, 14, 11.5f, 2.5f, 11.5f, 5f, 1.4f, val3);
			IconLine(array, 14, 11.5f, 2.5f, 9f, 2.5f, 1.4f, val3);
			IconLine(array, 14, 2.5f, 9f, 2.5f, 11.5f, 1.4f, val3);
			IconLine(array, 14, 2.5f, 11.5f, 5f, 11.5f, 1.4f, val3);
			IconLine(array, 14, 11.5f, 11.5f, 11.5f, 9f, 1.4f, val3);
			IconLine(array, 14, 11.5f, 11.5f, 9f, 11.5f, 1.4f, val3);
		}
		val.SetPixels32(array);
		val.Apply();
		val.hideFlags = HideFlags.HideAndDontSave;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	public static void StatusIcon(Rect r, int kind)
	{
		if (kind != -1 && Paint)
		{
			Texture2D val;
			Color color;
			switch (kind)
			{
			case 0:
				val = _texCheck;
				color = Ok;
				break;
			case 1:
				val = _icoLock;
				color = Warn;
				break;
			case 2:
				val = _icoRange;
				color = Danger;
				break;
			default:
				val = _icoWarn;
				color = TextDim;
				break;
			}
			if (!((object)val == (object)null))
			{
				Color color2 = GUI.color;
				GUI.color = color;
				CountGui();
				GUI.DrawTexture(r, (Texture)val);
				GUI.color = color2;
			}
		}
	}

	private static Texture2D WarnTex(int size)
	{
		Texture2D val = new Texture2D(size, size, (TextureFormat)4, false);
		Color32[] array = new Color32[size * size];
		Color32 val2 = default;
		val2 = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)0);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = val2;
		}
		Color32 val3 = default;
		val3 = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
		IconLine(array, size, 7f, 1.5f, 1.5f, 12f, 1.5f, val3);
		IconLine(array, size, 7f, 1.5f, 12.5f, 12f, 1.5f, val3);
		IconLine(array, size, 1.5f, 12f, 12.5f, 12f, 1.5f, val3);
		IconLine(array, size, 7f, 5.5f, 7f, 8.5f, 1.4f, val3);
		IconFill(array, size, 6.4f, 9.6f, 7.6f, 10.6f, val3);
		val.SetPixels32(array);
		val.Apply();
		val.hideFlags = HideFlags.HideAndDontSave;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	public static void SemanticIcon(Rect r, int kind, bool dim = false)
	{
		if (kind != -1 && Paint)
		{
			Texture2D val = kind switch
			{
				2 => _icoInput, 
				0 => _icoUi, 
				_ => _icoPerf, 
			};
			if (!((object)val == (object)null))
			{
				Color val2 = kind switch
				{
					2 => new Color(0.502f, 0.588f, 0.678f, 1f), 
					0 => Accent, 
					_ => Warn, 
				};
				Color color = GUI.color;
				GUI.color = (Color)(dim ? new Color(val2.r, val2.g, val2.b, 0.45f) : val2);
				CountGui();
				GUI.DrawTexture(r, (Texture)val);
				GUI.color = color;
			}
		}
	}

	public static void WarnIcon(Rect r)
	{
		if (Paint && !((object)_icoWarn == (object)null))
		{
			Color color = GUI.color;
			GUI.color = Warn;
			CountGui();
			GUI.DrawTexture(r, (Texture)_icoWarn);
			GUI.color = color;
		}
	}

	private static Texture2D CheckTex(int size)
	{
		Texture2D val = new Texture2D(size, size, (TextureFormat)4, false);
		Color32[] array = new Color32[size * size];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)0);
		}
		Color32 val2 = default;
		val2 = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
		float num = size;
		float x = num * 0.26f;
		float y = TY(num, 0.52f);
		float num2 = num * 0.44f;
		float num3 = TY(num, 0.7f);
		float x2 = num * 0.76f;
		float y2 = TY(num, 0.3f);
		DrawLine(array, size, x, y, num2, num3, 2.2f, val2);
		DrawLine(array, size, num2, num3, x2, y2, 2.4f, val2);
		val.SetPixels32(array);
		val.Apply();
		val.hideFlags = HideFlags.HideAndDontSave;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	private static float TY(float size, float screenRatio)
	{
		return (1f - screenRatio) * size;
	}

	private static void DrawLine(Color32[] px, int size, float x0, float y0, float x1, float y1, float w, Color32 c)
	{
		int num = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 3f) + 1;
		for (int i = 0; i <= num; i++)
		{
			float num2 = (float)i / (float)num;
			float num3 = Mathf.Lerp(x0, x1, num2);
			float num4 = Mathf.Lerp(y0, y1, num2);
			int num5 = Mathf.CeilToInt(w);
			for (int j = -num5; j <= num5; j++)
			{
				for (int k = -num5; k <= num5; k++)
				{
					int num6 = Mathf.RoundToInt(num3) + k;
					int num7 = Mathf.RoundToInt(num4) + j;
					if (num6 < 0 || num7 < 0 || num6 >= size || num7 >= size)
					{
						continue;
					}
					float num8 = Mathf.Sqrt(((float)num6 + 0.5f - num3) * ((float)num6 + 0.5f - num3) + ((float)num7 + 0.5f - num4) * ((float)num7 + 0.5f - num4));
					float num9 = Mathf.Clamp01(w * 0.5f - num8 + 0.5f);
					if (!(num9 <= 0f))
					{
						int num10 = num7 * size + num6;
						if (num9 > (float)(int)px[num10].a / 255f)
						{
							px[num10] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num9 * 255f));
						}
					}
				}
			}
		}
	}

	private static GUIStyle RoundStyle(Texture2D tex, int radius, int bw = 0)
	{
		string key = (tex != null ? tex.GetInstanceID().ToString() : "null") + "#" + radius + "#" + bw;
		if (s_roundCache.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		GUIStyle val = new GUIStyle();
		val.normal.background = tex;
		val.border = new RectOffset(radius + 1, radius + 1, radius + 1, radius + 1);
		val.margin = new RectOffset(0, 0, 0, 0);
		val.padding = new RectOffset(0, 0, 0, 0);
		s_roundCache[key] = val;
		return val;
	}

	public static void Fill(Rect r, Color c)
	{
		if (!(r.width <= 0f) && !(r.height <= 0f) && Paint)
		{
			CountGui();
			Color color = GUI.color;
			GUI.color = c;
			GUI.DrawTexture(r, (Texture)_texWhite);
			GUI.color = color;
		}
	}

	public static int ClampRadius(Rect r, int radius)
	{
		if (r.width <= 0f || r.height <= 0f)
		{
			return 0;
		}
		int num = Mathf.FloorToInt((Mathf.Min(r.width, r.height) - 2f) * 0.5f);
		return Mathf.Clamp(radius, 0, Mathf.Max(0, num));
	}

	private static GUIStyle PickRoundStyle(Rect r, int effectiveRadius)
	{
		if (effectiveRadius >= 18 && Mathf.Min(r.width, r.height) >= 38f)
		{
			return _boxLg;
		}
		if (effectiveRadius >= 13 && Mathf.Min(r.width, r.height) >= 28f)
		{
			return _boxMd;
		}
		if (effectiveRadius >= 8 && Mathf.Min(r.width, r.height) >= 18f)
		{
			return _boxSm;
		}
		if (Mathf.Min(r.width, r.height) >= 10f)
		{
			return _boxXs;
		}
		return null;
	}

	public static void Round(Rect r, int radius, Color c)
	{
		if (!(r.width <= 0f) && !(r.height <= 0f) && Paint)
		{
			int num = ClampRadius(r, radius);
			GUIStyle val = ((num <= 0) ? null : PickRoundStyle(r, num));
			if (val == null)
			{
				Fill(r, c);
				return;
			}
			Color color = GUI.color;
			GUI.color = c;
			CountGui();
			GUI.Box(r, GUIContent.none, val);
			GUI.color = color;
		}
	}

	public static void Stroke(Rect r, Color c, float w = 1f)
	{
		Fill(new Rect(r.x, r.y, r.width, w), c);
		Fill(new Rect(r.x, r.yMax - w, r.width, w), c);
		Fill(new Rect(r.x, r.y, w, r.height), c);
		Fill(new Rect(r.xMax - w, r.y, w, r.height), c);
	}

	public static void StrokeRound(Rect r, int radius, Color borderColor, float w, Color innerFill)
	{
		if (r.width <= 0f || r.height <= 0f || !Paint)
		{
			return;
		}
		int num = Mathf.Max(0, Mathf.RoundToInt(w));
		int num2 = ClampRadius(r, radius);
		Round(r, num2, borderColor);
		if (num > 0 && !(innerFill.a <= 0f))
		{
			Rect r2 = new Rect(r.x + (float)num, r.y + (float)num, r.width - (float)num * 2f, r.height - (float)num * 2f);
			if (!(r2.width <= 0f) && !(r2.height <= 0f))
			{
				Round(r2, ClampRadius(r2, Mathf.Max(0, num2 - num)), innerFill);
			}
		}
	}

	private static int RingPick(Rect r, int effectiveRadius)
	{
		if (effectiveRadius >= 18 && Mathf.Min(r.width, r.height) >= 38f)
		{
			return 18;
		}
		if (effectiveRadius >= 13 && Mathf.Min(r.width, r.height) >= 28f)
		{
			return 13;
		}
		if (effectiveRadius >= 8 && Mathf.Min(r.width, r.height) >= 18f)
		{
			return 8;
		}
		if (Mathf.Min(r.width, r.height) >= 10f)
		{
			return 4;
		}
		return 0;
	}

	private static Texture2D RingTexFor(int pick, int bw)
	{
		if ((object)(object)_ringSm == (object)null)
		{
			_ringSm = RingTex(8, 1);
		}
		if ((object)(object)_ringLg == (object)null)
		{
			_ringLg = RingTex(18, 1);
		}
		return pick switch
		{
			18 => _ringLg, 
			13 => _ringMd, 
			8 => _ringSm, 
			_ => _ringXs, 
		};
	}

	private static GUIStyle RingStyle(Rect r, int effectiveRadius, int bw)
	{
		int num = RingPick(r, effectiveRadius);
		if (num <= 0)
		{
			return null;
		}
		Texture2D val = RingTexFor(num, bw);
		if ((object)val == (object)null)
		{
			return null;
		}
		return RoundStyle(val, num, bw);
	}

	public static void RoundRing(Rect r, int radius, Color color, float w)
	{
		if (!(r.width <= 0f) && !(r.height <= 0f) && Paint && !(color.a <= 0f))
		{
			int num = ClampRadius(r, radius);
			int num2 = Mathf.Max(1, Mathf.RoundToInt(w));
			if (num2 > num)
			{
				num2 = num;
			}
			GUIStyle val = ((num <= 0) ? null : RingStyle(r, num, num2));
			if (val == null)
			{
				Stroke(r, color, Mathf.Max(1f, w));
				return;
			}
			Color color2 = GUI.color;
			GUI.color = color;
			CountGui();
			GUI.Box(r, GUIContent.none, val);
			GUI.color = color2;
		}
	}

	public static void DecorationLayer(Rect r, int radius, Color fill, Color border, float w)
	{
		Fill(r, fill);
		RoundRing(r, radius, border, w);
	}

	public static void HLine(Rect r, float y, Color c)
	{
		Fill(new Rect(r.x, y, r.width, 1f), c);
	}

	public static void HLine(Rect r, Color c)
	{
		Fill(new Rect(r.x, r.y, r.width, Mathf.Max(1f, r.height)), c);
	}

	public static Color Mix(Color over, Color under)
	{
		Color result = Color.Lerp(under, over, Mathf.Clamp01(over.a));
		result.a = 1f;
		return result;
	}

	/// <summary>v2.9.11：三参混色 —— t=0 取 a、t=1 取 b（等价 Color.Lerp(a, b, t) 但保持不透明）。</summary>
	public static Color Mix(Color a, Color b, float t)
	{
		Color result = Color.Lerp(a, b, Mathf.Clamp01(t));
		result.a = 1f;
		return result;
	}

	public static Color Lift(Color c, float k)
	{
		Color result = Color.Lerp(c, Color.white, Mathf.Clamp01(k));
		result.a = c.a;
		return result;
	}

	public static Color Tint(Color target)
	{
		return new Color(target.r / Mathf.Max(0.001f, Text.r), target.g / Mathf.Max(0.001f, Text.g), target.b / Mathf.Max(0.001f, Text.b), target.a);
	}

	public static void RoundBox(Rect r, int radius, Color fill, Color border, float borderW)
	{
		if (r.width <= 0f || r.height <= 0f || !Paint)
		{
			return;
		}
		int num = Mathf.Max(0, Mathf.RoundToInt(borderW));
		if (num <= 0 || border.a <= 0f)
		{
			Round(r, radius, fill);
			return;
		}
		int num2 = ClampRadius(r, radius);
		Round(r, num2, border);
		if (fill.a > 0f)
		{
			Rect r2 = new Rect(r.x + (float)num, r.y + (float)num, r.width - (float)num * 2f, r.height - (float)num * 2f);
			int radius2 = ClampRadius(r2, Mathf.Max(0, num2 - num));
			Round(r2, radius2, fill);
		}
	}

	public static void RoundBorder(Rect r, int radius, Color border, float borderW, Color behind)
	{
		RoundBox(r, radius, behind, border, borderW);
	}

	public static void Disc(Rect r, Color c, Color ring, float ringW)
	{
		if (!(r.width <= 0f) && !(r.height <= 0f) && Paint)
		{
			CountGui();
			Color color = GUI.color;
			if (ringW > 0f && ring.a > 0f)
			{
				GUI.color = ring;
				GUI.DrawTexture(new Rect(r.x - ringW, r.y - ringW, r.width + ringW * 2f, r.height + ringW * 2f), (Texture)_texDot);
			}
			GUI.color = c;
			GUI.DrawTexture(r, (Texture)_texDot);
			GUI.color = color;
		}
	}

	public static bool Pressed(Rect r)
	{
		Event current = Event.current;
		if (current == null)
		{
			return false;
		}
		if ((int)current.type == 1)
		{
			s_press = false;
			return false;
		}
		if ((int)current.type == 0)
		{
			int frameCount = Time.frameCount;
			if (s_pressFrame != frameCount)
			{
				s_pressFrame = frameCount;
				s_press = false;
			}
			if (r.Contains(MousePos()))
			{
				s_press = true;
				s_pressRect = r;
			}
			return s_press && s_pressRect == r;
		}
		return s_press && s_pressRect == r;
	}

	internal static Vector2 MousePos()
	{
		Event current = Event.current;
		if (current == null)
		{
			return new Vector2(-99999f, -99999f);
		}
		return current.mousePosition;
	}

	private static void CountGui()
	{
		if (PerfStats.On)
		{
			PerfStats.Hit();
		}
	}

	public static bool Hover(Rect r)
	{
		Event current = Event.current;
		return current != null && r.Contains(MousePos());
	}

	internal static bool Click(Rect r)
	{
		CountGui();
		return RawButton(r);
	}

	private static bool RawButton(Rect r)
	{
		Event current = Event.current;
		if (current == null)
		{
			return false;
		}
		if ((int)current.type == 0 && current.button == 0 && r.Contains(current.mousePosition))
		{
			current.Use();
			return true;
		}
		return false;
	}

	public static void Label(Rect r, string text, GUIStyle style)
	{
		if (!string.IsNullOrEmpty(text) && Paint)
		{
			CountGui();
			GUI.Label(r, text, style);
		}
	}

	public static void Title(Rect r, string text)
	{
		if (Paint)
		{
			CountGui();
			GUI.Label(r, text, _title);
		}
	}

	public static void Group(Rect r, string text)
	{
		if (Paint)
		{
			CountGui();
			GUI.Label(r, text, _group);
		}
	}

	public static void RowTitle(Rect r, string text)
	{
		if (Paint)
		{
			CountGui();
			GUI.Label(r, text, _rowTitle);
		}
	}

	public static void RowDesc(Rect r, string text)
	{
		if (Paint)
		{
			CountGui();
			GUI.Label(r, text, _rowDesc);
		}
	}

	// v2.9.11：称号按单行定高 —— 标题超宽时用 TrimTo 截断（…），不再换行撑高行块
	public static float MeasureRowTitle(float width, string text)
	{
		return _rowTitle.lineHeight;
	}

	/// <summary>v2.9.11：按 CalcW 实测的单行截断 —— 超宽时二分找最长前缀再补「…」，只削尾巴不缩字号。</summary>
	public static string TrimTo(float width, string text, GUIStyle oneLine)
	{
		Ensure();
		if (text == null || width <= 0f || oneLine == null)
		{
			return text;
		}
		if (CalcW(text, oneLine) <= width)
		{
			return text;
		}
		float num = CalcW("…", oneLine);
		if (num >= width)
		{
			return "…";
		}
		int num2 = 0;
		int num3 = text.Length;
		while (num2 < num3)
		{
			int num4 = (num2 + num3 + 1) / 2;
			if (CalcW(text.Substring(0, num4), oneLine) + num <= width)
			{
				num2 = num4;
			}
			else
			{
				num3 = num4 - 1;
			}
		}
		return text.Substring(0, num2) + "…";
	}

	public static float MeasureRowDesc(float width, string text)
	{
		return MeasureWrapHeight(_rowDescWrap, width, text);
	}

	public static void DrawRowTitleWrap(Rect r, string text)
	{
		if (Paint)
		{
			CountGui();
			GUI.Label(r, TrimTo(r.width, text, _rowTitle), _rowTitle);
		}
	}

	public static void DrawRowDescWrap(Rect r, string text)
	{
		if (Paint)
		{
			CountGui();
			GUI.Label(r, text, _rowDescWrap);
		}
	}

	private static float MeasureWrapHeight(GUIStyle st, float width, string text)
	{
		Ensure();
		if (st == null || string.IsNullOrEmpty(text) || width <= 0f)
		{
			return 0f;
		}
		float num = st.CalcHeight(new GUIContent(text), width);
		return (num > 0f) ? num : ((float)st.fontSize + 4f);
	}

	public static void Value(Rect r, string text)
	{
		if (Paint)
		{
			CountGui();
			GUI.Label(r, text, _value);
		}
	}

	public static void Small(Rect r, string text)
	{
		if (Paint)
		{
			CountGui();
			GUI.Label(r, text, _small);
		}
	}

	public static float CalcW(string text, GUIStyle style)
	{
		if (string.IsNullOrEmpty(text) || style == null)
		{
			return 0f;
		}
		return style.CalcSize(new GUIContent(text)).x;
	}

	public static float MeasureSmall(string text)
	{
		Ensure();
		return CalcW(text, _small);
	}

	/// <summary>v2.9.12：标题字号（_title）实测宽度，供标题栏按真实宽度排副标题，避免固定偏移重叠。</summary>
	public static float MeasureTitle(string text)
	{
		Ensure();
		return CalcW(text, _title);
	}

	public static float CalcValueW(string text)
	{
		Ensure();
		return CalcW(text, _value);
	}

	public static float CalcBtnW(string text)
	{
		Ensure();
		return CalcW(text, _btn);
	}

	public static float SmallWrap(Rect r, string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0f;
		}
		Ensure();
		if (_smallWrap == null)
		{
			return 0f;
		}
		float num = SwCacheLookup(r.width, text);
		if (num < 0f)
		{
			num = SwCacheStore(r.width, text);
		}
		if (Paint)
		{
			CountGui();
			GUI.Label(new Rect(r.x, r.y, r.width, num), text, _smallWrap);
		}
		return num;
	}

	public static float SmallWrapHeight(float width, string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0f;
		}
		Ensure();
		if (_smallWrap == null)
		{
			return 0f;
		}
		float num = SwCacheLookup(width, text);
		if (num < 0f)
		{
			num = SwCacheStore(width, text);
		}
		return num;
	}

	private static float SwCacheLookup(float width, string text)
	{
		for (int i = 0; i < _swCacheText.Length; i++)
		{
			if (_swCacheH[i] > 0f && (object)_swCacheText[i] == text && Mathf.Approximately(_swCacheW[i], width))
			{
				return _swCacheH[i];
			}
		}
		return -1f;
	}

	private static float SwCacheStore(float width, string text)
	{
		float num = _smallWrap.CalcHeight(new GUIContent(text), width);
		if (num <= 0f)
		{
			num = (float)_smallWrap.fontSize + 4f;
		}
		_swCacheText[_swCacheNext] = text;
		_swCacheW[_swCacheNext] = width;
		_swCacheH[_swCacheNext] = num;
		_swCacheNext = (_swCacheNext + 1) % _swCacheText.Length;
		return num;
	}

	public static void DrawCheck(Rect r, bool value, bool hover)
	{
		if (Paint)
		{
			CountGui();
			if (value)
			{
				Round(r, 8, hover ? Lift(Accent, 0.08f) : Accent);
				Color color = GUI.color;
				GUI.color = new Color(0.03f, 0.07f, 0.09f, 1f);
				GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), (Texture)_texCheck);
				GUI.color = color;
			}
			else
			{
				RoundBox(r, 8, hover ? BgRowHover : BgRowOff, hover ? Accent : Line, 1f);
			}
		}
	}

	public static bool Checkbox(Rect r, bool value)
	{
		bool result = Click(r);
		DrawCheck(r, value, Hover(r));
		return result;
	}

	public static void DrawSwitch(Rect r, bool on, bool hover, bool pressed, bool available = true)
	{
		if (!Paint)
		{
			return;
		}
		CountGui();
		int rad = Mathf.Clamp(Mathf.RoundToInt(r.height * 0.5f), 4, 18);   // v2.9.15：圆角按高度取半（原来固定 13，在 18×22 竖立矩形上被夹成 8、把手 16 还溢出到轨道外）
		if (!available)
		{
			RoundBox(r, rad, BgRowOff, Line, 1f);
			for (int i = 0; i < 3; i++)
			{
				Disc(new Rect(r.x + 10f + (float)i * 7f, r.y + r.height * 0.5f - 2f, 4f, 4f), TextFaint, Color.clear, 0f);
			}
		}
		else
		{
			Color fill;
			if (on)
			{
				if (pressed)
				{
					fill = Lift(Accent, 0.18f);
				}
				else
				{
					fill = (hover ? Lift(Accent, 0.08f) : Accent);
				}
			}
			else
			{
				fill = ((hover | pressed) ? BgRowHover : BgTrack);
			}
			RoundBox(r, rad, fill, on ? Lift(Accent, 0.32f) : Line, 1f);
			float num = r.height - Len(6f);
			Rect r2 = default;
			r2 = new Rect((on ? (r.xMax - num - Len(3f)) : (r.x + Len(3f))) + (pressed ? 1f : 0f), r.y + Len(3f) + (pressed ? 1f : 0f), num, num);
			Disc(r2, on ? Color.white : TextDim, Color.clear, 0f);
		}
	}

	public static Rect RowRect(float x, float y, float w)
	{
		return new Rect(x, y, w, 70f);
	}

	public static bool ToggleRow(Rect row, string title, string desc, bool value, bool available, string unavailableTip = "", int icon = -1, string tip = "")
	{
		bool result = available && Click(row);
		bool flag = available && Hover(row);
		if (HubDiag.SwitchTrace && !string.IsNullOrEmpty(title) && ((int)Event.current.type == 0 || (int)Event.current.type == 1))
		{
			Vector2 val = MousePos();
			XinLog.Info("[] =\"" + title + "\" Rect y=" + row.y.ToString("F0") + "~" + row.yMax.ToString("F0") + " =(" + val.x.ToString("F0") + "," + val.y.ToString("F0") + ") =" + (row.Contains(val) ? "" : "") + " hover=" + (flag ? "" : "") + " =" + ((object)Event.current.type).ToString());
		}
		bool flag2 = available && Pressed(row);
		Color fill;
		if (available)
		{
			if (flag2)
			{
				fill = BgRowActive;
			}
			else
			{
				fill = (flag ? BgRowHover : BgRow);
			}
		}
		else
		{
			fill = BgRowOff;
		}
		Color border;
		if (available)
		{
			if (flag2)
			{
				border = Accent;
			}
			else
			{
				border = (flag ? Mix(new Color(Accent.r, Accent.g, Accent.b, 0.55f), BgRowHover) : Color.clear);
			}
		}
		else
		{
			border = Color.clear;
		}
		RoundBox(row, 13, fill, border, 1f);
		float num = (flag2 ? 1f : 0f);
		float num2 = row.x + Len((icon != -1) ? 38f : 14f);
		Rect val2 = default;
		val2 = new Rect(num2, row.y + Len(8f) + num, row.xMax - Len(14f) - Len(44f) - num2 - Len(6f), Len(24f));
		Rect val3 = default;
		val3 = new Rect(num2, row.y + Len(30f) + num, val2.width, Len(22f));
		if (icon != -1)
		{
			SemanticIcon(new Rect(row.x + Len(12f), row.y + (70f - Len(18f)) * 0.5f + num, Len(18f), Len(18f)), icon, !available);
		}
		if (Paint)
		{
			Color color = GUI.color;
			if (!available)
			{
				GUI.color = new Color(1f, 1f, 1f, 0.45f);
			}
			CountGui();
			GUI.Label(val2, title, _rowTitle);
			if (!string.IsNullOrEmpty(desc))
			{
				CountGui();
				GUI.Label(val3, desc, _rowDesc);
			}
			GUI.color = color;
		}
		Rect r = default;
		r = new Rect(row.xMax - Len(14f) - Len(44f), row.y + (70f - Len(22f)) * 0.5f + num, Len(44f), Len(22f));
		if (!available)
		{
			WarnIcon(new Rect(r.x - Len(22f), row.y + (70f - Len(14f)) * 0.5f + num, Len(14f), Len(14f)));
		}
		DrawSwitch(r, value, flag, flag2, available);
		if ((Paint & flag) && !string.IsNullOrEmpty(tip))
		{
			float num3 = CalcW(tip, _barText);
			Rect val4 = default;
			val4 = new Rect(r.x - Len(30f) - num3, row.y + (70f - Len(22f)) * 0.5f + num, num3 + Len(2f), Len(22f));
			CountGui();
			GUI.Label(val4, tip, _barText);
		}
		return result;
	}

	public static void Bar(Rect r, float ratio, string text, Color fill)
	{
		Round(r, 4, BgTrack);
		float num = Mathf.Clamp01(ratio) * (r.width - 2f);
		if (num > 1f)
		{
			Round(new Rect(r.x + 1f, r.y + 1f, Mathf.Max(num, 3f), r.height - 2f), 3, fill);
		}
		if (Paint && !string.IsNullOrEmpty(text))
		{
			CountGui();
			GUI.Label(new Rect(r.x - 4f, r.y - 2f, r.width + 8f, r.height + 4f), text, _barText);
		}
	}

	public static void BarText(Rect r, string text)
	{
		if (!string.IsNullOrEmpty(text) && Paint)
		{
			CountGui();
			GUI.Label(r, text, _barText);
		}
	}

	public static Color GradeHigh(float v, float warn, float ok)
	{
		if (v >= ok)
		{
			return Ok;
		}
		if (v >= warn)
		{
			return Warn;
		}
		return Danger;
	}

	public static string DigitsField(Rect r, string text, string controlName, int maxLen, out bool activated)
	{
		string text2 = ((text == null) ? string.Empty : text);
		GUI.SetNextControlName(controlName);
		Color backgroundColor = GUI.backgroundColor;
		GUI.backgroundColor = BgRow;
		string s = GUI.TextField(r, text2, maxLen, _input);
		GUI.backgroundColor = backgroundColor;
		bool flag = Click(r);
		if (flag)
		{
			GUI.FocusControl(controlName);
		}
		bool flag2 = GUI.GetNameOfFocusedControl() == controlName;
		DecorationLayer(r, 8, BgRow, flag2 ? Accent : Line, flag2 ? 2f : 1.5f);
		activated = flag | flag2;
		return DigitsOnly(s, maxLen);
	}

	public static bool IsEditingField(string controlName)
	{
		return s_edit == controlName;
	}

	public static void ClearEdit()
	{
		s_edit = null;
	}

	public static void FocusField(string controlName)
	{
		s_edit = controlName;
	}

	public static string ConsumeCommit()
	{
		string result = s_commit;
		s_commit = null;
		return result;
	}

	public static string ConsumeCancel()
	{
		string result = s_cancel;
		s_cancel = null;
		return result;
	}

	public static void BeginFieldPass()
	{
		if (s_tabFrame != Time.frameCount)
		{
			s_tabFrame = Time.frameCount;
			s_tabOrder.Clear();
			s_commit = null;
			s_cancel = null;
		}
	}

	public static string EditField(Rect r, string text, string controlName, int maxLen, out bool editing)
	{
		return EditField(r, text, controlName, maxLen, textMode: false, 0, out editing);
	}

	public static string EditField(Rect r, string text, string controlName, int maxLen, bool textMode, int tabGroup, out bool editing, bool enabled = true)
	{
		string text2 = ((text == null) ? string.Empty : text);
		Event current = Event.current;
		if (Time.frameCount != s_tabFrame)
		{
			BeginFieldPass();
		}
		if (!s_tabOrder.Contains(controlName))
		{
			s_tabOrder.Add(controlName);
		}
		bool flag = Click(r);
		if (flag & enabled)
		{
			s_edit = controlName;
		}
		if (enabled && current != null && (int)current.type == 0 && s_edit == controlName && !r.Contains(MousePos()))
		{
			s_edit = null;
		}
		if (!enabled && s_edit == controlName)
		{
			s_edit = null;
		}
		if (enabled && s_edit == controlName && current != null && (int)current.type == 4)
		{
			bool flag2 = true;
			if ((int)current.keyCode == 13 || (int)current.keyCode == 271)
			{
				s_commit = controlName;
				s_edit = null;
			}
			else if ((int)current.keyCode == 27)
			{
				s_cancel = controlName;
				s_edit = null;
			}
			else if ((int)current.keyCode == 9)
			{
				TabNext(controlName, current.shift);
			}
			else if ((int)current.keyCode == 8)
			{
				if (text2.Length > 0)
				{
					text2 = text2.Substring(0, text2.Length - 1);
				}
			}
			else if ((int)current.keyCode == 127)
			{
				text2 = string.Empty;
			}
			else if (!textMode)
			{
				if (current.character >= '0' && current.character <= '9')
				{
					if (text2.Length < maxLen)
					{
						text2 += current.character;
					}
				}
				else
				{
					flag2 = false;
				}
			}
			else
			{
				char character = current.character;
				if (!char.IsControl(character) && character != '\t' && character != '\r' && character != '\n')
				{
					if (text2.Length < maxLen)
					{
						text2 += character;
					}
				}
				else
				{
					flag2 = false;
				}
			}
			if (flag2)
			{
				current.Use();
			}
		}
		editing = s_edit == controlName;
		GUIStyle val = (textMode ? _inputText : _input);
		GUIStyle val2 = (textMode ? _inputTextEdit : _inputEdit);
		Color backgroundColor = GUI.backgroundColor;
		GUI.backgroundColor = (editing ? BgRowEdit : BgRow);
		GUI.Label(r, text2, editing ? val2 : val);
		GUI.backgroundColor = backgroundColor;
		RoundRing(r, 8, editing ? Accent : Line, editing ? 2f : 1f);
		if (editing && current != null && (int)current.type == 7)
		{
			bool flag3 = ((int)(Time.unscaledTime * 2f) & 1) == 0;
			string text3 = Input.compositionString ?? string.Empty;
			GUIStyle val3 = val;
			GUIContent val4 = new GUIContent(text2);
			float num = val3.padding.left;
			float num2 = val3.padding.right;
			float num3 = r.xMin + num;
			float num4 = r.width - num - num2;
			if (num4 < 0f)
			{
				num4 = 0f;
			}
			float num5 = val3.CalcSize(val4).x - num - num2;
			if (num5 < 0f)
			{
				num5 = 0f;
			}
			// v2.9.15：左/中/右三档按 TextAnchor 真值判（原来把 MiddleLeft(3) 和 LowerLeft(6) 当居中，
			//   于是 textMode 的输入框（alignment=MiddleLeft）把光标画在框中间而不是字尾）。
			TextAnchor alignment = val3.alignment;
			float num6;
			if (alignment == TextAnchor.UpperLeft || alignment == TextAnchor.MiddleLeft || alignment == TextAnchor.LowerLeft)
			{
				num6 = num3;
			}
			else if (alignment == TextAnchor.UpperCenter || alignment == TextAnchor.MiddleCenter || alignment == TextAnchor.LowerCenter)
			{
				num6 = num3 + Mathf.Max(0f, num4 - num5) * 0.5f;
			}
			else
			{
				num6 = num3 + Mathf.Max(0f, num4 - num5);
			}
			float num7 = num6 + num5;
			num7 = Mathf.Min(num7, num3 + num4);
			float num8 = val3.CalcHeight(val4, r.width) - (float)val3.padding.top - (float)val3.padding.bottom;
			if (num8 <= 0f)
			{
				num8 = r.height - (float)val3.padding.top - (float)val3.padding.bottom;
			}
			float num9 = Mathf.Max(4f, Mathf.Min(num8, r.height - 2f));
			float num10 = r.yMin + (r.height - num9) * 0.5f;
			if (flag3)
			{
				Fill(new Rect(num7, num10, 2f, num9), Accent);
			}
			if (text3.Length > 0)
			{
				Color textDim = TextDim;
				textDim.a = 0.85f;
				float num11 = num3 + num4 - (num7 + 4f);
				Rect val6 = default;
				val6 = new Rect(num7 + 4f, r.y, Mathf.Max(20f, num11), r.height);
				Color color = GUI.color;
				GUI.color = textDim;
				GUI.Label(val6, text3, val3);
				GUI.color = color;
			}
		}
		return text2;
	}

	private static void TabNext(string from, bool reverse)
	{
		int count = s_tabOrder.Count;
		if (count <= 1)
		{
			return;
		}
		int num = s_tabOrder.IndexOf(from);
		if (num >= 0)
		{
			int num2 = ((!reverse) ? 1 : (-1));
			int num3 = (num + num2) % count;
			if (num3 < 0)
			{
				num3 += count;
			}
			s_edit = s_tabOrder[num3];
		}
	}

	public static string DigitsPad(Rect r, bool enabled)
	{
		string[] array = new string[12]
		{
			"1", "2", "3", "4", "5", "6", "7", "8", "9", "C",
			"0", "D"
		};
		float num = 6f;
		float num2 = (r.width - num * 2f) / 3f;
		float num3 = (r.height - num * 3f) / 4f;
		string result = null;
		Rect val = default;
		for (int i = 0; i < array.Length; i++)
		{
			int num4 = i % 3;
			int num5 = i / 3;
			val = new Rect(r.x + (float)num4 * (num2 + num), r.y + (float)num5 * (num3 + num), num2, num3);
			if (Button(val, array[i], primary: false, enabled))
			{
				result = array[i];
			}
		}
		return result;
	}

	public static string DigitsOnly(string s, int maxLen)
	{
		if (string.IsNullOrEmpty(s) || maxLen <= 0)
		{
			return string.Empty;
		}
		char[] array = new char[maxLen];
		int num = 0;
		for (int i = 0; i < s.Length; i++)
		{
			if (num >= maxLen)
			{
				break;
			}
			char c = s[i];
			if (c >= '0' && c <= '9')
			{
				array[num++] = c;
			}
		}
		return new string(array, 0, num);
	}

	public static long ToMoney(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return 0L;
		}
		if (!long.TryParse(s, out var result))
		{
			return 0L;
		}
		return (result < 0) ? 0 : result;
	}

	public static string PrettyDigits(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return string.Empty;
		}
		return ToMoney(s).ToString("#,0", CultureInfo.InvariantCulture);
	}

	public static bool Button(Rect r, string text, bool primary = false, bool enabled = true, Color32? textColor = null)
	{
		bool result = enabled && Click(r);
		bool flag = enabled && Hover(r);
		bool flag2 = enabled && Pressed(r);
		Color fill;
		Color border;
		if (!enabled)
		{
			fill = BgRowOff;
			border = Color.clear;
		}
		else if (primary)
		{
			if (flag2)
			{
				fill = Lift(Accent, 0.16f);
			}
			else
			{
				fill = (flag ? Lift(Accent, 0.08f) : Accent);
			}
			border = Lift(Accent, 0.34f);
		}
		else if (flag2)
		{
			fill = BgRowActive;
			border = Accent;
		}
		else if (flag)
		{
			fill = BgRowHover;
			border = Line;
		}
		else
		{
			fill = BgRow;
			border = Color.clear;
		}
		RoundBox(r, 8, fill, border, 1f);
		float num = (flag2 ? 1f : 0f);
		if (Paint)
		{
			CountGui();
			Color color = GUI.color;
			if (!enabled)
			{
				GUI.color = Tint(TextFaint);
			}
			else if (textColor.HasValue)
			{
				Color32 value = textColor.Value;
				float num2 = (flag ? 1f : 0.92f);
				GUI.color = new Color((float)(int)value.r / 255f * num2, (float)(int)value.g / 255f * num2, (float)(int)value.b / 255f * num2, 1f);
			}
			else if (primary)
			{
				GUI.color = Tint(new Color(0.055f, 0.082f, 0.106f, 1f));
			}
			GUI.Label(new Rect(r.x, r.y + (r.height - 18f) * 0.5f + num, r.width, 18f), text, _btn);
			GUI.color = color;
		}
		return result;
	}

	public static int Tabs(Rect r, int current, string[] labels, float tabW)
	{
		int result = current;
		Rect r2 = default;
		for (int i = 0; i < labels.Length; i++)
		{
			r2 = new Rect(r.x + (float)i * (tabW + 6f), r.y, tabW, r.height);
			bool flag = i == current;
			bool flag2 = Click(r2);
			bool flag3 = Hover(r2);
			bool flag4 = Pressed(r2);
			if (flag)
			{
				RoundBox(r2, 13, flag4 ? Lift(Accent, 0.18f) : (flag3 ? Lift(Accent, 0.08f) : Accent), Lift(Accent, 0.32f), 1f);
			}
			else
			{
				Color fill = Mix((flag3 | flag4) ? new Color(1f, 1f, 1f, 0.06f) : new Color(1f, 1f, 1f, 0.03f), BgPanel);
				RoundBox(r2, 13, fill, (flag3 | flag4) ? Line : Color.clear, 1f);
			}
			if (Paint)
			{
				GUI.Label(new Rect(r2.x, r2.y + (r2.height - 20f) * 0.5f + (flag4 ? 1f : 0f), r2.width, 20f), labels[i], flag ? _tabOn : _tabOff);
			}
			if (!flag & flag2)
			{
				result = i;
			}
		}
		return result;
	}

	public static int TabsVertical(Rect view, int current, string[] labels, float rowH, float gap, ref Vector2 scroll)
	{
		return TabsVertical(view, current, labels, rowH, gap, ref scroll, null);
	}

	public static int TabsVertical(Rect view, int current, string[] labels, float rowH, float gap, ref Vector2 scroll, string iconKinds, float iconD = 42f)
	{
		bool flag = labels != null && !string.IsNullOrEmpty(iconKinds) && iconKinds.Length == labels.Length;
		int result = current;
		float num = view.width - 20f;
		int num2 = labels?.Length ?? 0;
		float num3 = (float)num2 * rowH + (float)Mathf.Max(0, num2 - 1) * gap + 2f;
		float num4 = Mathf.Max(num3, view.height);
		scroll = GUI.BeginScrollView(view, scroll, new Rect(0f, 0f, num, num4), false, true, GUI.skin.horizontalScrollbar, GUI.skin.verticalScrollbar);
		Rect val = default;
		for (int i = 0; i < num2; i++)
		{
			val = new Rect(0f, (float)i * (rowH + gap), num, rowH);
			bool flag2 = i == current;
			bool flag3 = Click(val);
			bool flag4 = Hover(val);
			bool flag5 = Pressed(val);
			if (!flag)
			{
				if (flag2)
				{
					RoundBox(val, 13, flag5 ? Lift(Accent, 0.18f) : (flag4 ? Lift(Accent, 0.08f) : Accent), Lift(Accent, 0.32f), 1f);
				}
				else
				{
					Color fill = Mix((flag4 | flag5) ? new Color(1f, 1f, 1f, 0.06f) : new Color(1f, 1f, 1f, 0.03f), BgPanel);
					RoundBox(val, 13, fill, (flag4 | flag5) ? Line : Color.clear, 1f);
				}
				if (Paint)
				{
					GUI.Label(new Rect(val.x, val.y + (val.height - 20f) * 0.5f + (flag5 ? 1f : 0f), val.width, 20f), labels[i], flag2 ? _tabOn : _tabOff);
				}
			}
			else
			{
				float num5 = Len(iconD);
				Rect r = new Rect(val.x + (val.width - num5) * 0.5f, val.y + (val.height - num5) * 0.5f + (flag5 ? 1f : 0f), num5, num5);
				Color c;
				if (flag2)
				{
					Disc(r, flag5 ? Lift(Accent, 0.18f) : (flag4 ? Lift(Accent, 0.08f) : Accent), Lift(Accent, 0.32f), 1.5f);
					c = Color.white;
				}
				else
				{
					Disc(r, (flag4 | flag5) ? Lift(BgRow, 0.14f) : BgRowOff, (flag4 | flag5) ? Line : Color.clear, 1f);
					// v2.9.11：未选中图标色向 Text 提亮一档（t=0.65 即 Mix(over=TextDim, under=Text) → Text 占 65%），只用现役令牌不新增颜色
					c = Mix(TextDim, Text, 0.65f);
				}
				if (Paint)
				{
					CountGui();
					float num6 = num5 * 0.56f;
					Hub.Ui.HubIcons.Icon(r: new Rect(r.x + (num5 - num6) * 0.5f, r.y + (num5 - num6) * 0.5f, num6, num6), kind: Hub.Ui.HubIcons.Of(iconKinds[i] - 48), c: c);
				}
			}
			if (!flag2 & flag3)
			{
				result = i;
			}
		}
		GUI.EndScrollView();
		return result;
	}

	public static Vector2 BeginScroll(Rect view, Vector2 scroll, float contentH)
	{
		CountGui();
		return GUI.BeginScrollView(view, scroll, new Rect(0f, 0f, view.width - 16f, contentH), false, true, GUI.skin.horizontalScrollbar, GUI.skin.verticalScrollbar);
	}

	public static void EndScroll()
	{
		CountGui();
		GUI.EndScrollView();
	}

	public static Rect Card(Rect r)
	{
		RoundBox(r, 13, BgCard, Line, 1f);
		if (Paint && r.width > 26f)
		{
			CountGui();
			Fill(new Rect(r.x + 13f, r.y + 1f, r.width - 26f, 1f), Mix(new Color(Accent.r, Accent.g, Accent.b, 0.4f), BgCard));
		}
		return new Rect(r.x + 14f, r.y + 12f, r.width - 28f, r.height - 24f);
	}

	public static float Fade(bool open, float duration, ref float t, float dt)
	{
		float num = (open ? 1f : 0f);
		float num2 = ((duration > 0.001f) ? (dt / duration) : 1f);
		t = Mathf.MoveTowards(t, num, num2);
		return t;
	}

	static HubUi()
	{
	}
}

