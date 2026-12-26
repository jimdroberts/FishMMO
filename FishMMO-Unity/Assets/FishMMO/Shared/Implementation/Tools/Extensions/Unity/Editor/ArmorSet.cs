#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a folder of armour models is imported as: the item each piece is the model of, and what that piece does to the
	/// body it is worn on. Made in the set's folder the first time <see cref="ArmorSetImporter"/> finds it, and yours to
	/// change after that. Only the editor reads it.
	/// </summary>
	public sealed class ArmorSet : ScriptableObject
	{
		[Serializable]
		public sealed class Piece
		{
			[Tooltip("The slot the piece is worn in. Its model is the file named after it.")]
			public ItemSlot Slot;

			[Tooltip("The item drawn with this piece: found by this name, or made when there is none.")]
			public string ItemName;

			[Tooltip("The parts of the body this piece covers completely, left out while it is worn.")]
			public BodyRegion[] HiddenRegions = Array.Empty<BodyRegion>();

			[Tooltip("Shapes the wearer's head or body takes while this is worn, such as EarsTucked under a hood.")]
			public BlendShapeProfile WornShapes = new BlendShapeProfile();
		}

		public Piece[] Pieces = Array.Empty<Piece>();

		/// <summary>The set's six pieces with the usual names, and what such pieces usually cover.</summary>
		public static Piece[] Usual(string prefix)
		{
			return new[]
			{
				new Piece
				{
					Slot = ItemSlot.Head, ItemName = prefix + " Helmet",
					WornShapes = new BlendShapeProfile { Entries = new[] { new BlendShapeEntry { Name = "EarsTucked", Value = 100f } } },
				},
				new Piece { Slot = ItemSlot.Chest, ItemName = prefix + " Tunic", HiddenRegions = new[] { BodyRegion.Torso } },
				new Piece { Slot = ItemSlot.Shoulders, ItemName = prefix + " Shoulders" },
				new Piece { Slot = ItemSlot.Hands, ItemName = prefix + " Gloves", HiddenRegions = new[] { BodyRegion.Hands } },
				new Piece { Slot = ItemSlot.Legs, ItemName = prefix + " Leggings", HiddenRegions = new[] { BodyRegion.Legs } },
				new Piece { Slot = ItemSlot.Feet, ItemName = prefix + " Boots", HiddenRegions = new[] { BodyRegion.Feet } },
			};
		}
	}
}
#endif
