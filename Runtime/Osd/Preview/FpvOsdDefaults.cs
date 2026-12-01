using UnityEngine;

namespace UForce.FpvFlight.Osd
{
	// The package's OSD prefabs and the picture an OSD preview is drawn over, reachable at runtime without references
	// (Resources/UForce/FpvFlight/FpvOsdDefaults). Rebuilt by Tools/UForce/FPV Flight/Build OSD Prefab.
	[CreateAssetMenu(menuName = "UForce/FPV Flight/OSD Defaults", fileName = "FpvOsdDefaults")]
	public sealed class FpvOsdDefaults : ScriptableObject
	{
		public const string RESOURCE_PATH = "UForce/FpvFlight/FpvOsdDefaults";

		[SerializeField] private Canvas _osdPrefab;
		[Tooltip("The camera-drone OSD (DJI style).")]
		[SerializeField] private Canvas _cameraDroneOsdPrefab;
		[Tooltip("An FPV camera frame without OSD.")]
		[SerializeField] private Texture2D _previewBackground;

		public Canvas OsdPrefab => _osdPrefab;
		public Canvas CameraDroneOsdPrefab => _cameraDroneOsdPrefab;
		public Texture2D PreviewBackground => _previewBackground;

		public static FpvOsdDefaults Load() => Resources.Load<FpvOsdDefaults>(RESOURCE_PATH);

		public void Configure(Canvas osdPrefab, Texture2D previewBackground)
		{
			_osdPrefab = osdPrefab;
			_previewBackground = previewBackground;
		}

		public void SetCameraDroneOsdPrefab(Canvas cameraDroneOsdPrefab)
		{
			_cameraDroneOsdPrefab = cameraDroneOsdPrefab;
		}
	}
}
