using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The skins of an authored dungeon, sculpted once in the editor and saved: nothing is worked out when it is loaded, and it
	/// is larger to download. A dungeon without one makes them from its plan, which is a few kilobytes.
	/// </summary>
	public sealed class DungeonSculptBake : ScriptableObject
	{
		[Serializable]
		public struct Skin
		{
			public int Space, Kit;
			/// <summary>From near by, from afar, from very far away, and what stops a body. A list of triangles for each of <see cref="SculptSkin.Surfaces"/> and the water; the shade is the colours' red.</summary>
			public Mesh Near, Far, Distant, Solid;
		}

		public List<Skin> Skins = new List<Skin>();
		[SerializeField, HideInInspector] private string stamp;

		/// <summary>The plan and looks it was made from. A dungeon that has others makes its own skins.</summary>
		public string Stamp { get => stamp; set => stamp = value; }

		/// <summary>The stamp of a layout as it is.</summary>
		public static string StampOf(DungeonLayout layout)
		{
			ulong hash = layout.PlanBytes != null ? DungeonPlanCodec.Hash(layout.PlanBytes) : 0UL;
			foreach (SculptLook look in layout.Sculpts)
			{
				hash = DungeonRandom.Mix(hash, look.On ? 1UL + (ulong)look.Style : 0UL);
				hash = DungeonRandom.Mix(hash, (ulong)(uint)Mathf.RoundToInt(look.Rough * 1000f) << 32 | (uint)Mathf.RoundToInt(look.Tight * 1000f) << 16 | (uint)Mathf.RoundToInt(look.Ground * 1000f));
			}
			return hash.ToString("X16");
		}
	}
}
