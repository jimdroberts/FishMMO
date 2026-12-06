using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A part's per-tick server role (<c>CharacterPart.IsServerStartedOnTick</c>) answers as the live
	/// <c>IsServerStarted</c> does: noted on every lifecycle call the character forwards, before the part hears it, and the
	/// live answer itself until a first note.
	/// </summary>
	[TestFixture]
	public class CharacterPartRoleTests
	{
		/// <summary>A part that shows its role answers, and what it saw while hearing a lifecycle call.</summary>
		public class RoleProbePart : CharacterPart
		{
			public bool OnTick => IsServerStartedOnTick;
			public bool Live => IsServerStarted;
			public bool HeardReset;
			public bool OnTickDuringReset;
			public bool HeardStopServer;
			public bool OnTickDuringStopServer;

			public override void ResetState(bool asServer)
			{
				HeardReset = true;
				OnTickDuringReset = IsServerStartedOnTick;
			}

			public override void OnStopServer()
			{
				HeardStopServer = true;
				OnTickDuringStopServer = IsServerStartedOnTick;
			}
		}

		private GameObject host;
		private PlayerCharacter character;

		[SetUp]
		public void SetUp()
		{
			// A PlayerCharacter stood up by hand logs FishNet edit-mode noise for its RequireComponents (see CharacterBehaviourSlotTests).
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			host = new GameObject("RoleProbeCharacter");
			host.SetActive(false);
			character = host.AddComponent<PlayerCharacter>();
		}

		[TearDown]
		public void TearDown()
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		private RoleProbePart AttachedPart()
		{
			RoleProbePart part = host.AddComponent<RoleProbePart>();
			part.InitializeOnce(character);
			return part;
		}

		[Test]
		public void APartWithNoCharacterAnswersAsTheLiveRoleDoes()
		{
			var loose = new GameObject("LooseRoleProbe");
			loose.SetActive(false);
			try
			{
				RoleProbePart part = loose.AddComponent<RoleProbePart>();
				LogAssert.IsFalse(part.Live, "no character: the live answer is false");
				LogAssert.AreEqual(part.Live, part.OnTick, "before any note it is the live answer");
				part.NoteNetworkRole(true);
				LogAssert.AreEqual(part.Live, part.OnTick, "and a note cannot make a part with no character a server's");
				part.NoteNetworkRole(false);
				LogAssert.AreEqual(part.Live, part.OnTick, "nor change its answer the other way");
			}
			finally
			{
				Object.DestroyImmediate(loose);
			}
		}

		[Test]
		public void ANoteIsWhatThePartAnswersUntilTheNext()
		{
			RoleProbePart part = AttachedPart();
			part.NoteNetworkRole(true);
			LogAssert.IsTrue(part.OnTick, "noted at a server's spawn: a server's part");
			LogAssert.IsTrue(part.OnTick, "and stays so on every tick until the next lifecycle call");
			part.NoteNetworkRole(false);
			LogAssert.IsFalse(part.OnTick, "noted with the server stopped (or on a client): not a server's");
			part.NoteNetworkRole(true);
			LogAssert.IsTrue(part.OnTick, "a pooled character noted again on its next spawn");
		}

		[Test]
		public void TheCharacterNotesTheRoleBeforeThePartHearsTheCall()
		{
			RoleProbePart part = AttachedPart();
			// As left by a spawn on a server; this character has no session, so its live answer is false.
			part.NoteNetworkRole(true);

			CharacterParts.Forward(character, p => p.OnStopServer());
			LogAssert.IsTrue(part.HeardStopServer, "the call reached the part");
			LogAssert.IsFalse(part.OnTickDuringStopServer, "noted from the character before the part heard it");

			part.NoteNetworkRole(true);
			CharacterParts.Forward(character, p => p.ResetState(true));
			LogAssert.IsTrue(part.HeardReset, "the pool's reset reached the part");
			LogAssert.IsFalse(part.OnTickDuringReset, "noted before the reset too");
			LogAssert.IsFalse(part.OnTick, "and the note stands after it");
		}

		[Test]
		public void EveryLifecycleCallTheCharacterForwardsGoesThroughTheNote()
		{
			// The role is only as fresh as the last forwarded call: every lifecycle forward must use CharacterParts.Forward.
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/BaseCharacter.cs").Replace("\r\n", "\n");
			string[] calls =
			{
				"CharacterParts.Forward(this, part => part.OnStartNetwork());",
				"CharacterParts.Forward(this, part => part.OnStopNetwork());",
				"CharacterParts.Forward(this, part => part.OnStartServer());",
				"CharacterParts.Forward(this, part => part.OnStopServer());",
				"CharacterParts.Forward(this, part => part.OnStartClient());",
				"CharacterParts.Forward(this, part => part.OnStopClient());",
				"CharacterParts.Forward(this, part => part.ResetState(asServer));",
			};
			foreach (string call in calls)
			{
				LogAssert.IsTrue(source.Contains(call), $"BaseCharacter forwards through the note: {call}");
			}

			string parts = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/CharacterPart.cs").Replace("\r\n", "\n");
			int note = parts.IndexOf("part.NoteNetworkRole(serverStarted);", System.StringComparison.Ordinal);
			int call2 = parts.IndexOf("call(part);", System.StringComparison.Ordinal);
			LogAssert.IsTrue(note >= 0 && call2 > note, "Forward notes the role before it makes the call");
		}

		[Test]
		public void TheAbilityReplicateReadsTheNotedRole()
		{
			// The ability controller's replicate read the live role four or five times a tick for every character.
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Modules/Abilities/Runtime/Ability/AbilityController.cs").Replace("\r\n", "\n");
			string[] methods =
			{
				"public void OnReplicate(ref CharacterReplicateData input, ReplicateState state, Channel channel)",
				"private void ReplicateInternal(ref CharacterReplicateData input, ReplicateState state)",
				"private void HandlePrediction(ref AbilityActivationReplicateData activationData, ReplicateState state)",
				"private void ApplyHitClaim(ref CharacterReplicateData input)",
			};
			foreach (string signature in methods)
			{
				int start = source.IndexOf(signature, System.StringComparison.Ordinal);
				LogAssert.IsTrue(start >= 0, $"found: {signature}");
				string body = Body(source, start);
				LogAssert.IsFalse(body.Contains("base.IsServerStarted"), $"{signature} reads the noted role, not the live one");
			}
		}

		/// <summary>The text from <paramref name="start"/> to the brace that closes the method's body.</summary>
		private static string Body(string source, int start)
		{
			int open = source.IndexOf('{', start);
			int depth = 0;
			for (int i = open; i < source.Length; i++)
			{
				if (source[i] == '{')
				{
					depth++;
				}
				else if (source[i] == '}' && --depth == 0)
				{
					return source.Substring(start, i - start + 1);
				}
			}
			return source.Substring(start);
		}
	}
}
