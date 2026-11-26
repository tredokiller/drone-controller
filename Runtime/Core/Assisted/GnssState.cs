namespace UForce.FpvFlight.Assisted
{
	public readonly struct GnssState
	{
		public readonly bool IsAvailable;
		public readonly int Satellites;

		public GnssState(bool isAvailable, int satellites)
		{
			IsAvailable = isAvailable;
			Satellites = satellites < 0 ? 0 : satellites;
		}

		public static GnssState Ideal => new(true, 20);

		public static GnssState Lost => new(false, 0);
	}
}
