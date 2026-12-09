using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Weather;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server keeps each scene's atlas lookup (<see cref="WorldAtlasScene.KeepEntries"/>): what it answers is what the lookup
	/// by name answers, it moves on whenever an entry is loaded or unloaded, and a weather sample is the same with it or without.
	/// </summary>
	public class KeptAtlasEntryTests
	{
		private readonly List<Object> created = new List<Object>();
		private readonly List<WorldAtlasScene> registered = new List<WorldAtlasScene>();

		[TearDown]
		public void TearDown()
		{
			WorldAtlasScene.KeepEntries = false;
			WeatherField.KeepSkies = false;
			foreach (WorldAtlasScene entry in registered)
			{
				if (entry != null)
				{
					entry.RemoveFromCache();
				}
			}
			registered.Clear();
			foreach (Object item in created)
			{
				if (item != null)
				{
					Object.DestroyImmediate(item);
				}
			}
			created.Clear();
		}

		private WorldSceneSettings Settings(string name)
		{
			var go = new GameObject(name);
			created.Add(go);
			return go.AddComponent<WorldSceneSettings>();
		}

		private WorldAtlasScene Register(string sceneName, float latitude)
		{
			var entry = ScriptableObject.CreateInstance<WorldAtlasScene>();
			entry.SceneName = sceneName;
			entry.Latitude = latitude;
			created.Add(entry);
			// A cache name of its own: the scene name is what the atlas lookup goes by.
			entry.AddToCache(sceneName + " " + registered.Count);
			registered.Add(entry);
			return entry;
		}

		[Test]
		public void TheKeptLookup_AnswersAsTheLookupByName_AndMovesOnWhenTheAtlasChanges()
		{
			const string A = "KeptAtlasEntryTests Scene A";
			const string B = "KeptAtlasEntryTests Scene B";
			WorldSceneSettings settings = Settings("Kept atlas settings");

			LogAssert.AreSame(WorldAtlasScene.Find(A), WorldSceneAtlas.Kept(settings, A), "nothing registered: as Find");

			WorldAtlasScene first = Register(A, 10f);
			LogAssert.AreSame(first, WorldAtlasScene.Find(A), "the fixture registered it");
			LogAssert.AreSame(first, WorldSceneAtlas.Kept(settings, A), "an entry loaded since the last answer is seen");
			object memo = settings.AtlasEntryMemo;
			LogAssert.AreSame(first, WorldSceneAtlas.Kept(settings, A), "asked again");
			LogAssert.AreSame(memo, settings.AtlasEntryMemo, "and answered from what was kept, not looked up again");

			LogAssert.AreSame(WorldAtlasScene.Find(B), WorldSceneAtlas.Kept(settings, B), "another name is looked up afresh");
			LogAssert.AreSame(first, WorldSceneAtlas.Kept(settings, A), "and back again");

			WorldAtlasScene second = Register(A, 20f);
			LogAssert.AreSame(second, WorldAtlasScene.Find(A), "the second entry replaced the first by name");
			LogAssert.AreSame(second, WorldSceneAtlas.Kept(settings, A), "a replacing entry is seen at once");

			second.RemoveFromCache();
			registered.Remove(second);
			LogAssert.AreSame(WorldAtlasScene.Find(A), WorldSceneAtlas.Kept(settings, A), "an unloaded entry is gone at once, as for Find");

			WorldAtlasScene third = Register(A, 30f);
			LogAssert.AreSame(third, WorldSceneAtlas.Kept(settings, A), "registered again");
			Object.DestroyImmediate(third);
			LogAssert.AreSame(WorldAtlasScene.Find(A), WorldSceneAtlas.Kept(settings, A), "an entry destroyed without unloading: as Find, never the dead one");
		}

		[Test]
		public void AtlasEntry_ReadsTheSameWithTheAtlasKeptOrNot()
		{
			WorldSceneSettings settings = Settings("Kept atlas entry settings");
			string name = settings.SceneName;
			if (!string.IsNullOrEmpty(name))
			{
				Register(name, 33f);
			}
			WorldAtlasScene.KeepEntries = false;
			WorldAtlasScene plain = settings.AtlasEntry();
			WorldAtlasScene.KeepEntries = true;
			LogAssert.AreSame(plain, settings.AtlasEntry(), "kept, first read");
			LogAssert.AreSame(plain, settings.AtlasEntry(), "kept, second read");
			LogAssert.AreEqual(LatitudeOf(plain), settings.ClimateLatitude(), "and what is read through it");
		}

		private static float LatitudeOf(WorldAtlasScene entry) => entry != null ? (float)entry.Latitude : 0f;

		[Test]
		public void TheKeptClimateState_IsTheOneTheTableHolds()
		{
			WorldSceneSettings settings = Settings("Kept climate state settings");
			WorldAtlasScene.KeepEntries = false;
			settings.SetRuntimeOffsets(0.25f, -0.5f);
			WorldAtlasScene.KeepEntries = true;
			LogAssert.AreEqual(0.25f, settings.RuntimeTemperatureOffset(), "kept: the state written before it was kept");
			LogAssert.AreEqual(-0.5f, settings.RuntimeHumidityOffset(), "both halves");
			settings.SetRuntimeOffsets(0.75f, 0.125f);
			WorldAtlasScene.KeepEntries = false;
			LogAssert.AreEqual(0.75f, settings.RuntimeTemperatureOffset(), "and what is written while kept is the table's own");
			LogAssert.AreEqual(0.125f, settings.RuntimeHumidityOffset(), "both halves");
		}

		/// <summary>
		/// Whole samples, every field to the bit, for several scenes' settings, timelines and moments: the same with the atlas
		/// kept as looked up each time, the first time a scene is asked and after.
		/// </summary>
		[Test]
		public void AWeatherSample_IsTheSameToTheBit_WithTheAtlasKeptOrNot()
		{
			var scenes = new List<WorldSceneSettings>();
			for (int i = 0; i < 3; i++)
			{
				scenes.Add(Settings("Kept atlas sample settings " + i));
			}
			string name = scenes[0].SceneName;
			if (!string.IsNullOrEmpty(name))
			{
				Register(name, 41f);
			}
			var timelines = new List<WeatherTimeline>
			{
				new WeatherTimeline { LatitudeDegrees = 5f, LongitudeDegrees = 0f },
				new WeatherTimeline { LatitudeDegrees = 47f, LongitudeDegrees = 100f },
				new WeatherTimeline { LatitudeDegrees = -30f, LongitudeDegrees = 200f, Driver = false },
			};

			var random = new System.Random(6);
			var different = new HashSet<string>();
			for (int i = 0; i < 120; i++)
			{
				WorldSceneSettings settings = scenes[random.Next(scenes.Count)];
				WeatherTimeline timeline = timelines[random.Next(timelines.Count)];
				uint tick = (uint)(random.Next(6) * 90000 + i / 10 * 300);
				var position = new Vector3(random.Next(-400, 400), random.Next(0, 120), random.Next(-400, 400));

				WorldAtlasScene.KeepEntries = false;
				string fresh = Digest(WeatherField.Sample(timeline, settings, settings.gameObject.scene, position, tick));
				WorldAtlasScene.KeepEntries = true;
				LogAssert.AreEqual(fresh, Digest(WeatherField.Sample(timeline, settings, settings.gameObject.scene, position, tick)), $"kept, sample {i}");
				LogAssert.AreEqual(fresh, Digest(WeatherField.Sample(timeline, settings, settings.gameObject.scene, position, tick)), $"kept, asked again, sample {i}");
				different.Add(fresh);
			}
			LogAssert.IsTrue(different.Count > 10, "the samples differ, so the comparison is not vacuous");
		}

		/// <summary>Every field of a value, to the bit, nested values opened up and references by identity.</summary>
		private static string Digest(object value)
		{
			var text = new StringBuilder();
			Append(text, value, 0);
			return text.ToString();
		}

		private static void Append(StringBuilder text, object value, int depth)
		{
			if (value == null)
			{
				text.Append("null;");
				return;
			}
			System.Type type = value.GetType();
			switch (value)
			{
				case float f:
					text.Append(System.BitConverter.ToInt32(System.BitConverter.GetBytes(f), 0)).Append(';');
					return;
				case double d:
					text.Append(System.BitConverter.DoubleToInt64Bits(d)).Append(';');
					return;
			}
			if (type.IsPrimitive || type.IsEnum)
			{
				text.Append(value).Append(';');
				return;
			}
			if (!type.IsValueType || depth > 8)
			{
				text.Append(type.Name).Append('#').Append(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value)).Append(';');
				return;
			}
			text.Append('{');
			foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				text.Append(field.Name).Append('=');
				Append(text, field.GetValue(value), depth + 1);
			}
			text.Append('}');
		}
	}
}
