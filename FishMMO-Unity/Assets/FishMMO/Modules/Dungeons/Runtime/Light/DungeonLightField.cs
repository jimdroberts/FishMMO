using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How a kit's rooms take light.</summary>
	public struct DungeonGlow
	{
		/// <summary>The light in the darkest corner.</summary>
		public Vector3 Ambient;
		/// <summary>The share of the light the walls throw back.</summary>
		public float Bounce;
		/// <summary>How much its fires waver, 0..1.</summary>
		public float Flicker;
	}

	/// <summary>
	/// Where a dungeon's light goes, worked out once from its plan and its fires and then read by the shaders for every pixel:
	/// a table of the lights, for each cell the few lights that can be seen from anywhere in it, what stands on each side of
	/// each cell, and a coarse grid of the light the walls throw back and of the open sky.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Light never passes a wall.</b> A cell's list names the lights some point of it can see. A light all of the cell sees is
	/// marked so and costs the shader nothing more; for the others the shader walks the grid from the pixel to the light
	/// (<see cref="Clear"/>, line for line FishDungeonField.hlsl's FishDungeonClear) and finds the doorway's shape on the floor.
	/// Change both together.
	/// </para>
	/// <para>
	/// <b>Soft where it ends.</b> A flame has a size, so an opening's edge is as soft as the flame is wide seen from there, and the
	/// light is gone just before the wall the opening is in: no step anywhere, at a cell's side either.
	/// </para>
	/// <para>Plain arithmetic and no engine calls, so it runs in a console and in a test. Positions are the dungeon's own metres from the grid's corner, however large it is built.</para>
	/// </remarks>
	public sealed class DungeonLightField
	{
		/// <summary>The most lights a cell lists. Twins of FishDungeonField.hlsl.</summary>
		public const int PerCell = 8;
		/// <summary>The most fires that give light. A castle with its forges and mines has some two thousand; the table is only as long as there are.</summary>
		public const int MaxLights = 4096;
		/// <summary>Kept for a cell so a light that is let in later has somewhere to go; the faintest past <see cref="PerCell"/> are added to the grid.</summary>
		private const int Kept = 20;
		private const float Size = DungeonPlan.CellSize, Half = Size * 0.5f, Node = Size * 0.5f;
		/// <summary>How bright a flame of <see cref="TorchReach"/> is one metre away.</summary>
		public const float FlameStrength = 7.5f;
		public const float TorchReach = 11f;
		/// <summary>How wide a flame counts for the softness of its shadows, metres, and the least softness.</summary>
		public const float FlameWidth = 0.26f, LeastSoft = 0.03f;
		/// <summary>The part of a flame's light that a surface in no particular attitude takes.</summary>
		private const float MeanFacing = 0.4f;
		private const int SkyRays = 32;
		private const float SkyReach = 45f;

		// What a side's byte holds: its kind in the low three bits, then whether a post stands at its right and left end (looking
		// out), whether the slab over the cell ends there, and two flags of the cell as a whole: on the last side how many quarters
		// of a storey its floor is raised. The last three kinds are open ones with a pier up to the ceiling at an end or at both.
		public const int Closed = 0, Open = 1, Arch = 2, Door = 3, View = 4, PierRight = 5, PierLeft = 6, PierBoth = 7;
		// A door has no posts of its own to tell of: with the first of their flags it is a barred opening from the waist up.
		private const int KindMask = 7, PostRight = 8, PostLeft = 16, Rim = 32, FlagA = 64, FlagB = 128, Barred = PostRight;

		public struct Light
		{
			public Vector3 Position;
			public float Reach;
			/// <summary>Its colour times its strength.</summary>
			public Vector3 Colour;
			/// <summary>Where in its flicker it is, radians, and how much it wavers.</summary>
			public float Phase, Flicker;
			/// <summary>Whether it is seen itself from afar, and not only what it falls on.</summary>
			public bool Seen;
			public bool On;
		}

		/// <summary>One light of a cell's, in four bytes: a great cavern has some hundred thousand cells with twenty each.</summary>
		private readonly struct Entry
		{
			private readonly short light;
			/// <summary>How much of it the cell gets: grows with it, and no more than that.</summary>
			public readonly ushort Score;

			public Entry(int light, bool whole, ushort score)
			{
				this.light = (short)(whole ? light : ~light);
				Score = score;
			}

			public int Light => light < 0 ? ~light : light;
			/// <summary>Whether all of the cell sees it.</summary>
			public bool Whole => light >= 0;
		}

		public readonly DungeonPlan Plan;
		public readonly int SizeX, SizeY, SizeZ;
		private readonly Light[] lights;
		private readonly DungeonGlow[] glows;
		private readonly DungeonGlow?[] own;
		private readonly DungeonShapes shapes;
		private readonly byte[] sides;
		/// <summary>For every cell of the grid its number among those that are any use, or -1 for rock; and the other way about. All that follows is kept for the first only.</summary>
		private readonly int[] numbers, places;
		/// <summary>Every cell's lights, strongest first, one cell's after another's: where they begin, how many there are and how many there is room for.</summary>
		private Entry[] entries;
		private readonly int[] firsts;
		private int entered;
		private readonly byte[] counts, rooms;
		private readonly bool[] stale;
		private readonly List<int> gone = new List<int>();
		// Light in four bytes (Packed), eight nodes to a cell: what falls there, and all of it with what the walls throw back.
		private readonly uint[] glow;
		/// <summary>The first of the two for the few cells some fire reaches; null for the others.</summary>
		private readonly uint[][] direct;
		/// <summary>The part of it that the lists had no room for, of the few cells that see so many.</summary>
		private readonly Dictionary<int, uint[]> tails = new Dictionary<int, uint[]>();
		/// <summary>How much of the light of a cell comes from below, over that from above: 0 for no telling, else 1 for all from above to 255 for all from below.</summary>
		private readonly byte[] lean;
		/// <summary>The open sky at every node, or null where there is none.</summary>
		private byte[] sky;
		private readonly AreaWash[] washes;
		/// <summary>The cells changed since <see cref="Clean"/>.</summary>
		private Cell low, high;
		private readonly bool[] canSeeSky;
		private readonly Vector3[] sphere = new Vector3[SkyRays];

		/// <summary>How many cells see more lights than a list holds: those past the eighth went into the grid.</summary>
		public int Crowded
		{
			get
			{
				int n = 0;
				foreach (byte count in counts)
				{
					n += count > PerCell ? 1 : 0;
				}
				return n;
			}
		}
		/// <summary>True when the arrays read by the shader have changed since <see cref="Clean"/>.</summary>
		public bool Changed { get; private set; }
		/// <summary>True when they are laid out in another way than before: then all of them are to be written (<see cref="WriteLists"/>, <see cref="WriteGrid"/>).</summary>
		public bool Anew { get; private set; }
		/// <summary>The cells a door of which has moved.</summary>
		private readonly List<int> swung = new List<int>();
		/// <summary>The numbers of the cells in use and the other way about, for whoever keeps something for each (<see cref="DungeonSight"/>).</summary>
		internal int[] Numbers => numbers;
		internal int[] Places => places;

		public void Clean()
		{
			Changed = false;
			Anew = false;
			swung.Clear();
			low = new Cell(SizeX, SizeY, SizeZ);
			high = new Cell(-1, -1, -1);
		}

		private void Change(Cell from, Cell to)
		{
			Changed = true;
			low = new Cell(Math.Min(low.X, from.X), Math.Min(low.Y, from.Y), Math.Min(low.Z, from.Z));
			high = new Cell(Math.Max(high.X, to.X), Math.Max(high.Y, to.Y), Math.Max(high.Z, to.Z));
		}

		public IReadOnlyList<Light> Lights => lights;

		/// <summary>How much memory its tables take.</summary>
		public long Bytes => sides.Length + (numbers.Length + places.Length + firsts.Length + entries.Length + records.Length + tiles.Length + slots.Length + tilePlaces.Count * 12L) * 4L + counts.Length * 3L + glow.Length * 4L + (direct.Length + Lit * 7L) * 8L + tails.Count * 88L + lean.Length + (sky?.Length ?? 0);

#if UNITY_EDITOR
		/// <summary>What of it takes how much, for whoever weighs it.</summary>
		public string Weighed()
		{
			int dark = 0, even = 0, bare = 0;
			for (int number = 0; number < places.Length; number++)
			{
				bool none = direct[number] == null, same = true;
				for (int k = 0; k < 8; k++)
				{
					Vector3 a = Loose(glow[number * 8 + k]), b = Loose(glow[number * 8]);
					same &= (a - b).magnitude <= 0.06f * b.magnitude + 0.002f;
				}
				dark += none ? 1 : 0;
				even += same ? 1 : 0;
				bare += counts[number] == 0 ? 1 : 0;
			}
			string Mega(double bytes) => (bytes / 1048576.0).ToString("0.0");
			return $"{numbers.Length / 1000}k cells, {places.Length / 1000}k in use, {dark * 100L / places.Length}% without a fire's light, {even * 100L / places.Length}% evenly lit, {bare * 100L / places.Length}% without a list; "
				+ $"sides {Mega(sides.Length)}, numbers {Mega((numbers.Length + places.Length) * 4.0)}, entries {Mega(entries.Length * 4.0 + (firsts.Length + records.Length) * 4.0 + counts.Length * 3.0)}, fires' light {Mega((direct.Length + Lit * 7.0) * 8.0)}, all light {Mega(glow.Length * 4.0)}, sky {Mega(sky?.Length ?? 0)}, "
				+ $"lists' texture {Mega((double)ListWidth * ListHeight * 4.0)}, grid's {Mega((double)GridWidth * GridHeight * 8.0)} MB for {tilePlaces.Count} tiles in {slots.Length} places, {tails.Count} tails";
		}
#endif

		/// <summary>How many cells some fire reaches.</summary>
		private int Lit
		{
			get
			{
				int n = 0;
				foreach (uint[] nodes in direct)
				{
					n += nodes != null ? 1 : 0;
				}
				return n;
			}
		}

		/// <param name="spaceGlow">For a space that takes light in its own way, whatever its kit.</param>
		/// <param name="spaceWash">For a great area, the light through the whole of it.</param>
		public DungeonLightField(DungeonPlan plan, IReadOnlyList<DungeonFlame> flames, Func<int, DungeonGlow> kitGlow, Func<int, DungeonGlow?> spaceGlow = null, Func<int, AreaWash> spaceWash = null)
		{
			Plan = plan;
			shapes = new DungeonShapes(plan);
			SizeX = plan.SizeX;
			SizeY = plan.SizeY;
			SizeZ = plan.SizeZ;
			int cells = SizeX * SizeY * SizeZ, kits = 1;
			foreach (DungeonSpace space in plan.Spaces)
			{
				kits = Math.Max(kits, space.Kit + 1);
			}
			foreach (KeyValuePair<Cell, int> other in plan.OtherKits)
			{
				kits = Math.Max(kits, other.Value + 1);
			}
			glows = new DungeonGlow[kits];
			for (int i = 0; i < kits; i++)
			{
				glows[i] = kitGlow != null ? kitGlow(i) : Plain;
			}
			own = new DungeonGlow?[plan.Spaces.Count];
			for (int i = 0; i < own.Length && spaceGlow != null; i++)
			{
				own[i] = spaceGlow(i);
			}
			sides = new byte[cells * 4];
			numbers = new int[cells];
			int used = 0;
			for (int i = 0; i < cells; i++)
			{
				numbers[i] = Used(CellAt(i)) ? used++ : -1;
			}
			places = new int[used];
			for (int i = 0; i < cells; i++)
			{
				if (numbers[i] >= 0)
				{
					places[numbers[i]] = i;
				}
			}
			entries = new Entry[used * 4];
			firsts = new int[used];
			counts = new byte[used];
			rooms = new byte[used];
			stale = new bool[used];
			direct = new uint[used][];
			glow = new uint[used * 8];
			lean = new byte[used];
			canSeeSky = new bool[Math.Max(1, plan.Spaces.Count)];
			washes = new AreaWash[plan.Spaces.Count];
			for (int i = 0; i < washes.Length && spaceWash != null; i++)
			{
				washes[i] = spaceWash(i);
			}
			Clean();
			lights = new Light[Math.Min(MaxLights, flames.Count)];
			for (int i = 0; i < lights.Length; i++)
			{
				DungeonFlame flame = flames[i];
				float strength = FlameStrength * (flame.Reach * flame.Reach / (TorchReach * TorchReach));
				lights[i] = new Light
				{
					Position = flame.Position,
					Reach = flame.Reach,
					Colour = new Vector3(flame.Colour.r, flame.Colour.g, flame.Colour.b) * strength,
					// Its own by its place, so no two neighbours waver together and every client sees the same.
					Phase = Frac(flame.Position.x * 0.377f + flame.Position.y * 0.713f + flame.Position.z * 0.531f + i * 0.618034f) * 6.2831853f,
					// What glows heaves; it does not waver.
					Seen = !flame.Glow || flame.Lamp,
					Flicker = flame.Glow ? 0.12f : GlowOf(CellOf(flame.Position)).Flicker,
					On = true,
				};
			}
			for (int i = 0; i < SkyRays; i++)
			{
				float y = 1f - 2f * (i + 0.5f) / SkyRays, r = (float)Math.Sqrt(1f - y * y), t = i * 2.39996323f;
				sphere[i] = new Vector3((float)Math.Cos(t) * r, y, (float)Math.Sin(t) * r);
			}
		}

		private DungeonGlow GlowOf(Cell c)
		{
			int space = Plan[c].Space;
			return space >= 0 && space < own.Length && own[space] is DungeonGlow its ? its : glows[Math.Max(0, Math.Min(glows.Length - 1, Plan.KitAt(c)))];
		}

		/// <summary>A plain stone kit's.</summary>
		public static DungeonGlow Plain => new DungeonGlow { Ambient = new Vector3(0.13f, 0.115f, 0.11f), Bounce = 0.42f, Flicker = 0.35f };

		// ── The work ──────────────────────────────────────────────────

		/// <summary>Works everything out, a slice of a millisecond or so a step, so a caller can spread it over frames.</summary>
		public IEnumerator<int> Build()
		{
			for (int y = 0; y < SizeY; y++)
			{
				for (int z = 0; z < SizeZ; z++)
				{
					for (int x = 0; x < SizeX; x++)
					{
						Survey(new Cell(x, y, z));
					}
				}
			}
			SkySpaces();
			yield return 0;
			for (int i = 0; i < lights.Length; i++)
			{
				Cast(i);
				if ((i & 3) == 3)
				{
					yield return 1;
				}
			}
			gone.Clear();
			for (int number = 0; number < places.Length; number++)
			{
				Gather(number);
				if ((number & 255) == 255)
				{
					yield return 2;
				}
			}
			if (Array.IndexOf(canSeeSky, true) >= 0)
			{
				sky = new byte[places.Length * 8];
				for (int number = 0; number < places.Length; number++)
				{
					Sky(number);
					if ((number & 255) == 255)
					{
						yield return 3;
					}
				}
			}
			// Block by block: the numbers that are worked with are three times as large as those that are kept.
			for (int y = 0; y < SizeY; y += Block)
			{
				for (int z = 0; z < SizeZ; z += Block)
				{
					for (int x = 0; x < SizeX; x += Block)
					{
						Spread(new Cell(x, y, z), new Cell(x + Block - 1, y + Block - 1, z + Block - 1));
						yield return 4;
					}
				}
			}
			worked = workedInto = null;
			Tidy();
			Lay();
			for (IEnumerator<int> sharing = Share(); sharing.MoveNext();)
			{
				yield return 5;
			}
		}

		private const int Block = 24;

		/// <summary>All of it at once.</summary>
		public void BuildNow()
		{
			for (IEnumerator<int> work = Build(); work.MoveNext();)
			{
			}
		}

		/// <summary>Lights a fire or puts it out.</summary>
		public void SetLight(int index, bool on)
		{
			if (index < 0 || index >= lights.Length || lights[index].On == on)
			{
				return;
			}
			lights[index].On = on;
			ForCells(lights[index], c =>
			{
				if (Holds(numbers[Index(c)], index))
				{
					Spoil(numbers[Index(c)]);
				}
			});
			Again();
		}

		private void Spoil(int number)
		{
			if (!stale[number])
			{
				stale[number] = true;
				gone.Add(number);
			}
		}

		/// <summary>Works out again what was spoilt, and the light round it.</summary>
		private void Again()
		{
			if (gone.Count == 0)
			{
				return;
			}
			Cell from = CellAt(places[gone[0]]), to = from;
			foreach (int number in gone)
			{
				Cell c = CellAt(places[number]);
				from = new Cell(Math.Min(from.X, c.X), Math.Min(from.Y, c.Y), Math.Min(from.Z, c.Z));
				to = new Cell(Math.Max(to.X, c.X), Math.Max(to.Y, c.Y), Math.Max(to.Z, c.Z));
				Gather(number);
				if (records != null && counts[number] > 0 && records[number] == 0)
				{
					// Light where there was none: a place in the lists of its own, while there are any left.
					if (recorded < recordRoom)
					{
						records[number] = ++recorded;
					}
					else
					{
						Lay();
					}
				}
			}
			gone.Clear();
			Spread(from.Offset(-Reaches, -Reaches, -Reaches), to.Offset(Reaches, Reaches, Reaches));
			worked = workedInto = null;
		}

		/// <summary>Opens or shuts the door on a side. Only the cells its light falls in are worked out again.</summary>
		public void SetDoor(Cell cell, int side, bool open)
		{
			int kind = open ? Door : Closed;
			if (!Plan.Inside(cell) || !Plan.Inside(cell.Step(side)) || (sides[Index(cell) * 4 + side] & KindMask) == kind)
			{
				return;
			}
			int here = Index(cell) * 4 + side, there = Index(cell.Step(side)) * 4 + Sides.Back(side);
			sides[here] = (byte)(sides[here] & ~KindMask | kind);
			sides[there] = (byte)(sides[there] & ~KindMask | kind);
			swung.Add(Index(cell));
			swung.Add(Index(cell.Step(side)));
			Vector3 middle = DungeonPlan.World(cell) + Sides.Out(side) * Half + new Vector3(0f, 1.5f, 0f);
			for (int i = 0; i < lights.Length; i++)
			{
				if ((lights[i].Position - middle).sqrMagnitude < (lights[i].Reach + 2f) * (lights[i].Reach + 2f))
				{
					Cast(i);
				}
			}
			// The door itself, whether any light went through it or not.
			Spoil(numbers[Index(cell)]);
			Again();
		}

		// ── The sides ─────────────────────────────────────────────────

		private int Index(Cell c) => (c.Y * SizeZ + c.Z) * SizeX + c.X;

		private Cell CellAt(int index) => new Cell(index % SizeX, index / (SizeX * SizeZ), index / SizeX % SizeZ);

		public static Cell CellOf(Vector3 p) => new Cell(Floor(p.x / Size), Floor(p.y / Size), Floor(p.z / Size));

		private static int Floor(float v) => (int)Math.Floor(v);

		private static float Frac(float v) => v - (float)Math.Floor(v);

		private static int KindOf(EdgeKind kind)
		{
			switch (kind)
			{
				case EdgeKind.Open:
				case EdgeKind.Rail:
				case EdgeKind.Ledge:
				case EdgeKind.Low:
					return Open;
				case EdgeKind.Arch:
					return Arch;
				case EdgeKind.Window:
					return Door;
				case EdgeKind.Vista:
					return View;
				default:
					return Closed;
			}
		}

		/// <summary>Whether nothing but a post or a pier at its ends is on a side.</summary>
		private static bool IsOpen(int kind) => kind == Open || kind > View;

		private bool Used(Cell c) => Plan[c].Use != CellUse.Empty;

		private bool OpenUp(Cell c)
		{
			CellUse up = Plan[c.Up()].Use;
			return up == CellUse.Air || up == CellUse.StairAir || up == CellUse.Hole;
		}

		/// <summary>Whether nothing but the sky is over a cell.</summary>
		private bool UnderSky(Cell c)
		{
			// The cell's own form: a corridor may come out into the open halfway along.
			return Used(c) && Plan.FormAt(c) == SpaceForm.Open && !Used(c.Up());
		}

		/// <summary>Whether a wall of any kind stands on the side between two cells.</summary>
		private bool Walled(Cell c, int side)
		{
			if (!Used(c))
			{
				c = c.Step(side);
				side = Sides.Back(side);
			}
			return Used(c) && KindOf(Plan[c][side]) != Open;
		}

		private void Survey(Cell c)
		{
			if (!Used(c))
			{
				return;
			}
			int at = Index(c) * 4;
			CellState s = Plan[c];
			bool up = OpenUp(c);
			for (int side = 0; side < 4; side++)
			{
				Cell beyond = c.Step(side);
				int kind = KindOf(s[side]);
				if (kind != View && !Used(beyond))
				{
					kind = Closed;
				}
				int value = kind;
				if (kind == Open)
				{
					bool right = shapes.TallPier(c, side, true), left = shapes.TallPier(c, side, false);
					value = right && left ? PierBoth : right ? PierRight : left ? PierLeft : Open;
					value |= Post(c, side, (side + 1) & 3) ? PostRight : 0;
					value |= Post(c, side, (side + 3) & 3) ? PostLeft : 0;
				}
				value |= kind == Door && s[side] == EdgeKind.Window ? Barred : 0;
				// The hole up through the slab ends where the next cell has a ceiling or a wall stands.
				value |= up && (kind != Open || !OpenUp(beyond)) ? Rim : 0;
				sides[at + side] = (byte)value;
			}
			sides[at] |= (byte)((up ? FlagA : 0) | (up && Plan[c.Up()].Use == CellUse.Hole ? FlagB : 0));
			// Under the air of an abyss there is nothing, and no light goes there.
			bool down = (s.Use == CellUse.Air || s.Use == CellUse.StairAir || s.Use == CellUse.Hole) && Used(c.Up(-1));
			sides[at + 1] |= (byte)((down ? FlagA : 0) | (s.Use == CellUse.Hole ? FlagB : 0));
			sides[at + 2] |= (byte)((UnderSky(c) ? FlagA : 0) | FlagB);
			// A short flight counts from its low end: it must not stand in its own light.
			int rise = DungeonPlan.IsFloor(s.Use) ? s.Rise : 0;
			sides[at + 3] |= (byte)(((rise & 1) != 0 ? FlagA : 0) | ((rise & 2) != 0 ? FlagB : 0));
		}

		/// <summary>Whether a post stands on the corner at one end of an open side: one does where any wall ends.</summary>
		private bool Post(Cell c, int side, int toward)
		{
			Cell beside = c.Step(toward);
			return Walled(c, toward) || Walled(c.Step(side), toward) || Walled(beside, side);
		}

		// ── What a light reaches ──────────────────────────────────────

		private void ForCells(in Light light, Action<Cell> act)
		{
			Cell c = CellOf(light.Position);
			int r = (int)Math.Ceiling(light.Reach / Size);
			for (int y = Math.Max(0, c.Y - r); y <= Math.Min(SizeY - 1, c.Y + r); y++)
			{
				for (int z = Math.Max(0, c.Z - r); z <= Math.Min(SizeZ - 1, c.Z + r); z++)
				{
					for (int x = Math.Max(0, c.X - r); x <= Math.Min(SizeX - 1, c.X + r); x++)
					{
						var n = new Cell(x, y, z);
						if (Used(n) && Nearest(n, light.Position) < light.Reach)
						{
							act(n);
						}
					}
				}
			}
		}

		private static float Nearest(Cell c, Vector3 p)
		{
			float x = Outside(p.x, c.X * Size), y = Outside(p.y, c.Y * Size), z = Outside(p.z, c.Z * Size);
			return (float)Math.Sqrt(x * x + y * y + z * z);
		}

		private static float Outside(float v, float low) => v < low ? low - v : v > low + Size ? v - low - Size : 0f;

		private static readonly float[] Across = { 0.02f, 1.25f, 2.5f, 3.75f, 4.98f };
		private static readonly float[] Heights = { 0.1f, 2.2f, 4.4f };
		/// <summary>One that reaches farther than this is wide and soft, and is tried from fewer places of a cell.</summary>
		private const float Wide = 19f;

		private int casting;
		private Action<Cell> castInto;

		/// <summary>Enters a light in the list of every cell that sees it, and takes it out of the others.</summary>
		private void Cast(int index)
		{
			casting = index;
			ForCells(lights[index], castInto ??= CastInto);
		}

		private void CastInto(Cell c)
		{
			Light light = lights[casting];
			float best = 0f;
			bool whole = true;
			bool tall = (sides[Index(c) * 4] & FlagA) != 0;
			float raised = Raised(Index(c) * 4);
			int every = light.Reach > Wide ? 2 : 1;
			for (int h = 0; h < Heights.Length; h += every)
			{
				// From its own floor up.
				float y = c.Y * Size + (h == 2 ? tall ? 4.98f : Heights[2] : Heights[h] + raised * (h == 0 ? 1f : 0.5f));
				for (int j = 0; j < Across.Length; j += every)
				{
					for (int i = 0; i < Across.Length; i += every)
					{
						var p = new Vector3(c.X * Size + Across[i], y, c.Z * Size + Across[j]);
						float seen = Clear(p, light.Position);
						whole &= seen > 0.999f;
						if (seen > 0f)
						{
							best = Math.Max(best, seen * Falloff(light, (light.Position - p).magnitude));
						}
					}
				}
			}
			// The nearest point of the cell may lie between the samples.
			best = whole ? Math.Max(best, Falloff(light, Nearest(c, light.Position))) : best;
			Enter(numbers[Index(c)], casting, whole, best * (light.Colour.x + light.Colour.y + light.Colour.z));
		}

		private bool Holds(int cell, int light)
		{
			for (int k = 0; k < counts[cell]; k++)
			{
				if (entries[firsts[cell] + k].Light == light)
				{
					return true;
				}
			}
			return false;
		}

		private void Enter(int cell, int light, bool whole, float strength)
		{
			// The upper bits of a number without a sign grow as it does.
			var score = (ushort)(strength > 1e-4f ? BitConverter.SingleToInt32Bits(strength) >> 15 : 0);
			int first = firsts[cell], count = counts[cell], at = 0;
			while (at < count && entries[first + at].Light != light)
			{
				at++;
			}
			if (at < count)
			{
				if (entries[first + at].Whole == whole && entries[first + at].Score == score)
				{
					return;
				}
				for (int k = at; k < count - 1; k++)
				{
					entries[first + k] = entries[first + k + 1];
				}
				count--;
				Spoil(cell);
			}
			if (score > 0)
			{
				Spoil(cell);
				// Strongest first; the lower number first between equals, so the order never depends on the order they came in.
				int to = 0;
				while (to < count && (entries[first + to].Score > score || entries[first + to].Score == score && entries[first + to].Light < light))
				{
					to++;
				}
				if (to < Kept)
				{
					first = count < Kept ? RoomFor(cell, count + 1) : first;
					count = Math.Min(count + 1, Kept);
					for (int k = count - 1; k > to; k--)
					{
						entries[first + k] = entries[first + k - 1];
					}
					entries[first + to] = new Entry(light, whole, score);
				}
			}
			counts[cell] = (byte)count;
		}

		/// <summary>Where a cell's lights begin, with room for so many: further back when there is not enough where they are.</summary>
		private int RoomFor(int cell, int count)
		{
			if (count <= rooms[cell])
			{
				return firsts[cell];
			}
			int room = Math.Min(Kept, Math.Max(count, rooms[cell] == 0 ? 2 : rooms[cell] * 2)), to = entered;
			if (to + room > entries.Length)
			{
				Array.Resize(ref entries, Math.Max(to + room, entries.Length + entries.Length / 4 + 64));
			}
			Array.Copy(entries, firsts[cell], entries, to, counts[cell]);
			entered += room;
			firsts[cell] = to;
			rooms[cell] = (byte)room;
			return to;
		}

		/// <summary>Moves the lists together again: each as long as it is, and nothing between them.</summary>
		private void Tidy()
		{
			int all = 0;
			foreach (byte count in counts)
			{
				all += count;
			}
			var tight = new Entry[all];
			int to = 0;
			for (int cell = 0; cell < counts.Length; cell++)
			{
				Array.Copy(entries, firsts[cell], tight, to, counts[cell]);
				firsts[cell] = to;
				rooms[cell] = counts[cell];
				to += counts[cell];
			}
			entries = tight;
			entered = all;
		}

		/// <summary>How strong a light is at a distance, its colour aside.</summary>
		public static float Falloff(in Light light, float distance)
		{
			if (distance >= light.Reach)
			{
				return 0f;
			}
			float share = distance / light.Reach, edge = 1f - share * share * share * share;
			return edge * edge / (distance * distance + 1.4f);
		}

		/// <summary>How a surface takes light that comes from a way: a flame is no point, so one edge-on still takes a little.</summary>
		public static float Facing(float cosine) => Math.Max(0f, Math.Min(1f, (cosine + 0.12f) / 1.12f));

		// ── The grid ──────────────────────────────────────────────────

		/// <summary>The middle of one of the eight nodes of a cell: bit 0 east, bit 1 up, bit 2 north.</summary>
		private static Vector3 NodeAt(Cell c, int k)
		{
			return new Vector3((c.X + 0.25f + 0.5f * (k & 1)) * Size, (c.Y + 0.25f + 0.5f * (k >> 1 & 1)) * Size, (c.Z + 0.25f + 0.5f * (k >> 2)) * Size);
		}

		/// <summary>Where a node looks round from: one that a raised floor would bury, from a little over that floor.</summary>
		private Vector3 EyeAt(Cell c, int k)
		{
			Vector3 at = NodeAt(c, k);
			at.y = Math.Max(at.y, Plan[c].Rise > 0 || Plan[c].Climb > 0 ? Plan.Stand(c).y + 0.4f : 0f);
			return at;
		}

		/// <summary>How far a cell's floor lies over its storey's, metres. <paramref name="at"/>: its first side.</summary>
		private float Raised(int at) => (((sides[at + 3] & FlagA) != 0 ? 1f : 0f) + ((sides[at + 3] & FlagB) != 0 ? 2f : 0f)) * DungeonPlan.Quarter;

		private void Gather(int number)
		{
			stale[number] = false;
			Cell c = CellAt(places[number]);
			int count = counts[number];
			tails.Remove(number);
			uint[] tail = count > PerCell ? new uint[8] : null, nodes = null;
			for (int k = 0; k < 8; k++)
			{
				Vector3 at = EyeAt(c, k), sum = Vector3.zero, faint = Vector3.zero;
				for (int e = 0; e < count; e++)
				{
					Entry entry = entries[firsts[number] + e];
					Light light = lights[entry.Light];
					if (!light.On)
					{
						continue;
					}
					float strength = Falloff(light, (light.Position - at).magnitude) * MeanFacing;
					if (strength > 0f && !entry.Whole)
					{
						strength *= Clear(at, light.Position);
					}
					sum += light.Colour * strength;
					faint += e >= PerCell ? light.Colour * strength : Vector3.zero;
				}
				uint packed = Packed(sum);
				if (packed != 0)
				{
					nodes ??= new uint[8];
					nodes[k] = packed;
				}
				if (tail != null)
				{
					tail[k] = Packed(faint);
				}
			}
			direct[number] = nodes;
			if (tail != null)
			{
				tails[number] = tail;
			}
		}

		/// <summary>How many times light is let on to the next node, and how many cells that is.</summary>
		private const int Passes = 5, Reaches = 3;
		private Vector3[] worked, workedInto;

		/// <summary>
		/// The light the walls throw back, let on from node to node wherever nothing stands between: for a block of cells, with as
		/// many round it as its light can come from.
		/// </summary>
		private void Spread(Cell from, Cell to)
		{
			from = new Cell(Math.Max(0, from.X), Math.Max(0, from.Y), Math.Max(0, from.Z));
			to = new Cell(Math.Min(SizeX - 1, to.X), Math.Min(SizeY - 1, to.Y), Math.Min(SizeZ - 1, to.Z));
			int x0 = Math.Max(0, from.X - Reaches), y0 = Math.Max(0, from.Y - Reaches), z0 = Math.Max(0, from.Z - Reaches);
			int wide = Math.Min(SizeX - 1, to.X + Reaches) - x0 + 1, high = Math.Min(SizeY - 1, to.Y + Reaches) - y0 + 1, deep = Math.Min(SizeZ - 1, to.Z + Reaches) - z0 + 1;
			int layer = wide * deep, count = layer * high * 8;
			if (worked == null || worked.Length < count)
			{
				worked = new Vector3[count];
				workedInto = new Vector3[count];
			}
			bool any = false;
			for (int i = 0; i < count; i += 8)
			{
				int number = numbers[Whole(i >> 3)];
				any |= number >= 0;
				uint[] nodes = number >= 0 ? direct[number] : null;
				for (int k = 0; k < 8; k++)
				{
					worked[i + k] = nodes != null ? Loose(nodes[k]) : Vector3.zero;
				}
			}
			if (!any)
			{
				return;
			}
			int Whole(int part) => ((part / layer + y0) * SizeZ + part / wide % deep + z0) * SizeX + part % wide + x0;
			for (int pass = 0; pass < Passes; pass++)
			{
				int part = 0;
				for (int y = 0; y < high; y++)
				{
					for (int z = 0; z < deep; z++)
					{
						int cell = ((y + y0) * SizeZ + z + z0) * SizeX + x0;
						for (int x = 0; x < wide; x++, cell++, part++)
						{
							if (numbers[cell] < 0)
							{
								continue;
							}
							int up = sides[cell * 4], down = sides[cell * 4 + 1];
							float over = y == high - 1 || (up & FlagA) == 0 ? 0f : (up & FlagB) != 0 ? 0.35f : 0.9f, under = y == 0 || (down & FlagA) == 0 ? 0f : (down & FlagB) != 0 ? 0.35f : 0.9f;
							float north = z == deep - 1 ? 0f : Lets(up), east = x == wide - 1 ? 0f : Lets(down), south = z == 0 ? 0f : Lets(sides[cell * 4 + 2]), west = x == 0 ? 0f : Lets(sides[cell * 4 + 3]);
							for (int k = 0; k < 8; k++)
							{
								int at = part * 8 + k;
								Vector3 sum = worked[at] * 1.5f + worked[at ^ 1] + worked[at ^ 2] + worked[at ^ 4];
								float along = (k & 1) != 0 ? east : west, across = (k & 4) != 0 ? north : south, through = (k & 2) != 0 ? over : under;
								if (along > 0f)
								{
									sum += worked[(at ^ 1) + ((k & 1) != 0 ? 8 : -8)] * along;
								}
								if (across > 0f)
								{
									sum += worked[(at ^ 4) + ((k & 4) != 0 ? wide * 8 : wide * -8)] * across;
								}
								if (through > 0f)
								{
									sum += worked[(at ^ 2) + ((k & 2) != 0 ? layer * 8 : layer * -8)] * through;
								}
								workedInto[at] = sum * (1f / (4.5f + along + across + through));
							}
						}
					}
				}
				(worked, workedInto) = (workedInto, worked);
			}
			for (int i = 0; i < count; i += 8)
			{
				int cell = Whole(i >> 3), number = numbers[cell];
				Cell c = CellAt(cell);
				if (number < 0 || c.X < from.X || c.Y < from.Y || c.Z < from.Z || c.X > to.X || c.Y > to.Y || c.Z > to.Z)
				{
					continue;
				}
				DungeonGlow kit = GlowOf(c);
				Vector3 always = kit.Ambient;
				float rising = 0f, sinking = 0f, own = 0f;
				tails.TryGetValue(number, out uint[] tail);
				if (washes[Plan[c].Space] is AreaWash wash)
				{
					wash.At(c, out float rises, out float sinks, out float returns);
					always += wash.Under * (rises + returns) + wash.Over * sinks;
					rising = Bright(wash.Under) * rises;
					sinking = Bright(wash.Under) * returns + Bright(wash.Over) * sinks;
				}
				for (int k = 0; k < 8; k++)
				{
					Vector3 light = worked[i + k] * kit.Bounce;
					own += Bright(light) * 0.125f;
					glow[number * 8 + k] = Packed(light + (tail != null ? Loose(tail[k]) : Vector3.zero) + always);
				}
				lean[number] = rising + sinking > 1e-4f ? (byte)(128f + 127f * (rising - sinking) / (rising + sinking + own + Bright(kit.Ambient))) : (byte)0;
			}
			Change(from, to);
		}

		/// <summary>How much light goes past a side.</summary>
		private static float Lets(int side)
		{
			int kind = side & KindMask;
			return IsOpen(kind) ? 1f : kind == Arch ? 0.35f : kind == Door ? 0.25f : 0f;
		}

		private static float Bright(Vector3 light) => light.x * 0.2126f + light.y * 0.7152f + light.z * 0.0722f;

		/// <summary>Three numbers of zero or more with one exponent between them, nine bits each.</summary>
		private static uint Packed(Vector3 light)
		{
			float most = Math.Max(light.x, Math.Max(light.y, light.z));
			if (!(most > 1e-5f))
			{
				return 0;
			}
			int exponent = Math.Max(0, (BitConverter.SingleToInt32Bits(Math.Min(most, 60000f)) >> 23) - 111);
			float scale = Power(24 - exponent);
			if (most * scale >= 511.5f)
			{
				exponent++;
				scale *= 0.5f;
			}
			return (uint)exponent << 27 | (uint)(Math.Max(0f, light.z) * scale + 0.5f) << 18 | (uint)(Math.Max(0f, light.y) * scale + 0.5f) << 9 | (uint)(Math.Max(0f, light.x) * scale + 0.5f);
		}

		private static Vector3 Loose(uint packed)
		{
			float scale = Power((int)(packed >> 27) - 24);
			return packed == 0 ? Vector3.zero : new Vector3((packed & 511) * scale, (packed >> 9 & 511) * scale, (packed >> 18 & 511) * scale);
		}

		private static float Power(int two) => BitConverter.Int32BitsToSingle(two + 127 << 23);

		// ── The sky ───────────────────────────────────────────────────

		/// <summary>Spaces with a broken wall or no roof, and those a doorway from them.</summary>
		private void SkySpaces()
		{
			foreach (DungeonVista vista in Plan.Vistas)
			{
				canSeeSky[vista.Space] = true;
			}
			foreach (DungeonSpace space in Plan.Spaces)
			{
				canSeeSky[space.Id] |= space.Form == SpaceForm.Open;
			}
			var first = (bool[])canSeeSky.Clone();
			foreach (DungeonDoor door in Plan.Doors)
			{
				int a = Plan[door.From].Space, b = Plan[door.To].Space;
				if (door.Kind == EdgeKind.Arch && a >= 0 && b >= 0)
				{
					canSeeSky[a] |= first[b];
					canSeeSky[b] |= first[a];
				}
			}
		}

		private void Sky(int number)
		{
			Cell c = CellAt(places[number]);
			int space = Plan[c].Space;
			if (space < 0 || !canSeeSky[space])
			{
				return;
			}
			for (int k = 0; k < 8; k++)
			{
				Vector3 at = EyeAt(c, k);
				float seen = 0f, all = 0f;
				for (int i = 0; i < SkyRays; i++)
				{
					Vector3 way = sphere[i];
					// The sky counts fully, the land under it half.
					float weight = way.y > -0.05f ? 1f : 0.35f;
					all += weight;
					Clear(at, at + way * SkyReach, out bool escaped);
					seen += escaped ? weight : 0f;
				}
				sky[number * 8 + k] = (byte)(Math.Min(1f, seen / all * 1.6f) * 255f + 0.5f);
			}
		}

		// ── Line of sight ─────────────────────────────────────────────

		/// <summary>How much of a light at <paramref name="to"/> is seen from <paramref name="from"/>: 1 all of it, 0 none.</summary>
		public float Clear(Vector3 from, Vector3 to) => Clear(from, to, out _);

		private float Clear(Vector3 from, Vector3 to, out bool escaped)
		{
			escaped = false;
			Vector3 d = to - from;
			int cx = Floor(from.x / Size), cy = Floor(from.y / Size), cz = Floor(from.z / Size);
			int ex = Floor(to.x / Size), ey = Floor(to.y / Size), ez = Floor(to.z / Size);
			int sx = d.x > 0f ? 1 : -1, sy = d.y > 0f ? 1 : -1, sz = d.z > 0f ? 1 : -1;
			float ix = 1f / Math.Max(Math.Abs(d.x), 1e-5f), iy = 1f / Math.Max(Math.Abs(d.y), 1e-5f), iz = 1f / Math.Max(Math.Abs(d.z), 1e-5f);
			float nx = (d.x > 0f ? (cx + 1) * Size - from.x : from.x - cx * Size) * ix;
			float ny = (d.y > 0f ? (cy + 1) * Size - from.y : from.y - cy * Size) * iy;
			float nz = (d.z > 0f ? (cz + 1) * Size - from.z : from.z - cz * Size) * iz;
			float seen = 1f;
			for (int guard = 0; guard < 40; guard++)
			{
				if (cx < 0 || cy < 0 || cz < 0 || cx >= SizeX || cy >= SizeY || cz >= SizeZ)
				{
					return 0f;
				}
				if (cx == ex && cy == ey && cz == ez)
				{
					return seen;
				}
				int a = ((cy * SizeZ + cz) * SizeX + cx) * 4;
				float t = Math.Min(nx, Math.Min(ny, nz)), soft = FlameWidth * t + LeastSoft;
				if (t >= 1f)
				{
					return seen;
				}
				float x = from.x + d.x * t, y = from.y + d.y * t, z = from.z + d.z * t;
				if (ny <= nx && ny <= nz)
				{
					// Up or down through a slab: the opening is the lower cell's.
					int lower = sy > 0 ? a : a - SizeX * SizeZ * 4;
					if (sy > 0 ? (sides[a] & FlagA) == 0 : (sides[a + 1] & FlagA) == 0)
					{
						escaped = sy > 0 && (sides[a + 2] & FlagA) != 0;
						return 0f;
					}
					float u = x - cx * Size, v = z - cz * Size;
					if ((sides[lower] & FlagB) != 0)
					{
						seen *= Edge(1.75f - (float)Math.Sqrt((u - Half) * (u - Half) + (v - Half) * (v - Half)), soft);
					}
					else
					{
						seen *= (sides[lower] & Rim) != 0 ? Edge(Size - v - soft, soft) : 1f;
						seen *= (sides[lower + 1] & Rim) != 0 ? Edge(Size - u - soft, soft) : 1f;
						seen *= (sides[lower + 2] & Rim) != 0 ? Edge(v - soft, soft) : 1f;
						seen *= (sides[lower + 3] & Rim) != 0 ? Edge(u - soft, soft) : 1f;
					}
					cy += sy;
					ny += Size * iy;
				}
				else
				{
					bool alongX = nx <= nz;
					int side = alongX ? (sx > 0 ? 1 : 3) : sz > 0 ? 0 : 2, by = sides[a + side], kind = by & KindMask;
					// Measured at the wall's near face: an opening is as deep as the wall is thick.
					float near = Math.Max(0f, t - DungeonMesher.HalfWall * (alongX ? ix : iz)), height = from.y + d.y * near - cy * Size;
					x = from.x + d.x * near;
					z = from.z + d.z * near;
					// Metres to the right of the side's middle, looking out.
					float right = alongX ? (sx > 0 ? (cz + 0.5f) * Size - z : z - (cz + 0.5f) * Size) : sz > 0 ? x - (cx + 0.5f) * Size : (cx + 0.5f) * Size - x;
					int beyond = a + (alongX ? sx : sz * SizeX) * 4;
					// Over the edge of a raised floor, on either side.
					float raised = Math.Max(Raised(a), Raised(beyond));
					seen *= raised > 0f ? Edge(y - cy * Size - raised - soft, soft) : 1f;
					if (IsOpen(kind))
					{
						seen *= (by & PostRight) != 0 ? Edge(PostAt - right, soft) : 1f;
						seen *= (by & PostLeft) != 0 ? Edge(PostAt + right, soft) : 1f;
						// The edge of a floor or a ceiling that ends here.
						seen *= ((sides[a] ^ sides[beyond]) & FlagA) != 0 ? Edge(4.5f - height, soft) : 1f;
						seen *= ((sides[a + 1] ^ sides[beyond + 1]) & FlagA) != 0 ? Edge(height - soft, soft) : 1f;
						if (kind != Open)
						{
							// The corners the side runs between, its right end first.
							float turn = alongX ? -sx : sz, along = alongX ? (cx + 0.5f + 0.5f * sx) * Size : (cz + 0.5f + 0.5f * sz) * Size, middle = ((alongX ? cz : cx) + 0.5f) * Size;
							for (int end = 0; end < 2; end++)
							{
								float across = middle + (end == 0 ? turn : -turn) * Half;
								seen *= kind != (end == 0 ? PierLeft : PierRight) ? Past(from, d, alongX ? along : across, alongX ? across : along, soft) : 1f;
							}
						}
					}
					else if (kind == Door && (by & Barred) != 0)
					{
						seen *= Edge(DungeonMesher.WindowHalfWidth - Math.Abs(right), soft) * Edge(DungeonMesher.WindowTop - height, soft) * Edge(height - DungeonMesher.WindowLow, soft);
					}
					else if (kind == Arch || kind == Door)
					{
						float half = kind == Arch ? DungeonMesher.ArchHalfWidth : DungeonMesher.DoorHalfWidth, share = right / half;
						float top = kind == Arch ? DungeonMesher.ArchSpring + DungeonMesher.ArchRise * (1f - share * share) : DungeonMesher.DoorSpring + DungeonMesher.DoorRise * (1f - share * share);
						seen *= Edge(half - Math.Abs(right), soft) * Edge(top - height, soft);
					}
					else
					{
						escaped = kind == View && height > 0.6f && height < 4f;
						return 0f;
					}
					if (alongX)
					{
						cx += sx;
						nx += Size * ix;
					}
					else
					{
						cz += sz;
						nz += Size * iz;
					}
				}
				if (seen <= 0.001f)
				{
					return 0f;
				}
			}
			return 0f;
		}

		/// <summary>How much of a light is seen past a pier: by how far the way to it misses the pier's middle.</summary>
		private static float Past(Vector3 from, Vector3 d, float x, float z, float soft)
		{
			float ox = x - from.x, oz = z - from.z, along = (ox * d.x + oz * d.z) / Math.Max(d.x * d.x + d.z * d.z, 1e-5f);
			if (along <= 0f || along >= 1f)
			{
				return 1f;
			}
			ox -= d.x * along;
			oz -= d.z * along;
			return Edge((float)Math.Sqrt(ox * ox + oz * oz) - PierRound, soft);
		}

		/// <summary>A pier as light goes round it: as wide as it is from its face to between face and corner.</summary>
		public const float PierRound = DungeonMesher.HalfPier * 1.125f;

		/// <summary>Where a post's face is, metres from the middle of a cell's side.</summary>
		public const float PostAt = Half - DungeonMesher.HalfPost;

		private static float Edge(float inside, float soft)
		{
			float t = Math.Max(0f, Math.Min(1f, inside / (2f * soft) + 0.5f));
			return t * t * (3f - 2f * t);
		}

		// ── What the shader reads, evaluated here for tests and for whoever asks how bright a place is ──

		/// <summary>What falls on a surface: the fires it sees and what the walls throw back, before the flicker.</summary>
		public Vector3 LightAt(Vector3 position, Vector3 normal, out float open)
		{
			Vector3 p = position + normal * Lift;
			open = 0f;
			if (!Stand(ref p, normal, out Cell c))
			{
				open = 0.75f;
				return Vector3.zero;
			}
			int cell = numbers[Index(c)], count = Math.Min(PerCell, (int)counts[cell]);
			Vector3 sum = Vector3.zero;
			for (int e = 0; e < count; e++)
			{
				Entry entry = entries[firsts[cell] + e];
				Light light = lights[entry.Light];
				Vector3 to = light.Position - p;
				float distance = to.magnitude, strength = light.On ? Falloff(light, distance) * Facing(Vector3.Dot(normal, to) / Math.Max(distance, 1e-3f)) : 0f;
				sum += strength > 0f ? light.Colour * (strength * (entry.Whole ? 1f : Clear(p, light.Position))) : Vector3.zero;
			}
			Vector4 ground = GridAt(p + normal * GridLift, c);
			open = Math.Max(0f, ground.w);
			return sum + new Vector3(ground.x, ground.y, ground.z) * Shaped(ground.w, normal.y);
		}

		/// <summary>
		/// The cell whose light falls on a face. What reaches down into the slab under a floor takes the light of that floor, unless
		/// the slab is open there. FishDungeonField.hlsl's FishDungeonStand, line for line.
		/// </summary>
		private bool Stand(ref Vector3 at, Vector3 normal, out Cell c)
		{
			c = CellOf(at);
			bool holds = Used(c);
			float over = at.y - c.Y * Size;
			if (holds ? over > 4.5f && normal.y > -0.5f && !OpenUp(c) && !UnderSky(c) : over > 4f)
			{
				Cell up = c.Up();
				if (Used(up))
				{
					c = up;
					at.y = up.Y * Size + 0.02f;
					holds = true;
				}
			}
			if (!holds)
			{
				// Grown rock lies by a hand's breadth outside its cell where that ends in the middle of a cliff: it is that cell's all the same.
				Vector3 out_ = at + normal * 0.7f;
				Cell near = CellOf(out_);
				if (Used(near))
				{
					at = out_;
					c = near;
					holds = true;
				}
			}
			return holds;
		}

		/// <summary>How far off a surface its light is looked up, and how much further the grid is, metres.</summary>
		public const float Lift = 0.15f, GridLift = 0.6f;

		/// <summary>How much of the light from all round a face takes by which way it looks: most of a great area's comes from below, or from above. FishDungeonShaped's twin.</summary>
		public static float Shaped(float w, float up)
		{
			float below = Math.Max(-1f, Math.Min(1f, (-w - 1.5f) * 2f));
			return 1f - Math.Max(0f, Math.Min(1f, -w)) * below * up * 0.85f;
		}

		/// <summary>
		/// The grid at a point of a cell, blended with the next nodes, across a side only where it is open. Its last number is the open
		/// sky; under 0 it tells where the light comes from (<see cref="Shaped"/>).
		/// </summary>
		public Vector4 GridAt(Vector3 p, Cell c)
		{
			float x = p.x / Size - c.X, y = p.y / Size - c.Y, z = p.z / Size - c.Z;
			x = Math.Max(0f, Math.Min(1f, x));
			y = Math.Max(0f, Math.Min(1f, y));
			z = Math.Max(0f, Math.Min(1f, z));
			int at = Index(c) * 4;
			float gx = Held(x, x > 0.5f ? sides[at + 1] : sides[at + 3], z - 0.5f, y), gz = Held(z, z > 0.5f ? sides[at] : sides[at + 2], x - 0.5f, y);
			bool vertical = y > 0.5f ? (sides[at] & (FlagA | FlagB)) == FlagA : (sides[at + 1] & (FlagA | FlagB)) == FlagA;
			float gy = vertical ? y : Math.Max(0.25f, Math.Min(0.75f, y));
			gx = (c.X + gx) * 2f - 0.5f;
			gy = (c.Y + gy) * 2f - 0.5f;
			gz = (c.Z + gz) * 2f - 0.5f;
			int x0 = Floor(gx), y0 = Floor(gy), z0 = Floor(gz);
			Vector4 sum = Vector4.zero;
			for (int k = 0; k < 8; k++)
			{
				float share = ((k & 1) != 0 ? gx - x0 : 1f - gx + x0) * ((k & 2) != 0 ? gy - y0 : 1f - gy + y0) * ((k & 4) != 0 ? gz - z0 : 1f - gz + z0);
				if (share > 1e-6f)
				{
					sum += NodeValue(x0 + (k & 1), y0 + (k >> 1 & 1), z0 + (k >> 2)) * share;
				}
			}
			return sum;
		}

		private Vector4 NodeValue(int x, int y, int z)
		{
			int cx = x >> 1, cy = y >> 1, cz = z >> 1;
			if (cx < 0 || cy < 0 || cz < 0 || cx >= SizeX || cy >= SizeY || cz >= SizeZ)
			{
				return Vector4.zero;
			}
			int number = numbers[(cy * SizeZ + cz) * SizeX + cx];
			if (number < 0)
			{
				return Vector4.zero;
			}
			int at = number * 8 + (x & 1) + (y & 1) * 2 + (z & 1) * 4;
			Vector3 light = Loose(glow[at]);
			float day = sky != null ? sky[at] * (1f / 255f) : 0f;
			return new Vector4(light.x, light.y, light.z, day > 0f || lean[number] == 0 ? day : -1f - (lean[number] - 1) * (1f / 254f));
		}

		/// <summary>A place across a cell, kept on this side of the last node where a wall stands beyond it.</summary>
		private static float Held(float v, int side, float along, float height)
		{
			int kind = side & KindMask;
			float held = Math.Max(0.25f, Math.Min(0.75f, v));
			if (IsOpen(kind))
			{
				return v;
			}
			if (kind != Arch && kind != Door)
			{
				return held;
			}
			// Through a doorway: all of it in front of the opening, none beside it.
			bool barred = kind == Door && (side & Barred) != 0;
			float half = (kind == Arch ? DungeonMesher.ArchHalfWidth : barred ? DungeonMesher.WindowHalfWidth : DungeonMesher.DoorHalfWidth) / Size;
			float share = Math.Max(0f, Math.Min(1f, (half + 0.08f - Math.Abs(along)) / 0.07f)) * Math.Max(0f, Math.Min(1f, (0.76f - height) / 0.07f));
			// None of it before the wall under a barred opening.
			share *= barred ? Math.Max(0f, Math.Min(1f, (height - 0.2f) / 0.07f)) : 1f;
			return held + (v - held) * share;
		}

		// ── What is uploaded ──────────────────────────────────────────

		/// <summary>Lights to a pair of rows. FishDungeonField.hlsl has the same (FISH_DUNGEON_LIGHTS_ACROSS).</summary>
		public const int LightWidth = 256;
		public int LightHeight => Math.Max(1, (lights.Length + LightWidth - 1) / LightWidth) * 2;

		/// <summary>The lights, two texels each: place and reach; colour and flicker (the phase in whole numbers, how much it wavers after the point).</summary>
		public void WriteLights(float[] into)
		{
			Array.Clear(into, 0, into.Length);
			int width = LightWidth;
			for (int i = 0; i < lights.Length; i++)
			{
				Light light = lights[i];
				int a = (i / width * 2 * width + i % width) * 4, b = a + width * 4;
				into[a] = light.Position.x;
				into[a + 1] = light.Position.y;
				into[a + 2] = light.Position.z;
				into[a + 3] = light.Reach;
				into[b] = light.On ? light.Colour.x : 0f;
				into[b + 1] = light.On ? light.Colour.y : 0f;
				into[b + 2] = light.On ? light.Colour.z : 0f;
				into[b + 3] = (float)Math.Floor(light.Phase * 100f) + (light.Seen ? 1000f : 0f) + Math.Min(0.99f, light.Flicker);
			}
		}

		/// <summary>
		/// How wide the two textures are, and what the second is made of: tiles of so many cells a side, one storey high, with a node
		/// more all round so that each is blended by itself. FishDungeonField.hlsl has the same.
		/// </summary>
		public const int ListWidth = 2048, GridWidth = 2000, Tile = 4, TileNodes = Tile * 2 + 2;
		private const int TilesAcross = GridWidth / (TileNodes * 2);

		private int tilesX, tilesZ;
		/// <summary>
		/// For every tile of the box its number, from 1, or 0 where it is all rock; for every number a place it is in; and all places that
		/// are not rock. Most of a great area is lit by nothing but the wash through it: places that look the same have one tile between them.
		/// </summary>
		private int[] tiles = Array.Empty<int>(), slots = Array.Empty<int>();
		private readonly List<int> tilePlaces = new List<int>();
		private readonly Dictionary<(ulong, ulong), int> tilePrints = new Dictionary<(ulong, ulong), int>();
		private readonly List<(ulong, ulong)> printOf = new List<(ulong, ulong)>();
		/// <summary>How many places have a tile, by its number.</summary>
		private readonly List<int> tileUses = new List<int>();
		/// <summary>How many tiles there is room for, and whether they are given out as the light is now.</summary>
		private int tileRoom;
		private bool isShared;
		/// <summary>For every cell in use the number its lights have among the lists, from 1, or 0 for one no light falls in.</summary>
		private int[] records;
		private int recorded, recordRoom;

		/// <summary>Finds a place for everything: for the bounced light only where there are rooms, for lists only where there are lights.</summary>
		private void Lay()
		{
			tilesX = (SizeX + Tile - 1) / Tile;
			tilesZ = (SizeZ + Tile - 1) / Tile;
			isShared = false;
			if (slots.Length == 0)
			{
				tiles = new int[tilesX * SizeY * tilesZ];
				var found = new List<int>();
				foreach (int place in places)
				{
					Cell c = CellAt(place);
					int slot = SlotOf(c.X / Tile, c.Y, c.Z / Tile);
					if (tiles[slot] == 0)
					{
						found.Add(slot);
						tiles[slot] = found.Count;
					}
				}
				slots = found.ToArray();
			}
			records ??= new int[places.Length];
			recorded = 0;
			for (int number = 0; number < records.Length; number++)
			{
				records[number] = counts[number] > 0 ? ++recorded : 0;
			}
			// Some to spare, for light that comes through a door later.
			recordRoom = recorded + recorded / 8 + 64;
			Anew = true;
		}

		/// <summary>Gives every place its tile: one between all that look the same to a hundredth.</summary>
		private IEnumerator<int> Share()
		{
			tilePrints.Clear();
			tilePlaces.Clear();
			printOf.Clear();
			var nodes = new ushort[TileNodes * TileNodes * 2 * 4];
			tileUses.Clear();
			for (int i = 0; i < slots.Length; i++)
			{
				WriteTile(nodes, 0, TileNodes * 2 * 4, slots[i]);
				(ulong, ulong) print = PrintOf(nodes);
				if (!tilePrints.TryGetValue(print, out int number))
				{
					number = Begin(slots[i], print);
				}
				tiles[slots[i]] = number;
				tileUses[number - 1]++;
				if ((i & 63) == 63)
				{
					yield return i;
				}
			}
			// Some to spare, for places that a door makes different.
			tileRoom = Math.Min(slots.Length, tilePlaces.Count + tilePlaces.Count / 8 + 128);
			isShared = true;
		}

		private int Begin(int slot, (ulong, ulong) print)
		{
			tilePlaces.Add(slot);
			tileUses.Add(0);
			printOf.Add(print);
			tilePrints[print] = tilePlaces.Count;
			return tilePlaces.Count;
		}

		/// <summary>
		/// Finds the tile of a place that looks another way than before: that of others that look so, its own, or a new one. False when
		/// nothing has to be written, or, with <paramref name="tile"/> 0, when there is no room.
		/// </summary>
		private bool Differs(int slot, (ulong, ulong) print, out int tile, out bool moved)
		{
			tile = tiles[slot];
			moved = false;
			if (printOf[tile - 1] == print)
			{
				return false;
			}
			if (tileUses[tile - 1] == 1)
			{
				if (tilePrints.TryGetValue(printOf[tile - 1], out int its) && its == tile)
				{
					tilePrints.Remove(printOf[tile - 1]);
				}
				printOf[tile - 1] = print;
				tilePrints[print] = tile;
				return true;
			}
			bool known = tilePrints.TryGetValue(print, out int other);
			if (!known && tilePlaces.Count >= tileRoom)
			{
				tile = 0;
				return false;
			}
			moved = true;
			tileUses[tile - 1]--;
			int left = tile;
			tiles[slot] = tile = known ? other : Begin(slot, print);
			tileUses[tile - 1]++;
			if (tilePlaces[left - 1] == slot)
			{
				tilePlaces[left - 1] = Array.IndexOf(tiles, left);
			}
			return !known;
		}

		private void ShareNow()
		{
			for (IEnumerator<int> sharing = isShared ? null : Share(); sharing != null && sharing.MoveNext();)
			{
			}
		}

		/// <summary>A number for what a tile looks like.</summary>
		private static (ulong, ulong) PrintOf(ushort[] nodes)
		{
			ulong a = 14695981039346656037UL, b = 1099511628211UL;
			foreach (ushort node in nodes)
			{
				ulong rough = node;
				a = (a ^ rough) * 1099511628211UL;
				b = (b + rough) * 0x9E3779B97F4A7C15UL;
				b ^= b >> 29;
			}
			return (a, b);
		}

		private int SlotOf(int x, int y, int z) => (y * tilesZ + z) * tilesX + x;

		/// <summary>Where in the lists the tiles' numbers begin, and the lights.</summary>
		private int FirstTile => numbers.Length * 2;
		private int FirstRecord => FirstTile + tiles.Length + 3 & ~3;

		public int ListHeight => (FirstRecord + recordRoom * 4 + ListWidth - 1) / ListWidth;
		public int GridHeight
		{
			get
			{
				ShareNow();
				return (tileRoom + TilesAcross) / TilesAcross * TileNodes;
			}
		}

		/// <summary>
		/// Four bytes a texel, one row of them after another: for every cell its four sides (north, east, south, west); then for every
		/// cell a number: its lights' place, from 1 with 0 for none, in the low twenty bits, over them what stands there low down
		/// (<see cref="Low"/>), for the mist on the floor; then for every tile of the grid its number; then the lights, eight to a
		/// place: each a number from 1 with 0 for none, and in its top bit whether all of the cell sees it.
		/// </summary>
		public void WriteLists(NativeArray<byte> texels)
		{
			ShareNow();
			Span<byte> into = texels.AsSpan();
			into.Clear();
			for (int number = 0; number < places.Length; number++)
			{
				int cell = places[number];
				sides.AsSpan(cell * 4, 4).CopyTo(into.Slice(cell * 4, 4));
				Put(into, (numbers.Length + cell) * 4, WordOf(number));
				if (records[number] > 0)
				{
					WriteRecord(into.Slice((FirstRecord + (records[number] - 1) * 4) * 4, 16), number);
				}
			}
			for (int slot = 0; slot < tiles.Length; slot++)
			{
				Put(into, (FirstTile + slot) * 4, (uint)tiles[slot]);
			}
		}

		private uint WordOf(int number)
		{
			int lies = Low(CellAt(places[number]));
			return (uint)(records[number] | (lies & 31) << 20 | (lies >> 8 & 15) << 25);
		}

		private static void Put(Span<byte> into, int at, uint word)
		{
			into[at] = (byte)word;
			into[at + 1] = (byte)(word >> 8);
			into[at + 2] = (byte)(word >> 16);
			into[at + 3] = (byte)(word >> 24);
		}

		private void WriteRecord(Span<byte> into, int number)
		{
			for (int e = 0; e < PerCell; e++)
			{
				int light = 0;
				if (e < counts[number])
				{
					Entry entry = entries[firsts[number] + e];
					light = entry.Light + 1 | (entry.Whole ? 32768 : 0);
				}
				into[e * 2] = (byte)light;
				into[e * 2 + 1] = (byte)(light >> 8);
			}
		}

		/// <summary>The grid as half floats, the lower and the upper nodes of a tile beside each other: light, and in alpha the open sky, or where the light comes from.</summary>
		public void WriteGrid(NativeArray<ushort> texels)
		{
			Span<ushort> into = texels.AsSpan();
			// The tile with no number: none of anything.
			into.Slice(0, GridWidth * TileNodes * 4).Clear();
			into.Slice(into.Length - GridWidth * TileNodes * 4).Clear();
			for (int tile = 1; tile <= tilePlaces.Count; tile++)
			{
				WriteTile(into, (tile / TilesAcross * TileNodes * GridWidth + tile % TilesAcross * TileNodes * 2) * 4, GridWidth * 4, tilePlaces[tile - 1]);
			}
		}

		/// <summary>To about a hundredth, so that places nobody can tell apart look the same (<see cref="Share"/>).</summary>
		private static ushort Rough(float value) => (ushort)(Halved(value) + 8 & ~15);

		private void WriteTile(Span<ushort> into, int first, int row, int slot)
		{
			int x0 = slot % tilesX * Tile * 2, z0 = slot / tilesX % tilesZ * Tile * 2, y0 = slot / (tilesX * tilesZ) * 2;
			for (int z = 0; z < TileNodes; z++)
			{
				for (int half = 0; half < 2; half++)
				{
					int at = first + z * row + half * TileNodes * 4;
					for (int x = 0; x < TileNodes; x++, at += 4)
					{
						// Past the grid's own edge its last nodes go on.
						Vector4 v = NodeValue(Math.Max(0, Math.Min(SizeX * 2 - 1, x0 + x - 1)), y0 + half, Math.Max(0, Math.Min(SizeZ * 2 - 1, z0 + z - 1)));
						into[at] = Rough(v.x);
						into[at + 1] = Rough(v.y);
						into[at + 2] = Rough(v.z);
						into[at + 3] = v.w < 0f ? (ushort)(Rough(-v.w) | 0x8000) : Rough(v.w);
					}
				}
			}
		}

		/// <summary>
		/// Only what has changed since <see cref="Clean"/>, in pieces to be laid over the two textures as they are; false when there is
		/// so much of it, or it lies so differently, that all is to be written again.
		/// </summary>
		public bool WriteChanges(DungeonLightPatch lists, DungeonLightPatch grid)
		{
			lists.Begin(ListWidth, 4);
			grid.Begin(GridWidth, 8);
			if (Anew)
			{
				return false;
			}
			foreach (int cell in swung)
			{
				sides.AsSpan(cell * 4, 4).CopyTo(lists.Piece(cell % ListWidth, cell / ListWidth, 1, 1));
			}
			var looks = new ushort[TileNodes * TileNodes * 2 * 4];
			Cell from = new Cell(Math.Max(0, low.X), Math.Max(0, low.Y), Math.Max(0, low.Z)), to = new Cell(Math.Min(SizeX - 1, high.X), Math.Min(SizeY - 1, high.Y), Math.Min(SizeZ - 1, high.Z));
			for (int y = from.Y; y <= to.Y; y++)
			{
				for (int z = from.Z; z <= to.Z; z++)
				{
					int row = (y * SizeZ + z) * SizeX;
					for (int x = from.X; x <= to.X;)
					{
						// As many beside one another as lie so in the texture as well.
						int first = numbers.Length + row + x, count = Math.Min(to.X - x + 1, ListWidth - first % ListWidth);
						Span<byte> words = lists.Piece(first % ListWidth, first / ListWidth, count, 1);
						for (int i = 0; i < count; i++)
						{
							int number = numbers[row + x + i];
							Put(words, i * 4, number >= 0 ? WordOf(number) : 0u);
						}
						x += count;
					}
					for (int x = from.X; x <= to.X;)
					{
						int number = numbers[row + x], record = number >= 0 ? records[number] : 0, count = 0;
						x++;
						if (record == 0)
						{
							continue;
						}
						int first = FirstRecord + (record - 1) * 4, room = (ListWidth - first % ListWidth) / 4;
						for (count = 1; count < room && x <= to.X && numbers[row + x] is int next && next >= 0 && records[next] == record + count; count++)
						{
							x++;
						}
						Span<byte> run = lists.Piece(first % ListWidth, first / ListWidth, count * 4, 1);
						for (int i = 0; i < count; i++)
						{
							WriteRecord(run.Slice(i * 16, 16), numbers[row + x - count + i]);
						}
					}
				}
				// A tile shows the nodes next to it as well.
				for (int z = Math.Max(0, from.Z - 1) / Tile; z <= Math.Min(SizeZ - 1, to.Z + 1) / Tile; z++)
				{
					for (int x = Math.Max(0, from.X - 1) / Tile; x <= Math.Min(SizeX - 1, to.X + 1) / Tile; x++)
					{
						int slot = SlotOf(x, y, z), tile = tiles[slot];
						if (tile > 0)
						{
							WriteTile(looks, 0, TileNodes * 2 * 4, slot);
							bool write = Differs(slot, PrintOf(looks), out tile, out bool moved);
							if (tile == 0)
							{
								isShared = false;
								return false;
							}
							if (moved)
							{
								Put(lists.Piece((FirstTile + slot) % ListWidth, (FirstTile + slot) / ListWidth, 1, 1), 0, (uint)tile);
							}
							if (write)
							{
								Span<byte> piece = grid.Piece(tile % TilesAcross * TileNodes * 2, tile / TilesAcross * TileNodes, TileNodes * 2, TileNodes);
								WriteTile(MemoryMarshal.Cast<byte, ushort>(piece), 0, grid.Width * 4, slot);
							}
						}
					}
				}
				if (lists.Pieces.Count + grid.Pieces.Count > MostPieces)
				{
					isShared = false;
					return false;
				}
			}
			return true;
		}

		/// <summary>From so many pieces on all of it is written again.</summary>
		private const int MostPieces = 1500;

		/// <summary>
		/// What stands low down in and round a cell, for the mist on its floor. The low byte has a bit for each side with a flight's
		/// flank, a raised floor or a low wall on it, over which light passes, and the fifth where the cell itself is a flight, which
		/// has no floor for anything to lie on. The high byte has a bit for each corner past which there is not open floor, from
		/// the one between north and east on.
		/// </summary>
		public int Low(Cell c)
		{
			CellUse use = Plan[c].Use;
			int low = use == CellUse.Stair || use == CellUse.Step ? 16 : 0;
			for (int side = 0; side < 4; side++)
			{
				int next = (side + 1) & 3;
				low |= InTheWay(c, side) ? 1 << side : 0;
				// An open side has a cell behind it.
				bool blocked = Stands(c, side) || Stands(c, next) || Stands(c.Step(side), next) || Stands(c.Step(next), side);
				low |= blocked ? 256 << side : 0;
			}
			return low;
		}

		private bool Stands(Cell c, int side) => !IsOpen(sides[Index(c) * 4 + side] & KindMask) || InTheWay(c, side);

		private bool InTheWay(Cell c, int side)
		{
			CellState s = Plan[c], beyond = Plan[c.Step(side)];
			return beyond.Use == CellUse.Stair || beyond.Use == CellUse.Step || s[side] == EdgeKind.Low
				|| DungeonPlan.IsFloor(beyond.Use) && beyond.Rise > (DungeonPlan.IsFloor(s.Use) ? s.Rise : 0);
		}

		/// <summary>A number of zero or more as a half float, without the engine's native call.</summary>
		private static ushort Halved(float value)
		{
			int bits = BitConverter.SingleToInt32Bits(Math.Max(0f, value)), exponent = (bits >> 23) - 112;
			return exponent <= 0 ? (ushort)0 : exponent >= 31 ? (ushort)0x7BFF : (ushort)(exponent << 10 | bits >> 13 & 0x3FF);
		}
	}
}
