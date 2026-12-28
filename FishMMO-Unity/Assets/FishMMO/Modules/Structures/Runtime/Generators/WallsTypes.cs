using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What is laid along a line: town walls, palisades, fences, hedges of stakes, gates.</summary>
	/// <remarks>
	/// They all lie along x with their middle on the origin and their outside towards +z, and end exactly at half their
	/// length, so several meet without a gap. A corner turns back at the origin; a yard closes round it.
	/// </remarks>
	internal static partial class WallsTypes
	{
		internal static void Add(List<StructureType> list)
		{
			Fences(list);
			Ramparts(list);
			Gates(list);
		}

		/// <summary>The settings everything that is laid along a line shares.</summary>
		private static StructureType Lined(StructureType type, float high, float least = 4f, float most = 40f, bool gate = true)
		{
			type.Number("Length", least, most, 0f, "How long it is, both arms together for a corner, all round for a yard. 0 lets the seed choose.")
				.Choice("Shape", new[] { "Straight", "Corner", "Yard" }, 0, "A straight line, a line that turns back at its middle, or a closed yard.")
				.Tick("Ends", true, "Closes both ends. Off where the next stretch goes on.")
				.Size(most + 2f, most * 0.5f + 3f, high);
			if (gate) type.Tick("Gate", false, "A gate in its middle. A yard always has one.");
			return type;
		}

		/// <summary>One straight stretch: which of its ends turn a corner, and whether it has the gate.</summary>
		private struct Leg
		{
			public Vector3 From, To;
			public bool TurnsBefore, TurnsAfter, Gate;

			public float Length => StructureMath.Length(To - From);
			public Vector3 Middle => (From + To) * 0.5f;
			public float Yaw => StructureMath.YawAlong(To - From);
		}

		private static List<Leg> Legs(StructureBuild b, bool gates = true, float least = 5f)
		{
			float length = b.Number("Length");
			bool gate = gates && b.Tick("Gate");
			var legs = new List<Leg>();
			switch (b.Choice("Shape"))
			{
				case "Straight":
					legs.Add(new Leg { From = new Vector3(-length * 0.5f, 0f, 0f), To = new Vector3(length * 0.5f, 0f, 0f), Gate = gate });
					break;
				case "Corner":
					float arm = Math.Max(length * 0.5f, 2f);
					legs.Add(new Leg { From = new Vector3(-arm, 0f, 0f), To = Vector3.zero, TurnsAfter = true, Gate = gate });
					legs.Add(new Leg { From = Vector3.zero, To = new Vector3(0f, 0f, -arm), TurnsBefore = true });
					break;
				default:
					float side = Math.Max(least, length * 0.25f), h = side * 0.5f;
					var corners = new[] { new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h), new Vector3(-h, 0f, -h) };
					for (int i = 0; i < 4; i++) legs.Add(new Leg { From = corners[i], To = corners[(i + 1) % 4], TurnsBefore = true, TurnsAfter = true, Gate = i == 0 && gates });
					break;
			}
			return legs;
		}

		/// <summary>What a fence or a low wall is made of.</summary>
		private struct Fence
		{
			public Enum Panel, Post, End, Corner, GatePost, Leaf;

			/// <summary>How far apart the posts stand.</summary>
			public float Module;

			/// <summary>Between the middles of the gate's posts, and from there to the hinge.</summary>
			public float GateWide, Hinge;

			/// <summary>Two leaves that meet in the middle.</summary>
			public bool Double;

			/// <summary>Stretches the leaf to the opening.</summary>
			public float LeafWide;
		}

		/// <summary>Lays a fence along the line of the settings: panels that meet exactly, posts, corners, ends and a gate.</summary>
		private static void Lay(StructureBuild b, Fence fence)
		{
			List<Leg> legs = Legs(b, fence.Leaf != null);
			bool ends = b.Tick("Ends");
			float module = fence.Module > 0f ? fence.Module : 2f;
			foreach (Leg leg in legs)
			{
				float length = leg.Length, half = length * 0.5f;
				bool gate = leg.Gate && length > fence.GateWide + 1.2f;
				using (b.At(leg.Middle, leg.Yaw))
				{
					if (gate)
					{
						float g = fence.GateWide * 0.5f;
						Stretch(-half, -g);
						Stretch(g, half);
						for (int k = -1; k <= 1; k += 2) b.Add(fence.GatePost ?? fence.Corner ?? fence.Post, k * g, 0f, 0f);
						var scale = new Vector3(fence.LeafWide > 0f ? fence.LeafWide : 1f, 1f, 1f);
						b.Door(fence.Leaf, new Vector3(-g + fence.Hinge, 0f, 0f), 0f, 95f, scale);
						if (fence.Double) b.Door(fence.Leaf, new Vector3(g - fence.Hinge, 0f, 0f), 180f, -95f, scale);
						b.Goal("behind the gate", new Vector3(0f, 0f, -1.3f));
					}
					else Stretch(-half, half);

					Enum end = fence.End ?? fence.Corner ?? fence.Post;
					// The corner belongs to the stretch before it.
					if (leg.TurnsAfter && (fence.Corner ?? fence.Post) != null) b.Add(fence.Corner ?? fence.Post, half, 0f, 0f);
					if (ends && end != null)
					{
						if (!leg.TurnsBefore) b.Add(end, -half, 0f, 0f, 180f);
						if (!leg.TurnsAfter) b.Add(end, half, 0f, 0f);
					}
				}
			}

			void Stretch(float from, float to)
			{
				b.Run(fence.Panel, new Vector3(from, 0f, 0f), new Vector3(to, 0f, 0f), module, Facing.Any, fence.Post);
			}
		}

		private static void Fences(List<StructureType> list)
		{
			list.Add(Lined(new StructureType("wall.drystone", "Drystone wall", "A field wall of stones laid without mortar, copestones on edge along its top.", b => Lay(b, new Fence { Panel = WallsPart.DrystoneWall, Corner = WallsPart.DrystoneCheek, Leaf = WallsPart.FieldGateLeaf, GateWide = 3.6f, Hinge = 0.38f, Double = true })), 3f)
				.InPlaceOf("LinearDrystone").Budget(70000));
			list.Add(Lined(new StructureType("wall.mortared", "Mortared wall", "A stone wall in mortar with a ridged coping and piers.", b => Lay(b, new Fence { Panel = WallsPart.MortaredWall, Corner = WallsPart.MortaredPier, Post = null, Leaf = WallsPart.IronGateLeaf, GatePost = WallsPart.GatePier, GateWide = 3.7f, Hinge = 0.5f, Double = true })), 5f)
				.InPlaceOf("LinearMortared").Budget(40000));
			list.Add(Lined(new StructureType("wall.brick", "Garden brick wall", "Panels of brick between flat ribs, with piers and a stone coping.", b => Lay(b, new Fence { Panel = WallsPart.BrickWall, Corner = WallsPart.BrickPier, Leaf = WallsPart.IronGateLeaf, GatePost = WallsPart.GatePier, GateWide = 3.7f, Hinge = 0.5f, Double = true })), 5f)
				.Budget(40000));
			list.Add(Lined(new StructureType("wall.slabs", "Slab wall", "Flagstones on edge, sunk in the ground side by side.", b => Lay(b, new Fence { Panel = WallsPart.SlabWall, End = WallsPart.SlabFencePost, Corner = WallsPart.SlabFencePost, Leaf = WallsPart.FieldGateLeaf, GateWide = 3.1f, Hinge = 0.13f, Double = true })), 3f)
				.In("mountain", "coast", "cold", "temperate").InPlaceOf("LinearSlabs").Budget(30000));
			list.Add(Lined(new StructureType("wall.slab-fence", "Slab post fence", "Posts of split stone with two rails through them.", b => Lay(b, new Fence { Panel = WallsPart.SlabFence, Post = WallsPart.SlabFencePost, Leaf = WallsPart.FieldGateLeaf, GateWide = 3.1f, Hinge = 0.13f, Double = true })), 3f)
				.InPlaceOf("LinearSlabFence").Budget(20000));
			list.Add(Lined(new StructureType("wall.wattle", "Wattle fence", "Rods woven between stakes.", b => Lay(b, new Fence { Panel = WallsPart.Wattle, Post = WallsPart.WattlePost, Leaf = WallsPart.PicketGateLeaf, GateWide = 1.5f, Hinge = 0.1f })), 3f)
				.InPlaceOf("LinearWattle").Budget(60000));
			list.Add(Lined(new StructureType("wall.pickets", "Picket fence", "Painted pickets, a little higher in the middle of every length.", b => Lay(b, new Fence { Panel = WallsPart.Pickets, Post = WallsPart.PicketPost, Leaf = WallsPart.PicketGateLeaf, GateWide = 1.5f, Hinge = 0.1f })), 3f)
				.InPlaceOf("LinearPickets").Budget(30000));
			list.Add(Lined(new StructureType("wall.pole-fence", "Pole fence", "Three bent poles from post to post, tied with rope.", b => Lay(b, new Fence { Panel = WallsPart.PoleFence, Post = WallsPart.PolePost, Leaf = WallsPart.FieldGateLeaf, GateWide = 3.1f, Hinge = 0.12f, Double = true })), 3f)
				.InPlaceOf("LinearPoleFence").Budget(30000));
			list.Add(Lined(new StructureType("wall.field-fence", "Split-rail fence", "Rails laid zigzag on each other, so that nobody has to dig a hole for a post.", SplitRail), 3f, 4f, 40f, false)
				.InPlaceOf("FieldFence").Budget(40000));
			list.Add(Lined(new StructureType("wall.iron", "Iron fence", "Spears of iron on a low wall, between piers with gilded finials.", b => Lay(b, new Fence { Panel = WallsPart.IronFence, Post = WallsPart.IronPier, Module = 2.6f, Leaf = WallsPart.IronGateLeaf, GatePost = WallsPart.GatePier, GateWide = 3.7f, Hinge = 0.5f, Double = true })), 5f)
				.InPlaceOf("IronFence").Budget(60000));
			list.Add(Lined(new StructureType("wall.bamboo", "Bamboo fence", "Culms side by side, tied to rails with rope.", b => Lay(b, new Fence { Panel = WallsPart.Bamboo, Post = WallsPart.BambooPost, Module = 2f, Leaf = WallsPart.PicketGateLeaf, GateWide = 1.55f, Hinge = 0.12f })), 3f)
				.In("jungle", "swamp", "coast").Budget(65000));
			list.Add(Lined(new StructureType("wall.palm", "Palm rib fence", "The ribs of palm leaves tied upright, against sand and wind.", b => Lay(b, new Fence { Panel = WallsPart.PalmRib, Post = WallsPart.WattlePost, Module = 2f, Leaf = WallsPart.PicketGateLeaf, GateWide = 1.5f, Hinge = 0.1f })), 3f)
				.In("desert", "coast", "jungle").InPlaceOf("LinearPalmRib").Budget(40000));
			list.Add(Lined(new StructureType("wall.snow", "Snow wall", "Blocks cut from hard snow, with drifts against it.", b => Lay(b, new Fence { Panel = WallsPart.SnowWall, Corner = WallsPart.SnowPost, Leaf = WallsPart.PicketGateLeaf, GateWide = 2.1f, Hinge = 0.42f })), 4f)
				.In("cold").InPlaceOf("LinearSnowWall").Budget(40000));
			list.Add(Lined(new StructureType("wall.hedge", "Clipped hedge", "A hedge shorn square, its ends and corners cut to balls.", b => Lay(b, new Fence { Panel = WallsPart.Hedge, Corner = WallsPart.HedgePost, Leaf = WallsPart.PicketGateLeaf, GateWide = 2.35f, Hinge = 0.52f })), 4f)
				.Budget(30000));
			list.Add(Lined(new StructureType("wall.bones", "Bone fence", "The ribs of something huge, set in the ground and tied to a backbone.", b => Lay(b, new Fence { Panel = WallsPart.BoneFence, Post = null, Corner = WallsPart.BonePost, Leaf = WallsPart.PicketGateLeaf, GateWide = 1.6f, Hinge = 0.15f })), 4f)
				.In("blight", "wasteland", "volcanic", "desert", "cold").Budget(60000));
			list.Add(Lined(new StructureType("wall.hand-rope", "Hand rope", "Two ropes from post to post beside a steep path.", b => Lay(b, new Fence { Panel = WallsPart.RopeSpan, Post = WallsPart.RopePost })), 3f, 4f, 40f, false)
				.InPlaceOf("LinearHandRope").Budget(20000));
			list.Add(Lined(new StructureType("wall.posts", "Row of posts", "Stone or timber posts that keep carts off.", Posts), 4f, 4f, 40f, false)
				.InPlaceOf("LinearPost").Choice("Kind", new[] { "Timber", "Stone", "Piers" }, -1, "What stands there.").Budget(30000));
			list.Add(Lined(new StructureType("wall.clearance", "Clearance row", "Stones thrown to the edge of a field and grown over.", b => Lay(b, new Fence { Panel = WallsPart.ClearanceRow, End = null })), 3f, 4f, 40f, false)
				.InPlaceOf("LinearClearance").Budget(90000));
			list.Add(Lined(new StructureType("wall.roofed", "Roofed wall", "A plastered wall under a small tiled roof of its own, round a garden or a temple.", b => Lay(b, new Fence { Panel = WallsPart.RoofedWall, Corner = WallsPart.RoofedPost, Leaf = WallsPart.TownGateLeaf, GatePost = WallsPart.RoofedPost, GateWide = 3.4f, Hinge = 0.28f, Double = true })), 5f)
				.In("jungle", "temperate", "coast", "forest").Budget(50000));
			list.Add(Lined(new StructureType("wall.mud", "Mud rampart", "A thick wall of mud with rounded merlons and the poles its plasterers climb.", b => Lay(b, new Fence { Panel = WallsPart.MudWall, Corner = WallsPart.MudPier, GatePost = WallsPart.MudPier, Leaf = WallsPart.PalisadeGateLeaf, GateWide = 4.2f, Hinge = 0.72f, Double = true })), 6f)
				.In("desert", "savanna", "mediterranean").Budget(40000));
			list.Add(Lined(new StructureType("wall.stakes", "Hedge of stakes", "Sharpened stakes crossed through a log, against riders.", b => Lay(b, new Fence { Panel = WallsPart.StakeHedge })), 3f, 4f, 40f, false)
				.Budget(40000));
			list.Add(Lined(new StructureType("wall.barricade", "Barricade", "Planks, props and sacks thrown across a street.", b => Lay(b, new Fence { Panel = WallsPart.Barricade })), 3f, 4f, 16f, false)
				.Budget(40000));
			list.Add(Lined(new StructureType("wall.mantlets", "Row of mantlets", "Screens of planks and hide on props, a step apart, for archers in a siege.", b => Lay(b, new Fence { Panel = WallsPart.Mantlet, Module = 2.5f })), 3f, 4f, 24f, false)
				.Budget(30000));
			list.Add(new StructureType("wall.stile", "Stile", "A stretch of wall or fence with steps over it for people on foot.", Stile)
				.Choice("Over", new[] { "Drystone wall", "Pole fence" }, -1, "What it crosses.")
				.Number("Length", 4f, 16f, 0f, "How long the stretch is. 0 lets the seed choose.")
				.Size(18f, 5f, 3f).Budget(40000).Walked());
		}

		private static void SplitRail(StructureBuild b)
		{
			foreach (Leg leg in Legs(b, false))
			{
				// Bays lean to and fro by a third of a metre; their ends lie crossed.
				int bays = Math.Max(2, (int)Math.Round(leg.Length / 1.9f));
				if (bays % 2 == 1) bays++;
				Vector3 At(int i)
				{
					Vector3 p = leg.From + (leg.To - leg.From) * (i / (float)bays);
					return i % 2 == 0 ? p : p + StructureMath.Turn(new Vector3(0f, 0f, 0.62f), leg.Yaw);
				}
				for (int i = 0; i < bays; i++)
				{
					Vector3 a = At(i), c = At(i + 1), way = StructureMath.Unit(c - a);
					Vector3 from = a - way * 0.16f, to = c + way * 0.16f;
					b.Add(WallsPart.PoleFence, (from + to) * 0.5f + new Vector3(0f, i % 2 == 0 ? -0.24f : -0.12f, 0f), StructureMath.YawAlong(way), Facing.Any, new Vector3(StructureMath.Length(to - from) * 0.5f, 0.9f, 1.15f));
				}
				for (int i = leg.TurnsBefore ? 1 : 0; i <= bays; i++) b.Add(WallsPart.WattlePost, At(i) + new Vector3(0f, -0.35f, 0f), leg.Yaw);
			}
		}

		private static void Posts(StructureBuild b)
		{
			Enum post = b.Choice("Kind") == "Timber" ? WallsPart.PolePost : b.Choice("Kind") == "Stone" ? WallsPart.SlabFencePost : WallsPart.MortaredPier;
			foreach (Leg leg in Legs(b, false))
			{
				int count = Math.Max(1, (int)Math.Round(leg.Length / 1.6f));
				for (int i = leg.TurnsBefore ? 1 : 0; i <= count; i++) b.Add(post, leg.From + (leg.To - leg.From) * (i / (float)count), leg.Yaw + b.Random.Between(-4f, 4f));
			}
		}

		private static void Stile(StructureBuild b)
		{
			float half = b.Number("Length") * 0.5f;
			bool stone = b.Choice("Over") == "Drystone wall";
			b.Run(stone ? WallsPart.DrystoneWall : (Enum)WallsPart.PoleFence, new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f), 2f, Facing.Any, stone ? null : (Enum)WallsPart.PolePost, stone ? WallsPart.DrystoneCheek : (Enum)WallsPart.PolePost);
			b.Add(stone ? WallsPart.StoneStile : WallsPart.TimberStile, 0f, 0f, 0f);
			b.Goal("over the wall", new Vector3(0f, 1.2f, 0f), 0.4f);
			b.Goal("the other side", new Vector3(0f, 0f, -2.2f));
		}
	}
}
