using System;
using System.Collections.Generic;
using UnityEngine;

namespace UForce.FpvFlight.Osd
{
	// Stores the OSD settings as JSON in PlayerPrefs. FpvOsdView uses Default unless it is given another store, so a
	// layout saved through Default reaches every OSD that is already shown.
	public sealed class PlayerPrefsFpvOsdSettingsStore : IFpvOsdSettingsStore
	{
		public const string DEFAULT_KEY = "UForce.FpvFlight.OsdSettings";
		public const string CAMERA_DRONE_KEY = "UForce.FpvFlight.OsdSettings.CameraDrone";

		private static readonly Dictionary<string, PlayerPrefsFpvOsdSettingsStore> s_shared = new();

		private readonly string r_key;

		public static PlayerPrefsFpvOsdSettingsStore Default { get; } = ForKey(DEFAULT_KEY);

		// The camera-drone OSD's own settings, apart from the FPV OSD's.
		public static PlayerPrefsFpvOsdSettingsStore CameraDrone => ForKey(CAMERA_DRONE_KEY);

		// One shared store per key, so a layout saved through it reaches every OSD that follows the same key.
		public static PlayerPrefsFpvOsdSettingsStore ForKey(string key)
		{
			string resolved = string.IsNullOrEmpty(key) ? DEFAULT_KEY : key;
			if (!s_shared.TryGetValue(resolved, out PlayerPrefsFpvOsdSettingsStore store))
			{
				store = new PlayerPrefsFpvOsdSettingsStore(resolved);
				s_shared.Add(resolved, store);
			}

			return store;
		}

		public event Action<FpvOsdSettings> Changed;

		public PlayerPrefsFpvOsdSettingsStore(string key = DEFAULT_KEY)
		{
			r_key = string.IsNullOrEmpty(key) ? DEFAULT_KEY : key;
		}

		public FpvOsdSettings Load()
		{
			return FpvOsdSettings.TryFromJson(PlayerPrefs.GetString(r_key, string.Empty), out FpvOsdSettings settings)
				? settings
				: new FpvOsdSettings();
		}

		public void Save(FpvOsdSettings settings)
		{
			if (settings == null)
			{
				return;
			}

			PlayerPrefs.SetString(r_key, settings.ToJson());
			PlayerPrefs.Save();
			Changed?.Invoke(settings.Clone());
		}
	}
}
