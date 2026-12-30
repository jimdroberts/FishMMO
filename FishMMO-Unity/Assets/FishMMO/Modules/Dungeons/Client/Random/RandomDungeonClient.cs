using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Shared.Dungeons;

namespace FishMMO.Client
{
	/// <summary>
	/// Builds, on the client, the dungeon the server made as it was entered. The server says the design, the seed and where it
	/// stands; this makes the same dungeon, compares its number with the server's and stands it up.
	/// </summary>
	/// <remarks>
	/// Nothing of it holds the game up: the dungeon is worked out on another thread, or, in a browser, which has none, laid a little
	/// a frame from the plan the server sends; and it is stood up a little a frame.
	/// The scene counts as still loading until there is a floor, so the character is not brought in over nothing. A client whose
	/// dungeon comes out different would walk through walls the server has and be stopped by some it has not: it says so and
	/// leaves the instance instead.
	/// </remarks>
	public sealed class RandomDungeonClient : IClientService
	{
		public const string ServiceId = "dungeons.random";

		/// <summary>The longest a loaded scene waits for the server to say what stands in it.</summary>
		private const float WordSeconds = 30f;
		/// <summary>The longest the loading screen stays for what is only seen, once there is something to stand on.</summary>
		private const float LookSeconds = 10f;
		/// <summary>The longest a browser waits for the server's plan before it works out its own.</summary>
		private const float PlanSeconds = 10f;
		/// <summary>How long a frame may work on a dungeon while the loading screen is up.</summary>
		private const double FrameMilliseconds = 8.0;
		/// <summary>The server takes one wish to leave every two seconds.</summary>
		private const float LeaveEverySeconds = 2.5f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Install() => ClientServices.Register(ServiceId, () => new RandomDungeonClient());

		private CoreManager manager;
		private RandomDungeonHost host;
		private RandomDungeonBroadcast? told;
		private Task<RandomDungeon> making;
		private RandomDungeonOrder order;
		/// <summary>The plan was asked for and has not come.</summary>
		private bool asked;
		private float askedAt;
		/// <summary>What lays the plan that was sent, and what comes of it.</summary>
		private IEnumerator<int> laying;
		private RandomDungeon laid;
		/// <summary>What is solid is still being stood up.</summary>
		private bool standing;
		private SceneContentLoads.Load hold;
		private float openedAt, stoodAt;
		private bool refused;
		private IPlayerCharacter character;
		private GameObject footing;
		private float leaveAt;

		public void Initialize(CoreManager manager)
		{
			if (manager == null || manager.MessageManager == null || this.manager != null)
			{
				return;
			}
			this.manager = manager;
			manager.MessageManager.RegisterMessageHandler<RandomDungeonBroadcast>(OnTold);
			manager.MessageManager.RegisterMessageHandler<RandomDungeonPlanBroadcast>(OnPlan);
			RandomDungeonHost.Opened += OnOpened;
			RandomDungeonHost.Closed += OnClosed;
			IPlayerCharacter.OnStartLocalClient += OnCharacterStarted;
			IPlayerCharacter.OnStopLocalClient += OnCharacterStopped;
			foreach (RandomDungeonHost open in RandomDungeonHost.Open)
			{
				OnOpened(open);
			}
		}

		public void Shutdown()
		{
			if (manager == null)
			{
				return;
			}
			manager.MessageManager?.UnregisterMessageHandler<RandomDungeonBroadcast>(OnTold);
			manager.MessageManager?.UnregisterMessageHandler<RandomDungeonPlanBroadcast>(OnPlan);
			RandomDungeonHost.Opened -= OnOpened;
			RandomDungeonHost.Closed -= OnClosed;
			IPlayerCharacter.OnStartLocalClient -= OnCharacterStarted;
			IPlayerCharacter.OnStopLocalClient -= OnCharacterStopped;
			Forget();
			told = null;
			manager = null;
		}

		/// <summary>
		/// Keeps what the server said: the character that leaves one scene may stop only after the next scene's dungeon has been
		/// told, and every scene entered brings its own word again.
		/// </summary>
		public void Clear()
		{
		}

		private void OnTold(in MessageContext context, RandomDungeonBroadcast message)
		{
			told = message;
			if (host != null)
			{
				Begin();
			}
		}

		private void OnOpened(RandomDungeonHost opened)
		{
			Forget();
			host = opened;
			openedAt = Time.realtimeSinceStartup;
			hold = SceneContentLoads.Begin("the dungeon");
			Begin();
		}

		private void OnClosed(RandomDungeonHost closed)
		{
			if (closed == host)
			{
				Forget();
				told = null;
			}
		}

		/// <summary>Lets go of everything that belongs to the scene.</summary>
		private void Forget()
		{
			host = null;
			Stop();
			refused = false;
			hold?.End();
			hold = null;
			if (footing != null)
			{
				UnityEngine.Object.Destroy(footing);
			}
			footing = null;
		}

