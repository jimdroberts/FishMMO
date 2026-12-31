using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>From a few choices to a finished building. The same choices give the same building everywhere.</summary>
	public static class StructureGenerator
	{
		/// <summary>Builds what a spec asks for with the built-in kit.</summary>
		public static StructureBuilt Make(StructureSpec spec) => Make(spec, BuiltinKit.Instance, Builtin);

		/// <param name="kit">Where variants are picked from.</param>
		/// <param name="models">The nearest geometry of a piece.</param>
		public static StructureBuilt Make(StructureSpec spec, IStructureKit kit, Func<StructurePiece, PieceModel> models)
		{
			StructureType type = TypeOf(spec);
			StructureStyleData style = StyleOf(spec, type);
			return Make(spec, type, style, string.IsNullOrEmpty(spec.Style) && type?.Palette != null ? type.Palette : style.Palette, kit, models);
		}

		/// <summary>
		/// Builds in exactly the style given: one put together at run time, with materials of its own say. The spec's own style
		/// is not looked at.
		/// </summary>
		/// <param name="kit">Where variants are picked from; null is the built-in kit.</param>
		/// <param name="models">The nearest geometry of a piece; null is the built-in kit's.</param>
		public static StructureBuilt Make(StructureSpec spec, StructureStyleData style, IStructureKit kit = null, Func<StructurePiece, PieceModel> models = null)
		{
			if (style == null) throw new ArgumentNullException(nameof(style));
			return Make(spec, TypeOf(spec), style, style.Palette, kit ?? BuiltinKit.Instance, models ?? Builtin);
		}

		/// <summary>Builds a type of the caller's own, one that need not be in the list: a building made for one place only.</summary>
		/// <param name="kit">Where variants are picked from; null is the built-in kit.</param>
		/// <param name="models">The nearest geometry of a piece; null is the built-in kit's.</param>
		public static StructureBuilt Make(StructureSpec spec, StructureType type, StructureStyleData style, IStructureKit kit = null, Func<StructurePiece, PieceModel> models = null)
		{
			if (type == null) throw new ArgumentNullException(nameof(type));
			if (style == null) throw new ArgumentNullException(nameof(style));
			return Make(spec, type, style, style.Palette, kit ?? BuiltinKit.Instance, models ?? Builtin);
		}

		/// <summary>The built-in kit's geometry of a piece.</summary>
		internal static PieceModel Builtin(StructurePiece piece) => BuiltinKit.Instance.Model(piece, 0);

		private static StructureType TypeOf(StructureSpec spec)
		{
			StructureType type = StructureTypes.Find(spec.Type);
			if (type == null && !string.IsNullOrEmpty(spec.Type)) throw new ArgumentException($"There is no structure type called {spec.Type}.");
			return type;
		}

		private static StructureBuilt Make(StructureSpec spec, StructureType type, StructureStyleData style, StructurePalette palette, IStructureKit kit, Func<StructurePiece, PieceModel> models)
		{
			var built = new StructureBuilt
			{
				Spec = spec,
				Type = type,
				Style = style,
				Palette = palette,
				Lot = type?.Lot ?? spec.Lot,
				Height = type?.Height ?? StructureMeasures.MaxHeight,
			};
			var build = new StructureBuild(built, spec, type, style);
			if (type != null) type.Build(build);
			else built.Plan = build.House(spec);

			Pick(built, kit, spec.Seed);
			// A little wear is not yet a house nobody lives in.
			if (spec.Decay > 0.15f) built.Cold = true;
			StructureDecay.Apply(built, spec.Decay, models);
			built.OwnMarks = built.Marks.Count;
			Relight(built, models);
			return built;
		}

		/// <summary>Asks the parts again what burns in them: call it after pieces were changed.</summary>
		public static void Relight(StructureBuilt built, Func<StructurePiece, PieceModel> models)
		{
			built.Marks.RemoveRange(built.OwnMarks, built.Marks.Count - built.OwnMarks);
			foreach (StructurePiece piece in built.Everything()) Bring(built, models(piece), piece);
		}

		private static StructureStyleData StyleOf(StructureSpec spec, StructureType type)
		{
			StructureStyleData style = StructureStyles.Find(spec.Style);
			if (style != null) return style;
			if (!string.IsNullOrEmpty(spec.Style)) return StructureStyles.For(spec.Style);
			if (type != null && !string.IsNullOrEmpty(type.Style)) return StructureStyles.Find(type.Style) ?? StructureStyles.For(type.Style);
			return StructureStyles.For(type != null && type.Lands.Length > 0 ? type.Lands[0] : "any");
		}

		private static void Pick(StructureBuilt built, IStructureKit kit, int seed)
		{
			var last = new Dictionary<PieceRole, int>();
			int number = 0;
			StructurePiece Choose(StructurePiece piece)
			{
				number++;
				if (piece.Variant >= 0) return piece;
				last.TryGetValue(piece.Role, out int before);
				piece.Variant = StructurePicker.Choose(kit, piece, piece.Storey, StructureRandom.Mix((uint)seed * 31u + (uint)number * 7919u), before - 1);
				last[piece.Role] = piece.Variant + 1;
				return piece;
			}
			for (int i = 0; i < built.Pieces.Count; i++) built.Pieces[i] = Choose(built.Pieces[i]);
			for (int i = 0; i < built.Moving.Count; i++)
			{
				MovingPiece moving = built.Moving[i];
				moving.Piece = Choose(moving.Piece);
				built.Moving[i] = moving;
			}
		}

		/// <summary>The flames, lamps and smoke a piece brings along.</summary>
		private static void Bring(StructureBuilt built, PieceModel model, StructurePiece piece)
		{
			if (model == null) return;
			foreach (StructureMark mark in model.Marks)
			{
				if (built.Cold && (mark.Kind != MarkKind.Magic || !model.MagicLasts)) continue;
				built.Marks.Add(new StructureMark(mark.Kind, piece.ToBuilding(mark.Position), mark.Size * Math.Max(piece.Scale.x, piece.Scale.y), mark.Colour));
			}
		}
	}
}
