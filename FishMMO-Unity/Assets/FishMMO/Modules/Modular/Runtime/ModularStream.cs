using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Shared.Modular
{
	/// <summary>A block of a large building that comes and goes by itself.</summary>
	public struct ModularPart
	{
		public int Part, Group;
		/// <summary>In the building's own metres.</summary>
		public Bounds Box;
	}

	/// <summary>
	/// Holds of a very large building only what its own player needs: all of it as seen from afar, in full what is near the
	/// camera, solid what is near the body. The rest is made when one comes near and let go of behind one. On a client only: a
	/// server has every solid part once, however many players walk about in it.
	/// </summary>
	public sealed class ModularStream
	{
		/// <summary>From how near something is drawn in full, and how far off it is let go of again, in metres.</summary>
		public const float Near = 45f, NearGone = 70f;
		/// <summary>The same for what is solid. It comes first, and from farther: one falls faster than one walks.</summary>
		public const float Solid = 70f, SolidGone = 110f;
		/// <summary>What has to be solid before anybody may stand there.</summary>
		private const float Foot = 25f;

		/// <summary>
		/// How many triangles are held in full at the most, whatever is near: beyond that the farthest of it is seen as from afar. A
		/// triangle takes about 60 bytes, and what is drawn has to be drawn sixty times a second.
		/// </summary>
#if UNITY_WEBGL && !UNITY_EDITOR
		public const int MostNear = 700000;
#else
		public const int MostNear = 1300000;
#endif

		/// <summary>What the names of its parts begin with.</summary>
		public const string PartName = "Part ";

		private enum What : byte
		{
			Solid,
			Near,
			Far,
		}

		private sealed class Held
		{
			public ModularPart Part;
			public GameObject Far, Near, Solid;
			public List<ModularShape.Drawn> FarMeshes, NearMeshes;
			public Mesh Shell;
			/// <summary>How many triangles it has in full; -1 while it was never made.</summary>
			public int Weight = -1;
			/// <summary>Known to have nothing of the kind.</summary>
			public bool NoFar, NoNear, NoSolid, Busy;
		}

		private sealed class Job
		{
			public Held Of;
			public What What;
			public IEnumerator<int> Work;
			public ModularGrowth Growth;
			public readonly List<ModularShape.Drawn> Made = new List<ModularShape.Drawn>();
			public readonly List<Mesh> Shells = new List<Mesh>();
		}

		private readonly ModularShape shape;
		private readonly ModularDesign design;
		private readonly Transform look, solid;
		private readonly int lookLayer, solidLayer;
		private readonly HideFlags flags;
		private readonly bool solids;
		private readonly List<Held> held = new List<Held>();
		private readonly Job[] jobs;
		private readonly Action<int, Renderer> stood;

		/// <summary>True once all that is wanted where one is now is there.</summary>
		public bool Settled { get; private set; }

		/// <summary>True once one can stand where one is, and sees something there.</summary>
		public bool Ready { get; private set; }

		/// <param name="solid">Where what is solid goes, or null when all of it stands already.</param>
		/// <param name="stood">Told of every renderer that comes, with its group.</param>
		internal ModularStream(ModularShape shape, ModularDesign design, Transform look, Transform solid, int solidLayer, Action<int, Renderer> stood)
		{
			this.shape = shape;
			this.design = design;
			this.look = look;
			this.solid = solid;
			this.solidLayer = solidLayer;
			this.stood = stood;
			solids = solid != null;
			lookLayer = look.gameObject.layer;
			flags = look.gameObject.hideFlags;
			foreach (ModularPart part in design.Parts)
			{
				held.Add(new Held { Part = part });
			}
#if UNITY_WEBGL && !UNITY_EDITOR
			jobs = new Job[1];
#else
			jobs = new Job[Mathf.Clamp(SystemInfo.processorCount / 4, 1, 3)];
#endif
			for (int i = 0; i < jobs.Length; i++)
			{
				jobs[i] = new Job();
			}
		}

		/// <summary>Goes on for about so long, for a camera and a body at these places (in the building's own metres); true while there is more to do.</summary>
		public bool Step(Vector3 eye, Vector3 body, double milliseconds)
		{
			var clock = System.Diagnostics.Stopwatch.StartNew();
			LetGo(eye, body);
			bool working = false;
			foreach (Job job in jobs)
			{
				while (true)
				{
					if (job.Work == null && !Next(job, eye, body))
					{
						break;
					}
					working = true;
					bool more = job.Work.MoveNext();
					if (!more)
					{
						Stand(job);
					}
					else if (job.Work.Current == ModularShape.Waiting)
					{
						break;
					}
					if (clock.Elapsed.TotalMilliseconds > milliseconds)
					{
						break;
					}
				}
			}
			if (!working && !Settled)
			{
				// Nothing will be read from the kit's own meshes until one walks on.
				ModularPrefab.Forget();
			}
			Settled = !working;
			Ready |= Settled || Stands(eye, body);
			return working;
		}

		private static float Away(in Bounds box, Vector3 at) => Mathf.Sqrt(box.SqrDistance(at));

		private bool Stands(Vector3 eye, Vector3 body)
		{
			foreach (Held one in held)
			{
				if (solids && one.Solid == null && !one.NoSolid && Away(one.Part.Box, body) < Foot || one.Near == null && !one.NoNear && Away(one.Part.Box, eye) < Foot || one.Far == null && !one.NoFar)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>Whether something may be held in full besides all that is nearer.</summary>
		private bool Room(Held of, float seen, Vector3 eye)
		{
			long sum = 0;
			int known = 0;
			foreach (Held one in held)
			{
				if (one != of && one.Weight > 0 && one.Near != null && Away(one.Part.Box, eye) <= seen)
				{
					sum += one.Weight;
					known++;
				}
			}
			return sum + (of.Weight >= 0 ? of.Weight : known > 0 ? sum / known : 0) <= MostNear;
		}

		/// <summary>Takes on what is wanted most: ground, then what is near, then the rest from near to far.</summary>
		private bool Next(Job job, Vector3 eye, Vector3 body)
		{
			Held best = null;
			What what = What.Far;
			float least = float.MaxValue;
			foreach (Held one in held)
			{
				if (one.Busy)
				{
					continue;
				}
				float seen = Away(one.Part.Box, eye), felt = Away(one.Part.Box, body);
				if (solids && one.Solid == null && !one.NoSolid && felt < Solid && felt - 1e4f < least)
				{
					least = felt - 1e4f;
					best = one;
					what = What.Solid;
				}
				// Something at all in every place before anything fine but close by.
				if (one.Near == null && !one.NoNear && seen < Near && seen + (seen < Foot ? -1e3f : 1e4f) < least && (seen < Foot || Room(one, seen, eye)))
				{
					least = seen + (seen < Foot ? -1e3f : 1e4f);
					best = one;
					what = What.Near;
				}
				if (one.Far == null && !one.NoFar && seen < least)
				{
					least = seen;
					best = one;
					what = What.Far;
				}
			}
			if (best == null)
			{
				return false;
			}
			best.Busy = true;
			job.Of = best;
			job.What = what;
			job.Made.Clear();
			job.Shells.Clear();
			job.Growth ??= shape.Sprout();
			job.Work = what == What.Solid ? shape.BuildShell(best.Part.Part, job.Growth, job.Shells) : shape.BuildPart(best.Part.Part, what == What.Near ? 0 : 1, job.Growth, job.Made);
			return true;
		}

		private void Stand(Job job)
		{
			Held of = job.Of;
			job.Work = null;
			job.Of = null;
			of.Busy = false;
			switch (job.What)
			{
				case What.Solid:
					of.NoSolid = job.Shells.Count == 0;
					if (!of.NoSolid)
					{
						of.Shell = job.Shells[0];
						of.Solid = Child($"Solid {of.Part.Part}", solid, solidLayer);
						of.Solid.AddComponent<MeshCollider>().sharedMesh = of.Shell;
					}
					break;
				case What.Near:
					of.NoNear = job.Made.Count == 0;
					of.NearMeshes = new List<ModularShape.Drawn>(job.Made);
					of.Near = of.NoNear ? null : Draw(of, job.Made, 0);
					of.Weight = (int)Count(job.Made);
					Hide(of.Far, of.Near != null);
					break;
				default:
					of.NoFar = job.Made.Count == 0;
					of.FarMeshes = new List<ModularShape.Drawn>(job.Made);
					of.Far = of.NoFar ? null : Draw(of, job.Made, 1);
					Hide(of.Far, of.Near != null);
					break;
			}
		}

		private GameObject Draw(Held of, List<ModularShape.Drawn> meshes, int level)
		{
			GameObject host = Child($"{PartName}{of.Part.Part} {level}", look, lookLayer);
			foreach (ModularShape.Drawn drawn in meshes)
			{
				GameObject one = meshes.Count == 1 ? host : Child(drawn.Mesh.name, host.transform, lookLayer);
				one.AddComponent<MeshFilter>().sharedMesh = drawn.Mesh;
				MeshRenderer renderer = one.AddComponent<MeshRenderer>();
				ModularBuilding.Dress(renderer, drawn, design.CastsShadow(drawn.Group));
				stood?.Invoke(drawn.Group, renderer);
			}
			return host;
		}

		/// <summary>Not by switching it off: whoever draws only what is in sight does that.</summary>
		private static void Hide(GameObject host, bool hidden)
		{
			if (host != null)
			{
				foreach (Renderer renderer in host.GetComponentsInChildren<Renderer>(true))
				{
					renderer.forceRenderingOff = hidden;
				}
			}
		}

		private GameObject Child(string name, Transform under, int layer)
		{
			var child = new GameObject(name) { layer = layer, hideFlags = flags };
			child.transform.SetParent(under, false);
			return child;
		}

		private static long Count(List<ModularShape.Drawn> meshes)
		{
			long all = 0;
			foreach (ModularShape.Drawn drawn in meshes)
			{
				for (int i = 0; i < drawn.Mesh.subMeshCount; i++)
				{
					all += drawn.Mesh.GetIndexCount(i) / 3;
				}
			}
			return all;
		}

		private void LetGo(Vector3 eye, Vector3 body)
		{
			// The farthest first, and not before it is well over, so that nothing comes and goes at every step.
			while (true)
			{
				long sum = 0;
				Held farthest = null;
				float most = Foot;
				foreach (Held one in held)
				{
					if (one.Near == null)
					{
						continue;
					}
					sum += one.Weight;
					float seen = Away(one.Part.Box, eye);
					if (seen > most)
					{
						most = seen;
						farthest = one;
					}
				}
				if (farthest == null || sum <= MostNear * 23L / 20)
				{
					break;
				}
				Hide(farthest.Far, false);
				Drop(ref farthest.Near, farthest.NearMeshes);
			}
			foreach (Held one in held)
			{
				if (one.Near != null && Away(one.Part.Box, eye) > NearGone)
				{
					Hide(one.Far, false);
					Drop(ref one.Near, one.NearMeshes);
				}
				if (one.Solid != null && Away(one.Part.Box, body) > SolidGone)
				{
					Drop(ref one.Solid, null);
					ModularShape.Destroy(one.Shell);
					one.Shell = null;
				}
			}
		}

		private static void Drop(ref GameObject host, List<ModularShape.Drawn> meshes)
		{
			if (host != null)
			{
				ModularShape.Destroy(host);
			}
			host = null;
			if (meshes != null)
			{
				foreach (ModularShape.Drawn drawn in meshes)
				{
					ModularShape.Destroy(drawn.Mesh);
				}
				meshes.Clear();
			}
		}

		/// <summary>Lets go of everything. A thread that is still at work is waited for: it uses what is let go of.</summary>
		internal void Release()
		{
			foreach (Job job in jobs)
			{
				while (job.Work != null && job.Work.MoveNext())
				{
					if (job.Work.Current == ModularShape.Waiting)
					{
						System.Threading.Thread.Sleep(0);
					}
				}
				job.Work = null;
				foreach (ModularShape.Drawn drawn in job.Made)
				{
					if (job.Of != null)
					{
						ModularShape.Destroy(drawn.Mesh);
					}
				}
				foreach (Mesh shell in job.Shells)
				{
					if (job.Of != null)
					{
						ModularShape.Destroy(shell);
					}
				}
			}
			foreach (Held one in held)
			{
				Drop(ref one.Far, one.FarMeshes);
				Drop(ref one.Near, one.NearMeshes);
				Drop(ref one.Solid, null);
				if (one.Shell != null)
				{
					ModularShape.Destroy(one.Shell);
				}
			}
			held.Clear();
		}

		/// <summary>Shows of what is there now only the parts one asks for.</summary>
		public void Show(Predicate<ModularPart> wanted)
		{
			foreach (Held one in held)
			{
				bool on = wanted(one.Part);
				if (one.Far != null)
				{
					one.Far.SetActive(on);
				}
				if (one.Near != null)
				{
					one.Near.SetActive(on);
				}
			}
		}

		/// <summary>How many triangles are held of each kind, for measuring.</summary>
		public (long Near, long Far, long Solid, int Parts) Holds()
		{
			long near = 0, far = 0, hard = 0;
			int parts = 0;
			static long Of(Mesh mesh)
			{
				long all = 0;
				for (int i = 0; mesh != null && i < mesh.subMeshCount; i++)
				{
					all += mesh.GetIndexCount(i) / 3;
				}
				return all;
			}
			foreach (Held one in held)
			{
				parts += one.Near != null ? 1 : 0;
				one.NearMeshes?.ForEach(drawn => near += Of(drawn.Mesh));
				one.FarMeshes?.ForEach(drawn => far += Of(drawn.Mesh));
				hard += Of(one.Shell);
			}
			return (near, far, hard, parts);
		}
	}
}
