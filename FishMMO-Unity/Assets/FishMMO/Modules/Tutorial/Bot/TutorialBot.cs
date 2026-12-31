using System.Collections.Generic;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameClient = FishMMO.Client.Client;

namespace FishMMO.Bot
{
	/// <summary>
	/// Plays a race's tutorial from the film to the starting location as a player would: walks, jumps, picks up, wears,
	/// fights, loots, trades and crafts, with the same input and the same messages. Nothing is granted to it.
	/// </summary>
	/// <remarks>
	/// Started with <c>-botTutorial</c>. It writes a line for every step it finishes, with the seconds it took, and ends with
	/// exit code 0 at the starting location, or 6 when a step is not done in <see cref="StepSeconds"/>.
	/// </remarks>
	public sealed class TutorialBot : IBotErrand
	{
		private const float StepSeconds = 120f, ArriveSeconds = 180f;
		private const float EyeHeight = 1.6f;
		private const float ActEvery = 1.2f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Install()
		{
			BotErrands.Make = options => options.Tutorial ? new TutorialBot(options.Seed) : null;
		}

		private readonly int seed;
		private readonly float startedAt = Time.realtimeSinceStartup;
		private IPlayerCharacter character;
		private bool listening;
		private TutorialStateBroadcast heard;
		private bool hasHeard;
		private float askAt;
		private TutorialTemplate tutorial;
		private TutorialStep step;
		private int stepIndex = -1;
		private float stepSince;
		private float nextActAt;
		private float releaseAt = -1f;
		private int stepsDone, jumps, blows, falls;
		private string doing = "arriving";

		// What the tick's input is made from.
		private Vector3 goal;
		private bool walking, sprinting;
		private float closeEnough;
		private Vector3? lookAt;
		private bool jumpHeld;
		private float jumpWaitUntil;
		private Vector3 lastPosition;

		public int? Outcome { get; private set; }

		public TutorialBot(int seed)
		{
			this.seed = seed;
		}

		private static void Say(string text) => Debug.Log($"[TutorialBot] {text}");

		public string Describe()
		{
			return $"tutorial {(step != null ? $"step {stepIndex} ({step.Id})" : heard.State.ToString())} for {Time.realtimeSinceStartup - stepSince:0} s, {doing}; " +
				$"{stepsDone} steps done, {jumps} jumps, {falls} falls, {blows} blows";
		}

		public void Begin(IPlayerCharacter who)
		{
			character = who;
			hasHeard = false;
			askAt = 0f;
			stepSince = Time.realtimeSinceStartup;
			step = null;
			stepIndex = -1;
			walking = false;
			lookAt = null;
			lastPosition = who.Transform.position;
			if (!listening)
			{
				listening = true;
				GameClient.NetworkManager.MessageManager.RegisterMessageHandler<TutorialStateBroadcast>(OnState);
			}
			Say($"in '{who.GameObject.scene.name}' as '{who.CharacterName}'.");
		}

		private void OnState(in MessageContext context, TutorialStateBroadcast msg)
		{
			float now = Time.realtimeSinceStartup;
			bool first = !hasHeard;
			hasHeard = true;
			heard = msg;
			tutorial = TutorialTemplate.Get<TutorialTemplate>(msg.TemplateID);
			int index = msg.State == TutorialState.Playing ? msg.Step : -1;
			if (index == stepIndex && !first)
			{
				return;
			}
			if (step != null)
			{
				stepsDone++;
				Say($"DONE step {stepIndex} ({step.Id}) in {now - stepSince:0.0} s at {character.Transform.position:0.0}");
			}
			else if (first)
			{
				Say($"state {msg.State}, step {msg.Step}, tips {msg.TipsSeen}");
			}
			stepIndex = index;
			step = tutorial != null ? tutorial.StepAt(index) : null;
			stepSince = now;
			nextActAt = now + 0.6f;
			walking = false;
			lookAt = null;
		}

