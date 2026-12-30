#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A kit's slots as people read them, and putting prefabs of one's own into them.</summary>
	public static class DungeonKitSlots
	{
		/// <summary>Slots that belong together, in the order the gallery shows them.</summary>
		public static readonly IReadOnlyList<(string Title, DungeonRole[] Roles)> Groups = new (string, DungeonRole[])[]
		{
			("Floors and ceilings", new[] { DungeonRole.Floor, DungeonRole.BrokenFloor, DungeonRole.Ceiling, DungeonRole.BrokenCeiling, DungeonRole.SlabEdge, DungeonRole.Beam, DungeonRole.BeamBracket }),
			("Walls", new[] { DungeonRole.Wall, DungeonRole.WallLow, DungeonRole.WallMid, DungeonRole.WallHigh, DungeonRole.WallHem, DungeonRole.Seam }),
			("Cut and round corners", new[]
			{
				DungeonRole.CutWall, DungeonRole.CutWallLow, DungeonRole.CutWallMid, DungeonRole.CutWallHigh,
				DungeonRole.RoundWall2, DungeonRole.RoundWall2Low, DungeonRole.RoundWall2Mid, DungeonRole.RoundWall2High,
				DungeonRole.RoundWall3, DungeonRole.RoundWall3Low, DungeonRole.RoundWall3Mid, DungeonRole.RoundWall3High,
			}),
			("Raised floors and steps", new[]
			{
				DungeonRole.Riser1, DungeonRole.Riser2, DungeonRole.Riser3, DungeonRole.Step1, DungeonRole.StepFlankLeft1, DungeonRole.StepFlankRight1,
				DungeonRole.Step2, DungeonRole.StepFlankLeft2, DungeonRole.StepFlankRight2,
			}),
			("Cover, windows and water", new[]
			{
				DungeonRole.Pier, DungeonRole.PierLow, DungeonRole.PierMid, DungeonRole.PierHigh, DungeonRole.PierShort, DungeonRole.LowWall, DungeonRole.LowWallPost, DungeonRole.Window, DungeonRole.Pool, DungeonRole.PoolRim,
			}),
			("Doorways", new[]
			{
				DungeonRole.Arch, DungeonRole.ArchLow, DungeonRole.ArchMid, DungeonRole.ArchHigh, DungeonRole.ArchReveal,
				DungeonRole.Door, DungeonRole.DoorLow, DungeonRole.DoorMid, DungeonRole.DoorHigh, DungeonRole.DoorReveal, DungeonRole.LockSign,
				DungeonRole.Secret, DungeonRole.SecretLow, DungeonRole.SecretMid, DungeonRole.SecretHigh,
				DungeonRole.Breach, DungeonRole.BreachLow, DungeonRole.BreachMid, DungeonRole.BreachHigh,
			}),
			("Doors, keys and ways out", new[] { DungeonRole.LeafLocked, DungeonRole.LeafBarred, DungeonRole.LeafSecret, DungeonRole.Seal, DungeonRole.Lever, DungeonRole.WayOut }),
			("Posts and pillars", new[]
			{
				DungeonRole.Post, DungeonRole.PostLow, DungeonRole.PostMid, DungeonRole.PostHigh,
				DungeonRole.Pillar, DungeonRole.PillarLow, DungeonRole.PillarMid, DungeonRole.PillarHigh, DungeonRole.PillarBroken, DungeonRole.Railing,
			}),
			("Stairs", new[] { DungeonRole.Stair, DungeonRole.StairFlankLeft, DungeonRole.StairFlankRight, DungeonRole.StairBack, DungeonRole.StairRailLeft, DungeonRole.StairRailRight, DungeonRole.StairPeople18, DungeonRole.StairPeople24, DungeonRole.StairPeople30 }),
			("Broken outer walls", new[]
			{
				DungeonRole.VistaFoot, DungeonRole.VistaCrown, DungeonRole.VistaEndLeft, DungeonRole.VistaEndRight, DungeonRole.VistaEndLeftMid, DungeonRole.VistaEndRightMid, DungeonRole.Rubble,
			}),
			("Open air", new[] { DungeonRole.OpenWall, DungeonRole.OpenArch, DungeonRole.OpenDoor, DungeonRole.OpenPost, DungeonRole.OpenBank, DungeonRole.OpenBankArch, DungeonRole.OpenBankDoor, DungeonRole.OpenBankPost }),
			("Growths and litter", new[] { DungeonRole.WallDressing, DungeonRole.FloorDressing, DungeonRole.CeilingDressing }),
			("Traps", new[] { DungeonRole.TrapFrame, DungeonRole.TrapSpikes, DungeonRole.TrapDarts, DungeonRole.TrapDartMouths, DungeonRole.TrapFire, DungeonRole.TrapFalling }),
			("Furniture", new[] { DungeonRole.Furnishing }),
		};

		/// <summary>What a slot is called and what goes in it.</summary>
		public static (string Name, string About) Words(DungeonRole role)
		{
			const string low = "The bottom storey of a tall room.", mid = "A storey in the middle of a tall room.", high = "The top storey of a tall room.";
			switch (role)
			{
				case DungeonRole.Floor: return ("Floor", "One square of floor.");
				case DungeonRole.BrokenFloor: return ("Broken floor", "A floor with a hole players fall through.");
				case DungeonRole.Ceiling: return ("Ceiling", "One square of ceiling.");
				case DungeonRole.BrokenCeiling: return ("Broken ceiling", "The ceiling round a hole in the floor over it.");
				case DungeonRole.SlabEdge: return ("Floor edge", "The side of a floor where a room is open to the one below.");
				case DungeonRole.Beam: return ("Beam", "Runs across the ceiling.");
				case DungeonRole.BeamBracket: return ("Beam end", "Holds a beam up at the wall.");
				case DungeonRole.Wall: return ("Wall", "A wall of an ordinary room, floor to ceiling.");
				case DungeonRole.WallLow: return ("Wall, bottom", low);
				case DungeonRole.WallMid: return ("Wall, middle", mid);
				case DungeonRole.WallHigh: return ("Wall, top", high);
				case DungeonRole.WallHem: return ("Wall, underside", "The bottom of a wall that starts one storey up.");
				case DungeonRole.Seam: return ("Join between kits", "The broken end of one kit where another begins.");
				case DungeonRole.CutWall: return ("Slanting wall", "Cuts the corner off a room, floor to ceiling.");
				case DungeonRole.CutWallLow: return ("Slanting wall, bottom", low);
				case DungeonRole.CutWallMid: return ("Slanting wall, middle", mid);
				case DungeonRole.CutWallHigh: return ("Slanting wall, top", high);
				case DungeonRole.RoundWall2: return ("Round wall, small", "A quarter of a circle two squares in radius, floor to ceiling.");
				case DungeonRole.RoundWall2Low: return ("Round wall, small, bottom", low);
				case DungeonRole.RoundWall2Mid: return ("Round wall, small, middle", mid);
				case DungeonRole.RoundWall2High: return ("Round wall, small, top", high);
				case DungeonRole.RoundWall3: return ("Round wall, large", "A quarter of a circle three squares in radius, floor to ceiling.");
				case DungeonRole.RoundWall3Low: return ("Round wall, large, bottom", low);
				case DungeonRole.RoundWall3Mid: return ("Round wall, large, middle", mid);
				case DungeonRole.RoundWall3High: return ("Round wall, large, top", high);
				case DungeonRole.Riser1: return ("Front of a raised floor, low", "The side of a floor raised by a quarter of a storey.");
				case DungeonRole.Riser2: return ("Front of a raised floor, middle", "The side of a floor raised by half a storey.");
				case DungeonRole.Riser3: return ("Front of a raised floor, high", "The side of a floor raised by three quarters of a storey.");
				case DungeonRole.Step1: return ("Short steps", "One square of steps that climb a quarter of a storey.");
				case DungeonRole.StepFlankLeft1: return ("Short steps, left side", "Closes the side of them.");
				case DungeonRole.StepFlankRight1: return ("Short steps, right side", "Closes the side of them.");
				case DungeonRole.Step2: return ("Tall steps", "One square of steps that climb half a storey.");
				case DungeonRole.StepFlankLeft2: return ("Tall steps, left side", "Closes the side of them.");
				case DungeonRole.StepFlankRight2: return ("Tall steps, right side", "Closes the side of them.");
				case DungeonRole.Pier: return ("Pier", "A thick pier to stand behind, floor to ceiling.");
				case DungeonRole.PierLow: return ("Pier, bottom", low);
				case DungeonRole.PierMid: return ("Pier, middle", mid);
				case DungeonRole.PierHigh: return ("Pier, top", high);
				case DungeonRole.PierShort: return ("Stump", "A pier broken off at chest height.");
				case DungeonRole.LowWall: return ("Low wall", "As high as one's waist, to take cover behind.");
				case DungeonRole.LowWallPost: return ("Low wall post", "What a low wall ends in, and turns its corners round.");
				case DungeonRole.Window: return ("Barred window", "A wall one can see through and not pass: the same from both sides.");
				case DungeonRole.Pool: return ("Pool", "One square of shallow water, a little lower than the floor.");
				case DungeonRole.PoolRim: return ("Pool edge", "Where the water meets the floor.");
				case DungeonRole.Arch: return ("Doorway", "A wall with an open doorway.");
				case DungeonRole.ArchLow: return ("Doorway, bottom", low);
				case DungeonRole.ArchMid: return ("Doorway, middle", mid);
				case DungeonRole.ArchHigh: return ("Doorway, top", high);
				case DungeonRole.Breach: return ("Broken way out", "A wall broken through, with the way out to a great cavern in it.");
				case DungeonRole.BreachLow: return ("Broken way out, bottom", low);
				case DungeonRole.BreachMid: return ("Broken way out, middle", mid);
				case DungeonRole.BreachHigh: return ("Broken way out, top", high);
				case DungeonRole.ArchReveal: return ("Doorway, inside", "The thickness of the wall in a doorway.");
				case DungeonRole.Door: return ("Door frame", "A wall with a frame for a door.");
				case DungeonRole.DoorLow: return ("Door frame, bottom", low);
				case DungeonRole.DoorMid: return ("Door frame, middle", mid);
				case DungeonRole.DoorHigh: return ("Door frame, top", high);
				case DungeonRole.DoorReveal: return ("Door frame, inside", "The thickness of the wall round a door.");
				case DungeonRole.LockSign: return ("Lock sign", "Over a locked door: one for each of the four locks, in order.");
				case DungeonRole.Secret: return ("False wall", "The wall round a hidden door.");
				case DungeonRole.SecretLow: return ("False wall, bottom", low);
				case DungeonRole.SecretMid: return ("False wall, middle", mid);
				case DungeonRole.SecretHigh: return ("False wall, top", high);
				case DungeonRole.LeafLocked: return ("Locked door", "The door itself: one for each of the four locks, in order.");
				case DungeonRole.LeafBarred: return ("Barred door", "Opens from one side only.");
				case DungeonRole.LeafSecret: return ("Hidden door", "The loose piece of wall that swings open.");
				case DungeonRole.Seal: return ("Key", "What opens a locked door: one for each of the four locks, in order.");
				case DungeonRole.Lever: return ("Lever", "Opens a barred door.");
				case DungeonRole.WayOut: return ("Way out", "The light players leave through.");
				case DungeonRole.Post: return ("Corner post", "Covers the corner where two walls meet: a quarter of it.");
				case DungeonRole.PostLow: return ("Corner post, bottom", low);
				case DungeonRole.PostMid: return ("Corner post, middle", mid);
				case DungeonRole.PostHigh: return ("Corner post, top", high);
				case DungeonRole.Pillar: return ("Pillar", "Stands free in a large room.");
				case DungeonRole.PillarLow: return ("Pillar, bottom", low);
				case DungeonRole.PillarMid: return ("Pillar, middle", mid);
				case DungeonRole.PillarHigh: return ("Pillar, top", high);
				case DungeonRole.PillarBroken: return ("Fallen pillar", "What is left of one.");
				case DungeonRole.Railing: return ("Railing", "Along a drop.");
				case DungeonRole.Stair: return ("Stairs", "One whole flight, a storey high.");
				case DungeonRole.StairFlankLeft: return ("Stairs, left side", "Closes the side of a flight.");
				case DungeonRole.StairFlankRight: return ("Stairs, right side", "Closes the side of a flight.");
				case DungeonRole.StairBack: return ("Stairs, back", "Closes the space under the top step.");
				case DungeonRole.StairRailLeft: return ("Stair railing, left", "Along the open side of a flight.");
				case DungeonRole.StairRailRight: return ("Stair railing, right", "Along the open side of a flight.");
				case DungeonRole.StairPeople18: return ("Giants' stairs, small", "A flight with people's steps cut into it, for a dungeon built up to 1.8 times the usual size.");
				case DungeonRole.StairPeople24: return ("Giants' stairs, middle", "The same for a dungeon built up to 2.4 times the usual size.");
				case DungeonRole.StairPeople30: return ("Giants' stairs, large", "The same for a dungeon built up to 3 times the usual size.");
				case DungeonRole.VistaFoot: return ("Broken wall, foot", "What still stands of an outer wall.");
				case DungeonRole.VistaCrown: return ("Broken wall, top", "What still hangs of an outer wall.");
				case DungeonRole.VistaEndLeft: return ("Broken wall, left end", "Where the gap begins.");
				case DungeonRole.VistaEndRight: return ("Broken wall, right end", "Where the gap ends.");
				case DungeonRole.VistaEndLeftMid: return ("Broken wall, left end higher up", "The same over the bottom storey.");
				case DungeonRole.VistaEndRightMid: return ("Broken wall, right end higher up", "The same over the bottom storey.");
				case DungeonRole.Rubble: return ("Rubble", "Fallen stones.");
				case DungeonRole.OpenWall: return ("Cliff or bank", "The edge of a space under the sky, two storeys high.");
				case DungeonRole.OpenArch: return ("Cliff with a way through", "The same with an open doorway.");
				case DungeonRole.OpenDoor: return ("Cliff with a door frame", "The same with a frame for a door.");
				case DungeonRole.OpenPost: return ("Cliff corner", "Where two cliffs meet.");
				case DungeonRole.OpenBank: return ("Low bank", "One storey high: the front of a terrace.");
				case DungeonRole.OpenBankArch: return ("Low bank with a way through", "One storey high with an open doorway. Left empty, the cliff's is used.");
				case DungeonRole.OpenBankDoor: return ("Low bank with a door frame", "One storey high with a frame for a door. Left empty, the cliff's is used.");
				case DungeonRole.OpenBankPost: return ("Low bank corner", "Where two low banks meet.");
				case DungeonRole.WallDressing: return ("Against walls", "Roots, moss, drifts. More of it: a higher number.");
				case DungeonRole.FloorDressing: return ("On floors", "Stones, bones, mushrooms. More of it: a higher number.");
				case DungeonRole.CeilingDressing: return ("Under ceilings", "Icicles, dripstone, roots. More of it: a higher number.");
				case DungeonRole.TrapFrame: return ("Trap surround", "The edge round a trap in the floor.");
				case DungeonRole.TrapSpikes: return ("Spikes", "Come up out of the floor.");
				case DungeonRole.TrapDarts: return ("Dart trap plate", "The plate players step on.");
				case DungeonRole.TrapDartMouths: return ("Dart holes", "In the wall beside the plate.");
				case DungeonRole.TrapFire: return ("Fire grate", "Flames come out of it.");
				case DungeonRole.TrapFalling: return ("Falling stones", "The loose ceiling over the trap.");
				case DungeonRole.Furnishing: return ("Furniture", "Tables, coffins, racks and everything else that stands in rooms.");
				default: return (role.ToString(), string.Empty);
			}
		}

		/// <summary>Whether a slot's lines are numbered things, one for each lock, and not variants one is picked of.</summary>
		public static bool IsNumbered(DungeonRole role) => role == DungeonRole.LockSign || role == DungeonRole.LeafLocked || role == DungeonRole.Seal;

		/// <summary>One line of the gallery: a slot, or one kind of furniture.</summary>
		public sealed class Row
		{
			public string Group, Name, About;
			public DungeonRole Role;
			/// <summary>The furniture's name in the kit; null for a slot.</summary>
			public string Piece;
			/// <summary>The lines of the slot shown, by their numbers in the kit that fills it.</summary>
			public readonly List<int> Variants = new List<int>();
			/// <summary>The kit that fills the slot: this one or the one it starts from. Null when none does.</summary>
			public DungeonKit Owner;
		}

		/// <summary>The rows of a kit's gallery, by group; only those a search finds.</summary>
		public static List<Row> Rows(DungeonKit kit, string search = null)
		{
			var rows = new List<Row>();
			foreach ((string title, DungeonRole[] roles) in Groups)
			{
				foreach (DungeonRole role in roles)
				{
					var owner = kit.Owner((int)role) as DungeonKit;
					if (role == DungeonRole.Furnishing)
					{
						Furniture(rows, title, owner);
						continue;
					}
					(string name, string about) = Words(role);
					var row = new Row { Group = title, Name = name, About = about, Role = role, Owner = owner };
					for (int i = 0; i < kit.Variants((int)role); i++)
					{
						row.Variants.Add(i);
					}
					rows.Add(row);
				}
			}
			string[] words = (search ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			rows.RemoveAll(row => !Array.TrueForAll(words, word => (row.Group + " " + row.Name + " " + row.About).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0));
			return rows;
		}

		private static void Furniture(List<Row> rows, string group, DungeonKit owner)
		{
			var byName = new Dictionary<string, Row>(StringComparer.Ordinal);
			for (int i = 0; i < (owner != null ? owner.Furnishings.Count : 0); i++)
			{
				string piece = owner.Furnishings[i].Piece ?? string.Empty;
				if (!byName.TryGetValue(piece, out Row row))
				{
					row = new Row { Group = group, Name = DungeonKitBook.Spaced(piece), About = "Stands in rooms.", Role = DungeonRole.Furnishing, Piece = piece, Owner = owner };
					byName.Add(piece, row);
					rows.Add(row);
				}
				row.Variants.Add(i);
			}
		}

		// ── Putting one's own in ──────────────────────────────────────

		/// <summary>
		/// Puts a prefab beside a slot's others, as often as they are on average. A kit that had the slot from the one it starts
		/// from gets its lines too, so that nothing vanishes. Returns its number.
		/// </summary>
		public static int Put(DungeonKit kit, DungeonRole role, GameObject prefab)
		{
			DungeonKitSlot slot = OwnSlot(kit, role);
			float weight = 0f;
			int counted = 0;
			foreach (DungeonKitPiece piece in slot.Pieces)
			{
				weight += piece.Prefab != null ? piece.Weight : 0f;
				counted += piece.Prefab != null ? 1 : 0;
			}
			slot.Pieces.Add(new DungeonKitPiece { Prefab = prefab, Weight = counted > 0 && weight > 0f ? weight / counted : 1f });
			return slot.Pieces.Count - 1;
		}

		/// <summary>Puts a prefab in place of one line: a lock's door, or a variant nobody wants. The numbers of the others stay.</summary>
		public static void Exchange(DungeonKit kit, DungeonRole role, int variant, GameObject prefab)
		{
			if (role == DungeonRole.Furnishing)
			{
				DungeonFurnishing own = Furnishings(kit)[variant];
				own.Instead = Behind(own.Instead, own.Prefab, prefab);
				own.Prefab = prefab;
				own.Size = SizeOf(prefab, own.Size);
				return;
			}
			DungeonKitPiece line = OwnSlot(kit, role).Pieces[variant];
			line.Instead = Behind(line.Instead, line.Prefab, prefab);
			line.Prefab = prefab;
		}

		/// <summary>The made prefab a line's own one stands in place of, so that making the kit again leaves the line alone; none once it is back.</summary>
		private static string Behind(string instead, GameObject was, GameObject now)
		{
			string old = string.IsNullOrEmpty(instead) && DungeonKitBuilder.IsMade(was) ? Guid(was) : instead;
			return now == null || old == Guid(now) ? string.Empty : old;
		}

		private static string Guid(GameObject prefab) => UnityEditor.AssetDatabase.AssetPathToGUID(UnityEditor.AssetDatabase.GetAssetPath(prefab));

		/// <summary>A kit's own list of furniture; that of the kit it starts from is copied when it has none.</summary>
		internal static List<DungeonFurnishing> Furnishings(DungeonKit kit)
		{
			OwnFurnishings(kit);
			return kit.Furnishings;
		}

		/// <summary>Adds another look for one kind of furniture. Returns its number.</summary>
		public static int PutFurniture(DungeonKit kit, string piece, GameObject prefab)
		{
			OwnFurnishings(kit);
			int next = 0;
			bool collides = true;
			foreach (DungeonFurnishing other in kit.Furnishings)
			{
				if (other.Piece == piece)
				{
					next = Mathf.Max(next, other.Variant + 1);
					collides = other.Collides;
				}
			}
			kit.Furnishings.Add(new DungeonFurnishing { Piece = piece, Variant = next, Prefab = prefab, Size = SizeOf(prefab, Vector3.one), Collides = collides });
			return kit.Furnishings.Count - 1;
		}

		/// <summary>
		/// Takes a prefab out again. A numbered line gets the one of the kit this one starts from, or stays empty for the kit
		/// builder; a line in the middle stays empty too, since built dungeons count by number, and an empty one is never picked.
		/// </summary>
		public static void Remove(DungeonKit kit, DungeonRole role, int variant)
		{
			var under = kit.Base as DungeonKit;
			if (role == DungeonRole.Furnishing)
			{
				if (variant == kit.Furnishings.Count - 1)
				{
					kit.Furnishings.RemoveAt(variant);
				}
				else if (variant < kit.Furnishings.Count)
				{
					kit.Furnishings[variant].Prefab = null;
				}
				return;
			}
			DungeonKitSlot slot = kit.Slot(role);
			if (slot == null || variant >= slot.Pieces.Count)
			{
				return;
			}
			if (IsNumbered(role))
			{
				slot.Pieces[variant].Prefab = under != null ? under.Prefab((int)role, variant) : null;
			}
			else
			{
				slot.Pieces[variant].Prefab = null;
				while (slot.Pieces.Count > 0 && slot.Pieces[slot.Pieces.Count - 1].Prefab == null)
				{
					slot.Pieces.RemoveAt(slot.Pieces.Count - 1);
				}
			}
			if (SameAsBase(slot, under))
			{
				// Nothing of its own is left in it: it is the base's again, with whatever the base changes to.
				kit.Slots.Remove(slot);
			}
		}

		private static bool SameAsBase(DungeonKitSlot slot, DungeonKit under)
		{
			int role = (int)slot.Role;
			if (slot.Pieces.Count == 0)
			{
				return true;
			}
			if (under == null || under.Variants(role) != slot.Pieces.Count)
			{
				return false;
			}
			for (int i = 0; i < slot.Pieces.Count; i++)
			{
				DungeonKitPiece piece = slot.Pieces[i];
				if (piece.Prefab != under.Prefab(role, i) || !Mathf.Approximately(piece.Weight, under.Weight(slot.Role, i)) || piece.Flat != under.Flat(slot.Role, i))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>How often a line is picked next to the others; 0 never.</summary>
		public static void SetWeight(DungeonKit kit, DungeonRole role, int variant, float weight) => OwnSlot(kit, role).Pieces[variant].Weight = Mathf.Max(0f, weight);

		public static void SetFlat(DungeonKit kit, DungeonRole role, int variant, bool flat) => OwnSlot(kit, role).Pieces[variant].Flat = flat;

		/// <summary>Leaves only one line of a slot to be picked.</summary>
		public static void Only(DungeonKit kit, DungeonRole role, int variant)
		{
			List<DungeonKitPiece> pieces = OwnSlot(kit, role).Pieces;
			for (int i = 0; i < pieces.Count; i++)
			{
				pieces[i].Weight = i != variant ? 0f : pieces[i].Weight > 0f ? pieces[i].Weight : 1f;
			}
		}

		/// <summary>The kit's own lines of a slot; those of the kit it starts from are copied when it has none.</summary>
		private static DungeonKitSlot OwnSlot(DungeonKit kit, DungeonRole role)
		{
			DungeonKitSlot slot = kit.Slot(role);
			if (slot != null && slot.Pieces.Count > 0)
			{
				return slot;
			}
			if (slot == null)
			{
				slot = new DungeonKitSlot { Role = role };
				kit.Slots.Add(slot);
			}
			if (kit.Base is DungeonKit under)
			{
				for (int i = 0; i < under.Variants((int)role); i++)
				{
					slot.Pieces.Add(new DungeonKitPiece { Prefab = under.Prefab((int)role, i), Weight = under.Weight(role, i), Flat = under.Flat(role, i) });
				}
			}
			return slot;
		}

		private static void OwnFurnishings(DungeonKit kit)
		{
			if (kit.Furnishings.Count > 0 || !(kit.Owner((int)DungeonRole.Furnishing) is DungeonKit owner))
			{
				return;
			}
			foreach (DungeonFurnishing piece in owner.Furnishings)
			{
				kit.Furnishings.Add(new DungeonFurnishing { Piece = piece.Piece, Variant = piece.Variant, Prefab = piece.Prefab, Size = piece.Size, Collides = piece.Collides });
			}
		}

		/// <summary>Metres a prefab's look takes across, deep and high.</summary>
		private static Vector3 SizeOf(GameObject prefab, Vector3 otherwise)
		{
			bool any = false;
			var bounds = new Bounds();
			foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
			{
				if (filter.sharedMesh == null)
				{
					continue;
				}
				Bounds own = filter.sharedMesh.bounds;
				Matrix4x4 to = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
				for (int i = 0; i < 8; i++)
				{
					var toward = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
					Vector3 corner = to.MultiplyPoint3x4(own.center + Vector3.Scale(own.extents, toward));
					bounds = any ? bounds : new Bounds(corner, Vector3.zero);
					any = true;
					bounds.Encapsulate(corner);
				}
			}
			return any ? new Vector3(bounds.size.x, bounds.size.z, bounds.size.y) : otherwise;
		}
	}
}
#endif
