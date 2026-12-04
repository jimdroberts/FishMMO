using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.AddressableAssets;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace FishMMO.Server.Implementation.World.SceneServer.Navigation
{
	/// <summary>
	/// The baked NavMesh of every world scene, by scene name.
	/// </summary>
	/// <remarks>
	/// <para>
	/// NavMeshes ship to the scene server only. A scene keeps its <c>NavMeshSurface</c> for authoring (the bake
	/// settings, the bake button, the editor's view of the mesh), but builds and play mode strip the surface, so
	/// the scene never carries its data. The data reaches the server through this catalogue instead: it is
	/// referenced by <see cref="NavMeshSystem"/>, and both, with every NavMesh asset, are explicit entries in the
	/// server-only addressables group that client builds drop.
	/// </para>
	/// <para>
	/// The editor keeps it in step: a scene's entry is written when it is saved with a baked surface, and when a
	/// generated scene is baked.
	/// </para>
	/// </remarks>
	public class SceneNavMeshCatalogue : ScriptableObject
	{
		/// <summary>One scene's NavMesh, and the pose its surface added it at.</summary>
		[Serializable]
		public class Entry
		{
			/// <summary>The world scene's name.</summary>
			public string SceneName;

			/// <summary>
			/// The scene's baked NavMesh, by Addressables reference rather than directly, so the server loads it only while the
			/// scene is loaded: a scene's NavMesh is loaded when that scene loads (<see cref="SceneNavMeshes.Add"/>) and released when it unloads.
			/// </summary>
			public AssetReferenceT<NavMeshData> DataReference;

			/// <summary>A NavMesh made at run time (tests, tools); used instead of <see cref="DataReference"/> when set.</summary>
			[NonSerialized]
			public NavMeshData RuntimeData;

			/// <summary>
			/// The NavMesh asset, for editor tools and tests: the run-time one when set, else (in the editor) the referenced
			/// asset. Setting a saved asset records its reference; setting a run-time one holds it in <see cref="RuntimeData"/>.
			/// In a build this reads only <see cref="RuntimeData"/>: the server loads the reference through
			/// <see cref="SceneNavMeshes"/>.
			/// </summary>
			public NavMeshData Data
			{
				get
				{
					if (RuntimeData != null)
					{
						return RuntimeData;
					}
#if UNITY_EDITOR
					return DataReference != null ? DataReference.editorAsset as NavMeshData : null;
#else
					return null;
#endif
				}
				set
				{
#if UNITY_EDITOR
					string path = value != null ? AssetDatabase.GetAssetPath(value) : null;
					if (!string.IsNullOrEmpty(path))
					{
						RuntimeData = null;
						DataReference = new AssetReferenceT<NavMeshData>(AssetDatabase.AssetPathToGUID(path));
						// A baked NavMesh is a sub-asset of its scene's BakedSceneData container: name it, or the reference
						// would resolve to the container.
						if (AssetDatabase.IsSubAsset(value))
						{
							DataReference.SetEditorSubObject(value);
						}
						return;
					}
#endif
					RuntimeData = value;
					if (value == null)
					{
						DataReference = null;
					}
				}
			}

			/// <summary>True when the entry names a NavMesh, loaded or by reference.</summary>
			public bool HasData => RuntimeData != null || (DataReference != null && DataReference.RuntimeKeyIsValid());

			/// <summary>Where the surface stood: a surface adds its data at its own transform.</summary>
			public Vector3 Position;

			/// <summary>The surface's rotation.</summary>
			public Quaternion Rotation = Quaternion.identity;
		}

		/// <summary>One entry per world scene with a NavMesh.</summary>
		public List<Entry> Entries = new List<Entry>();

		/// <summary>Entries by scene name, built on first lookup.</summary>
		[NonSerialized]
		private Dictionary<string, Entry> byScene;

		/// <summary>The NavMesh baked for <paramref name="sceneName"/>, if there is one.</summary>
		public bool TryGet(string sceneName, out Entry entry)
		{
			entry = null;
			if (string.IsNullOrEmpty(sceneName))
			{
				return false;
			}
			if (byScene == null)
			{
				byScene = new Dictionary<string, Entry>(Entries.Count);
				for (int i = 0; i < Entries.Count; ++i)
				{
					Entry candidate = Entries[i];
					if (candidate != null && candidate.HasData && !string.IsNullOrEmpty(candidate.SceneName))
					{
						byScene[candidate.SceneName] = candidate;
					}
				}
			}
			return byScene.TryGetValue(sceneName, out entry);
		}

		/// <summary>Drops the lookup after the entries change.</summary>
		public void Invalidate()
		{
			byScene = null;
		}

		private void OnValidate()
		{
			Invalidate();
		}
	}
}
