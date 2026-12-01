namespace UForce.FpvFlight.Assisted
{
	// Satellite positioning of a camera drone, sampled once per flight step. A project puts jamming or terrain shadowing here.
	public interface IGnssModel
	{
		GnssState Sample();
	}
}
