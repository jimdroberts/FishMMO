using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The ways into dungeons, a type for each of <see cref="EntranceFaces.All"/>. What lies behind the opening is not theirs:
	/// they keep the first stretch of it hidden and dark, and end where it begins.
	/// </summary>
	/// <remarks>
	/// The lot's middle is the middle of the threshold. Everything is laid out at the usual size and grows with the Size
	/// setting, but for the stairs: those keep steps people can climb.
	/// </remarks>
	internal static partial class EntrancesTypes
	{
		internal const string Size = "Size", Ground = "Ground", Fires = "Fires";

		/// <summary>The place in <see cref="StructureBuilt.Goals"/> that marks where the way in begins.</summary>
		internal const string WayIn = "the way in";

		private static List<StructureType> all;

		internal static void Add(List<StructureType> list)
		{
			all = list;
			Built();
			Natural();
			UnderTheSky();
			all = null;
		}

		private static StructureType List(string id, string about, Action<Entrance> build)
		{
			EntranceFace face = EntranceFaces.Find(id);
			var type = new StructureType(id, face.Name, about, b =>
			{
				var at = new Entrance(b, face);
				build(at);
				at.Finish();
			});
			float half = 0f, deep = 0f;
			foreach (EntranceGround ground in (EntranceGround[])Enum.GetValues(typeof(EntranceGround)))
			{
				if (!face.Stands(ground)) continue;
				EntranceFrame most = face.Frame(3f, ground);
				half = Math.Max(half, most.Half + most.Bed);
				deep = Math.Max(deep, Math.Max(most.Front, most.Rear + most.Bed));
			}
			type.Size(half * 2f + 4f, deep * 2f + 4f, 45f).Budget(90000, 12).Walked();
			type.Number(Size, 1f, 3f, 1f, "How much bigger than usual: the scale of the dungeon behind it. Stairs keep their people-sized steps.");
			var grounds = new List<string>();
			foreach (EntranceGround ground in new[] { EntranceGround.Hill, EntranceGround.Cliff, EntranceGround.None })
			{
				if (face.Stands(ground)) grounds.Add(ground.ToString());
			}
			type.Choice(Ground, grounds.ToArray(), -1, "What it stands against: a hill, a cliff, or nothing, on flat ground.");
			type.Tick(Fires, true, "Fires burn before it.");
			all.Add(type);
			return type;
		}

		/// <summary>One entrance while it is put together.</summary>
		private sealed class Entrance
		{
			public readonly StructureBuild B;
			public readonly EntranceFace Face;
			public readonly EntranceFrame Frame;
			public readonly float S;
			public readonly EntranceGround Against;

			public Entrance(StructureBuild b, EntranceFace face)
			{
				B = b;
				Face = face;
				S = b.Number(Size);
				Against = (EntranceGround)Enum.Parse(typeof(EntranceGround), b.Choice(Ground));
				Frame = face.Frame(S, Against);
			}

			/// <summary>The space the parts are made in: the middle of the opening where the way in begins, on its floor.</summary>
			public StructureBuild.Space Mouth() => B.At(0f, Frame.Floor, -Frame.Into, 0f, S);

			/// <summary>The space of the threshold, on the ground outside.</summary>
			public StructureBuild.Space Yard() => B.At(0f, 0f, 0f, 0f, S);

			public void Mouth(EntrancesPart part, float x = 0f, float y = 0f, float z = 0f, float yaw = 0f, Vector3? scale = null)
			{
				using (Mouth()) B.Add(part, x, y, z, yaw, Facing.Any, scale);
			}

			public void Yard(Enum part, float x, float y, float z, float yaw = 0f, Vector3? scale = null)
			{
				using (Yard()) B.Add(part, x, y, z, yaw, Facing.Any, scale);
			}

			/// <summary>What it is let into, for what hands built: a turfed bank, a crag, or nothing.</summary>
			public void Bank(bool wide)
			{
				if (Against == EntranceGround.None) return;
				bool rock = Against == EntranceGround.Cliff;
				Mouth(!rock ? Hill(wide) : wide ? EntrancesPart.BankRockWide : EntrancesPart.BankRock);
			}

			/// <summary>A bank with what covers the ground of the land on it. A lawn in a desert would be seen from far away.</summary>
			public EntrancesPart Hill(bool wide)
			{
				return Snowed ? wide ? EntrancesPart.BankSnowWide : EntrancesPart.BankSnow
					: Bare ? wide ? EntrancesPart.BankBareWide : EntrancesPart.BankBare
					: wide ? EntrancesPart.BankEarthWide : EntrancesPart.BankEarth;
			}

			public EntrancesPart Mound => Snowed ? EntrancesPart.BarrowSnow : Bare ? EntrancesPart.BarrowBare : EntrancesPart.BarrowShell;

			private bool Snowed => B.Style.Snow >= 0.5f;

			private bool Bare => B.Is("desert", "steppe", "mountain", "coastal", "volcanic", "blight");

			/// <summary>A crag behind a natural mouth that stands in a cliff.</summary>
			public void Crag()
			{
				if (Against == EntranceGround.Cliff) Mouth(EntrancesPart.Crag, 0f, 0f, -0.5f);
			}

			/// <summary>The floor from where the way in begins out to a line before the threshold.</summary>
			public void Floor(EntrancesPart part, float wide, float until, float from = 0f)
			{
				using (Mouth())
				{
					int rows = Math.Max(1, (int)Math.Round(until - from));
					float each = (until - from) / rows;
					for (int i = 0; i < rows; i++) B.Add(part, new Vector3(0f, 0f, from + (i + 0.5f) * each), i % 2 == 0 ? 0f : 180f, Facing.Any, new Vector3(wide / 4f, 1f, each));
				}
			}

			/// <summary>Steps of a height people can climb, as wide as asked, from the ground up to a line.</summary>
			/// <param name="topZ">Where their top edge lies, metres from the threshold at the usual size.</param>
			public void Steps(float wide, float topZ)
			{
				if (Frame.Floor <= 0.01f) return;
				float width = wide * S;
				int flights = Math.Max(1, (int)Math.Round(width / 2.6f));
				for (int i = 0; i < flights; i++) B.Steps(new Vector3(width * ((i + 0.5f) / flights - 0.5f), 0f, topZ * S + StructureBuild.StairRun(Frame.Floor)), 0f, Frame.Floor, width / flights);
			}

			/// <summary>A pair of the same thing to the left and right of the way.</summary>
			public void Pair(Enum part, float x, float z, float yaw = 0f, float y = 0f, float grow = 1f)
			{
				using (Yard())
				{
					var scale = new Vector3(grow, grow, grow);
					B.Add(part, -x, y, z, yaw, Facing.Any, scale);
					B.Add(part, x, y, z, -yaw, Facing.Any, scale);
				}
			}

			public void Lights(float x, float z)
			{
				if (B.Tick(Fires)) Pair(PieceRole.Brazier, x, z);
			}

			/// <summary>What the land leaves at the foot of a front: snow, sand or moss, by the style.</summary>
			/// <param name="z">Where the front stands, metres before the way in begins.</param>
			public void Weather(float x, float z)
			{
				bool sand = B.Is("desert", "steppe"), snow = B.Is("cold", "ice"), moss = B.Style.Moss > 0.2f || B.Is("jungle", "swamp");
				if (!sand && !snow && !moss) return;
				EntrancesPart part = snow ? EntrancesPart.SnowDrift : sand ? EntrancesPart.SandDrift : EntrancesPart.MossDrift;
				float side = B.Chance(0.5f) ? 1f : -1f;
				Mouth(part, side * x, 0f, z, 0f, new Vector3(1.1f, 1.2f, 1f));
				Mouth(part, -side * (x + 0.25f), 0f, z, 0f, new Vector3(0.8f, 0.8f, 0.8f));
			}

			// ── Down a stair ──

			/// <summary>A pit with a stair down its whole length, its sides, its rim, and the wall with the way in at its foot.</summary>
			public void Pit(bool rock)
			{
				float deep = -Frame.Floor, half = Frame.PitHalf, run = StructureBuild.StairRun(deep), foot = Frame.PitTo;
				int flights = Math.Max(2, (int)Math.Round(half * 2f / 2.6f));
				float wide = half * 2f / flights;
				// No masonry under them: the pit's own sides close them off.
				for (int i = 0; i < flights; i++) B.Steps(new Vector3((i + 0.5f) * wide - half, -deep, -run), 180f, deep, wide, false);
				Floor(rock ? EntrancesPart.BeatenYard : EntrancesPart.PavedYard, EntranceFaces.PitHalf * 2f + (rock ? 0.6f : 0f), (Frame.Into - run) / S);
				B.Lower(-half - 0.3f * S, -Frame.Into - 0.2f, half + 0.3f * S, 0f, deep);
				Mouth(rock ? EntrancesPart.PitGateRock : EntrancesPart.PitGate);
				int metres = Math.Max(1, (int)Math.Round(foot / S));
				float each = foot / metres;
				EntrancesPart side = rock ? EntrancesPart.PitSideRock : EntrancesPart.PitSide, rim = rock ? EntrancesPart.PitRimRock : EntrancesPart.PitRim;
				for (int i = 0; i < metres; i++)
				{
					float z = -(i + 0.5f) * each;
					for (int hand = -1; hand <= 1; hand += 2)
					{
						B.Add(side, new Vector3(hand * half, 0f, z), hand < 0 ? 0f : 180f, Facing.Any, new Vector3(S, deep / 5.6f, each));
						B.Add(rim, new Vector3(hand * half, 0f, z), hand < 0 ? 0f : 180f, Facing.Any, new Vector3(S, S, each));
					}
				}
				// The hole in the ground is as ragged at the head of the stair as along its sides.
				for (int i = 0; i < 2; i++)
				{
					for (int hand = -1; hand <= 1; hand += 2) B.Add(rim, new Vector3(hand * half, 0f, (i + 0.5f) * S), hand < 0 ? 0f : 180f, Facing.Any, new Vector3(S, S, S));
				}
				float across = half + 2.4f * S;
				int back = (int)Math.Round(across * 2f / S);
				for (int i = 0; i < back; i++) B.Add(rim, new Vector3((i + 0.5f) * across * 2f / back - across, 0f, -foot), 270f, Facing.Any, new Vector3(S, S, across * 2f / back));
			}

			/// <summary>A rail round the pit but for the head of its stair.</summary>
			public void Rail()
			{
				float x = Frame.PitHalf + 0.28f * S, foot = Frame.PitTo + 0.28f * S;
				int metres = Math.Max(1, (int)Math.Round(foot / S)), back = Math.Max(1, (int)Math.Round(2f * x / S));
				for (int i = 0; i < metres; i++)
				{
					for (int hand = -1; hand <= 1; hand += 2) B.Add(EntrancesPart.PitRail, new Vector3(hand * x, 0.1f * S, -(i + 0.5f) * foot / metres), 0f, Facing.Any, new Vector3(S, S, foot / metres));
				}
				for (int i = 0; i < back; i++) B.Add(EntrancesPart.PitRail, new Vector3((i + 0.5f) * 2f * x / back - x, 0.1f * S, -foot), 90f, Facing.Any, new Vector3(S, S, 2f * x / back));
			}

			/// <summary>Tells the check where players come from and where they have to get to.</summary>
			public void Finish()
			{
				B.Street(new Vector3(0f, 0f, Frame.Front + 0.6f));
				B.Goal(WayIn, new Vector3(0f, Frame.Floor, -Frame.Into + 0.3f), 0.5f);
				B.Goal("the forecourt", new Vector3(0f, 0f, Frame.Front * 0.75f), 0.6f);
			}
		}
	}
}