		private void End(int code, string why)
		{
			if (Outcome == null)
			{
				Say($"{(code == 0 ? "FINISHED" : "FAILED")} after {Time.realtimeSinceStartup - startedAt:0} s: {why}. {Describe()}");
				Outcome = code;
			}
		}

		// ── Every frame ───────────────────────────────────────────────────────

		public void Update(float now)
		{
			if (character == null || character.GameObject == null || Outcome != null)
			{
				return;
			}
			if (releaseAt >= 0f && now >= releaseAt)
			{
				releaseAt = -1f;
				if (character.TryGet(out IAbilityController held))
				{
					held.Release();
				}
			}
			if (!hasHeard)
			{
				if (now >= askAt)
				{
					askAt = now + 3f;
					GameClient.Broadcast(new TutorialReadyBroadcast(), Channel.Reliable);
				}
				if (now - stepSince > ArriveSeconds)
				{
					End(6, "the server never said where the character stands");
				}
				return;
			}
			if (heard.State == TutorialState.Done)
			{
				Arrived();
				return;
			}
			if (heard.State != TutorialState.Playing || step == null)
			{
				End(6, $"state {heard.State} without a step");
				return;
			}
			if (now - stepSince > StepSeconds)
			{
				End(6, $"stuck at step {stepIndex} ({step.Id})");
				return;
			}
			Vector3 at = character.Transform.position;
			if (Vector3.Distance(at, lastPosition) > 5f && step.Phase == 1)
			{
				falls++;
				Say($"put back from {lastPosition:0.0} to {at:0.0}");
			}
			lastPosition = at;
			TutorialStage stage = TutorialStage.In(character.GameObject.scene);
			if (stage == null)
			{
				doing = "no stage in this scene";
				return;
			}
			Play(stage, now);
		}

		/// <summary>The end: at the starting location, with what a new player should have by now.</summary>
		private void Arrived()
		{
			var missing = new List<string>();
			if (string.Equals(character.GameObject.scene.name, tutorial != null ? tutorial.SceneName : null))
			{
				missing.Add("still in the tutorial's scene");
			}
			if (tutorial == null || !Wears(tutorial.Weapon))
			{
				missing.Add("no weapon in hand");
			}
			if (StartingAbility() == 0)
			{
				missing.Add("no starting ability");
			}
			End(missing.Count == 0 ? 0 : 6, missing.Count == 0 ? $"at the starting location in '{character.GameObject.scene.name}'" : string.Join(", ", missing));
		}

		// ── Each goal ─────────────────────────────────────────────────────────

