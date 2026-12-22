using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer.Navigation
{
	/// <summary>
	/// Adds a world scene's NavMesh while any instance of the scene is loaded, from <see cref="SceneNavMeshCatalogue"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Once per scene, not per instance.</b> The Unity NavMesh is global, not per physics scene, and a scene
	/// server can run several stacked instances of one world scene at the same coordinates. Their NavMeshes would be
	/// identical and overlap exactly, so the first instance adds it and the last one to unload removes it.
	/// </para>
	/// <para>
	/// <b>And its climbables' links.</b> Each of the scene's ladders, rope ladders and ropes
	/// (<see cref="ScenePointsOfInterest.Climbables"/>) becomes a two-way link from its foot on the lower floor to its
	/// landing on the upper one (<see cref="ClimbingRules.LinkEnds"/>), in the "Climb" area so only archetypes that climb
	/// path over them (<see cref="ClimbArea"/>). Links are global like the NavMesh, so they too are added
	/// once per scene and go with it. Made at load from the same list the players' climbing reads, so the two never
	/// disagree and no bake is needed for them.
	/// </para>
	/// <para>
	/// <b>In a frame of its own.</b> Putting a large scene's NavMesh into the world is one engine call of many milliseconds.
	/// <see cref="Begin"/> only starts reading the asset, and <see cref="Advance"/> adds it on a later frame than the one the
	/// scene's objects woke in, at most one scene's per frame. Until then the scene <see cref="IsPending"/>: its spawners
	/// wait, and the server lets nobody in.
	/// </para>
	/// <para>
	/// A plain class rather than part of <see cref="NavMeshSystem"/>, so tests can drive it without a network server.
	/// </para>
	/// </remarks>
	public sealed class SceneNavMeshes
	{
		/// <summary>The name of the NavMesh area the climbables' links are in (the NPCs module's AI climbs them).</summary>
		public const string ClimbAreaName = "Climb";

		private static int climbArea = -2;

		/// <summary>The climb NavMesh area's index; -1 when the project has none.</summary>
		public static int ClimbArea => climbArea != -2 ? climbArea : (climbArea = NavMesh.GetAreaFromName(ClimbAreaName));

		private sealed class Loaded
		{
			public NavMeshDataInstance Instance;
			public int Count;
			public AsyncOperationHandle<NavMeshData> Handle;
			public readonly List<NavMeshLinkInstance> Links = new List<NavMeshLinkInstance>();
		}

		/// <summary>A NavMesh being read, for the loaded instances of its scene.</summary>
		private sealed class Reading
		{
			public string SceneName;
			public SceneNavMeshCatalogue.Entry Entry;
			public IReadOnlyList<SceneClimbable> Climbables;
			public int Count;
			public AsyncOperationHandle<NavMeshData> Handle;
		}

		/// <summary>The NavMeshes being read, in the order their scenes loaded.</summary>
		private readonly List<Reading> reading = new List<Reading>();

		/// <summary>The scenes of every <see cref="reading"/> list.</summary>
		private static readonly HashSet<string> pending = new HashSet<string>();

		/// <summary>True while a loaded scene's NavMesh is on its way: nothing that stands on it may start there yet.</summary>
		public static bool IsPending(string sceneName) => pending.Count > 0 && sceneName != null && pending.Contains(sceneName);

		private readonly Dictionary<string, Loaded> byScene = new Dictionary<string, Loaded>();

		/// <summary>Where the NavMeshes come from.</summary>
		public SceneNavMeshCatalogue Catalogue { get; set; }

		public SceneNavMeshes(SceneNavMeshCatalogue catalogue)
		{
			Catalogue = catalogue;
		}

		/// <summary>True while <paramref name="sceneName"/>'s NavMesh is in the world.</summary>
		public bool IsLoaded(string sceneName) => sceneName != null && byScene.ContainsKey(sceneName);

		/// <summary>How many scenes' NavMeshes are in the world.</summary>
		public int Count => byScene.Count;

		/// <summary>How many climb links <paramref name="sceneName"/>'s NavMesh has in the world.</summary>
		public int LinkCount(string sceneName) => sceneName != null && byScene.TryGetValue(sceneName, out Loaded loaded) ? loaded.Links.Count : 0;

		/// <summary>
		/// An instance of <paramref name="sceneName"/> loaded, with its <paramref name="climbables"/> (null for none): the
		/// first instance adds the NavMesh and links it. Returns false when the scene has no NavMesh.
		/// </summary>
		public bool Add(string sceneName, IReadOnlyList<SceneClimbable> climbables = null)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return false;
			}
			if (byScene.TryGetValue(sceneName, out Loaded loaded))
			{
				loaded.Count++;
				return true;
			}
			if (Catalogue == null || !Catalogue.TryGet(sceneName, out SceneNavMeshCatalogue.Entry entry))
			{
				return false;
			}
			if (!TryLoad(entry, out NavMeshData data, out AsyncOperationHandle<NavMeshData> handle))
			{
				return false;
			}
			NavMeshDataInstance instance = NavMesh.AddNavMeshData(data, entry.Position, entry.Rotation);
			if (!instance.valid)
			{
				Release(handle);
				return false;
			}
			var added = new Loaded { Instance = instance, Count = 1, Handle = handle };
			AddClimbLinks(climbables, added.Links);
			byScene[sceneName] = added;
			return true;
		}

		/// <summary>
		/// An instance of <paramref name="sceneName"/> loaded, as <see cref="Add"/>, but its NavMesh is added by a later
		/// <see cref="Advance"/>. Returns false when the scene has no NavMesh.
		/// </summary>
		public bool Begin(string sceneName, IReadOnlyList<SceneClimbable> climbables = null)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return false;
			}
			if (byScene.TryGetValue(sceneName, out Loaded loaded))
			{
				loaded.Count++;
				return true;
			}
			int at = ReadingOf(sceneName);
			if (at >= 0)
			{
				reading[at].Count++;
				return true;
			}
			if (Catalogue == null || !Catalogue.TryGet(sceneName, out SceneNavMeshCatalogue.Entry entry))
			{
				return false;
			}
			var begun = new Reading { SceneName = sceneName, Entry = entry, Climbables = climbables, Count = 1 };
