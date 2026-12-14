using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A stand-in for a loaded world scene: a "Points of Interest" root with sites under it, registered under a made-up
	/// scene handle and name. Destroys what it made on <see cref="Dispose"/> and forgets the registries and the states.
	/// </summary>
	internal sealed class SettlementTestScene : System.IDisposable
	{
		public const int Handle = 870001;
		public const string Name = "Settlement Test Scene";

		private readonly List<GameObject> made = new List<GameObject>();

		public SettlementTestScene()
		{
			SettlementRegistry.Clear();
			CampRegistry.Clear();
			SettlementStates.ResetAll();
			Root = MakeRoot(SettlementRegistry.PointsOfInterestRootName);
		}

		/// <summary>The "Points of Interest" root.</summary>
		public GameObject Root { get; }

		/// <summary>A new root object (another root of the scene).</summary>
		public GameObject MakeRoot(string name)
		{
			var root = new GameObject(name);
			made.Add(root);
			return root;
		}

		/// <summary>A site under <paramref name="root"/> (the "Points of Interest" root when null).</summary>
		public ScenePointOfInterest Site(int id, POIType kind, string race, string name, Vector3 position, float radius, GameObject root = null)
		{
			var site = new GameObject(name);
			site.transform.SetParent((root != null ? root : Root).transform, false);
			site.transform.position = position;
			ScenePointOfInterest point = site.AddComponent<ScenePointOfInterest>();
			point.Id = id;
			point.Kind = kind;
			point.Race = race;
			point.PointName = name;
			point.Radius = radius;
			return point;
		}

		/// <summary>Registers every root made so far under <see cref="Handle"/> and <see cref="Name"/>.</summary>
		public void Register(int handle = Handle, string sceneName = Name)
		{
			SettlementRegistry.Register(handle, sceneName, made);
		}

		/// <summary>Registers the camps of every root made so far under <see cref="Handle"/> and <see cref="Name"/>.</summary>
		public void RegisterCamps(int handle = Handle, string sceneName = Name)
		{
			CampRegistry.Register(handle, sceneName, made);
		}

		public void Dispose()
		{
			foreach (GameObject go in made)
			{
				if (go != null)
				{
					Object.DestroyImmediate(go);
				}
			}
			made.Clear();
			SettlementRegistry.Clear();
			CampRegistry.Clear();
			SettlementStates.ResetAll();
		}
	}
}