		private void Play(TutorialStage stage, float now)
		{
			TutorialMarker marker = stage.Find(step.Marker);
			bool act = now >= nextActAt;
			walking = false;
			lookAt = null;
			switch (step.Goal)
			{
				case TutorialGoal.WatchFilm:
				case TutorialGoal.OpenWindows:
				case TutorialGoal.ReadCards:
				case TutorialGoal.Leave:
					doing = "looking on";
					if (act && now - stepSince > 2f)
					{
						Report();
						Acted(now);
					}
					break;
				case TutorialGoal.Reach:
					doing = $"on the way to {step.Marker}";
					WalkTo(marker.Place.position, 0.4f);
					break;
				case TutorialGoal.HaveItem when string.IsNullOrEmpty(step.Encounter):
					doing = $"fetching {step.Subject.name}";
					if (Approach(marker.Place.position, 1.2f) && act)
					{
						WorldItem lying = Nearest<WorldItem>(marker.Place.position, 4f);
						if (lying != null)
						{
							Interact(lying.ID);
						}
						Acted(now);
					}
					break;
				case TutorialGoal.HaveItem:
					Loot(now, act, marker);
					break;
				case TutorialGoal.WearItem:
					doing = $"putting on {step.Subject.name}";
					if (act && TryFind((BaseItemTemplate)step.Subject, out int slot, out Item item) && item.Template is EquippableItemTemplate worn &&
						character.TryGet(out IEquipmentController equipment))
					{
						equipment.RequestEquip(item, slot, InventoryType.Inventory, worn.Slot);
						Acted(now);
					}
					break;
				case TutorialGoal.ChooseAbility:
					doing = "choosing an ability";
					if (act)
					{
						AbilityTemplate choice = tutorial.StartingAbilities[(int)((uint)seed % (uint)tutorial.StartingAbilities.Count)].Ability;
						Say($"chooses {choice.Name}");
						GameClient.Broadcast(new TutorialChooseAbilityBroadcast { AbilityTemplateID = choice.ID }, Channel.Reliable);
						Acted(now);
					}
					break;
				case TutorialGoal.AbilityOnBar:
					doing = "putting the ability on the bar";
					if (act && StartingAbility() != 0)
					{
						SetBar(2, ReferenceButtonType.Ability, StartingAbility());
						Acted(now);
					}
					break;
				case TutorialGoal.Hit:
				case TutorialGoal.Defeat:
					Fight(now, act, marker);
					break;
				case TutorialGoal.KnowTemplate:
					doing = "reading the scroll";
					if (act && TryFind(item => item is KnowledgeScrollTemplate scroll && scroll.AbilityTemplates.Contains((BaseAbilityTemplate)step.Subject), out _, out Item read) &&
						character.TryGet(out IAbilityController reader))
					{
						reader.ActivateConsumable(read);
						nextActAt = now + 5f;
					}
					break;
				case TutorialGoal.SellItem:
					doing = "selling";
					if (Trade(marker, act, out Merchant buyer) && TryFind((BaseItemTemplate)step.Subject, out int sold, out _))
					{
						GameClient.Broadcast(new MerchantSellBroadcast { InteractableID = buyer.ID, Slot = sold, Quantity = 1 }, Channel.Reliable);
					}
					break;
				case TutorialGoal.ItemOnBar:
					doing = "buying";
					if (TryFind((BaseItemTemplate)step.Subject, out int bought, out _))
					{
						if (act)
						{
							SetBar(3, ReferenceButtonType.Inventory, bought);
							Acted(now);
						}
					}
					else if (Trade(marker, act, out Merchant seller))
					{
						Buy(seller, MerchantTabType.Item, seller.Template.Items.IndexOf((BaseItemTemplate)step.Subject));
					}
					break;
				case TutorialGoal.KnowEffect:
					doing = "buying the effect";
					if (Trade(marker, act, out Merchant teacher))
					{
						Buy(teacher, MerchantTabType.AbilityEvent, teacher.Template.AbilityEvents.IndexOf((AbilityEvent)step.Subject));
					}
					break;
				case TutorialGoal.CraftAbility:
					Craft(now, act, marker);
					break;
			}
		}

		private void Acted(float now) => nextActAt = now + ActEvery;

		private void Report()
		{
			GameClient.Broadcast(new TutorialReportBroadcast { Step = stepIndex, Report = TutorialReport.StepDone }, Channel.Reliable);
		}

		private static void Interact(long id) => GameClient.Broadcast(new InteractableBroadcast { InteractableID = id }, Channel.Reliable);

		private void Loot(float now, bool act, TutorialMarker marker)
		{
			NPC body = FindEnemy(marker.Place.position, 40f, alive: false);
			if (body == null)
			{
				// Beaten before this character came back: it stands there again and must be beaten again.
				Fight(now, act, marker);
				return;
			}
			doing = "searching the body";
			if (Approach(body.transform.position, 1.6f) && act)
			{
				Interact(body.ID);
				GameClient.Broadcast(new CorpseLootTakeAllBroadcast { InteractableID = body.ID }, Channel.Reliable);
				Acted(now);
			}
		}

