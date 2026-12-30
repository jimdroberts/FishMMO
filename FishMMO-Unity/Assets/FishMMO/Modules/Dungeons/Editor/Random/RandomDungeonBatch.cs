#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using FishMMO.Server.Implementation.World.SceneServer.Dungeons;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Proves the random dungeons from the command line, with
	/// <c>-batchmode -executeMethod FishMMO.Shared.Dungeons.RandomDungeonBatch.Prove</c>: makes what they share, builds a design
	/// for people, one of two lands and one for giants, and makes each from many seeds as a server and its client would.
	/// </summary>
	/// <remarks>
	/// Needs the kits and the suites. Environment: <c>FISHMMO_RANDOM_DUNGEON_SEEDS</c>, the seeds for each (20 when unset). The
	/// designs, their scenes and templates stay in the project, named "Random Proof ...", and are used again by the next run.
	/// Lines start "[RandomDungeon]", then OK, FAILED or NOTE where it is one. What needs a running server (spawning, doors that
	/// open, players coming in) is not proved here. Exits with 0 when nothing failed.
	/// </remarks>
	public static class RandomDungeonBatch
	{
		private const string Log = "[RandomDungeon]";
		/// <summary>What a client is told of a dungeon: the design, the seed, the number to compare and the place, before packing.</summary>
		private const int WordBytes = sizeof(uint) + sizeof(ulong) + sizeof(ulong) + 3 * sizeof(float);

		public static void Prove()
		{
			int code = 1;
			try
			{
				code = ProveAll() ? 0 : 2;
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				Debug.Log($"{Log} FAILED {e.GetType().Name}: {e.Message}");
			}
			EditorApplication.Exit(code);
		}

		/// <summary>The same for a caller that goes on afterwards. False when anything failed.</summary>
		public static bool ProveAll()
		{
			int seeds = int.TryParse(Environment.GetEnvironmentVariable("FISHMMO_RANDOM_DUNGEON_SEEDS"), out int asked) && asked > 0 ? asked : 20;
			bool fine = true;
			void Fail(string what)
			{
				fine = false;
				Debug.Log($"{Log} FAILED {what}");
			}

			RandomDungeonFixtures fixtures = RandomDungeonParts.Ensure();
			foreach (string problem in RandomDungeonParts.Problems(fixtures))
			{
				Fail($"fixtures: {problem}");
			}
			if (RandomDungeonParts.EnsureSystem() == null)
			{
				Fail("the server's random dungeon system could not be made.");
			}
			AssetDatabase.SaveAssets();
			Debug.Log($"{Log} the shared parts are {(fine ? "whole" : "not whole")}.");

			var cases = new (string name, Func<List<string>, RandomDungeonVariant> make)[]
			{
				("People", notes => Preset("Swamp", "What the Mud Keeps", notes)),
				("Two Lands", notes => Border("Glacier", "Snow", notes)),
				("Giants", notes => Preset("Ice Palace", "The Empty Feast", notes)),
			};
			foreach ((string name, Func<List<string>, RandomDungeonVariant> make) in cases)
			{
				var notes = new List<string>();
				string path = null;
				try
				{
					path = Build(name, make(notes), notes);
				}
				catch (Exception e)
				{
					Debug.LogException(e);
					Fail($"{name}: {e.Message}");
				}
				foreach (string note in notes)
				{
					Debug.Log($"{Log} NOTE {name}: {note}");
				}
				if (path == null)
				{
					fine = false;
					continue;
				}
				fine &= Seeds(name, path, seeds);
			}
			Debug.Log($"{Log} {(fine ? "OK all of it" : "FAILED, see above")}.");
			return fine;
		}

		// ── What is built ────────────────────────────────────────────

		private static RandomDungeonVariant Preset(string biome, string name, List<string> notes)
		{
			SuitePreset preset = RandomDungeonSuites.Of(biome)?.Preset(name) ?? throw new InvalidOperationException($"The suite of '{biome}' has no '{name}'. Write the suites first.");
			var made = new RandomDungeonVariant { Name = preset.Name, Settings = preset.MakeSettings() };
			RandomDungeonSuites.Populate(made, preset.Races, preset.Boss, notes);
			return made;
		}

		/// <summary>The dungeon behind an entrance with another land next door.</summary>
		private static RandomDungeonVariant Border(string biome, string near, List<string> notes)
		{
			DungeonEntrancePick.Choice choice = null;
			// The first site whose dungeon has room for a kit of the land next door.
			for (int site = 1; site < 50 && string.IsNullOrEmpty(choice?.Neighbour); site++)
			{
				choice = DungeonEntrancePick.For(biome, "Random Proof", site.ToString(), null, new[] { near });
			}
			if (string.IsNullOrEmpty(choice?.Neighbour))
			{
				throw new InvalidOperationException($"No dungeon of '{biome}' goes on into '{near}'.");
			}
			RandomDungeonVariant made = RandomDungeonSuites.For(choice);
			notes.Add($"'{made.Name}' starts in {choice.StartKit} and goes on into {choice.Neighbour}.");
			RandomDungeonSuites.Populate(made, choice.Preset.Races, choice.Preset.Boss, notes);
			return made;
		}

		/// <summary>Builds one design; null when it failed, else its path.</summary>
		private static string Build(string name, RandomDungeonVariant variant, List<string> notes)
		{
			string missing = RandomDungeonSuites.Kits(variant);
			if (missing != null)
			{
				Debug.Log($"{Log} FAILED {name}: {missing}");
				return null;
			}
			string scene = "Random Proof " + name, path = $"{RandomDungeonBuilder.DesignsFolder}/{scene}.asset";
			var design = AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(path);
			if (design == null)
			{
				WorldEditorAssets.EnsureFolder(RandomDungeonBuilder.DesignsFolder);
				design = ScriptableObject.CreateInstance<RandomDungeonDesign>();
				AssetDatabase.CreateAsset(design, path);
			}
			design.SceneName = design.DisplayName = scene;
			design.Seed = 1;
			design.Variants = new List<RandomDungeonVariant> { variant };
			EditorUtility.SetDirty(design);
			var clock = Stopwatch.StartNew();
			RandomDungeonBuildResult result = RandomDungeonBuilder.Build(design, false);
			notes.AddRange(result.Notes);
			Debug.Log($"{Log} {(result.Success ? "OK" : "FAILED")} {name}: '{variant.Name}', {variant.Kits.Count} kits, scale {DungeonScale.Of(variant.Settings):0.##}, built in {clock.Elapsed.TotalSeconds:0.0} s{(result.Success ? "." : ": " + result.Problem)}");
			return result.Success ? path : null;
		}

		// ── What a run does ──────────────────────────────────────────

		/// <summary>Makes a design's dungeon from a number of seeds as a server and its client would, and walks through each.</summary>
		internal static bool Seeds(string name, string path, int count)
		{
			// A new scene lets go of every asset nothing holds, so the design is loaded after it; from then on the host holds it.
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			var design = AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(path);
			var host = new GameObject("Random Proof").AddComponent<RandomDungeonHost>();
			host.Design = design;
			var plan = new List<double>();
			var solid = new List<double>();
			var mesh = new List<double>();
			var begin = new List<double>();
			var step = new List<double>();
			var frames = new List<double>();
			int fine = 0, passed = 0, pieces = 0, bytes = 0, creatures = 0;
			try
			{
				for (int i = 0; i < count; i++)
				{
					ulong seed = DungeonRandom.Mix(design.Own, (ulong)i);
					var wrong = new List<string>();
					try
					{
						var clock = Stopwatch.StartNew();
						RandomDungeonSearch search = RandomDungeonSearch.For(design, seed);
						RandomDungeon server = Task.Run(search.Make).GetAwaiter().GetResult();
						plan.Add(clock.Elapsed.TotalMilliseconds);
						foreach (string over in search.PassedOver)
						{
							passed++;
							Debug.Log($"{Log} NOTE {name}: passed over {over}");
						}
						// The client is told the seed that was found, and nothing else that it builds from.
						RandomDungeonOrder told = RandomDungeonOrder.For(design, server.Seed);
						RandomDungeon client = Task.Run(told.Make).GetAwaiter().GetResult();
						string differs = RandomDungeonCheck.Different(server, client);
						if (differs != null)
						{
							wrong.Add($"the client's dungeon is another one: {differs} differs");
						}
						pieces += server.Build.Pieces.Count;
						bytes += server.PlanBytes.Length;
						Slowly(host, server, i, wrong, begin, step, frames);
						creatures += Look(host, server, i, wrong, solid, mesh);
					}
					catch (Exception e)
					{
						wrong.Add(e.ToString());
					}
					host.Clear();
					fine += wrong.Count == 0 ? 1 : 0;
					foreach (string one in wrong)
					{
						Debug.Log($"{Log} FAILED {name}, seed {seed}: {one}");
					}
				}
			}
			finally
			{
				Object.DestroyImmediate(host.gameObject);
			}
			int made = Mathf.Max(1, plan.Count);
			Debug.Log($"{Log} {(fine == count ? "OK" : "FAILED")} {name}: {fine} of {count} seeds fine, {passed} passed over; planned in {Spread(plan)}, solids and look at once in {Spread(solid)}, paths in {Spread(mesh)}; "
				+ $"stood up as a server does: begun in {Spread(begin)}, longest frame {Spread(step)} at {FrameMilliseconds:0} ms wanted, {Spread(frames, "frames")}; "
				+ $"{pieces / made} pieces, {creatures / made} spawners; {WordBytes} bytes told to each client (the plan it makes itself is {bytes / made}).");
			return fine == count;
		}

		/// <summary>What the server gives a frame.</summary>
		private const double FrameMilliseconds = 2.0;

		/// <summary>Stands one up a little a frame, as a server that is being played on does, and measures each frame.</summary>
		private static void Slowly(RandomDungeonHost host, RandomDungeon dungeon, int slot, List<string> wrong, List<double> begin, List<double> step, List<double> frames)
		{
			var clock = Stopwatch.StartNew();
			host.BeginStand(dungeon, RandomDungeonSlots.Origin(slot % RandomDungeonSlots.Count, dungeon.Plan));
			// Awake raises it in play and not here: either way it is once.
			begin.Add(clock.Elapsed.TotalMilliseconds);
			double longest = 0.0, last = 0.0;
			int count = 0;
			for (bool done = false; !done; count++)
			{
				longest = Math.Max(longest, last);
				clock.Restart();
				done = host.StandMore(FrameMilliseconds);
				// The last one also makes everything that is seen, which a server never does: it is left out.
				last = clock.Elapsed.TotalMilliseconds;
				if (!done)
				{
					System.Threading.Thread.Sleep(1);
				}
			}
			step.Add(longest);
			frames.Add(count);
			int colliders = 0;
			foreach (Collider one in host.Building.GetComponentsInChildren<Collider>())
			{
				// What moves comes from the plan and not from the pieces.
				colliders += one.GetComponentInParent<Lift>() == null ? 1 : 0;
			}
			ModularShape shape = host.Building.Shape;
			int wanted = shape.Blocks.Count + shape.Slopes.Count + shape.Shells.Count + dungeon.Build.Barriers.Count;
			if (colliders != wanted)
			{
				wrong.Add($"stood up a little a frame it has {colliders} colliders and not {wanted}");
			}
			host.Clear();
		}

		/// <summary>Stands one up as the server does, and has everybody walk it. Returns how many spawners it has.</summary>
		private static int Look(RandomDungeonHost host, RandomDungeon dungeon, int slot, List<string> wrong, List<double> solid, List<double> mesh)
		{
			DungeonPlan plan = dungeon.Plan;
			RandomDungeonDesign design = host.Design;
			var clock = Stopwatch.StartNew();
			host.Stand(dungeon, RandomDungeonSlots.Origin(slot % RandomDungeonSlots.Count, plan));
			solid.Add(clock.Elapsed.TotalMilliseconds);

			List<Cell> visit = new DungeonWalk(plan).Visit(false, out int bossAt);
			if (visit == null)
			{
				wrong.Add("there is no way to the boss and back");
				return 0;
			}
			DungeonMesh shape = DungeonAssembler.Plain(dungeon.Build, design.Variants[dungeon.Variant].Kits);
			List<Cell> way = DungeonFooting.WithFlights(plan, visit);
			float scale = dungeon.Scale, step = DungeonFooting.StepHeight / scale;
			void Walks(string who, float radius, float height)
			{
				string stuck = new DungeonFooting(shape, radius / scale, height / scale, step).Walk(plan, way);
				if (stuck != null)
				{
					wrong.Add($"{who} cannot walk to the boss and back: {stuck}");
				}
			}
			Walks("a player", DungeonFooting.BodyRadius, DungeonFooting.BodyHeight);
			if (plan.Settings.Fits > 0f)
			{
				Walks("the largest creature", DungeonScale.WidthOf(plan.Settings.Fits, plan.Settings.FitsWide) * 0.5f, plan.Settings.Fits);
			}
			string boss = DungeonProof.Boss(dungeon.Build, shape);
			if (boss != null)
			{
				wrong.Add(boss);
			}

			var navigation = new RandomDungeonNavigation();
			clock.Restart();
			try
			{
				if (!navigation.Now(host))
				{
					wrong.Add("its navigation mesh could not be made");
				}
				mesh.Add(clock.Elapsed.TotalMilliseconds);
				Dictionary<Cell, Vector3> joined = Joined(host, dungeon, out HashSet<Cell> walked);
				if (joined.Count == 0)
				{
					wrong.Add("there is no navigation mesh at the arrival");
				}
				int apart = 0;
				foreach (DungeonMark mark in dungeon.Build.Marks)
				{
					if (mark.Kind != DungeonMarkKind.Enemies && mark.Kind != DungeonMarkKind.Lookout && mark.Kind != DungeonMarkKind.StrongEnemy && mark.Kind != DungeonMarkKind.Boss)
					{
						continue;
					}
					Cell at = CellOf(mark.Position);
					if (Joins(host.World(mark.Position), at, joined, scale))
					{
						continue;
					}
					if (walked.Contains(at) || mark.Kind == DungeonMarkKind.Boss)
					{
						wrong.Add($"no path from the {mark.Kind} in space {mark.Space}, {at}, to the arrival");
					}
					else
					{
						apart++;
					}
				}
				if (apart > 0)
				{
					Debug.Log($"{Log} NOTE {design.SceneName}, seed {dungeon.Seed}: {apart} creatures stand where one only comes by a leap, a drop or a ride, and stay there.");
				}
			}
			finally
			{
				navigation.Remove();
			}

			foreach (DungeonLeaf leaf in dungeon.Build.Leaves)
			{
				if (design.Fixtures.Door(leaf.Door.Kind, leaf.Door.Lock) == null)
				{
					wrong.Add($"no door for {leaf.Door.Kind}");
				}
			}
			SceneSpawnTable table = RandomDungeonPopulation.Table(design, dungeon, host.Origin, design.SceneName, out List<string> without);
			wrong.AddRange(without);
			int spawners = table.Spawners.Count;
			if (!table.Spawners.Exists(one => one.Name == "Dungeon Boss"))
			{
				wrong.Add("it has no boss");
			}
			Object.DestroyImmediate(table);
			return spawners;
		}

		private static Cell CellOf(Vector3 grid)
			=> new Cell(Mathf.FloorToInt(grid.x / DungeonPlan.CellSize), Mathf.FloorToInt((grid.y + 0.3f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(grid.z / DungeonPlan.CellSize));

		/// <summary>
		/// The cells creatures can walk to from the arrival, with a place on the navigation mesh in each. From cell to cell, because
		/// one search does not reach through a large dungeon: it gives up after so many steps, whether or not there is a way.
		/// </summary>
		/// <param name="walked">Those the plan says can be walked to and back from, without a leap, a drop or a ride.</param>
		private static Dictionary<Cell, Vector3> Joined(RandomDungeonHost host, RandomDungeon dungeon, out HashSet<Cell> walked)
		{
			DungeonPlan plan = dungeon.Plan;
			var walk = new DungeonWalk(plan);
			var means = new DungeonWalk.Means { Keys = ~0, OneWaysOpen = true, Secrets = true };
			var joined = new Dictionary<Cell, Vector3>();
			Cell first = walk.StandIn(plan.Spaces[plan.StartSpace]);
			walked = new HashSet<Cell> { first };
			if (!On(host, first, out Vector3 start))
			{
				return joined;
			}
			joined.Add(first, start);
			var queue = new Queue<Cell>();
			List<Cell> next = new List<Cell>(), back = new List<Cell>();
			queue.Enqueue(first);
			while (queue.Count > 0)
			{
				Cell c = queue.Dequeue();
				walk.Next(c, means, next);
				foreach (Cell n in next)
				{
					if (joined.ContainsKey(n))
					{
						continue;
					}
					walk.Next(n, means, back);
					if (!back.Contains(c))
					{
						continue;
					}
					walked.Add(n);
					if (On(host, n, out Vector3 there) && Leads(joined[c], there))
					{
						joined.Add(n, there);
						queue.Enqueue(n);
					}
				}
			}
			return joined;
		}

		private static bool On(RandomDungeonHost host, Cell c, out Vector3 place)
		{
			bool found = NavMesh.SamplePosition(host.World(DungeonFooting.Standing(host.Dungeon.Plan, c)), out NavMeshHit hit, 1.5f * host.Scale, NavMesh.AllAreas);
			place = hit.position;
			return found;
		}

		private static bool Leads(Vector3 from, Vector3 to)
		{
			var path = new NavMeshPath();
			return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
		}

		/// <summary>Whether a place in a cell is joined to those, by its own cell or one beside it.</summary>
		private static bool Joins(Vector3 place, Cell at, Dictionary<Cell, Vector3> joined, float scale)
		{
			if (!NavMesh.SamplePosition(place, out NavMeshHit from, 1.5f * scale, NavMesh.AllAreas))
			{
				return false;
			}
			for (int side = -1; side < 4; side++)
			{
				if (joined.TryGetValue(side < 0 ? at : at.Step(side), out Vector3 there) && Leads(from.position, there))
				{
					return true;
				}
			}
			return false;
		}

		private static string Spread(List<double> took, string unit = "ms")
		{
			if (took.Count == 0)
			{
				return "no time";
			}
			took.Sort();
			return $"{took[took.Count / 2]:0.#} {unit} ({took[took.Count - 1]:0.#} at worst)";
		}
	}
}
#endif
