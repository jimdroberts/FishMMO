#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.TestHarness
{
	/// <summary>
	/// A short scripted scene of a <see cref="FightReplay"/>: a few players are put on their marks, fresh, and cast named
	/// abilities at named targets at set times. They stand still, so what must come of it can be read from the script, and is
	/// asserted from the record (<see cref="Must"/>).
	/// </summary>
	/// <remarks>Times are seconds from when everyone has stood on their marks long enough to be hit there.</remarks>
	public sealed class FightDrill
	{
		internal struct Mark
		{
			public int Player;
			public Vector3 Position;
			/// <summary>The health it begins with; 0 for all of it.</summary>
			public float Health;
		}

		internal enum OrderKind
		{
			Cast,
			/// <summary>Goes away as a player who logs out does.</summary>
			Leave,
			/// <summary>A new player takes the place of the one who left.</summary>
			Return,
			/// <summary>Goes away, and comes in to the next copy on a new connection, as a player moving between scenes does.</summary>
			ChangeCopy,
		}

		internal sealed class Order
		{
			public OrderKind Kind;
			public float At;
			public int Player;
			public string Ability;
			/// <summary>Who is aimed at; -1 to aim along <see cref="Direction"/>.</summary>
			public int Target = -1;
			public Vector3 Direction;
			/// <summary>How long the key is held down; 0 for a tap.</summary>
			public float Hold;
		}

		/// <summary>What the record must hold of this drill: so many of a kind at least, and at most.</summary>
		public struct Expectation
		{
			public string Kind;
			public int Least, Most;
		}

		public readonly string Name;
		public readonly float Seconds;
		public readonly List<Expectation> Expected = new List<Expectation>();
		/// <summary>Kinds that should come of it but that the script alone does not prove: reported, not asserted.</summary>
		public readonly List<string> Counted = new List<string>();
		internal readonly List<Mark> Marks = new List<Mark>();
		internal readonly List<Order> Orders = new List<Order>();

		public FightDrill(string name, float seconds)
		{
			Name = name;
			Seconds = seconds;
		}

		public FightDrill Stand(int player, float x, float z, float health = 0f)
		{
			Marks.Add(new Mark { Player = player, Position = new Vector3(x, 0f, z), Health = health });
			return this;
		}

		public FightDrill Cast(float at, int player, string ability, int target, float hold = 0f)
		{
			Orders.Add(new Order { At = at, Player = player, Ability = ability, Target = target, Hold = hold });
			return this;
		}

		/// <summary>A cast straight along a level heading, at nobody.</summary>
		public FightDrill CastAlong(float at, int player, string ability, float x, float z, float hold = 0f)
		{
			Orders.Add(new Order { At = at, Player = player, Ability = ability, Direction = new Vector3(x, 0f, z).normalized, Hold = hold });
			return this;
		}

		public FightDrill Leave(float at, int player)
		{
			Orders.Add(new Order { Kind = OrderKind.Leave, At = at, Player = player });
			return this;
		}

		public FightDrill Return(float at, int player)
		{
			Orders.Add(new Order { Kind = OrderKind.Return, At = at, Player = player });
			return this;
		}

		public FightDrill ChangeCopy(float at, int player)
		{
			Orders.Add(new Order { Kind = OrderKind.ChangeCopy, At = at, Player = player });
			return this;
		}

		public FightDrill Must(string kind, int least = 1, int most = int.MaxValue)
		{
			Expected.Add(new Expectation { Kind = kind, Least = least, Most = most });
			return this;
		}

		public FightDrill Count(params string[] kinds)
		{
			Counted.AddRange(kinds);
			return this;
		}

		// ── The drills ──────────────────────────────────────────────────────────────

		/// <summary>The players each copy needs for <see cref="All"/>.</summary>
		public const int Team = 6;

		/// <summary>The wall the drills shoot at, besides the arena's own cover: its near face is at z = -33.75.</summary>
		internal static readonly (string Name, Vector3 Position, Vector3 Size) Wall = ("DrillWall", new Vector3(0f, 1.5f, -34f), new Vector3(6f, 3f, 0.5f));

		/// <summary>Where a player with no part in a drill waits: far from every line of fire.</summary>
		internal static Vector3 Waiting(int player) => new Vector3(22f + 2.5f * player, 0f, 20f);

		/// <summary>The drills of these names: a quick fight about one thing.</summary>
		public static FightDrill[] Only(params string[] names)
		{
			FightDrill[] found = Array.FindAll(All(), drill => Array.IndexOf(names, drill.Name) >= 0);
			if (found.Length != names.Length)
			{
				throw new ArgumentException($"Not every one of these is a drill: {string.Join(", ", names)}.");
			}
			return found;
		}

		/// <summary>What ability objects do in flight and where they end.</summary>
		public static FightDrill[] InFlight() => Only("fly past", "strike", "scenery", "pierce", "ricochet", "fork", "deflect", "shield block", "chain", "goings");

		/// <summary>How buffs come, stack, are renewed, tick and end.</summary>
		public static FightDrill[] WithBuffs() => Only("ward", "burning", "dispel", "dispel another", "freeze", "support");

		/// <summary>
		/// The shipped abilities at work, one thing at a time. Distances, times and amounts are the shipped templates': a
		/// template that changes may need its drill changed with it.
		/// </summary>
		/// <remarks>
		/// The kinds are the record's (<see cref="FightReplay"/>): an ability object's launch and its end (strike, scenery, flew
		/// past, shielded), its turns (ricochet, deflect), pierce and fork; a buff's coming (buff+), stack, refresh, tick, charge
		/// and end (expired, or cut before its time); damage, absorb, heal, kill, rise; cast and interrupt; shifted, for a
		/// player who ended a drill off their mark; leave and join.
		/// </remarks>
		public static FightDrill[] All() => new[]
		{
			// Past someone's shoulder and on into the open, until its life runs out.
			new FightDrill("fly past", 2.5f).Stand(0, -8f, -24f).Stand(1, 4f, -22.4f)
				.CastAlong(0f, 0, "Orc Firebolt", 1f, 0f)
				.Must("flew past").Must("damage", 0, 0),
			// One hit to spend: the one behind is safe.
			new FightDrill("strike", 1.8f).Stand(0, 0f, -24f).Stand(1, 0f, -14f).Stand(2, 0f, -11f)
				.Cast(0f, 0, "Orc Firebolt", 1)
				.Must("strike").Must("damage", 1, 1),
			new FightDrill("scenery", 1.6f).Stand(0, 0f, -29f).Stand(1, 0f, -37f)
				.CastAlong(0f, 0, "Orc Firebolt", 0f, -1f)
				.Must("scenery").Must("damage", 0, 0),
			// Three in a row, aimed at the last.
			new FightDrill("pierce", 2.2f).Stand(0, 0f, -24f).Stand(1, 0f, -19f).Stand(2, 0f, -16f).Stand(3, 0f, -13f)
				.Cast(0f, 0, "Piercing Arrow", 3)
				.Must("pierce").Must("strike").Must("damage", 2),
			new FightDrill("ricochet", 2.4f).Stand(0, 0f, -29f).Stand(1, 2.5f, -30f)
				.CastAlong(0f, 0, "Ricochet Shot", 0f, -1f)
				.Must("ricochet").Count("damage", "scenery", "flew past"),
			// Two bolts go on thirty degrees to either side of the one struck.
			new FightDrill("fork", 3.2f).Stand(0, 0f, -24f).Stand(1, 0f, -16f).Stand(2, 2.5f, -11.67f).Stand(3, -2.5f, -11.67f)
				.Cast(0f, 0, "Forked Bolt", 1)
				.Must("fork").Must("damage").Count("strike", "flew past"),
			// Both bolts arrive while the parry lasts.
			new FightDrill("deflect", 2.8f).Stand(0, 0f, -24f).Stand(1, 0f, -14f).Stand(2, 2f, -24f)
				.Cast(0f, 0, "Orc Firebolt", 1).Cast(0f, 2, "Orc Firebolt", 1).Cast(0.7f, 1, "Deflect", 0)
				.Must("deflect").Count("flew past", "strike"),
			// Six points of damage, three quarters of them taken by the shield.
			new FightDrill("shield block", 3.2f).Stand(0, 0f, -24f).Stand(1, 0f, -16f).Stand(2, 1.5f, -24f)
				.Cast(0f, 1, "Shield Block", 0, 2.6f).Cast(0.8f, 0, "Crossbow Shot", 1).Cast(1.2f, 2, "Orc Firebolt", 1)
				.Must("health lost", 1, 5).Count("shielded", "absorb"),
			new FightDrill("ward", 2.8f).Stand(0, 0f, -24f).Stand(1, 0f, -16f)
				.Cast(0f, 1, "Arcane Ward", 0).Cast(1.2f, 0, "Crossbow Shot", 1)
				.Must("buff+").Must("absorb").Must("buff charge").Must("health lost", 0, 0),
			new FightDrill("area", 4.5f).Stand(0, 0f, -24f).Stand(1, 2f, -24f).Stand(2, -2f, -24f).Stand(3, 0f, -21.5f)
				.Cast(0f, 0, "Area Lesser Fire", 3).Cast(1.6f, 0, "Area Lesser Heal", 3)
				.Must("damage", 2).Must("heal"),
			new FightDrill("cone", 1.5f).Stand(0, 0f, -24f).Stand(1, 0f, -22f).Stand(2, 0f, -26.5f)
				.Cast(0f, 0, "Swipe", 1)
				.Must("damage"),
			new FightDrill("chain", 3f).Stand(0, 0f, -24f).Stand(1, 0f, -15f).Stand(2, 2.5f, -13f).Stand(3, -1f, -11.5f).Stand(4, 2f, -10f)
				.Cast(0f, 0, "Chain Lightning", 1)
				.Must("damage", 2),
			// Held, then let go before its time is out: a pulse every fifth of a second until then.
			new FightDrill("beam", 3.5f).Stand(0, 0f, -24f).Stand(1, 0f, -16f)
				.Cast(0f, 0, "Searing Beam", 1, 2.5f)
				.Must("cast").Must("damage", 3),
			new FightDrill("charge", 3f).Stand(0, 0f, -24f).Stand(1, 0f, -18f)
				.Cast(0f, 0, "Short Charge", 1, 1.4f)
				.Must("cast").Must("shifted").Count("damage"),
			new FightDrill("charge let go early", 2f).Stand(0, 0f, -24f)
				.CastAlong(0f, 0, "Short Charge", 0f, 1f, 0.4f)
				.Must("cast").Must("shifted"),
			// Struck half a second into a cast of one and a half.
			new FightDrill("interrupt", 2.5f).Stand(0, 0f, -24f).Stand(1, 0f, -23.1f)
				.Cast(0f, 1, "Area Lesser Heal", 0).Cast(0.5f, 0, "Disrupting Strike", 1)
				.Must("interrupt"),
			// Held down at first and let go before it is done: nothing leaves the hand.
			new FightDrill("let go", 2f).Stand(0, 0f, -24f)
				.CastAlong(0f, 0, "Lesser Fireball", 0f, 1f, 0.4f)
				.Must("cast").Must("launch", 0, 0),
			// Five hits for three stacks: the last two only renew it. It burns every five seconds.
			new FightDrill("burning", 9.5f).Stand(1, 0f, -16f).Stand(0, 0f, -24f).Stand(2, 5.7f, -21.7f).Stand(3, -5.7f, -21.7f).Stand(4, 8f, -16f).Stand(5, -8f, -16f)
				.Cast(0f, 0, "Ignite", 1).Cast(0.3f, 2, "Ignite", 1).Cast(0.6f, 3, "Ignite", 1).Cast(0.9f, 4, "Ignite", 1).Cast(1.2f, 5, "Ignite", 1)
				.Must("buff+").Must("buff stack").Must("buff refresh").Must("buff tick"),
			new FightDrill("dispel", 3.5f).Stand(0, 0f, -24f).Stand(1, 0f, -16f)
				.Cast(0f, 0, "Ignite", 1).Cast(2f, 1, "Self Dispel Magic", 0)
				.Must("buff+").Must("buff cut"),
			new FightDrill("dispel another", 3.5f).Stand(0, 0f, -24f).Stand(1, 0f, -16f)
				.Cast(0f, 1, "Arcane Ward", 0).Cast(1.2f, 0, "Dispel Magic", 1)
				.Must("buff+").Count("buff cut"),
			// Frozen for three seconds, then not.
			new FightDrill("freeze", 6.5f).Stand(0, 0f, -24f).Stand(1, 0f, -16f)
				.Cast(0f, 0, "Freezing Bolt", 1)
				.Must("buff+").Must("buff expired"),
			new FightDrill("knockback", 2f).Stand(0, 0f, -24f).Stand(1, 0f, -22f).Stand(2, 1.5f, -24f)
				.Cast(0f, 0, "Area Knockback", 1)
				.Must("damage").Must("shifted"),
			new FightDrill("death", 3.5f).Stand(0, 0f, -24f).Stand(1, 0f, -16f, 3f)
				.Cast(0f, 0, "Crossbow Shot", 1)
				.Must("kill", 1, 1).Must("rise", 1, 1),
			new FightDrill("blink", 1.2f).Stand(0, 0f, -24f)
				.CastAlong(0f, 0, "Lesser Teleport", 0f, 1f)
				.Must("shifted"),
			new FightDrill("blink to the one struck", 3f).Stand(0, 0f, -24f).Stand(1, 0f, -14f).Stand(2, 4f, -24f).Stand(3, 4f, -14f)
				.Cast(0f, 0, "Shadowstep", 1).Cast(0.5f, 2, "Blink Bolt", 3)
				.Must("strike").Count("shifted", "damage"),
			new FightDrill("melee", 5.5f).Stand(0, 0f, -24f).Stand(1, 0f, -23.1f)
				.Cast(0f, 0, "Stab", 1).Cast(0.9f, 0, "Punch", 1).Cast(1.8f, 0, "Hamstring", 1).Cast(2.7f, 0, "Stunning Blow", 1).Cast(3.8f, 0, "Orc Slam", 1)
				.Must("damage").Count("buff+", "buff expired", "strike"),
			new FightDrill("support", 8f).Stand(0, 0f, -24f, 40f).Stand(1, 0f, -16f, 40f).Stand(2, 4f, -16f)
				.Cast(0f, 0, "Lesser Heal Self", 1).Cast(1.5f, 0, "Lesser Heal", 1).Cast(3.5f, 0, "Rejuvenate", 1).Cast(5.5f, 0, "Drain Life", 2)
				.Must("heal").Count("buff+", "damage", "strike"),
			// One leaves with an arrow on its way to it and one with its own bolt in the air; both places are taken again.
			new FightDrill("goings", 4.5f).Stand(0, 0f, -24f).Stand(5, 0f, -12f).Stand(4, 6f, -24f).Stand(1, 6f, -8f)
				.Cast(0f, 0, "Piercing Arrow", 5).Cast(0f, 4, "Lesser Fireball", 1)
				.ChangeCopy(0.85f, 5).Leave(1.3f, 4).Return(2f, 5).Return(2.3f, 4)
				.Must("leave", 2, 2).Must("join", 2, 2).Count("damage", "flew past"),
		};
	}
}
#endif
