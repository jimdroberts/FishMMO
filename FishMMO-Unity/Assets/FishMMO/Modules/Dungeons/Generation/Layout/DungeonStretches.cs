using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One stretch of a dungeon built from one kit: what a room put there looks like.</summary>
	internal sealed class KitStretch
	{
		/// <summary>The line of the mix it stands for; -1 for a dungeon without one.</summary>
		public int Line = -1;
		public int Kit;
		/// <summary>How its corridors and roofed rooms are made: built, or hollowed out.</summary>
		public SpaceForm Inside;
		public bool Roofed = true, Open;
		/// <summary>For a kit that makes only open ground: the stretch whose kit makes the corridors to it and the huts beside it.</summary>
		public KitStretch Beside;

		/// <summary>The stretch that corridors and small rooms belong to here.</summary>
		public KitStretch Indoors => Roofed || Beside == null ? this : Beside;
	}

	/// <summary>
	/// Shares the way to the boss out among the kits of a mix before the first room is laid: which main room is built from
	/// which, and which of them lie under the sky. Side rooms and corridors follow the room they lead off.
	/// </summary>
	internal sealed class DungeonStretches
	{
		private sealed class Part
		{
			public int Line, Kit, Rooms = 1;
			public MixPlace Where;
			public long Share;
		}

		/// <summary>By main room.</summary>
		public readonly KitStretch[] Of;
		public readonly bool[] Open;
		/// <summary>Kits for the hidden rooms.</summary>
		public readonly List<KitStretch> Secret = new List<KitStretch>();
		/// <summary>Kits there was no main room left for: side rooms are built from them.</summary>
		public readonly List<KitStretch> Left = new List<KitStretch>();

		private readonly DungeonMix mix;
		private readonly DungeonRandom random;

		/// <param name="levels">The floor of each main room.</param>
		/// <param name="zones">The stretch between two locks each main room is in.</param>
		public DungeonStretches(DungeonMix mix, int[] levels, int[] zones, DungeonRandom random)
		{
			this.mix = mix;
			this.random = random;
			int count = levels.Length;
			Of = new KitStretch[count];
			Open = new bool[count];
			List<Part> parts = Parts(count);
			Arrange(parts, levels, zones);
			int at = 0;
			var stretches = new List<KitStretch>();
			foreach (Part part in parts)
			{
				// Two of one line side by side are one stretch.
				KitStretch stretch = at > 0 && Of[at - 1].Line == part.Line ? Of[at - 1] : Make(part.Line);
				stretches.Add(stretch);
				for (int i = 0; i < part.Rooms; i++)
				{
					Of[at + i] = stretch;
				}
				ChooseOpen(stretch, at, part.Rooms, count);
				at += part.Rooms;
			}
			for (int i = 0; i < stretches.Count; i++)
			{
				// The nearest one that has a roof, on the way in rather than on the way on.
				for (int away = 1; away < stretches.Count && !stretches[i].Roofed && stretches[i].Beside == null; away++)
				{
					if (i - away >= 0 && stretches[i - away].Roofed)
					{
						stretches[i].Beside = stretches[i - away];
					}
					else if (i + away < stretches.Count && stretches[i + away].Roofed)
					{
						stretches[i].Beside = stretches[i + away];
					}
				}
			}
		}

		private KitStretch Make(int line)
		{
			DungeonMixKit kit = mix.Kits[line];
			bool built = kit.Forms.Contains(SpaceForm.Built), cave = kit.Forms.Contains(SpaceForm.Cave);
			return new KitStretch
			{
				Line = line, Kit = mix.KitOf(line), Roofed = built || cave, Open = kit.Forms.Contains(SpaceForm.Open),
				Inside = built && cave ? random.Chance(0.5f) ? SpaceForm.Built : SpaceForm.Cave : cave ? SpaceForm.Cave : SpaceForm.Built,
			};
		}

		/// <summary>A stretch of the first kit of the mix that makes rooms of a form, or null when none does.</summary>
		public KitStretch For(SpaceForm form)
		{
			for (int i = 0; i < mix.Kits.Count; i++)
			{
				if (mix.Kits[i].Share > 0f && mix.Kits[i].Forms.Contains(form))
				{
					KitStretch made = Make(i);
					made.Inside = form;
					return made;
				}
			}
			return null;
		}

		/// <summary>The stretches of the main way and how many rooms each has, in no order yet.</summary>
		private List<Part> Parts(int count)
		{
			var parts = new List<Part>();
			long total = 0;
			for (int i = 0; i < mix.Kits.Count; i++)
			{
				long share = Mathf.RoundToInt((float)(mix.Kits[i].Share * 1000f));
				if (share <= 0)
				{
					continue;
				}
				if (mix.Kits[i].Where == MixPlace.Secret)
				{
					Secret.Add(Make(i));
				}
				else if (parts.Count < count)
				{
					total += share;
					parts.Add(new Part { Line = i, Kit = mix.KitOf(i), Where = mix.Kits[i].Where, Share = share });
				}
				else
				{
					Left.Add(Make(i));
				}
			}
			if (parts.Count == 0)
			{
				// Kits for the hidden rooms only, or none at all: the first one asked for makes the rest.
				parts.Add(new Part { Line = 0, Kit = mix.KitOf(0), Share = 1 });
				total = 1;
			}
			var pieces = new int[mix.Kits.Count];
			var ofKit = new int[mix.Kits.Count];
			foreach (Part part in parts)
			{
				pieces[part.Line]++;
				ofKit[part.Kit]++;
			}
			int first = parts.Count, wanted = Math.Min(count, Math.Max(first, mix.Changes + 1));
			while (parts.Count < wanted)
			{
				// The largest share is the next to be found in one more place, as long as something can lie between.
				Part most = null;
				for (int i = 0; i < first; i++)
				{
					Part part = parts[i];
					if (ofKit[part.Kit] * 2 <= parts.Count && (most == null || part.Share * (pieces[most.Line] + 1) > most.Share * (pieces[part.Line] + 1)))
					{
						most = part;
					}
				}
				if (most == null)
				{
					break;
				}
				pieces[most.Line]++;
				ofKit[most.Kit]++;
				parts.Add(new Part { Line = most.Line, Kit = most.Kit, Share = most.Share });
			}
			for (int left = count - parts.Count; left > 0; left--)
			{
				Part shortest = null;
				long least = long.MinValue;
				foreach (Part part in parts)
				{
					long missing = part.Share * count * 1000 / (total * pieces[part.Line]) - part.Rooms * 1000;
					if (missing > least)
					{
						least = missing;
						shortest = part;
					}
				}
				shortest.Rooms++;
			}
			return parts;
		}

		/// <summary>Puts the stretches in the order that suits their places best: from a few shuffles, each bettered by swaps until none helps.</summary>
		private void Arrange(List<Part> parts, int[] levels, int[] zones)
		{
			int low = int.MaxValue, high = int.MinValue;
			foreach (int level in levels)
			{
				low = Math.Min(low, level);
				high = Math.Max(high, level);
			}
			var best = new List<Part>(parts);
			long bestCost = long.MaxValue;
			for (int go = 0; go < 6; go++)
			{
				random.Shuffle(parts);
				long cost = Cost(parts, levels, zones, low, high);
				for (bool better = true; better;)
				{
					better = false;
					for (int i = 0; i < parts.Count; i++)
					{
						for (int j = i + 1; j < parts.Count; j++)
						{
							(parts[i], parts[j]) = (parts[j], parts[i]);
							long now = Cost(parts, levels, zones, low, high);
							if (now < cost)
							{
								cost = now;
								better = true;
							}
							else
							{
								(parts[i], parts[j]) = (parts[j], parts[i]);
							}
						}
					}
				}
				if (cost < bestCost)
				{
					bestCost = cost;
					best.Clear();
					best.AddRange(parts);
				}
			}
			parts.Clear();
			parts.AddRange(best);
		}

		private static long Cost(List<Part> parts, int[] levels, int[] zones, int low, int high)
		{
			long cost = 0;
			int at = 0;
			for (int i = 0; i < parts.Count; i++)
			{
				Part part = parts[i];
				int end = at + part.Rooms;
				if (i > 0 && parts[i - 1].Kit == part.Kit)
				{
					// Two stretches run into one: a change fewer, which is better than a kit kept from the entrance or the boss.
					cost += 900;
				}
				if (at > 1 && end > at + 1 && zones[at + 1] != zones[at])
				{
					// The next lock's key would lie in the stretch's first room, with nowhere but beside it for the door.
					cost += 60;
				}
				switch (part.Where)
				{
					case MixPlace.Start:
						cost += at * 1000;
						break;
					case MixPlace.End:
						cost += (levels.Length - end) * 1000;
						break;
					case MixPlace.Middle:
						cost += Math.Abs(at + end - levels.Length) * 50;
						break;
					case MixPlace.Deep:
					case MixPlace.High:
						int off = 0;
						for (int k = at; k < end; k++)
						{
							off += part.Where == MixPlace.Deep ? levels[k] - low : high - levels[k];
						}
						cost += off * 200 / part.Rooms;
						break;
				}
				at = end;
			}
			return cost;
		}

		/// <summary>Which rooms of a stretch lie under the sky: all of them when its kit makes nothing else, or one at least, a great one if there is any.</summary>
		private void ChooseOpen(KitStretch stretch, int first, int rooms, int count)
		{
			if (!stretch.Open)
			{
				return;
			}
			int most = -1, best = first;
			for (int i = first; i < first + rooms; i++)
			{
				int weight = (i == count - 1 ? 5 : i == 1 && count >= 6 ? 4 : i == 0 ? 3 : 1) * 100 + random.Range(0, 250);
				if (weight > most)
				{
					most = weight;
					best = i;
				}
				Open[i] = !stretch.Roofed || random.Chance(0.3f);
			}
			Open[best] = true;
		}
	}
}
