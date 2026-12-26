using NUnit.Framework;
using FishMMO.Shared;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The one rule both the client's model swap and the server's model strip use: what under the mesh root is model (removed)
	/// and what is not (kept).
	/// </summary>
	public class MeshRootChildRuleTests
	{
		[TestCase("Labels", true)]
		[TestCase("Nameplate Labels", true)]
		[TestCase("CameraFollowPoint", true)]
		[TestCase("AbilitySpawnPoint", true)]
		[TestCase("EquipmentRoot", true)]
		[TestCase("HumanoidMale", false)]
		[TestCase("Armature", false)]
		[TestCase("EquipmentRoot (1)", false)]
		[TestCase(null, false)]
		public void ModelChildrenGo_PointsAndLabelsStay(string childName, bool kept)
		{
			Assert.AreEqual(kept, BaseCharacter.IsKeptMeshRootChild(childName));
		}
	}
}
