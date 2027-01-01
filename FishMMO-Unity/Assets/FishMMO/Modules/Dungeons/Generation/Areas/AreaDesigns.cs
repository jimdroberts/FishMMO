using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Every kind of great area there is. A project adds its own from an assembly of its own, with <see cref="Add"/>, as soon
	/// as that is loaded: nothing here has to know of them.
	/// </summary>
	public static partial class AreaDesigns
	{
		private static readonly object adding = new object();
		// Never changed, only replaced: dungeons are laid on other threads meanwhile.
		private static volatile AreaDesign[] all = Make();
		private static readonly HashSet<int> added = new HashSet<int>();

		private static AreaDesign[] Make()
		{
			var made = new List<AreaDesign>();
			AddFirst(made);
			AddMore(made);
			AddMazes(made);
			AddMonuments(made);
			return Sorted(made);
		}

		static partial void AddFirst(List<AreaDesign> into);
		static partial void AddMore(List<AreaDesign> into);
		static partial void AddMazes(List<AreaDesign> into);
		static partial void AddMonuments(List<AreaDesign> into);

		private static AreaDesign[] Sorted(List<AreaDesign> designs)
		{
			designs.Sort((a, b) => a.Number.CompareTo(b.Number));
			return designs.ToArray();
		}

		/// <summary>
		/// Adds a kind of area, or puts it in the place of the one with its number. Servers and browsers must add the same ones:
		/// a dungeon is laid by both.
		/// </summary>
		public static void Add(AreaDesign design)
		{
			if (design == null)
			{
				throw new ArgumentNullException(nameof(design));
			}
			lock (adding)
			{
				var designs = new List<AreaDesign>(all);
				designs.RemoveAll(one => one.Number == design.Number);
				designs.Add(design);
				all = Sorted(designs);
				added.Add(design.Number);
			}
		}

		/// <summary>Whether a kind of area came from an assembly of the project's own.</summary>
		public static bool IsAdded(int number)
		{
			lock (adding)
			{
				return added.Contains(number);
			}
		}

		/// <summary>By their numbers.</summary>
		public static IReadOnlyList<AreaDesign> All => all;

		public static AreaDesign Get(int number) => Array.Find(all, design => design.Number == number);

		public static AreaDesign Find(string name) => Array.Find(all, design => string.Equals(design.Name, name, StringComparison.OrdinalIgnoreCase));
	}
}
