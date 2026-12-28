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

		protected override void OnEnable()
		{
			// They are what is seen then, not what was built from them.
			if (Application.isPlaying || !Unpacked)
			{
				base.OnEnable();
			}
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

		protected override void OnDisable()
		{
			PutOut();
			base.OnDisable();
		}

		protected override void OnDestroy()
		{
			PutOut();
			base.OnDestroy();
		}

		protected override void OnLookStood(GameObject root)
		{
			// In the editor all of it at once, so a picture taken now shows it lit.
			if (!Application.isPlaying)
			{
				PutOut();
				Light(true);
				return;
			}
			root.AddComponent<DungeonSightSwitch>().Take(this);
		}

		private void Light(bool whole)
		{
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
					lamps = new DungeonLamps(layout, transform, this);
				}
			}
			if (lamps == null)
			{
				return;
			}
			long until = Stopwatch.GetTimestamp() + (long)(Budget * 0.001 * Stopwatch.Frequency);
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
	}
}
