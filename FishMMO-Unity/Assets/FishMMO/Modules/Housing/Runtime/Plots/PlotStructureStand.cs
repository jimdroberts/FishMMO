using System.Collections;
using System.Collections.Generic;
using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Stands up the prefabs of a plot's structures, and takes them down again, so that what is in the scene matches the
	/// plot's list.
	/// </summary>
	/// <remarks>
	/// The same on both sides. The server's copy is what bodies walk on and into; a client's has the look as well.
	///
	/// <para>The prefabs are not network objects: the list is what is replicated
	/// (<see cref="PlotFoundationComponent.Structures"/>), and every peer builds the same thing from it. They stand at the top
	/// level of the plot's own scene and not under its deed post, so nothing that looks at the post's children (its look, its
	/// target outline) finds a house there, and they leave with their copy of the scene.</para>
	///
	/// <para>One structure is stood up per frame in the whole process. A street of houses arrives at once when a player walks
	/// into it or a scene loads, and each takes a noticeable part of a frame to build.</para>
	/// </remarks>
	public sealed class PlotStructureStand
	{
		/// <summary>One structure in the scene.</summary>
		private struct Standing
		{
			public HousingPlacedStructure Placed;
			public GameObject Object;
		}

		private readonly PlotFoundation foundation;
		private readonly Dictionary<long, Standing> standing = new Dictionary<long, Standing>();
		private readonly List<HousingPlacedStructure> pending = new List<HousingPlacedStructure>();
		private readonly List<long> gone = new List<long>();
		private Coroutine standingUp;

		/// <summary>The frame a structure was last stood up in, for every plot in the process.</summary>
		private static int lastFrame = -1;

		public PlotStructureStand(PlotFoundation foundation)
		{
			this.foundation = foundation;
		}

		/// <summary>How many structures stand in the scene.</summary>
		public int Count => standing.Count;

		/// <summary>How many are still waiting for their frame.</summary>
		public int PendingCount => pending.Count;

		/// <summary>The object of one structure, or null when it does not stand (yet).</summary>
		public GameObject ObjectOf(long structureID)
		{
			return standing.TryGetValue(structureID, out Standing found) ? found.Object : null;
		}

		/// <summary>True when two entries are the same structure in the same place.</summary>
		public static bool IsSame(in HousingPlacedStructure a, in HousingPlacedStructure b)
		{
			return a.StructureID == b.StructureID && a.TemplateID == b.TemplateID && a.LocalPosition.Equals(b.LocalPosition) && a.Yaw.Equals(b.Yaw);
		}

		/// <summary>
		/// Brings the scene in line with a list: takes down what is not on it, or stands elsewhere now, and queues what is new.
		/// </summary>
		public void Show(IReadOnlyList<HousingPlacedStructure> wanted)
		{
			gone.Clear();
			foreach (KeyValuePair<long, Standing> pair in standing)
			{
				if (!TryFind(wanted, pair.Key, out HousingPlacedStructure placed) || !IsSame(placed, pair.Value.Placed))
				{
					gone.Add(pair.Key);
				}
			}
			foreach (long structureID in gone)
			{
				TakeDown(structureID);
			}

			pending.Clear();
			for (int i = 0; i < wanted.Count; i++)
			{
				if (!standing.ContainsKey(wanted[i].StructureID))
				{
					pending.Add(wanted[i]);
				}
			}
			Resume();
		}

		/// <summary>
		/// Goes on standing up what is waiting. A plot switched off meanwhile lost its coroutine with it, so this starts afresh.
		/// </summary>
		public void Resume()
		{
			if (pending.Count == 0)
			{
				return;
			}

			// A coroutine needs a running game and an active object to run on; without them the work is done at once.
			if (!Application.isPlaying || !foundation.isActiveAndEnabled)
			{
				while (pending.Count > 0)
				{
					StandNext();
				}
			}
			else
			{
				if (standingUp != null)
				{
					foundation.StopCoroutine(standingUp);
				}
				standingUp = foundation.StartCoroutine(StandUp());
			}
		}

		/// <summary>Takes everything down and forgets what was waiting.</summary>
		public void Clear()
		{
			pending.Clear();
			gone.Clear();
			gone.AddRange(standing.Keys);
			foreach (long structureID in gone)
			{
				TakeDown(structureID);
			}
		}

		private static bool TryFind(IReadOnlyList<HousingPlacedStructure> list, long structureID, out HousingPlacedStructure found)
		{
			for (int i = 0; i < list.Count; i++)
			{
				if (list[i].StructureID == structureID)
				{
					found = list[i];
					return true;
				}
			}
			found = default;
			return false;
		}

		/// <summary>Stands the waiting structures up, one per frame across every plot.</summary>
		private IEnumerator StandUp()
		{
			while (pending.Count > 0)
			{
				if (Time.frameCount != lastFrame)
				{
					lastFrame = Time.frameCount;
					StandNext();
				}
				yield return null;
			}
			standingUp = null;
		}

		private void StandNext()
		{
			HousingPlacedStructure placed = pending[0];
			pending.RemoveAt(0);

			PlotStructureTemplate template = PlotStructureTemplate.Get<PlotStructureTemplate>(placed.TemplateID);
			if (template == null || template.Prefab == null)
			{
				Log.Warning("PlotStructureStand", $"Structure {placed.StructureID} on plot {foundation.PlotID} has no prefab in this build " +
					$"(template {placed.TemplateID}). It is not shown.");
				return;
			}

			Vector3 position = PlotPlacement.ToWorld(foundation.transform.position, placed.LocalPosition);
			Quaternion rotation = Quaternion.Euler(0f, placed.Yaw, 0f) * template.Prefab.transform.localRotation;
			// Into the plot's own scene: copies of a scene are stacked, and an object only collides within its own copy.
			GameObject stood = Object.Instantiate(template.Prefab, position, rotation, new InstantiateParameters { scene = foundation.gameObject.scene });
			stood.name = $"{template.DisplayName} ({placed.StructureID})";
			standing[placed.StructureID] = new Standing { Placed = placed, Object = stood };
			PlotFoundation.Registry.RaiseStructureStood(foundation, placed, stood);
		}

		private void TakeDown(long structureID)
		{
			if (!standing.TryGetValue(structureID, out Standing found))
			{
				return;
			}
			standing.Remove(structureID);
			if (found.Object != null)
			{
				if (Application.isPlaying)
				{
					// Out of the way at once: a structure that is being replaced must not push against its successor.
					found.Object.SetActive(false);
					Object.Destroy(found.Object);
				}
				else
				{
					Object.DestroyImmediate(found.Object);
				}
			}
			PlotFoundation.Registry.RaiseStructureGone(foundation, structureID);
		}
	}
}
