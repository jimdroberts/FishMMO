using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishNet.Broadcast;
using GameKit.Dependencies.Utilities;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// No two broadcast types may share a FishNet broadcast key.
	/// </summary>
	/// <remarks>
	/// FishNet keys a broadcast by a 16-bit fold of its type's full name (<c>typeof(T).FullName.GetStableHashU16()</c>), and a
	/// peer keeps one handler per key: the first type registered under a key owns it, and a broadcast of the other type is
	/// read as the first. With several hundred broadcasts a clash is likely by chance, and nothing warns at run time. This
	/// scans every broadcast in the loaded game assemblies, modules included, whether or not this assembly references them.
	/// </remarks>
	public class BroadcastKeyCollisionTests
	{
		/// <summary>The same key FishNet writes on the wire (FishNet's BroadcastExtensions.GetKey).</summary>
		private static ushort KeyOf(Type type) => type.FullName.GetStableHashU16();

		private static List<Type> GameBroadcastTypes()
		{
			var types = new List<Type>();
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				string name = assembly.GetName().Name;
				// Test assemblies may declare throwaway broadcasts that never meet a live peer.
				if (assembly.IsDynamic || name.EndsWith(".Tests", StringComparison.Ordinal) || name.EndsWith("UnitTests", StringComparison.Ordinal))
				{
					continue;
				}
				Type[] declared;
				try
				{
					declared = assembly.GetTypes();
				}
				catch (ReflectionTypeLoadException ex)
				{
					declared = ex.Types.Where(t => t != null).ToArray();
				}
				foreach (Type type in declared)
				{
					if (type.IsValueType && !type.IsGenericTypeDefinition && typeof(IBroadcast).IsAssignableFrom(type))
					{
						types.Add(type);
					}
				}
			}
			return types;
		}

		[Test]
		public void EveryBroadcastHasItsOwnKey()
		{
			List<Type> types = GameBroadcastTypes();
			Assert.That(types.Count, Is.GreaterThan(100), "The scan found too few broadcasts; the game assemblies are not loaded.");

			string[] clashes = types
				.GroupBy(KeyOf)
				.Where(group => group.Count() > 1)
				.Select(group => $"key {group.Key}: {string.Join(", ", group.Select(t => $"{t.FullName} ({t.Assembly.GetName().Name})"))}")
				.ToArray();

			Assert.That(clashes, Is.Empty,
				"Broadcast types share a FishNet key; rename one so its full name hashes elsewhere:\n" + string.Join("\n", clashes));
		}

		[Test]
		public void CallToArmsAndMercenaryEquipNoLongerShareAKey()
		{
			// The clash this test was written for: CallToArmsBroadcast and MercenaryEquipBroadcast both hashed to 42170.
			Assert.That("FishMMO.Shared.CallToArmsBroadcast".GetStableHashU16(), Is.EqualTo("FishMMO.Shared.MercenaryEquipBroadcast".GetStableHashU16()),
				"The pinned hash no longer reproduces the original clash; FishNet's key function changed.");
			Assert.That("FishMMO.Shared.CallToArmsSummonBroadcast".GetStableHashU16(), Is.Not.EqualTo("FishMMO.Shared.MercenaryEquipBroadcast".GetStableHashU16()));
		}
	}
}
