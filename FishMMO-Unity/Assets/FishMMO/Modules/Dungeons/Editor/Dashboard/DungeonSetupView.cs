#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What dungeons need before they can be built, what of it is missing, and a button for each.</summary>
	public sealed class DungeonSetupView : VisualElement
	{
		private readonly DungeonsPage page;
		private readonly DungeonSetup setup;
		private readonly ScrollView steps;

		public DungeonSetupView(DungeonsPage page)
		{
			this.page = page;
			AddToClassList("dungeons-columns");
			setup = page.Services.Setup(page.Services.Tools);
			steps = Scroll(this, "dungeons-detail");
			Refresh();
		}

		/// <summary>Looks again at what is there.</summary>
		public void Refresh()
		{
			steps.Clear();
			int next = setup.Next();
			Text(steps, next < 0 ? "Everything is ready" : "Something is missing", "dungeons-detail__title");
			Text(steps, next < 0
				? "Dungeons can be built. Come back here after the lists of kits or lands were changed."
				: "These are made once and used by every dungeon. Each step needs the ones above it.", "dungeons-detail__about");
			Button all = Press(steps, next < 0 ? "Nothing to make" : "Make everything that is missing", "Goes through the steps in order and stops at the first that fails.", () => Run(-1));
			all.AddToClassList("dungeons-go");
			all.AddToClassList("dungeons-setup__all");
			all.SetEnabled(next >= 0);

			for (int i = 0; i < setup.Steps.Count; i++)
			{
				int at = i;
				DungeonSetupStep step = setup.Steps[i];
				DungeonSetupState now = step.Look();
				string why = setup.WhyNot(i);
				VisualElement card = Box(steps, "dungeons-preset");
				VisualElement dot = Box(card, "dungeons-dot");
				dot.EnableInClassList("dungeons-dot--built", now.Done);
				dot.EnableInClassList("dungeons-dot--changed", !now.Done && step.Optional);
				dot.EnableInClassList("dungeons-dot--gone", !now.Done && !step.Optional);
				VisualElement words = Box(card, "dungeons-preset__words");
				Text(words, step.Name + (step.Optional ? "  (can be left out)" : string.Empty), "dungeons-preset__name");
				Text(words, step.About, "dungeons-preset__about");
				Label state = Text(words, now.Words + (!now.Done && why != null ? " " + why : string.Empty), "dungeons-small");
				state.EnableInClassList("dungeons-small--warn", !now.Done && !step.Optional);
				if (step.Button != null)
				{
					Button make = Press(card, now.Done ? "Make again" : step.Button, why ?? "Brings it up to date.", () => Run(at));
					make.AddToClassList("dungeons-preset__make");
					make.EnableInClassList("dungeons-go", i == next);
					make.SetEnabled(why == null);
				}
			}
		}

		/// <summary>Makes the kits, as their step's button does.</summary>
		internal void MakeKits()
		{
			for (int i = 0; i < setup.Steps.Count; i++)
			{
				if (setup.Steps[i].Name == DungeonSetup.Kits)
				{
					Run(i);
					return;
				}
			}
		}

		private void Run(int step)
		{
			var notes = new List<string>();
			string problem;
			try
			{
				Func<string, float, bool> progress = (words, done) => !EditorUtility.DisplayCancelableProgressBar("Setting up dungeons", words, done);
				problem = step < 0 ? setup.MakeAll(progress, notes) : setup.Make(step, progress, notes);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			Refresh();
			page.LookForPieces();
			page.KitChanged();
			page.Say(problem == null ? "dungeons-notice--good" : "dungeons-notice--bad", problem ?? (step < 0 ? "Everything is there now." : $"{setup.Steps[step].Name}: done."), notes);
		}
	}
}
#endif
