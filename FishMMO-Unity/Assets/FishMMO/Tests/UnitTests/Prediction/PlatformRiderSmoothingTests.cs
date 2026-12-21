using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Integrations.Unity.Components;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the presentation contract between a rider and a moving deck: the rider is drawn through a graphical smoother
	/// with a flat glide of <see cref="InterpolationTicks"/>, the lag every deck and ship is drawn at
	/// (FloatingBoats.VisualInterpolationTicks), so the visible deck and the visible rider trail their simulation by the
	/// same amount.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The report behind this ("the platform shifts you over a bit as it switches direction", "jittery with a player on
	/// it") was not a simulation defect: a reversal is predicted correctly. What differed was the PRESENTATION: a deck drawn
	/// with a lag that grows with ping while the owner's character was not smoothed at all. The deck's lag points along the
	/// direction of travel, so the gap between the visible deck and the rider it carried flipped sign at every reversal,
	/// and a rider stepping at tick rate on a per-frame-smooth deck sawtoothed one tick of travel every tick.
	/// </para>
	/// <para>
	/// The fix is parity. Each playable prefab has a <c>Smoothing</c> node between the root and <c>MeshRoot</c>, the child
	/// graphic of the root's <see cref="GraphicalSmoother"/>, whose fixed glide equals <see cref="InterpolationTicks"/>.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class PlatformRiderSmoothingTests
	{
		/// <summary>
		/// Ticks the visual trails the simulation by, for the rider AND for every platform deck and
		/// ship (FloatingBoats.VisualInterpolationTicks).
		/// One: the least a glide between two simulated positions can trail by. It was two (never judged in play), which
		/// tolerated a tick landing a frame late without the visual stalling, at ~66 ms of visual latency on the player's
		/// own movement; and one is as far as that goes without drawing the body AHEAD of the simulation. Change it here and
		/// the prefabs, the ships' constant and any deck must follow.
		/// </summary>
		public const byte InterpolationTicks = 1;

		private static readonly string[] PlayablePrefabs =
		{
			"Assets/Prefabs/Shared/Entity/PlayableCharacters/Human.prefab",
			"Assets/Prefabs/Shared/Entity/PlayableCharacters/Elf.prefab",
			"Assets/Prefabs/Shared/Entity/PlayableCharacters/Orc.prefab",
		};

		/// <summary>
		/// Every playable prefab's root smooths a child graphic: a direct child of the root at local identity, under which
		/// the mesh root, the camera follow point and the name labels all live, and no second smoother competes with it.
		/// </summary>
		[Test]
		public void PlayablePrefabs_SmoothTheMeshUnderTheGraphicalObject()
		{
			foreach (string path in PlayablePrefabs)
			{
				GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(path));
				LogAssert.IsNotNull(prefab, $"{path} did not load.");

				GraphicalSmoother smoother = prefab.GetComponent<GraphicalSmoother>();
				LogAssert.IsTrue(smoother != null, $"{path}: no GraphicalSmoother on the root, so the owner steps at tick rate on a " +
					"per-frame-smooth deck: the jitter and end-of-run shift of the platform report.");
				UnityEditor.SerializedObject so = new UnityEditor.SerializedObject(smoother);
				LogAssert.IsTrue(so.FindProperty("_childGraphicEnabled").boolValue,
					$"{path}: the smoother must move a child graphic, not the root the motor and the camera read.");
				Transform graphical = so.FindProperty("_childGraphic").objectReferenceValue as Transform;
				LogAssert.IsTrue(graphical != null,
					$"{path}: the smoother's child graphic is unassigned, so nothing is smoothed.");
				LogAssert.AreSame(prefab.transform, graphical.parent,
					$"{path}: the graphical object must be a direct child of the character root.");
				LogAssert.IsTrue(graphical.localPosition == Vector3.zero && graphical.localRotation == Quaternion.identity,
					$"{path}: the graphical object must rest at local identity, or the mesh is offset from the collider.");

				KCCController controller = prefab.GetComponent<KCCController>();
				LogAssert.IsNotNull(controller, $"{path}: no KCCController.");
				LogAssert.IsNotNull(controller.MeshRoot, $"{path}: KCCController.MeshRoot unassigned.");
				LogAssert.AreSame(graphical, controller.MeshRoot.parent,
					$"{path}: MeshRoot must be a child of the graphical object, not of the root.");
				LogAssert.IsNotNull(controller.CameraAnchor, $"{path}: KCCController.CameraAnchor unassigned.");
				LogAssert.IsTrue(controller.CameraAnchor.IsChildOf(graphical),
					$"{path}: the camera follow point must descend from the graphical object, or the camera " +
					"keeps stepping at tick rate while the mesh under it is smooth.");

				ICharacter character = prefab.GetComponent<ICharacter>();
				LogAssert.IsNotNull(character, $"{path}: no ICharacter.");
				LogAssert.AreSame(controller.MeshRoot, character.MeshRoot,
					$"{path}: BaseCharacter.MeshRoot and KCCController.MeshRoot disagree.");

				LogAssert.IsNotNull(FindChild(graphical, "NameLabels"),
					$"{path}: NameLabels must descend from the graphical object.");

				LogAssert.AreEqual(1, prefab.GetComponentsInChildren<GraphicalSmoother>(true).Length,
					$"{path}: a second GraphicalSmoother would smooth the same visual twice.");
			}
		}

		/// <summary>
		/// The owner's smoothing is flat and equals the deck's: a fixed glide (never one that grows with the round trip) of
		/// <see cref="InterpolationTicks"/>. Position and rotation both step at tick rate and both must be smoothed.
		/// </summary>
		[Test]
		public void PlayablePrefabs_OwnerInterpolationMatchesTheDeck()
		{
			foreach (string path in PlayablePrefabs)
			{
				GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(path));
				GraphicalSmoother smoother = prefab.GetComponent<GraphicalSmoother>();
				LogAssert.IsTrue(smoother != null, $"{path}: no GraphicalSmoother on the root.");
				UnityEditor.SerializedObject so = new UnityEditor.SerializedObject(smoother);

				LogAssert.AreEqual((int)SmoothingDurationMode.Fixed, so.FindProperty("_smoothingDurationMode").intValue,
					$"{path}: the glide must be fixed: one that grows with ping trails the simulation by a different distance " +
					"from the deck, and the gap flips at every reversal.");
				// A fixed glide of 0 seconds is one tick, the least it rounds up to.
				LogAssert.AreEqual(1, (int)InterpolationTicks, "a glide of more than one tick needs a duration authored here");
				LogAssert.AreEqual(0f, so.FindProperty("_smoothingDurationSeconds").floatValue,
					$"{path}: the glide must last {InterpolationTicks} tick, the deck's interpolation.");

				int smoothed = so.FindProperty("_smoothedPoseFlags").intValue;
				const int positionAndRotation = (int)(SmoothedPoseFlags.Position | SmoothedPoseFlags.Rotation);
				LogAssert.IsTrue((smoothed & positionAndRotation) == positionAndRotation,
					$"{path}: owner smoothing must cover position and rotation (has {smoothed}).");
			}
		}

		private static Transform FindChild(Transform parent, string name)
		{
			foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
			{
				if (child != parent && child.name == name)
				{
					return child;
				}
			}
			return null;
		}
	}
}
