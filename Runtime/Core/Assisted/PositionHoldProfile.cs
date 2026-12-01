using UForce.FpvFlight.Rc;
using UnityEngine;

namespace UForce.FpvFlight.Assisted
{
	// Camera-drone flight (DJI Mavic class): speed modes, position and altitude hold, landing, return to home and battery
	// failsafes. A drone with this profile always flies assisted; the classic modes of the mode switch map to speed modes.
	[CreateAssetMenu(menuName = "UForce/FPV Flight/Position Hold Profile", fileName = "PositionHoldProfile")]
	public sealed class PositionHoldProfile : ScriptableObject
	{
		[Header("Speed modes")]
		[SerializeField] private AssistedFlightTier _cine = new(5f, 3f, 3f, 15f, 45f);
		[SerializeField] private AssistedFlightTier _normal = new(15f, 6f, 6f, 30f, 90f);
		[SerializeField] private AssistedFlightTier _sport = new(21f, 8f, 6f, 35f, 200f);
		[Tooltip("ATTI: tilt at full stick, degrees. Climb, descent and yaw follow Normal.")]
		[SerializeField, Range(5f, 60f)] private float _attitudeTiltLimit = 30f;

		[Header("Mode switch")]
		[Tooltip("Speed mode used when the radio sends the classic angle mode (mode switch at rest).")]
		[SerializeField] private FlightMode _modeForAngle = FlightMode.PositionCine;
		[SerializeField] private FlightMode _modeForHorizon = FlightMode.PositionNormal;
		[SerializeField] private FlightMode _modeForAcro = FlightMode.PositionSport;

		[Header("Sticks")]
		[Tooltip("Throttle stick position that holds the altitude.")]
		[SerializeField, Range(0.2f, 0.8f)] private float _throttleCenter = 0.5f;
		[Tooltip("Half-width of the throttle band around the centre that holds the altitude.")]
		[SerializeField, Range(0.01f, 0.3f)] private float _throttleDeadband = 0.1f;
		[Tooltip("Roll and pitch deflection below which the sticks count as released.")]
		[SerializeField, Range(0.01f, 0.3f)] private float _stickDeadband = 0.05f;

		[Header("Position loop")]
		[Tooltip("Speed towards the held point per metre of error, 1/s.")]
		[SerializeField, Min(0.05f)] private float _positionGain = 1f;
		[Tooltip("Acceleration per m/s of speed error, 1/s.")]
		[SerializeField, Min(0.1f)] private float _velocityGain = 2f;
		[Tooltip("Integral time of the speed loop that cancels wind and drag, s. 0 disables it.")]
		[SerializeField, Min(0f)] private float _velocityIntegralTime = 1.5f;
		[SerializeField, Min(0f)] private float _velocityIntegralLimit = 4f;
		[Tooltip("The position is captured once the drone has slowed below this speed after the sticks are released, m/s.")]
		[SerializeField, Min(0.05f)] private float _holdCaptureSpeed = 0.5f;
		[Tooltip("How fast the body turns towards the commanded tilt, 1/s (as the angle mode strength).")]
		[SerializeField, Min(0.5f)] private float _tiltStrength = 6f;

		[Header("Altitude loop")]
		[SerializeField, Min(0.05f)] private float _altitudeGain = 1f;
		[SerializeField, Min(0.1f)] private float _verticalSpeedGain = 3f;
		[SerializeField, Min(0f)] private float _verticalIntegralTime = 1f;
		[SerializeField, Min(0f)] private float _verticalIntegralLimit = 4f;

		[Header("Landing")]
		[Tooltip("Descent rate of an automatic landing near the ground, m/s.")]
		[SerializeField, Min(0.2f)] private float _landingSpeed = 1.5f;
		[Tooltip("Descent rate of an automatic landing high above the home point, m/s.")]
		[SerializeField, Min(0.2f)] private float _fastDescentSpeed = 4f;
		[Tooltip("Height above the home point below which an automatic landing slows to the landing speed, m.")]
		[SerializeField, Min(1f)] private float _fastDescentHeight = 15f;
		[Tooltip("Reach of the downward sensors that slow the descent near the ground, m. 0 turns them off.")]
		[SerializeField, Min(0f)] private float _groundSensingRange = 30f;
		[Tooltip("Near the ground the descent is limited to this many m/s per metre of height, but never below the landing speed.")]
		[SerializeField, Min(0.1f)] private float _groundSlowdownGain = 0.8f;
		[Tooltip("Time pushed down on the ground before the touchdown counts, s.")]
		[SerializeField, Min(0.1f)] private float _touchdownTime = 1f;
		[Tooltip("The motors stop after a touchdown, as on a DJI drone; the arm switch must then be cycled.")]
		[SerializeField] private bool _isDisarmedOnTouchdown = true;

