using System;
using System.Collections.Generic;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// The build window: the ready-made buildings with their prices and sizes, a see-through one at the pointer to put on the
	/// plot, and the buildings that stand there already, to take down. Opened from the plot window's Build button. Binds to
	/// <c>UIHousingBuild.uxml</c> / <c>UIHousingBuild.uss</c>.
	/// </summary>
	/// <remarks>
	/// <para>The window decides nothing. The colour of the ghost and the reason beside it come from the same rules the server
	/// uses (<see cref="PlotBuildRules"/>), so that they agree; what is built, and what it costs, is the server's to say.</para>
	///
	/// <para>It holds a build session on the server while it is open, which keeps everybody else out of the plot. Hiding it
	/// ends the session, and so does walking away.</para>
	///
	/// <para>Placing takes a click on the ground and then a press of the button that names the price. The first holds the
	/// building where it is, or the pointer's way to the button would drag it along.</para>
	/// </remarks>
	public class UITKHousingBuild : UITKCharacterControl
	{
		/// <summary>The control's registered name: the plot window opens it by this.</summary>
		public const string ControlName = "UIHousingBuild";

		private const string CLOSE_BTN_NAME = "close-button";
		private const string PURSE_NAME = "build-purse";
		private const string LIST_NAME = "build-list";
		private const string EMPTY_NAME = "build-empty";
		private const string ABOUT_NAME = "build-about";
		private const string TURN_LEFT_NAME = "build-turn-left";
		private const string TURN_RIGHT_NAME = "build-turn-right";
		private const string STATUS_NAME = "build-status";
		private const string PLACE_NAME = "build-place";
		private const string KIT_NAME = "build-kit";
		private const string STANDING_TITLE_NAME = "build-standing-title";
		private const string STANDING_NAME = "build-standing";
		private const string MESSAGE_NAME = "build-message";
		private const string PLACING_NAME = "build-placing";
		private const string CSS_HIDDEN = "build-hidden";
		private const string CSS_SELECTED = "fish-row--selected";
		private const string CSS_REFUSED = "fish-label--danger";
		private const string CSS_ALLOWED = "fish-label--good";

		/// <summary>Seconds a first press of "Remove" stays armed.</summary>
		private const float RemoveArmSeconds = 5f;

		/// <summary>Seconds an unanswered request keeps the buttons off.</summary>
		private const float AnswerSeconds = 10f;

		/// <summary>Seconds before a session that was asked for too fast is asked for again.</summary>
		private const float BeginAgainSeconds = 0.7f;

		/// <summary>Seconds between looks at things that change by themselves: the purse, the kits, the ground.</summary>
		private const float LookSeconds = 0.5f;

		/// <summary>How far the pointer reaches, in metres.</summary>
		private const float PointerReach = 200f;

		[Tooltip("What the ghost of a building is drawn with: a see-through unlit material. Its colour is set by code.")]
		public Material GhostMaterial;

		private readonly List<PlotStructureTemplate> offered = new List<PlotStructureTemplate>();
		private readonly List<Bounds> standingBounds = new List<Bounds>();

		private PlotFoundation foundation;
		private long plotID;
		private int currencyTemplateID;
		private PlotPermission permissions;

		private HousingGhost ghost;
		private PlotStructureTemplate selected;
		private float yaw;
		private bool pinned;
		private Vector3 local;
		private bool hasPoint;
		private PlotPlacementResult verdict;

		private bool sessionOpen;
		private bool sawOwnSession;
		private float beginAgainIn;
		private HousingRequest waitingFor;
		private float waitingUntil;
		private long armedRemoval;
		private float armedFor;
		private float nextLook;
		private string message = string.Empty;

		/// <summary>The structure being placed, or null.</summary>
		public PlotStructureTemplate Selected => selected;

		/// <summary>What the rules say about the ghost where it is.</summary>
		public PlotPlacementResult Verdict => verdict;

		/// <summary>True while the server lets this player build here.</summary>
		public bool SessionOpen => sessionOpen;

		/// <inheritdoc />
		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}
			Wire(root, CLOSE_BTN_NAME, Hide);
			Wire(root, TURN_LEFT_NAME, () => Turn(-1));
			Wire(root, TURN_RIGHT_NAME, () => Turn(1));
			Wire(root, PLACE_NAME, () => PlaceSelected(useKit: false));
			Wire(root, KIT_NAME, () => PlaceSelected(useKit: true));
		}

		private static void Wire(VisualElement root, string name, Action action)
		{
			Button button = root.Q<Button>(name);
			if (button != null)
			{
				button.clicked += action;
			}
		}

		/// <inheritdoc />
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			ApplyContent();
		}

		/// <inheritdoc />
		protected override void OnAfterShow()
		{
			ApplyContent();
		}

		/// <inheritdoc />
		public override void OnClientSet()
		{
			Client.NetworkManager.MessageManager.RegisterMessageHandler<HousingResultBroadcast>(OnHousingResult);
		}

		/// <inheritdoc />
		public override void OnClientUnset()
		{
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<HousingResultBroadcast>(OnHousingResult);
		}

		/// <inheritdoc />
		public override void OnPreUnsetCharacter()
		{
			// The server closes the sessions of a character that leaves, so nothing is sent.
			sessionOpen = false;
			LetGo();
			if (Visible)
			{
				Hide();
			}
		}

		/// <inheritdoc />
		public override void OnDestroying()
		{
			LetGo();
		}

		/// <summary>
		/// Opens the window on a plot and asks the server for its build session.
		/// </summary>
		/// <param name="plot">The plot's foundation, in this client's scene.</param>
		/// <param name="permissionsHeld">What the player may do there (<see cref="HousingPlotInfoBroadcast.Permissions"/>).</param>
		/// <param name="currency">The attribute prices are paid in.</param>
		public void Open(PlotFoundation plot, PlotPermission permissionsHeld, int currency)
		{
			if (plot == null)
			{
				return;
			}
			LetGo();
			foundation = plot;
			foundation.OnStructuresChanged += Foundation_OnStructuresChanged;
			plotID = plot.PlotID;
			permissions = permissionsHeld;
			currencyTemplateID = currency;
			// Doors face the street to begin with: the front of a building is its +z, and so is the post's.
			yaw = PlotBuildRules.TrySnapYaw(Mathf.Round(plot.transform.eulerAngles.y / PlotBuildRules.TurnStep) * PlotBuildRules.TurnStep, out float facing) ? facing : 0f;
			CollectOffered();
			message = "Opening the building site...";
			if (!Visible)
			{
				Show();
			}
			Begin();
			ApplyContent();
		}

		/// <inheritdoc />
		public override void Hide(bool overrideIsAlwaysOpen)
		{
			if (!overrideIsAlwaysOpen && plotID != 0)
			{
				bool asked = sessionOpen || waitingFor == HousingRequest.BeginBuilding;
				long leaving = plotID;
				LetGo();
				if (asked && Character != null)
				{
					Client.Broadcast(new HousingEndBuildingBroadcast { PlotID = leaving }, Channel.Reliable);
				}
			}
			base.Hide(overrideIsAlwaysOpen);
		}

		/// <summary>Forgets the plot and everything about it. Sends nothing.</summary>
		private void LetGo()
		{
			if (foundation != null)
			{
				foundation.OnStructuresChanged -= Foundation_OnStructuresChanged;
			}
			foundation = null;
			plotID = 0;
			ghost?.Dispose();
			ghost = null;
			selected = null;
			pinned = false;
			hasPoint = false;
			sessionOpen = false;
			sawOwnSession = false;
			beginAgainIn = 0f;
			waitingFor = HousingRequest.Other;
			armedRemoval = 0;
			message = string.Empty;
		}

		private void Begin()
		{
			sessionOpen = false;
			sawOwnSession = false;
			beginAgainIn = 0f;
			Await(HousingRequest.BeginBuilding);
			Client.Broadcast(new HousingBeginBuildingBroadcast { PlotID = plotID }, Channel.Reliable);
		}

		private void Await(HousingRequest request)
		{
			waitingFor = request;
			waitingUntil = Time.unscaledTime + AnswerSeconds;
		}

		private void OnHousingResult(in MessageContext context, HousingResultBroadcast msg)
		{
			if (plotID == 0 || msg.PlotID != plotID || msg.Request == HousingRequest.Other || msg.Request == HousingRequest.EndBuilding)
			{
				return;
			}
			if (msg.Request == waitingFor)
			{
				waitingFor = HousingRequest.Other;
			}

			bool done = msg.Result == HousingResult.Success;
			switch (msg.Request)
			{
				case HousingRequest.BeginBuilding:
					sessionOpen = done;
					if (msg.Result == HousingResult.TooFast)
					{
						// The last session here was closed a moment ago.
						beginAgainIn = BeginAgainSeconds;
						return;
					}
					message = done ? string.Empty : HousingWords.Describe(msg.Result);
					break;
				case HousingRequest.PlaceStructure:
					message = done ? "Built." : HousingWords.Describe(msg.Result);
					if (done)
					{
						Select(null);
						return;
					}
					break;
				case HousingRequest.RemoveStructure:
					message = done ? "Taken down. It is in the owner's house vault." : HousingWords.Describe(msg.Result);
					break;
			}
			if (msg.Result == HousingResult.NotBuilding)
			{
				sessionOpen = false;
			}
			ApplyContent();
		}

		/// <summary>Something was built or taken down here, by this player or another.</summary>
		private void Foundation_OnStructuresChanged(PlotFoundation plot)
		{
			armedRemoval = 0;
			if (Visible)
			{
				ApplyContent();
			}
		}

		/// <summary>Everything that can be built, cheapest first.</summary>
		private void CollectOffered()
		{
			offered.Clear();
			Dictionary<int, PlotStructureTemplate> all = PlotStructureTemplate.GetCache<PlotStructureTemplate>();
			if (all == null)
			{
				return;
			}
			foreach (PlotStructureTemplate template in all.Values)
			{
				if (template != null && template.Prefab != null)
				{
					offered.Add(template);
				}
			}
			offered.Sort((a, b) => a.Price != b.Price ? a.Price.CompareTo(b.Price) : string.CompareOrdinal(a.DisplayName, b.DisplayName));
		}

		private void Select(PlotStructureTemplate template)
		{
			selected = template;
			pinned = false;
			hasPoint = false;
			if (template != null)
			{
				ghost ??= new HousingGhost(GhostMaterial);
				ghost.SetTemplate(template, foundation);
				message = string.Empty;
			}
			else
			{
				ghost?.SetTemplate(null, null);
			}
			ApplyContent();
		}

		private void Turn(int steps)
		{
			yaw = PlotBuildRules.Turn(yaw, steps);
			if (selected != null && hasPoint)
			{
				Judge();
				ApplyStatus();
			}
		}

		private void PlaceSelected(bool useKit)
		{
			if (selected == null || !pinned || !CanSend)
			{
				return;
			}
			Judge();
			if (verdict != PlotPlacementResult.Allowed)
			{
				ApplyStatus();
				return;
			}
			message = "Building...";
			Await(HousingRequest.PlaceStructure);
			ApplyContent();
			Client.Broadcast(new HousingPlaceStructureBroadcast
			{
				PlotID = plotID,
				TemplateID = selected.ID,
				LocalPosition = local,
				Yaw = yaw,
				QuotedPrice = Math.Max(0L, selected.Price),
				UseKit = useKit,
			}, Channel.Reliable);
		}

		/// <summary>Takes a building down, on the second press.</summary>
		private void Remove(long structureID)
		{
			if (!CanSend)
			{
				return;
			}
			if (armedRemoval != structureID || armedFor <= 0f)
			{
				armedRemoval = structureID;
				armedFor = RemoveArmSeconds;
				message = "Press Remove again to take it down. It goes to the owner's house vault; getting it back out costs a fee.";
				ApplyContent();
				return;
			}
			armedRemoval = 0;
			message = "Taking it down...";
			Await(HousingRequest.RemoveStructure);
			ApplyContent();
			Client.Broadcast(new HousingRemoveStructureBroadcast { PlotID = plotID, StructureID = structureID }, Channel.Reliable);
		}

		private bool CanSend => sessionOpen && waitingFor == HousingRequest.Other && plotID != 0;

		/// <inheritdoc />
		protected override void OnTick()
		{
			if (!Visible || plotID == 0)
			{
				return;
			}
			// The plot left with its scene, or changed hands.
			if (foundation == null || foundation.PlotID != plotID)
			{
				Hide();
				return;
			}
			Transform body = Character?.Transform;
			if (body == null || !PlotBuildRules.IsInReach(foundation.Bounds, body.position))
			{
				Hide();
				return;
			}

			TickSession();
			TickArmed();
			TickGhost();

			if (Time.unscaledTime >= nextLook)
			{
				nextLook = Time.unscaledTime + LookSeconds;
				if (selected != null && hasPoint)
				{
					Judge();
				}
				ApplyStatus();
			}
		}

		private void TickSession()
		{
			if (beginAgainIn > 0f)
			{
				beginAgainIn -= Time.unscaledDeltaTime;
				if (beginAgainIn <= 0f)
				{
					Begin();
				}
				return;
			}
			if (waitingFor != HousingRequest.Other && Time.unscaledTime >= waitingUntil)
			{
				waitingFor = HousingRequest.Other;
				message = "The server did not answer. Try again.";
				ApplyContent();
			}
			if (!sessionOpen)
			{
				return;
			}
			// The plot says who builds on it. Once it has said it is this player, anything else means the session is over.
			bool own = foundation.BuilderCharacterID == Character.ID;
			if (own)
			{
				sawOwnSession = true;
			}
			else if (sawOwnSession)
			{
				sessionOpen = false;
				sawOwnSession = false;
				message = HousingWords.Describe(foundation.IsBeingBuilt ? HousingResult.SomeoneBuilding : HousingResult.NotBuilding);
				ApplyContent();
			}
		}

		private void TickArmed()
		{
			if (armedRemoval == 0)
			{
				return;
			}
			armedFor -= Time.unscaledDeltaTime;
			if (armedFor <= 0f)
			{
				armedRemoval = 0;
				message = string.Empty;
				ApplyContent();
			}
		}

		/// <summary>Moves the ghost along with the pointer until a click holds it, and lets it go again on the next.</summary>
		private void TickGhost()
		{
			if (selected == null || ghost == null)
			{
				return;
			}

			bool pointerFree = PlayerInputController.MouseMode;
			// The window shows no pointer while the player walks and looks round: then the middle of the screen points.
			bool overWindow = pointerFree && UIManager.ControlHasFocus();
			Mouse mouse = Mouse.current;

			if (!pinned && !overWindow && TryPoint(pointerFree, mouse, out Vector3 point))
			{
				Vector3 settled = PlotBuildRules.Settle(foundation.Bounds, foundation.transform.position, selected, point, yaw);
				if (!hasPoint || settled.x != local.x || settled.z != local.z)
				{
					local = settled;
					hasPoint = true;
					Judge();
					ApplyStatus();
				}
			}
			if (pointerFree && !overWindow && hasPoint && mouse != null && mouse.leftButton.wasPressedThisFrame)
			{
				pinned = !pinned;
				ApplyStatus();
			}

			if (hasPoint)
			{
				ghost.Place(PlotPlacement.ToWorld(foundation.transform.position, local), yaw, verdict == PlotPlacementResult.Allowed);
			}
			else
			{
				ghost.Hide();
			}
		}

		/// <summary>Where the pointer meets the lot, which is level, at the height of its post.</summary>
		private bool TryPoint(bool pointerFree, Mouse mouse, out Vector3 point)
		{
			point = default;
			Camera view = Camera.main;
			if (view == null || (pointerFree && mouse == null))
			{
				return false;
			}
			Ray ray = pointerFree ? view.ScreenPointToRay(mouse.position.ReadValue()) : new Ray(view.transform.position, view.transform.forward);
			var lot = new Plane(Vector3.up, foundation.transform.position);
			if (!lot.Raycast(ray, out float distance) || distance > PointerReach)
			{
				return false;
			}
			point = ray.GetPoint(distance);
			return true;
		}

		/// <summary>Asks the rules about the ghost where it is. Its height becomes the ground's.</summary>
		private void Judge()
		{
			Vector3 origin = foundation.transform.position;
			PlotBuildRules.CollectBounds(origin, foundation.Structures, standingBounds);
			if (foundation.Structures.Count >= PlotBuildRules.MaxStructuresPerPlot)
			{
				verdict = PlotPlacementResult.PlotFull;
				return;
			}
			float turned = yaw;
			verdict = PlotBuildRules.Evaluate(foundation, selected, ref local, ref turned, standingBounds, out _);
		}

		private void ApplyContent()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}
			FillOffered(root);
			FillStanding(root);
			ApplyStatus();
		}

		/// <summary>The rows of what can be built.</summary>
		private void FillOffered(VisualElement root)
		{
			bool mayPlace = (permissions & PlotPermission.PlaceItems) != 0;
			Show(root, PLACING_NAME, mayPlace);
			ScrollView list = root.Q<ScrollView>(LIST_NAME);
			if (list == null)
			{
				return;
			}
			list.Clear();
			Show(root, LIST_NAME, mayPlace && offered.Count > 0);
			Show(root, EMPTY_NAME, mayPlace && offered.Count == 0);
			string currency = HousingWords.Currency(currencyTemplateID);
			for (int i = 0; mayPlace && i < offered.Count; i++)
			{
				PlotStructureTemplate template = offered[i];
				var row = new VisualElement();
				row.RegisterCallback<ClickEvent>(_ => Select(template));
				row.AddToClassList("fish-row");
				row.AddToClassList("build-row");
				row.EnableInClassList(CSS_SELECTED, template == selected);
				row.Add(MakeLabel(template.DisplayName, "build-row__name"));
				row.Add(MakeLabel(HousingWords.Size(template), "build-row__size", "fish-label--secondary"));
				row.Add(MakeLabel(template.Price > 0 ? $"{template.Price:N0} {currency}" : "free", "build-row__price", "fish-label--numeric"));
				list.Add(row);
			}
		}

		/// <summary>The rows of what stands here, with their Remove buttons.</summary>
		private void FillStanding(VisualElement root)
		{
			ScrollView list = root.Q<ScrollView>(STANDING_NAME);
			if (list == null)
			{
				return;
			}
			list.Clear();
			IReadOnlyList<HousingPlacedStructure> structures = foundation != null ? foundation.Structures : Array.Empty<HousingPlacedStructure>();
			bool mayRemove = (permissions & PlotPermission.RemoveItems) != 0;
			Show(root, STANDING_TITLE_NAME, structures.Count > 0);
			Show(root, STANDING_NAME, structures.Count > 0);
			for (int i = 0; i < structures.Count; i++)
			{
				HousingPlacedStructure placed = structures[i];
				PlotStructureTemplate template = PlotStructureTemplate.Get<PlotStructureTemplate>(placed.TemplateID);
				var row = new VisualElement();
				row.AddToClassList("build-standing-row");
				row.Add(MakeLabel(template != null ? template.DisplayName : $"Building #{placed.StructureID}", "build-standing-row__name"));
				if (mayRemove)
				{
					long structureID = placed.StructureID;
					var remove = new Button(() => Remove(structureID)) { text = armedRemoval == structureID ? "Confirm" : "Remove" };
					remove.AddToClassList("fish-button");
					remove.AddToClassList("fish-button--danger");
					remove.AddToClassList("build-standing-row__button");
					remove.SetEnabled(CanSend);
					row.Add(remove);
				}
				list.Add(row);
			}
		}

		/// <summary>The lines and buttons that follow the ghost, the purse and the bags.</summary>
		private void ApplyStatus()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}
			string currency = HousingWords.Currency(currencyTemplateID);
			bool knowsPurse = TryGetPurse(out long purse);
			SetText(root, PURSE_NAME, knowsPurse ? $"{purse:N0} {currency}" : string.Empty);
			SetText(root, MESSAGE_NAME, message);
			SetText(root, ABOUT_NAME, selected != null ? $"{selected.DisplayName}: {HousingWords.Size(selected)}" : "Pick a building.");

			bool allowed = selected != null && hasPoint && verdict == PlotPlacementResult.Allowed;
			Label status = root.Q<Label>(STATUS_NAME);
			if (status != null)
			{
				status.text = StatusText(allowed);
				status.EnableInClassList(CSS_REFUSED, selected != null && hasPoint && !allowed);
				status.EnableInClassList(CSS_ALLOWED, allowed);
			}

			root.Q<Button>(TURN_LEFT_NAME)?.SetEnabled(selected != null);
			root.Q<Button>(TURN_RIGHT_NAME)?.SetEnabled(selected != null);

			long price = selected != null ? Math.Max(0L, selected.Price) : 0L;
			bool ready = allowed && pinned && CanSend;
			Button place = root.Q<Button>(PLACE_NAME);
			if (place != null)
			{
				bool affordable = !knowsPurse || purse >= price;
				place.text = selected == null ? "Build" : !affordable ? "You cannot afford it" : price > 0 ? $"Build for {price:N0} {currency}" : "Build for free";
				place.SetEnabled(ready && affordable);
			}

			int kits = KitsHeld(selected);
			Show(root, KIT_NAME, kits > 0);
			Button kit = root.Q<Button>(KIT_NAME);
			if (kit != null)
			{
				kit.text = $"Use a kit ({kits})";
				kit.SetEnabled(ready);
			}
		}

		private string StatusText(bool allowed)
		{
			if (selected == null)
			{
				return string.Empty;
			}
			if (!hasPoint)
			{
				return "Point at the ground of your plot.";
			}
			if (!allowed)
			{
				return HousingWords.Describe(PlotBuildRules.ToHousingResult(verdict));
			}
			return pinned ? "It can stand here. Click the ground again to move it." : "It can stand here. Click to hold it in place.";
		}

		private bool TryGetPurse(out long balance)
		{
			balance = 0;
			CharacterAttributeTemplate template = currencyTemplateID != 0
				? CharacterAttributeTemplate.Get<CharacterAttributeTemplate>(currencyTemplateID)
				: null;
			return template != null && Character != null && CharacterCurrency.TryGetBalance(Character, template, out balance);
		}

		/// <summary>How many kits of a structure are in the bags.</summary>
		private int KitsHeld(PlotStructureTemplate template)
		{
			return template != null && template.Kit != null && Character != null && Character.TryGet(out IInventoryController inventory)
				? inventory.GetItemCount(template.Kit)
				: 0;
		}

		private static Label MakeLabel(string text, string layoutClass, string extraClass = null)
		{
			var label = new Label(text) { pickingMode = PickingMode.Ignore };
			label.AddToClassList("fish-label");
			label.AddToClassList(layoutClass);
			if (extraClass != null)
			{
				label.AddToClassList(extraClass);
			}
			return label;
		}

		private static void SetText(VisualElement root, string name, string text)
		{
			Label label = root.Q<Label>(name);
			if (label != null)
			{
				label.text = text ?? string.Empty;
			}
		}

		private static void Show(VisualElement root, string name, bool shown)
		{
			root.Q(name)?.EnableInClassList(CSS_HIDDEN, !shown);
		}
	}
}
