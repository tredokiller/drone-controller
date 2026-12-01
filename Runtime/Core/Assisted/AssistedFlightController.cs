using UForce.FpvFlight.Control;
using UForce.FpvFlight.Rc;
using UnityEngine;

namespace UForce.FpvFlight.Assisted
{
	// DJI-style assisted flight in front of the angle loop. It turns the sticks (or an automatic task) into a desired
	// tilt, a yaw rate and a collective thrust:
	//   - horizontal: speed from the sticks, braking and position hold when they are released (GNSS), or tilt from the sticks (ATTI);
	//   - vertical: climb rate from the throttle stick, altitude hold in its centre band;
	//   - automatic tasks: failsafe hover, return to home, landing, low and critical battery.
	// It never takes off by itself: on the ground only the pilot's throttle above centre lifts the drone.
	public sealed class AssistedFlightController
	{
		private const float TAKEOFF_HEIGHT = 0.5f;
		private const float TOUCHDOWN_DESCENT_COMMAND = 0.2f;
		private const float TOUCHDOWN_VERTICAL_SPEED = 0.3f;
		private const float TOUCHDOWN_HORIZONTAL_SPEED = 1f;
		private const float TOUCHDOWN_THRUST_FRACTION = 0.8f;
		private const float ALTITUDE_CAPTURE_SPEED = 0.3f;
		// A stick pushed this far cancels an automatic return or a failsafe landing once the link is back.
		private const float CANCEL_STICK = 0.5f;
		// Lift never drops below this fraction of gravity, so the drone keeps its attitude authority in a fast descent.
		private const float MIN_LIFT_FRACTION = 0.2f;
		private const float MIN_THRUST_COSINE = 0.3f;
		private const float RETURN_YAW_GAIN = 2f;
		private const float RETURN_YAW_FRACTION = 0.6f;
		private const float RETURN_ALTITUDE_TOLERANCE = 0.5f;

		private enum FlightTask
		{
			Pilot,
			Hold,
			Return,
			Land
		}

		private enum ReturnPhase
		{
			Start,
			Climb,
			Cruise,
			Descend
		}

		private FlightTask _task;
		private ReturnPhase _returnPhase;
		private bool _wasArmed;
		private bool _wasReturnPressed;
		private bool _isLowBatteryHandled;
		private bool _isForcedLanding;
		private bool _isHomeExplicit;
		private bool _isHoldCaptured;
		private Vector2 _holdPoint;
		private bool _isAltitudeCaptured;
		private float _altitudeTarget;
		private float _groundAltitude;
		private Vector2 _velocityIntegral;
		private float _verticalIntegral;
		private float _touchdownTimer;
		private float _noGnssTimer;

		public AssistedFlightState State { get; private set; } = AssistedFlightState.Landed;
		public ReturnHomeReason ReturnReason { get; private set; }
		// The speed mode flown, or Attitude without GNSS.
		public FlightMode EffectiveMode { get; private set; } = FlightMode.PositionNormal;
		public bool IsGnssAvailable { get; private set; } = true;
		public int GnssSatellites { get; private set; }
		public bool HasHome { get; private set; }
		public Vector3 HomePoint { get; private set; }
		// Horizontal distance to the home point, m; 0 without one.
		public float HomeDistance { get; private set; }
		// Height above the home point, m; 0 without one.
		public float HomeHeight { get; private set; }
		public float GroundAltitude => _groundAltitude;
		public bool IsAirborne => _wasArmed && State != AssistedFlightState.Landed;

		// The project's home point (a launch station) instead of the arming position.
		public void SetHomePoint(Vector3 point)
		{
			HomePoint = point;
			HasHome = true;
			_isHomeExplicit = true;
		}

		public void ClearHomePoint()
		{
			_isHomeExplicit = false;
			HasHome = false;
		}

		// Forgets the flight; a home point set by the project stays.
		public void Reset()
		{
			_wasArmed = false;
			_wasReturnPressed = false;
			_isLowBatteryHandled = false;
			_isForcedLanding = false;
			_task = FlightTask.Pilot;
			_noGnssTimer = 0f;
			State = AssistedFlightState.Landed;
			ReturnReason = ReturnHomeReason.None;
			ResetLoops();
		}

