using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>What moves by itself in great areas: it comes from the seed alone, is never the only way, and carries whoever steps on to its other end.</summary>
	[TestFixture]
	public class DungeonMoverTests
	{
		private const double Tick = 1.0 / 20.0;
		private const float Size = DungeonPlan.CellSize;
		private readonly List<GameObject> made = new List<GameObject>();

		/// <summary>Of the designs that are everybody's, those between which every kind is found.</summary>
		private static readonly int[] Designs = { 1, 4, 6, 12, 19, 21, 28, 31, 38, 78 };

		[TearDown]
		public void Clear()
		{
			foreach (GameObject one in made)
			{
				if (one != null)
				{
					foreach (MonoBehaviour moving in Moving(one))
					{
						Send(moving, "OnDisable");
					}
					Object.DestroyImmediate(one);
				}
			}
			made.Clear();
		}

		private static IEnumerable<MonoBehaviour> Moving(GameObject under) => under.GetComponentsInChildren<MonoBehaviour>(true).Where(one => one is Lift || one is Updraft);

		private static void Send(MonoBehaviour to, string message) => to.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(to, null);

		private static DungeonSettings Settings(int design, float moving) => new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 4, Areas = 1, AreaKinds = new List<int> { design }, Moving = moving };

		[Test]
		public void EachDesignsOwn_LeadFromFloorToFloor_AndAreNeverTheOnlyWay([ValueSource(nameof(Designs))] int design)
		{
			int found = 0;
			for (ulong seed = 1; seed <= 2; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(Settings(design, 1f), seed);
				DungeonReport report = DungeonValidator.Check(plan);
				Assert.IsTrue(report.Ok, string.Join("; ", report.Errors));
				var taken = new HashSet<Cell>();
				foreach (DungeonMover mover in plan.Movers)
				{
					Assert.IsTrue(DungeonMovers.Works(plan, mover, out string why), $"{mover.Kind} at {mover.From}: {why}");
					Assert.AreNotEqual(MoverKinds.None, AreaDesign.OfPreset(plan.Spaces[mover.Space].Preset).Moves & mover.Kind | mover.Kind & MoverKinds.Ferry, "of a kind its design has none of");
					var cells = new HashSet<Cell>();
					DungeonMovers.Fill(plan, mover, cells);
					Assert.IsFalse(taken.Overlaps(cells), $"{mover.Kind} at {mover.From} passes through another");
					taken.UnionWith(cells);
				}
				DungeonPlan again = DungeonGenerator.Generate(Settings(design, 1f), seed), back = DungeonPlanCodec.Read(DungeonPlanCodec.Write(plan));
				Assert.AreEqual(DungeonPlanCodec.Hash(plan), DungeonPlanCodec.Hash(again), "another dungeon from the same seed");
				CollectionAssert.AreEqual(plan.Movers, back.Movers, "read back from its bytes");
				Assert.AreEqual(1f, back.Settings.Moving, 0.01f);
				Assert.IsEmpty(DungeonGenerator.Generate(Settings(design, 0f), seed).Movers, "none were asked for");
				found += plan.Movers.Count;
			}
			Assert.Greater(found, 0);
		}

		[Test]
		public void ADungeonWithoutGreatAreas_HasNone_AndIsWrittenAsBefore()
		{
			DungeonSettings some = new DungeonSettings { Moving = 1f }, none = new DungeonSettings { Moving = 0f };
			DungeonPlan one = DungeonGenerator.Generate(some, 5), other = DungeonGenerator.Generate(none, 5);
			Assert.IsEmpty(one.Movers);
			CollectionAssert.AreEqual(DungeonPlanCodec.Write(other), DungeonPlanCodec.Write(one));
		}

		private static void Floor(DungeonPlan plan, Cell cell, Transform under)
		{
			Vector3 at = plan.Stand(cell);
			var host = new GameObject("Floor");
			host.transform.SetParent(under, false);
			host.transform.position = at + Vector3.down * 0.25f;
			host.AddComponent<BoxCollider>().size = new Vector3(Size, 0.5f, Size);
		}

		/// <summary>Two floors with nothing but air between them, and one of a kind to get across.</summary>
		private (DungeonPlan plan, DungeonMover mover, GameObject stood) Gap(MoverKinds kind, int length, int storeys)
		{
			(DungeonPlan plan, DungeonMover mover) = Over(kind, length, storeys);
			GameObject root = Stand(plan, mover, SceneManager.GetActiveScene());
			made.Add(root);
			foreach (MonoBehaviour moving in Moving(root))
			{
				Send(moving, "OnEnable");
			}
			Physics.SyncTransforms();
			return (plan, mover, root);
		}

		internal static (DungeonPlan plan, DungeonMover mover) Over(MoverKinds kind, int length, int storeys)
		{
			bool rises = DungeonMovers.Rises(kind);
			var plan = new DungeonPlan(length + 5, storeys + 7, 5) { Settings = new DungeonSettings() };
			plan.Spaces.Add(new DungeonSpace { Id = 0, IsRoom = true, Form = SpaceForm.Cave });
			for (int x = 1; x < plan.SizeX - 1; x++)
			{
				for (int y = 0; y < plan.SizeY - 1; y++)
				{
					for (int z = 1; z < 4; z++)
					{
						ref CellState s = ref plan.At(new Cell(x, y, z));
						s.Use = CellUse.Air;
						s.Space = 0;
					}
				}
			}
			var mover = new DungeonMover { Space = 0, Kind = kind, From = new Cell(2, 3, 2), Side = 1, Length = rises ? 1 : length, High = rises ? storeys * 4 : 0, Off = 1 };
			Cell to = rises ? new Cell(4, 3 + storeys, 2) : new Cell(3 + length, 3, 2);
			plan.At(mover.From).Use = CellUse.Floor;
			plan.At(to).Use = CellUse.Floor;
			plan.Resolve();
			foreach (Cell floor in new[] { mover.From, to })
			{
				for (int side = 0; side < 4; side++)
				{
					plan.At(floor)[side] = EdgeKind.Ledge;
				}
			}
			plan.Movers.Add(mover);
			Assert.IsTrue(DungeonMovers.Works(plan, mover, out string why), why);
			Assert.AreEqual(to, DungeonMovers.End(plan, mover));
			return (plan, mover);
		}

		/// <summary>The two floors and what moves between them, in a scene.</summary>
		internal static GameObject Stand(DungeonPlan plan, DungeonMover mover, Scene scene)
		{
			var root = new GameObject("Dungeon");
			SceneManager.MoveGameObjectToScene(root, scene);
			Floor(plan, mover.From, root.transform);
			Floor(plan, DungeonMovers.End(plan, mover), root.transform);
			var layout = ScriptableObject.CreateInstance<DungeonLayout>();
			DungeonPlatforms.Stand(plan, layout, root.transform, 0);
			Object.DestroyImmediate(layout);
			return root;
		}

		[Test]
		public void APlayer_GetsAcross_WaitingForWhatComes([Values(MoverKinds.Ferry, MoverKinds.Stones, MoverKinds.Slabs)] MoverKinds kind, [Values(2, 4)] int length)
		{
			(DungeonPlan plan, DungeonMover mover, GameObject stood) = Gap(kind, length, 0);
			Ride(plan, mover, stood);
		}

		[Test]
		public void APlayer_IsCarriedUp_AndWalksOffAtTheTop([Values(3, 8, 15)] int storeys)
		{
			(DungeonPlan plan, DungeonMover mover, GameObject stood) = Gap(MoverKinds.Riser, 1, storeys);
			Ride(plan, mover, stood);
		}

		/// <summary>Steps from one to the next whenever that is where one can step to it.</summary>
		private static void Ride(DungeonPlan plan, DungeonMover mover, GameObject stood)
		{
			Vector3 end = plan.Stand(DungeonMovers.End(plan, mover));
			Lift[] decks = stood.GetComponentsInChildren<Lift>();
			Assert.IsNotEmpty(decks);
			var body = new DungeonBody(plan.Stand(mover.From) + Vector3.up * 0.05f, 0.3f, 1.8f);
			try
			{
				int on = -1;
				bool leaving = false;
				for (int i = 0; i < 6000; i++)
				{
					uint tick = body.Tick;
					bool moved = false;
					foreach (Lift deck in decks)
					{
						moved |= deck.PoseForTick(tick, Tick);
					}
					if (moved)
					{
						Physics.SyncTransforms();
					}
					Vector3 next = on + 1 < decks.Length ? decks[on + 1].transform.position : end, here = on < 0 ? plan.Stand(mover.From) : decks[on].transform.position;
					Vector3 off = next - here;
					float across = Mathf.Abs(off.x);
					// Near enough for a step, and as high as one stands: the platform's middle is what one makes for.
					bool can = Mathf.Abs(off.y) < 0.08f && across < Size * 1.02f && Mathf.Abs(next.y - body.Feet.y) < 0.25f;
					leaving |= can && body.Grounded;
					Vector3 goal = leaving ? next : here, left = goal - body.Feet;
					left.y = 0f;
					Lift.TryGetCarry(SceneManager.GetActiveScene(), tick, Tick, body.Feet, (float)Tick, out Vector3 carry);
					// From stone to stone one jumps, off the very rim.
					float rim = on < 0 ? Size * 0.5f : 1.75f, gone = Mathf.Abs(body.Feet.x - here.x);
					body.Step(goal, left.magnitude > 0.2f, carry, mover.Kind == MoverKinds.Stones && leaving && body.Grounded && gone > rim - 0.45f && gone < rim + 0.3f);
					Assert.Greater(body.Feet.y, plan.Stand(mover.From).y - DungeonMovers.Sinks - 1f, $"fell, from {on} at {body.Feet}");
					if (leaving && (next - body.Feet).magnitude < 0.5f)
					{
						leaving = false;
						if (++on == decks.Length)
						{
							TestContext.WriteLine($"{mover.Kind}, {mover.Length} cells and {mover.High / 4} storeys: there after {i * Tick:0.0} s");
							return;
						}
					}
				}
				Assert.Fail($"never got there: at {body.Feet}, {on + 1} of {decks.Length}");
			}
			finally
			{
				body.Remove();
			}
		}

		[Test]
		public void AWind_CarriesAPlayerUp_AndHoldsThemUntilTheyWalkOut([Values(3, 8, 15)] int storeys)
		{
			(DungeonPlan plan, DungeonMover mover, GameObject _) = Gap(MoverKinds.Draft, 1, storeys);
			Vector3 from = plan.Stand(mover.From), end = plan.Stand(DungeonMovers.End(plan, mover)), middle = from + Vector3.right * Size;
			var body = new DungeonBody(from + Vector3.up * 0.05f, 0.3f, 1.8f);
			try
			{
				float lowest = float.MaxValue, highest = float.MinValue;
				int up = -1;
				for (int i = 0; i < 1200; i++)
				{
					Vector3 left = middle - body.Feet;
					left.y = 0f;
					body.Step(middle, left.magnitude > 0.3f);
					lowest = Mathf.Min(lowest, body.Feet.y);
					highest = Mathf.Max(highest, body.Feet.y);
					up = up < 0 && body.Feet.y > end.y + 0.5f ? i : up;
					if (up >= 0 && i > up + 60)
					{
						break;
					}
				}
				TestContext.WriteLine($"{storeys} storeys: up after {up * Tick:0.0} s, {from.y - lowest:0.00} m down first, at most {highest - end.y:0.00} m over the upper floor, held {body.Feet.y - end.y:0.00} m over it");
				Assert.GreaterOrEqual(up, 0, $"never got up: at {body.Feet}");
				Assert.Greater(lowest, from.y - DungeonMovers.DraftUnder + 0.5f, "fell out of its foot");
				Assert.Less(highest, end.y + 2.5f, "thrown out of its top");
				Assert.That(body.Feet.y, Is.InRange(end.y + 0.4f, end.y + 1.8f), "not held at its top");
				for (int i = 0; i < 200 && !(body.Grounded && body.Feet.y > end.y - 0.1f); i++)
				{
					body.Step(end);
				}
				Assert.That(body.Feet.y, Is.InRange(end.y - 0.1f, end.y + 0.1f), $"not on the upper floor: at {body.Feet}");
			}
			finally
			{
				body.Remove();
			}
		}

		[Test]
		public void AWind_IsOnlyWhereItBlows()
		{
			(DungeonPlan plan, DungeonMover mover, GameObject stood) = Gap(MoverKinds.Draft, 1, 4);
			Vector3 foot = DungeonMovers.Wind(plan, mover, out float high);
			Scene scene = SceneManager.GetActiveScene();
			Assert.IsTrue(Updraft.TryGet(scene, foot + Vector3.up * 2f, Vector3.zero, out Vector3 push));
			Assert.Greater(push.y, 0f);
			Assert.AreEqual(0f, push.x, 1e-4f);
			Assert.IsTrue(Updraft.TryGet(scene, foot + new Vector3(2f, 2f, 0f), Vector3.zero, out Vector3 aside));
			Assert.Less(aside.x, 0f, "drawn in from its rim");
			Assert.IsTrue(Updraft.TryGet(scene, foot + Vector3.up * (high - 0.1f), Vector3.up * 7f, out Vector3 held));
			Assert.Less(held.y, 0f, "slowed down at its top");
			Assert.IsFalse(Updraft.TryGet(scene, foot + new Vector3(DungeonMovers.DraftReach + 0.1f, 2f, 0f), Vector3.zero, out _));
			Assert.IsTrue(Updraft.Near(scene, foot + new Vector3(DungeonMovers.DraftReach + 0.1f, 2f, 0f)));
			Assert.IsFalse(Updraft.TryGet(default, foot + Vector3.up * 2f, Vector3.zero, out _), "in another copy of the scene");
			foreach (MonoBehaviour moving in Moving(stood))
			{
				Send(moving, "OnDisable");
			}
			Assert.IsFalse(Updraft.TryGet(scene, foot + Vector3.up * 2f, Vector3.zero, out _));
		}
	}
}
