#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: DashboardPage(FishMMO.Tutorials.TutorialDashboard.Page, Description = "The prologue each playable race can start with. The Tutorials entry lists them with their steps, words and starting abilities. Building writes the data of all of them again from code: changes made by hand to their steps are lost.")]

namespace FishMMO.Tutorials
{
	/// <summary>The dashboard's Tutorial group: the tutorials themselves, and the tools that build and check them.</summary>
	internal sealed class TutorialDashboard : IDashboardCategoryProvider
	{
		public const string Page = "Tutorial Tools";

		/// <inheritdoc />
		public int Order => 610;

		/// <inheritdoc />
		public void AddCategories(DashboardCategoryList list)
		{
			list.Add<TutorialTemplate>("Tutorials", "Tutorial", TutorialAssets.TemplateFolder, "FishMMO/Tutorial/Tutorial");
			list.AddToolPage(Page, "Tutorial");
		}

		[DashboardTool(Page, "Check Tutorials", Order = 20,
			Tooltip = "Whether every tutorial can be played from its first step to its last. Opens the scene of each, and logs what is wrong.")]
		public static void CheckAll()
		{
			var system = AssetDatabase.LoadAssetAtPath<TutorialSystem>(TutorialContent.SystemPath);
			int wrong = 0;
			foreach (TutorialTemplate tutorial in AssetDatabase.FindAssets("t:TutorialTemplate")
				.Select(guid => AssetDatabase.LoadAssetAtPath<TutorialTemplate>(AssetDatabase.GUIDToAssetPath(guid))))
			{
				List<string> problems = WithScene(tutorial, stage => TutorialCheck.Problems(tutorial, system, stage));
				wrong += problems.Count;
				Debug.Log(problems.Count == 0 ? $"[TutorialCheck] {tutorial.name}: nothing wrong." : "[TutorialCheck] " + string.Join("\n", problems), tutorial);
			}
			Debug.Log($"[TutorialCheck] {wrong} problems in all.");
		}

		/// <summary>Runs a check with the tutorial's scene open beside whatever is open now, and closes it again.</summary>
		private static List<string> WithScene(TutorialTemplate tutorial, System.Func<TutorialStage, List<string>> check)
		{
			if (!tutorial.HasScene)
			{
				return check(null);
			}
			string path = AssetDatabase.FindAssets($"\"{tutorial.SceneName}\" t:Scene").Select(AssetDatabase.GUIDToAssetPath)
				.FirstOrDefault(found => System.IO.Path.GetFileNameWithoutExtension(found) == tutorial.SceneName);
			if (path == null)
			{
				return new List<string>(check(null)) { $"{tutorial.name}: its scene '{tutorial.SceneName}' is missing." };
			}
			Scene scene = SceneManager.GetSceneByPath(path);
			bool open = scene.isLoaded;
			if (!open)
			{
				scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
			}
			try
			{
				TutorialStage stage = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<TutorialStage>(true)).FirstOrDefault(found => found != null);
				List<string> problems = check(stage);
				if (stage == null)
				{
					problems.Add($"{tutorial.name}: its scene has no TutorialStage.");
				}
				return problems;
			}
			finally
			{
				if (!open)
				{
					EditorSceneManager.CloseScene(scene, true);
				}
			}
		}
	}
}
#endif
