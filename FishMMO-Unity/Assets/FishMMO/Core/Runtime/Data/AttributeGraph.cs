using System;
using System.Collections.Generic;

namespace FishMMO.Core
{
	/// <summary>How one child attribute adds to its parent's formula modifier (<see cref="AttributeLayout"/>).</summary>
	public enum AttributeFormulaKind : byte
	{
		/// <summary>The child's final value, one for one.</summary>
		Flat = 0,

		/// <summary>The child's final value times a percentage, truncated toward zero: <c>(int)(final * percentage)</c>.</summary>
		Percentage = 1,
	}

	/// <summary>
	/// The shape of one character's attribute graph, flattened: every attribute at a stable slot (ascending template id),
	/// its clamp, the attributes whose formulas read it (its parents, in ascending template id), and the terms of its own
	/// formula (child slot, kind, percentage). Immutable once built; built by <see cref="AttributeLayoutBuilder"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The graph the attribute objects wire up (parents in a sorted dictionary, children and formulas keyed by template name)
	/// is the same graph; this is it as arrays, so <see cref="AttributeGraphRules.Propagate{TVisitor}"/> walks it with no
	/// dictionary, no string and no allocation, and anything without an engine (a job, a test) can step it.
	/// </para>
	/// <para>
	/// Only the two formula kinds the game has are representable (<see cref="AttributeFormulaKind"/>); a graph using any
	/// other is left to the attribute objects.
	/// </para>
	/// </remarks>
	public sealed class AttributeLayout
	{
		/// <summary>How many attributes.</summary>
		public readonly int Count;

		/// <summary>Each slot's template id, ascending.</summary>
		public readonly int[] TemplateIds;

		/// <summary>1 when the slot's final value is held to [<see cref="Min"/>, <see cref="Max"/>].</summary>
		public readonly byte[] ClampFinal;

		/// <summary>Each slot's clamp bounds.</summary>
		public readonly int[] Min, Max;

		/// <summary>Slot i's parents are <see cref="Parents"/>[ParentStart[i] .. ParentStart[i + 1]), ascending template id.</summary>
		public readonly int[] ParentStart;

		/// <summary>The parent slots of every slot, packed.</summary>
		public readonly int[] Parents;

		/// <summary>Slot i's formula terms are [TermStart[i] .. TermStart[i + 1]) in the term arrays.</summary>
		public readonly int[] TermStart;

		/// <summary>Each term's child slot.</summary>
		public readonly int[] TermChild;

		/// <summary>Each term's <see cref="AttributeFormulaKind"/>.</summary>
		public readonly byte[] TermKind;

		/// <summary>Each term's percentage (read for <see cref="AttributeFormulaKind.Percentage"/> only).</summary>
		public readonly float[] TermPercentage;

		/// <summary>The deepest walk <see cref="AttributeGraphRules.Propagate{TVisitor}"/> can make here, plus one: its stack size.</summary>
		public readonly int StackCapacity;

		internal AttributeLayout(int count, int[] templateIds, byte[] clampFinal, int[] min, int[] max, int[] parentStart,
			int[] parents, int[] termStart, int[] termChild, byte[] termKind, float[] termPercentage)
		{
			Count = count;
			TemplateIds = templateIds;
			ClampFinal = clampFinal;
			Min = min;
			Max = max;
			ParentStart = parentStart;
			Parents = parents;
			TermStart = termStart;
			TermChild = termChild;
			TermKind = termKind;
			TermPercentage = termPercentage;
			// An acyclic walk is at most Count frames deep; the depth guard stops a deeper one at MaxPropagationDepth + 1.
			StackCapacity = Math.Min(count, AttributeGraphRules.MaxPropagationDepth + 1) + 1;
		}

		/// <summary>The slot of <paramref name="templateId"/>, when the layout has it.</summary>
		public bool TryGetSlot(int templateId, out int slot)
		{
			slot = Array.BinarySearch(TemplateIds, templateId);
			if (slot < 0)
			{
				slot = -1;
				return false;
			}
			return true;
		}
	}

	/// <summary>
	/// Builds an <see cref="AttributeLayout"/>: nodes by template id, parent edges, formula terms. <see cref="Build"/> refuses a
	/// graph the propagation rules cannot walk exactly as the attribute objects do (a cycle, a repeated parent, an unknown slot).
	/// </summary>
	/// <remarks>Allocates; for a character's (re)wiring, never per tick.</remarks>
	public sealed class AttributeLayoutBuilder
	{
		private struct Node
		{
			public int TemplateId;
			public byte Clamp;
			public int Min, Max;
		}

		private struct Term
		{
			public int Owner, Child;
			public byte Kind;
			public float Percentage;
		}

