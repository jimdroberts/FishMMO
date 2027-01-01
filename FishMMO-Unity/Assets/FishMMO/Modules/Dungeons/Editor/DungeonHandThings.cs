#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Carries the doors, seals, levers, traps, spawners and other things somebody changed in a dungeon's scene through a build
	/// that makes the scene anew. One is used for one build: <see cref="Collect"/> takes them out of the old scene,
	/// <see cref="Put"/> stands them in the new one in place of those just made, and <see cref="Remember"/> writes down what the
	/// new scene is like, so that the next build can tell what was changed in it.
	/// </summary>
	internal sealed class DungeonHandThings
	{
		private const string ThingsName = "Kept things", RootsName = "Kept roots";
		/// <summary>How far a thing may be made from where it was made before and still be the same one, in the plan's metres.</summary>
		private const float SamePlace = 0.05f;

		/// <summary>A reference from one thing in a scene to another, by where both are in the hierarchy.</summary>
		private struct Link
		{
			public string From, FromPart, Property, To, ToPart;
		}

		private readonly List<DungeonMadeThing> made;
		private readonly List<string> roots;
		private readonly bool known;
		private readonly List<Link> links = new List<Link>();
		private readonly List<string> changed = new List<string>(), gone = new List<string>(), own = new List<string>(), ownRoots = new List<string>();
		/// <summary>Where the builder put those that were changed, and those that were taken out.</summary>
		private readonly Dictionary<string, Vector3> places = new Dictionary<string, Vector3>();
		/// <summary>In the new scene, by the names they have there.</summary>
		private readonly HashSet<string> stands = new HashSet<string>(), standsOwn = new HashSet<string>(), standsRoots = new HashSet<string>();
		private readonly List<DungeonMadeThing> left = new List<DungeonMadeThing>();

		public DungeonHandThings(DungeonHandBook book)
		{
			made = new List<DungeonMadeThing>(book.Things);
			roots = new List<string>(book.Roots);
			known = book.Roots.Count > 0;
		}

		private bool Any => changed.Count + own.Count + ownRoots.Count > 0;

		// ── Out of the old scene ─────────────────────────────────────

		/// <summary>
		/// Finds what was changed in the old scene and moves it into <paramref name="holder"/>. Assets of theirs that lie in the
		/// dungeon's own folder, which is about to be cleared, are moved out of it by <paramref name="save"/>.
		/// </summary>
		/// <param name="seen">The old scene as <see cref="Look"/> saw it.</param>
		/// <returns>Whether anything was moved.</returns>
		public bool Collect(Scene old, List<Seen> seen, Func<Scene> holder, Action<Object[]> save)
		{
			Transform root = Root(old);
			if (!known || root == null)
			{
				return false;
			}
			var prints = new Dictionary<string, string>();
			foreach (Seen one in seen)
			{
				prints[one.Key] = one.Print;
			}
			var there = new Dictionary<string, Transform>();
			foreach ((string key, Transform thing) in Children(root))
			{
				there[key] = thing;
			}
			foreach (DungeonMadeThing thing in made)
			{
				places[thing.Name] = thing.At;
				if (!there.ContainsKey(thing.Name))
				{
					gone.Add(thing.Name);
				}
				else if (thing.Changed || thing.Gone || !prints.TryGetValue(thing.Name, out string print) || print != thing.Print)
				{
					changed.Add(thing.Name);
				}
			}
			foreach (string key in there.Keys)
			{
				if (!places.ContainsKey(key))
				{
					own.Add(key);
				}
			}
			var standing = new Dictionary<string, Transform>();
			foreach ((string key, GameObject one) in Roots(old))
			{
				if (!roots.Contains(key) && one.name != DungeonLand.YoursName)
				{
					ownRoots.Add(key);
					standing.Add(key, one.transform);
				}
			}
			if (!Any)
			{
				return false;
			}
			var moved = new List<Object>();
			foreach (string key in changed)
			{
				LinksOf(there[key], links);
				moved.Add(there[key].gameObject);
			}
			foreach (string key in own)
			{
				LinksOf(there[key], links);
				moved.Add(there[key].gameObject);
			}
			foreach (string key in ownRoots)
			{
				LinksOf(standing[key], links);
				moved.Add(standing[key].gameObject);
			}
			save(moved.ToArray());

			Scene to = holder();
			Transform things = Holder(to, ThingsName), others = Holder(to, RootsName);
			foreach (List<string> keys in new[] { changed, own })
			{
				foreach (string key in keys)
				{
					Move(there[key], things, key);
				}
			}
			foreach (string key in ownRoots)
			{
				Move(standing[key], others, key);
			}
			return true;
		}

		private static Transform Holder(Scene scene, string name)
		{
			var holder = new GameObject(name);
			SceneManager.MoveGameObjectToScene(holder, scene);
			return holder.transform;
		}

		/// <summary>Moves a thing below a holder in another scene, as far from it as it was from what it stood under. The holder's own child bears its key.</summary>
		private static void Move(Transform thing, Transform holder, string key)
		{
			var box = new GameObject(key);
			SceneManager.MoveGameObjectToScene(box, holder.gameObject.scene);
			box.transform.SetParent(holder, false);
			Under(thing, box.transform, holder.gameObject.scene);
		}

		/// <summary>Hangs a thing under another one, or under nothing, with its place, turn and size among its new neighbours as among its old ones.</summary>
		private static void Under(Transform thing, Transform parent, Scene scene)
		{
			Vector3 at = thing.localPosition, scale = thing.localScale;
			Quaternion turn = thing.localRotation;
			if (thing.parent != null)
			{
				thing.SetParent(null, false);
			}
			SceneManager.MoveGameObjectToScene(thing.gameObject, scene);
			if (parent != null)
			{
				thing.SetParent(parent, false);
			}
			thing.localPosition = at;
			thing.localRotation = turn;
			thing.localScale = scale;
		}

		// ── Into the new one ─────────────────────────────────────────

		/// <summary>Stands what was kept in the new scene, in place of the things of the same name made at the same places.</summary>
		/// <param name="holder">The scene they were kept in, open, or null when none was needed.</param>
		public void Put(Transform root, Scene? holder, List<string> notes)
		{
			if (!known || changed.Count + gone.Count + own.Count + ownRoots.Count == 0)
			{
				return;
			}
			Scene scene = root.gameObject.scene;
			var fresh = new Dictionary<string, Transform>();
			foreach ((string key, Transform thing) in Children(root))
			{
				fresh[key] = thing;
			}
			Dictionary<string, Transform> kept = Held(holder, ThingsName), keptRoots = Held(holder, RootsName);
			bool Same(string key) => fresh.TryGetValue(key, out Transform now) && (now.localPosition - places[key]).sqrMagnitude < SamePlace * SamePlace;

			// Whatever points at a thing that makes room has to point at the one that takes its place.
			var replaced = new HashSet<Transform>();
			foreach (string key in changed)
			{
				if (Same(key) && kept.ContainsKey(key))
				{
					replaced.Add(fresh[key]);
				}
			}
			foreach (Transform thing in fresh.Values)
			{
				if (!replaced.Contains(thing))
				{
					LinksOf(thing, links, replaced);
				}
			}

			var placed = new Dictionary<string, Transform>();
			var unfit = new List<string>();
			foreach (string key in changed)
			{
				if (!kept.TryGetValue(key, out Transform thing) || !Same(key))
				{
					unfit.Add(key);
					continue;
				}
				int order = fresh[key].GetSiblingIndex();
				Object.DestroyImmediate(fresh[key].gameObject);
				fresh.Remove(key);
				Under(thing, root, scene);
				thing.SetSiblingIndex(order);
				placed.Add(key, thing);
				stands.Add(key);
			}
			int taken = 0;
			foreach (string key in gone)
			{
				if (Same(key))
				{
					Object.DestroyImmediate(fresh[key].gameObject);
					fresh.Remove(key);
					taken++;
					left.Add(new DungeonMadeThing { Name = key, At = places[key], Gone = true });
				}
			}
			foreach (string key in own)
			{
				if (kept.TryGetValue(key, out Transform thing))
				{
					// The dungeon may have made one of that name in the meantime.
					thing.name = fresh.ContainsKey(key) ? $"{thing.name} (yours)" : thing.name;
					Under(thing, root, scene);
					placed.Add(key, thing);
				}
			}
			foreach (string key in ownRoots)
			{
				if (keptRoots.TryGetValue(key, out Transform thing))
				{
					Under(thing, null, scene);
					placed["/" + key] = thing;
				}
			}
			foreach ((string key, Transform thing) in Children(root))
			{
				if (placed.ContainsValue(thing) && !stands.Contains(key))
				{
					standsOwn.Add(key);
				}
			}

			var lost = new List<string>();
			foreach (Link link in links)
			{
				Transform from = Find(root, placed, link.From);
				if (from == null)
				{
					continue;
				}
				Object to = Part(Find(root, placed, link.To), link.ToPart);
				if (to == null)
				{
					lost.Add($"{link.From} to {link.To}");
				}
				if (Part(from, link.FromPart) is Object part && part != null)
				{
					var serialized = new SerializedObject(part);
					SerializedProperty property = serialized.FindProperty(link.Property);
					if (property != null && property.propertyType == SerializedPropertyType.ObjectReference)
					{
						property.objectReferenceValue = to;
						serialized.ApplyModifiedPropertiesWithoutUndo();
					}
				}
			}

			if (stands.Count + taken > 0)
			{
				string what = stands.Count > 0 ? $"{stands.Count} as you changed {(stands.Count == 1 ? "it" : "them")} ({Some(changed, stands)})" : null;
				string out_ = taken > 0 ? $"{taken} that you took out left out again" : null;
				notes.Add($"Kept of the dungeon's doors, traps, spawners and other things: {(what != null && out_ != null ? $"{what}, {out_}" : what ?? out_)}.");
			}
			if (own.Count + ownRoots.Count > 0)
			{
				notes.Add($"Kept: {own.Count + ownRoots.Count} object(s) you added to the dungeon's scene.");
			}
			if (unfit.Count > 0)
			{
				notes.Add($"Not kept, because the dungeon no longer has one there: {DungeonHandBook.Some(unfit)}, which you had changed.");
			}
			if (lost.Count > 0)
			{
				notes.Add($"What these pointed at is no longer there: {DungeonHandBook.Some(lost)}.");
			}
		}

		private static string Some(List<string> of, HashSet<string> which) => DungeonHandBook.Some(of.FindAll(which.Contains));

		private static Dictionary<string, Transform> Held(Scene? holder, string name)
		{
			var held = new Dictionary<string, Transform>();
			if (holder.HasValue)
			{
				foreach (GameObject root in holder.Value.GetRootGameObjects())
				{
					if (root.name == name)
					{
						foreach (Transform box in root.transform)
						{
							if (box.childCount > 0)
							{
								held[box.name] = box.GetChild(0);
							}
						}
					}
				}
			}
			return held;
		}

		/// <summary>Notes which of the new scene's roots are somebody's: called when everything that is made stands in it.</summary>
		public void Know(Scene scene)
		{
			var mine = new HashSet<string>(ownRoots);
			foreach ((string key, GameObject root) in Roots(scene))
			{
				if (mine.Contains(key))
				{
					standsRoots.Add(key);
				}
			}
		}

		// ── What the new scene is like ───────────────────────────────

		/// <summary>Writes into a design's book what its saved scene is like. The book then tells what somebody changes in it from now on.</summary>
		public void Remember(DungeonHandBook book, string scenePath)
		{
			var names = new List<string>();
			List<Seen> seen = Look(scenePath, names);
			book.Things.Clear();
			foreach (Seen one in seen)
			{
				if (!standsOwn.Contains(one.Key))
				{
					bool mine = stands.Contains(one.Key);
					book.Things.Add(new DungeonMadeThing { Name = one.Key, At = mine ? places[one.Key] : one.At, Print = one.Print, Changed = mine });
				}
			}
			book.Things.AddRange(left);
			book.Roots = names.FindAll(name => !standsRoots.Contains(name));
			book.SceneFile = FileMark(scenePath);
		}

		/// <summary>A number for a scene file's contents.</summary>
		public static string FileMark(string path)
		{
			if (!File.Exists(path))
			{
				return string.Empty;
			}
			using (var hash = System.Security.Cryptography.MD5.Create())
			using (FileStream file = File.OpenRead(path))
			{
				return BitConverter.ToString(hash.ComputeHash(file)).Replace("-", string.Empty);
			}
		}

		/// <summary>One thing under a dungeon as its scene was saved.</summary>
		public struct Seen
		{
			public string Key, Print;
			public Vector3 At;
		}

		/// <summary>
		/// What stands under the dungeon in a saved scene. It is always read the same way, from the file, so that only what
		/// somebody saved makes a difference and not what a component does to itself while its scene is open.
		/// </summary>
		public static List<Seen> Look(string scenePath, List<string> rootNames = null)
		{
			var seen = new List<Seen>();
			Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
			try
			{
				Transform root = Root(scene);
				if (root != null)
				{
					foreach ((string key, Transform thing) in Children(root))
					{
						seen.Add(new Seen { Key = key, At = thing.localPosition, Print = Print(thing) });
					}
				}
				if (rootNames != null)
				{
					foreach ((string key, GameObject _) in Roots(scene))
					{
						rootNames.Add(key);
					}
				}
			}
			finally
			{
				EditorSceneManager.ClosePreviewScene(scene);
			}
			return seen;
		}

		/// <summary>A short text that is another one once anything a person can set on a thing, or on what is under it, is set differently.</summary>
		internal static string Print(Transform thing)
		{
			var text = new StringBuilder();
			Write(thing, text);
			return Hash128.Compute(text.ToString()).ToString();

			void Write(Transform at, StringBuilder to)
			{
				if (Unsaved(at.gameObject))
				{
					return;
				}
				to.Append(at.name).Append('|').Append(at.gameObject.activeSelf).Append('|').Append(at.gameObject.layer).Append('|').Append(at.tag).Append('|');
				Vector(at.localPosition, to);
				Vector(at.localEulerAngles, to);
				Vector(at.localScale, to);
				foreach (Component part in at.GetComponents<Component>())
				{
					if (part == null)
					{
						to.Append("missing;");
						continue;
					}
					if (part is Transform || !Set(part.GetType()))
					{
						continue;
					}
					to.Append(part.GetType().Name).Append('{');
					Values(part, thing.gameObject.scene, to);
					to.Append('}');
				}
				foreach (Transform child in at)
				{
					Write(child, to);
				}
				to.Append('/');
			}
		}

		/// <summary>Whether a component is one people set up. Those of other packages may number themselves whenever a scene is saved.</summary>
		private static bool Set(Type type)
		{
			string from = type.Assembly.GetName().Name;
			return from.StartsWith("FishMMO", StringComparison.Ordinal) || from.StartsWith("Unity", StringComparison.Ordinal) || from.StartsWith("Assembly-CSharp", StringComparison.Ordinal);
		}

		private static void Vector(Vector3 value, StringBuilder to)
		{
			Number(value.x, to);
			Number(value.y, to);
			Number(value.z, to);
		}

		private static void Number(double value, StringBuilder to)
		{
			// No difference between 0 and -0.
			to.Append((Math.Round(value, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture)).Append(',');
		}

		private static void Values(Component part, Scene scene, StringBuilder to)
		{
			var serialized = new SerializedObject(part);
			SerializedProperty property = serialized.GetIterator();
			bool into = true;
			while (property.NextVisible(into))
			{
				into = property.propertyType == SerializedPropertyType.Generic || property.propertyType == SerializedPropertyType.ManagedReference;
				if (into || property.propertyPath == "m_Script")
				{
					continue;
				}
				to.Append(property.propertyPath).Append('=');
				switch (property.propertyType)
				{
					case SerializedPropertyType.Float:
						Number(property.doubleValue, to);
						break;
					case SerializedPropertyType.String:
						to.Append(property.stringValue);
						break;
					case SerializedPropertyType.ObjectReference:
						Object value = property.objectReferenceValue;
						to.Append(value == null ? "none" : ObjectOf(value) is GameObject held && held.scene == scene ? $"{PathOf(held.transform)}:{value.GetType().Name}" : Asset(value));
						break;
					case SerializedPropertyType.Boolean:
						to.Append(property.boolValue);
						break;
					case SerializedPropertyType.Integer:
					case SerializedPropertyType.Enum:
					case SerializedPropertyType.LayerMask:
					case SerializedPropertyType.ArraySize:
					case SerializedPropertyType.Character:
						to.Append(property.longValue);
						break;
					case SerializedPropertyType.Vector2:
						Vector(property.vector2Value, to);
						break;
					case SerializedPropertyType.Vector3:
						Vector(property.vector3Value, to);
						break;
					case SerializedPropertyType.Quaternion:
						Vector(property.quaternionValue.eulerAngles, to);
						break;
					case SerializedPropertyType.Bounds:
						Vector(property.boundsValue.center, to);
						Vector(property.boundsValue.size, to);
						break;
					case SerializedPropertyType.Color:
						Color colour = property.colorValue;
						Vector(new Vector3(colour.r, colour.g, colour.b), to);
						Number(colour.a, to);
						break;
					default:
						to.Append(property.contentHash);
						break;
				}
				to.Append(';');
			}
		}

		private static string Asset(Object asset) =>
			AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long file) ? $"{guid}:{file}" : asset.name;

		// ── Finding things by name ───────────────────────────────────

		private static bool Unsaved(GameObject thing) => (thing.hideFlags & HideFlags.DontSaveInEditor) != 0;

		private static Transform Root(Scene scene)
		{
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name == DungeonAssembler.RootName && root.GetComponent<DungeonBuilding>() != null)
				{
					return root.transform;
				}
			}
			return null;
		}

		/// <summary>What stands right under a dungeon, but for its pieces and unseen walls: each by its name, a second one of a name as "name#2".</summary>
		private static IEnumerable<(string key, Transform thing)> Children(Transform root)
		{
			var counts = new Dictionary<string, int>();
			foreach (Transform child in root)
			{
				if (!Unsaved(child.gameObject) && child.name != DungeonBuilding.HandName && child.name != DungeonAssembler.EdgesName)
				{
					yield return (Key(child.name, counts), child);
				}
			}
		}

		private static List<(string key, GameObject root)> Roots(Scene scene)
		{
			var counts = new Dictionary<string, int>();
			var roots = new List<(string, GameObject)>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (!Unsaved(root))
				{
					roots.Add((Key(root.name, counts), root));
				}
			}
			return roots;
		}

		private static string Key(string name, Dictionary<string, int> counts)
		{
			counts.TryGetValue(name, out int count);
			counts[name] = ++count;
			return count == 1 ? name : $"{name}#{count}";
		}

		private static string KeyOf(Transform thing)
		{
			int number = 1;
			Transform parent = thing.parent;
			if (parent != null)
			{
				for (int i = 0; i < parent.childCount && parent.GetChild(i) != thing; i++)
				{
					number += parent.GetChild(i).name == thing.name && !Unsaved(parent.GetChild(i).gameObject) ? 1 : 0;
				}
			}
			else
			{
				foreach (GameObject root in thing.gameObject.scene.GetRootGameObjects())
				{
					if (root == thing.gameObject)
					{
						break;
					}
					number += root.name == thing.name && !Unsaved(root) ? 1 : 0;
				}
			}
			return number == 1 ? thing.name : $"{thing.name}#{number}";
		}

		/// <summary>Where a thing is, from its scene's root down, one name a line: names have slashes in them.</summary>
		private static string PathOf(Transform thing)
		{
			string path = KeyOf(thing);
			for (Transform up = thing.parent; up != null; up = up.parent)
			{
				path = $"{KeyOf(up)}\n{path}";
			}
			return path;
		}

		private static Transform Find(Transform root, Dictionary<string, Transform> placed, string path)
		{
			string[] names = path.Split('\n');
			int next = 1;
			Transform at;
			if (names[0] == DungeonAssembler.RootName)
			{
				at = root;
				if (names.Length > 1 && placed.TryGetValue(names[1], out Transform thing))
				{
					at = thing;
					next = 2;
				}
			}
			else if (!placed.TryGetValue("/" + names[0], out at))
			{
				foreach ((string key, GameObject one) in Roots(root.gameObject.scene))
				{
					at = key == names[0] ? one.transform : at;
				}
			}
			for (; at != null && next < names.Length; next++)
			{
				Transform under = null;
				foreach (Transform child in at)
				{
					if (names[next].StartsWith(child.name, StringComparison.Ordinal) && KeyOf(child) == names[next])
					{
						under = child;
						break;
					}
				}
				at = under;
			}
			return at;
		}

		// ── What points at what ──────────────────────────────────────

		private static GameObject ObjectOf(Object value) => value is GameObject thing ? thing : value is Component part ? part.gameObject : null;

		/// <summary>Which part of a thing: itself, or its component of a type, counted.</summary>
		private static string PartOf(Object value)
		{
			if (!(value is Component part))
			{
				return string.Empty;
			}
			return $"{part.GetType().FullName}:{Array.IndexOf(part.GetComponents(part.GetType()), part)}";
		}

		private static Object Part(Transform thing, string part)
		{
			if (thing == null || part.Length == 0)
			{
				return thing != null ? thing.gameObject : null;
			}
			int colon = part.LastIndexOf(':');
			int number = int.Parse(part.Substring(colon + 1), CultureInfo.InvariantCulture);
			foreach (Component one in thing.GetComponents<Component>())
			{
				if (one != null && one.GetType().FullName == part.Substring(0, colon) && number-- == 0)
				{
					return one;
				}
			}
			return null;
		}

		/// <summary>Adds what a thing points at outside itself; with <paramref name="only"/>, just what is one of those or under one.</summary>
		private static void LinksOf(Transform thing, List<Link> links, HashSet<Transform> only = null)
		{
			foreach (Component part in thing.GetComponentsInChildren<Component>(true))
			{
				if (part == null || part is Transform)
				{
					continue;
				}
				SerializedProperty property = new SerializedObject(part).GetIterator();
				while (property.Next(true))
				{
					if (property.propertyType != SerializedPropertyType.ObjectReference || property.propertyPath == "m_GameObject")
					{
						continue;
					}
					GameObject to = ObjectOf(property.objectReferenceValue);
					if (to == null || to.scene != thing.gameObject.scene || to.transform.IsChildOf(thing) || only != null && !Below(to.transform, only))
					{
						continue;
					}
					links.Add(new Link { From = PathOf(part.transform), FromPart = PartOf(part), Property = property.propertyPath, To = PathOf(to.transform), ToPart = PartOf(property.objectReferenceValue) });
				}
			}
		}

		private static bool Below(Transform thing, HashSet<Transform> these)
		{
			for (; thing != null; thing = thing.parent)
			{
				if (these.Contains(thing))
				{
					return true;
				}
			}
			return false;
		}
	}
}
#endif
