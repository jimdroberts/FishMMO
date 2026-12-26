using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Extension methods for Unity Transforms, including bone hierarchy and child GameObject search utilities.
	/// </summary>
	public static class TransformExtensions
	{
		/// <summary>
		/// Every Transform under a figure, by name. The bones may stand anywhere in it: a model's meshes come before its
		/// skeleton as often as after, and the skeleton may hang under an object of its own.
		/// </summary>
		/// <param name="transform">The figure to search.</param>
		/// <returns>Dictionary mapping bone names to their Transform objects.</returns>
		public static Dictionary<string, Transform> GetBones(this Transform transform)
		{
			Stack<Transform> stack = new Stack<Transform>();
			Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
			stack.Push(transform);
			while (stack.Count > 0)
			{
				foreach (Transform child in stack.Pop())
				{
					// The first of a name is kept: what hangs on the bones may repeat one, as the same weapon in both hands does.
					bones.TryAdd(child.name, child);
					stack.Push(child);
				}
			}
			return bones;
		}

		/// <summary>
		/// Finds all child GameObjects in the hierarchy, optionally filtering by name prefix.
		/// </summary>
		/// <param name="root">The root transform to start searching from.</param>
		/// <param name="prefix">Optional name prefix to filter child GameObjects.</param>
		/// <returns>List of found child GameObjects.</returns>
		public static List<GameObject> FindAllChildGameObjects(this Transform root, string prefix = null)
		{
			List<GameObject> foundObjects = new List<GameObject>();
			Stack<Transform> stack = new Stack<Transform>();
			stack.Push(root);

			while (stack.Count > 0)
			{
				Transform current = stack.Pop();

				// Check if the current object's name matches the prefix
				if (string.IsNullOrWhiteSpace(prefix) ||
					current.gameObject.name.StartsWith(prefix))
				{
					foundObjects.Add(current.gameObject);
				}

				// Push all children to the stack for traversal
				foreach (Transform child in current)
				{
					stack.Push(child);
				}
			}

			return foundObjects;
		}
	}
}