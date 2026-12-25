using System;
using System.Collections.Generic;
using System.Globalization;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Transports;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

[assembly: FishMMO.Server.Implementation.World.SceneServer.OperatorCommandProvider(typeof(FishMMO.Server.Implementation.World.SceneServer.ObserverDebugCommands))]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/gm observer</c>: draws debug spheres around the caller at the server's observer distances (where characters,
	/// interactables and dropped items appear and disappear) and, with <c>all</c>, at the NPC parking distances.
	/// </summary>
	public sealed class ObserverDebugCommands : OperatorCommandProvider
	{
		/// <summary>Objects seen from this far (Titans) are left out: a sphere that size says nothing at ground level.</summary>
		public const float FarthestDrawn = 500f;

		private static readonly Color ShowColor = new Color(0.25f, 1f, 0.45f);
		private static readonly Color HideColor = new Color(1f, 0.85f, 0.2f);
		private static readonly Color ItemColor = new Color(0.3f, 0.85f, 1f);
		private static readonly Color StaticWakeColor = new Color(0.45f, 0.55f, 1f);
		private static readonly Color NpcWakeColor = new Color(1f, 0.55f, 0.15f);
		private static readonly Color NpcParkColor = new Color(1f, 0.25f, 0.25f);

		/// <summary>Characters drawing the spheres now, so a bare <c>/gm observer</c> toggles.</summary>
		private static readonly HashSet<long> showing = new HashSet<long>();

		private static readonly string[] Help =
		{
			"observer - toggles debug spheres around you at the server's observer distances",
			"observer on | off - shows or hides them",
			"observer all - also draws the NPC parking distances (wake and park)",
		};

		/// <inheritdoc />
		public override IEnumerable<OperatorCommand> GameMasterCommands(IOperatorCommandHost host)
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = "observer", Aliases = new[] { "observers", "viewrange" }, Category = "Debug",
					Summary = "Spheres around you at the observer distances; 'all' adds NPC parking. on/off/all, or toggles.",
					Arguments = "state:Choice=on,off,all,help?",
					Run = (character, arguments) => Observer(host, character, arguments),
				},
			};
		}

		private static void Observer(IOperatorCommandHost host, IPlayerCharacter character, string arguments)
		{
			if (character == null || character.NetworkObject == null)
			{
				return;
			}
			string state = OperatorCommandParsing.SplitFirstWord(arguments, out _).ToLowerInvariant();
			if (state == "help")
			{
				host.ReplyLines(character, Help);
				return;
			}
			Connection owner = character.Owner;
			if (owner == null || !owner.IsUsable)
			{
				host.ReplyLines(character, new[] { "Observer spheres: you have no client to draw them on." });
				return;
			}

			bool show = state == "on" || state == "all" || (state != "off" && !showing.Contains(character.ID));
			if (!show)
			{
				showing.Remove(character.ID);
				owner.SendMessage(Channel.Reliable, new ObserverDebugBroadcast { Show = false, Radii = new float[0], Colors = new uint[0] });
				host.ReplyLines(character, new[] { "Observer spheres off." });
				return;
			}

			var radii = new List<float>();
			var colors = new List<uint>();
			var lines = new List<string> { "Observer spheres on (centred on you; the server's own distances):" };
			CoreManager networkManager = NetworkLanes.Primary(NucleusUnity.CoreManager);
			AddObserverSpheres(networkManager, radii, colors, lines);
			if (state == "all")
			{
				AddParkingSpheres(networkManager, radii, colors, lines);
			}
			showing.Add(character.ID);
			owner.SendMessage(Channel.Reliable, new ObserverDebugBroadcast { Show = true, Radii = radii.ToArray(), Colors = colors.ToArray() });
			lines.Add("/gm observer off removes them.");
			host.ReplyLines(character, lines);
		}

		/// <summary>One appear and one disappear sphere per distinct observer distance, labelled by who uses it.</summary>
		/// <remarks>
		/// The distances are read from the spawned objects' observer streaming entries
		/// (<see cref="ObserverStreamingEntry.ClassifiedCondition"/>), so a classification nothing in this process has spawned
		/// is not drawn.
		/// </remarks>
		private static void AddObserverSpheres(CoreManager networkManager, List<float> radii, List<uint> colors, List<string> lines)
		{
			var byShow = new SortedDictionary<float, List<string>>();
			var hideOf = new Dictionary<float, float>();
			var seen = new HashSet<ObserverClassification>();
			var titans = new List<string>();
			NetworkSystemObject[] networkObjects = networkManager != null ? UnityEngine.Object.FindObjectsByType<NetworkSystemObject>() : Array.Empty<NetworkSystemObject>();
			for (int i = 0; i < networkObjects.Length; i++)
			{
				ClassifiedDistanceCondition classified = ObserverStreamingRegistry.Get(networkObjects[i])?.ClassifiedCondition;
				if (classified == null || !seen.Add(classified.Classification))
				{
					continue;
				}
				float showAt = classified.GetMaximumDistance();
				string name = classified.Classification.ToString();
				if (showAt > FarthestDrawn)
				{
					titans.Add($"{name} {showAt.ToString("F0", CultureInfo.InvariantCulture)} m");
					continue;
				}
				if (!byShow.TryGetValue(showAt, out List<string> names))
				{
					names = new List<string>();
					byShow[showAt] = names;
					hideOf[showAt] = showAt * (1f + classified.GetHideDistancePercent());
				}
				names.Add(name);
			}

			foreach (KeyValuePair<float, List<string>> pair in byShow)
			{
				bool items = pair.Value.Count == 1 && pair.Value[0] == ObserverClassification.WorldItem.ToString();
				string who = string.Join(", ", pair.Value);
				Add(radii, colors, pair.Key, items ? ItemColor : ShowColor);
				lines.Add($"  {(items ? "cyan" : "green")} {Metres(pair.Key)}: {who} appear");
				float hide = hideOf[pair.Key];
				if (hide > pair.Key + 0.5f)
				{
					Add(radii, colors, hide, items ? ItemColor * 0.7f : HideColor);
					lines.Add($"  {(items ? "dim cyan" : "yellow")} {Metres(hide)}: {who} disappear");
				}
			}
			if (titans.Count > 0)
			{
				lines.Add($"  not drawn: {string.Join(", ", titans)}");
			}
			if (byShow.Count == 0)
			{
				lines.Add("  no classified observer conditions found on the networked prefabs.");
			}
		}

		private static void AddParkingSpheres(CoreManager networkManager, List<float> radii, List<uint> colors, List<string> lines)
		{
			if (!SlotParkingHost.TryGet(networkManager, out SlotParkingHost parking))
			{
				lines.Add("  NPC parking is not running on this server: nothing parks.");
				return;
			}
			SlotParkingSettings rules = parking.State.Settings;
			Add(radii, colors, rules.StaticWakeDistance, StaticWakeColor);
			lines.Add($"  blue {Metres(rules.StaticWakeDistance)}: gathering nodes and static objects wake (they park beyond {Metres(rules.StaticParkDistance)})");
			Add(radii, colors, rules.WakeDistance, NpcWakeColor);
			lines.Add($"  orange {Metres(rules.WakeDistance)}: NPCs wake");
			Add(radii, colors, rules.ParkDistance, NpcParkColor);
			lines.Add($"  red {Metres(rules.ParkDistance)}: NPCs park once nobody has been inside it for {rules.ParkDelaySeconds.ToString("F0", CultureInfo.InvariantCulture)} s");
			lines.Add($"  now: {parking.ParkedCount} parked, {parking.LiveCount} live on this server");
		}

		private static void Add(List<float> radii, List<uint> colors, float radius, Color color)
		{
			radii.Add(radius);
			colors.Add(Pack(color));
		}

		/// <summary>Packs a colour as RGBA, red in the highest byte.</summary>
		public static uint Pack(Color color)
		{
			Color32 c = color;
			return ((uint)c.r << 24) | ((uint)c.g << 16) | ((uint)c.b << 8) | c.a;
		}

		private static string Metres(float value) => value.ToString("F0", CultureInfo.InvariantCulture) + " m";
	}
}