		private void Fight(float now, bool act, TutorialMarker marker)
		{
			NPC enemy = FindEnemy(marker.Place.position, 40f, alive: true);
			if (enemy == null)
			{
				doing = "waiting for the enemy";
				Approach(marker.Place.position, 4f);
				return;
			}
			long own = 0;
			// The last ability made for a throw; else the starting one, with fists between.
			bool throwing = step.Goal == TutorialGoal.Hit && tutorial.Steps.Exists(s => s.Goal == TutorialGoal.CraftAbility && tutorial.IndexOf(s.Id) < stepIndex);
			if (throwing)
			{
				AbilityTemplate crafted = (AbilityTemplate)tutorial.Steps.FindLast(s => s.Goal == TutorialGoal.CraftAbility).Subject;
				own = Learned(crafted.ID);
			}
			own = own != 0 ? own : StartingAbility();
			float reach = throwing ? 7f : 1.5f;
			doing = $"fighting {enemy.name} at {Vector3.Distance(enemy.transform.position, character.Transform.position):0.0} m";
			bool there = Approach(enemy.transform.position, reach);
			lookAt = enemy.transform.position + Vector3.up;
			if (!there || !character.TryGet(out IAbilityController abilities) || now < nextActAt)
			{
				return;
			}
			long punch = 0;
			if (!throwing && character.TryGet(out IAbilityKnowledgeController knowledge))
			{
				foreach (KeyValuePair<long, Ability> known in knowledge.KnownAbilities)
				{
					if (known.Value?.Template != null && known.Value.Template.Name == "Punch")
					{
						punch = known.Key;
					}
				}
			}
			foreach (long id in new[] { own, punch })
			{
				if (id == 0)
				{
					continue;
				}
				bool held = abilities.RequiresHeld(id);
				if (abilities.Activate(id, held))
				{
					blows++;
					if (held)
					{
						releaseAt = now + 0.8f;
					}
					break;
				}
			}
			nextActAt = now + 0.4f;
		}

		private bool Trade(TutorialMarker marker, bool act, out Merchant merchant)
		{
			merchant = null;
			if (!Approach(marker.Place.position, 2f) || !act)
			{
				return false;
			}
			merchant = NearestComponent<Merchant>(marker.Place.position, 8f);
			Acted(Time.realtimeSinceStartup);
			if (merchant == null)
			{
				doing = "nobody here trades";
				return false;
			}
			Interact(merchant.ID);
			return true;
		}

		private static void Buy(Merchant merchant, MerchantTabType tab, int index)
		{
			if (index < 0)
			{
				Say($"'{merchant.name}' does not sell it ({tab}).");
				return;
			}
			GameClient.Broadcast(new MerchantPurchaseBroadcast { InteractableID = merchant.ID, Index = index, Type = tab, Quantity = 1 }, Channel.Reliable);
		}

		private void Craft(float now, bool act, TutorialMarker marker)
		{
			doing = "crafting";
			if (!Approach(marker.Place.position, 2f) || !act)
			{
				return;
			}
			AbilityCrafter crafter = NearestComponent<AbilityCrafter>(marker.Place.position, 8f);
			Acted(now);
			if (crafter == null)
			{
				doing = "nobody here crafts";
				return;
			}
			var effects = new List<int>();
			foreach (TutorialStep earlier in tutorial.Steps)
			{
				if (earlier.Goal == TutorialGoal.KnowEffect)
				{
					effects.Add(((AbilityEvent)earlier.Subject).ID);
				}
			}
			Interact(crafter.ID);
			GameClient.Broadcast(new AbilityCraftBroadcast { InteractableID = crafter.ID, TemplateID = ((AbilityTemplate)step.Subject).ID, Events = effects.ToArray() }, Channel.Reliable);
		}

		// ── What it has ───────────────────────────────────────────────────────

		private bool TryFind(BaseItemTemplate wanted, out int slot, out Item item) => TryFind(template => template == wanted, out slot, out item);

		private bool TryFind(System.Predicate<BaseItemTemplate> wanted, out int slot, out Item item)
		{
			slot = -1;
			item = null;
			if (!character.TryGet(out IInventoryController inventory) || inventory.Items == null)
			{
				return false;
			}
			for (int i = 0; i < inventory.Items.Count; ++i)
			{
				if (inventory.TryGetItem(i, out Item held) && held?.Template != null && wanted(held.Template))
				{
					slot = i;
					item = held;
					return true;
				}
			}
			return false;
		}

