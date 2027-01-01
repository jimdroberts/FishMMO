#if !UNITY_SERVER || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Draws what floats in a dungeon's air round the camera, the mist on its floors and the flames of its nearest fires, from one
	/// mesh of loose quads and one shader (FishDungeonAir.shader): at most six draws, whatever the kit asks for.
	/// </summary>
	/// <remarks>
	/// Nothing is simulated. Every mote has its own place in a box that goes with the camera and wraps round at its edges, so it
	/// stays where it is in the world while the camera moves; only how far each kind has drifted is kept here. In a dungeon built larger (<see cref="DungeonLamps.Scale"/>) the motes are as
	/// large, as quick and as many round the camera as in any other: only the flames grow with it.
	/// </remarks>
	internal static class DungeonAirDrawer
	{
		/// <summary>The quads of the mesh and how many of them each submesh has: a thin air costs less than a snowfall.</summary>
		private static readonly int[] Counts = { 128, 384, 1024, 2048, DungeonLightField.MaxLights };
		/// <summary>The most motes of a kind; past them the mesh is for the halos of a dungeon with very many fires.</summary>
		private const int MostMotes = 2048, MostPuffs = 256, Fires = 16, PerFire = 8;
		/// <summary>The shapes the shader draws besides <see cref="DungeonMoteShape"/>'s.</summary>
		private const float FlameShape = 10f, HaloShape = 11f;
		/// <summary>How far off a flame is drawn, in the dungeon's own metres.</summary>
		private const float FireReach = 45f;

		private static readonly int ColourId = Shader.PropertyToID("_AirColour"), KindId = Shader.PropertyToID("_AirKind"), BoxId = Shader.PropertyToID("_AirBox"), MovedId = Shader.PropertyToID("_AirMoved"),
			WayId = Shader.PropertyToID("_AirWay"), GlowId = Shader.PropertyToID("_AirGlow"), FirePlacesId = Shader.PropertyToID("_AirFirePlaces"), FireColoursId = Shader.PropertyToID("_AirFireColours");

		private sealed class Drift
		{
			public Vector3 Moved;
			public MaterialPropertyBlock Block;
		}

		private static readonly Drift[] drifts = new Drift[DungeonAir.MaxMotes + 3];
		private static readonly Vector4[] places = new Vector4[Fires], colours = new Vector4[Fires];
		private static readonly float[] distances = new float[Fires];
		private static readonly int[] numbers = new int[Fires];
		private static Mesh mesh;
		private static Material material;
		private static bool sought;
		private static float moved = -1f;

		internal static void Draw(DungeonLamps lamps, Camera camera, Vector3 eye)
		{
			if (!Ready(lamps))
			{
				return;
			}
			float now = Application.isPlaying ? Time.time : 0f, passed = now == moved ? 0f : Mathf.Clamp(now - moved, 0f, 0.1f);
			moved = now;
			Bounds round = new Bounds(camera.transform.position, Vector3.one * 60f);
			if (lamps.AirAt(eye, out DungeonAir air, out _))
			{
				DungeonMotes[] motes = air.Motes;
				for (int i = 0; motes != null && i < Mathf.Min(motes.Length, DungeonAir.MaxMotes); i++)
				{
					Motes(i, motes[i], 1.5f, lamps.Scale, passed, camera, round);
				}
				if (air.MistAmount > 0f)
				{
					var mist = new DungeonMotes(DungeonMoteShape.Puff, DungeonMoteWhere.Floor, air.Mist, air.MistAmount, 2.6f, 0f, 0.1f, 0.35f);
					Motes(DungeonAir.MaxMotes, mist, air.MistHeight, lamps.Scale, passed, camera, round);
				}
			}
			Halos(lamps, camera);
			Flames(lamps, camera, eye, round);
		}

		/// <summary>The shine round every lamp and fire that is not hidden, however far off: what shows how large a hall is. One draw, placed by the shader from the lights themselves.</summary>
		private static void Halos(DungeonLamps lamps, Camera camera)
		{
			int count = Mathf.Min(lamps.Field.Lights.Count, Counts[Counts.Length - 1]);
			if (count == 0)
			{
				return;
			}
			Drift drift = At(DungeonAir.MaxMotes + 2);
			drift.Block.SetVector(KindId, new Vector4(HaloShape, 0f, 1f, 0f));
			drift.Block.SetVector(BoxId, new Vector4(1f, 1f, 1f, count));
			int submesh = 0;
			while (Counts[submesh] < count && submesh < Counts.Length - 1)
			{
				submesh++;
			}
			Render(submesh, drift.Block, camera, new Bounds(camera.transform.position, Vector3.one * 2000f));
		}

		private static void Motes(int slot, in DungeonMotes motes, float height, float scale, float passed, Camera camera, Bounds round)
		{
			if (motes.Density <= 0f)
			{
				return;
			}
			bool puffs = motes.Shape == DungeonMoteShape.Puff;
			Vector3 box = puffs ? new Vector3(18f, 5f, 18f) : motes.Where == DungeonMoteWhere.Floor ? new Vector3(14f, 5f, 14f) : new Vector3(12f, 8f, 12f);
			// What keeps to the floor is spread through a whole storey and folded down into its layer there (FishDungeonAir.shader): a
			// higher storey is a larger box, and is fallen through as much faster to look the same.
			bool low = motes.Where == DungeonMoteWhere.Floor;
			box.y = low ? DungeonPlan.StoreyHeight * scale : box.y;
			Drift drift = At(slot);
			// The draught turns slowly, and pulls the kinds of one air the same way.
			float turn = DungeonLighting.Now * 0.03f;
			var way = new Vector3(Mathf.Cos(turn) * motes.Drift, -motes.Fall, Mathf.Sin(turn) * motes.Drift);
			drift.Moved += new Vector3(way.x, low ? way.y * scale : way.y, way.z) * passed;
			drift.Moved = new Vector3(Mathf.Repeat(drift.Moved.x, box.x), Mathf.Repeat(drift.Moved.y, box.y), Mathf.Repeat(drift.Moved.z, box.z));
			float count = Mathf.Min(1f, motes.Density) * (puffs ? MostPuffs : MostMotes);
			Color colour = motes.Colour.linear;
			drift.Block.SetVector(ColourId, new Vector4(colour.r, colour.g, colour.b, puffs ? Mathf.Lerp(0.12f, 0.5f, motes.Density) : 1f));
			drift.Block.SetVector(KindId, new Vector4((float)motes.Shape, (float)motes.Where, motes.Size, motes.Swirl));
			drift.Block.SetVector(BoxId, new Vector4(box.x, box.y, box.z, count));
			drift.Block.SetVector(MovedId, new Vector4(drift.Moved.x, drift.Moved.y, drift.Moved.z, height));
			drift.Block.SetVector(WayId, way);
			drift.Block.SetVector(GlowId, new Vector4(motes.Glow, motes.Blink, slot * 0.173f, 0f));
			int submesh = 0;
			while (Counts[submesh] < count && submesh < Counts.Length - 1)
			{
				submesh++;
			}
			Render(submesh, drift.Block, camera, round);
		}

		/// <summary>The nearest fires that burn, as flames with their sparks.</summary>
		private static void Flames(DungeonLamps lamps, Camera camera, Vector3 eye, Bounds round)
		{
			IReadOnlyList<DungeonFlame> flames = lamps.Flames;
			int count = 0;
			for (int i = 0; i < Mathf.Min(flames.Count, lamps.Field.Lights.Count); i++)
			{
				float distance = (flames[i].Position - eye).sqrMagnitude;
				if (distance > FireReach * FireReach || count == Fires && distance >= distances[count - 1] || !lamps.Burns(i))
				{
					continue;
				}
				int at = count < Fires ? count++ : count - 1;
				for (; at > 0 && distances[at - 1] > distance; at--)
				{
					distances[at] = distances[at - 1];
					numbers[at] = numbers[at - 1];
				}
				distances[at] = distance;
				numbers[at] = i;
			}
			if (count == 0)
			{
				return;
			}
			for (int i = 0; i < Fires; i++)
			{
				if (i >= count)
				{
					places[i] = Vector4.zero;
					continue;
				}
				DungeonFlame flame = flames[numbers[i]];
				DungeonLightField.Light light = lamps.Field.Lights[numbers[i]];
				// The light hangs a little over and before the wick: the flame stands on it.
				Vector3 foot = flame.Position + (flame.Trap ? new Vector3(0f, -0.42f, 0f) : flame.Standing ? new Vector3(0f, -0.2f, 0f) : new Vector3(0f, -0.1f, 0f) - flame.Facing * 0.125f);
				places[i] = new Vector4(foot.x, foot.y, foot.z, flame.Trap ? 1.1f : flame.Standing ? 0.8f : 0.4f);
				Color own = flame.Colour;
				float most = Mathf.Max(own.maxColorComponent, 1e-3f);
				colours[i] = new Vector4(own.r / most, own.g / most, own.b / most, Mathf.Floor(light.Phase * 100f) + Mathf.Min(0.99f, light.Flicker));
			}
			Drift drift = At(DungeonAir.MaxMotes + 1);
			drift.Block.SetVector(KindId, new Vector4(FlameShape, 0f, 1f, 0f));
			drift.Block.SetVector(BoxId, new Vector4(1f, 1f, 1f, Fires * PerFire));
			drift.Block.SetVectorArray(FirePlacesId, places);
			drift.Block.SetVectorArray(FireColoursId, colours);
			Render(0, drift.Block, camera, round);
		}

		private static Drift At(int slot) => drifts[slot] ??= new Drift { Block = new MaterialPropertyBlock() };

		private static void Render(int submesh, MaterialPropertyBlock block, Camera camera, Bounds round)
		{
			var how = new RenderParams(material) { camera = camera, matProps = block, worldBounds = round, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off };
			Graphics.RenderMesh(how, mesh, submesh, Matrix4x4.identity);
		}

		/// <summary>The mesh and the material, made when the first dungeon is seen. The shader comes with the dungeon's own (its Dependency).</summary>
		private static bool Ready(DungeonLamps lamps)
		{
			if (material == null && !sought)
			{
				Shader shader = lamps.AirShader();
				// Not again every frame when it is not there.
				sought = shader == null && Application.isPlaying;
				if (shader != null)
				{
					material = new Material(shader) { name = "Dungeon Air", hideFlags = HideFlags.HideAndDontSave };
				}
			}
			if (material == null)
			{
				return false;
			}
			if (mesh == null)
			{
				mesh = Quads();
			}
			return true;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh() => sought = false;

		private static Mesh Quads()
		{
			int count = Counts[Counts.Length - 1];
			var random = new System.Random(5417);
			float Next() => (float)random.NextDouble();
			var seeds = new Vector3[count * 4];
			var corners = new Vector3[count * 4];
			var own = new Vector4[count * 4];
			var triangles = new int[count * 6];
			for (int i = 0; i < count; i++)
			{
				var seed = new Vector3(Next(), Next(), Next());
				var more = new Vector4(Next(), Next(), Next(), Next());
				for (int k = 0; k < 4; k++)
				{
					seeds[i * 4 + k] = seed;
					corners[i * 4 + k] = new Vector3((k & 1) * 2 - 1, (k >> 1) * 2 - 1, i);
					own[i * 4 + k] = more;
				}
				int t = i * 6, v = i * 4;
				triangles[t] = v;
				triangles[t + 1] = v + 2;
				triangles[t + 2] = v + 1;
				triangles[t + 3] = v + 1;
				triangles[t + 4] = v + 2;
				triangles[t + 5] = v + 3;
			}
			var made = new Mesh { name = "Dungeon Air", hideFlags = HideFlags.HideAndDontSave };
			made.SetVertices(seeds);
			made.SetUVs(0, corners);
			made.SetUVs(1, own);
			made.subMeshCount = Counts.Length;
			for (int i = 0; i < Counts.Length; i++)
			{
				made.SetTriangles(triangles, 0, Counts[i] * 6, i, false);
			}
			made.bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f);
			made.UploadMeshData(true);
			return made;
		}
	}
}
#endif
