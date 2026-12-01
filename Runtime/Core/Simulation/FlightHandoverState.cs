using UForce.FpvFlight.Rc;
using UnityEngine;

namespace UForce.FpvFlight
{
	// What a flight core in another process needs to fly on a drone in the air without a restart: a project captures it where
	// the drone flew and restores it where it flies next, for example when its control passes to another pilot over a network.
	// The rate loops, failsafe timers and an automatic return or landing of a camera drone start afresh.
	public readonly struct FlightHandoverState
	{
		public readonly bool IsArmed;
		public readonly float MotorOutput;
		public readonly float StateOfCharge;
		public readonly float UsedMah;
		// The radio frame the old pilot sent last: the drone flies on it until the new pilot's frames arrive.
		public readonly RcCommand LastCommand;
		// Camera drones: in the air rather than standing on the ground, the altitude it took off from, and its home point.
		public readonly bool IsAirborne;
		public readonly float GroundAltitude;
		public readonly bool HasHome;
		public readonly Vector3 HomePoint;
		public readonly Vector3 Velocity;
		public readonly Vector3 AngularVelocity;

		public FlightHandoverState(bool isArmed, float motorOutput, float stateOfCharge, float usedMah, RcCommand lastCommand, bool isAirborne,
			float groundAltitude, bool hasHome, Vector3 homePoint, Vector3 velocity, Vector3 angularVelocity)
		{
			IsArmed = isArmed;
			MotorOutput = Mathf.Clamp01(motorOutput);
			StateOfCharge = Mathf.Clamp01(stateOfCharge);
			UsedMah = Mathf.Max(0f, usedMah);
			LastCommand = lastCommand;
			IsAirborne = isAirborne;
			GroundAltitude = groundAltitude;
			HasHome = hasHome;
			HomePoint = homePoint;
			Velocity = velocity;
			AngularVelocity = angularVelocity;
		}

		public FlightHandoverState WithBody(Vector3 velocity, Vector3 angularVelocity) =>
			new(IsArmed, MotorOutput, StateOfCharge, UsedMah, LastCommand, IsAirborne, GroundAltitude, HasHome, HomePoint, velocity, angularVelocity);
	}
}