#if !UNITY_EDITOR
			if (entry.RuntimeData == null && entry.DataReference != null && entry.DataReference.RuntimeKeyIsValid())
			{
				begun.Handle = Addressables.LoadAssetAsync<NavMeshData>(entry.DataReference.RuntimeKey);
			}
#endif
			reading.Add(begun);
			pending.Add(sceneName);
			return true;
		}

		/// <summary>Puts the first NavMesh that has been read into the world. Once per frame; does nothing while none waits.</summary>
		public void Advance()
		{
			for (int i = 0; i < reading.Count; i++)
			{
				Reading next = reading[i];
				if (next.Handle.IsValid() && !next.Handle.IsDone)
				{
					continue;
				}
				EndReading(i);
				// Read already, so this takes the same asset without waiting; Begin's own hold on it is let go after.
				if (Add(next.SceneName, next.Climbables))
				{
					byScene[next.SceneName].Count = next.Count;
				}
				Release(next.Handle);
				return;
			}
		}

		private int ReadingOf(string sceneName)
		{
			for (int i = 0; i < reading.Count; i++)
			{
				if (reading[i].SceneName == sceneName)
				{
					return i;
				}
			}
			return -1;
		}

		private void EndReading(int index)
		{
			pending.Remove(reading[index].SceneName);
			reading.RemoveAt(index);
		}

		/// <summary>One two-way link per valid climbable, for every agent type the project has.</summary>
		private static void AddClimbLinks(IReadOnlyList<SceneClimbable> climbables, List<NavMeshLinkInstance> into)
		{
			if (climbables == null || climbables.Count == 0)
			{
				return;
			}
			int area = ClimbArea;
			int agentTypes = NavMesh.GetSettingsCount();
			for (int i = 0; i < climbables.Count && i < SceneClimbables.MaxPerScene; i++)
			{
				SceneClimbable climbable = climbables[i];
				if (!ClimbingRules.IsValid(in climbable))
				{
					continue;
				}
				ClimbingRules.LinkEnds(in climbable, out Vector3 lower, out Vector3 upper);
				for (int a = 0; a < agentTypes; a++)
				{
					NavMeshLinkInstance link = NavMesh.AddLink(LinkFor(lower, upper, NavMesh.GetSettingsByIndex(a).agentTypeID, area));
					if (NavMesh.IsLinkValid(link))
					{
						into.Add(link);
					}
				}
			}
		}

		/// <summary>The link a climbable is given: a point at each end, both ways, costed by its area (the "Climb" area when the project has one).</summary>
		public static NavMeshLinkData LinkFor(Vector3 lower, Vector3 upper, int agentTypeID, int area)
		{
			return new NavMeshLinkData
			{
				startPosition = lower,
				endPosition = upper,
				width = 0f,
				costModifier = -1f,
				bidirectional = true,
				area = area >= 0 ? area : 0,
				agentTypeID = agentTypeID,
			};
		}

		/// <summary>
		/// The entry's NavMesh: a run-time one as it is; in the editor the referenced asset; in a build loaded through
		/// Addressables now (the scene has just loaded, and its NPCs are about to need it), to be released at its unload.
		/// </summary>
		private static bool TryLoad(SceneNavMeshCatalogue.Entry entry, out NavMeshData data, out AsyncOperationHandle<NavMeshData> handle)
		{
			handle = default;
			data = entry.RuntimeData;
			if (data != null)
			{
				return true;
			}
#if UNITY_EDITOR
			data = entry.Data;
			return data != null;
#else
			if (entry.DataReference == null || !entry.DataReference.RuntimeKeyIsValid())
			{
				return false;
			}
			handle = Addressables.LoadAssetAsync<NavMeshData>(entry.DataReference.RuntimeKey);
			data = handle.WaitForCompletion();
			if (data == null)
			{
				FishMMO.Logging.Log.Error("SceneNavMeshes", $"'{entry.SceneName}': its NavMesh could not be loaded; its NPCs will have none.");
				Release(handle);
				handle = default;
				return false;
			}
			return true;
#endif
		}

		private static void Release(AsyncOperationHandle<NavMeshData> handle)
		{
			if (handle.IsValid())
			{
				Addressables.Release(handle);
			}
		}

		private static void RemoveLinks(Loaded loaded)
		{
			for (int i = 0; i < loaded.Links.Count; i++)
			{
				if (NavMesh.IsLinkValid(loaded.Links[i]))
				{
					NavMesh.RemoveLink(loaded.Links[i]);
				}
			}
			loaded.Links.Clear();
		}

		/// <summary>An instance of <paramref name="sceneName"/> unloaded; the last one takes its NavMesh out.</summary>
		public void Remove(string sceneName)
		{
			if (sceneName == null)
			{
				return;
			}
			int at = ReadingOf(sceneName);
			if (at >= 0)
			{
				// Unloaded before its NavMesh was in the world.
				if (--reading[at].Count == 0)
				{
					Release(reading[at].Handle);
					EndReading(at);
				}
				return;
			}
			if (!byScene.TryGetValue(sceneName, out Loaded loaded))
			{
				return;
			}
			if (--loaded.Count > 0)
			{
				return;
			}
			RemoveLinks(loaded);
			loaded.Instance.Remove();
			Release(loaded.Handle);
			byScene.Remove(sceneName);
		}

		/// <summary>Takes every NavMesh out.</summary>
		public void Clear()
		{
			for (int i = reading.Count - 1; i >= 0; i--)
			{
				Release(reading[i].Handle);
				EndReading(i);
			}
			foreach (Loaded loaded in byScene.Values)
			{
				RemoveLinks(loaded);
				loaded.Instance.Remove();
				Release(loaded.Handle);
			}
			byScene.Clear();
		}
	}
}
