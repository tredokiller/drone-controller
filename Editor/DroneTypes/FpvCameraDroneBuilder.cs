using UForce.FpvFlight.Airframe;
using UForce.FpvFlight.Assisted;
using UForce.FpvFlight.Audio;
using UForce.FpvFlight.Control;
using UForce.FpvFlight.Crash;
using UForce.FpvFlight.Osd;
using UForce.FpvFlight.Rates;
using UForce.FpvFlight.Rc;
using UForce.FpvFlight.RotorWash;
using UForce.FpvFlight.Video;
using UForce.FpvFlight.Visuals;
using UnityEditor;
using UnityEngine;

namespace UForce.FpvFlight.DroneTypes.Editor
{
	// Builds the DJI Mavic 3T camera drone: airframe, battery, flight controller with the RTH failsafe, position hold,
	// a clean digital video profile, the playable prefab and the type asset. The model is a stand-in made of primitives
	// (body, folding arms, motors, propellers and the gimbal camera) until a real model is added.
	public static class FpvCameraDroneBuilder
	{
		private const string ROOT = "Packages/com.uforce.fpv-flight/Runtime/DroneTypes";
		private const string FOLDER = ROOT + "/Mavic3T";
		private const string AUDIO = "Packages/com.uforce.fpv-flight/Runtime/Audio/Clips";
		private const string VIDEO_SHADER_PATH = "Packages/com.uforce.fpv-flight/Runtime/Video/Shaders/FpvVideo.shader";
		private const string DIGITAL_PROFILE_PATH = "Packages/com.uforce.fpv-flight/Runtime/Video/Profiles/FpvVideo_Digital.asset";
		private const string CAMERA_PROFILE_PATH = "Packages/com.uforce.fpv-flight/Runtime/Video/Profiles/FpvVideo_CameraDrone.asset";
		private const string OSD_PREFAB_PATH = "Packages/com.uforce.fpv-flight/Runtime/Osd/Prefabs/CameraDroneOsd.prefab";
		private const string LIT_SHADER = "Universal Render Pipeline/Lit";
		private const int VOLUME_LAYER = 30;
		private const int OSD_LAYER = 31;
		// DJI Mavic 3: failsafe RTH after six seconds without the remote controller.
		private const float FAILSAFE_DELAY = 6f;
		private const float WIDE_FIELD_OF_VIEW = 84f;

		[MenuItem("Tools/UForce/FPV Flight/Build Camera Drone (Mavic 3T)")]
		public static void Build()
		{
			System.IO.Directory.CreateDirectory(FOLDER);

			AirframeDefinition airframe = LoadOrCreate<AirframeDefinition>($"{FOLDER}/Mavic3T_Airframe.asset");
			// 920 g with a 335 g battery, 9.4" propellers; drag areas give 21 m/s at the Sport tilt; about 45 min of hover.
			airframe.ConfigureMass(0.585f, new Vector3(0.35f, 0.11f, 0.29f), new Vector3(0f, -0.01f, 0f));
			airframe.ConfigurePropulsion(26f, 0.5f, 0.05f, 0.06f, 4, 0.239f, 0.6f, 1.5f);
			airframe.ConfigureAerodynamics(new Vector3(0.03f, 0.022f, 0.012f), 0.6f, new Vector3(1500f, 500f, 1500f));
			EditorUtility.SetDirty(airframe);

			BatteryDefinition battery = LoadOrCreate<BatteryDefinition>($"{FOLDER}/Mavic3T_Battery.asset");
			battery.Configure(BatteryChemistry.LiPo, 4, 5000f, 0.335f, 0.004f);
			EditorUtility.SetDirty(battery);

			RatesProfile rates = LoadOrCreate<RatesProfile>($"{FOLDER}/Mavic3T_Rates.asset");
			EditorUtility.SetDirty(rates);

			FlightControllerProfile profile = LoadOrCreate<FlightControllerProfile>($"{FOLDER}/Mavic3T_FlightController.asset");
			profile.Configure(35f, 5f, new FailsafeSettings(0.1f, FAILSAFE_DELAY, FailsafeThrottleMode.Hold, 0.5f, FailsafeProcedure.ReturnHome));
			profile.ConfigureRateLoop(0.08f, 0.12f, 0.6f, 0.3f);
			profile.ConfigureDisturbances(300f);
			EditorUtility.SetDirty(profile);

			PositionHoldProfile positionHold = LoadOrCreate<PositionHoldProfile>($"{FOLDER}/Mavic3T_PositionHold.asset");
			EditorUtility.SetDirty(positionHold);

			FpvVideoProfile videoProfile = CreateVideoProfile();
			Material material = CreateMaterial($"{FOLDER}/Mavic3T.mat", new Color(0.32f, 0.33f, 0.34f));
			Material glass = CreateMaterial($"{FOLDER}/Mavic3T_Lens.mat", new Color(0.02f, 0.02f, 0.03f));

			FpvDroneType type = LoadOrCreate<FpvDroneType>($"{FOLDER}/Mavic3T_Type.asset");
			type.Configure("mavic-3t", "Mavic 3T",
				"Camera drone with wide, zoom (up to 56x) and thermal cameras on a stabilised gimbal. Cine / Normal / Sport, position hold, return to home.",
				airframe, battery, rates, profile, new[] { 0f }, 0, WIDE_FIELD_OF_VIEW, type.Prefab);
			type.SetPositionHold(positionHold);

			GameObject prefab = BuildPrefab(type, material, glass, videoProfile);
			type.Configure(type.Id, type.DisplayName, type.Description, airframe, battery, rates, profile, type.CameraUptilts, type.CameraStartPosition,
				type.CameraFieldOfView, prefab);
			EditorUtility.SetDirty(type);
			AssetDatabase.SaveAssets();

			float mass = AirframeMath.TotalMass(airframe, battery, 0f);
			Debug.Log($"[{nameof(FpvCameraDroneBuilder)}] Built Mavic 3T: {mass:0.000} kg, T/W {AirframeMath.ThrustToWeight(airframe, mass, 9.81f, 1f):0.00}, "
				+ $"hover {AirframeMath.HoverFlightTimeMinutes(airframe, battery, mass, 9.81f):0} min, "
				+ $"level speed at 35° {AirframeMath.LevelSpeedAtTilt(airframe, 35f * Mathf.Deg2Rad, mass * 9.81f):0.0} m/s.");
		}

