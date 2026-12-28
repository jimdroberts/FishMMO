#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A placed dungeon joined out of plain pieces: every face where it will stand, and everything solid. For the checks that
	/// look at whole dungeons and for the rock round them; the game joins its own from the prefabs.
	/// </summary>
	public static class DungeonJoin
	{
		/// <param name="piece">What stands in a slot; null leaves it out.</param>
		/// <param name="faces">Off for the solid parts alone.</param>
		public static DungeonMesh Of(DungeonBuild build, Func<ModularPiece, KitPiece> piece, bool faces = true)
		{
			var mesh = new DungeonMesh { Plan = build.Plan };
			mesh.Flames.AddRange(build.Flames);
			mesh.Barriers.AddRange(build.Barriers);
			mesh.Leaves.AddRange(build.Leaves);
			mesh.Props.AddRange(build.Props);
			mesh.Marks.AddRange(build.Marks);
			mesh.Pillars.AddRange(build.Pillars);
			foreach (ModularPiece placed in build.Pieces)
			{
				KitPiece shape = piece(placed);
				if (shape == null)
				{
					continue;
				}
				if (faces)
				{
					Faces(mesh, placed, shape);
				}
				Solid(mesh.Solid(placed.Group), placed, shape);
			}
			return mesh;
		}

		public static DungeonMesh Of(DungeonBuild build, KitPieceSet set, bool faces = true)
		{
			DungeonMesh mesh = Of(build, p => p.Slot == (int)DungeonRole.Furnishing ? null : set.Kit(p.Kit).Of((DungeonRole)p.Slot)[p.Variant], faces);
			foreach (DungeonProp prop in build.Props)
			{
				Furniture(mesh, prop, set.Furnishing(prop.Kit, prop.Piece)?.Of(prop.Variant));
			}
			return mesh;
		}

		/// <summary>A piece of furniture as the box it stops a body with; an arch as its two feet.</summary>
		private static void Furniture(DungeonMesh mesh, DungeonProp prop, DungeonDressing.Measure? measure)
		{
			if (prop.Soft || !(measure is DungeonDressing.Measure size) || !size.Collides)
			{
				return;
			}
			Vector3 facing = prop.Facing, right = new Vector3(facing.z, 0f, -facing.x);
			void Stand(float from, float to, float high)
			{
				Vector3 a = prop.Position + (right * from - facing * (size.Depth * 0.5f)) * prop.Scale, b = prop.Position + (right * to + facing * (size.Depth * 0.5f)) * prop.Scale + Vector3.up * (high * prop.Scale);
				Box(mesh.Solid(prop.Space), Vector3.Min(a, b), Vector3.Max(a, b));
			}
			float half = size.Width * 0.5f;
			if (prop.Piece == "PortalArch")
			{
				float foot = Mathf.Max(0.2f, (size.Width - 2.8f) * 0.5f);
				Stand(-half, -half + foot, 3f);
				Stand(half - foot, half, 3f);
				return;
			}
			Stand(-half, half, size.Height);
		}

		/// <summary>Turns by quarters, exactly.</summary>
		public static Vector3 Turn(Vector3 v, int quarters)
		{
			switch (quarters & 3)
			{
				case 1: return new Vector3(v.z, v.y, -v.x);
				case 2: return new Vector3(-v.x, v.y, -v.z);
				case 3: return new Vector3(-v.z, v.y, v.x);
				default: return v;
			}
		}

		private static void Faces(DungeonMesh mesh, in ModularPiece placed, KitPiece shape)
		{
			int quarters = Mathf.RoundToInt(placed.Yaw / 90f);
			foreach (DungeonMeshPart part in shape.Parts)
			{
				DungeonMeshPart into = mesh.Part(placed.Group, part.Surface, part.Variant + placed.Kit * KitVariants);
				int first = into.Positions.Count;
				for (int i = 0; i < part.Positions.Count; i++)
				{
					Vector4 t = part.Tangents[i];
					Vector3 along = Turn(new Vector3(t.x, t.y, t.z), quarters);
					into.Positions.Add(placed.Position + Turn(Vector3.Scale(part.Positions[i], placed.Scale), quarters));
					into.Normals.Add(Turn(part.Normals[i], quarters));
					into.Tangents.Add(new Vector4(along.x, along.y, along.z, t.w));
					into.Uv.Add(part.Uv[i]);
					into.Light.Add(Color.black);
					into.LightFrom.Add(Vector3.zero);
				}
				foreach (int index in part.Triangles)
				{
					into.Triangles.Add(first + index);
				}
			}
		}

		/// <summary>A part's variant says which of a kit's materials it wears; the kit's number is counted in on top of it.</summary>
		public const int KitVariants = 10000;

		private static void Solid(DungeonCollision into, in ModularPiece placed, KitPiece shape)
		{
			float turns = placed.Yaw / 90f;
			int quarters = Mathf.RoundToInt(turns);
			Vector3 at = placed.Position, scale = placed.Scale;
			// Only what a person placed stands askew, or is stretched.
			bool square = Mathf.Abs(turns - quarters) < 0.001f;
			float sin = Mathf.Sin(placed.Yaw * Mathf.Deg2Rad), cos = Mathf.Cos(placed.Yaw * Mathf.Deg2Rad);
			Vector3 Askew(Vector3 v) => new Vector3(v.x * cos + v.z * sin, v.y, v.z * cos - v.x * sin);
			Vector3 Stood(Vector3 v) => at + (square ? Turn(Vector3.Scale(v, scale), quarters) : Askew(Vector3.Scale(v, scale)));
			foreach ((Vector3 low, Vector3 high) in shape.Boxes)
			{
				if (square)
				{
					Vector3 a = Stood(low), b = Stood(high);
					Box(into, Vector3.Min(a, b), Vector3.Max(a, b));
				}
				else
				{
					Box(into, low, high, Stood, Askew);
				}
			}
			int first = into.Positions.Count;
			foreach (Vector3 p in shape.Shell.Positions)
			{
				into.Positions.Add(Stood(p));
			}
			foreach (int index in shape.Shell.Triangles)
			{
				into.Triangles.Add(first + index);
			}
		}

		private static void Box(DungeonCollision into, Vector3 a, Vector3 b) => Box(into, a, b, v => v, v => v);

		private static void Box(DungeonCollision into, Vector3 a, Vector3 b, Func<Vector3, Vector3> stood, Func<Vector3, Vector3> turn)
		{
			Vector3 P(int x, int y, int z) => stood(new Vector3(x == 0 ? a.x : b.x, y == 0 ? a.y : b.y, z == 0 ? a.z : b.z));
			into.Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), Vector3.down);
			into.Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.up);
			into.Quad(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), turn(Vector3.back));
			into.Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), turn(Vector3.forward));
			into.Quad(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), turn(Vector3.left));
			into.Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), turn(Vector3.right));
		}
	}
}
#endif
