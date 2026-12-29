using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	public static partial class AreaDesigns
	{
		static partial void AddFirst(List<AreaDesign> into)
		{
			into.Add(new AreaDesign(1, "Magma Chamber", "Columns of basalt stand in a lake of fire, some of them rising and sinking, and ledges run round the glowing walls.")
			{
				Lands = new[] { "Volcanic Cave", "Volcanic", "Molten Surface", "Lava Tube" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Columns, Below = AreaBelow.Lava, Ways = AreaWays.Shelves | AreaWays.Pillars | AreaWays.Bridges, Places = 3, PlaceMost = 1, Middle = 2, MiddleHigh = 30,
				Mark = AreaMark.Column, Stone = new Color(0.36f, 0.32f, 0.35f), Cover = new Color(0.055f, 0.05f, 0.05f), Covered = 0.45f,
				Works = new[] { new AreaWork(WorkKind.Columns, 1.15f, 1.15f), new AreaWork(WorkKind.Spires, 0.9f, 1f), new AreaWork(WorkKind.Teeth, 1f, 1f), new AreaWork(WorkKind.Giants, 0.5f, 1f), new AreaWork(WorkKind.Boulders, 1f, 1f), new AreaWork(WorkKind.Bones, 0.6f, 1f), new AreaWork(WorkKind.Falls, 1.6f, 1.15f), new AreaWork(WorkKind.Lamps, 0.8f, 1.2f), new AreaWork(WorkKind.Bowls, 1f, 1f) },
				Air = new AreaAir { Under = new Color(2.6f, 0.75f, 0.13f), UnderReach = 34f, Over = new Color(0.46f, 0.36f, 0.34f), Haze = new Color(0.13f, 0.065f, 0.06f), See = 210f, Mist = new Color(0.62f, 0.16f, 0.025f), Thick = 0.1f, High = 6f, Heat = 1f, Ambient = new Color(0.08f, 0.07f, 0.10f), Motes = AreaMotes.Embers | AreaMotes.Ash },
			});
			into.Add(new AreaDesign(6, "Ghast Abyss", "Broken stones hang in the dark over a pale mist, and there are faces in the mist.")
			{
				Lands = new[] { "Cave", "Abyss", "Wasteland", "Swamp Cave", "Sulphuric Cloud Deck", "Abyssal Plain" },
				Hollow = AreaHollow.Cavern, Rise = AreaRise.Waist, Walk = AreaWalk.Chain, Below = AreaBelow.Abyss, Ways = AreaWays.Isles | AreaWays.Bridges, Places = 6, PlaceMost = 2, Middle = 3, MiddleHigh = 45, Wild = 60, Loops = 2, Faces = true,
				Mark = AreaMark.Skull, Stone = new Color(0.62f, 0.68f, 0.76f), Glow = new Color(0.40f, 0.95f, 0.85f),
				Works = new[] { new AreaWork(WorkKind.Crystals, 0.5f, 1f), new AreaWork(WorkKind.Lamps, 0.5f, 1f), new AreaWork(WorkKind.Adrift, 1.4f, 1.2f), new AreaWork(WorkKind.Teeth, 0.8f, 1.1f), new AreaWork(WorkKind.Ribs, 1f, 1f), new AreaWork(WorkKind.Bones, 1.6f, 1.1f), new AreaWork(WorkKind.Candles, 0.9f, 1f), new AreaWork(WorkKind.Chains, 0.4f, 1.2f), new AreaWork(WorkKind.Obelisks, 0.6f, 1f), new AreaWork(WorkKind.Strands, 0.4f, 1f), new AreaWork(WorkKind.Boulders, 0.8f, 1f), new AreaWork(WorkKind.Falls, 0.7f, 1f) },
				Air = new AreaAir { Under = new Color(0.36f, 0.95f, 0.82f), Over = new Color(0.30f, 0.40f, 0.52f), Haze = new Color(0.10f, 0.16f, 0.185f), See = 200f, Mist = new Color(0.07f, 0.21f, 0.20f), Thick = 0.4f, High = 6f, Motes = AreaMotes.Dust | AreaMotes.Sparks },
			});
			into.Add(new AreaDesign(12, "Pouring Kings", "Pillars as thick as houses, each a king who pours a river out of a jar into the lake at his feet.")
			{
				Lands = new[] { "Marble Palace", "Coastal Water", "River", "Lake" },
				Hollow = AreaHollow.Hall, Plan = AreaPlan.Cross, Walk = AreaWalk.Causeway, Below = AreaBelow.Water, Ways = AreaWays.Shelves | AreaWays.Pillars | AreaWays.Bridges | AreaWays.Piers | AreaWays.Rails, Places = 2, PlaceLeast = 1, PlaceMost = 1, Middle = 2, MiddleHigh = 20, Wild = 0,
				Form = SpaceForm.Built,
				Mark = AreaMark.Colossus, Glow = new Color(0.45f, 0.85f, 1f), Cloth = new Color(0.05f, 0.18f, 0.34f),
				Works = new[] { new AreaWork(WorkKind.Kings, 2.2f, 1f), new AreaWork(WorkKind.Giants, 0.8f, 1f), new AreaWork(WorkKind.Arcades, 1f, 1f), new AreaWork(WorkKind.Banners, 0.7f, 1.2f), new AreaWork(WorkKind.Urns, 1f, 1f), new AreaWork(WorkKind.Statues, 0.6f, 1f), new AreaWork(WorkKind.Slabs, 0.7f, 1f), new AreaWork(WorkKind.Beams, 0.8f, 1.1f), new AreaWork(WorkKind.Lamps, 0.6f, 1.2f), new AreaWork(WorkKind.Bowls, 0.8f, 1f) },
				Air = new AreaAir { Under = new Color(0.10f, 0.30f, 0.36f), Over = new Color(0.62f, 0.55f, 0.42f), Haze = new Color(0.45f, 0.52f, 0.52f), See = 160f, Mist = new Color(0.30f, 0.40f, 0.42f), Thick = 0.25f, High = 3f, Motes = AreaMotes.Dust },
			});
			into.Add(new AreaDesign(19, "Buried City", "The fronts of a drowned city climb both sides of a gulf, with bridges and stairs from street to street.")
			{
				Lands = new[] { "Karst", "Castle", "Mountain Slope", "Rocky Terrain" },
				Hollow = AreaHollow.Rift, Walk = AreaWalk.Galleries, Below = AreaBelow.Abyss, Ways = AreaWays.Shelves | AreaWays.Pillars | AreaWays.Bridges | AreaWays.Piers | AreaWays.Rails, Places = 3, PlaceLeast = 1, PlaceMost = 2, Middle = 2, MiddleHigh = 60, Wild = 25, Loops = 3,
				Mark = AreaMark.Tower, Glow = new Color(1f, 0.72f, 0.38f),
				Works = new[] { new AreaWork(WorkKind.Fronts, 1.25f, 1f), new AreaWork(WorkKind.Slabs, 1f, 1f), new AreaWork(WorkKind.Tufts, 0.5f, 0.9f), new AreaWork(WorkKind.Urns, 0.7f, 1f), new AreaWork(WorkKind.Giants, 0.6f, 1f), new AreaWork(WorkKind.Chains, 0.4f, 1f), new AreaWork(WorkKind.Lamps, 1f, 1f), new AreaWork(WorkKind.Beams, 0.7f, 1.2f), new AreaWork(WorkKind.Roots, 0.3f, 0.9f), new AreaWork(WorkKind.Boulders, 0.5f, 1f) },
				Air = new AreaAir { Under = new Color(0.12f, 0.20f, 0.30f), Over = new Color(0.46f, 0.50f, 0.56f), Haze = new Color(0.36f, 0.41f, 0.47f), See = 210f, Mist = new Color(0.20f, 0.26f, 0.32f), Thick = 0.3f, High = 6f, Motes = AreaMotes.Dust },
			});
			into.Add(new AreaDesign(24, "Upside-down Pyramid", "A pyramid that was dug and not built: every step of it goes down, and behind every step are halls.")
			{
				Lands = new[] { "Desert", "High Desert", "Badlands", "Oasis" },
				Hollow = AreaHollow.Bowl, Walk = AreaWalk.Stair, Below = AreaBelow.Ground, Ways = AreaWays.Shelves | AreaWays.Bridges, Places = 0, Middle = 1, MiddleHigh = 0, Wild = 0, Loops = 3,
				Form = SpaceForm.Built,
				Mark = AreaMark.Pyramid, Glow = new Color(1f, 0.74f, 0.30f), Fall = FallKind.Sand,
				Works = new[] { new AreaWork(WorkKind.Arcades, 1.1f, 1f), new AreaWork(WorkKind.Obelisks, 0.45f, 1f), new AreaWork(WorkKind.Statues, 0.6f, 1.2f), new AreaWork(WorkKind.Slabs, 1.2f, 1.1f), new AreaWork(WorkKind.Urns, 1.2f, 1f), new AreaWork(WorkKind.Banners, 0.5f, 1.1f), new AreaWork(WorkKind.Tombs, 0.8f, 1f), new AreaWork(WorkKind.Bowls, 1.2f, 1f), new AreaWork(WorkKind.Beams, 1f, 1.2f), new AreaWork(WorkKind.Lamps, 0.5f, 1.2f), new AreaWork(WorkKind.Falls, 0.8f, 1f) },
				Air = new AreaAir { Over = new Color(0.85f, 0.66f, 0.38f), Haze = new Color(0.55f, 0.46f, 0.34f), See = 160f, Mist = new Color(0.32f, 0.25f, 0.15f), Thick = 0.15f, High = 3f, Motes = AreaMotes.Dust | AreaMotes.Sand },
			});
			into.Add(new AreaDesign(30, "World Root", "One root of the tree that holds the world comes down through the roof and out through the floor, and its branches are the roads.")
			{
				Lands = new[] { "Jungle", "Forest", "Jungle Ruins", "Woodland" },
				Hollow = AreaHollow.Ring, Walk = AreaWalk.Spiral, Below = AreaBelow.Abyss, Ways = AreaWays.Shelves | AreaWays.Isles | AreaWays.Bridges, Places = 3, PlaceMost = 1, Middle = -1, Wild = 55, Loops = 3,
				Mark = AreaMark.Tree, Stone = new Color(0.66f, 0.76f, 0.62f), Cover = new Color(0.075f, 0.17f, 0.035f), Covered = 0.75f, Glow = new Color(0.62f, 1f, 0.45f), Leaf = new Color(0.14f, 0.30f, 0.07f),
				Works = new[] { new AreaWork(WorkKind.Roots, 1.5f, 1.35f), new AreaWork(WorkKind.Strands, 0.7f, 1.1f), new AreaWork(WorkKind.Fungi, 2.2f, 1f), new AreaWork(WorkKind.Tufts, 1.2f, 1.2f), new AreaWork(WorkKind.Beams, 0.7f, 1f), new AreaWork(WorkKind.Boulders, 0.6f, 1f), new AreaWork(WorkKind.Lamps, 0.2f, 0.8f) },
				Air = new AreaAir { Under = new Color(0.16f, 0.42f, 0.20f), Over = new Color(0.62f, 0.72f, 0.40f), Ambient = new Color(0.25f, 0.3f, 0.21f), Haze = new Color(0.22f, 0.28f, 0.22f), See = 230f, Mist = new Color(0.16f, 0.28f, 0.18f), Thick = 0.25f, High = 6f, Motes = AreaMotes.Spores | AreaMotes.Fireflies },
			});
		}
	}
}
