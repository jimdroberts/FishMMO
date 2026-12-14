using System.Collections.Generic;
using System.Reflection;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// NPC riders (a town guard on patrol): the brain's riding rules (<see cref="NpcRiding"/>), the mount part every NPC
	/// carries, the module's buff hooks that tell an NPC's part and brain its mount changed, and the allocation-free mount
	/// lookup every drawn character runs each frame.
	/// </summary>
	/// <remarks>
	/// The buff controller here is unspawned, so it is not the server; <c>ApplyAuthoritative</c> and <c>Remove</c> still
	/// change its set and raise the add and remove events the module listens to, which is all riding needs.
	/// </remarks>
	[TestFixture]
	public class NpcRidingTests
	{
		private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
		private const float TickDelta30 = 1f / 30f;
		private const uint ApplyTick = 100u;

		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private readonly List<BaseBuffTemplate> templates = new List<BaseBuffTemplate>();
		private int added;

		[SetUp]
		public void SetUp()
		{
			MountsModule.EnsureHooks();
			IBuffController.OnAddBuff += CountAdded;
		}

		[TearDown]
		public void TearDown()
		{
			IBuffController.OnAddBuff -= CountAdded;
			added = 0;
			foreach (BaseBuffTemplate template in templates)
			{
				template.RemoveFromCache();
				Object.DestroyImmediate(template);
			}
			templates.Clear();
			foreach (GameObject go in gameObjects)
			{
				if (go != null)
				{
					Object.DestroyImmediate(go);
				}
			}
			gameObjects.Clear();
		}

		private void CountAdded(IBuffController controller, Buff buff) => added++;

		// ── The part ────────────────────────────────────────────────────────────────────

		[Test]
		public void EveryNpc_GetsTheMountPart_AndPlayersKeepTheirs()
		{
			Assert.That(CharacterParts.PartsFor(typeof(NPC)), Has.Member(typeof(MountController)), "every client draws an NPC's mount");
			Assert.That(CharacterParts.PartsFor(typeof(PlayerCharacter)), Has.Member(typeof(MountController)));
			int onPlayer = 0;
			foreach (System.Type part in CharacterParts.PartsFor(typeof(PlayerCharacter)))
			{
				onPlayer += part == typeof(MountController) ? 1 : 0;
			}
			Assert.That(onPlayer, Is.EqualTo(1), "the NPC declaration does not reach players");
		}

		[Test]
		public void TheBrain_IsTheRiderTheModuleTalksTo()
		{
			Assert.That(typeof(IMountRider).IsAssignableFrom(typeof(AIController)), Is.True,
				"registered on its character like any behaviour, so the module finds it with TryGet");
		}

		// ── The refusals ────────────────────────────────────────────────────────────────

		[Test]
		public void Refusal_AsksInOrder()
		{
			Assert.That(NpcRiding.Refusal(false, true, true, true), Is.EqualTo(NpcRideRefusal.NoMount));
			Assert.That(NpcRiding.Refusal(true, true, true, true), Is.EqualTo(NpcRideRefusal.Dead));
			Assert.That(NpcRiding.Refusal(true, false, true, true), Is.EqualTo(NpcRideRefusal.InCombat));
			Assert.That(NpcRiding.Refusal(true, false, false, true), Is.EqualTo(NpcRideRefusal.MovementBlocked));
			Assert.That(NpcRiding.Refusal(true, false, false, false), Is.EqualTo(NpcRideRefusal.None));
		}

		[Test]
		public void MountUp_RefusesTheDead_TheFighting_TheSwimming_AndTheSheltered()
		{
			MountBuffTemplate horse = MakeMount("Horse", 1.7f);
			Rig rig = MakeRig("Refusals");

			rig.Character.EnableFlags(CharacterFlags.IsDead);
			Assert.That(NpcRiding.TryMountUp(rig.Character, horse, false, false), Is.EqualTo(NpcRideRefusal.Dead));
			rig.Character.DisableFlags(CharacterFlags.IsDead);

			rig.Character.EnableFlags(CharacterFlags.IsInCombat);
			Assert.That(NpcRiding.TryMountUp(rig.Character, horse, false, false), Is.EqualTo(NpcRideRefusal.InCombat),
				"the combat flag outlasts a fight: no riding until it clears");
			rig.Character.DisableFlags(CharacterFlags.IsInCombat);
			Assert.That(NpcRiding.TryMountUp(rig.Character, horse, true, false), Is.EqualTo(NpcRideRefusal.InCombat), "a fighting brain");

			Assert.That(NpcRiding.TryMountUp(rig.Character, horse, false, true), Is.EqualTo(NpcRideRefusal.MovementBlocked));
			Assert.That(NpcRiding.TryMountUp(rig.Character, horse, false, false, knownSheltered: true), Is.EqualTo(NpcRideRefusal.Sheltered));
			Assert.That(NpcRiding.TryMountUp(rig.Character, null, false, false), Is.EqualTo(NpcRideRefusal.NoMount));

			Assert.That(added, Is.Zero, "no refusal applies anything");
			Assert.That(NpcRiding.Holds(rig.Character, horse), Is.False);
		}

		[Test]
		public void MountUp_WithoutTheMountPart_IsRefused()
		{
			MountBuffTemplate horse = MakeMount("NoPart", 1.7f);
			Rig rig = MakeRig("NoPart", withPart: false);
			Assert.That(NpcRiding.TryMountUp(rig.Character, horse, false, false), Is.EqualTo(NpcRideRefusal.NoMountPart),
				"nothing would draw it or pace it");
			Assert.That(NpcRiding.TryMountUp(new ProbeNpc(), horse, false, false), Is.EqualTo(NpcRideRefusal.NoBuffs));
		}

		// ── Riding ──────────────────────────────────────────────────────────────────────

		[Test]
		public void MountUp_AppliesTheMountBuff_Once()
		{
			MountBuffTemplate horse = MakeMount("Once", 1.7f);
			Rig rig = MakeRig("Once");
			Assert.That(NpcRiding.SpeedMultiplier(rig.Character), Is.EqualTo(1f), "on foot");

			Assert.That(NpcRiding.TryMountUp(rig.Character, horse, false, false), Is.EqualTo(NpcRideRefusal.None));
			Assert.That(NpcRiding.Holds(rig.Character, horse), Is.True);
			Assert.That(rig.Part.IsMounted, Is.True, "the part reads the same buff");
			Assert.That(NpcRiding.SpeedMultiplier(rig.Character), Is.EqualTo(1.7f).Within(1e-5f), "a horse's +70%");

			Assert.That(NpcRiding.TryMountUp(rig.Character, horse, false, false), Is.EqualTo(NpcRideRefusal.None));
			Assert.That(added, Is.EqualTo(1), "idempotent: riding already, nothing is applied again");
		}

		[Test]
		public void GettingOnAndOff_RepacesTheBrain_ByAnyPath()
		{
			MountBuffTemplate horse = MakeMount("Pace", 1.7f);
			Rig rig = MakeRig("Pace");

			NpcRiding.TryMountUp(rig.Character, horse, false, false);
			Assert.That(rig.Rider.Changes, Is.EqualTo(new List<Vector2> { new Vector2(1f, 1.7f) }), "on: from a walk to a horse's pace");

			Assert.That(NpcRiding.Dismount(rig.Character, horse), Is.True);
			Assert.That(rig.Rider.Changes[1], Is.EqualTo(new Vector2(1.7f, 1f)), "off: back to its own feet");
			Assert.That(NpcRiding.Holds(rig.Character, horse), Is.False);
			Assert.That(NpcRiding.Dismount(rig.Character, horse), Is.False, "nothing to get off");

			// Removed by another path (a cast ending it, a full pool): the hook hears it all the same.
			NpcRiding.TryMountUp(rig.Character, horse, false, false);
			rig.Buffs.Remove(horse.ID);
			Assert.That(rig.Rider.Changes.Count, Is.EqualTo(4));
			Assert.That(rig.Rider.Changes[3], Is.EqualTo(new Vector2(1.7f, 1f)));
		}

		[Test]
		public void AnOrdinaryBuff_TellsTheRiderNothing()
		{
			Rig rig = MakeRig("Ordinary");
			ProbeBuff plain = ScriptableObject.CreateInstance<ProbeBuff>();
			plain.name = "NpcRiding_Plain";
			plain.Duration = 30f;
			plain.AddToCache(plain.name);
			templates.Add(plain);
			rig.Buffs.ApplyAuthoritative(plain, ApplyTick);
			rig.Buffs.Remove(plain.ID);
			Assert.That(rig.Rider.Changes, Is.Empty);
		}

		[Test]
		public void RescaledSpeed_KeepsTheStatesGait_AtTheNewPace()
		{
			Assert.That(NpcRiding.RescaledSpeed(3.5f, 1f, 1.7f), Is.EqualTo(5.95f).Within(1e-4f), "a walk on horseback");
			Assert.That(NpcRiding.RescaledSpeed(5.95f, 1.7f, 1f), Is.EqualTo(3.5f).Within(1e-4f), "and off again");
			Assert.That(NpcRiding.RescaledSpeed(7f, 1.7f, 1.3f), Is.EqualTo(7f * 1.3f / 1.7f).Within(1e-4f), "a run, horse to cow");
			Assert.That(NpcRiding.RescaledSpeed(4f, 0f, 1.7f), Is.EqualTo(4f), "a bad multiplier changes nothing");
		}

		[Test]
		public void ARoofThatRefused_IsRemembered_UntilItHasMoved()
		{
			Vector3 at = new Vector3(10f, 0f, 10f);
			Assert.That(NpcRiding.ShelterRefusalHolds(false, at, at), Is.False, "never refused");
			Assert.That(NpcRiding.ShelterRefusalHolds(true, at, at + Vector3.right * 2.9f), Is.True);
			Assert.That(NpcRiding.ShelterRefusalHolds(true, at, at + Vector3.right * NpcRiding.ShelterMemoMetres), Is.False);
		}

		// ── The server's check on a rider ───────────────────────────────────────────────

		[Test]
		public void NpcRoofCheck_WaitsUntilTheRiderHasMoved()
		{
			Vector3 post = new Vector3(5f, 2f, 5f);
			Assert.That(MountController.NpcShelterCheckDue(post, post), Is.False, "a guard standing at its post asks nothing");
			Assert.That(MountController.NpcShelterCheckDue(post, post + Vector3.forward * 3.9f), Is.False);
			Assert.That(MountController.NpcShelterCheckDue(post, post + Vector3.forward * MountController.NpcShelterRecheckMetres), Is.True);
		}

		// ── The mount lookup ────────────────────────────────────────────────────────────

		[Test]
		public void ThePart_KeepsItsMount_UntilTheBuffSetChanges_ByAnyPath()
		{
			MountBuffTemplate horse = MakeMount("KeptHorse", 1.7f);
			MountBuffTemplate pony = MakeMount("KeptPony", 1.3f);
			Rig rig = MakeRig("Kept");
			Assert.That(rig.Part.IsMounted, Is.False, "on foot");
			Assert.That(SetListeners(rig.Buffs), Is.EqualTo(1), "the part listens once it has asked");

			NpcRiding.TryMountUp(rig.Character, horse, false, false);
			Assert.That(NpcRiding.SpeedMultiplier(rig.Character), Is.EqualTo(1.7f).Within(1e-5f), "an add is heard");
			Assert.That(NpcRiding.Dismount(rig.Character, horse), Is.True);
			Assert.That(rig.Part.IsMounted, Is.False, "a removal is heard");

			// One mount for another, the count unchanged: the kept answer goes all the same.
			NpcRiding.TryMountUp(rig.Character, pony, false, false);
			Assert.That(NpcRiding.SpeedMultiplier(rig.Character), Is.EqualTo(1.3f).Within(1e-5f));

			// A change made through the handed-out dictionary counts at the hand-out, as the change count always has.
			rig.Buffs.Buffs.Remove(pony.ID);
			Assert.That(rig.Part.IsMounted, Is.False, "the handed-out set changed");

			// Stopped and started again (a pooled character): the part leaves the controller and listens again once.
			rig.Part.OnStopNetwork();
			Assert.That(SetListeners(rig.Buffs), Is.Zero, "a stopped part listens to nothing");
			NpcRiding.TryMountUp(rig.Character, horse, false, false);
			Assert.That(rig.Part.IsMounted, Is.True, "found again on the next ask");
			Assert.That(SetListeners(rig.Buffs), Is.EqualTo(1), "never twice");
		}

		/// <summary>How many listen to <paramref name="buffs"/>' set changes.</summary>
		private static int SetListeners(BuffController buffs)
		{
			var listeners = (System.Delegate)typeof(BuffController).GetField("BuffSetChanged", Private).GetValue(buffs);
			return listeners == null ? 0 : listeners.GetInvocationList().Length;
		}


		[Test]
		public void ActiveMount_IsTheLowestID_AndLeavesOutOrAddsOnRequest()
		{
			MountBuffTemplate a = MakeMount("LookupA", 1.3f);
			MountBuffTemplate b = MakeMount("LookupB", 1.7f);
			MountBuffTemplate low = a.ID < b.ID ? a : b;
			MountBuffTemplate high = low == a ? b : a;
			var buffs = new SortedDictionary<int, Buff>
			{
				{ a.ID, new Buff(a.ID, ApplyTick, TickDelta30) },
				{ b.ID, new Buff(b.ID, ApplyTick, TickDelta30) },
			};
			Assert.That(MountRules.ActiveMount(buffs), Is.SameAs(low), "the set's own order: the first key");
			Assert.That(MountRules.ActiveMount(buffs, true, low.ID, null), Is.SameAs(high));
			buffs.Remove(low.ID);
			Assert.That(MountRules.ActiveMount(buffs), Is.SameAs(high));
			Assert.That(MountRules.ActiveMount(buffs, false, 0, low), Is.SameAs(low), "the removed one counted back in");
			Assert.That(MountRules.GroundSpeedMultiplier(null), Is.EqualTo(1f));
		}

		[Test]
		public void ActiveMount_AllocatesNothing()
		{
			MountBuffTemplate horse = MakeMount("Garbage", 1.7f);
			var buffs = new SortedDictionary<int, Buff> { { horse.ID, new Buff(horse.ID, ApplyTick, TickDelta30) } };
			for (int i = 0; i < 8; i++)
			{
				buffs[1000 + i] = null;
			}
			MountRules.ActiveMount(buffs);
			TestDelegate ask = () => { MountRules.ActiveMount(buffs); };
			Assert.That(ask,
				UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(NUnit.Framework.Is.Not),
				"every drawn character asks it every frame");
		}

		// ── The legs ────────────────────────────────────────────────────────────────────

		[Test]
		public void Legs_ArePacedFromTheSeenMotion()
		{
			const float dt = 1f / 60f;
			float speed = 0f;
			Vector3 at = Vector3.zero;
			for (int i = 0; i < 120; i++)
			{
				// Three metres a second across, bobbing up and down: only the ground speed counts.
				Vector3 next = at + new Vector3(3f * dt, (i % 2 == 0 ? 0.05f : -0.05f), 0f);
				speed = MountRules.SeenGroundSpeed(at, next, dt, speed);
				at = next;
			}
			Assert.That(speed, Is.EqualTo(3f).Within(0.05f));
			Assert.That(MountRules.SeenGroundSpeed(at, at + Vector3.forward * 5f, dt, speed), Is.Zero, "a teleport is not a gallop");
			Assert.That(MountRules.SeenGroundSpeed(at, at + Vector3.forward, 0f, speed), Is.EqualTo(speed), "no time, no change");
		}

		[Test]
		public void Legs_FollowTheDrawnFigure_ElseTheBody()
		{
			GameObject root = Track(new GameObject("NpcRiding_Root"));
			GameObject mesh = Track(new GameObject("NpcRiding_Mesh"));
			mesh.transform.SetParent(root.transform, false);
			var npc = new ProbeNpc { Body = root.transform };
			Assert.That(MountController.LegSpeedSource(npc), Is.SameAs(root.transform), "no figure: the network-moved body");
			npc.Figure = mesh.transform;
			Assert.That(MountController.LegSpeedSource(npc), Is.SameAs(mesh.transform), "the figure the eye follows");
		}

		// ── Helpers ─────────────────────────────────────────────────────────────────────

		private GameObject Track(GameObject go)
		{
			gameObjects.Add(go);
			return go;
		}

		private MountBuffTemplate MakeMount(string name, float speed)
		{
			MountBuffTemplate mount = ScriptableObject.CreateInstance<MountBuffTemplate>();
			mount.name = "NpcRiding_" + name;
			mount.GroundSpeedMultiplier = speed;
			mount.BreaksOnAction = true;
			mount.AddToCache(mount.name);
			templates.Add(mount);
			return mount;
		}

		private sealed class Rig
		{
			public ProbeNpc Character;
			public BuffController Buffs;
			public MountController Part;
			public ProbeRider Rider;
		}

		/// <summary>An NPC with an unspawned buff controller ticking at 30 Hz, the mount part (unless left off) and a brain.</summary>
		private Rig MakeRig(string name, bool withPart = true)
		{
			var rig = new Rig { Character = new ProbeNpc(), Rider = new ProbeRider() };
			GameObject go = Track(new GameObject("NpcRiding_" + name));
			rig.Buffs = go.AddComponent<BuffController>();
			typeof(BuffController).GetField("tickDelta", Private).SetValue(rig.Buffs, TickDelta30);
			typeof(BuffController).GetField("lastReplicateTick", Private).SetValue(rig.Buffs, ApplyTick);
			typeof(BuffController).GetField("hasSeenFirstReplicate", Private).SetValue(rig.Buffs, true);
			rig.Buffs.InitializeOnce(rig.Character);
			if (withPart)
			{
				rig.Part = go.AddComponent<MountController>();
				rig.Part.InitializeOnce(rig.Character);
			}
			rig.Rider.InitializeOnce(rig.Character);
			return rig;
		}

		/// <summary>A template with no effects and no FX.</summary>
		private sealed class ProbeBuff : BaseBuffTemplate
		{
			public override void OnApply(Buff buff, ICharacter target) { }
			public override void OnRemove(Buff buff, ICharacter target) { }
			public override void OnApplyStack(Buff buff, ICharacter target) { }
			public override void OnRemoveStack(Buff buff, ICharacter target) { }
			public override GameObject OnApplyFX(Buff buff, ICharacter target) => null;
			public override void OnRemoveFX(GameObject fxInstance, ICharacter target) { }
		}

		/// <summary>The brain's side of the seam: records every change it is told of, as (from, to).</summary>
		private sealed class ProbeRider : IMountRider
		{
			public readonly List<Vector2> Changes = new List<Vector2>();
			public ICharacter Character { get; private set; }
			public bool Initialized => Character != null;
			public bool RidingBlocked => false;
			public void InitializeOnce(ICharacter character)
			{
				Character = character;
				character.RegisterCharacterBehaviour(this);
			}
			public void OnStartCharacter() { }
			public void OnStopCharacter() { }
			public void OnMountChanged(float fromSpeedMultiplier, float toSpeedMultiplier) =>
				Changes.Add(new Vector2(fromSpeedMultiplier, toSpeedMultiplier));
		}

		/// <summary>A minimal character that is not a player, with a working behaviour registry and flags.</summary>
		private sealed class ProbeNpc : ICharacter
		{
			private readonly List<ICharacterBehaviour> behaviours = new List<ICharacterBehaviour>();
			public Transform Body;
			public Transform Figure;
			public long ID { get; set; } = 1;
			public string Name => "NpcRidingProbe";
			public Transform Transform => Body;
			public GameObject GameObject => Body != null ? Body.gameObject : null;
			public Collider Collider { get; set; }
			public FishNet.Connection.NetworkConnection Owner => null;
			public FishNet.Object.NetworkObject NetworkObject => null;
			public FishNet.Managing.Predicting.PredictionManager PredictionManager => null;
			public HashSet<FishNet.Connection.NetworkConnection> Observers { get; } = new HashSet<FishNet.Connection.NetworkConnection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; }
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => Figure;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= 1 << (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(1 << (int)flags);
			public bool IsFlagged(CharacterFlags flags) => (Flags & (1 << (int)flags)) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour)
			{
				if (characterBehaviour != null && !behaviours.Contains(characterBehaviour))
				{
					behaviours.Add(characterBehaviour);
				}
			}
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) => behaviours.Remove(characterBehaviour);
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour
			{
				foreach (ICharacterBehaviour behaviour in behaviours)
				{
					if (behaviour is T found)
					{
						control = found;
						return true;
					}
				}
				control = null;
				return false;
			}
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
		}
	}
}
