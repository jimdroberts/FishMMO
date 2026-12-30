#if !UNITY_SERVER || UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The light and the air of one standing dungeon, for the eye only: worked out from its plan and its fires over the frames
	/// after it is loaded, kept in three small textures, and changed where a fire is lit or a door swings.
	/// </summary>
	public sealed class DungeonLamps
	{
		private readonly DungeonLayout layout;
		private readonly Transform place;
		private readonly UnityEngine.Object owner;
		private DungeonPlan plan;
		private DungeonAir[] airs;
		private int[] ownAir;
		private AreaSurface[] areas;
		private DungeonLightField field;
		private IEnumerator<int> work;
		private float[] lightTexels;
		private readonly DungeonLightPatch listPatch = new DungeonLightPatch(), gridPatch = new DungeonLightPatch();
		private GameObject shelter;
		private Cell lastCell = new Cell(-1, -1, -1);

		internal Texture2D LightTable { get; private set; }
		internal Texture2D Lists { get; private set; }
		internal Texture2D Grid { get; private set; }

		/// <summary>The dungeon's fires, in the order of its light table.</summary>
		public List<DungeonFlame> Flames { get; private set; }
		/// <summary>The world to the dungeon's own metres from the grid's corner: its place, its turn and its size.</summary>
		public Matrix4x4 ToGrid { get; private set; }
		/// <summary>How many of the world's metres one of the dungeon's is: 1 as people build, more for giants and dragons.</summary>
		public float Scale { get; private set; } = 1f;
		public Vector3Int Size { get; private set; }
		/// <summary>The water it stands in, or null for a dry one.</summary>
		internal DungeonFlood Flood { get; set; }
		/// <summary>True once its light is worked out.</summary>
		public bool Ready { get; private set; }
		/// <summary>Goes up when a texture of it is another than before.</summary>
		internal int Version { get; private set; }
		public DungeonLightField Field => field;
		/// <summary>How much memory it takes: its textures and its tables.</summary>
		public long Bytes => Ready ? 2L * Texels(LightTable) + Texels(Lists) + Texels(Grid) + field.Bytes + Sight.Bytes : 0L;
		/// <summary>What is seen from where; asked by <see cref="DungeonSightSwitch"/>.</summary>
		internal DungeonSight Sight { get; private set; }
		/// <summary>Goes up when a door of it opens or shuts.</summary>
		internal int DoorsMoved { get; private set; }

		internal DungeonLamps(DungeonLayout layout, Transform place, UnityEngine.Object owner)
		{
			this.layout = layout;
			this.place = place;
			this.owner = owner;
			Stand();
		}

		/// <summary>Follows the building. It is the same size every way.</summary>
		private void Stand()
		{
			ToGrid = place.worldToLocalMatrix;
			Scale = 1f / Mathf.Max(1e-4f, ((Vector3)ToGrid.GetColumn(0)).magnitude);
		}

		/// <summary>What is still to do: a step takes a millisecond or so.</summary>
		internal bool Step()
		{
			if (Ready)
			{
				return false;
			}
			work ??= Work();
			if (work.MoveNext())
			{
				return true;
			}
			work = null;
			return false;
		}

		private IEnumerator<int> Work()
		{
			plan = layout.Plan;
			Size = new Vector3Int(plan.SizeX, plan.SizeY, plan.SizeZ);
			Stand();
			DungeonLighting.Add(this);
			yield return 0;
			List<DungeonKit> kits = layout.DungeonKits;
			Flames = DungeonPlacer.Place(plan, DungeonKit.Snapshot(kits)).Flames;
			int looks = Mathf.Max(1, kits.Count);
			ownAir = new int[plan.Spaces.Count];
			areas = new AreaSurface[plan.Spaces.Count];
			List<AreaSurface> found = AreaSurface.Furnished(plan);
			airs = new DungeonAir[looks + found.Count];
			for (int i = 0; i < looks; i++)
			{
				airs[i] = (i < kits.Count && kits[i] != null ? kits[i].Air : DungeonAir.Still).Varied(plan.Seed, i);
			}
			for (int i = 0; i < found.Count; i++)
			{
				// A great area has an air of its own, whatever it is built of.
				int space = found[i].Space.Id;
				areas[space] = found[i];
				ownAir[space] = looks + i;
				airs[looks + i] = AreaAirs.Of(found[i].Design, airs[Mathf.Clamp(found[i].Space.Kit, 0, looks - 1)], plan.Seed, space);
			}
			yield return 0;
			field = new DungeonLightField(plan, Flames, kit => Glow(airs[Mathf.Clamp(kit, 0, looks - 1)]), space => ownAir[space] > 0 ? Glow(airs[ownAir[space]]) : (DungeonGlow?)null, space => areas[space] != null ? new AreaWash(areas[space], AreaWorks.Of(areas[space])) : null);
			for (IEnumerator<int> building = field.Build(); building.MoveNext();)
			{
				yield return 0;
			}
			Sight = new DungeonSight(plan, field.Numbers, field.Places);
			yield return 0;
			for (IEnumerator<int> following = Sight.FollowSun(); following.MoveNext();)
			{
				yield return 0;
			}
			lightTexels = new float[field.LightWidth * DungeonLightField.LightHeight * 4];
			LightTable = Made("Dungeon Lights", field.LightWidth, DungeonLightField.LightHeight, TextureFormat.RGBAFloat, FilterMode.Point);
			yield return 0;
			Upload();
			yield return 0;
			// What the weather reads must be known before the first picture shows fog indoors.
			for (IEnumerator<int> sheltering = Shelter(); sheltering.MoveNext();)
			{
				yield return 0;
			}
			Drip();
			Version++;
			Ready = true;
		}

		private static DungeonGlow Glow(in DungeonAir air)
		{
			// The numbers of the light are the light's own, not a painted colour's: they are not converted.
			return new DungeonGlow { Ambient = new Vector3(air.Ambient.r, air.Ambient.g, air.Ambient.b), Bounce = air.Bounce, Flicker = air.Flames == DungeonFlameLook.Lamp ? air.Flicker * 0.3f : air.Flicker };
		}

		private static long Texels(Texture2D made) => (long)made.width * made.height * (made.format == TextureFormat.RGBAFloat ? 16 : made.format == TextureFormat.RGBAHalf ? 8 : 4);

		private static Texture2D Made(string name, int width, int height, TextureFormat format, FilterMode filter)
		{
			return new Texture2D(width, height, format, false, true) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = filter, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
		}

		private void Upload()
		{
			field.WriteLights(lightTexels);
			LightTable.SetPixelData(lightTexels, 0);
			LightTable.Apply(false, false);
			if (Lists != null && Grid != null && DungeonLightPatch.Works && field.WriteChanges(listPatch, gridPatch))
			{
				listPatch.Onto(Lists);
				gridPatch.Onto(Grid);
			}
			else
			{
				Drop(Lists);
				Drop(Grid);
				// Straight into the textures' own memory, which is let go once the graphics card has them: a great cavern's are some ten megabytes.
				Lists = Made("Dungeon Cells", DungeonLightField.ListWidth, field.ListHeight, TextureFormat.RGBA32, FilterMode.Point);
				field.WriteLists(Lists.GetRawTextureData<byte>());
				Lists.Apply(false, true);
				Grid = Made("Dungeon Bounce", DungeonLightField.GridWidth, field.GridHeight, TextureFormat.RGBAHalf, FilterMode.Bilinear);
				field.WriteGrid(Grid.GetRawTextureData<ushort>());
				Grid.Apply(false, true);
				Version++;
			}
			field.Clean();
		}

		/// <summary>Once a frame: follows the building, and shows what has changed since.</summary>
		internal void Refresh()
		{
			Stand();
			if (Ready && field.Changed)
			{
				Upload();
			}
		}

		internal void Release()
		{
			DungeonLighting.Remove(this);
			SceneSiteEmitters.RemoveLights(owner);
			Drop(shelter);
			Drop(LightTable);
			Drop(Lists);
			Drop(Grid);
			listPatch.Drop();
			gridPatch.Drop();
			work = null;
			Ready = false;
		}

		private static void Drop(UnityEngine.Object made)
		{
			if (made == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(made);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(made);
			}
		}

		// ── Asking ────────────────────────────────────────────────────

		/// <summary>How far off it is, in the world's metres, squared.</summary>
		internal float SqrDistance(Vector3 world)
		{
			Vector3 p = ToGrid.MultiplyPoint3x4(world), high = new Vector3(Size.x, Size.y, Size.z) * DungeonPlan.CellSize;
			return (p - Vector3.Min(high, Vector3.Max(Vector3.zero, p))).sqrMagnitude * Scale * Scale;
		}

		/// <summary>
		/// The air at a point of the grid and the light round it (its w the open sky); false outside every room. In a wall or a
		/// doorway's side it is the last room's.
		/// </summary>
		internal bool AirAt(Vector3 at, out DungeonAir air, out Vector4 light)
		{
			Cell cell = DungeonLightField.CellOf(at);
			if (!plan.Inside(cell) || plan[cell].Use == CellUse.Empty)
			{
				if (!plan.Inside(lastCell) || (at - DungeonPlan.World(lastCell)).sqrMagnitude > 64f)
				{
					air = default;
					light = default;
					return false;
				}
				cell = lastCell;
				at = plan.Stand(cell) + new Vector3(0f, 1.6f, 0f);
			}
			lastCell = cell;
			air = Flood != null && Flood.HoldsGrid(at) ? Flood.Under(AirOf(cell)) : AirOf(cell);
			light = field.GridAt(at, cell);
			light.w = Mathf.Max(0f, light.w);
			return true;
		}

		private ref readonly DungeonAir AirOf(Cell cell)
		{
			int space = plan[cell].Space, own = space >= 0 && space < ownAir.Length ? ownAir[space] : 0;
			return ref airs[own > 0 ? own : Mathf.Clamp(plan.KitAt(cell), 0, airs.Length - 1)];
		}

		/// <summary>The great area the last asked air was in (<see cref="AirAt"/>), or null.</summary>
		internal AreaSurface AreaHere => plan != null && plan.Inside(lastCell) && plan[lastCell].Space is int space && space >= 0 ? areas[space] : null;

		/// <summary>Whether a fire is drawn as a flame: not a lamp's or a crystal's steady light.</summary>
		internal bool Burns(int flame)
		{
			// No flame under water: what holds one there glows.
			return field.Lights[flame].On && !Flames[flame].Glow && !(Flood != null && Flood.HoldsGrid(Flames[flame].Position)) && (Flames[flame].Trap || AirOf(DungeonLightField.CellOf(Flames[flame].Position)).Flames == DungeonFlameLook.Flame);
		}

		/// <summary>The shader of what floats in the air: named by the shader of the dungeon's stone, so a build that has the one has the other.</summary>
		internal Shader AirShader()
		{
			foreach (DungeonKit kit in layout.DungeonKits)
			{
				Shader air = kit != null && kit.Shared != null ? kit.Shared.shader.GetDependency("DungeonAir") : null;
				if (air != null)
				{
					return air;
				}
			}
			return null;
		}

		// ── Changing ──────────────────────────────────────────────────

		/// <summary>Lights a fire or puts it out, by its place in <see cref="Flames"/>.</summary>
		public void SetLight(int flame, bool on)
		{
			if (Ready)
			{
				field.SetLight(flame, on);
			}
		}

		/// <summary>
		/// Lets light and sight through a door of the plan, or stops them. Tell it that a door is shut once its leaf has come to
		/// rest: what is behind it is not drawn from then on. Behind a door nobody has spoken of everything is drawn.
		/// </summary>
		public void SetDoor(int door, bool open)
		{
			if (Ready && door >= 0 && door < plan.Doors.Count)
			{
				DoorsMoved += Sight.SetDoor(plan.Doors[door].From, plan.Doors[door].Side, open) ? 1 : 0;
				field.SetDoor(plan.Doors[door].From, plan.Doors[door].Side, open);
			}
		}

		/// <summary>The door of the plan whose opening a point of the world stands in, or -1.</summary>
		public int DoorAt(Vector3 world)
		{
			if (!Ready)
			{
				return -1;
			}
			Vector3 at = ToGrid.MultiplyPoint3x4(world);
			int best = -1;
			float least = 3f * 3f;
			for (int i = 0; i < plan.Doors.Count; i++)
			{
				Vector3 middle = DungeonPlan.World(plan.Doors[i].From) + Sides.Out(plan.Doors[i].Side) * (DungeonPlan.CellSize * 0.5f), off = at - middle;
				float distance = off.x * off.x + off.z * off.z;
				if (off.y > -1f && off.y < 4f && distance < least)
				{
					least = distance;
					best = i;
				}
			}
			return best;
		}

		// ── The world outside ─────────────────────────────────────────

		/// <summary>
		/// Keeps the outdoors out: the columns under a roof are told to the world as a cave's are, so its fog, its clouds, its sky's
		/// light and its rain end where the rooms begin, in every shader and every sound that asks. Some rows of columns a step.
		/// </summary>
		private IEnumerator<int> Shelter()
		{
			Matrix4x4 toWorld = ToGrid.inverse;
			Vector3 size = new Vector3(Size.x, Size.y, Size.z) * DungeonPlan.CellSize, low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = toWorld.MultiplyPoint3x4(new Vector3((i & 1) * size.x, (i >> 1 & 1) * size.y, (i >> 2) * size.z));
				low = Vector3.Min(low, corner);
				high = Vector3.Max(high, corner);
			}
			int x0 = CaveEnclosure.ColumnOf(low.x), z0 = CaveEnclosure.ColumnOf(low.z);
			var columns = new CaveEnclosure(x0, z0, CaveEnclosure.ColumnOf(high.x) - x0 + 1, CaveEnclosure.ColumnOf(high.z) - z0 + 1);
			bool any = false;
			for (int z = 0; z < columns.Depth; z++)
			{
				for (int x = 0; x < columns.Width; x++)
				{
					Vector3 middle = ToGrid.MultiplyPoint3x4(new Vector3((x0 + x + 0.5f) * CaveEnclosure.Cell, low.y, (z0 + z + 0.5f) * CaveEnclosure.Cell));
					float floor = float.MaxValue, roof = float.MinValue, shut = 0f;
					for (int y = 0; y < Size.y; y++)
					{
						Cell cell = DungeonLightField.CellOf(new Vector3(middle.x, y * DungeonPlan.StoreyHeight + 1f, middle.z));
						if (!plan.Inside(cell) || plan[cell].Use == CellUse.Empty || plan.FormAt(cell) == SpaceForm.Open)
						{
							continue;
						}
						floor = Mathf.Min(floor, y * DungeonPlan.StoreyHeight);
						roof = (y + 1) * DungeonPlan.StoreyHeight;
						shut = Mathf.Max(shut, 1f - Mathf.Max(0f, field.GridAt(new Vector3(middle.x, y * DungeonPlan.StoreyHeight + 2f, middle.z), cell).w));
					}
					if (roof > floor)
					{
						any = true;
						columns.Set(x0 + x, z0 + z, low.y + floor * Scale, low.y + roof * Scale, shut);
					}
				}
				if ((z & 7) == 7)
				{
					yield return 0;
				}
			}
			if (!any)
			{
				yield break;
			}
			shelter = new GameObject("Shelter") { hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.HideAndDontSave };
			// It reads its columns as it wakes: they have to be there first.
			shelter.SetActive(false);
			shelter.transform.SetParent(place, false);
			shelter.AddComponent<CaveVisibility>().Configure(null, null, 0f, null, columns.Encode());
			shelter.SetActive(true);
		}

		/// <summary>Drops from the ceilings of the wet kits, as a cave's: with their splashes, rings and sounds. As many to a
		/// square metre of floor in a larger dungeon, and as large.</summary>
		private void Drip()
		{
			List<SceneEmitter> drips = null;
			Matrix4x4 toWorld = ToGrid.inverse;
			int places = Mathf.CeilToInt(Scale * Scale - 0.01f), cells = Size.x * Size.y * Size.z;
			// A metre in from the sides all round, and from the ceiling to the floor, in the world's metres.
			float aside = Mathf.Max(0f, DungeonPlan.CellSize - 2f / Scale);
			for (int y = 0; y < Size.y; y++)
			{
				for (int z = 0; z < Size.z; z++)
				{
					for (int x = 0; x < Size.x; x++)
					{
						var cell = new Cell(x, y, z);
						// On a floor under a ceiling of the same cell.
						if (plan[cell].Use != CellUse.Floor || plan[cell.Up()].Use != CellUse.Empty && plan[cell.Up()].Use != CellUse.Floor || plan.FormAt(cell) == SpaceForm.Open || plan[cell].Cut != CellCut.None)
						{
							continue;
						}
						float raised = plan[cell].Rise * DungeonPlan.Quarter, fall = (DungeonPlan.StoreyHeight - 0.5f - raised) * Scale;
						for (int k = 0; k < places; k++)
						{
							uint hash = unchecked((uint)(DungeonRandom.Mix(plan.Seed, (ulong)((z * Size.y + y) * Size.x + x + k * cells)) >> 16));
							if ((hash & 1023) >= AirOf(cell).Drips * Scale * Scale / places * 1024f)
							{
								continue;
							}
							Vector3 at = DungeonPlan.World(cell) + new Vector3(((hash >> 10 & 31) / 31f - 0.5f) * aside, raised + 0.02f / Scale, ((hash >> 15 & 31) / 31f - 0.5f) * aside);
							float interval = Mathf.Max(SceneDrip.LeastIntervalFor(fall), 1.4f + (hash >> 20 & 63) / 63f * 6f);
							(drips ??= new List<SceneEmitter>()).Add(new SceneEmitter
							{
								Position = toWorld.MultiplyPoint3x4(at), Kind = SceneEmitterKind.Drip, Reach = fall,
								Seed = SceneDrip.Seed(hash >> 7, interval, 0.2f + (hash >> 26) / 63f * 0.35f, SceneDripLanding.Puddle),
							});
						}
					}
				}
			}
			if (drips != null && Application.isPlaying)
			{
				SceneSiteEmitters.AddLights(owner, drips);
			}
		}
	}
}
#endif
