using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Shared;

[assembly: FishMMO.Server.Implementation.LoginServer.CharacterCreationContributor(typeof(FishMMO.Server.Implementation.LoginServer.TutorialCreationContributor))]

namespace FishMMO.Server.Implementation.LoginServer
{
	/// <summary>
	/// A new character's share of the Tutorial module: its progress row, and the prologue's scene as the first place it
	/// enters unless the player ticked Skip Tutorial or the race has no prologue.
	/// </summary>
	public sealed class TutorialCreationContributor : CharacterCreationContributor
	{
		/// <summary>The respawn position a tutorial scene's baked details carry for its start.</summary>
		public const string StartName = "Tutorial Start";

		public override string Name => "tutorial";

		public override object Prepare(RaceTemplate race) => null;

		public override object Prepare(RaceTemplate race, in CharacterCreateBroadcast request)
		{
			TutorialTemplate tutorial = race != null ? TutorialTemplate.ForRace(race.ID) : null;
			if (tutorial == null)
			{
				return null;
			}
			return Plays(tutorial, in request) ? TutorialState.Playing : TutorialState.ChoiceOwed;
		}

		public override bool TryChooseFirstPlace(RaceTemplate race, in CharacterCreateBroadcast request, WorldSceneDetailsCache scenes, out CharacterFirstPlace place)
		{
			place = default;
			TutorialTemplate tutorial = race != null ? TutorialTemplate.ForRace(race.ID) : null;
			if (tutorial == null || !Plays(tutorial, in request) ||
				scenes?.Scenes == null || !scenes.Scenes.TryGetValue(tutorial.SceneName, out WorldSceneDetails details) ||
				details.RespawnPositions == null || !details.RespawnPositions.TryGetValue(StartName, out CharacterRespawnPositionDetails start))
			{
				// Not baked in: the character starts at its city, and the scene server hands it the choice there.
				return false;
			}
			place = new CharacterFirstPlace { SceneName = tutorial.SceneName, Position = start.Position, Rotation = start.Rotation };
			return true;
		}

		public override async Task<bool> PersistAsync(IDatabaseServiceRegistry services, long characterID, object prepared)
		{
			if (!(prepared is TutorialState state) || services == null || !services.TryGet<ICharacterTutorialService>(out var service))
			{
				return false;
			}
			DatabaseResult result = await service.SaveAsync(new CharacterTutorialData(characterID, (short)state, 0, 0, 0L));
			return result.IsSuccess;
		}

		private static bool Plays(TutorialTemplate tutorial, in CharacterCreateBroadcast request)
		{
			return tutorial.HasScene && !request.SkipTutorial;
		}
	}
}
