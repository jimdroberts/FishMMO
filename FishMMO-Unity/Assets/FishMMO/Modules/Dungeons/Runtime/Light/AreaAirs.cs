#if !UNITY_SERVER || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Makes the air of a great area out of what its design says and the air of the kit it is built of.</summary>
	internal static class AreaAirs
	{
		/// <param name="space">Which space of the dungeon it is: two of one design feel a little different.</param>
		internal static DungeonAir Of(AreaDesign design, DungeonAir kit, ulong seed, int space)
		{
			AreaAir own = design.Air;
			DungeonAir air = kit;
			if (own.Haze.maxColorComponent > 0f)
			{
				air.Haze = own.Haze;
			}
			if (own.See > 0f)
			{
				air.HazeMetres = own.See;
			}
			if (own.Ambient.maxColorComponent > 0f)
			{
				air.Ambient = own.Ambient;
			}
			// However black its stone, one can still tell where its walls are, and where one fights rather more than that.
			float dark = air.Ambient.maxColorComponent, least = design.IsRoom ? 0.36f : 0.25f;
			if (dark < least)
			{
				float alpha = air.Ambient.a;
				air.Ambient = dark > 0.01f ? air.Ambient * (least / dark) : new Color(least, least * 0.92f, least * 0.88f);
				air.Ambient.a = alpha;
			}
			// So large a place is seen by the light on its walls: they throw more of it back than a corridor's.
			air.Bounce = Mathf.Max(air.Bounce, design.IsRoom ? 0.75f : 0.6f);
			// What lies on its floors is not the mist over its depth, and thin.
			air.MistAmount = Mathf.Min(air.MistAmount, 0.18f);
			if (own.Motes != AreaMotes.Own)
			{
				air.Motes = Motes(own);
			}
			return air.Varied(seed, 100 + space);
		}

		private static DungeonMotes[] Motes(AreaAir air)
		{
			var motes = new List<DungeonMotes>();
			void Add(AreaMotes kind, DungeonMotes made)
			{
				if ((air.Motes & kind) != 0 && motes.Count < DungeonAir.MaxMotes)
				{
					motes.Add(made);
				}
			}
			Color light = air.Under.maxColorComponent >= air.Over.maxColorComponent ? air.Under : air.Over;
			light = (light / Mathf.Max(1e-3f, light.maxColorComponent)).gamma;
			Add(AreaMotes.Embers, DungeonMotes.Embers(0.4f));
			Add(AreaMotes.Ash, DungeonMotes.Ash(0.3f));
			Add(AreaMotes.Sparks, new DungeonMotes(DungeonMoteShape.Dot, DungeonMoteWhere.Everywhere, light, 0.16f, 0.009f, -0.12f, 0.08f, 0.8f, 2.2f, 0.6f));
			Add(AreaMotes.Fireflies, DungeonMotes.Fireflies(0.2f));
			Add(AreaMotes.Glitter, DungeonMotes.FrostGlitter(0.4f));
			Add(AreaMotes.Spores, DungeonMotes.Spores(0.35f));
			Add(AreaMotes.Snow, DungeonMotes.Snow(0.5f));
			Add(AreaMotes.Leaves, DungeonMotes.Leaves(new Color(0.45f, 0.5f, 0.2f)));
			Add(AreaMotes.Bubbles, DungeonMotes.Bubbles());
			Add(AreaMotes.Sand, DungeonMotes.SandDrift(0.25f));
			Add(AreaMotes.Fumes, DungeonMotes.Fumes(Color.Lerp(light, Color.grey, 0.6f), 0.2f));
			Add(AreaMotes.Dust, DungeonMotes.Dust(0.35f));
			return motes.ToArray();
		}
	}
}
#endif
