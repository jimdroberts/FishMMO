using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Tutorials;
using NUnit.Framework;
using UnityEditor;

namespace FishMMO.UnitTests
{
	/// <summary>The tutorials as they ship: playable from first step to last, for every playable race, with the starting gear agreed on.</summary>
	[TestFixture]
	public class TutorialContentTests
	{
		private const string Module = "Assets/FishMMO/Modules/Tutorial";
		private const string Items = "Assets/FishMMO/Modules/Items/Templates/";
		private const string Groups = "Assets/AddressableAssetsData/AssetGroups/";

		private static IEnumerable<T> All<T>(string folder = "Assets/FishMMO") where T : UnityEngine.Object =>
			AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder })
				.Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
				.Where(asset => asset != null);

		private static T Item<T>(string name) where T : BaseItemTemplate
		{
			T item = AssetDatabase.LoadAssetAtPath<T>(Items + name + ".asset");
			Assert.IsNotNull(item, name + " is missing.");
			return item;
		}

		private static List<TutorialTemplate> Tutorials()
		{
			List<TutorialTemplate> all = All<TutorialTemplate>(Module).ToList();
			CollectionAssert.IsNotEmpty(all, "No tutorial has been built (Dashboard, Build Tutorial Content).");
			return all;
		}

		[Test]
		public void EveryTutorial_CanBePlayedThrough()
		{
			TutorialSystem system = AssetDatabase.LoadAssetAtPath<TutorialSystem>(TutorialContent.SystemPath);
			Assert.IsNotNull(system, "The tutorial system is missing.");
			List<string> problems = Tutorials().SelectMany(tutorial => TutorialCheck.Problems(tutorial, system)).ToList();
			Assert.IsEmpty(problems, string.Join("\n", problems));
		}

		[Test]
		public void EveryPlayableRace_HasItsStartingChoice()
		{
			List<TutorialTemplate> tutorials = Tutorials();
			foreach (RaceTemplate race in All<RaceTemplate>().Where(race => race.Playable))
			{
				Assert.AreEqual(1, tutorials.Count(tutorial => tutorial.Race == race), $"{race.name} needs one tutorial asset, with or without a scene.");
			}
		}

		/// <summary>Every race learns the same things in the same order, and hears its own story while it does.</summary>
		[Test]
		public void EveryPrologue_TeachesTheSame_InItsOwnWords()
		{
			List<TutorialTemplate> prologues = Tutorials().Where(tutorial => tutorial.HasScene).ToList();
			Assert.AreEqual(All<RaceTemplate>().Count(race => race.Playable), prologues.Count, "A playable race has no prologue.");
			TutorialTemplate first = prologues[0];
			foreach (TutorialTemplate other in prologues.Skip(1))
			{
				CollectionAssert.AreEqual(first.Steps.Select(step => (step.Id, step.Goal, step.Marker, step.Checkpoint)),
					other.Steps.Select(step => (step.Id, step.Goal, step.Marker, step.Checkpoint)), other.name);
				CollectionAssert.IsEmpty(first.OpeningLines.Intersect(other.OpeningLines), other.name);
				CollectionAssert.IsEmpty(first.LeavingLines.Intersect(other.LeavingLines), other.name);
				Assert.IsEmpty(first.Steps.SelectMany(step => step.Brings).Intersect(other.Steps.SelectMany(step => step.Brings)), $"{other.name} shares its enemies.");
				foreach (string id in new[] { "chapel", "sword", "practice", "fold", "enemy1", "camp", "sell", "craft", "ferry" })
				{
					Assert.AreNotEqual(first.Steps[first.IndexOf(id)].Text, other.Steps[other.IndexOf(id)].Text, $"{other.name}, {id}");
				}
			}
			foreach (TutorialTemplate prologue in prologues)
			{
				Assert.AreEqual(3, prologue.Chasers.Count(chaser => chaser.Race != null || chaser.Animal != null), $"{prologue.name}: who chases.");
			}
		}

		[Test]
		public void ABlightedBoar_AttacksOnSight_AndIsNeverPlacedInTheWild()
		{
			TutorialSystem system = AssetDatabase.LoadAssetAtPath<TutorialSystem>(TutorialContent.SystemPath);
			List<NPC> boars = system.Encounters.Select(enemy => enemy.Entry.NetworkObject.GetComponent<NPC>()).Where(npc => npc.Wildlife != null).Distinct().ToList();
			Assert.AreEqual(1, boars.Count);
			var species = (WildlifeTemplate)boars[0].Wildlife;
			Assert.AreEqual(WildlifeRole.Predator, species.Role);
			Assert.IsTrue(boars[0].IsAggressive, "Its nameplate and the abilities thrown at it take it for an enemy.");
			Assert.AreEqual(0f, species.GroupsPerKm2);
			Assert.IsNotNull(species.Model.editorAsset.GetComponent<WildlifeModel>()?.Idle, "It is drawn as an animated boar.");
		}

		[Test]
		public void EveryElement_HasAStartingAbility()
		{
			var elements = All<DamageAttributeTemplate>().Where(type => type.name != "Drowning Damage").ToList();
			Assert.AreEqual(6, elements.Count, "A damage type was added or removed: the starting abilities follow.");
			foreach (TutorialTemplate tutorial in Tutorials())
			{
				var dealt = new HashSet<DamageAttributeTemplate>(tutorial.StartingAbilities
					.SelectMany(option => option.Ability.OnHitEvents)
					.Where(hit => hit != null)
					.SelectMany(hit => hit.OnConditionsMetActions)
					.OfType<ApplyDamageAction>()
					.Select(damage => damage.DamageAttributeTemplate));
				foreach (DamageAttributeTemplate element in elements)
				{
					Assert.IsTrue(dealt.Contains(element), $"{tutorial.name} offers no ability of {element.name}.");
				}
			}
		}

		[Test]
		public void ANewCharacter_WearsClothes_AndCarriesNoWeapon()
		{
			// And the torch in its own slot, which every character has.
			ItemSlot[] clothes = { ItemSlot.Chest, ItemSlot.Legs, ItemSlot.Feet, ItemSlot.LightSource };
			foreach (RaceTemplate race in All<RaceTemplate>().Where(race => race.Playable))
			{
				CollectionAssert.AreEquivalent(clothes, race.StartingEquipment.Where(piece => piece != null).Select(piece => piece.Slot),
					$"{race.name} starts with chest, legs, feet and a torch.");
			}
		}

		[Test]
		public void OnlyChestLegsAndShield_GiveArmor_OnePointEach()
		{
			var armored = new[] { "Chest/Ripped Cloth Tunic", "Chest/Ripped Cloth Robe", "Legs/Ripped Cloth Pants", "Secondary/Worn Shield" };
			var plain = new[] { "Feet/Ripped Cloth Shoes", "Hands/Ripped Cloth Gloves", "Head/Ripped Cloth Hood", "Shoulders/Ripped Cloth Mantle", "Shoulders/Ripped Cloth Cloak", "Shoulders/Ripped Cloth Cape" };
			foreach (string name in armored)
			{
				ItemAttributeTemplate bonus = Item<ArmorTemplate>(name).ArmorBonus;
				Assert.IsNotNull(bonus, name + " gives no armor.");
				Assert.AreEqual(1, bonus.MinValue, name);
				Assert.AreEqual(1, bonus.MaxValue, name);
			}
			foreach (string name in plain)
			{
				ArmorTemplate piece = Item<ArmorTemplate>(name);
				Assert.IsNull(piece.ArmorBonus, name + " is only for looks.");
				CollectionAssert.IsEmpty(piece.Attributes, name);
				Assert.AreEqual(0, piece.MaxItemAttributes, name);
			}
		}

		[Test]
		public void TheRustySword_GivesOnePointOfPhysicalDamage()
		{
			WeaponTemplate sword = Item<WeaponTemplate>("Primary/Swords/Rusty Sword");
			Assert.AreEqual(1, sword.AttackPower.MinValue);
			Assert.AreEqual(1, sword.AttackPower.MaxValue);
			Assert.AreEqual("Physical Damage", sword.AttackPower.CharacterAttribute.name);
			foreach (TutorialTemplate tutorial in Tutorials())
			{
				Assert.AreSame(sword, tutorial.Weapon, tutorial.name);
			}
		}

		[Test]
		public void TheWindows_HaveEveryElementTheirCodeAsksFor()
		{
			foreach (string window in new[] { "UITutorial", "UITutorialWindow" })
			{
				string uxml = ProjectFiles.ReadAllText($"{Module}/Client/{window}.uxml");
				string code = string.Concat(Directory.GetFiles($"{Module}/Client", window == "UITutorial" ? "UITKTutorial*.cs" : "UITKTutorialWindow.cs")
					.Where(file => window != "UITutorial" || !file.EndsWith("UITKTutorialWindow.cs")).Select(File.ReadAllText));
				MatchCollection asked = Regex.Matches(code, "root\\.Q(?:<\\w+>)?\\(\"([^\"]+)\"\\)");
				Assert.Greater(asked.Count, 5, window);
				foreach (Match name in asked)
				{
					StringAssert.Contains($"name=\"{name.Groups[1].Value}\"", uxml, $"{window}.uxml has no {name.Groups[1].Value}.");
				}
			}
		}

		[TestCase(TutorialContent.SystemPath, "Server_Static_Permanent", "SceneServer_Systems")]
		[TestCase(Module + "/Templates/Harrow's End.asset", "Shared_Static_Permanent", "Shared_Static_Permanent")]
		[TestCase(Module + "/Templates/The Lantern Boughs.asset", "Shared_Static_Permanent", "Shared_Static_Permanent")]
		[TestCase(Module + "/Templates/The Black Quarry.asset", "Shared_Static_Permanent", "Shared_Static_Permanent")]
		[TestCase(Module + "/Client/UITutorial.prefab", "Client_Dynamic", "ClientWorldGUI_Panels")]
		[TestCase(Module + "/Client/UITutorialWindow.prefab", "Client_Dynamic", "ClientWorldGUI_Panels")]
		public void ItsAssets_AreLoadedByThoseWhoNeedThem(string path, string group, string label)
		{
			string guid = AssetDatabase.AssetPathToGUID(path);
			Assert.IsFalse(string.IsNullOrEmpty(guid), path + " is missing.");
			string groupText = ProjectFiles.ReadAllText(Groups + group + ".asset").Replace("\r\n", "\n");
			Assert.IsTrue(Regex.IsMatch(groupText, $@"- m_GUID: {guid}\n(?:    .*\n)*?    - {label}\n"), $"{path} is not in {group} with the label {label}.");
		}
	}
}
