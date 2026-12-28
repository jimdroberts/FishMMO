namespace FishMMO.Shared.Dungeons
{
	/// <summary>The part of the builder that makes room for a boss larger than the doors.</summary>
	internal sealed partial class DungeonBuilder
	{
		/// <summary>How high and wide the boss's room is to be, in storeys and cells; 0 for a boss of the usual size. Less than was asked for once that has not fitted.</summary>
		private int bossStoreys, bossCells;

		private void BossSize()
		{
			if (settings.BossFits > 0f)
			{
				float scale = DungeonScale.Of(settings);
				bossStoreys = DungeonScale.BossStoreys(settings.BossFits, scale);
				bossCells = DungeonScale.BossCells(settings.BossFits, scale);
			}
		}

		/// <summary>Asks for a little less room for the boss; false when nothing was asked for any more.</summary>
		private bool SmallerBoss()
		{
			if (bossStoreys == 0 && bossCells == 0)
			{
				return false;
			}
			// A boss's room is two storeys high and about five cells wide without being asked.
			bossStoreys = bossStoreys > 2 ? bossStoreys - 1 : 0;
			bossCells = bossCells > 5 ? bossCells - 1 : 0;
			return true;
		}

		/// <summary>Says so when the boss's room did not become large enough.</summary>
		private void CheckBoss()
		{
			if (settings.BossFits <= 0f)
			{
				return;
			}
			float scale = DungeonScale.Of(settings);
			int storeys = DungeonScale.BossStoreys(settings.BossFits, scale), cells = DungeonScale.BossCells(settings.BossFits, scale);
			DungeonSpace room = plan.Spaces[plan.BossSpace];
			if (DungeonBodies.Across(plan, room, storeys) >= cells)
			{
				return;
			}
			// A kit that found no place matters less.
			Missing += 20;
			int tenths = (int)((double)settings.BossFits * 10.0 + 0.5);
			plan.Notes.Add($"There was no room for a boss {tenths / 10}.{tenths % 10} m tall: its room should be {storeys} storeys high and {cells} cells wide, and is {room.Height} high and {DungeonBodies.Across(plan, room, 1)} wide.");
		}
	}
}
