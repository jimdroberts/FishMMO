using FishMMO.Client;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The warm-up's stand-ins for the BatchRendererGroup twins' globals: bound only where nothing is, of the kind the real
	/// resource is (so the warmed pipeline is the draw's), and taken off again without touching a real binding.
	/// </summary>
	public class WarmupStandInsTests
	{
		private Texture[] saved;

		[SetUp]
		public void SetUp()
		{
			WarmupStandIns.TakeOff();
			saved = new Texture[WarmupStandIns.Globals.Length];
			for (int i = 0; i < saved.Length; i++)
			{
				int id = Shader.PropertyToID(WarmupStandIns.Globals[i].Name);
				saved[i] = Shader.GetGlobalTexture(id);
				Shader.SetGlobalTexture(id, (Texture)null);
			}
		}

		[TearDown]
		public void TearDown()
		{
			WarmupStandIns.TakeOff();
			for (int i = 0; i < saved.Length; i++)
			{
				Shader.SetGlobalTexture(Shader.PropertyToID(WarmupStandIns.Globals[i].Name), saved[i]);
			}
		}

		/// <summary>Each kind's stand-in is the dimension and texel class the draw lays its global out as, and filterable where sampled.</summary>
		[Test]
		public void EachStandIn_IsOfItsKind()
		{
			Texture float2D = WarmupStandIns.StandIn(WarmupStandIns.Kind.Float2D);
			Assert.That(float2D.dimension, Is.EqualTo(TextureDimension.Tex2D));
			Assert.That(GraphicsFormatUtility.IsIntegerFormat(float2D.graphicsFormat), Is.False);
			Assert.That(float2D.filterMode, Is.Not.EqualTo(FilterMode.Point), "a filtering sampler, as the real ones");

			Texture floatArray = WarmupStandIns.StandIn(WarmupStandIns.Kind.Float2DArray);
			Assert.That(floatArray.dimension, Is.EqualTo(TextureDimension.Tex2DArray));
			Assert.That(GraphicsFormatUtility.IsIntegerFormat(floatArray.graphicsFormat), Is.False);
			Assert.That(floatArray.filterMode, Is.Not.EqualTo(FilterMode.Point));

			Texture uintArray = WarmupStandIns.StandIn(WarmupStandIns.Kind.UInt2DArray);
			Assert.That(uintArray.dimension, Is.EqualTo(TextureDimension.Tex2DArray));
			Assert.That(uintArray.graphicsFormat, Is.EqualTo(GraphicsFormat.R32G32_UInt), "the ground index's own format");

			Assert.That(WarmupStandIns.StandIn(WarmupStandIns.Kind.Float2D), Is.SameAs(float2D), "made once");
		}

		/// <summary>Put on binds every unbound global with its kind's stand-in and leaves a bound one alone; taken off, the globals are as before.</summary>
		[Test]
		public void PutOn_BindsOnlyTheUnbound_AndTakeOff_LeavesThemAsTheyWere()
		{
			var real = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.DontSave };
			int realId = Shader.PropertyToID("_FishFloraPalette");
			Shader.SetGlobalTexture(realId, real);
			try
			{
				int bound = WarmupStandIns.PutOn();
				Assert.That(bound, Is.EqualTo(WarmupStandIns.Globals.Length - 1), "every global but the one bound already");
				Assert.That(Shader.GetGlobalTexture(realId), Is.SameAs(real), "a real binding is left alone");
				foreach (WarmupStandIns.Global global in WarmupStandIns.Globals)
				{
					if (global.Name == "_FishFloraPalette")
					{
						continue;
					}
					Assert.That(Shader.GetGlobalTexture(Shader.PropertyToID(global.Name)), Is.SameAs(WarmupStandIns.StandIn(global.Kind)), global.Name);
				}

				// An owner binds its real texture during the warm-up: it keeps it.
				int ownerId = Shader.PropertyToID("_FishMossAlbedo");
				Shader.SetGlobalTexture(ownerId, real);
				int taken = WarmupStandIns.TakeOff();
				Assert.That(taken, Is.EqualTo(WarmupStandIns.Globals.Length - 2));
				Assert.That(Shader.GetGlobalTexture(ownerId), Is.SameAs(real), "an owner's binding made during the warm-up stays");
				Assert.That(Shader.GetGlobalTexture(realId), Is.SameAs(real));
				foreach (WarmupStandIns.Global global in WarmupStandIns.Globals)
				{
					Texture now = Shader.GetGlobalTexture(Shader.PropertyToID(global.Name));
					Assert.That(WarmupStandIns.IsStandIn(now), Is.False, global.Name + " still has a stand-in");
				}
				Assert.That(WarmupStandIns.BoundCount, Is.Zero);
			}
			finally
			{
				Object.DestroyImmediate(real);
			}
		}

		/// <summary>The list names each global once, and never one its owner already covers from start-up.</summary>
		[Test]
		public void TheList_HasNoRepeats_AndLeavesTheOwnersStandInsToThem()
		{
			var seen = new System.Collections.Generic.HashSet<string>();
			foreach (WarmupStandIns.Global global in WarmupStandIns.Globals)
			{
				Assert.That(seen.Add(global.Name), Is.True, global.Name + " twice");
			}
			foreach (string owned in new[] { "_FishGroundHeights", "_FishOcclusionTex", "_FishRockSdf" })
			{
				Assert.That(seen.Contains(owned), Is.False, owned + " has its own stand-in from start-up");
			}
		}
	}
}
