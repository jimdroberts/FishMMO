using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using FishMMO.Shared.CustomBuildTool.Core;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Which generated biome meshes a server build keeps: the ones something collides with, found in prefab and scene text.
	/// </summary>
	public class ServerCollisionMeshesTests
	{
		private const string ColliderMesh = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
		private const string RendererMesh = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
		private const string OverriddenMesh = "cccccccccccccccccccccccccccccccc";

		private const string Prefab =
			"%YAML 1.1\n" +
			"--- !u!33 &100\nMeshFilter:\n  m_ObjectHideFlags: 0\n  m_Mesh: {fileID: 4300000, guid: " + RendererMesh + ", type: 2}\n" +
			"--- !u!64 &200\nMeshCollider:\n  m_ObjectHideFlags: 0\n  m_Convex: 0\n  m_Mesh: {fileID: 4300000, guid: " + ColliderMesh + ", type: 2}\n" +
			"--- !u!1001 &300\nPrefabInstance:\n  m_Modification:\n    m_Modifications:\n" +
			"    - target: {fileID: 1, guid: dddddddddddddddddddddddddddddddd, type: 3}\n      propertyPath: m_Mesh\n      value: \n" +
			"      objectReference: {fileID: 4300000, guid: " + OverriddenMesh + ", type: 2}\n";

		[Test]
		public void ColliderMeshesAndOverridesAreKept_RendererMeshesAreNot()
		{
			var keep = new HashSet<string>();
			ServerCollisionMeshes.CollectFromYaml(Prefab, keep);
			Assert.That(keep, Does.Contain(ColliderMesh), "a MeshCollider's mesh is collision");
			Assert.That(keep, Does.Contain(OverriddenMesh), "an overridden mesh field is kept whatever it belongs to");
			Assert.That(keep, Does.Contain(ServerCollisionMeshes.KeyOf(ColliderMesh, 4300000)), "and that mesh of its file");
			Assert.That(keep, Has.No.Member(RendererMesh), "a MeshFilter's mesh alone is render-only");
		}

		[Test]
		public void OnlyGeneratedBiomeMeshesAreEverStripped()
		{
			Assert.That(ServerCollisionMeshes.IsStripped("Assets/Prefabs/Client/Models/HumanoidMale/HumanoidMale.fbx", new HashSet<string>()), Is.False,
				"a mesh outside the generated biome folder is never stripped by this rule");

			string folder = ServerCollisionMeshes.PayloadMeshFolder.TrimEnd('/');
			string sample = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.asset").Length > 0 ? Directory.GetFiles(folder, "*.asset")[0].Replace('\\', '/') : null : null;
			if (sample == null)
			{
				Assert.Ignore("No generated biome meshes in this checkout.");
			}
			string guid = AssetDatabase.AssetPathToGUID(sample);
			Assert.That(ServerCollisionMeshes.IsStripped(sample, new HashSet<string>()), Is.True, "nothing collides with it: stripped");
			Assert.That(ServerCollisionMeshes.IsStripped(sample, new HashSet<string> { guid }), Is.False, "something collides with it: kept");
		}

		/// <summary>The pieces of dungeons and buildings: what is drawn goes, what is solid stays, also where one file holds both.</summary>
		[Test]
		public void OfTheKitsOfDungeonsAndBuildings_OnlyWhatIsSolidStays()
		{
			HashSet<string> keep = ServerCollisionMeshes.Collect();
			int solid = 0, drawn = 0, looked = 0;
			foreach (string folder in ServerCollisionMeshes.KitFolders)
			{
				if (!Directory.Exists(folder))
				{
					continue;
				}
				string[] prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { folder.TrimEnd('/') });
				for (int i = 0; i < prefabs.Length; i += 1 + prefabs.Length / 300)
				{
					var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(prefabs[i]));
					looked++;
					foreach (MeshCollider collider in prefab.GetComponentsInChildren<MeshCollider>(true))
					{
						if (collider.sharedMesh != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(collider.sharedMesh, out string _, out long id))
						{
							Assert.That(ServerCollisionMeshes.IsStripped(AssetDatabase.GetAssetPath(collider.sharedMesh), id, keep), Is.False, $"{prefab.name} would be walked through");
							solid++;
						}
					}
					foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
					{
						if (filter.sharedMesh != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(filter.sharedMesh, out string _, out long id))
						{
							drawn += ServerCollisionMeshes.IsStripped(AssetDatabase.GetAssetPath(filter.sharedMesh), id, keep) ? 1 : 0;
						}
					}
				}
			}
			if (looked == 0)
			{
				Assert.Ignore("No generated kits in this checkout.");
			}
			Assert.That(drawn, Is.GreaterThan(looked), "the server would load what it never draws");
			Assert.That(solid, Is.GreaterThan(0));
		}

		[Test]
		public void TheProjectKeepSetHoldsTheTreeCollisionMeshes()
		{
			string folder = ServerCollisionMeshes.PayloadMeshFolder.TrimEnd('/');
			if (!Directory.Exists(folder))
			{
				Assert.Ignore("No generated biome meshes in this checkout.");
			}
			HashSet<string> keep = ServerCollisionMeshes.Collect();
			int collisionMeshes = 0, kept = 0;
			foreach (string path in Directory.GetFiles(folder, "*_Collision.asset"))
			{
				collisionMeshes++;
				if (keep.Contains(AssetDatabase.AssetPathToGUID(path.Replace('\\', '/'))))
				{
					kept++;
				}
			}
			Assert.That(collisionMeshes == 0 || kept > 0, Is.True, $"none of the {collisionMeshes} dedicated tree collision meshes is in the keep-set");
		}
	}
}
