using System;
using UnityEngine;

namespace UForce.FpvFlight.Assisted
{
	// Limits of one speed mode (Cine, Normal or Sport).
	[Serializable]
	public sealed class AssistedFlightTier
	{
		[Tooltip("Horizontal speed at full stick, m/s.")]
		[SerializeField, Min(0.5f)] private float _maxHorizontalSpeed = 15f;
		[Tooltip("Climb rate at full throttle, m/s.")]
		[SerializeField, Min(0.1f)] private float _maxClimbSpeed = 6f;
		[Tooltip("Descent rate at zero throttle, m/s.")]
		[SerializeField, Min(0.1f)] private float _maxDescentSpeed = 6f;
		[Tooltip("Largest tilt the mode allows, degrees.")]
		[SerializeField, Range(5f, 60f)] private float _tiltLimit = 30f;
		[Tooltip("Yaw rate at full stick, deg/s.")]
		[SerializeField, Min(1f)] private float _maxYawRate = 90f;

		public AssistedFlightTier()
		{
		}

		public AssistedFlightTier(float maxHorizontalSpeed, float maxClimbSpeed, float maxDescentSpeed, float tiltLimit, float maxYawRate)
		{
			_maxHorizontalSpeed = Mathf.Max(0.5f, maxHorizontalSpeed);
			_maxClimbSpeed = Mathf.Max(0.1f, maxClimbSpeed);
			_maxDescentSpeed = Mathf.Max(0.1f, maxDescentSpeed);
			_tiltLimit = Mathf.Clamp(tiltLimit, 5f, 60f);
			_maxYawRate = Mathf.Max(1f, maxYawRate);
		}

		public float MaxHorizontalSpeed => _maxHorizontalSpeed;
		public float MaxClimbSpeed => _maxClimbSpeed;
		public float MaxDescentSpeed => _maxDescentSpeed;
		public float TiltLimit => _tiltLimit;
		public float MaxYawRate => _maxYawRate;
	}
}
