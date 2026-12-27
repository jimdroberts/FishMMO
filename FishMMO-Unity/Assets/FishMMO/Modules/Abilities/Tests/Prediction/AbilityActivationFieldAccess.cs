using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Reads and writes the ability controller's activation state by the names its fields had before they became views onto
	/// its <c>AbilityActivation</c> (<c>currentAbilityID</c> is now a reference to <c>activation.AbilityId</c>), for the tests
	/// that set them by name through reflection.
	/// </summary>
	internal static class AbilityActivationFieldAccess
	{
		private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

		/// <summary>Each view's name, and the member of the activation state it refers to.</summary>
		private static readonly Dictionary<string, string> Members = new Dictionary<string, string>
		{
			{ "currentAbilityID", "AbilityId" },
			{ "remainingTicks", "RemainingTicks" },
			{ "chargedHoldTicks", "ChargedHoldTicks" },
			{ "currentSeed", "Seed" },
			{ "replicatedFlags", "Flags" },
			{ "consumableSlot", "ConsumableSlot" },
			{ "pressTaken", "PressTaken" },
			{ "blankTicksInCast", "BlankTicksInCast" },
			{ "stickyBlankTicks", "StickyBlankTicks" },
			{ "serverSpawnedNothingTick", "SpawnedNothingTick" },
			{ "serverTickWasBlank", "ServerTickWasBlank" },
			{ "wasDenied", "WasDenied" },
			{ "stickyDenied", "StickyDenied" },
			{ "stickyNoSpawn", "StickyNoSpawn" },
		};

		/// <summary>Sets <paramref name="name"/> on <paramref name="target"/> when it is one of the activation views.</summary>
		public static bool TrySet(object target, string name, object value)
		{
			if (!(target is AbilityController) || !Members.TryGetValue(name, out string member))
			{
				return false;
			}
			FieldInfo state = typeof(AbilityController).GetField("activation", Instance);
			object boxed = state.GetValue(target);
			boxed.GetType().GetField(member, Instance).SetValue(boxed, value);
			state.SetValue(target, boxed);
			return true;
		}

		/// <summary>Puts <paramref name="controller"/>'s activation back to idle: nothing cast and nothing to report.</summary>
		public static void ResetToIdle(AbilityController controller)
		{
			FieldInfo state = typeof(AbilityController).GetField("activation", Instance);
			object idle = state.FieldType.GetProperty("Idle", BindingFlags.Static | BindingFlags.Public).GetValue(null);
			state.SetValue(controller, idle);
		}

		/// <summary>Reads <paramref name="name"/> from <paramref name="target"/> when it is one of the activation views.</summary>
		public static bool TryGet(object target, string name, out object value)
		{
			value = null;
			if (!(target is AbilityController) || !Members.TryGetValue(name, out string member))
			{
				return false;
			}
			object boxed = typeof(AbilityController).GetField("activation", Instance).GetValue(target);
			value = boxed.GetType().GetField(member, Instance).GetValue(boxed);
			return true;
		}
	}
}
