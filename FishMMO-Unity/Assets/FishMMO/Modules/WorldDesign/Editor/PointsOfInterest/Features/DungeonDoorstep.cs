#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared.Core;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Keeps a dungeon's doorstep quiet: the fighters of a site with a dungeon's door in it camp out of sight of the door
	/// instead of around it, so a party can gather, read the dungeon's window and come back out without a fight.
	/// </summary>
	/// <remarks>
	/// <para><b>How far.</b> A creature notices up to 28 m away, wanders 15 m from its own spot and is scattered over a box up to
	/// 8 m to each side: <see cref="ClearMetres"/> leaves all of that short of the door.</para>
	/// <para><b>One camp.</b> The search starts in a direction drawn from the site itself, so the pack and its leader find the
	/// same place. It asks for dry, open, fairly level ground inside the scene, off every other site, and takes the nearest.</para>
	/// <para><b>Any kind of site.</b> A crypt, a barrow or a pyramid holds a dungeon as well as a dungeon entrance does, and some
	/// get their door only once everything else is built, so this looks for the door itself and runs last
	/// (<see cref="PointOfInterestEntrances.Mark"/>). A cave keeps its fighters: they are its inhabitants, met on the way in.</para>
	/// </remarks>
	public static class DungeonDoorstep
	{
		/// <summary>The nearest a camp's middle may stand to the door, metres.</summary>
		public const float ClearMetres = 60.0f;

		/// <summary>How much further out the search goes, metres.</summary>
		public const float SearchMetres = 56.0f;

		/// <summary>The most the ground may rise across a camp: its spawner finds the ground 4 m above and below its middle.</summary>
		public const float MostRiseMetres = 3.5f;

		/// <summary>The most a camp may lie above or below the door.</summary>
		public const float MostClimbMetres = 30.0f;

		private const float RingMetres = 8.0f;
		private const int Directions = 24;

		private static readonly PointOfInterestNpcRole[] Fighters = { PointOfInterestNpcRole.MonsterPack, PointOfInterestNpcRole.Elite };

		/// <summary>The dungeon's door a site's fighters keep off; false for a site without one, and for a cave.</summary>
		public static bool TryDoor(Transform site, PointOfInterestRecord record, out Vector3 door)
		{
			door = default;
			if (site == null || record == null || CaveShaper.TryForm(record.Kind, out _)
				|| !(site.GetComponentInChildren<IDungeonEntrance>(true) is Component entrance))
			{
				return false;
			}
			door = entrance.transform.position;
			return true;
		}

		/// <summary>
		/// Moves a built site's pack and elite off its dungeon's doorstep. Those already far enough stay where they are, so a
		/// second pass changes nothing.
		/// </summary>
		/// <param name="context">The site; its root, record and notes are used.</param>
		/// <param name="groundAt">The ground's height at (x, z).</param>
		/// <param name="barred">Whether nobody may camp at (x, z).</param>
		/// <returns>How many spawners were moved.</returns>
		public static int Clear(PointOfInterestSiteContext context, Func<float, float, float> groundAt, Func<float, float, bool> barred)
		{
			if (groundAt == null || !TryDoor(context.Root, context.Record, out Vector3 door))
			{
				return 0;
			}
			int moved = 0;
			foreach (PointOfInterestNpcRole role in Fighters)
			{
				string wanted = PointOfInterestFeatureKit.UniqueName(context, $"{role} Spawner");
				foreach (ObjectSpawner spawner in context.Root.GetComponentsInChildren<ObjectSpawner>(true))
				{
					if (spawner.gameObject.name != wanted)
					{
						continue;
					}
					float stands = Away(spawner.transform.position, door), half = spawner.BoundingBoxSize.x * 0.5f;
					if (stands >= ClearMetres - 0.5f)
					{
						continue;
					}
					if (!TryFind(door, context.Record.Id, ref half, groundAt, barred, out Vector3 camp))
					{
						PointOfInterestFeatureKit.Note(context, $"its {role} camps {stands:0} m from the dungeon's door: no open ground further out.");
						continue;
					}
					Settle(spawner, camp, half);
					moved++;
					PointOfInterestFeatureKit.Note(context, $"its {role} moved from {stands:0} m to {Away(camp, door):0} m from the dungeon's door, at {camp}, {half * 2.0f:0} m wide.");
				}
			}
			return moved;
		}

		/// <summary><see cref="Clear(PointOfInterestSiteContext, Func{float, float, float}, Func{float, float, bool})"/> on the ground of a site being built.</summary>
		public static int Clear(PointOfInterestSiteContext context)
		{
			return Clear(context, context.GroundAt,
				(x, z) => !context.InScene(x, z) || context.IsWet(x, z, 0.5f) || (context.SkyAt != null && context.SkyAt(x, z))
					|| OnAnotherSite(context.Points != null ? context.Points.Points : null, context.Record, x, z));
		}

		private static float Away(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

		/// <summary>
		/// Where a camp <paramref name="half"/> metres to each side stands, away from <paramref name="door"/>. A camp too wide for
		/// the country is made narrower first.
		/// </summary>
		/// <param name="door">The entrance.</param>
		/// <param name="siteId">Turns the search, the same way for every spawner of one site.</param>
		/// <param name="half">Half the camp's width, metres; set to what fits.</param>
		/// <param name="groundAt">The ground's height at (x, z).</param>
		/// <param name="barred">Whether nobody may camp at (x, z): water, a hole, another site, past the scene's edge.</param>
		/// <param name="camp">The camp's middle, on the ground.</param>
		/// <returns>False when no ground near the door will do.</returns>
		public static bool TryFind(Vector3 door, long siteId, ref float half, Func<float, float, float> groundAt, Func<float, float, bool> barred, out Vector3 camp)
		{
			float widest = half;
			int first = (int)(((siteId % Directions) + Directions) % Directions);
			foreach (float width in new[] { widest, Mathf.Max(3.0f, widest * 0.5f), Mathf.Min(3.0f, widest) })
			{
				for (float away = ClearMetres; away <= ClearMetres + SearchMetres; away += RingMetres)
				{
					for (int turn = 0; turn < Directions; turn++)
					{
						// Outward from the first direction to both sides, so spawners that must look further stay near each other.
						int step = (turn + 1) / 2 * (turn % 2 == 0 ? 1 : -1);
						float angle = (first + step) * Mathf.PI * 2.0f / Directions;
						float x = door.x + Mathf.Sin(angle) * away, z = door.z + Mathf.Cos(angle) * away;
						if (Fits(door, x, z, width, groundAt, barred, out float y))
						{
							half = width;
							camp = new Vector3(x, y, z);
							return true;
						}
					}
				}
			}
			camp = door;
			return false;
		}

		private static bool Fits(Vector3 door, float x, float z, float half, Func<float, float, float> groundAt, Func<float, float, bool> barred, out float y)
		{
			y = groundAt(x, z);
			if (Mathf.Abs(y - door.y) > MostClimbMetres)
			{
				return false;
			}
			for (int i = -1; i <= 1; i++)
			{
				for (int k = -1; k <= 1; k++)
				{
					float px = x + i * half, pz = z + k * half;
					if (barred(px, pz) || Mathf.Abs(groundAt(px, pz) - y) > MostRiseMetres)
					{
						return false;
					}
				}
			}
			return true;
		}

		/// <summary>Whether (x, z) lies on another site than <paramref name="own"/>.</summary>
		public static bool OnAnotherSite(IReadOnlyList<PointOfInterestRecord> sites, PointOfInterestRecord own, float x, float z)
		{
			if (sites == null)
			{
				return false;
			}
			foreach (PointOfInterestRecord site in sites)
			{
				if (site == null || site.Id == own.Id)
				{
					continue;
				}
				float dx = site.Position.x - x, dz = site.Position.z - z;
				if (dx * dx + dz * dz < site.Radius * site.Radius)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Stands a spawner at a camp <paramref name="half"/> metres to each side.</summary>
		public static void Settle(ObjectSpawner spawner, Vector3 camp, float half)
		{
			spawner.transform.position = camp;
			if (spawner.RandomSpawnPosition)
			{
				spawner.BoundingBoxSize = new Vector3(half * 2.0f, spawner.BoundingBoxSize.y, half * 2.0f);
			}
			EditorUtility.SetDirty(spawner.transform);
			EditorUtility.SetDirty(spawner);
		}
	}
}
#endif
