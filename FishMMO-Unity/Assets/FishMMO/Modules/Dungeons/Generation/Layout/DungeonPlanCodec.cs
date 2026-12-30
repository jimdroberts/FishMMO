using System;
using System.Collections.Generic;
using System.Text;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A whole plan as a kilobyte or two: what a scene is saved with, and what a server and a client compare to know that they
	/// made the same dungeon. What follows from something else is not written: the sides of the cells come from the rooms,
	/// corridors, doors and views, and only those that do not are listed. A plan's notes are for whoever made it, and are left
	/// out. Nothing here is shared between calls, so any thread may use it.
	/// </summary>
	public static class DungeonPlanCodec
	{
		private const byte Version = 2, WithMovers = 3;
		private const int MostSize = 512, MostCells = 1 << 22;
		// What a list of cells is written in: steps to the next cell, a flight to it, or how far off it is.
		private const int Flight = 4, Jump = 5;

		/// <summary>The bytes of a plan. The same plan always gives the same ones.</summary>
		public static byte[] Write(DungeonPlan plan)
		{
			var w = new Writer(plan);
			// A plan where nothing moves has the bytes it had before anything did.
			w.Byte(plan.Movers.Count > 0 ? WithMovers : Version);
			w.Int(plan.SizeX);
			w.Int(plan.SizeY);
			w.Int(plan.SizeZ);
			w.Long(plan.Seed);
			w.Int(plan.StartSpace + 1);
			w.Int(plan.BossSpace + 1);
			WriteSettings(w, plan.Settings);
			WriteUses(w, plan);
			WriteLooks(w, plan);
			WriteSpaces(w, plan);
			w.Int(plan.Stairs.Count);
			foreach (DungeonStair stair in plan.Stairs)
			{
				w.Int(stair.Space * 4 + stair.Side);
				w.Cell(stair.Foot);
			}
			w.Int(plan.Doors.Count);
			foreach (DungeonDoor door in plan.Doors)
			{
				w.Int(((door.Lock + 1) * 16 + (int)door.Kind) * 4 + door.Side);
				w.Cell(door.From);
			}
			w.Int(plan.Holes.Count);
			foreach (DungeonHole hole in plan.Holes)
			{
				w.Cell(hole.Top);
				w.Cell(hole.Landing);
			}
			w.Int(plan.Traps.Count);
			foreach (DungeonTrap trap in plan.Traps)
			{
				w.Int((int)trap.Kind * 4 + trap.Side);
				w.Cell(trap.Cell);
			}
			w.Int(plan.Vistas.Count);
			foreach (DungeonVista vista in plan.Vistas)
			{
				w.Int(vista.Space * 4 + vista.Side);
				w.Cells(vista.Cells);
			}
			WriteFurnishings(w, plan);
			WriteEdges(w, plan);
			WriteKits(w, plan);
			return w.Done();
		}

		/// <summary>The plan written by <see cref="Write"/>.</summary>
		/// <exception cref="FormatException">The bytes are not a plan.</exception>
		public static DungeonPlan Read(byte[] bytes)
		{
			if (bytes == null)
			{
				throw new ArgumentNullException(nameof(bytes));
			}
			try
			{
				return ReadPlan(new Reader(bytes));
			}
			catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException || e is OverflowException)
			{
				throw new FormatException("The bytes are not a dungeon plan.", e);
			}
		}

		/// <summary>One number for a whole plan: two plans with the same number are the same dungeon.</summary>
		public static ulong Hash(DungeonPlan plan) => Hash(Write(plan));

		/// <summary>The same number, from a plan's bytes.</summary>
		public static ulong Hash(byte[] bytes)
		{
			ulong hash = 14695981039346656037UL;
			foreach (byte b in bytes)
			{
				hash = (hash ^ b) * 1099511628211UL;
			}
			return DungeonRandom.Mix(hash, (ulong)bytes.Length);
		}

		private static DungeonPlan ReadPlan(Reader r)
		{
			byte version = r.Byte();
			if (version != Version && version != WithMovers)
			{
				throw new FormatException("The dungeon plan was written by another version of the game.");
			}
			int sizeX = r.Int(MostSize), sizeY = r.Int(MostSize), sizeZ = r.Int(MostSize);
			if ((long)sizeX * sizeY * sizeZ > MostCells)
			{
				throw new FormatException("The dungeon plan is too large.");
			}
			var plan = new DungeonPlan(sizeX, sizeY, sizeZ);
			r.Plan = plan;
			plan.Seed = r.Long();
			plan.StartSpace = r.Int(int.MaxValue) - 1;
			plan.BossSpace = r.Int(int.MaxValue) - 1;
			plan.Settings = ReadSettings(r);
			ReadUses(r, plan);
			ReadLooks(r, plan);
			ReadSpaces(r, plan, out List<int> named);
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int where = r.Int(int.MaxValue);
				plan.Stairs.Add(new DungeonStair { Id = i, Space = r.Space(where >> 2), Side = where & 3, Foot = r.Cell() });
			}
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int what = r.Int(int.MaxValue);
				plan.Doors.Add(new DungeonDoor { Side = what & 3, Kind = Kind(what >> 2 & 15), Lock = (what >> 6) - 1, From = r.Cell() });
			}
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				plan.Holes.Add(new DungeonHole { Top = r.Cell(), Landing = r.Cell() });
			}
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int what = r.Int((int)TrapKind.Falling * 4 + 3);
				plan.Traps.Add(new DungeonTrap { Side = what & 3, Kind = (TrapKind)(what >> 2), Cell = r.Cell() });
			}
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int where = r.Int(int.MaxValue);
				var vista = new DungeonVista { Space = r.Space(where >> 2), Side = where & 3 };
				r.Cells(vista.Cells);
				plan.Vistas.Add(vista);
			}
			if (plan.StartSpace >= plan.Spaces.Count || plan.BossSpace >= plan.Spaces.Count)
			{
				throw new FormatException("The dungeon plan's start or boss room is not in it.");
			}
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Space >= plan.Spaces.Count || plan[c].Stair >= plan.Stairs.Count)
				{
					throw new FormatException("A cell of the dungeon plan is in no space.");
				}
			}
			ReadFurnishings(r, plan, version == WithMovers);
			ReadEdges(r, plan);
			ReadKits(r, plan);
			string[] labels = plan.Labels();
			for (int i = 0; i < labels.Length; i++)
			{
				if (!named.Contains(i))
				{
					plan.Spaces[i].Label = labels[i];
				}
			}
			if (!r.AtEnd)
			{
				throw new FormatException("There is more behind the dungeon plan.");
			}
			return plan;
		}

		private static EdgeKind Kind(int kind) => kind <= (int)EdgeKind.Window ? (EdgeKind)kind : throw new FormatException("The dungeon plan has a side of no known kind.");

		// ── Settings ──────────────────────────────────────────────────

		/// <summary>What the settings' first byte, less one, says is written of them besides what always is.</summary>
		private const int Sized = 1, Flooded = 2, Lifted = 4, Vast = 8, Linked = 16, Moving = 32, Vaulted = 64;

		private static void WriteSettings(Writer w, DungeonSettings s)
		{
			// The sizes are written only when one is asked for: most dungeons are of the usual size.
			bool sized = s != null && (s.Fits != 0f || s.FitsWide != 0f || s.BossFits != 0f || s.ShortWays != 0f);
			// So are the water, the lifts and the great areas: a dungeon without them has the bytes it had before there were any.
			bool flooded = s != null && s.Flood > 0f, lifted = s != null && s.Lifts != 0, vast = s != null && s.Areas != 0, linked = s != null && (s.Links != 0f || (s.LinkKinds?.Count ?? 0) > 0), moving = s != null && s.Moving != 0f && s.Areas != 0;
			bool vaulted = s != null && s.Cavern != 0;
			w.Byte((byte)(s == null ? 0 : 1 + (sized ? Sized : 0) + (flooded ? Flooded : 0) + (lifted ? Lifted : 0) + (vast ? Vast : 0) + (linked ? Linked : 0) + (moving ? Moving : 0) + (vaulted ? Vaulted : 0)));
			if (s == null)
			{
				return;
			}
			w.Signed(s.MainRooms);
			w.Signed(s.SideRooms);
			w.Signed(s.Floors);
			w.Int((int)s.Direction);
			w.Signed(s.LockedDoors);
			w.Signed(s.SecretRooms);
			w.Signed(s.Loops);
			w.Signed(s.Shortcuts);
			w.Signed(s.Holes);
			w.Signed(s.MiniBosses);
			w.Signed(s.Vistas);
			w.Float(s.Traps);
			w.Float(s.RoomScale);
			w.Float(s.Ruin);
			DungeonMix mix = s.Mix ?? new DungeonMix();
			w.Signed(mix.Changes);
			w.Int(mix.Kits.Count);
			foreach (DungeonMixKit kit in mix.Kits)
			{
				w.Text(kit.Kit);
				w.Float(kit.Share);
				w.Int((int)kit.Where);
				w.Int(kit.Forms.Count);
				foreach (SpaceForm form in kit.Forms)
				{
					w.Byte((byte)form);
				}
			}
			if (sized)
			{
				w.Float(s.Fits);
				w.Float(s.FitsWide);
				w.Float(s.BossFits);
				w.Float(s.ShortWays);
			}
			WriteTexts(w, s.Uses);
			w.Byte((byte)s.Style);
			w.Float(s.Presets);
			w.Float(s.Passages);
			WriteTexts(w, s.OwnRooms);
			if (flooded)
			{
				w.Float(s.Flood);
				w.Byte((byte)(s.FloodBreathable ? 1 : 0));
			}
			if (lifted)
			{
				w.Signed(s.Lifts);
			}
			if (vast)
			{
				w.Signed(s.Areas);
				w.Int(s.AreaKinds?.Count ?? 0);
				for (int i = 0; i < (s.AreaKinds?.Count ?? 0); i++)
				{
					w.Signed(s.AreaKinds[i]);
				}
			}
			if (linked)
			{
				w.Float(s.Links);
				w.Int(s.LinkKinds?.Count ?? 0);
				for (int i = 0; i < (s.LinkKinds?.Count ?? 0); i++)
				{
					w.Signed(s.LinkKinds[i]);
				}
			}
			if (moving)
			{
				w.Float(s.Moving);
			}
			if (vaulted)
			{
				w.Signed(s.Cavern);
			}
		}

		private static void WriteTexts(Writer w, List<string> texts)
		{
			w.Int(texts?.Count ?? 0);
			for (int i = 0; i < (texts?.Count ?? 0); i++)
			{
				w.Text(texts[i]);
			}
		}

		private static void ReadTexts(Reader r, List<string> into)
		{
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				into.Add(r.Text());
			}
		}

		private static DungeonSettings ReadSettings(Reader r)
		{
			byte kind = r.Byte();
			if (kind == 0)
			{
				return null;
			}
			int parts = kind - 1;
			if (parts > (Sized | Flooded | Lifted | Vast | Linked | Moving | Vaulted))
			{
				throw new FormatException("The dungeon plan's settings are of no known kind.");
			}
			var s = new DungeonSettings
			{
				MainRooms = r.Signed(), SideRooms = r.Signed(), Floors = r.Signed(), Direction = (DungeonDirection)r.Int((int)DungeonDirection.Wander),
				LockedDoors = r.Signed(), SecretRooms = r.Signed(), Loops = r.Signed(), Shortcuts = r.Signed(), Holes = r.Signed(), MiniBosses = r.Signed(),
				Vistas = r.Signed(), Traps = r.Float(), RoomScale = r.Float(), Ruin = r.Float(),
				Mix = new DungeonMix { Changes = r.Signed() },
			};
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				var kit = new DungeonMixKit { Kit = r.Text(), Share = r.Float(), Where = (MixPlace)r.Int((int)MixPlace.Secret) };
				kit.Forms.Clear();
				for (int k = 0, forms = r.Count(); k < forms; k++)
				{
					kit.Forms.Add(Form(r.Byte()));
				}
				s.Mix.Kits.Add(kit);
			}
			if ((parts & Sized) != 0)
			{
				s.Fits = r.Float();
				s.FitsWide = r.Float();
				s.BossFits = r.Float();
				s.ShortWays = r.Float();
			}
			ReadTexts(r, s.Uses);
			s.Style = (DungeonStyle)r.Byte();
			if (s.Style > DungeonStyle.Vault)
			{
				throw new FormatException("The dungeon plan's rooms are of no known style.");
			}
			s.Presets = r.Float();
			s.Passages = r.Float();
			ReadTexts(r, s.OwnRooms);
			if ((parts & Flooded) != 0)
			{
				s.Flood = r.Float();
				s.FloodBreathable = r.Byte() != 0;
			}
			if ((parts & Lifted) != 0)
			{
				s.Lifts = r.Signed();
			}
			if ((parts & Vast) != 0)
			{
				s.Areas = r.Signed();
				for (int i = 0, count = r.Count(); i < count; i++)
				{
					s.AreaKinds.Add(r.Signed());
				}
			}
			s.Links = 0f;
			if ((parts & Linked) != 0)
			{
				s.Links = r.Float();
				for (int i = 0, count = r.Count(); i < count; i++)
				{
					s.LinkKinds.Add(r.Signed());
				}
			}
			s.Moving = (parts & Moving) != 0 ? r.Float() : 0f;
			s.Cavern = (parts & Vaulted) != 0 ? r.Signed() : 0;
			return s;
		}

		private static SpaceForm Form(int form) => form <= (int)SpaceForm.Open ? (SpaceForm)form : throw new FormatException("The dungeon plan has a space of no known form.");

		// ── Cells ─────────────────────────────────────────────────────

		/// <summary>What each cell is and whose, as runs of the same.</summary>
		private static void WriteUses(Writer w, DungeonPlan plan)
		{
			int run = 0;
			CellState last = default;
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (run > 0 && s.Use == last.Use && s.Space == last.Space && s.Stair == last.Stair)
				{
					run++;
					continue;
				}
				WriteRun(w, last, run);
				last = s;
				run = 1;
			}
			WriteRun(w, last, run);
		}

		private static bool OfStair(CellUse use) => use == CellUse.Stair || use == CellUse.StairAir;

		private static void WriteRun(Writer w, in CellState s, int run)
		{
			if (run == 0)
			{
				return;
			}
			if ((s.Use == CellUse.Empty) != (s.Space < 0) || OfStair(s.Use) != s.Stair >= 0)
			{
				throw new ArgumentException($"A cell of the plan is {s.Use} in space {s.Space} and flight {s.Stair}, which cannot be.");
			}
			w.Int(run * 8 + (int)s.Use);
			if (s.Space >= 0)
			{
				w.Int(s.Space);
			}
			if (s.Stair >= 0)
			{
				w.Int(s.Stair);
			}
		}

		private static void ReadUses(Reader r, DungeonPlan plan)
		{
			int run = 0;
			CellState s = default;
			foreach (Cell c in plan.AllCells())
			{
				if (run == 0)
				{
					int token = r.Int(int.MaxValue);
					run = token >> 3;
					s.Use = (CellUse)(token & 7);
					if (run == 0)
					{
						throw new FormatException("The dungeon plan's cells are broken.");
					}
					s.Space = s.Use == CellUse.Empty ? -1 : r.Int(int.MaxValue);
					s.Stair = OfStair(s.Use) ? r.Int(int.MaxValue) : -1;
				}
				plan.At(c) = s;
				run--;
			}
			if (run != 0)
			{
				throw new FormatException("The dungeon plan's cells are broken.");
			}
		}

		private const int Wet = 1 << 9, Rubble = 1 << 10, Made = 1 << 11;

		/// <summary>How the floors are raised, cut, flooded and littered, as runs of the same over the cells that are in use.</summary>
		private static void WriteLooks(Writer w, DungeonPlan plan)
		{
			int run = 0, last = 0;
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Use == CellUse.Empty)
				{
					continue;
				}
				if (s.Rise > 3 || s.Climb > 3 || s.StepSide > 3 || s.Cut > CellCut.Arc)
				{
					throw new ArgumentException($"The floor at {c} has a height or a corner that cannot be.");
				}
				int look = s.Rise | s.Climb << 2 | s.StepSide << 4 | (int)s.Cut << 6;
				// One at a time: a choice within the sum above would have IL2CPP keep the bytes' part of it in eight bits.
				if (s.Wet)
				{
					look |= Wet;
				}
				if (s.Rubble)
				{
					look |= Rubble;
				}
				if (s.Made)
				{
					look |= Made;
				}
				if (look != last)
				{
					w.Int(run);
					w.Int(look);
					run = 0;
					last = look;
				}
				run++;
			}
			w.Int(run);
		}

		private static void ReadLooks(Reader r, DungeonPlan plan)
		{
			int run = r.Int(int.MaxValue), look = 0;
			foreach (Cell c in plan.AllCells())
			{
				ref CellState s = ref plan.At(c);
				if (s.Use == CellUse.Empty)
				{
					continue;
				}
				if (run == 0)
				{
					look = r.Int(Made * 2 - 1);
					run = r.Int(int.MaxValue);
					if (run == 0 || (look >> 6 & 7) > (int)CellCut.Arc)
					{
						throw new FormatException("The dungeon plan's cells are broken.");
					}
				}
				s.Rise = (byte)(look & 3);
				s.Climb = (byte)(look >> 2 & 3);
				s.StepSide = (byte)(look >> 4 & 3);
				s.Cut = (CellCut)(look >> 6 & 7);
				s.Wet = (look & Wet) != 0;
				s.Rubble = (look & Rubble) != 0;
				s.Made = (look & Made) != 0;
				run--;
			}
			if (run != 0)
			{
				throw new FormatException("The dungeon plan's cells are broken.");
			}
		}

		// ── What the rooms' presets put in them ───────────────────────

		private static void WriteFurnishings(Writer w, DungeonPlan plan)
		{
			w.Int(plan.Arcs.Count);
			foreach (DungeonArc arc in plan.Arcs)
			{
				w.Int(arc.Storeys * 32 + arc.Radius * 8 + (int)arc.Corner);
				w.Cell(arc.Inner);
			}
			w.Int(plan.Piers.Count);
			foreach (DungeonPier pier in plan.Piers)
			{
				w.Int(pier.Space * 2 + (pier.Low ? 1 : 0));
				w.Cell(pier.Corner);
			}
			w.Int(plan.Landmarks.Count);
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				w.Int(landmark.Space * 4 + landmark.Side);
				w.Cell(landmark.Cell);
				w.Text(landmark.Piece);
				w.Float(landmark.Scale);
			}
			w.Int(plan.RoomMarks.Count);
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				w.Int(mark.Space * 8 + (int)mark.Kind);
				w.Cell(mark.Cell);
			}
			if (plan.Movers.Count > 0)
			{
				w.Int(plan.Movers.Count);
				foreach (DungeonMover mover in plan.Movers)
				{
					w.Int(mover.Space * 512 + mover.Off * 128 + mover.Side * 32 + (int)mover.Kind);
					w.Int(mover.Length * 256 + mover.High);
					w.Cell(mover.From);
				}
			}
		}

		private static void ReadFurnishings(Reader r, DungeonPlan plan, bool movers)
		{
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int what = r.Int(int.MaxValue);
				var arc = new DungeonArc { Storeys = what >> 5, Radius = what >> 3 & 3, Corner = (CellCut)(what & 7), Inner = r.Cell() };
				if (arc.Radius < 2 || arc.Corner < CellCut.NorthEast || arc.Corner > CellCut.NorthWest)
				{
					throw new FormatException("The dungeon plan has a round wall that cannot be.");
				}
				plan.Arcs.Add(arc);
			}
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int what = r.Int(int.MaxValue);
				plan.Piers.Add(new DungeonPier { Space = r.Space(what >> 1), Low = (what & 1) != 0, Corner = r.Cell() });
			}
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int what = r.Int(int.MaxValue);
				plan.Landmarks.Add(new DungeonLandmark { Space = r.Space(what >> 2), Side = what & 3, Cell = r.Cell(), Piece = r.Text(), Scale = r.Float() });
			}
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int what = r.Int(int.MaxValue);
				if ((what & 7) > (int)RoomMarkKind.View)
				{
					throw new FormatException("The dungeon plan has a place for nobody known.");
				}
				plan.RoomMarks.Add(new DungeonRoomMark { Space = r.Space(what >> 3), Kind = (RoomMarkKind)(what & 7), Cell = r.Cell() });
			}
			for (int i = 0, count = movers ? r.Count() : 0; i < count; i++)
			{
				int what = r.Int(int.MaxValue), size = r.Int(int.MaxValue);
				var mover = new DungeonMover { Space = r.Space(what >> 9), Off = what >> 7 & 3, Side = what >> 5 & 3, Kind = (MoverKinds)(what & 31), Length = size >> 8, High = size & 255, From = r.Cell() };
				if (mover.Kind != MoverKinds.Ferry && mover.Kind != MoverKinds.Riser && mover.Kind != MoverKinds.Stones && mover.Kind != MoverKinds.Slabs && mover.Kind != MoverKinds.Draft || mover.Length < 1 || mover.Length > DungeonMovers.MostCells)
				{
					throw new FormatException("The dungeon plan has something in it that moves as nothing does.");
				}
				plan.Movers.Add(mover);
			}
		}

		// ── Spaces ────────────────────────────────────────────────────

		private const int IsRoom = 1, Plain = 2, Named = 4, InOrder = 8;

		private static void WriteSpaces(Writer w, DungeonPlan plan)
		{
			w.Int(plan.Spaces.Count);
			List<Cell>[] inOrder = FloorsInOrder(plan);
			string[] labels = plan.Labels();
			for (int i = 0; i < plan.Spaces.Count; i++)
			{
				DungeonSpace s = plan.Spaces[i];
				bool plain = s.Role == RoomRole.Normal && s.Shape == RoomShape.Hall && s.MainIndex < 0 && s.Key < 0 && s.Height == 1;
				bool named = s.Label != labels[i], ordered = Same(s.Floors, inOrder[i]);
				w.Int((s.IsRoom ? IsRoom : 0) | (plain ? Plain : 0) | (named ? Named : 0) | (ordered ? InOrder : 0) | (int)s.Form << 4 | (int)s.OtherForm << 6 | s.Kit << 8);
				if (!plain)
				{
					w.Int((int)s.Role * 8 + (int)s.Shape);
					if (s.Shape == RoomShape.Preset)
					{
						w.Text(s.Preset);
						w.Int(s.Turn);
					}
					w.Int(s.MainIndex + 1);
					w.Int(s.Key + 1);
					w.Int(s.Height);
				}
				if (named)
				{
					w.Text(s.Label);
				}
				w.Int(s.Zone);
				w.Int(s.Level);
				w.Int(s.MinX);
				w.Int(s.MinZ);
				w.Int(s.SizeX);
				w.Int(s.SizeZ);
				w.Int(s.Depth);
				if (!ordered)
				{
					w.Cells(s.Floors);
				}
			}
		}

		private static void ReadSpaces(Reader r, DungeonPlan plan, out List<int> named)
		{
			named = new List<int>();
			var ordered = new List<int>();
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				int flags = r.Int(int.MaxValue);
				var s = new DungeonSpace { Id = i, IsRoom = (flags & IsRoom) != 0, Form = Form(flags >> 4 & 3), OtherForm = Form(flags >> 6 & 3), Kit = flags >> 8 };
				if ((flags & Plain) == 0)
				{
					int role = r.Int((int)RoomRole.Passage * 8 + 7);
					s.Role = (RoomRole)(role >> 3);
					s.Shape = (role & 7) <= (int)RoomShape.Preset ? (RoomShape)(role & 7) : throw new FormatException("The dungeon plan has a room of no known shape.");
					if (s.Shape == RoomShape.Preset)
					{
						s.Preset = r.Text();
						s.Turn = r.Int(7);
					}
					s.MainIndex = r.Int(int.MaxValue) - 1;
					s.Key = r.Int(int.MaxValue) - 1;
					s.Height = r.Int(MostSize);
				}
				if ((flags & Named) != 0)
				{
					named.Add(i);
					s.Label = r.Text();
				}
				s.Zone = r.Int(int.MaxValue);
				s.Level = r.Int(int.MaxValue);
				s.MinX = r.Int(MostSize);
				s.MinZ = r.Int(MostSize);
				s.SizeX = r.Int(MostSize);
				s.SizeZ = r.Int(MostSize);
				s.Depth = r.Int(int.MaxValue);
				if ((flags & InOrder) != 0)
				{
					ordered.Add(i);
				}
				else
				{
					r.Cells(s.Floors);
				}
				plan.Spaces.Add(s);
			}
			List<Cell>[] inOrder = ordered.Count > 0 ? FloorsInOrder(plan) : null;
			foreach (int i in ordered)
			{
				plan.Spaces[i].Floors.AddRange(inOrder[i]);
			}
		}

		/// <summary>Each space's floor cells as they lie on the grid.</summary>
		private static List<Cell>[] FloorsInOrder(DungeonPlan plan)
		{
			var floors = new List<Cell>[plan.Spaces.Count];
			for (int i = 0; i < floors.Length; i++)
			{
				floors[i] = new List<Cell>();
			}
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Use == CellUse.Floor && s.Space < floors.Length)
				{
					floors[s.Space].Add(c);
				}
			}
			return floors;
		}

		private static bool Same(List<Cell> a, List<Cell> b)
		{
			if (a.Count != b.Count)
			{
				return false;
			}
			for (int i = 0; i < a.Count; i++)
			{
				if (a[i] != b[i])
				{
					return false;
				}
			}
			return true;
		}

		// ── Sides ─────────────────────────────────────────────────────

		/// <summary>A plan with the same cells whose sides are what the lists say they should be.</summary>
		private static DungeonPlan Expected(DungeonPlan plan)
		{
			var guess = new DungeonPlan(plan.SizeX, plan.SizeY, plan.SizeZ);
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				s.North = s.East = s.South = s.West = EdgeKind.Undecided;
				guess.At(c) = s;
			}
			guess.Spaces.AddRange(plan.Spaces);
			guess.Stairs.AddRange(plan.Stairs);
			foreach (DungeonSpace space in plan.Spaces)
			{
				for (int i = 1; i < space.Floors.Count && !space.IsRoom; i++)
				{
					int side = SideTo(space.Floors[i - 1], space.Floors[i]);
					if (side >= 0)
					{
						guess.SetEdge(space.Floors[i - 1], side, EdgeKind.Open);
					}
				}
			}
			foreach (DungeonStair stair in plan.Stairs)
			{
				guess.SetEdge(stair.Foot, stair.Side, EdgeKind.Open);
				guess.SetEdge(stair.Run(0), stair.Side, EdgeKind.Open);
				guess.SetEdge(stair.Run(0).Up(), stair.Side, EdgeKind.Open);
				guess.SetEdge(stair.Run(1).Up(), stair.Side, EdgeKind.Open);
			}
			foreach (DungeonDoor door in plan.Doors)
			{
				guess.SetEdge(door.From, door.Side, door.Kind);
			}
			foreach (DungeonVista vista in plan.Vistas)
			{
				foreach (Cell c in vista.Cells)
				{
					guess.SetEdge(c, vista.Side, EdgeKind.Vista);
				}
			}
			guess.Resolve();
			return guess;
		}

		private static int SideTo(Cell from, Cell to)
		{
			for (int side = 0; side < 4; side++)
			{
				if (from.Step(side) == to)
				{
					return side;
				}
			}
			return -1;
		}

		private static void WriteEdges(Writer w, DungeonPlan plan)
		{
			DungeonPlan guess = Expected(plan);
			// Both faces of a side are the same, so half of them say it all; should they ever differ, all four are written.
			int faces = 2;
			foreach (Cell c in plan.AllCells())
			{
				for (int side = 2; side < 4; side++)
				{
					Cell n = c.Step(side);
					EdgeKind other = plan.Inside(n) ? plan[n][Sides.Back(side)] : guess[c][side];
					if (plan[c][side] != other)
					{
						faces = 4;
					}
				}
			}
			var wrong = new List<int>();
			int at = 0, last = 0;
			foreach (Cell c in plan.AllCells())
			{
				for (int side = 0; side < faces; side++, at++)
				{
					if (plan[c][side] != guess[c][side])
					{
						wrong.Add((at - last) * 16 + (int)plan[c][side]);
						last = at;
					}
				}
			}
			w.Int(wrong.Count * 2 + (faces == 4 ? 1 : 0));
			foreach (int one in wrong)
			{
				w.Int(one);
			}
		}

		private static void ReadEdges(Reader r, DungeonPlan plan)
		{
			DungeonPlan guess = Expected(plan);
			foreach (Cell c in plan.AllCells())
			{
				plan.At(c) = guess[c];
			}
			int count = r.Int(int.MaxValue), faces = (count & 1) != 0 ? 4 : 2, at = 0;
			for (count >>= 1; count > 0; count--)
			{
				int one = r.Int(int.MaxValue);
				at = checked(at + (one >> 4));
				Cell c = r.CellAt(at / faces);
				int side = at % faces;
				if (faces == 2)
				{
					plan.SetEdge(c, side, Kind(one & 15));
				}
				else
				{
					plan.At(c)[side] = Kind(one & 15);
				}
			}
		}

		// ── Kits ──────────────────────────────────────────────────────

		/// <summary>The corridors that go from one kit to another: which kit, and which of their cells, as runs of one kit and the other.</summary>
		private static void WriteKits(Writer w, DungeonPlan plan)
		{
			w.Int(plan.Seams.Count);
			foreach (DungeonSeam seam in plan.Seams)
			{
				w.Int(seam.Side);
				w.Cell(seam.Cell);
			}
			var kits = new int[plan.Spaces.Count];
			var runs = new List<int>[plan.Spaces.Count];
			var other = new bool[plan.Spaces.Count];
			int found = 0;
			foreach (Cell c in plan.AllCells())
			{
				int space = plan[c].Space;
				if (space < 0)
				{
					continue;
				}
				bool far = plan.OtherKits.TryGetValue(c, out int kit);
				List<int> run = runs[space] ??= new List<int> { 0 };
				if (far)
				{
					if (run.Count > 1 && kits[space] != kit)
					{
						throw new ArgumentException($"Space {space} is built from more than two kits.");
					}
					found++;
					kits[space] = kit;
				}
				if (far != other[space])
				{
					run.Add(0);
					other[space] = far;
				}
				run[run.Count - 1]++;
			}
			if (found != plan.OtherKits.Count)
			{
				throw new ArgumentException("A kit is given for a cell that is not there.");
			}
			for (int i = 0; i < runs.Length; i++)
			{
				if (runs[i] == null || runs[i].Count < 2)
				{
					continue;
				}
				w.Int(i + 1);
				w.Int(kits[i]);
				w.Int(runs[i].Count);
				foreach (int run in runs[i])
				{
					w.Int(run);
				}
			}
			w.Int(0);
		}

		private static void ReadKits(Reader r, DungeonPlan plan)
		{
			for (int i = 0, count = r.Count(); i < count; i++)
			{
				plan.Seams.Add(new DungeonSeam { Side = r.Int(3), Cell = r.Cell() });
			}
			List<Cell>[] cells = null;
			for (int space = r.Int(plan.Spaces.Count); space > 0; space = r.Int(plan.Spaces.Count))
			{
				if (cells == null)
				{
					cells = new List<Cell>[plan.Spaces.Count];
					foreach (Cell c in plan.AllCells())
					{
						if (plan[c].Space >= 0)
						{
							(cells[plan[c].Space] ??= new List<Cell>()).Add(c);
						}
					}
				}
				int kit = r.Int(int.MaxValue), at = 0;
				List<Cell> mine = cells[space - 1] ?? throw new FormatException("The dungeon plan's kits are broken.");
				for (int i = 0, count = r.Count(); i < count; i++)
				{
					for (int run = r.Int(mine.Count); run > 0; run--, at++)
					{
						if ((i & 1) != 0)
						{
							plan.OtherKits[mine[at]] = kit;
						}
					}
				}
			}
		}

		// ── Bytes ─────────────────────────────────────────────────────

		private sealed class Writer
		{
			private readonly DungeonPlan plan;
			private readonly List<byte> bytes = new List<byte>(2048);

			public Writer(DungeonPlan plan)
			{
				this.plan = plan ?? throw new ArgumentNullException(nameof(plan));
			}

			public byte[] Done() => bytes.ToArray();
			public void Byte(byte value) => bytes.Add(value);

			/// <summary>Seven bits to a byte, so small numbers take one.</summary>
			public void Int(int value)
			{
				if (value < 0)
				{
					throw new ArgumentException($"{value} has no place in a dungeon plan.");
				}
				Unsigned((uint)value);
			}

			public void Signed(int value) => Unsigned((uint)(value << 1 ^ value >> 31));

			private void Unsigned(uint value)
			{
				for (; value >= 128; value >>= 7)
				{
					bytes.Add((byte)(value | 128));
				}
				bytes.Add((byte)value);
			}

			public void Long(ulong value)
			{
				for (int i = 0; i < 64; i += 8)
				{
					bytes.Add((byte)(value >> i));
				}
			}

			public void Float(float value)
			{
				int bits = BitConverter.SingleToInt32Bits(value);
				for (int i = 0; i < 32; i += 8)
				{
					bytes.Add((byte)(bits >> i));
				}
			}

			public void Text(string value)
			{
				if (value == null)
				{
					Int(0);
					return;
				}
				byte[] text = Encoding.UTF8.GetBytes(value);
				Int(text.Length + 1);
				bytes.AddRange(text);
			}

			public void Cell(Cell c)
			{
				if (!plan.Inside(c))
				{
					throw new ArgumentException($"{c} is outside the dungeon.");
				}
				Int((c.Y * plan.SizeZ + c.Z) * plan.SizeX + c.X);
			}

			/// <summary>A list of cells as the way from one to the next.</summary>
			public void Cells(List<Cell> cells)
			{
				Int(cells.Count);
				if (cells.Count == 0)
				{
					return;
				}
				Cell(cells[0]);
				for (int i = 1; i < cells.Count; i++)
				{
					Cell last = cells[i - 1];
					int side = SideTo(last, cells[i]);
					if (side >= 0)
					{
						int run = 1;
						while (i + 1 < cells.Count && cells[i].Step(side) == cells[i + 1])
						{
							i++;
							run++;
						}
						Int(run * 8 + side);
						continue;
					}
					int flight = -1;
					for (int k = 0; k < 8; k++)
					{
						if (last.Step(k & 3, 3).Up(k < 4 ? 1 : -1) == cells[i])
						{
							flight = k;
						}
					}
					if (flight >= 0)
					{
						Int(flight * 8 + Flight);
						continue;
					}
					Int(Jump);
					Cell(cells[i]);
				}
			}
		}

		private sealed class Reader
		{
			private readonly byte[] bytes;
			private int at;
			public DungeonPlan Plan;

			public Reader(byte[] bytes)
			{
				this.bytes = bytes;
			}

			public bool AtEnd => at == bytes.Length;
			public byte Byte() => at < bytes.Length ? bytes[at++] : throw new FormatException("The dungeon plan is cut short.");

			private uint Unsigned()
			{
				uint value = 0;
				for (int shift = 0; shift < 35; shift += 7)
				{
					byte b = Byte();
					value |= (uint)(b & 127) << shift;
					if (b < 128)
					{
						return value;
					}
				}
				throw new FormatException("The dungeon plan has a number that never ends.");
			}

			public int Int(int most)
			{
				uint value = Unsigned();
				return value <= (uint)most ? (int)value : throw new FormatException("The dungeon plan has a number that is too large.");
			}

			/// <summary>How many of something follow: never more than there are bytes left.</summary>
			public int Count() => Int(bytes.Length - at);

			public int Signed()
			{
				uint value = Unsigned();
				return (int)(value >> 1) ^ -(int)(value & 1);
			}

			public ulong Long()
			{
				ulong value = 0;
				for (int i = 0; i < 64; i += 8)
				{
					value |= (ulong)Byte() << i;
				}
				return value;
			}

			public float Float()
			{
				int bits = 0;
				for (int i = 0; i < 32; i += 8)
				{
					bits |= Byte() << i;
				}
				return BitConverter.Int32BitsToSingle(bits);
			}

			public string Text()
			{
				int length = Int(int.MaxValue) - 1;
				if (length < 0)
				{
					return null;
				}
				if (length > bytes.Length - at)
				{
					throw new FormatException("The dungeon plan is cut short.");
				}
				at += length;
				return Encoding.UTF8.GetString(bytes, at - length, length);
			}

			public int Space(int id) => id < Plan.Spaces.Count ? id : throw new FormatException("The dungeon plan speaks of a space that is not in it.");

			public Cell Cell() => CellAt(Int(int.MaxValue));

			public Cell CellAt(int index)
			{
				if (index < 0 || index >= Plan.SizeX * Plan.SizeY * Plan.SizeZ)
				{
					throw new FormatException("The dungeon plan speaks of a cell outside it.");
				}
				return new Cell(index % Plan.SizeX, index / (Plan.SizeX * Plan.SizeZ), index / Plan.SizeX % Plan.SizeZ);
			}

			public void Cells(List<Cell> into)
			{
				int count = Int(Plan.SizeX * Plan.SizeY * Plan.SizeZ);
				if (count == 0)
				{
					return;
				}
				into.Add(Cell());
				while (into.Count < count)
				{
					int token = Int(int.MaxValue), what = token & 7, run = token >> 3;
					Cell last = into[into.Count - 1];
					if (what < Flight)
					{
						if (run == 0 || run > count - into.Count)
						{
							throw new FormatException("The dungeon plan's cells are broken.");
						}
						for (int k = 1; k <= run; k++)
						{
							Add(into, last.Step(what, k));
						}
					}
					else if (what == Flight && run < 8)
					{
						Add(into, last.Step(run & 3, 3).Up(run < 4 ? 1 : -1));
					}
					else if (token == Jump)
					{
						into.Add(Cell());
					}
					else
					{
						throw new FormatException("The dungeon plan's cells are broken.");
					}
				}
			}

			private void Add(List<Cell> into, Cell c)
			{
				into.Add(Plan.Inside(c) ? c : throw new FormatException("The dungeon plan speaks of a cell outside it."));
			}
		}
	}
}
