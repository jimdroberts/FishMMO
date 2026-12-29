using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Where on a plot a ready-made structure may stand.
	/// </summary>
	/// <remarks>
	/// One set of rules for both sides: the build window colours its ghost with them, and the server decides with them. The
	/// server never takes the client's word for any of it. It runs the same rules over its own ground, its own list of what
	/// stands on the plot and its own idea of where the player is, so a forged request can only ask for a placement anybody
	/// could have made.
	/// </remarks>
	public static class PlotBuildRules
	{
		/// <summary>How far one press turns a structure, in degrees. Plots and structures are boxes along the world's axes.</summary>
		public const float TurnStep = 90f;

		/// <summary>How far from a step a turn may be and still count as it, in degrees: what a float loses on the way.</summary>
		public const float TurnTolerance = 0.5f;

		/// <summary>The largest turn taken seriously, in degrees. Past it a float no longer holds a quarter turn exactly.</summary>
		private const float LargestTurn = 36000f;

		/// <summary>How far from the plot's edge a builder may stand, in metres.</summary>
		public const float ReachMetres = 20f;

		/// <summary>How many structures one plot may hold.</summary>
		public const int MaxStructuresPerPlot = 32;

		/// <summary>The largest difference between the highest and the lowest ground under a structure, in metres.</summary>
		public const float MaxGroundStep = 0.6f;

		/// <summary>How much room the deed post keeps round it, in metres, so it can still be walked up to.</summary>
		public const float PostClearance = 1f;

		/// <summary>
		/// How far a structure may pass the plot's top or bottom, in metres. A lot's ground is not exactly at its post's
		/// height, and a house authored as tall as the plot allows must still stand on it.
		/// </summary>
		public const float HeightTolerance = 0.5f;

		/// <summary>The grid the build window moves a structure on, in metres.</summary>
		public const float PositionStep = 0.25f;

		/// <summary>
		/// How far an edge may be past where it should be and still count as on it, in metres. Bounds keep a centre and half a
		/// size, and a position is sent to the millimetre, so what was placed edge to edge comes back a hair off it.
		/// </summary>
		private const float Hair = 0.01f;

		/// <summary>How many steps a metre of a structure's height has: as fine as a position is sent, so that a house stands at the same height for everybody.</summary>
		private const float HeightSteps = 1000f;

		/// <summary>
		/// Finds the lowest and the highest ground under a footprint. False when some of it has no ground.
		/// </summary>
		public delegate bool GroundProbe(Bounds footprint, out float lowest, out float highest);

		/// <summary>True for a number that is neither infinite nor not-a-number.</summary>
		public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

		/// <summary>True when all three numbers are finite.</summary>
		public static bool IsFinite(Vector3 value) => IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);

		/// <summary>
		/// Turns a requested yaw into the allowed step it means, from 0 up to but not including 360.
		/// </summary>
		/// <returns>False for a yaw that is not a number, absurdly large, or between two steps.</returns>
		public static bool TrySnapYaw(float yaw, out float snapped)
		{
			snapped = 0f;
			if (!IsFinite(yaw) || Mathf.Abs(yaw) > LargestTurn)
			{
				return false;
			}
			float step = Mathf.Round(yaw / TurnStep) * TurnStep;
			if (Mathf.Abs(yaw - step) > TurnTolerance)
			{
				return false;
			}
			snapped = Mathf.Repeat(step, 360f);
			return true;
		}

		/// <summary>The yaw some presses of a turn button away from another (<see cref="TurnStep"/>).</summary>
		public static float Turn(float yaw, int steps) => Mathf.Repeat(yaw + (steps * TurnStep), 360f);

		/// <summary>How far a position is from a plot's edge over the ground, in metres; zero inside it.</summary>
		public static float DistanceTo(Bounds plot, Vector3 position)
		{
			float x = Mathf.Max(0f, Mathf.Max(plot.min.x - position.x, position.x - plot.max.x));
			float z = Mathf.Max(0f, Mathf.Max(plot.min.z - position.z, position.z - plot.max.z));
			return Mathf.Sqrt((x * x) + (z * z));
		}

		/// <summary>True when a builder standing at a position may build on a plot.</summary>
		public static bool IsInReach(Bounds plot, Vector3 position)
		{
			return IsFinite(position) && DistanceTo(plot, position) <= ReachMetres &&
				   position.y >= plot.min.y - ReachMetres && position.y <= plot.max.y + ReachMetres;
		}

		/// <summary>True when a structure would leave its plot's deed post less than <see cref="PostClearance"/>.</summary>
		public static bool CoversPost(Bounds structure, Vector3 post)
		{
			return DistanceTo(structure, post) < PostClearance;
		}

		/// <summary>True when a structure lies inside its plot over the ground, whatever its height.</summary>
		private static bool IsInsideLot(Bounds structure, Bounds plot)
		{
			return structure.min.x >= plot.min.x - Hair && structure.max.x <= plot.max.x + Hair &&
				   structure.min.z >= plot.min.z - Hair && structure.max.z <= plot.max.z + Hair;
		}

		/// <summary>True when two structures would share ground. Touching sides do not.</summary>
		public static bool SharesGround(Bounds a, Bounds b)
		{
			return a.min.x < b.max.x - Hair && b.min.x < a.max.x - Hair &&
				   a.min.z < b.max.z - Hair && b.min.z < a.max.z - Hair;
		}

		/// <summary>
		/// Where the build window puts a structure for a point on the ground: on its grid (<see cref="PositionStep"/>), and
		/// pushed in from the plot's edge as far as it has to be when the point is on the plot. Help for the hand, not a rule.
		/// </summary>
		/// <param name="plot">The plot's volume.</param>
		/// <param name="origin">What positions on the plot are measured from.</param>
		/// <param name="template">The structure.</param>
		/// <param name="point">The point, in the world.</param>
		/// <param name="yaw">Which way it faces.</param>
		/// <returns>The position relative to <paramref name="origin"/>, at its height.</returns>
		public static Vector3 Settle(Bounds plot, Vector3 origin, PlotStructureTemplate template, Vector3 point, float yaw)
		{
			Vector3 local = PlotPlacement.ToLocal(origin, point);
			local = new Vector3(Mathf.Round(local.x / PositionStep) * PositionStep, 0f, Mathf.Round(local.z / PositionStep) * PositionStep);
			if (DistanceTo(plot, point) > 0f)
			{
				return local;
			}

			Bounds bounds = template.GetBounds(PlotPlacement.ToWorld(origin, local), yaw);
			local.x += PushIn(bounds.min.x, bounds.max.x, plot.min.x, plot.max.x);
			local.z += PushIn(bounds.min.z, bounds.max.z, plot.min.z, plot.max.z);
			return local;
		}

		/// <summary>How far a stretch must move to lie inside another; nothing when it is the longer one.</summary>
		private static float PushIn(float low, float high, float from, float to)
		{
			if (high - low > to - from)
			{
				return 0f;
			}
			return low < from ? from - low : high > to ? to - high : 0f;
		}

		/// <summary>
		/// Decides whether a structure may stand where it is asked for, and at what height and turn.
		/// </summary>
		/// <param name="plot">The plot's volume.</param>
		/// <param name="origin">What positions on the plot are measured from: the foundation's own position.</param>
		/// <param name="post">Where the deed post stands, or null when the plot's object marks its middle and has none to keep clear.</param>
		/// <param name="template">The structure.</param>
		/// <param name="localPosition">Where it is asked for, relative to <paramref name="origin"/>. Its height is replaced by the ground's.</param>
		/// <param name="yaw">The turn asked for; replaced by the exact step.</param>
		/// <param name="standing">What already stands on the plot.</param>
		/// <param name="ground">How the ground is found.</param>
		/// <param name="bounds">The volume the structure would fill.</param>
		/// <remarks>
		/// The rules that need no ground come first: the answer names the first thing wrong, and "outside your plot" says more
		/// about a house held over the street than whatever the street happens to be made of.
		/// </remarks>
		public static PlotPlacementResult Evaluate(
			Bounds plot,
			Vector3 origin,
			Vector3? post,
			PlotStructureTemplate template,
			ref Vector3 localPosition,
			ref float yaw,
			IReadOnlyList<Bounds> standing,
			GroundProbe ground,
			out Bounds bounds)
		{
			bounds = default;

			if (template == null)
			{
				return PlotPlacementResult.UnknownStructure;
			}
			if (!IsFinite(localPosition))
			{
				return PlotPlacementResult.InvalidPosition;
			}
			if (!TrySnapYaw(yaw, out float snapped))
			{
				return PlotPlacementResult.InvalidTurn;
			}
			yaw = snapped;
			localPosition.y = 0f;
			bounds = template.GetBounds(PlotPlacement.ToWorld(origin, localPosition), yaw);

			if (!IsInsideLot(bounds, plot))
			{
				return PlotPlacementResult.OutOfBounds;
			}
			if (post.HasValue && CoversPost(bounds, post.Value))
			{
				return PlotPlacementResult.CoversPost;
			}
			if (standing != null)
			{
				for (int i = 0; i < standing.Count; i++)
				{
					if (SharesGround(bounds, standing[i]))
					{
						return PlotPlacementResult.Occupied;
					}
				}
			}

			if (ground == null || !ground(bounds, out float lowest, out float highest) || highest - lowest > MaxGroundStep)
			{
				return PlotPlacementResult.NotLevel;
			}

			localPosition.y = Mathf.Round((highest - origin.y) * HeightSteps) / HeightSteps;
			bounds = template.GetBounds(PlotPlacement.ToWorld(origin, localPosition), yaw);
			if (bounds.min.y < plot.min.y - HeightTolerance || bounds.max.y > plot.max.y + HeightTolerance)
			{
				return PlotPlacementResult.OutOfBounds;
			}
			return PlotPlacementResult.Allowed;
		}

		/// <summary>
		/// Decides whether a structure may stand on a plot in the scene, measuring the ground in that plot's own copy of it.
		/// </summary>
		public static PlotPlacementResult Evaluate(
			PlotFoundation foundation,
			PlotStructureTemplate template,
			ref Vector3 localPosition,
			ref float yaw,
			IReadOnlyList<Bounds> standing,
			out Bounds bounds)
		{
			bounds = default;
			if (foundation == null)
			{
				return PlotPlacementResult.UnknownPlot;
			}
			Bounds plot = foundation.Bounds;
			PhysicsScene physics = foundation.gameObject.scene.GetPhysicsScene();
			return Evaluate(plot, foundation.transform.position, PostOf(foundation), template, ref localPosition, ref yaw, standing,
				(Bounds footprint, out float lowest, out float highest) => PlotGround.TryMeasure(physics, footprint, plot, out lowest, out highest),
				out bounds);
		}

		/// <summary>
		/// Where a plot's deed post stands, or null when its object marks the plot's middle: such a plot has no post at its
		/// edge, and keeping its middle clear would leave no room for a house.
		/// </summary>
		public static Vector3? PostOf(PlotFoundation foundation)
		{
			Vector3 offset = foundation.CentreOffset;
			return offset.x == 0f && offset.z == 0f ? (Vector3?)null : foundation.transform.position;
		}

		/// <summary>
		/// A placement verdict as the answer to a request.
		/// </summary>
		/// <remarks>
		/// Two enums rather than one, because they answer different questions.
		/// <see cref="PlotPlacementResult"/> is shared arithmetic about geometry; <see cref="HousingResult"/>
		/// is the reply to any housing request at all. Here, so that the build window's own verdict and the
		/// server's refusal are put to the player in the same words.
		/// </remarks>
		public static HousingResult ToHousingResult(PlotPlacementResult verdict)
		{
			switch (verdict)
			{
				case PlotPlacementResult.Allowed:
					return HousingResult.Success;
				case PlotPlacementResult.UnknownPlot:
					return HousingResult.UnknownPlot;
				case PlotPlacementResult.NotTheOwner:
					return HousingResult.NotPermitted;
				case PlotPlacementResult.NotBuilding:
					return HousingResult.NotBuilding;
				case PlotPlacementResult.OutOfBounds:
					return HousingResult.DoesNotFit;
				case PlotPlacementResult.Occupied:
					return HousingResult.SpaceTaken;
				case PlotPlacementResult.NotLevel:
					return HousingResult.GroundNotLevel;
				case PlotPlacementResult.TooFar:
					return HousingResult.TooFar;
				case PlotPlacementResult.CoversPost:
					return HousingResult.BlocksPost;
				case PlotPlacementResult.PlotFull:
					return HousingResult.PlotFull;
				default:
					return HousingResult.BadRequest;
			}
		}

		/// <summary>
		/// The volumes of the structures on a plot, for the overlap rule. One whose template is not in this build is left out.
		/// </summary>
		public static void CollectBounds(Vector3 origin, IReadOnlyList<HousingPlacedStructure> structures, List<Bounds> into)
		{
			into.Clear();
			for (int i = 0; i < structures.Count; i++)
			{
				if (TryGetBounds(origin, structures[i], out Bounds bounds))
				{
					into.Add(bounds);
				}
			}
		}

		/// <summary>The volume one standing structure fills, or false when its template is not in this build.</summary>
		public static bool TryGetBounds(Vector3 origin, in HousingPlacedStructure placed, out Bounds bounds)
		{
			PlotStructureTemplate template = PlotStructureTemplate.Get<PlotStructureTemplate>(placed.TemplateID);
			if (template == null)
			{
				bounds = default;
				return false;
			}
			bounds = template.GetBounds(PlotPlacement.ToWorld(origin, placed.LocalPosition), placed.Yaw);
			return true;
		}
	}
}