		// Goes on with an armed flight that began in another flight core: the pilot flies, an automatic return or landing is not
		// carried over, and hold and altitude are captured afresh. A home point set by the project stays.
		public void ResumeFlight(bool isAirborne, float groundAltitude, bool hasHome, Vector3 homePoint)
		{
			Reset();
			_wasArmed = true;
			_groundAltitude = groundAltitude;
			State = isAirborne ? AssistedFlightState.Flying : AssistedFlightState.Landed;
			if (!_isHomeExplicit)
			{
				HasHome = hasHome;
				HomePoint = homePoint;
			}
		}

		public AssistedFlightOutput Compute(PositionHoldProfile profile, in RcCommand command, bool isArmed, FailsafeStage failsafeStage,
			FailsafeProcedure procedure, in FlightBodyState body, GnssState gnss, bool hasBattery, float stateOfCharge, float mass, float gravity,
			float deltaTime)
		{
			IsGnssAvailable = gnss.IsAvailable;
			GnssSatellites = gnss.Satellites;
			FlightMode pilotMode = profile.ResolveMode(command.Mode);
			bool hasPosition = gnss.IsAvailable && pilotMode != FlightMode.Attitude;
			EffectiveMode = hasPosition ? pilotMode : FlightMode.Attitude;
			UpdateHomeMetrics(body.Position);

			if (!isArmed)
			{
				if (_wasArmed)
				{
					Reset();
				}

				State = AssistedFlightState.Landed;
				return AssistedFlightOutput.Idle();
			}

			if (!_wasArmed)
			{
				BeginOnGround(body.Position);
			}

			if (State == AssistedFlightState.Landed && !HasHome && gnss.IsAvailable)
			{
				HomePoint = body.Position;
				HasHome = true;
				UpdateHomeMetrics(body.Position);
			}

			bool isLinkHealthy = failsafeStage == FailsafeStage.None;
			bool isReturnPressed = false;
			if (isLinkHealthy)
			{
				isReturnPressed = command.ReturnHome && !_wasReturnPressed;
				_wasReturnPressed = command.ReturnHome;
			}

			SelectTask(profile, command, failsafeStage, procedure, gnss.IsAvailable, hasBattery, stateOfCharge, isReturnPressed, deltaTime);

			if (State == AssistedFlightState.Landed)
			{
				return TickLanded(profile, command, isLinkHealthy, body, mass, gravity, deltaTime);
			}

			AssistedFlightTier pilotTier = profile.GetTier(EffectiveMode);
			AssistedFlightTier autoTier = profile.GetTier(FlightMode.PositionNormal);
			AssistedFlightTier tier = _task == FlightTask.Pilot ? pilotTier : autoTier;
			float tiltLimit = hasPosition ? tier.TiltLimit : profile.AttitudeTiltLimit;
			bool isPositionControlled = gnss.IsAvailable && (hasPosition || _task != FlightTask.Pilot);
			Vector2 targetVelocity = Vector2.zero;
			Vector3 attitudeUp = Vector3.up;
			float targetVerticalSpeed;
			float yawRate = 0f;

			switch (_task)
			{
				case FlightTask.Hold:
					targetVerticalSpeed = HoldAltitude(profile, tier, body);
					targetVelocity = isPositionControlled ? HoldHorizontal(profile, tier, body) : Vector2.zero;
					State = isPositionControlled ? State : AssistedFlightState.Holding;
					break;
				case FlightTask.Return:
					targetVelocity = GuideReturn(profile, tier, body, out targetVerticalSpeed, out yawRate);
					State = AssistedFlightState.ReturningHome;
					break;
				case FlightTask.Land:
					targetVerticalSpeed = -LandingDescentSpeed(profile, body);
					bool isSteered = isLinkHealthy && _isForcedLanding;
					if (isSteered)
					{
						yawRate = command.Yaw * pilotTier.MaxYawRate;
						isPositionControlled = hasPosition;
						if (hasPosition)
						{
							targetVelocity = PilotHorizontal(profile, pilotTier, command, body);
						}
						else
						{
							attitudeUp = AngleController.ComputeDesiredUp(body.Rotation, command.Roll, command.Pitch, profile.AttitudeTiltLimit);
						}
					}
					else if (isPositionControlled)
					{
						targetVelocity = HoldHorizontal(profile, tier, body);
					}

					State = AssistedFlightState.Landing;
					break;
				default:
					targetVerticalSpeed = VerticalFromStick(profile, tier, command.Throttle, body);
					yawRate = command.Yaw * tier.MaxYawRate;
					if (hasPosition)
					{
						targetVelocity = PilotHorizontal(profile, tier, command, body);
					}
					else
					{
						attitudeUp = AngleController.ComputeDesiredUp(body.Rotation, command.Roll, command.Pitch, profile.AttitudeTiltLimit);
						State = AssistedFlightState.Flying;
					}

					break;
			}

			if (_task != FlightTask.Return)
			{
				ReturnReason = ReturnHomeReason.None;
			}

			float lift = gravity + VerticalAcceleration(profile, targetVerticalSpeed, body.Velocity.y, gravity, deltaTime);
			Vector3 desiredUp = isPositionControlled
				? HorizontalUp(profile, targetVelocity, body.Velocity, lift, tiltLimit, deltaTime)
				: attitudeUp;
			if (!isPositionControlled)
			{
				_velocityIntegral = Vector2.zero;
			}

			float cosine = Mathf.Max(MIN_THRUST_COSINE, Vector3.Dot(body.Rotation * Vector3.up, Vector3.up));
			float thrust = mass * lift / cosine;

			if (IsTouchingDown(profile, targetVerticalSpeed, body.Velocity, thrust, mass * gravity, deltaTime))
			{
				bool isDisarmed = profile.IsDisarmedOnTouchdown;
				Touchdown(body.Position);
				return AssistedFlightOutput.Idle(isDisarmed);
			}

			return new AssistedFlightOutput(desiredUp, yawRate, thrust, false, false);
		}