		private static T LoadOrCreate<T>(string path) where T : ScriptableObject
		{
			var asset = AssetDatabase.LoadAssetAtPath<T>(path);
			if (asset == null)
			{
				asset = ScriptableObject.CreateInstance<T>();
				AssetDatabase.CreateAsset(asset, path);
			}

			return asset;
		}

		// The digital profile without the FPV fisheye and with a lighter vignette: a gimbal camera's clean picture.
		private static FpvVideoProfile CreateVideoProfile()
		{
			var profile = AssetDatabase.LoadAssetAtPath<FpvVideoProfile>(CAMERA_PROFILE_PATH);
			if (profile == null)
			{
				var digital = AssetDatabase.LoadAssetAtPath<FpvVideoProfile>(DIGITAL_PROFILE_PATH);
				profile = digital != null ? Object.Instantiate(digital) : ScriptableObject.CreateInstance<FpvVideoProfile>();
				AssetDatabase.CreateAsset(profile, CAMERA_PROFILE_PATH);
			}

			var serialized = new SerializedObject(profile);
			serialized.FindProperty("_fisheye").floatValue = 0f;
			serialized.FindProperty("_vignette").floatValue = 0.08f;
			serialized.FindProperty("_isAnalog").boolValue = false;
			serialized.ApplyModifiedPropertiesWithoutUndo();
			EditorUtility.SetDirty(profile);
			return profile;
		}

		private static Material CreateMaterial(string path, Color color)
		{
			var material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				material = new Material(Shader.Find(LIT_SHADER));
				AssetDatabase.CreateAsset(material, path);
			}

			material.shader = Shader.Find(LIT_SHADER);
			material.SetColor("_BaseColor", color);
			material.SetFloat("_Smoothness", 0.35f);
			material.SetFloat("_Metallic", 0f);
			EditorUtility.SetDirty(material);
			return material;
		}

		private static GameObject BuildPrefab(FpvDroneType type, Material material, Material glass, FpvVideoProfile videoProfile)
		{
			var root = new GameObject("CameraDroneMavic3T");
			try
			{
				var body = root.AddComponent<Rigidbody>();
				body.interpolation = RigidbodyInterpolation.Interpolate;
				body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

				var controller = root.AddComponent<FpvFlightController>();
				SetReference(controller, "_airframe", type.Airframe);
				SetReference(controller, "_battery", type.Battery);
				SetReference(controller, "_rates", type.Rates);
				SetReference(controller, "_profile", type.Profile);
				SetReference(controller, "_positionHold", type.PositionHold);
				root.AddComponent<FpvCrashDetector>();

				var mount = new GameObject("Drone").transform;
				mount.SetParent(root.transform, false);
				mount.localPosition = new Vector3(0f, 0.06f, 0f);

				Transform model = BuildModel(mount, material, glass, out Transform[] propellers);
				var collider = root.AddComponent<BoxCollider>();
				collider.center = new Vector3(0f, 0.055f, 0f);
				collider.size = new Vector3(0.34f, 0.1f, 0.3f);

				BuildCamera(type, mount, videoProfile);
				AddAudio(root);
				root.AddComponent<FpvRotorWash>();

				var spinner = new SerializedObject(root.AddComponent<FpvPropellers>());
				SerializedProperty list = spinner.FindProperty("_propellers");
				list.arraySize = propellers.Length;
				for (int index = 0; index < propellers.Length; index++)
				{
					list.GetArrayElementAtIndex(index).objectReferenceValue = propellers[index];
				}

				spinner.FindProperty("_spinAxis").vector3Value = Vector3.up;
				spinner.ApplyModifiedPropertiesWithoutUndo();

				var signature = new SerializedObject(root.AddComponent<FpvThermalSignature>());
				Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
				SerializedProperty rendererList = signature.FindProperty("_renderers");
				rendererList.arraySize = renderers.Length;
				for (int index = 0; index < renderers.Length; index++)
				{
					rendererList.GetArrayElementAtIndex(index).objectReferenceValue = renderers[index];
				}

				signature.ApplyModifiedPropertiesWithoutUndo();

				string path = $"{ROOT}/Prefabs/CameraDroneMavic3T.prefab";
				GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
				Debug.Log($"[{nameof(FpvCameraDroneBuilder)}] Saved {path}.");
				return prefab;
			}
			finally
			{
				Object.DestroyImmediate(root);
			}
		}

