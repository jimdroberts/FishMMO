using FishMMO.Auth.Core;
using FishMMO.Server.Implementation;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>/gm invis and /gm fly stay on from scene to scene, for as long as the character is a game master's.</summary>
	[TestFixture]
	public class StaffPresenceTests
	{
		private GameObject host;
		private PlayerCharacter character;

		[SetUp]
		public void SetUp()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			host = new GameObject("Staff Presence");
			host.SetActive(false);
			character = host.AddComponent<PlayerCharacter>();
		}

		[TearDown]
		public void TearDown()
		{
			Object.DestroyImmediate(host);
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		[Test]
		public void AGameMaster_StaysHiddenAndFlying()
		{
			character.AccessLevel = AccessLevel.GameMaster;
			character.EnableFlags(CharacterFlags.IsStaffHidden);
			StaffSystem.PresenceOf(character, out bool hidden, out bool flying);
			Assert.IsTrue(hidden);
			Assert.IsFalse(flying);
			character.EnableFlags(CharacterFlags.IsStaffFlying);
			StaffSystem.PresenceOf(character, out hidden, out flying);
			Assert.IsTrue(hidden && flying);
		}

		[Test]
		public void WhoeverIsNoGameMasterAnyMore_BringsNothingAlong()
		{
			character.AccessLevel = AccessLevel.Player;
			character.EnableFlags(CharacterFlags.IsStaffHidden);
			character.EnableFlags(CharacterFlags.IsStaffFlying);
			StaffSystem.PresenceOf(character, out bool hidden, out bool flying);
			Assert.IsFalse(hidden || flying);
			character.AccessLevel = AccessLevel.GameMaster;
			StaffSystem.PresenceOf(character, out hidden, out flying);
			Assert.IsFalse(hidden || flying, "and it is forgotten, not only passed over");
		}
	}
}
