using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// The building being worked on: make it, change it piece by piece, take a change back, check it, bake it. The page shows
	/// one of these and does nothing itself.
	/// </summary>
	public sealed class StructureSession
	{
		private const int UndoSteps = 100;

		/// <summary>The pieces as they were at one moment.</summary>
		private struct Moment
		{
			public StructurePiece[] Pieces;
			public MovingPiece[] Moving;
		}

		private readonly List<Moment> undo = new List<Moment>();
		private readonly List<Moment> redo = new List<Moment>();
		private readonly List<StructurePiece> pieces = new List<StructurePiece>();
		private StructureLayout look;
		private TriangleSoup soup;
		private int soupStorey;

		public StructurePresetData Data { get; private set; } = new StructurePresetData();

		/// <summary>
		/// The kits' prefabs; null before there is a kit. Read it anew each time: after another scene was opened these are other
		/// ones, for the editor lets go of what only code holds.
		/// </summary>
		public KitModels Models
		{
			get
			{
				if (models != null && models.Gone) models = models.Again() ?? models;
				return models;
			}
			private set => models = value;
		}

		private KitModels models;
		private KitModels lookOf;

		/// <summary>The building; null before the first.</summary>
		public StructureBuilt Built { get; private set; }

		/// <summary>The plan of the house it is; null for anything else.</summary>
		public StructurePlan Plan => Built?.Plan;

		public StructureReport Report { get; private set; }

		/// <summary>Every piece: those that stand still, then those that move.</summary>
		public IReadOnlyList<StructurePiece> Pieces => pieces;

		/// <summary>The chosen piece's place in <see cref="Pieces"/>, or −1.</summary>
		public int Selected { get; private set; } = -1;

		/// <summary>True once a piece was changed by hand.</summary>
		public bool Edited { get; private set; }

		public bool CanUndo => undo.Count > 0;
		public bool CanRedo => redo.Count > 0;

		/// <summary>The space it takes.</summary>
		public Bounds Size { get; private set; }

		/// <summary>The highest floor anything stands on.</summary>
		public int TopStorey { get; private set; }

		/// <summary>Raised after anything changed.</summary>
		public event Action Changed;

		public StructureSession(StructureKitSet kits)
		{
			UseKit(kits);
		}

		public void UseKit(StructureKitSet kits)
		{
			Models = kits == null ? null : new KitModels(kits);
			if (Built == null) return;
			// A building changed by hand keeps its pieces; any other picks again from the new slots.
			if (Edited) Touched();
			else Generate();
		}

		/// <summary>Starts from a preset, keeping the seed it was saved with.</summary>
		public void Load(StructurePresetData data)
		{
			Data = data.Clone();
			Edited = false;
			Generate();
		}

		/// <summary>Starts from a kind of building as it is by itself.</summary>
		public void Load(StructureType type)
		{
			Load(new StructurePresetData { Name = type.Name, Description = type.Description, OwnColours = false, Spec = new StructureSpec { Type = type.Id, Lot = type.Lot } });
		}

		/// <summary>Opens a finished building with the changes made to it.</summary>
		public void Load(StructureDesign design)
		{
			if (design.Kit != null) Models = new KitModels(StructureAssets.Set(design.Kit));
			Load(design.Data);
			if (!design.Edited) return;
			Restore(new Moment { Pieces = design.Pieces.ToArray(), Moving = design.Moving.ToArray() });
			Edited = true;
			Touched();
		}

		/// <summary>Makes the building again from its choices. Changes made by hand go; one step back brings them back.</summary>
		public void Generate()
		{
			if (Built != null && Edited) Remember();
			else
			{
				undo.Clear();
				redo.Clear();
			}
			Built = Models != null ? StructureGenerator.Make(Data.Spec, Models.Kits, Models.Model) : StructureGenerator.Make(Data.Spec);
			Dress();
			Selected = -1;
			Edited = false;
			Touched();
		}

		/// <summary>The next building of the same kind.</summary>
		public void NewSeed()
		{
			Data.Spec.Seed = (int)(StructureRandom.Mix((uint)Data.Spec.Seed + 0x51ED27u) & 0xFFFFF);
			Generate();
		}

		/// <summary>Wears the colours as they are now; its shape stays.</summary>
		public void Recolour()
		{
			if (Built == null) return;
			Dress();
			Changed?.Invoke();
		}

		private void Dress()
		{
			if (Data.OwnColours) Built.Palette = Data.Palette;
			else
			{
				bool own = string.IsNullOrEmpty(Data.Spec.Style) && Built.Type?.Palette != null;
				Built.Palette = own ? Built.Type.Palette : Built.Style.Palette;
				// Where a person starts from when they want colours of their own.
				Data.Palette = Built.Palette.Clone();
			}
			DropLook();
		}

		private void DropLook()
		{
			if (look != null) UnityEngine.Object.DestroyImmediate(look);
			look = null;
		}

		/// <summary>What a material of the kits is drawn with on this building.</summary>
		public Material Worn(Material material)
		{
			KitModels kits = Models;
			if (material == null || kits == null || Built == null) return material;
			if (look == null || lookOf != kits)
			{
				DropLook();
				lookOf = kits;
				look = ScriptableObject.CreateInstance<StructureLayout>();
				look.hideFlags = HideFlags.HideAndDontSave;
				look.Wear(kits.Kits, Built.Palette, Built.Style, Built.Cold);
			}
			foreach (StructureKit kit in kits.Kits.Kits)
			{
				if (kit.TryGetSurface(material, out _)) return look.Dress(kit, material);
			}
			return material;
		}

		// ── What was done ──

		private Moment Now() => new Moment { Pieces = Built.Pieces.ToArray(), Moving = Built.Moving.ToArray() };

		private void Restore(Moment moment)
		{
			Built.Pieces.Clear();
			Built.Pieces.AddRange(moment.Pieces);
			Built.Moving.Clear();
			Built.Moving.AddRange(moment.Moving);
		}

		private void Remember()
		{
			undo.Add(Now());
			if (undo.Count > UndoSteps) undo.RemoveAt(0);
			redo.Clear();
		}

		private void Touched()
		{
			pieces.Clear();
			pieces.AddRange(Built.Everything());
			Func<StructurePiece, PieceModel> models = Geometry;
			StructureGenerator.Relight(Built, models);
			Size = StructureLayout.Measure(Built, models);
			TopStorey = 0;
			foreach (StructurePiece piece in pieces) TopStorey = Math.Max(TopStorey, piece.Storey);
			soup = null;
			Report = null;
			Changed?.Invoke();
		}

		private PieceModel Geometry(StructurePiece piece) => Models != null ? Models.Model(piece) : BuiltinKit.Instance.Model(piece, 0);

		public void Undo() => Step(undo, redo);
		public void Redo() => Step(redo, undo);

		private void Step(List<Moment> from, List<Moment> to)
		{
			if (from.Count == 0) return;
			to.Add(Now());
			Restore(from[from.Count - 1]);
			from.RemoveAt(from.Count - 1);
			Selected = -1;
			Edited = true;
			Touched();
		}

		// ── Finding and changing pieces ──

		/// <summary>The piece a ray meets first among the floors shown, or −1.</summary>
		public int Pick(Ray ray, int topStorey, out Vector3 point)
		{
			if (soup == null || soupStorey != topStorey)
			{
				soup = new TriangleSoup();
				soupStorey = topStorey;
				for (int i = 0; Models != null && i < pieces.Count; i++)
				{
					if (!Shown(pieces[i], topStorey)) continue;
					PieceModel model = Models.Model(pieces[i]);
					if (model != null) soup.Add(model, pieces[i], i);
				}
			}
			int hit = soup.Cast(ray.origin, ray.direction, 1000f, false, out float distance);
			point = ray.origin + ray.direction * distance;
			return hit;
		}

		/// <summary>True for a piece that belongs to the floors up to one, seen from above: its ceiling is left off.</summary>
		public static bool Shown(StructurePiece piece, int topStorey) => piece.Storey <= topStorey && !(piece.Storey == topStorey && piece.Role == PieceRole.Ceiling);

		public void Select(int index)
		{
			Selected = index >= 0 && index < pieces.Count ? index : -1;
			Changed?.Invoke();
		}

		/// <summary>Changes the chosen piece.</summary>
		public void Change(Func<StructurePiece, StructurePiece> change)
		{
			if (Selected < 0) return;
			Remember();
			StructurePiece changed = change(pieces[Selected]);
			int still = Built.Pieces.Count;
			if (Selected < still) Built.Pieces[Selected] = changed;
			else
			{
				MovingPiece moving = Built.Moving[Selected - still];
				moving.Piece = changed;
				Built.Moving[Selected - still] = moving;
			}
			Edited = true;
			Touched();
		}

		/// <summary>Gives the chosen piece the next prefab of its slot, or the one before.</summary>
		public void Swap(int step)
		{
			if (Selected < 0 || Models == null) return;
			StructurePiece piece = pieces[Selected];
			int count = Models.Kits.VariantCount(piece.Role);
			if (count < 2) return;
			Change(p =>
			{
				p.Variant = ((p.Variant + step) % count + count) % count;
				p.Facing = Models.Kits.Variant(p.Role, p.Variant).Facing;
				return p;
			});
		}

		public void Turn(float degrees) => Change(p =>
		{
			p.Yaw = Mathf.Repeat(p.Yaw + degrees, 360f);
			return p;
		});

		public void Move(Vector3 by) => Change(p =>
		{
			p.Position += by;
			return p;
		});

		public void Delete()
		{
			if (Selected < 0) return;
			Remember();
			int still = Built.Pieces.Count;
			if (Selected < still) Built.Pieces.RemoveAt(Selected);
			else Built.Moving.RemoveAt(Selected - still);
			Selected = -1;
			Edited = true;
			Touched();
		}

		/// <summary>Puts a new piece down and chooses it.</summary>
		public void Place(PieceRole role, int variant, Vector3 at, float yaw)
		{
			int storey = Mathf.Clamp(Mathf.FloorToInt((at.y + 0.3f - StructureMeasures.Plinth) / StructureMeasures.Storey), 0, 8) + (Plan?.Ground ?? 0);
			Remember();
			var piece = new StructurePiece(role, Facing.Any, new Vector3(Snap(at.x), Mathf.Max(0f, at.y), Snap(at.z)), yaw, storey) { Variant = variant };
			if (Models != null && variant < Models.Kits.VariantCount(role)) piece.Facing = Models.Kits.Variant(role, variant).Facing;
			Built.Pieces.Add(piece);
			Selected = Built.Pieces.Count - 1;
			Edited = true;
			Touched();
		}

		private static float Snap(float v) => Mathf.Round(v * 10f) / 10f;

		/// <summary>Walks through it and looks for faults; the answer stays until something changes.</summary>
		public StructureReport Check()
		{
			if (Report == null && Models != null && Built != null) Report = StructureCheck.Run(Built, Models.Model);
			return Report;
		}

		public StructureBaker.Result Bake(string name, string folder = StructureAssets.HouseFolder) => StructureBaker.Bake(name, Built, Models, folder);

		/// <summary>The building as it stands, to be saved next to its prefab and opened again.</summary>
		public StructureDesign ToDesign()
		{
			var design = ScriptableObject.CreateInstance<StructureDesign>();
			design.Data = Data.Clone();
			design.Kit = Models?.Kit;
			design.Edited = Edited;
			if (Edited)
			{
				design.Pieces = new List<StructurePiece>(Built.Pieces);
				design.Moving = new List<MovingPiece>(Built.Moving);
			}
			return design;
		}
	}
}
