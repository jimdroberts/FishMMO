using System.Linq;
using System.Text.RegularExpressions;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A character's gender: chosen on the creation screen, sent with the request, and told back with the character list, so the
	/// body a player picked is the one everybody sees.
	/// </summary>
	[TestFixture]
	public class CharacterGenderTests
	{
		[TestCase(CharacterGender.Male)]
		[TestCase(CharacterGender.Female)]
		public void ACreationRequest_CarriesTheGender(CharacterGender gender)
		{
			CharacterCreateBroadcast back = WireRoundTrip.RoundTrip(new CharacterCreateBroadcast
			{
				CharacterName = "Somebody",
				RaceTemplateID = -7,
				Gender = gender,
				ModelIndex = 1,
				SceneName = "Somewhere",
				SpawnerName = "Spawn",
			});
			Assert.That(back.Gender, Is.EqualTo(gender));
			Assert.That(back.ModelIndex, Is.EqualTo(1));
			Assert.That(back.SpawnerName, Is.EqualTo("Spawn"), "nothing after it moved");
		}

		[Test]
		public void TheCreationScreen_AsksForItBetweenTheRaceAndTheModel()
		{
			string screen = ProjectFiles.ReadAllText("Assets/FishMMO/Client/GUI/Login/CharacterCreate/UICharacterCreate.uxml");
			string[] fields = Regex.Matches(screen, @"DropdownField name=""([^""]+)""").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
			Assert.That(fields.Take(3), Is.EqualTo(new[] { "create-race", "create-gender", "create-model" }));
		}

		[Test]
		public void TheStoredNumbers_DoNotMove()
		{
			// Written to the database and into the race assets as numbers.
			Assert.That((byte)CharacterGender.Male, Is.EqualTo(1));
			Assert.That((byte)CharacterGender.Female, Is.EqualTo(2));
		}
	}
}
