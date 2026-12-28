using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// On a door that stands in a dungeon's doorway: lets light and sight through while it is open, and until it has
	/// fallen shut. It finds its dungeon and its doorway by where it stands, so nothing has to be wired to it.
	/// </summary>
	/// <remarks>It asks a few times a second rather than being told: the door may be moved by any switch, and may be there before its dungeon is lit.</remarks>
	[DisallowMultipleComponent]
	public sealed class DungeonDoorLight : MonoBehaviour
	{
#if !UNITY_SERVER || UNITY_EDITOR
		private const float Every = 0.15f;
		/// <summary>Seconds a leaf takes to fall shut, and a little over: until then there is a gap to look through.</summary>
		private const float FallsShut = 3f;

		private ISwitchTarget door;
		private DungeonLamps lamps;
		private int number = -1;
		private bool open, told;
		private float next, openUntil;

		private void Awake() => door = GetComponentInParent<ISwitchTarget>(true) ?? GetComponentInChildren<ISwitchTarget>(true);

		private void Update()
		{
			if (Time.unscaledTime < next)
			{
				return;
			}
			next = Time.unscaledTime + Every;
			// Only the dungeon round the camera has light to let through.
			DungeonLamps shown = DungeonLighting.Shown;
			if (shown == null || !shown.Ready || door == null)
			{
				return;
			}
			if (shown != lamps)
			{
				lamps = shown;
				number = shown.DoorAt(transform.position);
				told = false;
			}
			if (door.IsActivated)
			{
				openUntil = Time.time + FallsShut;
			}
			bool now = Time.time < openUntil;
			// Said once even of a door that never moved: sight goes through one nobody has spoken of.
			if (number >= 0 && (now != open || !told))
			{
				told = true;
				open = now;
				lamps.SetDoor(number, now);
			}
		}
#endif
	}
}
