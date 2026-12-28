using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.NameGeneration;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.UnitTests.PointsOfInterest
{
	/// <summary>
	/// A laid piece's doors, rooms, lights and crystal are said by the source it is from. For the structure kit's own prefabs
	/// that must be, to the last bit, what a site used to read out of the kit's table by the prefab's name: a scene cut again
	/// comes out the same.
	/// </summary>
	[TestFixture]
	public class StructureFittingsTests
	{
		private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (UnityEngine.Object o in made)
			{
				UnityEngine.Object.DestroyImmediate(o);
			}
			made.Clear();
		}

		/// <summary>Every name a kit prefab can have, whether its art is made or not, and those of the prefabs there are.</summary>
		private static SortedSet<string> Names()
		{
			var names = new SortedSet<string>(StringComparer.Ordinal);
			var roofs = new List<StructureRoofPitch?> { null };
			foreach (StructureRoofPitch pitch in Enum.GetValues(typeof(StructureRoofPitch)))
			{
				roofs.Add(pitch);
			}
			foreach (StructurePiece piece in StructurePieces.All)
			{
				for (int variant = 0; variant < piece.Variants; variant++)
				{
					foreach (StructureFinish finish in Enum.GetValues(typeof(StructureFinish)))
					{
						foreach (StructureRoofPitch? roof in roofs)
						{
							names.Add(Path.GetFileName(StructurePieces.PrefabName(piece.Id, variant, finish, roof)));
						}
					}
				}
			}
			foreach (string guid in AssetDatabase.FindAssets(StructurePieces.Prefix + " t:Prefab"))
			{
				names.Add(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));
			}
			// What is no kit piece brings nothing along.
			names.Add("Structure_NoSuchPiece_0");
			names.Add("Tree_Oak_0");
			return names;
		}

		[Test]
		public void AKitPrefab_BringsWhatItsNameSaid()
		{
			var points = ScriptableObject.CreateInstance<ScenePointsOfInterest>();
			made.Add(points);
			var prefab = new GameObject();
			made.Add(prefab);
			var turn = Quaternion.Euler(0f, 37f, 0f);
			var scale = new Vector3(1.1f, 0.9f, 1.1f);
			var wrong = new List<string>();
			int names = 0, doors = 0, rooms = 0, emitters = 0, crystals = 0;
			foreach (string name in Names())
			{
				prefab.name = name;
				var at = new Vector3(10f + names % 97 * 3.7f, 2.5f, -20f - names % 89 * 4.3f);
				names++;
				points.Emitters = new List<SceneEmitter>();
				PointOfInterestSiteContext now = Site(points);
				now.AddProp(prefab, at, turn, scale);
				List<string> after = Read(now);

				points.Emitters = new List<SceneEmitter>();
				PointOfInterestSiteContext then = Site(points);
				AddByName(then, prefab, at, turn, scale);
				List<string> before = Read(then);

				doors += then.Doors.Count;
				rooms += then.Rooms.Count;
				emitters += points.Emitters.Count;
				crystals += then.Laid.Count - 1;
				if (!before.SequenceEqual(after))
				{
					wrong.Add($"{name}: {string.Join("; ", before.Except(after))} became {string.Join("; ", after.Except(before))}");
				}
			}
			TestContext.WriteLine($"{names} names: {doors} doors, {rooms} rooms, {emitters} lights, {crystals} crystals");
			Assert.IsEmpty(wrong, string.Join("\n", wrong.Take(20)));
			// The comparison is worth nothing if there was nothing to compare.
			Assert.Greater(doors, 0);
			Assert.Greater(rooms, 0);
			Assert.Greater(emitters, 0);
		}

		private static PointOfInterestSiteContext Site(ScenePointsOfInterest points)
		{
			return new PointOfInterestSiteContext
			{
				Record = new PointOfInterestRecord { Id = 0x1234ABCD, Kind = POIType.Town },
				Points = points,
				Palette = null,
				PostCrystal = BiomeCaveCrystalKind.Selenite,
				Notes = new List<string>(),
			};
		}

		/// <summary>How a site read a piece before the sources said it.</summary>
		private static void AddByName(PointOfInterestSiteContext site, GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale)
		{
			site.Laid.Add(new PointOfInterestSiteContext.PlacedProp { Prefab = prefab, Position = position, Rotation = rotation, Scale = scale });
			if (!StructurePieces.TryParsePrefab(prefab.name, out StructurePiece piece, out int variant, out _, out StructureRoofPitch? roof))
			{
				return;
			}
			IReadOnlyList<StructureDoor> doors = StructurePieces.DoorsOf(piece, variant);
			foreach (StructureDoor door in doors)
			{
				site.Doors.Add(new PointOfInterestSiteContext.PlacedDoor
				{
					Hinge = position + rotation * Vector3.Scale(door.Hinge, scale),
					Across = rotation * door.Across,
					Inward = rotation * door.Inward,
					Width = door.Width * Mathf.Abs(scale.x),
					Height = door.Height * Mathf.Abs(scale.y),
					Kind = door.Kind,
					Building = piece.Id,
					Scale = Mathf.Abs(scale.y),
					Motion = door.Motion,
					StartsOpen = door.StartsOpen,
					Base = position.y,
				});
			}
			foreach (StructureRoom room in StructurePieces.RoomsOf(piece, variant))
			{
				site.Rooms.Add(new PointOfInterestSiteContext.PlacedRoom
				{
					Room = room, Position = position, Rotation = rotation, Scale = Mathf.Abs(scale.y), Doors = doors, Building = piece.Id,
				});
			}
			bool socketed = StructurePieces.TryCrystalSocket(piece, variant, out Vector3 socket, out float crystalScale);
			foreach ((Vector3 at, SceneEmitterKind kind) in StructurePieces.EmittersOf(piece, variant, roof))
			{
				Vector3 world = position + rotation * Vector3.Scale(at, scale);
				uint seed = PointOfInterestPlanner.Hash(site.Record.Id, Mathf.RoundToInt(world.x * 10f), Mathf.RoundToInt(world.z * 10f), (int)kind);
				if (kind == SceneEmitterKind.Glow)
				{
					SceneGlowHue? own = StructurePieces.GlowHueOf(piece.Id);
					bool cradled = !own.HasValue && socketed;
					CaveMineral mineral = cradled ? ProceduralArtCatalogue.CaveMineralOf(site.PostCrystal) : default;
					seed = own.HasValue ? SceneGlow.WithHue(seed, own.Value) : SceneGlow.WithCrystalHue(seed, cradled ? mineral.LightHue : -1);
					seed = SceneGlow.WithFlicker(seed, cradled && mineral.Flickers);
				}
				else if (kind == SceneEmitterKind.Pyre)
				{
					StructurePieces.PyreLookOf(piece.Id, out bool atDusk, out bool blue);
					seed = ScenePyre.WithLook(seed, atDusk, blue);
				}
				site.Points.Emitters.Add(new SceneEmitter { Position = world, Kind = kind, Seed = seed });
			}
			if (socketed)
			{
				GameObject crystal = CaveArt.MineralPrefab(site.PostCrystal, unchecked((int)PointOfInterestPlanner.Hash(site.Record.Id,
					Mathf.RoundToInt(position.x * 10f), Mathf.RoundToInt(position.z * 10f), 0x5C)) & 0xFF, 0);
				if (crystal != null)
				{
					AddByName(site, crystal, position + rotation * Vector3.Scale(socket, scale), rotation, scale * crystalScale);
				}
			}
		}

		/// <summary>Everything a site knows of what was laid, in the order it came, every number in full.</summary>
		private static List<string> Read(PointOfInterestSiteContext site)
		{
			var lines = new List<string>();
			foreach (PointOfInterestSiteContext.PlacedProp p in site.Laid)
			{
				lines.Add($"laid {(p.Prefab != null ? p.Prefab.name : "-")} {Full(p.Position)} {Full(p.Rotation * Vector3.forward)} {Full(p.Scale)}");
			}
			foreach (PointOfInterestSiteContext.PlacedDoor d in site.Doors)
			{
				lines.Add($"door {d.Building} {d.Kind} {d.Motion} {d.StartsOpen} {Full(d.Hinge)} {Full(d.Across)} {Full(d.Inward)} {Full(d.Width)} {Full(d.Height)} {Full(d.Scale)} {Full(d.Base)}");
			}
			foreach (PointOfInterestSiteContext.PlacedRoom r in site.Rooms)
			{
				string doors = string.Join(",", r.Doors.Select(d => $"{Full(d.Hinge)} {Full(d.Across)} {Full(d.Inward)} {Full(d.Width)}"));
				lines.Add($"room {r.Building} {r.Room.Kind} {r.Room.Round} {Full(r.Room.Centre)} {Full(r.Room.Size.x)} {Full(r.Room.Size.y)} {Full(r.Room.Height)} {Full(r.Position)} {Full(r.Rotation * Vector3.forward)} {Full(r.Scale)} {r.Furnished} {r.Room.HasHearth} {Full(r.Room.HearthYaw)} {r.Room.Clear?.Length} [{doors}]");
			}
			foreach (SceneEmitter e in site.Points.Emitters)
			{
				lines.Add($"light {e.Kind} {e.Seed} {Full(e.Position)}");
			}
			return lines;
		}

		private static string Full(float value) => value.ToString("R", CultureInfo.InvariantCulture);
		private static string Full(Vector3 v) => $"({Full(v.x)} {Full(v.y)} {Full(v.z)})";
	}
}
