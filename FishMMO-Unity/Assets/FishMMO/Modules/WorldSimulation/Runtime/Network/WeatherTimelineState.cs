using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using WeatherTimelineComponentFlags = FishMMO.Shared.Weather.WeatherTimelineComponent.WeatherTimelineComponentFlags;

namespace FishMMO.Shared.Weather
{
	/// <summary>
	/// Carries a scene's <see cref="WeatherTimeline"/> to every client in it (<see cref="WeatherTimelineComponent"/>): what a
	/// person did to its weather (the storms started by hand, the air added, the director's switch) and where and when the
	/// scene is, for the driver.
	/// </summary>
	/// <remarks>
	/// <para>
	/// One per world scene instance, spawned by the server's weather host when the scene opens and gone with it. Every client
	/// in the scene receives it wherever it stands (the prefab has no interest object of its own: only the scene decides), and
	/// a client entering later reads the timeline its spawn carries. Nothing of the scene's own weather is in it: its storms
	/// and ground are worked out from the world clock on every side (<see cref="StormSchedule"/>, <see cref="GroundCover"/>).
	/// </para>
	/// <para>
	/// It replaces the three weather messages: the whole timeline sent to an arriving character, the delta of each batch of
	/// edits, and the client's request for the whole timeline after a gap in the deltas.
	/// <see cref="WeatherTimeline.Revision"/> is a member, so it still moves once per batch on every side.
	/// </para>
	/// <para>
	/// Where and when the scene is (<see cref="WeatherTimeline.WorldSecondsAtTick"/> and the rest) is written once, with the
	/// spawn: the driver reads the world clock once it has an anchor, and the place never moves.
	/// </para>
	/// </remarks>
	public class WeatherTimelineState : NucleusBehaviour<WeatherTimelineComponent>
	{
		/// <summary>
		/// Client: a scene's weather arrived (<see cref="ulong.MaxValue"/>: the whole timeline) or changed (the members named
		/// by the flags). Read it with <see cref="ReadTimeline"/> or <see cref="ReadChanges"/>, inside
		/// the call: a collection's changes are valid only there.
		/// </summary>
		public static event Action<WeatherTimelineState, ulong> Received;

		/// <summary>The server's cells as the member holds them, gathered before the ones the timeline no longer holds are dropped.</summary>
		private static readonly List<ushort> cellScratch = new List<ushort>();

		/// <summary>
		/// Held while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, Vector3, Quaternion)"/> rents the
		/// prefab, so the timeline written before <see cref="PersistentPool.Spawn"/> rides the spawn.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>The revision the component carries: the server's, as of its last batch of edits.</summary>
		public uint Revision => base.Component != null ? base.Component.Revision.Value : 0u;

		/// <summary>Links this behaviour's own system, before its base <c>Awake</c>, so every peer chooses alike.</summary>
		protected override void Awake()
		{
			TrySetSystemLink(SystemLink.Self);
			base.Awake();
		}

		/// <summary>The scene this weather is of, on this peer.</summary>
		/// <param name="scene">The scene, or default.</param>
		/// <returns>True when the scene is loaded here.</returns>
		public bool TryGetScene(out Scene scene)
		{
			scene = default;
			return base.NetworkSystem != null && NetworkScenes.TryGetScene(base.CoreManager, base.NetworkSystem.SceneHandle, out scene);
		}

		#region Server

