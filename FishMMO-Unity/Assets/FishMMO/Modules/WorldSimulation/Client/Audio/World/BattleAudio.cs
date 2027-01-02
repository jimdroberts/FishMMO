using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>Uses the existing spatial effects pool. Never schedules a voice for an inaudible event.</summary>
	internal sealed class BattleAudio : System.IDisposable
	{
		private readonly WorldAudio world;
		private readonly System.Random random = new System.Random();
		private readonly System.Collections.Generic.Dictionary<string, int> previous = new System.Collections.Generic.Dictionary<string, int>();

		public BattleAudio(WorldAudio world)
		{
			this.world = world;
			CombatAudioEvents.Activated += Cast;
			CombatAudioEvents.WingBeat += Wing;
			CombatAudioEvents.Landed += Hit;
			CombatAudioEvents.Guarded += Guard;
		}

		public void Dispose()
		{
			CombatAudioEvents.Activated -= Cast;
			CombatAudioEvents.WingBeat -= Wing;
			CombatAudioEvents.Landed -= Hit;
			CombatAudioEvents.Guarded -= Guard;
		}

		public static void Warm()
		{
			foreach (string name in WarmNames)
			{
				RecordedSounds.Want(name);
			}
		}

		private static readonly string[] WarmNames =
		{
			"Combat Hit Arrow",
			"Combat Hit Blade",
			"Combat Hit Shield",
			"Combat Parry",
			"Combat Swing Blade",
			"Combat Swing Heavy",
			"Combat Swing Light",
			"Spell Arcane Release",
			"Spell Earth Impact",
			"Spell Earth Release",
			"Spell Fire Impact",
			"Spell Fire Release",
			"Spell Holy Release",
			"Spell Ice Impact",
			"Spell Ice Release",
			"Spell Lightning Impact",
			"Spell Lightning Release",
			"Spell Nature Release",
			"Spell Shadow Release",
			"Spell Wind Release",
			"Combat Wing",
			"Combat Bow",
			"Combat Crossbow",
			"Combat Arrow Flight",
			"Combat Dragon Breath",
			"Combat Dragon Roar",
			"Combat Ignar",
			"Combat Hopper",
			"Combat Frost Breath",
		};

		private void Play(Vector3 at, string name, float width, float gain, float delay = 0f, float range = 55f)
		{
			float distance = Vector3.Distance(at, world.ListenerPosition);
			if (distance >= range)
			{
				return;
			}
			AudioClip[] clips = RecordedSounds.Takes(name, width);
			if (clips == null || clips.Length == 0)
			{
				return;
			}
			int index = random.Next(clips.Length);
			if (clips.Length > 1 && previous.TryGetValue(name, out int last) && index == last)
			{
				index = (index + 1 + random.Next(clips.Length - 1)) % clips.Length;
			}
			previous[name] = index;
			float level = gain * OneShotVoices.Spreading(distance, range > 70f ? 7f : 3f, range);
			world.Effects.Play(clips[index], at, level, 0.95f + (float)random.NextDouble() * 0.1f,
				delay + Mathf.Max(0f, distance - 20f) / 340f, OneShotVoices.AirCutoff(distance));
		}

		private float nextGuard;
		private Vector3 lastGuard;

		private void Guard(Vector3 at)
		{
			// Suppress repeated predictions at the same shield.
			if (Time.unscaledTime < nextGuard && (at - lastGuard).sqrMagnitude < 1f)
			{
				return;
			}
			nextGuard = Time.unscaledTime + 0.12f;
			lastGuard = at;
			Play(at, "Combat Hit Shield", 1f, 0.92f);
		}

		private void Wing(Vector3 at) => Play(at, "Combat Wing", 1.8f, 0.64f, 0f, 100f);

		private void Cast(Vector3 at, string ability, float release)
		{
			switch (ability)
			{
				case "Piercing Arrow":
				case "Ricochet Shot":
				case "Crossbow Shot":
					Play(at, ability == "Crossbow Shot" ? "Combat Crossbow" : "Combat Bow", 0.7f, 0.8f, release);
					Play(at, "Combat Arrow Flight", 0.6f, 0.44f, release + 0.06f);
					return;
				case "Terrible Roar":
					Play(at, "Combat Dragon Roar", 4.2f, 1f, 0f, 150f);
					return;
				case "Flame Breath":
					Play(at, "Combat Dragon Breath", 4.3f, 1f, release, 110f);
					return;
				case "Fly Slam":
				case "Wing Buffet":
					Wing(at);
					Play(at, "Combat Wing", 1.8f, 0.86f, 0.8f, 110f);
					return;
				case "Hammer Charge":
				case "Forge Call":
				case "Forge Bellow":
					Play(at, "Combat Ignar", 4.2f, 1f, 0f, 140f);
					return;
				case "Freezing Breath":
					Play(at, "Combat Frost Breath", 4.2f, 0.9f, release, 100f);
					return;
				case "Leaping Strike":
				case "Frost Hop":
				case "Icefall":
					Play(at, "Combat Hopper", 3.3f, 0.88f, 0f, 95f);
					return;
				case "Rimeshield Bash":
					Play(at, "Combat Hit Shield", 1f, 0.85f, release, 75f);
					return;
				case "Rimeblade Sweep":
				case "Hammer Rush":
				case "Overhead Smash":
				case "Fiery Hammer Swipe":
				case "Hammer Combo":
				case "Dragon Bite":
				case "Dragon Claw":
				case "Tail Whip":
					Play(at, "Combat Swing Heavy", 0.9f, 0.86f, Mathf.Max(0f, release - 0.21f), 80f);
					return;
				case "Deflect":
					Play(at, "Combat Parry", 0.9f, 0.76f);
					return;
				case "Shield Block":
					Play(at, "Combat Swing Light", 0.5f, 0.38f);
					return;
				case "Cleave":
				case "Stunning Blow":
				case "Orc Slam":
					Play(at, "Combat Swing Heavy", 0.9f, 0.64f, Mathf.Max(0f, release - 0.21f));
					return;
				case "Punch":
				case "Clumsy Blow":
				case "Pommel Strike":
					Play(at, "Combat Swing Light", 0.5f, 0.54f, Mathf.Max(0f, release - 0.09f));
					return;
				case "Stab":
				case "Lunge":
				case "Hamstring":
				case "Rend":
				case "Swipe":
				case "Disrupting Strike":
					Play(at, "Combat Swing Blade", 0.7f, 0.65f, Mathf.Max(0f, release - 0.12f));
					return;
				case "Lesser Fireball":
				case "Orc Firebolt":
				case "Ember Dart":
				case "Ember Orb":
				case "Ignite":
				case "Lesser Flame":
				case "Area Lesser Fire":
				case "Searing Beam":
				case "Summon Fire Elemental":
				case "Summon Lesser Fire Elemental":
					Play(at, "Spell Fire Release", 1.6f, 0.68f, release, 70f);
					return;
				case "Freezing Bolt":
				case "Frost Shard":
					Play(at, "Spell Ice Release", 1.6f, 0.68f, release, 70f);
					return;
				case "Chain Lightning":
				case "Forked Bolt":
					Play(at, "Spell Lightning Release", 1.6f, 0.68f, release, 70f);
					return;
				case "Blink Bolt":
				case "Lesser Teleport":
				case "Dispel Magic":
				case "Self Dispel Magic":
				case "Arcane Ward":
				case "See Invisible":
				case "Mesmerize":
				case "Mark":
				case "Recall":
				case "Portal to Bind":
				case "Gate":
					Play(at, "Spell Arcane Release", 1.6f, 0.68f, release, 70f);
					return;
				case "Self Minor Armor":
				case "Area Minor Armor":
				case "Stone Spike":
				case "Area Knockback":
					Play(at, "Spell Earth Release", 1.6f, 0.68f, release, 70f);
					return;
				case "Lesser Heal Self":
				case "Lesser Heal":
				case "Area Lesser Heal":
				case "Recall to Home":
				case "Call to Arms":
					Play(at, "Spell Holy Release", 1.6f, 0.68f, release, 70f);
					return;
				case "Rejuvenate Self":
				case "Rejuvenate":
				case "Root":
				case "Mount":
					Play(at, "Spell Nature Release", 1.6f, 0.68f, release, 70f);
					return;
				case "Drain Life":
				case "Grave Siphon":
				case "Shadowstep":
				case "Invisibility":
					Play(at, "Spell Shadow Release", 1.6f, 0.68f, release, 70f);
					return;
				case "Gale Palm":
				case "Self Minor Movement Speed":
				case "Area Minor Movement Speed":
					Play(at, "Spell Wind Release", 1.6f, 0.68f, release, 70f);
					return;
			}
		}

		private void Hit(Vector3 at, string element, bool ranged)
		{
			if (element != null)
			{
				string impact = null;
				if (element.StartsWith("Fire", System.StringComparison.Ordinal)) { impact = "Spell Fire Impact"; }
				else if (element.StartsWith("Water", System.StringComparison.Ordinal)) { impact = "Spell Ice Impact"; }
				else if (element.StartsWith("Wind", System.StringComparison.Ordinal)) { impact = "Spell Lightning Impact"; }
				else if (element.StartsWith("Earth", System.StringComparison.Ordinal)) { impact = "Spell Earth Impact"; }
				if (impact != null)
				{
					Play(at, impact, 2f, 0.72f);
					return;
				}
			}
			if (ranged)
			{
				Play(at, "Combat Hit Arrow", 0.7f, 0.74f);
			}
			else
			{
				Play(at, "Combat Hit Blade", 0.8f, 0.68f);
			}
		}
	}
}
