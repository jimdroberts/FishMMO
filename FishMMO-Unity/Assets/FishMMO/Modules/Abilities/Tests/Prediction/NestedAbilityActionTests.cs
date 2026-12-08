using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// An area or a hitscan whose hits set off the same asset again: one asset serves every caster, so the inner run must not
	/// change whom the outer one goes on to hit.
	/// </summary>
	[TestFixture]
	public class NestedAbilityActionTests
	{
		private static readonly Vector3 Here = new Vector3(5200f, 40f, -3100f);
		private static readonly Vector3 There = Here + new Vector3(200f, 0f, 0f);

		private readonly List<Object> made = new List<Object>();
		private AbilityTemplate template;
		private AbilityOnHitEvent onHit;
		private Ability ability;
		private Recorder recorder;

		/// <summary>Notes each victim, and on the first one sets the action off again from somewhere else.</summary>
		private sealed class Recorder : BaseAction
		{
			public readonly List<ICharacter> Outer = new List<ICharacter>();
			public readonly List<ICharacter> Inner = new List<ICharacter>();
			public BaseAction Again;
			public AbilityObject From;
			private bool inside;

			public override void Execute(ICharacter initiator, EventData eventData)
			{
				(inside ? Inner : Outer).Add(eventData.TargetCharacter);
				if (inside || Again == null)
				{
					return;
				}
				inside = true;
				try
				{
					Again.Execute(initiator, new AbilityCollisionEventData(initiator, null, From));
				}
				finally
				{
					inside = false;
				}
			}
		}

		[SetUp]
		public void SetUp()
		{
			recorder = new Recorder();
			template = ScriptableObject.CreateInstance<AbilityTemplate>();
			template.name = "NestedActionAbility";
			template.AddToCache(template.name);
			onHit = ScriptableObject.CreateInstance<AbilityOnHitEvent>();
			onHit.name = "NestedActionOnHit";
			onHit.AddToCache(onHit.name);
			onHit.OnConditionsMetActions = new List<BaseAction> { recorder };
			ability = new Ability(1, template, new List<int>());
			Assume.That(ability.AddEvent(onHit), "the test event is compatible");
		}

		[TearDown]
		public void TearDown()
		{
			foreach (Object o in made)
			{
				Object.DestroyImmediate(o);
			}
			made.Clear();
			onHit.RemoveFromCache();
			Object.DestroyImmediate(onHit);
			template.RemoveFromCache();
			Object.DestroyImmediate(template);
		}

		private AbilityObject ObjectAt(Vector3 position)
		{
			var go = new GameObject("Ability object");
			made.Add(go);
			go.transform.position = position;
			AbilityObject abilityObject = go.AddComponent<AbilityObject>();
			abilityObject.Ability = ability;
			// Awake does not run in edit mode.
			const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			typeof(AbilityObject).GetMethod("CacheComponents", Hidden).Invoke(abilityObject, null);
			typeof(AbilityObject).GetField("isServer", Hidden).SetValue(abilityObject, true);
			return abilityObject;
		}

		/// <summary>Characters in a line ahead, nearest first.</summary>
		private List<ICharacter> LineFrom(Vector3 origin, int count)
		{
			var line = new List<ICharacter>();
			for (int i = 0; i < count; i++)
			{
				var go = new GameObject($"Victim {i}");
				made.Add(go);
				go.transform.position = origin + new Vector3(0f, 0f, 2f + i * 1.5f);
				go.AddComponent<SphereCollider>().radius = 0.4f;
				line.Add(go.AddComponent<ProbeVictim>());
			}
			return line;
		}

		private void Check(BaseAction action)
		{
			AbilityObject outer = ObjectAt(Here);
			AbilityObject inner = ObjectAt(There);
			List<ICharacter> outerLine = LineFrom(Here, 4);
			List<ICharacter> innerLine = LineFrom(There, 6);
			Physics.SyncTransforms();
			recorder.Again = action;
			recorder.From = inner;

			// Twice: the second run works in what the first gave back.
			for (int run = 0; run < 2; run++)
			{
				recorder.Outer.Clear();
				recorder.Inner.Clear();
				action.Execute(null, new AbilityCollisionEventData(null, null, outer));
				CollectionAssert.AreEqual(outerLine, recorder.Outer, "the outer run hit its own victims, nearest first");
				Assert.AreEqual(innerLine.Count * outerLine.Count, recorder.Inner.Count, "the inner run ran whole, for every outer hit");
				for (int i = 0; i < recorder.Inner.Count; i++)
				{
					Assert.AreSame(innerLine[i % innerLine.Count], recorder.Inner[i], "and hit its own");
				}
			}
		}

		[Test]
		public void AnAreaSetOffByItsOwnHits_KeepsItsVictims() => Check(new AbilityApplyAreaAction
		{
			RadiusValue = new ConstantFloatValue { Amount = 15f },
			MaxHitsValue = new ConstantValue { Amount = 0 },
		});

		[Test]
		public void AHitscanSetOffByItsOwnHits_KeepsItsVictims() => Check(new AbilityApplyHitscanAction
		{
			RangeValue = new ConstantFloatValue { Amount = 20f },
			MaxHitsValue = new ConstantValue { Amount = 0 },
		});

		[Test]
		public void TheActions_KeepNothingBetweenRuns()
		{
			// One asset is used by every caster in every scene copy, so a field written while it runs is shared by all of them.
			foreach (System.Type type in new[] { typeof(AbilityApplyAreaAction), typeof(AbilityApplyHitscanAction), typeof(ShieldInterceptAction) })
			{
				foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
				{
					Assert.Fail($"{type.Name}.{field.Name}: a private field that is not authored is state shared between casters");
				}
			}
		}

		/// <summary>The smallest character a query can find on a collider.</summary>
		private sealed class ProbeVictim : MonoBehaviour, ICharacter
		{
			public long ID { get; set; }
			public string Name => name;
			public Transform Transform => transform;
			public GameObject GameObject => gameObject;
			public Collider Collider { get; set; }
			public FishNet.Connection.NetworkConnection Owner => null;
			public FishNet.Object.NetworkObject NetworkObject => null;
			public FishNet.Managing.Predicting.PredictionManager PredictionManager => null;
			public HashSet<FishNet.Connection.NetworkConnection> Observers { get; } = new HashSet<FishNet.Connection.NetworkConnection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; }
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(int)flags;
			public bool IsFlagged(CharacterFlags flags) => (Flags & (int)flags) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour { control = null; return false; }
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
		}
	}
}
