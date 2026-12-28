using System;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A door of a random dungeon. It stands at its hinge and never moves itself: the leaf under it does, so a player who
	/// arrives late finds the doorway where it is however far the leaf has swung.
	/// </summary>
	/// <remarks>
	/// What a player points at is the box on this object, which spans the closed door and is gone once it is open, so that
	/// nothing hangs in an open doorway between them and what they mean.
	/// </remarks>
	[DisallowMultipleComponent]
	public sealed class RandomDungeonDoor : MonoBehaviour, ITimedSwitchTarget, IClearanceSwitchTarget
	{
		[SerializeField] private SwitchTargetMover leaf;
		[SerializeField] private Collider reach;

		public SwitchTargetMover Leaf => leaf;

		private void OnEnable() => ShowReach();

		public bool IsActivated => leaf != null && leaf.IsActivated;
		public uint ChangeTick => leaf.ChangeTick;
		public float ChangeTravel => leaf.ChangeTravel;
		public uint SolidTick => leaf.SolidTick;

		public event Action<ITimedSwitchTarget> SolidDecided
		{
			add => leaf.SolidDecided += value;
			remove => leaf.SolidDecided -= value;
		}

		public bool IsObstructed(bool activated) => leaf.IsObstructed(activated);

		public void Activate(IPlayerCharacter activator)
		{
			leaf.Activate(activator);
			ShowReach();
		}

		public void Deactivate(IPlayerCharacter activator)
		{
			leaf.Deactivate(activator);
			ShowReach();
		}

		public void SnapTo(bool activated)
		{
			leaf.SnapTo(activated);
			ShowReach();
		}

		public void SetState(bool activated, uint changeTick, float changeTravel, uint solidTick)
		{
			leaf.SetState(activated, changeTick, changeTravel, solidTick);
			ShowReach();
		}

		private void ShowReach()
		{
			if (reach != null)
			{
				reach.enabled = !IsActivated;
			}
		}

		/// <summary>Server: opens the door and tells everybody who sees it.</summary>
		public void Open(IPlayerCharacter activator)
		{
			if (IsActivated)
			{
				return;
			}
			Activate(activator);
			Switch.BroadcastState(GetComponent<Interactable>(), this);
		}
	}
}
