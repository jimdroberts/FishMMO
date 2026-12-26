using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A body drawn as one skinned mesh that can still have parts of it left out: the skin a tunic, boots or gloves cover.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The mesh's triangles lie in one run per <see cref="BodyRegion"/> (<see cref="Spans"/>, written when the model is
	/// imported). Hiding a region draws a copy of the mesh without its run, so a body costs one draw whatever it wears,
	/// where a renderer per region would cost one for each region of every character in sight.
	/// </para>
	/// <para>
	/// A copy is made once for each body and set of hidden regions and shared by every character wearing the like. There are
	/// few: a handful of bodies, and the sets their armour hides.
	/// </para>
	/// </remarks>
	[DisallowMultipleComponent]
	[RequireComponent(typeof(SkinnedMeshRenderer))]
	public sealed class BodyRegionMesh : MonoBehaviour
	{
		/// <summary>One region's run of the mesh's indices.</summary>
		[Serializable]
		public struct Span
		{
			public BodyRegion Region;
			public int Start;
			public int Count;
		}

		[Tooltip("Each region's run of the mesh's triangle indices. Written by the model's import.")]
		public Span[] Spans = Array.Empty<Span>();

		private static readonly Dictionary<(Mesh, int), Mesh> cuts = new Dictionary<(Mesh, int), Mesh>();

		private SkinnedMeshRenderer skin;
		private Mesh whole;
		private int hidden;

		/// <summary>The regions left out now, one bit each.</summary>
		public int Hidden => hidden;

		/// <summary>The renderer that draws the body.</summary>
		public SkinnedMeshRenderer Skin => skin != null ? skin : skin = GetComponent<SkinnedMeshRenderer>();

		/// <summary>The bit that stands for <paramref name="region"/> in <see cref="SetHidden"/>.</summary>
		public static int Bit(BodyRegion region) => 1 << (int)region;

		/// <summary>Whether this mesh holds <paramref name="region"/>.</summary>
		public bool Has(BodyRegion region)
		{
			for (int i = 0; i < Spans.Length; i++)
			{
				if (Spans[i].Region == region)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Leaves out the regions whose bits are set and draws the rest.</summary>
		public void SetHidden(int regions)
		{
			int held = 0;
			for (int i = 0; i < Spans.Length; i++)
			{
				held |= Bit(Spans[i].Region);
			}
			regions &= held;
			if (regions == hidden || Skin == null)
			{
				return;
			}
			if (whole == null)
			{
				whole = Skin.sharedMesh;
			}
			Mesh drawn = regions == 0 ? whole : Without(whole, regions);
			if (drawn == null)
			{
				return;
			}
			hidden = regions;
			// A renderer given a mesh takes its bounds too; those the model was imported with are the skeleton's.
			Bounds bounds = Skin.localBounds;
			Skin.sharedMesh = drawn;
			Skin.localBounds = bounds;
		}

		private Mesh Without(Mesh source, int regions)
		{
			if (source == null)
			{
				return null;
			}
			if (cuts.TryGetValue((source, regions), out Mesh cut) && cut != null)
			{
				return cut;
			}
			if (!source.isReadable)
			{
				Debug.LogError($"[BodyRegionMesh] '{source.name}' is not readable, so nothing on it can be hidden.");
				return null;
			}
			int[] all = source.GetIndices(0);
			var kept = new List<int>(all.Length);
			int at = 0;
			for (int i = 0; i < Spans.Length; i++)
			{
				Span span = Spans[i];
				if ((regions & Bit(span.Region)) == 0)
				{
					continue;
				}
				for (; at < span.Start; at++)
				{
					kept.Add(all[at]);
				}
				at = span.Start + span.Count;
			}
			for (; at < all.Length; at++)
			{
				kept.Add(all[at]);
			}
			cut = Instantiate(source);
			cut.name = source.name;
			cut.hideFlags = HideFlags.DontSave;
			cut.SetIndices(kept, MeshTopology.Triangles, 0, false);
			cut.bounds = source.bounds;
			cut.UploadMeshData(true);
			cuts[(source, regions)] = cut;
			return cut;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ForgetCuts()
		{
			foreach (Mesh cut in cuts.Values)
			{
				if (cut != null)
				{
					DestroyImmediate(cut);
				}
			}
			cuts.Clear();
		}
	}
}
