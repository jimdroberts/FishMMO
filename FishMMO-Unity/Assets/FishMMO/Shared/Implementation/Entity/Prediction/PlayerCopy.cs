using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// One scene copy's players for the part of the tick under way, in the order they joined the schedule: what a piece of
	/// per-copy work walks (<see cref="IPlayerCopyPass"/>, <see cref="PlayerWalkOrder.ByCopy"/>).
	/// </summary>
	/// <remarks>
	/// Gathered anew on the main thread each time it is needed (<see cref="PlayerTickSchedule.GatherCopies"/>) and read-only
	/// after that, so the thread working the copy reads it without a lock. Nothing in it may be kept past the tick.
	/// </remarks>
	public sealed class PlayerCopy
	{
		private IPlayerStepped[] members = new IPlayerStepped[64];
		private int[] places = new int[64];

		/// <summary>The copy they are in; null for the players in no loaded scene.</summary>
		public SceneCopy Copy { get; private set; }

		/// <summary>Its players.</summary>
		public int Count { get; private set; }

		/// <summary>The player at <paramref name="index"/>, 0 to <see cref="Count"/>; null only for a test's stand-in.</summary>
		public CharacterPredictionController this[int index] => members[index] as CharacterPredictionController;

		/// <summary>The schedule's member at <paramref name="index"/>.</summary>
		internal IPlayerStepped Member(int index) => members[index];

		/// <summary>The place of the player at <paramref name="index"/> in the schedule.</summary>
		internal int PlaceOf(int index) => places[index];

		internal void Open(SceneCopy copy)
		{
			Copy = copy;
			Count = 0;
		}

		internal void Add(IPlayerStepped member, int place)
		{
			if (Count == members.Length)
			{
				Array.Resize(ref members, Count * 2);
				Array.Resize(ref places, Count * 2);
			}
			members[Count] = member;
			places[Count++] = place;
		}

		/// <summary>Lets go of the copy and its players.</summary>
		internal void Close()
		{
			Array.Clear(members, 0, Count);
			Count = 0;
			Copy = null;
		}
	}

	/// <summary>A schedule's players grouped by scene copy (main thread; the groups themselves are then read by any thread).</summary>
	internal sealed class PlayerCopyGroups
	{
		private readonly Dictionary<SceneHandle, PlayerCopy> byScene =
			new Dictionary<SceneHandle, PlayerCopy>(FishMMO.Core.KeyComparers.For<SceneHandle>());
		private readonly Stack<PlayerCopy> spare = new Stack<PlayerCopy>();

		/// <summary>The groups that have players, in copy order (<see cref="SceneCopy.Number"/>); those in no copy come first.</summary>
		public readonly List<PlayerCopy> Copies = new List<PlayerCopy>(16);

		/// <summary>Groups the members below <paramref name="end"/>, leaving gaps out and keeping their order.</summary>
		public void Gather(IPlayerStepped[] members, int end)
		{
			Forget();
			// Players of one copy often joined one after another: the last one's group is looked at first.
			SceneHandle lastHandle = default;
			PlayerCopy last = null;
			for (int i = 0; i < end; ++i)
			{
				IPlayerStepped member = members[i];
				if (member == null)
				{
					continue;
				}
				Scene scene = member.StepScene;
				SceneHandle handle = scene.handle;
				if (last == null || handle != lastHandle)
				{
					last = GroupOf(scene, handle);
					lastHandle = handle;
				}
				last.Add(member, i);
			}
			// Few copies, nearly always in order already.
			for (int i = 1; i < Copies.Count; ++i)
			{
				PlayerCopy copy = Copies[i];
				int number = NumberOf(copy);
				int j = i - 1;
				while (j >= 0 && NumberOf(Copies[j]) > number)
				{
					Copies[j + 1] = Copies[j];
					--j;
				}
				Copies[j + 1] = copy;
			}
		}

		private static int NumberOf(PlayerCopy copy) => copy.Copy != null ? copy.Copy.Number : -1;

		private PlayerCopy GroupOf(Scene scene, SceneHandle handle)
		{
			if (!byScene.TryGetValue(handle, out PlayerCopy group))
			{
				group = spare.Count > 0 ? spare.Pop() : new PlayerCopy();
				group.Open(scene.IsValid() ? SceneCopy.For(scene) : null);
				byScene[handle] = group;
				Copies.Add(group);
			}
			return group;
		}

		/// <summary>Lets go of every player and copy; the lists are kept for the next gathering.</summary>
		public void Forget()
		{
			if (Copies.Count == 0)
			{
				return;
			}
			for (int i = 0; i < Copies.Count; ++i)
			{
				Copies[i].Close();
				spare.Push(Copies[i]);
			}
			Copies.Clear();
			byScene.Clear();
		}
	}
}