		// Stand-in model in the Mavic's proportions: a long grey body, four arms angled out, motors with two-blade
		// propellers, and the gimbal camera under the nose.
		private static Transform BuildModel(Transform mount, Material material, Material glass, out Transform[] propellers)
		{
			var model = new GameObject("Model").transform;
			model.SetParent(mount, false);

			Primitive("Body", PrimitiveType.Cube, model, new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.09f, 0.07f, 0.22f), material);
			Primitive("Battery", PrimitiveType.Cube, model, new Vector3(0f, 0.04f, -0.03f), Vector3.zero, new Vector3(0.08f, 0.02f, 0.13f), material);
			Primitive("Nose", PrimitiveType.Cube, model, new Vector3(0f, -0.005f, 0.115f), new Vector3(20f, 0f, 0f), new Vector3(0.07f, 0.05f, 0.04f), material);

			var arms = new[]
			{
				(new Vector3(0.155f, 0.02f, 0.12f), 40f),
				(new Vector3(-0.155f, 0.02f, 0.12f), -40f),
				(new Vector3(0.155f, 0.005f, -0.12f), 140f),
				(new Vector3(-0.155f, 0.005f, -0.12f), -140f)
			};

			propellers = new Transform[arms.Length];
			for (int index = 0; index < arms.Length; index++)
			{
				(Vector3 tip, float yaw) = arms[index];
				Vector3 middle = new(tip.x * 0.5f, tip.y, tip.z * 0.5f);
				float length = new Vector2(tip.x, tip.z).magnitude;
				Primitive($"Arm {index + 1}", PrimitiveType.Cube, model, middle, new Vector3(0f, yaw, 0f), new Vector3(0.016f, 0.012f, length), material);
				Primitive($"Motor {index + 1}", PrimitiveType.Cylinder, model, tip + new Vector3(0f, 0.012f, 0f), Vector3.zero, new Vector3(0.03f, 0.012f, 0.03f), material);

				var propeller = new GameObject($"Propeller {index + 1}").transform;
				propeller.SetParent(model, false);
				propeller.localPosition = tip + new Vector3(0f, 0.028f, 0f);
				Primitive("Blades", PrimitiveType.Cube, propeller, Vector3.zero, Vector3.zero, new Vector3(0.239f, 0.002f, 0.02f), material);
				propellers[index] = propeller;
			}

