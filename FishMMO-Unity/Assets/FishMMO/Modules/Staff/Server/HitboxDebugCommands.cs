using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Transports;
using FishMMO.Shared;
using FishMMO.Shared.Core;

[assembly: FishMMO.Server.Implementation.World.SceneServer.OperatorCommandProvider(typeof(FishMMO.Server.Implementation.World.SceneServer.HitboxDebugCommands))]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/gm hitboxes</c>: draws the baked per-bone hitboxes over every humanoid in view on the caller's client, at the
	/// pose its body is showing; <c>/admin perbonehits</c>: turns hits decided by them on or off for this scene server.
	/// </summary>
	/// <remarks>
	/// The view is how the tracks are judged against the animated models before per-bone hits are trusted: the capsules
	/// should sit on the limbs through every gait, swing and roll. The switch is the configuration's
	/// (<see cref="HitboxQuery.PerBoneHitsKey"/>) for this process, until the next restart reads the configuration again.
	/// </remarks>
	public sealed class HitboxDebugCommands : OperatorCommandProvider
	{
		/// <summary>Characters drawing the hitboxes now, so a bare <c>/gm hitboxes</c> toggles.</summary>
		private static readonly HashSet<long> showing = new HashSet<long>();

		private static readonly string[] Help =
		{
			"hitboxes - toggles drawing the baked per-bone hitboxes over every humanoid near you",
			"hitboxes on | off - shows or hides them",
			"/admin perbonehits on | off - decides hits by them on this scene server (or by the whole body again)",
		};

		/// <inheritdoc />
		public override IEnumerable<OperatorCommand> GameMasterCommands(IOperatorCommandHost host)
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = "hitboxes", Aliases = new[] { "hitbox", "bones" }, Category = "Debug",
					Summary = "Draws the baked per-bone hitboxes over every humanoid near you. on/off, or toggles.",
					Arguments = "state:Choice=on,off,help?",
					Run = (character, arguments) => Hitboxes(host, character, arguments),
				},
			};
		}

		/// <inheritdoc />
		public override IEnumerable<OperatorCommand> AdministratorCommands(IOperatorCommandHost host)
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = "perbonehits", Aliases = new[] { "perbone" }, Category = "Combat",
					Summary = "Decides hits by baked per-bone hitboxes on this scene server, or by the whole body. on/off, or reports.",
					Arguments = "state:Choice=on,off?",
					Run = (character, arguments) => PerBoneHits(host, character, arguments),
				},
			};
		}

		private static void Hitboxes(IOperatorCommandHost host, IPlayerCharacter character, string arguments)
		{
			if (character == null || character.NetworkObject == null)
			{
				return;
			}
			string state = OperatorCommandParsing.SplitFirstWord(arguments, out _).ToLowerInvariant();
			if (state == "help")
			{
				host.ReplyLines(character, Help);
				return;
			}
			Connection owner = character.Owner;
			if (owner == null || !owner.IsUsable)
			{
				host.ReplyLines(character, new[] { "Hitboxes: you have no client to draw them on." });
				return;
			}
			bool show = state == "on" || (state != "off" && !showing.Contains(character.ID));
			if (show)
			{
				showing.Add(character.ID);
			}
			else
			{
				showing.Remove(character.ID);
			}
			owner.SendMessage(Channel.Reliable, new HitboxDebugBroadcast { Show = show, PerBoneHits = HitboxQuery.PerBoneHits });
			host.ReplyLines(character, new[]
			{
				show ? "Hitboxes on: green over the body each humanoid shows; yellow where an arms clip lays over it." : "Hitboxes off.",
				HitboxQuery.PerBoneHits ? "Hits on this server are decided by them." : "Hits on this server are decided by the whole body (/admin perbonehits on to change).",
			});
		}

		private static void PerBoneHits(IOperatorCommandHost host, IPlayerCharacter character, string arguments)
		{
			string state = OperatorCommandParsing.SplitFirstWord(arguments, out _).ToLowerInvariant();
			if (state == "on")
			{
				HitboxQuery.PerBoneHits = true;
			}
			else if (state == "off")
			{
				HitboxQuery.PerBoneHits = false;
			}
			host.ReplyLines(character, new[]
			{
				HitboxQuery.PerBoneHits
					? "Per-bone hits are on: a shot through a body that crosses no bone misses (characters without baked tracks are hit whole)."
					: "Per-bone hits are off: hits are decided by the whole body.",
				$"The configuration's {HitboxQuery.PerBoneHitsKey} key sets it again at the next restart.",
			});
		}
	}
}
