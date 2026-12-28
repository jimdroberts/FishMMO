#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Holds on to the assets the page works with. Opening a scene unloads every asset that nothing saved or shown refers to,
	/// with whatever was changed in it and not written yet; what only a field of a page refers to counts as nothing.
	/// </summary>
	internal sealed class DungeonKeep : ScriptableSingleton<DungeonKeep>
	{
		[Serializable]
		private sealed class Hand
		{
			/// <summary>Written out with this object, which is what makes the editor count them as used.</summary>
			public List<UnityEngine.Object> Holds = new List<UnityEngine.Object>();
			/// <summary>Whose they are. Gone after scripts were compiled, and then so is what it held.</summary>
			[NonSerialized] public WeakReference Owner;
		}

		[SerializeField] private List<Hand> hands = new List<Hand>();

		/// <summary>Holds these for an owner, in place of what was held for it before. It is let go of when the owner is gone.</summary>
		public static void Hold(object owner, params UnityEngine.Object[] assets)
		{
			List<Hand> hands = instance.hands;
			hands.RemoveAll(hand => hand.Owner == null || !hand.Owner.IsAlive || ReferenceEquals(hand.Owner.Target, owner));
			var held = new Hand { Owner = new WeakReference(owner) };
			foreach (UnityEngine.Object asset in assets)
			{
				if (asset != null)
				{
					held.Holds.Add(asset);
				}
			}
			hands.Add(held);
		}

		/// <summary>Whether anything held for an owner is gone all the same: its file was deleted or read in anew.</summary>
		public static bool Lost(object owner)
		{
			Hand held = instance.hands.Find(hand => hand.Owner != null && ReferenceEquals(hand.Owner.Target, owner));
			return held != null && held.Holds.Exists(asset => asset == null);
		}
	}
}
#endif
