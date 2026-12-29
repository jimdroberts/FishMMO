using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;
using FishMMO.Shared.Structures;
using FishMMO.Shared.WorldDesign;
using StructurePiece = FishMMO.Shared.Structures.StructurePiece;
using StructureKit = FishMMO.Shared.Structures.StructureKit;
using KitSurface = FishMMO.Shared.Dungeons.KitSurface;

namespace FishMMO.UnitTests
{
	/// <summary>A dungeon's entrance out in the world: the same place always gets the same one, it is made of what is behind it, its opening is the arch inside, and it is as solid as it looks.</summary>
	public class DungeonEntranceFaceTests
	{
		/// <summary>A place no scene of the project has: nothing is known of it but its name.</summary>
		private const string Nowhere = "Somewhere";

		private static readonly EntranceGround[] Grounds = { EntranceGround.Hill, EntranceGround.Cliff, EntranceGround.None };

		/// <summary>One land of each kind that looks different.</summary>
		private static readonly string[] Lands = { "Swamp", "Desert", "Snow", "Forest", "Volcan", "Ocean" };

		public static IEnumerable<string> Types() => EntranceFaces.All.Select(face => face.Type);

		// ── The pick ──────────────────────────────────────────────────

		[Test]
		public void ASitesNumber_IsTheSameOnEveryMachine()
		{
			// Entrances that stand and dungeons that are made go by these numbers: another one would part them.
			Assert.AreEqual(574362296021UL, DungeonEntrancePick.SeedOf(Nowhere, "12"));
			Assert.AreEqual(262138951542UL, DungeonEntrancePick.SeedOf(Nowhere, "13"));
			Assert.AreEqual(DungeonEntrancePick.SeedOf(null, null), DungeonEntrancePick.SeedOf(string.Empty, string.Empty));
		}

		[Test]
		public void EveryBiome_HasADungeonAndAnEntranceForEveryGround_AndAlwaysTheSame()
		{
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				DungeonEntrancePick.Choice first = DungeonEntrancePick.For(suite.Biome, Nowhere, "12"), again = DungeonEntrancePick.For(suite.Biome, Nowhere, "12");
				Assert.IsNotNull(first, suite.Biome);
				Assert.IsNotNull(first.Preset, suite.Biome);
				Assert.AreEqual(suite.Biome, first.Biome);
				Assert.IsEmpty(first.Note, suite.Biome);
				Assert.IsNotNull(DungeonEntrancePick.RecipeOf(first.StartKit), $"{suite.Biome} starts in {first.StartKit}, which no recipe makes");
				Assert.AreEqual((first.Preset.Name, first.Seed, first.StartKit, first.Face, first.Scale), (again.Preset.Name, again.Seed, again.StartKit, again.Face, again.Scale), suite.Biome);
				List<string> suits = DungeonEntrancePick.Faces(first.StartKit).Select(face => face.type).ToList();
				foreach (EntranceGround ground in Grounds)
				{
					string type = DungeonEntrancePick.For(suite.Biome, Nowhere, "12", ground).Face;
					Assert.IsNotNull(type, $"{suite.Biome} has no entrance for {ground}");
					Assert.IsTrue(EntranceFaces.Find(type).Stands(ground), $"{type} does not stand on {ground}");
					CollectionAssert.Contains(suits, type, suite.Biome);
				}
			}
		}

		[Test]
		public void EveryKit_HasAnEntranceForEveryGround()
		{
			foreach (KitRecipe recipe in BiomeSuites.All.SelectMany(suite => suite.Recipes))
			{
				foreach (EntranceGround ground in Grounds)
				{
					string type = DungeonEntrancePick.FaceFor(recipe.Address, 7UL, ground);
					Assert.IsNotNull(type, $"{recipe.Id} on {ground}");
					Assert.AreEqual((byte)recipe.Form, (byte)EntranceFaces.Find(type).Form, $"{type} leads into {recipe.Id}");
				}
			}
		}

		[Test]
		public void DifferentSites_GetDifferentEntrances()
		{
			string biome = BiomeSuites.All.First(suite => suite.Biome.Contains("Forest")).Biome;
			int kinds = Enumerable.Range(0, 24).Select(site => DungeonEntrancePick.For(biome, Nowhere, site.ToString()).Face).Distinct().Count();
			Assert.GreaterOrEqual(kinds, 3, biome);
		}

