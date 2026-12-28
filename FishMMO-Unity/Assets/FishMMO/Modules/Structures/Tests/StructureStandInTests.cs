using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared.Structures;
using FishMMO.Shared.Structures.Tools;
using FishMMO.Shared.WorldDesign;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>Structures in the place of the points of interest's older pieces: never unasked, and then of the right size and turned the right way.</summary>
	public class StructureStandInTests
	{
		private bool on;

		[SetUp]
		public void Remember() => on = StructureStandIns.On;

		[TearDown]
		public void Restore() => StructureStandIns.On = on;

		[Test]
		public void TurnedOff_NothingStandsIn()
		{
			StructureStandIns.On = false;
			Assert.That(PointOfInterestPieces.Sources.Contains(StructureStandIns.Instance), Is.False);
			foreach (string piece in Ready())
			{
				var request = new PointOfInterestPieceRequest("=" + piece, "stone", 3);
				Assert.That(StructureStandIns.Instance.Resolve(request), Is.Null, piece);
				Assert.That(StructureStandIns.Instance.TryMeasure(request, out _), Is.False, piece);
			}
		}

		[Test]
		public void EveryTypeNamesAnOlderPieceThatExists()
		{
			foreach (StructureType type in StructureTypes.All)
			{
				Assert.That(type.Replaces.Where(id => FishMMO.Shared.WorldDesign.StructureKit.Get(id) == null), Is.Empty, type.Id);
			}
		}

		[Test]
		public void APieceThatTurnsOrIsJoinedToOthers_KeepsItsArt()
		{
			foreach (string piece in Ready())
			{
				FishMMO.Shared.WorldDesign.StructurePiece old = FishMMO.Shared.WorldDesign.StructureKit.Get(piece);
				Assert.That(StructurePieces.RotorsOf(old, 0).Count + StructurePieces.MarksOf(old, 0).Count, Is.Zero, piece);
				Assert.That(StructurePieces.DoorsOf(old, 0).All(door => door.Motion == StructureDoorMotion.Swing), Is.True, piece);
				Assert.That(old.ModuleLength, Is.Zero, piece);
			}
		}

		[Test]
		public void WhatAStandInBringsAlong_LiesInsideIt()
		{
			int doors = 0, rooms = 0, fires = 0;
			foreach (string piece in Ready())
			{
				FishMMO.Shared.WorldDesign.StructurePiece old = FishMMO.Shared.WorldDesign.StructureKit.Get(piece);
				if (StructurePieces.DoorsOf(old, 0).Count == 0) continue;
				StructureType type = StructureStandIns.TypesFor(piece)[0];
				var spec = new StructureSpec { Type = type.Id, Seed = 1, Lot = type.Lot };
				Bounds size = StructureLayout.Measure(StructureGenerator.Make(spec), StructureGenerator.Builtin);
				StructureFittings brought = StructureStandIns.Fittings(spec, old);
				Assert.That(brought.Building, Is.EqualTo(piece), "the people who belong there come to the stand-in too");
				foreach ((string what, Vector3 at) in brought.Doors.Select(door => ("door", door.Hinge)).Concat(brought.Rooms.Select(room => ("room", room.Centre))).Concat(brought.Emitters.Select(fire => (fire.kind.ToString(), fire.at))))
				{
					Assert.That(Mathf.Abs(at.x), Is.LessThan(size.extents.x + 0.5f), $"{what} of {type.Id} for {piece}");
					Assert.That(Mathf.Abs(at.z), Is.LessThan(size.extents.z + 0.5f), $"{what} of {type.Id} for {piece}");
				}
				doors += brought.Doors.Count;
				rooms += brought.Rooms.Count;
				fires += brought.Emitters.Count;
			}
			Assert.That(doors, Is.GreaterThan(0));
			Assert.That(rooms, Is.GreaterThan(0));
			Assert.That(fires, Is.GreaterThan(0));
		}

		[Test]
		public void AStandIn_IsAPrefabOfTheSizeItWasMeasuredAt()
		{
			StructureStandIns.On = true;
			string piece = Ready().FirstOrDefault(id => StructureStandIns.Instance.TryMeasure(new PointOfInterestPieceRequest("=" + id, "", 3), out _));
			Assert.That(piece, Is.Not.Null, "no piece has a stand-in of its size");
			var request = new PointOfInterestPieceRequest("=" + piece, "", 3);
			Assert.That(StructureStandIns.Instance.TryMeasure(request, out PointOfInterestPieceMetrics metrics), Is.True);
			GameObject prefab = PointOfInterestPieceResolver.Resolve(request);
			Assert.That(AssetDatabase.GetAssetPath(prefab), Does.StartWith(StructureStandIns.Folder), piece);
			Assert.That(StructureStandIns.Instance.Resolve(request), Is.SameAs(prefab), "the same request gives the same prefab");
			LODGroup[] groups = prefab.GetComponentsInChildren<LODGroup>(true);
			Assert.That(groups, Is.Not.Empty);
			var size = new Bounds();
			bool any = false;
			foreach (LODGroup group in groups)
			{
				foreach (Renderer renderer in group.GetLODs()[0].renderers)
				{
					Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
					Assert.That(AssetDatabase.Contains(mesh), Is.True);
					Assert.That(renderer.sharedMaterials.All(m => m != null && AssetDatabase.Contains(m)), Is.True, "materials that are in a file");
					if (any) size.Encapsulate(mesh.bounds);
					else size = mesh.bounds;
					any = true;
				}
			}
			Assert.That(size.size.x, Is.EqualTo(metrics.Footprint.x).Within(0.05f));
			Assert.That(size.size.z, Is.EqualTo(metrics.Footprint.y).Within(0.05f));
			Assert.That(size.max.y, Is.EqualTo(metrics.Height).Within(0.05f));
		}

		private static IEnumerable<string> Ready()
		{
			return FishMMO.Shared.WorldDesign.StructureKit.All.Where(p => StructureStandIns.Hindrance(p) == null).Select(p => p.Id);
		}
	}
}