		private readonly List<Node> nodes = new List<Node>();
		private readonly List<(int Child, int Parent)> parentEdges = new List<(int, int)>();
		private readonly List<Term> terms = new List<Term>();

		/// <summary>Adds an attribute; returns its index in this builder (not yet its slot: see <see cref="SlotOf"/>).</summary>
		public int AddNode(int templateId, bool clampFinal, int min, int max)
		{
			nodes.Add(new Node { TemplateId = templateId, Clamp = clampFinal ? (byte)1 : (byte)0, Min = min, Max = max });
			return nodes.Count - 1;
		}

		/// <summary><paramref name="parent"/>'s formula reads <paramref name="child"/>: a change to the child walks to the parent.</summary>
		public void AddParent(int child, int parent)
		{
			parentEdges.Add((child, parent));
		}

		/// <summary>A term of <paramref name="owner"/>'s formula over <paramref name="child"/>'s final value.</summary>
		public void AddTerm(int owner, int child, AttributeFormulaKind kind, float percentage)
		{
			terms.Add(new Term { Owner = owner, Child = child, Kind = (byte)kind, Percentage = percentage });
		}

		/// <summary>The slot node index <paramref name="node"/> took in the last <see cref="Build"/>.</summary>
		public int SlotOf(int node) => slotOfNode != null && node >= 0 && node < slotOfNode.Length ? slotOfNode[node] : -1;

		private int[] slotOfNode;

		/// <summary>The layout, or null (with <paramref name="reason"/>) when the graph cannot be represented exactly.</summary>
		public AttributeLayout Build(out string reason)
		{
			reason = null;
			int count = nodes.Count;
			// Slots in ascending template id: the order the parents are walked in, and the order the objects' sorted parents use.
			int[] order = new int[count];
			for (int i = 0; i < count; i++)
			{
				order[i] = i;
			}
			Array.Sort(order, (a, b) => nodes[a].TemplateId.CompareTo(nodes[b].TemplateId));
			slotOfNode = new int[count];
			int[] templateIds = new int[count];
			byte[] clamp = new byte[count];
			int[] min = new int[count];
			int[] max = new int[count];
			for (int slot = 0; slot < count; slot++)
			{
				Node node = nodes[order[slot]];
				if (slot > 0 && templateIds[slot - 1] == node.TemplateId)
				{
					reason = $"template id {node.TemplateId} appears twice";
					return null;
				}
				slotOfNode[order[slot]] = slot;
				templateIds[slot] = node.TemplateId;
				clamp[slot] = node.Clamp;
				min[slot] = node.Min;
				max[slot] = node.Max;
			}

			// Parents, grouped by child, each group ascending by slot (= template id).
			int[] parentStart = new int[count + 1];
			foreach ((int child, int parent) in parentEdges)
			{
				if ((uint)child >= (uint)count || (uint)parent >= (uint)count)
				{
					reason = "a parent edge names an unknown node";
					return null;
				}
				parentStart[slotOfNode[child] + 1]++;
			}
			for (int i = 0; i < count; i++)
			{
				parentStart[i + 1] += parentStart[i];
			}
			int[] parents = new int[parentEdges.Count];
			int[] fill = new int[count];
			foreach ((int child, int parent) in parentEdges)
			{
				int c = slotOfNode[child];
				parents[parentStart[c] + fill[c]++] = slotOfNode[parent];
			}
			for (int i = 0; i < count; i++)
			{
				Array.Sort(parents, parentStart[i], parentStart[i + 1] - parentStart[i]);
				for (int k = parentStart[i] + 1; k < parentStart[i + 1]; k++)
				{
					if (parents[k] == parents[k - 1])
					{
						reason = $"template id {templateIds[i]} names a parent twice";
						return null;
					}
				}
			}

			// Terms grouped by owner; their order within a formula does not matter (integer sums), it is kept anyway.
			int[] termStart = new int[count + 1];
			foreach (Term term in terms)
			{
				if ((uint)term.Owner >= (uint)count || (uint)term.Child >= (uint)count)
				{
					reason = "a formula term names an unknown node";
					return null;
				}
				if (term.Kind > (byte)AttributeFormulaKind.Percentage)
				{
					reason = "a formula term has an unknown kind";
					return null;
				}
				termStart[slotOfNode[term.Owner] + 1]++;
			}
			for (int i = 0; i < count; i++)
			{
				termStart[i + 1] += termStart[i];
			}
			int[] termChild = new int[terms.Count];
			byte[] termKind = new byte[terms.Count];
			float[] termPercentage = new float[terms.Count];
			Array.Clear(fill, 0, fill.Length);
			foreach (Term term in terms)
			{
				int owner = slotOfNode[term.Owner];
				int at = termStart[owner] + fill[owner]++;
				termChild[at] = slotOfNode[term.Child];
				termKind[at] = term.Kind;
				termPercentage[at] = term.Percentage;
			}

			// The propagation walks parents depth first and is only bounded on an acyclic graph.
			if (!IsAcyclic(count, parentStart, parents))
			{
				reason = "the parent edges form a cycle";
				return null;
			}

			return new AttributeLayout(count, templateIds, clamp, min, max, parentStart, parents, termStart, termChild, termKind, termPercentage);
		}

