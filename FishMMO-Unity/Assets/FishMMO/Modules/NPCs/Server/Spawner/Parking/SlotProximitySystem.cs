using System;
using System.Collections.Generic;
using FishMMO.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// Decides which parked spawn slots wake and which live ones park, from where the players are.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Runs once per pass (<see cref="SlotParkingSettings.PassIntervalSeconds"/>), when the engine side has refreshed the
	/// players and the live slots' positions and set <see cref="SlotParkingState.PassDue"/>. It writes two queues the
	/// engine side drains under its own budgets:
	/// </para>
	/// <list type="bullet">
	/// <item><b>Wake</b>: every parked slot within a player's wake distance (130 m moving, 110 m static), nearest first. The
	/// cost follows players and the grid cells around them, not the number of slots.</item>
	/// <item><b>Park</b>: every live slot that has had no player within its park distance (150 m moving, 125 m static) for
	/// <see cref="SlotParkingSettings.ParkDelaySeconds"/>. The engine side still checks the occupant is idle.</item>
	/// </list>
	/// <para>
	/// Nothing parks while <see cref="SlotParkingState.ViewersKnown"/> is false: an unmeasured "no player near" is never
	/// taken as an answer. The system touches only Core data; no engine object is read here.
	/// </para>
	/// </remarks>
	public sealed class SlotProximitySystem : GameSystem
	{
		/// <inheritdoc />
		public override SystemPhase Phase => SystemPhase.Input;

		private static readonly Comparison<WakeRequest> NearestFirst = (a, b) => a.DistanceSquared.CompareTo(b.DistanceSquared);

		/// <inheritdoc />
		public override void Update(FishMMO.Core.World world, in TickContext tick)
		{
			if (!world.TryGetResource(out SlotParkingState state) || !state.PassDue)
			{
				return;
			}
			state.PassDue = false;
			RunPass(state, world.Tables);
		}

		/// <summary>One pass over the given state; the rule, callable without a scheduler.</summary>
		/// <param name="state">The parking state.</param>
		/// <param name="tables">The world's tables.</param>
		public static void RunPass(SlotParkingState state, TableStorage tables)
		{
			if (tables == null)
			{
				return;
			}
			state.Passes++;
			state.WakeQueue.Clear();
			state.ParkQueue.Clear();
			QueueWakes(state, tables);
			if (state.ViewersKnown)
			{
				QueueParks(state, state.LiveMoving, state.Settings.ParkDistance, state.PassSeconds);
				QueueParks(state, state.LiveStatic, state.Settings.StaticParkDistance, state.PassSeconds);
			}
		}

		private static void QueueWakes(SlotParkingState state, TableStorage tables)
		{
			for (int v = 0; v < state.ViewerCount; v++)
			{
				ViewerPoint viewer = state.ViewerPoints[v];
				Collect(state, tables, state.ParkedMoving, viewer.X, viewer.Z, viewer.Partition, state.Settings.WakeDistance);
				Collect(state, tables, state.ParkedStatic, viewer.X, viewer.Z, viewer.Partition, state.Settings.StaticWakeDistance);
			}
			state.WakeQueue.Sort(NearestFirst);
		}

		private static void Collect(SlotParkingState state, TableStorage tables, SpatialGrid grid, float x, float z, int partition, float radius)
		{
			List<int> hits = state.Hits;
			hits.Clear();
			grid.QueryCircle(x, z, radius, hits, partition);
			for (int i = 0; i < hits.Count; i++)
			{
				int slot = hits[i];
				Entity entity = state.SlotEntities[slot];
				if (!tables.TryGetLocation(entity, out Table table, out int row))
				{
					continue;
				}
				SlotPosition p = table.Column<SlotPosition>()[row];
				float dx = p.X - x, dz = p.Z - z;
				float d2 = dx * dx + dz * dz;
				if (state.QueuedOnPass[slot] == state.Passes)
				{
					int at = state.QueueIndex[slot];
					WakeRequest existing = state.WakeQueue[at];
					if (d2 < existing.DistanceSquared)
					{
						existing.DistanceSquared = d2;
						state.WakeQueue[at] = existing;
					}
					continue;
				}
				state.QueuedOnPass[slot] = state.Passes;
				state.QueueIndex[slot] = state.WakeQueue.Count;
				state.WakeQueue.Add(new WakeRequest { Entity = entity, DistanceSquared = d2 });
			}
		}

		private static void QueueParks(SlotParkingState state, Query live, float parkDistance, float seconds)
		{
			IReadOnlyList<Table> matching = live.Tables;
			for (int t = 0; t < matching.Count; t++)
			{
				Table table = matching[t];
				Span<SpawnSlot> slots = table.Column<SpawnSlot>();
				Span<SlotPosition> positions = table.Column<SlotPosition>();
				Span<LiveSlot> liveSlots = table.Column<LiveSlot>();
				ReadOnlySpan<Entity> entities = table.Entities;
				for (int i = 0; i < slots.Length; i++)
				{
					if (state.Viewers.AnyWithin(positions[i].X, positions[i].Z, parkDistance, slots[i].Partition))
					{
						liveSlots[i].FarSeconds = 0f;
						continue;
					}
					liveSlots[i].FarSeconds += seconds;
					if (liveSlots[i].FarSeconds >= state.Settings.ParkDelaySeconds)
					{
						state.ParkQueue.Add(entities[i]);
					}
				}
			}
		}
	}
}
