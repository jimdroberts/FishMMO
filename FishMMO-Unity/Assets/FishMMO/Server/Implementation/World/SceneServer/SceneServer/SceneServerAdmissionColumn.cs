using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The one place the load brake's "no room for new players" crosses the database, both ways: the scene server writes it
	/// with its heartbeat, the world server reads it with the server's row (<c>scene_servers.admission_closed</c>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why a column of its own.</b> The scene server tells the world server about itself only through its
	/// <c>scene_servers</c> row (address, port, <c>character_count</c>, <c>locked</c>, the pulse and shutdown times). None
	/// of them can carry "no room" honestly: <c>locked</c> is the operator's drain, which removes the server from routing
	/// altogether and stops instance work too, and writing it from the brake would erase what an operator set (the reason the
	/// pulse stopped writing it); and reporting a <c>character_count</c> at the cap would be a false count, shown in every
	/// log and tool that reads it. So the brake needs <c>scene_servers.admission_closed</c>
	/// (<c>boolean NOT NULL DEFAULT false</c>), written by the heartbeat and returned with the row.
	/// </para>
	/// <para>
	/// A restarted server registers with the column cleared, so a brake engaged before a crash cannot keep the server
	/// closed. With <see cref="ColumnAvailable"/> false the heartbeat would write the count alone and every server would read
	/// as open (the brake then only stops this process claiming scenes).
	/// </para>
	/// </remarks>
	public static class SceneServerAdmissionColumn
	{
		/// <summary>Whether <c>scene_servers.admission_closed</c> exists in the database build this server runs with.</summary>
		public static bool ColumnAvailable => true;

		/// <summary>
		/// The scene server's heartbeat: its character count and whether its admission is closed, with its control state read
		/// back in the same statement.
		/// </summary>
		/// <param name="service">The scene server service.</param>
		/// <param name="serverId">This scene server's row.</param>
		/// <param name="characterCount">Characters hosted, lingering combat-logout bodies included.</param>
		/// <param name="admissionClosed">Whether the load brake is engaged (<see cref="SceneServerLoadBrake.AdmissionClosed"/>).</param>
		/// <returns>What <c>ISceneServerService.PulseAsync</c> returns.</returns>
		/// <remarks>Sets <c>admission_closed</c> beside <c>character_count</c> in the same UPDATE.</remarks>
		public static Task<DatabaseResult<ServerControlState>> PulseAsync(ISceneServerService service, long serverId, int characterCount, bool admissionClosed)
		{
			return ColumnAvailable
				? service.PulseAsync(serverId, characterCount, admissionClosed)
				: service.PulseAsync(serverId, characterCount);
		}

		/// <summary>Whether a scene server's row says it takes no new players.</summary>
		/// <param name="serverData">The row, as <c>ISceneServerService</c> reads it.</param>
		/// <returns><c>serverData.AdmissionClosed</c>; false when <see cref="ColumnAvailable"/> is false.</returns>
		public static bool IsClosed(in SceneServerData serverData)
		{
			return ColumnAvailable && serverData.AdmissionClosed;
		}
	}
}
