#if !UNITY_SERVER
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace FishMMO.Client
{
	/// <summary>
	/// Stand-ins of the real kind for the globals the terrain renderer's BatchRendererGroup twins read, bound for the length of
	/// the WebGPU graphics-state warm-up where nothing is bound yet, so the twins' warmed pipelines are the ones their draws use.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why.</b> The web backend lays a pipeline out from what is bound when it creates it. A global still unbound when the
	/// warm-up creates a state is laid out from the shader alone (unfilterable, or read-write for a buffer), where the draw,
	/// with the real resource bound, lays it out filterable or read-only: a different pipeline, built again at the first draw
	/// (about 250 ms each in the browser's GPU process, behind the loading screen), or one the browser refuses outright. With
	/// a stand-in of the real kind bound, the warm-up and the draw describe the same layout.
	/// </para>
	/// <para>
	/// <b>Only where nothing is bound, and only for the warm-up.</b> A global its owner has already bound is left as it is;
	/// each stand-in bound here is taken off again when the warm-up ends, unless its owner has bound the real one meanwhile.
	/// A draw therefore sees exactly what it saw before. A global left unbound by its owner draws with the engine's default,
	/// a filterable float texture: the stand-ins' kind, so even that draw finds the warmed pipeline.
	/// </para>
	/// <para>
	/// <b>Not listed:</b> the globals their owners bind with a stand-in of their own from start-up (the ground heights, the
	/// sky occlusion map and its point sampler, the rock list, slots and field) and the light table, made here when missing.
	/// </para>
	/// </remarks>
	public static class WarmupStandIns
	{
		/// <summary>The kind of resource a global is laid out as when its real one is bound.</summary>
		public enum Kind
		{
			/// <summary>A 2D float texture that can be filtered (sampled through a filtering sampler).</summary>
			Float2D,
			/// <summary>A 2D array of float texels that can be filtered.</summary>
			Float2DArray,
			/// <summary>A 2D array of unsigned integer texels (read with a load, never filtered).</summary>
			UInt2DArray,
		}

		/// <summary>One global and the kind its real resource is.</summary>
		public readonly struct Global
		{
			public readonly string Name;
			public readonly Kind Kind;

			public Global(string name, Kind kind)
			{
				Name = name;
				Kind = kind;
			}
		}

		/// <summary>
		/// The textures the twins read that their owners bind only once their feature starts, with the kind of the real one:
		/// taken from the bind-group layouts of the twins' pipelines as their draws create them.
		/// </summary>
		public static readonly Global[] Globals =
		{
			new Global("_MainLightCookieTexture", Kind.Float2D),
			new Global("_AdditionalLightsCookieAtlasTexture", Kind.Float2D),
			new Global("_FishCoverTex", Kind.Float2D),
			new Global("_FishSnowFieldTex", Kind.Float2D),
			new Global("_FishSnowDepthTex", Kind.Float2D),
			new Global("_FishTrailTex", Kind.Float2D),
			new Global("_FishChannelFlow", Kind.Float2D),
			new Global("_FishGroundColour", Kind.Float2D),
			new Global("_FishGroundNormal", Kind.Float2D),
			new Global("_FishGroundLayerTable", Kind.Float2D),
			new Global("_FishGroundIndex", Kind.UInt2DArray),
			new Global("_FishGroundAlbedo", Kind.Float2DArray),
			new Global("_FishGroundNormals", Kind.Float2DArray),
			new Global("_FishGroundMasks", Kind.Float2DArray),
			new Global("_FishLookColour", Kind.Float2DArray),
			new Global("_FishLookNormal", Kind.Float2DArray),
			new Global("_FishLookMask", Kind.Float2DArray),
			new Global("_FishLookTable", Kind.Float2D),
			new Global("_FishVegTable", Kind.Float2D),
			new Global("_FishFloraBiomes", Kind.Float2D),
			new Global("_FishFloraPalette", Kind.Float2D),
			new Global("_FishShadeNear", Kind.Float2D),
			new Global("_FishShadeFar", Kind.Float2D),
			new Global("_FishMistGround", Kind.Float2D),
			new Global("_FishCaveEnclosure", Kind.Float2D),
			new Global("_FishMossAlbedo", Kind.Float2D),
			new Global("_FishMossNormal", Kind.Float2D),
		};

		private static Texture2D float2D;
		private static Texture2DArray float2DArray;
		private static RenderTexture uint2DArray;
		private static readonly List<int> bound = new List<int>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			bound.Clear();
		}

		/// <summary>The globals bound with a stand-in now (taken off by <see cref="TakeOff"/>).</summary>
		public static int BoundCount => bound.Count;

		/// <summary>
		/// Binds a stand-in for each of <see cref="Globals"/> nothing is bound to, and makes the light table if it is missing;
		/// the number of stand-ins bound. Call before the warm-up's first state.
		/// </summary>
		public static int PutOn()
		{
			if (AdditionalLightTable.Needed)
			{
				// Made and bound on first use; a draw before any gather reads no light. Read-only storage, as the draw lays it out.
				_ = AdditionalLightTable.Table;
			}
			for (int i = 0; i < Globals.Length; i++)
			{
				int id = Shader.PropertyToID(Globals[i].Name);
				if (Shader.GetGlobalTexture(id) != null || bound.Contains(id))
				{
					continue;
				}
				Shader.SetGlobalTexture(id, StandIn(Globals[i].Kind));
				bound.Add(id);
			}
			return bound.Count;
		}

		/// <summary>
		/// Takes off every stand-in <see cref="PutOn"/> bound that is still bound, leaving the global as unbound as it was; a
		/// global whose owner has bound the real one meanwhile is left with it. The number taken off.
		/// </summary>
		public static int TakeOff()
		{
			int taken = 0;
			for (int i = 0; i < bound.Count; i++)
			{
				Texture now = Shader.GetGlobalTexture(bound[i]);
				if (now != null && IsStandIn(now))
				{
					Shader.SetGlobalTexture(bound[i], (Texture)null);
					taken++;
				}
			}
			bound.Clear();
			return taken;
		}

		/// <summary>Whether <paramref name="texture"/> is one of the stand-ins.</summary>
		public static bool IsStandIn(Texture texture)
		{
			return texture != null && (ReferenceEquals(texture, float2D) || ReferenceEquals(texture, float2DArray) || ReferenceEquals(texture, uint2DArray));
		}

		/// <summary>The stand-in for <paramref name="kind"/>: one texel, nothing in it, made once.</summary>
		public static Texture StandIn(Kind kind)
		{
			switch (kind)
			{
				case Kind.Float2DArray:
					if (float2DArray == null)
					{
						float2DArray = new Texture2DArray(1, 1, 1, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.None)
						{
							name = "Warm-up stand-in (float array)",
							filterMode = FilterMode.Bilinear,
							wrapMode = TextureWrapMode.Clamp,
							hideFlags = HideFlags.DontSave,
						};
						float2DArray.SetPixels32(new Color32[1], 0, 0);
						float2DArray.Apply(false, true);
					}
					return float2DArray;
				case Kind.UInt2DArray:
					if (uint2DArray == null || !uint2DArray.IsCreated())
					{
						// Made as the ground index itself is (a render texture array of its format, point-filtered): an
						// integer texture array of that format cannot be made as a Texture2DArray everywhere.
						uint2DArray = FishMMO.Shared.TerrainIndexMapBaker.Create(1, 1, 1, "Warm-up stand-in (uint array)", array: true);
					}
					return uint2DArray;
				default:
					if (float2D == null)
					{
						float2D = new Texture2D(1, 1, TextureFormat.RGBA32, false, true)
						{
							name = "Warm-up stand-in (float)",
							filterMode = FilterMode.Bilinear,
							wrapMode = TextureWrapMode.Clamp,
							hideFlags = HideFlags.DontSave,
						};
						float2D.SetPixel(0, 0, Color.clear);
						float2D.Apply(false, true);
					}
					return float2D;
			}
		}
	}
}
#endif
