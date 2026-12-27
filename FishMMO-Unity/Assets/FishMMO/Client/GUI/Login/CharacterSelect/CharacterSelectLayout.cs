using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// Where the account's characters stand on the character select screen, how far back the camera has to be to see them
	/// all, and which of them a point on the screen is on. Pure arithmetic: no scene, no camera, no panel.
	/// </summary>
	/// <remarks>
	/// Distances are metres in the stand's own space: x to the viewer's right, z from the stand towards the viewer.
	/// </remarks>
	public static class CharacterSelectLayout
	{
		/// <summary>From one character to the next along the row.</summary>
		public const float Spacing = 1.25f;

		/// <summary>The row bends round the viewer on a circle of about this radius, so its ends are not further off than its middle.</summary>
		public const float BendRadius = 9f;

		/// <summary>Half the width kept in frame for each character: shoulders, what it holds, and a little air.</summary>
		public const float HalfWidth = 0.65f;

		/// <summary>The nearest the camera comes to the stand.</summary>
		public const float ClosestDistance = 4.2f;

		/// <summary>The nearest it comes to one shown alone, to be looked at while it is made.</summary>
		public const float ClosestAlone = 2.7f;

		/// <summary>From the camera to a face it looks at closely.</summary>
		public const float FaceDistance = 0.85f;

		/// <summary>The middle of a face over the head's joint, for a figure of a metre: how far up, and how far ahead.</summary>
		public const float FaceUp = 0.045f, FaceAhead = 0.04f;

		/// <summary>The camera's height over the stand.</summary>
		public const float EyeHeight = 1.65f;

		/// <summary>The height the camera looks at: under the chest, so the figures stand clear of the buttons along the bottom.</summary>
		public const float AimHeight = 1.0f;

		/// <summary>How much of the picture's width the row may fill.</summary>
		public const float WidthShare = 0.92f;

		/// <summary>Where character <paramref name="index"/> of <paramref name="count"/> stands: the first on the viewer's left.</summary>
		public static Vector2 Slot(int index, int count)
		{
			float x = (index - (count - 1) * 0.5f) * Spacing;
			return new Vector2(x, x * x / (2f * BendRadius));
		}

		/// <summary>How far outside the row's last character a torch stands, and how far in front of it.</summary>
		public const float TorchAside = 0.9f, TorchAhead = 0.15f;

		/// <summary>Half the width kept in the picture for a torch.</summary>
		public const float TorchHalfWidth = 0.2f;

		/// <summary>
		/// Where the torch at one end of the row stands: outside the last character and a little in front of it, so it
		/// lights the faces, hides nobody, and its flame is in the picture.
		/// </summary>
		/// <param name="side">-1 for the viewer's left, 1 for the right.</param>
		/// <param name="count">Characters standing.</param>
		public static Vector2 Torch(int side, int count)
		{
			Vector2 last = Slot(side < 0 ? 0 : Mathf.Max(0, count - 1), Mathf.Max(1, count));
			return new Vector2(last.x + side * TorchAside, last.y + TorchAhead);
		}

		/// <summary>
		/// How far in front of the stand the camera sees every one of <paramref name="count"/> characters, side to side.
		/// </summary>
		/// <param name="count">Characters standing.</param>
		/// <param name="verticalFieldOfView">The camera's vertical field of view, degrees.</param>
		/// <param name="aspect">The picture's width over its height.</param>
		/// <param name="closest">The nearest it comes, however few they are.</param>
		public static float CameraDistance(int count, float verticalFieldOfView, float aspect, float closest = ClosestDistance)
		{
			float across = Mathf.Tan(Mathf.Clamp(verticalFieldOfView, 1f, 170f) * 0.5f * Mathf.Deg2Rad) * Mathf.Max(0.1f, aspect) * WidthShare;
			float distance = closest;
			for (int i = 0; i < count; i++)
			{
				Vector2 slot = Slot(i, count);
				distance = Mathf.Max(distance, slot.y + (Mathf.Abs(slot.x) + HalfWidth) / across);
			}
			if (count > 1)
			{
				// The torches at the row's ends may stand right at the picture's edge.
				Vector2 torch = Torch(1, count);
				distance = Mathf.Max(distance, torch.y + (torch.x + TorchHalfWidth) * WidthShare / across);
			}
			return distance;
		}

		/// <summary>
		/// How far to the viewer's right the camera steps so that what it would have had in the middle of the picture is in
		/// the middle of the part a panel on the right leaves open.
		/// </summary>
		/// <param name="coveredRight">The share of the picture's width the panel covers.</param>
		/// <param name="distance">From the camera to the stand.</param>
		/// <param name="verticalFieldOfView">The camera's vertical field of view, degrees.</param>
		/// <param name="aspect">The picture's width over its height.</param>
		public static float SideStep(float coveredRight, float distance, float verticalFieldOfView, float aspect)
		{
			float halfWidth = distance * Mathf.Tan(Mathf.Clamp(verticalFieldOfView, 1f, 170f) * 0.5f * Mathf.Deg2Rad) * Mathf.Max(0.1f, aspect);
			return Mathf.Clamp01(coveredRight) * halfWidth;
		}

		/// <summary>
		/// A camera's viewport point (0 to 1, up) on a panel of this size (down), for a camera that fills the screen.
		/// </summary>
		public static Vector2 PanelPoint(Vector2 viewport, Vector2 panelSize)
		{
			return new Vector2(viewport.x * panelSize.x, (1f - viewport.y) * panelSize.y);
		}

		/// <summary>
		/// A character's part of the screen, from where its feet and the top of its head are drawn: as tall as it is, and
		/// wide enough to click its shoulders and arms.
		/// </summary>
		public static Rect ScreenRect(Vector2 feet, Vector2 head)
		{
			float height = Mathf.Abs(feet.y - head.y);
			float width = height * 0.6f;
			return new Rect((feet.x + head.x) * 0.5f - width * 0.5f, Mathf.Min(feet.y, head.y), width, height);
		}

		/// <summary>
		/// The character under <paramref name="point"/>: the one whose middle is nearest of those whose rectangle holds it,
		/// or -1 for none.
		/// </summary>
		public static int Pick(IReadOnlyList<Rect> characters, Vector2 point)
		{
			int best = -1;
			float nearest = float.MaxValue;
			for (int i = 0; i < characters.Count; i++)
			{
				if (!characters[i].Contains(point))
				{
					continue;
				}
				float off = Mathf.Abs(characters[i].center.x - point.x);
				if (off < nearest)
				{
					nearest = off;
					best = i;
				}
			}
			return best;
		}
	}
}