		private bool Wears(BaseItemTemplate item) => item != null && character.TryGet(out IEquipmentController equipment) && equipment.ContainsItem(item);

		private long Learned(int templateID)
		{
			if (character.TryGet(out IAbilityKnowledgeController knowledge) && knowledge.KnownAbilities != null)
			{
				foreach (KeyValuePair<long, Ability> known in knowledge.KnownAbilities)
				{
					if (known.Value?.Template != null && known.Value.Template.ID == templateID)
					{
						return known.Key;
					}
				}
			}
			return 0;
		}

		private long StartingAbility()
		{
			if (tutorial != null)
			{
				foreach (TutorialAbilityOption option in tutorial.StartingAbilities)
				{
					long id = option.Ability != null ? Learned(option.Ability.ID) : 0;
					if (id != 0)
					{
						return id;
					}
				}
			}
			return 0;
		}

		private static void SetBar(int slot, ReferenceButtonType type, long reference)
		{
			GameClient.Broadcast(new HotkeySetBroadcast { HotkeyData = new HotkeyData { Type = (byte)type, Slot = slot, ReferenceID = reference } }, Channel.Reliable);
		}

		// ── Who is there ──────────────────────────────────────────────────────

		private static T Nearest<T>(Vector3 to, float within) where T : Component
		{
			T best = null;
			float nearest = within * within;
			foreach (KeyValuePair<long, ISceneObject> pair in SceneObject.Objects)
			{
				if (pair.Value is T found && found != null && found.gameObject.activeInHierarchy && (found.transform.position - to).sqrMagnitude < nearest)
				{
					nearest = (found.transform.position - to).sqrMagnitude;
					best = found;
				}
			}
			return best;
		}

		private static T NearestComponent<T>(Vector3 to, float within) where T : Component
		{
			T best = null;
			float nearest = within * within;
			foreach (T found in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
			{
				if ((found.transform.position - to).sqrMagnitude < nearest)
				{
					nearest = (found.transform.position - to).sqrMagnitude;
					best = found;
				}
			}
			return best;
		}

		/// <summary>The nearest enemy to its marker: the tutorial's own have no spawner in the scene, its shopkeepers trade.</summary>
		private static NPC FindEnemy(Vector3 to, float within, bool alive)
		{
			NPC best = null;
			float nearest = within * within;
			foreach (KeyValuePair<long, ISceneObject> pair in SceneObject.Objects)
			{
				if (!(pair.Value is NPC npc) || npc == null || !npc.isActiveAndEnabled || !npc.IsSpawned || npc.GetComponent<Merchant>() != null || npc.GetComponent<AbilityCrafter>() != null ||
					npc.IsCorpse == alive)
				{
					continue;
				}
				float distance = (npc.transform.position - to).sqrMagnitude;
				if (distance < nearest)
				{
					nearest = distance;
					best = npc;
				}
			}
			return best;
		}

		// ── Walking ───────────────────────────────────────────────────────────

		private bool Approach(Vector3 place, float near)
		{
			Vector3 to = place - character.Transform.position;
			if (to.x * to.x + to.z * to.z <= near * near && Mathf.Abs(to.y) < 3f)
			{
				lookAt = place + Vector3.up;
				return true;
			}
			WalkTo(place, near);
			return false;
		}

		private void WalkTo(Vector3 place, float near)
		{
			goal = place;
			closeEnough = near;
			walking = true;
			sprinting = step.Id == "sprint";
		}

		public KCCInputReplicateData Input(float tickDelta)
		{
			if (character == null || character.Transform == null)
			{
				return new KCCInputReplicateData(0f, 0f, 1 << (int)KCCMoveFlags.IsActualData, Vector3.zero, Quaternion.identity);
			}
			Vector3 at = character.Transform.position;
			Vector3 eye = at + Vector3.up * EyeHeight;
			int flags = 1 << (int)KCCMoveFlags.IsActualData;
			float forward = 0f;
			Vector3 look = lookAt.HasValue ? lookAt.Value - eye : character.Transform.forward;

			Vector3 to = goal - at;
			to.y = 0f;
			if (walking && to.magnitude > closeEnough)
			{
				Vector3 aim = NextPoint(at) - at;
				aim.y = 0f;
				if (aim.sqrMagnitude > 0.01f)
				{
					look = aim.normalized;
					look.y = -0.15f;
					forward = 1f;
				}
				bool grounded = character.Motor != null && character.Motor.GroundingStatus.IsStableOnGround;
				if (sprinting)
				{
					flags |= 1 << (int)KCCMoveFlags.Sprint;
				}
				if (grounded && !jumpHeld && Time.realtimeSinceStartup >= jumpWaitUntil && (GapAhead(at, aim.normalized) || StepAhead(at, aim.normalized)))
				{
					jumpHeld = true;
					jumps++;
					jumpWaitUntil = Time.realtimeSinceStartup + 0.35f;
				}
				if (jumpHeld)
				{
					flags |= 1 << (int)KCCMoveFlags.Jump;
					jumpHeld = grounded && Time.realtimeSinceStartup < jumpWaitUntil;
				}
			}
			else
			{
				jumpHeld = false;
			}
			Quaternion rotation = look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look) : Quaternion.identity;
			// As in first person: what the middle of the screen shows is what the character looks at.
			return new KCCInputReplicateData(forward, 0f, flags, eye, rotation);
		}

