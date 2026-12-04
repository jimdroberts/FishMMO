using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// ECA event data carrying the buff involved in an apply or remove event.
	/// </summary>
	[UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FishMMO.Shared", sourceAssembly: "FishMMO.Shared")]
	public class BuffEventData : EventData
	{
		/// <summary>
		/// The buff that was applied or removed.
		/// </summary>
		public Buff Buff { get; private set; }

		/// <summary>
		/// Creates a new BuffEventData.
		/// </summary>
		/// <param name="initiator">The character whose buff state changed.</param>
		/// <param name="buff">The buff that was applied or removed.</param>
		public BuffEventData(ICharacter initiator, Buff buff)
			: base(initiator)
		{
			Buff = buff;
		}

		/// <summary>
		/// Makes this instance what <c>new BuffEventData(initiator, buff)</c> would be, for a hot path (a buff's tick)
		/// that fires it again and again. See <see cref="EventData.ResetEventData"/> for why that is safe.
		/// </summary>
		public void Reuse(ICharacter initiator, Buff buff)
		{
			ResetEventData(initiator);
			Buff = buff;
		}
	}
}