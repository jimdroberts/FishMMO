using System;
using System.Collections.Generic;
using System.Threading.Tasks;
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
	/// Holds of a very large building only what its own player needs: all of it as seen from afar (from very far away, for a
	/// design with three levels, and as seen from afar what is not that far), in full what is near the camera, solid what is near the body. The rest is made when one comes near and let go of behind one. On a client only: a
	/// server has every solid part once, however many players walk about in it.
	/// </summary>
	public sealed class ModularStream
	{
		/// <summary>From how near something is drawn in full, and how far off it is let go of again, in metres.</summary>
		public const float Near = 45f, NearGone = 70f;
		/// <summary>The same for what is seen from afar where there is a version for very far away.</summary>
		public const float Middle = 110f, MiddleGone = 140f;
		/// <summary>
		/// Where there is a version for very far away, what is covered by a finer one is not kept under it: from how near it is let go of, and
		/// from how far off it is there again, in time for the finer one to go. First what is seen from very far away, then from afar.
		/// </summary>
		public const float FarUnder = 80f, FarAgain = 90f, MiddleUnder = 18f, MiddleAgain = Foot;
		/// <summary>The same for what is solid. It comes first, and from farther: one falls faster than one walks.</summary>
		public const float Solid = 70f, SolidGone = 110f;
		/// <summary>What has to be solid before anybody may stand there.</summary>
		private const float Foot = 25f;
		/// <summary>How far one walks before a part there was no room for is tried again, in metres.</summary>
		private const float Again = 4f;

		/// <summary>
		/// How many triangles are held in full at the most, whatever is near: beyond that the farthest of it is seen as from afar. A
		/// triangle takes about 35 bytes, and what is drawn has to be drawn sixty times a second.
		/// </summary>
		public const int MostNearWeb = 700000, MostNearElsewhere = 1300000;

		/// <summary>Which of the two it goes by.</summary>
#if UNITY_WEBGL && !UNITY_EDITOR
		public int MostNear { get; set; } = MostNearWeb;
#else
		public int MostNear { get; set; } = MostNearElsewhere;
#endif

		/// <summary>What the names of its parts begin with.</summary>
		public const string PartName = "Part ";

		private enum What : byte
		{
			Solid,
			Near,
			Middle,
			Far,
		}

		private sealed class Held
		{
			public ModularPart Part;
			public GameObject Far, Middle, Near, Solid;
			public List<ModularShape.Drawn> FarMeshes, MiddleMeshes, NearMeshes;
			public Mesh Shell;
			/// <summary>How many triangles it has in full; -1 while it was never made.</summary>
			public int Weight = -1;
			/// <summary>Known to have nothing of the kind.</summary>
			public bool NoFar, NoMiddle, NoNear, NoSolid, Busy;
			/// <summary>Where one stood when there was no room for it in full, and how much there was room for: standing there it is not made again.</summary>
			public Vector3? Refused;
			public int RefusedOf;

			/// <summary>Of what there is, the finest is drawn. Not by switching the rest off: whoever draws only what is in sight does that.</summary>
			public void Show()
			{
				Hide(Middle, Near != null);
				Hide(Far, Near != null || Middle != null);
			}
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
		/// <summary>The level that is held of all of it.</summary>
		private readonly int last;
		private readonly List<Held> held = new List<Held>();
		private readonly Job[] jobs;
		private readonly Action<int, Renderer> stood;

		/// <summary>
		/// From how near a part is held as seen from afar though nobody sees its group and nothing leads there from where one is, how far
		/// off it is let go of, metres, and how long after nobody does, seconds.
		/// </summary>
		private const float Round = 60f, RoundGone = 90f, Lingers = 20f;

		private sealed class Group
		{
			/// <summary>All of it is held as seen from afar: one is in it or next to it, or sees something of it.</summary>
			public bool Wanted = true;
			public double Until;
		}

		private readonly Dictionary<int, Group> groups = new Dictionary<int, Group>();
		private readonly List<ModularShape.Yard> yards;
		private readonly System.Diagnostics.Stopwatch age = System.Diagnostics.Stopwatch.StartNew();

		/// <summary>Whether something of a group can be seen just now; asked when it is neither near nor next to where one is. Null for never.</summary>
		public Predicate<int> Seen { get; set; }

		/// <summary>True to hold all of it as seen from afar, whatever is seen.</summary>
		public bool Whole { get; set; }

		/// <summary>False to let go at once of what is not wanted any more: for pictures and for measuring.</summary>
		public bool Patient { get; set; } = true;

		/// <summary>Whether all of a group is there at least as seen from afar, or on its way.</summary>
		public bool Wants(int group) => !groups.TryGetValue(group, out Group of) || of.Wanted;

		/// <summary>Whether a part is: with its group, or because it lies next to one, behind however many walls.</summary>
		private bool Wants(Held one, Vector3 eye, float round = Round) => Wants(one.Part.Group) || Away(one.Part.Box, eye) < round;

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
			last = Mathf.Max(1, design.StreamLevels - 1);
			yards = solids ? shape.Yards() : new List<ModularShape.Yard>();
			lookLayer = look.gameObject.layer;
			flags = look.gameObject.hideFlags;
			foreach (ModularPart part in design.Parts)
			{
				held.Add(new Held { Part = part });
				groups[part.Group] = new Group();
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

		/// <summary>What is grown, for each of those at work to have a twin of: none of them works with this one itself, unless it is alone.</summary>
		private ModularGrowth grown;
		private Task<bool> ripening;

		/// <summary>Works out what is grown, on another thread where there is one; false until that is done.</summary>
		private bool Ripe()
		{
			if (ripening == null)
			{
				grown = shape.Sow();
				ModularGrowth sown = grown;
#if UNITY_WEBGL && !UNITY_EDITOR
				ripening = Task.FromResult(ModularShape.Ripe(sown));
#else
				ripening = Task.Run(() => ModularShape.Ripe(sown));
#endif
			}
			if (!ripening.IsCompleted)
			{
				return false;
			}
			grown = ripening.Result ? grown : null;
			return true;
		}

		/// <summary>What is grown, for one of those at work alone.</summary>
		private ModularGrowth Own()
		{
			if (grown == null || jobs.Length == 1)
			{
				return grown;
			}
			ModularGrowth own = grown.Twin();
			if (own == null)
			{
				own = shape.Sow();
				own = ModularShape.Ripe(own) ? own : null;
			}
			return own;
		}

		/// <summary>Goes on for about so long, for a camera and a body at these places (in the building's own metres); true while there is more to do.</summary>
		public bool Step(Vector3 eye, Vector3 body, double milliseconds)
		{
			var clock = System.Diagnostics.Stopwatch.StartNew();
			Look(eye);
			LetGo(eye, body);
			bool working = StandYards(body, clock, milliseconds);
			if (!Ripe())
			{
				return true;
			}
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

		/// <summary>The group one is in, or was in last; less than nothing before the first.</summary>
		private int here = -1;

		/// <summary>Finds the groups that are wanted by one who is there.</summary>
		private void Look(Vector3 eye)
		{
			// In a wall one is still where one was before.
			int at = design.GroupAt(eye);
			here = at >= 0 ? at : here;
			double now = age.Elapsed.TotalSeconds;
			foreach (KeyValuePair<int, Group> pair in groups)
			{
				Group group = pair.Value;
				if (Whole || pair.Key == here || here < 0 || design.Beside(here, pair.Key) || Seen != null && Seen(pair.Key))
				{
					group.Wanted = true;
					group.Until = now + Lingers;
				}
				else if (!Patient || now > group.Until)
				{
					group.Wanted = false;
				}
			}
		}

		/// <summary>Stands up the boxes round a body and takes away those it has left behind; true while there is more to do.</summary>
		private bool StandYards(Vector3 body, System.Diagnostics.Stopwatch clock, double milliseconds)
		{
			while (true)
			{
				ModularShape.Yard next = null;
				float least = Solid;
				foreach (ModularShape.Yard yard in yards)
				{
					float off = Away(yard.Box, body);
					if (yard.Host != null && off > SolidGone)
					{
						ModularShape.Destroy(yard.Host);
						yard.Host = null;
						yard.Stood = 0;
					}
					else if (yard.Stood < yard.Count && off < least)
					{
						least = off;
						next = yard;
					}
				}
				if (next == null)
				{
					return false;
				}
				if (next.Host == null)
				{
					next.Host = Child("Boxes", solid, solidLayer);
				}
				for (; next.Stood < next.Count; next.Stood++)
				{
					if ((next.Stood & 15) == 15 && clock.Elapsed.TotalMilliseconds > milliseconds)
					{
						// Sixteen at least, however little time there is.
						next.Stood++;
						StandOne(next, next.Stood - 1);
						return true;
					}
					StandOne(next, next.Stood);
				}
			}
		}

		private void StandOne(ModularShape.Yard yard, int index)
		{
			if (index < yard.Blocks.Count)
			{
				ModularBuilding.StandBlock(yard.Host, shape.Blocks[yard.Blocks[index]]);
			}
			else
			{
				ModularBuilding.StandSlope(yard.Host, shape.Slopes[yard.Slopes[index - yard.Blocks.Count]]);
			}
		}

		private bool Stands(Vector3 eye, Vector3 body)
		{
			foreach (ModularShape.Yard yard in yards)
			{
				if (yard.Stood < yard.Count && Away(yard.Box, body) < Foot)
				{
					return false;
				}
			}
			foreach (Held one in held)
			{
				if (solids && one.Solid == null && !one.NoSolid && Away(one.Part.Box, body) < Foot || one.Near == null && !one.NoNear && Away(one.Part.Box, eye) < Foot || one.Far == null && one.Middle == null && one.Near == null && !one.NoFar && Wants(one, eye))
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
				if (one.Near == null && !one.NoNear && seen < Near && seen + (seen < Foot ? -1e3f : 1e4f) < least && (seen < Foot || !Refused(one, eye) && Room(one, seen, eye)))
				{
					least = seen + (seen < Foot ? -1e3f : 1e4f);
					best = one;
					what = What.Near;
				}
				// Once there is something everywhere: before what is near but not close by, which is seen that way meanwhile.
				if (last > 1 && one.Middle == null && !one.NoMiddle && seen < Middle && (one.Near == null || seen >= MiddleAgain) && Wants(one, eye) && seen + 5e3f < least)
				{
					least = seen + 5e3f;
					best = one;
					what = What.Middle;
				}
				if (one.Far == null && !one.NoFar && seen < least && Wants(one, eye) && (last == 1 || seen >= FarAgain || one.Middle == null && (one.Near == null || one.NoMiddle)))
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
			job.Growth ??= Own();
			job.Work = what == What.Solid ? shape.BuildShell(best.Part.Part, job.Growth, job.Shells) : shape.BuildPart(best.Part.Part, what == What.Near ? 0 : what == What.Middle ? 1 : last, job.Growth, job.Made);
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
					break;
				case What.Middle:
					of.NoMiddle = job.Made.Count == 0;
					of.MiddleMeshes = new List<ModularShape.Drawn>(job.Made);
					of.Middle = of.NoMiddle ? null : Draw(of, job.Made, 1);
					break;
				default:
					of.NoFar = job.Made.Count == 0;
					of.FarMeshes = new List<ModularShape.Drawn>(job.Made);
					of.Far = of.NoFar ? null : Draw(of, job.Made, last);
					break;
			}
			of.Show();
		}

		private GameObject Draw(Held of, List<ModularShape.Drawn> meshes, int level)
		{
			GameObject host = Child($"{PartName}{of.Part.Part} {level}", look, lookLayer);
			foreach (ModularShape.Drawn drawn in meshes)
			{
				GameObject one = meshes.Count == 1 ? host : Child(drawn.Mesh.name, host.transform, lookLayer);
				drawn.Stand(one.transform);
				one.AddComponent<MeshFilter>().sharedMesh = drawn.Mesh;
				MeshRenderer renderer = one.AddComponent<MeshRenderer>();
				ModularBuilding.Dress(renderer, drawn, design.CastsShadow(drawn.Group));
				stood?.Invoke(drawn.Group, renderer);
			}
			return host;
		}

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
					if (seen > most && (Covered(one) || !Wants(one, eye)))
					{
						most = seen;
						farthest = one;
					}
				}
				if (farthest == null || sum <= MostNear * 23L / 20)
				{
					break;
				}
				Drop(ref farthest.Near, farthest.NearMeshes);
				farthest.Show();
				farthest.Refused = eye;
				farthest.RefusedOf = MostNear;
			}
			foreach (Held one in held)
			{
				float off = Away(one.Part.Box, eye);
				if (one.Near != null && off > NearGone && (Covered(one) || !Wants(one, eye)))
				{
					Drop(ref one.Near, one.NearMeshes);
					one.Show();
				}
				bool wanted = Wants(one, eye, RoundGone);
				if (one.Far != null && (!wanted || last > 1 && off < FarUnder && (one.Middle != null || one.Near != null && !one.NoMiddle)))
				{
					Drop(ref one.Far, one.FarMeshes);
				}
				if (one.Middle != null && (!wanted || off > MiddleGone && (one.Far != null || one.NoFar) || off < MiddleUnder && one.Near != null))
				{
					Drop(ref one.Middle, one.MiddleMeshes);
					one.Show();
				}
				if (one.Solid != null && Away(one.Part.Box, body) > SolidGone)
				{
					Drop(ref one.Solid, null);
					ModularShape.Destroy(one.Shell);
					one.Shell = null;
				}
			}
		}

		/// <summary>Whether there was no room for it when one stood here last.</summary>
		private bool Refused(Held one, Vector3 eye) => one.Refused is Vector3 at && one.RefusedOf == MostNear && (at - eye).sqrMagnitude < Again * Again;

		/// <summary>Whether something of it is still seen once it is no longer there in full.</summary>
		private static bool Covered(Held one) => one.Middle != null || one.Far != null || one.NoFar;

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
				Drop(ref one.Middle, one.MiddleMeshes);
				Drop(ref one.Near, one.NearMeshes);
				Drop(ref one.Solid, null);
				if (one.Shell != null)
				{
					ModularShape.Destroy(one.Shell);
				}
			}
			held.Clear();
			foreach (ModularShape.Yard yard in yards)
			{
				if (yard.Host != null)
				{
					ModularShape.Destroy(yard.Host);
				}
			}
			yards.Clear();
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
				if (one.Middle != null)
				{
					one.Middle.SetActive(on);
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
				one.MiddleMeshes?.ForEach(drawn => far += Of(drawn.Mesh));
				hard += Of(one.Shell);
			}
			return (near, far, hard, parts);
		}
	}
}
