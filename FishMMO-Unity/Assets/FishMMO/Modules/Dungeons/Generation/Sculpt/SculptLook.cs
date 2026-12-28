using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How the rock of a sculpted place breaks and wears.</summary>
	public enum SculptStyle : byte
	{
		/// <summary>Broken rock: blocks, brows, ledges.</summary>
		Rock,
		/// <summary>Limestone worn by water: flutes down the walls, pockets, soft edges.</summary>
		Karst,
		/// <summary>Upright columns with flat faces, broken off at different heights.</summary>
		Basalt,
		/// <summary>Long smooth hollows.</summary>
		Ice,
		/// <summary>A pipe with ribs and a ledge along it where the lava once stood.</summary>
		LavaTube,
		/// <summary>Rock split into large slanting faces.</summary>
		Crystal,
		/// <summary>Knobs and shelves grown over one another.</summary>
		Coral,
		/// <summary>Beds of salt, one a little farther out than the next.</summary>
		Salt,
		/// <summary>Sand, earth, moss: nothing steep that does not have to be.</summary>
		Sand,
		/// <summary>Grey dust and boulders.</summary>
		Regolith,
	}

	/// <summary>A set of kits that says what each one's skins are like.</summary>
	public interface IDungeonSculptLooks : IDungeonSculptSet
	{
		/// <summary>By the dungeon's numbers for its kits; one that is off is built from pieces.</summary>
		IReadOnlyList<SculptLook> Sculpts { get; }
	}

	/// <summary>What a kit's caves and open country are sculpted like. A kit without one is built from pieces.</summary>
	[Serializable]
	public struct SculptLook
	{
		[Tooltip("Off: this kit's caves and open country are built from its pieces.")]
		public bool On;
		public SculptStyle Style;
		[Tooltip("How far the rock breaks out and lies back, over the style's usual.")]
		[Range(0f, 2f)] public float Rough;
		[Tooltip("How much of its room the rock takes: 0 wide halls, 1 tight and winding.")]
		[Range(0f, 1f)] public float Tight;
		[Tooltip("How uneven the ground is, over the usual.")]
		[Range(0f, 1.5f)] public float Ground;

		/// <summary>A style as it usually is.</summary>
		public static SculptLook Of(SculptStyle style) => new SculptLook { On = true, Style = style, Rough = 1f, Tight = 0.5f, Ground = 1f };
	}
}