		/// <summary>Lets go of a dungeon that is still being made.</summary>
		private void Stop()
		{
			making = null;
			order = null;
			asked = false;
			laying = null;
			laid = null;
			standing = false;
		}

		/// <summary>Starts making the dungeon, once there is both a scene for it and the server's word.</summary>
		private void Begin()
		{
			if (host == null || !told.HasValue || refused || host.Design == null || host.Design.Id != told.Value.Design)
			{
				return;
			}
			if (host.Dungeon != null && host.Dungeon.Seed == told.Value.Seed && host.Origin == told.Value.Origin)
			{
				return;
			}
			Stop();
			order = RandomDungeonOrder.For(host.Design, told.Value.Seed);
			if (order == null)
			{
				Refuse(0, "its design has nothing to build from");
				return;
			}
			hold ??= SceneContentLoads.Begin("the dungeon");
#if UNITY_WEBGL && !UNITY_EDITOR
			// There is no other thread in a browser.
			asked = true;
			askedAt = Time.realtimeSinceStartup;
			Client.Broadcast(new RandomDungeonPlanRequestBroadcast { Design = told.Value.Design }, Channel.Reliable);
#else
			RandomDungeonOrder made = order;
			making = Task.Run(() => made.Make().Foresee());
#endif
		}

		private void OnPlan(in MessageContext context, RandomDungeonPlanBroadcast message)
		{
			if (!asked || !told.HasValue || message.Seed != told.Value.Seed)
			{
				return;
			}
			asked = false;
			if (message.Plan == null || message.Plan.Length == 0)
			{
				MakeHere();
				return;
			}
			laying = order.Lay(message.Plan, made => laid = made);
		}

		/// <summary>Works it all out at once, which holds everything up: only when the server sends no plan.</summary>
		private void MakeHere()
		{
			try
			{
				making = Task.FromResult(order.Make().Foresee());
			}
			catch (Exception exception)
			{
				making = Task.FromException<RandomDungeon>(exception);
			}
		}

		/// <summary>Goes on laying the plan that was sent for a few milliseconds.</summary>
		private void Lay()
		{
			double until = Time.realtimeSinceStartupAsDouble + FrameMilliseconds * 0.001;
			try
			{
				while (laying.MoveNext())
				{
					if (Time.realtimeSinceStartupAsDouble >= until)
					{
						return;
					}
				}
				making = Task.FromResult(laid);
			}
			catch (Exception exception)
			{
				making = Task.FromException<RandomDungeon>(exception);
			}
			laying = null;
			laid = null;
		}

		public void Tick(float deltaTime)
		{
			if (host == null)
			{
				return;
			}
			if (refused)
			{
				Leave();
				return;
			}
			if (asked)
			{
				if (Time.realtimeSinceStartup - askedAt > PlanSeconds)
				{
					asked = false;
					MakeHere();
				}
				return;
			}
			if (laying != null)
			{
				Lay();
				return;
			}
			if (standing)
			{
				Stand();
				return;
			}
			if (making != null)
			{
				if (making.IsCompleted)
				{
					Task<RandomDungeon> made = making;
					making = null;
					Take(made);
				}
				return;
			}
			if (host.Dungeon == null)
			{
				if (Time.realtimeSinceStartup - openedAt > WordSeconds)
				{
					Refuse(0, "the server did not say which one it is");
				}
				return;
			}
			if (hold != null && (host.Building.Complete || Time.realtimeSinceStartup - stoodAt > LookSeconds) &&
				// The ground is there for the own character before it is let go.
				FishMMO.Collision.MotorCollisionWorlds.Gather(host.gameObject.scene, FrameMilliseconds))
			{
				hold.End();
				hold = null;
			}
			Dress();
		}

		private void Take(Task<RandomDungeon> made)
		{
			if (made.Status != TaskStatus.RanToCompletion)
			{
				Refuse(0, (made.Exception?.GetBaseException())?.ToString() ?? "it was given up");
				return;
			}
			RandomDungeon dungeon = made.Result;
			if (!told.HasValue || dungeon.Seed != told.Value.Seed)
			{
				Begin();
				return;
			}
			string differs = Differs(told.Value, dungeon);
			if (differs != null)
			{
				Refuse(dungeon.Hash, differs);
				return;
			}
			try
			{
				host.BeginStand(dungeon, told.Value.Origin, false);
				standing = true;
			}
			catch (Exception exception)
			{
				host.Clear();
				Refuse(dungeon.Hash, exception.ToString());
			}
		}

		/// <summary>Goes on standing it up for a few milliseconds.</summary>
		private void Stand()
		{
			RandomDungeon dungeon = host.Dungeon;
			try
			{
				if (!host.StandMore(FrameMilliseconds))
				{
					return;
				}
			}
			catch (Exception exception)
			{
				standing = false;
				host.Clear();
				Refuse(dungeon.Hash, exception.ToString());
				return;
			}
			standing = false;
			stoodAt = Time.realtimeSinceStartup;
			WaysOut(dungeon);
			RandomDungeonRooms.Offer(host);
			host.Rest();
		}

