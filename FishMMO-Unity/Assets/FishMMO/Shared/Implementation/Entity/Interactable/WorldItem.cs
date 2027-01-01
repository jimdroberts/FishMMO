using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.Serialization;
using FishMMO.Shared.Weather;

namespace FishMMO.Shared
{
	/// <summary>
	/// Represents an item that exists in the world and can be interacted with or picked up by players.
	/// </summary>
	public class WorldItem : Interactable, IWorldItem
	{
		[SerializeField, TemplateReference(typeof(BaseItemTemplate))]
		private int templateID;

		private BaseItemTemplate cachedTemplate;
		public BaseItemTemplate Template
		{
			get
			{
				if (cachedTemplate == null && templateID != 0)
				{
					cachedTemplate = BaseItemTemplate.Get<BaseItemTemplate>(templateID);
				}
				return cachedTemplate;
			}
			set
			{
				cachedTemplate = value;
				templateID = value != null ? value.ID : 0;
				OnTemplateChanged();
				WriteChangedPayload();
			}
		}

		[SerializeField, FormerlySerializedAs("Amount")]
		private uint amount;

		/// <summary>The stack size the pickup grants. Set on the server; a spawned item's change reaches its observers.</summary>
		public uint Amount
		{
			get => amount;
			set
			{
				amount = value;
				WriteChangedPayload();
			}
		}

		[SerializeField, FormerlySerializedAs("Seed")]
		private int seed;

		/// <summary>
		/// The attribute-generation seed the granted <see cref="Item"/> is built from.
		/// </summary>
		/// <remarks>
		/// Rolled by <see cref="ItemSpawnableSettings"/> at spawn so this drop has an identity of
		/// its own. Without one, pickup built the item through the template-only constructor, whose
		/// seed derives from a database id that is still zero — so every generated ground drop of a
		/// template rolled IDENTICAL attributes from RNG(0), and rolled a DIFFERENT set after a
		/// relog once a real row id existed to derive from. Zero means "no seed was rolled" and
		/// pickup keeps the old derive-from-id behavior.
		/// </remarks>
		public int Seed
		{
			get => seed;
			set
			{
				seed = value;
				WriteChangedPayload();
			}
		}

		/// <summary>
		/// Achievement template ID to increment when a player picks up this world item.
		/// </summary>
		[TemplateReference("AchievementTemplate")]
		public int AchievementTemplateID;

		/// <summary>Server: whether this life is counted against the process's transient cap (<see cref="ServerObjectCaps"/>).</summary>
		private FishMMO.Core.CapMembership transientCap;

		/// <inheritdoc />
		uint IWorldItem.Amount { get => Amount; set => Amount = value; }

		/// <inheritdoc />
		int IWorldItem.Seed { get => Seed; set => Seed = value; }

		/// <inheritdoc />
		int IWorldItem.AchievementTemplateID => AchievementTemplateID;

		public override string Title => Template != null ? Template.Name : "";

		// This handles the visual swap when a template is injected
		private void OnTemplateChanged()
		{
#if !UNITY_SERVER
			if (cachedTemplate == null) return;

			MeshFilter mf = GetComponentInChildren<MeshFilter>();
			if (mf != null && cachedTemplate.Mesh != null)
			{
				mf.sharedMesh = cachedTemplate.Mesh;
			}
			// Add logic here for Materials or Icons if needed
#endif
		}

		/// <summary>
		/// Server start: a drop no spawner owns counts against the process's transient cap, as loot the cap may despawn
		/// (oldest first) to make room for newer objects.
		/// </summary>
		/// <remarks>
		/// After the base start, which registers the scene object ID. A spawner's item is not counted (its slots bound
		/// it), nor one placed in a scene (counted at bake); see <see cref="ServerObjectCaps.IsTransient"/>.
		/// </remarks>
		public override void OnStartServer()
		{
			base.OnStartServer();

			ServerObjectCaps.TransientStarted(this, evictable: true, ref transientCap);
		}

		/// <summary>A drop lies where it fell for a while and is taken: it carries its own snow, not the ground's.</summary>
		public override void OnStartClient()
		{
			base.OnStartClient();
			CarriedSnow.Begin(transform);
		}

		/// <summary>
		/// Server stop: picked up, evicted, its scene unloaded or the server stopping, the drop stops counting here.
		/// </summary>
		public override void OnStopServer()
		{
			ServerObjectCaps.TransientStopped(this, ref transientCap);

			base.OnStopServer();
		}

		/// <summary>
		/// Writes the scene object ID, then the template, stack size and generation seed.
		/// </summary>
		/// <remarks>
		/// <see cref="Interactable.WritePayload"/> is what sends the scene object ID, and this
		/// override used to skip it. The consequence was total: a client's copy of a world item
		/// kept ID 0 and was never entered into <see cref="SceneObject.Objects"/>, so the interact
		/// key sent <c>InteractableID = 0</c> — an ID the server never issues, because scene object
		/// IDs count down from zero and are always negative. Every ground drop in the game was
		/// therefore impossible to pick up, and the refusal path is silent, so it looked like a
		/// dead keypress rather than a bug.
		/// </remarks>
		public override void WritePayload()
		{
			base.WritePayload();

			InteractableComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			// The template ID so clients know which data to look up; the seed so an observer's copy names the same eventual item.
			component.TemplateID.Value = templateID != 0 ? templateID : -1;
			component.Amount.Value = amount;
			component.Seed.Value = seed;
		}

		/// <inheritdoc />
		public override void ReadPayload()
		{
			base.ReadPayload();

			InteractableComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			int readTemplateId = component.TemplateID.Value;
			amount = component.Amount.Value;
			seed = component.Seed.Value;

			// Use your existing Cache system to find the ScriptableObject by ID
			if (readTemplateId != -1)
			{
				Template = BaseItemTemplate.Get<BaseItemTemplate>(readTemplateId);
			}
		}

		/// <summary>
		/// Server: a template, stack or seed set on a spawned item is written at once, so its observers see it. Before the
		/// spawn (a spawner's opening values) the server start's <see cref="WritePayload"/> writes them.
		/// </summary>
		private void WriteChangedPayload()
		{
			if (IsServerStarted)
			{
				WritePayload();
			}
		}

		/// <summary>
		/// Clears the rolled stack and seed when this instance returns to the pool.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Per-life state. A pooled world item that is not reset comes back out of the pool still
		/// carrying the amount and seed its previous life was spawned with, and
		/// <see cref="ItemSpawnableSettings"/> only overwrites them when the object is respawned
		/// through a spawner — an item dropped by script would keep the old number, and a stale
		/// seed would silently hand a new drop the previous drop's attribute roll.
		/// </para>
		/// <para>
		/// The template is deliberately left alone: <c>templateID</c> is a serialized field a
		/// designer may have authored on the prefab, and zeroing it here would strip that on the
		/// first despawn. Amount is the half that is always injected at spawn.
		/// </para>
		/// </remarks>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			amount = 0;
			seed = 0;
		}
	}
}