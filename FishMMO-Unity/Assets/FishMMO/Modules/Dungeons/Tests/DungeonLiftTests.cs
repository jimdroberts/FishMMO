using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Collision;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The lifts of dungeons: they stand where a gallery is, change nothing else about a dungeon, block no way, and carry a
	/// player up to the gallery and down again.
	/// </summary>
	[TestFixture]
	public class DungeonLiftTests
	{
		private const double Tick = 1.0 / 20.0;
		private readonly List<GameObject> made = new List<GameObject>();

		[TearDown]
		public void Clear()
		{
			foreach (GameObject one in made)
			{
				if (one != null)
				{
					foreach (Lift lift in one.GetComponentsInChildren<Lift>(true))
					{
						Send(lift, "OnDisable");
					}
					Object.DestroyImmediate(one);
				}
			}
			made.Clear();
		}

		private static void Send(Lift lift, string message) => typeof(Lift).GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(lift, null);

		[Test]
		public void AskingForLifts_AddsThem_AndChangesNothingElse()
		{
			int asked = 0, found = 0, dungeons = 0, with = 0;
			foreach (DungeonPreset preset in DungeonPresets.All)
			{
				for (ulong seed = 1; seed <= 6; seed++)
				{
					DungeonSettings none = preset.Make(null), many = preset.Make(null);
					none.Lifts = 0;
					many.Lifts = 4;
					DungeonPlan plain = DungeonGenerator.Generate(none, seed), lifted = DungeonGenerator.Generate(many, seed);
					List<DungeonLift> lifts = DungeonLifts.Of(lifted);
					dungeons++;
					asked += 4;
					found += lifts.Count;
					with += lifts.Count > 0 ? 1 : 0;
					Assert.IsTrue(DungeonValidator.Check(lifted).Ok, $"{preset.Name} {seed}");
					foreach (DungeonLift lift in lifts)
					{
						Assert.AreEqual(CellUse.Floor, lifted[lift.Head].Use);
						Assert.IsFalse(lifted.Traps.Any(trap => trap.Cell == lift.Foot || trap.Cell == lift.Head));
					}
					DungeonPlan back = DungeonPlanCodec.Read(DungeonPlanCodec.Write(lifted));
					Assert.AreEqual(4, back.Settings.Lifts);
					Assert.AreEqual(lifts.Count, DungeonLifts.Of(back).Count, "read back from its bytes");
					// Without its lifts it is the dungeon that never asked for any.
					lifted.Landmarks.RemoveAll(DungeonLifts.Is);
					lifted.Settings = plain.Settings;
					Assert.AreEqual(DungeonPlanCodec.Hash(plain), DungeonPlanCodec.Hash(lifted), $"{preset.Name} {seed}: something else changed");
				}
			}
			TestContext.WriteLine($"{found} of {asked} lifts found a gallery, in {with} of {dungeons} dungeons");
			Assert.That(with, Is.GreaterThan(dungeons / 4));
		}

		private GameObject Block(Vector3 low, Vector3 high)
		{
			var host = new GameObject("Block");
			made.Add(host);
			host.transform.position = (low + high) * 0.5f;
			host.AddComponent<BoxCollider>().size = high - low;
			return host;
		}

		/// <summary>A room with a gallery to the north, as high as asked, with a wall or an open hall under it.</summary>
		private (DungeonPlan plan, DungeonLift lift, Lift stood) Room(int storeys, bool open, float scale = 1f)
		{
			var plan = new DungeonPlan(6, storeys + 2, 6) { Settings = new DungeonSettings() };
			plan.Spaces.Add(new DungeonSpace { Id = 0, IsRoom = true, Form = SpaceForm.Built });
			for (int x = 1; x <= 4; x++)
			{
				for (int z = 1; z <= 4; z++)
				{
					for (int y = 0; y <= storeys; y++)
					{
						bool gallery = z >= 3;
						CellUse use = y == storeys && gallery || y == 0 && (!gallery || open) ? CellUse.Floor : gallery && !open ? CellUse.Empty : CellUse.Air;
						if (use != CellUse.Empty)
						{
							ref CellState s = ref plan.At(new Cell(x, y, z));
							s.Use = use;
							s.Space = 0;
						}
					}
				}
			}
			plan.Resolve();
			var foot = new Cell(2, 0, 2);
			plan.Landmarks.Add(new DungeonLandmark { Space = 0, Cell = foot, Side = 0, Piece = DungeonLifts.Piece });
			Assert.IsTrue(DungeonLifts.TryRead(plan, foot, 0, out DungeonLift lift, out string why), why);
			Assert.AreEqual(storeys, lift.Storeys);
			float top = storeys * DungeonPlan.StoreyHeight;
			Block(new Vector3(5f, -1f, 5f), new Vector3(25f, 0f, 25f));
			Block(new Vector3(5f, open ? top - 0.4f : 0f, 15f), new Vector3(25f, top, 25f));
			var root = new GameObject("Dungeon");
			made.Add(root);
			root.transform.localScale = Vector3.one * scale;
			var layout = ScriptableObject.CreateInstance<DungeonLayout>();
			GameObject all = DungeonPillars.Stand(plan, layout, root.transform, 0);
			Object.DestroyImmediate(layout);
			Lift stood = all.GetComponentInChildren<Lift>();
			Send(stood, "OnEnable");
			Physics.SyncTransforms();
			return (plan, lift, stood);
		}

		[Test]
		public void APlayer_StepsOnBelow_RidesUp_AndWalksOffOntoTheGallery([Values(1, 2)] int storeys, [Values(false, true)] bool openUnder, [Values(0f, 0.75f, 1.5f)] float toward)
		{
			(DungeonPlan _, DungeonLift lift, Lift stood) = Room(storeys, openUnder);
			float top = storeys * DungeonPlan.StoreyHeight;
			// Beside the pillar, on the side away from the gallery.
			var body = new DungeonBody(lift.Rest + new Vector3(0f, 0.05f, -3f), 0.3f, 1.8f);
			Vector3 stand = lift.Rest + new Vector3(0.3f, 0f, toward);
			try
			{
				float deepest = 0f, highest = 0f;
				bool aboard = false, over = false;
				int ticks = 0;
				for (; ticks < 1200 && !over; ticks++)
				{
					uint tick = body.Tick;
					if (stood.PoseForTick(tick, Tick))
					{
						Physics.SyncTransforms();
					}
					float height = stood.transform.position.y - lift.Rest.y;
					bool down = height < 0.01f, up = height > top - 0.01f;
					// Waits beside it until it is down, stands where it means to, and walks off at the top.
					Vector3 goal = aboard && up ? DungeonPlan.World(lift.Head) : aboard || down ? stand : body.Feet;
					Vector3 left = goal - body.Feet;
					left.y = 0f;
					bool run = left.magnitude > 0.15f && (aboard ? up || down : down);
					Lift.TryGetCarry(SceneManager.GetActiveScene(), tick, Tick, body.Feet, (float)Tick, out Vector3 carry);
					body.Step(goal, run, carry);
					Vector3 on = body.Feet - stood.transform.position;
					aboard |= down && Mathf.Abs(on.x) < 1.2f && Mathf.Abs(on.z) < DungeonLifts.Width * 0.5f - 0.05f && (stand - body.Feet).magnitude < 0.4f;
					if (aboard && !up && !down)
					{
						deepest = Mathf.Min(deepest, on.y);
						highest = Mathf.Max(highest, on.y);
						Assert.That(Mathf.Max(Mathf.Abs(on.x), Mathf.Abs(on.z)), Is.LessThan(DungeonLifts.Width * 0.5f + 0.1f), $"pushed off at {height:0.0} m");
					}
					over = aboard && body.Feet.z > 15.6f && body.Feet.y > top - 0.1f;
				}
				TestContext.WriteLine($"{storeys} storeys, {(openUnder ? "open under the gallery" : "a wall under it")}, {toward} m towards it: there after {ticks * Tick:0.0} s, at most {highest:0.000} m over the deck and {-deepest:0.000} m in it");
				Assert.IsTrue(aboard, "never got on");
				Assert.IsTrue(over, $"never got to the gallery: feet at {body.Feet}, deck at {stood.transform.position}");
			}
			finally
			{
				body.Remove();
			}
		}

		[Test]
		public void ALift_InADungeonForGiants_CarriesAsWell()
		{
			(DungeonPlan _, DungeonLift lift, Lift stood) = Room(2, false, 2.5f);
			stood.PoseForTick(1000u, Tick);
			Physics.SyncTransforms();
			var body = new DungeonBody(stood.transform.position + new Vector3(3f, 0f, -3f), 0.3f, 1.8f);
			try
			{
				float worst = 0f, highest = 0f;
				for (int i = 0; i < 900; i++)
				{
					uint tick = body.Tick;
					if (stood.PoseForTick(tick, Tick))
					{
						Physics.SyncTransforms();
					}
					if (i == 0)
					{
						continue;
					}
					Lift.TryGetCarry(SceneManager.GetActiveScene(), tick, Tick, body.Feet, (float)Tick, out Vector3 carry);
					body.Step(body.Feet, false, carry);
					if (i > 60)
					{
						worst = Mathf.Max(worst, Mathf.Abs(body.Feet.y - stood.transform.position.y));
					}
					highest = Mathf.Max(highest, body.Feet.y);
				}
				Assert.That(worst, Is.LessThan(0.12f));
				Assert.That(highest, Is.GreaterThan(20f));
			}
			finally
			{
				body.Remove();
			}
		}
	}
}
