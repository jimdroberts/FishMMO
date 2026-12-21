using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// What the client holds in GPU memory, as rows in the log: every loaded texture, render target and mesh, sized from
	/// its real format, dimensions, mips, slices and samples, then totalled by kind, by format and by name family, with
	/// the largest items listed. Logged 15, 45 and 90 s after a world scene loads (the biome art arrives in between).
	/// Search the log (the browser console on the web) for "[GPU census]". Each is followed by a "[Heap census]": what
	/// the program's own memory (the wasm heap on the web) holds, by Unity's release-build memory counters, CPU copies of
	/// meshes and textures, terrain data and loaded asset bundles (<see cref="HeapReport"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Off unless asked for, because it walks every loaded object: add <c>?gpumem</c> to the page URL on the web, pass
	/// <c>-gpumem</c> to a player, or set <c>FISHMMO_GPU_CENSUS=1</c>. A release build needs no development flag: the
	/// sizes are computed, not read from the profiler (which reports nothing outside development builds).
	/// </para>
	/// <para>
	/// What it cannot see: GraphicsBuffers and ComputeBuffers (Unity has no way to list them), the render pipeline's
	/// transient targets, and the browser's own overhead. Compare its total with the GPU process's real use (nvidia-smi);
	/// the gap is those. On the web it also logs the WebGPU device's features: without <c>texture-compression-bc</c>,
	/// Unity expands every DXT/BC texture to RGBA on upload, which the "by format" row then shows.
	/// </para>
	/// </remarks>
	public sealed class GpuMemoryCensus : MonoBehaviour
	{
		private static readonly float[] AfterWorldLoad = { 15f, 45f, 90f };
		private const int LargestShown = 30;
		private const int FamiliesShown = 25;
		private const int FormatsShown = 15;

		private static GpuMemoryCensus instance;
		private readonly List<(float At, string Reason)> due = new List<(float, string)>();

		/// <summary>True when this run asked for the census (URL, command line or environment).</summary>
		public static bool Enabled
		{
			get
			{
				if (Environment.GetEnvironmentVariable("FISHMMO_GPU_CENSUS") == "1")
				{
					return true;
				}
				foreach (string arg in Environment.GetCommandLineArgs())
				{
					if (string.Equals(arg, "-gpumem", StringComparison.OrdinalIgnoreCase))
					{
						return true;
					}
				}
				string url = Application.absoluteURL;
				return !string.IsNullOrEmpty(url) && url.IndexOf("gpumem", StringComparison.OrdinalIgnoreCase) >= 0;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Hook()
		{
			if (instance != null || !Application.isPlaying || !Enabled)
			{
				return;
			}
			var host = new GameObject("GPU Memory Census") { hideFlags = HideFlags.HideAndDontSave };
			DontDestroyOnLoad(host);
			instance = host.AddComponent<GpuMemoryCensus>();
			Debug.Log($"[GPU census] on. Device: {DescribeDevice()}");
		}

		private void OnEnable()
		{
			SceneManager.sceneLoaded += OnSceneLoaded;
			for (int i = 0; i < MemoryCounters.Length; i++)
			{
				recorders[i] = ProfilerRecorder.StartNew(ProfilerCategory.Memory, MemoryCounters[i]);
			}
		}

		private void OnDisable()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			for (int i = 0; i < recorders.Length; i++)
			{
				recorders[i].Dispose();
			}
		}

		private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			if (!WorldSceneSettings.TryGetForScene(scene, out _))
			{
				return;
			}
			float now = Time.unscaledTime;
			foreach (float seconds in AfterWorldLoad)
			{
				due.Add((now + seconds, $"{scene.name} +{seconds:0} s"));
			}
		}

		private void Update()
		{
			for (int i = due.Count - 1; i >= 0; i--)
			{
				if (Time.unscaledTime >= due[i].At)
				{
					string reason = due[i].Reason;
					due.RemoveAt(i);
					Debug.Log(Report(reason));
					Debug.Log(HeapReport(reason));
				}
			}
		}

		private struct Item
		{
			public string Name;
			public string Kind;
			public string Shape;
			public string Format;
			public long Bytes;
		}

		/// <summary>The census of this moment, as one multi-line log message.</summary>
		public static string Report(string reason)
		{
			var items = new List<Item>(8192);
			long readableBytes = 0;
			int readable = 0;
			foreach (Texture texture in Resources.FindObjectsOfTypeAll<Texture>())
			{
				if (texture == null)
				{
					continue;
				}
				Item item = Measure(texture);
				if (item.Bytes <= 0)
				{
					continue;
				}
				items.Add(item);
				if (texture.isReadable && !(texture is RenderTexture))
				{
					readable++;
					readableBytes += item.Bytes;
				}
			}
			foreach (Mesh mesh in Resources.FindObjectsOfTypeAll<Mesh>())
			{
				if (mesh == null)
				{
					continue;
				}
				long bytes = MeshBytes(mesh);
				if (bytes > 0)
				{
					items.Add(new Item { Name = mesh.name, Kind = "Mesh", Shape = $"{mesh.vertexCount} verts", Format = "mesh", Bytes = bytes });
				}
			}

			var byKind = new Dictionary<string, (long Bytes, int Count)>();
			var byFormat = new Dictionary<string, (long Bytes, int Count)>();
			var byFamily = new Dictionary<string, (long Bytes, int Count)>();
			long total = 0;
			foreach (Item item in items)
			{
				total += item.Bytes;
				Add(byKind, item.Kind, item.Bytes);
				Add(byFormat, item.Format, item.Bytes);
				Add(byFamily, $"{item.Kind}: {Family(item.Name)}", item.Bytes);
			}
			items.Sort((a, b) => b.Bytes.CompareTo(a.Bytes));

			var text = new StringBuilder(8192);
			text.Append($"[GPU census] {reason}: {Mb(total)} known in {items.Count} object(s) (buffers and the browser's own use are not counted)");
			text.Append($"\n  by kind: {Ranked(byKind, int.MaxValue)}");
			text.Append($"\n  by format: {Ranked(byFormat, FormatsShown)}");
			text.Append($"\n  readable textures (also a CPU copy in the heap): {readable}, {Mb(readableBytes)}");
			text.Append($"\n  formats: DXT5 {SystemInfo.SupportsTextureFormat(TextureFormat.DXT5)}, BC7 {SystemInfo.SupportsTextureFormat(TextureFormat.BC7)}, BC5 {SystemInfo.SupportsTextureFormat(TextureFormat.BC5)}; graphicsMemorySize {SystemInfo.graphicsMemorySize} MB");
			text.Append("\n  largest families:");
			foreach (KeyValuePair<string, (long Bytes, int Count)> family in Top(byFamily, FamiliesShown))
			{
				text.Append($"\n    {Mb(family.Value.Bytes),9} ×{family.Value.Count,-5} {family.Key}");
			}
			text.Append("\n  largest objects:");
			for (int i = 0; i < items.Count && i < LargestShown; i++)
			{
				Item item = items[i];
				text.Append($"\n    {Mb(item.Bytes),9}  {item.Kind,-16} {item.Shape,-22} {item.Format,-26} {(string.IsNullOrEmpty(item.Name) ? "(unnamed)" : item.Name)}");
			}
			return text.ToString();
		}

		/// <summary>Unity's memory counters that release players keep, in the order they are reported.</summary>
		private static readonly string[] MemoryCounters =
		{
			"Total Used Memory", "Total Reserved Memory", "System Used Memory", "GC Used Memory", "GC Reserved Memory",
			"Gfx Used Memory", "Gfx Reserved Memory", "Audio Used Memory", "Video Used Memory", "Profiler Used Memory",
		};

		/// <summary>The running recorders for <see cref="MemoryCounters"/>, kept from start-up so each has a value.</summary>
		private static readonly ProfilerRecorder[] recorders = new ProfilerRecorder[MemoryCounters.Length];

		/// <summary>
		/// What the program's own memory holds at this moment, as one multi-line log message: on the web, the wasm heap the
		/// browser counts against the page.
		/// </summary>
		/// <remarks>
		/// Counters come from recorders started with the census (a release player keeps the memory counters). Mesh and
		/// texture sizes are CPU copies only: a readable mesh or texture keeps its data in the heap besides the GPU's copy.
		/// Terrain data is estimated from its resolutions (heights, holes, splat weights, detail density). Asset bundles
		/// are listed by name; their sizes are not visible from script.
		/// </remarks>
		public static string HeapReport(string reason)
		{
			var text = new StringBuilder(4096);
			text.Append($"[Heap census] {reason}:");
			text.Append("\n  counters:");
			for (int i = 0; i < MemoryCounters.Length; i++)
			{
				ProfilerRecorder recorder = recorders[i];
				text.Append(recorder.Valid ? $" {MemoryCounters[i]} {Mb(recorder.CurrentValue)};" : $" {MemoryCounters[i]} n/a;");
			}
			text.Append($"\n  managed: GC.GetTotalMemory {Mb(GC.GetTotalMemory(false))}, mono heap {Mb(UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong())}, mono used {Mb(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong())}; Unity allocated {Mb(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong())}, reserved {Mb(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong())}");

			var meshFamilies = new Dictionary<string, (long Bytes, int Count)>();
			long meshBytes = 0;
			int meshes = 0, readableMeshes = 0;
			foreach (Mesh mesh in Resources.FindObjectsOfTypeAll<Mesh>())
			{
				if (mesh == null)
				{
					continue;
				}
				meshes++;
				if (!mesh.isReadable)
				{
					continue;
				}
				long bytes = MeshBytes(mesh);
				if (bytes <= 0)
				{
					continue;
				}
				readableMeshes++;
				meshBytes += bytes;
				Add(meshFamilies, Family(mesh.name), bytes);
			}
			text.Append($"\n  readable meshes (CPU copy): {readableMeshes} of {meshes}, {Mb(meshBytes)}");
			foreach (KeyValuePair<string, (long Bytes, int Count)> family in Top(meshFamilies, FamiliesShown))
			{
				text.Append($"\n    {Mb(family.Value.Bytes),9} ×{family.Value.Count,-5} {family.Key}");
			}

			var textureFamilies = new Dictionary<string, (long Bytes, int Count)>();
			long textureBytes = 0;
			int readableTextures = 0;
			foreach (Texture texture in Resources.FindObjectsOfTypeAll<Texture>())
			{
				if (texture == null || texture is RenderTexture || !texture.isReadable)
				{
					continue;
				}
				Item item = Measure(texture);
				if (item.Bytes <= 0)
				{
					continue;
				}
				readableTextures++;
				textureBytes += item.Bytes;
				Add(textureFamilies, $"{item.Kind} {item.Format}: {Family(item.Name)}", item.Bytes);
			}
			text.Append($"\n  readable textures (CPU copy): {readableTextures}, {Mb(textureBytes)}");
			foreach (KeyValuePair<string, (long Bytes, int Count)> family in Top(textureFamilies, FamiliesShown))
			{
				text.Append($"\n    {Mb(family.Value.Bytes),9} ×{family.Value.Count,-5} {family.Key}");
			}

			long terrainBytes = 0;
			int terrains = 0;
			var terrainLines = new List<(long Bytes, string Line)>();
			foreach (TerrainData data in Resources.FindObjectsOfTypeAll<TerrainData>())
			{
				if (data == null)
				{
					continue;
				}
				terrains++;
				long heights = (long)data.heightmapResolution * data.heightmapResolution * 2;
				long holes = (long)data.holesResolution * data.holesResolution;
				long splat = (long)data.alphamapWidth * data.alphamapHeight * data.alphamapLayers * 4;
				long detail = (long)data.detailWidth * data.detailHeight * data.detailPrototypes.Length * 4;
				long bytes = heights + holes + splat + detail;
				terrainBytes += bytes;
				terrainLines.Add((bytes, $"{Mb(bytes),9}  {data.name}: heights {data.heightmapResolution}², splat {data.alphamapWidth}×{data.alphamapHeight}×{data.alphamapLayers}, detail {data.detailWidth}×{data.detailHeight}×{data.detailPrototypes.Length}, trees {data.treeInstanceCount}"));
			}
			terrainLines.Sort((a, b) => b.Bytes.CompareTo(a.Bytes));
			text.Append($"\n  terrain data (estimated): {terrains}, {Mb(terrainBytes)}");
			for (int i = 0; i < terrainLines.Count && i < 10; i++)
			{
				text.Append("\n    ").Append(terrainLines[i].Line);
			}

			int clips = 0, decompressed = 0;
			foreach (AudioClip clip in Resources.FindObjectsOfTypeAll<AudioClip>())
			{
				if (clip == null)
				{
					continue;
				}
				clips++;
				if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.loadState == AudioDataLoadState.Loaded)
				{
					decompressed++;
				}
			}
			text.Append($"\n  audio clips: {clips}, decompressed and loaded {decompressed} (decoded audio lives outside the heap on the web)");

			var bundles = new List<string>();
			foreach (AssetBundle bundle in AssetBundle.GetAllLoadedAssetBundles())
			{
				if (bundle != null)
				{
					bundles.Add(bundle.name);
				}
			}
			bundles.Sort(StringComparer.Ordinal);
			text.Append($"\n  loaded asset bundles: {bundles.Count}");
			foreach (string name in bundles)
			{
				text.Append("\n    ").Append(name);
			}
			return text.ToString();
		}

		private static Item Measure(Texture texture)
		{
			var item = new Item { Name = texture.name, Kind = texture.GetType().Name };
			int w = texture.width, h = texture.height;
			if (w <= 0 || h <= 0)
			{
				return item;
			}
			if (texture is RenderTexture rt)
			{
				if (!rt.IsCreated())
				{
					return item;
				}
				int slices = Mathf.Max(1, rt.volumeDepth);
				int samples = Mathf.Max(1, rt.antiAliasing);
				int mips = rt.useMipMap ? rt.mipmapCount : 1;
				long colour = 0;
				if (rt.graphicsFormat != GraphicsFormat.None)
				{
					colour = rt.dimension == UnityEngine.Rendering.TextureDimension.Tex3D
						? (long)GraphicsFormatUtility.ComputeMipChainSize(w, h, slices, rt.graphicsFormat, mips)
						: (long)GraphicsFormatUtility.ComputeMipChainSize(w, h, rt.graphicsFormat, mips) * slices;
					if (rt.dimension == UnityEngine.Rendering.TextureDimension.Cube)
					{
						colour *= 6;
					}
					// Multisampled colour keeps every sample, and a resolve target unless the samples are bound directly.
					colour = colour * samples + (samples > 1 && !rt.bindTextureMS ? colour : 0);
				}
				long depth = 0;
				if (rt.depthStencilFormat != GraphicsFormat.None)
				{
					depth = (long)w * h * GraphicsFormatUtility.GetBlockSize(rt.depthStencilFormat) * samples * (rt.dimension == UnityEngine.Rendering.TextureDimension.Tex3D ? 1 : slices);
				}
				item.Bytes = colour + depth;
				item.Kind = samples > 1 ? $"RenderTexture×{samples}" : "RenderTexture";
				item.Shape = slices > 1 ? $"{w}×{h}×{slices}" : $"{w}×{h}";
				item.Format = rt.graphicsFormat != GraphicsFormat.None ? rt.graphicsFormat.ToString() : rt.depthStencilFormat.ToString();
				return item;
			}
			GraphicsFormat format = texture.graphicsFormat;
			if (format == GraphicsFormat.None)
			{
				return item;
			}
			int mipCount = Mathf.Max(1, texture.mipmapCount);
			long slice = (long)GraphicsFormatUtility.ComputeMipChainSize(w, h, format, mipCount);
			switch (texture)
			{
				case Texture2DArray array:
					item.Bytes = slice * array.depth;
					item.Shape = $"{w}×{h}×{array.depth}";
					break;
				case Texture3D volume:
					item.Bytes = (long)GraphicsFormatUtility.ComputeMipChainSize(w, h, volume.depth, format, mipCount);
					item.Shape = $"{w}×{h}×{volume.depth}";
					break;
				case Cubemap _:
					item.Bytes = slice * 6;
					item.Shape = $"{w}² cube";
					break;
				case CubemapArray cubes:
					item.Bytes = slice * 6 * cubes.cubemapCount;
					item.Shape = $"{w}² cube×{cubes.cubemapCount}";
					break;
				default:
					item.Bytes = slice;
					item.Shape = $"{w}×{h}";
					break;
			}
			item.Format = format.ToString();
			return item;
		}

		private static long MeshBytes(Mesh mesh)
		{
			if (mesh.vertexCount <= 0)
			{
				return 0;
			}
			long bytes = 0;
			for (int stream = 0; stream < mesh.vertexBufferCount; stream++)
			{
				bytes += (long)mesh.vertexCount * mesh.GetVertexBufferStride(stream);
			}
			long indices = 0;
			for (int sub = 0; sub < mesh.subMeshCount; sub++)
			{
				indices += mesh.GetIndexCount(sub);
			}
			return bytes + indices * (mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32 ? 4 : 2);
		}

		private static readonly Regex Digits = new Regex(@"\d+", RegexOptions.Compiled);

		/// <summary>A name with its numbers folded, so tiles, slices and clones of one thing count together.</summary>
		private static string Family(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return "(unnamed)";
			}
			string folded = Digits.Replace(name, "#").Replace("(Clone)", string.Empty).Trim();
			return folded.Length > 60 ? folded.Substring(0, 60) : folded;
		}

		private static void Add(Dictionary<string, (long Bytes, int Count)> into, string key, long bytes)
		{
			into.TryGetValue(key, out (long Bytes, int Count) sum);
			into[key] = (sum.Bytes + bytes, sum.Count + 1);
		}

		private static List<KeyValuePair<string, (long Bytes, int Count)>> Top(Dictionary<string, (long Bytes, int Count)> from, int count)
		{
			var list = new List<KeyValuePair<string, (long Bytes, int Count)>>(from);
			list.Sort((a, b) => b.Value.Bytes.CompareTo(a.Value.Bytes));
			if (list.Count > count)
			{
				list.RemoveRange(count, list.Count - count);
			}
			return list;
		}

		private static string Ranked(Dictionary<string, (long Bytes, int Count)> from, int count)
		{
			var parts = new List<string>();
			foreach (KeyValuePair<string, (long Bytes, int Count)> pair in Top(from, count))
			{
				parts.Add($"{pair.Key} {Mb(pair.Value.Bytes)} ×{pair.Value.Count}");
			}
			return string.Join(", ", parts);
		}

		private static string Mb(long bytes) => $"{bytes / (1024.0 * 1024.0):0.0} MB";

		/// <summary>The WebGPU device's features and limits on the web; the graphics API elsewhere.</summary>
		private static string DescribeDevice()
		{
#if UNITY_WEBGL && !UNITY_EDITOR
			return FishMMOWebGpuDescribe();
#else
			return $"{SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsMemorySize} MB";
#endif
		}

#if UNITY_WEBGL && !UNITY_EDITOR
		[DllImport("__Internal")]
		private static extern string FishMMOWebGpuDescribe();
#endif
	}
}
