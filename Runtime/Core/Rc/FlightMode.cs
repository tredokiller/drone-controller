namespace UForce.FpvFlight.Rc
{
	public enum FlightMode
	{
		Acro = 0,
		Angle = 1,
		// Betaflight horizon: self-levels around centre stick, acro rates towards full stick, so flips still work.
		Horizon = 2,
		// Camera-drone modes, flown only with a PositionHoldProfile (DJI Cine, Normal and Sport): the sticks command horizontal
		// speed and climb rate, centred sticks hold the position and the altitude. Without GNSS they fall back to Attitude.
		PositionCine = 3,
		PositionNormal = 4,
		PositionSport = 5,
		// DJI ATTI: the sticks command tilt, the altitude is held and the position drifts with the wind.
		Attitude = 6
	}
}
