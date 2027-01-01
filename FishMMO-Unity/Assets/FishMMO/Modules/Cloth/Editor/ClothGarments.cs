using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>Cuts every garment there is (<see cref="ClothGarment"/>) to the two bodies.</summary>
	public static class ClothGarments
	{
		private const string ModelsFolder = "Assets/Prefabs/Client/Models";

		[DashboardTool(DashboardToolAttribute.Maintenance, "Cut Garments", Section = "Characters", Order = 5, Tooltip = "Cuts every garment under Assets/Prefabs/Client/Models/Armor that has a Garment asset beside its prefab: a cloak round both arms or down the back, a robe with a straight skirt. Run it after a garment's model, or anything it is worn over, was changed.")]
		public static void Cut()
		{
			int problems = CutAll();
			Debug.Log(problems == 0 ? "[Cloth] every garment is cut." : $"[Cloth] {problems} garments could not be cut.");
		}

		/// <summary>Cuts them all; how many could not be.</summary>
		public static int CutAll()
		{
			SkinnedMeshRenderer male = BodyOf(CharacterGender.Male), female = BodyOf(CharacterGender.Female);
			int problems = 0;
			foreach (ClothGarment garment in InOrder(All()))
			{
				string wrong = male != null && female != null ? garment.Make(male, female) : $"{garment.name}: there is no body to cut it to";
				if (wrong != null)
				{
					problems++;
					Debug.LogError($"[Cloth] {wrong}.");
				}
			}
			return problems;
		}

		internal static List<ClothGarment> All() => AssetDatabase.FindAssets($"t:{nameof(ClothGarment)}", new[] { ArmorSetImporter.SetsFolder })
			.Select(AssetDatabase.GUIDToAssetPath).Distinct().Select(AssetDatabase.LoadAssetAtPath<ClothGarment>).Where(g => g != null).OrderBy(g => g.name).ToList();

		/// <summary>What is worn beneath comes before what is worn over it, which is cut to it.</summary>
		internal static List<ClothGarment> InOrder(List<ClothGarment> garments)
		{
			var left = new List<ClothGarment>(garments);
			var order = new List<ClothGarment>();
			while (left.Count > 0)
			{
				// Two that lie over each other have no order: then as they come.
				ClothGarment next = left.FirstOrDefault(g => !left.Any(o => o != g && g.Under.Any(u => u != null && AssetDatabase.GetAssetPath(u) == o.PrefabPath))) ?? left[0];
				left.Remove(next);
				order.Add(next);
			}
			return order;
		}

		/// <summary>The body skin of a gender's plain model.</summary>
		internal static SkinnedMeshRenderer BodyOf(CharacterGender gender)
		{
			string name = gender == CharacterGender.Female ? "HumanoidFemale" : "HumanoidMale";
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/{name}/{name}.prefab");
			BodyRegionMesh region = prefab != null ? prefab.GetComponentInChildren<BodyRegionMesh>(true) : null;
			return region != null ? region.GetComponent<SkinnedMeshRenderer>() : null;
		}
	}
}
