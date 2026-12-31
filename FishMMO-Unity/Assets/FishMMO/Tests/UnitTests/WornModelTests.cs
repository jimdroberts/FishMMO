using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The bodies characters wear and what goes on them: a body gives up exactly the parts its armour covers, each race has
	/// its own head on the shared body, and every piece of an armour set follows the skeleton it is put on.
	/// </summary>
	[TestFixture]
	public class WornModelTests
	{
		private static readonly string[] Races = { "Human", "Elf", "Orc" };
		private static readonly CharacterGender[] Genders = { CharacterGender.Male, CharacterGender.Female };

		private readonly List<Object> made = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (Object o in made)
			{
				Object.DestroyImmediate(o);
			}
			made.Clear();
		}

		private static GameObject Body(string race, CharacterGender gender)
		{
			var template = AssetDatabase.LoadAssetAtPath<RaceTemplate>($"Assets/FishMMO/Templates/Entity/Races/Humanoid/{race}.asset");
			return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(template.GetModelReference(gender, 0).AssetGUID));
		}

		private static IEnumerable<TestCaseData> Bodies() => Races.SelectMany(race => Genders.Select(gender => new TestCaseData(race, gender)));

		private static HashSet<int> VerticesOf(BodyRegionMesh body, BodyRegion region)
		{
			BodyRegionMesh.Span span = body.Spans.Single(s => s.Region == region);
			int[] indices = body.Skin.sharedMesh.GetIndices(0);
			return new HashSet<int>(indices.Skip(span.Start).Take(span.Count));
		}

		[TestCaseSource(nameof(Bodies))]
		public void ABodyIsSortedIntoTheRegionsArmourCovers(string race, CharacterGender gender)
		{
			GameObject root = Object.Instantiate(Body(race, gender));
			made.Add(root);
			BodyRegionMesh body = root.GetComponentInChildren<BodyRegionMesh>();
			Assert.That(body, Is.Not.Null);
			Assert.That(body.Spans.Select(s => s.Region), Is.EquivalentTo(new[] { BodyRegion.Torso, BodyRegion.Arms, BodyRegion.Hands, BodyRegion.Legs, BodyRegion.Feet }));

			// Where the parts are on the standing body says the runs are the parts they claim to be.
			var baked = new Mesh();
			made.Add(baked);
			body.Skin.BakeMesh(baked, true);
			Vector3[] at = baked.vertices.Select(v => root.transform.InverseTransformPoint(body.transform.TransformPoint(v))).ToArray();
			float height = CharacterModelHeight(root);
			Assert.That(VerticesOf(body, BodyRegion.Feet).Max(v => at[v].y), Is.LessThan(height * 0.2f), "feet are at the bottom");
			Assert.That(VerticesOf(body, BodyRegion.Legs).Max(v => at[v].y), Is.LessThan(height * 0.62f), "legs are below the waist");
			Assert.That(VerticesOf(body, BodyRegion.Torso).Min(v => at[v].y), Is.GreaterThan(height * 0.35f), "the torso is above them");
			float hands = VerticesOf(body, BodyRegion.Hands).Min(v => Mathf.Abs(at[v].x)), torso = VerticesOf(body, BodyRegion.Torso).Max(v => Mathf.Abs(at[v].x));
			Assert.That(hands, Is.GreaterThan(torso), "the hands are further out than the torso, on both sides");
		}

		private static float CharacterModelHeight(GameObject root)
		{
			CharacterBody.RestExtent(root.transform, out float bottom, out float top);
			return top - bottom;
		}

		[Test]
		public void HidingARegionLeavesOutItsTrianglesAlone_AndGivesTheBodyBack()
		{
			GameObject root = Object.Instantiate(Body("Human", CharacterGender.Male));
			made.Add(root);
			BodyRegionMesh body = root.GetComponentInChildren<BodyRegionMesh>();
			Mesh whole = body.Skin.sharedMesh;
			Bounds bounds = body.Skin.localBounds;
			long all = whole.GetIndexCount(0);
			int Count(BodyRegion region) => body.Spans.Single(s => s.Region == region).Count;

			body.SetHidden(BodyRegionMesh.Bit(BodyRegion.Torso) | BodyRegionMesh.Bit(BodyRegion.Feet) | BodyRegionMesh.Bit(BodyRegion.Head));
			Assert.That(body.Skin.sharedMesh.GetIndexCount(0), Is.EqualTo(all - Count(BodyRegion.Torso) - Count(BodyRegion.Feet)));
			Assert.That(body.Skin.localBounds, Is.EqualTo(bounds), "it is culled as before");
			Mesh cut = body.Skin.sharedMesh;

			GameObject other = Object.Instantiate(Body("Human", CharacterGender.Male));
			made.Add(other);
			BodyRegionMesh second = other.GetComponentInChildren<BodyRegionMesh>();
			second.SetHidden(body.Hidden);
			Assert.That(second.Skin.sharedMesh, Is.SameAs(cut), "bodies dressed alike share one mesh");

			body.SetHidden(0);
			Assert.That(body.Skin.sharedMesh, Is.SameAs(whole));
		}

		[TestCaseSource(nameof(Bodies))]
		public void EveryRaceHasItsOwnLookOnTheSharedBody(string race, CharacterGender gender)
		{
			GameObject prefab = Body(race, gender);
			CharacterModel model = prefab.GetComponent<CharacterModel>();
			Assert.That(model.Gender, Is.EqualTo(gender));
			Assert.That(model.Look, Is.EqualTo(prefab.name), "a model is kept or replaced by its look");
			SkinnedMeshRenderer head = prefab.transform.Find(SkeletonBones.BodyHead).GetComponent<SkinnedMeshRenderer>();
			Assert.That(head.sharedMesh, Is.Not.Null);
			Assert.That(head.bones, Has.All.Not.Null);
			Assert.That(head.bones.All(bone => bone.IsChildOf(prefab.transform)), Is.True, "the head hangs on this body's own bones");
			if (race == "Human")
			{
				return;
			}
			GameObject human = Body("Human", gender);
			Assert.That(model.Animations, Is.SameAs(human.GetComponent<CharacterModel>().Animations));
			Assert.That(head.sharedMesh, Is.Not.SameAs(human.transform.Find(SkeletonBones.BodyHead).GetComponent<SkinnedMeshRenderer>().sharedMesh));
			Assert.That(head.sharedMesh.GetBlendShapeIndex("EarsTucked"), Is.GreaterThanOrEqualTo(0), "its ears go under a hood");
		}

		[TestCaseSource(nameof(Bodies))]
		public void ANewCharacterStartsDressed_InPiecesThatFollowItsBody(string race, CharacterGender gender)
		{
			var template = AssetDatabase.LoadAssetAtPath<RaceTemplate>($"Assets/FishMMO/Templates/Entity/Races/Humanoid/{race}.asset");
			var starting = template.StartingEquipment.OfType<ArmorTemplate>().Where(item => item.Slot <= ItemSlot.Feet).ToList();
			Assert.That(starting.Select(item => item.Slot), Is.EquivalentTo(new[] { ItemSlot.Chest, ItemSlot.Legs, ItemSlot.Feet }), "tunic, pants and shoes, nothing more");
			List<ArmorTemplate> worn = ClothSet();
			Assert.That(starting, Is.SubsetOf(worn));

			GameObject root = Object.Instantiate(Body(race, gender));
			made.Add(root);
			SkinnedMeshRenderer body = root.GetComponentInChildren<BodyRegionMesh>().Skin;
			// The same weapon in both hands: two objects of one name among the bones.
			foreach (string hand in SkeletonBones.HandBones)
			{
				new GameObject("Weapon").transform.SetParent(SkeletonBinder.GetBoneTransform(root.transform, hand), false);
			}
			foreach (ArmorTemplate item in worn)
			{
				var piece = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(item.GetEquipmentMesh(0)?.AssetGUID));
				Assert.That(piece, Is.Not.Null, $"{item.name} has a model");
				SkinnedMeshRenderer source = piece.GetComponentInChildren<SkinnedMeshRenderer>();
				if (gender == CharacterGender.Male)
				{
					Assert.That(WornModelImport.BindsLike(source, body, out float off, out string problem), Is.True, $"{piece.name}: {problem}, {off * 100f:F1} cm off");
				}
				var target = new GameObject(item.name).AddComponent<SkinnedMeshRenderer>();
				target.transform.SetParent(root.transform, false);
				Assert.That(EquipmentVisualAttach.AttachArmor(piece, target, root.transform), Is.True, item.name);
				Assert.That(target.bones.All(bone => bone != null && bone.IsChildOf(root.transform)), Is.True, $"{item.name} hangs on the wearer's own bones");
				Assert.That(target.sharedMaterial.GetTexture("_BaseMap"), Is.Not.Null, $"{item.name} has its picture");
				Assert.That(target.sharedMaterial.GetFloat("_Cull"), Is.EqualTo((float)UnityEngine.Rendering.CullMode.Off), $"{item.name} is open cloth: seen from inside as well");
			}
		}

		/// <summary>The whole ripped cloth set, of which a new character wears three pieces.</summary>
		private static List<ArmorTemplate> ClothSet() =>
			new[] { "Head/Ripped Cloth Hood", "Chest/Ripped Cloth Tunic", "Shoulders/Ripped Cloth Mantle", "Hands/Ripped Cloth Gloves", "Legs/Ripped Cloth Pants", "Feet/Ripped Cloth Shoes" }
				.Select(path => AssetDatabase.LoadAssetAtPath<ArmorTemplate>($"Assets/FishMMO/Modules/Items/Templates/{path}.asset")).ToList();

		private GameObject Dressed(string race, CharacterGender gender, CharacterFeatures features, out CharacterModel model, out List<SkinnedMeshRenderer> worn)
		{
			var template = AssetDatabase.LoadAssetAtPath<RaceTemplate>($"Assets/FishMMO/Templates/Entity/Races/Humanoid/{race}.asset");
			GameObject root = Object.Instantiate(Body(race, gender));
			made.Add(root);
			model = root.GetComponent<CharacterModel>();
			model.Shape(features, template);
			worn = new List<SkinnedMeshRenderer>();
			foreach (ArmorTemplate item in ClothSet())
			{
				var piece = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(item.GetEquipmentMesh(0).AssetGUID));
				var target = new GameObject(item.name).AddComponent<SkinnedMeshRenderer>();
				target.transform.SetParent(root.transform, false);
				Assert.That(EquipmentVisualAttach.AttachArmor(piece, target, root.transform), Is.True, item.name);
				worn.Add(target);
			}
			return root;
		}

		private static float Weight(SkinnedMeshRenderer part, string shape)
		{
			int at = part.sharedMesh.GetBlendShapeIndex(shape);
			Assert.That(at, Is.GreaterThanOrEqualTo(0), $"{part.name} ({part.sharedMesh.name}) has the shape {shape}");
			return part.GetBlendShapeWeight(at);
		}

		[TestCaseSource(nameof(Bodies))]
		public void OnePieceFitsEveryBody_ByItsShapes(string race, CharacterGender gender)
		{
			var features = new CharacterFeatures { [CharacterFeature.Weight] = 100, [CharacterFeature.Muscle] = 50, [CharacterFeature.Height] = 100 };
			Dressed(race, gender, features, out CharacterModel model, out List<SkinnedMeshRenderer> worn);
			SkinnedMeshRenderer body = model.GetComponentInChildren<BodyRegionMesh>().Skin;
			Assert.That(Weight(body, CharacterModel.Heavy), Is.EqualTo(100f));
			Assert.That(Weight(body, CharacterModel.Thin), Is.Zero);
			Assert.That(Weight(body, CharacterModel.Muscular), Is.EqualTo(50f));
			bool female = gender == CharacterGender.Female;
			foreach (SkinnedMeshRenderer piece in worn)
			{
				Assert.That(Weight(piece, EquipmentVisualAttach.FemaleShape), Is.EqualTo(female ? 100f : 0f), piece.name);
				Assert.That(Weight(piece, CharacterModel.Heavy), female ? Is.InRange(50f, 99f) : Is.EqualTo(100f), piece.name);
				Assert.That(Weight(piece, CharacterModel.Thin), Is.Zero, piece.name);
				Assert.That(Weight(piece, CharacterModel.Muscular), female ? Is.InRange(25f, 49f) : Is.EqualTo(50f), piece.name);
			}
		}

		// A material keeps its colours in another space: they come back a rounding off.
		private static void AssertColor(Color actual, Color expected, string what)
		{
			for (int i = 0; i < 4; i++)
			{
				Assert.That(actual[i], Is.EqualTo(expected[i]).Within(1e-3f), what);
			}
		}

		[TestCaseSource(nameof(Bodies))]
		public void AFaceAndASkinAreGiven_AndGivenBack(string race, CharacterGender gender)
		{
			var template = AssetDatabase.LoadAssetAtPath<RaceTemplate>($"Assets/FishMMO/Templates/Entity/Races/Humanoid/{race}.asset");
			GameObject root = Object.Instantiate(Body(race, gender));
			made.Add(root);
			var model = root.GetComponent<CharacterModel>();
			SkinnedMeshRenderer body = model.GetComponentInChildren<BodyRegionMesh>().Skin, head = root.transform.Find(SkeletonBones.BodyHead).GetComponent<SkinnedMeshRenderer>();
			Material bodySkin = body.sharedMaterial, headSkin = head.sharedMaterial;
			Vector3 size = root.transform.localScale;
			Color own = bodySkin.GetColor("_BaseColor");
			foreach (Material skin in new[] { bodySkin, headSkin })
			{
				Assert.That(skin.GetFloat("_FishSkin"), Is.EqualTo(1f), $"{skin.name} is skin");
				var picture = (Texture2D)skin.GetTexture("_BaseMap");
				Assert.That(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.HasAlphaChannel(picture.graphicsFormat), Is.True, $"{picture.name} says where its skin is");
			}

			var features = new CharacterFeatures();
			foreach (CharacterFeature feature in System.Enum.GetValues(typeof(CharacterFeature)))
			{
				features[feature] = 100;
			}
			model.Shape(features, template);
			Assert.That(root.transform.localScale.y, Is.EqualTo(size.y * template.Stature(100)).Within(1e-4f));
			foreach (string shape in CharacterModel.FaceShapes)
			{
				Assert.That(Weight(head, shape), Is.InRange(50f, 100f), shape);
			}
			Assert.That(body.sharedMaterial, Is.Not.SameAs(bodySkin));
			AssertColor(body.sharedMaterial.GetColor("_BaseColor"), own * template.SkinTones.Last(), "the body, still matched to the head");
			foreach (string build in new[] { CharacterModel.Thin, CharacterModel.Heavy, CharacterModel.Muscular })
			{
				Assert.That(Weight(head, build), Is.EqualTo(Weight(body, build)), "the neck is as thick on both sides of the join: " + build);
			}
			AssertColor(head.sharedMaterial.GetColor("_BaseColor"), template.SkinTones.Last(), "the face and the body are one colour");

			GameObject other = Object.Instantiate(Body(race, gender));
			made.Add(other);
			other.GetComponent<CharacterModel>().Shape(features, template);
			Assert.That(other.GetComponentInChildren<BodyRegionMesh>().Skin.sharedMaterial, Is.SameAs(body.sharedMaterial), "two of one colour share it");

			// A model kept in the pool for somebody else.
			model.Shape(default, template);
			Assert.That(root.transform.localScale.y, Is.EqualTo(size.y * template.Stature(0)).Within(1e-4f), "its race's own height");
			Assert.That(CharacterModel.FaceShapes.All(shape => Weight(head, shape) == 0f), Is.True);
			Assert.That(body.sharedMaterial, Is.SameAs(bodySkin));
			Assert.That(head.sharedMaterial, Is.SameAs(headSkin));
			Assert.That(bodySkin.GetColor("_BaseColor"), Is.EqualTo(own), "the material on disk is not touched");
		}
	}
}
