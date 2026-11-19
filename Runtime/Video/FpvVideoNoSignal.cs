using UnityEngine;

namespace UForce.FpvFlight.Video
{
	// What FPV goggles show without a signal: full static, as Interceptor Drones' video at total loss. Call Render every frame
	// into a video output (web page, second monitor) while no drone camera renders into it.
	public static class FpvVideoNoSignal
	{
		private const string SHADER_RESOURCE = "UForce/FpvFlight/FpvNoSignal";

		private static readonly int r_intensityId = Shader.PropertyToID("_Intensity");
		private static readonly int r_osdTextureId = Shader.PropertyToID("_OsdTex");
		private static readonly int r_osdOnId = Shader.PropertyToID("_OsdOn");

		private static Material s_material;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			s_material = null;
		}

		// intensity 0..1: 1 full static, lower values darker. osd (premultiplied alpha, for example the last picture of
		// FpvOsdCamera.Texture) is drawn clean over the static, as goggles keep their own OSD without a picture; null: none.
		public static void Render(RenderTexture target, float intensity = 1f, Texture osd = null)
		{
			if (target == null)
			{
				return;
			}

			if (s_material == null)
			{
				var shader = Resources.Load<Shader>(SHADER_RESOURCE);
				if (shader == null)
				{
					Debug.LogError($"[{nameof(FpvVideoNoSignal)}] Shader Resources/{SHADER_RESOURCE} is missing.");
					return;
				}

				s_material = new Material(shader)
				{
					name = "FPV No Signal",
					hideFlags = HideFlags.DontSave
				};
			}

			s_material.SetFloat(r_intensityId, Mathf.Clamp01(intensity));
			s_material.SetFloat(r_osdOnId, osd != null ? 1f : 0f);
			s_material.SetTexture(r_osdTextureId, osd);
			Graphics.Blit(null, target, s_material);
		}
	}
}
