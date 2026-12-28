using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What a seal or a lever of a random dungeon throws. It stands far from its door, and only the server knows which one it
	/// opens: a client sees the seal used, and hears of the door from the door itself.
	/// </summary>
	[DisallowMultipleComponent]
	public sealed class RandomDungeonLock : MonoBehaviour, ISwitchTarget
	{
		[Tooltip("What is seen of it.")]
		[SerializeField] private Transform look;
		[Tooltip("Used, it is gone: a seal. Else it only turns: a lever.")]
		[SerializeField] private bool spent;
		[Tooltip("How it is turned once it has been used, degrees.")]
		[SerializeField] private Vector3 usedTurn;

		/// <summary>Server only.</summary>
		public RandomDungeonDoor Door { get; set; }

		public bool IsActivated { get; private set; }

		private void OnEnable() => Show();

		// Forgotten as it is put away, not as it is taken out again: its state may be read before it is enabled.
		private void OnDisable()
		{
			Door = null;
			IsActivated = false;
		}

		public void Activate(IPlayerCharacter activator)
		{
			SnapTo(true);
			if (Door != null)
			{
				Door.Open(activator);
			}
		}

		// What opens a dungeon's door never shuts it.
		public void Deactivate(IPlayerCharacter activator)
		{
		}

		public void SnapTo(bool activated)
		{
			IsActivated = activated;
			Show();
		}

		private void Show()
		{
			if (look == null)
			{
				return;
			}
			look.localScale = spent && IsActivated ? Vector3.zero : Vector3.one;
			look.localRotation = IsActivated ? Quaternion.Euler(usedTurn) : Quaternion.identity;
		}
	}
}
