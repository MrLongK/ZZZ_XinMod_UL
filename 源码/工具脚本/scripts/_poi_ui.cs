using System;
using UnityEngine;

namespace POIInfoDisplay;

public class POIInfoDisplayComponent : MonoBehaviour
{
	private string _currentPOIName = "";

	private byte _currentPOITier = 0;

	private bool _inPOI = false;

	private string _currentPOIDistance = "";

	private string _targetPOIName = "";

	private byte _targetPOITier = 0;

	private bool _hasTarget = false;

	private float _updateTimer = 0f;

	private const float UpdateInterval = 0.15f;

	private GUIStyle _labelStyle;

	private GUIStyle _titleStyle;

	private GUIStyle _tierStyle;

	private GUIStyle _skullStyle;

	private GUIStyle _centerLabelStyle;

	private bool _stylesInitialized = false;

	private void Update()
	{
		if (POIInfoDisplayPlugin.Enabled)
		{
			_updateTimer += Time.deltaTime;
			if (!(_updateTimer < 0.15f))
			{
				_updateTimer = 0f;
				UpdateCurrentPOI();
				UpdateTargetPOI();
			}
		}
	}

	private static World GetWorld()
	{
		if ((Object)(object)GameManager.Instance == (Object)null)
		{
			return null;
		}
		return GameManager.Instance.World;
	}

	private static EntityPlayer GetPlayer()
	{
		World world = GetWorld();
		if (world == null)
		{
			return null;
		}
		return (EntityPlayer)(object)((WorldBase)world).GetPrimaryPlayer();
	}

