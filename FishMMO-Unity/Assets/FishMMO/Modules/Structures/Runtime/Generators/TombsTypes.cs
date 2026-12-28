using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Graves, mounds, tombs and what is left of those nobody buried.</summary>
	internal static partial class TombsTypes
	{
		/// <summary>The rim of a sarcophagus: where its lid lies.</summary>
		internal const float ChestHigh = 0.86f;

		internal static void Add(List<StructureType> list)
		{
			Graves(list);
			Remains(list);
			Houses(list);
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		// ── Under the sky ──

		private static readonly string[] Graved = { "Headstone", "Pillar", "Slab", "Wooden board", "Kerb and flowers", "Fresh" };

		/// <summary>One grave 2 m long, its head at the point, the dead lying towards +z.</summary>
		internal static void Grave(StructureBuild b, Vector3 at, string kind, float yaw = 0f)
		{
			using (b.At(at, yaw))
			{
				float size = b.Random.Between(0.92f, 1.1f);
				switch (kind)
				{
					case "Pillar":
						b.Add(TombsPart.HeadstoneTall, Vector3.zero, 0f, Facing.Any, V(size));
						if (b.Random.Chance(0.5f)) b.Add(TombsPart.GraveKerb, V(0f, 0f, 0.45f));
						break;
					case "Slab":
						b.Add(TombsPart.Ledger, V(0f, 0f, 1.05f), 0f, Facing.Any, V(size));
						if (b.Random.Chance(0.5f)) b.Add(TombsPart.Headstone, V(0f, 0f, -0.2f), 0f, Facing.Any, V(size));
						break;
					case "Wooden board":
						b.Add(TombsPart.WoodMarker, Vector3.zero, b.Random.Between(-6f, 6f), Facing.Any, V(size));
						if (b.Random.Chance(0.6f)) b.Add(TombsPart.FreshGrave, V(0f, 0f, 0.1f));
						break;
					case "Kerb and flowers":
						b.Add(TombsPart.Headstone, Vector3.zero, 0f, Facing.Any, V(size));
						b.Add(TombsPart.GraveKerb, V(0f, 0f, 0.05f));
						break;
					case "Fresh":
						b.Add(TombsPart.FreshGrave, V(0f, 0f, 0.1f));
						b.Add(TombsPart.WoodMarker, Vector3.zero, 0f, Facing.Any, V(0.9f));
						break;
					default:
						b.Add(TombsPart.Headstone, Vector3.zero, b.Random.Between(-3f, 3f), Facing.Any, V(size));
						break;
				}
			}
		}

		private static void Graves(List<StructureType> list)
		{
			list.Add(new StructureType("tomb.gravestone", "Grave", "One grave: a stone, a pillar with an urn, a slab, a board, or earth not yet settled.", b =>
				{
					Grave(b, V(0f, 0f, -0.8f), b.Choice("Kind"));
					if (b.Tick("Gifts")) SacredTypes.Gifts(b, V(0.1f, 0f, -0.35f + (b.Whole("Kind") > 1 ? 1.75f : 0f)), 0.35f, 1);
				})
				.InPlaceOf("Gravestone").Size(3f, 5f, 3.5f).Budget(5500, 8)
				.Choice("Kind", Graved, -1, "What marks it.")
				.Tick("Gifts", false, "Candles or bowls somebody left."));
			list.Add(new StructureType("tomb.graveyard", "Graveyard", "Rows of graves of every age inside a low wall, a lantern for the dead, a gate that is never locked.", Graveyard)
				.Size(28f, 30f, 8f).Budget(170000, 14).Walked()
				.Whole("Rows", 2, 5, 0, "0 lets the seed choose.")
				.Whole("Graves", 4, 8, 0, "In a row. 0 lets the seed choose.")
				.Number("Taken", 0.4f, 1f, 0f, "How much of the ground is used. 0 lets the seed choose.")
				.Choice("Edge", new[] { "Wall", "Iron rail", "Open" }, -1, "What runs round it.")
				.Tick("Lychgate", true, "A roofed gate."));
			list.Add(new StructureType("tomb.family-grave", "Family grave", "A railed plot where a stone figure has been weeping for a hundred years.", b =>
				{
					bool angel = b.Choice("Figure") == "Winged guardian";
					MonumentsTypes.Stage(b, V(0f, 0f, -1.2f), 0.95f, 1, 0.3f);
					b.Add(MonumentsPart.PlinthSquare, V(0f, 0.2f, -1.2f), 0f, Facing.Any, V(0.85f, 0.75f, 0.85f));
					b.Add(angel ? MonumentsPart.StatueAngel : MonumentsPart.StatueMourner, V(0f, 0.2f + MonumentsParts.PlinthHigh * 0.75f, -1.2f), 0f, Facing.Any, V(0.85f));
					for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.Ledger, V(k * 1.1f, 0f, 0.75f), 0f);
					if (b.Chance(0.6f)) b.Add(TombsPart.Urn, V(0f, 0f, 0.4f));
					float x = 2f, z = 2.2f;
					b.Run(TombsPart.GraveRail, V(x, 0f, z), V(x, 0f, -z));
					b.Run(TombsPart.GraveRail, V(x, 0f, -z), V(-x, 0f, -z));
					b.Run(TombsPart.GraveRail, V(-x, 0f, -z), V(-x, 0f, z));
				})
				.Size(6f, 7f, 5f).Budget(26000, 6).Choice("Figure", new[] { "Mourner", "Winged guardian" }, -1, "Who stands over it."));
			list.Add(new StructureType("tomb.grave-mound", "Grave mound", "Stones heaped over somebody, or a small green hill with a stone at its foot.", b =>
				{
					if (b.Choice("Kind") == "Cairn")
					{
						b.Add(TombsPart.CairnHeap, Vector3.zero, b.Random.Between(0f, 360f), Facing.Any, V(1.5f, 1.15f, 2.0f));
						b.Add(b.Random.Chance(0.5f) ? TombsPart.WoodMarker : TombsPart.Headstone, V(0f, 0f, -1.75f));
						if (b.Chance(0.6f)) b.Add(TombsPart.DroppedArms, V(0.7f, 0f, 1.7f), 30f);
						return;
					}
					float s = b.Random.Between(0.34f, 0.46f);
					b.Add(TombsPart.Barrow, Vector3.zero, b.Random.Between(0f, 360f), Facing.Any, V(s, s * 1.05f, s));
					for (int i = 0; i < 14; i++) b.Add(TombsPart.KerbStone, StructureMath.Turn(V(0f, -0.05f, 7f * s), i * 360f / 14f), i * 360f / 14f, Facing.Any, V(0.75f, b.Random.Between(0.45f, 0.75f), 0.75f));
					b.Add(b.Random.Chance(0.4f) ? SacredPart.RuneStone : SacredPart.Menhir, V(0f, 0f, 7f * s + 0.75f), 0f, Facing.Any, V(0.62f));
				})
				.InPlaceOf("GraveMound").Size(10f, 10f, 3.5f).Budget(12000, 7).Choice("Kind", new[] { "Cairn", "Turf" }, -1, "What covers the dead."));
			list.Add(new StructureType("tomb.sarcophagus", "Sarcophagus", "A stone coffin with a lid: plain, or a knight or a lady lying on it as if asleep.", b =>
				{
					float y = MonumentsTypes.Stage(b, Vector3.zero, 1.25f, 1 + b.Random.Range(2), 0.35f);
					string lid = b.Choice("Lid");
					Chest(b, V(0f, y, 0f), lid);
					if (b.Tick("Canopy"))
					{
						for (int i = 0; i < 4; i++) MonumentsTypes.Pillar(b, StructureMath.Turn(V(1.1f, y, 1.1f), i * 90f), MonumentsPart.ShaftTwisted, MonumentsPart.HeadPlain, 1.9f, 0.42f);
						float top = y + 1.9f + (MonumentsParts.FootHigh + MonumentsParts.HeadHigh) * 0.42f;
						b.Add(MonumentsPart.StepSquare, V(0f, top, 0f), 0f, Facing.Any, V(1.42f, 1f, 1.42f));
						b.Add(TombsPart.Dome, V(0f, top + 0.2f, 0f), 0f, Facing.Any, V(0.42f, 0.36f, 0.42f));
					}
					else if (b.Chance(0.5f)) for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.Candles, V(k * 0.95f, y, 0.8f));
				})
				.InPlaceOf("Sarcophagus").Size(5f, 5f, 5f).Budget(22000, 7)
				.Choice("Lid", new[] { "Plain", "Knight", "Lady", "Pushed aside" }, -1, "What lies on top.")
				.Tick("Canopy", false, "A small dome on four twisted pillars over it."));
			list.Add(new StructureType("tomb.lantern", "Lantern of the dead", "A hollow stone column with a light at its top, so nobody has to lie in the dark.", b =>
				{
					b.Add(TombsPart.DeadLantern, V(0f, MonumentsTypes.Stage(b, Vector3.zero, 1f, b.Whole("Steps"), 0.35f, b.Chance(0.4f)), 0f), 0f, Facing.Any, V(b.Random.Between(0.95f, 1.2f)));
				})
				.InPlaceOf("LanterneDesMorts").Size(6f, 6f, 8f).Budget(8000, 5).Whole("Steps", 1, 4, 0, "0 lets the seed choose."));
			list.Add(new StructureType("tomb.urn-field", "Urn field", "Ashes in rows of urns, each on its slab, a wall of niches behind them.", b =>
				{
					int wide = b.Whole("Wide");
					for (int i = 0; i < wide; i++) b.Add(TombsPart.UrnWall, V((i - (wide - 1) * 0.5f) * 2f, 0f, -2.6f), 0f, Facing.Any, V(1f, 0.72f, 1f));
					for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.PierSquare, V(k * (wide + 0.25f), 0f, -2.8f), 0f, Facing.Any, V(0.85f, 0.8f, 0.85f));
					for (int row = 0; row < 3; row++)
					{
						for (int i = 0; i < wide * 2; i++)
						{
							if (!b.Random.Chance(0.86f)) continue;
							Vector3 at = V((i - (wide * 2 - 1) * 0.5f) * 1.0f, 0f, -1.1f + row * 1.35f);
							b.Add(MonumentsPart.StepSquare, at + V(0f, -0.04f, 0f), 0f, Facing.Any, V(0.33f, 0.8f, 0.33f));
							b.Add(TombsPart.Urn, at + V(0f, 0.12f, 0f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.75f, 1.05f)));
						}
					}
				}).Size(14f, 8f, 3.5f).Budget(60000, 7).Whole("Wide", 2, 6, 0, "Lengths of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("tomb.pyre", "Funeral pyre", "Logs laid crosswise, brushwood, somebody under a cloth on top. Lit, or waiting for a torch.", b =>
				{
					b.Add(TombsPart.Pyre, Vector3.zero, 0f, Facing.Any, V(b.Random.Between(1f, 1.2f)));
					if (b.Tick("Burning"))
					{
						b.Light(MarkKind.Fire, V(0f, 1.0f, 0f), 2.2f);
						b.Light(MarkKind.Fire, V(0.3f, 0.6f, 0.9f), 1.4f);
						b.Light(MarkKind.Fire, V(-0.3f, 0.6f, -0.9f), 1.4f);
						b.Smoke(V(0f, 2.2f, 0f), 1.6f);
					}
					for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Brazier, V(k * 2.2f, 0f, 1.6f), 0f, Facing.Any, V(0.9f));
					SacredTypes.Gifts(b, V(0f, 0f, 2.1f), 0.9f, 2);
				}).Size(6.5f, 6.5f, 4f).Budget(14000, 9).Tick("Burning", true, "Fire and smoke."));
			list.Add(new StructureType("tomb.sky-burial", "Sky burial", "Platforms on tall posts where the dead are given to the wind and the birds.", SkyBurial)
				.In("steppe", "mountain", "cold").Size(16f, 9f, 5.5f).Budget(32000, 9)
				.Whole("Platforms", 1, 4, 0, "0 lets the seed choose."));
			list.Add(new StructureType("tomb.ship", "Ship burial", "A ship set into the ground with its lord aboard, stones round it in the shape of a greater one.", ShipBurial)
				.Size(13f, 19f, 5f).Budget(40000, 12)
				.Tick("Lord", true, "The dead under a cloth, with weapons and chests.")
				.Tick("Stones", true, "Standing stones in the outline of a hull."));
		}

		/// <summary>A sarcophagus with its head towards −z.</summary>
		internal static void Chest(StructureBuild b, Vector3 at, string lid, float yaw = 0f)
		{
			using (b.At(at, yaw))
			{
				b.Add(TombsPart.Sarcophagus, Vector3.zero);
				switch (lid)
				{
					case "Knight": b.Add(TombsPart.LidKnight, V(0f, ChestHigh, 0f)); break;
					case "Lady": b.Add(TombsPart.LidLady, V(0f, ChestHigh, 0f)); break;
					case "Pushed aside": b.Add(TombsPart.LidPlain, V(0.30f, ChestHigh, 0.22f), 17f); break;
					default: b.Add(TombsPart.LidPlain, V(0f, ChestHigh, 0f)); break;
				}
			}
		}

		private static void Graveyard(StructureBuild b)
		{
			int rows = b.Whole("Rows"), wide = b.Whole("Graves") / 2 * 2;
			float taken = b.Number("Taken");
			// A path of 2 m in the middle; graves 1.9 m apart, rows 3.6 m.
			float x = 1f + wide * 0.5f * 2f + 1f, z = rows * 1.8f + 1.4f;
			x = (float)Math.Round(x);
			z = (float)Math.Ceiling(z);
			for (int row = 0; row < rows; row++)
			{
				string habit = b.Random.Pick(Graved);
				for (int i = 0; i < wide; i++)
				{
					if (!b.Random.Chance(taken)) continue;
					float side = i % 2 == 0 ? 1f : -1f, at = side * (2.0f + i / 2 * 1.95f);
					Grave(b, V(at + b.Random.Between(-0.12f, 0.12f), 0f, z - 3.6f - row * 3.6f + b.Random.Between(-0.15f, 0.15f)), b.Random.Chance(0.45f) ? habit : b.Random.Pick(Graved), b.Random.Between(-5f, 5f));
				}
			}
			for (float p = -z + 1f; p < z; p += 1f) for (int k = 0; k < 2; k++) if (b.Random.Chance(0.9f)) b.Add(PieceRole.PathStone, V(k - 0.5f, 0f, p), 90f * b.Random.Range(4));
			b.Add(TombsPart.DeadLantern, V(0f, 0f, -z + 1.6f), 0f, Facing.Any, V(0.85f));
			if (b.Chance(0.6f)) b.Add(SacredPart.RagTree, V((b.Chance(0.5f) ? 1f : -1f) * (x - 0.9f), 0f, -z + 1f), b.Random.Between(0f, 360f), Facing.Any, V(1.3f));
			string edge = b.Choice("Edge");
			if (edge != "Open")
			{
				bool wall = edge == "Wall";
				Enum part = wall ? PieceRole.Parapet : (Enum)TombsPart.GraveRail;
				Facing facing = wall ? Facing.Stone : Facing.Any;
				b.Run(part, V(-x, 0f, z), V(-2f, 0f, z), 2f, facing);
				b.Run(part, V(2f, 0f, z), V(x, 0f, z), 2f, facing);
				b.Run(part, V(x, 0f, z), V(x, 0f, -z), 2f, facing);
				b.Run(part, V(x, 0f, -z), V(-x, 0f, -z), 2f, facing);
				b.Run(part, V(-x, 0f, -z), V(-x, 0f, z), 2f, facing);
				for (int c = 0; c < 4; c++) b.Add(PieceRole.ParapetPost, V(c < 2 ? x : -x, 0f, c % 2 == 0 ? z : -z), 0f, Facing.Stone, V(1.1f, 1.15f, 1.1f));
				for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.ParapetPost, V(k * 2f, 0f, z), 0f, Facing.Stone, V(1.1f, 1.3f, 1.1f));
			}
			if (b.Tick("Lychgate")) b.Nest("sacred.lychgate", V(0f, 0f, z), 0f, 1f, s => s.With("Wall", 0f).With("Bench", 0f), false);
			b.Street(V(0f, 0f, z + 4f));
			b.Goal("By the lantern", V(0f, 0f, -z + 3.2f));
		}

		private static void SkyBurial(StructureBuild b)
		{
			int count = b.Whole("Platforms");
			for (int i = 0; i < count; i++)
			{
				using (b.At(V((i - (count - 1) * 0.5f) * 3.3f, 0f, b.Random.Between(-1.2f, 0.6f)), b.Random.Between(-14f, 14f)))
				{
					float tall = b.Random.Between(2.2f, 3.0f);
					b.Add(TombsPart.SkyBier, Vector3.zero, 0f, Facing.Any, V(1f, tall / 2.6f, 1f));
					b.Add(TombsPart.Shroud, V(0f, tall, 0f));
					b.Add(TombsPart.Offerings, V(0.2f, 0f, 1.45f), b.Random.Between(0f, 360f));
					if (b.Random.Chance(0.5f)) b.Add(TombsPart.BoneHeap, V(b.Random.Between(-0.5f, 0.5f), 0f, -0.2f), b.Random.Between(0f, 360f), Facing.Any, V(0.55f));
					b.Swaying(PieceRole.Flag, V(-0.8f, tall + 0.3f, 0.97f), 180f, 8f, V(0f, 1f, 0f), 0.4f, Facing.Any, V(0.55f, 0.6f, 0.55f));
				}
			}
			b.Add(TombsPart.SkullPole, V(-(count * 1.65f) - 0.2f, 0f, 1.9f), 20f);
			b.Add(TombsPart.CairnHeap, V(count * 1.65f + 0.3f, 0f, 1.7f), 0f, Facing.Any, V(0.7f));
		}

		private static void ShipBurial(StructureBuild b)
		{
			b.Add(TombsPart.ShipOfTheDead, Vector3.zero);
			if (b.Tick("Lord"))
			{
				b.Add(TombsPart.Shroud, V(0f, 0.12f, -0.4f));
				b.Add(TombsPart.DroppedArms, V(0f, 0.12f, 1.5f), 10f);
				b.Add(TombsPart.Coffer, V(0.35f, 0.12f, -2.1f), 15f);
				b.Add(TombsPart.Urn, V(-0.5f, 0.12f, -1.9f), 0f, Facing.Any, V(0.8f));
				b.Add(TombsPart.Offerings, V(-0.45f, 0.12f, 2.2f));
			}
			if (b.Tick("Stones"))
			{
				const int side = 8;
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i <= side; i++)
					{
						if (k > 0 && (i == 0 || i == side)) continue;
						// Two arcs that meet in points, the tallest stones at both ends.
						float t = -1f + 2f * i / side, tall = 0.42f + 0.34f * t * t;
						b.Add(SacredPart.Menhir, V(k * 4.2f * (1f - t * t), 0f, t * 7.6f), 90f + k * t * 50f, Facing.Any, V(tall + 0.1f, tall * b.Random.Between(0.9f, 1.1f), tall + 0.1f));
					}
				}
			}
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Brazier, V(k * 2.4f, 0f, 3.2f), 0f, Facing.Any, V(0.85f));
		}

		// ── What is left ──

		private static void Remains(List<StructureType> list)
		{
			list.Add(new StructureType("tomb.bone-pile", "Bone pile", "More bones than one creature ever had.", b =>
				{
					int count = b.Whole("Heaps");
					for (int i = 0; i < count; i++) b.Add(TombsPart.BoneHeap, count == 1 ? Vector3.zero : StructureMath.Turn(V(0f, 0f, i == 0 ? 0f : 0.95f), i * 137f), b.Random.Between(0f, 360f), Facing.Any, V(1f) * (i == 0 ? 1.7f : b.Random.Between(0.8f, 1.25f)));
					if (b.Chance(0.6f)) b.Add(TombsPart.Skeleton, V(b.Random.Between(-0.4f, 0.4f), 0f, 1.9f), b.Random.Between(60f, 120f));
				}).InPlaceOf("BonePile").Size(6f, 7f, 2.5f).Budget(24000, 4).Whole("Heaps", 1, 4, 0, "0 lets the seed choose."));
			list.Add(new StructureType("tomb.remains", "Lost remains", "Somebody who did not get home, and what they carried.", b =>
				{
					b.Add(TombsPart.Skeleton, V(0f, 0f, 0f), b.Random.Between(0f, 360f));
					b.Add(TombsPart.DroppedArms, StructureMath.Turn(V(0f, 0f, 1.15f), b.Random.Between(0f, 360f)), b.Random.Between(0f, 360f));
					if (b.Chance(0.5f)) b.Add(TombsPart.Coffer, StructureMath.Turn(V(0f, 0f, -1.35f), b.Random.Between(-30f, 30f)), b.Random.Between(-40f, 40f));
					if (b.Chance(0.4f)) b.Add(SacredPart.GroveStone, V(1.5f, 0f, -0.6f), b.Random.Between(0f, 360f));
				}).InPlaceOf("LostRemains").Size(6f, 6f, 2f).Budget(9000, 8));
			list.Add(new StructureType("tomb.battle-graves", "Battle graves", "A row dug in haste: boards, swords for headstones, the last holes still open for the coffins beside them.", b =>
				{
					int count = b.Whole("Graves");
					for (int i = 0; i < count; i++)
					{
						Vector3 at = V((i - (count - 1) * 0.5f) * 1.7f, 0f, b.Random.Between(-0.15f, 0.15f));
						b.Add(TombsPart.FreshGrave, at + V(0f, 0f, 0.1f), b.Random.Between(-4f, 4f));
						if (b.Random.Chance(0.75f)) b.Add(TombsPart.WoodMarker, at, b.Random.Between(-8f, 8f));
						else b.Add(TombsPart.DroppedArms, at + V(0f, 0.2f, 1f), b.Random.Between(0f, 360f), Facing.Any, V(0.8f));
					}
					b.Add(TombsPart.Coffin, V(count * 0.85f + 1.1f, 0f, 0.8f), 8f);
					if (b.Chance(0.6f)) b.Add(TombsPart.Coffin, V(count * 0.85f + 2.2f, 0f, 0.9f), -5f);
				}).Size(17f, 5f, 2.5f).Budget(22000, 7).Whole("Graves", 2, 6, 0, "0 lets the seed choose."));
		}
	}
}
