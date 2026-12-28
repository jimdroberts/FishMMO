using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Modular
{
	/// <summary>
	/// A set of prefabs that buildings of one kind are put together from: any number of prefabs in every numbered slot, and
	/// the materials its surfaces wear. A building stores the slot and the variant of each of its pieces, never a mesh, so
	/// every building of a kit costs the download only its list.
	/// </summary>
	/// <remarks>
	/// A kit for another climate names a <see cref="Base"/> and changes what differs: other materials over the same meshes,
	/// and prefabs of its own in the slots it fills. A slot it leaves empty is the base's.
	/// </remarks>
	public abstract class ModularKit : ScriptableObject
	{
		[Tooltip("The kit this one starts from: slots left empty here are taken from it, and its surfaces are worn where this one names none.")]
		public ModularKit Base;

		/// <summary>One more than the highest slot number.</summary>
		public abstract int SlotCount { get; }

		/// <summary>How many prefabs this kit itself has in a slot, its base left out.</summary>
		protected abstract int OwnVariants(int slot);

		/// <summary>A prefab of this kit itself, or null.</summary>
		protected abstract GameObject OwnPrefab(int slot, int variant);

		/// <summary>The number of the surface a material of this kit itself paints, or -1.</summary>
		protected abstract int OwnSurface(Material material);

		/// <summary>The material this kit itself lays on a surface, or null.</summary>
		protected abstract Material OwnMaterial(int surface);

		/// <summary>A slot's name, for people.</summary>
		public virtual string SlotName(int slot) => slot.ToString();

		/// <summary>Whether a slot's pieces stay objects of their own (a door that swings) and are not joined with the rest.</summary>
		public virtual bool IsLoose(int slot) => false;

		/// <summary>The kit that fills a slot: this one or the nearest base with a prefab in it; null when none has.</summary>
		public ModularKit Owner(int slot)
		{
			int left = 8;
			for (ModularKit kit = this; kit != null && left-- > 0; kit = kit.Base)
			{
				if (kit.OwnVariants(slot) > 0)
				{
					return kit;
				}
			}
			return null;
		}

		/// <summary>How many variants a slot has to pick from.</summary>
		public int Variants(int slot)
		{
			ModularKit owner = Owner(slot);
			return owner != null ? owner.OwnVariants(slot) : 0;
		}

		/// <summary>The prefab of a slot's variant, or null.</summary>
		public GameObject Prefab(int slot, int variant)
		{
			ModularKit owner = Owner(slot);
			return owner != null && variant >= 0 && variant < owner.OwnVariants(slot) ? owner.OwnPrefab(slot, variant) : null;
		}

		/// <summary>What this kit draws in place of a prefab's material: its own for the same surface, or the material itself.</summary>
		public Material Wear(Material material)
		{
			int surface = SurfaceOf(material);
			return surface >= 0 ? MaterialOf(surface) ?? material : material;
		}

		/// <summary>The surface a material of this kit or of a base paints, or -1.</summary>
		public int SurfaceOf(Material material)
		{
			int left = 8;
			for (ModularKit kit = this; kit != null && material != null && left-- > 0; kit = kit.Base)
			{
				int surface = kit.OwnSurface(material);
				if (surface >= 0)
				{
					return surface;
				}
			}
			return -1;
		}

		/// <summary>The material a surface wears in this kit, or null.</summary>
		public Material MaterialOf(int surface)
		{
			int left = 8;
			for (ModularKit kit = this; kit != null && left-- > 0; kit = kit.Base)
			{
				Material material = kit.OwnMaterial(surface);
				if (material != null)
				{
					return material;
				}
			}
			return null;
		}

		/// <summary>Every prefab a building of this kit can hold.</summary>
		public IEnumerable<(int Slot, int Variant, GameObject Prefab)> Pieces()
		{
			for (int slot = 0; slot < SlotCount; slot++)
			{
				for (int variant = 0, count = Variants(slot); variant < count; variant++)
				{
					yield return (slot, variant, Prefab(slot, variant));
				}
			}
		}
	}
}
