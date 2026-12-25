using System;
using System.IO;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The pet attack button sends the pet at the owner's target frame.
	/// </summary>
	/// <remarks>
	/// The button used to send the pet at whatever a raycast down the camera centre hit, which
	/// is not the character in the target card. Now the click names its frame target, the server
	/// verifies that claim (spawned, same scene, in range, and every pet-target rule), falls back
	/// to its own copy of the reported frame, and only then to the NPC holding the most threat
	/// against the owner. The priority is pinned, then current, then highest threat.
	/// </remarks>
	[TestFixture]
	public class PetAttackCommandTests
	{
		private static string Scripts =>
			Path.Combine(Directory.GetCurrentDirectory(), "Assets/FishMMO");

		[Test]
		public void TheClickNamesTheTargetFrame()
		{
			string message = ProjectFiles.ReadAllText(Path.Combine(Scripts, "Shared/Implementation/Network/Character/PetBroadcasts.cs"));
			int attack = message.IndexOf("public struct PetAttackBroadcast", StringComparison.Ordinal);
			int pinnedField = message.IndexOf("public uint PinnedTargetObjectID;", attack, StringComparison.Ordinal);
			int hoveredField = message.IndexOf("public uint HoveredTargetObjectID;", attack, StringComparison.Ordinal);
			int next = message.IndexOf("public struct ", attack + 1, StringComparison.Ordinal);
			LogAssert.IsTrue(attack >= 0 && pinnedField > attack && hoveredField > attack && (next < 0 || hoveredField < next),
				"PetAttackBroadcast must carry the owner's pinned and hovered targets separately, so any priority order can be honoured");

			string panel = ProjectFiles.ReadAllText(Path.Combine(Scripts, "Client/GUI/World/Pet/UITKPetControl.cs"));
			LogAssert.IsTrue(panel.Contains("pinned = ResolveCharacterObjectId(targetController.PinnedTarget);") &&
				panel.Contains("hovered = ResolveCharacterObjectId(targetController.Current.Target);") &&
				panel.Contains("PinnedTargetObjectID = pinned,") && panel.Contains("HoveredTargetObjectID = hovered,"),
				"the attack button must fill both frame ids");
		}

		/// <summary>
		/// The ordered target is set AFTER the state change. ChangeState re-enters an attacking state and runs Exit first, and
		/// Exit drops the target (AILeashPhaseSweepTests' control: "an ordinary transition between attacking states is a
		/// disengage"), so a pet already fighting lost the target it was just given; its sweep then found only faction
		/// enemies, and a neutral sent with the owner's aggression on was never attacked.
		/// </summary>
		[Test]
		public void TheOrderedTargetSurvivesTheStateChange()
		{
			string pets = ProjectFiles.ReadAllText(Path.Combine(Scripts, "Server/Implementation/World/SceneServer/Pet/PetSystem.cs"));
			int command = pets.IndexOf("private static void CommandPetAttack(", StringComparison.Ordinal);
			int end = pets.IndexOf("private static void RecallPet(", command, StringComparison.Ordinal);
			LogAssert.IsTrue(command >= 0 && end > command, "CommandPetAttack must exist");
			string body = pets.Substring(command, end - command);
			int change = body.IndexOf("aiController.ChangeState(aiController.AttackingState)", StringComparison.Ordinal);
			int assign = body.LastIndexOf("aiController.Target = target.Transform;", StringComparison.Ordinal);
			LogAssert.IsTrue(change >= 0 && assign > change,
				"the target must be assigned after ChangeState, whose Exit drops it, not only before");
		}

		/// <summary>
		/// The pet tells its owner what it is doing: the target an attack order chose (the server picks it by priority, which
		/// the client cannot know), an order that found nothing, and a fight it joined on its own (defending or engaging).
		/// </summary>
		[Test]
		public void ThePetTellsItsOwnerWhatItIsDoing()
		{
			string pets = ProjectFiles.ReadAllText(Path.Combine(Scripts, "Server/Implementation/World/SceneServer/Pet/PetSystem.cs"));
			int handler = pets.IndexOf("private void OnPetAttackBroadcastReceived(", StringComparison.Ordinal);
			int next = pets.IndexOf("private void OnPetAttackPriorityBroadcastReceived(", handler, StringComparison.Ordinal);
			string body = pets.Substring(handler, next - handler);
			LogAssert.IsTrue(body.Contains("AnnouncePetAction(pet, PetAction.Attacking, chosen);") &&
				body.Contains("AnnouncePetAction(lead, PetAction.NoTarget, null);"),
				"an attack order announces the chosen target for each pet it sends, or that there was none");
			LogAssert.IsTrue(pets.Contains("AIController.OnPetTargetChanged += OnPetTargetChanged;") &&
				pets.Contains("PetAction.Engaging : PetAction.Defending"),
				"a fight the pet joins on its own is announced as defending, or engaging for an aggressive pet");

			string panel = ProjectFiles.ReadAllText(Path.Combine(Scripts, "Client/GUI/World/Pet/UITKPetControl.cs"));
			LogAssert.IsTrue(panel.Contains("PetController.OnClientPetAction += PetController_OnClientPetAction;") &&
				panel.Contains("ChatWindow.ShowLine(ChatChannel.Say, speaker, text);") &&
				panel.Contains("Say(bound.Name, $\"Attacking {target}, master.\");"),
				"the owner's client has the pet say it in chat, locally");
		}

		[Test]
		public void TheServerWalksTheOwnersOrderAndVerifiesEveryStep()
		{
			string pets = ProjectFiles.ReadAllText(Path.Combine(Scripts, "Server/Implementation/World/SceneServer/Pet/PetSystem.cs"));

			int handler = pets.IndexOf("private void OnPetAttackBroadcastReceived(", StringComparison.Ordinal);
			int nextHandler = pets.IndexOf("private void OnPetAttackPriorityBroadcastReceived(", handler, StringComparison.Ordinal);
			int decode = pets.IndexOf("PetAttackPriority.TryDecode(petController.AttackPriority, order)", handler, StringComparison.Ordinal);
			int pinned = pets.IndexOf("TryResolveFrameTarget(player, msg.PinnedTargetObjectID, out candidate);", handler, StringComparison.Ordinal);
			int hovered = pets.IndexOf("TryResolveFrameTarget(player, msg.HoveredTargetObjectID, out candidate)", handler, StringComparison.Ordinal);
			int serverCopy = pets.IndexOf("TryResolveFrameTarget(player, (uint)targetController.ClientSelectedTargetObjectId, out candidate);", handler, StringComparison.Ordinal);
			int threat = pets.IndexOf("AggressionDispatcher.TryFindHighestThreatAgainst(player,", handler, StringComparison.Ordinal);
			int validated = pets.IndexOf("if (candidate != null && IsValidPetTarget(petController, lead, player, candidate", handler, StringComparison.Ordinal);
			int raycast = pets.IndexOf("targetController.UpdateTarget(", handler, StringComparison.Ordinal);

			LogAssert.IsTrue(handler >= 0 && nextHandler > handler && decode > handler && decode < nextHandler,
				"the handler must walk the owner's attack priority");
			LogAssert.IsTrue(pinned > decode && hovered > decode && serverCopy > hovered && threat > decode &&
				pinned < nextHandler && threat < nextHandler,
				"every step — pinned, current (click then server copy), highest threat — must be resolvable in any order");
			LogAssert.IsTrue(validated > decode && validated < nextHandler,
				"whatever a step produces must still pass the pet-target rules before it wins");
			LogAssert.IsTrue(raycast < 0 || raycast > nextHandler, "there is no camera raycast in the attack command");

			int resolver = pets.IndexOf("private static bool TryResolveFrameTarget(", StringComparison.Ordinal);
			LogAssert.IsTrue(resolver >= 0 &&
				pets.IndexOf("NetworkObjects.TryGetSpawned(owner.NetworkObject.FirstSystem?.CoreManager, objectId", resolver, StringComparison.Ordinal) > resolver &&
				pets.IndexOf("targetObject.gameObject.scene != owner.GameObject.scene", resolver, StringComparison.Ordinal) > resolver &&
				pets.IndexOf("TargetController.MAX_TARGET_DISTANCE", resolver, StringComparison.Ordinal) > resolver,
				"a claimed id must resolve to a spawned object in the owner's lane and scene within targeting range");
		}

		[Test]
		public void HighestThreatAgainstTheOwnerWins()
		{
			AggressionDispatcher.Clear();
			try
			{
				FishMMO.UnitTests.Harness.StubCharacter owner = new FishMMO.UnitTests.Harness.StubCharacter { ID = 1 };
				FishMMO.UnitTests.Harness.StubCharacter mild = new FishMMO.UnitTests.Harness.StubCharacter { ID = 10 };
				FishMMO.UnitTests.Harness.StubCharacter furious = new FishMMO.UnitTests.Harness.StubCharacter { ID = 11 };
				FishMMO.UnitTests.Harness.StubCharacter indifferent = new FishMMO.UnitTests.Harness.StubCharacter { ID = 12 };

				AggressionState mildState = new AggressionState(mild);
				AggressionState furiousState = new AggressionState(furious);
				AggressionState indifferentState = new AggressionState(indifferent);
				mildState.Controller.RecordDamage(owner.ID, 5);
				furiousState.Controller.RecordDamage(owner.ID, 50);
				indifferentState.Controller.RecordDamage(99, 500);

				bool found = AggressionDispatcher.TryFindHighestThreatAgainst(owner, null, out FishMMO.Shared.Core.ICharacter best);
				LogAssert.IsTrue(found && ReferenceEquals(best, furious),
					"the NPC the owner has attacked the most must win, and one that only hates someone else must not be considered");

				bool filtered = AggressionDispatcher.TryFindHighestThreatAgainst(owner, c => !ReferenceEquals(c, furious), out best);
				LogAssert.IsTrue(filtered && ReferenceEquals(best, mild),
					"a candidate the caller's rule refuses must yield to the next highest");

				LogAssert.IsTrue(!AggressionDispatcher.TryFindHighestThreatAgainst(new FishMMO.UnitTests.Harness.StubCharacter { ID = 2 }, null, out _),
					"a character nobody hates resolves nothing");
			}
			finally
			{
				AggressionDispatcher.Clear();
			}
		}
	}
}