		[Header("Return to home")]
		[Tooltip("Height above the home point the drone climbs to before flying home, m.")]
		[SerializeField, Min(5f)] private float _returnAltitude = 100f;
		[SerializeField, Min(1f)] private float _returnSpeed = 15f;
		[SerializeField, Min(0.5f)] private float _returnClimbSpeed = 6f;
		[Tooltip("Closer than this to the home point, a return lands straight away, m.")]
		[SerializeField, Min(0f)] private float _landImmediatelyRadius = 5f;
		[Tooltip("Above the home point within this distance, the descent starts, m.")]
		[SerializeField, Min(0.5f)] private float _arrivalRadius = 2f;
		[Tooltip("Without GNSS a failsafe cannot return: the drone hovers drifting for this long, then lands, s.")]
		[SerializeField, Min(0f)] private float _noGnssLandDelay = 20f;

		[Header("Battery")]
		[Tooltip("Charge at which the drone returns home once (the pilot may cancel).")]
		[SerializeField, Range(0f, 1f)] private float _lowBatteryReturnCharge = 0.2f;
		[Tooltip("Charge at which the drone lands where it is; the pilot may only steer it.")]
		[SerializeField, Range(0f, 1f)] private float _criticalBatteryLandCharge = 0.1f;

		public float AttitudeTiltLimit => _attitudeTiltLimit;
		public float ThrottleCenter => _throttleCenter;
		public float ThrottleDeadband => _throttleDeadband;
		public float StickDeadband => _stickDeadband;
		public float PositionGain => _positionGain;
		public float VelocityGain => _velocityGain;
		public float VelocityIntegralTime => _velocityIntegralTime;
		public float VelocityIntegralLimit => _velocityIntegralLimit;
		public float HoldCaptureSpeed => _holdCaptureSpeed;
		public float TiltStrength => _tiltStrength;
		public float AltitudeGain => _altitudeGain;
		public float VerticalSpeedGain => _verticalSpeedGain;
		public float VerticalIntegralTime => _verticalIntegralTime;
		public float VerticalIntegralLimit => _verticalIntegralLimit;
		public float LandingSpeed => _landingSpeed;
		public float FastDescentSpeed => _fastDescentSpeed;
		public float FastDescentHeight => _fastDescentHeight;
		public float GroundSensingRange => _groundSensingRange;
		public float GroundSlowdownGain => _groundSlowdownGain;
		public float TouchdownTime => _touchdownTime;
		public bool IsDisarmedOnTouchdown => _isDisarmedOnTouchdown;
		public float ReturnAltitude => _returnAltitude;
		public float ReturnSpeed => _returnSpeed;
		public float ReturnClimbSpeed => _returnClimbSpeed;
		public float LandImmediatelyRadius => _landImmediatelyRadius;
		public float ArrivalRadius => _arrivalRadius;
		public float NoGnssLandDelay => _noGnssLandDelay;
		public float LowBatteryReturnCharge => _lowBatteryReturnCharge;
		public float CriticalBatteryLandCharge => _criticalBatteryLandCharge;

		public static bool IsAssistedMode(FlightMode mode) => mode >= FlightMode.PositionCine && mode <= FlightMode.Attitude;

		// The speed mode the drone flies for the mode the radio sends.
		public FlightMode ResolveMode(FlightMode mode)
		{
			switch (mode)
			{
				case FlightMode.Angle:
					return _modeForAngle;
				case FlightMode.Horizon:
					return _modeForHorizon;
				case FlightMode.Acro:
					return _modeForAcro;
				default:
					return IsAssistedMode(mode) ? mode : FlightMode.PositionNormal;
			}
		}

		// Attitude flies with Normal's climb, descent and yaw.
		public AssistedFlightTier GetTier(FlightMode mode)
		{
			switch (mode)
			{
				case FlightMode.PositionCine:
					return _cine;
				case FlightMode.PositionSport:
					return _sport;
				default:
					return _normal;
			}
		}

		public void ConfigureTiers(AssistedFlightTier cine, AssistedFlightTier normal, AssistedFlightTier sport, float attitudeTiltLimit)
		{
			_cine = cine ?? new AssistedFlightTier();
			_normal = normal ?? new AssistedFlightTier();
			_sport = sport ?? new AssistedFlightTier();
			_attitudeTiltLimit = Mathf.Clamp(attitudeTiltLimit, 5f, 60f);
		}

		public void ConfigureReturn(float returnAltitude, float returnSpeed, float landImmediatelyRadius, float noGnssLandDelay)
		{
			_returnAltitude = Mathf.Max(5f, returnAltitude);
			_returnSpeed = Mathf.Max(1f, returnSpeed);
			_landImmediatelyRadius = Mathf.Max(0f, landImmediatelyRadius);
			_noGnssLandDelay = Mathf.Max(0f, noGnssLandDelay);
		}

		public void ConfigureBattery(float lowBatteryReturnCharge, float criticalBatteryLandCharge)
		{
			_lowBatteryReturnCharge = Mathf.Clamp01(lowBatteryReturnCharge);
			_criticalBatteryLandCharge = Mathf.Clamp01(criticalBatteryLandCharge);
		}
	}
}
