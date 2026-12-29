using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;
using Nucleus.Connections;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Building on owned land: who holds the build window open, and keeping other players out while it happens. What is
	/// built is in the other half (<c>HousingSystem.Structures.cs</c>).
	/// </summary>
	public partial class HousingSystem
	{
		/// <summary>
		/// How long a build session may stay open without the builder being present, in seconds.
		/// </summary>
		/// <remarks>
		/// A session is closed by leaving it, but a player can also disconnect, crash, or walk away.
		/// None of those produce a "done" message, and a plot left in build mode is a plot nobody
		/// else can enter — including the owner, after they log back in — so the session has to be
		/// able to end without being told.
		/// </remarks>
		private const float BuildSessionTimeoutSeconds = 300f;

		/// <summary>
		/// How often abandoned build sessions are swept, in seconds.
		/// </summary>
		private const float BuildSessionSweepSeconds = 15f;

		/// <summary>
		/// A plot currently being edited.
		/// </summary>
		private struct BuildSession
		{
			/// <summary>The editing character.</summary>
			public long CharacterID;

			/// <summary>
			/// The editing character itself, so presence can be checked without a lookup.
			/// </summary>
			/// <remarks>
			/// Held for the life of the session only. A character that despawns leaves a destroyed
			/// transform behind, which is how the sweep notices they have gone even when no logout
			/// message arrived.
			/// </remarks>
			public IPlayerCharacter Builder;

			/// <summary>The foundation being edited.</summary>
			public PlotFoundation Foundation;

			/// <summary>When the builder was last seen on the plot or near it.</summary>
			public float LastSeen;
		}

		/// <summary>
		/// Open build sessions, keyed by plot.
		/// </summary>
		private readonly Dictionary<long, BuildSession> buildSessions = new Dictionary<long, BuildSession>();

		/// <summary>
		/// Seconds until the next abandoned-session sweep.
		/// </summary>
		private float buildSweepCountdown = BuildSessionSweepSeconds;

		/// <summary>
		/// What stands in the way of a character building on a plot, or <see cref="HousingResult.Success"/>.
		/// </summary>
		/// <param name="plot">The plot, as this server holds it.</param>
		/// <param name="characterID">Who wants to build.</param>
		/// <param name="guildID">Their guild, or zero.</param>
		/// <param name="needed">What they want to do, or <see cref="PlotPermission.None"/> when either placing or removing will do.</param>
		/// <remarks>
		/// The owner, or a guest the owner has given the permission: helping to furnish a house is what the permissions are
		/// for. Guests can do it only in a finished house. A building site admits nobody but its owner
		/// (<see cref="PlotAccess.Resolve"/>).
		///
		/// <para>Land a guild owns is refused. A structure taken down goes to its owner's vault, and a guild has none.</para>
		/// </remarks>
		internal static HousingResult MayBuild(PlotFoundation plot, long characterID, long guildID, PlotPermission needed = PlotPermission.None)
		{
			if (plot == null || plot.PlotID <= 0)
			{
				return HousingResult.UnknownPlot;
			}
			if (!plot.State.IsHeld() || !plot.Owner.IsOwned)
			{
				return HousingResult.WrongState;
			}
			if (plot.Owner.Type != PlotOwnerType.Character)
			{
				return HousingResult.NotPermitted;
			}

			PlotPermission held = plot.PermissionsFor(characterID, guildID);
			bool may = needed == PlotPermission.None
				? (held & (PlotPermission.PlaceItems | PlotPermission.RemoveItems)) != PlotPermission.None
				: held.HasFlag(needed);
			return may ? HousingResult.Success : HousingResult.NotPermitted;
		}

		/// <summary>
		/// Opens a build session on a plot, if the character may edit it.
		/// </summary>
		/// <returns><see cref="HousingResult.Success"/> when the session is now open and held by this character.</returns>
		/// <remarks>
		/// One builder at a time. An owner takes the plot over from a guest who is building on it; a guest waits.
		/// </remarks>
		internal HousingResult BeginBuilding(IPlayerCharacter player, PlotFoundation plot)
		{
			if (!IsHousingEnabled)
			{
				return HousingResult.Disabled;
			}
			Transform transform = player?.Transform;
			if (transform == null)
			{
				return HousingResult.CannotAct;
			}

			HousingResult allowed = MayBuild(plot, player.ID, GuildIDOf(player));
			if (allowed != HousingResult.Success)
			{
				return allowed;
			}
			if (!PlotBuildRules.IsInReach(plot.Bounds, transform.position))
			{
				return HousingResult.TooFar;
			}

			if (buildSessions.TryGetValue(plot.PlotID, out BuildSession existing))
			{
				if (existing.CharacterID != player.ID && plot.Owner.ID != player.ID)
				{
					return HousingResult.SomeoneBuilding;
				}
				if (existing.Foundation != plot)
				{
					// Opened in another copy of the scene: that copy opens up again as this one closes.
					CloseSession(plot.PlotID, existing);
				}
			}

			buildSessions[plot.PlotID] = new BuildSession
			{
				CharacterID = player.ID,
				Builder = player,
				Foundation = plot,
				LastSeen = Time.time,
			};

			plot.SetBuilder(player.ID);
			return HousingResult.Success;
		}

		/// <summary>True when a character holds the build session of a plot, in this copy of it.</summary>
		private bool HoldsSession(IPlayerCharacter player, PlotFoundation plot)
		{
			return buildSessions.TryGetValue(plot.PlotID, out BuildSession session) &&
				session.CharacterID == player.ID && session.Foundation == plot;
		}

		/// <summary>
		/// Closes a build session.
		/// </summary>
		/// <remarks>
		/// Closing somebody else's session is refused rather than ignored, so a stray message
		/// cannot unlock a plot mid-edit and drop other players into it.
		/// </remarks>
		public bool TryEndBuilding(IPlayerCharacter player, IPlotFoundation foundation)
		{
			if (player == null || foundation is not PlotFoundation plot)
			{
				return false;
			}

			if (!buildSessions.TryGetValue(plot.PlotID, out BuildSession session) ||
				session.CharacterID != player.ID)
			{
				return false;
			}

			CloseSession(plot.PlotID, session);
			return true;
		}

		/// <summary>
		/// Ends every session a character holds.
		/// </summary>
		/// <remarks>
		/// Called when a character leaves. Without it, logging out mid-build would leave the plot
		/// closed until the timeout, and the owner would come back to land they cannot enter.
		/// </remarks>
		public void EndBuildingFor(long characterID)
		{
			if (characterID <= 0 || buildSessions.Count < 1)
			{
				return;
			}

			List<long> closing = null;
			foreach (KeyValuePair<long, BuildSession> pair in buildSessions)
			{
				if (pair.Value.CharacterID == characterID)
				{
					(closing ??= new List<long>()).Add(pair.Key);
				}
			}

			if (closing == null)
			{
				return;
			}

			foreach (long plotID in closing)
			{
				if (buildSessions.TryGetValue(plotID, out BuildSession session))
				{
					CloseSession(plotID, session);
				}
			}
		}

		/// <summary>
		/// Drops a session and reopens the plot.
		/// </summary>
		private void CloseSession(long plotID, BuildSession session)
		{
			buildSessions.Remove(plotID);

			if (session.Foundation != null)
			{
				session.Foundation.SetBuilder(0);
			}
		}

		/// <summary>
		/// Closes sessions whose builder has stopped turning up, and keeps live ones alive.
		/// </summary>
		/// <remarks>
		/// Presence is what keeps a session open, rather than a message from the client. A client
		/// that has crashed cannot say it is gone, and one that is lying can say anything it likes —
		/// but neither can put a character back inside the plot.
		/// </remarks>
		private void SweepBuildSessions(float deltaTime)
		{
			if (buildSessions.Count < 1)
			{
				return;
			}

			buildSweepCountdown -= deltaTime;
			if (buildSweepCountdown > 0f)
			{
				return;
			}
			buildSweepCountdown = BuildSessionSweepSeconds;

			float now = Time.time;
			List<long> expired = null;
			List<long> present = null;

			/* Nothing is written to the dictionary inside this loop, including refreshing a
			 * timestamp. Assigning to an existing key during enumeration is legal on some runtimes
			 * and throws on others, and a sweep that crashes leaves every open plot locked. */
			foreach (KeyValuePair<long, BuildSession> pair in buildSessions)
			{
				BuildSession session = pair.Value;

				if (session.Foundation == null)
				{
					// The scene unloaded underneath it.
					(expired ??= new List<long>()).Add(pair.Key);
					continue;
				}

				/* A key taken away, or a plot that is no longer held, ends the session at once rather than at the
				 * timeout: whoever holds it has nothing left to build here. */
				if (session.Builder == null ||
					MayBuild(session.Foundation, session.CharacterID, GuildIDOf(session.Builder)) != HousingResult.Success)
				{
					(expired ??= new List<long>()).Add(pair.Key);
					continue;
				}

				if (IsBuilderPresent(session))
				{
					(present ??= new List<long>()).Add(pair.Key);
					continue;
				}

				if (now - session.LastSeen >= BuildSessionTimeoutSeconds)
				{
					Log.Debug("HousingSystem", $"Build session on plot {pair.Key} timed out; reopening it.");
					(expired ??= new List<long>()).Add(pair.Key);
				}
			}

			if (present != null)
			{
				foreach (long plotID in present)
				{
					if (buildSessions.TryGetValue(plotID, out BuildSession session))
					{
						session.LastSeen = now;
						buildSessions[plotID] = session;
					}
				}
			}

			if (expired == null)
			{
				return;
			}

			foreach (long plotID in expired)
			{
				if (buildSessions.TryGetValue(plotID, out BuildSession session))
				{
					CloseSession(plotID, session);
				}
			}
		}

		/// <summary>
		/// True when the builder is still on the plot they are editing, or near enough to build on it.
		/// </summary>
		/// <remarks>
		/// Presence is read from the character's own transform rather than from anything the client
		/// sends. A crashed client cannot report that it is gone, and a modified one can report
		/// whatever it likes — but neither can put a character back inside the plot.
		/// </remarks>
		private static bool IsBuilderPresent(BuildSession session)
		{
			IPlayerCharacter builder = session.Builder;
			if (builder == null)
			{
				return false;
			}

			/* Unity's null is the point of this check: a despawned character leaves a destroyed
			 * transform, which compares equal to null while the interface reference does not. */
			Transform transform = builder.Transform;
			if (transform == null)
			{
				return false;
			}

			return transform.gameObject.scene == session.Foundation.gameObject.scene &&
				PlotBuildRules.IsInReach(session.Foundation.Bounds, transform.position);
		}

		/// <summary>
		/// Declares a house finished, moving the plot from building to occupied.
		/// </summary>
		/// <remarks>
		/// An explicit step rather than something inferred from the first structure being placed. The
		/// two states differ in who may come in — building admits only the owner, occupied admits
		/// their friends — and that is a decision the owner should make when they are ready, not one
		/// the game makes for them the moment they put down a wall.
		///
		/// <para>Closing the build session first is deliberate. The session is the tighter lock, and
		/// leaving it open would move the plot to occupied while still turning every guest away —
		/// which reads as the state change having silently failed.</para>
		///
		/// <para>Answered once the database has the new state, not when the request is accepted. The
		/// client used to be told it had succeeded before the write ran, so a write that failed left
		/// a player who had been told their house was open standing in one that was not.</para>
		/// </remarks>
		/// <returns>
		/// False when the request is refused outright, which the caller answers. True when it was
		/// accepted; the answer then follows from here once the database has replied.
		/// </returns>
		public bool TryFinishBuilding(Connection conn, IPlayerCharacter player, IPlotFoundation foundation)
		{
			if (!MayChangeHeldState(player, foundation, PlotState.Building))
			{
				return false;
			}

			// Ending the session is not conditional: they may have finished without one open.
			TryEndBuilding(player, foundation);

			ChangeHeldState(conn, player, foundation.PlotID, PlotState.Building, PlotState.Occupied);
			return true;
		}

		/// <summary>
		/// Turns a finished house back into a building site, for an owner who wants to go on building.
		/// </summary>
		/// <remarks>
		/// The way back from <see cref="TryFinishBuilding"/>, as often as the owner likes. Nothing is lost
		/// by it: what stands stays standing and the guest list is kept. Guests are shut out until the
		/// house is finished again, because a building site admits only its owner, and anybody inside is
		/// put out as the state lands rather than at the next sweep.
		/// </remarks>
		/// <returns>
		/// False when the request is refused outright, which the caller answers. True when it was
		/// accepted; the answer then follows from here once the database has replied.
		/// </returns>
		public bool TryReopenBuilding(Connection conn, IPlayerCharacter player, IPlotFoundation foundation)
		{
			if (!MayChangeHeldState(player, foundation, PlotState.Occupied))
			{
				return false;
			}

			ChangeHeldState(conn, player, foundation.PlotID, PlotState.Occupied, PlotState.Building);
			return true;
		}

		/// <summary>
		/// True when a character may move their own plot on from a state, as this server last saw it.
		/// </summary>
		private bool MayChangeHeldState(IPlayerCharacter player, IPlotFoundation foundation, PlotState from)
		{
			return player != null &&
				foundation is PlotFoundation plot &&
				IsHousingEnabled &&
				plot.PlotID > 0 &&
				plot.State == from &&
				plot.Owner.Type == PlotOwnerType.Character &&
				plot.Owner.ID == player.ID;
		}

		/// <summary>
		/// Moves an owner's plot between building and occupied, and answers them once it is stored.
		/// </summary>
		/// <remarks>
		/// The write is pinned to both the state being left and the owner leaving it, so a plot that was
		/// reclaimed, or moved on from another channel, in the meantime answers
		/// <see cref="HousingResult.WrongState"/> and is not touched.
		/// </remarks>
		private void ChangeHeldState(Connection conn, IPlayerCharacter player, long plotID, PlotState from, PlotState to)
		{
			long characterID = player.ID;

			// Connections are pooled: a changed Id means this object now belongs to another client.
			uint connId = conn.Key();

			// EnqueuePersistence: a finish has already ended the session in memory, so the state move must run.
			EnqueuePersistence(async () =>
			{
				if (!TryGetDbService(out IPlotService plotService))
				{
					Log.Error("HousingSystem", $"Could not move plot {plotID} from {from} to {to}: IPlotService unavailable.");
					SendHousingResultOnMainThread(conn, connId, plotID, HousingResult.Failed);
					return;
				}

				DatabaseResult<int> moved = await plotService.TrySetStateAsync(
					plotID,
					(int)from,
					(int)to,
					characterID,
					0);

				if (!moved.IsSuccess)
				{
					Log.Error("HousingSystem", $"Could not move plot {plotID} from {from} to {to}: [{moved.ErrorCode}] {moved.ErrorMessage}");
					SendHousingResultOnMainThread(conn, connId, plotID, HousingResult.Failed);
					return;
				}

				if (moved.Data != 1)
				{
					/* The plot moved on underneath the request — reclaimed for unpaid tax, or already
					 * there. Either way this is no longer the transition to make. */
					SendHousingResultOnMainThread(conn, connId, plotID, HousingResult.WrongState);
					return;
				}

				if (!TryEnqueueHousingMainThread(() =>
				{
					ApplyStateEverywhere(plotID, to);
					if (to == PlotState.Building)
					{
						foreach (PlotFoundation copy in PlotFoundation.Registry.ForPlot(plotID))
						{
							EvictTrespassers(copy);
						}
					}
					SendHousingResult(conn, connId, plotID, HousingResult.Success);
				}))
				{
					Log.Warning("HousingSystem", $"Could not apply the {to} state for plot {plotID} locally; the plot sync applies it.");
				}

				MarkPlotChanged(plotID);
			}, characterID);
		}

		/// <summary>
		/// Applies a state to every loaded copy of a plot.
		/// </summary>
		/// <remarks>
		/// Every copy, because channels are several loaded copies of one scene sharing one row. A
		/// state applied to the first match would leave the same house finished in one channel and
		/// still a building site in the next.
		/// </remarks>
		private void ApplyStateEverywhere(long plotID, PlotState state)
		{
			plotChanges.Mark(plotID);
			foreach (PlotFoundation foundation in PlotFoundation.Registry.ForPlot(plotID))
			{
				foundation.ApplyState(state);
			}
		}
	}
}
