using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Nucleus.Integrations.Unity.Systems;
using FishMMO.Client;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The Mercenaries module as the builder made it (issue #135): every kit hires a Mercenary with exactly the kit's
	/// abilities, every kit has a Mercenary for hire titled "Mercenary" that offers it, and the server system and the
	/// window are where the game loads them from.
	/// </summary>
	[TestFixture]
	public class MercenariesWiringTests
	{
		private const string SharedGroup = "Assets/AddressableAssetsData/AssetGroups/Shared_Static_Permanent.asset";
		private const string ServerGroup = "Assets/AddressableAssetsData/AssetGroups/Server_Static_Permanent.asset";
		private const string BrainCatalogue = "Assets/Prefabs/Server/SceneServer/AIBrainCatalogue.asset";
		private const string ClientGroup = "Assets/AddressableAssetsData/AssetGroups/Client_Dynamic.asset";

		private static string Read(string path) => ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), path)).Replace("\r\n", "\n");

		private static bool HasLabel(string group, string assetPath, string label)
		{
			string guid = AssetDatabase.AssetPathToGUID(ProjectFiles.Path(assetPath));
			return !string.IsNullOrEmpty(guid) && Regex.IsMatch(group, $@"- m_GUID: {guid}\n(?:    .*\n)*?    - {label}\n");
		}

		[Test]
		public void EveryKit_HiresAMercenary_WithExactlyItsAbilities()
		{
			string shared = Read(SharedGroup);
			foreach (MercenaryBuilder.KitSpec spec in MercenaryBuilder.Kits)
			{
				string kitPath = MercenaryBuilder.KitPath(spec);
				MercenaryKitTemplate kit = AssetDatabase.LoadAssetAtPath<MercenaryKitTemplate>(ProjectFiles.Path(kitPath));
				LogAssert.IsNotNull(kit, $"{kitPath} exists");
				LogAssert.AreEqual(spec.Abilities.Length, kit.Abilities.Count, $"{spec.Key}: its preset abilities");
				LogAssert.IsTrue(kit.HireCost > 0, $"{spec.Key}: hiring costs something");
				LogAssert.IsNotNull(kit.Prefab, $"{spec.Key}: the NPC hired");
				Mercenary mercenary = kit.Prefab.GetComponent<Mercenary>();
				LogAssert.IsNotNull(mercenary, $"{spec.Key}: the NPC hired is a Mercenary");
				LogAssert.AreEqual(kit.Abilities.Count, mercenary.Abilities.Count, $"{spec.Key}: the prefab knows the kit's abilities and no others");
				for (int i = 0; i < kit.Abilities.Count; ++i)
				{
					LogAssert.IsTrue(mercenary.Abilities.Contains(kit.Abilities[i]), $"{spec.Key}: knows {kit.Abilities[i].name}");
				}
				LogAssert.IsTrue(HasLabel(shared, kitPath, "Shared_Static_Permanent"), $"{spec.Key}: the kit loads on every peer");
				LogAssert.IsTrue(HasLabel(shared, MercenaryBuilder.MercenaryPath(spec), "Shared_Static_Permanent"), $"{spec.Key}: the hired NPC can be spawned");
			}
		}

		[Test]
		public void TheHiredNpc_CarriesItsNamerAheadOfItsNpc_SoItCanWearTheHiredName()
		{
			foreach (MercenaryBuilder.KitSpec spec in MercenaryBuilder.Kits)
			{
				GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(MercenaryBuilder.MercenaryPath(spec)));
				LogAssert.IsNotNull(prefab, $"{spec.Key}: hired prefab");
				Component[] components = prefab.GetComponents<Component>();
				int namer = System.Array.FindIndex(components, c => c is SceneObjectNamer);
				int npc = System.Array.FindIndex(components, c => c is NPC);
				LogAssert.IsTrue(namer >= 0 && npc >= 0 && namer < npc, $"{spec.Key}: the namer's payload is read before the NPC's");
			}
		}

		/// <summary>One seed makes one name: the sellsword in town and the one hired are named by the same rules, title and length included.</summary>
		[Test]
		public void EveryKit_IsCalledTheSame_ForHireAndHired()
		{
			foreach (MercenaryBuilder.KitSpec spec in MercenaryBuilder.Kits)
			{
				GameObject hired = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(MercenaryBuilder.MercenaryPath(spec)));
				GameObject offered = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(MercenaryBuilder.RecruiterPath(spec)));
				LogAssert.IsNotNull(offered, $"{spec.Key}: the one for hire");
				LogAssert.AreEqual(NamedBy(offered), NamedBy(hired), $"{spec.Key}: the same naming settings");
				IGeneratedNameBearer before = offered.GetComponent<IGeneratedNameBearer>(), after = hired.GetComponent<IGeneratedNameBearer>();
				LogAssert.IsNotNull(before, $"{spec.Key}: the one for hire has a say in its name");
				LogAssert.IsNotNull(after, $"{spec.Key}: and so has the one hired");
				LogAssert.AreEqual(before.NameProfession, after.NameProfession, $"{spec.Key}: the same work");
				const string Long = "Bartholomew Featherstonehaugh, Keeper of the Northern Gate";
				LogAssert.AreEqual(before.FitName(Long), after.FitName(Long), $"{spec.Key}: fitted alike");
				LogAssert.AreEqual(MercenaryRules.CleanName(Long), after.FitName(Long), $"{spec.Key}: and as the party list and the database keep it");
			}
		}

		private static string NamedBy(GameObject prefab) => JsonUtility.ToJson(prefab.GetComponent<SceneObjectNamer>().Settings);

		/// <summary>A mercenary left behind comes back to its owner's side, as a pet does: the same follow state, with its hard leash on.</summary>
		[Test]
		public void EveryKit_FollowsByThePetRules_AndTeleportsToItsOwnerWhenLeftBehind()
		{
			AIBrainCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AIBrainCatalogue>(ProjectFiles.Path(BrainCatalogue));
			LogAssert.IsNotNull(catalogue, "the brain catalogue exists");
			foreach (MercenaryBuilder.KitSpec spec in MercenaryBuilder.Kits)
			{
				MercenaryKitTemplate kit = AssetDatabase.LoadAssetAtPath<MercenaryKitTemplate>(ProjectFiles.Path(MercenaryBuilder.KitPath(spec)));
				AIArchetypeTemplate archetype = catalogue.FindByReference(kit.Prefab)?.Archetype;
				LogAssert.IsNotNull(archetype, $"{spec.Key}: the hired NPC has a brain");
				LogAssert.IsNotNull(archetype.IdleState, $"{spec.Key}: a state to follow in");
				LogAssert.AreEqual(archetype.IdleState, archetype.InitialState, $"{spec.Key}: it follows from the start");
				SerializedProperty leash = new SerializedObject(archetype.IdleState).FindProperty("TeleportDistance");
				LogAssert.IsNotNull(leash, $"{spec.Key}: it follows by the pet state");
				LogAssert.IsTrue(leash.floatValue > 0f, $"{spec.Key}: and is brought to its owner past a distance");
			}
		}

		/// <summary>
		/// The server keeps a mercenary in its owner's view at any distance and in any crowd, as it does a pet: the rule reads
		/// the companion's owner, so a mercenary has to answer with the one who hired it.
		/// </summary>
		[Test]
		public void EveryKit_IsItsOwnersCompanion_ToTheVisibilityRule()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			GameObject parent = new GameObject("inactive");
			parent.SetActive(false);
			try
			{
				foreach (MercenaryBuilder.KitSpec spec in MercenaryBuilder.Kits)
				{
					GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(MercenaryBuilder.MercenaryPath(spec)));
					Mercenary mercenary = Object.Instantiate(prefab, parent.transform).GetComponent<Mercenary>();
					NPC hirer = Object.Instantiate(prefab, parent.transform).GetComponent<NPC>();
					NetworkSystemObject body = mercenary.GetComponent<NetworkSystemObject>();
					CompanionVisibility visibility = new CompanionVisibility(mercenary);

					LogAssert.IsTrue(visibility.MayHaveOwner(body), $"{spec.Key}: asked about its owner before it has one");
					LogAssert.IsFalse(visibility.HasOwner(body), $"{spec.Key}: nobody's yet");
					mercenary.MercenaryOwner = hirer;
					LogAssert.IsTrue(visibility.HasOwner(body), $"{spec.Key}: its owner is found, so distance skips nobody for it");
					LogAssert.IsTrue(ReferenceEquals(hirer, mercenary.CompanionOwner), $"{spec.Key}: and is the one who hired it");
					mercenary.MercenaryOwner = null;
					LogAssert.IsFalse(visibility.HasOwner(body), $"{spec.Key}: back in the pool it is nobody's");
				}
			}
			finally
			{
				Object.DestroyImmediate(parent);
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
			}
		}

		[Test]
		public void EveryKit_HasAMercenaryForHire_TitledMercenary()
		{
			string shared = Read(SharedGroup);
			foreach (MercenaryBuilder.KitSpec spec in MercenaryBuilder.Kits)
			{
				string path = MercenaryBuilder.RecruiterPath(spec);
				GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(path));
				LogAssert.IsNotNull(prefab, $"{path} exists");
				MercenaryRecruiter recruiter = prefab.GetComponent<MercenaryRecruiter>();
				LogAssert.IsNotNull(recruiter, $"{spec.Key}: it is a Mercenary");
				LogAssert.AreEqual("Mercenary", recruiter.Title, "titled Mercenary under the name");
				LogAssert.IsNotNull(recruiter.Kit, $"{spec.Key}: it offers a kit");
				LogAssert.AreEqual(spec.DisplayName, recruiter.Kit.DisplayName, $"{spec.Key}: its own kit");
				LogAssert.AreEqual(1, recruiter.OnInteractTriggers.Count, "speaking to it runs the Mercenary Interact trigger");
				LogAssert.AreEqual(MercenaryBuilder.TriggerPath, AssetDatabase.GetAssetPath(recruiter.OnInteractTriggers[0]));
				LogAssert.IsTrue(HasLabel(shared, path, "Shared_Static_Permanent"), $"{spec.Key}: a cut scene can place it");
			}
			LogAssert.IsTrue(HasLabel(shared, MercenaryBuilder.TriggerPath, "Shared_Static_Permanent"), "the trigger loads on every peer");
		}

		[Test]
		public void TheSceneServer_LoadsTheMercenarySystem_WithACurrency()
		{
			MercenarySystem system = AssetDatabase.LoadAssetAtPath<MercenarySystem>(ProjectFiles.Path(MercenaryBuilder.SystemPath));
			LogAssert.IsNotNull(system, $"{MercenaryBuilder.SystemPath} is a MercenarySystem");
			SerializedProperty currency = new SerializedObject(system).FindProperty("currencyTemplate");
			LogAssert.IsNotNull(currency.objectReferenceValue, "hires are paid in the Currency attribute");
			LogAssert.IsTrue(HasLabel(Read(ServerGroup), MercenaryBuilder.SystemPath, "SceneServer_Systems"),
				"the asset carries the SceneServer_Systems label, or no scene server has mercenaries");
		}

		[Test]
		public void TheMercenaryWindow_IsAModulePanelOfTheWorldGui()
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(MercenaryBuilder.PanelPath));
			LogAssert.IsNotNull(prefab, $"{MercenaryBuilder.PanelPath} exists");
			LogAssert.AreEqual(UITKMercenary.ControlName, prefab.name, "the prefab's name is the panel's UIManager key");
			UITKMercenary window = prefab.GetComponent<UITKMercenary>();
			LogAssert.IsNotNull(window, "the prefab carries the window");
			LogAssert.IsNotNull(window.Document, "its Document is assigned");
			LogAssert.IsNotNull(window.Document.visualTreeAsset, "rendering the mercenary markup");
			LogAssert.IsFalse(window.StartOpen, "it starts hidden");
			LogAssert.IsTrue(HasLabel(Read(ClientGroup), MercenaryBuilder.PanelPath, ModulePanelHost.LabelFor("ClientWorldGUI")),
				"the prefab is addressable as a world GUI panel");
		}
	}
}
