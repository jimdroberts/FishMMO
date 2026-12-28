using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What a building is for. It decides which rooms it gets and how they sit together.</summary>
	public enum StructurePurpose : byte
	{
		Cottage = 0,
		House = 1,
		Manor = 2,
		Shop = 3,
		Tower = 4,
		Barn = 5,
		Chapel = 6,
		Longhouse = 7,
		Inn = 8,
	}

	/// <summary>The outline of a building seen from above.</summary>
	public enum StructureShape : byte
	{
		/// <summary>Picked from the seed.</summary>
		Any = 0,
		Rectangle = 1,
		L = 2,
		T = 3,
		U = 4,
	}

	/// <summary>The form of the roof.</summary>
	public enum RoofForm : byte
	{
		/// <summary>Picked from the seed.</summary>
		Any = 0,
		/// <summary>Two slopes and a wall in a triangle at each end; wings cross it.</summary>
		Gable = 1,
		/// <summary>Slopes on every side.</summary>
		Hip = 2,
		/// <summary>A flat roof behind a parapet, to stand on where a stair leads up.</summary>
		Flat = 3,
	}

	/// <summary>What stands at the front door.</summary>
	public enum EntryForm : byte
	{
		/// <summary>Picked from the seed.</summary>
		Any = 0,
		/// <summary>Only the steps.</summary>
		Steps = 1,
		/// <summary>A small roof on brackets.</summary>
		Canopy = 2,
		/// <summary>A roofed deck on posts, one door wide.</summary>
		Porch = 3,
		/// <summary>A roofed deck along the front.</summary>
		Veranda = 4,
	}

	/// <summary>What a piece is made of or faced with. Variants in a kit carry one, and a style asks for one per part of the building.</summary>
	public enum Facing : byte
	{
		/// <summary>Suits every style.</summary>
		Any = 0,
		Timber = 1,
		Stone = 2,
		Log = 3,
		Board = 4,
		Brick = 5,
		Shingle = 6,
		Thatch = 7,
		/// <summary>Thick mud walls with soft edges.</summary>
		Adobe = 8,
		Bamboo = 9,
		Reed = 10,
		/// <summary>Cut blocks of ice or packed snow.</summary>
		Ice = 11,
		/// <summary>Fine dressed stone with mouldings.</summary>
		Marble = 12,
		Metal = 13,
		Bone = 14,
		Cloth = 15,
		Crystal = 16,
		Coral = 17,
	}

	/// <summary>
	/// The places in a building a kit fills with prefabs. Numbers are stored in kits and designs: append, never renumber.
	/// Every measure is in metres; the README lists each role's size and pivot.
	/// </summary>
	/// <remarks>
	/// Numbers under 200 are the parts every kind of building shares. From 200 up each family has a range of its own with its
	/// own enum (<see cref="StructureFamilies"/>); those are cast to this one where a piece is stored. 1480 to 1499 is a second
	/// range of the Bridges, whose first is full.
	/// </remarks>
	public enum PieceRole : short
	{
		None = 0,

		// Shell. Walls are 2 wide, 3.2 high, centred on their line, outside towards +z.
		Foundation = 1,
		Floor = 2,
		Ceiling = 3,
		Wall = 4,
		WallWindow = 5,
		WallDoor = 6,
		WallWideDoor = 7,
		WallShopWindow = 8,
		WallSlit = 9,
		WallLookout = 10,
		WallTallWindow = 11,
		CornerPost = 12,
		WallPost = 13,
		InnerCornerPost = 14,
		FoundationPost = 15,

		// Inside.
		InnerWall = 20,
		InnerDoor = 21,
		InnerArch = 22,
		InnerPost = 23,
		StairSolid = 24,
		StairOpen = 25,
		HalfStairSolid = 26,
		HalfStairOpen = 27,
		Landing = 28,
		Rail = 29,
		UpperHalfStairSolid = 30,
		LandingSolid = 31,
		StairRail = 32,
		HalfStairRail = 33,

		// Roof. Tiles are one metre square seen from above, rise 1 towards -z and are stretched upward by the roof's pitch.
		RoofSlope = 40,
		RoofEave = 41,
		RoofVergeLeft = 42,
		RoofVergeRight = 43,
		RoofVergeEaveLeft = 44,
		RoofVergeEaveRight = 45,
		RoofHip = 46,
		RoofHipEave = 47,
		RoofValley = 48,
		RoofValleyEave = 49,
		RoofRidge = 50,
		GableFill = 51,
		GableSlopeLeft = 52,
		GableSlopeRight = 53,
		GableWindow = 54,
		Truss = 55,
		Dormer = 56,
		RoofFinial = 57,

		// Outside.
		ChimneyBase = 60,
		ChimneyShaft = 61,
		ChimneyTop = 62,
		Steps = 63,
		Canopy = 64,
		PorchRoof = 65,
		VerandaRoof = 66,
		Deck = 67,
		DeckPost = 68,
		DeckRail = 69,
		Balcony = 70,
		Awning = 71,
		HangingSign = 72,
		FlowerBox = 73,
		Fence = 74,
		FencePost = 75,
		FenceGate = 76,
		PathStone = 77,
		WallLantern = 78,
		Bell = 79,
		ChimneyFoot = 80,

		// Door leaves: separate objects, hinged at their pivot.
		DoorLeaf = 90,
		InnerDoorLeaf = 91,
		WideDoorLeaf = 92,

		// Furniture. The back stands at z = 0, the front faces +z.
		Hearth = 100,
		Bed = 101,
		DoubleBed = 102,
		Table = 103,
		Chair = 104,
		Stool = 105,
		Bench = 106,
		Chest = 107,
		Wardrobe = 108,
		Shelf = 109,
		Bookcase = 110,
		Desk = 111,
		Counter = 112,
		Barrel = 113,
		Crate = 114,
		Sacks = 115,
		Rug = 116,
		Pew = 117,
		Altar = 118,
		Stall = 119,
		HayBale = 120,
		FirePit = 121,
		Candle = 122,
		WeaponRack = 123,
		Washstand = 124,
		LongTable = 125,
		KitchenBench = 126,

		// Round towers: twelve pieces make a ring, 3 m from the middle to the outside, 3.2 m high, outside towards +z. Scale x
		// and z alike for another radius.
		RoundWall = 130,
		RoundSlit = 131,
		RoundWindow = 132,
		RoundDoor = 133,
		RoundFloor = 134,
		RoundFoot = 135,
		RoundBand = 136,
		RoundParapet = 137,
		/// <summary>Corbels that carry a battlement out over the wall: the top at the pivot, 3.34 m out.</summary>
		RoundMachicolation = 138,
		/// <summary>A twelfth of a cone, 3.4 m out and 4 m high: stretch it upward.</summary>
		ConeRoof = 139,
		ConeTip = 140,

		// Stone stairs of any height: flights that climb 0.8 or 0.2 m, 2 m wide, towards -z, and what stands under them.
		StoneFlight = 141,
		StoneStep = 142,
		StairFill = 143,
		SpiralStep = 144,
		/// <summary>One step on its own: 1 m wide, 0.2 high, 0.4 deep, its top at the pivot.</summary>
		StepBlock = 145,

		// Flat roofs and battlements.
		FlatRoof = 146,
		Parapet = 147,
		ParapetPost = 148,
		Battlement = 149,
		BattlementCorner = 150,
		Coping = 151,

		// Small things many families want.
		Flagpole = 155,
		/// <summary>Moves in the wind: use StructureBuild.Swaying.</summary>
		Flag = 156,
		Banner = 157,
		Brazier = 158,
		Torch = 159,
		Rubble = 160,
		RubbleHeap = 161,
		Timbers = 162,
		Ladder = 163,
		Grate = 164,

		/// <summary>The inner half of a round floor, 1.45 m out: what is left where a stair climbs along the wall.</summary>
		RoundFloorCore = 165,
		/// <summary>A railing round the inner half of a floor.</summary>
		RoundRail = 166,

		// A house on a platform over wet ground.
		/// <summary>A pole that carries a platform: its top at the pivot, 1.9 m long, so it goes on into mud or water.</summary>
		Stilt = 167,
		/// <summary>The wooden base under an outside wall that stands on boards, and the post at its joints.</summary>
		Sill = 168,
		SillPost = 169,
		/// <summary>A doorstep of timber, the size of the stone one.</summary>
		WoodSteps = 170,
		/// <summary>The post between two lengths of porch rail.</summary>
		RailPost = 171,
		/// <summary>The banister of one step of a round stair: along x, rising towards +x, the step's top at the pivot.</summary>
		RoundStairRail = 172,
	}

	/// <summary>What a room is used for.</summary>
	public enum RoomKind : byte
	{
		None = 0,
		Hall = 1,
		Living = 2,
		Kitchen = 3,
		Dining = 4,
		Pantry = 5,
		Bedroom = 6,
		MasterBedroom = 7,
		Study = 8,
		Storage = 9,
		Landing = 10,
		ShopFloor = 11,
		Taproom = 12,
		GuardRoom = 13,
		Lookout = 14,
		Barn = 15,
		Nave = 16,
		Porch = 17,
		GreatHall = 18,
		Cellar = 19,
		/// <summary>Open air above a tall room: nothing to stand on.</summary>
		Void = 20,
		Workshop = 21,
	}

	/// <summary>One of the four sides. A piece turned <c>90 × side</c> degrees faces it.</summary>
	public enum Side : byte
	{
		/// <summary>+z: the street side.</summary>
		Front = 0,
		/// <summary>+x.</summary>
		Right = 1,
		/// <summary>−z.</summary>
		Back = 2,
		/// <summary>−x.</summary>
		Left = 3,
	}

	/// <summary>The measures every plan and kit shares.</summary>
	public static class StructureMeasures
	{
		/// <summary>A plan cell's edge: walls, floors and stairs come in this module.</summary>
		public const float Cell = 2f;

		/// <summary>Floor to floor.</summary>
		public const float Storey = 3.2f;

		/// <summary>How high the ground floor stands over the lot: two easy steps.</summary>
		public const float Plinth = 0.4f;

		/// <summary>A floor slab's thickness.</summary>
		public const float Slab = 0.2f;

		/// <summary>How far roofs reach past the walls, seen from above.</summary>
		public const float Overhang = 0.5f;

		/// <summary>A roof slab's thickness straight down, before the pitch stretches it.</summary>
		public const float RoofThickness = 0.22f;

		/// <summary>The rise of one step. The player's motor climbs 0.25 without a jump.</summary>
		public const float Riser = 0.2f;

		/// <summary>Clear width of an outside doorway.</summary>
		public const float DoorWidth = 1.3f;

		/// <summary>Clear height of an outside doorway.</summary>
		public const float DoorHeight = 2.45f;

		/// <summary>Clear width of a doorway between rooms.</summary>
		public const float InnerDoorWidth = 1.2f;

		/// <summary>Clear height of a doorway between rooms.</summary>
		public const float InnerDoorHeight = 2.35f;

		/// <summary>The tallest a building may be and still stand inside a plot's volume.</summary>
		public const float MaxHeight = 12f;

		/// <summary>Half the thickness of an outside wall.</summary>
		public const float WallHalf = 0.14f;

		/// <summary>Half the thickness of an inside wall.</summary>
		public const float InnerWallHalf = 0.08f;

		/// <summary>The body the plans are checked for: wider and taller than the player's capsule (0.3 × 1.6).</summary>
		public const float BodyRadius = 0.34f;

		/// <summary>The height kept free over every floor and stair a player walks on.</summary>
		public const float BodyHeight = 2.1f;
	}

	/// <summary>One prefab standing somewhere in a building.</summary>
	[Serializable]
	public struct StructurePiece
	{
		/// <summary>What it is.</summary>
		public PieceRole Role;

		/// <summary>What it should be faced with.</summary>
		public Facing Facing;

		/// <summary>Which of the kit's variants for the role and facing: chosen by the kit from the seed, changed by hand in the editor.</summary>
		public int Variant;

		/// <summary>Where it stands, metres from the middle of the building at street level.</summary>
		public Vector3 Position;

		/// <summary>Turn about the vertical axis, degrees.</summary>
		public float Yaw;

		/// <summary>Stretch along its own axes. Roof pieces use it for the pitch.</summary>
		public Vector3 Scale;

		/// <summary>The storey it belongs to, for the cut-away view; the roof is one above the last.</summary>
		public int Storey;

		public StructurePiece(PieceRole role, Facing facing, Vector3 position, float yaw, int storey)
		{
			Role = role;
			Facing = facing;
			Variant = 0;
			Position = position;
			Yaw = yaw;
			Scale = Vector3.one;
			Storey = storey;
		}

		/// <summary>A point of the piece's own space in the building's.</summary>
		public Vector3 ToBuilding(Vector3 local)
		{
			return Position + StructureMath.Turn(Vector3.Scale(local, Scale), Yaw);
		}
	}

	/// <summary>What to build: the plain choices the editor shows, and nothing derived.</summary>
	[Serializable]
	public sealed class StructureSpec
	{
		public StructurePurpose Purpose = StructurePurpose.Cottage;

		public int Seed = 1;

		[Tooltip("The lot it has to fit on, metres.")]
		public Vector2 Lot = new Vector2(16f, 16f);

		[Tooltip("How wide the main part is along the street, in 2 m steps. 0 lets the seed choose.")]
		public int Width;

		[Tooltip("How deep the main part is, in 2 m steps. 0 lets the seed choose.")]
		public int Depth;

		[Tooltip("Floors above ground. 0 lets the seed choose.")]
		public int Storeys;

		public StructureShape Shape = StructureShape.Any;
		public RoofForm Roof = RoofForm.Any;
		public EntryForm Entry = EntryForm.Any;

		[Tooltip("How steep the roof is: metres up for each metre in.")]
		public float RoofPitch = 0.9f;

		[Tooltip("How many of the outside walls get a window.")]
		public float Windows = 0.6f;

		public Facing GroundWalls = Facing.Stone;
		public Facing UpperWalls = Facing.Timber;
		public Facing RoofCover = Facing.Shingle;

		public bool Chimney = true;
		public bool Balcony = true;
		public bool Dormers = true;
		public bool Furnished = true;

		[Tooltip("A cellar needs a hole in the ground: housing plots have none, so leave it off for player houses.")]
		public bool Cellar;

		[Tooltip("A fence round the lot with a gate and a path to the door.")]
		public bool Yard;

		[Tooltip("It stands on a wooden platform on poles, for wet ground.")]
		public bool Platform;

		[Tooltip("The kind of thing to build (StructureTypes). Empty plans a house from the choices above.")]
		public string Type = "";

		[Tooltip("The climate style it wears (StructureStyles). Empty takes the one the kind of thing asks for.")]
		public string Style = "";

		[Tooltip("0 is whole, 1 is little more than foundations.")]
		[Range(0f, 1f)]
		public float Decay;

		[Tooltip("The type's own settings that differ from what they are by themselves.")]
		public List<StructureValue> Values = new List<StructureValue>();

		public StructureSpec Clone()
		{
			var copy = (StructureSpec)MemberwiseClone();
			copy.Values = new List<StructureValue>(Values);
			return copy;
		}

		/// <summary>Sets one of the type's settings.</summary>
		public StructureSpec With(string setting, float value)
		{
			Values.RemoveAll(v => v.Name == setting);
			Values.Add(new StructureValue { Name = setting, Value = value });
			return this;
		}

		/// <summary>True when a setting was given a value of its own.</summary>
		public bool TryGet(string setting, out float value)
		{
			foreach (StructureValue each in Values)
			{
				if (each.Name != setting) continue;
				value = each.Value;
				return true;
			}
			value = 0f;
			return false;
		}
	}

	/// <summary>A setting of a structure type and what it was set to. A choice is its place in the list, a tick 0 or 1.</summary>
	[Serializable]
	public struct StructureValue
	{
		public string Name;
		public float Value;
	}

	/// <summary>The small amount of vector work the plans need, free of engine calls so it runs anywhere.</summary>
	public static class StructureMath
	{
		/// <summary>Turns a point about the vertical axis the way a transform's yaw does; right angles are exact.</summary>
		public static Vector3 Turn(Vector3 v, float yaw)
		{
			SinCos(yaw, out float sin, out float cos);
			return new Vector3(v.x * cos + v.z * sin, v.y, -v.x * sin + v.z * cos);
		}

		/// <summary>The sine and cosine of an angle in degrees, exact at right angles.</summary>
		public static void SinCos(float degrees, out float sin, out float cos)
		{
			float turns = degrees / 90f;
			int quarter = (int)Math.Round(turns);
			if (Math.Abs(turns - quarter) < 1e-4f)
			{
				switch (((quarter % 4) + 4) % 4)
				{
					case 0: sin = 0f; cos = 1f; return;
					case 1: sin = 1f; cos = 0f; return;
					case 2: sin = 0f; cos = -1f; return;
					default: sin = -1f; cos = 0f; return;
				}
			}
			double radians = degrees * Math.PI / 180.0;
			sin = (float)Math.Sin(radians);
			cos = (float)Math.Cos(radians);
		}

		/// <summary>The way a side faces.</summary>
		public static Vector3 Direction(Side side)
		{
			switch (side)
			{
				case Side.Front: return new Vector3(0f, 0f, 1f);
				case Side.Right: return new Vector3(1f, 0f, 0f);
				case Side.Back: return new Vector3(0f, 0f, -1f);
				default: return new Vector3(-1f, 0f, 0f);
			}
		}

		public static int Dx(Side side) => side == Side.Right ? 1 : side == Side.Left ? -1 : 0;
		public static int Dz(Side side) => side == Side.Front ? 1 : side == Side.Back ? -1 : 0;
		public static Side Opposite(Side side) => (Side)(((int)side + 2) & 3);

		/// <summary>The side a quarter turn clockwise, seen from above.</summary>
		public static Side Clockwise(Side side) => (Side)(((int)side + 1) & 3);

		public static float Yaw(Side side) => 90f * (int)side;

		/// <summary>The yaw that turns +x along a level direction: what stands on a line from left to right, seen from inside.</summary>
		public static float YawAlong(Vector3 direction) => (float)(Math.Atan2(-direction.z, direction.x) * 180.0 / Math.PI);

		/// <summary>The yaw that turns +z along a level direction.</summary>
		public static float YawTowards(Vector3 direction) => (float)(Math.Atan2(direction.x, direction.z) * 180.0 / Math.PI);

		public static float Length(Vector3 v) => (float)Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);

		public static Vector3 Unit(Vector3 v)
		{
			float length = Length(v);
			return length < 1e-9f ? Vector3.zero : v * (1f / length);
		}
	}

	/// <summary>
	/// A turn as three axes, free of engine calls. Made the way the engine's Euler angles are: about z, then x, then y.
	/// </summary>
	public readonly struct Rotation
	{
		public readonly Vector3 X, Y, Z;

		public static readonly Rotation None = new Rotation(new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 1f));

		public Rotation(Vector3 x, Vector3 y, Vector3 z)
		{
			X = x;
			Y = y;
			Z = z;
		}

		public static Rotation Euler(float x, float y, float z)
		{
			if (x == 0f && y == 0f && z == 0f) return None;
			StructureMath.SinCos(x, out float sx, out float cx);
			StructureMath.SinCos(y, out float sy, out float cy);
			StructureMath.SinCos(z, out float sz, out float cz);
			return new Rotation(
				new Vector3(cy * cz + sy * sx * sz, cx * sz, -sy * cz + cy * sx * sz),
				new Vector3(-cy * sz + sy * sx * cz, cx * cz, sy * sz + cy * sx * cz),
				new Vector3(sy * cx, -sx, cy * cx));
		}

		/// <summary>Out of the turned space.</summary>
		public Vector3 Apply(Vector3 v) => X * v.x + Y * v.y + Z * v.z;

		/// <summary>Into the turned space.</summary>
		public Vector3 Undo(Vector3 v) => new Vector3(Vector3.Dot(v, X), Vector3.Dot(v, Y), Vector3.Dot(v, Z));

		/// <summary>This turn applied to another one's result.</summary>
		public Rotation Of(Rotation inner) => new Rotation(Apply(inner.X), Apply(inner.Y), Apply(inner.Z));

		/// <summary>The engine's Euler angles of this turn, degrees.</summary>
		public Vector3 Angles()
		{
			double x = Math.Asin(Math.Max(-1.0, Math.Min(1.0, -Z.y)));
			double y, z;
			if (Math.Abs(Z.y) < 0.99999f)
			{
				y = Math.Atan2(Z.x, Z.z);
				z = Math.Atan2(X.y, Y.y);
			}
			else
			{
				y = Math.Atan2(-X.z, X.x);
				z = 0.0;
			}
			const double degrees = 180.0 / Math.PI;
			return new Vector3((float)(x * degrees), (float)(y * degrees), (float)(z * degrees));
		}
	}

	/// <summary>
	/// Repeatable random numbers. Not <see cref="System.Random"/>, whose sequence is a runtime's own business: the same
	/// seed must give the same house on every machine.
	/// </summary>
	public sealed class StructureRandom
	{
		private uint state;

		public StructureRandom(int seed, uint salt = 0)
		{
			state = Mix((uint)seed * 2654435761u ^ salt * 40503u ^ 0x9E3779B9u);
			if (state == 0)
			{
				state = 1;
			}
		}

		public static uint Mix(uint h)
		{
			h ^= h >> 16;
			h *= 0x7feb352du;
			h ^= h >> 15;
			h *= 0x846ca68bu;
			h ^= h >> 16;
			return h;
		}

		public uint Next()
		{
			state ^= state << 13;
			state ^= state >> 17;
			state ^= state << 5;
			return state;
		}

		/// <summary>From 0 up to but not including <paramref name="count"/>; 0 when there is nothing to pick from.</summary>
		public int Range(int count) => count <= 1 ? 0 : (int)(Next() % (uint)count);

		/// <summary>From <paramref name="low"/> to <paramref name="high"/>, both included.</summary>
		public int Between(int low, int high) => high <= low ? low : low + Range(high - low + 1);

		public float Value() => (Next() >> 8) / 16777216f;

		public float Between(float low, float high) => low + (high - low) * Value();

		public bool Chance(float probability) => Value() < probability;

		public T Pick<T>(params T[] options) => options[Range(options.Length)];
	}
}
