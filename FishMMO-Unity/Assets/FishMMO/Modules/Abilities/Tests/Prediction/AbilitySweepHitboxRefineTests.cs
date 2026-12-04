using System.Collections.Generic;
using NUnit.Framework;
using FishMMO.Shared;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The ability sweep's per-bone refinement leaves a hit it cannot judge exactly as the sweep found it: scenery, a body
	/// with no character (hence no baked tracks), and everything while per-bone hits are switched off.
	/// </summary>
	[TestFixture]
	public class AbilitySweepHitboxRefineTests
	{
		private bool perBoneWas;
		private GameObject wall;

		[SetUp]
		public void SetUp()
		{
			perBoneWas = HitboxQuery.PerBoneHits;
			wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
			wall.name = "RefineWall";
		}

		[TearDown]
		public void TearDown()
		{
			HitboxQuery.PerBoneHits = perBoneWas;
			if (wall != null)
			{
				Object.DestroyImmediate(wall);
			}
		}

		private List<AbilitySweepHit> Hits()
		{
			Collider collider = wall.GetComponent<Collider>();
			return new List<AbilitySweepHit>
			{
				new AbilitySweepHit(collider, new Vector3(0f, 0f, 2f), Vector3.back, 2f, Vector3.zero),
			};
		}

		[TestCase(false, TestName = "Switched off")]
		[TestCase(true, TestName = "Switched on, no character")]
		public void RefineByHitboxes_KeepsAHitItCannotJudge(bool perBone)
		{
			HitboxQuery.PerBoneHits = perBone;
			List<AbilitySweepHit> hits = Hits();
			int count = AbilityObjectSweep.RefineByHitboxes(hits, null, null, Vector3.zero, new Vector3(0f, 0f, 4f), 0.2f, new RewindTarget(100u));
			LogAssert.AreEqual(1, count, "the hit stands");
			LogAssert.AreEqual(2f, hits[0].Distance, "unmoved: the whole body (or the scenery) decided it");
		}
	}
}
