using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Every settlement's watch on one server: the wards (<see cref="TownWard"/>) by scene instance and id, their guards,
	/// and the once-a-second pass over the characters they are after. Owned by the <see cref="AIBrainHost"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Cheap by construction.</b> Membership changes only at spawn and despawn. The pass visits only wards that are after
	/// somebody (<see cref="active"/>), once per <see cref="TownWatchRules.WatchInterval"/>, so a quiet server pays one
	/// float add per tick. Alarms are raised by events — a hit on a ward member, a guard engaging — never by scanning brains.
	/// </para>
	/// <para>
	/// The responders come from the ward's own guard list rather than a spatial query over every brain: a town has a dozen
	/// guards, the alarm wants the nearest few of exactly those, and the list works whether or not the brain tier tables
	/// exist. Parked guards are not in the world and not on the list, so only awake guards answer.
	/// </para>
	/// </remarks>
	public sealed class TownWatch
	{
		/// <summary>
		/// Wanted records across every watch in the process: the harm rule's fast path (<see cref="TownWatchHarmRelation"/>)
		/// answers "undecided" without a lookup while nobody anywhere is wanted.
		/// </summary>
		internal static int LiveWanted;

		/// <summary>Wards by scene instance (its raw handle: two copies of a scene are two towns) and id within it.</summary>
		private readonly Dictionary<(ulong Scene, int Ward), TownWard> wards = new Dictionary<(ulong Scene, int Ward), TownWard>();
		private readonly List<TownWard> active = new List<TownWard>();
		private float sinceLastPass;

		/// <summary>The watch clock: seconds of ticks since the watch started.</summary>
		public double Now { get; private set; }

		/// <summary>Wards with at least one member.</summary>
		public int WardCount => wards.Count;

		/// <summary>Ward <paramref name="wardId"/> of scene instance <paramref name="sceneHandle"/>, if any NPC of it is in the world.</summary>
		public bool TryGetWard(ulong sceneHandle, int wardId, out TownWard ward) => wards.TryGetValue((sceneHandle, wardId), out ward);

		/// <summary>
		/// Puts a spawned NPC on its ward's books, making the ward when it is the first: a guard joins the responders, anyone
		/// else counts as a member the watch protects.
		/// </summary>
		/// <param name="brain">The NPC's brain.</param>
		/// <param name="sceneHandle">The NPC's scene instance (its raw handle).</param>
		/// <param name="settings">The spawner's ward.</param>
		/// <returns>The ward.</returns>
		internal TownWard Join(AIController brain, ulong sceneHandle, NPCWardSettings settings)
		{
			(ulong, int) key = (sceneHandle, settings.WardId);
			if (!wards.TryGetValue(key, out TownWard ward))
			{
				ward = new TownWard(this, sceneHandle, settings.WardId, settings.WardName, settings.Centre, settings.Radius);
				wards.Add(key, ward);
			}
			ward.Add(brain, TownWatchRules.IsGuardDuty(settings.Duty));
			return ward;
		}

		/// <summary>Takes an NPC off its ward's books; a ward with nobody left in the world is dropped with its wanted list.</summary>
		internal void Leave(AIController brain, TownWard ward)
		{
			if (ward == null)
			{
				return;
			}
			ward.Remove(brain);
			if (ward.MemberCount <= 0)
			{
				ward.ForgetAll();
				wards.Remove((ward.SceneHandle, ward.Id));
			}
		}

		/// <summary>Puts a ward that is after somebody on the pass.</summary>
		internal void Activate(TownWard ward)
		{
			if (!ward.OnPass)
			{
				ward.OnPass = true;
				active.Add(ward);
			}
		}

		/// <summary>
		/// One network tick: advances the clock and, once per <see cref="TownWatchRules.WatchInterval"/>, lets every ward that
		/// is after somebody look for them, forget them, or send more guards.
		/// </summary>
		/// <param name="tickDelta">Seconds per network tick.</param>
		public void Tick(float tickDelta)
		{
			Now += tickDelta;
			sinceLastPass += tickDelta;
			if (sinceLastPass < TownWatchRules.WatchInterval)
			{
				return;
			}
			float elapsed = sinceLastPass;
			sinceLastPass = 0f;

			for (int i = active.Count - 1; i >= 0; i--)
			{
				TownWard ward = active[i];
				if (ward.Wanted.Count > 0)
				{
					ward.Pass(elapsed);
				}
				if (ward.Wanted.Count == 0)
				{
					ward.OnPass = false;
					int last = active.Count - 1;
					active[i] = active[last];
					active.RemoveAt(last);
				}
			}
		}

		/// <summary>
		/// Forgets everyone ward <paramref name="wardId"/> of scene instance <paramref name="sceneHandle"/> is after: its
		/// settlement changed hands, and whoever the old holders wanted is no business of the new ones. The ward itself stays
		/// while any member is in the world; its pass drops it from the active list once its wanted list is empty.
		/// </summary>
		/// <param name="sceneHandle">The scene instance (its raw handle).</param>
		/// <param name="wardId">The ward's id within it.</param>
		/// <returns>True when the ward was in the world.</returns>
		public bool ForgetWard(ulong sceneHandle, int wardId)
		{
			if (!wards.TryGetValue((sceneHandle, wardId), out TownWard ward))
			{
				return false;
			}
			ward.ForgetAll();
			return true;
		}

		/// <summary>Drops every ward and wanted record (the host stopping).</summary>
		public void Clear()
		{
			foreach (TownWard ward in wards.Values)
			{
				ward.ForgetAll();
			}
			wards.Clear();
			active.Clear();
			sinceLastPass = 0f;
		}
	}
}
