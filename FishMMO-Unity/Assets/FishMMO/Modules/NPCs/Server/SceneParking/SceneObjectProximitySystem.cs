using System;
using FishMMO.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.SceneParking
{
	/// <summary>
	/// Decides which parked scene-placed objects wake and which live ones park, from where the players are.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Runs once per pass, when the engine side has refreshed the shared viewer feed and set
	/// <see cref="SceneObjectParkingState.PassDue"/>. It writes two queues the engine side drains under its own budgets:
	/// </para>
	/// <list type="bullet">
	/// <item><b>Wake</b>: every parked object within <see cref="SceneObjectParkingSettings.WakeCells"/> observer cells of a
	/// player, nearest first. Each player looks at the (2 x reach + 1) squared cells around it, so the cost follows players,
	/// not objects.</item>
	/// <item><b>Park</b>: every live object no player has been within <see cref="SceneObjectParkingSettings.ParkCells"/> cells
	/// of for <see cref="SceneObjectParkingSettings.ParkDelaySeconds"/>. The engine side still asks the object whether it is at
	/// rest.</item>
	/// </list>
	/// <para>
	/// Nothing parks while <see cref="SceneObjectParkingState.ViewersKnown"/> is false. Core data only, and nothing is
	/// allocated: the queues and marks are arrays sized once.
	/// </para>
	/// </remarks>
	public sealed class SceneObjectProximitySystem : GameSystem
	{
		/// <inheritdoc />
		public override SystemPhase Phase => SystemPhase.Input;

		/// <inheritdoc />
		public override void Update(FishMMO.Core.World world, in TickContext tick)
		{
			if (!world.TryGetResource(out SceneObjectParkingState state) || !state.PassDue)
			{
				return;
			}
			state.PassDue = false;
			RunPass(state);
		}

		/// <summary>One pass over the given state; the rule, callable without a scheduler.</summary>
		/// <param name="state">The parking state.</param>
		public static void RunPass(SceneObjectParkingState state)
		{
			state.Passes++;
			state.WakeCount = 0;
			state.ParkCount = 0;
			int unsorted = 0;
			SceneObjectParkingSettings rules = state.Settings;
			int cellSize = rules.GridCellSize;
			bool known = state.ViewersKnown;
			ViewerFeed feed = state.Feed;
			for (int v = 0; v < feed.Count; v++)
			{
				ViewerPoint viewer = feed.Points[v];
				int cx = SceneObjectParkingRules.GridCell(viewer.X, cellSize);
				int cz = SceneObjectParkingRules.GridCell(viewer.Z, cellSize);
				unsorted = CollectWakes(state, cx, cz, viewer.Partition, rules.WakeCells, unsorted);
				if (known)
				{
					MarkNear(state, cx, cz, viewer.Partition, rules.ParkCells);
				}
			}
			OrderNearestFirst(state, unsorted);
			if (known)
			{
				QueueParks(state);
			}
		}

		private static int CollectWakes(SceneObjectParkingState state, int cx, int cz, int partition, int reach, int count)
		{
			SceneObjectCellIndex parked = state.Parked;
			if (parked.Count == 0)
			{
				return count;
			}
			for (int dx = -reach; dx <= reach; dx++)
			{
				for (int dz = -reach; dz <= reach; dz++)
				{
					int distance = Math.Max(Math.Abs(dx), Math.Abs(dz));
					for (int slot = parked.First(cx + dx, cz + dz, partition); slot != SceneObjectCellIndex.None; slot = parked.Next(slot))
					{
						if (state.QueuedOnPass[slot] == state.Passes)
						{
							int at = state.QueueIndex[slot];
							if (distance < state.Unsorted[at].CellDistance)
							{
								state.Unsorted[at].CellDistance = distance;
							}
							continue;
						}
						state.QueuedOnPass[slot] = state.Passes;
						state.QueueIndex[slot] = count;
						state.Unsorted[count++] = new SceneObjectWake { Entity = state.SlotEntities[slot], Slot = slot, CellDistance = distance };
					}
				}
			}
			return count;
		}

		private static void MarkNear(SceneObjectParkingState state, int cx, int cz, int partition, int reach)
		{
			SceneObjectCellIndex live = state.Live;
			if (live.Count == 0)
			{
				return;
			}
			for (int dx = -reach; dx <= reach; dx++)
			{
				for (int dz = -reach; dz <= reach; dz++)
				{
					for (int slot = live.First(cx + dx, cz + dz, partition); slot != SceneObjectCellIndex.None; slot = live.Next(slot))
					{
						state.NearOnPass[slot] = state.Passes;
					}
				}
			}
		}

		/// <summary>A counting sort on the cell distance (a handful of values), so ordering allocates nothing.</summary>
		private static void OrderNearestFirst(SceneObjectParkingState state, int count)
		{
			int[] starts = state.DistanceCounts;
			int last = starts.Length - 1;
			Array.Clear(starts, 0, starts.Length);
			for (int i = 0; i < count; i++)
			{
				starts[Math.Min(state.Unsorted[i].CellDistance, last)]++;
			}
			int running = 0;
			for (int d = 0; d < starts.Length; d++)
			{
				int n = starts[d];
				starts[d] = running;
				running += n;
			}
			for (int i = 0; i < count; i++)
			{
				SceneObjectWake wake = state.Unsorted[i];
				state.WakeQueue[starts[Math.Min(wake.CellDistance, last)]++] = wake;
			}
			state.WakeCount = count;
		}

		private static void QueueParks(SceneObjectParkingState state)
		{
			Table table = state.LiveTable;
			if (table == null || table.Count == 0)
			{
				return;
			}
			Span<SceneObjectSlot> slots = table.Column<SceneObjectSlot>();
			Span<LiveSceneObject> live = table.Column<LiveSceneObject>();
			ReadOnlySpan<Entity> entities = table.Entities;
			float delay = state.Settings.ParkDelaySeconds;
			for (int i = 0; i < slots.Length; i++)
			{
				if (state.NearOnPass[slots[i].Id] == state.Passes)
				{
					live[i].FarSeconds = 0f;
					continue;
				}
				live[i].FarSeconds += state.PassSeconds;
				if (live[i].FarSeconds >= delay)
				{
					state.ParkQueue[state.ParkCount++] = entities[i];
				}
			}
		}
	}
}
