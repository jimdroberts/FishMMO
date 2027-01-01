using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Shared.Dungeons;

[assembly: FishMMO.Server.Implementation.World.SceneServer.OperatorCommandProvider(typeof(FishMMO.Server.Implementation.World.SceneServer.Dungeons.DungeonOperatorCommands))]

namespace FishMMO.Server.Implementation.World.SceneServer.Dungeons
{
	/// <summary>
	/// <c>/gm dungeon</c>: which random dungeon the caller stands in, and its seed. Typed into the Dungeons page of the dashboard, the
	/// seed shows the same dungeon there, where it can be made a scene of its own.
	/// </summary>
	public sealed class DungeonOperatorCommands : OperatorCommandProvider
	{
		/// <inheritdoc />
		public override IEnumerable<OperatorCommand> GameMasterCommands(IOperatorCommandHost host)
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = "dungeon", Category = "World",
					Summary = "Says which random dungeon you are in, and its seed.",
					Run = (character, arguments) =>
					{
						if (character != null && character.GameObject != null)
						{
							host.ReplyLines(character, Words(RandomDungeonHost.In(character.GameObject.scene)));
						}
					},
				},
			};
		}

		/// <summary>What is said of a dungeon; null for a scene that has none.</summary>
		public static List<string> Words(RandomDungeonHost host)
		{
			if (host == null || host.Design == null || host.Dungeon == null)
			{
				return new List<string> { "You are not in a random dungeon." };
			}
			RandomDungeon dungeon = host.Dungeon;
			string name = string.IsNullOrWhiteSpace(host.Design.DisplayName) ? host.Design.SceneName : host.Design.DisplayName;
			string variant = dungeon.Variant >= 0 && dungeon.Variant < host.Design.Variants.Count ? host.Design.Variants[dungeon.Variant].Name : null;
			return new List<string>
			{
				$"{name}{(string.IsNullOrEmpty(variant) || variant == name ? string.Empty : $" ({variant})")}, seed {dungeon.Seed}.",
				"To keep it, type the seed under Random on the Dungeons page of the dashboard and press \"Make this a scene\".",
			};
		}
	}
}
