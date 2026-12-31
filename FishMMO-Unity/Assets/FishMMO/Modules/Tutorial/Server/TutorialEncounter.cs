using System;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>One enemy of the tutorials, made for each player alone when a step brings it.</summary>
	[Serializable]
	public class TutorialEncounter
	{
		[Tooltip("What the steps call it.")]
		public string Id;

		[Tooltip("The marker it stands at. The marker's forward is the way it faces.")]
		public string Marker;

		[Tooltip("Who it is, with its overrides: attributes, loot, behaviour.")]
		public NPCSpawnableSettings Entry = new NPCSpawnableSettings();

		[Tooltip("Its loot once the player has taken what it carries (it is beaten again after coming back). Empty: nothing.")]
		public LootTableTemplate LootAgain;

		[Tooltip("The race it appears as; empty for the prefab's own.")]
		public RaceTemplate Race;

		[Tooltip("Whom it fights for (a faction); empty for the entry's own.")]
		public CachedScriptableObject Allegiance;

		[Tooltip("Stands up again a moment after it is beaten: something to practise on.")]
		public bool ForPractice;
	}
}
