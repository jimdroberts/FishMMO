using System;
using UnityEngine;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>What is seen from the way: the burning mill, farms in the wheat, and the towers over the river.</summary>
	internal static partial class HarrowsEndVillage
	{
		/// <summary>The mill on its mound behind the village.</summary>
		public static readonly Vector2 MillAt = new Vector2(-148f, -26f);

		/// <summary>The hay that burns out in the fields.</summary>
		public static readonly Vector2[] Ricks = { new Vector2(-104f, -46f), new Vector2(-70f, 44f) };

		private static void Around()
		{
			Put("Burning Mill", b =>
			{
				b.Nest("works.smock-mill", Vector3.zero, 0f, 1.15f, spec => { spec.With("Facing", 62f); spec.With("Sails", 0f); }, false);
				// The sails stand still: what is left of the canvas burns along two of the arms.
				float cap = (Plinth + StructureMeasures.Storey + 6.42f + 1f) * 1.15f, yaw = 62f;
				for (int i = b.Built.Moving.Count - 1; i >= 0; i--)
				{
					if (b.Built.Moving[i].Wind) b.Built.Pieces.Add(b.Built.Moving[i].Piece);
					b.Built.Moving.RemoveAt(i);
				}
				using (b.At(new Vector3(0f, cap, 0f), yaw))
				{
					for (int i = 1; i <= 4; i++)
					{
						b.Light(MarkKind.Fire, new Vector3(0f, i * 1.6f, 4.2f), 2.6f - i * 0.25f);
						b.Light(MarkKind.Fire, new Vector3(i * 1.6f, 1.15f, 4.2f), 2.4f - i * 0.25f);
					}
					b.Light(MarkKind.Fire, new Vector3(0f, 1.6f, 0f), 4f);
					b.Light(MarkKind.Fire, new Vector3(0.8f, 0.4f, 1.8f), 3f);
					b.Light(MarkKind.Embers, new Vector3(0f, 2f, 2f), 3f);
					b.Smoke(new Vector3(0f, 2.8f, 0f), 7f);
					b.Smoke(new Vector3(-0.8f, 2.2f, 0.8f), 6f);
				}
				b.Light(MarkKind.Fire, new Vector3(2.6f, 0.4f, 3.4f), 2f);
			}, Burnt, On(MillAt.x, MillAt.y), 0f, null, 51, true);

			Put("Great Barn", b => b.Nest("farm.barn", Vector3.zero, 0f, 1f, null, false), Red, On(-131f, 24f), 200f, null, 52, true);
			Put("Fold Farm", b => { House(b, 6, false, true); }, Green, On(24f, 27f), 180f, null, 53);
			Put("River Farm", b => { House(b, 5, false, true); }, Blue, On(70f, 24f), 180f, null, 54);
			Put("Yard House", b => { House(b, 5, false, true); }, Red, On(-2f, -25f), 0f, null, 55);
			Put("Smoking Barn", b => { House(b, 5, false, false); Flames(b, 5); }, Burnt, On(66f, -27f), 20f, null, 56);

			Put("Field Things", b =>
			{
				foreach ((float x, float z, float yaw) in new[] { (-140f, 52f, 15f), (-70f, 44f, 70f), (0f, 48f, 100f), (44f, -46f, 20f), (-104f, -46f, 130f) }) b.Add(FarmPart.RickRound, On(x, z), yaw);
				foreach ((float x, float z) in new[] { (-88f, 38f), (-20f, -44f), (36f, 40f), (-126f, -52f) }) b.Add(FarmPart.Scarecrow, On(x, z), x * 7f);
				// Two ricks were lit in passing.
				foreach (Vector2 rick in Ricks)
				{
					for (int i = 0; i < 3; i++)
					{
						Vector3 at = On(rick.x, rick.y) + StructureMath.Turn(new Vector3(0f, 0f, 1.7f - i * 0.4f), i * 120f + 40f) + new Vector3(0f, 3f + i * 0.6f, 0f);
						b.Light(MarkKind.Fire, at, 2f);
						Fires[at - new Vector3(0f, 0.3f, 0f)] = 1.4f;
					}
				}
				for (int i = 0; i < 26; i++)
				{
					float x = -60f + i % 9 * 6.5f + i / 9 * 2f, z = 34f + i / 9 * 6f;
					b.Add(FarmPart.Stook, On(x, z), i * 47f);
				}
				for (int i = 0; i < 18; i++) b.Add(FarmPart.Stook, On(10f + i % 6 * 6.5f, -34f - i / 6 * 6f), i * 63f);
			}, Green, Vector3.zero, 0f, null, 57, true);

			// Where the raiders came along the road: their torches still stand in the verge.
			Put("Raider Torches", b =>
			{
				foreach ((float x, float z) in new[] { (-182f, -3f), (-178f, 4f), (-172f, -5f), (-169f, 5f), (-163f, -2.5f), (-160f, 6f), (-155f, 1.5f), (-152f, 9f), (-141f, -7f), (-138f, 7f) })
				{
					b.Add(LightsPart.Post, On(x, z, -0.5f), 0f, Facing.Any, new Vector3(0.7f, 0.8f, 0.7f));
					b.Add(LightsPart.EmberTorch, On(x, z, 1.6f), 0f, Facing.Any, new Vector3(1.4f, 1.3f, 1.4f));
					Fires[On(x, z, 2f)] = 0.42f;
				}
			}, Green, Vector3.zero, 0f, null, 59, true);

			// Hedges round the fields nearest the village.
			Put("Field Hedges", b =>
			{
				Line(b, WallsPart.Hedge, 2f, null, -118f, 27f, -54f, 27f);
				Line(b, WallsPart.Hedge, 2f, null, -118f, -27f, -36f, -27f);
				Line(b, WallsPart.Hedge, 2f, null, 34f, 18f, 58f, 18f);
				Line(b, WallsPart.PoleFence, 2f, WallsPart.PolePost, 12f, -18f, 52f, -18f);
				Line(b, WallsPart.PoleFence, 2f, WallsPart.PolePost, -24f, 24f, 10f, 24f);
			}, Green, Vector3.zero, 0f, null, 58, true);

			// The towers ahead: a walled town on its hill, out of reach and out of danger.
			StructureStyleData town = Look(Rgb(0.24f, 0.32f, 0.46f), Rgb(1f, 0.95f, 0.86f), Facing.Stone);
			town.Roof = Facing.Shingle;
			town.Palette.Roof = Rgb(0.62f, 0.70f, 0.86f);
			town.Palette.Stone = Rgb(1.10f, 1.04f, 0.94f);
			Put("Far Keep", b => b.Nest("tower.square", Vector3.zero, 0f, 1.9f, null, false), town, On(206f, 14f), 250f, null, 61, true);
			Put("Far Tower", b => b.Nest("tower.round", Vector3.zero, 0f, 1.6f, null, false), town, On(196f, -12f), 280f, null, 62, true);
			Put("Far Tower", b => b.Nest("tower.round", Vector3.zero, 0f, 1.6f, null, false), town, On(200f, 38f), 240f, null, 62, true).Name = "Far Tower North";
			Put("Far Wall", b =>
			{
				Line(b, WallsPart.CurtainWall, 2f, null, 196f, -12f, 190f, 2f, 192f, 22f, 200f, 38f);
			}, town, Vector3.zero, 0f, null, 63, true);
			Put("Far Landing", b => b.Nest("harbour.pier", Vector3.zero, 0f, 1f, spec => { spec.With("Length", 12f); spec.With("Head", 0f); }, false), Green, new Vector3(160f, PierHigh, 0f), 90f, null, 64, true);
		}
	}
}
