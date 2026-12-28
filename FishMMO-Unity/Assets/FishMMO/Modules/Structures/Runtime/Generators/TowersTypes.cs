using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Watchtowers, bell towers, lighthouses, mage towers.</summary>
	internal static partial class TowersTypes
	{
		internal static void Add(List<StructureType> list)
		{
			list.Add(new StructureType("tower.round", "Round tower", "A round stone tower with a stair along its wall, a fighting platform and a fire on top.", RoundTower)
				.In("temperate", "mountain", "coast", "cold", "desert").Size(13f, 14f, 27.5f).Budget(90000).Walked()
				.Whole("Floors", 1, 5, 0, "Floors under the platform. 0 lets the seed choose.")
				.Number("Radius", 3.2f, 4.5f, 0f, "From the middle to the outside of the wall. 0 lets the seed choose.")
				.Choice("Top", new[] { "Battlements", "Pointed roof" }, -1, "What stands on the platform.")
				.Tick("Buttresses", true, "Leaning piers round the foot."));
			Square(list);
			Lookouts(list);
			Harbours(list);
			Marvels(list);
		}

		private static void RoundTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			float r = b.Number("Radius"), top = StructureMeasures.Plinth + floors * StructureBuild.High;
			bool roofed = b.Choice("Top") == "Pointed roof";
			const float plinth = StructureMeasures.Plinth;
			var scale = new Vector3(r / 3f, 1f, r / 3f);

			// The foot, and steps to a door that stands 0.4 m up.
			b.RoundRing(new Vector3(0f, plinth, 0f), r, PieceRole.RoundFoot);
			b.Steps(new Vector3(0f, 0f, r * 1.06f + StructureBuild.StairRun(plinth)), 0f, plinth, 1.8f);
			b.Door(PieceRole.DoorLeaf, new Vector3(-StructureMeasures.DoorWidth * 0.5f * scale.x, plinth, r - 0.25f), 0f, 100f, new Vector3(scale.x, 1f, 1f));
			b.Ring(PieceRole.Torch, new Vector3(0f, plinth + 1.75f, 0f), r * 0.99f, 2, -23f, 46f);

			Func<int, bool> open = null;
			int last = 6;
			for (int i = 0; i <= floors; i++)
			{
				b.Storey = i;
				var floor = new Vector3(0f, plinth + i * StructureBuild.High, 0f);
				b.RoundFloor(floor, r, i == 0 ? Facing.Stone : i == floors ? Facing.Stone : Facing.Board, open);
				b.Goal(i == floors ? "the platform" : $"floor {i + 1}", floor + StructureMath.Turn(new Vector3(0f, 0f, 0.8f * scale.x), last * 30f + 60f));
				if (i == floors) break;

				int turned = b.Random.Range(3);
				int storey = i;
				b.RoundRing(floor, r, k =>
				{
					if (storey == 0) return k == 0 ? PieceRole.RoundDoor : PieceRole.RoundWall;
					if ((k + turned) % 3 != 0) return PieceRole.RoundWall;
					return storey == floors - 1 && !b.Is("cold", "desert") ? PieceRole.RoundWindow : PieceRole.RoundSlit;
				});
				if (i > 0) b.RoundRing(floor, r, PieceRole.RoundBand);
				// The last one looks up through the hatch.
				if (i < floors - 1) b.Closed(floor + new Vector3(0.4f, 1.65f, 0.3f));
				open = b.RoundStair(floor, r, last);
				last = (last + 7) % 12;
			}

			// The platform stands out over the wall on corbels.
			var platform = new Vector3(0f, top, 0f);
			b.RoundRing(platform, r, PieceRole.RoundMachicolation);
			b.RoundRing(platform, r, PieceRole.RoundParapet);
			b.RoundRing(platform - new Vector3(0f, StructureMeasures.Slab, 0f), r, PieceRole.RoundBand);
			if (roofed)
			{
				float eaves = 2.4f;
				for (int k = 0; k < 6; k++) b.Add(PieceRole.DeckPost, platform + StructureMath.Turn(new Vector3(0f, 0f, r * 0.94f), 15f + k * 60f), 15f + k * 60f, Facing.Any, new Vector3(1f, eaves / 2.4f, 1f));
				b.ConeRoof(platform + new Vector3(0f, eaves, 0f), r * 1.2f, r * (0.9f + 0.6f * b.Pitch));
			}
			else
			{
				float away = last * 30f + 150f;
				b.Add(PieceRole.Brazier, platform + StructureMath.Turn(new Vector3(0f, 0f, 0.5f * scale.x), away));
				Vector3 pole = platform + StructureMath.Turn(new Vector3(0f, 0f, r * 0.84f), away);
				b.Add(PieceRole.Flagpole, pole);
				b.Swaying(PieceRole.Flag, pole + new Vector3(0f, 4f, 0f), b.Random.Range(8) * 45f, 7f, new Vector3(0f, 1f, 0f), 0.25f);
			}

			b.Storey = 0;
			if (b.Tick("Buttresses"))
			{
				for (int k = 2; k <= 10; k += 2) b.Add(TowersPart.Buttress, StructureMath.Turn(new Vector3(0f, plinth, r * 0.985f), k * 30f), k * 30f);
			}
		}
	}
}