		[Test]
		public void ABiomeWithoutDungeons_TakesAnother_AndSaysSo()
		{
			foreach (string biome in new[] { null, "No Such Biome" })
			{
				DungeonEntrancePick.Choice choice = DungeonEntrancePick.For(biome, Nowhere, "12");
				Assert.IsNotNull(choice?.Preset);
				Assert.IsNotNull(BiomeSuites.Find(choice.Biome));
				StringAssert.Contains(choice.Biome, choice.Note);
			}
		}

		[Test]
		public void NearABorder_TheOtherLandIsFoundDeeperIn_NeverAtTheDoor()
		{
			BiomeSuite own = BiomeSuites.All[0], other = BiomeSuites.All[1];
			for (int site = 0; site < 12; site++)
			{
				DungeonEntrancePick.Choice choice = DungeonEntrancePick.For(own.Biome, Nowhere, site.ToString(), null, new[] { other.Biome });
				if (choice.Neighbour.Length == 0)
				{
					continue;
				}
				Assert.AreEqual(other.Biome, choice.Neighbour);
				Assert.IsTrue(own.Recipes.Any(recipe => recipe.Address == choice.StartKit), $"the dungeon at site {site} starts in {choice.StartKit}");
			}
		}

		// ── Its shape ─────────────────────────────────────────────────

		[Test]
		public void TheOpening_IsTheArchInside()
		{
			Assert.AreEqual(DungeonMesher.ArchHalfWidth, EntranceFaces.OpenHalf);
			Assert.AreEqual(DungeonMesher.ArchSpring, EntranceFaces.Spring);
			Assert.AreEqual(DungeonMesher.ArchRise, EntranceFaces.Rise);
			Assert.AreEqual(KitShapes.ArchSides, EntranceFaces.ArchSides);
		}

		[TestCaseSource(nameof(Types))]
		public void AnEntrance_IsAsSolidAsItIsDrawn_AndLeavesTheArchOpen(string type)
		{
			EntranceFace face = EntranceFaces.Find(type);
			foreach (float scale in new[] { 1f, 1.6f, 2.4f, 3f })
			{
				EntranceFrame frame = face.Frame(scale);
				Assert.AreEqual(DungeonMesher.ArchHalfWidth * scale, frame.OpenHalf, 1e-4f);
				Assert.AreEqual((DungeonMesher.ArchSpring + DungeonMesher.ArchRise) * scale, frame.Spring + frame.Rise, 1e-4f);
				int at = 0;
				foreach (EntranceGround ground in Grounds.Where(face.Stands))
				{
					for (int seed = 1; seed <= 2; seed++)
					{
						var spec = new StructureSpec { Type = type, Seed = seed };
						spec.With("Size", scale);
						spec.With("Ground", at);
						StructureBuilt built = StructureGenerator.Make(spec);
						string which = $"{type} at {scale} against {ground}, seed {seed}";
						StructureReport report = StructureCheck.Run(built, Model);
						Assert.IsTrue(report.Good, $"{which}: {string.Join(" ", report.Problems)}");
						Assert.IsNull(InTheWay(built, frame, scale), $"{which}: something is drawn in the opening");
						Assert.Less(Gap(built, frame, scale), 0.005f, $"{which}: metres between the arch inside and the edge of the opening");
					}
					at++;
				}
			}
		}