		/// <summary>Server: writes the whole timeline, the spawn's opening values.</summary>
		/// <param name="timeline">The scene's timeline.</param>
		public void Write(WeatherTimeline timeline)
		{
			WeatherTimelineComponent component = base.Component;
			if (component == null || timeline == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Revision.Value = timeline.Revision;
			component.Seed.Value = timeline.Seed;
			component.SceneMode.Value = (byte)timeline.SceneMode;
			component.Director.Value = timeline.Director;
			component.AreaX.Value = timeline.Area.x;
			component.AreaZ.Value = timeline.Area.y;
			component.AreaWidth.Value = timeline.Area.width;
			component.AreaDepth.Value = timeline.Area.height;
			component.Driver.Value = timeline.Driver;
			component.WorldSecondsAtTick.Value = timeline.WorldSecondsAtTick;
			component.WorldSecondsTick.Value = timeline.WorldSecondsTick;
			component.LatitudeDegrees.Value = timeline.LatitudeDegrees;
			component.LongitudeDegrees.Value = timeline.LongitudeDegrees;
			WriteAir(timeline);
			for (int i = 0; i < timeline.Cells.Count; ++i)
			{
				WriteCell(timeline.Cells[i]);
			}
			RemoveCells(timeline);
		}

		/// <summary>
		/// Server: writes a storm someone started, steered or retired. The schedule's own storms are never written: every
		/// side works them out.
		/// </summary>
		/// <param name="cell">The cell as the timeline now holds it.</param>
		public void WriteCell(in StormCell cell)
		{
			WeatherTimelineComponent component = base.Component;
			if (component == null || StormSchedule.IsScheduled(cell.ID) || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Cells[cell.ID] = cell;
		}

		/// <summary>
		/// Server: drops the storms the timeline no longer holds (pruned once dead and remembered by the ground), so a client
		/// entering later is not handed them. A client already in the scene prunes them itself.
		/// </summary>
		/// <param name="timeline">The scene's timeline.</param>
		public void RemoveCells(WeatherTimeline timeline)
		{
			WeatherTimelineComponent component = base.Component;
			if (component == null || timeline == null || component.Cells.Count == 0 || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			cellScratch.Clear();
			foreach (KeyValuePair<ushort, StormCell> entry in component.Cells)
			{
				if (!timeline.TryGetCell(entry.Key, out _))
				{
					cellScratch.Add(entry.Key);
				}
			}
			for (int i = 0; i < cellScratch.Count; ++i)
			{
				component.Cells.Remove(cellScratch[i]);
			}
			cellScratch.Clear();
		}

		/// <summary>
		/// Server: writes the air added at runtime and the entries it replaced. The timeline appends the entry it replaces
		/// and drops its oldest (<see cref="WeatherTimeline.ReplaceAir"/>); the member does the same, so a change carries the
		/// entries that moved rather than the whole history.
		/// </summary>
		/// <param name="timeline">The scene's timeline.</param>
		public void WriteAir(WeatherTimeline timeline)
		{
			WeatherTimelineComponent component = base.Component;
			if (component == null || timeline == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Air.Value = timeline.Air;
			NetworkListMember<AirOffsetEntry> history = component.AirHistory;
			List<AirOffsetEntry> entries = timeline.AirHistory;
			int dropped = 0;
			while (dropped < history.Count && !StartsWith(entries, history, dropped))
			{
				++dropped;
			}
			for (int i = 0; i < dropped; ++i)
			{
				history.RemoveAt(0);
			}
			for (int i = history.Count; i < entries.Count; ++i)
			{
				history.Add(entries[i]);
			}
		}

		/// <summary>Server: writes the director's switch.</summary>
		/// <param name="director">Whether the scene makes storms of its own.</param>
		public void WriteDirector(bool director)
		{
			WeatherTimelineComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Director.Value = director;
		}

		/// <summary>Server: writes the revision a batch of edits moved the timeline to.</summary>
		/// <param name="revision">The timeline's revision.</param>
		public void WriteRevision(uint revision)
		{
			WeatherTimelineComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Revision.Value = revision;
		}

		/// <summary>Whether <paramref name="history"/> from <paramref name="start"/> on is how <paramref name="entries"/> begins.</summary>
		private static bool StartsWith(List<AirOffsetEntry> entries, NetworkListMember<AirOffsetEntry> history, int start)
		{
			int count = history.Count - start;
			if (count > entries.Count)
			{
				return false;
			}
			for (int i = 0; i < count; ++i)
			{
				if (!StormSchedule.SameAir(history[start + i], entries[i]))
				{
					return false;
				}
			}
			return true;
		}

		#endregion

		#region Client

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reads the timeline the spawn carried at once: it
		/// arrives before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				Received?.Invoke(this, ulong.MaxValue);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client passes on what arrived from the wire (<see cref="MemberChangeDirection.Read"/>): the whole timeline or the
		/// members that changed. A scene server's timeline is the timeline, and a server raises nothing.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			Received?.Invoke(this, memberFlags);
		}

		/// <summary>
		/// Client: replaces <paramref name="timeline"/> with the whole timeline the component carries (the server's full
		/// timeline).
		/// </summary>
		/// <param name="timeline">The client's timeline of the scene.</param>
		/// <param name="sceneName">The scene's name.</param>
		public void ReadTimeline(WeatherTimeline timeline, string sceneName)
		{
			WeatherTimelineComponent component = base.Component;
			if (component == null || timeline == null)
			{
				return;
			}
			timeline.Edits++;
			timeline.SceneName = sceneName ?? string.Empty;
			timeline.Revision = component.Revision.Value;
			timeline.Seed = component.Seed.Value;
			timeline.SceneMode = (WeatherSceneMode)component.SceneMode.Value;
			timeline.Cells.Clear();
			foreach (KeyValuePair<ushort, StormCell> entry in component.Cells)
			{
				timeline.Cells.Add(entry.Value);
			}
			ReadAir(component, timeline);
			timeline.Generation++;
			timeline.Director = component.Director.Value;
			timeline.Area = new Rect(component.AreaX.Value, component.AreaZ.Value, component.AreaWidth.Value, component.AreaDepth.Value);
			timeline.Driver = component.Driver.Value;
			timeline.WorldSecondsAtTick = component.WorldSecondsAtTick.Value;
			timeline.WorldSecondsTick = component.WorldSecondsTick.Value;
			timeline.LatitudeDegrees = component.LatitudeDegrees.Value;
			timeline.LongitudeDegrees = component.LongitudeDegrees.Value;
		}

		/// <summary>
		/// Client: applies the members that changed to <paramref name="timeline"/>, as the delta did: storms started by hand,
		/// steered or retired, the air, the director's switch and the revision.
		/// </summary>
		/// <param name="timeline">The client's timeline of the scene.</param>
		/// <param name="memberFlags">The members that changed.</param>
		/// <param name="newCells">Filled with the storms this client had never seen, to announce; may be null.</param>
		/// <returns>True when the director's switch changed: the scene's own storms start or stop.</returns>
		public bool ReadChanges(WeatherTimeline timeline, ulong memberFlags, List<StormCell> newCells)
		{
			WeatherTimelineComponent component = base.Component;
			if (component == null || timeline == null)
			{
				return false;
			}
			timeline.Edits++;
			timeline.Revision = component.Revision.Value;
			if ((memberFlags & (ulong)WeatherTimelineComponentFlags.Cells) != 0)
			{
				IReadOnlyList<NetworkDictionaryChange<ushort, StormCell>> changes = component.Cells.Changes;
				if (changes.Count > 0)
				{
					for (int i = 0; i < changes.Count; ++i)
					{
						NetworkDictionaryChange<ushort, StormCell> change = changes[i];
						// A removal is the server's prune, which this client makes on its own.
						if (change.Operation != NetworkDictionaryOperation.Set)
						{
							continue;
						}
						if (newCells != null && !timeline.TryGetCell(change.Key, out _))
						{
							newCells.Add(change.Value);
						}
						timeline.UpsertCell(change.Value);
					}
				}
				else
				{
					// Read whole (no operations named): every storm the server holds, none announced.
					foreach (KeyValuePair<ushort, StormCell> entry in component.Cells)
					{
						timeline.UpsertCell(entry.Value);
					}
				}
			}
			if ((memberFlags & (ulong)(WeatherTimelineComponentFlags.Air | WeatherTimelineComponentFlags.AirHistory)) != 0)
			{
				ReadAir(component, timeline);
			}
			bool directorChanged = false;
			if ((memberFlags & (ulong)WeatherTimelineComponentFlags.Director) != 0 && timeline.Director != component.Director.Value)
			{
				timeline.Director = component.Director.Value;
				directorChanged = true;
			}
			return directorChanged;
		}

		/// <summary>The air and the entries it replaced, as the server holds them: the same past on every side.</summary>
		private static void ReadAir(WeatherTimelineComponent component, WeatherTimeline timeline)
		{
			timeline.Air = component.Air.Value;
			timeline.AirHistory.Clear();
			IReadOnlyList<AirOffsetEntry> history = component.AirHistory.Values;
			for (int i = 0; i < history.Count; ++i)
			{
				timeline.AirHistory.Add(history[i]);
			}
		}

		#endregion
	}

	/// <summary>
	/// A scene's replicated weather timeline (<see cref="WeatherTimelineState"/>): every client in the scene receives it, and
	/// only the server writes it.
	/// </summary>
	public partial class WeatherTimelineComponent : NetworkComponent,
		IMemberWriteValidator<uint>,
		IMemberWriteValidator<byte>,
		IMemberWriteValidator<bool>,
		IMemberWriteValidator<float>,
		IMemberWriteValidator<double>,
		IMemberWriteValidator<AirOffsetEntry>,
		ICollectionWriteValidator<NetworkDictionaryMember<ushort, StormCell>, Dictionary<ushort, StormCell>>,
		ICollectionWriteValidator<NetworkListMember<AirOffsetEntry>, List<AirOffsetEntry>>
	{
		/// <summary>The timeline's revision (<see cref="WeatherTimeline.Revision"/>), moved once per batch of edits.</summary>
		public readonly NetworkMember<uint> Revision = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The scene's seed (<see cref="WeatherTimeline.Seed"/>).</summary>
		public readonly NetworkMember<uint> Seed = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The scene's <see cref="WeatherSceneMode"/>.</summary>
		public readonly NetworkMember<byte> SceneMode = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The storms started by hand (<see cref="WeatherTimeline.Cells"/> below <see cref="StormSchedule.FirstID"/>), by id.</summary>
		public readonly NetworkDictionaryMember<ushort, StormCell> Cells = new();

		/// <summary>What has been added to the scene's air at runtime (<see cref="WeatherTimeline.Air"/>).</summary>
		public readonly NetworkMember<AirOffsetEntry> Air = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The entries <see cref="Air"/> replaced, oldest first (<see cref="WeatherTimeline.AirHistory"/>).</summary>
		public readonly NetworkListMember<AirOffsetEntry> AirHistory = new();

		/// <summary>Whether the scene makes storms of its own (<see cref="WeatherTimeline.Director"/>).</summary>
		public readonly NetworkMember<bool> Director = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The scene's area (<see cref="WeatherTimeline.Area"/>): its world X.</summary>
		public readonly NetworkMember<float> AreaX = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The scene's area: its world Z.</summary>
		public readonly NetworkMember<float> AreaZ = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The scene's area: its width along X.</summary>
		public readonly NetworkMember<float> AreaWidth = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The scene's area: its depth along Z.</summary>
		public readonly NetworkMember<float> AreaDepth = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Whether the drifting weather field runs in the scene (<see cref="WeatherTimeline.Driver"/>).</summary>
		public readonly NetworkMember<bool> Driver = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>World seconds at <see cref="WorldSecondsTick"/> (<see cref="WeatherTimeline.WorldSecondsAtTick"/>), as the spawn took them.</summary>
		public readonly NetworkMember<double> WorldSecondsAtTick = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The tick <see cref="WorldSecondsAtTick"/> was taken at.</summary>
		public readonly NetworkMember<uint> WorldSecondsTick = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The scene's latitude (<see cref="WeatherTimeline.LatitudeDegrees"/>).</summary>
		public readonly NetworkMember<float> LatitudeDegrees = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The scene's longitude (<see cref="WeatherTimeline.LongitudeDegrees"/>).</summary>
		public readonly NetworkMember<float> LongitudeDegrees = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<byte> networkMember, byte proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<float> networkMember, float proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<double> networkMember, double proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<AirOffsetEntry> networkMember, AirOffsetEntry proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<ushort, StormCell> networkMember, Dictionary<ushort, StormCell> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<AirOffsetEntry> networkMember, List<AirOffsetEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
