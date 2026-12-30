#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Saves the sculpted skins of an authored dungeon as meshes beside its layout, for one whose caves should cost nothing
	/// when they are loaded. Without it they are made from the plan as the scene opens.
	/// </summary>
	public static class DungeonSculptBaker
	{
		/// <summary>Sculpts and saves all of a layout's skins, over those it had. Returns how many; with none, the saved ones are gone.</summary>
		public static int Bake(DungeonLayout layout, List<string> wrote = null)
		{
			string path = Forget(layout);
			var bake = ScriptableObject.CreateInstance<DungeonSculptBake>();
			bake.Stamp = DungeonSculptBake.StampOf(layout);
			var meshes = new List<Mesh>();
			if (layout.PlanBytes != null && layout.PlanBytes.Length > 0)
			{
				DungeonPlan plan = DungeonPlanCodec.Read(layout.PlanBytes);
				var on = new List<bool>();
				foreach (SculptLook look in layout.Sculpts)
				{
					on.Add(look.On);
				}
				DungeonSectors sectors = layout.Sectors;
				foreach (DungeonSpace space in plan.Spaces)
				{
					// What comes and goes in blocks is made where a player is: saved, it would be a download of a hundred megabytes.
					if (sectors.Cut(space.Id))
					{
						continue;
					}
					foreach (int kit in DungeonSculpt.Kits(plan, space.Id, on))
					{
						SculptSkin made = DungeonSculpt.Make(plan, space.Id, kit, layout.Sculpts[kit]), least = DungeonSculpt.Make(plan, space.Id, kit, layout.Sculpts[kit], SkinParts.Distant);
						string name = $"{space.Id} {kit}";
						bake.Skins.Add(new DungeonSculptBake.Skin { Space = space.Id, Kit = kit, Near = Seen(made.Near, name + " near", meshes), Far = Seen(made.Far, name + " far", meshes), Distant = Seen(least.Distant, name + " distant", meshes), Solid = Solid(made, name + " solid", meshes) });
					}
				}
			}
			if (bake.Skins.Count == 0)
			{
				Object.DestroyImmediate(bake);
				return 0;
			}
			AssetDatabase.CreateAsset(bake, path);
			foreach (Mesh mesh in meshes)
			{
				AssetDatabase.AddObjectToAsset(mesh, bake);
			}
			layout.Baked = bake;
			EditorUtility.SetDirty(bake);
			AssetDatabase.SaveAssetIfDirty(bake);
			AssetDatabase.SaveAssetIfDirty(layout);
			wrote?.Add(path);
			return bake.Skins.Count;
		}

		/// <summary>Takes away the skins a layout has saved, so it makes them as it loads. Returns where they are kept.</summary>
		public static string Forget(DungeonLayout layout)
		{
			string path = AssetDatabase.GetAssetPath(layout);
			if (string.IsNullOrEmpty(path))
			{
				throw new System.ArgumentException("Only a layout that is saved can have saved skins.", nameof(layout));
			}
			path = path.Substring(0, path.LastIndexOf('.')) + " Skins.asset";
			if (AssetDatabase.LoadAssetAtPath<DungeonSculptBake>(path) != null)
			{
				AssetDatabase.DeleteAsset(path);
			}
			if (!ReferenceEquals(layout.Baked, null))
			{
				layout.Baked = null;
				EditorUtility.SetDirty(layout);
				AssetDatabase.SaveAssetIfDirty(layout);
			}
			return path;
		}

		private static Mesh Seen(SculptMesh from, string name, List<Mesh> into)
		{
			Mesh mesh = New(name, from.Positions, into);
			mesh.SetNormals(from.Normals);
			mesh.SetTangents(from.Tangents);
			mesh.SetUVs(0, from.Uv);
			mesh.SetColors(System.Array.ConvertAll(from.Shade, light => new Color32(light, light, light, 255)));
			mesh.subMeshCount = from.Triangles.Length;
			for (int i = 0; i < from.Triangles.Length; i++)
			{
				mesh.SetTriangles(from.Triangles[i], i);
			}
			return mesh;
		}

		private static Mesh Solid(SculptSkin from, string name, List<Mesh> into)
		{
			Mesh mesh = New(name, from.SolidPositions, into);
			mesh.SetTriangles(from.SolidTriangles, 0);
			return mesh;
		}

		private static Mesh New(string name, Vector3[] positions, List<Mesh> into)
		{
			var mesh = new Mesh { name = name, indexFormat = positions.Length > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
			mesh.SetVertices(positions);
			into.Add(mesh);
			return mesh;
		}
	}
}
#endif