		[TestCaseSource(nameof(Types))]
		public void AnEntrance_IsDrawnWithinTheRoomItAsksFor(string type)
		{
			EntranceFace face = EntranceFaces.Find(type);
			foreach (float scale in new[] { 1f, 1.6f, 2.4f, 3f })
			{
				int at = 0;
				foreach (EntranceGround ground in Grounds.Where(face.Stands))
				{
					EntranceFrame frame = face.Frame(scale, ground);
					for (int seed = 1; seed <= 3; seed++)
					{
						var spec = new StructureSpec { Type = type, Seed = seed };
						spec.With("Size", scale);
						spec.With("Ground", at);
						float side = 0f, front = 0f, rear = 0f;
						foreach (StructurePiece piece in StructureGenerator.Make(spec).Everything())
						{
							PieceModel model = Model(piece);
							if (model == null)
							{
								continue;
							}
							foreach (var part in model.Parts)
							{
								foreach (Vector3 own in part.Value.Positions)
								{
									Vector3 p = piece.ToBuilding(own);
									side = Mathf.Max(side, Mathf.Abs(p.x));
									front = Mathf.Max(front, p.z);
									rear = Mathf.Max(rear, -p.z);
								}
							}
						}
						string which = $"{type} at {scale} against {ground}, seed {seed}, metres";
						Assert.LessOrEqual(side, frame.Half + frame.Bed + 0.05f * scale, $"{which} to the side");
						Assert.LessOrEqual(front, frame.Front + 0.05f * scale, $"{which} in front");
						Assert.LessOrEqual(rear, frame.Rear + frame.Bed + 0.05f * scale, $"{which} behind");
					}
					at++;
				}
			}
		}

