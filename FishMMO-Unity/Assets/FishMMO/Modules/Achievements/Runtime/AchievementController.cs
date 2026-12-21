using Nucleus.Components;
using Nucleus.Connections;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FishMMO.Shared.Core;

[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.AchievementController), typeof(FishMMO.Shared.Core.IPlayerCharacter))]

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls and tracks a character's achievements, including progress, tier, and event handling.
	/// </summary>
	/// <remarks>
	/// A <see cref="CharacterPart{TComponent}"/> of every player, added at wake by the Achievements module; no prefab
	/// carries it. The owner receives its achievements as the owner-only state of <see cref="AchievementControllerComponent"/>,
	/// which the server writes where <c>AchievementSystem</c> used to send them.
	/// </remarks>
	public class AchievementController : CharacterPart<AchievementControllerComponent>, IAchievementController
	{
		/// <summary>
		/// Internal dictionary mapping achievement template IDs to achievement progress.
		/// </summary>
		private Dictionary<int, Achievement> achievements = new Dictionary<int, Achievement>();

		/// <summary>
		/// Public accessor for the character's achievements.
		/// </summary>
		public Dictionary<int, Achievement> Achievements { get { return achievements; } }

		/// <summary>
		/// Resets the achievement state for this character, clearing all progress.
		/// </summary>
		/// <param name="asServer">Whether the reset is being performed on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			achievements.Clear();
		}

		/// <summary>
		/// Server: the opening achievements, which the login sync used to send. The character forwards its server start, after
		/// this part's own system has started; a database load that lands after it writes through <see cref="SetAchievement"/>.
		/// </summary>
		public override void OnStartServer()
		{
			foreach (Achievement achievement in achievements.Values)
			{
				WriteAchievement(achievement);
			}
		}

		/// <inheritdoc />
		public void WriteAchievement(Achievement achievement)
		{
			AchievementControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || achievement == null || achievement.Template == null)
			{
				return;
			}
			int templateID = achievement.Template.ID;
			component.CurrentTiers[templateID] = achievement.CurrentTier;
			component.CurrentValues[templateID] = achievement.CurrentValue;
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also installs the achievements at once: its values arrive
		/// before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadAchievements();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// The owner's client takes its achievements as they arrive: all of them on a spawn (<see cref="ulong.MaxValue"/>), which
		/// announces nothing, as the login load did not; or the ones the server changed, which announce every tier they newly
		/// complete, as the single live update did. Only what arrived from the wire is taken; a host keeps the server's own.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			if (memberFlags == ulong.MaxValue)
			{
				ReadAchievements();
				return;
			}
			AchievementControllerComponent component = base.Component;
			if ((memberFlags & (ulong)AchievementControllerComponent.AchievementControllerComponentFlags.CurrentTiers) != 0)
			{
				foreach (NetworkDictionaryChange<int, byte> change in component.CurrentTiers.Changes)
				{
					ApplyServerUpdate(change.Key, announceCompletions: true);
				}
			}
			if ((memberFlags & (ulong)AchievementControllerComponent.AchievementControllerComponentFlags.CurrentValues) != 0)
			{
				foreach (NetworkDictionaryChange<int, uint> change in component.CurrentValues.Changes)
				{
					ApplyServerUpdate(change.Key, announceCompletions: true);
				}
			}
		}

		/// <summary>Installs every achievement the component carries, announcing nothing.</summary>
		private void ReadAchievements()
		{
			AchievementControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			foreach (KeyValuePair<int, byte> entry in component.CurrentTiers)
			{
				ApplyServerUpdate(entry.Key, announceCompletions: false);
			}
		}

		/// <summary>
		/// Installs the server's value for one achievement and, when asked, raises
		/// <see cref="IAchievementController.OnCompleteAchievement"/> for every tier it newly completes.
		/// </summary>
		/// <remarks>
		/// Progress is counted on the server only (<c>AchievementIncrementAction</c> is server-gated), so
		/// the client's <see cref="Increment(AchievementTemplate, uint)"/> never runs and the completion
		/// event — which the achievement popup listens to — was never raised on a client. The tier the
		/// server reports is the authority; a rise from the tier held here is the completion. The server writes a tier change
		/// at once, while progress waits for its batch; the spawn's full state (every tier already earned) announces nothing.
		/// </remarks>
		private void ApplyServerUpdate(int templateID, bool announceCompletions)
		{
			AchievementControllerComponent component = base.Component;
			AchievementTemplate template = AchievementTemplate.Get<AchievementTemplate>(templateID);
			if (component == null || template == null ||
				!component.CurrentTiers.TryGetValue(templateID, out byte tier) ||
				!component.CurrentValues.TryGetValue(templateID, out uint value))
			{
				return;
			}

			byte previousTier = achievements.TryGetValue(template.ID, out Achievement existing) ? existing.CurrentTier : (byte)0;
			if (existing != null && existing.CurrentTier == tier && existing.CurrentValue == value)
			{
				return;
			}
			SetAchievement(template.ID, tier, value);

			if (!announceCompletions || tier <= previousTier || template.Tiers == null)
			{
				return;
			}
			int end = Math.Min(tier, template.Tiers.Count);
			for (int i = previousTier; i < end; ++i)
			{
				IAchievementController.OnCompleteAchievement?.Invoke(Character, template, template.Tiers[i]);
			}
		}

		/// <summary>
		/// Sets or updates the progress for a specific achievement, optionally skipping the update event.
		/// </summary>
		/// <param name="templateID">The template ID of the achievement.</param>
		/// <param name="tier">The current tier to set.</param>
		/// <param name="value">The current value to set.</param>
		/// <param name="skipEvent">If true, does not invoke the update event.</param>
		public void SetAchievement(int templateID, byte tier, uint value, bool skipEvent = false)
		{
			if (achievements.TryGetValue(templateID, out Achievement achievement))
			{
				achievement.CurrentTier = tier;
				achievement.CurrentValue = value;
			}
			else
			{
				achievements.Add(templateID, achievement = new Achievement(templateID, tier, value));
			}

			/* skipEvent doubles as "this is a restore". The load path installs rows the database
			 * already holds and stamps their versions afterwards; marking those dirty would rewrite
			 * every achievement a character has on the first save after every login. Anything
			 * else that sets a value is a change the database has not seen. */
			if (!skipEvent)
			{
				achievement.MarkChanged();
				IAchievementController.OnUpdateAchievement?.Invoke(Character, achievement);
			}
			//Log.Debug($"Achievement Template Set: {achievement.Template.ID}:{achievement.CurrentValue}");

			// The database load (and any other set on the server): the owner gets what was installed.
			WriteAchievement(achievement);
		}

		/// <summary>
		/// Attempts to retrieve an achievement by template ID.
		/// </summary>
		/// <param name="templateID">The template ID of the achievement.</param>
		/// <param name="achievement">The resulting achievement if found.</param>
		/// <returns>True if the achievement exists, false otherwise.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetAchievement(int templateID, out Achievement achievement)
		{
			return achievements.TryGetValue(templateID, out achievement);
		}

		/// <summary>
		/// Increments the progress of an achievement by a specified amount, handling tier advancement and rewards.
		/// </summary>
		/// <param name="template">The achievement template to increment.</param>
		/// <param name="amount">The amount to increment the achievement's value by.</param>
		public void Increment(AchievementTemplate template, uint amount)
		{
			if (template == null)
			{
				return;
			}

			Achievement achievement;
			if (!achievements.TryGetValue(template.ID, out achievement))
			{
				achievements.Add(template.ID, achievement = new Achievement(template.ID));
			}

			byte currentTier = achievement.CurrentTier;

			achievement.CurrentValue += amount;
			achievement.MarkChanged();

			List<AchievementTier> tiers = template.Tiers;
			if (tiers != null)
			{
				for (byte i = currentTier; i < tiers.Count; ++i)
				{
					AchievementTier tier = tiers[i];

					if (achievement.CurrentValue >= tier.Value)
					{
						// Client: Display a text message above the character's head showing the achievement.
						// Server: Provide rewards for completion.
						IAchievementController.OnCompleteAchievement?.Invoke(Character, achievement.Template, tier);

						achievement.CurrentTier = (byte)(i + 1);
					}
					else break;
				}
			}

			IAchievementController.OnUpdateAchievement?.Invoke(Character, achievement);
		}

		/// <summary>
		/// Increments the progress of an achievement by template ID, handling tier advancement and rewards.
		/// </summary>
		/// <param name="templateID">The template ID of the achievement.</param>
		/// <param name="amount">The amount to increment the achievement's value by.</param>
		public void Increment(int templateID, uint amount)
		{
			AchievementTemplate template = AchievementTemplate.Get<AchievementTemplate>(templateID);
			Increment(template, amount);
		}
	}

	/// <summary>
	/// A character's achievements (<see cref="AchievementController"/>): what the achievement update and update-multiple
	/// messages carried, keyed by the CachedScriptableObject ID of the AchievementTemplate. The server writes it; only the
	/// owner receives it.
	/// </summary>
	/// <remarks>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class AchievementControllerComponent : NetworkComponent, ICollectionWriteValidator<NetworkDictionaryMember<int, byte>, Dictionary<int, byte>>, ICollectionWriteValidator<NetworkDictionaryMember<int, uint>, Dictionary<int, uint>>
	{
		/// <summary>Each achievement's current tier.</summary>
		public readonly NetworkDictionaryMember<int, byte> CurrentTiers = new();

		/// <summary>Each achievement's current value.</summary>
		public readonly NetworkDictionaryMember<int, uint> CurrentValues = new();

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<int, byte> networkMember, Dictionary<int, byte> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<int, uint> networkMember, Dictionary<int, uint> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}