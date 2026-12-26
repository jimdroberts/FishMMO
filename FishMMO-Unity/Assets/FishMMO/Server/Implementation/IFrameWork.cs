namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// A <see cref="ServerBehaviour"/> with work spread over frames (a scene being opened a piece at a time), which would
	/// take several times as long at one piece a network tick. The server updates its behaviours once a tick; on the frames
	/// between, it calls only these.
	/// </summary>
	public interface IFrameWork
	{
		/// <summary>
		/// One frame's piece of the work, on a frame the behaviour is not updated on. Called on most frames, usually with
		/// nothing to do: leave at the first look. No time is passed: the next update is told all that went by.
		/// </summary>
		void OnFrameBetweenUpdates();
	}
}