		private static bool IsAcyclic(int count, int[] parentStart, int[] parents)
		{
			int[] indegree = new int[count];
			for (int i = 0; i < parents.Length; i++)
			{
				indegree[parents[i]]++;
			}
			var ready = new Stack<int>();
			for (int i = 0; i < count; i++)
			{
				if (indegree[i] == 0)
				{
					ready.Push(i);
				}
			}
			int seen = 0;
			while (ready.Count > 0)
			{
				int node = ready.Pop();
				seen++;
				for (int k = parentStart[node]; k < parentStart[node + 1]; k++)
				{
					if (--indegree[parents[k]] == 0)
					{
						ready.Push(parents[k]);
					}
				}
			}
			return seen == count;
		}
	}

	/// <summary>
	/// One character's attribute numbers, by <see cref="AttributeLayout"/> slot: base value, external modifier (the
	/// contributor ledger's sum), formula modifier, final value, and, for a resource, its current value. The storage the
	/// attribute objects read and write while their controller has a flat graph.
	/// </summary>
	/// <remarks>Also holds the propagation's stack, so two characters can propagate at once on two threads.</remarks>
	public sealed class AttributeValues
	{
		/// <summary>Base values.</summary>
		public readonly int[] Value;

		/// <summary>External modifiers.</summary>
		public readonly int[] External;

		/// <summary>Formula modifiers (derived).</summary>
		public readonly int[] Formula;

		/// <summary>Final values (derived).</summary>
		public readonly int[] Final;

		/// <summary>Resources' current values; 0 for an attribute that is not a resource.</summary>
		public readonly float[] Current;

		internal readonly int[] StackSlot;
		internal readonly int[] StackCursor;

		/// <summary>Values for <paramref name="layout"/>, all zero.</summary>
		public AttributeValues(AttributeLayout layout)
		{
			int count = layout.Count;
			Value = new int[count];
			External = new int[count];
			Formula = new int[count];
			Final = new int[count];
			Current = new float[count];
			StackSlot = new int[layout.StackCapacity];
			StackCursor = new int[layout.StackCapacity];
		}
	}

	/// <summary>
	/// A character's attribute graph as a component: its layout and its values. Both are shared with the character's
	/// attribute controller, which keeps the values current (they are the attribute objects' storage).
	/// </summary>
	/// <remarks>Main thread, or a system that owns the entity for the phase; never copied out, changed and set back.</remarks>
	public struct CharacterAttributeSheet
	{
		/// <summary>The graph's shape; null while the character has no flat graph.</summary>
		public AttributeLayout Layout;

		/// <summary>The graph's numbers.</summary>
		public AttributeValues Values;

		/// <summary>True when the sheet names a graph.</summary>
		public bool IsValid => Layout != null && Values != null;
	}

	/// <summary>Told of each step of <see cref="AttributeGraphRules.Propagate{TVisitor}"/>, in the order the attribute objects' own walk takes them.</summary>
	public interface IAttributeVisitor
	{
		/// <summary>
		/// The walk has finished with <paramref name="slot"/> (its value and every parent it walked to): where an attribute object
		/// announces its change.
		/// </summary>
		void Visited(int slot);

		/// <summary>The walk would have gone past <see cref="AttributeGraphRules.MaxPropagationDepth"/> into <paramref name="slot"/>, and stopped.</summary>
		void DepthExceeded(int slot);
	}

	/// <summary>A visitor that is told nothing.</summary>
	public struct NoAttributeVisitor : IAttributeVisitor
	{
		/// <inheritdoc />
		public void Visited(int slot)
		{
		}

		/// <inheritdoc />
		public void DepthExceeded(int slot)
		{
		}
	}

