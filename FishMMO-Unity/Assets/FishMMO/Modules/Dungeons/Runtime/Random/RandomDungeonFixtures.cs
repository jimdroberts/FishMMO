using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The things of a random dungeon that are not stone: its moving doors, what opens them, and what hurts. Doors, seals and
	/// levers are networked prefabs, the same for every kit; each client hangs its own kit's
	/// pieces under them. Made by the editor.
	/// </summary>
	public sealed class RandomDungeonFixtures : ScriptableObject
	{
		[Tooltip("A door for each lock, by the lock's number.")]
		public GameObject[] LockedDoors = new GameObject[0];
		[Tooltip("What opens each lock, by the lock's number.")]
		public GameObject[] Seals = new GameObject[0];
		public GameObject BarredDoor;
		public GameObject SecretDoor;
		public GameObject Lever;
		[Tooltip("The traps, by TrapKind: plain objects, put up on the server only.")]
		public GameObject[] Traps = new GameObject[0];

		public GameObject Door(EdgeKind kind, int door)
		{
			switch (kind)
			{
				case EdgeKind.Locked: return Of(LockedDoors, door);
				case EdgeKind.Secret: return SecretDoor;
				default: return BarredDoor;
			}
		}

		/// <summary>What opens a lock. Locks beyond the last start over, as their colours do.</summary>
		public GameObject Seal(int door) => Of(Seals, door);

		public GameObject Trap(TrapKind kind) => (int)kind < Traps.Length ? Traps[(int)kind] : null;

		private static GameObject Of(GameObject[] made, int index) => made.Length > 0 && index >= 0 ? made[index % made.Length] : null;
	}
}