		/// <summary>A face is drawn from one side only: seen from its back it is a hole one looks through.</summary>
		[TestCaseSource(nameof(Types))]
		public void AnEntrance_ShowsNoFaceFromItsBack(string type)
		{
			const int columns = 40, rows = 28, eyes = 6;
			EntranceFace face = EntranceFaces.Find(type);
			int at = 0;
			foreach (EntranceGround ground in Grounds.Where(face.Stands))
			{
				var spec = new StructureSpec { Type = type, Seed = 1 };
				spec.With("Ground", at++);
				EntranceFrame frame = face.Frame(1f, ground);
				var corners = new List<Vector3>();
				foreach (StructurePiece piece in StructureGenerator.Make(spec).Everything())
				{
					// The coarsest look has the same faces and far fewer triangles.
					PieceModel model = BuiltinKit.Instance.Model(piece, 2);
					if (model != null)
					{
						corners.AddRange(model.Parts.Values.SelectMany(part => part.Triangles.Select(corner => piece.ToBuilding(part.Positions[corner]))));
					}
				}
				int seen = 0, holes = 0;
				var depth = new float[columns * rows];
				var back = new bool[columns * rows];
				for (int eye = 0; eye < eyes; eye++)
				{
					// What stands in a hill or a cliff is seen from the front.
					float yaw = ground == EntranceGround.None ? eye * 360f / eyes + 20f : -60f + eye * 120f / (eyes - 1);
					Quaternion view = Quaternion.Inverse(Quaternion.LookRotation(Quaternion.Euler(eye % 2 == 0 ? 12f : 38f, yaw + 180f, 0f) * Vector3.forward));
					Vector3 middle = new Vector3(0f, 3f, -frame.Rear * 0.4f);
					float wide = 1.2f * (frame.Half + frame.Rear) / columns;
					Array.Fill(depth, float.MaxValue);
					for (int i = 0; i < corners.Count; i += 3)
					{
						Vector3 a = view * (corners[i] - middle), b = view * (corners[i + 1] - middle), c = view * (corners[i + 2] - middle);
						// Clockwise on the screen is a front.
						float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
						if (Mathf.Abs(area) < 1e-5f)
						{
							continue;
						}
						int x0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.x, b.x, c.x) / wide + columns * 0.5f)), x1 = Mathf.Min(columns - 1, Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x) / wide + columns * 0.5f));
						int y0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.y, b.y, c.y) / wide + rows * 0.5f)), y1 = Mathf.Min(rows - 1, Mathf.FloorToInt(Mathf.Max(a.y, b.y, c.y) / wide + rows * 0.5f));
						for (int x = x0; x <= x1; x++)
						{
							for (int y = y0; y <= y1; y++)
							{
								float px = (x - columns * 0.5f) * wide, py = (y - rows * 0.5f) * wide;
								float u = ((px - a.x) * (c.y - a.y) - (py - a.y) * (c.x - a.x)) / area, v = ((b.x - a.x) * (py - a.y) - (b.y - a.y) * (px - a.x)) / area;
								float far = a.z + u * (b.z - a.z) + v * (c.z - a.z);
								if (u >= 0f && v >= 0f && u + v <= 1f && far < depth[y * columns + x])
								{
									depth[y * columns + x] = far;
									back[y * columns + x] = area > 0f;
								}
							}
						}
					}
					Quaternion world = Quaternion.Inverse(view);
					for (int i = 0; i < depth.Length; i++)
					{
						if (depth[i] == float.MaxValue)
						{
							continue;
						}
						Vector3 p = middle + world * new Vector3((i % columns - columns * 0.5f) * wide, (i / columns - rows * 0.5f) * wide, depth[i]), away = world * Vector3.forward;
						// The ground hides what is under it, but for what one sees down a pit; what shows through the arch lies behind the way in, which is not built here.
						Vector3 surface = p - away * (p.y / away.y);
						bool down = frame.Sunk && Mathf.Abs(surface.x) < frame.PitHalf && surface.z < 0f && surface.z > -frame.PitTo;
						Vector3 arch = p - away * ((p.z + frame.Into) / away.z);
						bool inside = p.z < -frame.Into + 0.05f && away.z < 0f && Mathf.Abs(arch.x) < frame.OpenHalf + 0.1f && arch.y < frame.Floor + frame.Spring + frame.Rise + 0.1f;
						if (p.y < 0f && !down || inside)
						{
							continue;
						}
						seen++;
						holes += back[i] ? 1 : 0;
					}
				}
				Assert.Greater(seen, 200, $"{type} against {ground}: how often it was looked at");
				Assert.LessOrEqual(holes, 0.005f * seen, $"{type} against {ground}: looks through a face from behind, of {seen}");
			}
		}

		private static PieceModel Model(StructurePiece piece) => BuiltinKit.Instance.Model(piece, 0);

		/// <summary>The middle of a triangle that is drawn inside the arch, a finger's breadth clear of its edge; null when it is open.</summary>
		private static Vector3? InTheWay(StructureBuilt built, in EntranceFrame frame, float scale)
		{
			foreach (StructurePiece piece in built.Pieces)
			{
				PieceModel model = Model(piece);
				if (model == null)
				{
					continue;
				}
				foreach (var part in model.Parts)
				{
					for (int i = 0; i < part.Value.Triangles.Count; i += 3)
					{
						Vector3 At(int corner) => piece.ToBuilding(part.Value.Positions[part.Value.Triangles[i + corner]]);
						Vector3 middle = (At(0) + At(1) + At(2)) / 3f;
						float x = Mathf.Abs(middle.x) / scale, y = (middle.y - frame.Floor) / scale, z = (middle.z + frame.Into) / scale;
						// Steps and sills are for the feet, and what hangs in front of the door is not in it.
						if (z < 0.02f || z > 0.9f || y < 0.15f || x >= DungeonMesher.ArchHalfWidth)
						{
							continue;
						}
						float over = x / DungeonMesher.ArchHalfWidth, top = DungeonMesher.ArchSpring + DungeonMesher.ArchRise * Mathf.Sqrt(1f - over * over);
						if (y < top - 0.12f && x < DungeonMesher.ArchHalfWidth - 0.05f)
						{
							return middle;
						}
					}
				}
			}
			return null;
		}

		/// <summary>How far the corner of the arch inside that is met worst lies from the nearest corner drawn in the entrance's front, metres.</summary>
		private static float Gap(StructureBuilt built, in EntranceFrame frame, float scale)
		{
			var nearest = new float[KitShapes.ArchSides + 1];
			Array.Fill(nearest, float.MaxValue);
			foreach (StructurePiece piece in built.Pieces)
			{
				foreach (var part in Model(piece).Parts)
				{
					foreach (Vector3 own in part.Value.Positions)
					{
						Vector3 at = piece.ToBuilding(own);
						float z = (at.z + frame.Into) / scale;
						if (z < -0.6f || z > 0.9f)
						{
							continue;
						}
						for (int i = 0; i < nearest.Length; i++)
						{
							float angle = Mathf.PI * i / KitShapes.ArchSides;
							var corner = new Vector2(-DungeonMesher.ArchHalfWidth * Mathf.Cos(angle), DungeonMesher.ArchSpring + DungeonMesher.ArchRise * Mathf.Sin(angle)) * scale;
							nearest[i] = Mathf.Min(nearest[i], Vector2.Distance(corner, new Vector2(at.x, at.y - frame.Floor)));
						}
					}
				}
			}
			return nearest.Max();
		}

		// ── What it wears ─────────────────────────────────────────────

		[Test]
		public void AnEntrance_WearsWhatTheDungeonsFirstRoomIsMadeOf()
		{
			int seen = 0;
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				DungeonEntrancePick.Choice choice = DungeonEntrancePick.For(suite.Biome, Nowhere, "12", EntranceGround.Hill);
				DungeonKit kit = DungeonKitLibrary.Kit(choice.StartKit);
				if (kit == null)
				{
					continue;
				}
				seen++;
				KitRecipe recipe = DungeonEntrancePick.RecipeOf(choice.StartKit);
				Dictionary<DungeonSurface, KitSurface> inside = DungeonKitBuilder.SurfacesOf(recipe).GroupBy(own => own.Surface).ToDictionary(own => own.Key, own => own.Last());
				var parts = new List<UnityEngine.Object>();
				try
				{
					StructureStyleData style = new DungeonEntranceClothes(kit, recipe, choice.Scale, null, parts).Style(suite.Biome);
					foreach (Surface surface in (Surface[])Enum.GetValues(typeof(Surface)))
					{
						DungeonSurface? wanted = DungeonEntranceClothes.Of(surface, kit.Forms.Count == 0 || kit.Forms[0] == SpaceForm.Built);
						Material material = style.MaterialOf(surface);
						if (surface == Surface.Moss || surface == Surface.Earth)
						{
							// Its banks are the hill it stands in.
							TerrainLayer ground = DungeonEntranceClothes.GroundOf(suite.Biome);
							Assert.IsNotNull(ground, $"{suite.Biome} has no ground");
							Assert.AreSame(ground.diffuseTexture, material.GetTexture("_BaseMap"), $"{surface} in {suite.Biome}");
							continue;
						}
						Assert.AreEqual(wanted.HasValue, material != null, $"{surface} in {suite.Biome}");
						if (wanted.HasValue && inside.TryGetValue(wanted.Value, out KitSurface own))
						{
							Same(own, material, $"{surface} in {suite.Biome}, {wanted} of {recipe.Id}");
						}
					}
				}
				finally
				{
					DungeonEntranceLoans.Destroy(parts);
				}
			}
			if (seen == 0)
			{
				Assert.Ignore("No dungeon kit is made in this project.");
			}
		}

		/// <summary>Asserts that a material shows the very textures and the colour a kit's surface is made from.</summary>
		private static void Same(KitSurface own, Material material, string which)
		{
			UnityEngine.Object look = AssetDatabase.LoadMainAssetAtPath(KitLook.PathOf(DungeonEntranceClothes.Drawn(own.Look)));
			if (look is TerrainLayer ground)
			{
				Assert.AreSame(ground.diffuseTexture, material.GetTexture("_BaseMap"), which);
			}
			else if (look is Material plain)
			{
				Assert.AreSame(plain.shader, material.shader, which);
				Assert.AreSame(plain.GetTexture("_BaseMap"), material.GetTexture("_BaseMap"), which);
				if (plain.HasProperty(ProceduralArtLookArrays.SlicesProperty))
				{
					Assert.AreEqual(plain.GetVector(ProceduralArtLookArrays.SlicesProperty), material.GetVector(ProceduralArtLookArrays.SlicesProperty), which);
				}
			}
			else
			{
				Assert.Fail($"{which}: the project has no look {own.Look}");
			}
			Color tint = KitLook.Outside(own.Look, null).Tint * own.Tint, worn = material.GetColor("_BaseColor");
			Assert.AreEqual(0f, Mathf.Abs(tint.r - worn.r) + Mathf.Abs(tint.g - worn.g) + Mathf.Abs(tint.b - worn.b), 0.01f, which);
		}

		[Test]
		public void AStandingEntrance_ShowsNoStoneOfItsOwn()
		{
			// The structure kit's materials that a dungeon's surface takes the place of.
			var own = new HashSet<Material>();
			var others = new HashSet<Material>();
			foreach (StructureKit kit in StructureKits())
			{
				foreach (FishMMO.Shared.Structures.KitSurface entry in kit.Surfaces)
				{
					(DungeonEntranceClothes.Of(entry.Surface, true).HasValue ? own : others).Add(entry.Material);
				}
			}
			own.ExceptWith(others);
			own.Remove(null);
			foreach ((string biome, string start, EntranceFace face, EntranceGround ground) in Samples())
			{
				GameObject entrance = DungeonEntranceBuilder.Show(biome, start, face.Type, ground);
				Assert.IsNotNull(entrance, $"{face.Type} in {biome}");
				try
				{
					List<Material> worn = entrance.GetComponentsInChildren<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials).Distinct().ToList();
					Assert.IsTrue(worn.Any(material => material != null && DungeonEntranceClothes.IsOurs(material.name)), $"{face.Type} in {biome} wears nothing of the dungeon's");
					foreach (Material material in worn)
					{
						Assert.IsNotNull(material, $"{face.Type} in {biome}");
						// Coloured copies are named after the material they are of.
						Material stray = DungeonEntranceClothes.IsOurs(material.name) ? null : own.FirstOrDefault(plain => material.name == plain.name || material.name.StartsWith(plain.name + " ", StringComparison.Ordinal));
						Assert.IsNull(stray, $"{face.Type} in {biome} shows {material.name}");
					}
				}
				finally
				{
					UnityEngine.Object.DestroyImmediate(entrance);
				}
			}
			DungeonEntranceLoans.Sweep();
		}

		[Test]
		public void LookingAtEntrances_LeavesNothingBehind()
		{
			var samples = Samples().Take(5).ToList();
			void Look(int i)
			{
				(string biome, string kit, EntranceFace face, EntranceGround ground) = samples[i % samples.Count];
				GameObject entrance = DungeonEntranceBuilder.Show(biome, kit, face.Type, ground);
				Assert.IsNotNull(entrance, $"{face.Type} in {biome}");
				UnityEngine.Object.DestroyImmediate(entrance);
			}
			// The first look at each loads the kits it is made of, which stay.
			for (int i = 0; i < samples.Count; i++)
			{
				Look(i);
			}
			DungeonEntranceLoans.Sweep();
			int held = DungeonEntranceLoans.Count;
			(int, int, int) before = Loaded();
			for (int i = 0; i < 50; i++)
			{
				Look(i);
			}
			DungeonEntranceLoans.Sweep();
			Assert.AreEqual(held, DungeonEntranceLoans.Count, "entrances whose parts are still held");
			Assert.AreEqual(before, Loaded(), "meshes, materials and designs in memory");
			Assert.AreEqual(0, held, "entrances that stood before");
		}

		/// <summary>How many meshes, materials and designs are in memory. Coloured copies are shared by every building and stay.</summary>
		private static (int Meshes, int Materials, int Designs) Loaded()
		{
			return (Resources.FindObjectsOfTypeAll<Mesh>().Length, Resources.FindObjectsOfTypeAll<Material>().Length - StructureTints.Count, Resources.FindObjectsOfTypeAll<ModularDesign>().Length);
		}

		/// <summary>The kits structures are built from. The search goes by the type's bare name, which another type shares.</summary>
		private static List<StructureKit> StructureKits()
		{
			return AssetDatabase.FindAssets("t:StructureKit").Select(guid => AssetDatabase.LoadAssetAtPath<StructureKit>(AssetDatabase.GUIDToAssetPath(guid))).Where(kit => kit != null).ToList();
		}

		/// <summary>An entrance in each kind of land whose kit is made; the test is passed over when there is none.</summary>
		private static List<(string Biome, string Kit, EntranceFace Face, EntranceGround Ground)> Samples()
		{
			var samples = new List<(string, string, EntranceFace, EntranceGround)>();
			if (StructureKits().Count > 0)
			{
				foreach (string land in Lands)
				{
					foreach (BiomeSuite suite in BiomeSuites.All.Where(suite => suite.Biome.Contains(land)).Take(1))
					{
						KitRecipe recipe = suite.Recipes.FirstOrDefault(kit => DungeonKitLibrary.Kit(kit.Address) != null);
						if (recipe != null)
						{
							EntranceGround ground = Grounds[samples.Count % Grounds.Length];
							samples.Add((suite.Biome, recipe.Address, EntranceFaces.Find(DungeonEntrancePick.FaceFor(recipe.Address, (ulong)samples.Count, ground)), ground));
						}
					}
				}
			}
			if (samples.Count == 0)
			{
				Assert.Ignore("The structure kits or the dungeon kits are not made in this project.");
			}
			return samples;
		}
	}
}
