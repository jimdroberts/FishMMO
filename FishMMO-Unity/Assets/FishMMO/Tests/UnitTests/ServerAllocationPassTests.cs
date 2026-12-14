using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Main-thread allocations the scene server made per player, found by watching the allocator under a bot load: the
	/// idle-reconcile comparison boxed its resource state, and every spawn written to an observer built and sorted two key
	/// lists and added its transform slot to a SortedSet. Each replacement has to give the same answers as what it replaced.
	/// </summary>
	[TestFixture]
	public class ServerAllocationPassTests
	{
		private static CharacterAttributeResourceState State() => new CharacterAttributeResourceState
		{
			NextRegenTick = 1, Health = 2f, MaxHealth = 3, Mana = 4f, MaxMana = 5, Stamina = 6f, MaxStamina = 7,
			Breath = 8f, HealthConsumedTick = 9, ManaConsumedTick = 10, StaminaConsumedTick = 11,
		};

		[Test]
		public void ResourceState_Equality_SeesEveryField()
		{
			CharacterAttributeResourceState a = State();
			Assert.IsTrue(a.Equals(State()), "the same values are equal");
			Assert.AreEqual(a.GetHashCode(), State().GetHashCode(), "and hash alike");
			Assert.IsTrue(a.Equals((object)State()), "through object too");

			var changes = new List<Action<CharacterAttributeResourceState[]>>
			{
				s => s[0].NextRegenTick++, s => s[0].Health += 0.5f, s => s[0].MaxHealth++, s => s[0].Mana += 0.5f,
				s => s[0].MaxMana++, s => s[0].Stamina += 0.5f, s => s[0].MaxStamina++, s => s[0].Breath += 0.5f,
				s => s[0].HealthConsumedTick++, s => s[0].ManaConsumedTick++, s => s[0].StaminaConsumedTick++,
			};
			int fields = typeof(CharacterAttributeResourceState).GetFields(BindingFlags.Public | BindingFlags.Instance).Length;
			Assert.AreEqual(fields, changes.Count, "a field was added: add it to Equals, GetHashCode and this list");
			for (int i = 0; i < changes.Count; i++)
			{
				var changed = new[] { State() };
				changes[i](changed);
				Assert.IsFalse(a.Equals(changed[0]), $"change {i} is seen");
			}
		}

		[Test]
		public void SortedKeys_AreAscending_AndTheListIsReused()
		{
			var map = new Dictionary<int, string>();
			var random = new Random(7);
			for (int i = 0; i < 60; i++)
			{
				map[random.Next(int.MinValue, int.MaxValue)] = "x";
			}
			var scratch = new List<int> { 99, 98 };
			List<int> sorted = CharacterAttributeController.SortedKeys(map, scratch);

			var expected = new List<int>(map.Keys);
			expected.Sort();
			Assert.AreSame(scratch, sorted, "the scratch list is filled, not replaced");
			CollectionAssert.AreEqual(expected, sorted, "ascending, as List.Sort put them");

			Assert.AreEqual(0, CharacterAttributeController.SortedKeys(new Dictionary<int, string>(), scratch).Count, "cleared first");
		}

		/// <summary>
		/// The spawn payload keeps its ascending key order between writes: trusted while it is the map's key set, sorted
		/// again whenever it is not, however the map was changed (the dictionaries are handed out).
		/// </summary>
		[Test]
		public void KeptSortedValues_TrustTheKeptOrder_OnlyWhileTheKeySetIsTheSame()
		{
			var map = new Dictionary<int, string>();
			var random = new Random(11);
			for (int i = 0; i < 40; i++)
			{
				int key = random.Next(int.MinValue, int.MaxValue);
				map[key] = "v" + key;
			}
			var order = new List<int>();
			var values = new List<string>();

			void AssertAscending(string because)
			{
				var expected = new List<int>(map.Keys);
				expected.Sort();
				CollectionAssert.AreEqual(expected, order, because);
				Assert.AreEqual(expected.Count, values.Count, because);
				for (int i = 0; i < expected.Count; i++)
				{
					Assert.AreSame(map[expected[i]], values[i], because);
				}
			}

			CharacterAttributeController.KeptSortedValues(map, order, values);
			AssertAscending("first write: sorted");

			// The kept order is trusted, not sorted again, while the key set is the same: shown by keeping a reversed one.
			order.Reverse();
			int top = order[0];
			CharacterAttributeController.KeptSortedValues(map, order, values);
			Assert.AreEqual(top, order[0], "the same set: the kept order is not sorted again");
			Assert.AreSame(map[top], values[0], "and is read as it is");
			order.Sort();

			// A value replaced under its key is read anew; the order stands.
			int some = order[5];
			map[some] = "replaced";
			CharacterAttributeController.KeptSortedValues(map, order, values);
			AssertAscending("a replaced value");
			Assert.AreEqual("replaced", values[5]);

			// One key for another, the count unchanged.
			map.Remove(order[3]);
			map[int.MaxValue] = "last";
			map[int.MinValue] = "first";
			map.Remove(order[7]);
			CharacterAttributeController.KeptSortedValues(map, order, values);
			AssertAscending("swapped keys, same count");

			map[12345] = "added";
			CharacterAttributeController.KeptSortedValues(map, order, values);
			AssertAscending("a key added");

			map.Remove(12345);
			CharacterAttributeController.KeptSortedValues(map, order, values);
			AssertAscending("a key removed");

			map.Clear();
			CharacterAttributeController.KeptSortedValues(map, order, values);
			Assert.AreEqual(0, order.Count, "emptied");
			Assert.AreEqual(0, values.Count, "emptied");
		}

		/// <summary>
		/// A controller that has written its payload before writes the same bytes as one writing for the first time, after
		/// any change to its sheet: adds through the controller, and removals and swaps made straight on the handed-out maps.
		/// </summary>
		[Test]
		public void AttributePayload_IsTheSame_WithTheKeptOrder()
		{
			var objects = new List<UnityEngine.Object>();
			try
			{
				var templates = new List<CharacterAttributeTemplate>();
				for (int i = 0; i < 12; i++)
				{
					CharacterAttributeTemplate template = UnityEngine.ScriptableObject.CreateInstance<CharacterAttributeTemplate>();
					template.name = "KeptOrder_Attribute_" + i;
					template.InitialValue = 10 + i;
					template.AddToCache(template.name);
					objects.Add(template);
					templates.Add(template);
				}

				CharacterAttributeController Make(string name)
				{
					var go = new UnityEngine.GameObject(name);
					objects.Add(go);
					CharacterAttributeController controller = go.AddComponent<CharacterAttributeController>();
					// A resource attribute reads its character's loaded flag when it clamps; a stub that is not loaded
					// keeps the numbers as written, so both controllers hold exactly what Fill gives them.
					typeof(CharacterBehaviour).GetProperty("Character", BindingFlags.Instance | BindingFlags.Public)
						.SetValue(controller, new Harness.StubCharacter());
					return controller;
				}

				// The sheet both controllers get: attributes 0-7 and resources 8-11, each with its own numbers.
				void Fill(CharacterAttributeController controller, IList<int> attributeIndexes, IList<int> resourceIndexes)
				{
					foreach (int i in attributeIndexes)
					{
						controller.AddAttribute(new CharacterAttribute(controller, templates[i].ID, 10 + i, i));
					}
					foreach (int i in resourceIndexes)
					{
						controller.AddResourceAttribute(new CharacterResourceAttribute(controller, templates[i].ID, 100 + i, 50 + i, i));
					}
				}

				byte[] Bytes(CharacterAttributeController controller, bool ownerShape)
				{
					var writer = new FishNet.Serializing.Writer();
					controller.WritePayload(writer, ownerShape);
					ArraySegment<byte> segment = writer.GetArraySegment();
					var bytes = new byte[segment.Count];
					Array.Copy(segment.Array, segment.Offset, bytes, 0, segment.Count);
					return bytes;
				}

				void AssertSameAsFresh(CharacterAttributeController warm, IList<int> attributeIndexes, IList<int> resourceIndexes, string because)
				{
					CharacterAttributeController fresh = Make("KeptOrder_Fresh");
					Fill(fresh, attributeIndexes, resourceIndexes);
					CollectionAssert.AreEqual(Bytes(fresh, false), Bytes(warm, false), because + " (observer)");
					CollectionAssert.AreEqual(Bytes(fresh, true), Bytes(warm, true), because + " (owner)");
				}

				var attributes = new List<int> { 5, 0, 7, 2, 1 };
				var resources = new List<int> { 10, 8 };
				CharacterAttributeController warmed = Make("KeptOrder_Warm");
				Fill(warmed, attributes, resources);
				AssertSameAsFresh(warmed, attributes, resources, "first write");
				AssertSameAsFresh(warmed, attributes, resources, "written again, nothing changed");

				Fill(warmed, new[] { 3 }, new[] { 9 });
				attributes.Add(3);
				resources.Add(9);
				AssertSameAsFresh(warmed, attributes, resources, "added through the controller");

				// One for another straight on the maps, the counts unchanged.
				warmed.Attributes.Remove(templates[0].ID);
				warmed.Attributes[templates[6].ID] = new CharacterAttribute(warmed, templates[6].ID, 16, 6);
				attributes.Remove(0);
				attributes.Add(6);
				warmed.ResourceAttributes.Remove(templates[8].ID);
				warmed.ResourceAttributes[templates[11].ID] = new CharacterResourceAttribute(warmed, templates[11].ID, 111, 61, 11);
				resources.Remove(8);
				resources.Add(11);
				AssertSameAsFresh(warmed, attributes, resources, "swapped on the handed-out maps");

				warmed.Attributes.Remove(templates[5].ID);
				attributes.Remove(5);
				AssertSameAsFresh(warmed, attributes, resources, "removed on the handed-out map");
			}
			finally
			{
				foreach (UnityEngine.Object o in objects)
				{
					if (o is CharacterAttributeTemplate template)
					{
						template.RemoveFromCache();
					}
					UnityEngine.Object.DestroyImmediate(o);
				}
			}
		}

		/// <summary>
		/// Every networked object's observer used to subscribe to ServerManager.OnRemoteConnectionState. The invocation list
		/// ran to thousands and each despawn's Delegate.Remove copied it (32 KB/s while NPCs parked). The ServerManager now
		/// keeps the observers in a set and tells them itself, at the point their handlers used to run.
		/// </summary>
		[Test]
		public void Observers_AreToldOfStoppedConnections_WithoutSubscribingEach()
		{
			string observer = System.IO.File.ReadAllText("Assets/Plugins/FishNet/Runtime/Observing/NetworkObserver.cs");
			StringAssert.DoesNotContain("OnRemoteConnectionState +=", observer, "no per-object subscription");
			StringAssert.DoesNotContain("OnRemoteConnectionState -=", observer, "and no per-object unsubscribe");
			StringAssert.Contains("AddConnectionStopObserver(this)", observer);
			StringAssert.Contains("RemoveConnectionStopObserver(this)", observer);

			string server = System.IO.File.ReadAllText("Assets/Plugins/FishNet/Runtime/Managing/Server/ServerManager.cs");
			int stopped = server.IndexOf("conn.SetDisconnecting(true);", StringComparison.Ordinal);
			int invoke = server.IndexOf("OnRemoteConnectionState?.Invoke(conn, args);", stopped, StringComparison.Ordinal);
			int told = server.IndexOf("observer.RemoteConnectionStopped(conn);", stopped, StringComparison.Ordinal);
			int removed = server.IndexOf("Clients.Remove(id);", stopped, StringComparison.Ordinal);
			Assert.IsTrue(stopped > 0 && invoke > stopped && told > invoke && removed > told,
				"observers are told after the event and before the connection is removed, where their handlers ran");

			var go = new UnityEngine.GameObject("observer-dispatch");
			try
			{
				var manager = go.AddComponent<FishNet.Managing.Server.ServerManager>();
				var watcher = go.AddComponent<FishNet.Observing.NetworkObserver>();
				var set = (HashSet<FishNet.Observing.NetworkObserver>)typeof(FishNet.Managing.Server.ServerManager)
					.GetField("_connectionStopObservers", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(manager);
				MethodInfo add = typeof(FishNet.Managing.Server.ServerManager).GetMethod("AddConnectionStopObserver", BindingFlags.NonPublic | BindingFlags.Instance);
				MethodInfo remove = typeof(FishNet.Managing.Server.ServerManager).GetMethod("RemoveConnectionStopObserver", BindingFlags.NonPublic | BindingFlags.Instance);
				add.Invoke(manager, new object[] { watcher });
				add.Invoke(manager, new object[] { watcher });
				Assert.AreEqual(1, set.Count, "an observer is registered once");
				remove.Invoke(manager, new object[] { watcher });
				Assert.AreEqual(0, set.Count, "and leaves on deinitialize");

				var met = new HashSet<FishNet.Connection.NetworkConnection>();
				var leaving = new FishNet.Connection.NetworkConnection { ClientId = 5 };
				var staying = new FishNet.Connection.NetworkConnection { ClientId = 6 };
				met.Add(leaving);
				met.Add(staying);
				typeof(FishNet.Observing.NetworkObserver).GetField("_nonTimedMet", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(watcher, met);
				typeof(FishNet.Observing.NetworkObserver).GetMethod("RemoteConnectionStopped", BindingFlags.NonPublic | BindingFlags.Instance)
					.Invoke(watcher, new object[] { leaving });
				Assert.IsFalse(met.Contains(leaving), "a stopped connection leaves the observer's met set");
				Assert.IsTrue(met.Contains(staying), "the others stay");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		private sealed class FakeCollider : FishNet.Component.Prediction.NetworkColliderPostPhysicsList.IMember
		{
			public readonly string Name;
			public readonly List<string> Log;
			public Action OnRun;
			public FakeCollider(string name, List<string> log) { Name = name; Log = log; }
			public void InvokePostPhysicsSimulation(float delta) { Log.Add(Name); OnRun?.Invoke(); }
		}

		/// <summary>
		/// Colliders run from one shared post-physics subscription instead of one each (each despawn's unsubscribe copied
		/// the invocation list). They were the event's only subscribers, so join order is the order they ran in, and it is
		/// kept through removals; members leaving or joining during a walk behave as the event did, except that one removed
		/// mid-walk is not called on its way out.
		/// </summary>
		[Test]
		public void CollidersPostPhysics_RunInJoinOrder_ThroughJoinsAndLeaves()
		{
			Type listType = typeof(FishNet.Component.Prediction.NetworkColliderPostPhysicsList);
			object list = Activator.CreateInstance(listType, true);
			MethodInfo add = listType.GetMethod("Add", BindingFlags.NonPublic | BindingFlags.Instance);
			MethodInfo leave = listType.GetMethod("Leave", BindingFlags.NonPublic | BindingFlags.Instance);
			MethodInfo walk = listType.GetMethod("Walk", BindingFlags.NonPublic | BindingFlags.Instance);
			var log = new List<string>();
			FakeCollider a = new("a", log), b = new("b", log), c = new("c", log), d = new("d", log), late = new("late", log);
			foreach (FakeCollider member in new[] { a, b, c, d })
			{
				add.Invoke(list, new object[] { member });
			}
			add.Invoke(list, new object[] { b });

			void Walk()
			{
				log.Clear();
				walk.Invoke(list, new object[] { 0.02f });
			}

			Walk();
			CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, log, "join order, each once");

			leave.Invoke(list, new object[] { b });
			Walk();
			CollectionAssert.AreEqual(new[] { "a", "c", "d" }, log, "a removal keeps the order of the rest");

			a.OnRun = () => { leave.Invoke(list, new object[] { c }); add.Invoke(list, new object[] { late }); };
			Walk();
			CollectionAssert.AreEqual(new[] { "a", "d" }, log, "removed mid-walk: not called; joined mid-walk: not yet");
			a.OnRun = null;

			Walk();
			CollectionAssert.AreEqual(new[] { "a", "d", "late" }, log, "the late joiner runs next walk, last");
			Assert.AreEqual(3, (int)listType.GetProperty("Count", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(list), "the emptied slot was compacted");

			leave.Invoke(list, new object[] { new FakeCollider("never", log) });
			Walk();
			CollectionAssert.AreEqual(new[] { "a", "d", "late" }, log, "leaving a list one is not on does nothing");
		}

		/// <summary>
		/// The rest of the per-despawn delegate garbage: the server ran seven prediction unsubscribes it never subscribed, and
		/// regions and switches built a fresh delegate on every subscribe and unsubscribe. Regions keep their own subscription
		/// (their enters and exits feed prediction, so their place among post-tick subscribers stays as it was).
		/// </summary>
		[Test]
		public void DespawnUnsubscribes_DoNotBuildDelegates()
		{
			string prediction = System.IO.File.ReadAllText("Assets/Plugins/FishNet/Runtime/Object/NetworkObject/NetworkObject.Prediction.cs");
			StringAssert.Contains("if (subscribe == _predictionCallbacksSubscribed)", prediction, "an unsubscribe without a subscribe does nothing");

			string region = System.IO.File.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/Region/Region.cs");
			StringAssert.Contains("OnPostTick += onPostTick", region, "the region subscribes its kept delegate");
			StringAssert.Contains("OnPostTick -= onPostTick", region, "and unsubscribes the same one");
			StringAssert.DoesNotContain("OnPostTick -= TimeManager_OnPostTick", region);

			string switchSource = System.IO.File.ReadAllText("Assets/FishMMO/Modules/WorldInteractables/Runtime/Switch/Switch.cs");
			StringAssert.DoesNotContain("SolidDecided -= OnTargetSolidDecided", switchSource, "the switch uses its kept delegate");

			string collider = System.IO.File.ReadAllText("Assets/Plugins/FishNet/Runtime/Generated/Component/Prediction/NetworkColliderBase.cs");
			StringAssert.DoesNotContain("OnPostPhysicsSimulation +=", collider, "colliders share one subscription");
			StringAssert.DoesNotContain("OnPostPhysicsSimulation -=", collider);
		}

		private static ExposureReconcileEntry Exp(int id, ushort level) => new ExposureReconcileEntry { TemplateID = id, Level = level };

		private static FishNet.Serializing.Reader Written(ExposureReconcileEntry[] prev, ExposureReconcileEntry[] next, out FishNet.Serializing.Writer writer)
		{
			writer = new FishNet.Serializing.Writer();
			Assert.IsTrue(ExposureReconcileEntry.WriteArrayDelta(writer, prev, next, FishNet.Serializing.DeltaSerializerOption.Unset), "something to write");
			writer.WriteInt32(0x5EED); // a marker after the body: the reader must end exactly where the body does
			return new FishNet.Serializing.Reader(writer.GetArraySegment(), null);
		}

		/// <summary>
		/// The server decodes each reconcile it writes and keeps the result as the base for later deltas. Every array section
		/// of that decode was a new copy of the array just written; given that array as <c>match</c>, a reader returns it
		/// when the stream reproduces it, and decodes a copy exactly as before when it does not.
		/// </summary>
		[Test]
		public void ReconcileArrays_DecodingTheirOwnWrite_ReturnTheWrittenArray()
		{
			ExposureReconcileEntry[] prev = { Exp(1, 10), Exp(2, 20), Exp(3, 30), Exp(4, 40) };
			ExposureReconcileEntry[] next = { Exp(1, 10), Exp(2, 21), Exp(3, 30), Exp(4, 41) };

			// Index delta, own write: the written array itself.
			var reader = Written(prev, next, out _);
			Assert.AreSame(next, ExposureReconcileEntry.ReadArrayDelta(reader, prev, next), "the array that was written");
			Assert.AreEqual(0x5EED, reader.ReadInt32(), "the reader ends where the body does");

			// Index delta, no match: a decoded copy, as before.
			reader = Written(prev, next, out _);
			ExposureReconcileEntry[] decoded = ExposureReconcileEntry.ReadArrayDelta(reader, prev);
			Assert.AreNotSame(next, decoded);
			CollectionAssert.AreEqual(next, decoded);
			Assert.AreEqual(0x5EED, reader.ReadInt32());

			// A match the stream does not reproduce: rewound, then decoded as a copy of what the stream says.
			ExposureReconcileEntry[] other = { Exp(1, 10), Exp(2, 99), Exp(3, 30), Exp(4, 41) };
			reader = Written(prev, next, out _);
			decoded = ExposureReconcileEntry.ReadArrayDelta(reader, prev, other);
			Assert.AreNotSame(other, decoded, "not the mismatched array");
			CollectionAssert.AreEqual(next, decoded, "what was written");
			Assert.AreEqual(0x5EED, reader.ReadInt32(), "and the stream stays aligned after the rewind");

			// An unchanged entry that differs between the base and the match is a mismatch too.
			ExposureReconcileEntry[] driftedBase = { Exp(1, 11), Exp(2, 21), Exp(3, 30), Exp(4, 41) };
			reader = Written(prev, next, out _);
			decoded = ExposureReconcileEntry.ReadArrayDelta(reader, prev, driftedBase);
			Assert.AreNotSame(driftedBase, decoded);
			CollectionAssert.AreEqual(next, decoded);

			// Full form (a length change), own write and mismatch.
			ExposureReconcileEntry[] longer = { Exp(1, 10), Exp(2, 20), Exp(3, 30), Exp(4, 40), Exp(5, 50) };
			reader = Written(prev, longer, out _);
			Assert.AreSame(longer, ExposureReconcileEntry.ReadArrayDelta(reader, prev, longer), "full form: the written array");
			Assert.AreEqual(0x5EED, reader.ReadInt32());
			ExposureReconcileEntry[] longerOther = { Exp(1, 10), Exp(2, 20), Exp(3, 30), Exp(4, 40), Exp(6, 50) };
			reader = Written(prev, longer, out _);
			decoded = ExposureReconcileEntry.ReadArrayDelta(reader, prev, longerOther);
			Assert.AreNotSame(longerOther, decoded);
			CollectionAssert.AreEqual(longer, decoded);
			Assert.AreEqual(0x5EED, reader.ReadInt32());
		}

		/// <summary>FishNet marks only the writer's own decode, and clears the mark afterwards.</summary>
		[Test]
		public void TheOwnWriteMark_WrapsOnlyTheWritersDecode()
		{
			Assert.IsFalse(FishNet.Object.Prediction.ReconcileOwnWrite<CharacterReconcileData>.Active, "not set outside a write");
			string deltas = System.IO.File.ReadAllText("Assets/Plugins/FishNet/Runtime/Object/Prediction/ReconcileDeltas.cs");
			int begin = deltas.IndexOf("ReconcileOwnWrite<T>.Begin(this);", StringComparison.Ordinal);
			int decode = deltas.IndexOf("decoded = reader.ReadDeltaReconcileBody(baselineValue, isFull);", StringComparison.Ordinal);
			int end = deltas.IndexOf("ReconcileOwnWrite<T>.End();", StringComparison.Ordinal);
			Assert.IsTrue(begin > 0 && decode > begin && end > decode, "begin, decode, end (in a finally)");
		}

		[Test]
		public void FreeTransformSlots_ComeBackLowestFirst()
		{
			Type frames = Type.GetType("FishNet.Component.Transforming.NetworkTransformFrames, FishNet.Runtime");
			Assert.IsNotNull(frames, "NetworkTransformFrames");
			Type slotsType = frames.GetNestedType("ConnectionSlots", BindingFlags.NonPublic);
			Assert.IsNotNull(slotsType, "ConnectionSlots");
			object slots = Activator.CreateInstance(slotsType, true);
			MethodInfo add = slotsType.GetMethod("AddFree");
			MethodInfo take = slotsType.GetMethod("TakeLowestFree");
			var free = (List<int>)slotsType.GetField("Free").GetValue(slots);

			var random = new Random(11);
			var reference = new SortedSet<int>();
			for (int round = 0; round < 400; round++)
			{
				if (reference.Count == 0 || random.Next(3) > 0)
				{
					int slot = random.Next(0, 500);
					if (reference.Add(slot))
					{
						add.Invoke(slots, new object[] { slot });
					}
				}
				else
				{
					int expected = reference.Min;
					reference.Remove(expected);
					Assert.AreEqual(expected, (int)take.Invoke(slots, null), $"round {round}: the lowest free slot");
				}
				Assert.AreEqual(reference.Count, free.Count, $"round {round}: as many free slots");
			}
		}
	}
}
