using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Transports;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Manages quest instances for a character including acceptance, objective tracking,
	/// completion, turn-in, failure, and abandonment. The quest log reaches the owner as the
	/// owner-only state of <see cref="QuestControllerComponent"/>.
	/// </summary>
	/// <remarks>
	/// Every <see cref="IQuestController"/> event is raised through <see cref="QuestEventDispatch"/>,
	/// never invoked directly: these are called from the middle of combat and loot (an ECA action
	/// on a kill), and a handler that threw for one broken quest used to unwind through whatever
	/// raised it.
	/// </remarks>
	public class QuestController : CharacterPart<QuestControllerComponent>, IQuestController
	{
		/// <summary>
		/// All quests for this character keyed by template name.
		/// </summary>
		private Dictionary<string, QuestInstance> quests = new Dictionary<string, QuestInstance>();

		/// <inheritdoc />
		public Dictionary<string, QuestInstance> Quests
		{
			get { return quests; }
		}

		/// <summary>
		/// Resets quest state on the server or client.
		/// </summary>
		/// <param name="asServer">Whether this reset is on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			quests.Clear();
		}

		/// <summary>
		/// Server: the opening quest log, which the login sync used to send. The character forwards its server start, after
		/// this part's own system has started; a database load that lands after it writes through <see cref="SetQuest"/>.
		/// </summary>
		public override void OnStartServer()
		{
			foreach (QuestInstance quest in quests.Values)
			{
				WriteQuest(quest);
			}
		}

		/// <inheritdoc />
		public void WriteQuest(QuestInstance quest)
		{
			QuestControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || quest == null || quest.Template == null)
			{
				return;
			}
			int templateID = quest.Template.ID;
			component.Quests[templateID] = (byte)quest.Status;
			for (int i = 0; i < quest.Objectives.Count; i++)
			{
				component.ObjectiveValues[QuestControllerComponent.GetObjectiveKey(templateID, i)] = quest.Objectives[i].CurrentValue;
			}
		}

		/// <inheritdoc />
		public void WriteQuestRemoved(QuestTemplate template)
		{
			QuestControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || template == null)
			{
				return;
			}
			component.Quests.Remove(template.ID);
			int objectiveCount = template.Objectives != null ? template.Objectives.Count : 0;
			for (int i = 0; i < objectiveCount; i++)
			{
				component.ObjectiveValues.Remove(QuestControllerComponent.GetObjectiveKey(template.ID, i));
			}
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reads the quest log at once: its values arrive
		/// before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadQuests();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// The owner's client takes the quest log as it arrives: the whole log on a spawn, or the quests the server changed or
		/// removed. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the server's own
		/// dictionary is the log a host keeps, so a host reads nothing back.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			ReadQuests();
		}

		/// <summary>
		/// Installs every quest the component carries (<see cref="SetQuest"/>, as each update message did) and drops the ones
		/// it no longer carries, as the removal message did.
		/// </summary>
		private void ReadQuests()
		{
			QuestControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			foreach (KeyValuePair<int, byte> entry in component.Quests)
			{
				QuestTemplate template = QuestTemplate.Get<QuestTemplate>(entry.Key);
				if (template == null)
				{
					continue;
				}
				int objectiveCount = template.Objectives != null ? template.Objectives.Count : 0;
				long[] objectiveValues = new long[objectiveCount];
				for (int i = 0; i < objectiveCount; i++)
				{
					component.ObjectiveValues.TryGetValue(QuestControllerComponent.GetObjectiveKey(entry.Key, i), out objectiveValues[i]);
				}
				SetQuest(template, (QuestStatus)entry.Value, objectiveValues);
			}

			List<string> removedQuests = null;
			foreach (KeyValuePair<string, QuestInstance> quest in quests)
			{
				if (quest.Value.Template == null || !component.Quests.ContainsKey(quest.Value.Template.ID))
				{
					removedQuests ??= new List<string>();
					removedQuests.Add(quest.Key);
				}
			}
			if (removedQuests != null)
			{
				foreach (string questName in removedQuests)
				{
					quests.Remove(questName);
				}
			}
		}

