using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A dungeon standing in a scene: a <see cref="ModularBuilding"/> that also lights itself, on the client, from the fires of
	/// its own plan (<see cref="DungeonLamps"/>) and draws only the rooms that can be seen (<see cref="DungeonSightSwitch"/>).
	/// Nothing of either is saved.
	/// </summary>
	public sealed class DungeonBuilding : ModularBuilding
	{
		/// <summary>The child its pieces stand under while they are changed by hand.</summary>
		public const string HandName = "By Hand";

		public DungeonLayout Layout => Design as DungeonLayout;

		/// <summary>Whether its pieces stand in the scene as separate prefabs, to be changed by hand.</summary>
		public bool Unpacked => transform.Find(HandName) != null;

		/// <summary>One stands in play, with its design; and one is being taken down.</summary>
		public static event System.Action<DungeonBuilding> Stood, Fell;

		private DungeonFlood flood;
		private List<DungeonLake> lakes = new List<DungeonLake>();
		private List<DungeonPit> pits = new List<DungeonPit>();
#if !UNITY_SERVER || UNITY_EDITOR
		private DungeonDepths depths;
		private DungeonWonders wonders;
#endif
		private GameObject lifts, platforms;
		private byte[] filledPlan;

		/// <summary>The water it stands in, or null for a dry one.</summary>
		public DungeonFlood Flood => flood;

		protected override void OnEnable()
		{
			// They are what is seen then, not what was built from them.
			if (Application.isPlaying || !Unpacked)
			{
				base.OnEnable();
			}
			Fill();
			if (Application.isPlaying)
			{
				Stood?.Invoke(this);
			}
		}

		/// <summary>Lets its water in and stands up its lifts, when its plan has any: on the server and the client alike, from the same plan.</summary>
		private void Fill()
		{
			DungeonLayout layout = Layout;
			byte[] plan = layout != null ? layout.PlanBytes : null;
			if (plan == filledPlan)
			{
				return;
			}
			Drain();
			filledPlan = plan;
			if (plan == null || plan.Length == 0)
			{
				return;
			}
			DungeonPlan read = layout.Plan;
			if (!Hollow)
			{
				lifts = DungeonPillars.Stand(read, layout, transform, SolidLayer);
				platforms = DungeonPlatforms.Stand(read, layout, transform, SolidLayer);
			}
			DungeonKit kit = layout.DungeonKits.Count > 0 ? layout.DungeonKits[0] : null;
			Shader shader = null;
#if !UNITY_SERVER || UNITY_EDITOR
			Shader stone = kit != null && kit.Shared != null ? kit.Shared.shader : null;
			depths = DungeonDepths.Stand(read, transform, stone);
			wonders = DungeonWonders.Of(read, layout.Sculpts, transform, stone);
#endif
#if !UNITY_SERVER || UNITY_EDITOR
			shader = stone != null ? stone.GetDependency("StillWater") : null;
#endif
			lakes = DungeonLake.Of(read, transform.localToWorldMatrix, shader);
			lakes.ForEach(lake => lake.Stand(gameObject.scene));
			pits = DungeonPit.Of(read, transform.localToWorldMatrix);
			pits.ForEach(pit => pit.Open(gameObject.scene));
			if (read.Settings == null || !(read.Settings.Flood > 0f))
			{
				return;
			}
			flood = DungeonFlood.Of(read, transform.localToWorldMatrix, kit != null ? kit.Air : DungeonAir.Still, shader);
			flood?.Stand(gameObject.scene);
		}

		private static void Remove(ref GameObject made)
		{
			if (made != null)
			{
				if (Application.isPlaying)
				{
					Destroy(made);
				}
				else
				{
					DestroyImmediate(made);
				}
			}
			made = null;
		}

		private void Drain()
		{
			flood?.Drain();
			flood = null;
			lakes.ForEach(lake => lake.Drain());
			lakes.Clear();
			pits.ForEach(pit => pit.Close());
			pits.Clear();
			filledPlan = null;
#if !UNITY_SERVER || UNITY_EDITOR
			depths?.Clear();
			depths = null;
			wonders?.Clear();
			wonders = null;
#endif
			Remove(ref lifts);
			Remove(ref platforms);
		}

#if !UNITY_SERVER || UNITY_EDITOR
		/// <summary>How long a frame may work on the light, in milliseconds: a step more may follow the last that fits.</summary>
		private const double Budget = 1.5;

		private DungeonLamps lamps;
		private DungeonLayout lit;
		private byte[] litPlan;

		/// <summary>Without its own light and air, in whatever light the scene has: to be looked at from outside. Set before it is woken.</summary>
		public bool Plain { get; set; }

		/// <summary>Its light, or null before it is begun.</summary>
		public DungeonLamps Lamps => lamps;

		/// <summary>Puts out or lights one of its fires (<see cref="DungeonLamps.Flames"/>).</summary>
		public void SetLight(int flame, bool on) => lamps?.SetLight(flame, on);

		/// <summary>Lets light and sight through one of the plan's doors, or stops them (<see cref="DungeonLamps.SetDoor"/>).</summary>
		public void SetDoor(int door, bool open) => lamps?.SetDoor(door, open);

		protected override void Update()
		{
			base.Update();
			Light(!Application.isPlaying);
		}

		protected override void OnLookStood(GameObject root)
		{
			// In the editor all of it at once, so a picture taken now shows it lit.
			if (!Application.isPlaying)
			{
				if (Stream != null)
				{
					Stream.Whole = true;
				}
				PutOut();
				Light(true);
				return;
			}
			sight = root.AddComponent<DungeonSightSwitch>();
			sight.Take(this);
			if (Stream != null)
			{
				Stream.Seen = sight.Sees;
			}
		}

		private DungeonSightSwitch sight;

		protected override void OnPartStood(int group, Renderer renderer)
		{
			uint painted = Layout != null ? Layout.PaintedOf(group) : 0u;
			if (painted != 0u && renderer is MeshRenderer mesh)
			{
				mesh.SetShaderUserValue(painted);
			}
			if (sight != null)
			{
				sight.Add(group, renderer);
			}
		}

		protected override bool Focus(out Vector3 eye, out Vector3 body)
		{
			bool seen = base.Focus(out eye, out body);
			if (Application.isPlaying && DungeonSightSwitch.Player != null)
			{
				body = DungeonSightSwitch.Player.position;
				eye = seen ? eye : body;
				return true;
			}
			return seen;
		}

		private void Light(bool whole)
		{
			Fill();
			long until = Stopwatch.GetTimestamp() + (long)(Budget * 0.001 * Stopwatch.Frequency);
			Vector3 from = Vector3.zero;
			if (wonders != null && !whole && Focus(out Vector3 eye, out Vector3 _))
			{
				from = transform.InverseTransformPoint(eye);
			}
			while (wonders != null && wonders.Step(from, whole, Stream) && (whole || Stopwatch.GetTimestamp() < until))
			{
			}
			if (Plain)
			{
				return;
			}
			DungeonLayout layout = Layout;
			byte[] plan = layout != null ? layout.PlanBytes : null;
			if (layout != lit || plan != litPlan)
			{
				PutOut();
				lit = layout;
				litPlan = plan;
				if (plan != null && plan.Length > 0)
				{
					lamps = new DungeonLamps(layout, transform, this) { Flood = flood };
				}
			}
			if (lamps == null)
			{
				return;
			}
			until = Stopwatch.GetTimestamp() + (long)(Budget * 0.001 * Stopwatch.Frequency);
			while (lamps.Step() && (whole || Stopwatch.GetTimestamp() < until))
			{
			}
			lamps.Refresh();
		}

		private void PutOut()
		{
			lamps?.Release();
			lamps = null;
			lit = null;
			litPlan = null;
		}
#endif

		protected override void OnDisable()
		{
			Fell?.Invoke(this);
#if !UNITY_SERVER || UNITY_EDITOR
			PutOut();
#endif
			Drain();
			base.OnDisable();
		}

		protected override void OnDestroy()
		{
#if !UNITY_SERVER || UNITY_EDITOR
			PutOut();
#endif
			Drain();
			base.OnDestroy();
		}
	}
}
