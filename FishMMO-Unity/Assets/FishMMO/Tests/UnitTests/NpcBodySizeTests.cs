using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// An NPC stands as tall as its race, whatever size its prefab was authored at: the capsule it is hit and finds its way
	/// by, its hitboxes, and the model that is drawn, all one height.
	/// </summary>
	[TestFixture]
	public class NpcBodySizeTests
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

		private static IEnumerable<string> Prefabs() => AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Shared/Entity" })
			.Select(AssetDatabase.GUIDToAssetPath).Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).TryGetComponent(out NPC _));

		private static void Size(NPC npc, RaceTemplate race)
		{
			typeof(NPC).GetField("raceTemplateID", Hidden).SetValue(npc, race != null ? race.ID : 0);
			typeof(NPC).GetField("cachedRaceTemplate", Hidden).SetValue(npc, race);
			typeof(NPC).GetMethod("SizeBody", Hidden).Invoke(npc, null);
		}

		private static RaceTemplate Race(string name) => AssetDatabase.FindAssets($"{name} t:RaceTemplate")
			.Select(guid => AssetDatabase.LoadAssetAtPath<RaceTemplate>(AssetDatabase.GUIDToAssetPath(guid))).First(race => race.name == name);

		[Test]
		public void EveryHumanoidStandsAsTallAsItsRace()
		{
			RaceTemplate[] races = { Race("Human"), Race("Halfling"), Race("Frost Giant"), Race("Human") };
			int sized = 0;
			foreach (string path in Prefabs())
			{
				GameObject host = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
				try
				{
					var npc = host.GetComponent<NPC>();
					var history = host.GetComponent<CharacterPositionHistory>();
					var capsule = host.GetComponent<CapsuleCollider>();
					if (history == null || capsule == null || history.HitboxModelKey != HitboxTrackLibrary.MaleBody || npc.Wildlife != null)
					{
						continue;
					}
					sized++;
					npc.Collider = capsule;
					float first = 0f;
					foreach (RaceTemplate race in races)
					{
						Size(npc, race);
						Assert.That(capsule.height, Is.EqualTo(race.BodyHeight).Within(1e-4f), path);
						Assert.That(capsule.center.y, Is.EqualTo(race.BodyHeight * 0.5f).Within(1e-4f), path + ": its feet stay on the ground");
						Assert.That(capsule.radius * 2f, Is.LessThanOrEqualTo(capsule.height + 1e-4f), path);
						Assert.That(CharacterBody.CapsuleHeight * history.HitboxModelScale * npc.BodyScale, Is.EqualTo(race.BodyHeight).Within(1e-3f), path + ": hit where it is drawn");
						Transform holder = npc.MeshRoot != null ? npc.MeshRoot : host.transform;
						CharacterModel model = CharacterAnimationController.FindLiveModel(holder);
						if (model != null)
						{
							model.Stand(npc.BodyScale);
							Assert.That(CharacterBody.CapsuleHeight * model.transform.lossyScale.y / holder.lossyScale.y, Is.EqualTo(race.BodyHeight).Within(1e-2f), path + ": drawn as tall, whatever size its prefab is blown up to as a whole");
						}
						first = first == 0f ? capsule.radius : first;
					}
					Assert.That(capsule.radius, Is.EqualTo(first).Within(1e-5f), path + ": used again as the first race, it is the same size again");
				}
				finally
				{
					Object.DestroyImmediate(host);
				}
			}
			Assert.That(sized, Is.GreaterThan(20), "the prefabs were found");
		}

		private static NPC Spawned(string path, int seed, List<GameObject> made)
		{
			GameObject host = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
			made.Add(host);
			var npc = host.GetComponent<NPC>();
			npc.Collider = host.GetComponent<CapsuleCollider>();
			typeof(NPC).GetField("npcSeed", Hidden).SetValue(npc, seed);
			Size(npc, Race("Orc"));
			return npc;
		}

		[Test]
		public void ItsLooksComeFromItsSeed_TheSameForEverybody()
		{
			const string guard = "Assets/Prefabs/Shared/Entity/NPCs/Generated/Orc/an orc guard.prefab";
			var made = new List<GameObject>();
			try
			{
				RaceTemplate race = Race("Orc");
				var seen = new HashSet<CharacterFeatures>();
				foreach (int seed in new[] { 1, 2, 77, -5, int.MaxValue, int.MinValue })
				{
					// The server's, and a client's that sees it later.
					NPC one = Spawned(guard, seed, made), other = Spawned(guard, seed, made);
					Assert.That(one.Features, Is.EqualTo(other.Features));
					Assert.That(one.Features.IsValid, Is.True);
					Assert.That(((CapsuleCollider)one.Collider).height, Is.EqualTo(((CapsuleCollider)other.Collider).height));
					Assert.That(((CapsuleCollider)one.Collider).height, Is.EqualTo(race.Stature(one.Features[CharacterFeature.Height]) * CharacterBody.CapsuleHeight).Within(1e-4f), "as tall as it is drawn");
					Assert.That(((CapsuleCollider)one.Collider).height, Is.InRange(race.BodyHeight * race.HeightRange.x - 1e-3f, race.BodyHeight * race.HeightRange.y + 1e-3f), "within its race");
					seen.Add(one.Features);
				}
				Assert.That(seen.Count, Is.EqualTo(6), "no two alike");
			}
			finally
			{
				made.ForEach(Object.DestroyImmediate);
			}
		}
	}
}
