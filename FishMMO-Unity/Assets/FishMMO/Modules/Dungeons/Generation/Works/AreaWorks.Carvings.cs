using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// Which of the things that are made out of numbers stand by themselves, so that a model can be shown in their place.
	public sealed partial class AreaWorks
	{
		private const string GreatName = "Great ";

		/// <summary>The kinds that are one object each, or a small group; what covers cliffs, spans a gap or hangs on a line has to be made for its place.</summary>
		private static readonly WorkKind[] Alone =
		{
			WorkKind.Spires, WorkKind.Adrift, WorkKind.Boulders, WorkKind.Fungi, WorkKind.Giants, WorkKind.Kings, WorkKind.Obelisks, WorkKind.Bowls, WorkKind.Ribs, WorkKind.Slabs,
			WorkKind.Candles, WorkKind.Urns, WorkKind.Books, WorkKind.Weapons, WorkKind.Statues, WorkKind.Tombs,
		};

		private static readonly AreaMark[] AloneMarks = { AreaMark.Colossus, AreaMark.Skull, AreaMark.Sword, AreaMark.Tree, AreaMark.Pyramid, AreaMark.Bell, AreaMark.Anvil };

		private static bool ByItself(AreaPiece piece) => piece.Stone && (piece.Place == PiecePlace.Middle || piece.Place == PiecePlace.Corner || piece.Place == PiecePlace.Open);

		/// <summary>The name a thing's model goes by, or null for what cannot be exchanged.</summary>
		public string CarvingAt(int index)
		{
			Thing thing = things[index];
			if (thing.OnWall)
			{
				return null;
			}
			if (thing.Mark != AreaMark.None)
			{
				return Array.IndexOf(AloneMarks, thing.Mark) >= 0 ? GreatName + thing.Mark : null;
			}
			if (thing.Kind == WorkKind.Piece)
			{
				return ByItself(thing.Piece) ? thing.Piece.Name : null;
			}
			return Array.IndexOf(Alone, thing.Kind) >= 0 ? thing.Kind.ToString() : null;
		}

		/// <summary>Everything a model can be shown in place of, in the designs there are: landmarks first, each with whether it is one.</summary>
		public static List<(string Name, bool Great)> Carvings()
		{
			var known = new HashSet<string>();
			List<(string, bool)> great = new List<(string, bool)>(), small = new List<(string, bool)>();
			void Add(string name, bool large)
			{
				if (known.Add(name))
				{
					(large ? great : small).Add((name, large));
				}
			}
			foreach (AreaDesign design in AreaDesigns.All)
			{
				if (Array.IndexOf(AloneMarks, design.Mark) >= 0)
				{
					Add(GreatName + design.Mark, true);
				}
				if (design.Landmark != null && ByItself(design.Landmark))
				{
					Add(design.Landmark.Name, true);
				}
				foreach (AreaWork work in design.Works)
				{
					if (work.Kind == WorkKind.Piece ? ByItself(work.Piece) : Array.IndexOf(Alone, work.Kind) >= 0)
					{
						Add(work.Kind == WorkKind.Piece ? work.Piece.Name : work.Kind.ToString(), work.Kind == WorkKind.Kings || work.Kind == WorkKind.Giants);
					}
				}
			}
			great.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));
			small.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));
			great.AddRange(small);
			return great;
		}

		/// <summary>Where a thing stands and which way it looks.</summary>
		public Matrix4x4 FrameOf(int index)
		{
			Thing thing = things[index];
			var way = new Vector3(thing.Way.x, 0f, thing.Way.z);
			return Matrix4x4.TRS(thing.At, way.sqrMagnitude > 1e-3f ? Quaternion.LookRotation(way) : Quaternion.Euler(0f, thing.Seed % 360, 0f), Vector3.one);
		}
	}
}
