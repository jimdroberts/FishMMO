using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The chambers between two rooms have the light and the air of their land, as its other rooms do, and what grows there. What
	// makes one remember them is carved into their own walls and piers, and that is the same trade in every land.
	public sealed partial class AreaDesign
	{
		/// <summary>Which chamber between two rooms it is the look of, or 0.</summary>
		public LinkKind Link { get; private set; }

		private Dictionary<LinkKind, AreaDesign> links;

		/// <summary>For a land that has no great area to take after: its kit's own light and air.</summary>
		private static readonly AreaDesign Plain = new AreaDesign(0, "Passage", "A way from one room to the next.") { Form = SpaceForm.Built };

		private static AreaDesign OfLink(DungeonPlan plan, DungeonSpace space, LinkKind kind)
		{
			List<AreaDesign> from = InLand(plan, space);
			AreaDesign land = from.Count == 0 ? Plain : from[(int)((DungeonRandom.Mix(plan.Seed, 0x11B7) % (ulong)from.Count + (ulong)space.Id) % (ulong)from.Count)];
			lock (land)
			{
				land.links ??= new Dictionary<LinkKind, AreaDesign>();
				if (!land.links.TryGetValue(kind, out AreaDesign made))
				{
					land.links.Add(kind, made = land.OfLink(kind));
				}
				return made;
			}
		}

		private AreaDesign OfLink(LinkKind kind)
		{
			AreaDesign made = OfRoom();
			var works = new List<AreaWork>();
			foreach (AreaWork work in made.Works)
			{
				// The walls are carved already, and its walks are narrow.
				if (work.Kind == WorkKind.Columns || work.Kind == WorkKind.Fans || work.Kind == WorkKind.Fronts || work.Kind == WorkKind.Arcades || work.Kind == WorkKind.Shelves || work.Kind == WorkKind.Wheels || work.Kind == WorkKind.Banners
					|| work.Kind == WorkKind.Bowls || work.Kind == WorkKind.Boulders || work.Kind == WorkKind.Obelisks || work.Kind == WorkKind.Slabs || work.Kind == WorkKind.Tombs || work.Kind == WorkKind.Statues || work.Kind == WorkKind.Piece && work.Piece.Place == PiecePlace.Wall)
				{
					continue;
				}
				works.Add(new AreaWork(work, work.Kind == WorkKind.Lamps ? Mathf.Min(1.1f, work.Much) : work.Much));
			}
			works.Add(new AreaWork(AreaPieces.FireStand, 1f));
			made.Works = works.ToArray();
			made.Mark = AreaMark.None;
			made.Landmark = null;
			made.Fall = FallKind.Water;
			made.Link = kind;
			return made;
		}
	}
}
