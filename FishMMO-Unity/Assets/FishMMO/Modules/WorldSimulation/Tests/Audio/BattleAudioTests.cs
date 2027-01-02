using FishMMO.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests.Audio
{
	public class BattleAudioTests
	{
		[TestCase("Wing", 1.8f)]
		[TestCase("Bow", 0.7f)]
		[TestCase("Crossbow", 0.7f)]
		[TestCase("Arrow Flight", 0.6f)]
		[TestCase("Dragon Breath", 4.3f)]
		[TestCase("Dragon Roar", 4.2f)]
		[TestCase("Ignar", 4.2f)]
		[TestCase("Hopper", 3.3f)]
		[TestCase("Frost Breath", 4.2f)]
		public void FourTakesAvailableAtRuntime(string effect, float duration)
		{
			string name = "Combat " + effect;
			string path = RecordedSounds.Folder + name + ".ogg";
			var settings = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
			var entry = settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(path));
			Assert.IsNotNull(entry, name);
			Assert.AreEqual(RecordedSounds.AddressPrefix + name, entry.address);
			Assert.IsEmpty(entry.labels);
			var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
			Assert.AreEqual(1, clip.channels);
			Assert.AreEqual(4 * duration, clip.length, 0.05f);
			var importer = (AudioImporter)AssetImporter.GetAtPath(path);
			Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType);
		}
	}
}
