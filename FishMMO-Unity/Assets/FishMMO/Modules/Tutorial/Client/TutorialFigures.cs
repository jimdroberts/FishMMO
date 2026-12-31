using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// Who is only drawn: the chasers behind a runner, and the player on the ferry. The server knows nothing of them and
	/// nothing collides with them.
	/// </summary>
	internal sealed class TutorialFigures
	{
		private sealed class Chaser
		{
			/// <summary>Somebody of a race, or null for an animal.</summary>
			public CharacterSelectFigure Figure;
			/// <summary>The animal, once its model is there.</summary>
			public WildlifeFigure Animal;
			public Transform Root;
			/// <summary>To the side of the way, metres.</summary>
			public float Aside;
			/// <summary>Further back than the first, metres.</summary>
			public float Behind;
			public float Along = float.NaN;
			public Vector3 Velocity;
		}

		/// <summary>They never come nearer than this, metres along the way, and hang back no further than that.</summary>
		private const float Nearest = 11f, Furthest = 26f;

		private const float FastestRun = 7f;

		private readonly List<Chaser> chasers = new List<Chaser>();
		private readonly GameObject root = new GameObject("Tutorial Figures");
		private CharacterSelectFigure passenger;

		/// <summary>Starts loading the chasers. They stand out of sight until <see cref="Chase"/> places them.</summary>
		public void Bring(IReadOnlyList<TutorialFigure> who)
		{
			for (int i = 0; i < who.Count; ++i)
			{
				TutorialFigure figure = who[i];
				float aside = (i % 2 == 0 ? -1f : 1f) * (0.8f + 0.5f * i), behind = 2.6f * i;
				if (figure?.Animal != null)
				{
					BringAnimal(figure.Animal, new Chaser { Aside = aside, Behind = behind });
					continue;
				}
				if (figure?.Race == null)
				{
					continue;
				}
				var details = new CharacterDetails
				{
					CharacterName = $"Chaser {i + 1}",
					RaceTemplateID = figure.Race.ID,
					Gender = figure.Gender,
					ModelIndex = figure.ModelIndex,
					EquippedItems = new List<EquippedItemEntry>(),
				};
				foreach (EquippableItemTemplate worn in figure.Wears)
				{
					if (worn != null)
					{
						details.EquippedItems.Add(new EquippedItemEntry { Slot = worn.Slot, TemplateID = worn.ID });
					}
				}
				var made = new CharacterSelectFigure(details, i, root.transform);
				made.Root.position = Vector3.down * 5000f;
				chasers.Add(new Chaser { Figure = made, Root = made.Root, Aside = aside, Behind = behind });
			}
		}

		private void BringAnimal(WildlifeTemplate species, Chaser chaser)
		{
			if (!species.HasModel)
			{
				Debug.LogWarning($"[Tutorial] '{species.name}' has no model to run after anybody.");
				return;
			}
			chaser.Root = new GameObject(species.name).transform;
			chaser.Root.SetParent(root.transform, false);
			chaser.Root.position = Vector3.down * 5000f;
			chasers.Add(chaser);
			AddressableLoadProcessor.LoadPrefabAsync(species.Model, prefab =>
			{
				// Sent away before its model came.
				if (prefab == null || chaser.Root == null)
				{
					return;
				}
				chaser.Animal = WildlifeFigure.Create(prefab, chaser.Root, chaser.Behind, species.ModelScale, species.ModelTint);
				if (chaser.Animal != null)
				{
					BaseCharacter.ApplyVisualLayer(chaser.Animal.GameObject);
				}
			});
		}

		/// <summary>Runs them along <paramref name="way"/> after somebody at <paramref name="runner"/>.</summary>
		public void Chase(IReadOnlyList<Transform> way, Vector3 runner, float deltaTime)
		{
			if (chasers.Count == 0 || way.Count < 2)
			{
				return;
			}
			float ahead = AlongWay(way, runner);
			foreach (Chaser chaser in chasers)
			{
				if (chaser.Figure != null && chaser.Figure.ReadyToBuild)
				{
					chaser.Figure.Build();
				}
				float nearest = ahead - Nearest - chaser.Behind;
				if (float.IsNaN(chaser.Along))
				{
					chaser.Along = ahead - Furthest - chaser.Behind;
				}
				float before = chaser.Along;
				// Always gaining, never there: they slow as they come close, and a runner who gets away brings them on.
				float speed = Mathf.Clamp((nearest - chaser.Along) * 1.5f, 0f, FastestRun);
				chaser.Along = Mathf.Max(chaser.Along + speed * deltaTime, ahead - Furthest - chaser.Behind);
				bool seen = chaser.Along > 0f;
				Vector3 at = PointAt(way, Mathf.Max(0f, chaser.Along), out Vector3 forward);
				at += Vector3.Cross(Vector3.up, forward) * chaser.Aside;
				if (seen && way[0].gameObject.scene.GetPhysicsScene().Raycast(at + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 14f, ~0, QueryTriggerInteraction.Ignore))
				{
					at.y = ground.point.y;
				}
				else if (!seen)
				{
					at = Vector3.down * 5000f;
				}
				Transform body = chaser.Root;
				bool jumped = (body.position - at).sqrMagnitude > 9f;
				float y = jumped ? at.y : Mathf.MoveTowards(body.position.y, at.y, 9f * deltaTime);
				chaser.Velocity = forward * (deltaTime > 0f && !jumped ? Mathf.Min(FastestRun, (chaser.Along - before) / deltaTime) : 0f);
				body.SetPositionAndRotation(new Vector3(at.x, y, at.z), Quaternion.LookRotation(forward));
				chaser.Figure?.Pose(new CharacterMotion { Grounded = true, StillWater = float.NaN, Velocity = chaser.Velocity }, deltaTime);
				chaser.Animal?.Animate(chaser.Velocity.magnitude, 0f, -1f, deltaTime);
			}
		}

		/// <summary>Sends the chasers away; whoever sits on the ferry stays.</summary>
		public void SendAway()
		{
			foreach (Chaser chaser in chasers)
			{
				chaser.Figure?.Dispose();
				chaser.Animal?.Dispose();
				if (chaser.Figure == null && chaser.Root != null)
				{
					Object.Destroy(chaser.Root.gameObject);
				}
			}
			chasers.Clear();
		}

		/// <summary>Draws <paramref name="character"/> standing at <paramref name="seat"/>, as they look now.</summary>
		public void Seat(IPlayerCharacter character, Transform seat)
		{
			if (passenger != null || seat == null)
			{
				return;
			}
			var details = new CharacterDetails
			{
				CharacterName = character.CharacterName,
				RaceTemplateID = character.RaceID,
				Gender = character.Gender,
				ModelIndex = character.ModelIndex,
				Features = character is PlayerCharacter player ? player.Features : default,
				EquippedItems = new List<EquippedItemEntry>(),
			};
			if (character.TryGet(out IEquipmentController equipment))
			{
				foreach (Item item in equipment.Items)
				{
					if (item?.Template is EquippableItemTemplate worn)
					{
						details.EquippedItems.Add(new EquippedItemEntry { Slot = worn.Slot, TemplateID = worn.ID });
					}
				}
			}
			passenger = new CharacterSelectFigure(details, 0, seat);
		}

		/// <summary>Whether whoever is to be seated is drawn.</summary>
		public bool Seated => passenger != null && passenger.Settled;

		public void Tick(float deltaTime)
		{
			if (passenger != null)
			{
				if (passenger.ReadyToBuild)
				{
					passenger.Build();
				}
				passenger.Pose(deltaTime);
			}
		}

		/// <summary>After the animation: feet on the ground.</summary>
		public void LateTick(float deltaTime)
		{
			foreach (Chaser chaser in chasers)
			{
				chaser.Figure?.Place(deltaTime);
			}
			passenger?.Place(deltaTime);
		}

		public void Dispose()
		{
			SendAway();
			passenger?.Dispose();
			passenger = null;
			Object.Destroy(root);
		}

		/// <summary>How far along <paramref name="way"/> a position is, metres: at the nearest point of it.</summary>
		public static float AlongWay(IReadOnlyList<Transform> way, Vector3 position)
		{
			float best = float.MaxValue, along = 0f, sum = 0f;
			for (int i = 0; i + 1 < way.Count; ++i)
			{
				Vector3 from = way[i].position, to = way[i + 1].position - from;
				float length = to.magnitude;
				float t = length > 0.001f ? Mathf.Clamp01(Vector3.Dot(position - from, to) / (length * length)) : 0f;
				float distance = (from + to * t - position).sqrMagnitude;
				if (distance < best)
				{
					best = distance;
					along = sum + length * t;
				}
				sum += length;
			}
			return along;
		}

		/// <summary>The point <paramref name="along"/> metres along <paramref name="way"/>, and which way it goes there, level.</summary>
		public static Vector3 PointAt(IReadOnlyList<Transform> way, float along, out Vector3 forward)
		{
			forward = Vector3.forward;
			for (int i = 0; i + 1 < way.Count; ++i)
			{
				Vector3 from = way[i].position, to = way[i + 1].position - from;
				float length = to.magnitude;
				if (along <= length || i + 2 == way.Count)
				{
					Vector3 level = new Vector3(to.x, 0f, to.z);
					forward = level.sqrMagnitude > 1e-6f ? level.normalized : Vector3.forward;
					return from + (length > 0.001f ? to * Mathf.Clamp01(along / length) : Vector3.zero);
				}
				along -= length;
			}
			return way.Count > 0 ? way[way.Count - 1].position : Vector3.zero;
		}
	}
}
