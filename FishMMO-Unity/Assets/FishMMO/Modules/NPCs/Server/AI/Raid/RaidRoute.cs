using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// A raid party's route: points on the NavMesh every few tens of metres along a real path from where it musters to the
	/// town, which a march walks one point at a time (<see cref="AIController.BeginMarch"/>) and a retreat walks back.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Built once per raid.</b> One synchronous NavMesh path query (<c>NavMesh.CalculatePath</c>) gives the path's
	/// corners; the corners are cut into points <c>step</c> metres apart (<see cref="Resample"/>) and each is snapped onto
	/// the NavMesh. A path that cannot be found, or only partly, falls back on the straight line for the rest, so a party
	/// always has somewhere to walk; each of its marchers still paths every leg for itself. The NavMesh is the shared
	/// static world every stacked copy of a scene walks, so the route serves every copy.
	/// </para>
	/// <para>Main thread: the scratch path and corner buffer are shared.</para>
	/// </remarks>
	public static class RaidRoute
	{
		/// <summary>The most path corners read; a longer path is cut there and joined to the end by a straight line.</summary>
		public const int MaxCorners = 256;

		/// <summary>The default spacing of route points, metres.</summary>
		public const float DefaultStep = 25f;

		/// <summary>How far from the destination the NavMesh is searched for it, metres.</summary>
		public const float EndSampleRadius = 4f;

		private static NavMeshPath scratchPath;
		private static readonly Vector3[] corners = new Vector3[MaxCorners];

		/// <summary>
		/// Builds the route from <paramref name="from"/> to <paramref name="to"/> into <paramref name="into"/>: NavMesh points
		/// every <paramref name="step"/> metres along the path, the last one the destination itself (snapped). The start is
		/// not included.
		/// </summary>
		/// <param name="scene">The scene instance the route is for; must be loaded.</param>
		/// <param name="from">Where the party starts (its muster point).</param>
		/// <param name="to">Where it goes (the town centre).</param>
		/// <param name="step">Metres between points; 0 or less uses <see cref="DefaultStep"/>.</param>
		/// <param name="into">Cleared, then filled.</param>
		/// <returns>False when <paramref name="to"/> is off the NavMesh (or the scene is not loaded); <paramref name="into"/> is empty then.</returns>
		public static bool TryBuild(Scene scene, Vector3 from, Vector3 to, float step, List<Vector3> into)
		{
			if (into == null)
			{
				return false;
			}
			into.Clear();
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return false;
			}
			if (step <= 0f)
			{
				step = DefaultStep;
			}
			if (!AIController.TrySampleNavMesh(to, out Vector3 end, EndSampleRadius))
			{
				return false;
			}
			Vector3 start = AIController.TrySampleNavMesh(from, out Vector3 sampledStart, EndSampleRadius) ? sampledStart : from;

			int count = 0;
			scratchPath ??= new NavMeshPath();
			if (NavMesh.CalculatePath(start, end, AIController.LandAreas, scratchPath) && scratchPath.status != NavMeshPathStatus.PathInvalid)
			{
				count = scratchPath.GetCornersNonAlloc(corners);
			}
			if (count < 2)
			{
				corners[0] = start;
				corners[1] = end;
				count = 2;
			}
			else if (FlatSqr(corners[count - 1], end) > 1f)
			{
				// A partial (or cut) path: on in a straight line from where it stops.
				if (count == corners.Length)
				{
					count--;
				}
				corners[count++] = end;
			}

			Resample(corners, count, step, into);

			// Each point onto the NavMesh near the line; one that finds none stays (its marcher's own request samples wider).
			float snap = Mathf.Max(2f, step * 0.25f);
			for (int i = 0; i < into.Count - 1; i++)
			{
				if (AIController.TrySampleNavMesh(into[i], out Vector3 snapped, snap))
				{
					into[i] = snapped;
				}
			}
			if (into.Count > 0)
			{
				into[into.Count - 1] = end;
			}
			return into.Count > 0;
		}

		/// <summary>
		/// Cuts a polyline into points <paramref name="step"/> metres apart along it, measured from its first point, which
		/// is not included; the last point is always its end, and a final point closer than a quarter step to the end is
		/// replaced by the end rather than kept beside it. Pure and allocation-free past <paramref name="into"/>'s growth.
		/// </summary>
		/// <param name="polyline">The polyline's points.</param>
		/// <param name="count">How many of them to use (at least 2 for anything to come out).</param>
		/// <param name="step">Metres between points; must be positive.</param>
		/// <param name="into">Appended to.</param>
		public static void Resample(IReadOnlyList<Vector3> polyline, int count, float step, List<Vector3> into)
		{
			if (polyline == null || into == null || count < 2 || step <= 0f)
			{
				return;
			}
			count = Mathf.Min(count, polyline.Count);
			int first = into.Count;
			float sinceLast = 0f;
			for (int i = 1; i < count; i++)
			{
				Vector3 a = polyline[i - 1];
				Vector3 b = polyline[i];
				float length = Vector3.Distance(a, b);
				if (length <= 0.0001f)
				{
					continue;
				}
				float along = step - sinceLast;
				while (along < length)
				{
					into.Add(Vector3.Lerp(a, b, along / length));
					along += step;
				}
				sinceLast = length - (along - step);
			}

			Vector3 end = polyline[count - 1];
			int last = into.Count - 1;
			if (last >= first && Vector3.Distance(into[last], end) < step * 0.25f)
			{
				into[last] = end;
			}
			else if (last < first || Vector3.Distance(into[last], end) > 0.0001f)
			{
				into.Add(end);
			}
		}

		private static float FlatSqr(Vector3 a, Vector3 b)
		{
			return RaidOrderRules.FlatSqr(a, b);
		}
	}
}
