using System.Collections.Generic;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.SceneParking;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;

[assembly: GameModule(typeof(FishMMO.Server.NpcsServerModule))]

namespace FishMMO.Server
{
	/// <summary>
	/// The NPCs module's server half: the Core tables and systems behind slot parking, scene object parking and AI LOD.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One arena, sized once.</b> A world's tables all come from one fixed arena, and the first user to make it fixed its
	/// size, so slot parking used to size it for its own tables alone and any later user found no room. Both users now
	/// reserve their memory here, and the install sizes the arena once for everything reserved before anything runs: the
	/// four fixed slot tables (<see cref="ModuleBuilder.ReserveTable"/>; 200,000 slots, 30,000 live) and the brain block
	/// pool (<see cref="ModuleBuilder.ReserveBlockPool"/>; 40,000 brains in 32 KiB blocks, shared by the brain tables of
	/// every tier and state kind, see <see cref="BrainTables"/>). The hosts then find their tables and pool rather than
	/// size them. Scene object parking reserves its two tables (8,192 scene-placed objects) the same way.
	/// </para>
	/// </remarks>
	public sealed class NpcsServerModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "npcs.server";

		private static readonly string[] dependencies = { FishMMO.Shared.NpcsModule.ModuleId };

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override IReadOnlyList<string> Dependencies => dependencies;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			SlotParkingHost.ReserveTables(builder);
			SceneObjectParkingHost.ReserveTables(builder);
			BrainTables.Reserve(builder);
			builder.AddSystem<SlotProximitySystem>(SimulationSide.Server);
			builder.AddSystem<SceneObjectProximitySystem>(SimulationSide.Server);
			builder.AddSystem<AiLodSystem>(SimulationSide.Server);
		}
	}
}
