#if UNITY_EDITOR
using FishMMO.Shared.WorldDesign;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The Dye Merchant as one of the towns' service NPCs (<see cref="PointOfInterestServiceNpcs"/>): every town or stronghold
	/// that lays a dye works keeps one there, and every capital keeps one, at a tailor's or on the market when it laid none.
	/// Sites already cut get theirs at their next re-cut.
	/// </summary>
	[InitializeOnLoad]
	public static class DyeMerchantService
	{
		/// <summary>The dye merchant's name among the services.</summary>
		public const string ServiceName = "Dye Merchant";

		/// <summary>The structure kit's piece the dye works are.</summary>
		public const string DyeWorksPiece = "DyeWorks";

		public const string PrefabPath = "Assets/Prefabs/Shared/Entity/NPCs/Interactables/Human/DyeMerchant/HumanDyeMerchant.prefab";

		static DyeMerchantService()
		{
			PointOfInterestServiceNpcs.Register(new ServiceNpc
			{
				Name = ServiceName,
				Prefabs = PointOfInterestServiceNpcs.Prefab(() => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)),
				Posts = new[] { NpcPostRule.AtBuilding(DyeWorksPiece), NpcPostRule.AtShop(StructureTrade.Tailor), NpcPostRule.AtMarket() },
				KeeperOf = new[] { DyeWorksPiece },
				KeeperSites = PointOfInterestServiceNpcs.Keeps,
			});
		}
	}
}
#endif
