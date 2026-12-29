using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A plot, structures to build on it and somebody to build them, for the building tests. Everything it makes goes with it.
	/// </summary>
	public sealed class HousingTestPlot : IDisposable
	{
		/// <summary>The owner every plot is made with.</summary>
		public const long OwnerID = 42;

		private readonly List<Object> created = new List<Object>();
		private readonly List<PlotStructureTemplate> cached = new List<PlotStructureTemplate>();
		private readonly List<PlotFoundation> registered = new List<PlotFoundation>();

		/// <summary>A plot 20 by 20 m and 12 m high, whose object marks its middle and stands on its ground.</summary>
		public PlotFoundation Plot(Vector3 position, long plotID = 17, PlotState state = PlotState.Occupied, Dictionary<long, PlotPermission> grants = null)
		{
			var host = new GameObject("Test Plot");
			created.Add(host);
			host.transform.position = position;
			PlotFoundation plot = host.AddComponent<PlotFoundation>();
			Set(plot, "plotKey", "plot_" + plotID);
			Set(plot, "dimensions", new Vector2(20f, 20f));
			Set(plot, "height", 12f);
			plot.ApplyResolvedState(plotID, state.IsHeld() ? PlotOwner.ForCharacter(OwnerID) : PlotOwner.None, state, grants ?? new Dictionary<long, PlotPermission>());
			return plot;
		}

		/// <summary>Makes a plot one the server finds by its number, as a started one is.</summary>
		public PlotFoundation Register(PlotFoundation plot)
		{
			PlotFoundation.Registry.Register(plot);
			registered.Add(plot);
			return plot;
		}

		/// <summary>A structure 6 wide, 4 deep and 3 high unless told otherwise, with a box for a prefab, known by its ID.</summary>
		public PlotStructureTemplate Structure(string name, float width = 6f, float depth = 4f, float height = 3f, long price = 100)
		{
			var prefab = new GameObject(name + " Prefab");
			created.Add(prefab);
			prefab.AddComponent<BoxCollider>().size = new Vector3(width, height, depth);
			PlotStructureTemplate template = ScriptableObject.CreateInstance<PlotStructureTemplate>();
			created.Add(template);
			template.name = name + " Plot Structure";
			template.Prefab = prefab;
			template.Footprint = new Vector2(width, depth);
			template.Height = height;
			template.Price = price;
			template.AddToCache(template.name);
			cached.Add(template);
			return template;
		}

		/// <summary>Solid ground under a point, its top at the point's height.</summary>
		public GameObject Ground(Vector3 top, Vector3 size)
		{
			var ground = new GameObject("Test Ground");
			created.Add(ground);
			ground.transform.position = top + (Vector3.down * (size.y * 0.5f));
			ground.AddComponent<BoxCollider>().size = size;
			Physics.SyncTransforms();
			return ground;
		}

		/// <summary>A player who is nothing but a number and a place to stand.</summary>
		public IPlayerCharacter Player(long id, Vector3 position)
		{
			var body = new GameObject("Test Player");
			created.Add(body);
			body.transform.position = position;
			IPlayerCharacter player = DispatchProxy.Create<IPlayerCharacter, StandIn>();
			var standIn = (StandIn)(object)player;
			standIn.ID = id;
			standIn.Body = body.transform;
			return player;
		}

		/// <summary>One structure as the clients are sent it.</summary>
		public static HousingPlacedStructure Placed(long structureID, PlotStructureTemplate template, Vector3 local, float yaw = 0f)
		{
			return new HousingPlacedStructure { StructureID = structureID, TemplateID = template.ID, LocalPosition = local, Yaw = yaw };
		}

		private static void Set(PlotFoundation plot, string field, object value)
		{
			typeof(PlotFoundation).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(plot, value);
		}

		public void Dispose()
		{
			foreach (PlotFoundation plot in registered)
			{
				if (plot != null)
				{
					PlotFoundation.Registry.Unregister(plot);
				}
			}
			foreach (Object thing in created)
			{
				// Edit mode does not call OnDestroy on a component that never woke, so what a plot stood up is taken down here.
				if (thing is GameObject host && host != null && host.TryGetComponent(out PlotFoundation plot))
				{
					plot.ApplyStructures(Array.Empty<HousingPlacedStructure>());
				}
			}
			foreach (PlotStructureTemplate template in cached)
			{
				template.RemoveFromCache();
			}
			foreach (Object thing in created)
			{
				if (thing != null)
				{
					Object.DestroyImmediate(thing);
				}
			}
		}

		/// <summary>Answers for a player's ID and place, and has nothing else.</summary>
		public class StandIn : DispatchProxy
		{
			public long ID;
			public Transform Body;

			protected override object Invoke(MethodInfo targetMethod, object[] args)
			{
				switch (targetMethod.Name)
				{
					case "get_ID": return ID;
					case "get_Transform": return Body;
				}
				Type answer = targetMethod.ReturnType;
				return answer.IsValueType && answer != typeof(void) ? Activator.CreateInstance(answer) : null;
			}
		}
	}
}