		private void SelectTask(PositionHoldProfile profile, in RcCommand command, FailsafeStage failsafeStage, FailsafeProcedure procedure, bool hasGnss,
			bool hasBattery, float stateOfCharge, bool isReturnPressed, float deltaTime)
		{
			if (State == AssistedFlightState.Landed)
			{
				_task = FlightTask.Pilot;
				_noGnssTimer = 0f;
				return;
			}

			if (hasBattery && stateOfCharge <= profile.CriticalBatteryLandCharge)
			{
				_isForcedLanding = true;
			}

			if (_isForcedLanding)
			{
				_task = FlightTask.Land;
				return;
			}

			if (_task == FlightTask.Return && !hasGnss)
			{
				// A return needs the position: without GNSS a failsafe hovers drifting, a pilot's return gives the sticks back.
				_task = failsafeStage == FailsafeStage.None ? FlightTask.Pilot : FlightTask.Hold;
			}

			if (failsafeStage != FailsafeStage.None)
			{
				SelectFailsafeTask(profile, failsafeStage, procedure, hasGnss, deltaTime);
				return;
			}

			_noGnssTimer = 0f;
			float deflection = StickDeflection(command);
			if (_task == FlightTask.Hold)
			{
				_task = FlightTask.Pilot;
			}
			else if ((_task == FlightTask.Return && (isReturnPressed || deflection > CANCEL_STICK)) || (_task == FlightTask.Land && deflection > CANCEL_STICK))
			{
				_task = FlightTask.Pilot;
				isReturnPressed = false;
			}

			if (_task != FlightTask.Pilot)
			{
				return;
			}

			if (isReturnPressed)
			{
				TryStartReturn(ReturnHomeReason.Pilot, hasGnss);
			}
			else if (hasBattery && stateOfCharge <= profile.LowBatteryReturnCharge && !_isLowBatteryHandled)
			{
				_isLowBatteryHandled = true;
				TryStartReturn(ReturnHomeReason.LowBattery, hasGnss);
			}
		}

