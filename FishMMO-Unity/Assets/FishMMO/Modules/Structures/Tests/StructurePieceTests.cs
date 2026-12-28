using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared.Structures;
using FishMMO.Shared.Structures.Tools;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>What is made out of a piece besides itself: its look from far off, the skin of a roof, and what it leaves behind when it falls.</summary>
	[TestFixture]
	public class StructurePieceTests
	{
		[Test]
		public void TheFarColours_AreThoseOfThePictures()
		{
			Assert.AreEqual((int)Surface.Far, PieceFar.Means.Length, "a colour for every surface");
			for (int i = 0; i < PieceFar.Means.Length; i++) Same((Surface)i, PieceFar.Means[i], Mean(SurfacePainter.Paint((Surface)i).Colour));
			SurfacePainter.Picture props = SurfacePainter.Paint(Surface.Props);
			int cell = props.Width / 8;
			for (int i = 0; i < PieceFar.SwatchMeans.Length; i++)
			{
				int swatch = i;
				Same((Swatch)i, PieceFar.SwatchMeans[i], Mean(props.Colour.Where((_, at) => at % props.Width / cell + 8 * (3 - at / props.Width / cell) == swatch)));
			}
		}

		private static void Same(Enum of, uint kept, Vector3 seen)
		{
			var told = new Vector3(kept >> 16 & 255, kept >> 8 & 255, kept & 255);
			Assert.Less((told - seen).magnitude, 4f, $"{of} is painted ({seen.x:0}, {seen.y:0}, {seen.z:0}) now, and {kept:X6} is kept for it");
		}

		private static Vector3 Mean(IEnumerable<Color32> colours)
		{
			double r = 0, g = 0, b = 0;
			int count = 0;
			foreach (Color32 colour in colours)
			{
				if (colour.a == 0) continue;
				r += PieceFar.Light(colour.r / 255.0);
				g += PieceFar.Light(colour.g / 255.0);
				b += PieceFar.Light(colour.b / 255.0);
				count++;
			}
			float Shown(double sum) => (float)(255 * PieceFar.Shown(sum / Math.Max(1, count)));
			return new Vector3(Shown(r), Shown(g), Shown(b));
		}

		[Test]
		public void TheFarLook_IsTheSameShapeInFewSurfaces()
		{
			foreach (BuiltinPiece piece in BuiltinPieces.All)
			{
				PieceModel model = piece.Make(2), far = PieceFar.Of(model);
				Assert.AreEqual(model.TriangleCount, far.TriangleCount, piece.Name);
				foreach (Surface surface in far.Parts.Keys) Assert.IsTrue(surface == Surface.Far || surface == Surface.Props || !PieceFar.Joins(surface), $"{piece.Name} still has {surface}");
			}
		}

		[Test]
		public void ARoofIsSolid_AndAWallIsAsItWas()
		{
			var corners = new List<Vector3>();
			var faces = new List<int>();
			foreach (BuiltinPiece piece in BuiltinPieces.All.Where(p => p.Role == PieceRole.RoofSlope)) Assert.IsTrue(PieceShelter.Of(piece.Make(2), corners, faces), piece.Name);
			foreach (BuiltinPiece piece in BuiltinPieces.All.Where(p => p.Role == PieceRole.Wall || p.Role == PieceRole.Floor || p.Role == PieceRole.Table)) Assert.IsFalse(PieceShelter.Of(piece.Make(2), corners, faces), piece.Name);
		}

		[TestCase("tower.round")]
		[TestCase("farm.barn")]
		[TestCase("house.log-cabin")]
		public void Rubble_IsOfWhatTheBuildingWasMadeOf(string id)
		{
			Assert.AreEqual((int)RuinsPart.BrickHeap, (int)StructureDecay.BrickHeap);
			int heaps = 0;
			for (int seed = 1; seed <= 8; seed++)
			{
				StructureBuilt whole = StructureGenerator.Make(new StructureSpec { Type = id, Seed = seed });
				var made = new HashSet<Surface>();
				foreach (StructurePiece piece in whole.Everything()) made.UnionWith(StructureGenerator.Builtin(piece).Parts.Keys);
				foreach (StructurePiece piece in StructureGenerator.Make(new StructureSpec { Type = id, Seed = seed, Decay = 0.6f }).Pieces)
				{
					if (piece.Role != PieceRole.Rubble && piece.Role != PieceRole.RubbleHeap && piece.Role != PieceRole.Timbers && piece.Role != StructureDecay.BrickHeap) continue;
					heaps++;
					Assert.IsTrue(made.IsSupersetOf(StructureGenerator.Builtin(piece).Parts.Keys), $"seed {seed}: {piece.Role}");
				}
			}
			Assert.Greater(heaps, 0);
		}

		[Test]
		public void ANestedRuin_IsOne_AndWhatStandsRoundItIsNot()
		{
			StructureType type = StructureTypes.Find("tower.round");
			StructureStyleData style = StructureStyles.For("any");
			StructureBuilt Nested(float decay)
			{
				var spec = new StructureSpec { Type = type.Id, Seed = 5, Lot = type.Lot };
				var built = new StructureBuilt { Spec = spec, Type = type, Style = style, Palette = style.Palette, Lot = type.Lot, Height = type.Height };
				new StructureBuild(built, spec, type, style).Nest(type.Id, Vector3.zero, 90f, 1f, s => s.Decay = decay);
				return built;
			}
			StructureBuilt whole = Nested(0f), ruin = Nested(0.7f);
			Assert.IsFalse(whole.Pieces.Any(p => p.Role >= (PieceRole)BuiltinPiece.Broken));
			Assert.IsTrue(ruin.Pieces.Any(p => p.Role >= (PieceRole)BuiltinPiece.Broken), "it has broken pieces");
			Assert.IsFalse(ruin.Cold, "the fires round it burn on");
		}

		/// <summary>The far look keeps large parts only, so a stool has none: it must keep the look it has until it is a dot.</summary>
		[Test]
		public void AStoolByItself_IsSeenAsFarAsAHouse()
		{
			StructureKitSet kits = KitGenerator.Ensure();
			foreach ((string type, int looks) in new[] { ("furniture.stool", 2), ("house.stone-cottage", 3) })
			{
				StructureBuilt built = StructureGenerator.Make(new StructureSpec { Type = type, Lot = StructureTypes.Find(type).Lot, Seed = 3 }, kits, StructureGenerator.Builtin);
				StructureLayout layout = StructureLayout.Of(built, kits);
				try
				{
					Assert.AreEqual(looks, layout.LevelHeights.Length, type);
					Assert.AreEqual(0.012f, layout.LevelHeights[looks - 1], 1e-5f, type);
					StructureBuilding building = StructureBuilding.Stand(layout, null);
					building.Raise(true);
					foreach (LODGroup group in building.GetComponentsInChildren<LODGroup>())
					{
						LOD last = group.GetLODs()[looks - 1];
						if (looks == 2) Assert.IsNotEmpty(last.renderers, $"{type} has nothing to show from far off");
					}
					Object.DestroyImmediate(building.gameObject);
				}
				finally
				{
					Object.DestroyImmediate(layout);
				}
			}
		}
	}
}
