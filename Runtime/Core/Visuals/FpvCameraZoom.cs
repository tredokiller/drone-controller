using UnityEngine;

namespace UForce.FpvFlight.Visuals
{
	// Zoom of a camera drone's camera in fixed steps (DJI Mavic 3T: 1x wide up to 56x hybrid). Narrows the camera's field
	// of view from the wide angle, with a short ease between steps.
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Camera))]
	public sealed class FpvCameraZoom : MonoBehaviour
	{
		[Tooltip("Field of view at 1x, degrees (Mavic 3T wide camera: 84).")]
		[SerializeField, Range(20f, 150f)] private float _wideFieldOfView = 84f;
		[SerializeField] private float[] _steps = { 1f, 2f, 4f, 8f, 16f, 28f, 56f };
		[Tooltip("Seconds to move between two steps.")]
		[SerializeField, Min(0f)] private float _transitionTime = 0.25f;

		private Camera _camera;
		private int _stepIndex;
		private float _zoom = 1f;

		public float Zoom => _zoom;
		public float TargetZoom => StepCount > 0 ? _steps[_stepIndex] : 1f;
		public int StepIndex => _stepIndex;
		public int StepCount => _steps != null ? _steps.Length : 0;
		public float WideFieldOfView => _wideFieldOfView;

		private void Awake()
		{
			_camera = GetComponent<Camera>();
			_zoom = TargetZoom;
			Apply();
		}

		public void ZoomIn() => SetStep(_stepIndex + 1);

		public void ZoomOut() => SetStep(_stepIndex - 1);

		// Steps in and wraps back to the widest after the last step.
		public void Cycle() => SetStep(_stepIndex + 1 >= StepCount ? 0 : _stepIndex + 1);

		public void SetStep(int index, bool isInstant = false)
		{
			if (StepCount == 0)
			{
				return;
			}

			_stepIndex = Mathf.Clamp(index, 0, StepCount - 1);
			if (isInstant)
			{
				_zoom = TargetZoom;
				Apply();
			}
		}

		public void SetWideFieldOfView(float fieldOfView)
		{
			_wideFieldOfView = Mathf.Clamp(fieldOfView, 20f, 150f);
			Apply();
		}

		// Field of view of a zoom factor from the wide angle: the image scales with the tangent of half the angle.
		public static float FieldOfViewAt(float wideFieldOfView, float zoom) =>
			2f * Mathf.Atan(Mathf.Tan(wideFieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1f, zoom)) * Mathf.Rad2Deg;

		private void LateUpdate()
		{
			float target = TargetZoom;
			if (Mathf.Approximately(_zoom, target))
			{
				return;
			}

			// Eases in log space, so 28x → 56x takes as long as 1x → 2x.
			float speed = _transitionTime <= 0f ? float.PositiveInfinity : Mathf.Log(2f) / _transitionTime;
			float current = Mathf.Log(_zoom);
			float goal = Mathf.Log(target);
			_zoom = Mathf.Exp(Mathf.MoveTowards(current, goal, speed * Time.deltaTime));
			Apply();
		}

		private void Apply()
		{
			if (_camera != null)
			{
				_camera.fieldOfView = FieldOfViewAt(_wideFieldOfView, _zoom);
			}
		}
	}
}