#if !UNITY_SERVER
		/// <summary>
		/// Sends a quest accept request to the server for the given quest at the given interactable.
		/// </summary>
		public void RequestAcceptQuest(int templateID, long interactableID)
		{
			if (NetworkManager != null && NetworkManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
			{
				serverConnection.SendMessage(Channel.Reliable, new QuestAcceptBroadcast()
				{
					InteractableID = interactableID,
					TemplateID = templateID,
				});
			}
		}

		/// <summary>
		/// Sends a quest turn-in request to the server for the given quest at the given interactable.
		/// </summary>
		public void RequestTurnInQuest(int templateID, long interactableID)
		{
			if (NetworkManager != null && NetworkManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
			{
				serverConnection.SendMessage(Channel.Reliable, new QuestTurnInBroadcast()
				{
					InteractableID = interactableID,
					TemplateID = templateID,
				});
			}
		}

		/// <summary>
		/// Sends a quest abandon request to the server for the given quest.
		/// </summary>
		public void RequestAbandonQuest(int templateID)
		{
			if (NetworkManager != null && NetworkManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
			{
				serverConnection.SendMessage(Channel.Reliable, new QuestAbandonBroadcast()
				{
					TemplateID = templateID,
				});
			}
		}
#endif

		/// <inheritdoc />
		public bool TryGetQuest(string name, out QuestInstance quest)
		{
			return quests.TryGetValue(name, out quest);
		}

		/// <inheritdoc />
		public void Acquire(QuestTemplate template)
		{
			if (template == null)
			{
				return;
			}

			if (quests.ContainsKey(template.Name))
			{
				return;
			}

			QuestEventDispatch.Raise(IQuestController.OnQuestAccepted, Character, template, QuestEventDispatch.Reporter);
		}

		/// <inheritdoc />
		public void AdvanceObjective(string questName, int objectiveIndex, long amount)
		{
			if (!quests.TryGetValue(questName, out QuestInstance quest))
			{
				return;
			}
			if (quest.Status != QuestStatus.Active)
			{
				return;
			}
			if (objectiveIndex < 0 || objectiveIndex >= quest.Objectives.Count)
			{
				return;
			}
			if (quest.Objectives[objectiveIndex].IsComplete)
			{
				return;
			}

			QuestEventDispatch.Raise(IQuestController.OnObjectiveUpdated, Character, questName, objectiveIndex, amount, QuestEventDispatch.Reporter);
		}

		/// <inheritdoc />
		public bool TryCompleteQuest(string questName)
		{
			if (!quests.TryGetValue(questName, out QuestInstance quest))
			{
				return false;
			}
			if (quest.Status != QuestStatus.Active)
			{
				return false;
			}
			if (!quest.AreAllObjectivesComplete())
			{
				return false;
			}

			QuestEventDispatch.Raise(IQuestController.OnQuestComplete, Character, questName, QuestEventDispatch.Reporter);
			return true;
		}

		/// <inheritdoc />
		public bool TurnInQuest(string questName)
		{
			if (!quests.TryGetValue(questName, out QuestInstance quest))
			{
				return false;
			}
			if (quest.Status != QuestStatus.Complete)
			{
				return false;
			}

			QuestEventDispatch.Raise(IQuestController.OnQuestTurnedIn, Character, questName, QuestEventDispatch.Reporter);
			return true;
		}

		/// <inheritdoc />
		public bool FailQuest(string questName)
		{
			if (!quests.TryGetValue(questName, out QuestInstance quest))
			{
				return false;
			}
			if (quest.Status != QuestStatus.Active)
			{
				return false;
			}

			QuestEventDispatch.Raise(IQuestController.OnQuestFailed, Character, questName, QuestEventDispatch.Reporter);
			return true;
		}

		/// <inheritdoc />
		public bool AbandonQuest(string questName)
		{
			if (!quests.TryGetValue(questName, out QuestInstance quest))
			{
				return false;
			}

			QuestEventDispatch.Raise(IQuestController.OnQuestAbandoned, Character, questName, QuestEventDispatch.Reporter);
			return true;
		}

		/// <inheritdoc />
		public void SetQuest(QuestTemplate template, QuestStatus status, long[] objectiveValues)
		{
			if (template == null)
			{
				return;
			}

			string questName = template.Name;
			if (quests.TryGetValue(questName, out QuestInstance existing))
			{
				existing.TrySetStatus(status);
				for (int i = 0; i < existing.Objectives.Count; i++)
				{
					long value = (objectiveValues != null && i < objectiveValues.Length) ? objectiveValues[i] : 0;
					existing.Objectives[i].SetValue(value);
				}
			}
			else
			{
				QuestInstance instance = new QuestInstance(template, status, objectiveValues);
				quests.Add(questName, instance);
			}

			// The database load: the owner gets what was installed.
			if (quests.TryGetValue(questName, out QuestInstance quest))
			{
				WriteQuest(quest);
			}
		}
	}

	/// <summary>
	/// A character's quest log (<see cref="QuestController"/>): what the quest update, update-multiple and remove messages
	/// carried. The server writes it; only the owner receives it.
	/// </summary>
	/// <remarks>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class QuestControllerComponent : NetworkComponent, ICollectionWriteValidator<NetworkDictionaryMember<int, byte>, Dictionary<int, byte>>, ICollectionWriteValidator<NetworkDictionaryMember<long, long>, Dictionary<long, long>>
	{
		/// <summary>Each quest's <see cref="QuestStatus"/>, keyed by the CachedScriptableObject ID of its QuestTemplate.</summary>
		public readonly NetworkDictionaryMember<int, byte> Quests = new();

		/// <summary>Each objective's progress value, keyed by <see cref="GetObjectiveKey"/> (template ID and objective index).</summary>
		public readonly NetworkDictionaryMember<long, long> ObjectiveValues = new();

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <summary>The key of one objective of one quest in <see cref="ObjectiveValues"/>: the template ID high, the objective index low.</summary>
		public static long GetObjectiveKey(int templateID, int objectiveIndex) => ((long)templateID << 32) | (uint)objectiveIndex;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<int, byte> networkMember, Dictionary<int, byte> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<long, long> networkMember, Dictionary<long, long> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}