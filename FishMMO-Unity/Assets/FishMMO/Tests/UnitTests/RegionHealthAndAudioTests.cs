using System.Collections.Generic;
using System.Runtime.Serialization;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A region's Health change goes through the damage and heal path (so a drain can kill), and a region's sound reaches the
	/// installed player.
	/// </summary>
	public class RegionHealthAndAudioTests
	{
		private sealed class Recorder : IDamageable, IHealable
		{
			public readonly List<string> Calls = new List<string>();

			public int Damage(ICharacter attacker, int amount, DamageAttributeTemplate damageAttribute, bool ignoreAchievements = false, bool periodic = false)
			{
				Calls.Add($"damage {amount} by {(attacker == null ? "nobody" : "someone")} type {(damageAttribute == null ? "none" : damageAttribute.name)} periodic {periodic}");
				return amount;
			}

			public int Heal(ICharacter healer, int amount, bool ignoreAchievements = false, bool periodic = false)
			{
				Calls.Add($"heal {amount} by {(healer == null ? "nobody" : "someone")} periodic {periodic}");
				return amount;
			}
		}

		private static CharacterResourceAttribute MakeResource() =>
			(CharacterResourceAttribute)FormatterServices.GetUninitializedObject(typeof(CharacterResourceAttribute));

		[Test]
		public void AHealthDrain_IsDamage_ThatCanKill()
		{
			CharacterResourceAttribute health = MakeResource();
			var recorder = new Recorder();

			Assert.IsTrue(ApplyRegionAttributeAction.TryChangeHealth(health, health, recorder, recorder, -7));

			CollectionAssert.AreEqual(new[] { "damage 7 by nobody type none periodic True" }, recorder.Calls,
				"True damage, credited to nobody, periodic: the path that kills at zero.");
		}

		[Test]
		public void AHealthGain_IsAHeal()
		{
			CharacterResourceAttribute health = MakeResource();
			var recorder = new Recorder();

			Assert.IsTrue(ApplyRegionAttributeAction.TryChangeHealth(health, health, recorder, recorder, 4));

			CollectionAssert.AreEqual(new[] { "heal 4 by nobody periodic True" }, recorder.Calls);
		}

		[Test]
		public void AnyOtherResource_OrNoChange_IsLeftToTheDirectPath()
		{
			CharacterResourceAttribute health = MakeResource();
			CharacterResourceAttribute mana = MakeResource();
			var recorder = new Recorder();

			Assert.IsFalse(ApplyRegionAttributeAction.TryChangeHealth(mana, health, recorder, recorder, -7), "Mana moves directly, as before.");
			Assert.IsFalse(ApplyRegionAttributeAction.TryChangeHealth(health, health, recorder, recorder, 0), "Nothing to do.");
			Assert.IsFalse(ApplyRegionAttributeAction.TryChangeHealth(health, null, recorder, recorder, -7), "A character without health.");
			Assert.IsFalse(ApplyRegionAttributeAction.TryChangeHealth(health, health, null, null, -7), "Nothing to take the damage.");
			CollectionAssert.IsEmpty(recorder.Calls);
		}

		[Test]
		public void ARegionSound_ReachesThePlayer_AtAClampedVolume()
		{
			System.Action<AudioClip, float> saved = RegionAudio.Player;
			AudioClip clip = AudioClip.Create("RegionAudioTest", 64, 1, 8000, false);
			var played = new List<(AudioClip, float)>();
			try
			{
				RegionAudio.Player = (c, v) => played.Add((c, v));
				RegionAudio.Play(clip, 0.4f);
				RegionAudio.Play(clip, 3f);
				RegionAudio.Play(null, 1f);

				Assert.AreEqual(2, played.Count, "A missing clip plays nothing.");
				Assert.AreSame(clip, played[0].Item1);
				Assert.AreEqual(0.4f, played[0].Item2, 1e-6f);
				Assert.AreEqual(1f, played[1].Item2, 1e-6f, "Clamped to 0..1.");

				RegionAudio.Player = null;
				Assert.DoesNotThrow(() => RegionAudio.Play(clip, 1f), "A server has no player: nothing happens.");
			}
			finally
			{
				RegionAudio.Player = saved;
				Object.DestroyImmediate(clip);
			}
		}

		[Test]
		public void TheRegionSoundAction_HasALoudness_FullByDefault()
		{
			Assert.AreEqual(1f, new PlayRegionAudioAction().Volume);
		}
	}
}
