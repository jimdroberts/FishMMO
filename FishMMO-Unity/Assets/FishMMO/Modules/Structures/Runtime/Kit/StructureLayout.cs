using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Structures
{
	/// <summary>What a building wears on one surface: another surface's material, a colour over it, or both.</summary>
	[Serializable]
	public struct SurfaceDress
	{
		public Surface From, To;
		public Color Tint;

		/// <summary>Worn exactly as it is, in place of any material of the kits; null for the kits' own.</summary>
		public Material Material;
	}

	/// <summary>A piece of a finished building that moves, about its pivot.</summary>
	[Serializable]
	public struct StructureMover
	{
		public ModularPiece Piece;
		public MotionKind Kind;
		public Vector3 Axis;

		/// <summary>Degrees a second when turning; swings a second when swaying.</summary>
		public float Speed;

		/// <summary>How far it swings or opens, degrees.</summary>
		public float Angle;

		/// <summary>True for sails: the wind turns them, and stops them in a calm.</summary>
		public bool Wind;
	}

	/// <summary>
	/// A finished building as the game stores it: the kits it uses, its pieces, what it wears, what moves and what burns. A few
	/// kilobytes; the meshes are put together from the kits when it is loaded.
	/// </summary>
	public sealed class StructureLayout : ModularDesign
	{
		/// <summary>How wide a part of a large building is drawn and faded as one, metres.</summary>
		private const float Chunk = 16f;

		[SerializeField] private List<StructureKit> kits = new List<StructureKit>();
		[SerializeField] private List<SurfaceDress> dress = new List<SurfaceDress>();
		[SerializeField] private List<StructureMover> movers = new List<StructureMover>();
		[SerializeField] private List<SceneEmitter> lights = new List<SceneEmitter>();
		[SerializeField] private float moss;
		[SerializeField] private bool chunked;
		[SerializeField] private bool small;
		[SerializeField] private Bounds bounds;

		private ModularKit[] asKits;
		private Dictionary<Material, Material> worn;
		private int wornVersion;

		/// <inheritdoc />
		public override IReadOnlyList<ModularKit> Kits
		{
			get
			{
				if (asKits == null || asKits.Length != kits.Count) asKits = kits.ToArray();
				return asKits;
			}
		}

		/// <summary>What moves: doors, sails, signs. Each is an object of its own, on the client only.</summary>
		public IReadOnlyList<StructureMover> Movers => movers;

		/// <summary>Lamps, fires and smoke, in the building's own space.</summary>
		public IReadOnlyList<SceneEmitter> Lights => lights;

		/// <summary>The space it takes, in its own space.</summary>
		public Bounds Bounds => bounds;

		/// <summary>A long wall or a castle is drawn in parts: the near ones in full while the far ones are not.</summary>
		public override bool SplitGroups => chunked;

		/// <summary>
		/// A stool or a basket is made of pieces that have no far look: in a building they are gone long before it matters.
		/// Standing by itself it would vanish while still well in sight, so its middle look stays until it is a dot.
		/// </summary>
		public override float[] LevelHeights => small ? new[] { 0.45f, 0.012f } : base.LevelHeights;

		private void OnValidate() => Changed();

		/// <summary>Forgets what was read from it: call it after its contents were replaced.</summary>
		public void Changed()
		{
			asKits = null;
			worn = null;
		}

		// ── Filling it ──

		/// <summary>A layout of a finished building, made at run time: nothing of it is saved.</summary>
		/// <param name="kits">The kits its pieces were picked from.</param>
		/// <param name="centre">The point of the building that becomes the layout's origin.</param>
		/// <param name="models">The geometry its pieces were picked with; null is the built-in kit's.</param>
		public static StructureLayout Of(StructureBuilt built, StructureKitSet kits, Vector3 centre = default, Func<StructurePiece, PieceModel> models = null)
		{
			var layout = CreateInstance<StructureLayout>();
			layout.name = built.Type != null ? built.Type.Name : "Structure";
			layout.Fill(built, kits, centre, models);
			return layout;
		}

		/// <summary>Takes a finished building over, moved so that <paramref name="centre"/> becomes its origin.</summary>
		public void Fill(StructureBuilt built, StructureKitSet set, Vector3 centre = default, Func<StructurePiece, PieceModel> models = null)
		{
			models = models ?? StructureGenerator.Builtin;
			Bounds size = Measure(built, models);
			var used = new List<StructureKit> { set.Main };
			chunked = Mathf.Max(size.size.x, size.size.z) > Chunk * 1.5f;
			bounds = new Bounds(size.center - centre, size.size);
			ModularPiece Take(StructurePiece piece)
			{
				int from = set.KitFor(piece.Role), kit = used.IndexOf(set.Kits[from]);
				if (kit < 0)
				{
					kit = used.Count;
					used.Add(set.Kits[from]);
				}
				Vector3 at = piece.Position - centre;
				int group = chunked ? (Mathf.FloorToInt(at.x / Chunk) + 512) * 1024 + Mathf.FloorToInt(at.z / Chunk) + 512 : 0;
				return new ModularPiece((int)piece.Role, piece.Variant, at, piece.Yaw, group, kit) { Scale = piece.Scale };
			}
			var pieces = new List<ModularPiece>(built.Pieces.Count);
			small = true;
			foreach (StructurePiece piece in built.Pieces)
			{
				GameObject prefab = set.Prefab(piece);
				if (prefab == null) continue;
				pieces.Add(Take(piece));
				small = small && ModularPrefab.Of(prefab).Level(2).Count == 0;
			}
			movers.Clear();
			foreach (MovingPiece moving in built.Moving)
			{
				if (set.Prefab(moving.Piece) == null) continue;
				movers.Add(new StructureMover { Piece = Take(moving.Piece), Kind = moving.Kind, Axis = moving.Axis, Speed = moving.Speed, Angle = moving.Angle, Wind = moving.Wind });
			}
			Pack(pieces);
			kits = used;
			asKits = null;
			Wear(built.Palette, built.Style, built.Cold);
			lights = StructureLights.Of(built, centre, models);
		}

		/// <summary>The space a building takes, in its own space.</summary>
		public static Bounds Measure(StructureBuilt built, Func<StructurePiece, PieceModel> models)
		{
			// A box holds every corner of a piece only while the piece stands square: turned by a few degrees the box's own
			// corners stick out where the piece has none. So a piece at an odd angle is measured turned.
			var sizes = new Dictionary<(PieceModel, float, Vector3), Bounds>();
			var whole = new Bounds();
			bool any = false;
			foreach (StructurePiece piece in built.Everything())
			{
				PieceModel model = models(piece);
				if (model == null || model.Parts.Count == 0) continue;
				float turn = Mathf.Repeat(piece.Yaw, 90f);
				bool square = turn < 0.01f || turn > 89.99f;
				(PieceModel, float, Vector3) key = square ? (model, 0f, Vector3.one) : (model, piece.Yaw, piece.Scale);
				if (!sizes.TryGetValue(key, out Bounds own))
				{
					StructurePiece turned = piece;
					turned.Position = Vector3.zero;
					sizes.Add(key, own = square ? SizeOf(model, at => at) : SizeOf(model, turned.ToBuilding));
				}
				Bounds takes = square ? Turned(own, piece) : new Bounds(own.center + piece.Position, own.size);
				if (any) whole.Encapsulate(takes);
				else whole = takes;
				any = true;
			}
			return whole;
		}

		/// <summary>The box round a piece that stands square, in its building's space.</summary>
		private static Bounds Turned(Bounds own, StructurePiece piece)
		{
			var takes = new Bounds(piece.ToBuilding(own.min), Vector3.zero);
			takes.Encapsulate(piece.ToBuilding(own.max));
			return takes;
		}

		private static Bounds SizeOf(PieceModel model, Func<Vector3, Vector3> place)
		{
			var size = new Bounds();
			bool any = false;
			foreach (MeshPart part in model.Parts.Values)
			{
				foreach (Vector3 corner in part.Positions)
				{
					Vector3 at = place(corner);
					if (any) size.Encapsulate(at);
					else size = new Bounds(at, Vector3.zero);
					any = true;
				}
			}
			return size;
		}

		/// <summary>Wears colours and a climate with the kits' materials, to dress single pieces with: it has none itself.</summary>
		public void Wear(StructureKitSet set, StructurePalette palette, StructureStyleData style, bool cold = false)
		{
			kits = new List<StructureKit>(set.Kits);
			asKits = null;
			Wear(palette, style, cold);
		}

		/// <summary>Changes the colours and the climate it wears; its shape stays.</summary>
		/// <param name="cold">Its fires are out (<see cref="StructureBuilt.Cold"/>).</param>
		public void Wear(StructurePalette palette, StructureStyleData style, bool cold = false)
		{
			dress.Clear();
			foreach (Surface surface in (Surface[])Enum.GetValues(typeof(Surface)))
			{
				Surface to = style != null ? style.Wear(surface) : surface;
				if (cold && to == Surface.Props) to = Surface.PropsCold;
				Color tint = palette.Of(surface);
				// A stone swapped for marble takes the stone's colour, unless the style gives the marble one.
				if (to != surface && palette.Of(to) != Color.white) tint = palette.Of(to);
				Material own = style?.MaterialOf(to);
				if (to != surface || own != null || !StructureTints.IsWhite(tint)) dress.Add(new SurfaceDress { From = surface, To = to, Tint = tint, Material = own });
			}
			moss = style != null ? style.Moss : 0f;
			worn = null;
		}

		// ── Wearing it ──

		/// <inheritdoc />
		public override Material Dress(ModularKit kit, Material material)
		{
			if (worn == null || wornVersion != StructureTints.Version)
			{
				worn = new Dictionary<Material, Material>();
				wornVersion = StructureTints.Version;
			}
			if (worn.TryGetValue(material, out Material known)) return known;
			known = material;
			int surface = kit.SurfaceOf(material);
			if (surface == (int)Surface.Far) known = StructureTints.Far(material, Sheet(), moss);
			else if (surface >= 0)
			{
				var wants = new SurfaceDress { To = (Surface)surface, Tint = Color.white };
				foreach (SurfaceDress entry in dress)
				{
					if ((int)entry.From == surface) wants = entry;
				}
				if (wants.Material != null)
				{
					worn.Add(material, wants.Material);
					return wants.Material;
				}
				Material plain = (kits.Count > 0 && kits[0] != null ? kits[0].MaterialOf((int)wants.To) : null) ?? kit.MaterialOf((int)wants.To) ?? material;
				known = StructureTints.Of(plain, wants.Tint, moss);
			}
			worn.Add(material, known);
			return known;
		}

		/// <summary>The colours of everything it wears, seen from so far off that a surface is one colour.</summary>
		private Color32[] Sheet()
		{
			return PieceFar.Sheet(surface =>
			{
				foreach (SurfaceDress entry in dress)
				{
					if (entry.From != surface) continue;
					// A material of the style's own: its picture is not known here, its colour is.
					Color tint = entry.Material != null && entry.Material.HasProperty("_BaseColor") ? entry.Material.GetColor("_BaseColor") : entry.Tint;
					return (entry.To, tint);
				}
				return (surface, Color.white);
			});
		}
	}
}
