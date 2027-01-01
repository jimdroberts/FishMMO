using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>An item's dye goes where the item goes, and an appearance item changes how its wearer looks and nothing else.</summary>
	[TestFixture]
	public class ItemDyeAndAppearanceTests
	{
		private static readonly int Red = ItemDye.Pack(new Color32(200, 30, 10, 255));
		private static readonly int Blue = ItemDye.Pack(new Color32(10, 30, 200, 255));

		private sealed class ProofEquippableTemplate : EquippableItemTemplate { }

		private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
		private GameObject host;
		private ProofEquippableTemplate helmet;

		[SetUp]
		public void SetUp()
		{
			host = new GameObject("DyeAndAppearanceProbe");
			helmet = ScriptableObject.CreateInstance<ProofEquippableTemplate>();
			helmet.name = "DyeAndAppearance_Helmet";
			helmet.Slot = ItemSlot.Head;
			helmet.MaxStackSize = 1;
			helmet.AddToCache(helmet.name);
			made.Add(helmet);
		}

		[TearDown]
		public void TearDown()
		{
			helmet.RemoveFromCache();
			UnityEngine.Object.DestroyImmediate(host);
			foreach (UnityEngine.Object asset in made)
			{
				UnityEngine.Object.DestroyImmediate(asset);
			}
			made.Clear();
		}

		[Test]
		public void AColorPacksAndUnpacks_AndZeroIsNoDye()
		{
			foreach (Color32 color in new[] { new Color32(0, 0, 0, 255), new Color32(255, 255, 255, 255), new Color32(1, 128, 254, 255), new Color32(200, 0, 7, 0) })
			{
				int dye = ItemDye.Pack(color);
				LogAssert.IsTrue(ItemDye.IsValid(dye) && dye != ItemDye.None, $"{color} is a dye");
				LogAssert.IsTrue(ItemDye.TryGetColor(dye, out Color32 back), "that has a color");
				LogAssert.AreEqual((color.r, color.g, color.b), (back.r, back.g, back.b), "the same one");
			}
			LogAssert.IsFalse(ItemDye.TryGetColor(ItemDye.None, out _), "zero is no color");
			LogAssert.IsFalse(ItemDye.IsValid(0x00FFFFFF), "a color without its top byte was not made here");
		}

		[Test]
		public void AnObserverSeesTheDye_AndANewOneOnTheSameItem()
		{
			EquipmentController equipment = host.AddComponent<EquipmentController>();
			equipment.OnAwake();
			equipment.InitializeOnce(new StubCharacter());
			int dyed = 0;
			equipment.OnItemDyed += (item, slot) => ++dyed;

			equipment.ApplyObservedSlot((int)ItemSlot.Head, helmet.ID, 0, Red);
			LogAssert.IsTrue(equipment.TryGetItem((int)ItemSlot.Head, out Item worn), "it is worn");
			LogAssert.AreEqual(Red, worn.Dye, "in its color");
			equipment.ApplyObservedSlot((int)ItemSlot.Head, helmet.ID, 0, Blue);
			LogAssert.IsTrue(equipment.TryGetItem((int)ItemSlot.Head, out Item after) && ReferenceEquals(worn, after), "a new dye is not another item");
			LogAssert.AreEqual(Blue, after.Dye, "it has the new color");
			LogAssert.AreEqual(1, dyed, "and is redrawn for it once");
			equipment.ApplyObservedSlot((int)ItemSlot.Head, helmet.ID, 0, ItemDye.None);
			LogAssert.AreEqual(ItemDye.None, after.Dye, "its own colors come back");
		}

		[Test]
		public void AnAppearanceSlotFollowsTheSlotRules()
		{
			Item item = new Item(5, 0, helmet, 1);
			foreach (ItemSlot slot in Enum.GetValues(typeof(ItemSlot)))
			{
				LogAssert.AreEqual(slot == ItemSlot.Head, AppearanceController.FitsSlot(item, (int)slot), $"a helmet in the {slot} slot");
			}
			LogAssert.IsFalse(AppearanceController.FitsSlot(item, -1) || AppearanceController.FitsSlot(item, AppearanceController.SlotCount), "or in no slot");
			LogAssert.IsFalse(AppearanceController.FitsSlot(null, (int)ItemSlot.Head), "nothing fits nowhere");
		}

		[Test]
		public void AnAppearanceItemIsNeverEquipped()
		{
			AppearanceController appearance = MakeAppearance();
			Item item = new Item(5, 0, helmet, 1);
			LogAssert.IsTrue(appearance.SetItemSlot(item, (int)ItemSlot.Head), "it is put in its slot");
			LogAssert.IsNull(item.Equippable.Character, "and equipped on nobody, so it gives nobody its attributes");
		}

		[Test]
		public void AnObserverSeesAppearanceItemsComeChangeAndGo()
		{
			AppearanceController appearance = MakeAppearance();
			int slot = (int)ItemSlot.Head;
			int updates = 0;
			appearance.OnSlotUpdated += (container, item, index) => ++updates;

			var data = new EquipmentObservedSlotData() { TemplateID = helmet.ID, Dye = Red };
			appearance.ShowObserved(slot, data);
			LogAssert.IsTrue(appearance.TryGetItem(slot, out Item seen) && seen.Dye == Red, "it comes, in its color");
			appearance.ShowObserved(slot, data);
			LogAssert.AreEqual(1, updates, "the same again changes nothing");
			data.Dye = Blue;
			appearance.ShowObserved(slot, data);
			LogAssert.IsTrue(appearance.TryGetItem(slot, out Item again) && ReferenceEquals(seen, again) && again.Dye == Blue, "dyed, it is the same item in another color");
			LogAssert.AreEqual(2, updates, "and is redrawn");
			appearance.ShowObserved(slot, default);
			LogAssert.IsTrue(appearance.IsSlotEmpty(slot), "and it goes");
		}

		private AppearanceController MakeAppearance()
		{
			AppearanceController appearance = host.AddComponent<AppearanceController>();
			appearance.OnAwake();
			appearance.InitializeOnce(new StubCharacter());
			return appearance;
		}
	}
}
