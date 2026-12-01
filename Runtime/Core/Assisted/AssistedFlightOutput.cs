using UnityEngine;

namespace UForce.FpvFlight.Assisted
{
	// What the assisted controller asks of the attitude and thrust loops for one step.
	public readonly struct AssistedFlightOutput
	{
		// World-space direction the body's up axis should point to.
		public readonly Vector3 DesiredUp;
		// Body yaw rate, deg/s, nose right +.
		public readonly float YawRate;
		// Collective thrust, N. 0 with IsIdle: motors at idle on the ground.
		public readonly float Thrust;
		public readonly bool IsIdle;
		// Touchdown after a landing: the motors stop as on a DJI drone.
		public readonly bool RequestDisarm;

		public AssistedFlightOutput(Vector3 desiredUp, float yawRate, float thrust, bool isIdle, bool requestDisarm)
		{
			DesiredUp = desiredUp;
			YawRate = yawRate;
			Thrust = thrust;
			IsIdle = isIdle;
			RequestDisarm = requestDisarm;
		}

		public static AssistedFlightOutput Idle(bool requestDisarm = false) => new(Vector3.up, 0f, 0f, true, requestDisarm);
	}
}
