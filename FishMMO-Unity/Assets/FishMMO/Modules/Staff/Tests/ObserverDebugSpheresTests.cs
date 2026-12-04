using NUnit.Framework;
using FishMMO.Client;
using FishMMO.Server.Implementation.World.SceneServer;
using UnityEngine;

namespace FishMMO.UnitTests.Staff
{
	/// <summary>The /gm observer spheres: the colour each sphere is sent with arrives as the colour it is drawn in.</summary>
	public class ObserverDebugSpheresTests
	{
		[Test]
		public void ColoursSurviveThePackingBetweenServerAndClient()
		{
			Color32[] samples =
			{
				new Color32(64, 255, 115, 255),
				new Color32(255, 217, 51, 255),
				new Color32(0, 0, 0, 0),
				new Color32(255, 255, 255, 178),
			};
			foreach (Color32 sample in samples)
			{
				Color32 back = ObserverDebugSpheres.Unpack(ObserverDebugCommands.Pack(sample));
				Assert.AreEqual(sample.r, back.r);
				Assert.AreEqual(sample.g, back.g);
				Assert.AreEqual(sample.b, back.b);
				Assert.AreEqual(sample.a, back.a);
			}
		}
	}
}
