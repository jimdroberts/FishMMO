#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Bakes dungeons from the command line, with <c>-batchmode -executeMethod FishMMO.Shared.Dungeons.DungeonBatch.BakeProof</c>.
	/// </summary>
	/// <remarks>
	/// Environment: <c>FISHMMO_DUNGEON_NAME</c> (the scene's name; one that suits the place when unset), <c>_SEED</c> (the
	/// place's own when unset), <c>_EXTERIOR</c> (Planet, Canyon, Peaks, Valley, Custom, None; a comma list bakes one dungeon
	/// of each), <c>_HOST</c> (a world scene: its first free entrance is linked), <c>_ALL</c> (1 bakes a dungeon for every
	/// free entrance, of the host or with none of every world scene), <c>_AT</c> ("latitude,longitude" when there is no host),
	/// <c>_FITS</c> (metres: how tall a visitor its ways have room for), <c>_WISHES</c>
	/// ("land/ready-made dungeon;...": those, as the page makes them), <c>_RANDOM</c> (the name of a random dungeon: the one it
	/// turns into with <c>_SEED</c> is kept as a scene called <c>_NAME</c>), <c>_DETAILS</c> (1 rebuilds the world scene details at the end), <c>_OVER_HAND</c> (1 builds over one changed by hand). A new design is the dungeon of its entrance's land, as
	/// the Dungeons page makes it (<see cref="DungeonEntrancePick"/>). A line per dungeon starts "[Dungeon] BAKED" or
	/// "[Dungeon] FAILED"; "[Dungeon] VIEWS" gives an eye at each broken wall and room, as the scene performance probe takes them.
	/// Exits with 0 when every one was baked.
	/// </remarks>
	public static class DungeonBatch
	{
		public static void BakeProof()
		{
			int code = 1;
			try
			{
				code = Bake() ? 0 : 2;
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				Debug.Log($"[Dungeon] FAILED {e.GetType().Name}: {e.Message}");
			}
			EditorApplication.Exit(code);
		}

		private static string Env(string name, string fallback = null)
		{
			string value = Environment.GetEnvironmentVariable("FISHMMO_DUNGEON_" + name);
			return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
		}

		private static bool Bake()
		{
			string name = Env("NAME"), host = Env("HOST");
			long? seed = Env("SEED") is string number ? long.Parse(number, CultureInfo.InvariantCulture) : (long?)null;
			if (Env("ALL") == "1")
			{
				return BakeEvery(host);
			}
			if (Env("WISHES") is string wishes)
			{
				return BakeWishes(wishes);
			}
			if (Env("RANDOM") is string random)
			{
				return BakeKept(random, name);
			}
			string[] exteriors = Env("EXTERIOR", nameof(DungeonExterior.Planet)).Split(',');
			bool all = true;
			foreach (string asked in exteriors)
			{
				if (!Enum.TryParse(asked.Trim(), true, out DungeonExterior exterior))
				{
					Debug.Log($"[Dungeon] FAILED '{asked}' is no exterior.");
					all = false;
					continue;
				}
				string own = name != null && exteriors.Length > 1 ? $"{name} {exterior}" : name;
				DungeonDesign design = DesignFor(own, seed, exterior, host, out string problem);
				if (design == null)
				{
					Debug.Log($"[Dungeon] FAILED {problem}");
					all = false;
					continue;
				}
				all &= Bake(design, asked == exteriors[exteriors.Length - 1]);
			}
			return all;
		}

		/// <summary>A dungeon for every entrance nothing is behind yet, each of its own land. One that fails does not stop the others.</summary>
		private static bool BakeEvery(string host)
		{
			List<DungeonPlace> open = (host != null ? DungeonPlaces.EntrancesOf(host) : DungeonPlaces.Entrances()).FindAll(place => place.IsOpen);
			Debug.Log($"[Dungeon] {open.Count} free entrance(s) in {host ?? "all world scenes"}.");
			var services = new DungeonPageServices();
			var designs = new List<string>();
			bool all = true;
			foreach (DungeonPlace place in open)
			{
				var notes = new List<string>();
				DungeonDesign design = DungeonDesignLibrary.ForEntrance(place, services, notes);
				if (design == null)
				{
					Debug.Log($"[Dungeon] FAILED {place}: {string.Join(" ", notes)}");
					all = false;
					continue;
				}
				designs.Add(AssetDatabase.GetAssetPath(design));
			}
			for (int i = 0; i < designs.Count; i++)
			{
				// Baking opens scenes, which lets go of assets nothing holds.
				all &= Bake(AssetDatabase.LoadAssetAtPath<DungeonDesign>(designs[i]), i == designs.Count - 1);
			}
			return all;
		}

		/// <summary>New dungeons as the page's "New dungeon" makes them, from "land/ready-made dungeon" pairs. One that fails does not stop the others.</summary>
		private static bool BakeWishes(string wishes)
		{
			var services = new DungeonPageServices();
			var designs = new List<string>();
			bool all = true;
			foreach (string asked in wishes.Split(';'))
			{
				string[] parts = asked.Trim().Split('/');
				SuitePreset preset = parts.Length < 2 ? null : BiomeSuites.Find(parts[0])?.Presets.Find(p => p.Name == parts[1]);
				if (preset == null)
				{
					Debug.Log($"[Dungeon] FAILED '{asked}' is no ready-made dungeon.");
					all = false;
					continue;
				}
				string path = $"{DungeonDesignLibrary.Folder}/{preset.Name}.asset";
				if (AssetDatabase.LoadAssetAtPath<DungeonDesign>(path) != null)
				{
					// Made before: only built again.
					designs.Add(path);
					continue;
				}
				DungeonWish wish = DungeonWish.Of(parts[0], preset);
				wish.Place = DungeonMaker.FindPlace(parts[0], services, new DungeonPlace[0], out string why);
				var notes = new List<string>();
				DungeonDesign design = DungeonMaker.Make(wish, services, notes);
				DungeonDesignLibrary.Name(design, preset.Name);
				DungeonDesignLibrary.MatchFile(design);
				AssetDatabase.SaveAssetIfDirty(design);
				designs.Add(AssetDatabase.GetAssetPath(design));
				Debug.Log($"[Dungeon] MADE {preset.Name}: {DungeonMaker.Words(wish)} {why} {string.Join(" ", notes)}");
			}
			for (int i = 0; i < designs.Count; i++)
			{
				// Baking opens scenes, which lets go of assets nothing holds.
				all &= Bake(AssetDatabase.LoadAssetAtPath<DungeonDesign>(designs[i]), i == designs.Count - 1);
			}
			return all;
		}

		/// <summary>One of the dungeons a random one turns into, kept as the page's "Make this a scene" keeps it.</summary>
		private static bool BakeKept(string random, string name)
		{
			RandomDungeonDesign from = DungeonRandomLibrary.All().Find(design => DungeonRandomLibrary.Title(design) == random || design.SceneName == random);
			if (from == null || !ulong.TryParse(Env("SEED"), NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed))
			{
				Debug.Log(from == null ? $"[Dungeon] FAILED there is no random dungeon '{random}'." : "[Dungeon] FAILED the seed to keep has to be given.");
				return false;
			}
			var notes = new List<string>();
			string problem = DungeonFromRandom.Make(from, RandomDungeonCheck.Plan(from, seed), name, new DungeonPageServices(), notes, out DungeonDesign made);
			Debug.Log(problem != null ? $"[Dungeon] FAILED {problem}" : $"[Dungeon] KEPT '{made.SceneName}' of '{random}', seed {seed}: {AssetDatabase.GetAssetPath(made)} {string.Join(" ", notes)}");
			return problem == null && Bake(made, true);
		}

		private static bool Bake(DungeonDesign design, bool last)
		{
			string path = AssetDatabase.GetAssetPath(design), name = design.SceneName;
			if (Env("OVER_HAND") != "1" && DungeonHandwork.Loses(design) is string loses)
			{
				Debug.Log($"[Dungeon] FAILED {name}: {loses} FISHMMO_DUNGEON_OVER_HAND=1 builds it all the same.");
				return false;
			}
			DungeonBakeResult result = DungeonSceneBaker.Bake(design, (what, at) => Debug.Log($"[Dungeon] {at * 100f:0}% {what}"),
				new DungeonBakeOptions { RebuildSceneDetails = last && Env("DETAILS") == "1" });
			if (!result.Success)
			{
				Debug.Log($"[Dungeon] FAILED {name}: {result.Problem}\n{string.Join("\n", result.Notes)}");
				return false;
			}
			design = AssetDatabase.LoadAssetAtPath<DungeonDesign>(path);
			DungeonPlan plan = result.Plan;
			Debug.Log($"[Dungeon] BAKED '{design.SceneName}' in {result.Seconds:0} s: {result.ScenePath}, {design.Exterior}, seed {design.Seed}, {plan.Spaces.Count(s => s.IsRoom)} rooms, " +
				$"{plan.Vistas.Count} view(s), at {design.Latitude:0.0000}, {design.Longitude:0.0000} on {(design.Body != null ? design.Body.name : "nothing")}\n{string.Join("\n", result.Notes)}");
			Debug.Log($"[Dungeon] VIEWS {string.Join(";", Eyes(design, plan))}");
			return true;
		}

		/// <summary>The design of a name, made when there is none.</summary>
		private static DungeonDesign DesignFor(string name, long? seed, DungeonExterior exterior, string host, out string problem)
		{
			problem = null;
			DungeonDesign design = name == null ? null : DungeonPlaces.Designs().Find(d => d.SceneName == name);
			DungeonPlace place = design != null ? DungeonPlaces.Of(design) : null;
			if (host != null && (place == null || place.HostScene != host))
			{
				List<DungeonPlace> entrances = DungeonPlaces.EntrancesOf(host);
				place = entrances.Find(p => p.IsOpen);
				if (place == null)
				{
					problem = $"'{host}' has {entrances.Count} dungeon entrance(s), and none is free.";
					return null;
				}
			}
			else if (place == null)
			{
				string[] at = Env("AT", "24.4,120.6").Split(',');
				place = DungeonPlaces.Free(SceneWorldSystems.HomeWorld(), double.Parse(at[0], CultureInfo.InvariantCulture), double.Parse(at[1], CultureInfo.InvariantCulture));
			}
			if (design == null)
			{
				var notes = new List<string>();
				design = DungeonDesignLibrary.ForEntrance(place, new DungeonPageServices(), notes);
				if (design == null)
				{
					// Nothing says what land it is: a plain dungeon then.
					Debug.Log($"[Dungeon] {string.Join(" ", notes)}");
					design = DungeonDesignLibrary.Create();
				}
				DungeonDesignLibrary.Name(design, name ?? DungeonPlaces.SuggestName(place) ?? design.SceneName);
				DungeonDesignLibrary.MatchFile(design);
			}
			design.Seed = seed ?? design.Seed;
			if (Env("FITS") is string tall)
			{
				design.Settings.Fits = float.Parse(tall, CultureInfo.InvariantCulture);
			}
			design.Exterior = exterior;
			DungeonPlaces.Assign(design, place);
			EditorUtility.SetDirty(design);
			AssetDatabase.SaveAssetIfDirty(design);
			return design;
		}

		/// <summary>"x,y,z,yaw,pitch" for a player's eye a few steps inside each broken wall, looking out, then one outside looking back at the dungeon.</summary>
		private static List<string> Eyes(DungeonDesign design, DungeonPlan plan)
		{
			DungeonOutlook outlook = DungeonLand.Place(design, plan);
			var eyes = new List<string>();
			string Eye(Vector3 at, float yaw, float pitch) => string.Format(CultureInfo.InvariantCulture, "{0:0.0},{1:0.0},{2:0.0},{3:0},{4:0}", at.x, at.y, at.z, yaw, pitch);
			foreach (DungeonVista vista in plan.Vistas)
			{
				DungeonLand.ViewOf(outlook, vista, out Vector3 sill, out Vector3 outward, out _);
				eyes.Add(Eye(sill - outward * 2.5f + Vector3.up * 1.7f, Quaternion.LookRotation(outward).eulerAngles.y, 4f));
			}
			if (outlook.Gate != null)
			{
				// From the start room out through the entrance.
				Vector3 outward = Sides.Out(outlook.Gate.Value.Side);
				eyes.Add(Eye(outlook.World(outlook.Gate.Value.Sill) - outward * 3.5f * outlook.Scale + Vector3.up * 1.7f, Quaternion.LookRotation(outward).eulerAngles.y, 0f));
			}
			Bounds box = outlook.Bounds;
			foreach (float yaw in new[] { 45f, 225f })
			{
				Vector3 from = box.center - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (box.extents.magnitude + 150f) + Vector3.up * 60f;
				eyes.Add(Eye(from, yaw, 14f));
			}
			return eyes;
		}
	}
}
#endif
