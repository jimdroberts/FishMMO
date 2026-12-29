using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a piece of a dungeon is made of; the theme decides which material that is.</summary>
	public enum DungeonSurface
	{
		Floor,
		Steps,
		Wall,
		/// <summary>Posts, plinths, arches, beams and railings.</summary>
		Trim,
		Ceiling,
		Wood,
		Iron,
		Rubble,
		/// <summary>The rock the dungeon stands in, seen from outside only.</summary>
		Rock,
		/// <summary>A lock's sign, in its lock's colour (the part's variant).</summary>
		Sign,
		/// <summary>A piece of furniture's; the part's variant says which of its materials.</summary>
		Prop,
		/// <summary>The face of a pool.</summary>
		Water,
	}

	/// <summary>Triangles of one surface in one space. Positions are metres from the grid's corner.</summary>
	public sealed class DungeonMeshPart
	{
		public int Space;
		public DungeonSurface Surface;
		public int Variant;
		public readonly List<Vector3> Positions = new List<Vector3>();
		public readonly List<Vector3> Normals = new List<Vector3>();
		public readonly List<Vector4> Tangents = new List<Vector4>();
		/// <summary>Metres along the surface.</summary>
		public readonly List<Vector2> Uv = new List<Vector2>();
		/// <summary>The light that falls there, baked: red, green and blue of the fires, and in alpha how much open sky it sees.</summary>
		public readonly List<Color> Light = new List<Color>();
		/// <summary>Where most of that light comes from; shorter the more sides it comes from.</summary>
		public readonly List<Vector3> LightFrom = new List<Vector3>();
		public readonly List<int> Triangles = new List<int>();

		/// <summary>Adds a triangle's or a panel's vertex and returns its index.</summary>
		public int Vertex(Vector3 position, Vector3 normal, Vector3 along, Vector3 up)
		{
			Positions.Add(position);
			Normals.Add(normal);
			float hand = Vector3.Dot(Vector3.Cross(normal, along), up) < 0f ? -1f : 1f;
			Tangents.Add(new Vector4(along.x, along.y, along.z, hand));
			Uv.Add(new Vector2(Vector3.Dot(position, along), Vector3.Dot(position, up)));
			Light.Add(Color.black);
			LightFrom.Add(Vector3.zero);
			return Positions.Count - 1;
		}

		/// <summary>Adds a triangle seen from the side <paramref name="normal"/> points to.</summary>
		public void Triangle(int a, int b, int c, Vector3 normal)
		{
			Vector3 face = Vector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
			if (face.sqrMagnitude < 1e-12f)
			{
				return;
			}
			bool turned = Vector3.Dot(face, normal) < 0f;
			Triangles.Add(a);
			Triangles.Add(turned ? c : b);
			Triangles.Add(turned ? b : c);
		}
	}

	/// <summary>The solid surfaces of one space, for players and creatures to stand on and be stopped by.</summary>
	public sealed class DungeonCollision
	{
		public int Space;
		public readonly List<Vector3> Positions = new List<Vector3>();
		public readonly List<int> Triangles = new List<int>();

		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
		{
			int i = Positions.Count;
			Positions.Add(a);
			Positions.Add(b);
			Positions.Add(c);
			Positions.Add(d);
			bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
			Triangles.AddRange(turned ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
		}
	}

	/// <summary>A flame.</summary>
	public struct DungeonFlame
	{
		/// <summary>The reach of an ordinary wall torch, metres; one that reaches farther is as much brighter as it lights more.</summary>
		public const float TorchReach = 11f;

		public int Space;
		public Vector3 Position;
		/// <summary>Away from the wall it hangs on; zero for one that stands on the floor.</summary>
		public Vector3 Facing;
		public Color Colour;
		public float Reach;
		/// <summary>True for a fire bowl on the floor, false for a wall torch.</summary>
		public bool Standing;
		/// <summary>A trap's: nothing holds it.</summary>
		public bool Trap;
		/// <summary>Only light: of molten rock, of a pool that shines, of an opening far overhead. Nothing burns there and nothing holds it.</summary>
		public bool Glow;
		/// <summary>One of those that is seen itself, from as far off as there is nothing before it: a lamp, a candle, a crystal.</summary>
		public bool Lamp;
	}

	/// <summary>A piece of furniture, as the structure kit names it: its foot, and the way its front faces.</summary>
	public struct DungeonProp
	{
		public string Piece;
		public int Variant;
		public int Space;
		/// <summary>The kit it is from.</summary>
		public int Kit;
		public Vector3 Position;
		/// <summary>Out into the room.</summary>
		public Vector3 Facing;
		public float Scale;
		/// <summary>Seen, but nothing is stopped by it.</summary>
		public bool Soft;
	}

	public enum DungeonMarkKind
	{
		/// <summary>Where a player arrives.</summary>
		Arrive,
		/// <summary>The way out of the dungeon.</summary>
		WayOut,
		/// <summary>What opens a lock (its index), in the room that holds it.</summary>
		Key,
		/// <summary>What opens a door that opens from one side (the door's index), beside it.</summary>
		Lever,
		Chest,
		/// <summary>Where creatures roam: so many, within an area.</summary>
		Enemies,
		StrongEnemy,
		Boss,
		/// <summary>One who stands on a height and shoots: they keep their place.</summary>
		Lookout,
	}

	/// <summary>A place something is put that the game runs.</summary>
	public struct DungeonMark
	{
		public DungeonMarkKind Kind;
		public int Space, Index, Count;
		public Vector3 Position, Facing;
		/// <summary>Metres across, for one that covers an area.</summary>
		public Vector2 Area;
	}

	/// <summary>An invisible box nobody passes: across the broken outer walls.</summary>
	public struct DungeonBarrier
	{
		public Vector3 Centre, Size;
	}

	/// <summary>A door that moves: its own small mesh about its hinge.</summary>
	public sealed class DungeonLeaf
	{
		public DungeonDoor Door;
		/// <summary>The kit its leaf is from.</summary>
		public int Kit;
		/// <summary>The foot of the jamb it hangs on, and the way its leaf runs to the latch, and the side it opens to.</summary>
		public Vector3 Hinge, Across, Outward;
		public float Width, Height, Thickness;
		public readonly List<DungeonMeshPart> Parts = new List<DungeonMeshPart>();
	}

	/// <summary>Everything built from a plan, as plain data.</summary>
	public sealed class DungeonMesh
	{
		public DungeonPlan Plan;
		public readonly List<DungeonMeshPart> Parts = new List<DungeonMeshPart>();
		public readonly List<DungeonCollision> Collision = new List<DungeonCollision>();
		public readonly List<DungeonFlame> Flames = new List<DungeonFlame>();
		public readonly List<DungeonBarrier> Barriers = new List<DungeonBarrier>();
		public readonly List<DungeonLeaf> Leaves = new List<DungeonLeaf>();
		public readonly List<DungeonProp> Props = new List<DungeonProp>();
		public readonly List<DungeonMark> Marks = new List<DungeonMark>();
		/// <summary>The feet of the pillars.</summary>
		public readonly List<Vector3> Pillars = new List<Vector3>();

		private readonly Dictionary<(int, DungeonSurface, int), DungeonMeshPart> byKey = new Dictionary<(int, DungeonSurface, int), DungeonMeshPart>();
		private readonly Dictionary<int, DungeonCollision> solid = new Dictionary<int, DungeonCollision>();

		public DungeonMeshPart Part(int space, DungeonSurface surface, int variant = 0)
		{
			if (!byKey.TryGetValue((space, surface, variant), out DungeonMeshPart part))
			{
				part = new DungeonMeshPart { Space = space, Surface = surface, Variant = variant };
				byKey.Add((space, surface, variant), part);
				Parts.Add(part);
			}
			return part;
		}

		public DungeonCollision Solid(int space)
		{
			if (!solid.TryGetValue(space, out DungeonCollision part))
			{
				part = new DungeonCollision { Space = space };
				solid.Add(space, part);
				Collision.Add(part);
			}
			return part;
		}

		public int VertexCount
		{
			get
			{
				int n = 0;
				foreach (DungeonMeshPart part in Parts)
				{
					n += part.Positions.Count;
				}
				return n;
			}
		}
	}
}
