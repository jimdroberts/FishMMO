using System;
using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using UnityEngine;
using FishMMO.Shared.Core;

// Every player carries the owner's end of the Gate and Call to Arms spells (added at wake, not authored on the prefab).
[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.GateController), typeof(FishMMO.Shared.Core.IPlayerCharacter))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The owner client's end of the Gate and Call to Arms spells (issue #241): turns the server's gate broadcasts into the map's
	/// gate mode (<see cref="GateStoneChoice"/>), the portals and lit stones drawn in the world (<see cref="GateVisuals"/>), the
	/// travel tickets kept between scene servers (<see cref="TravelTicketWallet"/>) and the summons prompt
	/// (<see cref="OnCallToArms"/>).
	/// </summary>
	/// <remarks>
	/// The server keeps nothing here: its gate state is the gate system's (Travel.Server), keyed by character id, so a pooled
	/// character inherits nothing.
	/// </remarks>
	public class GateController : CharacterPart, IGateController
	{
		/// <summary>
		/// Client: a party member calls this character to arms (caster name, scene name, seconds to accept, accept). Invoke the
		/// accept action to go; ignoring it declines. The Travel module's client assembly answers it with a dialog.
		/// </summary>
		public static event Action<string, string, float, Action> OnCallToArms;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			OnCallToArms = null;
		}

#if !UNITY_SERVER
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!IsOwner)
			{
				enabled = false;
				return;
			}

			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<GateChooseBroadcast>(OnGateChoose);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<GatePortalBroadcast>(OnGatePortal);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<GateStoneLitBroadcast>(OnGateStoneLit);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<TravelTicketBroadcast>(OnTravelTicket);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<CallToArmsSummonBroadcast>(OnCallToArmsReceived);

			GateStoneChoice.Submitter = SubmitChoice;
			GateStoneChoice.Canceller = CancelChoice;

			// The tickets this client carries are presented once on every scene server the character loads into.
			List<byte[]> live = TravelTicketWallet.Live(Character.ID);
			for (int i = 0; i < live.Count; ++i)
			{
				if (NucleusUnity.CoreManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
				{
					serverConnection.SendMessage(Channel.Reliable, new TravelTicketPresentBroadcast() { Ticket = live[i] });
				}
			}
		}

		public override void OnStopCharacter()
		{
			base.OnStopCharacter();

			if (!IsOwner)
			{
				return;
			}
			NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<GateChooseBroadcast>(OnGateChoose);
			NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<GatePortalBroadcast>(OnGatePortal);
			NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<GateStoneLitBroadcast>(OnGateStoneLit);
			NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<TravelTicketBroadcast>(OnTravelTicket);
			NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<CallToArmsSummonBroadcast>(OnCallToArmsReceived);

			if (GateStoneChoice.Submitter == (Action<string, int>)SubmitChoice)
			{
				GateStoneChoice.Submitter = null;
				GateStoneChoice.Canceller = null;
			}
			// The server's wait ends with this character on this server; the map must not keep offering it.
			GateStoneChoice.End();
			GateVisuals.Clear();
		}

		private void SubmitChoice(string sceneName, int waypointIndex)
		{
			if (NucleusUnity.CoreManager != null && NucleusUnity.CoreManager.TransportManager.IsClientStarted &&
				NucleusUnity.CoreManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
			{
				serverConnection.SendMessage(Channel.Reliable, new GateChoiceBroadcast() { SceneName = sceneName, WaypointIndex = waypointIndex });
			}
		}

		private void CancelChoice()
		{
			if (NucleusUnity.CoreManager != null && NucleusUnity.CoreManager.TransportManager.IsClientStarted &&
				NucleusUnity.CoreManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
			{
				serverConnection.SendMessage(Channel.Reliable, new GateChoiceCancelBroadcast());
			}
		}

		private void OnGateChoose(in MessageContext context, GateChooseBroadcast msg)
		{
			FishMMO.Logging.Log.Info("GateController", $"Gate choice from the server: {msg.Seconds:0} s; {GateStoneChoice.BeganListeners} map listener(s).");
			if (msg.Seconds > 0.0f)
			{
				GateStoneChoice.Begin(msg.Seconds, new GateHome(msg.HomeSceneName, msg.HomePosition));
			}
			else
			{
				GateStoneChoice.End();
			}
		}

		private void OnGatePortal(in MessageContext context, GatePortalBroadcast msg)
		{
			GateVisuals.SetPortal(Character, msg.GateID, msg.Position, msg.Yaw, msg.Radius, msg.RemainingSeconds);
		}

		private void OnGateStoneLit(in MessageContext context, GateStoneLitBroadcast msg)
		{
			GateVisuals.SetStone(Character, msg.WaypointIndex, msg.Position, msg.Yaw, msg.RemainingSeconds);
		}

		private void OnTravelTicket(in MessageContext context, TravelTicketBroadcast msg)
		{
			TravelTicketWallet.Keep(Character.ID, msg.Ticket, msg.Seconds);
		}

		private void OnCallToArmsReceived(in MessageContext context, CallToArmsSummonBroadcast msg)
		{
			byte[] ticket = msg.Ticket;
			if (ticket == null || ticket.Length == 0)
			{
				return;
			}
			double expires = Time.realtimeSinceStartupAsDouble + Mathf.Max(0.0f, msg.Seconds);
			void Accept()
			{
				if (Time.realtimeSinceStartupAsDouble <= expires && NucleusUnity.CoreManager != null && NucleusUnity.CoreManager.TransportManager.IsClientStarted &&
					NucleusUnity.CoreManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
				{
					serverConnection.SendMessage(Channel.Reliable, new CallToArmsAnswerBroadcast() { Ticket = ticket });
				}
			}

			if (OnCallToArms != null)
			{
				OnCallToArms.Invoke(msg.CasterName, msg.SceneName, msg.Seconds, Accept);
			}
			else
			{
				// No prompt installed (the client assembly is absent): a summons nobody can answer is declined.
				FishMMO.Logging.Log.Debug("GateController", $"Call to Arms from {msg.CasterName} with no prompt to show it; declined.");
			}
		}
#endif
	}
}
