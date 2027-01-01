using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The dye on one drawn piece of equipment (<see cref="ItemDye"/>): copies of the piece's materials with the dye set, put
	/// on its renderer in place of its own. The copies belong to this one renderer and go with it.
	/// </summary>
	/// <remarks>
	/// Copies and not a property block: a block takes the renderer out of the SRP batcher, which batches by shader and does
	/// not mind another material. A copy has its original's keywords, so it draws with a variant the build already holds.
	/// </remarks>
	[DisallowMultipleComponent]
	public sealed class DyedGear : MonoBehaviour
	{
		private static readonly int DyeId = Shader.PropertyToID("_FishDye");

		/// <summary>The piece's own materials, and the dyed copy of each (null where the shader takes no dye).</summary>
		private Material[] own;
		private Material[] dyed;

		/// <summary>
		/// Shows <paramref name="renderer"/> in <paramref name="dye"/>, or in its own colours for <see cref="ItemDye.None"/>.
		/// Call it again after its materials are replaced, or for another dye.
		/// </summary>
		public static void Show(Renderer renderer, int dye)
		{
			if (renderer == null)
			{
				return;
			}
			bool isDyed = ItemDye.TryGetColor(dye, out Color32 color);
			if (!renderer.TryGetComponent(out DyedGear gear))
			{
				if (!isDyed)
				{
					return;
				}
				gear = renderer.gameObject.AddComponent<DyedGear>();
			}
			gear.Apply(renderer, isDyed, color);
		}

		private void Apply(Renderer renderer, bool isDyed, Color color)
		{
			Material[] now = renderer.sharedMaterials;
			if (isDyed && Wears(now))
			{
				// Another dye on the same piece.
				foreach (Material copy in dyed)
				{
					if (copy != null)
					{
						copy.SetColor(DyeId, color);
					}
				}
				return;
			}
			for (int i = 0; i < now.Length; i++)
			{
				now[i] = Own(now[i]);
			}
			Material[] worn = now;
			Material[] before = dyed;
			own = dyed = null;
			if (isDyed)
			{
				own = now;
				dyed = new Material[now.Length];
				worn = (Material[])now.Clone();
				for (int i = 0; i < now.Length; i++)
				{
					if (now[i] == null || !now[i].HasProperty(DyeId))
					{
						continue;
					}
					dyed[i] = new Material(now[i]) { name = now[i].name + " (Dyed)", hideFlags = HideFlags.DontSave };
					dyed[i].SetColor(DyeId, color);
					worn[i] = dyed[i];
				}
			}
			renderer.sharedMaterials = worn;
			Discard(before);
		}

		/// <summary>Whether every material on the renderer is the one this put there.</summary>
		private bool Wears(Material[] now)
		{
			if (dyed == null || now.Length != dyed.Length)
			{
				return false;
			}
			for (int i = 0; i < now.Length; i++)
			{
				if (now[i] != (dyed[i] != null ? dyed[i] : own[i]))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>The piece's own material behind one of this renderer's copies; any other material is its own.</summary>
		private Material Own(Material material)
		{
			for (int i = 0; material != null && dyed != null && i < dyed.Length; i++)
			{
				if (dyed[i] == material)
				{
					return own[i];
				}
			}
			return material;
		}

		private static void Discard(Material[] copies)
		{
			if (copies == null)
			{
				return;
			}
			foreach (Material copy in copies)
			{
				if (copy == null)
				{
					continue;
				}
				if (Application.isPlaying)
				{
					Destroy(copy);
				}
				else
				{
					DestroyImmediate(copy);
				}
			}
		}

		private void OnDestroy()
		{
			Discard(dyed);
			own = dyed = null;
		}
	}
}
