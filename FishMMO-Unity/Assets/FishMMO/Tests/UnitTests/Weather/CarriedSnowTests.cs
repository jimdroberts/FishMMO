using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using FishMMO.Shared.Weather;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>
	/// What moves takes none of the snow that lies: it gathers a cap while snow falls on it and loses it after. What stands
	/// keeps the ground's snow as before.
	/// </summary>
	[TestFixture]
	public class CarriedSnowTests
	{
		private const string Include = "Assets/FishMMO/Shaders/Surface/FishCarriedSnow.hlsl";
		private const string LitPass = "Assets/FishMMO/Shaders/Surface/FishWeatherLitForwardPass.hlsl";

		private readonly List<Object> made = new List<Object>();

		[TearDown]
		public void Clear()
		{
			for (int i = made.Count - 1; i >= 0; i--)
			{
				if (made[i] != null)
				{
					Object.DestroyImmediate(made[i]);
				}
			}
			made.Clear();
			// The destroyed are let go of on the next round.
			CarriedSnow.Tick(1f, null);
		}

		private Transform Body(string name, Transform parent = null)
		{
			var go = new GameObject(name);
			go.transform.SetParent(parent, false);
			made.Add(go);
			return go.transform;
		}

		private MeshRenderer Part(string name, Transform parent)
		{
			return Body(name, parent).gameObject.AddComponent<MeshRenderer>();
		}

		private static void Pass(float seconds, float fall)
		{
			for (float t = 0f; t < seconds; t += 0.1f)
			{
				CarriedSnow.Tick(0.1f, _ => fall);
			}
		}

		[Test]
		public void TheShaderAndTheCSharp_ReadTheSameValue()
		{
			string code = ProjectFiles.ReadAllText(Include);
			Match key = Regex.Match(code, @"#define\s+FISH_CARRIED_SNOW_KEY\s+0x([0-9A-Fa-f]+)u");
			Match whole = Regex.Match(code, @"#define\s+FISH_CARRIED_SNOW_WHOLE\s+(\d+)u");
			Assert.IsTrue(key.Success && whole.Success, "the shader's half of the value is gone");
			Assert.AreEqual(CarriedSnow.Key, uint.Parse(key.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
			Assert.AreEqual(CarriedSnow.Whole, uint.Parse(whole.Groups[1].Value, CultureInfo.InvariantCulture));
			Assert.AreEqual(0u, CarriedSnow.Key & 0xFFu, "the amount has the lower bits to itself");
			Assert.AreEqual(CarriedSnow.Key, CarriedSnow.Value(0f));
			Assert.AreEqual(CarriedSnow.Key | CarriedSnow.Whole, CarriedSnow.Value(7f));
			Assert.IsTrue(ProjectFiles.ReadAllText(LitPass).Contains("FishCarriesSnow("), "the lit surface no longer asks whether it moves");
		}

		[Test]
		public void ACap_BuildsWhileItSnows_AndGoesAfter()
		{
			Assert.AreEqual(0f, CarriedSnow.Advance(0f, 0f, 600f), "none without snow falling, however long");
			float early = CarriedSnow.Advance(0f, 1f, 10f);
			Assert.That(early, Is.GreaterThan(0f).And.LessThan(0.1f), "gradually");
			Assert.AreEqual(1f, CarriedSnow.Advance(0f, 1f, CarriedSnow.GatherSeconds), 1e-4f);
			Assert.AreEqual(0.5f, CarriedSnow.Advance(1f, 0f, CarriedSnow.ShedSeconds * 0.5f), 1e-4f, "and off gradually");
			Assert.AreEqual(0f, CarriedSnow.Advance(1f, 0f, CarriedSnow.ShedSeconds), 1e-4f);
			float light = CarriedSnow.WholeCapFall * 0.5f;
			Assert.AreEqual(0.5f, CarriedSnow.Advance(0f, light, 3600f), 1e-4f, "a light fall leaves a thin cap");
			Assert.AreEqual(0.5f, CarriedSnow.Advance(1f, light, 3600f), 1e-4f, "from either side");
		}

		[Test]
		public void WhatMoves_IsMarkedWithAllItWears_AndSceneryIsNot()
		{
			Transform root = Body("Mover");
			MeshRenderer body = Part("Body", root), hidden = Part("Hidden", root), rock = Part("Rock", null);
			hidden.gameObject.SetActive(false);
			CarriedSnow.Begin(root);
			Assert.AreEqual(CarriedSnow.Value(0f), body.GetShaderUserValue(), "bare, and marked at once");
			Assert.AreEqual(CarriedSnow.Value(0f), hidden.GetShaderUserValue(), "what is not shown yet too");
			CarriedSnow.Dress(rock);
			Assert.AreEqual(0u, rock.GetShaderUserValue(), "scenery takes the ground's snow");

			Pass(30f, 1f);
			var worn = Body("Robe", root).gameObject.AddComponent<SkinnedMeshRenderer>();
			CarriedSnow.Dress(worn);
			Assert.AreEqual(body.GetShaderUserValue(), worn.GetShaderUserValue(), "put on in the snow, it matches the rest");
			Assert.Greater(worn.GetShaderUserValue(), CarriedSnow.Value(0f));
			Assert.IsFalse(body.HasPropertyBlock() || worn.HasPropertyBlock(), "no property block: the SRP batcher keeps them");
		}

		[Test]
		public void TheWeather_PutsSnowOnWhatMoves_AndTakesItOff()
		{
			Transform root = Body("Mover");
			MeshRenderer body = Part("Body", root);
			CarriedSnow.Begin(root);
			CarriedSnow bearer = root.GetComponent<CarriedSnow>();
			Pass(300f, 0f);
			Assert.AreEqual(0f, bearer.Amount, "standing in old snow puts none on it");
			Pass(20f, 1f);
			Assert.That(bearer.Amount, Is.InRange(0.08f, 0.16f), "twenty seconds of heavy snow are a dusting");
			Pass(CarriedSnow.GatherSeconds, 1f);
			Assert.AreEqual(1f, bearer.Amount, 1e-3f);
			Assert.AreEqual(CarriedSnow.Value(1f), body.GetShaderUserValue());
			Pass(10f, 0f);
			Assert.That(bearer.Amount, Is.InRange(0.75f, 0.9f), "it does not vanish at the edge of the fall");
			Pass(CarriedSnow.ShedSeconds, 0f);
			Assert.AreEqual(CarriedSnow.Value(0f), body.GetShaderUserValue());
			Pass(60f, 1f);
			CarriedSnow.Begin(root);
			Assert.AreEqual(CarriedSnow.Value(0f), body.GetShaderUserValue(), "the next life of a pooled body starts bare");
		}

		[Test]
		public void ACrowd_KeepsPace_AndTheGoneAreLetGo()
		{
			int before = CarriedSnow.Count;
			var roots = new List<Transform>();
			for (int i = 0; i < 200; i++)
			{
				Transform root = Body("Mover " + i);
				Part("Body", root);
				CarriedSnow.Begin(root);
				roots.Add(root);
			}
			Assert.AreEqual(before + 200, CarriedSnow.Count);
			Pass(60f, 1f);
			foreach (Transform root in roots)
			{
				Assert.That(root.GetComponent<CarriedSnow>().Amount, Is.InRange(0.36f, 0.41f), "each as much as one alone");
			}
			for (int i = 0; i < 100; i++)
			{
				Object.DestroyImmediate(roots[i].gameObject);
			}
			CarriedSnow.Tick(0.1f, _ => 0f);
			Assert.AreEqual(before + 100, CarriedSnow.Count);
		}

		// ── Drawn ──

		private static readonly int Cover = Shader.PropertyToID("_FishWeatherCover"), Line = Shader.PropertyToID("_FishSnowLine"), Deep = Shader.PropertyToID("_FishSnowDeep");

		/// <summary>How white the top of a red block is drawn, over the snow line in standing snow or (<paramref name="snow"/> false) with none anywhere.</summary>
		private float Whiteness(uint value, bool skinned, bool snow = true)
		{
			Shader lit = Shader.Find("FishMMO/Weather Lit");
			Assert.IsNotNull(lit);
			var material = new Material(lit);
			made.Add(material);
			material.SetColor("_BaseColor", new Color(0.7f, 0.03f, 0.03f));
			GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
			made.Add(block);
			const float far = 5000f;
			block.transform.position = new Vector3(far, 0f, far);
			Renderer drawn = block.GetComponent<MeshRenderer>();
			if (skinned)
			{
				Mesh mesh = block.GetComponent<MeshFilter>().sharedMesh;
				Object.DestroyImmediate(drawn);
				SkinnedMeshRenderer skin = block.AddComponent<SkinnedMeshRenderer>();
				skin.sharedMesh = mesh;
				skin.SetShaderUserValue(value);
				drawn = skin;
			}
			else
			{
				((MeshRenderer)drawn).SetShaderUserValue(value);
			}
			drawn.sharedMaterial = material;
			Transform sun = Body("Sun");
			sun.rotation = Quaternion.Euler(90f, 0f, 0f);
			Light light = sun.gameObject.AddComponent<Light>();
			light.type = LightType.Directional;
			light.intensity = 1f;
			Transform eye = Body("Eye");
			eye.SetPositionAndRotation(new Vector3(far, 5f, far), Quaternion.Euler(90f, 0f, 0f));
			Camera camera = eye.gameObject.AddComponent<Camera>();
			camera.orthographic = true;
			camera.orthographicSize = 0.4f;
			camera.nearClipPlane = 0.1f;
			camera.farClipPlane = 10f;
			camera.clearFlags = CameraClearFlags.SolidColor;
			camera.backgroundColor = Color.black;
			var picture = new RenderTexture(32, 32, 24, RenderTextureFormat.ARGBFloat);
			made.Add(picture);
			var pixels = new Texture2D(32, 32, TextureFormat.RGBAFloat, false, true);
			made.Add(pixels);
			Vector4 cover = Shader.GetGlobalVector(Cover), line = Shader.GetGlobalVector(Line), deep = Shader.GetGlobalVector(Deep);
			RenderTexture active = RenderTexture.active;
			try
			{
				Shader.SetGlobalVector(Cover, snow ? new Vector4(1f, 0f, 0f, 0f) : Vector4.zero);
				Shader.SetGlobalVector(Line, snow ? new Vector4(-60f, -50f, 1f, 1f) : Vector4.zero);
				Shader.SetGlobalVector(Deep, new Vector4(100f, 0f, 0f, -1000f));
				var request = new UniversalRenderPipeline.SingleCameraRequest { destination = picture };
				Assert.IsTrue(RenderPipeline.SupportsRenderRequest(camera, request));
				RenderPipeline.SubmitRenderRequest(camera, request);
				RenderTexture.active = picture;
				pixels.ReadPixels(new Rect(0, 0, 32, 32), 0, 0);
			}
			finally
			{
				RenderTexture.active = active;
				Shader.SetGlobalVector(Cover, cover);
				Shader.SetGlobalVector(Line, line);
				Shader.SetGlobalVector(Deep, deep);
			}
			Color seen = pixels.GetPixel(16, 16);
			Object.DestroyImmediate(block);
			Object.DestroyImmediate(sun.gameObject);
			Object.DestroyImmediate(eye.gameObject);
			Assert.Greater(seen.r, 0.02f, "nothing was drawn");
			return seen.g / seen.r;
		}

		[TestCase(false)]
		[TestCase(true)]
		public void OverTheSnowLine_SceneryIsWhite_AndWhatMovesIsNot(bool skinned)
		{
			if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
			{
				Assert.Ignore("Requires a graphics device.");
			}
			float scenery = Whiteness(0u, skinned), other = Whiteness(0x12345678u, skinned);
			float bare = Whiteness(CarriedSnow.Value(0f), skinned), some = Whiteness(CarriedSnow.Value(0.5f), skinned), capped = Whiteness(CarriedSnow.Value(1f), skinned);
			float summer = Whiteness(0u, skinned, snow: false);
			TestContext.Out.WriteLine($"skinned {skinned}: no snow anywhere {summer:F3}, scenery {scenery:F3}, another's value {other:F3}, mover bare {bare:F3}, half {some:F3}, whole cap {capped:F3}");
			Assert.Greater(scenery, 0.85f, "what stands keeps the ground's snow");
			Assert.AreEqual(scenery, other, 0.01f, "and so does a renderer whose value means something else");
			Assert.Less(summer, 0.5f, "red without snow");
			Assert.AreEqual(summer, bare, 0.005f, "what moves is drawn as if none lay there");
			Assert.That(some, Is.GreaterThan(bare + 0.1f).And.LessThan(capped - 0.05f), "a cap comes gradually");
			Assert.Greater(capped, 0.85f, "and is white when whole");
		}
	}
}
