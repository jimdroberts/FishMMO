#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace FishMMO.TestHarness
{
	/// <summary>
	/// A static switch of the server and the two values the same fight is run with: first one, then the other. What it
	/// turns on must not change the fight, so the two transcripts must be the same.
	/// </summary>
	/// <remarks>
	/// <code>FightSwitch.Of("RewoundBodies.Enabled", () => RewoundBodies.Enabled, on => RewoundBodies.Enabled = on, true, false)</code>
	/// or, for a switch the test's assembly cannot name, <see cref="Hidden"/>.
	/// </remarks>
	public sealed class FightSwitch
	{
		public readonly string Name;
		private readonly Func<object> get;
		private readonly Action<object> set;
		private readonly object first, second;

		private FightSwitch(string name, Func<object> get, Action<object> set, object first, object second)
		{
			Name = name;
			this.get = get;
			this.set = set;
			this.first = first;
			this.second = second;
		}

		/// <summary>A switch read and written by two delegates.</summary>
		public static FightSwitch Of<T>(string name, Func<T> get, Action<T> set, T first, T second) =>
			new FightSwitch(name, () => get(), value => set((T)value), first, second);

		/// <summary>
		/// A static field or property by name, of any loaded assembly and of any visibility: for a switch that is internal, or
		/// in a module the test does not reference.
		/// </summary>
		/// <param name="type">The type's full name, as "FishMMO.Shared.RewoundBodies".</param>
		/// <param name="member">The field's or property's name.</param>
		public static FightSwitch Hidden(string type, string member, object first, object second)
		{
			const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
			Type owner = null;
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				owner ??= assembly.GetType(type, false);
			}
			if (owner == null)
			{
				throw new ArgumentException($"No loaded assembly has a type {type}.");
			}
			FieldInfo field = owner.GetField(member, Any);
			if (field != null)
			{
				return new FightSwitch($"{owner.Name}.{member}", () => field.GetValue(null), value => field.SetValue(null, value), first, second);
			}
			PropertyInfo property = owner.GetProperty(member, Any);
			if (property == null || property.GetGetMethod(true) == null || property.GetSetMethod(true) == null)
			{
				throw new ArgumentException($"{type} has no static field, and no static property that can be set, called {member}.");
			}
			return new FightSwitch($"{owner.Name}.{member}", () => property.GetValue(null), value => property.SetValue(null, value), first, second);
		}

		/// <summary>"Name first | second", as the fights are named in a failure.</summary>
		public override string ToString() => $"{Name} {first ?? "null"} | {second ?? "null"}";

		/// <summary>The values a set of switches had, and the way back to them.</summary>
		internal sealed class Held
		{
			private readonly List<(FightSwitch Switch, object Before)> before = new List<(FightSwitch, object)>();

			/// <summary>Keeps what every switch is now, the first time it is called.</summary>
			public void Keep(IReadOnlyList<FightSwitch> switches)
			{
				for (int i = before.Count; i < switches.Count; i++)
				{
					before.Add((switches[i], switches[i].get()));
				}
			}

			public void Set(bool second)
			{
				foreach ((FightSwitch one, object _) in before)
				{
					one.set(second ? one.second : one.first);
				}
			}

			/// <summary>Puts every switch back, the last one first; one that throws does not keep the others from it.</summary>
			public void Restore()
			{
				for (int i = before.Count - 1; i >= 0; i--)
				{
					try
					{
						before[i].Switch.set(before[i].Before);
					}
					catch (Exception exception)
					{
						Debug.LogException(exception);
					}
				}
				before.Clear();
			}
		}
	}
}
#endif