	private void UpdateCurrentPOI()
	{
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_0096: Unknown result type (might be due to invalid IL or missing references)
		//IL_009b: Unknown result type (might be due to invalid IL or missing references)
		//IL_019e: Unknown result type (might be due to invalid IL or missing references)
		//IL_01af: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f8: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			World world = GetWorld();
			EntityPlayer player = GetPlayer();
			if ((Object)(object)player == (Object)null || world == null)
			{
				_inPOI = false;
				return;
			}
			Vector3 position = ((Entity)player).position;
			PrefabInstance pOIAtPosition = world.GetPOIAtPosition(position, false);
			if (pOIAtPosition != null)
			{
				_inPOI = true;
				_currentPOIDistance = "(在建筑内)";
				SetPOIInfo(pOIAtPosition, ref _currentPOIName, ref _currentPOITier);
				return;
			}
			if ((Object)(object)Camera.main != (Object)null)
			{
				Vector3 forward = ((Component)Camera.main).transform.forward;
				forward.y = 0f;
				((Vector3)(ref forward)).Normalize();
				float[] array = new float[6] { 3f, 5f, 8f, 12f, 15f, 20f };
				float[] array2 = array;
				for (int i = 0; i < array2.Length; i++)
				{
					float num = array2[i];
					Vector3 val = position + forward * num;
					val.y = position.y;
					PrefabInstance pOIAtPosition2 = world.GetPOIAtPosition(val, false);
					if (pOIAtPosition2 != null)
					{
						_inPOI = true;
						_currentPOIDistance = "(前方 " + num.ToString("0") + "m)";
						SetPOIInfo(pOIAtPosition2, ref _currentPOIName, ref _currentPOITier);
						return;
					}
				}
			}
			float[] array3 = new float[8] { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };
			float num2 = 10f;
			float[] array4 = array3;
			Vector3 val2 = default(Vector3);
			foreach (float num3 in array4)
			{
				float num4 = num3 * ((float)Math.PI / 180f);
				((Vector3)(ref val2))..ctor(position.x + Mathf.Cos(num4) * num2, position.y, position.z + Mathf.Sin(num4) * num2);
				PrefabInstance pOIAtPosition3 = world.GetPOIAtPosition(val2, false);
				if (pOIAtPosition3 != null)
				{
					_inPOI = true;
					_currentPOIDistance = "(附近 " + num2.ToString("0") + "m)";
					SetPOIInfo(pOIAtPosition3, ref _currentPOIName, ref _currentPOITier);
					return;
				}
			}
			_inPOI = false;
		}
		catch (Exception ex)
		{
			_inPOI = false;
			if (POIInfoDisplayPlugin.Log != null)
			{
				POIInfoDisplayPlugin.Log.LogWarning((object)("UpdateCurrentPOI error: " + ex.Message));
			}
		}
	}

	private void SetPOIInfo(PrefabInstance pi, ref string name, ref byte tier)
	{
		name = pi.name;
		if (name == null)
		{
			name = "Unknown";
		}
		if (pi.prefab == null)
		{
			return;
		}
		tier = pi.prefab.DifficultyTier;
		try
		{
			string text = Localization.Get(name, true);
			if (!string.IsNullOrEmpty(text) && text != name)
			{
				name = text;
				return;
			}
			string localizedName = pi.prefab.LocalizedName;
			if (!string.IsNullOrEmpty(localizedName) && localizedName != name)
			{
				name = localizedName;
			}
		}
		catch
		{
		}
	}

	private void UpdateTargetPOI()
	{
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f8: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			World world = GetWorld();
			EntityPlayer player = GetPlayer();
			if ((Object)(object)player == (Object)null || world == null || (Object)(object)Camera.main == (Object)null)
			{
				_hasTarget = false;
				return;
			}
			Camera main = Camera.main;
			Ray val = default(Ray);
			((Ray)(ref val))..ctor(((Component)main).transform.position, ((Component)main).transform.forward);
			RaycastHit val2 = default(RaycastHit);
			if (Physics.Raycast(val, ref val2, 100f))
			{
				PrefabInstance pOIAtPosition = world.GetPOIAtPosition(((RaycastHit)(ref val2)).point, false);
				if (pOIAtPosition != null)
				{
					_hasTarget = true;
					SetPOIInfo(pOIAtPosition, ref _targetPOIName, ref _targetPOITier);
					return;
				}
				float[] array = new float[4] { 0f, 2f, 5f, 8f };
				float[] array2 = array;
				foreach (float num in array2)
				{
					Vector3 val3 = ((RaycastHit)(ref val2)).point + ((Component)main).transform.forward * num;
					PrefabInstance pOIAtPosition2 = world.GetPOIAtPosition(val3, false);
					if (pOIAtPosition2 != null)
					{
						_hasTarget = true;
						SetPOIInfo(pOIAtPosition2, ref _targetPOIName, ref _targetPOITier);
						return;
					}
				}
				_hasTarget = false;
			}
			else
			{
				_hasTarget = false;
			}
		}
		catch (Exception ex)
		{
			_hasTarget = false;
			if (POIInfoDisplayPlugin.Log != null)
			{
				POIInfoDisplayPlugin.Log.LogWarning((object)("UpdateTargetPOI error: " + ex.Message));
			}
		}
	}

	private void InitStyles()
	{
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Expected O, but got Unknown
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Expected O, but got Unknown
		//IL_00a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cd: Expected O, but got Unknown
		//IL_0100: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Expected O, but got Unknown
		//IL_013f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0162: Unknown result type (might be due to invalid IL or missing references)
		//IL_016c: Expected O, but got Unknown
		//IL_0194: Unknown result type (might be due to invalid IL or missing references)
		if (!_stylesInitialized)
		{
			_labelStyle = new GUIStyle(GUI.skin.label);
			_labelStyle.fontSize = 13;
			_labelStyle.normal.textColor = Color.white;
			_labelStyle.alignment = (TextAnchor)4;
			_titleStyle = new GUIStyle(GUI.skin.label);
			_titleStyle.fontSize = 14;
			_titleStyle.fontStyle = (FontStyle)1;
			_titleStyle.normal.textColor = new Color(1f, 0.9f, 0.5f);
			_titleStyle.alignment = (TextAnchor)4;
			_tierStyle = new GUIStyle(GUI.skin.label);
			_tierStyle.fontSize = 13;
			_tierStyle.fontStyle = (FontStyle)1;
			_tierStyle.alignment = (TextAnchor)4;
			_skullStyle = new GUIStyle(GUI.skin.label);
			_skullStyle.fontSize = 18;
			_skullStyle.fontStyle = (FontStyle)1;
			_skullStyle.normal.textColor = new Color(1f, 0.2f, 0.2f);
			_skullStyle.alignment = (TextAnchor)4;
			_centerLabelStyle = new GUIStyle(GUI.skin.label);
			_centerLabelStyle.fontSize = 11;
			_centerLabelStyle.normal.textColor = new Color(0.75f, 0.75f, 0.75f);
			_centerLabelStyle.alignment = (TextAnchor)4;
			_stylesInitialized = true;
		}
	}

	private Color GetTierColor(byte tier)
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0081: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_00af: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
		return (Color)(tier switch
		{
			0 => new Color(0.6f, 0.6f, 0.6f), 
			1 => new Color(0.4f, 1f, 0.4f), 
			2 => new Color(0.4f, 0.8f, 1f), 
			3 => new Color(1f, 0.85f, 0.3f), 
			4 => new Color(1f, 0.5f, 0.3f), 
			5 => new Color(1f, 0.3f, 0.3f), 
			_ => Color.white, 
		});
	}

	private string GetTierText(byte tier)
	{
		return tier switch
		{
			0 => "Tier 0", 
			1 => "Tier 1", 
			2 => "Tier 2", 
			3 => "Tier 3", 
			4 => "Tier 4", 
			5 => "Tier 5", 
			_ => "Tier " + tier, 
		};
	}

	private string GetSkulls(byte tier)
	{
		string text = "";
		int num = tier;
		if (num > 5)
		{
			num = 5;
		}
		if (num == 0)
		{
			num = 1;
		}
		for (int i = 0; i < num; i++)
		{
			text += "☠ ";
		}
		return text.Trim();
	}

	private void OnGUI()
	{
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_0116: Unknown result type (might be due to invalid IL or missing references)
		if (POIInfoDisplayPlugin.Enabled)
		{
			InitStyles();
			if (_inPOI)
			{
				float num = 260f;
				float num2 = (float)Screen.width / 2f - num / 2f;
				float num3 = 130f;
				GUI.Label(new Rect(num2, num3, num, 22f), _currentPOIName, _titleStyle);
				GUI.Label(new Rect(num2, num3 + 22f, num, 22f), GetSkulls(_currentPOITier), _skullStyle);
			}
			if (_hasTarget && !_inPOI)
			{
				float num4 = 240f;
				float num5 = (float)Screen.width / 2f - num4 / 2f;
				float num6 = (float)Screen.height / 2f + 45f;
				GUI.Label(new Rect(num5, num6, num4, 20f), _targetPOIName, _titleStyle);
				GUI.Label(new Rect(num5, num6 + 20f, num4, 20f), GetSkulls(_targetPOITier), _skullStyle);
			}
		}
	}
}
You are not using the latest version of the tool, please update.
Latest version is '11.1.0.9782' (yours is '9.1.0.7988')
