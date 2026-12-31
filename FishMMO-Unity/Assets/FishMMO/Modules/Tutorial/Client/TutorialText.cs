using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace FishMMO.Client
{
	/// <summary>
	/// An instruction taken apart into words and keys. <c>[Jump]</c> in a text is drawn as the key Jump is bound to now,
	/// <c>[Move/up]</c> as the key for one direction of it; a name no action has is drawn as it is written.
	/// </summary>
	public static class TutorialText
	{
		/// <summary>A word, or a key.</summary>
		public readonly struct Piece
		{
			public readonly string Text;
			public readonly bool IsKey;
			/// <summary>Stands against the piece before it: a full stop after a key.</summary>
			public readonly bool Joined;

			public Piece(string text, bool isKey, bool joined)
			{
				Text = text;
				IsKey = isKey;
				Joined = joined;
			}
		}

		/// <summary>Takes <paramref name="text"/> apart, asking <paramref name="keyName"/> for the name of each key.</summary>
		public static List<Piece> Split(string text, Func<string, string> keyName)
		{
			var pieces = new List<Piece>();
			if (string.IsNullOrEmpty(text))
			{
				return pieces;
			}
			bool spaced = true;
			int at = 0;
			while (at < text.Length)
			{
				char c = text[at];
				if (char.IsWhiteSpace(c))
				{
					spaced = true;
					++at;
					continue;
				}
				int close = c == '[' ? text.IndexOf(']', at) : -1;
				if (close > at + 1)
				{
					string action = text.Substring(at + 1, close - at - 1);
					pieces.Add(new Piece(keyName != null ? keyName(action) ?? action : action, true, !spaced));
					at = close + 1;
				}
				else
				{
					int end = at + 1;
					while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] != '[')
					{
						++end;
					}
					pieces.Add(new Piece(text.Substring(at, end - at), false, !spaced));
					at = end;
				}
				spaced = false;
			}
			return pieces;
		}

		/// <summary>Whether the player's last input came from a gamepad.</summary>
		public static bool UsesGamepad
		{
			get
			{
				Gamepad gamepad = Gamepad.current;
				if (gamepad == null)
				{
					return false;
				}
				double other = Math.Max(Keyboard.current?.lastUpdateTime ?? 0d, Mouse.current?.lastUpdateTime ?? 0d);
				return gamepad.lastUpdateTime > other;
			}
		}

		/// <summary>The name of the key an action of the Player map is bound to now, for the device in use.</summary>
		public static string KeyName(string action) => KeyName(PlayerInputController.Controls?.asset, action, UsesGamepad);

		/// <summary>The name of the key <paramref name="action"/> (<c>Jump</c>, <c>Move/up</c>) is bound to in <paramref name="controls"/>.</summary>
		public static string KeyName(InputActionAsset controls, string action, bool gamepad)
		{
			if (controls == null || string.IsNullOrEmpty(action))
			{
				return action;
			}
			string part = null;
			int slash = action.IndexOf('/');
			string name = action;
			if (slash > 0)
			{
				name = action.Substring(0, slash);
				part = action.Substring(slash + 1);
			}
			InputAction found = controls.FindAction("Player/" + name);
			if (found == null)
			{
				return action;
			}
			int binding = Find(found, part, gamepad);
			if (binding < 0 && gamepad)
			{
				binding = Find(found, part, false);
			}
			if (binding < 0)
			{
				return action;
			}
			string display = found.GetBindingDisplayString(binding);
			if (!Readable(display))
			{
				display = InputControlPath.ToHumanReadableString(found.bindings[binding].effectivePath,
					InputControlPath.HumanReadableStringOptions.OmitDevice);
			}
			// On its own key the mark is a speck: called by its name.
			if (display == "`")
			{
				return "Tilde ~";
			}
			return Readable(display) ? display : action;
		}

		private static int Find(InputAction action, string part, bool gamepad)
		{
			for (int i = 0; i < action.bindings.Count; ++i)
			{
				InputBinding binding = action.bindings[i];
				if (binding.isComposite || string.IsNullOrEmpty(binding.effectivePath) || IsGamepad(binding) != gamepad)
				{
					continue;
				}
				if (part == null ? !binding.isPartOfComposite
					: binding.isPartOfComposite && string.Equals(binding.name, part, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}
			return -1;
		}

		private static bool IsGamepad(InputBinding binding)
		{
			return binding.effectivePath.StartsWith("<Gamepad>", StringComparison.Ordinal) ||
				(binding.groups != null && binding.groups.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0);
		}

		/// <summary>Whether a name has anything a font can draw: Escape's own character is a hollow box, a space is nothing.</summary>
		private static bool Readable(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}
			foreach (char c in text)
			{
				if (!char.IsWhiteSpace(c) && !char.IsControl(c))
				{
					return true;
				}
			}
			return false;
		}
	}
}
