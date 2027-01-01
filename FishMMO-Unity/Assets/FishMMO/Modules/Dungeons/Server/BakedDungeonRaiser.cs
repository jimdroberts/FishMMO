using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Collision;
using FishMMO.Logging;
using FishMMO.Shared.Modular;

namespace FishMMO.Server.Implementation.World.SceneServer.Dungeons
{
	/// <summary>
	/// Stands up what is solid of the very large buildings that were saved in a scene (<see cref="ModularBuilding.Rising"/>), a
	/// little every frame, and keeps their scene shut until characters can stand on all of it. A random dungeon's own run looks
	/// after that one.
	/// </summary>
	internal sealed class BakedDungeonRaiser
	{
		private sealed class Work
		{
			public Scene Scene;
			public SceneHandle Handle;
			public readonly List<ModularBuilding> Buildings = new List<ModularBuilding>();
			public double StartedAt, Longest;
		}

		private readonly List<Work> works = new List<Work>();

		/// <summary>Scenes being worked on.</summary>
		public int Count => works.Count;

		/// <summary>A scene was loaded: holds it shut if a building in it is still to be stood up.</summary>
		public void Open(Scene scene)
		{
			Work work = null;
			for (int i = ModularBuilding.Rising.Count - 1; i >= 0; i--)
			{
				ModularBuilding building = ModularBuilding.Rising[i];
				if (building == null || building.gameObject.scene != scene)
				{
					continue;
				}
				work ??= new Work { Scene = scene, Handle = scene.handle, StartedAt = Time.realtimeSinceStartupAsDouble };
				work.Buildings.Add(building);
				ModularBuilding.Rising.RemoveAt(i);
			}
			if (work != null)
			{
				SceneOpeningHolds.Hold(scene);
				works.Add(work);
			}
		}

		/// <summary>The scene was unloaded, finished or not.</summary>
		public void Close(SceneHandle handle)
		{
			for (int i = works.Count - 1; i >= 0; i--)
			{
				if (works[i].Handle == handle)
				{
					End(i);
				}
			}
		}

		public void Clear()
		{
			while (works.Count > 0)
			{
				End(works.Count - 1);
			}
		}

		private void End(int at)
		{
			SceneOpeningHolds.Release(works[at].Handle);
			works.RemoveAt(at);
		}

		/// <summary>One frame's work, on the oldest.</summary>
		public void Advance(double milliseconds)
		{
			if (works.Count == 0)
			{
				return;
			}
			Work work = works[0];
			double began = Time.realtimeSinceStartupAsDouble;
			try
			{
				if (!Step(work, milliseconds))
				{
					work.Longest = Math.Max(work.Longest, Time.realtimeSinceStartupAsDouble - began);
					return;
				}
				double now = Time.realtimeSinceStartupAsDouble;
				_ = Log.Info("BakedDungeonRaiser", $"{work.Scene.name}: {work.Buildings.Count} large building(s) stand after {now - work.StartedAt:0.00} s, never more than {Math.Max(work.Longest, now - began) * 1000.0:0.0} ms at one time.");
			}
			catch (Exception exception)
			{
				// Opened all the same: a scene that never opens keeps its players waiting for good.
				Log.Error("BakedDungeonRaiser", $"{work.Scene.name}: a large building could not be stood up: {exception}");
			}
			End(0);
		}

		private static bool Step(Work work, double milliseconds)
		{
			foreach (ModularBuilding building in work.Buildings)
			{
				if (building != null && !building.StandMore(milliseconds))
				{
					return false;
				}
			}
			if (!MotorCollisionWorlds.Gather(work.Scene, milliseconds))
			{
				return false;
			}
			foreach (ModularBuilding building in work.Buildings)
			{
				if (building != null)
				{
					building.Rest();
				}
			}
			return true;
		}
	}
}
