using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Main-thread allocations the scene server made per player, found by watching the allocator under a bot load: the
	/// resource state comparison boxed it. The replacement has to give the same answers as what it replaced.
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
	}
}
