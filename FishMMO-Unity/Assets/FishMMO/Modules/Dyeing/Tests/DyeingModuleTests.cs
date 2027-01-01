using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FishMMO.Client;
using FishMMO.Server.Implementation.World.SceneServer.Interactable;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>The Dyeing module: what a dye merchant dyes, and that the merchant, the system and the window are wired up.</summary>
	[TestFixture]
	public class DyeingModuleTests
	{
		private const string ModuleFolder = "Assets/FishMMO/Modules/Dyeing";
		private const string NpcPath = "Assets/Prefabs/Shared/Entity/NPCs/Interactables/Human/DyeMerchant/HumanDyeMerchant.prefab";

		private static bool HasEntry(string group, string assetPath, string address, string label)
		{
			string text = ProjectFiles.ReadAllText($"Assets/AddressableAssetsData/AssetGroups/{group}.asset").Replace("\r\n", "\n");
			string guid = AssetDatabase.AssetPathToGUID(ProjectFiles.Path(assetPath));
			return Regex.IsMatch(text, $@"- m_GUID: {guid}\n    m_Address: {address}\n(?:    .*\n)*?    - {label}\n");
		}

		private sealed class ProofPotionTemplate : ConsumableTemplate { }

		[Test]
		public void EquipmentTakesAnyColor_AndNothingElseIsDyed()
		{
			ArmorTemplate armor = ScriptableObject.CreateInstance<ArmorTemplate>();
			ProofPotionTemplate potion = ScriptableObject.CreateInstance<ProofPotionTemplate>();
			// An item finds its template by ID, in the cache.
			armor.name = "Dyeing_Armor";
			potion.name = "Dyeing_Potion";
			armor.AddToCache(armor.name);
			potion.AddToCache(potion.name);
			try
			{
				int red = ItemDye.Pack(new Color32(200, 20, 20, 255));
				int black = ItemDye.Pack(new Color32(0, 0, 0, 0));
				Item chest = new Item(7, 0, armor, 1);

				LogAssert.AreEqual(DyeItemFailure.None, DyeingSystem.Check(chest, red), "a color");
				LogAssert.AreEqual(DyeItemFailure.None, DyeingSystem.Check(chest, black), "black is a color");
				LogAssert.AreEqual(DyeItemFailure.SameDye, DyeingSystem.Check(chest, ItemDye.None), "nothing to wash out");
				LogAssert.AreEqual(DyeItemFailure.InvalidDye, DyeingSystem.Check(chest, 0x00123456), "a number that is no dye");
				LogAssert.IsTrue(chest.SetDye(red), "it takes the dye");
				LogAssert.AreEqual(DyeItemFailure.SameDye, DyeingSystem.Check(chest, red), "the color it has");
				LogAssert.AreEqual(DyeItemFailure.None, DyeingSystem.Check(chest, ItemDye.None), "its own colors back");
				LogAssert.AreEqual(DyeItemFailure.NotEquipment, DyeingSystem.Check(new Item(8, 0, potion, 1), red), "a potion");
				LogAssert.AreEqual(DyeItemFailure.NotEquipment, DyeingSystem.Check(null, red), "nothing");
			}
			finally
			{
				armor.RemoveFromCache();
				potion.RemoveFromCache();
				Object.DestroyImmediate(armor);
				Object.DestroyImmediate(potion);
			}
		}

		[Test]
		public void DyedGearIsDrawnInItsColor_AndResetPutsItsOwnMaterialsBack()
		{
			Shader shader = Shader.Find("FishMMO/Weather Lit");
			LogAssert.IsNotNull(shader, "the shader gear is drawn with");
			GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
			Material own = new Material(shader);
			try
			{
				Renderer renderer = piece.GetComponent<Renderer>();
				renderer.sharedMaterial = own;
				LogAssert.IsTrue(own.HasProperty("_FishDye"), "it takes a dye");

				DyedGear.Show(renderer, ItemDye.Pack(new Color32(255, 0, 0, 255)));
				Material red = renderer.sharedMaterial;
				LogAssert.IsTrue(red != own, "dyed, it wears a copy");
				LogAssert.AreEqual(1.0f, red.GetColor("_FishDye").r, "in the color");
				LogAssert.AreEqual(1.0f, red.GetColor("_FishDye").a, "at full strength");
				LogAssert.AreEqual(0.0f, own.GetColor("_FishDye").a, "and the material others share is as it was");

				DyedGear.Show(renderer, ItemDye.Pack(new Color32(0, 0, 255, 255)));
				LogAssert.AreEqual(1.0f, renderer.sharedMaterial.GetColor("_FishDye").b, "dyed again");

				DyedGear.Show(renderer, ItemDye.None);
				LogAssert.IsTrue(renderer.sharedMaterial == own, "its own material back");
			}
			finally
			{
				Object.DestroyImmediate(piece);
				Object.DestroyImmediate(own);
			}
		}

		[Test]
		public void TheMerchantOpensTheWindow_AndHasAPrice()
		{
			GameObject npc = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPath);
			LogAssert.IsNotNull(npc, "the dye merchant's prefab");
			DyeMerchant merchant = npc.GetComponent<DyeMerchant>();
			LogAssert.IsNotNull(merchant, "it is a dye merchant");
			LogAssert.IsTrue(merchant.DyePrice > 0, "a dye costs something");
			LogAssert.IsNotNull(npc.GetComponent<NPC>(), "and an NPC");
			LogAssert.IsTrue(HasEntry("Shared_Static_Permanent", NpcPath, "HumanDyeMerchant", "Shared_Static_Permanent"), "it ships with the client and the server");

			string trigger = ProjectFiles.ReadAllText(ModuleFolder + "/Templates/Interactions/Dye Merchant Interact.asset");
			LogAssert.IsTrue(trigger.Contains("{class: SendDyeMerchantBroadcastAction, ns: FishMMO.Shared, asm: FishMMO.Dyeing}"), "using it opens the window");
			string guid = AssetDatabase.AssetPathToGUID(ProjectFiles.Path(ModuleFolder + "/Templates/Interactions/Dye Merchant Interact.asset"));
			LogAssert.IsTrue(ProjectFiles.ReadAllText(NpcPath).Contains(guid), "and the prefab runs that trigger");
		}

		[Test]
		public void TheSceneServerAdoptsTheSystem_AndTheWorldGuiTheWindow()
		{
			LogAssert.IsNotNull(AssetDatabase.LoadAssetAtPath<DyeingSystem>(ModuleFolder + "/Server/DyeingSystem.asset"), "the system's asset");
			LogAssert.IsTrue(HasEntry("Server_Static_Permanent", ModuleFolder + "/Server/DyeingSystem.asset", "DyeingSystem", "SceneServer_Systems"), "it carries the SceneServer_Systems label");
			string currency = Regex.Match(ProjectFiles.ReadAllText(ModuleFolder + "/Server/DyeingSystem.asset"), @"currencyTemplate: \{fileID: 11400000, guid: ([0-9a-f]{32})").Groups[1].Value;
			LogAssert.IsNotNull(AssetDatabase.LoadAssetAtPath<CharacterAttributeTemplate>(AssetDatabase.GUIDToAssetPath(currency)), "a dye is paid in a character attribute (the currency)");

			GameObject panel = AssetDatabase.LoadAssetAtPath<GameObject>(ModuleFolder + "/Client/UIDyeMerchant.prefab");
			LogAssert.IsNotNull(panel, "the window's prefab");
			UITKDyeMerchant window = panel.GetComponent<UITKDyeMerchant>();
			LogAssert.IsNotNull(window, "it holds the window");
			LogAssert.AreNotEqual(0, window.CurrencyTemplateID, "it knows the currency");
			LogAssert.IsTrue(HasEntry("Client_Dynamic", ModuleFolder + "/Client/UIDyeMerchant.prefab", "UIDyeMerchant", "ClientWorldGUI_Panels"), "it is placed into the world GUI");
		}
	}
}
