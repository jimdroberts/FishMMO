using System.Reflection;
using FishNet.Component.Prediction;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>A trigger finds everybody in it, however few hits its buffer was authored to hold.</summary>
	[TestFixture]
	public class NetworkColliderHitBufferTests
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

		[Test]
		public void AQueryThatFillsTheBuffer_IsAskedAgainWithMoreRoom()
		{
			const int crowd = 70;
			Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
			try
			{
				PhysicsScene physics = scene.GetPhysicsScene();
				var trigger = new GameObject("trigger");
				SceneManager.MoveGameObjectToScene(trigger, scene);
				NetworkTrigger networkTrigger = trigger.AddComponent<NetworkTrigger>();
				typeof(NetworkCollider).GetField("_hits", Hidden).SetValue(networkTrigger, new Collider[16]);
				BoxCollider box = trigger.AddComponent<BoxCollider>();
				box.isTrigger = true;
				box.size = new Vector3(200f, 10f, 10f);
				SphereCollider sphere = trigger.AddComponent<SphereCollider>();
				sphere.isTrigger = true;
				sphere.radius = 100f;
				CapsuleCollider capsule = trigger.AddComponent<CapsuleCollider>();
				capsule.isTrigger = true;
				capsule.direction = 0;
				capsule.radius = 5f;
				capsule.height = 200f;
				for (int i = 0; i < crowd; i++)
				{
					var go = new GameObject("body " + i) { layer = 6 };
					SceneManager.MoveGameObjectToScene(go, scene);
					go.transform.position = new Vector3(i - crowd * 0.5f, 0f, 0f);
					go.AddComponent<SphereCollider>().radius = 0.25f;
				}
				Physics.SyncTransforms();
				if (physics.OverlapSphere(Vector3.zero, 100f, new Collider[256], 1 << 6, QueryTriggerInteraction.UseGlobal) != crowd)
				{
					Assert.Ignore("This editor scene answers no physics queries.");
				}

				foreach ((string method, Collider shape) in new (string, Collider)[]
				{
					("GetBoxColliderHits", box), ("GetSphereColliderHits", sphere), ("GetCapsuleColliderHits", capsule),
				})
				{
					FieldInfo buffer = typeof(NetworkCollider).GetField("_hits", Hidden);
					buffer.SetValue(networkTrigger, new Collider[16]);
					MethodInfo query = typeof(NetworkCollider).GetMethod(method, Hidden);
					Assert.IsNotNull(query, method);
					int hits = (int)query.Invoke(networkTrigger, method == "GetBoxColliderHits"
						? new object[] { shape, Quaternion.identity, 1 << 6 }
						: new object[] { shape, 1 << 6 });
					Assert.AreEqual(crowd, hits, method);
					Assert.GreaterOrEqual(((Collider[])buffer.GetValue(networkTrigger)).Length, crowd, method);
				}
			}
			finally
			{
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
			}
		}

		/// <summary>
		/// A trigger answers "something may be inside" from a flag: true from the check that finds somebody until the check that
		/// finds nobody left, so the check that reports an exit is never skipped.
		/// </summary>
		[Test]
		public void WhetherAnybodyIsInside_HoldsUntilTheirExitIsReported()
		{
			Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
			try
			{
				var trigger = new GameObject("trigger");
				SceneManager.MoveGameObjectToScene(trigger, scene);
				SphereCollider sphere = trigger.AddComponent<SphereCollider>();
				sphere.isTrigger = true;
				sphere.radius = 5f;
				// A server's object, as far as the check asks: it drops the last tick's entries after each check.
				var serverManager = (FishNet.Managing.Server.ServerManager)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(FishNet.Managing.Server.ServerManager));
				var networkManager = (FishNet.Managing.NetworkManager)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(FishNet.Managing.NetworkManager));
				Set(serverManager, "<Started>k__BackingField", true);
				Set(networkManager, "<ServerManager>k__BackingField", serverManager);
				FishNet.Object.NetworkObject nob = trigger.AddComponent<FishNet.Object.NetworkObject>();
				Set(nob, "<NetworkManager>k__BackingField", networkManager);
				NetworkTrigger networkTrigger = trigger.AddComponent<NetworkTrigger>();
				Set(networkTrigger, "_networkObjectCache", nob);
				Set(networkTrigger, "_hits", new Collider[16]);
				Set(networkTrigger, "_colliders", new Collider[] { sphere });
				Set(networkTrigger, "_enteredColliders", new System.Collections.Generic.Dictionary<uint, System.Collections.Generic.HashSet<Collider>>());
				Set(networkTrigger, "IsTrigger", true);
				Set(networkTrigger, "Layers", (LayerMask)(1 << 6));
				int entered = 0, exited = 0;
				networkTrigger.OnEnter += (_, _) => entered++;
				networkTrigger.OnExit += (_, _) => exited++;

				var body = new GameObject("body") { layer = 6 };
				SceneManager.MoveGameObjectToScene(body, scene);
				body.AddComponent<SphereCollider>().radius = 0.25f;
				Physics.SyncTransforms();
				if (scene.GetPhysicsScene().OverlapSphere(Vector3.zero, 5f, new Collider[8], 1 << 6, QueryTriggerInteraction.UseGlobal) != 1)
				{
					Assert.Ignore("This editor scene answers no physics queries.");
				}
				MethodInfo check = typeof(NetworkCollider).GetMethod("CheckColliders", Hidden);
				PropertyInfo inside = typeof(NetworkCollider).GetProperty("HasEnteredColliders", Hidden);
				uint tick = 10;
				void Move(float x)
				{
					body.transform.position = new Vector3(x, 0f, 0f);
					Physics.SyncTransforms();
				}
				bool Check()
				{
					check.Invoke(networkTrigger, new object[] { tick++ });
					return (bool)inside.GetValue(networkTrigger);
				}

				Assert.IsTrue((bool)inside.GetValue(networkTrigger), "not known before the first check");
				Move(50f);
				Assert.IsFalse(Check(), "nobody inside");
				for (int visit = 1; visit <= 2; visit++)
				{
					Move(0f);
					Assert.IsTrue(Check(), "somebody came in");
					Assert.IsTrue(Check(), "and stays");
					Assert.AreEqual(visit, entered);
					Move(50f);
					Assert.IsTrue((bool)inside.GetValue(networkTrigger), "gone, but the exit is still to be reported: the next check must run");
					Assert.IsFalse(Check(), "reported; nobody inside");
					Assert.AreEqual(visit, exited);
				}
			}
			finally
			{
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
			}
		}

		/// <summary>
		/// Asking every trigger's overlap together (NetworkColliderPostPhysicsList.BatchServerQueries) raises the callbacks each
		/// trigger raises on its own, in the same order: people entering, staying, leaving, switched off and destroyed, more of
		/// them than a batch reads at first, and a callback that changes the world under the triggers after it.
		/// </summary>
		[Test]
		public void AskingTheTriggersTogether_RaisesWhatEachRaisesAlone()
		{
			string alone = Callbacks(batched: false, out _);
			string together = Callbacks(batched: true, out long batchedQueries);
			Assert.AreEqual(alone, together);
			Assert.Greater(batchedQueries, 100, "the overlaps were asked in batches");
			StringAssert.Contains("enter", alone);
			StringAssert.Contains("exit", alone);
			StringAssert.Contains("stay", alone);
		}

		/// <summary>
		/// A batched check whose overlap found the same colliders, in the same order, as the tick before keeps its set without
		/// reading them (NetworkCollider.RepeatedHits), and raises what reading them all raises: through people staying still,
		/// entering, leaving, switched off and destroyed, and a callback that changes the world under the triggers after it.
		/// </summary>
		[Test]
		public void RepeatedHits_RaiseWhatReadingThemRaises()
		{
			string read = Callbacks(batched: true, out _);
			long compared = NetworkCollider.RepeatedHitsChecked, wrong = NetworkCollider.RepeatedHitsWrong;
			string kept = Callbacks(batched: true, out _, NetworkCollider.RepeatedHitsMode.On);
			string checkedBothWays = Callbacks(batched: true, out _, NetworkCollider.RepeatedHitsMode.Check);
			Assert.AreEqual(read, kept, "kept without reading");
			Assert.AreEqual(read, checkedBothWays, "read, and compared with what would have been kept");
			Assert.AreEqual(0L, NetworkCollider.RepeatedHitsWrong - wrong, "sets the ids said would stay that a full check did not keep");
			Assert.Greater(NetworkCollider.RepeatedHitsChecked - compared, 20L, "overlaps that found what they found the tick before");
			StringAssert.Contains("stay", read);
		}

		private static string Callbacks(bool batched, out long batchedQueries,
			NetworkCollider.RepeatedHitsMode repeatedHits = NetworkCollider.RepeatedHitsMode.Off)
		{
			Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
			System.Type listType = typeof(NetworkColliderPostPhysicsList);
			object list = System.Activator.CreateInstance(listType, true);
			object queries = listType.GetField("_queries", Hidden).GetValue(list);
			long before = NetworkColliderPostPhysicsList.BatchedQueries;
			NetworkCollider.RepeatedHitsMode repeatedBefore = NetworkCollider.RepeatedHits;
			try
			{
				NetworkColliderPostPhysicsList.BatchServerQueries = batched;
				NetworkCollider.RepeatedHits = repeatedHits;
				var serverManager = (FishNet.Managing.Server.ServerManager)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(FishNet.Managing.Server.ServerManager));
				var networkManager = (FishNet.Managing.NetworkManager)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(FishNet.Managing.NetworkManager));
				var timeManager = (FishNet.Managing.Timing.TimeManager)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(FishNet.Managing.Timing.TimeManager));
				Set(serverManager, "<Started>k__BackingField", true);
				Set(networkManager, "<ServerManager>k__BackingField", serverManager);
				Set(timeManager, "<NetworkManager>k__BackingField", networkManager);

				var log = new System.Text.StringBuilder();
				// A callback's order within one trigger's check is the order physics met them in: sorted, so only what matters is compared.
				var lines = new System.Collections.Generic.List<string>();
				var bodies = new System.Collections.Generic.List<GameObject>();
				const int triggers = 6, crowd = 90;
				MethodInfo add = listType.GetMethod("Add", Hidden);
				for (int t = 0; t < triggers; t++)
				{
					var go = new GameObject("trigger " + t);
					SceneManager.MoveGameObjectToScene(go, scene);
					go.transform.SetPositionAndRotation(new Vector3(t * 8f, 0f, 0f), Quaternion.Euler(0f, t * 13f, 0f));
					BoxCollider box = go.AddComponent<BoxCollider>();
					box.isTrigger = true;
					// The last holds nearly everybody.
					box.size = t == triggers - 1 ? new Vector3(200f, 10f, 200f) : new Vector3(10f + t, 10f, 10f);
					FishNet.Object.NetworkObject nob = go.AddComponent<FishNet.Object.NetworkObject>();
					Set(nob, "<NetworkManager>k__BackingField", networkManager);
					Set(nob, "<TimeManager>k__BackingField", timeManager);
					NetworkTrigger trigger = go.AddComponent<NetworkTrigger>();
					Set(trigger, "_networkObjectCache", nob);
					Set(trigger, "_hits", new Collider[16]);
					Set(trigger, "_colliders", new Collider[] { box });
					Set(trigger, "_enteredColliders", new System.Collections.Generic.Dictionary<uint, System.Collections.Generic.HashSet<Collider>>());
					Set(trigger, "IsTrigger", true);
					Set(trigger, "Layers", (LayerMask)(1 << 6));
					int number = t;
					trigger.OnEnter += (c, tick) =>
					{
						lines.Add($"{number} enter {c.name}");
						if (number == 1 && tick % 3 == 0)
						{
							// As a region's trigger may: somebody is switched off before the triggers after this one look.
							GameObject victim = bodies.Find(b => b != null && b.activeSelf);
							if (victim != null)
							{
								victim.SetActive(false);
								NetworkColliderPostPhysicsList.NoteWorldChanged();
							}
						}
					};
					trigger.OnStay += (c, _) => lines.Add($"{number} stay {c.name}");
					trigger.OnExit += (c, _) => lines.Add($"{number} exit {(c != null ? c.name : "somebody gone")}");
					add.Invoke(list, new object[] { trigger });
				}
				for (int i = 0; i < crowd; i++)
				{
					var go = new GameObject("body " + i) { layer = 6 };
					SceneManager.MoveGameObjectToScene(go, scene);
					go.AddComponent<SphereCollider>().radius = 0.25f;
					bodies.Add(go);
				}
				Physics.SyncTransforms();
				if (scene.GetPhysicsScene().OverlapSphere(Vector3.zero, 5f, new Collider[256], 1 << 6, QueryTriggerInteraction.UseGlobal) == 0)
				{
					Assert.Ignore("This editor scene answers no physics queries.");
				}

				var random = new System.Random(3);
				MethodInfo walk = listType.GetMethod("Walk", Hidden);
				for (uint tick = 10; tick < 60; tick++)
				{
					Set(timeManager, "<Tick>k__BackingField", tick);
					// Every third tick nobody moves: everybody stays.
					if (tick % 3 != 1)
					{
						for (int i = 0; i < crowd; i++)
						{
							if (bodies[i] != null && random.Next(4) == 0)
							{
								bodies[i].transform.position = new Vector3((float)random.NextDouble() * 60f - 5f, 0f, (float)random.NextDouble() * 16f - 8f);
							}
						}
					}
					if (tick == 40)
					{
						Object.DestroyImmediate(bodies[7]);
					}
					Physics.SyncTransforms();
					walk.Invoke(list, new object[] { 0.033f });
					lines.Sort(System.StringComparer.Ordinal);
					log.Append("tick ").Append(tick).Append('\n');
					foreach (string line in lines)
					{
						log.Append(line).Append('\n');
					}
					lines.Clear();
				}
				return log.ToString();
			}
			finally
			{
				batchedQueries = NetworkColliderPostPhysicsList.BatchedQueries - before;
				NetworkColliderPostPhysicsList.BatchServerQueries = false;
				NetworkCollider.RepeatedHits = repeatedBefore;
				((System.IDisposable)queries).Dispose();
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
			}
		}

		private static void Set(object target, string name, object value)
		{
			for (System.Type type = target.GetType(); type != null; type = type.BaseType)
			{
				FieldInfo field = type.GetField(name, Hidden | BindingFlags.Public | BindingFlags.DeclaredOnly);
				if (field != null)
				{
					field.SetValue(target, value);
					return;
				}
			}
			Assert.Fail($"{target.GetType().Name}.{name} must exist.");
		}
	}
}
