#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The pieces that shape a room: walls across a corner and round one, raised floors, short flights, piers, low walls and
	/// pools. Most of what can go wrong with them goes wrong where they meet others, so they are stood up in small groups as
	/// a dungeon would have them, and looked at.
	/// </summary>
	public static partial class DungeonFit
	{
		private const float QuarterUp = Storey * 0.25f;

		// ── One piece ─────────────────────────────────────────────────

		private static void Room(Bench b)
		{
			DungeonRole role = b.Piece.Role;
			int height;
			if (role <= DungeonRole.RoundWall3High)
			{
				height = ((int)role - (int)DungeonRole.CutWall) % 4;
				bool crown = height == 0 || height == 3;
				int cells = role < DungeonRole.RoundWall2 ? 0 : role < DungeonRole.RoundWall3 ? 2 : 3;
				// Behind the ceiling it goes on a little, and behind the floor.
				float top = crown ? Storey : Storey + 0.05f, r = cells * DungeonPlan.CellSize, low = cells == 0 ? -Half : 0f, high = cells == 0 ? Half : r;
				float out_ = b.Form == SpaceForm.Built ? 0f : 0.1f;
				Size(b, V(low, -0.3f, low), V(high + out_, top, high + out_), false, false, false);
				// Rock leans into the room as it likes.
				float shy = b.Form == SpaceForm.Built ? 0.06f : 0.7f;
				if (b.Seen.Low.x > low + shy || b.Seen.Low.z > low + shy || b.Seen.High.x < high - DungeonMesher.HalfWall - shy || b.Seen.High.z < high - DungeonMesher.HalfWall - shy)
				{
					b.Say("short", "it does not reach both the walls it has to meet. Check its size and where its pivot is.");
				}
				if (b.Seen.High.y < (crown ? Under : Storey) - 0.02f)
				{
					b.Say("high", $"it ends {M(b.Seen.High.y)} up and has to reach {M(crown ? Under : Storey)}.");
				}
				Bowed(b, cells, crown ? Under : Storey);
				return;
			}
			switch (role)
			{
				case DungeonRole.Riser1:
				case DungeonRole.Riser2:
				case DungeonRole.Riser3:
					float drop = ((int)role - (int)DungeonRole.Riser1 + 1) * QuarterUp;
					Size(b, V(-Half, -drop - 0.3f, -0.26f), V(Half, 0.01f, 0.45f), true, false, false);
					Closed(b, Vector3.back, 1.5f, -Half, Half, -drop, -BuiltFloors.Joint, "the front of the raised floor");
					break;
				case DungeonRole.Step1:
				case DungeonRole.Step2:
					ShortFlight(b, role == DungeonRole.Step1 ? QuarterUp : QuarterUp * 2f);
					break;
				case DungeonRole.StepFlankLeft1:
				case DungeonRole.StepFlankRight1:
				case DungeonRole.StepFlankLeft2:
				case DungeonRole.StepFlankRight2:
					float side = role == DungeonRole.StepFlankLeft1 || role == DungeonRole.StepFlankLeft2 ? -1f : 1f, rise = role <= DungeonRole.StepFlankRight1 ? QuarterUp : QuarterUp * 2f;
					Size(b, V(side < 0f ? -Half - 0.4f : Half - 0.5f, -0.3f, -0.3f), V(side < 0f ? -Half + 0.5f : Half + 0.4f, rise + 0.6f, DungeonPlan.CellSize + 0.01f), false, false, false);
					for (float z = 0.3f; z < DungeonPlan.CellSize; z += 0.23f)
					{
						for (float y = 0.03f; y < z / DungeonPlan.CellSize * rise - 0.03f; y += 0.1f)
						{
							if (!b.Seen.Look(V(side * 5f, y, z), Vector3.left * side).Any)
							{
								b.Say("flank", $"it has a gap {M(z)} along, {M(y)} up: one looks under the steps.");
							}
						}
					}
					break;
				case DungeonRole.Pier:
				case DungeonRole.PierLow:
				case DungeonRole.PierMid:
				case DungeonRole.PierHigh:
				case DungeonRole.PierShort:
					height = (int)role - (int)DungeonRole.Pier;
					float tall = role == DungeonRole.PierShort ? QuarterUp : height == 0 || height == 3 ? Under : Storey;
					// Rock is round, and slim about its middle.
					float stout = b.Form == SpaceForm.Built ? 0.6f : 0.33f;
					Size(b, V(-1.1f, -0.3f, -1.1f), V(1.1f, tall + 0.05f, 1.1f), false, false, false);
					Bodied(b, V(-stout, 0.05f, -stout), V(stout, tall - (role == DungeonRole.PierShort ? 0.35f : 0.05f), stout), "the pier");
					break;
				case DungeonRole.Window:
					Size(b, V(-Half, -0.3f, -0.6f), V(Half, Storey + 0.05f, 0.6f), true, false, false);
					Barrier(b);
					break;
				case DungeonRole.LowWall:
					Size(b, V(-Half, -0.3f, -0.5f), V(Half, 1.7f, 0.5f), true, false, false);
					Bodied(b, V(-Half + 0.05f, 0.05f, -0.05f), V(Half - 0.05f, 0.55f, 0.05f), "the low wall");
					for (int i = 0; i <= 20; i++)
					{
						// Nobody steps over it, not even where a part of it has fallen.
						float x = Mathf.Lerp(-Half + 0.01f, Half - 0.01f, i / 20f);
						if (!b.Solid.Look(V(x, 0.3f, -2f), Vector3.forward).Any || !b.Solid.Look(V(x, 0.55f, -2f), Vector3.forward).Any)
						{
							b.Say("solid", $"it does not hold anybody back {M(x)} from its middle: its collider has to reach from the floor to {M(0.6f)} at least.");
						}
					}
					break;
				case DungeonRole.LowWallPost:
					Size(b, V(-0.6f, -0.3f, -0.6f), V(0.6f, 1.4f, 0.6f), false, false, false);
					Bodied(b, V(-0.2f, 0.05f, -0.2f), V(0.2f, 0.9f, 0.2f), "the post");
					break;
				case DungeonRole.Pool:
					Size(b, V(-Half, -0.5f, -Half), V(Half, 0f, Half), true, false, true);
					foreach (Vector2 p in Grid(0f))
					{
						KitRays.Hit seen = b.Seen.Look(V(p.x, 2f, p.y), Vector3.down), solid = b.Solid.Look(V(p.x, 2f, p.y), Vector3.down);
						if (!seen.Any || seen.Distance < 2.03f || seen.Distance > 2.12f)
						{
							b.Say("water", $"its water has to lie between 0.03 m and 0.12 m under the floor, at {M(p.x)}, {M(p.y)} as well.");
						}
						if (!solid.Any || Mathf.Abs(solid.Distance - 2f - RoomParts.Deep) > 0.03f)
						{
							b.Say("bed", $"one stands {M(RoomParts.Deep)} deep in every pool: it needs a collider there, at {M(p.x)}, {M(p.y)} as well.");
						}
					}
					break;
				case DungeonRole.PoolRim:
					Size(b, V(-Half, -0.45f, -1.3f), V(Half, 0.05f, 0.05f), true, false, false);
					for (float x = -Half + 0.004f; x < Half; x += 0.24f)
					{
						float last = 0f;
						for (float z = 0.01f; z < 1.2f; z += 0.04f)
						{
							KitRays.Hit seen = b.Seen.Look(V(x, 2f, -z), Vector3.down), solid = b.Solid.Look(V(x, 2f, -z), Vector3.down);
							if (z < RoomParts.Rimmed - 0.2f && (!seen.Any || seen.Distance > 2.04f))
							{
								b.Say("rim", $"the walls and posts beside the water stand on it: it has to be level for {M(RoomParts.Rimmed - 0.2f)}, and is not at {M(x)}, {M(z)}.");
							}
							float on = solid.Any ? 2f - solid.Distance : -RoomParts.Deep;
							if (Mathf.Abs(on - last) > Sill)
							{
								b.Say("step", $"one has to climb {M(Mathf.Abs(on - last))} at once out of the water at {M(x)}, {M(z)}.");
							}
							last = on;
						}
					}
					break;
			}
		}

		/// <summary>Closed from edge to edge as seen from the room, with something solid close behind what is seen.</summary>
		private static void Bowed(Bench b, int cells, float top)
		{
			for (int i = 0; i <= 48; i++)
			{
				float t = i / 48f, r = cells * DungeonPlan.CellSize;
				Vector3 way, on;
				if (cells == 0)
				{
					way = new Vector3(0.70710678f, 0f, 0.70710678f);
					on = Vector3.Lerp(V(-Half + 0.62f, 0f, Half - 0.62f), V(Half - 0.62f, 0f, -Half + 0.62f), t);
				}
				else
				{
					float a = Mathf.Lerp(0.002f, Mathf.PI * 0.5f - 0.002f, t);
					way = V(Mathf.Sin(a), 0f, Mathf.Cos(a));
					on = way * r;
				}
				for (float y = 0.03f; y < top; y += 0.2f)
				{
					Vector3 from = on - way * 2.4f + Vector3.up * Mathf.Min(y, top - 0.03f);
					KitRays.Hit seen = b.Seen.Look(from, way, 3.2f), solid = b.Solid.Look(from, way, 3.2f);
					string at = $"{Mathf.RoundToInt(t * 100f)} % along, {M(from.y)} up";
					if (!seen.Any)
					{
						b.Say("wall", $"it has a gap {at}: one looks through the wall.");
						continue;
					}
					if (from.y > top - 0.3f)
					{
						continue;
					}
					if (!solid.Any)
					{
						b.Say("solid", $"nothing stops a body {at}: it needs a collider there.");
					}
					else if (seen.Distance - solid.Distance > 0.35f && from.y < 2.2f)
					{
						b.Say("bodily", $"its collider stands {M(seen.Distance - solid.Distance)} in front of what is seen {at}: a body would stop at nothing.");
					}
				}
			}
		}

		/// <summary>Closed all round, seen and solid, wherever one stands: every look into its heart meets it from outside.</summary>
		private static void Bodied(Bench b, Vector3 low, Vector3 high, string what)
		{
			for (int i = 0; i < 360; i++)
			{
				float a = i * 2.39996323f, y = Mathf.Lerp(low.y, high.y, i % 19 / 18f);
				Vector3 to = V(Mathf.Lerp(low.x, high.x, i * 5 % 17 / 16f), y, Mathf.Lerp(low.z, high.z, i * 3 % 13 / 12f));
				// Never from under the floor it stands on, nor from over the ceiling or the next one it carries.
				Vector3 from = V(to.x + Mathf.Cos(a) * 4f, Mathf.Clamp(to.y - 1f + 3.6f * (i * 7 % 23 / 22f), 0.02f, high.y > Under - 0.2f && (high.y < Under || b.Form != SpaceForm.Built) ? high.y : 99f), to.z + Mathf.Sin(a) * 4f), way = (to - from).normalized;
				if (from.x > low.x - 0.5f && from.x < high.x + 0.5f && from.z > low.z - 0.5f && from.z < high.z + 0.5f)
				{
					// What is long and thin: that would be from inside it.
					continue;
				}
				if (Bad(b.Seen.Look(from, way, 200f, true)) && Sure(b.Seen, from, way))
				{
					b.Say("body", $"{what} is open where one looks at {M(to.x)}, {M(to.y)}, {M(to.z)} from {M(from.x)}, {M(from.y)}, {M(from.z)}.");
				}
				if (Bad(b.Solid.Look(from, way, 200f, true)) && Sure(b.Solid, from, way))
				{
					b.Say("solid", $"nothing stops a body at {M(to.x)}, {M(to.y)}, {M(to.z)} in {what}: it needs a collider there.");
				}
			}
		}

		/// <summary>A barred opening: shut to every body, shut to the eye round the opening light and sight reckon with, and open enough within it to be one.</summary>
		private static void Barrier(Bench b)
		{
			for (int s = -1; s <= 1; s += 2)
			{
				int open = 0, looks = 0;
				for (float x = -Half + 0.01f; x < Half; x += 0.049f)
				{
					for (float y = 0.03f; y < Storey - 0.05f; y += 0.097f)
					{
						bool within = Mathf.Abs(x) < DungeonMesher.WindowHalfWidth && y > DungeonMesher.WindowLow && y < DungeonMesher.WindowTop;
						KitRays.Hit seen = b.Seen.Look(V(x, y, s * 3f), V(0f, 0f, -s), 6f), solid = b.Solid.Look(V(x, y, s * 3f), V(0f, 0f, -s), 6f);
						if (!solid.Any || Mathf.Abs(solid.Distance - 3f + DungeonMesher.HalfWall) > 0.16f)
						{
							b.Say("solid", $"nothing may come through it: it needs a collider at {M(x)}, {M(y)} as well, the opening included.");
						}
						if (!within && !seen.Any)
						{
							b.Say("wall", $"one looks through it at {M(x)}, {M(y)}, beside the opening it is reckoned to have.");
						}
						looks += within ? 1 : 0;
						open += within && !seen.Any ? 1 : 0;
					}
				}
				if (open * 10 < looks * 4)
				{
					b.Say("opening", $"only {open * 100 / looks} % of its opening is open: light and sight go through all of it.");
				}
			}
		}

		private static void ShortFlight(Bench b, float top)
		{
			Size(b, V(-Half, -0.3f, -0.25f), V(Half, top + 0.05f, DungeonPlan.CellSize), true, false, false);
			for (int i = 0; i <= 10; i++)
			{
				float x = Mathf.Lerp(-Half + 0.004f, Half - 0.004f, i / 10f), last = 0f;
				for (float z = -0.25f; z < DungeonPlan.CellSize; z += 0.05f)
				{
					KitRays.Hit seen = b.Seen.Look(V(x, top + 3f, z), Vector3.down), solid = b.Solid.Look(V(x, top + 3f, z), Vector3.down);
					string at = $"{M(z)} along, {M(x)} from its middle";
					float walked = solid.Any ? top + 3f - solid.Distance : 0f;
					if (z > 0.01f)
					{
						if (!seen.Any)
						{
							b.Say("flight", $"it has a gap {at}.");
							continue;
						}
						float y = top + 3f - seen.Distance, slope = z / DungeonPlan.CellSize * top;
						if (Mathf.Abs(y - slope) > 0.3f)
						{
							b.Say("slope", $"it is {M(y)} high {at}, and a flight is {M(slope)} high there.");
						}
						if (!solid.Any || Mathf.Abs(walked - y) > 0.27f)
						{
							b.Say("walk", solid.Any ? $"one walks at {M(walked)} {at} while the step is seen at {M(y)}." : $"nothing solid is under one's feet {at}.");
						}
					}
					if (walked - last > Sill)
					{
						b.Say("step", $"one has to climb {M(walked - last)} at once {at}: make its collider a slope, or steps of {M(Sill)} at most.");
					}
					last = walked;
				}
				if (Mathf.Abs(last - top) > 0.03f)
				{
					b.Say("top", $"it ends {M(last)} up and has to end at {M(top)}.");
				}
			}
		}

		// ── Groups ────────────────────────────────────────────────────

		/// <summary>A few pieces as they stand together.</summary>
		private sealed class Group
		{
			private readonly string name;
			private readonly KitRays seen = new KitRays(), solid = new KitRays();
			private readonly List<KitPiece> pieces = new List<KitPiece>();
			private readonly KitPieces kit;
			private readonly bool far;
			private readonly List<string> problems;
			private readonly HashSet<string> said;

			public Group(string name, KitPieces kit, bool far, List<string> problems, HashSet<string> said)
			{
				this.name = name;
				this.kit = kit;
				this.far = far;
				this.problems = problems;
				this.said = said;
			}

			/// <summary>Puts up a piece of a role, turned by quarters; which of its variants goes round with the pick.</summary>
			public void Put(DungeonRole role, int pick, Vector3 at, int quarters)
			{
				IReadOnlyList<KitPiece> all = kit.Of(role);
				if (all.Count == 0)
				{
					return;
				}
				KitPiece piece = all[pick % all.Count];
				piece = far ? piece.Far : piece;
				Stand(seen, solid, new ModularPiece((int)role, 0, at, quarters * 90f, 0), piece, pieces.Count);
				pieces.Add(piece);
			}

			/// <summary>Looks from a pair of eyes at a place, and sends a body there, and says so when either comes through.</summary>
			/// <param name="over">For looks that may pass over everything: only the backs of things are wrong then.</param>
			public void Look(Vector3 eye, Vector3 to, bool over = false)
			{
				Vector3 way = (to - eye).normalized;
				for (int k = 0; k < (over ? 1 : 2); k++)
				{
					KitRays rays = k == 0 ? seen : solid;
					KitRays.Hit hit = rays.Look(eye, way, 200f, true);
					if (over && !hit.Any || !Bad(hit) || !Sure(rays, eye, way))
					{
						continue;
					}
					string what = $"{(k == 0 ? "one looks" : "a body gets")} {(hit.Any ? $"behind '{pieces[hit.Tag].Name}'" : "out into nothing")}";
					if (said.Add(name + what))
					{
						Vector3 at = hit.Any ? eye + way * hit.Distance : to;
						problems.Add($"{kit.Name}{(far ? ", seen from afar" : string.Empty)}, {name}: {what} near {At(at)}, from {At(eye)}, with {string.Join(", ", Names())}.");
					}
				}
			}

			private static string At(Vector3 p) => $"({M(p.x)}, {M(p.y)}, {M(p.z)})";

			private IEnumerable<string> Names()
			{
				var named = new HashSet<string>();
				foreach (KitPiece piece in pieces)
				{
					if (piece.Role != DungeonRole.Ceiling && named.Add(piece.Name))
					{
						yield return piece.Name;
					}
				}
			}
		}

		private static readonly DungeonRole[][] Stacks =
		{
			new[] { DungeonRole.Wall }, new[] { DungeonRole.WallLow, DungeonRole.WallHigh }, new[] { DungeonRole.WallLow, DungeonRole.WallMid, DungeonRole.WallHigh },
		};

		/// <summary>
		/// What is wrong where a kit's room pieces meet each other and its walls, posts and floors: every one of their variants
		/// with every wall and post the kit has, in one, two and three storeys.
		/// </summary>
		/// <param name="fine">How closely to look: 1 for a check people wait for, 2 and more for the tests.</param>
		public static List<string> Joints(KitPieces kit, bool far = false, int fine = 1)
		{
			var problems = new List<string>();
			var said = new HashSet<string>();
			Group New(string name) => new Group(name, kit, far, problems, said);
			Bows(kit, New, fine);
			Fronts(kit, New, fine);
			Flights(kit, New, fine);
			Barred(kit, New, fine);
			Fences(kit, New, fine);
			Pools(kit, New, fine);
			return problems;
		}

		private static bool Has(KitPieces kit, DungeonRole role) => kit.Of(role).Count > 0;

		private static int Most(KitPieces kit, params DungeonRole[] roles)
		{
			int most = 1;
			foreach (DungeonRole role in roles)
			{
				most = Mathf.Max(most, kit.Of(role).Count);
			}
			return most;
		}

		/// <summary>Slanting and round walls between straight ones.</summary>
		private static void Bows(KitPieces kit, Func<string, Group> make, int fine)
		{
			if (kit.Form == SpaceForm.Open)
			{
				// Open country has none of its own, and none is ever built there.
				return;
			}
			const float C = DungeonPlan.CellSize;
			for (int cells = 0; cells <= 3; cells += cells == 0 ? 2 : 1)
			{
				DungeonRole first = cells == 0 ? DungeonRole.CutWall : cells == 2 ? DungeonRole.RoundWall2 : DungeonRole.RoundWall3;
				if (!Has(kit, first))
				{
					continue;
				}
				int most = Most(kit, first, DungeonRole.Wall, DungeonRole.Post, DungeonRole.Ceiling), n = Mathf.Max(1, cells);
				// About the middle of the circle, or the inner corner of the one cell.
				float r = n * C, o = r - C;
				Vector3 own = cells == 0 ? V(Half, 0f, Half) : Vector3.zero;
				Vector3[] eyes = cells == 0
					? new[] { V(0.7f, 1.7f, 0.7f), V(-2.1f, 1.6f, 3.2f), V(3.2f, 0.4f, -2.1f), V(-1.8f, 3.2f, -1.5f) }
					: new[] { V(0.7f * r - 2f, 1.7f, 0.7f * r - 2f), V(-1.6f, 1.6f, r - 1.7f), V(r - 1.7f, 0.4f, -1.6f), V(1.2f, 3.2f, 0.8f) };
				foreach (DungeonRole[] stack in Stacks)
				{
					float top = (stack.Length - 1) * Storey + Under;
					for (int pick = 0; pick < most; pick++)
					{
						Group g = make($"{(cells == 0 ? "a slanting wall" : $"a round wall {cells} cells in radius")}, {stack.Length} high, between walls and posts");
						for (int y = 0; y < stack.Length; y++)
						{
							int h = stack[y] - DungeonRole.Wall, k = pick + y * 2;
							Vector3 up = Vector3.up * (y * Storey);
							g.Put(first + h, k, own + up, 0);
							// Two walls on to either side of it, with the posts their own cells have. Rock runs on without.
							for (int i = 0; i < 2; i++)
							{
								g.Put(DungeonRole.Wall + h, k + i, V(-Half - i * C, 0f, r) + up, 0);
								g.Put(DungeonRole.Wall + h, k + i + 1, V(r, 0f, -Half - i * C) + up, 1);
								if (kit.Form == SpaceForm.Built)
								{
									g.Put(DungeonRole.Post + h, k + i, V(-i * C, 0f, r) + up, 0);
									g.Put(DungeonRole.Post + h, k + i + 1, V(r, 0f, -i * C) + up, 0);
									g.Put(DungeonRole.Post + h, k + i, V(-C, 0f, r) + up, 3);
									g.Put(DungeonRole.Post + h, k + i + 1, V(r, 0f, -C) + up, 1);
								}
							}
						}
						for (int x = -1; x < n; x++)
						{
							for (int z = -1; z < n; z++)
							{
								Vector3 middle = V(x * C + Half, 0f, z * C + Half);
								g.Put(DungeonRole.Floor, pick + x + z + 2, middle, 0);
								g.Put(DungeonRole.Ceiling, pick + x * 2 + z + 3, middle + Vector3.up * ((stack.Length - 1) * Storey), 0);
							}
						}
						int along = (cells == 0 ? 26 : 40) * fine, over = Mathf.CeilToInt((top + 0.5f) / 0.23f) * fine;
						for (int i = 0; i <= along; i++)
						{
							// The band runs on a little into the walls beside it.
							float t = i / (float)along * 1.24f - 0.12f, a = t * Mathf.PI * 0.5f, past = cells == 0 ? 7f : 15f;
							Vector3 on = t < 0f ? V(t * past, 0f, r - 0.05f) : t > 1f ? V(r - 0.05f, 0f, (1f - t) * past) : cells == 0 ? V(t * r, 0f, (1f - t) * r) : V(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
							for (int j = 0; j <= over; j++)
							{
								Vector3 at = on + Vector3.up * Mathf.Lerp(-0.2f, top + 0.2f, j / (float)over);
								g.Look(eyes[(i + j) % eyes.Length], at);
								if (fine > 1)
								{
									g.Look(eyes[(i + j + 2) % eyes.Length], at);
								}
							}
						}
					}
				}
			}
		}

		/// <summary>Looks at an upright band from one place on the ground to another.</summary>
		private static void Sweep(Group g, int fine, Vector3 a, Vector3 b, float low, float high, params Vector3[] eyes)
		{
			int along = 30 * fine, over = Mathf.CeilToInt((high - low) / 0.11f) * fine;
			if (over <= 0)
			{
				return;
			}
			for (int i = 0; i <= along; i++)
			{
				for (int j = 0; j <= over; j++)
				{
					Vector3 at = Vector3.Lerp(a, b, i / (float)along);
					at.y = Mathf.Lerp(low, high, j / (float)over);
					foreach (Vector3 eye in eyes)
					{
						g.Look(eye, at);
					}
				}
			}
		}

		/// <summary>The fronts of raised floors side by side, and round a corner outward and inward.</summary>
		private static void Fronts(KitPieces kit, Func<string, Group> make, int fine)
		{
			const float C = DungeonPlan.CellSize;
			for (int n = 1; n <= 3; n++)
			{
				DungeonRole riser = DungeonRole.Riser1 + (n - 1);
				if (!Has(kit, riser))
				{
					continue;
				}
				float up = n * QuarterUp;
				Vector3 lift = Vector3.up * up;
				int most = Most(kit, riser, DungeonRole.Floor);
				for (int pick = 0; pick < most; pick++)
				{
					for (int shape = 0; shape < 3; shape++)
					{
						Group g = make($"raised floors {n} up, {(shape == 0 ? "in a row" : shape == 1 ? "round a corner outward" : "round a corner inward")}");
						for (int k = 0; k < 4; k++)
						{
							int x = k & 1, z = k >> 1;
							bool raised = shape == 0 ? z == 0 : shape == 1 ? x == 0 && z == 0 : x == 0 || z == 0;
							g.Put(DungeonRole.Floor, pick + x + z, V((x - 0.5f) * C, raised ? up : 0f, (z - 0.5f) * C), 0);
						}
						if (shape != 1)
						{
							g.Put(riser, pick + 1, V(Half, 0f, 0f) + lift, 0);
						}
						if (shape != 2)
						{
							g.Put(riser, pick, V(-Half, 0f, 0f) + lift, 0);
						}
						if (shape != 0)
						{
							g.Put(riser, pick + shape, V(0f, 0f, shape == 1 ? -Half : Half) + lift, 1);
						}
						// Up to the edge from every side; over the edge only from above, where the raised floor lies behind it.
						Vector3 over = V(1.2f, up + 1.7f, 2.2f);
						Vector3[] eyes = { V(3.1f, 1.7f, 3.4f), V(2f, 0.3f, 1.3f), over };
						void Edge(Vector3 a, Vector3 b, params Vector3[] from)
						{
							Sweep(g, fine, a, b, -0.03f, up - 0.03f, from);
							Sweep(g, fine, a, b, up - 0.03f, up + 0.02f, over);
						}
						if (shape == 1)
						{
							Edge(V(-1.2f, 0f, -0.01f), V(-0.01f, 0f, -0.01f), V(-2f, 1.7f, 3f), V(1f, 0.3f, 2f));
							Edge(V(-0.01f, 0f, -0.01f), V(-0.01f, 0f, -1.2f), V(3f, 1.7f, -2f), V(2f, 0.3f, 1f));
							continue;
						}
						Edge(V(shape == 0 ? -1.2f : 0.02f, 0f, 0f), V(1.6f, 0f, 0f), eyes);
						if (shape == 2)
						{
							Edge(V(0f, 0f, 0.02f), V(0f, 0f, 1.6f), eyes);
						}
					}
				}
			}
		}

		/// <summary>Short flights with the floors at both their ends, their sides, and the front of the floor they lead to; from the ground, and from a floor already raised.</summary>
		private static void Flights(KitPieces kit, Func<string, Group> make, int fine)
		{
			const float C = DungeonPlan.CellSize;
			for (int n = 1; n <= 2; n++)
			{
				DungeonRole step = DungeonRole.Step1 + (n - 1);
				if (!Has(kit, step))
				{
					continue;
				}
				int most = Most(kit, step, DungeonRole.Floor);
				for (int pick = 0; pick < most * 2; pick++)
				{
					int from = pick % 2;
					Group g = make($"a short flight {n} up{(from == 0 ? string.Empty : " from a raised floor")}");
					float at = from * QuarterUp, top = at + n * QuarterUp;
					g.Put(step, pick / 2, V(0f, at, 0f), 0);
					for (int s = 0; s < 2; s++)
					{
						int turned = s == 0 ? 3 : 1;
						float x = s == 0 ? -Half : Half;
						g.Put(DungeonRole.StepFlankLeft1 + (n - 1) * 2 + s, pick, V(0f, at, 0f), 0);
						g.Put(DungeonRole.Riser1 + (n + from - 1), pick, V(x, top, C + Half), turned);
						for (int z = -1; z < 2; z++)
						{
							g.Put(DungeonRole.Floor, pick + z + 1, V(x * 2f, 0f, z * C + Half), 0);
						}
						if (from == 1)
						{
							g.Put(DungeonRole.Riser1, pick, V(x, at, Half), turned);
							g.Put(DungeonRole.Riser1, pick, V(x, at, -Half), turned);
						}
					}
					g.Put(DungeonRole.Floor, pick, V(0f, at, -Half), 0);
					g.Put(DungeonRole.Floor, pick + 1, V(0f, top, C + Half), 0);
					Vector3 below = V(-0.6f, at + 1.7f, -2f), above = V(0.7f, top + 1.7f, C + 2f);
					Sweep(g, fine, V(-Half + 0.01f, 0f, 0f), V(Half - 0.01f, 0f, 0f), at - 0.02f, at + 0.2f, below);
					Sweep(g, fine, V(-Half + 0.01f, 0f, C), V(Half - 0.01f, 0f, C), top - 0.1f, top - 0.02f, below, above);
					// Down over the head of it and across its sides, as one stands on the floor it leads to and on the steps.
					Vector3 behind = V(0.7f, top + 0.5f, C + 2f);
					for (float x = -Half + 0.05f; x < Half; x += 0.17f / fine)
					{
						for (float z = C - 0.6f; z < C; z += 0.05f / fine)
						{
							g.Look(behind, V(x, top, z), true);
							g.Look(above, V(x, top - 0.02f, z), true);
						}
					}
					for (int s = -1; s <= 1; s += 2)
					{
						for (float z = 0.1f; z < C; z += 0.2f / fine)
						{
							float tread = at + z / C * (top - at);
							for (float y = -0.05f; y < 0.35f; y += 0.06f / fine)
							{
								g.Look(V(-s * 1.4f, tread + 1.6f, z), V(s * (Half + 0.05f), tread + y, z), true);
								g.Look(above, V(s * (Half + 0.05f), tread + y, z), true);
							}
						}
					}
					for (int s = -1; s <= 1; s += 2)
					{
						Sweep(g, fine, V(s * (Half - 0.02f), 0f, -0.3f), V(s * (Half - 0.02f), 0f, 0.4f), -0.03f, at - 0.03f, V(s * 5.6f, 1.7f, 1.5f), V(s * 4.4f, 0.4f, 4.5f));
						Sweep(g, fine, V(s * (Half - 0.02f), 0f, 0.4f), V(s * (Half - 0.02f), 0f, C - 0.4f), -0.03f, at + 0.04f, V(s * 5.6f, 1.7f, 1.5f), V(s * 4.4f, 0.4f, 4.5f));
						Sweep(g, fine, V(s * (Half - 0.02f), 0f, C - 0.4f), V(s * (Half - 0.02f), 0f, C + 1f), -0.03f, top - 0.12f, V(s * 5.6f, 1.7f, 1.5f), V(s * 4.4f, 0.4f, 4.5f));
					}
				}
			}
		}

		/// <summary>Two barred openings side by side between walls, with posts at every joint of both rooms, under a ceiling and under a wall that goes on.</summary>
		private static void Barred(KitPieces kit, Func<string, Group> make, int fine)
		{
			if (!Has(kit, DungeonRole.Window))
			{
				return;
			}
			const float C = DungeonPlan.CellSize;
			for (int pick = 0; pick < Most(kit, DungeonRole.Window, DungeonRole.Wall, DungeonRole.Post, DungeonRole.Ceiling); pick++)
			{
				for (int high = 0; high < 2; high++)
				{
					Group g = make($"barred openings between walls, {(high == 0 ? "under a ceiling" : "with a wall over them")}");
					for (int x = -1; x < 3; x++)
					{
						for (int s = 0; s < 2; s++)
						{
							int turned = s == 0 ? 0 : 2;
							Vector3 at = V(x * C, 0f, 0f), middle = V(x * C, 0f, s == 0 ? -Half : Half);
							DungeonRole wall = high == 0 ? DungeonRole.Wall : DungeonRole.WallLow, post = high == 0 ? DungeonRole.Post : DungeonRole.PostLow;
							if (x == 0 || x == 1)
							{
								if (s == 0)
								{
									g.Put(DungeonRole.Window, pick + x, at, 0);
								}
							}
							else
							{
								g.Put(wall, pick + x + 1, at, turned);
							}
							// Each room's own quarters of the posts at both ends of its side.
							Vector3 a = at + V(Half, 0f, 0f), b = at - V(Half, 0f, 0f);
							g.Put(post, pick, a, s == 0 ? 0 : 1);
							g.Put(post, pick, b, s == 0 ? 3 : 2);
							g.Put(DungeonRole.Floor, pick + x + s + 1, middle, 0);
							if (high == 1)
							{
								g.Put(DungeonRole.WallHigh, pick + x + 1, at + Vector3.up * Storey, turned);
								g.Put(DungeonRole.PostHigh, pick, a + Vector3.up * Storey, s == 0 ? 0 : 1);
								g.Put(DungeonRole.PostHigh, pick, b + Vector3.up * Storey, s == 0 ? 3 : 2);
							}
							g.Put(DungeonRole.Ceiling, pick + x + 2 + s, middle + Vector3.up * (high * Storey), 0);
						}
					}
					float top = high * Storey + Under;
					for (int s = -1; s <= 1; s += 2)
					{
						Vector3[] eyes = { V(-3f, 1.7f, s * 4f), V(5.5f, 1.6f, s * 3.6f), V(1.8f, 0.4f, s * 2f), V(3f, 3.4f, s * 4.4f) };
						int along = 90 * fine, over = Mathf.CeilToInt(top / 0.13f) * fine;
						for (int i = 0; i <= along; i++)
						{
							for (int j = 0; j <= over; j++)
							{
								Vector3 at = V(Mathf.Lerp(-6.5f, 11.5f, i / (float)along), Mathf.Lerp(-0.1f, top + 0.15f, j / (float)over), 0f);
								float x = Mathf.Abs(at.x - (at.x < Half ? 0f : C));
								// Through the opening itself one is meant to look.
								if (x < Half && at.y > DungeonMesher.WindowLow - 0.6f && at.y < DungeonMesher.WindowTop + 0.6f && x < DungeonMesher.WindowHalfWidth + 0.35f)
								{
									continue;
								}
								g.Look(eyes[(i + j) % eyes.Length], at);
							}
						}
					}
				}
			}
		}

		private static void Fences(KitPieces kit, Func<string, Group> make, int fine)
		{
			if (!Has(kit, DungeonRole.LowWall))
			{
				return;
			}
			const float C = DungeonPlan.CellSize;
			for (int pick = 0; pick < Most(kit, DungeonRole.LowWall, DungeonRole.Floor); pick++)
			{
				Group g = make("low walls in a row and round a corner");
				for (int x = -1; x < 2; x++)
				{
					for (int z = 0; z < 2; z++)
					{
						g.Put(DungeonRole.Floor, pick + x + z + 1, V(x * C, 0f, (z - 0.5f) * C), 0);
					}
				}
				g.Put(DungeonRole.LowWall, pick, Vector3.zero, 0);
				g.Put(DungeonRole.LowWall, pick, V(-C, 0f, 0f), 2);
				g.Put(DungeonRole.LowWall, pick, V(Half, 0f, Half), 1);
				if (Has(kit, DungeonRole.LowWallPost))
				{
					g.Put(DungeonRole.LowWallPost, pick, V(Half, 0f, 0f), 0);
					g.Put(DungeonRole.LowWallPost, pick, V(-Half - C, 0f, 0f), 0);
				}
				Vector3[] eyes = { V(4f, 1.7f, 4f), V(4.4f, 1.6f, -2f), V(-2f, 1.7f, -3f), V(0.5f, 0.6f, 2.5f), V(4f, 0.4f, 0.1f) };
				Sweep(g, fine, V(-Half - 0.6f, 0f, 0f), V(Half - 0.02f, 0f, 0f), 0f, 0.55f, eyes);
				Sweep(g, fine, V(Half, 0f, 0.02f), V(Half, 0f, 3f), 0f, 0.55f, eyes);
			}
		}

		/// <summary>A pool with corners inward and one outward, a wall along one side of it, and floors round the rest.</summary>
		private static void Pools(KitPieces kit, Func<string, Group> make, int fine)
		{
			if (!Has(kit, DungeonRole.Pool) || !Has(kit, DungeonRole.PoolRim))
			{
				return;
			}
			const float C = DungeonPlan.CellSize;
			bool built = kit.Form == SpaceForm.Built, walled = kit.Form != SpaceForm.Open;
			bool Wet(int x, int z) => x >= 0 && z >= 0 && x < 2 && z < 2 && !(x == 1 && z == 0);
			for (int pick = 0; pick < (walled ? Most(kit, DungeonRole.Floor, DungeonRole.Wall, DungeonRole.Post) : Most(kit, DungeonRole.Floor)); pick++)
			{
				Group g = make("a pool with its rim, a wall behind it and floors round it");
				for (int x = -1; x < 3; x++)
				{
					for (int z = -1; z < 2; z++)
					{
						Vector3 middle = V(x * C, 0f, z * C);
						g.Put(Wet(x, z) ? DungeonRole.Pool : DungeonRole.Floor, pick + x + z + 2, middle, 0);
						if (z == 1 && walled)
						{
							g.Put(DungeonRole.Wall, pick + x + 1, middle + V(0f, 0f, Half), 0);
						}
						if (z == 1 && built)
						{
							g.Put(DungeonRole.Post, pick + x + 1, middle + V(Half, 0f, Half), 0);
							g.Put(DungeonRole.Post, pick + x + 1, middle + V(-Half, 0f, Half), 3);
						}
						for (int side = 0; side < 4 && Wet(x, z); side++)
						{
							Vector3 outward = DungeonJoin.Turn(Vector3.forward, side);
							if (!Wet(x + Mathf.RoundToInt(outward.x), z + Mathf.RoundToInt(outward.z)))
							{
								g.Put(DungeonRole.PoolRim, pick, middle + outward * Half, side);
							}
						}
					}
				}
				Vector3[] eyes = { V(-3f, 1.7f, -2f), V(3.6f, 1.7f, 0.4f), V(6.5f, 1.4f, 4f), V(0.3f, 1.2f, 0.4f) };
				int count = 60 * fine;
				for (int i = 0; i <= count; i++)
				{
					for (int j = 0; j <= count; j++)
					{
						Vector3 at = V(Mathf.Lerp(-3.4f, 8.4f, i / (float)count), 0f, Mathf.Lerp(-3.4f, 7.45f, j / (float)count));
						g.Look(eyes[(i + j * 3) % eyes.Length], at);
					}
				}
			}
		}
	}
}
#endif
