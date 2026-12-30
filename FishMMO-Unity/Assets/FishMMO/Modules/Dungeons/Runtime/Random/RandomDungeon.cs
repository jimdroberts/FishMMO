using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What a random dungeon is made from, read out of its design on the main thread. <see cref="Make"/> turns it into a
	/// dungeon and touches nothing of the engine's, so it runs on any thread.
	/// </summary>
	public sealed class RandomDungeonOrder
	{
		public readonly ulong Seed;
		public readonly int Variant;
		private readonly DungeonSettings settings;
		internal readonly IDungeonPieceSet pieces;
		/// <summary>The sizes of those who may live there, height and width: empty for whom nobody chose.</summary>
		private readonly List<Vector2> creatures = new List<Vector2>(), champions = new List<Vector2>(), bosses = new List<Vector2>();

		/// <param name="dwellers">Who may live there; null when nobody asks whether they fit.</param>
		public RandomDungeonOrder(DungeonSettings settings, IDungeonPieceSet pieces, ulong seed, int variant = 0, RandomDungeonDwellers dwellers = null)
		{
			void Read(List<RandomDungeonCreature> from, List<Vector2> to) => from?.ForEach(one => to.Add(new Vector2(one.Height, one.Width)));
			Read(dwellers?.Creatures, creatures);
			Read(dwellers?.Champions, champions);
			Read(dwellers?.Bosses, bosses);
			this.settings = settings.Clamped();
			// Nobody made any land for it to look out over.
			this.settings.Vistas = 0;
			this.pieces = pieces;
			Seed = seed;
			Variant = variant;
		}

		/// <summary>Reads a design for a seed. Main thread only.</summary>
		/// <returns>Null when the design has nothing to build from.</returns>
		public static RandomDungeonOrder For(RandomDungeonDesign design, ulong seed)
		{
			int variant = design != null ? design.VariantOf(seed) : -1;
			return variant >= 0 ? For(design, seed, variant) : null;
		}

		/// <summary>Reads one variant of a design. Main thread only.</summary>
		public static RandomDungeonOrder For(RandomDungeonDesign design, ulong seed, int variant) => For(design, seed, variant, null);

		/// <summary>Reads one variant of a design. Main thread only.</summary>
		/// <param name="read">Another order of the same variant, whose kits are not read again; or null.</param>
		public static RandomDungeonOrder For(RandomDungeonDesign design, ulong seed, int variant, RandomDungeonOrder read)
		{
			RandomDungeonVariant picked = design.Variants[variant];
			return new RandomDungeonOrder(picked.Settings, read != null ? read.pieces : DungeonKit.Snapshot(picked.Kits), seed, variant, picked.Dwellers);
		}

		/// <summary>Plans the dungeon and lays its pieces. Any thread.</summary>
		/// <exception cref="InvalidOperationException">Nothing could be built from this seed.</exception>
		public RandomDungeon Make()
		{
			DungeonPlan plan = DungeonGenerator.Generate(settings, Seed);
			return new RandomDungeon(this, plan, DungeonPlacer.Place(plan, pieces));
		}

		/// <summary>
		/// Lays the pieces of a plan the server has sent, in steps: for a browser, which has no other thread, and where working the plan
		/// out as well would hold everything up for seconds.
		/// </summary>
		/// <param name="sent">The server's <see cref="RandomDungeon.PlanBytes"/>.</param>
		/// <param name="done">Given the dungeon with the last step.</param>
		/// <exception cref="FormatException">They are not a plan.</exception>
		public IEnumerator<int> Lay(byte[] sent, Action<RandomDungeon> done)
		{
			DungeonPlan plan = DungeonPlanCodec.Read(sent);
			yield return 0;
			DungeonBuild build = null;
			IEnumerator<int> steps = DungeonPlacer.Steps(plan, pieces, made => build = made);
			while (steps.MoveNext())
			{
				yield return steps.Current;
			}
			var dungeon = new RandomDungeon(this, plan, build, sent);
			yield return 0;
			done(dungeon.Foresee());
		}

		/// <summary>
		/// Why a dungeon cannot be used, though nothing is wrong with it: it is larger than its place, or none of those who
		/// should live in one of its rooms fits in there. Null when it can. Any thread.
		/// </summary>
		public string Unfit(RandomDungeon dungeon)
		{
			DungeonPlan plan = dungeon.Plan;
			string large = RandomDungeonSlots.TooLarge(plan);
			if (large != null)
			{
				return large;
			}
			foreach (DungeonMark mark in dungeon.Build.Marks)
			{
				List<Vector2> who = mark.Kind == DungeonMarkKind.Enemies || mark.Kind == DungeonMarkKind.Lookout ? creatures : mark.Kind == DungeonMarkKind.StrongEnemy ? champions : mark.Kind == DungeonMarkKind.Boss ? bosses : null;
				DungeonSpace room = who != null ? plan.Spaces[mark.Space] : null;
				if (who != null && who.Count > 0 && !who.Exists(one => one.x <= 0f || DungeonBodies.Fits(plan, room, one.x, one.y, dungeon.Scale, out _)))
				{
					return mark.Kind == DungeonMarkKind.Boss ? "its boss's room is too small for every boss" : mark.Kind == DungeonMarkKind.StrongEnemy ? "a champion's room is too small for every champion"
						: "a room is too small for every creature that should live in it";
				}
			}
			return null;
		}
	}

	/// <summary>
	/// Finds the seed a run is played on: the one it was given, or, when no dungeon that can be finished comes of it, the next
	/// one after it. Only the server looks; its players are told the seed it found.
	/// </summary>
	/// <remarks>
	/// Each seed's next is worked out from it alone, so a daily or fixed dungeon that has to move on is still the same one
	/// everywhere and every time.
	/// </remarks>
	public sealed class RandomDungeonSearch
	{
		/// <summary>Seeds looked at before the dungeon is given up.</summary>
		public const int Seeds = 8;

		private readonly List<RandomDungeonOrder> orders = new List<RandomDungeonOrder>();

		/// <summary>What was wrong with each seed that was passed over. Read it once <see cref="Make"/> is done.</summary>
		public readonly List<string> PassedOver = new List<string>();

		/// <summary>Reads the design for the seeds that may be needed. Main thread only.</summary>
		/// <returns>Null when the design has nothing to build from.</returns>
		public static RandomDungeonSearch For(RandomDungeonDesign design, ulong seed)
		{
			var search = new RandomDungeonSearch();
			for (int i = 0; i < Seeds; i++, seed = RandomDungeonSeed.Next(seed))
			{
				int variant = design != null ? design.VariantOf(seed) : -1;
				if (variant < 0)
				{
					return null;
				}
				search.orders.Add(RandomDungeonOrder.For(design, seed, variant, search.orders.Find(order => order.Variant == variant)));
			}
			return search;
		}

		/// <summary>Makes the first dungeon that can be finished. Any thread.</summary>
		/// <exception cref="InvalidOperationException">None of the seeds gave one.</exception>
		public RandomDungeon Make() => First(orders, order => order.Make(), PassedOver);

		internal static RandomDungeon First(IReadOnlyList<RandomDungeonOrder> orders, Func<RandomDungeonOrder, RandomDungeon> make, List<string> passedOver)
		{
			foreach (RandomDungeonOrder order in orders)
			{
				string wrong;
				try
				{
					RandomDungeon made = make(order);
					List<string> problems = DungeonProof.Check(made.Build);
					string unfit = order.Unfit(made);
					if (unfit != null)
					{
						problems.Add(unfit);
					}
					if (problems.Count == 0)
					{
						return made;
					}
					wrong = string.Join(" ", problems);
				}
				catch (Exception exception)
				{
					// Whatever it was, the next seed is another dungeon.
					wrong = exception is InvalidOperationException ? exception.Message : exception.ToString();
				}
				passedOver.Add($"seed {order.Seed}, variant {order.Variant}: {wrong}");
			}
			throw new InvalidOperationException($"none of {orders.Count} seeds gave a dungeon that can be finished");
		}
	}

	/// <summary>A random dungeon as plain data: the same on the server and on every client that has its seed.</summary>
	public sealed class RandomDungeon
	{
		public readonly ulong Seed;
		public readonly int Variant;
		public readonly DungeonPlan Plan;
		public readonly DungeonBuild Build;
		public readonly byte[] PlanBytes;
		/// <summary>How many metres of the world a metre of the plan is.</summary>
		public readonly float Scale;
		/// <summary>
		/// What the server and its clients compare: the whole plan, how many pieces were laid and the ground of what is sculpted. Not the pieces' places, which
		/// are fractions and may differ in the last digit between two processors.
		/// </summary>
		public readonly ulong Hash;
		/// <summary>The blocks its spaces are cut into, worked out here so that nobody has to on the main thread.</summary>
		private readonly DungeonSectors sectors;
		private HashSet<(int, int)> neighbours;

		/// <summary>What <see cref="Hash"/> is made of, for a log: where two do not agree, this says what differs.</summary>
		public string HashWords { get; }

		/// <param name="bytes">The plan's, when somebody has them already.</param>
		public RandomDungeon(RandomDungeonOrder order, DungeonPlan plan, DungeonBuild build, byte[] bytes = null)
		{
			Seed = order.Seed;
			Variant = order.Variant;
			Plan = plan;
			Build = build;
			PlanBytes = bytes ?? DungeonPlanCodec.Write(plan);
			sectors = new DungeonSectors(plan);
			Scale = DungeonScale.Of(plan.Settings);
			ulong planned = DungeonPlanCodec.Hash(PlanBytes), shaped = 0UL;
			Hash = DungeonRandom.Mix(planned, (ulong)build.Pieces.Count);
			if (order.pieces is IDungeonSculptLooks sculpted)
			{
				shaped = DungeonSculpt.Hash(plan, sculpted.Sculpts);
				Hash = DungeonRandom.Mix(Hash, shaped);
			}
			HashWords = $"{Hash:X16} (plan {planned:X16}, {build.Pieces.Count} pieces, shapes {shaped:X16})";
		}

		/// <summary>Works out beforehand what only somebody who looks at it asks for. Any thread, before anybody else has it.</summary>
		public RandomDungeon Foresee()
		{
			neighbours = DungeonLayout.Neighbours(Plan);
			return this;
		}

		/// <summary>The dungeon as the building component takes it. Main thread only; the caller destroys it.</summary>
		public DungeonLayout Layout(IReadOnlyList<DungeonKit> kits)
		{
			var layout = ScriptableObject.CreateInstance<DungeonLayout>();
			layout.name = "Random Dungeon";
			layout.hideFlags = HideFlags.DontSave;
			layout.SetKits(kits);
			layout.Take(Plan, PlanBytes, sectors, neighbours);
			layout.Repeats = Mathf.RoundToInt(Scale);
			layout.Pack(Build.Pieces);
			return layout;
		}

		/// <summary>Lets go of what only its building is put together from.</summary>
		internal void Rest()
		{
			Empty(Build.Pieces);
			Empty(Build.Flames);
			Empty(Build.Props);
			Empty(Build.Pillars);
		}

		private static void Empty<T>(List<T> list)
		{
			list.Clear();
			list.TrimExcess();
		}

		/// <summary>The box all its floors, rooms and flights lie in, from the grid's corner in metres of the world.</summary>
		public Bounds Bounds
		{
			get
			{
				var size = new Vector3(Plan.SizeX * DungeonPlan.CellSize, Plan.SizeY * DungeonPlan.StoreyHeight, Plan.SizeZ * DungeonPlan.CellSize) * Scale;
				return new Bounds(size * 0.5f, size);
			}
		}

		/// <summary>Where the n-th player to arrive stands, from the grid's corner in the plan's metres.</summary>
		public DungeonMark Arrival(int index)
		{
			int count = 0;
			foreach (DungeonMark mark in Build.Marks)
			{
				count += mark.Kind == DungeonMarkKind.Arrive ? 1 : 0;
			}
			int wanted = count > 0 ? index % count : 0;
			foreach (DungeonMark mark in Build.Marks)
			{
				if (mark.Kind == DungeonMarkKind.Arrive && wanted-- == 0)
				{
					return mark;
				}
			}
			return new DungeonMark { Position = Plan.Spaces.Count > 0 ? Plan.Stand(Plan.Spaces[Plan.StartSpace].Floors[0]) : Vector3.zero, Facing = Vector3.forward };
		}
	}
}