		/// <summary>The next point to walk to: along the scene's way while the goal lies further along it, then straight.</summary>
		private Vector3 NextPoint(Vector3 at)
		{
			TutorialStage stage = TutorialStage.In(character.GameObject.scene);
			if (stage == null || stage.Way.Count < 2)
			{
				return goal;
			}
			float mine = Along(stage.Way, at), its = Along(stage.Way, goal);
			if (Mathf.Abs(its - mine) < 2.5f || Vector3.Distance(at, goal) < 3f)
			{
				return goal;
			}
			return PointAt(stage.Way, mine + Mathf.Sign(its - mine) * 1.8f);
		}

		private bool Below(Vector3 from, float metres)
		{
			return character.GameObject.scene.GetPhysicsScene().Raycast(from, Vector3.down, out _, metres, ~0, QueryTriggerInteraction.Ignore);
		}

		/// <summary>No ground just ahead, but some further on.</summary>
		private bool GapAhead(Vector3 at, Vector3 ahead)
		{
			return !Below(at + ahead * 0.45f + Vector3.up * 0.8f, 1.7f);
		}

		/// <summary>Something knee to waist high in the way.</summary>
		private bool StepAhead(Vector3 at, Vector3 ahead)
		{
			PhysicsScene physics = character.GameObject.scene.GetPhysicsScene();
			return physics.Raycast(at + Vector3.up * 0.55f, ahead, out RaycastHit low, 0.9f, ~0, QueryTriggerInteraction.Ignore) && low.normal.y < 0.4f &&
				low.collider.GetComponentInParent<IPlayerCharacter>() == null &&
				!physics.Raycast(at + Vector3.up * 1.5f, ahead, out _, 1.1f, ~0, QueryTriggerInteraction.Ignore);
		}

		private static float Along(IReadOnlyList<Transform> way, Vector3 position)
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

		private static Vector3 PointAt(IReadOnlyList<Transform> way, float along)
		{
			for (int i = 0; i + 1 < way.Count; ++i)
			{
				Vector3 from = way[i].position, to = way[i + 1].position - from;
				float length = to.magnitude;
				if (along <= length)
				{
					return from + (length > 0.001f ? to * Mathf.Clamp01(along / length) : Vector3.zero);
				}
				along -= length;
			}
			return way[way.Count - 1].position;
		}
	}
}
