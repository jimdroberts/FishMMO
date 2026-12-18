using System;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A world keeps its ID for as long as it keeps its name, however its server stopped.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What was wrong.</b> Registration has always found a world's row by its name, but a clean stop
	/// deleted that row, so the next start was given a new ID. Plots, settlements, camps and parties are
	/// stored under the ID: after each clean restart every house was for sale again, while its owner was
	/// refused another because the old claim still stood. Only a crash kept the world whole.
	/// </para>
	/// <para>
	/// The statements themselves were run against a throwaway PostgreSQL: a clean restart, a crash, a
	/// move to another host, a duplicate name, an operator's lock, a shutdown pending and one carried
	/// out, and the maintenance window over each.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class WorldServerIdentityTests
	{
		private const string WorldServer = "Assets/FishMMO/Server/Implementation/World/WorldServer/WorldServer/WorldServerSystem.cs";
		private const string WorldServerService = "../FishMMO-Database/FishMMO-DB/Npgsql/Services/World/WorldServerService.cs";
		private const string MaintenanceServicePath = "../FishMMO-Database/FishMMO-DB/Npgsql/Services/Maintenance/MaintenanceService.cs";

		[Test]
		public void AStoppingWorld_KeepsItsRow()
		{
			string system = SourceScanPins.ReadCode(WorldServer);
			Func<string, string> stop = source =>
			{
				string body = SourceScanPins.Body(source, "public override void OnDeinitialize()");
				if (body == null)
				{
					return "OnDeinitialize was not found";
				}
				if (body.Contains("DeleteAsync("))
				{
					return "the world's row is deleted as it stops, and its ID with it";
				}
				return body.Contains("worldServerService.RetireAsync(runtimeData.ID") ? null : "the world is not marked stopped";
			};
			SourceScanPins.HoldsAndFires("world stop", system, stop,
				SourceScanPins.Replace("worldServerService.RetireAsync(", "worldServerService.DeleteAsync("),
				"the row deleted on a clean stop");

			string service = SourceScanPins.ReadCode(WorldServerService);
			LogAssert.IsFalse(service.Contains("DELETE FROM"), "nothing in the world server service deletes a world's row");
		}

		[Test]
		public void Registration_TakesTheRowBackByName_AndRefusesANameInUseElsewhere()
		{
			string service = SourceScanPins.ReadCode(WorldServerService);
			Func<string, string> check = source =>
			{
				string body = SourceScanPins.Body(source, "PersistAsync(");
				return body == null
					? "PersistAsync was not found"
					: SourceScanPins.InOrder(body,
						"ON CONFLICT (name)",
						"locked = CASE WHEN ws.shutdown_at_utc <=",
						"shutdown_at_utc = CASE WHEN ws.shutdown_at_utc <=",
						"WHERE (ws.address = EXCLUDED.address AND ws.port = EXCLUDED.port)",
						"OR ws.last_pulse <",
						"RETURNING ws.id",
						"if (registered.Entity == null)",
						"throw new DatabaseException(");
			};
			SourceScanPins.HoldsAndFires("name guard", service, check,
				SourceScanPins.Replace("WHERE (ws.address = EXCLUDED.address AND ws.port = EXCLUDED.port)", "WHERE (true)"),
				"two running servers sharing one world");
			SourceScanPins.HoldsAndFires("consumed shutdown", service, check,
				SourceScanPins.Replace("shutdown_at_utc = CASE WHEN ws.shutdown_at_utc <=", "shutdown_at_utc = CASE WHEN ws.last_pulse <="),
				"a world that stops again as it starts");
		}

		[Test]
		public void AMaintenanceWindow_DoesNotWaitForAWorldsRowToGo()
		{
			string code = SourceScanPins.ReadCode(MaintenanceServicePath);
			Func<string, string> check = source =>
			{
				string body = SourceScanPins.Body(source, "private static void DeriveTarget(");
				if (body == null)
				{
					return "DeriveTarget was not found";
				}
				return body.Contains("if (!isWorld)")
					? "a world whose deadline was cleared after the deadline is judged not to have stopped, because its row is still there"
					: null;
			};
			SourceScanPins.HoldsAndFires("world target", code, check,
				SourceScanPins.InsertBefore("bool sameDeadline =", "if (!isWorld) { return; }\n\t\t\t"),
				"the old rule, in which only a missing row meant a world had stopped");
		}
	}
}
