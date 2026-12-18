using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace FishMMO.Client
{
	/// <summary>
	/// Where cloud cannot be, on two coarse grids round the camera, so the march crosses empty air in one go and lands
	/// on the edge of the box of cells it vouches for (FishCloudGridClear in FishCloudVolume.hlsl).
	/// </summary>
	/// <remarks>
	/// The march walks a band's empty air in steps held to half the thinnest cloud in the sky, a share of the thinnest
	/// that can stand at the height, and half the way to the last sample's nearest outermost water: rays across a broken
	/// sky's gaps take dozens of steps, each a field look-up and a density read, to find nothing. A box of cells none of
	/// which can hold cloud is crossed in one iteration with no read at all.
	///
	/// Two grids of boxes: a fine one round the camera (<see cref="NearHalfMetres"/>) and a coarse one to the far plane.
	/// Each cell is marked by the CloudDistanceGrid pass, which asks every band, as the density does, for the most cover,
	/// lowest base and highest top its field gives near the cell, and the shape volume for the most body any read in the
	/// cell can return (the CloudShapeMax table, drawn once a shape volume): a cell is empty only when even that much
	/// cloud stays outside its edge ramp and its eddies' reach, and outside the rain haze under a wet base. Three
	/// CloudDistanceSpread draws, one an axis, then give each cell how many cells out (the largest of the three
	/// distances) the nearest one that may hold cloud is. Built a band of slices a frame into a back buffer, the spread
	/// one axis a frame, and swapped in whole; the cloud's drift over the time a grid is in use is allowed for in the
	/// marks (<see cref="UseSeconds"/>), and a grid older than that is no longer read.
	/// </remarks>
	public sealed class CloudDistanceGrid
	{
		/// <summary>The grid's GPU time, as a marker the profiler's GPU module and ScenePerfProbe see.</summary>
		private static readonly CustomSampler GpuSample = CustomSampler.Create("Cloud Distance Grid", true);

		/// <summary>Off: no grid is built or read, whatever the profile says (the probe's A/B).</summary>
		public static bool Enabled = true;
		/// <summary>Cells along a side of each slice.</summary>
		public const int Cells = 128;
		/// <summary>Slices through the cloud shell.</summary>
		public const int Slices = 32;
		/// <summary>Slices along a row of the texture.</summary>
		public const int TilesAcross = 8;
		/// <summary>Slices drawn a frame while a grid's first build is under way.</summary>
		public const int FirstSlicesPerFrame = 4;
		/// <summary>Seconds a whole rebuild of each grid takes once it is up: slices are drawn as time owes them.</summary>
		public static float BuildSeconds = 2f;
		/// <summary>Half the near grid's side (m): cells of 125 m.</summary>
		public const float NearHalfMetres = 8000f;
		/// <summary>The far grid reaches this far past the camera's far plane.</summary>
		public const float MarginMetres = 3500f;
		/// <summary>And no farther than this, however far the camera sees.</summary>
		public const float MaxReachMetres = 40000f;

		/// <summary>
		/// The longest a grid is read for after its build began (s): one build to draw it and one more while the next is
		/// drawn, and a second for a slow frame. The marks allow for the cloud's drift over this long.
		/// </summary>
		public static float UseSeconds => 2f * Mathf.Max(0.25f, BuildSeconds) + 1f;

		private static readonly int GridNearId = Shader.PropertyToID("_FishCloudGridNear");
		private static readonly int GridFarId = Shader.PropertyToID("_FishCloudGridFar");
		private static readonly int GridAId = Shader.PropertyToID("_FishCloudGridA");
		private static readonly int GridBId = Shader.PropertyToID("_FishCloudGridB");
		private static readonly int GridCId = Shader.PropertyToID("_FishCloudGridC");
		private static readonly int BuildAId = Shader.PropertyToID("_FishCloudGridBuildA");
		private static readonly int BuildBId = Shader.PropertyToID("_FishCloudGridBuildB");
		private static readonly int BuildCId = Shader.PropertyToID("_FishCloudGridBuildC");
		private static readonly int BuildDId = Shader.PropertyToID("_FishCloudGridBuildD");
		private static readonly int SpreadId = Shader.PropertyToID("_FishCloudGridSpread");
		private static readonly int SourceId = Shader.PropertyToID("_FishCloudGridSource");
		private static readonly int ShapeMaxId = Shader.PropertyToID("_FishCloudShapeMax");
		private static readonly int ShapeMaxInfoId = Shader.PropertyToID("_FishCloudShapeMaxInfo");
		private static readonly int ShapeMaxBuildId = Shader.PropertyToID("_FishCloudShapeMaxBuild");

		private static int Rows => (Slices + TilesAcross - 1) / TilesAcross;

		/// <summary>One grid: its published texture, the one being built and the spread's two between them.</summary>
		private sealed class Cascade
		{
			public RenderTexture Front;
			public RenderTexture Back;
			public RenderTexture SpreadA;
			public RenderTexture SpreadB;
			/// <summary>The next slice to mark; Slices + k while the spread's axis k is drawn; −1 between builds.</summary>
			public int Part = -1;
			public float Owed;
			public Vector4 BuildA;
			public Vector4 BuildB;
			public float BuildBegan;
			public bool Published;
			public Vector4 PublishedA;
			public Vector4 PublishedB;
			public float PublishedBegan;
		}

		private readonly Cascade[] cascades = { new Cascade(), new Cascade() };
		private readonly Vector4[] gridA = new Vector4[2];
		private readonly Vector4[] gridB = new Vector4[2];
		private CommandBuffer commands;
		private RenderTexture shapeMax;
		private Texture shapeMaxFor;
		private bool anyPublished;

		// The passes' indices, looked up by name once for a material and its shader (FindPass compares strings).
		private Material passOf;
		private Shader passShader;
		private int passCount = -1;
		private int markPass = -1;
		private int spreadPass = -1;
		private int shapeMaxPass = -1;

		private void FindPasses(Material cloudMaterial)
		{
			if (cloudMaterial == null)
			{
				markPass = spreadPass = shapeMaxPass = -1;
				return;
			}
			Shader shader = cloudMaterial.shader;
			int count = cloudMaterial.passCount;
			if (cloudMaterial != passOf || shader != passShader || count != passCount)
			{
				passOf = cloudMaterial;
				passShader = shader;
				passCount = count;
				markPass = cloudMaterial.FindPass("CloudDistanceGrid");
				spreadPass = cloudMaterial.FindPass("CloudDistanceSpread");
				shapeMaxPass = cloudMaterial.FindPass("CloudShapeMax");
			}
		}

		/// <summary>
		/// Draws the next part of each grid round the viewer, and swaps a grid in when its last part is drawn.
		/// </summary>
		/// <param name="shape">The shape volume the density reads (_FishCloudShape).</param>
		/// <param name="far">The camera's far plane: the far grid covers it.</param>
		/// <param name="bottom">The cloud shell's floor (m, height on the curved world).</param>
		/// <param name="top">Its top (m).</param>
		/// <param name="steps">The march's steps (the tier's), for how wide the edges it draws can be.</param>
		/// <param name="enabled">The profile's switch and whether there are clouds to draw.</param>
		public void Update(Material cloudMaterial, Texture3D shape, Vector3 viewer, float far, float bottom, float top, int steps, bool enabled)
		{
			FindPasses(cloudMaterial);
			if (!Enabled || !enabled || markPass < 0 || spreadPass < 0 || shapeMaxPass < 0 || shape == null || !(top > bottom))
			{
				Clear();
				return;
			}
			commands = commands ?? new CommandBuffer { name = "Cloud Distance Grid" };
			commands.Clear();
			commands.BeginSample(GpuSample);
			bool drew = false;
			if (shapeMax == null || shapeMaxFor != shape)
			{
				DrawShapeMax(cloudMaterial, shape);
				drew = true;
			}
			float now = Time.unscaledTime;
			float farHalf = Mathf.Min(Mathf.Max(far, 1000f), MaxReachMetres) + MarginMetres;
			for (int k = 0; k < cascades.Length; k++)
			{
				Cascade grid = cascades[k];
				// A grid read past the time its marks allow for is no longer vouched for.
				if (grid.Published && now - grid.PublishedBegan > UseSeconds)
				{
					grid.Published = false;
				}
				drew |= Step(grid, cloudMaterial, viewer, k == 0 ? NearHalfMetres : Mathf.Max(NearHalfMetres, farHalf), bottom, top, steps, now);
			}
			commands.EndSample(GpuSample);
			if (drew)
			{
				Graphics.ExecuteCommandBuffer(commands);
			}
			Publish();
		}

		/// <summary>The next part of one grid's build, into the command buffer; whether anything was drawn.</summary>
		private bool Step(Cascade grid, Material cloudMaterial, Vector3 viewer, float half, float bottom, float top, int steps, float now)
		{
			if (grid.Front == null)
			{
				GraphicsFormat format = GraphicsFormat.R16_SFloat;
				if (!SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render))
				{
					format = GraphicsFormat.R16G16B16A16_SFloat;
				}
				int width = TilesAcross * Cells, height = Rows * Cells;
				grid.Front = Create(width, height, format, "Cloud Distance Grid");
				grid.Back = Create(width, height, format, "Cloud Distance Grid (marking)");
				grid.SpreadA = Create(width, height, format, "Cloud Distance Grid (spread)");
				grid.SpreadB = Create(width, height, format, "Cloud Distance Grid (spread)");
				grid.Part = -1;
			}
			if (grid.Part < 0)
			{
				// A new build: round where the viewer is now, snapped to a cell so a still camera keeps its grid, and
				// through the shell as it stands now.
				float cell = 2f * half / Cells;
				float x = Mathf.Round(viewer.x / cell) * cell - half;
				float z = Mathf.Round(viewer.z / cell) * cell - half;
				grid.BuildA = new Vector4(x, z, cell, Cells);
				grid.BuildB = new Vector4(bottom, (top - bottom) / Slices, Slices, TilesAcross);
				grid.BuildBegan = now;
				grid.Part = 0;
				grid.Owed = 0f;
			}
			if (grid.Part < Slices)
			{
				grid.Owed += BuildSeconds > 0f ? Slices * Mathf.Min(Time.unscaledDeltaTime, 0.25f) / BuildSeconds : 0f;
				int count = Mathf.Min(Slices - grid.Part, BuildSeconds <= 0f ? FirstSlicesPerFrame : grid.Published ? (int)grid.Owed : Mathf.Max(FirstSlicesPerFrame, (int)grid.Owed));
				if (count <= 0)
				{
					return false;
				}
				grid.Owed = Mathf.Max(0f, grid.Owed - count);
				commands.SetRenderTarget(grid.Back);
				commands.SetGlobalVector(BuildAId, grid.BuildA);
				commands.SetGlobalVector(BuildBId, grid.BuildB);
				commands.SetGlobalVector(BuildCId, new Vector4(viewer.x, viewer.y, viewer.z, UseSeconds));
				commands.SetGlobalVector(BuildDId, new Vector4(Mathf.Max(1, steps), 0f, 0f, 0f));
				for (int k = 0; k < count; k++)
				{
					int slice = grid.Part + k;
					commands.SetViewport(new Rect(slice % TilesAcross * Cells, slice / TilesAcross * Cells, Cells, Cells));
					commands.DrawProcedural(Matrix4x4.identity, cloudMaterial, markPass, MeshTopology.Triangles, 3);
				}
				grid.Part += count;
				return true;
			}
			// The spread, one axis a frame: the marks into A along x, A into B along z, B back into the marks' texture
			// along the slices, which is then swapped in.
			int axis = grid.Part - Slices;
			RenderTexture source = axis == 0 ? grid.Back : axis == 1 ? grid.SpreadA : grid.SpreadB;
			RenderTexture target = axis == 0 ? grid.SpreadA : axis == 1 ? grid.SpreadB : grid.Back;
			commands.SetRenderTarget(target);
			commands.SetGlobalTexture(SourceId, source);
			commands.SetGlobalVector(SpreadId, new Vector4(axis, Cells, Slices, TilesAcross));
			commands.DrawProcedural(Matrix4x4.identity, cloudMaterial, spreadPass, MeshTopology.Triangles, 3);
			grid.Part++;
			if (axis == 2)
			{
				(grid.Front, grid.Back) = (grid.Back, grid.Front);
				grid.Published = true;
				grid.PublishedA = grid.BuildA;
				grid.PublishedB = grid.BuildB;
				grid.PublishedBegan = grid.BuildBegan;
				grid.Part = -1;
			}
			return true;
		}

		/// <summary>The shape volume's largest body, block by block (the CloudShapeMax pass), once a shape volume.</summary>
		private void DrawShapeMax(Material cloudMaterial, Texture3D shape)
		{
			int texels = Mathf.Max(4, shape.width);
			int blocks = Mathf.Max(1, texels / 4);
			int rows = (blocks + TilesAcross - 1) / TilesAcross;
			Release(ref shapeMax);
			GraphicsFormat format = GraphicsFormat.R16_SFloat;
			if (!SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render))
			{
				format = GraphicsFormat.R16G16B16A16_SFloat;
			}
			shapeMax = Create(TilesAcross * blocks, rows * blocks, format, "Cloud Shape Max");
			shapeMaxFor = shape;
			commands.SetRenderTarget(shapeMax);
			commands.SetGlobalTexture("_FishCloudShape", shape);
			commands.SetGlobalVector(ShapeMaxBuildId, new Vector4(texels, blocks, TilesAcross, 0f));
			commands.DrawProcedural(Matrix4x4.identity, cloudMaterial, shapeMaxPass, MeshTopology.Triangles, 3);
			commands.SetGlobalTexture(ShapeMaxId, shapeMax);
			commands.SetGlobalVector(ShapeMaxInfoId, new Vector4(texels, blocks, TilesAcross, 1f));
		}

		/// <summary>The grids that are vouched for, as the march reads them.</summary>
		private void Publish()
		{
			bool near = cascades[0].Published, far = cascades[1].Published;
			if (!near && !far && !anyPublished)
			{
				return;
			}
			for (int k = 0; k < cascades.Length; k++)
			{
				gridA[k] = cascades[k].PublishedA;
				gridB[k] = cascades[k].PublishedB;
			}
			if (near)
			{
				Shader.SetGlobalTexture(GridNearId, cascades[0].Front);
			}
			if (far)
			{
				Shader.SetGlobalTexture(GridFarId, cascades[1].Front);
			}
			Shader.SetGlobalVectorArray(GridAId, gridA);
			Shader.SetGlobalVectorArray(GridBId, gridB);
			Shader.SetGlobalVector(GridCId, new Vector4(near ? 1f : 0f, far ? 1f : 0f, 0f, 0f));
			anyPublished = near || far;
		}

		/// <summary>No grid: the march walks the empty air as it did. The next build starts afresh.</summary>
		public void Clear()
		{
			foreach (Cascade grid in cascades)
			{
				grid.Published = false;
				grid.Part = -1;
			}
			if (anyPublished)
			{
				Shader.SetGlobalVector(GridCId, Vector4.zero);
				anyPublished = false;
			}
		}

		public void Dispose()
		{
			Clear();
			foreach (Cascade grid in cascades)
			{
				Release(ref grid.Front);
				Release(ref grid.Back);
				Release(ref grid.SpreadA);
				Release(ref grid.SpreadB);
			}
			Release(ref shapeMax);
			shapeMaxFor = null;
			Shader.SetGlobalVector(ShapeMaxInfoId, Vector4.zero);
			commands?.Release();
			commands = null;
		}

		private static RenderTexture Create(int width, int height, GraphicsFormat format, string name)
		{
			var texture = new RenderTexture(width, height, 0, format)
			{
				name = name,
				wrapMode = TextureWrapMode.Clamp,
				filterMode = FilterMode.Point,
				useMipMap = false,
				hideFlags = HideFlags.DontSave,
			};
			texture.Create();
			return texture;
		}

		private static void Release(ref RenderTexture texture)
		{
			if (texture == null)
			{
				return;
			}
			texture.Release();
			if (Application.isPlaying) Object.Destroy(texture); else Object.DestroyImmediate(texture);
			texture = null;
		}
	}
}
