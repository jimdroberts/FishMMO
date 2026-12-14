using System;
using System.Collections.Generic;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// What the town commands (<see cref="SettlementOperatorCommands"/>) borrow from the system: the copy the caller stands
	/// in, its settlements, and the database. Main thread.
	/// </summary>
	public partial class SettlementSystem
	{
		/// <summary>The settlement copy the caller stands in, with its world known; else why not.</summary>
		internal bool TryGetCallerCopy(IPlayerCharacter caller, out SettlementCopy copy, out string error)
		{
			copy = null;
			error = null;
			GameObject gameObject = caller?.GameObject;
			if (gameObject == null)
			{
				error = "You are not in the world.";
				return false;
			}
			if (!copies.TryGetValue(gameObject.scene.handle, out copy) || !copy.HasSites)
			{
				copy = null;
				error = "This scene has no settlements.";
				return false;
			}
			if (copy.WorldServerID <= 0)
			{
				error = "This scene's world is not known yet; try again in a moment.";
				return false;
			}
			return true;
		}

		/// <summary>The settlements of a copy, in the registry's order.</summary>
		internal static IReadOnlyList<SettlementSite> SitesOf(SettlementCopy copy)
		{
			return copy != null ? SettlementRegistry.Sites(SettlementRegistry.HandleOf(copy.Scene)) ?? Array.Empty<SettlementSite>() : Array.Empty<SettlementSite>();
		}

		/// <summary>The settlement a position lies in, in a copy.</summary>
		internal static bool TryFindContaining(SettlementCopy copy, Vector3 position, out SettlementSite site)
		{
			site = null;
			return copy != null && SettlementRegistry.TryFindContaining(SettlementRegistry.HandleOf(copy.Scene), position, out site);
		}

		/// <summary>The settlement service, for a staff change or read.</summary>
		internal bool TryGetSettlementService(out ISettlementService service)
		{
			return TryGetService(out service);
		}

		// ── What the raid director (RaidSystem) borrows ─────────────────────────────────

		/// <summary>Raised as a copy is forgotten (its scene unloaded, or its handle reused), before its world's count drops.</summary>
		internal event Action<SettlementCopy> CopyRemoved;

		/// <summary>Appends every loaded copy with settlements and a known world to <paramref name="into"/>. Main thread.</summary>
		internal void CopiesWithWorld(List<SettlementCopy> into)
		{
			foreach (SettlementCopy copy in copies.Values)
			{
				if (copy.HasSites && copy.WorldServerID > 0 && copy.Scene.IsValid() && copy.Scene.isLoaded)
				{
					into.Add(copy);
				}
			}
		}

		/// <summary>The settlement copy of a loaded scene instance, when it has one.</summary>
		internal bool TryGetCopy(Scene scene, out SettlementCopy copy)
		{
			return copies.TryGetValue(scene.handle, out copy) && copy != null;
		}

		/// <summary>
		/// When the row applied for a settlement was written (database clock; a write made here, this server's clock), so a
		/// ruin's age can be read. False when no row has been applied for it.
		/// </summary>
		internal bool TryGetUpdatedAt(long worldServerID, string sceneName, int siteId, out DateTime updatedAtUtc)
		{
			return appliedUpdatedAt.TryGetValue((worldServerID, sceneName, siteId), out updatedAtUtc);
		}
	}
}
