using UnityEngine;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>What the tutorial adds to the client's other windows: the game menu's entries and the creation screen's box.</summary>
	public static class TutorialClient
	{
		public const string GuideEntryId = "tutorial.guide";
		public const string LeaveEntryId = "tutorial.leave";
		public const string ChoiceEntryId = "tutorial.choice";

		/// <summary>After the entries of the other modules.</summary>
		private const int Order = 900;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Install()
		{
			GameMenuEntries.Register(GuideEntryId, "Field Guide", Order, () =>
			{
				if (UIManager.TryGetTK(UITKTutorialWindow.ControlName, out UITKTutorialWindow window))
				{
					UIManager.Hide("UIMenu");
					window.OpenGuide();
				}
			});
			UITKCharacterCreate.OffersTutorial = race => TutorialTemplate.ForRace(race)?.HasScene ?? false;
		}

		/// <summary>The entries that are there only while they lead somewhere.</summary>
		public static void ShowMenuEntries(bool leave, bool choice)
		{
			Set(LeaveEntryId, "Leave Tutorial", Order + 1, leave, () =>
			{
				if (UIManager.TryGetTK(UITKTutorial.ControlName, out UITKTutorial tutorial))
				{
					UIManager.Hide("UIMenu");
					tutorial.AskToLeave();
				}
			});
			Set(ChoiceEntryId, "Starting Ability", Order + 2, choice, () =>
			{
				if (UIManager.TryGetTK(UITKTutorial.ControlName, out UITKTutorial tutorial) && tutorial.OwesChoice &&
					UIManager.TryGetTK(UITKTutorialWindow.ControlName, out UITKTutorialWindow window))
				{
					UIManager.Hide("UIMenu");
					window.OpenChoice(tutorial.Tutorial, tutorial.State == TutorialState.ChoiceOwed, asked: true);
				}
			});
		}

		private static void Set(string id, string label, int order, bool shown, System.Action onClick)
		{
			if (!shown)
			{
				GameMenuEntries.Unregister(id);
				return;
			}
			foreach (GameMenuEntries.Entry entry in GameMenuEntries.All)
			{
				if (entry.Id == id)
				{
					return;
				}
			}
			GameMenuEntries.Register(id, label, order, onClick);
		}
	}
}
