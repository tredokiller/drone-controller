namespace UForce.FpvFlight.Rc
{
	// What happens when stage 1 runs out. Anything but Drop needs a PositionHoldProfile; without one the drone drops.
	public enum FailsafeProcedure
	{
		// Betaflight: disarm and fall.
		Drop = 0,
		// Hold the position and the altitude until the link returns or the battery runs low.
		Hover = 1,
		Land = 2,
		// DJI failsafe RTH: climb to the return altitude, fly to the home point and land there.
		ReturnHome = 3
	}
}
