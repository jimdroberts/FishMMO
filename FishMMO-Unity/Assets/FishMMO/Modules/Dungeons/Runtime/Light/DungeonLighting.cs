#if !UNITY_SERVER || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Hands the light of the dungeon nearest the camera to the shaders (FishDungeonField.hlsl), with the time its fires keep,
	/// the haze round the camera and the torches and spells that are carried through it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Always bound.</b> The characters' shader reads these textures in every scene, and in a browser a texture that was never
	/// set takes the whole shader with it. So one black texel stands in from before the first scene, and again as soon as a
	/// dungeon goes.
	/// </para>
	/// <para>
	/// <b>Per camera.</b> Everything is set as a camera starts to draw, so the scene view, a picture taken by a tool and the game
	/// each see their own nearest dungeon and their own haze, and nothing depends on the order scripts run in.
	/// </para>
	/// </remarks>
	public static class DungeonLighting
	{
		/// <summary>The most carried lights drawn on a quality that has no lights of its own.</summary>
		public const int MostCarried = 8;
		/// <summary>Seconds after which the fires' clock starts over: every beat in the shaders is a whole number of hundredths, so none jumps.</summary>
		private const float ClockWraps = 628.3185f;
		/// <summary>How fast the haze follows the camera from one kit's rooms into another's, a second.</summary>
		private const float HazeEases = 1.6f;

		private static readonly int LightsId = Shader.PropertyToID("_FishDungeonLights"), ListsId = Shader.PropertyToID("_FishDungeonLists"), GridId = Shader.PropertyToID("_FishDungeonGrid"),
			CarriedId = Shader.PropertyToID("_FishDungeonCarried"), ToGridId = Shader.PropertyToID("_FishDungeonToGrid"), SizeId = Shader.PropertyToID("_FishDungeonSize"), TilesId = Shader.PropertyToID("_FishDungeonTiles"),
			NowId = Shader.PropertyToID("_FishDungeonNow"), HazeId = Shader.PropertyToID("_FishDungeonHaze"), DeepId = Shader.PropertyToID("_FishDungeonDeep"), DeepColourId = Shader.PropertyToID("_FishDungeonDeepColour"), AmbientSkyId = Shader.PropertyToID("_FishAmbientSky"), MainLightId = Shader.PropertyToID("_MainLightColor");

		private static readonly List<DungeonLamps> standing = new List<DungeonLamps>();
		private static readonly List<Light> cast = new List<Light>();
		private static readonly Light[] nearest = new Light[MostCarried];
		private static readonly float[] nearestAt = new float[MostCarried];
		private static readonly float[] carriedTexels = new float[MostCarried * 2 * 4];
		private static Texture2D bytes, floats, halves, carried;
		private static DungeonLamps shown;
		private static int shownVersion;
		private static DungeonLamps hazeOf;
		private static Vector4 haze, deep, deepColour;
		private static float hazeTime;
		/// <summary>How light it is round the camera, for the haze: what is lit more has brighter haze before it.</summary>
		private static float hazeLight;
		private static bool hooked;

		/// <summary>
		/// Whether the render pipeline draws lights besides the sun: then a carried torch is one of them, and is not drawn here a
		/// second time. Answered by the client's part of the module, which knows the pipeline.
		/// </summary>
		public static System.Func<bool> PipelineDrawsLights;

		/// <summary>The dungeon whose light the shaders have now.</summary>
		public static DungeonLamps Shown => shown;

		/// <summary>The seconds a film being made in the editor is at, so that its fires burn from picture to picture; negative without one.</summary>
		public static float FilmClock { get; set; } = -1f;

		/// <summary>Seconds of the fires' clock, as the shaders have it.</summary>
		public static float Now => FilmClock >= 0f ? Mathf.Repeat(FilmClock, ClockWraps) : Application.isPlaying ? Mathf.Repeat((float)(Time.timeAsDouble % ClockWraps), ClockWraps) : 0f;

		// ── What stands ───────────────────────────────────────────────

		internal static void Add(DungeonLamps lamps)
		{
			if (!standing.Contains(lamps))
			{
				standing.Add(lamps);
			}
			Hook();
		}

		internal static void Remove(DungeonLamps lamps)
		{
			standing.Remove(lamps);
			if (shown == lamps || standing.Count == 0)
			{
				Clear();
			}
			if (hazeOf == lamps)
			{
				hazeOf = null;
			}
		}

		/// <summary>
		/// Offers a light that is cast or carried and is not a torch in a hand (<see cref="HeldLight"/> is found by itself): on a
		/// quality that draws no lights the nearest ones light the dungeon all the same. Take it back with <see cref="Withdraw"/>.
		/// </summary>
		public static void Offer(Light light)
		{
			if (light != null && !cast.Contains(light))
			{
				cast.Add(light);
			}
		}

		public static void Withdraw(Light light) => cast.Remove(light);

		// ── No dungeon ────────────────────────────────────────────────

#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
		private static void WithTheEditor() => UnityEditor.EditorApplication.delayCall += Clear;
#endif

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void WithTheGame()
		{
			standing.Clear();
			cast.Clear();
			hazeOf = null;
			Clear();
		}

		/// <summary>Tells the shaders that no dungeon stands: one black texel for each texture, and a size of nothing.</summary>
		public static void Clear()
		{
			if (bytes == null)
			{
				bytes = Texel(TextureFormat.RGBA32);
				floats = Texel(TextureFormat.RGBAFloat);
				halves = Texel(TextureFormat.RGBAHalf);
			}
			shown = null;
			Shader.SetGlobalTexture(LightsId, floats);
			Shader.SetGlobalTexture(ListsId, bytes);
			Shader.SetGlobalTexture(GridId, halves);
			Shader.SetGlobalTexture(CarriedId, floats);
			Shader.SetGlobalMatrix(ToGridId, Matrix4x4.identity);
			Shader.SetGlobalVector(SizeId, Vector4.zero);
			Shader.SetGlobalVector(TilesId, new Vector4(1f, 1f, 0f, 0f));
			Shader.SetGlobalVector(NowId, new Vector4(0f, 1f, 0f, 0f));
			Shader.SetGlobalVector(HazeId, Vector4.zero);
			Shader.SetGlobalVector(DeepId, Vector4.zero);
			Shader.SetGlobalVector(DeepColourId, Vector4.zero);
		}

		private static Texture2D Texel(TextureFormat format)
		{
			var texel = new Texture2D(1, 1, format, false, true) { name = "No Dungeon", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
			// A half is two bytes, a float four, a colour four bytes in all: the largest of them of zeros fills any.
			texel.SetPixelData(new byte[format == TextureFormat.RGBAFloat ? 16 : format == TextureFormat.RGBAHalf ? 8 : 4], 0);
			texel.Apply(false, true);
			return texel;
		}

		// ── Every camera ──────────────────────────────────────────────

		private static void Hook()
		{
			if (!hooked)
			{
				hooked = true;
				RenderPipelineManager.beginCameraRendering += OnCamera;
			}
		}

		private static void OnCamera(ScriptableRenderContext context, Camera camera)
		{
			if (standing.Count == 0)
			{
				return;
			}
			// A material's or a prefab's preview is in no dungeon, wherever its little scene happens to be.
			DungeonLamps lamps = camera.cameraType == CameraType.Preview ? null : Nearest(camera.transform.position);
			if (lamps == null)
			{
				if (shown != null)
				{
					Clear();
				}
				return;
			}
			if (shown != lamps || shownVersion != lamps.Version)
			{
				shown = lamps;
				shownVersion = lamps.Version;
				Shader.SetGlobalTexture(LightsId, lamps.LightTable != null ? lamps.LightTable : floats);
				Shader.SetGlobalTexture(ListsId, lamps.Lists != null ? lamps.Lists : bytes);
				Shader.SetGlobalTexture(GridId, lamps.Grid != null ? lamps.Grid : halves);
				Shader.SetGlobalVector(TilesId, lamps.Grid != null ? new Vector4(1f / lamps.Grid.width, 1f / lamps.Grid.height, 0f, 0f) : new Vector4(1f, 1f, 0f, 0f));
			}
			Vector3Int size = lamps.Size;
			Shader.SetGlobalMatrix(ToGridId, lamps.ToGrid);
			Shader.SetGlobalVector(SizeId, new Vector4(size.x, size.y, size.z, lamps.Ready ? 1f : 0.5f));
			Vector3 eye = lamps.ToGrid.MultiplyPoint3x4(camera.transform.position);
			int drawn = lamps.Ready && PipelineDrawsLights != null && !PipelineDrawsLights() ? Carry(lamps, eye) : 0;
			Vector4 air = HazeAt(lamps, eye, camera.cameraType == CameraType.Game && Application.isPlaying);
			Shader.SetGlobalVector(NowId, new Vector4(Now, lamps.Scale, drawn, air.w));
			Shader.SetGlobalVector(HazeId, new Vector4(air.x, air.y, air.z, hazeLight));
			Shader.SetGlobalVector(DeepId, deep);
			Shader.SetGlobalVector(DeepColourId, deepColour);
			if (lamps.Ready)
			{
				DungeonAirDrawer.Draw(lamps, camera, eye);
			}
		}

		private static DungeonLamps Nearest(Vector3 eye)
		{
			DungeonLamps best = null;
			float least = float.MaxValue;
			for (int i = 0; i < standing.Count; i++)
			{
				float distance = standing[i].SqrDistance(eye);
				if (distance < least)
				{
					least = distance;
					best = standing[i];
				}
			}
			return best;
		}

		// ── Carried lights ────────────────────────────────────────────

		private static int Carry(DungeonLamps lamps, Vector3 eye)
		{
			int count = 0;
#if !UNITY_SERVER
			IReadOnlyList<HeldLight> held = HeldLight.All;
			for (int i = 0; i < held.Count; i++)
			{
				HeldLight torch = held[i];
				if (torch != null && torch.Lit && torch.Source != null)
				{
					Rank(torch.Source, lamps, eye, ref count);
				}
			}
#endif
			for (int i = cast.Count - 1; i >= 0; i--)
			{
				if (cast[i] == null)
				{
					cast.RemoveAt(i);
				}
				else if (cast[i].isActiveAndEnabled)
				{
					Rank(cast[i], lamps, eye, ref count);
				}
			}
			if (count == 0)
			{
				return 0;
			}
			for (int i = 0; i < count; i++)
			{
				Light light = nearest[i];
				nearest[i] = null;
				Vector3 at = lamps.ToGrid.MultiplyPoint3x4(light.transform.position);
				Color colour = light.color.linear * light.intensity;
				int a = i * 4, b = a + MostCarried * 4;
				carriedTexels[a] = at.x;
				carriedTexels[a + 1] = at.y;
				carriedTexels[a + 2] = at.z;
				carriedTexels[a + 3] = light.range;
				carriedTexels[b] = colour.r;
				carriedTexels[b + 1] = colour.g;
				carriedTexels[b + 2] = colour.b;
			}
			if (carried == null)
			{
				carried = new Texture2D(MostCarried, 2, TextureFormat.RGBAFloat, false, true) { name = "Dungeon Carried Lights", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
			}
			carried.SetPixelData(carriedTexels, 0);
			carried.Apply(false, false);
			Shader.SetGlobalTexture(CarriedId, carried);
			return count;
		}

		/// <summary>Puts a light among the nearest, those that reach nothing near the camera left out.</summary>
		private static void Rank(Light light, DungeonLamps lamps, Vector3 eye, ref int count)
		{
			float distance = (lamps.ToGrid.MultiplyPoint3x4(light.transform.position) - eye).sqrMagnitude;
			if (distance * lamps.Scale * lamps.Scale > 60f * 60f || count == MostCarried && distance >= nearestAt[count - 1])
			{
				return;
			}
			int at = count < MostCarried ? count++ : count - 1;
			for (; at > 0 && nearestAt[at - 1] > distance; at--)
			{
				nearestAt[at] = nearestAt[at - 1];
				nearest[at] = nearest[at - 1];
			}
			nearestAt[at] = distance;
			nearest[at] = light;
		}

		// ── The haze ──────────────────────────────────────────────────

		/// <summary>The haze round the camera: its lit colour, and in w how much of a view it takes a metre.</summary>
		private static Vector4 HazeAt(DungeonLamps lamps, Vector3 eye, bool eases)
		{
			Vector4 wanted = Vector4.zero;
			float bright = 0f;
			AreaSurface area = null;
			if (lamps.Ready && lamps.AirAt(eye, out DungeonAir air, out Vector4 light))
			{
				// Lit by what lights the room, and by the sky where there is some.
				// One sees farther in a place built for giants, or its murk would hide what stands across the hall.
				Color sky = Shader.GetGlobalColor(AmbientSkyId), own = air.Haze.linear;
				float fires = 1.3f * ByDay(sky, light.w);
				wanted = new Vector4(own.r * (light.x * fires + sky.r * light.w), own.g * (light.y * fires + sky.g * light.w), own.b * (light.z * fires + sky.b * light.w), air.HazeMetres > 0f ? 1f / (air.HazeMetres * lamps.Scale) : 0f);
				bright = (0.2126f * light.x + 0.7152f * light.y + 0.0722f * light.z) * fires / 1.3f;
				area = lamps.AreaHere;
			}
			DeepAt(area, lamps.Scale, eases && hazeOf == lamps ? 1f - Mathf.Exp(-HazeEases * Mathf.Clamp(Time.unscaledTime - hazeTime, 0f, 0.5f)) : 1f);
			if (!eases)
			{
				hazeLight = bright;
				return wanted;
			}
			if (wanted.w <= 0f && haze.w > 0f)
			{
				// Thins out in the colour it had.
				wanted = new Vector4(haze.x, haze.y, haze.z, 0f);
			}
			if (hazeOf != lamps)
			{
				hazeOf = lamps;
				haze = wanted;
				hazeLight = bright;
			}
			float now = Time.unscaledTime, share = 1f - Mathf.Exp(-HazeEases * Mathf.Clamp(now - hazeTime, 0f, 0.5f));
			haze = Vector4.Lerp(haze, wanted, share);
			hazeLight = Mathf.Lerp(hazeLight, bright, share);
			hazeTime = now;
			return haze;
		}

		/// <summary>The mist that lies over the bottom of the great area the camera is in, and the heat that trembles there: thick at the surface, thinner by the metre over it.</summary>
		private static void DeepAt(AreaSurface area, float scale, float share)
		{
			Vector4 wanted = new Vector4(deep.x, deep.y, 0f, 0f), colour = deepColour;
			if (area != null)
			{
				AreaAir air = area.Design.Air;
				// The higher the place, the higher what rises from its bottom stands, and the thinner it is spread.
				float more = Mathf.Clamp((area.Top - area.Bottom + 1) * DungeonPlan.StoreyHeight / 32f, 1f, 9f);
				wanted = new Vector4(area.Height, 1f / Mathf.Max(0.5f, air.High * more), air.Thick * 0.14f / (scale * Mathf.Sqrt(more)), air.Heat);
				colour = new Vector4(air.Mist.r, air.Mist.g, air.Mist.b, 0f);
				if (deep.z <= 0f && deep.w <= 0f)
				{
					deep = new Vector4(wanted.x, wanted.y, 0f, 0f);
					deepColour = colour;
				}
			}
			deep = Vector4.Lerp(deep, wanted, share);
			deepColour = Vector4.Lerp(deepColour, colour, share);
		}

		/// <summary>The part of the fires' light that is seen where this much of the sky is open. FishDungeonField.hlsl's FishDungeonByDay.</summary>
		private static float ByDay(Color sky, float open)
		{
			Vector4 beam = Shader.GetGlobalVector(MainLightId);
			open = Mathf.Clamp01(open);
			float light = ((sky.r + beam.x * 0.18f) * 0.2126f + (sky.g + beam.y * 0.18f) * 0.7152f + (sky.b + beam.z * 0.18f) * 0.0722f) * open * (2f - open) * 4f;
			return 1f / (1f + light * light);
		}
	}
}
#endif
