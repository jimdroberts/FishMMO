using System;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// What the Housing module adds to the client outside its own windows: the bank's "House vault" link, shown only
	/// while the vault holds something.
	/// </summary>
	public static class HousingClient
	{
		/// <summary>The vault link's id in <see cref="BankWindowLinks"/>.</summary>
		public const string VaultLinkId = "housing.vault";

		/// <summary>The setter of the bank window that asked last; the vault's answer arrives later.</summary>
		private static Action<bool> showVaultLink;

		/// <summary>
		/// Whether the vault held something when it was last known (<see cref="UITKHousingVault.OnVaultKnown"/>).
		/// </summary>
		/// <remarks>
		/// The vault is state (<see cref="FishMMO.Shared.HousingController.VaultEntries"/>): an answer that changes nothing
		/// raises nothing, so the bank shows the link as last known and lets a change correct it.
		/// </remarks>
		private static bool vaultHoldsSomething;

		/// <summary>Registers the link. Runs before the first scene loads; safe to run again.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Install()
		{
			vaultHoldsSomething = false;
			BankWindowLinks.Register(VaultLinkId, "House vault", 100, OpenVault, OnBankShown);
			UITKHousingVault.OnVaultKnown -= OnVaultKnown;
			UITKHousingVault.OnVaultKnown += OnVaultKnown;
		}

		/// <summary>The bank opened: show the link as the vault was last known and ask whether it holds anything.</summary>
		private static void OnBankShown(Action<bool> setVisible)
		{
			showVaultLink = setVisible;
			setVisible(vaultHoldsSomething);
			if (Client.NetworkManager != null && Client.NetworkManager.TransportManager.IsClientStarted)
			{
				UITKHousingVault.Request();
			}
		}

		private static void OnVaultKnown(bool holdsSomething)
		{
			vaultHoldsSomething = holdsSomething;
			showVaultLink?.Invoke(holdsSomething);
		}

		private static void OpenVault()
		{
			if (UIManager.TryGetTK(UITKHousingVault.ControlName, out UITKHousingVault vault))
			{
				vault.Open();
			}
		}
	}
}
