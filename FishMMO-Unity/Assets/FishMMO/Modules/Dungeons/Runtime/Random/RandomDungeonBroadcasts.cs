using Nucleus.Managers.Messages;
using Nucleus.Serializers;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Server to client, before the client's character spawns: which dungeon stands in the scene it is loading. A client builds
	/// the dungeon from this and is held at the loading screen until it can be stood on.
	/// </summary>
	[NetworkType]
	public struct RandomDungeonBroadcast : IMessage
	{
		/// <summary>The design's number (<see cref="RandomDungeonDesign.Id"/>).</summary>
		public uint Design;
		public ulong Seed;
		/// <summary>What the client's own dungeon has to come to (<see cref="RandomDungeon.Hash"/>).</summary>
		public ulong Hash;
		/// <summary>Where the corner of its grid stands.</summary>
		public Vector3 Origin;
	}

	/// <summary>
	/// Client to server, from one that would stand still for seconds if it worked the plan out itself (a browser has one thread):
	/// send me the plan of the dungeon I was just told of. Answered once each time it is told of one.
	/// </summary>
	[NetworkType]
	public struct RandomDungeonPlanRequestBroadcast : IMessage
	{
		public uint Design;
	}

	/// <summary>Server to client: the plan asked for, some tens of kilobytes for the largest.</summary>
	[NetworkType]
	public struct RandomDungeonPlanBroadcast : IMessage
	{
		public ulong Seed;
		/// <summary><see cref="RandomDungeon.PlanBytes"/>; empty when it is not to be had, and the client has to make its own.</summary>
		public byte[] Plan;
	}

	/// <summary>
	/// Client to server: the dungeon the client made is not the server's, so it cannot come in. The server sends the character
	/// back to the world.
	/// </summary>
	[NetworkType]
	public struct RandomDungeonRefusedBroadcast : IMessage
	{
		public uint Design;
		/// <summary>What the client's came to; 0 when it made none.</summary>
		public ulong Hash;
	}
}