		/// <summary>Why a dungeon made here may not be walked in: it is not the one the server told of. Null when it is.</summary>
		internal static string Differs(in RandomDungeonBroadcast server, RandomDungeon own)
		{
			return own.Hash == server.Hash ? null : $"it came out as {own.HashWords}, the server's is {server.Hash:X16}";
		}

		// ── What only shows ──────────────────────────────────────────

		/// <summary>The light in the ways out. They are the server's; here they are only seen.</summary>
		private void WaysOut(RandomDungeon dungeon)
		{
			foreach (DungeonMark mark in dungeon.Build.Marks)
			{
				if (mark.Kind != DungeonMarkKind.WayOut)
				{
					continue;
				}
				GameObject look = RandomDungeonPart.Hang(host.Building.Layout, Kit(dungeon.Plan.Spaces[mark.Space].Kit), DungeonRole.WayOut, 0, host.Building.transform);
				if (look != null)
				{
					Vector3 facing = new Vector3(mark.Facing.x, 0f, mark.Facing.z);
					look.transform.localPosition = mark.Position;
					look.transform.localRotation = facing.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(facing, Vector3.up) : Quaternion.identity;
				}
			}
		}

		/// <summary>Gives the doors, seals and levers that have arrived the look of the room they stand in.</summary>
		private void Dress()
		{
			for (int i = 0; i < RandomDungeonPart.Standing.Count; i++)
			{
				RandomDungeonPart part = RandomDungeonPart.Standing[i];
				if (part.Dressed == null && host.Holds(part.transform.position))
				{
					// It may have come before the dungeon was built here, and known no size then.
					part.Fit(host.Scale);
					part.Dress(host.Building.Layout, Kit(KitAt(host.Dungeon, part.Role, host.Grid(part.transform.position))));
				}
			}
		}

		/// <summary>Which of the dungeon's kits a thing at a place is from.</summary>
		internal static int KitAt(RandomDungeon dungeon, DungeonRole role, Vector3 at)
		{
			int kit = 0;
			float nearest = float.MaxValue;
			if (role == DungeonRole.Seal || role == DungeonRole.Lever)
			{
				foreach (DungeonMark mark in dungeon.Build.Marks)
				{
					float far = (mark.Position - at).sqrMagnitude;
					if (mark.Kind == (role == DungeonRole.Seal ? DungeonMarkKind.Key : DungeonMarkKind.Lever) && far < nearest)
					{
						nearest = far;
						kit = dungeon.Plan.Spaces[mark.Space].Kit;
					}
				}
				return kit;
			}
			foreach (DungeonLeaf leaf in dungeon.Build.Leaves)
			{
				float far = (leaf.Hinge - at).sqrMagnitude;
				if (far < nearest)
				{
					nearest = far;
					kit = leaf.Kit;
				}
			}
			return kit;
		}

		private DungeonKit Kit(int index)
		{
			var kits = host.Design.Variants[host.Dungeon.Variant].Kits;
			return kits[Mathf.Clamp(index, 0, kits.Count - 1)];
		}

		// ── When it cannot be built ──────────────────────────────────

		private void Refuse(ulong hash, string why)
		{
			refused = true;
			uint design = host.Design != null ? host.Design.Id : 0;
			Log.Error("RandomDungeonClient", $"The dungeon in {host.gameObject.scene.name} could not be built here (seed {told?.Seed ?? 0}): {why}. Leaving it.");
			Client.Broadcast(new RandomDungeonRefusedBroadcast { Design = design, Hash = hash }, Channel.Reliable);
			// The way out leads through the world: the character has to come in before it can be sent back.
			hold?.End();
			hold = null;
			if (character != null)
			{
				Hold(character);
			}
		}

		private void OnCharacterStarted(IPlayerCharacter started)
		{
			character = started;
			if (refused)
			{
				Hold(started);
			}
		}

		private void OnCharacterStopped(IPlayerCharacter stopped)
		{
			if (ReferenceEquals(character, stopped))
			{
				character = null;
			}
		}

		/// <summary>Gives the character something to stand on for the moments until it is sent back.</summary>
		private void Hold(IPlayerCharacter stood)
		{
			if (footing == null)
			{
				footing = new GameObject("Footing") { layer = Mathf.Max(0, LayerMask.NameToLayer("Ground")) };
				UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(footing, host.gameObject.scene);
				footing.transform.position = stood.Transform.position + Vector3.down * 0.55f;
				footing.AddComponent<BoxCollider>().size = new Vector3(10f, 1f, 10f);
			}
			ChatWindow.ShowSystem("This dungeon could not be built on your side, so you are being sent back. If it happens again, restart the game to get its latest version.");
			leaveAt = 0f;
		}

		private void Leave()
		{
			if (character == null || Time.realtimeSinceStartup < leaveAt)
			{
				return;
			}
			leaveAt = Time.realtimeSinceStartup + LeaveEverySeconds;
			Client.Broadcast(new RequestLeaveInstanceBroadcast(), Channel.Reliable);
		}
	}
}
