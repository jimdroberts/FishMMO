using System.Reflection;
using NUnit.Framework;
using FishMMO.Shared;
using Nucleus.Components;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Guards the observer state that must reach a client which starts observing a character after
	/// the state last changed.
	/// </summary>
	/// <remarks>
	/// The observed buff strip is replicated state on <see cref="BuffControllerComponent"/>, not a
	/// one-off message: a new observer receives the current strip with the character's spawn, and
	/// ages each entry by the server ticks since <see cref="BuffControllerComponent.ObservedBuffsTick"/>.
	/// If the strip ever moves back to a message, late joiners would see an empty buff bar until the
	/// next buff event. These tests fail if that happens.
	/// </remarks>
	[TestFixture]
	public class LateJoinerReplayTests
	{
		private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;

		/// <summary>
		/// The observed buff strip and the tick it was measured at are replicated members, so a
		/// late-joining observer gets both with the spawn.
		/// </summary>
		[Test]
		public void BuffController_ObservedBuffs_AreReplicatedState()
		{
			FieldInfo strip = typeof(BuffControllerComponent).GetField(nameof(BuffControllerComponent.ObservedBuffs), PublicInstance);
			LogAssert.IsNotNull(strip, "BuffControllerComponent must declare the observed buff strip.");
			LogAssert.IsTrue(typeof(NetworkListMember<ObservedBuffEntry>).IsAssignableFrom(strip.FieldType),
				"The observed buff strip must be a replicated list member: that is what carries the current " +
				"strip to a client that starts observing after the last change.");

			FieldInfo tick = typeof(BuffControllerComponent).GetField(nameof(BuffControllerComponent.ObservedBuffsTick), PublicInstance);
			LogAssert.IsNotNull(tick, "BuffControllerComponent must declare the tick the strip was measured at.");
			LogAssert.IsTrue(typeof(NetworkMember<uint>).IsAssignableFrom(tick.FieldType),
				"The strip's measurement tick must be replicated with it, or a late joiner cannot age the " +
				"remaining durations it receives.");
		}

		/// <summary>
		/// The strip is server-written: a client's write is always rejected.
		/// </summary>
		[Test]
		public void BuffController_ObservedBuffs_RejectClientWrites()
		{
			var component = new BuffControllerComponent();
			LogAssert.AreEqual(MemberWriteAction.Reject,
				component.ValidateCollectionWrite(component.ObservedBuffs, new System.Collections.Generic.List<ObservedBuffEntry>(), null),
				"Only the server writes the observed buff strip.");
		}
	}
}
