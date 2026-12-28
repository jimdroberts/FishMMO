using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Roofs and round towers.</summary>
	public sealed partial class StructureBuild
	{
		/// <summary>
		/// A roof over a rectangle of 2 m cells, its eaves on y: tiles, ridge, and the walls in the triangles of its open ends.
		/// Flat gives a roof to stand on behind a parapet.
		/// </summary>
		/// <param name="middle">The middle of the rectangle, on the height of the wall tops.</param>
		/// <param name="form">Any takes the style's, or lets the seed choose.</param>
		/// <param name="pitch">Metres up for each metre in; 0 takes the style's.</param>
		/// <param name="ridgeAlongX">Null runs the ridge along the longer side.</param>
		public void Roof(Vector3 middle, int wide, int deep, RoofForm form = RoofForm.Any, float pitch = 0f, Facing cover = Facing.Any, bool? ridgeAlongX = null, Facing gables = Facing.Any)
		{
			if (form == RoofForm.Any) form = Style.RoofForm != RoofForm.Any ? Style.RoofForm : Random.Pick(RoofForm.Gable, RoofForm.Hip);
			if (form == RoofForm.Flat)
			{
				FlatRoof(middle, wide, deep);
				return;
			}
			Roofs(middle, wide, deep, cover, gables, new WingPlan { Width = wide, Depth = deep, Storeys = 1, Roof = form, Pitch = pitch > 0f ? pitch : Style.Pitch, RidgeAlongX = ridgeAlongX ?? wide >= deep });
		}

		/// <summary>
		/// Roofs over several rectangles that meet: a cross, an L. Each wing gives its corner, size, form, pitch and ridge in
		/// cells of a grid <paramref name="wide"/> × <paramref name="deep"/> about the middle. All start at one height.
		/// </summary>
		public void Roofs(Vector3 middle, int wide, int deep, Facing cover, Facing gables, params WingPlan[] wings)
		{
			if (cover == Facing.Any) cover = Cover == Facing.Adobe ? Facing.Shingle : Cover;
			cover = Style.Covered(cover);
			if (gables == Facing.Any) gables = Style.Upper == Facing.Any ? Facing.Stone : Style.Upper;
			var plan = new StructurePlan
			{
				Width = wide, Depth = deep,
				Spec = new StructureSpec { Purpose = StructurePurpose.Barn, Seed = (int)(Random.Next() >> 1), RoofCover = cover, UpperWalls = gables, GroundWalls = gables, Dormers = false, Chimney = false, Furnished = false },
			};
			foreach (WingPlan wing in wings)
			{
				wing.Storeys = 1;
				plan.Wings.Add(wing);
			}
			int storey = Storey;
			using (At(middle - new Vector3(0f, plan.FloorHeight(1), 0f)))
			{
				Storey--;
				Place(StructureAssembler.RoofOnly(plan), 0);
			}
			Storey = storey;
		}

		/// <summary>A flat roof to stand on, its top on the height given, a parapet round it.</summary>
		/// <param name="battlements">Merlons instead of a plain parapet.</param>
		/// <param name="skip">Leaves cells open where a stair comes up.</param>
		public void FlatRoof(Vector3 middle, int wide, int deep, bool battlements = false, Func<int, int, bool> skip = null, bool parapet = true)
		{
			using (At(middle))
			{
				float x = wide * Cell * 0.5f, z = deep * Cell * 0.5f;
				Cells(PieceRole.FlatRoof, -x, -z, wide, deep, 0f, Cover == Facing.Adobe ? Facing.Any : battlements ? Facing.Stone : Facing.Any, skip);
				if (parapet) Parapet(wide, deep, battlements);
			}
		}

		/// <summary>A parapet or battlements round a rectangle of cells, on the height of the present space.</summary>
		public void Parapet(int wide, int deep, bool battlements = false)
		{
			float x = wide * Cell * 0.5f, z = deep * Cell * 0.5f;
			Enum wall = battlements ? PieceRole.Battlement : PieceRole.Parapet, corner = battlements ? PieceRole.BattlementCorner : PieceRole.ParapetPost;
			Facing facing = battlements ? Facing.Any : Walling;
			var corners = new[] { new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z), new Vector3(-x, 0f, -z) };
			for (int i = 0; i < 4; i++)
			{
				Run(wall, corners[i], corners[(i + 1) % 4], Cell, facing);
				Add(corner, corners[i], 90f * i);
			}
		}

		/// <summary>A pointed round roof, its eaves on the point.</summary>
		/// <param name="radius">Out to the eaves: the wall's radius and 0.4 m more.</param>
		public void ConeRoof(Vector3 centre, float radius, float height, Facing cover = Facing.Any, bool tip = true)
		{
			if (cover == Facing.Any) cover = Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
			var scale = new Vector3(radius / 3.4f, height / 4f, radius / 3.4f);
			for (int i = 0; i < 12; i++) Add(PieceRole.ConeRoof, centre, i * 30f, cover, scale);
			if (tip) Add(PieceRole.ConeTip, centre + new Vector3(0f, height, 0f));
		}

		// ── Round towers: twelve pieces to a ring ──

		/// <summary>One part all round, 30° each, stretched to a radius measured to the outside of the wall.</summary>
		/// <param name="pick">The part for each of the twelve, by number: 0 faces the street, 3 is +x. Null leaves a gap.</param>
		public void RoundRing(Vector3 centre, float radius, Func<int, Enum> pick, Facing facing = Facing.Any, float tall = 1f)
		{
			var scale = new Vector3(radius / BuiltinPieces.RoundOuter, tall, radius / BuiltinPieces.RoundOuter);
			for (int i = 0; i < 12; i++)
			{
				Enum part = pick(i);
				if (part != null) Add(part, centre, i * 30f, facing, scale);
			}
		}

		public void RoundRing(Vector3 centre, float radius, Enum part, Facing facing = Facing.Any, float tall = 1f) => RoundRing(centre, radius, _ => part, facing, tall);

		/// <summary>
		/// A stair along the inside of a round wall up to the next floor, 3.2 m higher, ending at a joint between two of the
		/// twelve pieces.
		/// </summary>
		/// <param name="last">The piece the stair ends beside: it lands at the start of the next one.</param>
		/// <returns>Which of the twelve the floor above has to leave open; give it to <see cref="RoundFloor"/>.</returns>
		public Func<int, bool> RoundStair(Vector3 centre, float radius, int last)
		{
			float r = radius / BuiltinPieces.RoundOuter, middle = 1.96f * r;
			float end = last * 30f + 15f, each = RoundStep(middle), start = end - 16f * each;
			RoundSteps(centre, middle, High, start, true, 1.02f * r);
			// A banister along the inner ends, up to the floor above. It also keeps tall heads out from under that floor's
			// rim, and feet from cutting in between the first steps from the side.
			float rail = 1.47f * r;
			Add(PieceRole.RailPost, centre + StructureMath.Turn(new Vector3(0f, StructureMeasures.Riser, rail), start + 0.2f * each), start + 0.2f * each);
			for (int i = 0; i < 10; i++)
			{
				float angle = start + each * (i + 0.5f);
				Add(PieceRole.RoundStairRail, centre + StructureMath.Turn(new Vector3(0f, (i + 1) * StructureMeasures.Riser, rail), angle), angle);
			}
			// Open as far back as the tallest on the stair need for their heads: twelve steps, and room for their shoulders.
			int open = (int)Math.Ceiling((12.6f * RoundStep(middle) + 0.36f / middle * 57.3f + 8f) / 30f);
			return i => ((last - i) % 12 + 12) % 12 < open;
		}

		/// <summary>A round floor, its top on the point. Where a stair comes up the inner half stays, with a railing.</summary>
		public void RoundFloor(Vector3 centre, float radius, Facing facing = Facing.Board, Func<int, bool> open = null)
		{
			var scale = new Vector3(radius / BuiltinPieces.RoundOuter, 1f, radius / BuiltinPieces.RoundOuter);
			for (int i = 0; i < 12; i++)
			{
				bool well = open != null && open(i);
				Add(well ? PieceRole.RoundFloorCore : PieceRole.RoundFloor, centre, i * 30f, facing, scale);
				if (well) Add(PieceRole.RoundRail, centre, i * 30f, Facing.Any, scale);
				// Where the floor breaks off above the foot of the stair, a rail across the gap.
				if (well && !open((i + 11) % 12))
				{
					float angle = i * 30f - 15f, r = scale.x;
					Add(PieceRole.Rail, centre + StructureMath.Turn(new Vector3(0f, 0f, 1.96f * r), angle), angle - 90f, Facing.Any, new Vector3(0.5f * r, 1f, 1f));
				}
			}
		}
	}
}
