using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Celestial;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Everything that lives in buildings, run in one place and only near the camera: wheels and signs that move, doors, and
	/// the lamps, fires and chimneys offered to the game's own site lights. It is made with the first building that has
	/// something for it, on the client only.
	/// </summary>
	/// <remarks>
	/// What moves is a pure function of the shared world clock and its place, so everybody sees the same wheel at the same
	/// angle, and nothing is lost by not moving what nobody sees.
	/// </remarks>
	internal sealed class StructureLife : MonoBehaviour
	{
		/// <summary>How near the camera has to be, metres from the building's edge.</summary>
		private const float LightReach = 95f, MoveReach = 90f, DoorReach = 45f;

		private const float LookEvery = 0.25f;

		private sealed class Home
		{
			public StructureBuilding Building;
			public Vector3 Middle;
			public float Radius;
			public SceneEmitter[] Lights;
			public Mover[] Movers;
			public bool Lit, Moves;
		}

		private struct Mover
		{
			public Transform Part;
			public Renderer[] Seen;
			public Quaternion Rest;
			public Vector3 Axis;
			public MotionKind Kind;
			public float Speed, Angle, Phase;
		}

		private static StructureLife instance;
		private readonly List<Home> homes = new List<Home>();
		private readonly List<StructureDoor> doors = new List<StructureDoor>(), openable = new List<StructureDoor>();
		private Camera eye;
		private float nextLook;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Forget() => instance = null;

		private static StructureLife Instance
		{
			get
			{
				if (instance == null)
				{
					var host = new GameObject("Structure Life") { hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave };
					DontDestroyOnLoad(host);
					instance = host.AddComponent<StructureLife>();
				}
				return instance;
			}
		}

		// ── Who is here ──

		public static void Add(StructureBuilding building)
		{
			Remove(building);
			if (Application.isBatchMode) return;
			StructureLayout layout = building.Layout;
			var home = new Home { Building = building, Lights = new SceneEmitter[layout.Lights.Count] };
			Transform at = building.transform;
			uint place = (uint)(Mathf.RoundToInt(at.position.x) * 73856093 ^ Mathf.RoundToInt(at.position.z) * 19349663);
			for (int i = 0; i < home.Lights.Length; i++)
			{
				SceneEmitter light = layout.Lights[i];
				light.Position = at.TransformPoint(light.Position);
				// Two copies of a house do not flicker together; a glow keeps the bits that say its colour.
				light.Seed ^= place & 0xFFFF0000u;
				home.Lights[i] = light;
			}
			var movers = new List<Mover>();
			for (int i = 0; i < building.Parts.Count && i < layout.Movers.Count; i++)
			{
				StructureMover mover = layout.Movers[i];
				Transform part = building.Parts[i];
				if (part == null || mover.Wind || mover.Kind == MotionKind.Door) continue;
				movers.Add(new Mover
				{
					Part = part, Seen = part.GetComponentsInChildren<Renderer>(true), Rest = Quaternion.Euler(0f, mover.Piece.Yaw, 0f), Axis = mover.Axis.normalized, Kind = mover.Kind, Speed = mover.Speed, Angle = mover.Angle,
					Phase = Mathf.Repeat(part.position.x * 0.137f + part.position.z * 0.191f, 1f),
				});
			}
			home.Movers = movers.ToArray();
			if (home.Lights.Length == 0 && home.Movers.Length == 0) return;
			home.Middle = at.TransformPoint(layout.Bounds.center);
			home.Radius = layout.Bounds.extents.magnitude;
			Instance.homes.Add(home);
			Instance.nextLook = 0f;
		}

		public static void Remove(StructureBuilding building)
		{
			if (instance == null) return;
			for (int i = instance.homes.Count - 1; i >= 0; i--)
			{
				if (instance.homes[i].Building != building) continue;
				if (instance.homes[i].Lit) SceneSiteEmitters.RemoveLights(building);
				instance.homes.RemoveAt(i);
			}
		}

		public static void Add(StructureDoor door) => Instance.doors.Add(door);

		public static void Remove(StructureDoor door)
		{
			if (instance == null) return;
			instance.doors.Remove(door);
			instance.openable.Remove(door);
		}

		// ── A frame ──

		private void Update()
		{
			float now = Time.time;
			if (now >= nextLook)
			{
				nextLook = now + LookEvery;
				Look();
			}
			float seconds = Time.deltaTime;
			for (int i = 0; i < openable.Count; i++) openable[i].Run(now, seconds);
			double world = 0.0;
			bool read = false;
			for (int i = 0; i < homes.Count; i++)
			{
				if (!homes[i].Moves) continue;
				if (!read)
				{
					world = WorldMotion.Seconds;
					read = true;
				}
				Mover[] movers = homes[i].Movers;
				for (int k = 0; k < movers.Length; k++) Move(movers[k], world);
			}
		}

		private void Look()
		{
			if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
			if (eye == null) return;
			Vector3 from = eye.transform.position;
			foreach (Home home in homes)
			{
				float away = Vector3.Distance(from, home.Middle) - home.Radius;
				home.Moves = home.Movers.Length > 0 && away < MoveReach;
				// A little further to go out than to light, so nobody at the edge sees it change back and forth.
				bool lit = home.Lights.Length > 0 && away < (home.Lit ? LightReach + 8f : LightReach);
				if (lit == home.Lit) continue;
				home.Lit = lit;
				if (lit) SceneSiteEmitters.AddLights(home.Building, home.Lights);
				else SceneSiteEmitters.RemoveLights(home.Building);
			}
			openable.Clear();
			foreach (StructureDoor door in doors)
			{
				if ((door.Middle - from).sqrMagnitude < DoorReach * DoorReach) openable.Add(door);
			}
		}

		private static void Move(in Mover mover, double world)
		{
			bool seen = false;
			for (int i = 0; i < mover.Seen.Length && !seen; i++) seen = mover.Seen[i] != null && mover.Seen[i].isVisible;
			if (!seen) return;
			mover.Part.localRotation = mover.Rest * Quaternion.AngleAxis(AngleAt(mover.Kind, mover.Speed, mover.Angle, mover.Phase, world), mover.Axis);
		}

		/// <summary>How far something has turned or swung at a moment of world time, degrees.</summary>
		internal static float AngleAt(MotionKind kind, float speed, float angle, float phase, double world)
		{
			if (kind == MotionKind.Turning) return MillRotor.AngleAt(world, speed / 6f, 0.08f, phase * 360f);
			// Two beats that never meet the same way, and gusts that come and go over half a minute.
			double t = world * speed + phase;
			double swing = 0.72 * System.Math.Sin(6.28318530718 * (t - System.Math.Floor(t))) + 0.28 * System.Math.Sin(6.28318530718 * (t * 0.37 - System.Math.Floor(t * 0.37)));
			double gust = 0.62 + 0.38 * System.Math.Sin(6.28318530718 * (world * 0.031 + phase));
			return (float)(angle * swing * gust);
		}
	}
}
