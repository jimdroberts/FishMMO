#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Whether a piece fits where its role puts it: its size and pivot, the lines it meets its neighbours on, the openings it
	/// has to leave free and the places it has to close, and how it is walked on. Says in plain words what is wrong. Works on
	/// generated pieces and on any prefab read back (KitPrefab) alike.
	/// </summary>
	public static partial class DungeonFit
	{
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Under = Storey - DungeonMesher.Slab;
		/// <summary>How far a line may be off where two pieces meet on it.</summary>
		private const float Close = 0.01f;
		/// <summary>The highest step a body takes, and the highest edge there may be where one walks: a player takes no higher one in a dungeon built three times larger.</summary>
		private const float Step = 0.25f, Sill = 0.08f;

		/// <summary>One piece under the lamp.</summary>
		private sealed class Bench
		{
			public KitPiece Piece;
			public SpaceForm Form;
			/// <summary>It is the version for rooms far away, whose lines are coarser.</summary>
			public bool Far;
			public KitRays Seen, Solid;
			public List<string> Problems;
			private readonly HashSet<string> said = new HashSet<string>();

			/// <summary>Says a thing once: the first place of a fault is enough to find it.</summary>
			public void Say(string about, string what)
			{
				if (said.Add(about))
				{
					Problems.Add($"{Piece.Name} ({Piece.Role}): {what}");
				}
			}
		}

		/// <summary>What is wrong with a piece; empty when it fits.</summary>
		public static List<string> Check(KitPiece piece) => Check(piece, piece.Form);

		public static List<string> Check(KitPiece piece, SpaceForm form)
		{
			var problems = new List<string>();
			Check(piece, form, false, problems);
			if (piece.Far != piece)
			{
				var far = new List<string>();
				Check(piece.Far, form, true, far);
				foreach (string problem in far)
				{
					problems.Add("Seen from afar: " + problem);
				}
			}
			return problems;
		}

		/// <summary>Every piece of a kit, and whether the kit has a piece for every role its form needs.</summary>
		public static List<string> Check(KitPieces kit)
		{
			var problems = new List<string>();
			foreach (DungeonRole role in Needed(kit.Form))
			{
				if (kit.Of(role).Count == 0)
				{
					problems.Add($"{kit.Name} has nothing for {role}.");
				}
			}
			for (int r = 0; r < (int)DungeonRole.Count; r++)
			{
				foreach (KitPiece piece in kit.Of((DungeonRole)r))
				{
					problems.AddRange(Check(piece));
				}
			}
			problems.AddRange(Joints(kit, false, 1));
			problems.AddRange(Joints(kit, true, 1));
			return problems;
		}

		/// <summary>The roles without which a dungeon of a form has holes or cannot be played.</summary>
		public static IEnumerable<DungeonRole> Needed(SpaceForm form)
		{
			yield return DungeonRole.Floor;
			yield return DungeonRole.Ceiling;
			for (int i = (int)DungeonRole.Wall; i <= (int)DungeonRole.ArchReveal; i++)
			{
				yield return (DungeonRole)i;
			}
			yield return DungeonRole.DoorReveal;
			for (int i = (int)DungeonRole.Post; i <= (int)DungeonRole.PostHigh; i++)
			{
				yield return (DungeonRole)i;
			}
			yield return DungeonRole.BrokenFloor;
			yield return DungeonRole.BrokenCeiling;
			yield return DungeonRole.Railing;
			yield return DungeonRole.SlabEdge;
			yield return DungeonRole.WallHem;
			for (int i = (int)DungeonRole.Stair; i <= (int)DungeonRole.StairRailRight; i++)
			{
				yield return (DungeonRole)i;
			}
			yield return DungeonRole.LeafLocked;
			yield return DungeonRole.LeafBarred;
			yield return DungeonRole.LeafSecret;
			yield return DungeonRole.WayOut;
			yield return DungeonRole.Seal;
			yield return DungeonRole.Lever;
			yield return DungeonRole.Seam;
			if (form == SpaceForm.Open)
			{
				for (int i = (int)DungeonRole.OpenWall; i <= (int)DungeonRole.OpenBankDoor; i++)
				{
					yield return (DungeonRole)i;
				}
			}
		}

		private static void Check(KitPiece piece, SpaceForm form, bool far, List<string> problems)
		{
			var b = new Bench { Piece = piece, Form = form, Far = far, Seen = KitRays.Seen(piece), Solid = KitRays.Solid(piece), Problems = problems };
			if (b.Seen.Count == 0)
			{
				b.Say("empty", "it has no faces, so nothing would be seen of it.");
				return;
			}
			Paint(b);
			DungeonRole role = piece.Role;
			switch (role)
			{
				case DungeonRole.Floor:
					Size(b, V(-Half, -0.3f, -Half), V(Half, 0.12f, Half), true, false, true);
					Walked(b, 0f);
					break;
				case DungeonRole.BrokenFloor:
					Size(b, V(-Half, -DungeonMesher.Slab - 0.05f, -Half), V(Half, 0.12f, Half), true, false, true);
					Walked(b, KitHole);
					Shaft(b, -1.2f, 0.4f);
					break;
				case DungeonRole.Ceiling:
					Size(b, V(-Half, 3.2f, -Half), V(Half, Storey, Half), true, false, true);
					Roofed(b, 0f);
					break;
				case DungeonRole.BrokenCeiling:
					Size(b, V(-Half, 3.2f, -Half), V(Half, Storey, Half), true, false, true);
					Roofed(b, KitHole);
					Shaft(b, 3f, Storey);
					break;
				case DungeonRole.ArchReveal:
					Reveal(b, DungeonMesher.ArchHalfWidth, DungeonMesher.ArchSpring, DungeonMesher.ArchRise);
					break;
				case DungeonRole.DoorReveal:
					Reveal(b, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
					break;
				case DungeonRole.Beam:
					Size(b, V(-Half, Under - 0.75f, -0.45f), V(Half, Under + 0.3f, 0.45f), true, false, false);
					break;
				case DungeonRole.BeamBracket:
					Size(b, V(-0.45f, Under - 1.6f, 0f), V(0.45f, Under + 0.05f, 1.6f), false, false, false);
					break;
				case DungeonRole.Railing:
					Size(b, V(-Half, -0.1f, -0.45f), V(Half, 1.6f, 0.05f), true, false, false);
					Barred(b);
					break;
				case DungeonRole.SlabEdge:
					Size(b, V(-Half, -DungeonMesher.Slab - 0.9f, -0.4f), V(Half, 0.05f, 0.4f), true, false, false);
					Closed(b, Vector3.back, 1.5f, -Half, Half, -DungeonMesher.Slab, -BuiltFloors.Joint, "the edge of the floor");
					break;
				case DungeonRole.WallHem:
					Size(b, V(-Half, -DungeonMesher.Slab - 0.9f, -1f), V(Half, 0.05f, 0.05f), true, false, false);
					Closed(b, Vector3.forward, -2f, -Half, Half, form == SpaceForm.Built ? -DungeonMesher.Slab : -0.35f, 0f, "the wall over the opening");
					break;
				case DungeonRole.PillarBroken:
					Size(b, V(-1.7f, -0.2f, -1.7f), V(1.7f, Under, 1.7f), false, false, false);
					break;
				case DungeonRole.Stair:
				case DungeonRole.StairPeople18:
				case DungeonRole.StairPeople24:
				case DungeonRole.StairPeople30:
					Flight(b);
					break;
				case DungeonRole.StairFlankLeft:
				case DungeonRole.StairFlankRight:
					Flank(b, role == DungeonRole.StairFlankLeft ? -1f : 1f);
					break;
				case DungeonRole.StairBack:
					Size(b, V(-Half, -0.05f, Half * 4f - 0.1f), V(Half, Storey + 0.05f, Half * 4f + 0.9f), true, true, false);
					Closed(b, Vector3.back, Half * 4f + 2f, -Half, Half, 0f, Under, "the back of the flight");
					break;
				case DungeonRole.StairRailLeft:
				case DungeonRole.StairRailRight:
					float rail = role == DungeonRole.StairRailLeft ? -1f : 1f;
					Size(b, V(rail < 0f ? -Half : Half - 0.5f, -1.8f, -Half - 0.05f), V(rail < 0f ? -Half + 0.5f : Half, 4.3f, Half + 0.05f), false, false, true);
					break;
				case DungeonRole.Seam:
					Seam(b);
					break;
				case DungeonRole.VistaFoot:
					Size(b, V(-Half, -0.05f, -0.6f), V(Half, 1.9f, 0.6f), true, false, false);
					break;
				case DungeonRole.VistaCrown:
					Size(b, V(-Half, 3f, -0.6f), V(Half, Storey, 0.6f), true, false, false);
					break;
				case DungeonRole.VistaEndLeft:
				case DungeonRole.VistaEndRight:
				case DungeonRole.VistaEndLeftMid:
				case DungeonRole.VistaEndRightMid:
					bool left = role == DungeonRole.VistaEndLeft || role == DungeonRole.VistaEndLeftMid;
					Size(b, V(left ? -Half : 0.8f, -0.05f, -0.8f), V(left ? -0.8f : Half, role >= DungeonRole.VistaEndLeftMid ? Storey + 0.05f : Under + 0.05f, 0.8f), false, true, false);
					break;
				case DungeonRole.OpenPost:
				case DungeonRole.OpenBankPost:
					Corner(b, role == DungeonRole.OpenPost ? Storey * 2f : Storey);
					break;
				case DungeonRole.OpenWall:
				case DungeonRole.OpenBank:
					Standing(b, role == DungeonRole.OpenWall ? Storey * 2f : Storey, 0f, 0f, 0f);
					break;
				case DungeonRole.OpenArch:
				case DungeonRole.OpenBankArch:
					Standing(b, role == DungeonRole.OpenArch ? Storey * 2f : Storey, DungeonMesher.ArchHalfWidth, DungeonMesher.ArchSpring, DungeonMesher.ArchRise);
					break;
				case DungeonRole.OpenDoor:
				case DungeonRole.OpenBankDoor:
					Standing(b, role == DungeonRole.OpenDoor ? Storey * 2f : Storey, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
					break;
				case DungeonRole.TrapFrame:
				case DungeonRole.TrapSpikes:
				case DungeonRole.TrapDarts:
				case DungeonRole.TrapFire:
				case DungeonRole.TrapFalling:
					Size(b, V(-1.3f, -0.3f, -1.3f), V(1.3f, 0.9f, 1.3f), false, false, false);
					Free(b, "A trap's look must not stop anybody: take its colliders off.");
					break;
				case DungeonRole.LeafLocked:
				case DungeonRole.LeafBarred:
				case DungeonRole.LeafSecret:
					Leaf(b);
					break;
				case DungeonRole.Seal:
				case DungeonRole.Lever:
				case DungeonRole.LockSign:
				case DungeonRole.WayOut:
				case DungeonRole.TrapDartMouths:
				case DungeonRole.Rubble:
				case DungeonRole.WallDressing:
				case DungeonRole.FloorDressing:
				case DungeonRole.CeilingDressing:
					Small(b);
					break;
				default:
					if (role >= DungeonRole.CutWall && role <= DungeonRole.LowWallPost)
					{
						Room(b);
					}
					else if (role >= DungeonRole.Wall && role <= DungeonRole.SecretHigh)
					{
						int kind = ((int)role - (int)DungeonRole.Wall) / 4, height = ((int)role - (int)DungeonRole.Wall) % 4;
						float top = height == 0 || height == 3 ? Under : Storey;
						float half = kind == 0 ? 0f : kind == 1 ? DungeonMesher.ArchHalfWidth : DungeonMesher.DoorHalfWidth;
						float spring = kind == 1 ? DungeonMesher.ArchSpring : DungeonMesher.DoorSpring, rise = kind == 1 ? DungeonMesher.ArchRise : DungeonMesher.DoorRise;
						Standing(b, top, half, spring, rise);
					}
					else if (role >= DungeonRole.Breach && role <= DungeonRole.BreachHigh)
					{
						float high = role == DungeonRole.Breach || role == DungeonRole.BreachHigh ? Under : Storey;
						Size(b, V(-Half, -0.3f, -1.3f), V(Half, high + 0.05f, 0.35f), true, true, false);
						Through(b, DungeonMesher.ArchHalfWidth, DungeonMesher.ArchSpring, DungeonMesher.ArchRise);
						// The corners of the wall are whole, as far as the gap may reach.
						Closed(b, Vector3.forward, -3f, -Half, -DungeonMesher.ArchHalfWidth - 0.6f, 0f, high, "the wall beside the gap");
						Closed(b, Vector3.forward, -3f, DungeonMesher.ArchHalfWidth + 0.6f, Half, 0f, high, "the wall beside the gap");
					}
					else if (role >= DungeonRole.Post && role <= DungeonRole.PostHigh)
					{
						int height = (int)role - (int)DungeonRole.Post;
						Corner(b, height == 0 || height == 3 ? Under : Storey);
					}
					else if (role >= DungeonRole.Pillar && role <= DungeonRole.PillarHigh)
					{
						int height = (int)role - (int)DungeonRole.Pillar;
						Shaped(b, height == 0 || height == 3 ? Under : Storey);
					}
					break;
			}
		}

		/// <summary>The hole of a broken floor reaches no farther than this from its middle, whatever shape it has.</summary>
		private const float KitHole = 2.1f;

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static string M(float metres) => metres.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m";

		// ── Size ──────────────────────────────────────────────────────

		/// <summary>That it stays in its box, and reaches both its ends where it has to join.</summary>
		private static void Size(Bench b, Vector3 low, Vector3 high, bool fullX, bool fullY, bool fullZ)
		{
			string[] names = { "to the left", "down", "to the front", "to the right", "up", "to the back" };
			for (int k = 0; k < 3; k++)
			{
				if (b.Seen.Low[k] < low[k] - Close)
				{
					b.Say("size", $"it reaches {M(-b.Seen.Low[k])} {names[k]} of its pivot and may only reach {M(-low[k])}. Check its size and where its pivot is.");
				}
				if (b.Seen.High[k] > high[k] + Close)
				{
					b.Say("size", $"it reaches {M(b.Seen.High[k])} {names[k + 3]} of its pivot and may only reach {M(high[k])}. Check its size and where its pivot is.");
				}
				if (k == 0 && fullX || k == 1 && fullY || k == 2 && fullZ)
				{
					// A rim may lie a little inside its box: what matters there is checked on the edge itself.
					const float slack = 0.06f;
					// It may reach past the line it meets its neighbour on, and has to reach the line.
					float least = -Line(-low[k]), most = Line(high[k]);
					if (b.Seen.Low[k] > least + slack)
					{
						b.Say("short", $"it stops {M(b.Seen.Low[k] - least)} short of its neighbour {names[k]}: it has to reach {M(Mathf.Abs(least))} from its pivot.");
					}
					if (b.Seen.High[k] < most - slack && !(k == 1 && fullY && b.Seen.High[k] > most - 0.12f))
					{
						b.Say("short", $"it stops {M(most - b.Seen.High[k])} short of its neighbour {names[k + 3]}: it has to reach {M(most)} from its pivot.");
					}
				}
			}
		}

		/// <summary>The lines pieces meet on, from a pivot: the outermost inside a reach.</summary>
		private static float Line(float reach)
		{
			float line = 0f;
			foreach (float at in new[] { Half, Under, Storey, Storey * 2f })
			{
				line = at <= reach + 0.001f ? at : line;
			}
			return line;
		}

		/// <summary>That its paint is metres and its light is whole.</summary>
		private static void Paint(Bench b)
		{
			foreach (DungeonMeshPart part in b.Piece.Parts)
			{
				for (int i = 0; i < part.Positions.Count; i++)
				{
					if (Mathf.Abs(part.Normals[i].sqrMagnitude - 1f) > 0.02f)
					{
						b.Say("normal", "a part of it has no normals: turn them on in the mesh's import settings.");
					}
					if (Mathf.Abs(part.Uv[i].x) > 16f || Mathf.Abs(part.Uv[i].y) > 16f)
					{
						b.Say("uv", $"its texture coordinates reach {part.Uv[i].x:0.#}, {part.Uv[i].y:0.#}. They are metres and have to stay within 16, or the texture swims.");
					}
				}
			}
		}

		// ── Floors and ceilings ───────────────────────────────────────

		private static IEnumerable<Vector2> Grid(float hole)
		{
			for (int j = 0; j <= 20; j++)
			{
				for (int i = 0; i <= 20; i++)
				{
					// The outermost lie on the line it meets its neighbours on.
					float x = Mathf.Clamp(-Half + i * 0.25f, -Half + 0.004f, Half - 0.004f), z = Mathf.Clamp(-Half + j * 0.25f, -Half + 0.004f, Half - 0.004f);
					if (hole <= 0f || x * x + z * z > hole * hole)
					{
						yield return new Vector2(x, z);
					}
				}
			}
		}

		private static bool OnEdge(Vector2 p) => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > Half - 0.01f;

		/// <summary>Something to walk on everywhere outside a hole: level with every other floor at its edges.</summary>
		private static void Walked(Bench b, float hole)
		{
			foreach (Vector2 p in Grid(hole))
			{
				KitRays.Hit seen = b.Seen.Look(V(p.x, 2f, p.y), Vector3.down), solid = b.Solid.Look(V(p.x, 2f, p.y), Vector3.down);
				string at = $"{M(p.x)}, {M(p.y)} from its middle";
				if (!seen.Any)
				{
					b.Say("floor", $"it has a gap at {at}: one looks through the floor.");
					continue;
				}
				float y = 2f - seen.Distance, low = OnEdge(p) ? -BuiltFloors.Joint - Close : -0.1f, high = OnEdge(p) ? Close : 0.1f;
				if (y < low || y > high)
				{
					b.Say("level", $"its surface lies at {M(y)} {at}, and has to be between {M(low)} and {M(high)} there.");
				}
				if (!solid.Any || Mathf.Abs(2f - solid.Distance) > 0.03f)
				{
					b.Say("walk", solid.Any ? $"one walks at {M(2f - solid.Distance)} on it at {at}; every floor is walked at 0." : $"nothing solid is under one's feet at {at}: it needs a collider there.");
				}
			}
		}

		/// <summary>Closed over one's head outside a hole, and on the line all ceilings of its form meet on.</summary>
		private static void Roofed(Bench b, float hole)
		{
			foreach (Vector2 p in Grid(hole))
			{
				KitRays.Hit seen = b.Seen.Look(V(p.x, 1f, p.y), Vector3.up);
				string at = $"{M(p.x)}, {M(p.y)} from its middle";
				if (!seen.Any)
				{
					b.Say("roof", $"it has a gap at {at}: one looks through the ceiling.");
					continue;
				}
				float y = 1f + seen.Distance;
				if (y < 3.3f)
				{
					b.Say("low", $"it hangs down to {M(y)} at {at}; nothing may hang lower than 3.30 m.");
				}
				if (OnEdge(p))
				{
					bool alongX = Mathf.Abs(p.y) > Half - 0.01f;
					float line = b.Form == SpaceForm.Built ? Under : RockProfile.Ceiling(alongX ? p.x : p.y, b.Far);
					// A block's joint rises into the slab.
					float over = b.Form == SpaceForm.Built ? 0.035f : Close;
					if (y < line - Close || y > line + over)
					{
						b.Say("line", $"its edge lies at {M(y)} at {at}, and its neighbour's at {M(line)}.");
					}
				}
			}
		}

		/// <summary>A hole left open for a body to fall through.</summary>
		private static void Shaft(Bench b, float from, float to)
		{
			for (int i = 0; i < 16; i++)
			{
				for (int r = 0; r < 4; r++)
				{
					float a = i * Mathf.PI / 8f, d = (DungeonMesher.HoleRadius - 0.01f) * (r + 0.5f) / 3.5f;
					Vector3 at = V(Mathf.Cos(a) * d, to, Mathf.Sin(a) * d);
					if (b.Solid.Look(at, Vector3.down, to - from, true).Any)
					{
						b.Say("shaft", $"its hole has to be free for {M(DungeonMesher.HoleRadius)} round its middle, and something solid is {M(d)} from it.");
					}
				}
			}
		}

		// ── Walls and openings ────────────────────────────────────────

		/// <summary>The height of an opening over a place beside its middle; below 0 outside it.</summary>
		private static float Opening(float x, float half, float spring, float rise) => Mathf.Abs(x) >= half ? -1f : BuiltWalls.ArchHeight(x, half, spring, rise);

		/// <summary>
		/// A wall of any kind, looked at from the room: closed from edge to edge, free where its opening is, not too deep, and on
		/// the line its neighbours meet it on.
		/// </summary>
		private static void Standing(Bench b, float top, float half, float spring, float rise)
		{
			bool open = b.Piece.Role >= DungeonRole.OpenWall && b.Piece.Role <= DungeonRole.OpenBankDoor, rock = b.Form != SpaceForm.Built;
			// Rock may bulge over its own top and a cliff's lid lies outward of it.
			Size(b, V(-Half, -0.3f, -1.3f), V(Half, top + (open ? 0.6f : 0.05f), open ? 3f : 0.35f), true, true, false);
			float deepest = b.Piece.Flat && half <= 0f ? DungeonMesher.StandDepth(b.Form) + 0.15f : 1.25f;
			const float back = -3f;
			for (float y = 0.05f; y < top; y += 0.25f)
			{
				float at = Mathf.Min(y, top - 0.04f);
				for (int i = 0; i <= 40; i++)
				{
					float x = Mathf.Clamp(-Half + i * 0.125f, -Half + 0.004f, Half - 0.004f), up = half > 0f ? Opening(x, half, spring, rise) : -1f;
					Vector3 from = V(x, at, back);
					string place = $"{M(Mathf.Abs(x))} {(x < 0f ? "left" : "right")} of its middle, {M(at)} up";
					KitRays.Hit seen = b.Seen.Look(from, Vector3.forward), solid = b.Solid.Look(from, Vector3.forward);
					if (half > 0f && Mathf.Abs(x) < half + 0.06f && at < spring + rise + 0.06f && (up > at || !Outside(x, at, half, spring, rise, 0.05f)))
					{
						if (!Outside(x, at, half, spring, rise, -Close * 2f))
						{
							// Inside the opening, clear of its line.
							if (b.Seen.Look(from, Vector3.forward, 6f, true).Any)
							{
								b.Say("opening", $"something stands in its opening at {place}: the whole of it has to be free.");
							}
							if (b.Solid.Look(from, Vector3.forward, 6f, true).Any)
							{
								b.Say("passage", $"a collider stands in its opening at {place}: nobody could pass.");
							}
						}
						continue;
					}
					if (!seen.Any)
					{
						b.Say("wall", $"it has a gap at {place}: one looks through the wall.");
						continue;
					}
					float depth = -(back + seen.Distance);
					// Under a crown the ceiling hides what the wall leaves open at its very top.
					if (depth > deepest)
					{
						b.Say("deep", $"it stands {M(depth)} into the room at {place} and may only stand {M(deepest)}{(b.Piece.Flat ? "; if that is meant, take 'Flat' off it" : string.Empty)}.");
					}
					if (depth < (rock ? 0.1f : DungeonMesher.HalfWall - 0.25f))
					{
						b.Say("shallow", $"its face lies {M(depth)} from its cell's edge at {place}; the wall behind it needs {M(rock ? 0.1f : DungeonMesher.HalfWall)}.");
					}
					if (Mathf.Abs(x) > Half - 0.01f)
					{
						if (rock && Mathf.Abs(depth - Edge(b, at)) > Close * 1.5f)
						{
							b.Say("line", $"it meets its neighbour at {M(depth)} from the cell's edge at {place}, and its neighbour lies at {M(Edge(b, at))}.");
						}
						else if (!rock && depth > DungeonMesher.HalfPost + 0.13f)
						{
							b.Say("line", $"it stands out past the post beside it at {place}: at its ends it may only be {M(DungeonMesher.HalfPost)} deep.");
						}
					}
					if (half <= 0f && b.Piece.Flat && Mathf.Abs(x) < 0.35f && at > 1.3f && at < 2.4f && Mathf.Abs(depth - DungeonMesher.MountDepth(b.Form)) > 0.04f)
					{
						b.Say("mount", $"where a torch or a lever hangs ({place}) its face lies at {M(depth)} and has to be at {M(DungeonMesher.MountDepth(b.Form))}. If nothing shall hang on it, take 'Flat' off it.");
					}
					if (!solid.Any && at < top - 0.3f)
					{
						b.Say("solid", $"nothing stops a body at {place}: it needs a collider there.");
					}
					else if (solid.Any && -(back + solid.Distance) > depth + 0.35f && at < 2.2f)
					{
						b.Say("bodily", $"its collider stands {M(-(back + solid.Distance) - depth)} in front of what is seen at {place}: a body would stop at nothing.");
					}
				}
			}
		}

		private static bool Outside(float x, float y, float half, float spring, float rise, float by)
		{
			float u = Mathf.Abs(x), w = half + by;
			return u > w || y > BuiltWalls.ArchHeight(u, w, spring, rise + by);
		}

		/// <summary>The line rock walls of a kind meet on.</summary>
		private static float Edge(Bench b, float y) => RockProfile.Wall(y, b.Far);

		/// <summary>The thickness of the wall inside an opening: closed all round, and nothing inside its line.</summary>
		private static void Reveal(Bench b, float half, float spring, float rise)
		{
			Size(b, V(-half - 0.8f, -0.3f, -0.75f), V(half + 0.8f, spring + rise + 0.8f, 0.75f), false, false, false);
			Through(b, half, spring, rise);
		}

		/// <summary>The thickness of a wall in an opening is closed all round, and nothing stands in the opening.</summary>
		private static void Through(Bench b, float half, float spring, float rise)
		{
			for (int k = 0; k < 5; k++)
			{
				float z = Mathf.Lerp(-DungeonMesher.HalfWall + 0.01f, DungeonMesher.HalfWall - 0.01f, k / 4f);
				Vector3 heart = V(0f, spring * 0.6f, z);
				for (int i = 0; i <= 40; i++)
				{
					float a = Mathf.Lerp(-0.62f, Mathf.PI + 0.62f, i / 40f);
					Vector3 way = V(Mathf.Cos(a), Mathf.Sin(a), 0f);
					KitRays.Hit seen = b.Seen.Look(heart, way);
					Vector3 met = heart + way * (seen.Any ? seen.Distance : 0f);
					if (!seen.Any)
					{
						if (heart.y + way.y * half / Mathf.Max(0.01f, Mathf.Abs(way.x)) > 0.05f || way.y > 0f)
						{
							b.Say("reveal", $"it has a gap {M(z)} from its middle, towards {Mathf.RoundToInt(a * Mathf.Rad2Deg)} degrees: one looks into the wall.");
						}
					}
					else if (!Outside(met.x, met.y, half, spring, rise, -Close * 2.5f))
					{
						b.Say("opening", $"it comes into the opening at {M(met.x)}, {M(met.y)}: the whole of the opening has to be free.");
					}
				}
			}
			for (float x = -half + 0.03f; x < half; x += 0.2f)
			{
				if (b.Solid.Look(V(x, 1f, -3f), Vector3.forward, 6f, true).Any || b.Solid.Look(V(x, Sill + 0.01f, -3f), Vector3.forward, 6f, true).Any)
				{
					b.Say("passage", "a collider stands in its opening: nobody could pass.");
				}
			}
		}

		/// <summary>Closed when looked at along a level way, over a stretch of its width and height.</summary>
		private static void Closed(Bench b, Vector3 way, float from, float x0, float x1, float y0, float y1, string what)
		{
			for (int j = 0; j <= 8; j++)
			{
				for (int i = 0; i <= 20; i++)
				{
					float x = Mathf.Lerp(x0 + 0.004f, x1 - 0.004f, i / 20f), y = Mathf.Lerp(y0 + 0.01f, y1 - 0.01f, j / 8f);
					if (!b.Seen.Look(V(x, y, from), way).Any)
					{
						b.Say("closed", $"{what} is open at {M(x)}, {M(y)}: one looks through it.");
					}
				}
			}
		}

		// ── Posts and pillars ─────────────────────────────────────────

		/// <summary>A quarter of a post: closed as seen from its cell, and as deep as its neighbours on the two planes it shares.</summary>
		private static void Corner(Bench b, float top)
		{
			bool open = b.Piece.Role == DungeonRole.OpenPost || b.Piece.Role == DungeonRole.OpenBankPost, rock = b.Form != SpaceForm.Built;
			float outside = open ? 3f : 0.05f;
			Size(b, V(-1.3f, -0.3f, -1.3f), V(outside, top + (open ? 0.6f : 0.05f), outside), false, true, false);
			for (float y = 0.05f; y < top; y += 0.25f)
			{
				float at = Mathf.Min(y, top - 0.04f);
				for (int side = 0; side < 2; side++)
				{
					// Just inside the plane it shares with the next quarter or the wall.
					Vector3 from = side == 0 ? V(-0.004f, at, -3f) : V(-3f, at, -0.004f), way = side == 0 ? Vector3.forward : Vector3.right;
					KitRays.Hit seen = b.Seen.Look(from, way);
					float depth = 3f - seen.Distance, want = rock ? RockProfile.Wall(at, b.Far) : DungeonMesher.HalfPost;
					if (!seen.Any)
					{
						b.Say("post", $"it is open {M(at)} up, where it meets its neighbour.");
					}
					else if (rock ? Mathf.Abs(depth - want) > Close * 1.5f : depth < want - Close || depth > want + 0.2f)
					{
						b.Say("line", $"it is {M(depth)} deep {M(at)} up where it meets its neighbour, and has to be {M(want)}.");
					}
				}
				for (int i = 1; i < 6; i++)
				{
					// Looked at from the corner of its cell, over its whole width.
					float across = Mathf.Lerp(-0.3f, 0.3f, i / 6f);
					if (!b.Seen.Look(V(-1.6f + across, at, -1.6f - across), new Vector3(1f, 0f, 1f).normalized).Any)
					{
						b.Say("post", $"it has a gap {M(at)} up: one looks through the corner.");
					}
				}
				if (at < 2f && !b.Solid.Look(V(-1.6f, at, -1.6f), new Vector3(1f, 0f, 1f).normalized).Any)
				{
					b.Say("solid", "nothing stops a body at it: it needs a collider.");
				}
			}
		}

		private static void Shaped(Bench b, float top)
		{
			Size(b, V(-0.95f, -0.25f, -0.95f), V(0.95f, top + 0.05f, 0.95f), false, true, false);
			for (float y = 0.05f; y < top; y += 0.25f)
			{
				float at = Mathf.Min(y, top - 0.04f);
				for (int i = 0; i < 8; i++)
				{
					float a = i * Mathf.PI / 4f;
					Vector3 way = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
					if (!b.Seen.Look(V(0f, at, 0f) - way * 2f, way).Any)
					{
						b.Say("shaft", $"it has a gap {M(at)} up.");
					}
					if (at < 2f && !b.Solid.Look(V(0f, at, 0f) - way * 2f, way).Any)
					{
						b.Say("solid", "nothing stops a body at it: it needs a collider.");
					}
				}
			}
		}

		// ── Edges and stairs ──────────────────────────────────────────

		private static void Barred(Bench b)
		{
			for (int i = 0; i <= 20; i++)
			{
				float x = Mathf.Lerp(-Half + 0.01f, Half - 0.01f, i / 20f);
				if (!b.Solid.Look(V(x, DungeonMesher.RailHeight - 0.05f, -2f), Vector3.forward).Any || !b.Solid.Look(V(x, 0.3f, -2f), Vector3.forward).Any)
				{
					b.Say("solid", $"it does not hold anybody back {M(x)} from its middle: its collider has to reach from the floor to {M(DungeonMesher.RailHeight)}.");
				}
			}
		}

		/// <summary>The height of the slope through the middle of a flight's steps.</summary>
		private static float Slope(float z) => Mathf.Clamp(z / (DungeonPlan.CellSize * 2f) * Storey, 0f, Storey);

		private static void Flight(Bench b)
		{
			float run = DungeonPlan.CellSize * 2f;
			Size(b, V(-Half, -0.4f, -0.25f), V(Half, Storey + 0.05f, run), true, true, false);
			for (int i = 0; i <= 10; i++)
			{
				float x = Mathf.Lerp(-Half + 0.004f, Half - 0.004f, i / 10f), last = 0f;
				// From where the slope leaves the floor before the first step.
				for (float z = -0.25f; z < 0.05f; z += 0.05f)
				{
					KitRays.Hit foot = b.Solid.Look(V(x, Storey + 3f, z), Vector3.down);
					float on = foot.Any ? Mathf.Max(0f, Storey + 3f - foot.Distance) : 0f;
					if (on - last > Sill)
					{
						b.Say("step", $"one has to climb {M(on - last)} at once {M(-z)} before its first step: make its collider a slope, or steps of {M(Sill)} at most.");
					}
					last = on;
				}
				for (float z = 0.05f; z < run; z += 0.05f)
				{
					KitRays.Hit seen = b.Seen.Look(V(x, Storey + 3f, z), Vector3.down), solid = b.Solid.Look(V(x, Storey + 3f, z), Vector3.down);
					string at = $"{M(z)} along, {M(x)} from its middle";
					if (!seen.Any)
					{
						b.Say("flight", $"it has a gap {at}.");
						continue;
					}
					float y = Storey + 3f - seen.Distance, walked = Storey + 3f - solid.Distance;
					if (Mathf.Abs(y - Slope(z)) > 0.3f)
					{
						b.Say("slope", $"it is {M(y)} high {at}, and a flight is {M(Slope(z))} high there.");
					}
					if (!solid.Any || Mathf.Abs(walked - y) > 0.27f)
					{
						b.Say("solid", solid.Any ? $"one walks at {M(walked)} {at} while the step is seen at {M(y)}." : $"nothing solid is under one's feet {at}.");
					}
					if (solid.Any && walked - last > Sill)
					{
						b.Say("step", $"one has to climb {M(walked - last)} at once {at}: make its collider a slope, or steps of {M(Sill)} at most.");
					}
					last = walked;
				}
			}
		}

		private static void Flank(Bench b, float side)
		{
			Size(b, V(side < 0f ? -Half - 0.4f : Half - 0.5f, -0.3f, -0.3f), V(side < 0f ? -Half + 0.5f : Half + 0.4f, Storey + 0.4f, DungeonPlan.CellSize * 2f + 0.05f), false, true, true);
			for (float z = 0.45f; z < DungeonPlan.CellSize * 2f; z += 0.45f)
			{
				for (float y = 0.03f; y < Slope(z) - 0.03f; y += 0.2f)
				{
					if (!b.Seen.Look(V(side * 5f, y, z), Vector3.left * side).Any)
					{
						b.Say("flank", $"it has a gap {M(z)} along, {M(y)} up: one looks under the flight.");
					}
				}
			}
		}

		// ── The rest ──────────────────────────────────────────────────

		/// <summary>The ring where two kits meet: it covers both kits' walls' ends and leaves a corridor's way free.</summary>
		private static void Seam(Bench b)
		{
			Size(b, V(-Half, -0.3f, -1.3f), V(Half, Storey, 1.6f), true, false, false);
			const float free = 1.7f, head = 3.7f;
			for (float x = -free; x <= free; x += 0.1f)
			{
				if (b.Solid.Look(V(x, Sill + 0.01f, -3f), Vector3.forward, 6f, true).Any)
				{
					b.Say("sill", $"a collider {M(x)} from its middle stands more than {M(Sill)} out of the floor one walks on.");
				}
				for (float y = Step + 0.02f; y < head; y += 0.2f)
				{
					Vector3 from = V(x, y, -3f);
					bool path = Mathf.Abs(x) < 1.5f;
					if (path && b.Seen.Look(from, Vector3.forward, 6f, true).Any || b.Solid.Look(from, Vector3.forward, 6f, true).Any)
					{
						b.Say("passage", $"something stands in the way through it at {M(x)}, {M(y)}: it has to be free for {M(free)} either side of its middle, up to {M(head)}.");
					}
				}
			}
			for (float y = 0.1f; y < 3.9f; y += 0.2f)
			{
				for (int s = -1; s <= 1; s += 2)
				{
					for (int from = -1; from <= 1; from += 2)
					{
						foreach (float x in new[] { 2.05f, 2.3f, Half - 0.01f })
						{
							if (!b.Seen.Look(V(s * x, y, from * 3f), Vector3.back * from).Any)
							{
								b.Say("ring", $"it has a gap {M(s * x)} from its middle, {M(y)} up: the ends of the two kits' walls would show.");
							}
						}
					}
				}
			}
		}

		private static void Leaf(Bench b)
		{
			float half = DungeonMesher.DoorHalfWidth, middle = (DungeonMesher.DoorSpring + DungeonMesher.DoorRise) * 0.5f, thick = b.Piece.Role == DungeonRole.LeafSecret ? 0.45f : 0.3f;
			Size(b, V(-half, -middle, -thick), V(half, middle, thick), true, true, false);
			for (float y = 0.06f; y < middle * 2f; y += 0.2f)
			{
				for (float x = -half + 0.05f; x < half; x += 0.1f)
				{
					if (Outside(x, y, half, DungeonMesher.DoorSpring, DungeonMesher.DoorRise, -0.05f))
					{
						continue;
					}
					for (int s = -1; s <= 1; s += 2)
					{
						if (!b.Seen.Look(V(x, y - middle, s * 2f), Vector3.back * s).Any)
						{
							b.Say("leaf", $"it does not close its opening at {M(x)}, {M(y)} up: one looks through the shut door.");
						}
					}
				}
			}
		}

		private static void Free(Bench b, string what)
		{
			if (b.Solid.Count > 0)
			{
				b.Say("free", what);
			}
		}

		private static void Small(Bench b)
		{
			Vector3 low, high;
			switch (b.Piece.Role)
			{
				case DungeonRole.Seal: low = V(-0.4f, -0.5f, -0.4f); high = V(0.4f, 0.7f, 0.4f); break;
				case DungeonRole.Lever: low = V(-0.4f, -0.6f, -0.1f); high = V(0.4f, 0.8f, 0.7f); break;
				case DungeonRole.LockSign: low = V(-0.6f, 3.4f, -1f); high = V(0.6f, 4.3f, 0f); break;
				case DungeonRole.WayOut: low = V(-0.8f, 0f, -0.3f); high = V(0.8f, 2.6f, 0.3f); break;
				case DungeonRole.TrapDartMouths: low = V(-1.2f, 0.6f, -1f); high = V(1.2f, 1.7f, 0f); break;
				case DungeonRole.Rubble: low = V(-1.2f, -0.3f, -1.2f); high = V(1.2f, 0.9f, 1.2f); break;
				case DungeonRole.WallDressing: low = V(-Half, -0.3f, -1.4f); high = V(Half, Storey, 0.1f); break;
				case DungeonRole.FloorDressing: low = V(-1.6f, -0.3f, -1.6f); high = V(1.6f, 2.2f, 1.6f); break;
				default: low = V(-1.8f, 2.4f, -1.8f); high = V(1.8f, Storey, 1.8f); break;
			}
			Size(b, low, high, false, false, false);
			Free(b, "it only is seen: take its colliders off, or a body stops where the plan has a way.");
		}
	}
}
#endif
