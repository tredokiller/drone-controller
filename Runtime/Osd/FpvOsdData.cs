using UForce.FpvFlight.Assisted;
using UForce.FpvFlight.Rc;
using UForce.FpvFlight.Video;

namespace UForce.FpvFlight.Osd
{
	// What the FPV OSD shows. Filled by an IFpvOsdDataSource every frame.
	public struct FpvOsdData
	{
		public bool IsArmed;
		public FlightMode Mode;
		public FailsafeStage FailsafeStage;
		public ArmingBlockReason ArmingBlockReason;

		public float CellVoltage;
		public float PackVoltage;
		public float Current;
		public float UsedMah;
		public float BatteryCharge;

		// 0..1 video link quality (VTX) and control link quality (RSSI / LQ).
		public float VideoSignal;
		public float LinkQuality;

		public float Altitude;
		public float SpeedKmh;
		public float VerticalSpeed;
		// Degrees clockwise from world +Z (north), 0..360.
		public float Heading;
		public float Throttle;
		// Seconds armed since the last arming.
		public float FlightTime;
		// Body attitude in degrees: pitch positive nose up, roll positive right side down.
		public float Pitch;
		public float Roll;

		// Project payload (warhead, bomb): shown when HasPayload is true.
		public bool HasPayload;
		public bool IsPayloadArmed;

		// Camera drone (PositionHoldProfile); Off and zeros for an FPV drone.
		public AssistedFlightState AssistedState;
		public ReturnHomeReason ReturnHomeReason;
		public bool IsGnssAvailable;
		public int GnssSatellites;
		public bool HasHome;
		// Horizontal distance to and height above the home point, m.
		public float HomeDistance;
		public float HomeHeight;
		// m/s.
		public float HorizontalSpeed;
		// Degrees above the horizon (FpvGimbal); 0 without a gimbal.
		public float GimbalPitch;
		// 1 without a zoom (FpvCameraZoom).
		public float Zoom;
		public FpvVideoCameraMode CameraMode;
		// Seconds of flight left at the present drain; negative while unknown.
		public float RemainingFlightTime;
	}
}