		private void SelectFailsafeTask(PositionHoldProfile profile, FailsafeStage failsafeStage, FailsafeProcedure procedure, bool hasGnss, float deltaTime)
		{
			if (failsafeStage == FailsafeStage.Procedure)
			{
				switch (procedure)
				{
					case FailsafeProcedure.Land:
						_task = FlightTask.Land;
						break;
					case FailsafeProcedure.ReturnHome:
						if (_task != FlightTask.Return && _task != FlightTask.Land && hasGnss && HasHome)
						{
							_task = FlightTask.Return;
							_returnPhase = ReturnPhase.Start;
							ReturnReason = ReturnHomeReason.LinkLoss;
						}

						break;
				}
			}

			if (_task == FlightTask.Pilot)
			{
				_task = FlightTask.Hold;
			}

			if (hasGnss || _task == FlightTask.Land)
			{
				_noGnssTimer = 0f;
				return;
			}

			_noGnssTimer += deltaTime;
			if (_noGnssTimer >= profile.NoGnssLandDelay)
			{
				_task = FlightTask.Land;
			}
		}

		private void TryStartReturn(ReturnHomeReason reason, bool hasGnss)
		{
			if (!hasGnss || !HasHome)
			{
				return;
			}

			_task = FlightTask.Return;
			_returnPhase = ReturnPhase.Start;
			ReturnReason = reason;
		}

		private AssistedFlightOutput TickLanded(PositionHoldProfile profile, in RcCommand command, bool isLinkHealthy, in FlightBodyState body, float mass,
			float gravity, float deltaTime)
		{
			_velocityIntegral = Vector2.zero;
			float offset = command.Throttle - profile.ThrottleCenter;
			if (!isLinkHealthy || offset <= profile.ThrottleDeadband)
			{
				_verticalIntegral = 0f;
				return AssistedFlightOutput.Idle();
			}

			AssistedFlightTier tier = profile.GetTier(EffectiveMode);
			float climb = VerticalFromStick(profile, tier, command.Throttle, body);
			float lift = gravity + VerticalAcceleration(profile, climb, body.Velocity.y, gravity, deltaTime);
			if (body.Position.y > _groundAltitude + TAKEOFF_HEIGHT)
			{
				State = AssistedFlightState.Flying;
				ResetLoops();
			}

			return new AssistedFlightOutput(Vector3.up, 0f, mass * lift, false, false);
		}

		private float VerticalFromStick(PositionHoldProfile profile, AssistedFlightTier tier, float throttle, in FlightBodyState body)
		{
			float center = profile.ThrottleCenter;
			float band = profile.ThrottleDeadband;
			float offset = throttle - center;
			if (Mathf.Abs(offset) <= band)
			{
				return HoldAltitude(profile, tier, body);
			}

			_isAltitudeCaptured = false;
			float range = offset > 0f ? 1f - center - band : center - band;
			float amount = Mathf.Clamp01((Mathf.Abs(offset) - band) / Mathf.Max(0.01f, range));
			return offset > 0f ? amount * tier.MaxClimbSpeed : -Mathf.Min(amount * tier.MaxDescentSpeed, GroundDescentLimit(profile, body));
		}

		// The downward sensors slow the descent near the ground, as on a DJI drone.
		private static float GroundDescentLimit(PositionHoldProfile profile, in FlightBodyState body) =>
			float.IsPositiveInfinity(body.HeightAboveGround)
				? float.PositiveInfinity
				: Mathf.Max(profile.LandingSpeed, body.HeightAboveGround * profile.GroundSlowdownGain);

		// Brakes first, then holds the altitude where the vertical speed has settled.
		private float HoldAltitude(PositionHoldProfile profile, AssistedFlightTier tier, in FlightBodyState body)
		{
			if (!_isAltitudeCaptured)
			{
				if (Mathf.Abs(body.Velocity.y) > ALTITUDE_CAPTURE_SPEED)
				{
					return 0f;
				}

				_isAltitudeCaptured = true;
				_altitudeTarget = body.Position.y;
			}

			return Mathf.Clamp((_altitudeTarget - body.Position.y) * profile.AltitudeGain, -tier.MaxDescentSpeed, tier.MaxClimbSpeed);
		}

