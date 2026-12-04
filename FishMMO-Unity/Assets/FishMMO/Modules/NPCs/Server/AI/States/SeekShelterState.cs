using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Weather;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Walks to the nearest cover and waits there until the weather passes.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Entered by <see cref="AIController"/> when the archetype's <see cref="AIShelterSettings"/>
	/// says the weather at the NPC's own position is worth walking away from, and left again when it
	/// is not. The state does the walking; the archetype decides whether it ever happens.
	/// </para>
	/// <para>
	/// A shelter is a WeatherVolume of kind Shelter (the World Simulation module; read through <see cref="ShelterQuery"/>) —
	/// the same volumes that keep the rain off a player standing in them. So an NPC that has reached
	/// one is genuinely sheltered by the same measure the player's exposure uses, and is not merely
	/// standing somewhere a designer once labelled dry.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="SeekShelterStateLogic"/>, static functions over the brain's own data (states as data,
	/// see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host calls it directly by kind.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Seek Shelter State", menuName = "FishMMO/Character/NPC/AI/Seek Shelter State", order = 0)]
	public class SeekShelterState : BaseAIState
	{
		[Tooltip("How far into the volume to aim, 0 its edge and 1 its centre. Short of the centre so a crowd does not pile onto one point.")]
		[Range(0f, 1f)] public float DepthIntoShelter = 0.7f;

		[Tooltip("Metres of scatter around the chosen spot, so several NPCs sheltering together do not stack.")]
		[Min(0f)] public float Spread = 2f;

		/// <summary>Sets off toward the nearest cover. With none in reach, gives up at once.</summary>
		public override void Enter(AIController controller)
		{
			SeekShelterStateLogic.Enter(controller, this);
		}

		public override void Exit(AIController controller)
		{
			SeekShelterStateLogic.Exit(controller, this);
		}

		/// <summary>Keeps walking; once there, stands still and lets the controller decide when to leave.</summary>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			SeekShelterStateLogic.Update(controller, this, deltaTime);
		}

	}
}
