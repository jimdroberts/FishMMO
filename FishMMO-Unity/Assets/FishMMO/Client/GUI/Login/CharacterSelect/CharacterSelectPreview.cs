using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// The stand in the login backdrop where the account's characters wait on the character select screen: all of them, in
	/// a row bent towards the viewer, the selected one outlined.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <see cref="UITKCharacterSelect"/> says who stands here (<see cref="UITKCharacterSelect.OnCharactersChanged"/>) and
	/// which is selected, reads back where each is (<see cref="TryGetFigure"/>) to put its name over it and to tell which
	/// one was clicked, and has the camera framed on them (<see cref="Frame"/>). The panel is in another scene and finds this
	/// through <see cref="Current"/>.
	/// </para>
	/// <para>
	/// A list that describes a character as it already stands leaves it standing: refreshing neither reloads nor blinks.
	/// </para>
	/// </remarks>
	public class CharacterSelectPreview : MonoBehaviour
	{
		/// <summary>How quickly the camera settles on a new framing (a character created or deleted, a resized window), per second.</summary>
		private const float FrameRate = 5f;

		/// <summary>The height over a slot its ground is looked for from, and as far below.</summary>
		private const float GroundReach = 4f;

		/// <summary>The ground of a slot further than this from the stand's own height is not this ground (a rock's top, a pit).</summary>
		private const float GroundStep = 1.2f;

		/// <summary>The least the camera is kept over the ground below it.</summary>
		private const float CameraClearance = 1.2f;

		/// <summary>The stand on screen, or null.</summary>
		public static CharacterSelectPreview Current { get; private set; }

		[Tooltip("The middle of the row, and which way the characters face. This object's own transform when unset.")]
		public Transform Spot;

		[Tooltip("The two torches that stand at the ends of the row, the viewer's left first.")]
		public Transform[] Torches = System.Array.Empty<Transform>();

		[Tooltip("The torches' flames, which follow them.")]
		public PlacedFires TorchFlames;

		private readonly List<CharacterSelectFigure> figures = new List<CharacterSelectFigure>();
		private readonly List<CharacterSelectFigure> kept = new List<CharacterSelectFigure>();
		private CharacterDetails selected;
		private CharacterDetails standIn;
		/// <summary>The slots nobody here is shown wearing, one bit each (<see cref="ShowPieces"/>).</summary>
		private int hiddenSlots;
		/// <summary>How far everyone here has been turned by hand, degrees.</summary>
		private float turned;

		/// <summary>
		/// The share of the picture's width, from its right edge, that a panel covers: whoever stands here is framed in the
		/// middle of the rest. Zero for none.
		/// </summary>
		public float CoveredRight { get; set; }

		/// <summary>Whether the camera is close on the face of the one who stands here alone.</summary>
		public bool CloseUp { get; set; }

		private Transform Anchor => Spot != null ? Spot : transform;

		/// <summary>How many characters stand here.</summary>
		public int Count => figures.Count;

		/// <summary>Whether every character's model is in the scene (or could not be loaded).</summary>
		public bool Settled
		{
			get
			{
				for (int i = 0; i < figures.Count; i++)
				{
					if (!figures[i].Settled)
					{
						return false;
					}
				}
				return true;
			}
		}

		private void OnEnable()
		{
			Current = this;
			UITKCharacterSelect.OnCharactersChanged += Show;
			UITKCharacterSelect.OnSelectedCharacterChanged += Select;
		}

		private void OnDisable()
		{
			UITKCharacterSelect.OnCharactersChanged -= Show;
			UITKCharacterSelect.OnSelectedCharacterChanged -= Select;
			Clear();
			if (Current == this)
			{
				Current = null;
			}
		}

		private void Update()
		{
			// One a frame: a model's instantiation and its animation graph are the dear part, and an account may have eight.
			for (int i = 0; i < figures.Count; i++)
			{
				if (figures[i].ReadyToBuild)
				{
					figures[i].Build();
					break;
				}
			}
			for (int i = 0; i < figures.Count; i++)
			{
				figures[i].Pose(Time.deltaTime);
			}
		}

		private void LateUpdate()
		{
			for (int i = 0; i < figures.Count; i++)
			{
				figures[i].Place(Time.deltaTime);
				figures[i].LightBy(CharacterStageLight.At(figures[i].Root.position, Anchor.forward, Torches));
			}
		}

		/// <summary>
		/// Shows whoever stands here without the pieces in <paramref name="slots"/>, until others stand here in their
		/// place. Only how they look: what they wear is not changed.
		/// </summary>
		public void HidePieces(IEnumerable<ItemSlot> slots)
		{
			hiddenSlots = 0;
			foreach (ItemSlot slot in slots)
			{
				hiddenSlots |= CharacterSelectFigure.Bit(slot);
			}
			for (int i = 0; i < figures.Count; i++)
			{
				figures[i].ShowPieces(hiddenSlots);
			}
		}

		/// <summary>Stands these characters here, in their order from the viewer's left, in place of whoever stood here.</summary>
		public void Show(IReadOnlyList<CharacterDetails> characters)
		{
			standIn = null;
			turned = 0f;
			hiddenSlots = 0;
			CoveredRight = 0f;
			CloseUp = false;
			Stand(characters);
		}

		/// <summary>
		/// Stands <paramref name="details"/> here, outlined, until <see cref="ClearStandIn"/> or the account's own characters
		/// arrive: what <see cref="LoginBackdrop"/> draws the screen with behind the loading screen.
		/// </summary>
		/// <param name="details">Who stands here.</param>
		/// <param name="outlined">Whether they are outlined, as a selected character is.</param>
		public void ShowStandIn(CharacterDetails details, bool outlined = true)
		{
			Stand(new[] { details });
			standIn = details;
			Select(outlined ? details : null);
		}

		/// <summary>Turns everyone who stands here by <paramref name="degrees"/>, until others stand here in their place.</summary>
		public void Turn(float degrees)
		{
			turned = Mathf.Repeat(turned + degrees, 360f);
			for (int i = 0; i < figures.Count; i++)
			{
				figures[i].Root.Rotate(0f, degrees, 0f, Space.World);
			}
		}

		/// <summary>Whether the stand-in is who stands here.</summary>
		public bool HasStandIn => standIn != null;

		/// <summary>Takes the stand-in away; does nothing once the account's own characters stand here.</summary>
		public void ClearStandIn()
		{
			if (standIn != null)
			{
				Clear();
			}
		}

		private void Stand(IReadOnlyList<CharacterDetails> characters)
		{
			int count = characters?.Count ?? 0;
			kept.Clear();
			kept.AddRange(figures);
			figures.Clear();
			for (int i = 0; i < count; i++)
			{
				CharacterDetails details = characters[i];
				if (details == null)
				{
					continue;
				}
				CharacterSelectFigure figure = null;
				for (int k = 0; k < kept.Count; k++)
				{
					if (kept[k].Shows(details))
					{
						figure = kept[k];
						figure.Adopt(details);
						kept.RemoveAt(k);
						break;
					}
				}
				if (figure == null)
				{
					figure = new CharacterSelectFigure(details, i, Anchor);
					figure.Changed += OnFigureChanged;
				}
				figure.ShowPieces(hiddenSlots);
				figures.Add(figure);
			}
			for (int k = 0; k < kept.Count; k++)
			{
				TargetOutline.Hide(kept[k].Root);
				kept[k].Dispose();
			}
			kept.Clear();
			Arrange();
			CharacterDetails wanted = selected;
			Select(wanted);
			AimFlight();
		}

		private void Arrange()
		{
			Transform anchor = Anchor;
			Vector3 viewer = anchor.position + anchor.forward * CharacterSelectLayout.CameraDistance(figures.Count, 60f, 16f / 9f);
			for (int i = 0; i < figures.Count; i++)
			{
				Vector2 slot = CharacterSelectLayout.Slot(i, figures.Count);
				// The stand faces the viewer, so its right is the viewer's left.
				Vector3 at = Ground(anchor.position - anchor.right * slot.x + anchor.forward * slot.y, anchor.position.y);
				Vector3 toViewer = viewer - at;
				toViewer.y = 0f;
				Vector3 facing = toViewer.sqrMagnitude > 1e-4f ? (anchor.forward + toViewer.normalized) * 0.5f : anchor.forward;
				facing.y = 0f;
				figures[i].Root.SetPositionAndRotation(at, Quaternion.LookRotation(facing, Vector3.up) * Quaternion.Euler(0f, turned, 0f));
			}
			for (int i = 0; i < Torches.Length; i++)
			{
				if (Torches[i] != null)
				{
					Vector2 slot = CharacterSelectLayout.Torch(i == 0 ? -1 : 1, figures.Count);
					Torches[i].position = Ground(anchor.position - anchor.right * slot.x + anchor.forward * slot.y, anchor.position.y);
				}
			}
			if (TorchFlames != null)
			{
				TorchFlames.Refresh();
			}
		}

		private Vector3 Ground(Vector3 at, float standHeight)
		{
			var top = new Vector3(at.x, standHeight + GroundReach, at.z);
			PhysicsScene physics = gameObject.scene.GetPhysicsScene();
			bool found = physics.Raycast(top, Vector3.down, out RaycastHit hit, GroundReach * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
			at.y = found && Mathf.Abs(hit.point.y - standHeight) <= GroundStep ? hit.point.y : standHeight;
			return at;
		}

		/// <summary>Outlines <paramref name="details"/>'s character; null outlines none.</summary>
		public void Select(CharacterDetails details)
		{
			selected = details;
			CharacterSelectFigure figure = Find(details);
			if (figure != null)
			{
				TargetOutline.Show(figure.Root);
			}
			else
			{
				for (int i = 0; i < figures.Count; i++)
				{
					TargetOutline.Hide(figures[i].Root);
				}
			}
		}

		private void OnFigureChanged(CharacterSelectFigure figure)
		{
			if (TargetOutline.Target != null && ReferenceEquals(TargetOutline.Target, figure.Root))
			{
				TargetOutline.Refresh();
			}
		}

		private CharacterSelectFigure Find(CharacterDetails details)
		{
			if (details == null)
			{
				return null;
			}
			for (int i = 0; i < figures.Count; i++)
			{
				if (ReferenceEquals(figures[i].Details, details))
				{
					return figures[i];
				}
			}
			return null;
		}

		/// <summary>Where <paramref name="details"/>'s character is: its feet and the top of its head. False when it is not here.</summary>
		public bool TryGetFigure(CharacterDetails details, out Vector3 feet, out Vector3 head)
		{
			CharacterSelectFigure figure = Find(details);
			if (figure == null || figure.Root == null)
			{
				feet = head = default;
				return false;
			}
			feet = figure.Root.position;
			head = feet + Vector3.up * figure.Height;
			return true;
		}

		/// <summary>Where <paramref name="camera"/> sees everyone who stands here, and the point it looks at.</summary>
		public void View(Camera camera, out Vector3 position, out Vector3 lookAt)
		{
			Transform anchor = Anchor;
			if (CloseUp && HasStandIn && figures.Count == 1 && figures[0].Head != null)
			{
				CharacterSelectFigure figure = figures[0];
				Vector3 stood = figure.Root.position;
				// Over the feet and not over the head's joint, which sways with the breath and goes round with a turn.
				lookAt = new Vector3(stood.x, figure.Head.position.y + figure.Height * CharacterSelectLayout.FaceUp, stood.z)
					+ anchor.forward * (figure.Height * CharacterSelectLayout.FaceAhead);
				lookAt -= anchor.right * CharacterSelectLayout.SideStep(CoveredRight, CharacterSelectLayout.FaceDistance, camera.fieldOfView, camera.aspect);
				position = lookAt + anchor.forward * CharacterSelectLayout.FaceDistance;
				return;
			}
			float open = 1f - Mathf.Clamp01(CoveredRight);
			float distance = CharacterSelectLayout.CameraDistance(figures.Count, camera.fieldOfView, camera.aspect * open,
				HasStandIn ? CharacterSelectLayout.ClosestAlone : CharacterSelectLayout.ClosestDistance);
			// The stand faces the viewer, so the viewer's right is its left: the camera steps aside and still looks straight on.
			Vector3 aside = -anchor.right * CharacterSelectLayout.SideStep(CoveredRight, distance, camera.fieldOfView, camera.aspect);
			position = anchor.position + anchor.forward * distance + Vector3.up * CharacterSelectLayout.EyeHeight + aside;
			lookAt = anchor.position + Vector3.up * CharacterSelectLayout.AimHeight + aside;
			Vector3 ground = Ground(position, anchor.position.y);
			position.y = Mathf.Max(position.y, ground.y + CameraClearance);
		}

		/// <summary>Eases <paramref name="camera"/> onto everyone who stands here. For every frame the screen is up.</summary>
		public void Frame(Camera camera, float deltaTime)
		{
			if (figures.Count == 0)
			{
				return;
			}
			View(camera, out Vector3 position, out Vector3 lookAt);
			float ease = 1f - Mathf.Exp(-FrameRate * deltaTime);
			Transform view = camera.transform;
			Quaternion rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
			view.SetPositionAndRotation(Vector3.Lerp(view.position, position, ease), Quaternion.Slerp(view.rotation, rotation, ease));
		}

		/// <summary>Has the fly-in end where everyone who stands here is in frame.</summary>
		private void AimFlight()
		{
			Camera camera = Camera.main;
			CinematicCamera flight = LoginBackdrop.Current != null ? LoginBackdrop.Current.Cinematic : null;
			if (camera == null || flight == null)
			{
				return;
			}
			View(camera, out Vector3 position, out Vector3 lookAt);
			flight.EndAt(position, lookAt);
		}

		private void Clear()
		{
			standIn = null;
			selected = null;
			hiddenSlots = 0;
			turned = 0f;
			CoveredRight = 0f;
			CloseUp = false;
			for (int i = 0; i < figures.Count; i++)
			{
				TargetOutline.Hide(figures[i].Root);
				figures[i].Dispose();
			}
			figures.Clear();
		}
	}
}
