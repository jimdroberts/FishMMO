using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Client;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>The maps drawn while the game runs: shown while the character is inside, floor by floor, and freed when it leaves.</summary>
	[TestFixture]
	public class RuntimeMapTests
	{
		/// <summary>Six by six squares of ten metres on three floors ten metres high; the left half of each is there to be explored.</summary>
		private sealed class Tower : RuntimeMap
		{
			public int Painted;

			public override string Name => "The Tower";
			public override Rect Area => new Rect(0f, 0f, 60f, 60f);
			public override int Across => 6;
			public override int Along => 6;
			public override int Floors => 6;
			public override bool Lasting => false;
			public override Vector2Int Picture => new Vector2Int(6, 6);
			public override bool Holds(Vector3 world) => Area.Contains(new Vector2(world.x, world.z)) && world.y >= 0f && world.y < 60f;
			public override int FloorAt(Vector3 world, int was) => Mathf.Clamp(Mathf.FloorToInt(world.y / 10f), 0, 5);
			public override float HeightOf(int floor) => floor * 10f;
			public override string FloorName(int floor) => $"Floor {floor}";
			public override string PlaceAt(Vector3 world) => world.x < 10f ? "The Corner" : null;
			public override bool Used(int floor, int x, int z) => x < 3;

			public override bool See(Vector3 world, int floor, List<Vector2Int> squares)
			{
				squares.Add(new Vector2Int((int)(world.x / 10f), (int)(world.z / 10f)));
				return false;
			}

			public override IEnumerator Paint(int floor, Color32[] into)
			{
				for (int i = 0; i < into.Length; i++)
				{
					into[i] = new Color32((byte)(40 * floor), 0, 0, 255);
				}
				yield return null;
				Painted++;
			}
		}

		private Tower tower;
		private GameObject host;

		[SetUp]
		public void SetUp()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			tower = new Tower();
			RuntimeMaps.Add(tower);
			host = new GameObject("Runtime Map Character");
			host.SetActive(false);
			PlayerCharacter character = host.AddComponent<PlayerCharacter>();
			character.ID = 987654322L;
			character.SceneName = "Nowhere In Particular";
			host.transform.position = new Vector3(5f, 1f, 5f);
			typeof(BaseCharacter).GetProperty("Transform").SetValue(character, host.transform);
			ClientMapSystem.SetCharacter(character);
			Tick();
		}

		[TearDown]
		public void TearDown()
		{
			RuntimeMaps.Remove(tower);
			ClientMapSystem.SetCharacter(null);
			MapNoteStore.DeleteAll(987654322L);
			Object.DestroyImmediate(host);
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		private static void Tick()
		{
			for (int i = 0; i < 4; i++)
			{
				typeof(ClientMapSystem).GetField("nextRevealTime", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, 0.0);
				ClientMapSystem.Tick();
			}
		}

		private void Go(float x, float y, float z)
		{
			host.transform.position = new Vector3(x, y, z);
			Tick();
		}

		[Test]
		public void Inside_ItsMapIsShown_WithItsNameAndOnlyWhatWasSeen()
		{
			Assert.AreSame(tower, ClientMapSystem.Floors);
			Assert.IsTrue(ClientMapSystem.MapImage != null, "its picture is there");
			Assert.AreEqual(tower.Area, ClientMapSystem.MapRect);
			Assert.AreEqual("The Tower", ClientMapSystem.SceneDisplayName);
			Assert.AreEqual("The Corner", ClientMapSystem.PlaceNameAt(host.transform.position));
			Assert.AreEqual("The Tower", ClientMapSystem.PlaceNameAt(new Vector3(25f, 1f, 5f)));
			Assert.AreEqual(18, ClientMapSystem.Fog.ChunkCount, "only what can be explored counts");
			Assert.AreEqual(1, ClientMapSystem.Fog.ExploredChunkCount);
			Go(25f, 1f, 5f);
			Go(45f, 1f, 5f);
			Assert.AreEqual(2, ClientMapSystem.Fog.ExploredChunkCount, "and what cannot does not");
		}

		[Test]
		public void EveryFloor_HasItsOwnPictureAndItsOwnFog()
		{
			Texture2D ground = ClientMapSystem.MapImage;
			FogOfWarMap fog = ClientMapSystem.Fog;
			Go(15f, 11f, 5f);
			Assert.AreEqual(1, ClientMapSystem.StandingFloor);
			Assert.AreNotSame(ground, ClientMapSystem.MapImage);
			Assert.AreNotSame(fog, ClientMapSystem.Fog);
			Go(15f, 1f, 5f);
			Assert.AreSame(ground, ClientMapSystem.MapImage, "a stair walked back down is not drawn again");
			Assert.AreSame(fog, ClientMapSystem.Fog);
			Assert.AreEqual(2, fog.ExploredChunkCount);
			Assert.AreEqual(2, tower.Painted);
		}

		[Test]
		public void AnotherFloor_CanBeLookedAt_OnceOneHasBeenThere()
		{
			Assert.AreEqual(-1, ClientMapSystem.NextFloor(1), "nothing is known of the floors over it");
			Go(15f, 11f, 5f);
			Go(15f, 21f, 5f);
			Assert.AreEqual(1, ClientMapSystem.NextFloor(-1));
			ClientMapSystem.ViewFloor(1);
			Tick();
			Assert.AreEqual(1, ClientMapSystem.ViewedFloor);
			Assert.AreEqual(2, ClientMapSystem.StandingFloor);
			Assert.AreNotSame(ClientMapSystem.MapImage, ClientMapSystem.Viewed.MapImage, "the minimap stays with the character");
			Assert.IsTrue(ClientMapSystem.Viewed.MapImage != null);
			ClientMapSystem.ViewFloor(null);
			Assert.AreEqual(2, ClientMapSystem.ViewedFloor);
			Assert.AreSame(ClientMapSystem.MapImage, ClientMapSystem.Viewed.MapImage);
		}

		[Test]
		public void PicturesAreFreed_TheOldestWhenThereAreMany_AndAllWhenOneLeaves()
		{
			var pictures = new HashSet<Texture2D> { ClientMapSystem.MapImage };
			for (int floor = 1; floor < 6; floor++)
			{
				Go(15f, floor * 10f + 1f, 5f);
				pictures.Add(ClientMapSystem.MapImage);
			}
			Assert.AreEqual(6, pictures.Count);
			Assert.AreEqual(4, Alive(pictures), "no more than four are kept");
			Go(500f, 1f, 500f);
			Assert.IsNull(ClientMapSystem.Floors);
			Assert.AreEqual(0, Alive(pictures), "and none once one is out");
			Assert.IsTrue(ClientMapSystem.MapImage == null);
			Go(5f, 1f, 5f);
			Assert.AreSame(tower, ClientMapSystem.Floors, "going back in, it is drawn anew");
			Assert.IsTrue(ClientMapSystem.MapImage != null);
		}

		[Test]
		public void AMapThatIsTakenDownWithItsPlace_IsNotShownAnyMore()
		{
			RuntimeMaps.Remove(tower);
			Tick();
			Assert.IsNull(ClientMapSystem.Floors);
		}

		[Test]
		public void MarkersOfOtherFloors_AreLeftOut_ButThePartyIsNot()
		{
			var markers = new List<MapMarkerSnapshot>
			{
				new MapMarkerSnapshot { Type = MapMarkerType.PartyMember, Position = new Vector3(5f, 41f, 5f) },
				new MapMarkerSnapshot { Type = MapMarkerType.NPC, Position = new Vector3(5f, 41f, 5f) },
				new MapMarkerSnapshot { Type = MapMarkerType.NPC, Position = new Vector3(5f, 1f, 5f) },
			};
			ClientMapSystem.KeepFloor(markers, 0);
			Assert.AreEqual(2, markers.Count);
			Assert.AreEqual(MapMarkerType.PartyMember, markers[0].Type);
			Assert.Less(markers[1].Position.y, 10f);
		}

		private static int Alive(HashSet<Texture2D> pictures)
		{
			int alive = 0;
			foreach (Texture2D picture in pictures)
			{
				alive += picture != null ? 1 : 0;
			}
			return alive;
		}
	}
}
