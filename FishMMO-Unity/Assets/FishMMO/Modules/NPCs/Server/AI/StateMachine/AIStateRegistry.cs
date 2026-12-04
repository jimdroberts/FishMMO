using System.Collections.Generic;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The state settings registry: every <see cref="BaseAIState"/> asset a brain has entered, by a small index a row can
	/// hold (<see cref="BrainState.Settings"/>), with its <see cref="AIStateKind"/> and variant resolved once.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The assets stay what they were, the tuning, unchanged on disk; a row holds an index to its state's asset rather than
	/// a reference. The index is given the first time a brain enters the asset and kept for the process: assets are few
	/// (hundreds), and an index that never changes cannot dangle. Main thread only, as all AI is.
	/// </para>
	/// <para>
	/// Lookups are a dictionary read on a transition, never on the tick paths, which read the row.
	/// </para>
	/// </remarks>
	public static class AIStateRegistry
	{
		private struct Entry
		{
			public BaseAIState Asset;
			public AIStateKind Kind;
			public byte Variant;
		}

		private static readonly Dictionary<BaseAIState, int> indexByAsset = new Dictionary<BaseAIState, int>();
		private static readonly List<Entry> entries = new List<Entry>();

		/// <summary>Assets registered so far.</summary>
		public static int Count => entries.Count;

		/// <summary>
		/// The index of <paramref name="asset"/>, registering it (and resolving its kind) the first time; -1 for null.
		/// </summary>
		/// <param name="asset">A state asset.</param>
		/// <param name="kind">Its kind.</param>
		/// <param name="variant">Its attacking variant (0 for other kinds).</param>
		/// <returns>Its index.</returns>
		public static int Resolve(BaseAIState asset, out AIStateKind kind, out byte variant)
		{
			if (ReferenceEquals(asset, null))
			{
				kind = AIStateKind.None;
				variant = 0;
				return -1;
			}
			if (!indexByAsset.TryGetValue(asset, out int index))
			{
				index = entries.Count;
				entries.Add(new Entry { Asset = asset, Kind = ResolveKind(asset), Variant = asset.StateVariant });
				indexByAsset[asset] = index;
			}
			Entry entry = entries[index];
			kind = entry.Kind;
			variant = entry.Variant;
			return index;
		}

		/// <summary>The asset registered at <paramref name="index"/>, or null.</summary>
		/// <param name="index">An index <see cref="Resolve"/> gave.</param>
		/// <returns>The asset.</returns>
		public static BaseAIState AssetAt(int index)
		{
			return (uint)index < (uint)entries.Count ? entries[index].Asset : null;
		}

		/// <summary>
		/// The kind <paramref name="asset"/> runs as. A ported kind only for the exact type: a subclass may override Enter,
		/// Exit or the update, and those overrides must still run, so it is <see cref="AIStateKind.Custom"/> (the adapter)
		/// unless it says otherwise through <see cref="BaseAIState.StateKind"/>.
		/// </summary>
		/// <param name="asset">A state asset.</param>
		/// <returns>Its kind.</returns>
		public static AIStateKind ResolveKind(BaseAIState asset)
		{
			if (ReferenceEquals(asset, null))
			{
				return AIStateKind.None;
			}
			System.Type type = asset.GetType();
			if (type == typeof(IdleState)) return AIStateKind.Idle;
			if (type == typeof(WanderState)) return AIStateKind.Wander;
			if (type == typeof(PatrolState)) return AIStateKind.Patrol;
			if (type == typeof(ReturnHomeState)) return AIStateKind.ReturnHome;
			if (type == typeof(RetreatState)) return AIStateKind.Retreat;
			if (type == typeof(OrbitState)) return AIStateKind.Orbit;
			if (type == typeof(GetBehindState)) return AIStateKind.GetBehind;
			if (type == typeof(SeekShelterState)) return AIStateKind.SeekShelter;
			if (IsBuiltInAttackingType(type)) return AIStateKind.Attacking;
			AIStateKind declared = asset.StateKind;
			/* An attacking subclass declaring a built-in variant would skip its overrides the same way: it is Custom. One
			 * declaring a module's own variant (the Pets and Wildlife attacking states) is the attacking kind, run by the hooks
			 * its module registers (AIStateDispatch.Register), or the adapter until it does. */
			if (declared == AIStateKind.Attacking)
			{
				return AttackingStateLogic.IsBuiltInVariant(asset.StateVariant) ? AIStateKind.Custom : AIStateKind.Attacking;
			}
			// A built-in kind claimed by a type that is not that state's exact type would skip the subclass's overrides.
			return AIStateDispatch.IsBuiltIn(declared) ? AIStateKind.Custom : declared;
		}

		/// <summary>The exact types of the attacking family whose logic is built in (<see cref="AttackingStateLogic"/>).</summary>
		private static bool IsBuiltInAttackingType(System.Type type)
		{
			return type == typeof(BaseAttackingState) ||
				type == typeof(MeleeAttackingState) ||
				type == typeof(RangedAttackingState) ||
				type == typeof(CasterAttackingState) ||
				type == typeof(RogueAttackingState) ||
				type == typeof(DefenderAttackingState) ||
				type == typeof(TownGuardAttackingState) ||
				type == typeof(HealerAttackingState) ||
				type == typeof(TownsfolkFleeState);
		}
	}
}
