using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>The painted surfaces of a dungeon: the same on every machine, without a seam, with real bumps, and no light or shadow of any lamp in their colour.</summary>
	public class KitPaintTests
	{
		private const int Side = 128;

		private static readonly string[] Grounds = { KitPaint.PavingBody, KitPaint.TroddenBody, KitPaint.MireBody, KitPaint.SandBody, KitPaint.DriftBody, KitPaint.DustBody, KitPaint.SwardBody };

		public static IEnumerable<string> Bodies() =>
			KitPaint.Bodies.Concat(new[] { KitPaint.CragBody, KitPaint.BedsBody, KitPaint.RubbleBody, KitPaint.GlacierBody }).Concat(Grounds);

		private static float Bright(Color32 c) => (c.r + c.g + c.b) / 765f;

		[Test]
		public void ABody_IsPaintedTheSameEveryTime([ValueSource(nameof(Bodies))] string body)
		{
			KitPaint first = KitPaint.Of(body, null, Side), again = KitPaint.Of(body, null, Side);
			CollectionAssert.AreEqual(first.Relief, again.Relief);
			CollectionAssert.AreEqual(first.ColourMap(), again.ColourMap());
		}

		[Test]
		public void ABody_HasBumpsAndColour_AndNoSeam([ValueSource(nameof(Bodies))] string body)
		{
			KitPaint paint = KitPaint.Of(body, null, Side);
			Color32[] normal = paint.NormalMap(), colour = paint.ColourMap(), mask = paint.MaskMap();
			float lean = normal.Average(n => Mathf.Abs(n.r / 127.5f - 1f) + Mathf.Abs(n.g / 127.5f - 1f));
			Assert.Greater(lean, 0.012f, "it is flat");
			// Lit alike from every side: a picture with light in it leans one way.
			Assert.Less(Mathf.Abs(normal.Average(n => n.r / 127.5f - 1f)), 0.02f);
			Assert.Less(Mathf.Abs(normal.Average(n => n.g / 127.5f - 1f)), 0.02f);
			Assert.That(colour.Average(Bright), Is.InRange(0.06f, 0.95f));
			Assert.That(mask.Average(m => m.g / 255f), Is.GreaterThan(0.6f), "it is darkened in more than its hollows");
			// The step over the border is like any other step.
			double inside = 0, border = 0;
			for (int y = 0; y < Side; y++)
			{
				for (int x = 0; x < Side - 1; x++)
				{
					inside += Mathf.Abs(paint.Relief[y * Side + x + 1] - paint.Relief[y * Side + x]) + Mathf.Abs(paint.Relief[(x + 1) * Side + y] - paint.Relief[x * Side + y]);
				}
				border += Mathf.Abs(paint.Relief[y * Side] - paint.Relief[y * Side + Side - 1]) + Mathf.Abs(paint.Relief[y] - paint.Relief[(Side - 1) * Side + y]);
			}
			// A joint or a seam between beds may well lie just there, so that one line is far rougher than most.
			Assert.Less(border / Side, 12 * inside / (Side * (Side - 1)) + 1e-4, "it does not go on where it begins again");
		}

		/// <summary>Over half red is metal to the shader (FishDungeonLit.hlsl), under it how deep the relief is.</summary>
		[Test]
		public void OnlyIron_IsMetal([ValueSource(nameof(Bodies))] string body)
		{
			Color32[] mask = KitPaint.Of(body, null, Side).MaskMap();
			if (body == "Iron")
			{
				Assert.That(mask.Min(m => m.r), Is.GreaterThan(127), "read as deep where it is rusted");
				Assert.That(mask.Average(m => m.r / 255f), Is.GreaterThan(0.6f), "most of it is bare");
				return;
			}
			Assert.That(mask.Max(m => m.r), Is.LessThan(129), "stone, wood and bone mirror nothing");
		}

		[Test]
		public void MossOnIron_IsNoMetal()
		{
			Assert.Less(KitPaint.Of("Iron", "Mossy", Side).MaskMap().Average(m => m.r), KitPaint.Of("Iron", null, Side).MaskMap().Average(m => m.r) - 2);
		}

		[Test]
		public void EveryGroundOfTheSuites_IsPainted_OrLeftAsItIsOnPurpose()
		{
			var left = new[] { "Grass", "Brick", "CrackedEarth", "MetalFrost", "FlagstoneMoppen", "FlagstoneBitumen" };
			var seen = new HashSet<string>();
			foreach (KitRecipe recipe in KitRecipes.All)
			{
				foreach (KitSurface surface in recipe.Surfaces)
				{
					int at = surface.Look.IndexOf("Ground_", StringComparison.Ordinal);
					if (at < 0)
					{
						continue;
					}
					string layer = System.IO.Path.GetFileNameWithoutExtension(surface.Look.Substring(at));
					bool painted = KitPaintStore.ForGround(layer, out string path, out float metres);
					Assert.IsTrue(painted || left.Any(name => layer.Substring(7).StartsWith(name, StringComparison.Ordinal)), $"{recipe.Name}: nothing is painted for {layer}");
					if (painted)
					{
						Assert.IsTrue(KitPaintStore.Is(path));
						Assert.That(metres, Is.InRange(1f, 5f));
						seen.Add(path);
					}
				}
			}
			Assert.Greater(seen.Count, 8, "too few of the painted grounds are in use");
		}

		[Test]
		public void GroundsWithNamesAlike_AreNotTakenForOneAnother()
		{
			string Of(string layer) => KitPaintStore.ForGround(layer, out string path, out _) ? path : null;
			StringAssert.EndsWith(KitPaint.BedsBody, Of("Ground_Sandstone"));
			StringAssert.EndsWith(KitPaint.SandBody, Of("Ground_SandErg"));
			StringAssert.EndsWith(KitPaint.CragBody, Of("Ground_MudstoneScarp"));
			StringAssert.EndsWith(KitPaint.MireBody, Of("Ground_MudRedClay"));
			StringAssert.EndsWith(KitPaint.CragBody, Of("Ground_Rock"));
			StringAssert.EndsWith(KitPaint.RubbleBody, Of("Ground_RockSchistShatter"));
			StringAssert.EndsWith(KitPaint.TroddenBody, Of("Ground_PathGrit"));
			Assert.IsNull(Of("Ground_GrassMeadow"));
			Assert.IsNull(Of("Rock_Basalt"));
		}

		[Test]
		public void Fading_LeavesAMiddlingGrey()
		{
			KitPaint paint = KitPaint.Of("Stone", "Mossy", Side);
			paint.Fade(0.42f);
			Vector3 sum = Vector3.zero;
			foreach (Vector3 c in paint.Colour)
			{
				sum += c;
			}
			sum /= paint.Colour.Length;
			Assert.That(sum.x, Is.EqualTo(0.42f).Within(0.002f));
			Assert.That(sum.y, Is.EqualTo(0.42f).Within(0.002f));
			Assert.That(sum.z, Is.EqualTo(0.42f).Within(0.002f));
		}
	}
}
