using UnityEngine;

namespace UForce.FpvFlight.Visuals
{
	// Stabilised camera gimbal of a camera drone (DJI Mavic: tilt -90° to +35°). The camera stays level in roll and keeps
	// its pitch in world space whatever the body does; its heading follows the body's yaw with a short lag. The pitch moves
	// at a rate from the pilot's input (a wheel, or a 3-position switch: up, hold, down). Put it on the camera; its parent
	// must move with the drone body.
	[DisallowMultipleComponent]
	public sealed class FpvGimbal : MonoBehaviour
	{
		[Tooltip("Lowest pitch, degrees (straight down: -90).")]
		[SerializeField, Range(-90f, 0f)] private float _minPitch = -90f;
		[Tooltip("Highest pitch, degrees above the horizon.")]
		[SerializeField, Range(0f, 60f)] private float _maxPitch = 35f;
		[Tooltip("Pitch rate at full input, deg/s.")]
		[SerializeField, Min(1f)] private float _pitchSpeed = 45f;
		[SerializeField, Range(-90f, 60f)] private float _startPitch;
		[Tooltip("Time constant of the heading following the body's yaw, s. 0: rigid.")]
		[SerializeField, Min(0f)] private float _yawFollowTime = 0.2f;
		[Tooltip("Optional motor sound, looped while the pitch moves.")]
		[SerializeField] private AudioSource _motorAudio;

		private float _pitch;
		private float _pitchInput;
		private float _yaw;
		private bool _hasYaw;

		// Degrees above the horizon; negative looks down.
		public float Pitch => _pitch;
		public float MinPitch => _minPitch;
		public float MaxPitch => _maxPitch;
		public bool IsMoving => !Mathf.Approximately(_pitchInput, 0f) && _pitch > _minPitch && _pitch < _maxPitch;

		private void Awake()
		{
			_pitch = Mathf.Clamp(_startPitch, _minPitch, _maxPitch);
			if (_motorAudio)
			{
				_motorAudio.playOnAwake = false;
				_motorAudio.loop = true;
			}
		}

		private void OnEnable()
		{
			_hasYaw = false;
		}

		// -1..1: up positive. Held until changed.
		public void SetPitchInput(float input)
		{
			_pitchInput = Mathf.Clamp(input, -1f, 1f);
		}

		public void SetPitch(float pitch)
		{
			_pitch = Mathf.Clamp(pitch, _minPitch, _maxPitch);
		}

		public void Recenter()
		{
			_pitch = Mathf.Clamp(0f, _minPitch, _maxPitch);
			_hasYaw = false;
		}

		private void LateUpdate()
		{
			float deltaTime = Time.deltaTime;
			_pitch = Mathf.Clamp(_pitch + _pitchInput * _pitchSpeed * deltaTime, _minPitch, _maxPitch);
			UpdateMotorAudio();

			Transform parent = transform.parent;
			Vector3 forward = parent != null ? parent.forward : Vector3.forward;
			Vector3 heading = Vector3.ProjectOnPlane(forward, Vector3.up);
			if (heading.sqrMagnitude < 1e-4f && parent != null)
			{
				heading = Vector3.ProjectOnPlane(parent.up, Vector3.up) * -Mathf.Sign(forward.y);
			}

			float bodyYaw = heading.sqrMagnitude > 1e-6f ? Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg : _yaw;
			if (!_hasYaw || _yawFollowTime <= 0f)
			{
				_yaw = bodyYaw;
				_hasYaw = true;
			}
			else
			{
				float blend = 1f - Mathf.Exp(-deltaTime / _yawFollowTime);
				_yaw += Mathf.DeltaAngle(_yaw, bodyYaw) * blend;
			}

			transform.rotation = Quaternion.Euler(-_pitch, _yaw, 0f);
		}

		private void UpdateMotorAudio()
		{
			if (!_motorAudio)
			{
				return;
			}

			if (IsMoving && !_motorAudio.isPlaying)
			{
				_motorAudio.Play();
			}
			else if (!IsMoving && _motorAudio.isPlaying)
			{
				_motorAudio.Stop();
			}
		}
	}
}
