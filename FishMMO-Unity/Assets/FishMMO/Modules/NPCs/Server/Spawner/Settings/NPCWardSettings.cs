using System;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>What an NPC does for the settlement (ward) it belongs to.</summary>
	public enum NPCWardDuty : byte
	{
		/// <summary>Not part of a settlement's watch.</summary>
		None = 0,

		/// <summary>A townsperson, merchant or other service NPC the watch protects; flees toward a guard when attacked.</summary>
		Civilian = 1,

		/// <summary>A guard posted in the settlement: answers alarms, fights invaders, rescues the chased.</summary>
		Guard = 2,

		/// <summary>A guard riding the settlement's perimeter loop (<see cref="SpawnerDefinition.PatrolRoute"/>).</summary>
		Patrol = 3,
	}

	/// <summary>
	/// The settlement (ward) a spawner's NPCs belong to and what they do for it: the town watch's membership, written by the
	/// cut on the spawners a settlement site places, and baked with the rest of the spawner into the scene's spawn table.
	/// </summary>
	/// <remarks>
	/// A table baked before wards existed deserializes a disabled block, so its spawners run exactly as they did.
	/// </remarks>
	[Serializable]
	public class NPCWardSettings
	{
		/// <summary>Whether this spawner's NPCs belong to a ward at all.</summary>
		[Tooltip("This spawner's NPCs belong to a settlement's watch. Written by the cut.")]
		public bool Enabled;

		/// <summary>The ward's id, unique within its scene: the settlement site's index.</summary>
		[Tooltip("The settlement's id, unique in the scene (its site index). Spawners of one settlement share it.")]
		public int WardId = -1;

		/// <summary>The settlement's name, for logs and messages.</summary>
		[Tooltip("The settlement's name, for logs and messages.")]
		public string WardName;

		/// <summary>The settlement's centre, in world space.</summary>
		[Tooltip("The settlement's centre (world space).")]
		public Vector3 Centre;

		/// <summary>The settlement's radius, in metres: its edge, which the perimeter patrol rides just outside.</summary>
		[Tooltip("The settlement's radius in metres (its edge).")]
		public float Radius;

		/// <summary>What this spawner's NPCs do for the ward.</summary>
		[Tooltip("What this spawner's NPCs do for the settlement.")]
		public NPCWardDuty Duty = NPCWardDuty.None;
	}
}
