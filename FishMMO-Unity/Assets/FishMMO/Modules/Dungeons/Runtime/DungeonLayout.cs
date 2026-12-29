using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A dungeon as the game loads it: its kits, its pieces and its plan, a few kilobytes in all. Rooms, light and collision are
	/// made from these when the scene opens.
	/// </summary>
	public sealed class DungeonLayout : ModularDesign
	{
		[SerializeField] private List<DungeonKit> kits = new List<DungeonKit>();
		[SerializeField, HideInInspector] private byte[] plan;
		[SerializeField, HideInInspector] private int repeats = 1;
		[SerializeField, HideInInspector] private bool byHand, unpacked;
		[SerializeField, HideInInspector] private List<SculptLook> sculpts = new List<SculptLook>();
		[SerializeField, HideInInspector] private DungeonSculptBake baked;
		private ModularKit[] asKits;

		private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Tiling = Shader.PropertyToID("_DungeonTiling"), Slices = Shader.PropertyToID("_FishLookSlices"),
			Glow = Shader.PropertyToID("_FishLookEmissionSlice"), Smoothness = Shader.PropertyToID("_Smoothness"), Bump = Shader.PropertyToID("_BumpScale"), Emission = Shader.PropertyToID("_EmissionColor");

		public List<DungeonKit> DungeonKits => kits;

		public override IReadOnlyList<ModularKit> Kits
		{
			get
			{
				if (asKits == null || asKits.Length != kits.Count)
				{
					asKits = kits.ToArray();
				}
				return asKits;
			}
		}

		/// <summary>The bytes of the plan (DungeonPlanCodec), for the light and for whoever asks where a room is.</summary>
		public byte[] PlanBytes { get => plan; set => plan = value; }

		/// <summary>
		/// How many times as often as usual the ground, rock and wood are painted: a dungeon built for giants is drawn larger, and
		/// what has no courses would look blurred from close by. A wall keeps its stones, which are then giants' stones.
		/// </summary>
		public int Repeats { get => Mathf.Max(1, repeats); set => repeats = value; }

		/// <summary>Somebody changed its pieces by hand after it was built: building it again takes that away.</summary>
		public bool ByHand { get => byHand; set => byHand = value; }

		/// <summary>It stands in its scene as separate prefabs just now, to be changed by hand.</summary>
		public bool Unpacked { get => unpacked; set => unpacked = value; }

		/// <summary>
		/// How each kit's caves and open country are sculpted, as it was when the pieces were laid: what was left out for the skin
		/// and the skin itself belong together, whatever becomes of the kit afterwards.
		/// </summary>
		public IReadOnlyList<SculptLook> Sculpts => sculpts;

		/// <summary>Its skins as saved meshes, or null when they are made as it is loaded.</summary>
		public DungeonSculptBake Baked { get => baked; set => baked = value; }

		/// <summary>The rock of its caves and open country.</summary>
		public override ModularGrowth Growth() => DungeonGrowth.Of(this);

		public void SetKits(IEnumerable<DungeonKit> used)
		{
			kits = new List<DungeonKit>(used);
			sculpts = kits.ConvertAll(kit => kit != null ? kit.Sculpt : default);
			asKits = null;
		}

		/// <summary>A mesh for each space: rooms out of sight are not drawn.</summary>
		public override bool SplitGroups => true;

		[System.NonSerialized] private DungeonSectors sectors;
		[System.NonSerialized] private byte[] sectorsOf;
		[System.NonSerialized] private List<ModularPart> parts;

		/// <summary>The blocks its spaces are cut into. Main thread first: it is read from the plan once.</summary>
		public DungeonSectors Sectors
		{
			get
			{
				if (sectorsOf != plan)
				{
					sectorsOf = plan;
					sectors = plan != null && plan.Length > 0 ? new DungeonSectors(DungeonPlanCodec.Read(plan)) : null;
					parts = null;
				}
				return sectors;
			}
		}

		[System.NonSerialized] private uint[] painted;
		[System.NonSerialized] private byte[] paintedOf;

		/// <summary>The colour and cover of the rock of one of its spaces (<see cref="AreaDesign.Painted"/>), 0 for a room's.</summary>
		public uint PaintedOf(int space)
		{
			if (paintedOf != plan)
			{
				paintedOf = plan;
				painted = plan != null && plan.Length > 0 ? PaintedIn(DungeonPlanCodec.Read(plan)) : null;
			}
			return painted != null && space >= 0 && space < painted.Length ? painted[space] : 0u;
		}

		private static uint[] PaintedIn(DungeonPlan plan) => plan.Spaces.ConvertAll(space => AreaDesign.Of(plan, space)?.Painted ?? 0u).ToArray();

		public override int PartOf(int group, Vector3 at) => Sectors != null ? Sectors.Of(group, at) : group;

		public override int GroupOf(int part) => Sectors != null && part < Sectors.Count ? Sectors[part].Space : part;

		/// <summary>One with a great area comes and goes with the player.</summary>
		public override IReadOnlyList<ModularPart> Parts
		{
			get
			{
				if (Sectors == null || !Sectors.Any)
				{
					return null;
				}
				return parts ??= Sectors.Parts();
			}
		}

		/// <summary>
		/// A room four cells across is drawn light from about 28 m off, whatever the quality's own bias would make of it: what a
		/// light room leaves out is smaller than a few pixels there on any screen. The last height is nothing, so a far room never
		/// goes: sight takes away what cannot be seen.
		/// </summary>
		public override float[] LevelHeights => new[] { Mathf.Min(0.95f, 0.45f * QualitySettings.lodBias), 0f };

		/// <summary>
		/// Everything a kit draws with the dungeon's shader and its own texture arrays goes in one draw; the vertices say which
		/// layer, colour and scale. What glows keeps its material.
		/// </summary>
		public override bool TryInk(Material material, out ModularInk ink, out Material shared)
		{
			ink = default;
			shared = null;
			if (!material.HasProperty(Tiling) || !material.HasProperty(Slices) || material.GetColor(Emission).maxColorComponent > 0.001f)
			{
				return false;
			}
			int times = 1;
			foreach (DungeonKit kit in kits)
			{
				shared = kit != null ? kit.TogetherOf(material) : null;
				if (shared != null)
				{
					times = Coursed(kit, kit.SurfaceOf(material)) ? 1 : Repeats;
					break;
				}
			}
			if (shared == null)
			{
				return false;
			}
			Vector4 slices = material.GetVector(Slices), tiling = material.GetVector(Tiling);
			Color colour = material.GetColor(BaseColor);
			ink.Colour = colour;
			ink.Layers = new Color32((byte)slices.x, (byte)slices.y, (byte)slices.z, 255);
			ink.Settings = new Vector4(tiling.x * times, tiling.y * times, material.GetFloat(Bump), material.GetFloat(Smoothness));
			return true;
		}

		/// <summary>Whether a surface is painted in courses its stones are cut to.</summary>
		private static bool Coursed(DungeonKit kit, int surface)
		{
			return kit.Forms.Contains(SpaceForm.Built) && (surface == (int)DungeonSurface.Wall || surface == (int)DungeonSurface.Trim || surface == (int)DungeonSurface.Steps);
		}
	}
}
