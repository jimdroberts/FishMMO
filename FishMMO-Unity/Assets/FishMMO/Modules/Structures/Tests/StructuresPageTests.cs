using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using FishMMO.Shared.Modular;
using FishMMO.Shared.Structures;
using FishMMO.Shared.Structures.Tools;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.UnitTests
{
	/// <summary>The dashboard page: it opens, with or without a kit, and shows the gallery and the choices.</summary>
	[TestFixture]
	public class StructuresPageTests
	{
		[Test]
		public void ThePage_OpensOnTheFirstPreset()
		{
			var page = new StructuresPage();
			Assert.IsNotNull(page.Session.Plan, "a house is planned at once");
			foreach (StructureType type in StructureTypes.All.Where(t => t.Family == "Houses"))
			{
				Assert.IsTrue(page.Query<Button>().ToList().Any(b => b.text == type.Name), $"{type.Name} is in the gallery");
			}
			foreach (StructureFamily family in StructureFamilies.All.Where(f => StructureTypes.All.Any(t => t.Family == f.Name)))
			{
				Assert.IsTrue(page.Query<Foldout>().ToList().Any(f => f.text.StartsWith(family.Name + " (")), $"{family.Name} is in the gallery");
			}
			foreach (string action in new[] { "Another One", "Surprise Me", "Start Over", "Bake", "Place in Scene" })
			{
				Assert.IsTrue(page.Query<Button>().ToList().Any(b => b.text == action), action);
			}
			Assert.Greater(page.Query<Slider>().ToList().Count, 1, "the choices are shown");
		}

		/// <summary>Opening another scene lets go of every asset only code holds, and the page's kits are held by code.</summary>
		[Test]
		public void AnotherScene_LeavesThePageItsKitsAndItsBuilding()
		{
			KitGenerator.Ensure();
			var page = new StructuresPage();
			StructureSession session = page.Session;
			session.Select(0);
			session.Move(new Vector3(0f, 0.1f, 0f));
			StructurePiece[] pieces = session.Pieces.ToArray();
			StructureKit before = session.Models.Kit;

			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			TestContext.WriteLine(before == null ? "The kits were let go of." : "The kits stayed.");

			CollectionAssert.AreEqual(pieces.Select(p => (p.Role, p.Position)), session.Pieces.Select(p => (p.Role, p.Position)), "the change made by hand is still there");
			Assert.IsTrue(session.Edited);
			Assert.Greater(Corners(session), 1000, "what stood there is drawn");
			session.Generate();
			Assert.Greater(session.Built.Pieces.Count, 50);
			Assert.Greater(Corners(session), 1000, "a new one is drawn");
			Assert.IsNotNull(session.Worn(session.Models.Meshes(session.Pieces[0], 0)[0].Materials[0]), "it has materials to wear");
		}

		private static int Corners(StructureSession session)
		{
			StructureLayout layout = StructureLayout.Of(session.Built, session.Models.Kits, Vector3.zero, session.Models.Model);
			var shape = new ModularShape(layout);
			for (IEnumerator<int> work = shape.BuildLook(); work.MoveNext();) { }
			int corners = shape.Meshes.Sum(drawn => drawn.Mesh.vertexCount);
			shape.Release();
			Object.DestroyImmediate(layout);
			return corners;
		}

		/// <summary>New scripts make a new page, which goes on with what the old one wrote down.</summary>
		[Test]
		public void ANewPage_GoesOnWithTheUnsavedBuilding()
		{
			var page = new StructuresPage();
			page.Session.Load(StructureTypes.Find("tower.round"));
			page.Session.NewSeed();
			page.Session.Select(0);
			page.Session.Move(new Vector3(0f, 0.1f, 0f));

			var next = new StructuresPage();
			next.Restore(page.Written());
			Assert.AreEqual(page.Session.Data.Spec.Type, next.Session.Data.Spec.Type);
			Assert.AreEqual(page.Session.Data.Spec.Seed, next.Session.Data.Spec.Seed);
			Assert.IsTrue(next.Session.Edited);
			CollectionAssert.AreEqual(page.Session.Pieces.Select(p => (p.Role, p.Variant, p.Position)), next.Session.Pieces.Select(p => (p.Role, p.Variant, p.Position)));
			next.Restore("");
			Assert.AreEqual("tower.round", next.Session.Data.Spec.Type, "nothing kept changes nothing");
		}

		[Test]
		public void EveryControl_SaysWhatItDoes()
		{
			var page = new StructuresPage();
			foreach (Button button in page.Query<Button>().ToList())
			{
				if (button.ClassListContains("structures-big") || button.ClassListContains("structures-preset")) Assert.IsNotEmpty(button.tooltip, button.text);
			}
		}

		[Test]
		public void ThePage_IsInTheWorldBuildingGroup()
		{
			DashboardFullPages.Register(StructuresPage.PageName, StructuresPage.PageGroup, StructuresPage.PageOrder, () => new VisualElement());
			Assert.IsTrue(DashboardFullPages.TryGet(StructuresPage.PageName, out DashboardFullPages.Page page));
			Assert.AreEqual("World Building", page.Group);
			Assert.AreEqual(20, page.Order);
			DashboardFullPages.Register(StructuresPage.PageName, StructuresPage.PageGroup, StructuresPage.PageOrder, () => new StructuresPage());
		}
	}
}