			Transform gimbal = Primitive("Gimbal", PrimitiveType.Cube, model, new Vector3(0f, -0.045f, 0.12f), Vector3.zero, new Vector3(0.06f, 0.04f, 0.035f), material);
			Primitive("Lens", PrimitiveType.Cylinder, gimbal, new Vector3(0f, 0f, 0.55f), new Vector3(90f, 0f, 0f), new Vector3(0.5f, 0.1f, 0.5f), glass);
			return model;
		}

		private static Transform Primitive(string name, PrimitiveType shape, Transform parent, Vector3 position, Vector3 rotation, Vector3 scale, Material material)
		{
			GameObject part = GameObject.CreatePrimitive(shape);
			part.name = name;
			Object.DestroyImmediate(part.GetComponent<Collider>());
			part.transform.SetParent(parent, false);
			part.transform.localPosition = position;
			part.transform.localRotation = Quaternion.Euler(rotation);
			part.transform.localScale = scale;
			var renderer = part.GetComponent<Renderer>();
			renderer.sharedMaterial = material;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
			return part.transform;
		}

		// The gimbal camera: stabilised pitch, steps of zoom, a clean digital picture and the camera-drone OSD. No FPV
		// camera shake (the gimbal absorbs it) and no uptilt switch.
		private static void BuildCamera(FpvDroneType type, Transform mount, FpvVideoProfile videoProfile)
		{
			var cameraObject = new GameObject("Gimbal Camera", typeof(Camera), typeof(AudioListener));
			cameraObject.tag = "MainCamera";
			Transform cameraTransform = cameraObject.transform;
			cameraTransform.SetParent(mount, false);
			cameraTransform.localPosition = new Vector3(0f, -0.045f, 0.16f);

			var camera = cameraObject.GetComponent<Camera>();
			camera.fieldOfView = type.CameraFieldOfView;
			camera.nearClipPlane = 0.05f;
			camera.farClipPlane = 5000f;

			var gimbalMotor = new GameObject("Gimbal Audio", typeof(AudioSource));
			gimbalMotor.transform.SetParent(cameraTransform, false);
			var gimbalAudio = gimbalMotor.GetComponent<AudioSource>();
			gimbalAudio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO}/FpvCameraServo.ogg");
			gimbalAudio.playOnAwake = false;
			gimbalAudio.loop = true;
			gimbalAudio.spatialBlend = 0f;
			gimbalAudio.volume = 0.25f;

			var gimbal = cameraObject.AddComponent<FpvGimbal>();
			SetReference(gimbal, "_motorAudio", gimbalAudio);
			var zoom = cameraObject.AddComponent<FpvCameraZoom>();
			var zoomObject = new SerializedObject(zoom);
			zoomObject.FindProperty("_wideFieldOfView").floatValue = type.CameraFieldOfView;
			zoomObject.ApplyModifiedPropertiesWithoutUndo();

			var video = cameraObject.AddComponent<FpvVideoCamera>();
			SetReference(video, "_shader", AssetDatabase.LoadAssetAtPath<Shader>(VIDEO_SHADER_PATH));
			SetReference(video, "_profile", videoProfile);
			SetInt(video, "_volumeLayer", VOLUME_LAYER);
			cameraObject.AddComponent<FpvLensRain>();

			var osd = cameraObject.AddComponent<FpvOsdCamera>();
			SetReference(osd, "_osdPrefab", AssetDatabase.LoadAssetAtPath<Canvas>(OSD_PREFAB_PATH));
			SetInt(osd, "_osdLayer", OSD_LAYER);
			cameraObject.AddComponent<FpvOsdFlightSource>();
		}

		// The FPV motor loop played lower and narrower: four large, slow propellers with a softer spool-up.
		private static void AddAudio(GameObject root)
		{
			var engine = new GameObject("Engine Audio", typeof(AudioSource));
			engine.transform.SetParent(root.transform, false);
			var engineSource = engine.GetComponent<AudioSource>();
			engineSource.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO}/FpvMotorLoop.ogg");
			engineSource.loop = true;
			engineSource.playOnAwake = false;
			engineSource.spatialBlend = 1f;
			engineSource.dopplerLevel = 0f;
			engineSource.rolloffMode = AudioRolloffMode.Logarithmic;
			engineSource.minDistance = 1f;
			engineSource.maxDistance = 250f;

			var motorAudio = new SerializedObject(root.AddComponent<FpvMotorAudio>());
			motorAudio.FindProperty("_audioSource").objectReferenceValue = engineSource;
			motorAudio.FindProperty("_minVolume").floatValue = 0.25f;
			motorAudio.FindProperty("_maxVolume").floatValue = 0.7f;
			motorAudio.FindProperty("_minPitch").floatValue = 0.55f;
			motorAudio.FindProperty("_maxPitch").floatValue = 0.8f;
			motorAudio.FindProperty("_spoolUpDuration").floatValue = 2f;
			motorAudio.ApplyModifiedPropertiesWithoutUndo();

			var collisionSource = root.AddComponent<AudioSource>();
			collisionSource.playOnAwake = false;
			collisionSource.spatialBlend = 1f;
			collisionSource.minDistance = 1f;
			collisionSource.maxDistance = 150f;

			var collisionAudio = root.AddComponent<FpvCollisionAudio>();
			SetReference(collisionAudio, "_audioSource", collisionSource);
			SetReference(collisionAudio, "_touchClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO}/FpvTouch.ogg"));
			SetReference(collisionAudio, "_hitClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO}/FpvHit.ogg"));
		}

		private static void SetReference(Object target, string property, Object value)
		{
			var serialized = new SerializedObject(target);
			serialized.FindProperty(property).objectReferenceValue = value;
			serialized.ApplyModifiedPropertiesWithoutUndo();
		}

		private static void SetInt(Object target, string property, int value)
		{
			var serialized = new SerializedObject(target);
			serialized.FindProperty(property).intValue = value;
			serialized.ApplyModifiedPropertiesWithoutUndo();
		}
	}
}
