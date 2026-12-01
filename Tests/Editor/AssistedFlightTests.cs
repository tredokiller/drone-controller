using NUnit.Framework;
using UForce.FpvFlight.Assisted;
using UForce.FpvFlight.Environment;
using UForce.FpvFlight.Rc;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UForce.FpvFlight.Tests
{
	// Camera-drone flight on a real Rigidbody over a ground plane, in an isolated preview physics scene.
	public sealed class AssistedFlightTests
	{
		private const float DELTA_TIME = 0.02f;
		private const float HOVER = 0.5f;

		private TestAssets _assets;
		private Scene _scene;
		private PhysicsScene _physics;
		private SimulationMode _previousMode;
		private PositionHoldProfile _positionHold;
		private FakeLinkModel _link;
		private FakeGnssModel _gnss;
		private FpvFlightController _controller;
		private Rigidbody _body;

		[SetUp]
		public void SetUp()
		{
			_assets = new TestAssets();
			_positionHold = _assets.Create<PositionHoldProfile>();
			_link = new FakeLinkModel();
			_gnss = new FakeGnssModel();
			_scene = EditorSceneManager.NewPreviewScene();
			_physics = _scene.GetPhysicsScene();
			_previousMode = Physics.simulationMode;
			Physics.simulationMode = SimulationMode.Script;

			var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
			SceneManager.MoveGameObjectToScene(ground, _scene);
			ground.transform.position = new Vector3(0f, -0.5f, 0f);
			ground.transform.localScale = new Vector3(2000f, 1f, 2000f);
		}

		[TearDown]
		public void TearDown()
		{
			Physics.simulationMode = _previousMode;
			EditorSceneManager.ClosePreviewScene(_scene);
			_assets.Dispose();
		}

		[Test]
		public void WhenThrottleStaysLowAfterArming_ThenTheDroneStaysOnTheGround()
		{
			CreateDrone();
			Arm();
			Run(Command(0f), 2f);

			Assert.That(_body.position.y, Is.LessThan(0.3f));
			Assert.AreEqual(AssistedFlightState.Landed, _controller.Telemetry.AssistedState);
		}

		[Test]
		public void WhenSticksAreCentred_ThenPositionAndAltitudeHold()
		{
			CreateDrone();
			TakeOffTo(10f);
			Run(Command(HOVER), 4f);
			Vector3 held = _body.position;

			Run(Command(HOVER), 6f);

			Assert.That(Vector3.Distance(held, _body.position), Is.LessThan(0.3f));
			Assert.That(Mathf.Abs(_body.linearVelocity.y), Is.LessThan(0.2f));
			Assert.AreEqual(AssistedFlightState.Holding, _controller.Telemetry.AssistedState);
		}

		[Test]
		public void WhenWindBlows_ThenThePositionIsStillHeld()
		{
			CreateDrone();
			var wind = _controller.gameObject.AddComponent<ConstantWindProvider>();
			wind.Configure(90f, 6f, 0f, 0f);
			_controller.SetWindProvider(wind);
			TakeOffTo(10f);
			Run(Command(HOVER), 6f);
			Vector3 held = _body.position;

			Run(Command(HOVER), 10f);

			Assert.That(Horizontal(_body.position - held).magnitude, Is.LessThan(1f));
		}

		[Test]
		public void WhenFullForwardStickInCine_ThenSpeedSettlesAtTheCineLimit()
		{
			CreateDrone();
			TakeOffTo(10f);
			Run(new RcCommand(0f, 1f, 0f, HOVER, true, FlightMode.PositionCine), 8f);

			Assert.That(Horizontal(_body.linearVelocity).magnitude, Is.EqualTo(5f).Within(0.5f));
			Assert.That(Mathf.Abs(_body.position.y - 10f), Is.LessThan(2f));
		}

		[Test]
		public void WhenSticksAreReleasedAtSpeed_ThenTheDroneBrakesAndHolds()
		{
			CreateDrone();
			TakeOffTo(10f);
			Run(Command(HOVER, pitch: 1f), 5f);

			Run(Command(HOVER), 8f);

			Assert.That(Horizontal(_body.linearVelocity).magnitude, Is.LessThan(0.3f));
			Assert.AreEqual(AssistedFlightState.Holding, _controller.Telemetry.AssistedState);
		}

		[Test]
		public void WhenGnssIsLost_ThenTheDroneFliesInAttitudeAndStillHoldsAltitude()
		{
			CreateDrone();
			TakeOffTo(10f);
			_gnss.State = GnssState.Lost;
			Run(Command(HOVER), 4f);

			Assert.AreEqual(FlightMode.Attitude, _controller.Telemetry.Mode);
			Assert.That(Mathf.Abs(_body.linearVelocity.y), Is.LessThan(0.3f));
		}

		[Test]
		public void WhenTheLinkIsLost_ThenTheDroneReturnsHomeLandsAndStopsTheMotors()
		{
			CreateDrone(FailsafeProcedure.ReturnHome);
			_positionHold.ConfigureReturn(20f, 10f, 5f, 20f);
			TakeOffTo(8f);
			Run(Command(HOVER, pitch: 1f), 4f);
			Run(Command(HOVER), 4f);
			Assert.That(Horizontal(_body.position).magnitude, Is.GreaterThan(30f), "Precondition: away from home.");

			_link.State = RcLinkState.Lost;
			Run(Command(HOVER), 2.5f);
			Assert.AreEqual(AssistedFlightState.ReturningHome, _controller.Telemetry.AssistedState);
			Assert.AreEqual(ReturnHomeReason.LinkLoss, _controller.Telemetry.ReturnHomeReason);

			float peak = 0f;
			for (int step = 0; step < Mathf.RoundToInt(60f / DELTA_TIME) && _controller.IsArmed; step++)
			{
				Step(Command(HOVER));
				peak = Mathf.Max(peak, _body.position.y);
			}

			Assert.That(peak, Is.GreaterThan(19f), "Climbs to the return altitude.");
			Assert.IsFalse(_controller.IsArmed, "Motors stop after the touchdown.");
			Assert.That(Horizontal(_body.position).magnitude, Is.LessThan(2f));
			Assert.That(_body.position.y, Is.LessThan(0.5f));
		}

		[Test]
		public void WhenTheLinkReturnsDuringAReturn_ThenAStickCancelsIt()
		{
			CreateDrone(FailsafeProcedure.ReturnHome);
			TakeOffTo(8f);
			Run(Command(HOVER, pitch: 1f), 3f);
			_link.State = RcLinkState.Lost;
			Run(Command(HOVER), 2.5f);
			_link.State = RcLinkState.Ideal;
			Run(Command(HOVER), 0.5f);
			Assert.AreEqual(AssistedFlightState.ReturningHome, _controller.Telemetry.AssistedState, "The return goes on after the link is back.");

			Run(Command(HOVER, pitch: 1f), 0.5f);

			Assert.AreEqual(AssistedFlightState.Flying, _controller.Telemetry.AssistedState);
		}

		[Test]
		public void WhenTheReturnButtonIsPressed_ThenTheDroneReturns()
		{
			CreateDrone();
			TakeOffTo(8f);
			Run(Command(HOVER, pitch: 1f), 3f);
			Run(Command(HOVER), 3f);

			Run(Command(HOVER).WithReturnHome(true), 0.1f);
			Run(Command(HOVER), 1f);

			Assert.AreEqual(AssistedFlightState.ReturningHome, _controller.Telemetry.AssistedState);
			Assert.AreEqual(ReturnHomeReason.Pilot, _controller.Telemetry.ReturnHomeReason);
		}

		[Test]
		public void WhenThrottleIsHeldDownAfterLanding_ThenTheMotorsStop()
		{
			CreateDrone();
			TakeOffTo(5f);
			Run(Command(0f), 8f);

			Assert.IsFalse(_controller.IsArmed);
			Assert.That(_body.position.y, Is.LessThan(0.5f));
		}

		private void CreateDrone(FailsafeProcedure procedure = FailsafeProcedure.Hover)
		{
			_assets.Profile.Configure(_assets.Profile.AngleLimit, _assets.Profile.AngleStrength,
				new FailsafeSettings(0.1f, 1.5f, FailsafeThrottleMode.Low, 0.3f, procedure));
			var drone = new GameObject("AssistedTestDrone");
			SceneManager.MoveGameObjectToScene(drone, _scene);
			drone.transform.position = new Vector3(0f, 0.06f, 0f);
			var collider = drone.AddComponent<BoxCollider>();
			collider.size = new Vector3(0.3f, 0.1f, 0.3f);
			_body = drone.AddComponent<Rigidbody>();
			_body.interpolation = RigidbodyInterpolation.None;
			_controller = drone.AddComponent<FpvFlightController>();
			_controller.Configure(_assets.Airframe, _assets.Battery, _assets.Rates, _assets.Profile);
			_controller.SetPositionHold(_positionHold);
			_controller.SetLinkModel(_link);
			_controller.SetGnssModel(_gnss);
		}

		private void Arm()
		{
			Step(new RcCommand(0f, 0f, 0f, 0f, false, FlightMode.PositionNormal));
			Step(new RcCommand(0f, 0f, 0f, 0f, true, FlightMode.PositionNormal));
			Assert.IsTrue(_controller.IsArmed, "Precondition: armed.");
		}

		private void TakeOffTo(float height)
		{
			Arm();
			for (int step = 0; step < Mathf.RoundToInt(20f / DELTA_TIME) && _body.position.y < height; step++)
			{
				Step(Command(0.9f));
			}

			Assert.That(_body.position.y, Is.GreaterThanOrEqualTo(height), "Precondition: took off.");
			Run(Command(HOVER), 2f);
		}

		private static RcCommand Command(float throttle, float roll = 0f, float pitch = 0f) =>
			new(roll, pitch, 0f, throttle, true, FlightMode.PositionNormal);

		private static Vector2 Horizontal(Vector3 value) => new(value.x, value.z);

		private void Run(RcCommand command, float seconds)
		{
			int steps = Mathf.RoundToInt(seconds / DELTA_TIME);
			for (int step = 0; step < steps; step++)
			{
				Step(command);
			}
		}

		private void Step(RcCommand command)
		{
			_controller.Tick(command, DELTA_TIME);
			_physics.Simulate(DELTA_TIME);
		}

		private sealed class FakeGnssModel : IGnssModel
		{
			public GnssState State = GnssState.Ideal;

			public GnssState Sample() => State;
		}
	}
}
