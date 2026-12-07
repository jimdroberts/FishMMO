using System.Runtime.CompilerServices;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>Told when a resource it watches runs out, and when it no longer is (<see cref="CharacterResourceAttribute.Watch"/>).</summary>
	internal interface IResourceDepletionWatcher
	{
		/// <summary>Whether the watched resource is out (at zero) now.</summary>
		void NoteResourceDepleted(bool depleted);
	}

	/// <summary>
	/// Represents a character resource attribute (e.g., health, mana, stamina) that can be consumed or regenerated.
	/// Extends CharacterAttribute to add current value tracking and resource-specific logic.
	/// </summary>
	public class CharacterResourceAttribute : CharacterAttribute
	{
		private float ownCurrentValue;

		/// <summary>
		/// The current value of the resource (e.g., current health or mana).
		/// </summary>
		/// <remarks>Its own field, or its slot in the flat graph's current values while it has one (see <see cref="CharacterAttribute.Graph"/>).</remarks>
		private float currentValue
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get { FishMMO.Core.AttributeValues v = graphValues; return v is null ? ownCurrentValue : v.Current[GraphSlot]; }
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			set { FishMMO.Core.AttributeValues v = graphValues; if (v is null) ownCurrentValue = value; else v.Current[GraphSlot] = value; }
		}

		/// <inheritdoc/>
		private protected override void BindExtraGraphValues(FishMMO.Core.AttributeValues values, int slot)
		{
			values.Current[slot] = ownCurrentValue;
		}

		/// <inheritdoc/>
		private protected override void UnbindExtraGraphValues(FishMMO.Core.AttributeValues values, int slot)
		{
			ownCurrentValue = values.Current[slot];
		}

		/// <summary>
		/// Gets the current value of the resource.
		/// </summary>
		public float CurrentValue { get { return currentValue; } }

		/// <summary>
		/// The vital pools of <see cref="VitalsOwner"/> this resource fills (its health, mana or stamina bits; 0 for none):
		/// each is told of every change to <see cref="CurrentValue"/> as it happens, so the character's vitals hold the
		/// value without being refreshed every tick. Set by the owner when it resolves its resources.
		/// </summary>
		internal byte VitalPools;

		/// <summary>The attribute controller whose vitals this resource fills; null while <see cref="VitalPools"/> is 0.</summary>
		internal CharacterAttributeController VitalsOwner;

		/// <summary>Told whenever the resource runs out or is no longer out (<see cref="Watch"/>).</summary>
		private IResourceDepletionWatcher depletionWatcher;

		/// <summary>
		/// Has <paramref name="watcher"/> told now, and at every change, whether the resource is out, so it need not read the
		/// value every tick. One watcher at a time: false when another is already told.
		/// </summary>
		internal bool Watch(IResourceDepletionWatcher watcher)
		{
			if (depletionWatcher != null && !ReferenceEquals(depletionWatcher, watcher))
			{
				return false;
			}
			depletionWatcher = watcher;
			watcher.NoteResourceDepleted(currentValue <= 0.0f);
			return true;
		}

		/// <summary>Stops telling <paramref name="watcher"/>.</summary>
		internal void Unwatch(IResourceDepletionWatcher watcher)
		{
			if (ReferenceEquals(depletionWatcher, watcher))
			{
				depletionWatcher = null;
			}
		}

		/// <summary>Tells the owner's vital pools, and the watcher, the value just written. Every write to <see cref="currentValue"/> ends here.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void MirrorVitalValue()
		{
			if (depletionWatcher != null)
			{
				depletionWatcher.NoteResourceDepleted(currentValue <= 0.0f);
			}
			if (VitalPools != 0)
			{
				VitalsOwner.MirrorVitalValue(VitalPools, currentValue);
			}
		}

		/// <summary>
		/// Returns a string representation of the resource attribute (e.g., "Health: 50/100").
		/// </summary>
		public override string ToString()
		{
			return Template.Name + ": " + (int)currentValue + "/" + FinalValue;
		}

		/// <summary>
		/// Constructs a new CharacterResourceAttribute with the given template ID, initial value, current value, and modifier.
		/// </summary>
		/// <param name="templateID">The template ID for this resource attribute.</param>
		/// <param name="initialValue">The initial base value.</param>
		/// <param name="currentValue">The starting current value.</param>
		/// <param name="modifier">The initial modifier value.</param>
		public CharacterResourceAttribute(ICharacterAttributeController characterAttributeController, int templateID, int initialValue, float currentValue, int modifier) : base(characterAttributeController, templateID, initialValue, modifier)
		{
			this.currentValue = ClampCurrentValue(currentValue);
		}

		/// <summary>
		/// Adds the specified value to the current resource value, clamping to the maximum (FinalValue).
		/// Triggers attribute update if the value changes.
		/// </summary>
		/// <param name="value">Amount to add to the current value.</param>
		public void AddToCurrentValue(float value)
		{
			float tmp = currentValue;
			currentValue = ClampCurrentValue(currentValue + value);
			if (currentValue == tmp)
			{
				return;
			}
			MirrorVitalValue();
			MarkPersistenceDirty();
			Internal_OnAttributeChanged(this);
		}

		/// <summary>
		/// Sets the current resource value directly. Optionally triggers attribute update.
		/// </summary>
		/// <param name="value">The new current value.</param>
		/// <param name="clampFinalValue">If true, clamps the value to FinalValue. If false, only clamps to zero.</param>
		/// <param name="updateInternal">If true, triggers attribute update event.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void SetCurrentValue(float value, bool updateInternal = true)
		{
			float clamped = ClampCurrentValue(value);
			if (currentValue == clamped)
			{
				return;
			}

			currentValue = clamped;
			MirrorVitalValue();

			/* Before the updateInternal branch, not inside it. That flag suppresses the change
			 * NOTIFICATION, which callers turn off to avoid re-entrancy — it does not mean the
			 * value did not change, and persistence has to follow the value. */
			MarkPersistenceDirty();

			if (updateInternal)
			{
				Internal_OnAttributeChanged(this);
			}
			//UnityEngine.Log.Debug($"Set {Template.Name} to {value} - [{currentValue}/{FinalValue}]");
		}

		/// <summary>
		/// Consumes the specified amount from the current resource value, clamping to zero.
		/// Triggers attribute update event.
		/// </summary>
		/// <param name="amount">Amount to consume.</param>
		public void Consume(float amount)
		{
			float clamped = ClampCurrentValue(currentValue - amount);
			if (currentValue == clamped)
			{
				return;
			}

			currentValue = clamped;
			MirrorVitalValue();
			MarkPersistenceDirty();
			//UnityEngine.Log.Debug($"Consumed {amount} {Template.Name} - [{currentValue}/{FinalValue}]");
			Internal_OnAttributeChanged(this);
		}

		/// <summary>
		/// Takes a value the regeneration rules already worked out (FishMMO.Core.VitalsRules, from this resource's value,
		/// ceiling and the loaded flag): stored, marked for saving and announced, as <see cref="Gain"/> would have.
		/// </summary>
		/// <param name="value">The pool's new value, already held to the pool's limits.</param>
		internal void ApplyRegenerated(float value)
		{
			if (currentValue == value)
			{
				return;
			}
			currentValue = value;
			MirrorVitalValue();
			MarkPersistenceDirty();
			Internal_OnAttributeChanged(this);
		}

		/// <summary>
		/// Gains the specified amount to the current resource value, clamping to the maximum (FinalValue).
		/// Triggers attribute update event.
		/// </summary>
		/// <param name="amount">Amount to gain.</param>
		public void Gain(float amount)
		{
			float clamped = ClampCurrentValue(currentValue + amount);
			if (currentValue == clamped)
			{
				return;
			}

			currentValue = clamped;
			MirrorVitalValue();
			MarkPersistenceDirty();
			Internal_OnAttributeChanged(this);
		}

		/// <summary>
		/// Clamps a resource value to the valid range of [0, FinalValue].
		/// </summary>
		/// <param name="value">The resource value to clamp.</param>
		/// <param name="clampFinalValue">If true, clamps the value to FinalValue. If false, only clamps to zero.</param>
		/// <returns>The clamped resource value.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		/// <summary>Clamps a resource value to [0, FinalValue] once the character is fully loaded. Before load the upper bound is left open so temporary final-value overrides (buffs, loading) are not lost.</summary>
		private float ClampCurrentValue(float value)
		{
			if (value <= 0.001f)
			{
				return 0.0f;
			}

			// If the character isn't fully loaded yet, we want to allow setting current value above final value so that 
			// it can be properly clamped once the character is loaded and controllers are active. This is necessary to 
			// prevent issues with loading characters that have current resource values above their final values due to 
			// buffs or other effects, which would otherwise get clamped down to final value during loading and then fail 
			// to properly update when the character is fully loaded and the correct final value is set.
			bool clampFinalValue = this.characterAttributeController.Character.Flags.IsFlagged(CharacterFlags.IsLoaded);

			if (clampFinalValue && value >= FinalValue)
			{
				return FinalValue;
			}

			return value;
		}

		/// <summary>
		/// Called when the attribute is updated. Invokes base logic and event notification.
		/// </summary>
		/// <param name="attribute">The attribute that was changed.</param>
		protected override void Internal_OnAttributeChanged(CharacterAttribute attribute)
		{
			/* The clamp is a write to a PERSISTED field, so it marks. This is the path a falling
			 * maximum takes: a buff expiring or gear coming off lowers FinalValue, and the current
			 * value follows it down. Nothing else would notice — the change originates in the
			 * external modifier, which is not persisted and no longer marks anything by itself. */
			float before = currentValue;
			currentValue = ClampCurrentValue(currentValue);
			if (currentValue != before)
			{
				MirrorVitalValue();
				MarkPersistenceDirty();
			}
			base.Internal_OnAttributeChanged(attribute);
		}
	}
}