		private Vector2 PilotHorizontal(PositionHoldProfile profile, AssistedFlightTier tier, in RcCommand command, in FlightBodyState body)
		{
			Vector2 stick = new(command.Roll, command.Pitch);
			if (stick.magnitude <= profile.StickDeadband)
			{
				return HoldHorizontal(profile, tier, body);
			}

			_isHoldCaptured = false;
			State = AssistedFlightState.Flying;
			stick = Vector2.ClampMagnitude(stick, 1f);
			Vector3 forward = AngleController.GetHeading(body.Rotation);
			Vector3 right = Vector3.Cross(Vector3.up, forward);
			Vector3 velocity = (forward * stick.y + right * stick.x) * tier.MaxHorizontalSpeed;
			return new Vector2(velocity.x, velocity.z);
		}

		// Brakes to a stop, then holds the point where it stopped.
		private Vector2 HoldHorizontal(PositionHoldProfile profile, AssistedFlightTier tier, in FlightBodyState body)
		{
			Vector2 position = new(body.Position.x, body.Position.z);
			if (!_isHoldCaptured)
			{
				if (new Vector2(body.Velocity.x, body.Velocity.z).magnitude > profile.HoldCaptureSpeed)
				{
					State = AssistedFlightState.Braking;
					return Vector2.zero;
				}

				_isHoldCaptured = true;
				_holdPoint = position;
			}

			State = AssistedFlightState.Holding;
			return Vector2.ClampMagnitude((_holdPoint - position) * profile.PositionGain, tier.MaxHorizontalSpeed);
		}

		// DJI RTH: land straight away when close, otherwise climb to the return altitude, fly home facing it, descend and land.
		private Vector2 GuideReturn(PositionHoldProfile profile, AssistedFlightTier tier, in FlightBodyState body, out float verticalSpeed, out float yawRate)
		{
			Vector3 toHome = HomePoint - body.Position;
			Vector2 flat = new(toHome.x, toHome.z);
			float distance = flat.magnitude;
			float height = -toHome.y;
			yawRate = 0f;

			if (_returnPhase == ReturnPhase.Start)
			{
				_isAltitudeCaptured = false;
				if (distance <= profile.LandImmediatelyRadius)
				{
					_returnPhase = ReturnPhase.Descend;
				}
				else
				{
					_returnPhase = height < profile.ReturnAltitude - RETURN_ALTITUDE_TOLERANCE ? ReturnPhase.Climb : ReturnPhase.Cruise;
				}
			}

			switch (_returnPhase)
			{
				case ReturnPhase.Climb:
					verticalSpeed = profile.ReturnClimbSpeed;
					if (height >= profile.ReturnAltitude - RETURN_ALTITUDE_TOLERANCE)
					{
						_returnPhase = ReturnPhase.Cruise;
						_isAltitudeCaptured = false;
					}

					return HoldHorizontal(profile, tier, body);
				case ReturnPhase.Cruise:
					_isHoldCaptured = false;
					verticalSpeed = HoldAltitude(profile, tier, body);
					if (distance <= profile.ArrivalRadius)
					{
						_returnPhase = ReturnPhase.Descend;
						_isHoldCaptured = true;
						_holdPoint = new Vector2(HomePoint.x, HomePoint.z);
						return Vector2.zero;
					}

					Vector3 forward = AngleController.GetHeading(body.Rotation);
					float headingError = Vector3.SignedAngle(forward, new Vector3(flat.x, 0f, flat.y), Vector3.up);
					float maxYaw = tier.MaxYawRate * RETURN_YAW_FRACTION;
					yawRate = Mathf.Clamp(headingError * RETURN_YAW_GAIN, -maxYaw, maxYaw);
					return flat / distance * Mathf.Min(profile.ReturnSpeed, distance * profile.PositionGain);
				default:
					if (!_isHoldCaptured)
					{
						_isHoldCaptured = true;
						_holdPoint = new Vector2(HomePoint.x, HomePoint.z);
					}

					verticalSpeed = -LandingDescentSpeed(profile, body);
					return HoldHorizontal(profile, tier, body);
			}
		}

