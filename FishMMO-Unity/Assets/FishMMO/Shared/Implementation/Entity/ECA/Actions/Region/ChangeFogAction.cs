using System;
using UnityEngine;
using FishMMO.Shared.Core;
using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// ECA action that changes fog settings when a character enters/exits a region.
	/// Client-only: suppressed on server and during prediction reconciliation.
	/// </summary>
	/// <remarks>
	/// What is shown goes through the local player's <see cref="RegionFogStack"/>: leaving one of two overlapping fog
	/// regions shows the other's fog rather than clearing it, and a region that goes away while the player is in it is
	/// taken out of the stack.
	/// </remarks>
	[Serializable]
	public class ChangeFogAction : BaseAction
	{
		/// <summary>
		/// Raised on the client when fog settings should change. Subscribe in a MonoBehaviour to apply.
		/// </summary>
		public static event Action<FogSettings> OnChangeFog;

		/// <summary>
		/// The fog settings to apply.
		/// </summary>
		[Tooltip("The fog settings to apply when this action executes.")]
		public FogSettings FogSettings;

		/// <summary>The local player's fog regions (only the owner's actions get this far).</summary>
		internal static readonly RegionFogStack Stack = new RegionFogStack();

		static ChangeFogAction()
		{
#if !UNITY_SERVER
			Region.Gone += OnRegionGone;
#endif
		}

		/// <summary>A region went away: if its fog was the one shown, show the one below it, or no region fog.</summary>
		internal static void OnRegionGone(Region region)
		{
			FogSettings shown = Stack.Forget(region);
			if (shown != null)
			{
				OnChangeFog?.Invoke(shown);
			}
		}

		/// <inheritdoc />
		public override void Execute(ICharacter initiator, EventData eventData)
		{
#if !UNITY_SERVER
			if (FogSettings == null)
			{
				return;
			}

			// When initiator is present, restrict to the owning client only.
			if (initiator != null && !initiator.NetworkSystem.IsController(ControllerType.Client))
			{
				return;
			}

			RegionEventData regionData = null;
			if (eventData != null && eventData.TryGet(out regionData) && regionData.IsReconciling)
			{
				return;
			}

			FogSettings shown = regionData != null
				? Stack.Apply(initiator, regionData.Region, regionData.Phase, FogSettings)
				: FogSettings;
			if (shown != null)
			{
				OnChangeFog?.Invoke(shown);
			}
#endif
		}
	}
}