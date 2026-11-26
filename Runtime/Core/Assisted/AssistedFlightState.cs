namespace UForce.FpvFlight.Assisted
{
	public enum AssistedFlightState
	{
		// The drone has no PositionHoldProfile.
		Off = 0,
		// On the ground: motors idle until the throttle stick goes above centre.
		Landed = 1,
		// The pilot moves the sticks.
		Flying = 2,
		// Sticks released: slowing down before the position is held.
		Braking = 3,
		Holding = 4,
		ReturningHome = 5,
		Landing = 6
	}
}
