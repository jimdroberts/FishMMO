using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// What stands on the plots: placing a structure and paying for it, taking one down, and keeping every copy of a plot in
	/// step with the database.
	/// </summary>
	public partial class HousingSystem
	{
		/// <summary>
		/// What is standing on each plot this server has resolved, as the database last said.
		/// </summary>
		/// <remarks>
		/// Cached because placement needs it on every attempt: a new structure has to be tested
		/// against everything already there, and asking the database for a plot's contents once per
		/// placement would put a round trip in front of every piece a player drags into position.
		///
		/// <para>Server-side and authoritative. The client has its own copy for previewing, and this
		/// is the one that decides — the client's is a courtesy that a modified client can lie
		/// about. Changed only through <see cref="SetStructures"/>, <see cref="AddStructure"/> and
		/// <see cref="DropStructure"/>, which bring every copy of the plot along.</para>
		/// </remarks>
		private readonly Dictionary<long, List<PlotStructureData>> structuresByPlot = new Dictionary<long, List<PlotStructureData>>();

		/// <summary>
		/// The volumes claimed by placements that have been accepted and are waiting on the database.
		/// </summary>
		/// <remarks>
		/// Placement is tested against the cache on the main thread and written on the worker, and
		/// the cache only learns of a piece once its row exists. Without these, two placements sent
		/// in quick succession were both tested against the same cache, both passed, and both were
		/// written — two pieces standing in one spot, permanently. A reservation closes that window:
		/// it takes up room from the moment a placement is accepted until the database answers, and
		/// gives the room back if the answer is no.
		/// </remarks>
		private readonly Dictionary<long, List<Bounds>> reservedPlacements = new Dictionary<long, List<Bounds>>();

		/// <summary>
		/// When this server last changed each plot, so an older read of it is not applied over the change.
		/// </summary>
		private readonly PlotChangeClock plotChanges = new PlotChangeClock();

		/// <summary>The structures of every plot in the creatures' navigation.</summary>
		private readonly HousingNavigation housingNavigation = new HousingNavigation();

		/// <summary>Reused for building the list a foundation is given.</summary>
		private readonly List<HousingPlacedStructure> placedScratch = new List<HousingPlacedStructure>();

		/// <summary>
		/// Decides whether a structure may be placed, without writing anything.
		/// </summary>
		/// <remarks>
		/// The server's answer, reached with the same shared code a client uses to colour its ghost
		/// before asking (<see cref="PlotBuildRules"/>). Every check here is re-made server-side
		/// rather than trusted, because the client's copy of the plot's bounds, its ground, and what
		/// is already built on it are all things a modified client can lie about.
		/// </remarks>
		/// <param name="player">Who is building.</param>
		/// <param name="plot">The plot, in the copy of the scene they are in.</param>
		/// <param name="template">What they want to build.</param>
		/// <param name="localPosition">Where, relative to the plot's origin. Its height comes back as the ground's.</param>
		/// <param name="yaw">Which way it faces. Comes back as the exact step.</param>
		/// <param name="existingStructures">Everything that takes up room on the plot.</param>
		/// <param name="bounds">The volume it would fill.</param>
		internal PlotPlacementResult EvaluatePlacement(
			IPlayerCharacter player,
			PlotFoundation plot,
			PlotStructureTemplate template,
			ref Vector3 localPosition,
			ref float yaw,
			IReadOnlyList<Bounds> existingStructures,
			out Bounds bounds)
		{
			bounds = default;
			if (player == null || plot == null || plot.PlotID <= 0)
			{
				return PlotPlacementResult.UnknownPlot;
			}
			// Without a prefab it is a row in the database and nothing in the world.
			if (template == null || template.Prefab == null)
			{
				return PlotPlacementResult.UnknownStructure;
			}

			switch (MayBuild(plot, player.ID, GuildIDOf(player), PlotPermission.PlaceItems))
			{
				case HousingResult.Success:
					break;
				case HousingResult.WrongState:
					return PlotPlacementResult.NotBuilding;
				default:
					return PlotPlacementResult.NotTheOwner;
			}
			if (!HoldsSession(player, plot))
			{
				return PlotPlacementResult.NotBuilding;
			}

			Transform transform = player.Transform;
			if (transform == null || !PlotBuildRules.IsInReach(plot.Bounds, transform.position))
			{
				return PlotPlacementResult.TooFar;
			}
			if (existingStructures != null && existingStructures.Count >= PlotBuildRules.MaxStructuresPerPlot)
			{
				return PlotPlacementResult.PlotFull;
			}

			return PlotBuildRules.Evaluate(plot, template, ref localPosition, ref yaw, existingStructures, out bounds);
		}

		/// <summary>
		/// The volumes occupied on a plot, for testing a proposed placement against.
		/// </summary>
		/// <remarks>
		/// A row whose template no longer ships is left out: an invented footprint would either block placements for no visible
		/// reason, or let a new structure grow through whatever is really there.
		/// </remarks>
		private List<Bounds> OccupiedBounds(PlotFoundation plot)
		{
			List<Bounds> occupied = new List<Bounds>();

			if (plot == null)
			{
				return occupied;
			}

			if (structuresByPlot.TryGetValue(plot.PlotID, out List<PlotStructureData> structures))
			{
				PlotBuildRules.CollectBounds(plot.transform.position, ToPlaced(structures), occupied);
			}

			// Accepted placements still on their way to the database take up room too.
			if (reservedPlacements.TryGetValue(plot.PlotID, out List<Bounds> reserved))
			{
				occupied.AddRange(reserved);
			}

			return occupied;
		}

		/// <summary>One stored structure, as the clients are sent it.</summary>
		private static HousingPlacedStructure ToPlaced(in PlotStructureData structure)
		{
			return new HousingPlacedStructure
			{
				StructureID = structure.ID,
				TemplateID = structure.TemplateID,
				LocalPosition = new Vector3(structure.LocalX, structure.LocalY, structure.LocalZ),
				Yaw = structure.Yaw,
			};
		}

		/// <summary>A plot's stored structures as the clients are sent them, in a list that is reused by the next call.</summary>
		private List<HousingPlacedStructure> ToPlaced(List<PlotStructureData> structures)
		{
			placedScratch.Clear();
			for (int i = 0; i < structures.Count; ++i)
			{
				placedScratch.Add(ToPlaced(structures[i]));
			}
			return placedScratch;
		}

		/// <summary>
		/// Places a structure on a plot, if the server agrees it fits and the player can pay.
		/// </summary>
		/// <remarks>
		/// The room and the payment are both taken here, on the main thread, before the database is asked: the room so that
		/// nothing else can be tested against this plot without it, the payment so that it cannot be spent twice. Whatever goes
		/// wrong afterwards gives both back (<see cref="RefundStructure"/>).
		/// </remarks>
		private void PlaceStructure(Connection conn, IPlayerCharacter player, PlotFoundation plot, in HousingPlaceStructureBroadcast msg)
		{
			const HousingRequest request = HousingRequest.PlaceStructure;
			long plotID = plot.PlotID;

			/* A plot whose contents never loaded is refused, not measured as empty. The cache is the
			 * only thing placement is tested against, and a plot missing from it used to read as bare
			 * ground — so a read that failed let a player build straight through a house the
			 * database still held. */
			if (!structuresByPlot.ContainsKey(plotID))
			{
				SendHousingResult(conn, plotID, HousingResult.Failed, request);
				return;
			}

			PlotStructureTemplate template = PlotStructureTemplate.Get<PlotStructureTemplate>(msg.TemplateID);
			Vector3 localPosition = msg.LocalPosition;
			float yaw = msg.Yaw;
			PlotPlacementResult verdict = EvaluatePlacement(player, plot, template, ref localPosition, ref yaw, OccupiedBounds(plot), out Bounds bounds);
			if (verdict != PlotPlacementResult.Allowed)
			{
				SendHousingResult(conn, plotID, PlotBuildRules.ToHousingResult(verdict), request);
				return;
			}

			HousingResult paid = TryTakePayment(player, template, msg.UseKit, msg.QuotedPrice, out StructurePayment payment);
			if (paid != HousingResult.Success)
			{
				SendHousingResult(conn, plotID, paid, request);
				return;
			}

			ReservePlacement(plotID, bounds);

			int templateID = msg.TemplateID;
			long ownerID = plot.Owner.ID;
			PlotState state = plot.State;
			Vector3 origin = plot.transform.position;
			uint connId = conn.Key();

			// EnqueuePersistence: the payment has been taken, so the work it paid for must run, or be undone.
			EnqueuePersistence(async () =>
			{
				(HousingResult Result, long StructureID) stored;
				try
				{
					stored = await StorePlacementAsync(plotID, ownerID, state, templateID, origin, localPosition, yaw, bounds);
				}
				catch (Exception ex)
				{
					Log.Error("HousingSystem", $"Could not place structure {templateID} on plot {plotID}: {ex}");
					stored = (HousingResult.Failed, 0);
				}

				if (stored.Result == HousingResult.Success)
				{
					// The structure exists from here on, whatever this server still manages to do about it.
					payment.TrySettle();
					RecordStructurePayment(payment);
					MarkPlotChanged(plotID);
				}

				if (!TryEnqueueHousingMainThread(() =>
				{
					ReleasePlacement(plotID, bounds);
					if (stored.Result == HousingResult.Success)
					{
						AddStructure(plotID, new PlotStructureData(stored.StructureID, plotID, templateID, localPosition.x, localPosition.y, localPosition.z, yaw));
					}
					else
					{
						RefundStructure(player, payment, plotID);
					}
					SendHousingResult(conn, connId, plotID, stored.Result, request);
				}))
				{
					/* The room stays taken. For a structure that was stored that is right, and for one that was not it lasts
					 * until the plot is next cleared. */
					Log.Warning("HousingSystem", $"Could not finish the placement on plot {plotID} ({stored.Result}) on the main thread.");
					RefundStructure(null, payment, plotID);
				}
			}, payment.CharacterID);
		}

		/// <summary>
		/// Writes a structure's row, if the plot is still its owner's and nothing has been built there meanwhile. Worker.
		/// </summary>
		/// <remarks>
		/// All of it in one transaction that holds the plot's row (<see cref="LockHeldPlotAsync"/>). This server's own copies
		/// have been asked already, but the same plot can be open on another scene server, and the owner can lose the land in
		/// between. With the row held those wait their turn, so what is read here is what is really there.
		/// </remarks>
		private async Task<(HousingResult Result, long StructureID)> StorePlacementAsync(
			long plotID, long ownerID, PlotState state, int templateID, Vector3 origin, Vector3 localPosition, float yaw, Bounds bounds)
		{
			if (!TryGetDbService(out IUnitOfWorkService unitOfWorkService) ||
				!TryGetDbService(out IPlotService plotService) ||
				!TryGetDbService(out IPlotStructureService structureService))
			{
				Log.Error("HousingSystem", $"Could not place structure {templateID} on plot {plotID}: a plot service is unavailable.");
				return (HousingResult.Failed, 0);
			}

			DatabaseResult<IUnitOfWork> begin = await unitOfWorkService.BeginAsync();
			if (!begin.IsSuccess || begin.Data == null)
			{
				Log.Error("HousingSystem", $"Could not place structure {templateID} on plot {plotID}: [{begin.ErrorCode}] {begin.ErrorMessage}");
				return (HousingResult.Failed, 0);
			}

			// Leaving without a commit rolls it back.
			await using IUnitOfWork unitOfWork = begin.Data;

			HousingResult locked = await LockHeldPlotAsync(plotService, plotID, ownerID, state);
			if (locked != HousingResult.Success)
			{
				return (locked, 0);
			}

			DatabaseResult<List<PlotStructureData>> standing = await structureService.FetchByPlotAsync(plotID);
			if (!standing.IsSuccess || standing.Data == null)
			{
				Log.Error("HousingSystem", $"Could not read what stands on plot {plotID}: [{standing.ErrorCode}] {standing.ErrorMessage}");
				return (HousingResult.Failed, 0);
			}
			if (standing.Data.Count >= PlotBuildRules.MaxStructuresPerPlot)
			{
				return (HousingResult.PlotFull, 0);
			}
			foreach (PlotStructureData other in standing.Data)
			{
				if (PlotBuildRules.TryGetBounds(origin, ToPlaced(other), out Bounds taken) && PlotBuildRules.SharesGround(bounds, taken))
				{
					return (HousingResult.SpaceTaken, 0);
				}
			}

			DatabaseResult<long> placed = await structureService.PlaceAsync(plotID, templateID, localPosition.x, localPosition.y, localPosition.z, yaw);
			if (!placed.IsSuccess || placed.Data <= 0)
			{
				Log.Error("HousingSystem", $"Could not place structure {templateID} on plot {plotID}: [{placed.ErrorCode}] {placed.ErrorMessage}");
				return (HousingResult.Failed, 0);
			}

			DatabaseResult commit = await unitOfWork.CommitAsync();
			if (!commit.IsSuccess)
			{
				Log.Error("HousingSystem", $"Could not commit structure {templateID} on plot {plotID}: [{commit.ErrorCode}] {commit.ErrorMessage}");
				return (HousingResult.Failed, 0);
			}
			return (HousingResult.Success, placed.Data);
		}

		/// <summary>
		/// Holds a plot's row until the unit of work it is called in ends, provided the plot is still its owner's and still in
		/// the state it was in. Worker.
		/// </summary>
		/// <remarks>
		/// Done by moving the plot to its other held state and back. Nobody sees the state in between, since both writes are in
		/// one transaction, and each is pinned to the owner. A sale, a reclamation, a finish or another scene server's
		/// placement on the same plot all write the same row, so each of them waits for this one or this one waits for it.
		/// </remarks>
		private static async Task<HousingResult> LockHeldPlotAsync(IPlotService plotService, long plotID, long ownerID, PlotState state)
		{
			PlotState other = state == PlotState.Building ? PlotState.Occupied : PlotState.Building;
			DatabaseResult<int> there = await plotService.TrySetStateAsync(plotID, (int)state, (int)other, ownerID, 0);
			if (there.IsSuccess && there.Data != 1)
			{
				return HousingResult.WrongState;
			}
			DatabaseResult<int> back = there.IsSuccess ? await plotService.TrySetStateAsync(plotID, (int)other, (int)state, ownerID, 0) : there;
			if (!back.IsSuccess || back.Data != 1)
			{
				Log.Error("HousingSystem", $"Could not hold plot {plotID} for a change: [{back.ErrorCode}] {back.ErrorMessage}");
				return HousingResult.Failed;
			}
			return HousingResult.Success;
		}

		/// <summary>
		/// Takes what a structure costs out of a player: its price, or one of its kits from their bags. Main thread.
		/// </summary>
		private HousingResult TryTakePayment(IPlayerCharacter player, PlotStructureTemplate template, bool useKit, long quotedPrice, out StructurePayment payment)
		{
			payment = null;
			int slot = useKit ? FindKit(player, template.Kit) : -1;
			HousingResult quote = StructurePayment.Quote(template, useKit, quotedPrice, slot >= 0 ? 1 : 0, out long price);
			if (quote != HousingResult.Success)
			{
				return quote;
			}

			if (useKit)
			{
				if (!TryTakeKit(player, slot))
				{
					return HousingResult.NoKit;
				}
				payment = new StructurePayment(player.ID, 0, template.Kit);
				return HousingResult.Success;
			}

			if (price > 0)
			{
				if (currencyTemplate == null)
				{
					Log.Error("HousingSystem", "Placement refused: currencyTemplate is not assigned, so the structure cannot be paid for.");
					return HousingResult.Failed;
				}
				if (!CharacterCurrency.TrySpend(player, currencyTemplate, price, () => TryPersistCurrency(player)))
				{
					return HousingResult.CannotAfford;
				}
			}
			payment = new StructurePayment(player.ID, price, null);
			return HousingResult.Success;
		}

		/// <summary>The first bag slot holding a kit that may be taken, or -1.</summary>
		private static int FindKit(IPlayerCharacter player, StructureKitTemplate kit)
		{
			if (kit == null || !player.TryGet(out IInventoryController inventory))
			{
				return -1;
			}
			List<Item> items = inventory.Items;
			for (int i = 0; i < items.Count; ++i)
			{
				Item item = items[i];
				// A slot is locked while its item is being moved, or has no row of its own yet.
				if (item != null && item.Template != null && item.Template.ID == kit.ID && !inventory.IsSlotLocked(i))
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>
		/// Takes one kit out of a bag slot, saved through the inventory system's own batch. Main thread.
		/// </summary>
		private bool TryTakeKit(IPlayerCharacter player, int slot)
		{
			if (!player.TryGet(out IInventoryController inventory) ||
				!Server.BehaviourRegistry.TryGet(out ICharacterInventorySystem inventorySystem) ||
				!inventory.TryGetItem(slot, out Item item))
			{
				return false;
			}

			if (item.IsStackable && item.Stackable.Amount > 1)
			{
				item.Stackable.Remove(1);
				// The stack changed in place, which the container cannot see: setting the slot again replicates it.
				inventory.SetItemSlot(item, slot);
				inventorySystem.PersistInventoryChanges(player, new[] { item }, null);
				return true;
			}

			Item removed = inventory.RemoveItem(slot);
			if (removed == null)
			{
				return false;
			}
			removed.Version++;
			inventorySystem.PersistInventoryChanges(player, null, new[] { new RemovedItemRecord(removed.ID, removed.Version, slot) });
			return true;
		}

		/// <summary>
		/// Gives a payment back, once: into the purse or the bags when the player is still here, and by mail otherwise.
		/// </summary>
		/// <param name="player">Who paid, or null when they cannot be reached from here. Main thread when given.</param>
		/// <param name="payment">What was taken.</param>
		/// <param name="plotID">The plot it was for.</param>
		private void RefundStructure(IPlayerCharacter player, StructurePayment payment, long plotID)
		{
			if (!payment.TrySettle())
			{
				return;
			}

			// Player objects are pooled: one that has left may be somebody else by now.
			bool here = player != null && player.IsSpawned && player.ID == payment.CharacterID;

			if (payment.Currency > 0)
			{
				if (here && CharacterCurrency.TryAdd(player, currencyTemplate, payment.Currency))
				{
					if (!TryPersistCurrency(player))
					{
						Log.Error("HousingSystem", $"The {payment.Currency} given back to CharID={payment.CharacterID} for plot {plotID} could not be saved at once; the next save carries it.");
					}
				}
				else
				{
					MailRefund(payment.CharacterID, null, payment.Currency, plotID);
				}
			}

			if (payment.Kit != null)
			{
				if (!here ||
					!Server.BehaviourRegistry.TryGet(out ICharacterInventorySystem inventorySystem) ||
					!inventorySystem.TryGrantItem(player, new Item(payment.Kit, 1), InventoryType.Inventory))
				{
					MailRefund(payment.CharacterID, payment.Kit, 0, plotID);
				}
			}
		}

		/// <summary>Mails back what could not be given back in person.</summary>
		private void MailRefund(long characterID, StructureKitTemplate kit, long currency, long plotID)
		{
			int kitID = kit != null ? kit.ID : 0;
			EnqueuePersistence(async () =>
			{
				if (!TryGetDbService(out ICharacterMailService mailService))
				{
					Log.Error("HousingSystem", $"CharID={characterID} is owed {currency} and kit {kitID} for plot {plotID}, and there is no mail service to send it by.");
					return;
				}

				// One mail carries an int's worth. A price past that takes more than one.
				long left = currency;
				do
				{
					int money = (int)Math.Min(int.MaxValue, left);
					DatabaseResult sent = await mailService.SendAsync(characterID, "Housing", characterID,
						"Building refund", "What you wanted to build could not be put up. Here is what you paid for it.",
						kitID, 0, kitID != 0 ? 1u : 0u, ItemDye.None, money, 1);
					if (!sent.IsSuccess)
					{
						Log.Error("HousingSystem", $"Could not mail CharID={characterID} the {left} and kit {kitID} owed for plot {plotID}: [{sent.ErrorCode}] {sent.ErrorMessage}");
						return;
					}
					left -= money;
				}
				while (left > 0);
			}, characterID);
		}

		/// <summary>
		/// Records a structure that has been paid for in the currency ledger. A kit moves no money.
		/// </summary>
		private void RecordStructurePayment(StructurePayment payment)
		{
			long characterID = payment.CharacterID, amount = payment.Currency;
			if (characterID <= 0 || amount <= 0)
			{
				return;
			}
			EnqueuePersistence(async () =>
			{
				if (!TryGetDbService(out ICurrencyLedgerService ledgerService))
				{
					Log.Warning("HousingSystem", $"Currency ledger: could not record {amount} (structure) for CharID={characterID}: ICurrencyLedgerService unavailable.");
					return;
				}
				DatabaseResult record = await ledgerService.RecordAsync(characterID, amount, (int)CurrencyMovementReason.HouseStructure, (int)CurrencyMovementState.Absorbed);
				if (!record.IsSuccess)
				{
					Log.Warning("HousingSystem", $"Currency ledger: could not record {amount} (structure) for CharID={characterID}: [{record.ErrorCode}] {record.ErrorMessage}");
				}
			}, characterID);
		}

		/// <summary>
		/// Takes up room on a plot for a placement the database has not answered yet.
		/// </summary>
		private void ReservePlacement(long plotID, Bounds bounds)
		{
			if (!reservedPlacements.TryGetValue(plotID, out List<Bounds> reserved))
			{
				reserved = new List<Bounds>();
				reservedPlacements.Add(plotID, reserved);
			}
			reserved.Add(bounds);
		}

		/// <summary>
		/// Gives back room reserved by <see cref="ReservePlacement"/>.
		/// </summary>
		/// <remarks>
		/// Matched by value. Two reservations on one plot can never be equal, because the second
		/// would have intersected the first and been refused before it was made.
		/// </remarks>
		private void ReleasePlacement(long plotID, Bounds bounds)
		{
			if (!reservedPlacements.TryGetValue(plotID, out List<Bounds> reserved))
			{
				return;
			}

			reserved.Remove(bounds);
			if (reserved.Count < 1)
			{
				reservedPlacements.Remove(plotID);
			}
		}

		/// <summary>
		/// Takes a structure back off a plot and into its owner's house vault.
		/// </summary>
		/// <remarks>
		/// Gated on <see cref="PlotPermission.RemoveItems"/>, which is deliberately not implied by
		/// the permission to place. A friend helping to furnish needs one, and only a trusted one needs both.
		///
		/// <para>To the owner's vault whoever asks, on the same terms as when land is lost: the base fee, growing by the day
		/// (<see cref="vaultBaseFee"/>). So taking a house down gives it back as a kit for a fee, and never its price, and a
		/// guest cannot carry off what is not theirs.</para>
		/// </remarks>
		private void RemoveStructure(Connection conn, IPlayerCharacter player, PlotFoundation plot, long structureID)
		{
			const HousingRequest request = HousingRequest.RemoveStructure;
			long plotID = plot.PlotID;

			HousingResult allowed = EvaluateRemoval(player, plot, structureID, out int templateID);
			if (allowed != HousingResult.Success)
			{
				SendHousingResult(conn, plotID, allowed, request);
				return;
			}

			long characterID = player.ID;
			long ownerID = plot.Owner.ID;
			PlotState state = plot.State;
			uint connId = conn.Key();

			if (!TryEnqueueAsyncWork(async () =>
			{
				HousingResult result;
				try
				{
					result = await StoreRemovalAsync(plotID, ownerID, state, structureID, templateID);
				}
				catch (Exception ex)
				{
					Log.Error("HousingSystem", $"Could not remove structure {structureID} from plot {plotID}: {ex}");
					result = HousingResult.Failed;
				}

				if (result == HousingResult.Success)
				{
					MarkPlotChanged(plotID);
				}

				if (!TryEnqueueHousingMainThread(() =>
				{
					/* A structure the database no longer holds on this plot must not go on standing here either, whoever took it
					 * down. */
					if (result == HousingResult.Success || result == HousingResult.NoSuchStructure)
					{
						DropStructure(plotID, structureID);
					}
					SendHousingResult(conn, connId, plotID, result, request);
				}))
				{
					Log.Warning("HousingSystem", $"Could not finish the removal on plot {plotID} ({result}) on the main thread; the plot sync applies it.");
				}
			}, characterID))
			{
				SendHousingResult(conn, plotID, HousingResult.Failed, request);
			}
		}

		/// <summary>
		/// Decides whether a character may take a structure down. Main thread; changes nothing.
		/// </summary>
		/// <param name="player">Who asks.</param>
		/// <param name="plot">The plot, in the copy of the scene they are in.</param>
		/// <param name="structureID">The structure.</param>
		/// <param name="templateID">Which structure it is.</param>
		internal HousingResult EvaluateRemoval(IPlayerCharacter player, PlotFoundation plot, long structureID, out int templateID)
		{
			templateID = 0;
			HousingResult allowed = MayBuild(plot, player.ID, GuildIDOf(player), PlotPermission.RemoveItems);
			if (allowed != HousingResult.Success)
			{
				return allowed;
			}
			if (!HoldsSession(player, plot))
			{
				return HousingResult.NotBuilding;
			}
			Transform transform = player.Transform;
			if (transform == null || !PlotBuildRules.IsInReach(plot.Bounds, transform.position))
			{
				return HousingResult.TooFar;
			}
			if (!structuresByPlot.TryGetValue(plot.PlotID, out List<PlotStructureData> structures))
			{
				return HousingResult.Failed;
			}
			for (int i = 0; i < structures.Count; ++i)
			{
				if (structures[i].ID == structureID)
				{
					templateID = structures[i].TemplateID;
					return HousingResult.Success;
				}
			}
			return HousingResult.NoSuchStructure;
		}

		/// <summary>
		/// Moves a structure's row into its owner's vault, or changes nothing. Worker.
		/// </summary>
		private async Task<HousingResult> StoreRemovalAsync(long plotID, long ownerID, PlotState state, long structureID, int templateID)
		{
			if (!TryGetDbService(out IUnitOfWorkService unitOfWorkService) ||
				!TryGetDbService(out IPlotService plotService) ||
				!TryGetDbService(out IPlotStructureService structureService) ||
				!TryGetDbService(out IPlotVaultService vaultService))
			{
				Log.Error("HousingSystem", $"Could not remove structure {structureID} from plot {plotID}: a plot service is unavailable.");
				return HousingResult.Failed;
			}

			DatabaseResult<IUnitOfWork> begin = await unitOfWorkService.BeginAsync();
			if (!begin.IsSuccess || begin.Data == null)
			{
				Log.Error("HousingSystem", $"Could not remove structure {structureID} from plot {plotID}: [{begin.ErrorCode}] {begin.ErrorMessage}");
				return HousingResult.Failed;
			}

			// Leaving without a commit rolls it back: a structure is never off the plot without being in the vault.
			await using IUnitOfWork unitOfWork = begin.Data;

			HousingResult locked = await LockHeldPlotAsync(plotService, plotID, ownerID, state);
			if (locked != HousingResult.Success)
			{
				return locked;
			}

			/* The plot is part of the delete, not merely a label on it. Without it a client could
			 * name a structure standing on somebody else's land and have it removed, having
			 * proved only that it can reach a plot it does have rights on. */
			DatabaseResult<int> removed = await structureService.DemolishAsync(structureID, plotID);
			if (!removed.IsSuccess)
			{
				Log.Error("HousingSystem", $"Could not remove structure {structureID} from plot {plotID}: [{removed.ErrorCode}] {removed.ErrorMessage}");
				return HousingResult.Failed;
			}
			if (removed.Data != 1)
			{
				return HousingResult.NoSuchStructure;
			}

			DatabaseResult<int> stored = await vaultService.RestoreEntryAsync(ownerID, templateID, 1, plotID, DateTime.UtcNow, Math.Max(0L, vaultBaseFee), VaultFeeRatePerDay);
			if (!stored.IsSuccess || stored.Data != 1)
			{
				Log.Error("HousingSystem", $"Could not put structure {structureID} of plot {plotID} into the vault of CharID={ownerID}, so it was left standing: [{stored.ErrorCode}] {stored.ErrorMessage}");
				return HousingResult.Failed;
			}

			DatabaseResult commit = await unitOfWork.CommitAsync();
			if (!commit.IsSuccess)
			{
				Log.Error("HousingSystem", $"Could not commit the removal of structure {structureID} from plot {plotID}: [{commit.ErrorCode}] {commit.ErrorMessage}");
				return HousingResult.Failed;
			}
			return HousingResult.Success;
		}

		/// <summary>
		/// Adds a newly stored structure to a plot, in every copy of it, and moves whoever stands there out of its way.
		/// </summary>
		/// <remarks>
		/// Nothing is added to a plot that is not loaded here. An entry holding only the new structure would read as the whole
		/// of the plot's contents, and the next placement would go through everything else that stands there.
		/// </remarks>
		private void AddStructure(long plotID, PlotStructureData structure)
		{
			plotChanges.Mark(plotID);
			if (!structuresByPlot.TryGetValue(plotID, out List<PlotStructureData> structures))
			{
				return;
			}
			for (int i = 0; i < structures.Count; ++i)
			{
				if (structures[i].ID == structure.ID)
				{
					return;
				}
			}
			structures.Add(structure);
			ApplyStructuresEverywhere(plotID, structures);
			ClearGroundOf(plotID, structure);
		}

		/// <summary>
		/// Takes one structure off a plot, in every copy of it.
		/// </summary>
		private void DropStructure(long plotID, long structureID)
		{
			plotChanges.Mark(plotID);
			if (structuresByPlot.TryGetValue(plotID, out List<PlotStructureData> structures) &&
				structures.RemoveAll(structure => structure.ID == structureID) > 0)
			{
				ApplyStructuresEverywhere(plotID, structures);
			}
		}

		/// <summary>
		/// Takes a plot's contents as the database holds them, in every copy of it.
		/// </summary>
		/// <param name="plotID">The plot.</param>
		/// <param name="stored">Everything standing on it.</param>
		/// <param name="moveOut">
		/// True to move people out of what is new. Not when a scene has just loaded: a house that was there all along was
		/// built, and whoever logs in inside it was let in.
		/// </param>
		private void SetStructures(long plotID, List<PlotStructureData> stored, bool moveOut)
		{
			structuresByPlot.TryGetValue(plotID, out List<PlotStructureData> before);
			structuresByPlot[plotID] = stored;
			ApplyStructuresEverywhere(plotID, stored);

			if (!moveOut)
			{
				return;
			}
			foreach (PlotStructureData structure in stored)
			{
				if (before == null || !before.Exists(old => old.ID == structure.ID))
				{
					ClearGroundOf(plotID, structure);
				}
			}
		}

		/// <summary>
		/// Gives every loaded copy of a plot the list of what stands on it.
		/// </summary>
		/// <remarks>
		/// Every copy, for the reason <see cref="ApplyStateEverywhere"/> gives: a house built in one channel stands in all of
		/// them. Each copy stands its own prefabs up from it, and sends the list to whoever can see it.
		/// </remarks>
		private void ApplyStructuresEverywhere(long plotID, List<PlotStructureData> structures)
		{
			List<PlotFoundation> copies = PlotFoundation.Registry.ForPlot(plotID);
			if (copies.Count < 1)
			{
				return;
			}
			List<HousingPlacedStructure> placed = ToPlaced(structures);
			foreach (PlotFoundation copy in copies)
			{
				copy.ApplyStructures(placed);
			}
		}

		/// <summary>
		/// Forgets this server's copies of a plot's guest list and contents, once the database has
		/// emptied both. Main thread only.
		/// </summary>
		/// <remarks>
		/// The contents become an empty list rather than no entry. No entry now means "never
		/// loaded", which placement refuses; an emptied plot is loaded, and bare. A plot this server
		/// does not show is left without an entry, since there is nothing here to keep in step.
		///
		/// <para>Whoever was building there stops: the plot has changed hands under them.</para>
		/// </remarks>
		private void ForgetPlotContents(long plotID)
		{
			plotChanges.Mark(plotID);
			if (buildSessions.TryGetValue(plotID, out BuildSession session))
			{
				CloseSession(plotID, session);
			}

			ForgetAccessGrants(plotID);

			if (structuresByPlot.ContainsKey(plotID))
			{
				SetStructures(plotID, new List<PlotStructureData>(), moveOut: false);
			}
			reservedPlacements.Remove(plotID);
		}

		/// <summary>
		/// Moves everybody standing where a structure has just gone up to the nearest side of it, in every copy of the plot.
		/// </summary>
		/// <remarks>
		/// The builder too. A body inside a wall that was not there a moment ago cannot be walked out by its player, and one
		/// the wall pushes out ends up wherever physics puts it.
		/// </remarks>
		private void ClearGroundOf(long plotID, PlotStructureData structure)
		{
			List<Bounds> others = null;
			foreach (PlotFoundation copy in PlotFoundation.Registry.ForPlot(plotID))
			{
				if (!PlotBuildRules.TryGetBounds(copy.transform.position, ToPlaced(structure), out Bounds ground) ||
					!SnapshotOccupants(copy, copy.gameObject.scene.handle, occupantBuffer))
				{
					occupantBuffer.Clear();
					continue;
				}

				PhysicsScene physics = copy.gameObject.scene.GetPhysicsScene();
				for (int i = 0; i < occupantBuffer.Count; ++i)
				{
					Occupant occupant = occupantBuffer[i];
					if (!PlotEviction.IsInsideFootprint(ground, occupant.Position) ||
						occupant.Position.y > ground.max.y || occupant.Position.y < ground.min.y - 2f)
					{
						continue;
					}

					others ??= OccupiedBounds(copy);
					Vector3 exit = PlotEviction.ExitFrom(ground, others, occupant.Position);
					// From just above the structure's foot, so the edge of its roof is not taken for the ground under it.
					if (PlotGround.TryFindGround(physics, exit, copy.Bounds, out float height, ground.min.y + 1.5f))
					{
						exit.y = height;
					}
					MoveTo(occupant.Player, exit);
				}
				occupantBuffer.Clear();
			}
		}

		/// <summary>
		/// Reads back everything built on a scene's plots.
		/// </summary>
		/// <returns>
		/// The structures keyed by plot, or <c>null</c> when they could not be read. The two are kept
		/// apart deliberately: an empty dictionary says nothing is built, and a failed read reported
		/// as one would let the next placement go straight through whatever is standing there.
		/// </returns>
		private async Task<Dictionary<long, List<PlotStructureData>>> FetchStructuresAsync(List<long> plotIDs)
		{
			Dictionary<long, List<PlotStructureData>> byPlot = new Dictionary<long, List<PlotStructureData>>();

			if (plotIDs == null || plotIDs.Count < 1)
			{
				return byPlot;
			}

			if (!TryGetDbService(out IPlotStructureService structureService))
			{
				Log.Error("HousingSystem", "Could not read plot structures: IPlotStructureService unavailable.");
				return null;
			}

			DatabaseResult<List<PlotStructureData>> structures = await structureService.FetchByPlotsAsync(plotIDs);
			if (!structures.IsSuccess || structures.Data == null)
			{
				Log.Error("HousingSystem", $"Could not read plot structures: [{structures.ErrorCode}] {structures.ErrorMessage}");
				return null;
			}

			foreach (PlotStructureData structure in structures.Data)
			{
				if (!byPlot.TryGetValue(structure.PlotID, out List<PlotStructureData> list))
				{
					list = new List<PlotStructureData>();
					byPlot.Add(structure.PlotID, list);
				}
				list.Add(structure);
			}

			return byPlot;
		}
	}
}
