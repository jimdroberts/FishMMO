using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit implementation of the capture point objective readout.
	/// Binds to <c>UICapturePoint.uxml</c> / <c>UICapturePoint.uss</c>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Shows each change the server makes to a capture point in view (<see cref="CapturePoint.OnCapturePointUpdate"/>),
	/// read from the point itself once its <see cref="CapturePointState"/> has written the change onto it. The point keeps
	/// the client's copy of the world correct for anything that inspects it — the target frame, world labels — while this
	/// draws the transient readout.
	/// </para>
	/// <para>
	/// It closes itself. A capture point raises an update only when something changes, so a quiet
	/// objective would otherwise leave a stale bar pinned to the screen for the rest of the
	/// session.
	/// </para>
	/// </remarks>
	public class UITKCapturePoint : UITKCharacterControl
	{
		private const string TITLE_NAME = "capture-title";
		private const string STATE_NAME = "capture-state";
		private const string FILL_NAME = "capture-bar-fill";
		private const string OWNER_NAME = "capture-owner";

		private const string CSS_HIDDEN = "capture-hidden";

		/// <summary>Seconds without an update before the readout hides itself.</summary>
		private const float IDLE_HIDE_SECONDS = 8.0f;

		/// <summary>Seconds since the last update.</summary>
		private float idleSeconds;

		private string objectiveName = string.Empty;
		private string stateText = string.Empty;
		private string ownerText = string.Empty;
		private float progressFraction;

		/// <inheritdoc />
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			ApplyPerOpenContent();
		}

		/// <inheritdoc />
		protected override void OnAfterShow()
		{
			ApplyPerOpenContent();
		}

		/// <inheritdoc />
		public override void OnClientSet()
		{
			CapturePoint.OnCapturePointUpdate += CapturePoint_OnCapturePointUpdate;
		}

		/// <inheritdoc />
		public override void OnClientUnset()
		{
			CapturePoint.OnCapturePointUpdate -= CapturePoint_OnCapturePointUpdate;
		}

		/// <summary>
		/// Draws the objective's reported state.
		/// </summary>
		private void CapturePoint_OnCapturePointUpdate(CapturePoint capturePoint)
		{
			if (capturePoint == null)
			{
				return;
			}
			CapturePointTemplate template = capturePoint.Template;
			objectiveName = template != null ? template.Name : "Objective";

			stateText = DescribeState(capturePoint.State);

			// The point's own template: the scene object's, so the same one the server counted against.
			int interactionsToCapture = template != null ? template.InteractionsToCapture : 0;
			progressFraction = interactionsToCapture > 0
				? Mathf.Clamp01((float)capturePoint.CaptureProgress / interactionsToCapture)
				: 0.0f;

			ApplyOwner(capturePoint.OwnerCharacterID);

			idleSeconds = 0.0f;

			if (!Visible)
			{
				Show();
			}
			else
			{
				ApplyPerOpenContent();
			}
		}

		/// <summary>
		/// Resolves the owner's name, which arrives as an ID.
		/// </summary>
		/// <remarks>
		/// Asynchronous by nature — the naming system may have to ask the server — so the callback
		/// writes straight to the label rather than assuming the panel is still showing the same
		/// objective. It re-reads the current owner text on arrival for exactly that reason.
		/// </remarks>
		private void ApplyOwner(long ownerCharacterID)
		{
			if (ownerCharacterID == 0)
			{
				ownerText = "Uncontrolled";
				return;
			}

			ownerText = "Held by ...";
			long requested = ownerCharacterID;
			ClientNamingSystem.SetName(NamingSystemType.CharacterName, requested, name =>
			{
				ownerText = string.IsNullOrWhiteSpace(name) ? "Held" : "Held by " + name;
				Label owner = Root?.Q<Label>(OWNER_NAME);
				if (owner != null)
				{
					owner.text = ownerText;
				}
			});
		}

		/// <summary>
		/// Turns an objective state into something worth reading.
		/// </summary>
		private static string DescribeState(ObjectiveState state)
		{
			switch (state)
			{
				case ObjectiveState.Capturing: return "CAPTURING";
				case ObjectiveState.Contested: return "CONTESTED";
				case ObjectiveState.Captured: return "HELD";
				default: return "NEUTRAL";
			}
		}

		/// <summary>
		/// Hides the readout once the objective goes quiet.
		/// </summary>
		protected override void OnTick()
		{
			if (!Visible)
			{
				return;
			}

			idleSeconds += Time.deltaTime;
			if (idleSeconds >= IDLE_HIDE_SECONDS)
			{
				Hide();
			}
		}

		/// <summary>
		/// Writes the per-open content, and refills the visual tree if it is ever re-cloned.
		/// </summary>
		private void ApplyPerOpenContent()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}

			Label title = root.Q<Label>(TITLE_NAME);
			if (title != null)
			{
				title.text = objectiveName;
			}

			Label state = root.Q<Label>(STATE_NAME);
			if (state != null)
			{
				state.text = stateText;
			}

			Label owner = root.Q<Label>(OWNER_NAME);
			if (owner != null)
			{
				owner.text = ownerText;
			}

			VisualElement fill = root.Q(FILL_NAME);
			if (fill != null)
			{
				fill.style.width = Length.Percent(progressFraction * 100.0f);
				// A bar at zero is noise on an objective nobody is taking; the state badge already
				// says what is happening.
				fill.EnableInClassList(CSS_HIDDEN, progressFraction <= 0.0f);
			}
		}
	}
}