		private float LandingDescentSpeed(PositionHoldProfile profile, in FlightBodyState body)
		{
			float height = float.IsPositiveInfinity(body.HeightAboveGround)
				? body.Position.y - (HasHome ? HomePoint.y : _groundAltitude)
				: body.HeightAboveGround;
			float speed = height > profile.FastDescentHeight ? profile.FastDescentSpeed : profile.LandingSpeed;
			return Mathf.Min(speed, GroundDescentLimit(profile, body));
		}

		private float VerticalAcceleration(PositionHoldProfile profile, float targetVerticalSpeed, float verticalSpeed, float gravity, float deltaTime)
		{
			float error = targetVerticalSpeed - verticalSpeed;
			float acceleration = error * profile.VerticalSpeedGain + _verticalIntegral;
			if (profile.VerticalIntegralTime > 0f)
			{
				float limit = profile.VerticalIntegralLimit;
				_verticalIntegral = Mathf.Clamp(_verticalIntegral + error * profile.VerticalSpeedGain / profile.VerticalIntegralTime * deltaTime, -limit, limit);
			}

			return Mathf.Max(acceleration, (MIN_LIFT_FRACTION - 1f) * gravity);
		}

		// The thrust direction that gives the horizontal acceleration the speed loop asks for, within the tilt limit.
		private Vector3 HorizontalUp(PositionHoldProfile profile, Vector2 targetVelocity, Vector3 velocity, float lift, float tiltLimit, float deltaTime)
		{
			Vector2 error = targetVelocity - new Vector2(velocity.x, velocity.z);
			Vector2 acceleration = error * profile.VelocityGain + _velocityIntegral;
			if (profile.VelocityIntegralTime > 0f)
			{
				_velocityIntegral = Vector2.ClampMagnitude(_velocityIntegral + error * (profile.VelocityGain / profile.VelocityIntegralTime * deltaTime),
					profile.VelocityIntegralLimit);
			}

			acceleration = Vector2.ClampMagnitude(acceleration, Mathf.Tan(tiltLimit * Mathf.Deg2Rad) * lift);
			return new Vector3(acceleration.x, lift, acceleration.y).normalized;
		}

		private bool IsTouchingDown(PositionHoldProfile profile, float targetVerticalSpeed, Vector3 velocity, float thrust, float weight, float deltaTime)
		{
			bool isPushingDown = targetVerticalSpeed < -TOUCHDOWN_DESCENT_COMMAND
				&& Mathf.Abs(velocity.y) < TOUCHDOWN_VERTICAL_SPEED
				&& new Vector2(velocity.x, velocity.z).magnitude < TOUCHDOWN_HORIZONTAL_SPEED
				&& thrust < TOUCHDOWN_THRUST_FRACTION * weight;
			_touchdownTimer = isPushingDown ? _touchdownTimer + deltaTime : 0f;
			return _touchdownTimer >= profile.TouchdownTime;
		}

		private void Touchdown(Vector3 position)
		{
			State = AssistedFlightState.Landed;
			_task = FlightTask.Pilot;
			ReturnReason = ReturnHomeReason.None;
			_isForcedLanding = false;
			_groundAltitude = position.y;
			ResetLoops();
		}

		private void BeginOnGround(Vector3 position)
		{
			Reset();
			_wasArmed = true;
			_groundAltitude = position.y;
			if (!_isHomeExplicit)
			{
				HasHome = false;
			}
		}

		private void ResetLoops()
		{
			_velocityIntegral = Vector2.zero;
			_verticalIntegral = 0f;
			_isHoldCaptured = false;
			_isAltitudeCaptured = false;
			_touchdownTimer = 0f;
		}

		private void UpdateHomeMetrics(Vector3 position)
		{
			if (!HasHome)
			{
				HomeDistance = 0f;
				HomeHeight = 0f;
				return;
			}

			Vector3 offset = position - HomePoint;
			HomeDistance = new Vector2(offset.x, offset.z).magnitude;
			HomeHeight = offset.y;
		}

		private static float StickDeflection(in RcCommand command) =>
			Mathf.Max(Mathf.Abs(command.Roll), Mathf.Max(Mathf.Abs(command.Pitch), Mathf.Abs(command.Yaw)));
	}
}
