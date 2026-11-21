using UnityEngine;
using UnityEngine.UI;

namespace UForce.FpvFlight.Osd
{
	// CanvasScaler's Scale With Screen Size measures the display, not the texture a camera canvas renders into, so an OSD
	// drawn into a texture smaller than the screen (a second monitor, a picture-in-picture window) came out enlarged and
	// showed little more than its reticle. The OSD canvas is scaled from its texture instead, with the scaler's own
	// reference resolution and match, so it looks the same in a texture of any size.
	internal static class FpvOsdCanvasScaling
	{
		private const float LOG_BASE = 2f;

		// The canvas's scaler, switched to a constant scale that Fit sets; null when it has none that scales with the screen.
		public static CanvasScaler TakeOver(Canvas canvas)
		{
			if (canvas == null || !canvas.TryGetComponent(out CanvasScaler scaler) || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
			{
				return null;
			}

			scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
			return scaler;
		}

		// The scale CanvasScaler would give a screen of the texture's size.
		public static void Fit(CanvasScaler scaler, int width, int height)
		{
			if (scaler == null)
			{
				return;
			}

			Vector2 reference = scaler.referenceResolution;
			float widthScale = Mathf.Max(1, width) / Mathf.Max(1f, reference.x);
			float heightScale = Mathf.Max(1, height) / Mathf.Max(1f, reference.y);
			scaler.scaleFactor = scaler.screenMatchMode switch
			{
				CanvasScaler.ScreenMatchMode.Expand => Mathf.Min(widthScale, heightScale),
				CanvasScaler.ScreenMatchMode.Shrink => Mathf.Max(widthScale, heightScale),
				_ => Mathf.Pow(LOG_BASE, Mathf.Lerp(Mathf.Log(widthScale, LOG_BASE), Mathf.Log(heightScale, LOG_BASE), scaler.matchWidthOrHeight))
			};
		}
	}
}
