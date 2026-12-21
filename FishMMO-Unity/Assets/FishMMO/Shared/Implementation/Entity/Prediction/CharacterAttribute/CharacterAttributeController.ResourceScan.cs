namespace FishMMO.Shared
{
	/// <summary>How a resource interest scan that can find nothing is run (<see cref="CharacterAttributeController.ResourceScanQuickOut"/>).</summary>
	public enum ResourceScanQuickOutMode
	{
		/// <summary>Every scan runs in full.</summary>
		Off = 0,
		/// <summary>A scan whose records are known empty only counts itself towards the next walk.</summary>
		On = 1,
		/// <summary>As <see cref="Off"/>, counting the scans <see cref="On"/> would have cut short and any that did more than count itself.</summary>
		Check = 2,
	}

	/// <summary>
	/// The resource interest scan's switch and counters. The scan is gone: the observers' resource members
	/// (<see cref="CharacterAttributeControllerComponent"/>) reach every observer of the character, so there is no observer
	/// to bring up to date and nothing for a scan to find.
	/// </summary>
	/// <remarks>
	/// The switch and the counters are kept because the server's switches set and report them (<c>SceneServerSystem</c>);
	/// they decide nothing now, and the counters stay 0.
	/// </remarks>
	public partial class CharacterAttributeController
	{
		/// <summary>How a scan that can find nothing is run; <see cref="ResourceScanQuickOutMode.Off"/> by default. Decides nothing now (see the class remarks).</summary>
		public static ResourceScanQuickOutMode ResourceScanQuickOut = ResourceScanQuickOutMode.Off;

		/// <summary>
		/// With <see cref="ResourceScanQuickOutMode.Check"/>: the scans <see cref="ResourceScanQuickOutMode.On"/> would have cut
		/// short, and those of them that did more than count themselves when run in full. Both stay 0 now (see the class remarks).
		/// </summary>
		public static long ResourceScanQuickOutsChecked;
		/// <inheritdoc cref="ResourceScanQuickOutsChecked"/>
		public static long ResourceScanQuickOutDisagreements;
	}
}