	/// <summary>
	/// The attribute graph's arithmetic over an <see cref="AttributeLayout"/>: a slot's formula modifier and final value, and the
	/// propagation of a change to every attribute that reads it. Pure and allocation-free.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The same walk as the attribute objects.</b> <see cref="Propagate{TVisitor}"/> is <c>CharacterAttribute.UpdateValues</c>
	/// without the recursion: recompute the attribute from its children; if its final value moved (or the change is forced),
	/// walk each parent in ascending template id, depth first, each parent walking its own parents only if its value moved;
	/// tell the visitor about the attribute once every parent it walked to is done. A parent reached twice (a diamond) is
	/// recomputed twice, from whatever its children hold at that moment, and announced twice, exactly as the objects do; the
	/// depth guard stops at the same depth. So every value, every intermediate value and every announcement is the same.
	/// </para>
	/// <para>
	/// <b>The same arithmetic.</b> A formula modifier is the integer sum of its terms (a flat term is the child's final value; a
	/// percentage term is <c>(int)(final * percentage)</c>, a single precision product truncated per term), the final value is
	/// <c>value + formula + external</c>, clamped when the attribute clamps. Integer sums wrap the same in any order.
	/// </para>
	/// </remarks>
	public static class AttributeGraphRules
	{
		/// <summary>The deepest a walk goes before it stops (the attribute objects' guard).</summary>
		public const int MaxPropagationDepth = 256;

		/// <summary><paramref name="number"/> held to [<paramref name="minimum"/>, <paramref name="maximum"/>], the minimum checked first.</summary>
		public static int Clamp(int number, int minimum, int maximum)
		{
			if (number < minimum) return minimum;
			if (number > maximum) return maximum;
			return number;
		}

		/// <summary>One formula term: the child's final value, flat or times a percentage truncated toward zero.</summary>
		public static int Term(int childFinal, AttributeFormulaKind kind, float percentage)
		{
			return kind == AttributeFormulaKind.Flat ? childFinal : (int)(childFinal * percentage);
		}

		/// <summary>A final value from its parts: <c>value + formula + external</c>, clamped when <paramref name="clamp"/>.</summary>
		public static int Final(int value, int formula, int external, bool clamp, int min, int max)
		{
			int total = value + formula + external;
			if (clamp)
			{
				return Clamp(total, min, max);
			}
			return total;
		}

		/// <summary>Recomputes <paramref name="slot"/>'s formula modifier from its children and then its final value.</summary>
		public static void ApplyChildren(AttributeLayout layout, AttributeValues values, int slot)
		{
			int[] final = values.Final;
			int formula = 0;
			for (int t = layout.TermStart[slot], end = layout.TermStart[slot + 1]; t < end; t++)
			{
				int childFinal = final[layout.TermChild[t]];
				formula += layout.TermKind[t] == (byte)AttributeFormulaKind.Flat
					? childFinal
					: (int)(childFinal * layout.TermPercentage[t]);
			}
			values.Formula[slot] = formula;
			final[slot] = Final(values.Value[slot], formula, values.External[slot], layout.ClampFinal[slot] != 0, layout.Min[slot], layout.Max[slot]);
		}

		/// <summary>
		/// Recomputes <paramref name="root"/> and walks the change to every attribute that reads it (see the type's remarks),
		/// telling <paramref name="visitor"/> of each attribute as the walk finishes with it.
		/// </summary>
		/// <param name="layout">The graph's shape.</param>
		/// <param name="values">The graph's numbers; base values and external modifiers are inputs, the rest is derived.</param>
		/// <param name="root">The slot that changed.</param>
		/// <param name="force">Walk to the root's parents even when its final value did not move.</param>
		/// <param name="visitor">Told of each step.</param>
		public static void Propagate<TVisitor>(AttributeLayout layout, AttributeValues values, int root, bool force, ref TVisitor visitor)
			where TVisitor : struct, IAttributeVisitor
		{
			int[] stackSlot = values.StackSlot;
			int[] stackCursor = values.StackCursor;
			int[] parentStart = layout.ParentStart;
			int[] parents = layout.Parents;
			int[] final = values.Final;

			// The root, at depth 0.
			int old = final[root];
			ApplyChildren(layout, values, root);
			stackSlot[0] = root;
			stackCursor[0] = force || final[root] != old ? parentStart[root] : parentStart[root + 1];
			int top = 1;

			while (top > 0)
			{
				int frame = top - 1;
				int slot = stackSlot[frame];
				int cursor = stackCursor[frame];
				if (cursor < parentStart[slot + 1])
				{
					stackCursor[frame] = cursor + 1;
					int parent = parents[cursor];
					// The parent's depth is its frame's index.
					if (top > MaxPropagationDepth)
					{
						visitor.DepthExceeded(parent);
						continue;
					}
					int before = final[parent];
					ApplyChildren(layout, values, parent);
					stackSlot[top] = parent;
					stackCursor[top] = final[parent] != before ? parentStart[parent] : parentStart[parent + 1];
					top++;
					continue;
				}
				visitor.Visited(slot);
				top--;
			}
		}
	}
}
