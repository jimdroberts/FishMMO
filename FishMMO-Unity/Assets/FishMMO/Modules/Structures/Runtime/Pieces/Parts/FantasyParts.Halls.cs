using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Ten makes of hall: ice, basalt, bone, the orcs' timber, the dwarves' rock, coral, dark and white pointed halls, turf, goblin planks.</summary>
	internal static partial class FantasyParts
	{
		/// <summary>One make of hall. Outlines are right halves, from the foot to the ridge.</summary>
		private sealed class Hall
		{
			public Facing Make;
			public string Name;
			public Vector2[] Outer, Inner, Gable, Door;
			/// <summary>The outline of the back, when it isn't that of the front.</summary>
			public Vector2[] Rear;
			/// <summary>From the middle to the outside of what stands along the walls at hip height.</summary>
			public float Reach;
			public Surface Outside, Inside, Floor = Surface.Flagstone, End;
			public float DoorHalf, DoorHigh, Thick = 0.6f, Head = 3f, Crease = 35f;
			/// <summary>What each bay, the front and the back wear.</summary>
			public Action<PieceBuilder> Bay, Front, Back;
		}

		/// <summary>From the middle of a hall of this make to its wall inside.</summary>
		internal static float HallHalf(Facing make)
		{
			switch (make)
			{
				case Facing.Thatch: return 2.6f;
				case Facing.Board: return 1.8f;
				case Facing.Stone: return 3.5f;
				case Facing.Bone: return 3.6f;
				case Facing.Coral: return 3.8f;
				default: return 4f;
			}
		}

		private static void AddHalls(List<BuiltinPiece> list)
		{
			foreach (Hall made in Halls())
			{
				Hall hall = made;
				float inside = hall.Inner[0].x, outside = Math.Max(hall.Reach, At(hall.Outer, 0.9f)), hip = At(hall.Inner, 1.4f) - (hall.Make == Facing.Ice ? 0.2f : 0f);
				void Slab(PieceBuilder b, float z0, float z1)
				{
					b.Use(hall.Floor);
					b.Box(-inside - 0.05f, -0.5f, z0, inside + 0.05f, 0f, z1, 0f, -1, Faces.Bottom | Faces.Left | Faces.Right);
					b.SolidBetween(-inside - 0.1f, -0.5f, z0, inside + 0.1f, 0f, z1);
				}
				// Nobody heaped the same boulders twice: a hill has more than one kind of slice.
				foreach (string kind in hall.Make == Facing.Brick ? new[] { " Bay", " Bay Rough", " Bay Mossy" } : new[] { " Bay" }) list.Add(FantasyPart.HallBay, hall.Make, hall.Name + kind, b =>
				{
					Slab(b, -1f, 1f);
					b.Use(hall.Outside);
					Skin(b, hall.Outer, -1f, 1f, false, hall.Crease);
					b.Use(hall.Inside);
					Skin(b, hall.Inner, -1f, 1f, true, hall.Crease);
					b.SolidBetween(hip, -0.5f, -1f, outside, hall.Head, 1f);
					b.SolidBetween(-outside, -0.5f, -1f, -hip, hall.Head, 1f);
					hall.Bay(b);
				}).Ruin = b => BayRuin(b, hall);
				list.Add(FantasyPart.HallFront, hall.Make, hall.Name + " Front", b =>
				{
					b.Use(hall.End);
					EndWall(b, hall.Gable, hall.Door, 0f, hall.Thick);
					EndSolids(b, Math.Max(hall.Reach, At(hall.Gable, 0.9f)), hall.Head + 0.6f, hall.DoorHalf, hall.DoorHigh, -0.05f, hall.Thick);
					b.Use(hall.Floor);
					b.Box(-hall.DoorHalf - 0.3f, -0.5f, 0f, hall.DoorHalf + 0.3f, 0f, hall.Thick + 0.02f, 0f, -1, Faces.Bottom);
					hall.Front(b);
				}).Ruin = b => EndRuin(b, hall, true);
				list.Add(FantasyPart.HallBack, hall.Make, hall.Name + " Back", b =>
				{
					b.Use(hall.End);
					EndWall(b, hall.Rear ?? hall.Gable, null, -hall.Thick, 0f);
					EndSolids(b, Math.Max(hall.Reach, At(hall.Gable, 0.9f)), hall.Head + 0.6f, 0f, 0f, -hall.Thick, 0.05f);
					b.Push(Vector3.zero, new Vector3(0f, 180f, 0f));
					hall.Back(b);
					b.Pop();
				}).Ruin = b => EndRuin(b, hall, false);
			}
		}

		/// <summary>An outline made larger all round, its foot kept where it is.</summary>
		private static Vector2[] Wider(Vector2[] half, float by)
		{
			var wide = new Vector2[half.Length];
			for (int i = 0; i < half.Length; i++) wide[i] = P(half[i].x > 0.001f ? half[i].x + by : 0f, i == 0 ? half[i].y : half[i].y + by * (half[i].x > 0.001f ? 0.6f : 1.4f));
			return wide;
		}

		private static void Mirror(PieceBuilder b, Action<int> side)
		{
			for (int k = -1; k <= 1; k += 2) side(k);
		}

		private static void Icicles(PieceBuilder b, float x0, float x1, float y, float z, int count, float most)
		{
			if (!b.Middling) return;
			b.Use(Surface.ClearIce);
			for (int i = 0; i < count; i++)
			{
				float x = x0 + (x1 - x0) * (i + 0.5f) / count, r = b.Random.Between(0.025f, 0.05f);
				Spike(b, V(x, y + 0.03f, z), V(x, y - most * b.Random.Between(0.35f, 1f), z), r, 5);
			}
		}

		/// <summary>A pane with a pointed head in a frame, shining a little: dark halls have no other light.</summary>
		private static void Lancet(PieceBuilder b, float half, float y0, float spring, float top, float z, Surface frame)
		{
			Vector2[] outline = Pointed(half, spring - y0, top - y0);
			for (int i = 0; i < outline.Length; i++) outline[i] = P(outline[i].x, outline[i].y + y0);
			var pane = new List<Vector2>(outline);
			pane.Reverse();
			b.Use(Surface.StainedGlass);
			b.Extrude(pane, z - 0.05f, z + 0.02f, 0f, 1, false);
			b.Use(frame);
			if (!b.Middling) return;
			DoorFrame(b, outline, 0.1f, z - 0.04f, z + 0.1f);
			b.Box(-half - 0.14f, y0 - 0.1f, z - 0.04f, half + 0.14f, y0, z + 0.14f, 0.012f);
			if (!b.Fine) return;
			b.Box(-0.025f, y0, z - 0.02f, 0.025f, top - 0.05f, z + 0.05f, 0.006f);
			b.Box(-half, spring - 0.025f, z - 0.02f, half, spring + 0.025f, z + 0.05f, 0.006f);
		}

		private static List<Hall> Halls()
		{
			var halls = new List<Hall>();

			// ── Ice: blocks cut from a glacier, tusks for ribs ──
			var ice = new Hall
			{
				Make = Facing.Ice, Name = "Ice Hall", Outside = Surface.Ice, Inside = Surface.Ice, End = Surface.Ice, DoorHalf = 1.1f, DoorHigh = 3f, Head = 3.4f,
				Outer = new[] { P(5f, -0.5f), P(4.9f, 1.6f), P(4.55f, 3.4f), P(3.3f, 5.2f), P(1.5f, 6.5f), P(0f, 6.9f) },
				Inner = new[] { P(4f, 0f), P(3.95f, 1.6f), P(3.65f, 3.1f), P(2.6f, 4.6f), P(1.1f, 5.6f), P(0f, 5.85f) },
				Door = Pointed(1.1f, 1.9f, 3.1f),
			};
			ice.Gable = Wider(ice.Outer, 0.25f);
			ice.Bay = b =>
			{
				Mirror(b, k =>
				{
					b.Use(Surface.Bone);
					// Ribs of mammoth ivory stand along the wall and nearly meet under the ridge.
					Horn(b, new[] { V(k * 3.86f, 0f, 0f), V(k * 3.8f, 1.8f, 0f), V(k * 3.35f, 3.4f, 0f), V(k * 2.1f, 4.95f, 0f), V(k * 0.35f, 5.62f, 0f) }, 0.15f);
					b.Use(Surface.Snow);
					b.Boulder(V(k * 5.15f, -0.42f, b.Random.Between(-0.4f, 0.4f)), V(0.75f, 0.4f, 1.15f), 0.2f, 4);
					if (b.Middling) b.Boulder(V(k * 2.4f, 5.86f, 0f), V(0.8f, 0.16f, 1.05f), 0.15f, 4);
				});
				b.Use(Surface.Snow);
				b.Boulder(V(0f, 6.86f, 0f), V(1f, 0.24f, 1.12f), 0.15f, 4);
				Mirror(b, k => { if (b.Fine) for (int i = 0; i < 3; i++) { b.Use(Surface.ClearIce); Spike(b, V(k * 4.5f, 3.5f, -0.7f + 0.65f * i), V(k * 4.62f, 3.5f - b.Random.Between(0.3f, 0.75f), -0.7f + 0.65f * i), 0.05f, 5); } });
			};
			Action<PieceBuilder> iceEnd = b =>
			{
				b.Use(Surface.Bone);
				// Tusks cross over the gable.
				Mirror(b, k => Horn(b, new[] { V(k * 3.4f, 4.6f, 0.45f), V(k * 1.6f, 6.4f, 0.55f), V(k * -0.5f, 7.9f, 0.5f), V(k * -1.9f, 8.6f, 0.4f) }, 0.19f));
				Icicles(b, -4.2f, 4.2f, 3.75f, 0.62f, 11, 0.6f);
				b.Use(Surface.Snow);
				b.Boulder(V(0f, 7.3f, 0.3f), V(1.2f, 0.25f, 0.45f), 0.2f, 4);
			};
			ice.Back = iceEnd;
			ice.Front = b =>
			{
				iceEnd(b);
				b.Use(Surface.Bone);
				Mirror(b, k => Horn(b, new[] { V(k * 1.45f, -0.1f, 0.72f), V(k * 1.75f, 1.5f, 0.85f), V(k * 1.25f, 3.1f, 0.85f), V(k * 0.1f, 3.75f, 0.7f) }, 0.2f));
				b.SolidBetween(1.2f, 0f, 0.6f, 1.95f, 1.6f, 0.95f);
				b.SolidBetween(-1.95f, 0f, 0.6f, -1.2f, 1.6f, 0.95f);
				b.Use(Surface.Glow);
				if (b.Middling) for (int i = 0; i < 5; i++) Rune(b, V(-1.6f + 0.8f * i, 4.5f + 0.35f * (2 - Math.Abs(i - 2)), 0.61f), 0.42f, i);
			};
			halls.Add(ice);

			// ── Basalt: the fire giants' columns and slabs ──
			var basalt = new Hall
			{
				Make = Facing.Stone, Name = "Basalt Hall", Outside = Surface.Basalt, Inside = Surface.Basalt, End = Surface.Basalt, DoorHalf = 1.1f, DoorHigh = 2.7f, Head = 2.4f, Crease = 20f, Reach = 5.22f,
				Outer = new[] { P(4.5f, -0.5f), P(4.45f, 2.3f), P(5.05f, 2.22f), P(5.0f, 2.62f), P(0f, 7.6f) },
				Inner = new[] { P(3.5f, 0f), P(3.45f, 2.55f), P(0f, 6.3f) },
				Door = new[] { P(-1.1f, 0f), P(-1.1f, 1.9f), P(-0.62f, 2.75f), P(0.62f, 2.75f), P(1.1f, 1.9f), P(1.1f, 0f) },
			};
			basalt.Gable = new[] { P(4.7f, -0.5f), P(4.65f, 2.9f), P(4.1f, 3.4f), P(4.1f, 4.1f), P(2.9f, 4.9f), P(2.9f, 5.7f), P(1.5f, 6.9f), P(1.5f, 7.6f), P(0.6f, 8.2f), P(0f, 8.2f) };
			void Columns(PieceBuilder b, float x, float z, int count, float most)
			{
				b.Use(Surface.Basalt);
				for (int i = 0; i < count; i++)
				{
					Vector3 at = i == 0 ? Vector3.zero : Round(i * 60f, 0.36f);
					float tall = most * (i == 0 ? 1f : b.Random.Between(0.35f, 0.85f));
					b.Lathe(V(x, -0.5f, z) + at, new[] { P(0.2f, 0f), P(0.2f, tall + 0.46f), P(0.16f, tall + 0.5f), P(0f, tall + 0.5f) }, 6, 0f, 360f, 20f);
				}
			}
			basalt.Bay = b =>
			{
				Mirror(b, k =>
				{
					Columns(b, k * 4.62f, -0.55f, b.Middling ? 4 : 1, 1.9f);
					Columns(b, k * 4.6f, 0.45f, b.Middling ? 3 : 1, 1.5f);
					b.Use(Surface.Basalt);
					b.Lathe(V(k * 3.22f, 0f, 0f), new[] { P(0.26f, 0f), P(0.26f, 2.7f), P(0.4f, 2.95f), P(0.4f, 3.1f) }, 6, 0f, 360f, 20f);
					// Slabs lie over one another like scales.
					if (b.Middling) for (int i = 0; i < 4; i++) b.Hexa(new[] { V(k > 0 ? 3.95f - 1.2f * i : -5.15f + 1.2f * i, k > 0 ? 3.68f + 1.194f * i : 2.5f + 1.194f * i, -0.97f), V(k > 0 ? 5.15f - 1.2f * i : -3.95f + 1.2f * i, k > 0 ? 2.5f + 1.194f * i : 3.68f + 1.194f * i, -0.97f), V(k > 0 ? 3.95f - 1.2f * i : -5.15f + 1.2f * i, (k > 0 ? 3.68f : 2.5f) + 1.194f * i + (k > 0 ? 0.13f : 0.24f), -0.97f), V(k > 0 ? 5.15f - 1.2f * i : -3.95f + 1.2f * i, (k > 0 ? 2.5f : 3.68f) + 1.194f * i + (k > 0 ? 0.24f : 0.13f), -0.97f), V(k > 0 ? 3.95f - 1.2f * i : -5.15f + 1.2f * i, k > 0 ? 3.68f + 1.194f * i : 2.5f + 1.194f * i, 0.97f), V(k > 0 ? 5.15f - 1.2f * i : -3.95f + 1.2f * i, k > 0 ? 2.5f + 1.194f * i : 3.68f + 1.194f * i, 0.97f), V(k > 0 ? 3.95f - 1.2f * i : -5.15f + 1.2f * i, (k > 0 ? 3.68f : 2.5f) + 1.194f * i + (k > 0 ? 0.13f : 0.24f), 0.97f), V(k > 0 ? 5.15f - 1.2f * i : -3.95f + 1.2f * i, (k > 0 ? 2.5f : 3.68f) + 1.194f * i + (k > 0 ? 0.24f : 0.13f), 0.97f) }, 0.03f, 2);
					b.SolidBetween(k > 0 ? 2.96f : -3.5f, 0f, -0.24f, k > 0 ? 3.5f : -2.96f, 2.8f, 0.24f);
				});
				b.Use(Swatch.Ember);
				// Fire runs in a crack behind the columns.
				Mirror(b, k => b.Box(k * 3.44f - 0.02f, 0.05f, -0.9f, k * 3.44f + 0.02f, 0.12f, 0.9f));
			};
			basalt.Back = b => Mirror(b, k => Columns(b, k * 4.6f, 0.35f, 4, 3.4f));
			basalt.Front = b =>
			{
				Mirror(b, k => { Columns(b, k * 4.5f, 0.55f, 5, 3.6f); Columns(b, k * 1.65f, 0.75f, 4, 2.6f); b.SolidBetween(k > 0 ? 1.12f : -2.22f, 0f, 0.6f, k > 0 ? 2.22f : -1.12f, 1.6f, 1.32f); b.SolidBetween(k > 0 ? 3.92f : -5.1f, 0f, 0.6f, k > 0 ? 5.1f : -3.92f, 1.6f, 1.12f); });
				b.Use(Surface.Basalt);
				b.Hexa(new[] { V(-2.3f, 2.85f, 0.5f), V(2.3f, 2.85f, 0.5f), V(-1.9f, 3.45f, 0.5f), V(1.9f, 3.45f, 0.5f), V(-2.3f, 2.85f, 1.15f), V(2.3f, 2.85f, 1.15f), V(-1.9f, 3.45f, 0.9f), V(1.9f, 3.45f, 0.9f) }, 0.04f);
				b.Use(Swatch.Ember);
				if (b.Middling) for (int i = 0; i < 3; i++) Rune(b, V(-1f + i, 4.2f + 0.3f * (i % 2), 0.615f), 0.55f, i + 2);
			};
			halls.Add(basalt);

			// ── Bone: a beast's ribs with hide stretched between ──
			var bone = new Hall
			{
				Make = Facing.Bone, Name = "Bone Hall", Outside = Surface.Hide, Inside = Surface.Hide, End = Surface.Hide, Floor = Surface.Earth, DoorHalf = 0.95f, DoorHigh = 2.5f, Thick = 0.2f, Head = 2.8f, Crease = 50f, Reach = 4.55f,
				Outer = new[] { P(3.85f, -0.5f), P(4.15f, 1.4f), P(3.8f, 3.1f), P(2.7f, 4.5f), P(1.1f, 5.3f), P(0f, 5.45f) },
				Inner = new[] { P(3.6f, 0f), P(3.9f, 1.4f), P(3.6f, 2.95f), P(2.55f, 4.25f), P(1.05f, 5.05f), P(0f, 5.2f) },
				Door = Pointed(0.95f, 1.5f, 2.6f),
			};
			bone.Gable = Wider(bone.Outer, 0.02f);
			void Rib(PieceBuilder b, float z)
			{
				b.Use(Surface.Bone);
				Mirror(b, k => Horn(b, new[] { V(k * 4.0f, -0.5f, z), V(k * 4.32f, 1.4f, z), V(k * 3.95f, 3.2f, z), V(k * 2.75f, 4.75f, z), V(k * 0.9f, 5.65f, z), V(k * -0.7f, 6.3f, z) }, 0.17f));
				b.Ball(V(0f, 5.62f, z), V(0.22f, 0.2f, 0.34f), 8);
				if (b.Middling) Horn(b, new[] { V(0f, 5.7f, z), V(0f, 6.1f, z - 0.05f), V(0f, 6.5f, z - 0.25f) }, 0.11f, 6);
			}
			bone.Bay = b =>
			{
				Rib(b, 0f);
				if (!b.Fine) return;
				b.Use(Swatch.Rope);
				// Lacing holds the hides to the ribs.
				Mirror(b, k => { for (int i = 0; i < 7; i++) { float y = 0.3f + 0.42f * i, x = At(bone.Outer, y) + 0.03f; b.Beam(V(k * x, y, -0.24f), V(k * (x + 0.02f), y + 0.12f, 0.24f), 0.02f, 0.02f, up, 0f); } });
			};
			bone.Back = b => { Rib(b, 0.2f); Skull(b, V(0f, 3.6f, 0.35f), 0f, 5.5f); };
			bone.Front = b =>
			{
				Rib(b, 0.2f);
				b.Use(Surface.Bone);
				Mirror(b, k => Horn(b, new[] { V(k * 1.1f, -0.1f, 0.3f), V(k * 1.3f, 1.2f, 0.4f), V(k * 1.0f, 2.4f, 0.4f), V(k * 0.1f, 2.95f, 0.35f) }, 0.12f));
				// The beast's own skull looks out over the door.
				b.Limb(new[] { V(0f, 3.95f, 0.3f), V(0f, 3.85f, 0.95f), V(0f, 3.5f, 1.65f) }, new[] { 0.62f, 0.5f, 0.26f }, 10);
				b.Limb(new[] { V(0f, 3.25f, 0.4f), V(0f, 3.05f, 0.95f), V(0f, 3.05f, 1.5f) }, new[] { 0.3f, 0.26f, 0.17f }, 8);
				Mirror(b, k =>
				{
					Horn(b, new[] { V(k * 0.45f, 4.3f, 0.35f), V(k * 1.3f, 4.6f, 0.35f), V(k * 1.9f, 5.3f, 0.65f), V(k * 1.75f, 6.1f, 1.05f) }, 0.2f);
					if (b.Middling) for (int i = 0; i < 4; i++) Horn(b, new[] { V(k * (0.36f - 0.05f * i), 3.55f - 0.03f * i, 0.85f + 0.22f * i), V(k * (0.36f - 0.05f * i), 3.3f, 0.87f + 0.22f * i), V(k * (0.33f - 0.05f * i), 3.1f, 0.92f + 0.22f * i) }, 0.05f, 5);
				});
				b.Use(Swatch.Soot);
				Mirror(b, k => b.Ball(V(k * 0.36f, 4.05f, 0.92f), V(0.17f, 0.15f, 0.17f), 8));
				b.Use(Swatch.Ember);
				if (b.Middling) Mirror(b, k => b.Ball(V(k * 0.4f, 4.06f, 1.02f), V(0.06f, 0.06f, 0.06f), 6));
			};
			halls.Add(bone);

			// ── Orc timber: logs, spikes, hides ──
			var orc = new Hall
			{
				Make = Facing.Timber, Name = "Orc Hall", Outside = Surface.Log, Inside = Surface.Planks, End = Surface.Log, Floor = Surface.Earth, DoorHalf = 1.15f, DoorHigh = 2.8f, Thick = 0.35f, Head = 2.8f, Crease = 20f, Reach = 4.75f,
				Outer = new[] { P(4.5f, -0.5f), P(4.35f, 2.75f), P(4.9f, 2.5f), P(4.95f, 2.75f), P(0f, 6.4f) },
				Inner = new[] { P(4f, 0f), P(3.95f, 2.8f), P(0f, 5.85f) },
				Door = Square(1.15f, 2.8f),
			};
			orc.Gable = new[] { P(4.45f, -0.5f), P(4.35f, 2.95f), P(0f, 6.2f) };
			orc.Bay = b =>
			{
				Mirror(b, k =>
				{
					b.Use(Surface.Log);
					int logs = b.Fine ? 5 : b.Middling ? 5 : 0;
					for (int i = 0; i < logs; i++) b.Round(V(k * 4.5f, -0.5f, -0.8f + 0.4f * i), V(k * 4.34f, 2.62f, -0.8f + 0.4f * i), 0.21f, 0.19f, 7, false, false);
					b.Use(Surface.Hide);
					// Hides over the rafters, each a hand over the next.
					if (b.Middling) for (int i = 0; i < 3; i++)
					{
						float x0 = 5.02f - 1.66f * i, x1 = x0 - 1.8f, y0 = 2.72f + 1.224f * i + 0.12f, y1 = y0 + 1.327f, sag = b.Random.Between(-0.08f, 0.08f);
						b.Plank(new[] { V(k * x0, y0, k > 0 ? 1.04f : -1.04f), V(k * (x0 + 0.05f), y0 - 0.05f + sag, 0f), V(k * x0, y0, k > 0 ? -1.04f : 1.04f) }, new[] { V(k * x1, y1, k > 0 ? 1.04f : -1.04f), V(k * x1, y1, 0f), V(k * x1, y1, k > 0 ? -1.04f : 1.04f) }, 0.05f);
					}
					b.Use(Surface.Timber);
					b.Box(k * 3.72f - 0.14f, 0f, -0.14f, k * 3.72f + 0.14f, 3.05f, 0.14f, 0.02f, 1, Faces.Bottom, true);
					b.Beam(V(k * 3.8f, 2.8f, 0f), V(0f, 5.72f, 0f), 0.2f, 0.24f, front, 0.02f);
					b.SolidBetween(k > 0 ? 3.55f : -3.9f, 0f, -0.18f, k > 0 ? 3.9f : -3.55f, 2.8f, 0.18f);
				});
				b.Use(Surface.Timber);
				b.Box(-3.9f, 2.98f, -0.11f, 3.9f, 3.22f, 0.11f, 0.02f, 0, Faces.None, true);
				b.Round(V(0f, 6.42f, -1.03f), V(0f, 6.42f, 1.03f), 0.14f, 0.14f, 7);
				if (b.Middling) Mirror(b, k => Horn(b, new[] { V(k * 0.02f, 6.35f, 0f), V(k * 0.35f, 6.95f, 0f), V(k * 0.75f, 7.35f, 0f) }, 0.09f, 6));
			};
			Action<PieceBuilder, bool> orcEnd = (b, open) =>
			{
				b.Use(Surface.Log);
				if (b.Middling) for (int i = 0; i < 19; i++)
				{
					float x = -4.2f + 8.4f * i / 18f;
					if (Math.Abs(x) < 1.35f && open) continue;
					float top = 6.2f - Math.Abs(x) * 0.74f + b.Random.Between(0.1f, 0.45f);
					b.Round(V(x, -0.5f, 0.36f), V(x, top - 0.35f, 0.36f), 0.22f, 0.2f, 7, false, false);
					b.Round(V(x, top - 0.35f, 0.36f), V(x, top + 0.1f, 0.36f), 0.2f, 0.02f, 7, false, false);
				}
				// The palings stand before the wall proper.
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? (open ? 1.2f : 0f) : -4.45f, 0f, 0.1f, k > 0 ? 4.45f : (open ? -1.2f : 0f), 2.8f, 0.6f);
			};
			orc.Back = b => orcEnd(b, false);
			orc.Front = b =>
			{
				orcEnd(b, true);
				b.Use(Surface.Log);
				if (b.Middling) for (int i = 0; i < 6; i++)
				{
					float x = -1.1f + 0.44f * i, top = 6.2f - Math.Abs(x) * 0.74f + b.Random.Between(0.1f, 0.45f);
					b.Round(V(x, 3.05f, 0.36f), V(x, top - 0.35f, 0.36f), 0.22f, 0.2f, 7, true, false);
					b.Round(V(x, top - 0.35f, 0.36f), V(x, top + 0.1f, 0.36f), 0.2f, 0.02f, 7, false, false);
				}
				b.Use(Surface.Timber);
				Mirror(b, k => b.Box(k * 1.32f - 0.17f, -0.5f, 0.1f, k * 1.32f + 0.17f, 3.4f, 0.72f, 0.03f, 1, Faces.Bottom, true));
				b.Box(-1.9f, 2.82f, 0.12f, 1.9f, 3.16f, 0.78f, 0.03f, 0, Faces.None, true);
				b.Use(Surface.Bone);
				Mirror(b, k => Horn(b, new[] { V(k * 1.6f, 3.0f, 0.6f), V(k * 2.6f, 3.3f, 0.9f), V(k * 2.9f, 4.3f, 1.05f), V(k * 2.4f, 5.1f, 1.05f) }, 0.2f));
				Skull(b, V(0f, 3.75f, 0.72f), 0f, 4f);
				Mirror(b, k => Skull(b, V(k * 0.85f, 3.35f, 0.75f), k * 10f, 2f));
				b.Use(Swatch.Red);
				// The clan's hand prints.
				if (b.Fine) Mirror(b, k => { for (int i = 0; i < 3; i++) b.Ball(V(k * 1.32f, 1f + 0.55f * i, 0.72f), V(0.09f, 0.1f, 0.012f), 7); });
			};
			halls.Add(orc);

			// ── Dwarf: squared stone inside a hill of rock ──
			var dwarf = new Hall
			{
				Make = Facing.Brick, Name = "Dwarf Hall", Outside = Surface.Rock, Inside = Surface.StoneTrim, End = Surface.StoneTrim, DoorHalf = 1.3f, DoorHigh = 3.2f, Thick = 0.9f, Head = 4f, Crease = 45f, Reach = 7.9f,
				Outer = new[] { P(7.2f, -0.5f), P(6.9f, 1.4f), P(6.1f, 3.6f), P(4.5f, 5.7f), P(2.2f, 7f), P(0f, 7.4f) },
				Inner = new[] { P(4f, 0f), P(4f, 3.5f), P(3.35f, 4.15f), P(3.35f, 4.6f), P(2.6f, 5.1f), P(0f, 5.1f) },
				Door = new[] { P(-1.3f, 0f), P(-1.3f, 2.5f), P(-0.7f, 3.25f), P(0.7f, 3.25f), P(1.3f, 2.5f), P(1.3f, 0f) },
			};
			dwarf.Gable = new[] { P(5.2f, -0.5f), P(5.2f, 4.6f), P(4.4f, 4.6f), P(4.4f, 6.2f), P(2.9f, 6.2f), P(2.9f, 7.6f), P(1.3f, 7.6f), P(0f, 8.6f) };
			dwarf.Rear = dwarf.Outer;
			dwarf.Bay = b =>
			{
				Mirror(b, k =>
				{
					b.Use(Surface.Rock);
					if (b.Middling) for (int i = 0, many = 1 + b.Random.Range(4); i < many; i++)
					{
						// The larger the higher: down where people pass they stay within the wall's own bounds.
						float high = b.Random.Between(0f, 5.2f), size = high < 2.4f ? b.Random.Between(0.6f, 1.1f) : b.Random.Between(0.6f, 1.9f);
						b.Boulder(V(k * (At(dwarf.Outer, high) - 0.35f * size), high, b.Random.Between(-0.9f, 0.9f)), V(size, size * b.Random.Between(0.55f, 1f), size * b.Random.Between(0.8f, 1.4f)), 0.55f, 5);
					}
					b.Use(Surface.Moss);
					if (b.Middling) for (int i = 0, many = b.Random.Range(4); i < many; i++)
					{
						float high = b.Random.Between(3.4f, 6.8f), wide = b.Random.Between(0.7f, 1.6f);
						b.Push(V(k * At(dwarf.Outer, high), high, b.Random.Between(-0.7f, 0.7f)), new Vector3(0f, 0f, -k * (high < 5.7f ? 48f : 26f)));
						b.Boulder(Vector3.zero, V(wide, 0.22f, wide * b.Random.Between(0.7f, 1.3f)), 0.35f, 5);
						b.Pop();
					}
					// Half pillars with a fret between them.
					b.Use(Surface.Carved);
					b.Box(k * 3.82f - 0.24f, 0f, -0.32f, k * 3.82f + 0.24f, 0.45f, 0.32f, 0.03f);
					b.Box(k * 3.86f - 0.18f, 0.45f, -0.24f, k * 3.86f + 0.18f, 3.3f, 0.24f, 0.03f);
					b.Box(k * 3.8f - 0.26f, 3.3f, -0.34f, k * 3.8f + 0.26f, 3.62f, 0.34f, 0.03f);
					b.SolidBetween(k > 0 ? 3.56f : -4f, 0f, -0.33f, k > 0 ? 4f : -3.56f, 3.4f, 0.33f);
					if (!b.Fine) return;
					b.Use(Swatch.Gold);
					b.Box(k * 3.68f - 0.02f, 2.5f, -0.16f, k * 3.68f + 0.02f, 2.8f, 0.16f, 0.01f);
					b.Box(k * 3.97f - 0.02f, 1.9f, 0.4f, k * 3.97f + 0.02f, 1.98f, 1f);
					b.Box(k * 3.97f - 0.02f, 1.9f, -1f, k * 3.97f + 0.02f, 1.98f, -0.4f);
				});
				b.Use(Surface.Carved);
				b.Box(-3.3f, 4.6f, -0.2f, 3.3f, 5.12f, 0.2f, 0.03f);
				if (b.Middling) foreach (float x in new[] { -1.3f, 1.3f }) b.Box(x - 0.15f, 4.8f, -1f, x + 0.15f, 5.12f, 1f, 0.02f);
				b.Use(Surface.Moss);
				b.Boulder(V(b.Random.Between(-0.6f, 0.6f), 7.32f, 0f), V(b.Random.Between(1.2f, 2.1f), 0.22f, 1.2f), 0.3f, 5);
			};
			dwarf.Back = b =>
			{
				b.Use(Surface.Rock);
				// The hill runs out behind the hall.
				b.Boulder(V(0f, 1.2f, 2.5f), V(7.3f, 6f, 2.2f), 0.25f, b.Fine ? 10 : 5, -0.5f);
				b.Boulder(V(3.6f, 1.8f, 3.4f), V(2.8f, 3.4f, 1.9f), 0.45f, 6, -0.5f);
				b.Boulder(V(-3.4f, 0.2f, 4f), V(2.6f, 2.6f, 2.2f), 0.4f, 5, -0.5f);
				b.SolidBetween(-7.95f, 0f, 0.5f, 7.95f, 2.5f, 5.4f);
				b.SolidBetween(-8.65f, 0f, 1.3f, 8.65f, 2.2f, 3.9f);
				b.SolidBetween(-6.2f, 0f, 5f, 0f, 2f, 6.3f);
			};
			dwarf.Front = b =>
			{
				b.Use(Surface.Rock);
				Mirror(b, k =>
				{
					b.Boulder(V(k * 6.4f, 1f, 0.2f), V(1.5f, 2.9f, 1.4f), 0.4f, 6, -0.5f);
					b.Boulder(V(k * 5.4f, 4.2f, -0.3f), V(1.5f, 1.9f, 1.2f), 0.4f, 5);
					b.SolidBetween(k > 0 ? 5.2f : -7.4f, 0f, -0.4f, k > 0 ? 7.4f : -5.2f, 2.5f, 1.3f);
				});
				b.Use(Surface.Carved);
				DoorFrame(b, dwarf.Door, 0.42f, 0.8f, 1.2f);
				Mirror(b, k =>
				{
					// Guards cut out of the wall beside the way in, axe in both hands.
					b.Box(k * 3f - 0.62f, -0.5f, 0.8f, k * 3f + 0.62f, 0.35f, 1.7f, 0.04f);
					b.Figure(V(k * 3f, 0.35f, 1.25f), 3.1f, new FigureLook { Beard = true, Helmet = true, Robe = false, Cloak = true, Build = 1.55f, Arms = FigureArms.Down });
					b.SolidBetween(k * 3f - 0.62f, 0f, 0.8f, k * 3f + 0.62f, 3f, 1.7f);
					b.Box(k * 4.6f - 0.35f, -0.5f, 0.85f, k * 4.6f + 0.35f, 4.4f, 1.15f, 0.04f);
				});
				b.Box(-5.3f, 4.35f, 0.8f, 5.3f, 4.75f, 1.2f, 0.04f);
				b.Box(-4.5f, 6f, 0.8f, 4.5f, 6.3f, 1.12f, 0.04f);
				b.Use(Swatch.Gold);
				if (b.Middling)
				{
					// Anvil and star over the door.
					b.Extrude(new[] { P(-0.35f, 5f), P(0.35f, 5f), P(0.2f, 5.2f), P(0.2f, 5.3f), P(0.75f, 5.42f), P(0.75f, 5.6f), P(-0.55f, 5.6f), P(-0.55f, 5.42f), P(-0.2f, 5.3f), P(-0.2f, 5.2f) }, 0.85f, 0.98f, 0.02f, -1, false);
					for (int i = 0; i < 7; i++) b.Ball(V(-1.8f + 0.6f * i, 6.75f + 0.25f * (3 - Math.Abs(i - 3)), 0.92f), V(0.1f, 0.1f, 0.05f), 7);
					for (int i = 0; i < 9; i++) if (i != 4) Rune(b, V(-4f + i, 4.55f, 1.21f), 0.26f, i);
				}
			};
			halls.Add(dwarf);

			// ── Coral ──
			var coral = new Hall
			{
				Make = Facing.Coral, Name = "Coral Hall", Outside = Surface.Coral, Inside = Surface.Plaster, End = Surface.Coral, DoorHalf = 1.15f, DoorHigh = 2.9f, Head = 3f, Crease = 60f,
				Outer = new[] { P(4.5f, -0.5f), P(4.95f, 1.5f), P(4.6f, 3.2f), P(3.4f, 4.8f), P(1.6f, 5.9f), P(0f, 6.2f) },
				Inner = new[] { P(3.8f, 0f), P(4.2f, 1.5f), P(3.9f, 3f), P(2.8f, 4.4f), P(1.3f, 5.25f), P(0f, 5.45f) },
				Door = Pointed(1.15f, 1.7f, 3f),
			};
			coral.Gable = Wider(coral.Outer, 0.12f);
			void Branch(PieceBuilder b, Vector3 foot, Vector3 to, float r, int depth)
			{
				Vector3 along = to - foot, side = StructureMath.Unit(Vector3.Cross(along, V(0.3f, 0.9f, 0.4f)));
				b.Tube(new[] { foot, foot + along * 0.5f + side * (0.08f * StructureMath.Length(along)), to }, r, 5, new[] { 1f, 0.8f, 0.55f });
				if (depth <= 0) { b.Ball(to, V(r * 0.75f, r * 0.75f, r * 0.75f), 5); return; }
				float next = StructureMath.Length(along) * 0.62f;
				for (int k = -1; k <= 1; k += 2) Branch(b, to, to + StructureMath.Unit(along * (1f / StructureMath.Length(along)) + side * (0.62f * k) + V(0f, 0.12f, b.Random.Between(-0.3f, 0.3f))) * next, r * 0.62f, depth - 1);
			}
			coral.Bay = b =>
			{
				b.Use(Surface.Coral);
				Mirror(b, k =>
				{
					b.Tube(new[] { V(k * 4.6f, -0.5f, 0f), V(k * 5.05f, 1.5f, 0f), V(k * 4.7f, 3.25f, 0f), V(k * 3.45f, 4.9f, 0f), V(k * 1.6f, 6f, 0f), V(0f, 6.3f, 0f) }, 0.16f, 6);
					if (b.Middling) Branch(b, V(k * 4.65f, 3.2f, 0f), V(k * 5.25f, 4.1f, b.Random.Between(-0.3f, 0.3f)), 0.13f, b.Fine ? 2 : 1);
					if (b.Middling) Horn(b, new[] { V(k * 4.02f, 0f, 0f), V(k * 4.14f, 1.5f, 0f), V(k * 3.85f, 3f, 0f), V(k * 2.75f, 4.36f, 0f), V(k * 0.6f, 5.34f, 0f) }, 0.1f, 6);
				});
				b.Use(Surface.Glow);
				// Shining growth along the walls lights it from inside.
				if (b.Middling) Mirror(b, k => { for (int i = 0; i < 3; i++) b.Ball(V(k * 4.12f, 1.9f + 0.16f * i, -0.6f + 0.55f * i), V(0.07f, 0.09f, 0.09f), 7); });
				b.Mark(MarkKind.Magic, V(0f, 3.6f, 0f), 0.9f);
			};
			void Scallop(PieceBuilder b, Vector3 at, float r)
			{
				// A shell stood on its hinge, its ribs a fan.
				b.Use(Surface.Marble);
				int ribs = b.Fine ? 11 : 7;
				for (int i = 0; i < ribs; i++)
				{
					float turn = -78f + 156f * i / (ribs - 1);
					StructureMath.SinCos(turn, out float s, out float c);
					b.Tube(new[] { at, at + V(s * r * 0.55f, c * r * 0.55f, 0.16f * r), at + V(s * r, c * r, 0.02f * r) }, r * 0.14f, 6, new[] { 0.3f, 0.75f, 0.95f });
				}
				b.Ball(at, V(r * 0.2f, r * 0.14f, r * 0.14f), 8);
			}
			coral.Back = b => Scallop(b, V(0f, 3.1f, 0.6f), 2f);
			coral.Front = b =>
			{
				Scallop(b, V(0f, 3.35f, 0.7f), 2.5f);
				b.Use(Surface.Coral);
				DoorFrame(b, coral.Door, 0.28f, 0.45f, 0.85f);
				Mirror(b, k =>
				{
					b.Tube(new[] { V(k * 1.9f, -0.5f, 0.8f), V(k * 2.05f, 1.2f, 0.95f), V(k * 1.9f, 2.6f, 0.85f) }, 0.2f, 7, new[] { 1.4f, 1f, 0.8f });
					b.SolidBetween(k * 1.98f - 0.22f, 0f, 0.6f, k * 1.98f + 0.22f, 2.4f, 1.1f);
					Branch(b, V(k * 1.9f, 2.5f, 0.85f), V(k * 2.4f, 3.4f, 1f), 0.15f, b.Fine ? 2 : 1);
					Branch(b, V(k * 4.6f, 3f, 0.4f), V(k * 5.5f, 4.3f, 0.5f), 0.18f, b.Fine ? 2 : 1);
				});
				b.Use(Swatch.Cream);
				b.Ball(V(0f, 3.4f, 0.98f), V(0.24f, 0.24f, 0.24f), 11);
			};
			halls.Add(coral);

			// ── Two pointed halls: a dark one and a white one ──
			foreach (bool dark in new[] { true, false })
			{
				bool night = dark;
				Surface stone = night ? Surface.Obsidian : Surface.Marble, trim = night ? Surface.Basalt : Surface.Carved;
				var pointed = new Hall
				{
					Make = night ? Facing.Metal : Facing.Marble, Name = night ? "Dark Hall" : "White Hall", Outside = night ? Surface.Basalt : Surface.Marble, Inside = night ? Surface.Basalt : Surface.Marble, End = night ? Surface.Basalt : Surface.Marble,
					DoorHalf = 1.15f, DoorHigh = 3f, Head = 4f, Crease = 25f,
					Outer = new[] { P(4.6f, -0.5f), P(4.6f, 5f), P(5.05f, 4.85f), P(5f, 5.2f), P(3.2f, 7.4f), P(1.4f, 9.6f), P(0f, 11.4f) },
					Inner = new[] { P(4f, 0f), P(4f, 4.2f), P(3.55f, 5.7f), P(2.55f, 7.2f), P(1.2f, 8.5f), P(0f, 9.2f) },
					Door = Pointed(1.15f, 2.1f, 3.7f),
				};
				pointed.Gable = new[] { P(4.75f, -0.5f), P(4.75f, 5.4f), P(3.35f, 7.7f), P(1.5f, 10.1f), P(0f, 12.2f) };
				pointed.Bay = b =>
				{
					Mirror(b, k =>
					{
						// Windows outside and in, a buttress between them.
						b.Push(V(k * 4.6f, 0f, 0f), new Vector3(0f, k * 90f, 0f));
						Lancet(b, 0.5f, 1.3f, 3.2f, 4.3f, 0f, trim);
						b.Pop();
						b.Push(V(k * 4f, 0f, 0f), new Vector3(0f, k * -90f, 0f));
						Lancet(b, 0.5f, 1.3f, 3.2f, 4.1f, 0f, trim);
						b.Pop();
						b.Use(trim);
						b.Hexa(new[] { V(k > 0 ? 4.5f : -5.5f, -0.5f, -1f), V(k > 0 ? 5.5f : -4.5f, -0.5f, -1f), V(k > 0 ? 4.5f : -4.95f, 4.6f, -1f), V(k > 0 ? 4.95f : -4.5f, 4.6f, -1f), V(k > 0 ? 4.5f : -5.5f, -0.5f, -0.62f), V(k > 0 ? 5.5f : -4.5f, -0.5f, -0.62f), V(k > 0 ? 4.5f : -4.95f, 4.6f, -0.62f), V(k > 0 ? 4.95f : -4.5f, 4.6f, -0.62f) }, 0.03f);
						b.SolidBetween(k > 0 ? 4.5f : -5.4f, 0f, -1f, k > 0 ? 5.4f : -4.5f, 2.5f, -0.62f);
						if (night) Horn(b, new[] { V(k * 5.2f, 4.5f, -0.81f), V(k * 5.5f, 5.6f, -0.81f), V(k * 5.15f, 6.7f, -0.81f) }, 0.15f, 6);
						else b.Lathe(V(k * 5.05f, 4.5f, -0.81f), new[] { P(0.2f, 0f), P(0.22f, 0.4f), P(0.1f, 1.2f), P(0f, 2.2f) }, 8);
						b.Use(trim);
						// Ribs spring from slim shafts and cross under the ridge.
						b.Round(V(k * 3.86f, 0f, -0.99f), V(k * 3.86f, 4.2f, -0.99f), 0.13f, 0.12f, 8);
						if (b.Middling) b.Tube(new[] { V(k * 3.86f, 4.2f, -0.99f), V(k * 3.45f, 5.65f, -0.99f), V(k * 2.47f, 7.12f, -0.99f), V(k * 1.15f, 8.4f, -0.99f), V(0f, 9.1f, -0.99f) }, 0.12f, 6);
						b.Lathe(V(k * 3.86f, 4f, -0.99f), new[] { P(0.13f, 0f), P(0.24f, 0.2f), P(0.24f, 0.3f), P(0.12f, 0.36f) }, 8);
						b.Use(night ? Surface.Slate : Surface.Copper);
						if (b.Middling) for (int i = 0; i < 6; i++)
						{
							float t0 = i / 6f, t1 = t0 + 0.2f;
							Vector2 a = At2(pointed.Outer, 3, t0), c = At2(pointed.Outer, 3, Math.Min(1f, t1));
							b.Plank(new[] { V(k * (a.x + 0.09f), a.y + 0.03f, k > 0 ? 1.002f : -1.002f), V(k * (a.x + 0.09f), a.y + 0.03f, k > 0 ? -1.002f : 1.002f) }, new[] { V(k * (c.x + 0.02f), c.y + 0.05f, k > 0 ? 1.002f : -1.002f), V(k * (c.x + 0.02f), c.y + 0.05f, k > 0 ? -1.002f : 1.002f) }, 0.05f);
						}
					});
					b.Use(night ? Surface.Metal : Surface.Gilded);
					b.Beam(V(0f, 11.5f, -1f), V(0f, 11.5f, 1f), 0.16f, 0.2f, up, 0.02f);
					if (b.Middling) for (int i = 0; i < 2; i++) b.Lathe(V(0f, 11.55f, -0.5f + i), new[] { P(0.07f, 0f), P(0.05f, 0.25f), P(0.09f, 0.35f), P(0f, night ? 0.95f : 0.7f) }, 5);
				};
				void Pinnacle(PieceBuilder b, float x, float y, float tall)
				{
					b.Use(trim);
					b.Box(x - 0.38f, -0.5f, 0.3f, x + 0.38f, y, 1.05f, 0.03f);
					b.Lathe(V(x, y, 0.68f), new[] { P(0.52f, 0f), P(0.52f, 0.18f), P(0.34f, 0.3f), P(0.2f, tall * 0.5f), P(0f, tall) }, 8, 0f, 360f, 25f);
					b.SolidBetween(x - 0.38f, 0f, 0.3f, x + 0.38f, 3f, 1.05f);
				}
				Action<PieceBuilder> end = b =>
				{
					Mirror(b, k => Pinnacle(b, k * 4.6f, 6f, 3.6f));
					b.Use(trim);
					b.Lathe(V(0f, 12f, 0.3f), new[] { P(0.3f, 0f), P(0.3f, 0.2f), P(0.12f, 0.4f), P(0.2f, 0.7f), P(0f, 1.9f) }, 8, 0f, 360f, 25f);
				};
				pointed.Back = b => { end(b); b.Push(V(0f, 0f, 0.6f)); Lancet(b, 1.2f, 3f, 6.2f, 8.4f, 0f, trim); b.Pop(); b.Push(V(0f, 0f, 0f), new Vector3(0f, 180f, 0f)); Lancet(b, 1.2f, 3f, 5.6f, 7.6f, 0f, trim); b.Pop(); };
				pointed.Front = b =>
				{
					end(b);
					Mirror(b, k => Pinnacle(b, k * 2f, 4.4f, 2.4f));
					b.Use(trim);
					DoorFrame(b, pointed.Door, 0.24f, 0.5f, 0.95f);
					if (b.Middling) DoorFrame(b, Pointed(1.42f, 2.1f, 4.05f), 0.16f, 0.5f, 0.8f);
					// A round window over the door, its spokes in stone.
					b.Use(Surface.StainedGlass);
					b.Extrude(Disc(0f, 6.6f, 1.05f, b.Sides(20)), 0.55f, 0.63f, 0f, -1, false);
					b.Push(Vector3.zero, new Vector3(0f, 180f, 0f));
					b.Extrude(Disc(0f, 6.4f, 0.95f, b.Sides(20)), -0.02f, 0.02f, 0f, -1, false);
					b.Pop();
					b.Use(trim);
					var ring = new List<Vector3>();
					for (int i = 0; i <= 20; i++) { StructureMath.SinCos(18f * i, out float s, out float c); ring.Add(V(s * 1.12f, 6.6f + c * 1.12f, 0.66f)); }
					b.Tube(ring, 0.12f, 6);
					if (b.Middling) for (int i = 0; i < 8; i++) { StructureMath.SinCos(45f * i, out float s, out float c); b.Beam(V(s * 0.2f, 6.6f + c * 0.2f, 0.65f), V(s * 1.05f, 6.6f + c * 1.05f, 0.65f), 0.07f, 0.08f, front, 0.01f); }
					if (night) Mirror(b, k => Skull(b, V(k * 2f, 3.6f, 1.12f), 0f, 3f));
					else
					{
						b.Use(Surface.Gilded);
						Mirror(b, k => b.Tube(new[] { V(k * 1.75f, 0.3f, 0.64f), V(k * 1.55f, 2f, 0.66f), V(k * 1.75f, 3.4f, 0.66f), V(k * 0.9f, 4.6f, 0.66f), V(k * 0.2f, 5.2f, 0.66f) }, 0.05f, 5));
					}
				};
				halls.Add(pointed);
			}

			// ── A house in a turf mound ──
			var hill = new Hall
			{
				Make = Facing.Thatch, Name = "Hill House", Outside = Surface.Moss, Inside = Surface.Plaster, End = Surface.Plaster, Floor = Surface.Planks, DoorHalf = 0.72f, DoorHigh = 2.3f, Thick = 0.35f, Head = 2.2f, Crease = 60f,
				Outer = new[] { P(5.6f, -0.5f), P(5.05f, 0.7f), P(4.1f, 2.1f), P(2.7f, 3.2f), P(1.2f, 3.7f), P(0f, 3.8f) },
				Inner = new[] { P(2.6f, 0f), P(2.65f, 1.2f), P(2.3f, 2.1f), P(1.5f, 2.75f), P(0.6f, 3.02f), P(0f, 3.05f) },
			};
			var round = new List<Vector2>();
			for (int i = 0; i <= 12; i++) { StructureMath.SinCos(-144f + 24f * i, out float s, out float c); round.Add(P(s * 1.3f, 1.05f + c * 1.3f)); }
			round[0] = P(-0.766f, 0f);
			round[12] = P(0.766f, 0f);
			hill.Door = round.ToArray();
			hill.Gable = new[] { P(4.0f, -0.5f), P(3.95f, 0.8f), P(3.5f, 1.9f), P(2.4f, 2.95f), P(1.1f, 3.45f), P(0f, 3.55f) };
			hill.Bay = b =>
			{
				if (!b.Middling) return;
				b.Use(Surface.Furniture);
				Mirror(b, k =>
				{
					// Bent ribs of oak carry the turf.
					b.Tube(new[] { V(k * 2.56f, 0f, 0f), V(k * 2.6f, 1.2f, 0f), V(k * 2.26f, 2.06f, 0f), V(k * 1.47f, 2.7f, 0f), V(0f, 3.02f, 0f) }, 0.09f, 6);
					b.Box(k * 2.6f - 0.04f, 0f, -1f, k * 2.6f + 0.04f, 0.75f, 1f, 0.01f, 2, Faces.None, true);
				});
				b.Use(Surface.Leaves);
				for (int i = 0; i < 5; i++) { float x = b.Random.Between(-4.6f, 4.6f); b.Boulder(V(x, At3(hill.Outer, Math.Abs(x)) - 0.02f, b.Random.Between(-0.8f, 0.8f)), V(0.3f, 0.12f, 0.3f), 0.3f, 3); }
				var blooms = new[] { Swatch.FlowerWhite, Swatch.FlowerYellow, Swatch.FlowerPink };
				if (b.Fine) for (int i = 0; i < 12; i++) { float x = b.Random.Between(-4.8f, 4.8f); b.Use(blooms[i % 3]); b.Ball(V(x, At3(hill.Outer, Math.Abs(x)) + 0.06f, b.Random.Between(-0.95f, 0.95f)), V(0.045f, 0.03f, 0.045f), 5); }
			};
			hill.Back = b =>
			{
				b.Use(Surface.Moss);
				var rings = new List<Vector3[]>();
				float[] far = { 0.3f, 1.1f, 2.1f, 2.9f }, small = { 1f, 0.94f, 0.68f, 0.12f };
				for (int r = 0; r < 4; r++)
				{
					Vector2[] all = Both(hill.Outer);
					var ring = new Vector3[all.Length];
					for (int i = 0; i < all.Length; i++) ring[i] = V(all[i].x * small[r], (all[i].y + 0.5f) * small[r] - 0.5f, far[r]);
					rings.Add(ring);
				}
				b.Loft(rings, true, true, 60f);
				b.SolidBetween(-3.6f, 0f, 0.2f, 3.6f, 1.6f, 2f);
			};
			hill.Front = b =>
			{
				// The turf laps over the front.
				Vector2[] edge = hill.Gable;
				b.Use(Surface.Furniture);
				Mirror(b, k => { var path = new List<Vector3>(); for (int i = 0; i < edge.Length; i++) path.Add(V(k * edge[i].x, edge[i].y + 0.06f, 0.36f)); b.Tube(path, 0.13f, 6); });
				b.Use(Surface.Moss);
				Mirror(b, k => { for (int i = 0; i < 4; i++) b.Boulder(V(k * (4.65f - 0.45f * i), 0.1f + 0.62f * i, -0.25f), V(0.85f, 0.7f, 0.5f), 0.3f, 4, -0.5f); });
				DoorRing(b, V(0f, 1.05f, 0.35f), 1.3f, 0.11f);
				Mirror(b, k =>
				{
					// Round windows with a cross in them, warm light behind.
					Vector3 at = V(k * 2.35f, 1.35f, 0.35f);
					b.Use(Swatch.FlowerYellow);
					b.Extrude(Disc(at.x, at.y, 0.42f, b.Sides(18)), 0.3f, 0.37f, 0f, -1, false);
					DoorRing(b, at, 0.43f, 0.06f);
					b.Beam(at + V(-0.42f, 0f, 0.02f), at + V(0.42f, 0f, 0.02f), 0.04f, 0.04f, up, 0f);
					b.Beam(at + V(0f, -0.42f, 0.02f), at + V(0f, 0.42f, 0.02f), 0.04f, 0.04f, front, 0f);
					b.Use(Surface.Timber);
					b.Box(at.x - 0.5f, 0.62f, 0.35f, at.x + 0.5f, 0.82f, 0.62f, 0.015f, 0);
					b.Use(Surface.Leaves);
					if (b.Middling) for (int i = 0; i < 3; i++) b.Boulder(V(at.x - 0.3f + 0.3f * i, 0.88f, 0.49f), V(0.18f, 0.12f, 0.14f), 0.3f, 3);
					b.Mark(MarkKind.Lantern, at + V(0f, 0f, 0.3f), 0.5f);
				});
			};
			halls.Add(hill);

			// ── Goblin planks: whatever came to hand ──
			var goblin = new Hall
			{
				Make = Facing.Board, Name = "Goblin Shanty", Outside = Surface.Planks, Inside = Surface.Planks, End = Surface.Planks, Floor = Surface.Earth, DoorHalf = 0.6f, DoorHigh = 2.25f, Thick = 0.14f, Head = 2.4f, Crease = 20f,
				Outer = new[] { P(1.95f, -0.5f), P(2.1f, 2.3f), P(0f, 3.5f) },
				Inner = new[] { P(1.8f, 0f), P(1.95f, 2.3f), P(0f, 3.3f) },
				Door = new[] { P(-0.6f, 0f), P(-0.62f, 2.3f), P(0.66f, 2.42f), P(0.6f, 0f) },
			};
			goblin.Gable = new[] { P(1.95f, -0.5f), P(2.1f, 2.3f), P(0f, 3.5f) };
			goblin.Bay = b =>
			{
				if (!b.Middling) return;
				Mirror(b, k =>
				{
					// Boards nailed over boards, hides over holes.
					b.Use(Surface.Timber);
					for (int i = 0; i < 6; i++)
					{
						float y = 0.15f + 0.38f * i, x = At(goblin.Outer, y) + 0.05f, tilt = b.Random.Between(-0.09f, 0.09f), a = b.Random.Between(-1.15f, -0.5f), c = b.Random.Between(0.5f, 1.15f);
						b.Beam(V(k * x, y - tilt, a), V(k * x, y + tilt, c), 0.05f, b.Random.Between(0.2f, 0.32f), up, 0.01f);
					}
					b.Use(b.Random.Chance(0.5f) ? Surface.Hide : Surface.Canvas);
					float z = b.Random.Between(-0.4f, 0.4f);
					b.Beam(V(k * 2.12f, 1.4f, z - 0.35f), V(k * 2.12f, 1.44f, z + 0.35f), 0.05f, 0.7f, up, 0.01f);
					b.Use(b.Random.Chance(0.6f) ? Surface.Thatch : Surface.Hide);
					for (int i = 0; i < 2; i++)
					{
						float t = b.Random.Between(-0.05f, 0.05f), x0 = 2.45f - 1.15f * i, x1 = x0 - 1.35f, y0 = 2.18f + 0.657f * i + 0.12f, y1 = y0 + 0.77f;
						b.Plank(new[] { V(k * x0, y0 + t, k * 1.06f), V(k * (x0 - 0.12f), y0 - t, 0f), V(k * x0, y0, k * -1.06f) }, new[] { V(k * x1, y1, k * 1.06f), V(k * x1, y1, 0f), V(k * x1, y1, k * -1.06f) }, 0.1f);
					}
				});
				b.Use(Surface.Timber);
				b.Beam(V(0.05f, 3.62f, -1.1f), V(-0.05f, 3.7f, 1.1f), 0.12f, 0.12f, up, 0.015f);
			};
			Action<PieceBuilder> crooked = b =>
			{
				b.Use(Surface.Timber);
				Mirror(b, k => b.Beam(V(k * 2.05f, -0.5f, 0.2f), V(k * -0.55f, 4.3f + 0.2f * k, 0.22f), 0.13f, 0.13f, front, 0.015f));
				Skull(b, V(0f, 3.45f, 0.33f), 0f, 2.2f);
			};
			goblin.Back = crooked;
			goblin.Front = b =>
			{
				crooked(b);
				b.Use(Surface.Timber);
				b.Beam(V(-0.72f, -0.5f, 0.17f), V(-0.74f, 2.45f, 0.17f), 0.16f, 0.14f, front, 0.015f);
				b.Beam(V(0.72f, -0.5f, 0.17f), V(0.76f, 2.55f, 0.17f), 0.16f, 0.14f, front, 0.015f);
				b.Beam(V(-1.05f, 2.42f, 0.2f), V(1.1f, 2.56f, 0.2f), 0.16f, 0.16f, up, 0.015f);
				if (!b.Middling) return;
				b.Use(Surface.Hide);
				// Half a hide hangs in the way.
				b.Cloth((u, v) => V(-0.58f + 0.42f * u, 2.4f - (1.35f + 0.15f * (float)Math.Sin(u * 9f)) * v, 0.18f + 0.03f * (float)Math.Sin(u * 12f) * v), 5, 4);
			};
			halls.Add(goblin);
			return halls;
		}

		private static List<Vector2> Disc(float x, float y, float radius, int count)
		{
			var points = new List<Vector2>();
			for (int i = 0; i < count; i++) { StructureMath.SinCos(-360f * i / count, out float s, out float c); points.Add(P(x + s * radius, y + c * radius)); }
			return points;
		}

		/// <summary>A ring of oak on a wall that looks towards +z.</summary>
		private static void DoorRing(PieceBuilder b, Vector3 at, float radius, float thick)
		{
			b.Use(Surface.Furniture);
			var ring = new List<Vector3>();
			int steps = b.Sides(20);
			for (int i = 0; i <= steps; i++) { StructureMath.SinCos(360f * i / steps, out float s, out float c); ring.Add(at + V(s * radius, c * radius, 0f)); }
			b.Tube(ring, thick, 6);
		}

		/// <summary>A point on an outline from one of its corners on, by how far along the way to the ridge it lies.</summary>
		private static Vector2 At2(Vector2[] half, int from, float t)
		{
			float at = from + t * (half.Length - 1 - from);
			int i = Math.Min(half.Length - 2, (int)at);
			return half[i] + (half[i + 1] - half[i]) * (at - i);
		}

		/// <summary>How high an outline is at a distance from the middle.</summary>
		private static float At3(Vector2[] half, float x)
		{
			for (int i = 0; i + 1 < half.Length; i++) if (x <= half[i].x && x >= half[i + 1].x) return half[i].y + (half[i + 1].y - half[i].y) * (half[i].x - x) / Math.Max(0.001f, half[i].x - half[i + 1].x);
			return half[half.Length - 1].y;
		}
	}
}
