#if UNITY_EDITOR
using System.Collections.Generic;
using Nucleus.Integrations.Unity.Interest;
using Nucleus.Integrations.Unity.Systems;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Attaches <see cref="CharacterPositionHistory"/> to every predicted character prefab.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Uses <see cref="PrefabUtility"/> rather than editing prefab YAML. Hand-editing that YAML is
	/// how this component first went in, and it went onto the wrong GameObject on every prefab: a
	/// prefab's root is the object whose Transform has no parent, which is frequently <b>not</b> the
	/// first <c>GameObject</c> block in the file. The component imported fine and simply hung off a
	/// child, where nothing looks for it. Going through the API removes the entire class of mistake.
	/// </para>
	/// <para>
	/// Idempotent — prefabs that already carry the component are skipped, so this is safe to re-run
	/// after adding new character prefabs.
	/// </para>
	/// </remarks>
	public static class LagCompensationWiringTool
	{
		private static readonly string[] SearchRoots =
		{
			"Assets/Prefabs/Shared/Entity/PlayableCharacters",
			"Assets/Prefabs/Shared/Entity/NPCs",
		};

		/// <summary>
		/// Adds the history component to every predicted character prefab that lacks one.
		/// </summary>
		[DashboardTool(DashboardToolAttribute.Maintenance, "Attach Position History To Characters", Section = "Prediction Wiring", Order = 0, Tooltip = "Adds the lag-compensation history component to every predicted character prefab that lacks one.", Confirm = "Add position history to every predicted character prefab that lacks it?")]
		public static void AttachToCharacters()
		{
			List<string> added = new List<string>();
			List<string> skipped = new List<string>();

			foreach (string guid in AssetDatabase.FindAssets("t:Prefab", SearchRoots))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				GameObject root = PrefabUtility.LoadPrefabContents(path);
				if (root == null)
				{
					continue;
				}

				try
				{
					// Only characters are rewound. A prefab without a prediction controller has no
					// authoritative per-tick position worth recording.
					if (root.GetComponent<NetworkSystemObject>() == null ||
						root.GetComponent<CharacterPredictionController>() == null)
					{
						continue;
					}

					if (root.GetComponent<CharacterPositionHistory>() != null)
					{
						skipped.Add(root.name);
						continue;
					}

					root.AddComponent<CharacterPositionHistory>();
					PrefabUtility.SaveAsPrefabAsset(root, path);
					added.Add(root.name);
				}
				finally
				{
					PrefabUtility.UnloadPrefabContents(root);
				}
			}

			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();

			Debug.Log($"[LagCompensationWiringTool] added={added.Count} ({string.Join(", ", added)}) " +
				$"alreadyPresent={skipped.Count} ({string.Join(", ", skipped)})");
		}
		/// <summary>
		/// Attaches a <see cref="NetworkInterestObject"/> with the matching distance condition to every playable-character and
		/// world-item prefab that lacks one.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This is the interest-management half of the migration. Every scene-budget projection in
		/// the plan assumes a culled visible set; without an interest object on the player
		/// prefabs the "visible peers" figure is the whole population and every client pays the
		/// all-visible row. NPC prefabs already carry their conditions (100 m interactable, 100 m monster);
		/// this brings players (100 m) and world items (40 m) in line, using the condition assets
		/// under <c>Assets/Settings/ObserverConditions</c>.
		/// </para>
		/// <para>
		/// The condition is an <see cref="AuthoredClassifiedDistanceCondition"/> appended to the interest object's condition
		/// list through <see cref="SerializedObject"/>, so Unity's own dirtying applies. FishNet's observer also took an
		/// override type and a host visibility flag; neither is set here. Idempotent: a prefab that already has an interest
		/// object keeps it, and a condition already in the list is not added twice.
		/// </para>
		/// </remarks>
		[DashboardTool(DashboardToolAttribute.Maintenance, "Attach Observers To Players And World Items", Section = "Prediction Wiring", Order = 1, Tooltip = "Adds the interest object and distance condition to player and world item prefabs. Idempotent.", Confirm = "Add observers to player and world item prefabs?")]
		public static void AttachObserversToPlayersAndWorldItems()
		{
			(string root, string conditionPath)[] targets =
			{
				("Assets/Prefabs/Shared/Entity/PlayableCharacters",
				 "Assets/Settings/ObserverConditions/PlayerDistanceCondition.asset"),
				("Assets/Prefabs/Shared/Entity/Interactables/World Items",
				 "Assets/Settings/ObserverConditions/WorldItemDistanceCondition.asset"),
			};

			List<string> report = new List<string>();

			foreach ((string root, string conditionPath) in targets)
			{
				ClassifiedDistanceCondition condition = AssetDatabase.LoadAssetAtPath<ClassifiedDistanceCondition>(conditionPath);
				if (condition == null)
				{
					Debug.LogError($"[LagCompensationWiringTool] condition asset missing: {conditionPath}");
					continue;
				}

				foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { root }))
				{
					string path = AssetDatabase.GUIDToAssetPath(guid);
					GameObject prefab = PrefabUtility.LoadPrefabContents(path);
					if (prefab == null)
					{
						continue;
					}

					try
					{
						if (prefab.GetComponent<NetworkSystemObject>() == null)
						{
							continue;
						}

						NetworkInterestObject observer = prefab.GetComponent<NetworkInterestObject>();
						bool added = false;
						if (observer == null)
						{
							observer = prefab.AddComponent<NetworkInterestObject>();
							added = true;
						}

						SerializedObject so = new SerializedObject(observer);
						SerializedProperty conditions = so.FindProperty("_conditions");

						bool conditionAdded = false;
						if (conditions != null)
						{
							bool present = false;
							for (int i = 0; i < conditions.arraySize; i++)
							{
								if (conditions.GetArrayElementAtIndex(i).managedReferenceValue is AuthoredClassifiedDistanceCondition authored &&
									authored.Condition == condition)
								{
									present = true;
									break;
								}
							}
							if (!present)
							{
								int index = conditions.arraySize;
								conditions.InsertArrayElementAtIndex(index);
								SerializedProperty element = conditions.GetArrayElementAtIndex(index);
								// A new instance: the inserted element would otherwise share the reference of the one before it.
								element.managedReferenceValue = new AuthoredClassifiedDistanceCondition();
								so.ApplyModifiedPropertiesWithoutUndo();
								so.Update();
								SerializedProperty asset = conditions.GetArrayElementAtIndex(index).FindPropertyRelative("condition");
								if (asset != null)
								{
									asset.objectReferenceValue = condition;
								}
								conditionAdded = true;
							}
						}

						so.ApplyModifiedPropertiesWithoutUndo();
						if (added || conditionAdded)
						{
							PrefabUtility.SaveAsPrefabAsset(prefab, path);
						}

						report.Add($"{prefab.name}: observerAdded={added} conditionAdded={conditionAdded} ({condition.name})");
					}
					finally
					{
						PrefabUtility.UnloadPrefabContents(prefab);
					}
				}
			}

			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
			Debug.Log("[LagCompensationWiringTool] " + string.Join(" | ", report));
		}

		/// <summary>
		/// Writes onto every character prefab's <see cref="CharacterPositionHistory"/> which model it wears (its avatar's
		/// name, the key of its baked hitbox tracks) and where that model sits under its MeshRoot.
		/// </summary>
		/// <remarks>
		/// <para>
		/// What lets a scene server build that carries no model still place a character's per-bone hitboxes: an NPC's model
		/// is part of its prefab (scaled per kind of NPC), a player's is its race's placeholder model, loaded under the
		/// MeshRoot at its origin on clients only. Without a binding the server reads a live model when there is one, or the
		/// default humanoid for a player (<see cref="CharacterHitboxTracker"/>).
		/// </para>
		/// <para>
		/// Idempotent: a prefab whose binding already matches is not saved.
		/// </para>
		/// </remarks>
		[DashboardTool(DashboardToolAttribute.Maintenance, "Bind Hitbox Models To Characters", Section = "Prediction Wiring", Order = 3, Tooltip = "Writes each character prefab's model (for its baked hitbox tracks) onto its position history. Idempotent.", Confirm = "Write the hitbox model binding onto every character prefab?")]
		public static void BindHitboxModels()
		{
			var playerModels = new Dictionary<GameObject, GameObject>();
			foreach (string raceGuid in AssetDatabase.FindAssets("t:RaceTemplate"))
			{
				RaceTemplate race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(AssetDatabase.GUIDToAssetPath(raceGuid));
				GameObject model = race != null && race.PlaceholderModel != null ? race.PlaceholderModel.editorAsset as GameObject : null;
				if (race != null && race.Prefab != null && model != null)
				{
					playerModels[race.Prefab] = model;
				}
			}

			List<string> bound = new List<string>();
			List<string> unchanged = new List<string>();
			List<string> none = new List<string>();
			foreach (string guid in AssetDatabase.FindAssets("t:Prefab", SearchRoots))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
				GameObject root = PrefabUtility.LoadPrefabContents(path);
				if (root == null)
				{
					continue;
				}
				try
				{
					CharacterPositionHistory history = root.GetComponent<CharacterPositionHistory>();
					if (history == null)
					{
						continue;
					}
					FishMMO.Shared.Core.ICharacter character = root.GetComponent<FishMMO.Shared.Core.ICharacter>();
					Transform meshRoot = character != null && character.MeshRoot != null ? character.MeshRoot : root.transform;
					string key = null;
					Vector3 position = Vector3.zero;
					Quaternion rotation = Quaternion.identity;
					float scale = 1f;

					CharacterModel live = CharacterAnimationController.FindLiveModel(meshRoot);
					Animator animator = live != null ? live.GetComponent<Animator>() : null;
					if (animator != null && animator.avatar != null)
					{
						key = animator.avatar.name;
						Transform model = live.transform;
						position = meshRoot.InverseTransformPoint(model.position);
						rotation = Quaternion.Inverse(meshRoot.rotation) * model.rotation;
						float parent = Mathf.Abs(meshRoot.lossyScale.y);
						scale = parent > 1e-6f ? Mathf.Abs(model.lossyScale.y) / parent : 1f;
					}
					else if (asset != null && playerModels.TryGetValue(asset, out GameObject raceModel))
					{
						Animator raceAnimator = raceModel.GetComponent<Animator>();
						key = raceAnimator != null && raceAnimator.avatar != null ? raceAnimator.avatar.name : null;
					}

					if (string.IsNullOrEmpty(key))
					{
						none.Add(root.name);
						continue;
					}
					if (history.HitboxModelKey == key && SameBinding(history, position, rotation, scale))
					{
						unchanged.Add(root.name);
						continue;
					}
					history.SetHitboxBinding(key, position, rotation, scale);
					PrefabUtility.SaveAsPrefabAsset(root, path);
					bound.Add($"{root.name} ({key}, scale {scale:0.###})");
				}
				finally
				{
					PrefabUtility.UnloadPrefabContents(root);
				}
			}

			AssetDatabase.SaveAssets();
			Debug.Log($"[LagCompensationWiringTool] hitbox models bound={bound.Count} ({string.Join(", ", bound)}) " +
				$"unchanged={unchanged.Count} noModel={none.Count} ({string.Join(", ", none)})");
		}

		/// <summary>True when the history's serialized model pose already matches (to a tenth of a millimetre).</summary>
		private static bool SameBinding(CharacterPositionHistory history, Vector3 position, Quaternion rotation, float scale)
		{
			var so = new SerializedObject(history);
			Vector3 heldPosition = so.FindProperty("hitboxModelPosition").vector3Value;
			Quaternion heldRotation = so.FindProperty("hitboxModelRotation").quaternionValue;
			float heldScale = so.FindProperty("hitboxModelScale").floatValue;
			return (heldPosition - position).sqrMagnitude < 1e-8f && Quaternion.Angle(heldRotation, rotation) < 0.01f &&
				Mathf.Abs(heldScale - scale) < 1e-4f;
		}
	}
}
#endif
