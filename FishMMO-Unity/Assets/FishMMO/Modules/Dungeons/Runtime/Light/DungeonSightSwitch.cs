#if !UNITY_SERVER || UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using FishMMO.Shared.Core;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// On what is seen of a standing dungeon: draws the rooms that can be seen from where the camera and the player are, and
	/// leaves the others out (<see cref="DungeonSight"/>). It works when one of them enters another cell or a door moves, and at
	/// no other time.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>From the player as well.</b> A camera that follows can be a cell behind them, in a wall or over a yard. What can be seen
	/// from either is drawn, and everything is when neither is inside.
	/// </para>
	/// <para>
	/// <b>Shadows.</b> A hidden room that can stand between the sun and what is seen still casts its shadow.
	/// </para>
	/// <para>
	/// <b>Late in the frame, not as the camera draws.</b> The pipeline gathers which renderers are on at the end of the frame's
	/// scripts: switched any later, a room would be missing for the first picture in it. The camera is placed before this runs.
	/// </para>
	/// </remarks>
	[DisallowMultipleComponent, DefaultExecutionOrder(10000)]
	internal sealed class DungeonSightSwitch : MonoBehaviour
	{
		private enum Drawn : byte
		{
			Whole,
			Shadow,
			Not,
		}

		private struct Part
		{
			public Renderer Renderer;
			public int Space;
			public ShadowCastingMode Casting;
			public Drawn Now;
		}

		private static readonly Cell Nowhere = new Cell(int.MinValue, 0, 0);
		private static Transform player;

		private DungeonBuilding building;
		private Part[] parts = System.Array.Empty<Part>();
		private DungeonLamps lamps;
		private Cell eye, body;
		private int doors;
		private bool whole = true;

		/// <summary>Draws all of it whatever is seen, for pictures and for finding faults.</summary>
		internal static bool DrawAll;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Follow()
		{
			player = null;
			DrawAll = false;
			IPlayerCharacter.OnStartLocalClient -= Started;
			IPlayerCharacter.OnStartLocalClient += Started;
			IPlayerCharacter.OnStopLocalClient -= Stopped;
			IPlayerCharacter.OnStopLocalClient += Stopped;
		}

		private static void Started(IPlayerCharacter character) => player = character.Transform;

		private static void Stopped(IPlayerCharacter character) => player = null;

		internal void Take(DungeonBuilding owner)
		{
			building = owner;
			var found = new List<Part>();
			foreach (Transform child in transform)
			{
				if (child.TryGetComponent(out MeshRenderer renderer) && SpaceOf(child.name, out int space))
				{
					found.Add(new Part { Renderer = renderer, Space = space, Casting = renderer.shadowCastingMode });
				}
			}
			parts = found.ToArray();
		}

		/// <summary>A joined mesh is named after its design, its space and its level.</summary>
		private static bool SpaceOf(string name, out int space)
		{
			space = -1;
			int level = name.LastIndexOf(' '), at = level > 0 ? name.LastIndexOf(' ', level - 1) : -1;
			return at >= 0 && int.TryParse(name.Substring(level + 1), NumberStyles.None, CultureInfo.InvariantCulture, out _)
				&& int.TryParse(name.Substring(at + 1, level - at - 1), NumberStyles.None, CultureInfo.InvariantCulture, out space);
		}

		private void LateUpdate()
		{
			DungeonLamps standing = building != null ? building.Lamps : null;
			Camera camera = Camera.main;
			if (DrawAll || standing == null || !standing.Ready || camera == null)
			{
				All();
				return;
			}
			Cell sees = CellAt(standing, camera.transform.position), stands = player != null ? CellAt(standing, player.position) : Nowhere;
			if (standing == lamps && sees == eye && stands == body && standing.DoorsMoved == doors)
			{
				return;
			}
			lamps = standing;
			eye = sees;
			body = stands;
			doors = standing.DoorsMoved;
			DungeonSight sight = standing.Sight;
			bool inside = sight.Holds(body);
			if (!sight.Holds(eye) && !(inside && sight.Near(eye)))
			{
				Whole();
				return;
			}
			sight.Forget();
			sight.Look(eye);
			if (inside && body != eye)
			{
				sight.Look(body);
			}
			sight.Settle();
			whole = false;
			for (int i = 0; i < parts.Length; i++)
			{
				Show(ref parts[i], sight.Sees(parts[i].Space) ? Drawn.Whole : sight.Shades(parts[i].Space) && parts[i].Casting != ShadowCastingMode.Off ? Drawn.Shadow : Drawn.Not);
			}
		}

		private static Cell CellAt(DungeonLamps lamps, Vector3 world) => DungeonLightField.CellOf(lamps.ToGrid.MultiplyPoint3x4(world));

		/// <summary>Draws everything, and looks afresh as soon as it can again.</summary>
		private void All()
		{
			lamps = null;
			Whole();
		}

		private void Whole()
		{
			for (int i = 0; i < parts.Length && !whole; i++)
			{
				Show(ref parts[i], Drawn.Whole);
			}
			whole = true;
		}

		private static void Show(ref Part part, Drawn wanted)
		{
			if (part.Now == wanted || part.Renderer == null)
			{
				return;
			}
			part.Now = wanted;
			part.Renderer.shadowCastingMode = wanted == Drawn.Shadow ? ShadowCastingMode.ShadowsOnly : part.Casting;
			part.Renderer.enabled = wanted != Drawn.Not;
		}
	}
}
#endif
