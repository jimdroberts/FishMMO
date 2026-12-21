using FishMMO.Shared.Core;
using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Switch interactable that executes a function on another script when activated.
	/// Used for opening doors, unlocking chests, stopping or engaging traps, and similar mechanisms.
	/// The target object must implement <see cref="ISwitchTarget"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The target's state reaches clients through its sibling <see cref="SwitchState"/>: the values its spawn carried for a
	/// late arrival, and each change for an observer.
	/// </para>
	/// <para>
	/// A switch placed in a world scene (a door) parks with its object while no player is near
	/// (<see cref="IParkableSceneBehaviour"/>): it is the carrier of its target's state in the parked row, the same state
	/// its spawn gives a late arrival.
	/// </para>
	/// </remarks>
	[RequireComponent(typeof(SceneObjectNamer))]
	[RequireComponent(typeof(SwitchState))]
	public class Switch : Interactable, ISwitch, IParkableSceneBehaviour
	{
		/// <summary>
		/// The target GameObject containing an <see cref="ISwitchTarget"/> component.
		/// Resolved at runtime via GetComponent.
		/// </summary>
		[Tooltip("The target GameObject with an ISwitchTarget component (door, chest, trap, etc).")]
		[SerializeField] private GameObject target;

		/// <summary>
		/// When true, the switch toggles between activated and deactivated states.
		/// When false, the switch can only be activated once.
		/// </summary>
		[Tooltip("When true, the switch toggles between activated and deactivated states.")]
		public bool IsToggle = true;

		/// <summary>
		/// Achievement to increment when a player operates this switch.
		/// </summary>
		[TemplateOf("AchievementTemplate")]
		public CachedScriptableObject AchievementTemplate;

		/// <inheritdoc />
		bool ISwitch.IsToggle => IsToggle;

		/// <inheritdoc />
		CachedScriptableObject ISwitch.AchievementTemplate => AchievementTemplate;

		/// <summary>The resolved <see cref="ISwitchTarget"/>, or null before it is first asked for.</summary>
		private ISwitchTarget switchTarget;

		/// <summary>
		/// Cached reference to the resolved <see cref="ISwitchTarget"/> on the target GameObject.
		/// </summary>
		/// <remarks>
		/// Resolved on first use as well as in <see cref="OnAwake"/>: the sibling <see cref="SwitchState"/> may link, and drive
		/// the target, inside its own <c>Awake</c>, before this one has woken.
		/// </remarks>
		public ISwitchTarget SwitchTarget
		{
			get
			{
				if (switchTarget == null && target != null)
				{
					switchTarget = target.GetComponent<ISwitchTarget>();
				}
				return switchTarget;
			}
		}

		[Tooltip("What the switch is called above it (\"Door\" for a door, \"Lever\" for a lever).")]
		[SerializeField] private string title = "Switch";

		/// <summary>
		/// Display title shown above the switch.
		/// </summary>
		public override string Title { get { return string.IsNullOrWhiteSpace(title) ? "Switch" : title; } }

		/// <summary>
		/// Title color for the switch UI label.
		/// </summary>
		public override Color TitleColor { get { return TinyColor.ToUnityColor(TinyColor.silver); } }

		public override void OnAwake()
		{
			base.OnAwake();

			if (target != null)
			{
				switchTarget = target.GetComponent<ISwitchTarget>();
			}
		}

		public override void OnStartServer()
		{
			base.OnStartServer();

			if (SwitchTarget is ITimedSwitchTarget timed)
			{
				onTargetSolidDecided ??= OnTargetSolidDecided;
				timed.SolidDecided -= onTargetSolidDecided;
				timed.SolidDecided += onTargetSolidDecided;
			}
		}

		/// <summary>The handler as a delegate, built once: a switch parks and wakes with its scene, and each start and stop built new ones.</summary>
		private System.Action<ITimedSwitchTarget> onTargetSolidDecided;

		public override void OnStopServer()
		{
			base.OnStopServer();

			if (SwitchTarget is ITimedSwitchTarget timed && onTargetSolidDecided != null)
			{
				timed.SolidDecided -= onTargetSolidDecided;
			}
		}

		/// <inheritdoc />
		/// <remarks>
		/// Always: the switch itself holds nothing under way. A target that moves answers for its motion as a parkable
		/// behaviour of its own (<see cref="SwitchTargetMover"/>).
		/// </remarks>
		bool IParkableSceneBehaviour.CanPark => true;

		/// <inheritdoc />
		bool IParkableSceneBehaviour.TryCaptureParkedState(out ParkedSceneState state)
		{
			state = SwitchParkedState.Capture(SwitchTarget);
			return SwitchTarget != null;
		}

		/// <inheritdoc />
		/// <remarks>A switch woken while its object is already started on the server tells its observers the restored state.</remarks>
		bool IParkableSceneBehaviour.RestoreParkedState(in ParkedSceneState state)
		{
			bool isRestored = SwitchParkedState.Restore(SwitchTarget, state);
			if (isRestored)
			{
				BroadcastState(this, SwitchTarget);
			}
			return isRestored;
		}

		/// <summary>The server found the target's resting place clear and made it solid: every observer turns it solid on the same tick.</summary>
		private void OnTargetSolidDecided(ITimedSwitchTarget timed)
		{
			BroadcastState(this, timed);
		}

		/// <summary>
		/// Tells everyone who can see the switch the target's state (server only): world state, so it reaches every observer
		/// of the switch, not whoever threw it. Writes the switch's <see cref="SwitchState"/>; nothing before the switch's
		/// server start (its start writes the opening values).
		/// </summary>
		/// <remarks>
		/// The sibling on the switch's own GameObject, which <see cref="Switch"/> requires, so a generated door's switch
		/// (on Door N/Leaf/Panel) carries its state itself rather than through an object above it.
		/// </remarks>
		public static void BroadcastState(IInteractable interactable, ISwitchTarget switchTarget)
		{
			if (interactable == null || switchTarget == null || interactable.GameObject == null)
			{
				return;
			}
			SwitchState switchState = interactable.GameObject.GetComponent<SwitchState>();
			if (switchState == null)
			{
				Log.Warning("Switch", $"'{interactable.Name}' has no SwitchState beside it; its new state reached no client.");
				return;
			}
			switchState.Write();
		}

		public override bool CanInteract(IPlayerCharacter character)
		{
			if (SwitchTarget == null ||
				!base.CanInteract(character))
			{
				return false;
			}

			// Non-toggle switches can only be activated once
			if (!IsToggle && SwitchTarget.IsActivated)
			{
				return false;
			}

			return true;
		}

#if UNITY_EDITOR
		void OnDrawGizmos()
		{
			if (target == null)
			{
				return;
			}

			Gizmos.color = GizmoColor;
			Gizmos.DrawLine(transform.position, target.transform.position);
			Gizmos.DrawWireSphere(target.transform.position, 0.3f);
		}
#endif
	}
}