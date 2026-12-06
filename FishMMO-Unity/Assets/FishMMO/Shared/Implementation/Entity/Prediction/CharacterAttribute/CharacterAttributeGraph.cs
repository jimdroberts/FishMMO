using System;
using System.Collections.Generic;
using FishMMO.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character's attribute graph flattened into Core data (<see cref="AttributeLayout"/>, <see cref="AttributeValues"/>):
	/// while it is live, every attribute of its controller keeps its numbers in the graph's slot (the objects are views), and
	/// every change propagates through <see cref="AttributeGraphRules.Propagate{TVisitor}"/> instead of the objects' own
	/// recursive walk.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Exactly the objects' walk.</b> The layout is built from the objects' own wiring: each attribute's parents (the
	/// sorted dictionary, so the walk order is the same), and each formula term as <c>ApplyChildren</c> finds it (every entry
	/// of the template's formulas whose child the attribute holds by that name). The kernel walks it as
	/// <c>CharacterAttribute.UpdateValues</c> does, and announces each attribute where the objects did
	/// (<see cref="CharacterAttribute.AnnounceGraphVisit"/>: a resource holds its value to its new maximum there), so values,
	/// intermediate values, announcements and their order are the same. Every peer runs it: server, owner and replays.
	/// </para>
	/// <para>
	/// <b>Only what it can represent.</b> The two formula kinds the game has (<see cref="FlatBonusFormulaTemplate"/>,
	/// <see cref="PercentageBonusFormulaTemplate"/>, exact types); an attribute of another controller, a missing formula, an
	/// unknown kind or a cycle leaves the controller on the objects' own walk (<see cref="TryBuild"/> says why).
	/// </para>
	/// <para>
	/// <b>Wiring changes.</b> Adding or removing a parent or a child ends the graph (<see cref="Invalidate"/>): the numbers go
	/// back into the objects' fields and the objects walk themselves until the controller builds again. Template edits made
	/// at run time (a formula's percentage, a clamp) are read when the graph is built.
	/// </para>
	/// <para>Main thread only, like the objects.</para>
	/// </remarks>
	public sealed class CharacterAttributeGraph
	{
		/// <summary>The controller whose attributes the graph holds.</summary>
		public readonly CharacterAttributeController Controller;

		/// <summary>The graph's shape.</summary>
		public readonly AttributeLayout Layout;

		/// <summary>The graph's numbers: the attributes' storage while the graph is live.</summary>
		public readonly AttributeValues Values;

		/// <summary>The attribute at each slot.</summary>
		private readonly CharacterAttribute[] bySlot;

		/// <summary>True from <see cref="Bind"/> until <see cref="Invalidate"/>.</summary>
		public bool IsLive { get; private set; }

		private CharacterAttributeGraph(CharacterAttributeController controller, AttributeLayout layout, CharacterAttribute[] bySlot)
		{
			Controller = controller;
			Layout = layout;
			Values = new AttributeValues(layout);
			this.bySlot = bySlot;
		}

		/// <summary>The attribute at <paramref name="slot"/>.</summary>
		public CharacterAttribute AttributeAt(int slot) => bySlot[slot];

		/// <summary>
		/// The graph of <paramref name="controller"/>'s attributes and resources as they are wired now, or null (with
		/// <paramref name="reason"/>) when it cannot be represented exactly. Allocates; for (re)wiring, never per tick.
		/// </summary>
		public static CharacterAttributeGraph TryBuild(CharacterAttributeController controller,
			Dictionary<int, CharacterAttribute> attributes, Dictionary<int, CharacterResourceAttribute> resources, out string reason)
		{
			reason = null;
			try
			{
				var builder = new AttributeLayoutBuilder();
				var nodes = new List<CharacterAttribute>(attributes.Count + resources.Count);
				var index = new Dictionary<CharacterAttribute, int>(attributes.Count + resources.Count);
				foreach (CharacterAttribute attribute in attributes.Values)
				{
					if (!TryAddNode(controller, builder, nodes, index, attribute, out reason))
					{
						return null;
					}
				}
				foreach (CharacterResourceAttribute resource in resources.Values)
				{
					if (!TryAddNode(controller, builder, nodes, index, resource, out reason))
					{
						return null;
					}
				}

				for (int n = 0; n < nodes.Count; n++)
				{
					CharacterAttribute attribute = nodes[n];
					foreach (KeyValuePair<int, CharacterAttribute> parent in attribute.Parents)
					{
						if (parent.Value is null || !index.TryGetValue(parent.Value, out int parentNode))
						{
							reason = $"attribute {attribute.Template.ID} has a parent outside its controller";
							return null;
						}
						if (parent.Key != parent.Value.Template.ID)
						{
							reason = $"attribute {attribute.Template.ID} keys a parent under another id";
							return null;
						}
						builder.AddParent(n, parentNode);
					}

					// Exactly as ApplyChildren finds its terms: each formula entry whose child the attribute holds by that name.
					CharacterAttributeTemplate.CharacterAttributeFormulaDictionary formulas = attribute.Template.Formulas;
					if (formulas == null)
					{
						continue;
					}
					foreach (KeyValuePair<CharacterAttributeTemplate, CharacterAttributeFormulaTemplate> pair in formulas)
					{
						if (pair.Key is null)
						{
							reason = $"attribute {attribute.Template.ID} has a formula with no child template";
							return null;
						}
						if (!attribute.Children.TryGetValue(pair.Key.Name, out CharacterAttribute child))
						{
							continue;
						}
						if (child is null || !index.TryGetValue(child, out int childNode))
						{
							reason = $"attribute {attribute.Template.ID} has a child outside its controller";
							return null;
						}
						CharacterAttributeFormulaTemplate formula = pair.Value;
						if (formula is null)
						{
							reason = $"attribute {attribute.Template.ID} has no formula for {pair.Key.Name}";
							return null;
						}
						Type type = formula.GetType();
						if (type == typeof(FlatBonusFormulaTemplate))
						{
							builder.AddTerm(n, childNode, AttributeFormulaKind.Flat, 0f);
						}
						else if (type == typeof(PercentageBonusFormulaTemplate))
						{
							builder.AddTerm(n, childNode, AttributeFormulaKind.Percentage, ((PercentageBonusFormulaTemplate)formula).Percentage);
						}
						else
						{
							reason = $"attribute {attribute.Template.ID} uses a formula the flat graph cannot represent ({type.Name})";
							return null;
						}
					}
				}

				AttributeLayout layout = builder.Build(out reason);
				if (layout == null)
				{
					return null;
				}
				var bySlot = new CharacterAttribute[layout.Count];
				for (int n = 0; n < nodes.Count; n++)
				{
					bySlot[builder.SlotOf(n)] = nodes[n];
				}
				return new CharacterAttributeGraph(controller, layout, bySlot);
			}
			catch (Exception ex)
			{
				// Whatever the wiring threw here, the objects' own walk throws at the same place when it runs: leave it to them.
				reason = ex.GetType().Name + ": " + ex.Message;
				return null;
			}
		}

		private static bool TryAddNode(CharacterAttributeController controller, AttributeLayoutBuilder builder, List<CharacterAttribute> nodes,
			Dictionary<CharacterAttribute, int> index, CharacterAttribute attribute, out string reason)
		{
			reason = null;
			if (attribute is null || attribute.Template is null)
			{
				reason = "an attribute without a template";
				return false;
			}
			if (!ReferenceEquals(attribute.OwnerController, controller))
			{
				reason = $"attribute {attribute.Template.ID} belongs to another controller";
				return false;
			}
			if (index.ContainsKey(attribute))
			{
				reason = $"attribute {attribute.Template.ID} is held twice";
				return false;
			}
			CharacterAttributeTemplate template = attribute.Template;
			index.Add(attribute, builder.AddNode(template.ID, template.ClampFinalValue, template.MinValue, template.MaxValue));
			nodes.Add(attribute);
			return true;
		}

		/// <summary>Moves every attribute's numbers into the graph: from now on they are views of it.</summary>
		public void Bind()
		{
			if (IsLive)
			{
				return;
			}
			for (int slot = 0; slot < bySlot.Length; slot++)
			{
				// One left on another graph (already invalidated) gives its numbers back first.
				bySlot[slot].Graph?.Invalidate();
				bySlot[slot].BindGraph(this, Values, slot);
			}
			IsLive = true;
		}

		/// <summary>Ends the graph: every attribute takes its numbers back into its own fields and walks itself again.</summary>
		public void Invalidate()
		{
			if (!IsLive)
			{
				return;
			}
			IsLive = false;
			for (int slot = 0; slot < bySlot.Length; slot++)
			{
				if (ReferenceEquals(bySlot[slot].Graph, this))
				{
					bySlot[slot].UnbindGraph();
				}
			}
			Controller.OnAttributeGraphEnded(this);
		}

		/// <summary>
		/// A change to the attribute at <paramref name="slot"/>: <c>CharacterAttribute.UpdateValues</c> as the flat walk,
		/// bracketed by the controller's propagation like the objects' outermost call.
		/// </summary>
		internal void Propagate(int slot, bool force)
		{
			CharacterAttributeController controller = Controller;
			bool isRoot = !controller.IsPropagating;
			if (isRoot)
			{
				controller.BeginPropagation();
			}
			var visitor = new Announcer(bySlot);
			AttributeGraphRules.Propagate(Layout, Values, slot, force, ref visitor);
			if (isRoot)
			{
				controller.EndPropagation();
			}
		}

		/// <summary>Announces each attribute where the objects' walk did.</summary>
		private readonly struct Announcer : IAttributeVisitor
		{
			private readonly CharacterAttribute[] bySlot;

			public Announcer(CharacterAttribute[] bySlot)
			{
				this.bySlot = bySlot;
			}

			public void Visited(int slot)
			{
				bySlot[slot].AnnounceGraphVisit();
			}

			public void DepthExceeded(int slot)
			{
				bySlot[slot].ReportPropagationDepthExceeded();
			}
		}
	}
}
