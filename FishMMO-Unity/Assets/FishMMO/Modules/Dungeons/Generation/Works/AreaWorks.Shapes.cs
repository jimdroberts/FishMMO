using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What the things of a great area look like: rock, growth and what hangs. What was built is in AreaWorks.Built.cs, the
	// landmarks are in AreaWorks.Marks.cs.
	public sealed partial class AreaWorks
	{
		private const int Rock = WorkMesh.Rock, Trim = WorkMesh.Trim, Ground = WorkMesh.Ground, Roof = WorkMesh.Roof, Wood = WorkMesh.Wood, Iron = WorkMesh.Iron;

		/// <summary>A cliff to build on: metres to its right, up from its foot, and out of its line on the plan.</summary>
		private readonly struct Face
		{
			public readonly Vector3 Foot, Right, In;
			public readonly Quaternion Turn;

			public Face(in AreaSites.Wall wall)
			{
				In = -Sides.Out(wall.Side);
				Right = Sides.Right(wall.Side);
				Foot = new Vector3((wall.X + 0.5f) * Size, wall.Low * Storey, (wall.Z + 0.5f) * Size) - In * Half;
				Turn = Quaternion.LookRotation(In, Vector3.up);
			}

			public Vector3 At(float along, float up, float out_) => Foot + Right * along + Vector3.up * up + In * out_;
		}

		/// <summary>Whether anything of a thing is stone, and whether anything of it shines.</summary>
		private static bool Stands(in Thing thing) => thing.Mark != AreaMark.None ? thing.Mark != AreaMark.Column : thing.Kind == WorkKind.Piece ? thing.Piece.Stone : thing.Kind != WorkKind.Crystals && thing.Kind != WorkKind.Hoops && thing.Kind != WorkKind.Bowls && !Painted(thing.Kind);

		/// <summary>Whether nothing of a kind is made of the kit's own stone, wood or iron.</summary>
		private static bool Painted(WorkKind kind) => kind == WorkKind.Tufts || kind == WorkKind.Bones || kind == WorkKind.Candles || kind == WorkKind.Banners || kind == WorkKind.Weapons || kind == WorkKind.Books || kind == WorkKind.Gold || kind == WorkKind.Drapes;

		private static bool Shining(in Thing thing)
		{
			if (thing.Mark != AreaMark.None)
			{
				return thing.Mark != AreaMark.Bell && thing.Mark != AreaMark.Sword;
			}
			switch (thing.Kind)
			{
				case WorkKind.Crystals:
				case WorkKind.Fungi:
				case WorkKind.Fronts:
				case WorkKind.Kings:
				case WorkKind.Lamps:
				case WorkKind.Obelisks:
				case WorkKind.Hoops:
				case WorkKind.Falls:
				case WorkKind.Beams:
					return true;
				case WorkKind.Piece:
					return thing.Piece.Shines;
				default:
					return Painted(thing.Kind);
			}
		}

		/// <summary>Whether a thing has any stone; asked before it is made.</summary>
		public bool Stands(int index) => Stands(things[index]);
		public bool Shines(int index) => Shining(things[index]);

		/// <summary>Whether a thing is so small that nobody misses it from far away: it need only be there round the one who looks.</summary>
		public bool Small(int index)
		{
			Thing thing = things[index];
			return thing.Mark == AreaMark.None && (thing.Kind == WorkKind.Tufts || thing.Kind == WorkKind.Bones || thing.Kind == WorkKind.Books);
		}

		/// <summary>Whether a thing stops a body.</summary>
		public bool Stops(int index)
		{
			Thing thing = things[index];
			return AsSeen(thing) || Standing(thing) || thing.Kind == WorkKind.Piece && thing.Piece.Stops || thing.Kind == WorkKind.Stubs || thing.Kind == WorkKind.Boulders || thing.Kind == WorkKind.Obelisks || thing.Kind == WorkKind.Slabs || thing.Kind == WorkKind.Statues || thing.Kind == WorkKind.Urns || thing.Kind == WorkKind.Tombs || thing.Kind == WorkKind.Shelves && thing.Wall.Walk;
		}

		// A landmark stops a body wherever it has stone: there is one to an area, and one can walk under its arches.
		private static bool AsSeen(in Thing thing) => thing.Mark != AreaMark.None ? thing.Mark != AreaMark.Column && thing.Mark != AreaMark.Orb : thing.Kind == WorkKind.Piece && thing.Piece.Place == PiecePlace.Middle;

		// What stands in the open stops a body with its foot.
		private bool Standing(in Thing thing) => thing.Mark == AreaMark.None && Dry && (thing.Kind == WorkKind.Spires || thing.Kind == WorkKind.Piece && thing.Piece.Place == PiecePlace.Open && !thing.Piece.Passes);

		// Whether one can be on the bottom.
		private bool Dry => Design.Below == AreaBelow.Ground || Design.Below == AreaBelow.Water;

		/// <summary>Adds what stops a body of a thing that does.</summary>
		public void Solid(int index, AreaRock rock, WorkMesh into)
		{
			Thing thing = things[index];
			bool seen = AsSeen(thing), stands = Standing(thing);
			if (!seen && !stands)
			{
				Make(index, rock, into, null);
				return;
			}
			var own = new WorkMesh(true);
			Make(index, rock, own, null);
			into.Stop(own);
			if (seen)
			{
				into.StopAsSeen(own);
			}
			else if (own.SolidPositions.Count == 0)
			{
				into.StopFoot(own, thing.At);
			}
		}

		// Used where only one half of a thing is wanted.
		private WorkMesh stone;
		private GlowMesh[] glow;
		private AreaRock rock;

		/// <summary>Makes one of the things: its stone into one mesh, what shines of it into others, by their kinds.</summary>
		public void Make(int index, AreaRock rock, WorkMesh stone, GlowMesh[] glow)
		{
			this.rock = rock;
			this.stone = stone ?? new WorkMesh(true);
			this.glow = glow ?? Glowing();
			Thing thing = things[index];
			var random = new DungeonRandom(DungeonRandom.Mix((ulong)(uint)thing.Seed, 0x3E1UL));
			foreach (GlowMesh mesh in this.glow)
			{
				mesh.Still();
			}
			if (thing.Mark != AreaMark.None)
			{
				Landmark(thing, random);
				return;
			}
			switch (thing.Kind)
			{
				case WorkKind.Columns: Columns(thing, random); break;
				case WorkKind.Fans: Fans(thing, random); break;
				case WorkKind.Teeth: Teeth(thing, random); break;
				case WorkKind.Spires: Spire(thing, random); break;
				case WorkKind.Crystals: Crystals(thing, random); break;
				case WorkKind.Adrift: Adrift(thing, random); break;
				case WorkKind.Boulders: Boulders(thing, random); break;
				case WorkKind.Roots: Roots(thing, random); break;
				case WorkKind.Strands: Strands(thing, random); break;
				case WorkKind.Fungi: Fungus(thing, random); break;
				case WorkKind.Ribs: Ribs(thing, random); break;
				case WorkKind.Falls: Falls(thing, random); break;
				case WorkKind.Beams: Beam(thing, random); break;
				case WorkKind.Giants: Giant(thing, random); break;
				case WorkKind.Fronts: Front(thing, random); break;
				case WorkKind.Arcades: Arcade(thing, random); break;
				case WorkKind.Shelves: Shelves(thing, random); break;
				case WorkKind.Kings: King(thing.At, thing.Way, thing.High, random, thing.Seed); break;
				case WorkKind.Chains: Chain(thing.At, thing.High, 0.62f * thing.Wide, true); break;
				case WorkKind.Lamps: Lamp(thing, random); break;
				case WorkKind.Obelisks: Obelisk(thing, random); break;
				case WorkKind.Hoops: Hoops(thing.At, thing.High, thing.Seed, 1.3f); break;
				case WorkKind.Wheels: Wheel(thing, random); break;
				case WorkKind.Rubble: Rubble(thing, random); break;
				case WorkKind.Slabs: Slabs(thing, random); break;
				case WorkKind.Stubs: Stub(thing, random); break;
				case WorkKind.Tufts: Tufts(thing, random); break;
				case WorkKind.Bones: Bones(thing, random); break;
				case WorkKind.Candles: Candles(thing, random); break;
				case WorkKind.Urns: Urns(thing, random); break;
				case WorkKind.Banners: Banner(thing, random); break;
				case WorkKind.Statues: Statue(thing, random); break;
				case WorkKind.Weapons: Weapons(thing, random); break;
				case WorkKind.Books: Books(thing, random); break;
				case WorkKind.Gold: Gold(thing, random); break;
				case WorkKind.Tombs: Tomb(thing, random); break;
				case WorkKind.Cages: Cage(thing, random); break;
				case WorkKind.Drapes: Drape(thing, random); break;
				case WorkKind.Piece: thing.Piece.Make(new PieceSpot(thing.At, thing.To, thing.Way, thing.High, thing.Wide, thing.Seed, thing.Wall), this, random); break;
			}
		}

		/// <summary>One empty mesh for each kind of what shines.</summary>
		public static GlowMesh[] Glowing()
		{
			var made = new GlowMesh[5];
			for (int i = 0; i < made.Length; i++)
			{
				made[i] = new GlowMesh();
			}
			return made;
		}

		/// <summary>What is made of the kit's stone, wood and iron. This and all below is for whoever makes a piece, and only while it does.</summary>
		public WorkMesh Stone => stone;
		/// <summary>Crystal, ice and glass.</summary>
		public GlowMesh Clear => glow[(int)GlowKind.Crystal];
		/// <summary>An even light: lamps, embers, signs.</summary>
		public GlowMesh Lit => glow[(int)GlowKind.Lamp];
		private GlowMesh Pours => glow[(int)GlowKind.Fall];
		/// <summary>What is seen through: beams, veils.</summary>
		public GlowMesh Air => glow[(int)GlowKind.Beam];
		/// <summary>What has a colour of its own and does not shine.</summary>
		public GlowMesh Paint => glow[(int)GlowKind.Paint];

		/// <summary>The colour of what is magic here, its strongest part at 1.</summary>
		public Color Magic
		{
			get
			{
				Color own = Design.Glow.maxColorComponent > 0f ? Design.Glow : Design.Air.Under.maxColorComponent > 0f ? Design.Air.Under : Design.Air.Over;
				return own.maxColorComponent > 0f ? own * (1f / own.maxColorComponent) : new Color(0.5f, 0.7f, 1f);
			}
		}

		public static Vector4 Of(Color colour, float bright, float w = 1f) => new Vector4(colour.r * bright, colour.g * bright, colour.b * bright, w);

		private static float Turn(DungeonRandom random) => random.Range(0f, 360f);

		// ── Rock ──────────────────────────────────────────────────────

		private void Columns(in Thing thing, DungeonRandom random)
		{
			var face = new Face(thing.Wall);
			float from = thing.Wall.Walk ? 3.7f + thing.Wall.Lift : thing.Wall.Foot ? Design.Surface - 0.4f : 0.2f, room = thing.High - 0.6f;
			if (room - from < 1.5f)
			{
				return;
			}
			float most = thing.Wall.Walk ? 1.9f : 3.4f;
			for (float along = -2.5f + random.Range(0f, 0.4f); along < 2.5f;)
			{
				// Slender in one stretch of the cliff and stout in the next, as slowly or as fast as the rock cooled there.
				float wide = random.Range(0.42f, 0.78f) * thing.Wide * Mathf.Lerp(0.8f, 1.75f, Mathf.Clamp01(SculptNoise.Flat((face.Foot.x + face.Right.x * along) * 0.06f + 11f, (face.Foot.z + face.Right.z * along) * 0.06f + 7f, salt + 21) * 1.3f - 0.15f));
				along += wide * 0.85f;
				// Neighbours break off at about the same height, and every now and then one goes right up.
				float x = face.Foot.x + face.Right.x * along, z = face.Foot.z + face.Right.z * along;
				float reach = SculptNoise.Flat(x * 0.16f + 40f, z * 0.16f + 40f, salt + 9), high = from + (room - from) * Mathf.Clamp01(0.12f + reach * 0.95f + random.Range(-0.12f, 0.12f));
				float low = thing.Wall.Foot ? from : from + random.Range(0f, 1.6f);
				float depth = Mathf.Max(rock.Depth(thing.Wall, along, Mathf.Lerp(low, high, 0.3f)), rock.Depth(thing.Wall, along, Mathf.Lerp(low, high, 0.8f)));
				float out_ = Mathf.Min(most, depth + random.Range(-0.15f, 0.5f)) - wide * 0.4f;
				if (high - low > 1.2f && out_ + wide > depth - 0.1f)
				{
					Shaft(face.At(along, low, out_), high - low, wide, random, !thing.Wall.Foot || thing.Wall.Walk);
					// A second row before the first, shorter.
					if (!thing.Wall.Walk && thing.Wall.Foot && random.Chance(0.55f) && out_ + wide * 2f < most + 0.8f)
					{
						Shaft(face.At(along + wide * 0.4f, low, out_ + wide * 1.35f), (high - low) * random.Range(0.15f, 0.7f), wide * random.Range(0.8f, 1f), random, false);
					}
				}
				along += wide * 0.85f;
			}
		}

		/// <summary>One six-sided column in drums, some of them turned a little on the one below.</summary>
		private void Shaft(Vector3 foot, float high, float wide, DungeonRandom random, bool hangs)
		{
			float yaw = 30f + random.Range(-6f, 6f), slant = random.Range(-0.6f, 0.6f);
			if (stone.Far)
			{
				stone.Post(Rock, foot, high, wide, 6, yaw, 1f, slant, 0.7f, true, hangs);
				return;
			}
			float at = 0f;
			while (at < high)
			{
				float drum = Mathf.Min(high - at, random.Range(0.9f, 2.6f));
				if (high - at - drum < 0.5f)
				{
					drum = high - at;
				}
				bool last = at + drum >= high - 0.01f;
				var off = new Vector3(random.Range(-0.05f, 0.05f), at, random.Range(-0.05f, 0.05f));
				stone.Post(Rock, foot + off, drum - (last ? 0f : 0.035f), wide * random.Range(0.955f, 1.03f), 6, yaw + random.Range(-2.5f, 2.5f), 1f, last ? slant : 0f, 0.78f, true, at == 0f && hangs);
				at += drum;
			}
		}

		private void Fans(in Thing thing, DungeonRandom random)
		{
			var face = new Face(thing.Wall);
			float from = thing.Wall.Walk ? 4f + thing.Wall.Lift : thing.Wall.Foot ? Design.Surface + 0.8f : 0.8f;
			int own = thing.Seed;
			for (float up = from + random.Range(0f, 1.5f); up < thing.High - 1f; up += random.Range(1.1f, 2.6f))
			{
				float along = random.Range(-1.8f, 1.8f), out_ = random.Range(0.9f, 2.4f) * thing.Wide * (thing.Wall.Walk ? 0.55f : 1f), wide = random.Range(1.1f, 2.4f) * thing.Wide, thick = random.Range(0.18f, 0.42f);
				Vector3 root = face.At(along, up, rock.Depth(thing.Wall, along, up) - 0.35f), under = root + Vector3.down * (thick * 2.2f);
				int parts = stone.Afar ? 4 : 9;
				Vector3 Rim(int i, float share, float down)
				{
					float a = Mathf.PI * i / parts, push = 0.86f + 0.28f * SculptNoise.Hash(i, 3, 1, own + (int)(up * 10f));
					return root + face.Right * (Mathf.Cos(a) * wide * share * push) + face.In * (Mathf.Sin(a) * out_ * share * push + 0.1f) + Vector3.down * down;
				}
				Vector3 inside = root + face.In * (out_ * 0.3f) + Vector3.down * (thick * 0.6f);
				for (int i = 0; i < parts; i++)
				{
					Vector3 a = Rim(i, 1f, 0f), b = Rim(i + 1, 1f, 0f), c = Rim(i, 0.94f, thick), d = Rim(i + 1, 0.94f, thick);
					stone.Three(Ground, root + Vector3.up * 0.06f, a, b, inside);
					stone.Four(Rock, a, b, d, c, inside, 0.8f);
					stone.Three(Rock, under, c, d, root + Vector3.up, 0.55f);
				}
			}
		}

		private void Teeth(in Thing thing, DungeonRandom random)
		{
			float top = rock.Roof(thing.At) + 0.5f;
			bool isle = top > thing.At.y + 6f || top < thing.At.y - 24f;
			int count = random.Range(2, 5);
			for (int i = 0; i < count; i++)
			{
				float high = i == 0 ? thing.High : thing.High * random.Range(0.2f, 0.65f), off = i == 0 ? 0f : random.Range(0.6f, 1.9f), a = random.Range(0f, 6.28f);
				Vector3 at = thing.At + new Vector3(Mathf.Cos(a) * off, 0f, Mathf.Sin(a) * off);
				at.y = isle ? thing.At.y : rock.Roof(at) + 0.45f;
				Cone(Roof, at, Vector3.down, high + 0.45f, (0.24f + 0.085f * high) * thing.Wide, random, i == 0 ? 9 : 7);
			}
		}

		/// <summary>A cone of dripstone with swellings, a little crooked.</summary>
		public void Cone(int list, Vector3 at, Vector3 way, float high, float wide, DungeonRandom random, int sides)
		{
			int rings = stone.Far ? 4 : Mathf.Clamp(4 + (int)(high * 0.9f), 5, 12), seed = random.Range(0, 9999);
			var line = new Vector3[rings];
			var widths = new float[rings];
			var bend = new Vector3(random.Range(-1f, 1f), 0f, random.Range(-1f, 1f)) * (high * 0.03f);
			for (int i = 0; i < rings; i++)
			{
				float t = (float)i / (rings - 1);
				line[i] = at + way * (high * t) + bend * (t * t);
				float swell = 0.82f + 0.36f * SculptNoise.Hash(i, 5, 5, seed);
				widths[i] = i == rings - 1 ? 0.015f : wide * (Mathf.Pow(1f - t, 0.8f) * 0.85f + 0.12f * (1f - t) + 0.03f) * (i == 0 ? 1.55f : swell);
			}
			stone.Turned(list, line, widths, sides, (t, turn) => 0.84f + 0.32f * SculptNoise.Hash((int)(turn * sides), (int)(t * 2.9f), 3, seed), 0.68f, 1f, false);
		}

		private void Spire(in Thing thing, DungeonRandom random)
		{
			int count = random.Range(2, 4);
			for (int i = 0; i < count; i++)
			{
				float high = i == 0 ? thing.High : thing.High * random.Range(0.25f, 0.7f), a = random.Range(0f, 6.28f), off = i == 0 ? 0f : random.Range(0.8f, 1.7f);
				Vector3 at = thing.At + new Vector3(Mathf.Cos(a) * off, -0.6f, Mathf.Sin(a) * off);
				Cone(Rock, at, Vector3.up, high + 0.6f, (0.5f + 0.10f * high) * thing.Wide, random, i == 0 ? 10 : 8);
			}
		}

		private void Adrift(in Thing thing, DungeonRandom random)
		{
			stone.Stone(Rock, thing.At, new Vector3(thing.High * random.Range(0.8f, 1.2f), thing.High * random.Range(0.6f, 1.3f), thing.High * random.Range(0.8f, 1.2f)), Turn(random), thing.Seed, 0.4f, true);
			for (int i = stone.Far ? 4 : random.Range(3, 7); i > 0; i--)
			{
				float a = random.Range(0f, 6.28f), off = thing.High * random.Range(1.3f, 2.3f), wide = thing.High * random.Range(0.1f, 0.34f);
				stone.Stone(Rock, thing.At + new Vector3(Mathf.Cos(a) * off, thing.High * random.Range(-1.3f, 0.9f), Mathf.Sin(a) * off), new Vector3(wide, wide * random.Range(0.7f, 1.3f), wide), Turn(random), thing.Seed + i, 0.4f);
			}
		}

		private void Boulders(in Thing thing, DungeonRandom random)
		{
			float wide = random.Range(0.35f, 0.82f) * thing.Wide;
			Vector3 at = thing.At;
			at.y = rock.Ground(at);
			var half = new Vector3(wide, wide * random.Range(0.6f, 1.05f), wide * random.Range(0.8f, 1.1f));
			stone.Stone(Rock, at + Vector3.up * (half.y * 0.45f), half, Turn(random), thing.Seed, 0.34f);
			if (wide > 0.45f)
			{
				stone.Stop(at - Vector3.up * 0.2f, half.y * 1.35f + 0.2f, wide * 0.85f, 6, random.Range(0f, 60f));
			}
			for (int i = stone.Far ? 0 : random.Range(2, 5); i > 0; i--)
			{
				float a = random.Range(0f, 6.28f), off = wide * random.Range(1f, 1.5f), small = wide * random.Range(0.14f, 0.36f);
				Vector3 beside = at + new Vector3(Mathf.Cos(a) * off, 0f, Mathf.Sin(a) * off) - thing.Way * 0.1f;
				stone.Stone(Rock, beside + Vector3.up * (small * 0.4f), new Vector3(small, small * 0.8f, small), Turn(random), thing.Seed + i, 0.36f);
			}
		}

		// ── What grows ────────────────────────────────────────────────

		private void Crystals(in Thing thing, DungeonRandom random)
		{
			Vector3 at = thing.At, way = thing.Way;
			if (way.y < -0.9f)
			{
				at.y = rock.Roof(at) + 0.5f;
			}
			else if (Mathf.Abs(way.x) + Mathf.Abs(way.z) > 0.5f)
			{
				// Out of the cliff, wherever that really is.
				foreach (AreaSites.Wall wall in sites.Walls)
				{
					if (wall.X == Mathf.FloorToInt(at.x / Size) && wall.Z == Mathf.FloorToInt(at.z / Size) && Vector3.Dot(Sides.Out(wall.Side), way) < -0.4f && at.y >= wall.Low * Storey - 0.5f && at.y <= (wall.High + 1) * Storey)
					{
						var face = new Face(wall);
						float along = Vector3.Dot(at - face.Foot, face.Right), up = at.y - face.Foot.y, depth = rock.Depth(wall, along, Mathf.Max(0.4f, up));
						at = face.At(along, up, depth - 0.25f);
						if (wall.Walk && depth > 1.6f)
						{
							at.y += 2.8f;
						}
						break;
					}
				}
			}
			Cluster(at, way, thing.High, thing.Wide, random, random.Range(5, 9));
		}

		/// <summary>Crystals that fan out of one place, the middle one the longest.</summary>
		public void Cluster(Vector3 at, Vector3 way, float high, float size, DungeonRandom random, int count)
		{
			Vector3 side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(way, side);
			Color colour = Magic;
			for (int i = 0; i < count; i++)
			{
				float a = Mathf.PI * 2f * (i + random.Range(-0.3f, 0.3f)) / Mathf.Max(1, count - 1), lean = i == 0 ? random.Range(0f, 0.12f) : random.Range(0.25f, 0.85f), length = high * (i == 0 ? 1f : random.Range(0.28f, 0.75f)), wide = length * random.Range(0.075f, 0.12f) * Mathf.Sqrt(size);
				Vector3 out_ = side * Mathf.Cos(a) + up * Mathf.Sin(a);
				// Not two are of quite the same colour.
				Color own = Color.Lerp(colour, new Color(colour.g, colour.b, colour.r), random.Range(0f, 0.13f));
				Clear.Colour = Of(own, random.Range(0.75f, 1.15f), 1f);
				Clear.Crystal(at + out_ * (i == 0 ? 0f : wide * 1.6f) - way * 0.3f, way + out_ * lean, length + 0.3f, Mathf.Max(0.06f, wide), random.Range(0f, 60f));
			}
		}

		private void Roots(in Thing thing, DungeonRandom random)
		{
			float top = rock.Roof(thing.At);
			Vector3 at = thing.At;
			at.y = Mathf.Abs(top - at.y) < 8f ? top + 0.6f : at.y;
			int count = random.Range(2, 4);
			for (int i = 0; i < count; i++)
			{
				Branch(Wood, at + new Vector3(random.Range(-0.6f, 0.6f), 0f, random.Range(-0.6f, 0.6f)), (Vector3.down + new Vector3(random.Range(-0.35f, 0.35f), 0f, random.Range(-0.35f, 0.35f))).normalized, thing.High * (i == 0 ? 1f : random.Range(0.45f, 0.85f)), random.Range(0.26f, 0.5f) * thing.Wide, random, 1, Vector3.down);
			}
		}

		/// <summary>A root or a bough that winds its way and splits; what it leans towards is where it wants to go.</summary>
		public void Branch(int list, Vector3 at, Vector3 way, float length, float wide, DungeonRandom random, int splits, Vector3 leans, float thin = 0.12f)
		{
			int rings = stone.Far ? 5 : Mathf.Clamp((int)(length / 1.3f) + 3, 5, 18), seed = random.Range(0, 9999), sides = wide > 0.8f ? 10 : wide > 0.3f ? 8 : 6;
			var line = new Vector3[rings];
			var widths = new float[rings];
			float step = length / (rings - 1);
			line[0] = at;
			for (int i = 0; i < rings; i++)
			{
				float t = (float)i / (rings - 1);
				widths[i] = Mathf.Max(0.02f, wide * Mathf.Lerp(1f, thin, Mathf.Pow(t, 0.85f)) * (0.88f + 0.24f * SculptNoise.Hash(i, 1, 1, seed)));
				if (i == 0)
				{
					continue;
				}
				way = (way + new Vector3(random.Range(-1f, 1f), random.Range(-0.7f, 0.7f), random.Range(-1f, 1f)) * 0.27f + leans * 0.16f).normalized;
				line[i] = line[i - 1] + way * step;
				if (splits > 0 && i > 1 && i < rings - 1 && random.Chance(0.36f))
				{
					Vector3 aside = Vector3.Cross(way, new Vector3(random.Range(-1f, 1f), random.Range(-1f, 1f), random.Range(-1f, 1f))).normalized;
					Branch(list, line[i], (way + aside * random.Range(0.6f, 1.1f)).normalized, (length - i * step) * random.Range(0.4f, 0.8f), widths[i] * 0.62f, random, splits - 1, leans, thin);
				}
			}
			stone.Turned(list, line, widths, sides, (t, turn) => 0.86f + 0.28f * SculptNoise.Hash((int)(turn * sides), 4, 4, seed), 0.8f, 1f, false);
		}

		private void Strands(in Thing thing, DungeonRandom random)
		{
			float top = rock.Roof(thing.At);
			float y = Mathf.Abs(top - thing.At.y) < 8f ? top + 0.3f : thing.At.y;
			for (int i = stone.Far ? 3 : random.Range(4, 8); i > 0; i--)
			{
				float high = thing.High * random.Range(0.3f, 1f), sway = random.Range(-0.35f, 0.35f);
				var at = new Vector3(thing.At.x + random.Range(-1.6f, 1.6f), y, thing.At.z + random.Range(-1.6f, 1.6f));
				int rings = stone.Far ? 3 : 6;
				var line = new Vector3[rings];
				var widths = new float[rings];
				for (int r = 0; r < rings; r++)
				{
					float t = (float)r / (rings - 1);
					line[r] = at + new Vector3(Mathf.Sin(t * 5f + i) * sway, -high * t, Mathf.Cos(t * 4f + i) * sway);
					widths[r] = (0.055f - 0.03f * t) * thing.Wide;
				}
				stone.Turned(Wood, line, widths, 4, null, 0.8f, 1f, false);
				// Leaves, or whatever sits on it, in whorls.
				for (float down = 0.6f; !stone.Far && down < high - 0.2f; down += random.Range(0.5f, 1f))
				{
					float t = down / high, a = random.Range(0f, 6.28f), leaf = random.Range(0.12f, 0.24f) * thing.Wide;
					Vector3 on = at + new Vector3(Mathf.Sin(t * 5f + i) * sway, -down, Mathf.Cos(t * 4f + i) * sway), out_ = new Vector3(Mathf.Cos(a), -0.4f, Mathf.Sin(a)), side = new Vector3(-out_.z, 0f, out_.x) * (leaf * 0.5f);
					stone.Four(Ground, on, on + out_ * leaf + side, on + out_ * (leaf * 2f), on + out_ * leaf - side, on - Vector3.up);
					stone.Four(Ground, on, on + out_ * leaf + side, on + out_ * (leaf * 2f), on + out_ * leaf - side, on + Vector3.up, 0.7f, 0.7f);
				}
			}
		}

		private void Fungus(in Thing thing, DungeonRandom random)
		{
			int count = thing.High > 4f ? random.Range(1, 3) : random.Range(3, 6);
			Color colour = Magic;
			for (int i = 0; i < count; i++)
			{
				float high = thing.High * (i == 0 ? 1f : random.Range(0.35f, 0.75f)), a = random.Range(0f, 6.28f), off = i == 0 ? 0f : random.Range(0.3f, 0.7f) + high * 0.12f, cap = high * random.Range(0.26f, 0.42f);
				Vector3 at = thing.At + new Vector3(Mathf.Cos(a) * off, 0f, Mathf.Sin(a) * off);
				if (at.y > Bottom + 0.5f)
				{
					at.y = rock.Ground(at);
				}
				at.y -= 0.15f;
				var bend = new Vector3(random.Range(-0.12f, 0.12f), 0f, random.Range(-0.12f, 0.12f)) * high;
				const int Rings = 6;
				var line = new Vector3[Rings];
				var widths = new float[Rings];
				for (int r = 0; r < Rings; r++)
				{
					float t = (float)r / (Rings - 1);
					line[r] = at + Vector3.up * (high * t) + bend * (t * t);
					widths[r] = high * Mathf.Lerp(0.085f, 0.045f, t) * (r == 0 ? 1.4f : 1f);
				}
				stone.Turned(Trim, line, widths, 8);
				Vector3 head = line[Rings - 1];
				int seed = thing.Seed + i * 7;
				// The cap: rock-dark with a rim that shines, and gills of light under it.
				stone.Lathe(Roof, head - Vector3.up * (cap * 0.16f), 14, new[] { new Vector2(0f, cap), new Vector2(cap * 0.13f, cap * 1.02f), new Vector2(cap * 0.36f, cap * 0.82f), new Vector2(cap * 0.55f, cap * 0.5f), new Vector2(cap * 0.64f, cap * 0.18f), new Vector2(cap * 0.65f, 0.01f) }, (t, turn) => 0.95f + 0.1f * SculptNoise.Hash((int)(turn * 14f), 2, 2, seed), 1f);
				const int Gills = 18;
				Lit.Colour = Of(colour, 0.85f, 1f);
				for (int g = 0; g < Gills; g++)
				{
					float b = Mathf.PI * 2f * g / Gills;
					var out_ = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
					var side = new Vector3(-out_.z, 0f, out_.x) * (cap * 0.11f);
					Vector3 inner = head + out_ * (cap * 0.12f) - Vector3.up * (cap * 0.05f), outer = head + out_ * (cap * 0.94f) - Vector3.up * (cap * 0.19f);
					Lit.Four(inner - side * 0.2f, outer - side, outer + side, inner + side * 0.2f, head + Vector3.up, 1f, 0.35f);
				}
				Lit.Colour = Of(colour, 1.1f, 1f);
				for (int s = 0; s < 7; s++)
				{
					float b = random.Range(0f, 6.28f), r = random.Range(0.25f, 0.8f), spot = cap * random.Range(0.03f, 0.075f);
					Lit.Ball(head + new Vector3(Mathf.Cos(b) * r * cap, cap * (0.62f - 0.62f * r * r) - cap * 0.04f, Mathf.Sin(b) * r * cap), spot, 6);
				}
			}
		}

		private void Ribs(in Thing thing, DungeonRandom random)
		{
			// A cage of ribs that rises out of the depth, the spine along the way it faces.
			Vector3 along = Quaternion.Euler(0f, Turn(random), 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, along);
			float high = Mathf.Min(thing.High - 4f, 13f * thing.Wide), wide = Mathf.Min(high * 0.42f, 6.4f);
			int pairs = random.Range(4, 6);
			for (int i = 0; i < pairs; i++)
			{
				float t = (i + 0.5f) / pairs * 2f - 1f, tall = high * (1f - 0.38f * t * t) * random.Range(0.9f, 1f);
				for (int hand = -1; hand <= 1; hand += 2)
				{
					bool broken = random.Chance(0.25f);
					int rings = stone.Far ? 6 : 12;
					var line = new Vector3[rings];
					var widths = new float[rings];
					for (int r = 0; r < rings; r++)
					{
						float u = (float)r / (rings - 1) * (broken ? random.Range(0.45f, 0.5f) : 1f), a = Mathf.Lerp(-0.25f, 1.25f, u) * Mathf.PI * 0.5f;
						line[r] = thing.At + along * (t * wide * 1.15f + u * 0.9f) + side * (hand * wide * (0.32f + 0.7f * Mathf.Cos(a - 0.35f))) + Vector3.up * (tall * Mathf.Max(-0.1f, Mathf.Sin(Mathf.Clamp(a, -0.4f, 1.5f))) - 0.6f);
						widths[r] = Mathf.Lerp(0.55f, broken ? 0.4f : 0.1f, (float)r / (rings - 1)) * thing.Wide * (high / 13f);
					}
					stone.Turned(Trim, line, widths, 8, (v, turn) => 1f + 0.22f * Mathf.Cos(turn * Mathf.PI * 4f), 0.7f);
				}
			}
		}

		// ── What falls, and light ─────────────────────────────────────

		private void Falls(in Thing thing, DungeonRandom random)
		{
			var face = new Face(thing.Wall);
			float up = thing.At.y - face.Foot.y, depth = rock.Depth(thing.Wall, 0f, up);
			Vector3 lip = face.At(0f, up, depth - 0.3f);
			// Nothing of the cliff may stand out through it.
			float farthest = depth;
			for (float down = 1f; down < up; down += 2f)
			{
				farthest = Mathf.Max(farthest, rock.Depth(thing.Wall, 0f, up - down));
			}
			lip += face.In * Mathf.Max(0f, farthest - depth - 0.2f);
			Pour(lip, face.In, thing.High, thing.Wide, thing.Seed);
			for (int hand = -1; hand <= 1; hand += 2)
			{
				float wide = random.Range(0.5f, 0.85f);
				stone.Stone(Rock, lip + face.Right * (hand * (thing.Wide * 0.5f + wide * 0.45f)) - Vector3.up * 0.1f - face.In * 0.15f, new Vector3(wide, wide * random.Range(0.6f, 0.9f), wide * 1.2f), Turn(random), thing.Seed + hand, 0.35f);
			}
			stone.Stone(Rock, lip - Vector3.up * 0.65f - face.In * 0.45f, new Vector3(thing.Wide * 0.55f, 0.5f, 0.9f), face.Turn.eulerAngles.y, thing.Seed + 5, 0.22f);
		}

		/// <summary>Whatever falls here, from a lip down.</summary>
		public void Pour(Vector3 lip, Vector3 out_, float down, float wide, int seed)
		{
			FallKind kind = FallOf(Design);
			Color colour;
			switch (kind)
			{
				case FallKind.Lava: colour = new Color(1f, 1f, 1f); break;
				case FallKind.Water: colour = new Color(0.42f, 0.56f, 0.62f); break;
				case FallKind.Sand: colour = new Color(0.62f, 0.47f, 0.26f); break;
				case FallKind.Mist: colour = Design.Air.Mist * 1.6f; break;
				default: colour = Design.Deep.maxColorComponent > 0f ? Design.Deep * 2.6f : Magic * 1.7f; break;
			}
			bool solid = kind == FallKind.Lava || kind == FallKind.Sand;
			GlowMesh into = solid ? Pours : Air;
			// w: of what stands in the air the shader has to know the kind too: over 1 it is what falls, and how much of it is seen.
			into.Colour = new Vector4(colour.r, colour.g, colour.b, solid ? (kind == FallKind.Lava ? 1f : 0f) : kind == FallKind.Mist ? 1.45f : 1.8f);
			into.Fall(lip, out_, down, wide, seed);
			if (kind == FallKind.Water || kind == FallKind.Mist)
			{
				// Spray at its foot.
				Vector3 foot = lip + out_ * 1.6f + Vector3.down * down;
				Air.Colour = new Vector4(colour.r, colour.g, colour.b, 0.5f);
				Air.Beam(foot - Vector3.up * 0.3f, foot + Vector3.up * Mathf.Min(5f, down * 0.35f), wide * 0.9f, wide * 1.5f, 3);
			}
		}

		/// <summary>A break in the roof with the day in it, and the light that falls through.</summary>
		private void Beam(in Thing thing, DungeonRandom random)
		{
			Color colour = Design.Air.Over;
			float bright = colour.maxColorComponent > 0f ? 1f / colour.maxColorComponent : 1f, wide = thing.Wide * 0.75f;
			Vector3 at = thing.At;
			at.y = rock.Roof(at) - 0.12f;
			const int Parts = 11;
			Vector3 Rim(int i, float share)
			{
				float a = Mathf.PI * 2f * (i % Parts) / Parts;
				return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (wide * share * (0.7f + 0.6f * SculptNoise.Hash(i % Parts, 6, 2, salt + thingSeed)));
			}
			thingSeed = thing.Seed;
			Lit.Colour = new Vector4(colour.r * bright * 2.6f + 0.4f, colour.g * bright * 2.6f + 0.4f, colour.b * bright * 2.6f + 0.4f, 1f);
			int hub = Lit.Point(at, Vector3.down, Vector2.zero);
			for (int i = 0; i <= Parts; i++)
			{
				Lit.Point(at + Rim(i, 1f), Vector3.down, Vector2.zero, 0.7f);
				if (i > 0)
				{
					Lit.Three(hub, hub + i, hub + i + 1);
				}
			}
			for (int i = 0; i < Parts; i++)
			{
				// The broken edge, thick enough to be seen as one.
				float half = wide * random.Range(0.2f, 0.34f);
				stone.Stone(Roof, at + Rim(i, 1.12f) + Vector3.up * 0.15f, new Vector3(half, half * random.Range(0.7f, 1.3f), half), Turn(random), thing.Seed + i, 0.4f);
			}
			Air.Colour = new Vector4(colour.r * bright, colour.g * bright, colour.b * bright, 0.2f);
			Air.Beam(at, at + thing.Way * thing.High, wide * 0.8f, thing.Wide * 1.8f, 4);
		}

		private int thingSeed;

		/// <summary>Hoops of signs one in another, each turning its own way.</summary>
		public void Hoops(Vector3 middle, float wide, int seed, float bright)
		{
			var random = new DungeonRandom(DungeonRandom.Mix((ulong)(uint)seed, 0x77UL));
			for (int i = 0; i < 3; i++)
			{
				Quaternion turn = Quaternion.Euler(random.Range(-50f, 50f) * i, Turn(random), random.Range(-50f, 50f) * i);
				Vector3 axis = turn * Vector3.up;
				Lit.Pivot = new Vector4(middle.x, middle.y, middle.z, (i & 1) == 0 ? 3 - i : -4);
				Lit.Axis = new Vector4(axis.x, axis.y, axis.z, 0.35f);
				Lit.Colour = Of(Magic, bright, 1f);
				float at = wide * (1f - 0.22f * i);
				Lit.Hoop(middle, turn, at, 0.10f * wide / 4f + 0.05f, 0.05f, 48);
				Lit.Hoop(middle, turn, at - 0.34f, 0.32f, 0.04f, 60, 0.42f, seed + i);
			}
			Lit.Still();
		}
	}
}
