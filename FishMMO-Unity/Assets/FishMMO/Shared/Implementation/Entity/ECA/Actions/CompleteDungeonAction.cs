using System;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Completes the dungeon run the initiator stands in (<see cref="DungeonRunRegistry"/>): put it on what finishes the
	/// dungeon, as a rule the last boss's On Killed triggers. Does nothing outside a dungeon, or when the run is already
	/// completed. Server only.
	/// </summary>
	[Serializable]
	public class CompleteDungeonAction : BaseAction
	{
		/// <summary>Completes the run in the initiator's scene.</summary>
		/// <param name="initiator">Anyone in the dungeon: the boss that died, the player who pulled the lever.</param>
		/// <param name="eventData">The event being handled.</param>
		public override void Execute(ICharacter initiator, EventData eventData)
		{
			if (!EcaAuthority.IsServer(initiator, eventData))
			{
				return;
			}
			GameObject where = (initiator ?? eventData?.Initiator)?.GameObject;
			if (where != null)
			{
				DungeonRunRegistry.Complete(where.scene.handle);
			}
		}
	}
}
