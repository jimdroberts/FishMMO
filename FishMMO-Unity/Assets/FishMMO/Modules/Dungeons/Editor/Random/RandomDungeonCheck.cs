#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a run of <see cref="RandomDungeonCheck.Seeds"/> found.</summary>
	public sealed class RandomDungeonReport
	{
		public int Seeds, Failed;
		/// <summary>Seeds that gave a sound dungeon the game would not use, because it is too large or somebody has no room: it takes the next seed.</summary>
		public int PassedOver;
		/// <summary>How many of the seeds came out as each of the design's variants.</summary>
		public int[] ByVariant;
		public double MedianMilliseconds, WorstMilliseconds;
		public int FewestSpaces = int.MaxValue, MostSpaces;
		/// <summary>The first few things that went wrong, each with its seed.</summary>
		public readonly List<string> Problems = new List<string>();
		public bool Ok => Failed == 0 && Problems.Count == 0;

		public override string ToString()
		{
			var text = new StringBuilder($"{Seeds} seeds, {Failed} failed, {FewestSpaces}-{MostSpaces} spaces, {MedianMilliseconds:0} ms each, {WorstMilliseconds:0} at worst.");
			if (PassedOver > 0)
			{
				text.Append($" {PassedOver} would be passed over for the next seed.");
			}
			foreach (string problem in Problems)
			{
				text.Append('\n').Append(problem);
			}
			return text.ToString();
		}
	}

	/// <summary>
	/// Looks at a random design before anybody plays it: a plan, a building to look at in the scene view, and a great many seeds
	/// tried one after another.
	/// </summary>
	public static class RandomDungeonCheck
	{
		private const string PreviewName = "Random Dungeon Preview";
		private const int MostProblems = 12;
		/// <summary>Dungeons looked at for each variant before a design is built, and how many of them may be passed over: a run tries only a few seeds.</summary>
		private const int Samples = 40, MostPassedOver = 8;

		/// <summary>What stops a design from being built, in plain words; empty when nothing does.</summary>
		public static List<string> Problems(RandomDungeonDesign design)
		{
			var problems = new List<string>();
			if (design.VariantOf(0) < 0)
			{
				problems.Add("It has no variant to build: give one a kit and a weight.");
			}
			for (int i = 0; i < design.Variants.Count; i++)
			{
				RandomDungeonVariant variant = design.Variants[i];
				string name = string.IsNullOrEmpty(variant?.Name) ? $"Variant {i + 1}" : variant.Name;
				if (variant == null || variant.Settings == null || variant.Kits == null || variant.Weight <= 0f)
				{
					continue;
				}
				DungeonMix mix = variant.Settings.Mix;
				int named = mix != null && mix.Any ? mix.Names().Count : 1;
				if (variant.Kits.Contains(null))
				{
					problems.Add($"{name} has an empty line among its kits.");
				}
				else if (variant.Kits.Count != named)
				{
					problems.Add($"{name} has {variant.Kits.Count} kits where its mix names {named}.");
				}
			}
			return problems;
		}

		/// <summary>The dungeon a seed turns a design into, or null when it has nothing to build from.</summary>
		public static RandomDungeon Plan(RandomDungeonDesign design, ulong seed) => RandomDungeonOrder.For(design, seed)?.Make();

		/// <summary>The same for one variant, whatever the seed would have picked.</summary>
		public static RandomDungeon Plan(RandomDungeonDesign design, ulong seed, int variant) => RandomDungeonOrder.For(design, seed, variant).Make();

		/// <summary>
		/// Stands a dungeon in the open scene to be looked at, in place of the last one. It is never saved, and it has no doors:
		/// those come from the server.
		/// </summary>
		public static DungeonBuilding Preview(RandomDungeonDesign design, RandomDungeon dungeon, Vector3 origin)
		{
			ClearPreview();
			var shown = new GameObject(PreviewName) { hideFlags = HideFlags.DontSave };
			shown.SetActive(false);
			shown.transform.position = origin;
			shown.transform.localScale = Vector3.one * dungeon.Scale;
			DungeonBuilding building = shown.AddComponent<DungeonBuilding>();
			building.Design = dungeon.Layout(design.Variants[dungeon.Variant].Kits);
			shown.SetActive(true);
			building.Raise(true);
			return building;
		}

		public static void ClearPreview()
		{
			foreach (DungeonBuilding building in Resources.FindObjectsOfTypeAll<DungeonBuilding>())
			{
				if (building.name != PreviewName)
				{
					continue;
				}
				DungeonLayout layout = building.Layout;
				building.Lower();
				UnityEngine.Object.DestroyImmediate(building.gameObject);
				if (layout != null)
				{
					UnityEngine.Object.DestroyImmediate(layout);
				}
			}
		}

		/// <summary>
		/// Makes a design's dungeon from many seeds and looks at each: that it can be made and played to its boss, that every lock
		/// has what opens it, and that the same seed gives the same dungeon again.
		/// </summary>
		/// <param name="progress">Told how far it is, 0 to 1; answers false to stop.</param>
		public static RandomDungeonReport Seeds(RandomDungeonDesign design, int count, ulong first = 1, Func<float, bool> progress = null)
		{
			var report = new RandomDungeonReport { ByVariant = new int[design.Variants.Count] };
			report.Problems.AddRange(Problems(design));
			if (report.Problems.Count > 0)
			{
				return report;
			}
			// Who lives there is worked out on a copy, so that looking changes nothing.
			RandomDungeonDesign looked = UnityEngine.Object.Instantiate(design);
			try
			{
				RandomDungeonWho.Settle(looked, false);
				Try(looked, count, first, progress, report);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(looked);
			}
			if (report.PassedOver * Samples > MostPassedOver * report.Seeds)
			{
				report.Problems.Add($"{report.PassedOver} of {report.Seeds} dungeons are too large, or have no room for somebody who should live there.");
			}
			return report;
		}

		private static void Try(RandomDungeonDesign design, int count, ulong first, Func<float, bool> progress, RandomDungeonReport report)
		{
			var took = new List<double>(count);
			for (int i = 0; i < count; i++)
			{
				if (progress != null && !progress((float)i / count))
				{
					break;
				}
				ulong seed = DungeonRandom.Mix(first, (ulong)i);
				report.Seeds++;
				List<string> wrong;
				try
				{
					// The kits are read here; the second one is made on another thread, as the game makes it.
					RandomDungeonOrder again = RandomDungeonOrder.For(design, seed);
					Task<RandomDungeon> second = Task.Run(again.Make);
					var clock = Stopwatch.StartNew();
					RandomDungeon dungeon = Plan(design, seed);
					took.Add(clock.Elapsed.TotalMilliseconds);
					wrong = Faults(dungeon);
					report.PassedOver += again.Unfit(dungeon) != null ? 1 : 0;
					string different = Different(dungeon, second.GetAwaiter().GetResult());
					if (different != null)
					{
						wrong.Add($"made twice, {different} differs");
					}
					report.ByVariant[dungeon.Variant]++;
					report.FewestSpaces = Math.Min(report.FewestSpaces, dungeon.Plan.Spaces.Count);
					report.MostSpaces = Math.Max(report.MostSpaces, dungeon.Plan.Spaces.Count);
				}
				catch (Exception exception)
				{
					wrong = new List<string> { exception.Message };
				}
				if (wrong.Count > 0)
				{
					report.Failed++;
					if (report.Problems.Count < MostProblems)
					{
						report.Problems.Add($"Seed {seed}: {string.Join("; ", wrong)}.");
					}
				}
			}
			took.Sort();
			if (took.Count > 0)
			{
				report.MedianMilliseconds = took[took.Count / 2];
				report.WorstMilliseconds = took[took.Count - 1];
			}
		}

		/// <summary>
		/// Why a design is not built, in plain words, or null: dungeons too large for their place, or somebody with no room. The
		/// game passes over a seed that gives one, so a few are no harm; a design that gives many is changed here, not there.
		/// </summary>
		/// <remarks>Reads <see cref="RandomDungeonVariant.Dwellers"/>, so the design is settled first.</remarks>
		public static string Refusal(RandomDungeonDesign design)
		{
			var wrong = new List<string>();
			for (int v = 0; v < design.Variants.Count; v++)
			{
				RandomDungeonVariant variant = design.Variants[v];
				if (variant == null || variant.Weight <= 0f || variant.Settings == null || variant.Kits == null || variant.Kits.Count == 0)
				{
					continue;
				}
				string name = string.IsNullOrEmpty(variant.Name) ? $"Variant {v + 1}" : variant.Name;
				var nowhere = new List<(RandomDungeonCreature who, DungeonMarkKind where)>();
				variant.Dwellers.Creatures.ForEach(one => nowhere.Add((one, DungeonMarkKind.Enemies)));
				variant.Dwellers.Champions.ForEach(one => nowhere.Add((one, DungeonMarkKind.StrongEnemy)));
				variant.Dwellers.Bosses.ForEach(one => nowhere.Add((one, DungeonMarkKind.Boss)));
				nowhere.RemoveAll(one => one.who.Height <= 0f);
				var asked = new HashSet<DungeonMarkKind>();
				int large = 0, narrow = 0;
				string example = null;
				var orders = new RandomDungeonOrder[Samples];
				for (int i = 0; i < Samples; i++)
				{
					// The design's own number first: it may be the only one there ever is.
					orders[i] = RandomDungeonOrder.For(design, i == 0 ? design.Own : DungeonRandom.Mix(design.Own, (ulong)i), v, orders[0]);
				}
				var made = new RandomDungeon[Samples];
				Parallel.For(0, Samples, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
				{
					try
					{
						made[i] = orders[i].Make();
					}
					catch (InvalidOperationException)
					{
						// The game passes over it as well.
					}
				});
				for (int i = 0; i < Samples; i++)
				{
					RandomDungeonOrder order = orders[i];
					RandomDungeon dungeon = made[i];
					made[i] = null;
					if (dungeon == null)
					{
						continue;
					}
					string tooLarge = RandomDungeonSlots.TooLarge(dungeon.Plan), unfit = order.Unfit(dungeon);
					large += tooLarge != null ? 1 : 0;
					narrow += tooLarge == null && unfit != null ? 1 : 0;
					example ??= unfit;
					foreach (DungeonMark mark in dungeon.Build.Marks)
					{
						asked.Add(mark.Kind);
						nowhere.RemoveAll(one => one.where == mark.Kind && DungeonBodies.Fits(dungeon.Plan, dungeon.Plan.Spaces[mark.Space], one.who.Height, one.who.Width, dungeon.Scale, out _));
					}
				}
				var said = new HashSet<string>(StringComparer.Ordinal);
				foreach ((RandomDungeonCreature who, DungeonMarkKind where) in nowhere)
				{
					string named = who.Race != null ? who.Race.name : who.Prefab.name;
					// A design without champions has no room for one either.
					if (asked.Contains(where) && said.Add(named + where))
					{
						string room = where == DungeonMarkKind.Boss ? "the boss's room" : where == DungeonMarkKind.StrongEnemy ? "the room of any champion" : "any room";
						wrong.Add($"{name}: {named} ({DungeonSizes.Metres(who.Height)} m tall, {DungeonSizes.Metres(who.Width)} m wide) does not fit {room}.");
					}
				}
				if (large > MostPassedOver)
				{
					wrong.Add($"{name}: {large} of {Samples} dungeons are too large ({example}). Give it fewer rooms or more floors, or make it for smaller creatures.");
				}
				if (narrow > MostPassedOver && said.Count == 0)
				{
					wrong.Add($"{name}: in {narrow} of {Samples} dungeons {example}. Make it for their size, or add somebody smaller.");
				}
			}
			return wrong.Count == 0 ? null : string.Join(" ", wrong);
		}

		/// <summary>What would stop players in a dungeon that was made, or the game from using it; empty when nothing would.</summary>
		public static List<string> Wrong(RandomDungeon dungeon)
		{
			List<string> wrong = Faults(dungeon);
			string large = RandomDungeonSlots.TooLarge(dungeon.Plan);
			if (large != null)
			{
				wrong.Add(large);
			}
			return wrong;
		}

		private static List<string> Faults(RandomDungeon dungeon)
		{
			var wrong = new List<string>();
			DungeonReport walked = DungeonValidator.Check(dungeon.Plan);
			if (!walked.Ok)
			{
				wrong.AddRange(walked.Errors);
			}
			// The server would leave a door without a seal open rather than strand anybody; here it is a fault.
			wrong.AddRange(DungeonProof.Check(dungeon.Build));
			return wrong;
		}

		/// <summary>What differs between two makings of one dungeon, or null: the plan, or any number of any piece, mark or door.</summary>
		public static string Different(RandomDungeon a, RandomDungeon b)
		{
			if (a.Hash != b.Hash || a.PlanBytes.Length != b.PlanBytes.Length || !new ReadOnlySpan<byte>(a.PlanBytes).SequenceEqual(b.PlanBytes))
			{
				return "the plan";
			}
			for (int i = 0; i < a.Build.Pieces.Count; i++)
			{
				if (!a.Build.Pieces[i].Equals(b.Build.Pieces[i]))
				{
					return $"piece {i}";
				}
			}
			if (a.Build.Marks.Count != b.Build.Marks.Count || a.Build.Leaves.Count != b.Build.Leaves.Count)
			{
				return "the number of marks or doors";
			}
			for (int i = 0; i < a.Build.Marks.Count; i++)
			{
				if (!a.Build.Marks[i].Equals(b.Build.Marks[i]))
				{
					return $"mark {i}";
				}
			}
			for (int i = 0; i < a.Build.Leaves.Count; i++)
			{
				if (!a.Build.Leaves[i].Hinge.Equals(b.Build.Leaves[i].Hinge) || !a.Build.Leaves[i].Outward.Equals(b.Build.Leaves[i].Outward))
				{
					return $"door {i}";
				}
			}
			return null;
		}
	}
}
#endif
