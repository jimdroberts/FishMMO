using System.IO;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The scene server runs the first prop chunk's path at start (<see cref="PropColliderStreamer.WarmUp"/>), so the first
	/// player does not pay for it; the warm-up leaves nothing behind.
	/// </summary>
	public class PropColliderWarmUpTests
	{
		[Test]
		public void TheWarmUp_LeavesNoObjectMeshOrColliderBehind()
		{
			int colliders = Resources.FindObjectsOfTypeAll<MeshCollider>().Length;
			int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
			int objects = Resources.FindObjectsOfTypeAll<GameObject>().Length;

			PropColliderStreamer.RunWarmUp();
			PropColliderStreamer.RunWarmUp();

			Assert.AreEqual(colliders, Resources.FindObjectsOfTypeAll<MeshCollider>().Length, "no mesh collider is left");
			Assert.AreEqual(meshes, Resources.FindObjectsOfTypeAll<Mesh>().Length, "no mesh is left");
			Assert.AreEqual(objects, Resources.FindObjectsOfTypeAll<GameObject>().Length, "no game object is left");
		}

		[Test]
		public void TheSceneServer_WarmsUpAtStart_BeforeItWaitsOnAnything()
		{
			string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets/FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.cs");
			Assert.IsTrue(ProjectFiles.Exists(path), $"SceneServerSystem.cs not found at {path}.");
			string source = ProjectFiles.ReadAllText(path);
			int start = source.IndexOf("InitializeOnceAsync(CancellationToken cancellationToken)", System.StringComparison.Ordinal);
			Assert.Greater(start, 0, "the scene server's start");
			int warm = source.IndexOf("PropColliderStreamer.WarmUp();", start, System.StringComparison.Ordinal);
			int firstWait = source.IndexOf("await ", start, System.StringComparison.Ordinal);
			Assert.Greater(warm, start, "the scene server warms the prop collision path up at start");
			Assert.Less(warm, firstWait, "on the main thread, before its first wait");
		}
	}
}
