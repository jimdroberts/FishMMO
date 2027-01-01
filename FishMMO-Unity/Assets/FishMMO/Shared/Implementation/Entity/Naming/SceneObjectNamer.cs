using UnityEngine;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Gives a scene object a generated name — a character, city, dungeon, point of interest or
	/// legendary item name — from the name generator, using the object's race and the settings
	/// authored on the prefab.
	///
	/// <para>The server rolls a seed and a gender and ships those (<see cref="SceneObjectNamerComponent"/>); every peer then
	/// regenerates the same name from the same templates, so the name itself never crosses the wire.
	/// The race comes from the object's <see cref="IFactionController"/> unless the settings override
	/// it, which is how one prefab names itself correctly at any spawner.</para>
	///
	/// <para>On an object placed in a world scene it lets the object park while no player is near
	/// (<see cref="IParkableSceneBehaviour"/>): the seed is derived from the authored name, so the name a
	/// woken object builds again is the one it had, and nothing here runs while it is away.</para>
	/// </summary>
	public class SceneObjectNamer : NucleusBehaviour<SceneObjectNamerComponent>, IParkableSceneBehaviour
	{
		[SerializeField]
		private SceneObjectNamingSettings settings = new SceneObjectNamingSettings();

		/// <summary>
		/// The seed the name is generated from. Zero means no name was generated and the authored
		/// name stands.
		/// </summary>
		private int nameSeed;

		/// <summary>
		/// The gender behind a character name; also what <see cref="NPC"/> picks its model set with.
		/// </summary>
		private CharacterGender selectedGender = CharacterGender.Unspecified;

		/// <summary>
		/// The biome the name was read from, by cached-object ID; 0 when the mode uses none.
		/// </summary>
		private int biomeID;

		/// <summary>
		/// The climate variant the biome was read under, as an index into
		/// the Naming module's variant list (SceneObjectNameResolver.VariantsFor) plus one; 0 for none.
		/// </summary>
		private byte variantIndex;

		/// <summary>
		/// True once the seed and gender have been rolled (server) or received (client).
		/// </summary>
		private bool nameGenerated;

		/// <summary>
		/// The GameObject's authored name, captured before any generated name replaces it.
		/// </summary>
		private string authoredName;

		/// <summary>
		/// The name the generator produced, or null while the authored name stands.
		/// </summary>
		private string generatedName;

		/// <summary>
		/// The authored naming settings.
		/// </summary>
		public SceneObjectNamingSettings Settings => settings;

		/// <summary>
		/// The gender behind this object's generated name.
		/// </summary>
		public CharacterGender SelectedGender => selectedGender;

		/// <summary>
		/// The seed the name was generated from, or zero when none was.
		/// </summary>
		public int NameSeed => nameSeed;

		/// <summary>
		/// The generated name, or null while the authored name stands.
		/// </summary>
		public string GeneratedName => generatedName;

		/// <summary>
		/// The name this object currently shows: the generated one when there is one, else the authored one.
		/// </summary>
		public string DisplayName => string.IsNullOrEmpty(generatedName) ? authoredName : generatedName;

		/// <summary>What a generated name is drawn from: the seed, gender, biome and climate variant.</summary>
		public struct NameState
		{
			/// <summary>The seed; 0 means no generated name (the authored one stands).</summary>
			public int Seed;
			/// <summary>The gender behind the name and the model set.</summary>
			public CharacterGender Gender;
			/// <summary>The biome the name was read from, or 0.</summary>
			public int BiomeID;
			/// <summary>The climate variant (index plus one), or 0.</summary>
			public byte Variant;
		}

		/// <summary>The state this object's name was drawn from, so another object can wear the same name.</summary>
		public NameState CaptureName()
		{
			GenerateNameIfNeeded();
			return new NameState() { Seed = nameSeed, Gender = selectedGender, BiomeID = biomeID, Variant = variantIndex };
		}

		/// <summary>
		/// Server: wears a name drawn elsewhere instead of drawing one (a hired mercenary keeps the name it was hired
		/// under). Call after taking the object from the pool; a zero seed does nothing. Called after the object started on
		/// the server, it writes the name's state and applies the name again.
		/// </summary>
		public void AdoptName(NameState state)
		{
			if (state.Seed == 0)
			{
				return;
			}
			nameSeed = state.Seed;
			selectedGender = state.Gender;
			biomeID = settings.UsesBiome ? state.BiomeID : 0;
			variantIndex = settings.UsesBiome ? state.Variant : (byte)0;
			nameGenerated = true;
			if (serverStartRun)
			{
				WritePayload();
				ApplyGeneratedName();
			}
		}

		/// <summary>True from the server start until the unlink: the name's state is written to the component meanwhile.</summary>
		private bool serverStartRun;

		/// <summary>
		/// Captures the authored name so a pooled reuse has something to fall back to.
		/// </summary>
		protected override void Awake()
		{
			authoredName = gameObject.name;
			base.Awake();
		}

		/// <summary>
		/// A receiving client takes the seed and gender the server wrote. An object placed in the scene links before they
		/// reach the client, and takes them when they arrive (<see cref="OnComponentMembersChanged"/>).
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadPayload();
			}
		}

		/// <summary>A client takes the seed and gender that arrived, and the name they make.</summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			ReadPayload();
			ApplyGeneratedName();
		}

		/// <summary>
		/// Rolls the seed and gender, then applies the name. Runs on every spawn including pool reuse.
		/// </summary>
		protected override void OnServerStarted()
		{
			serverStartRun = true;
			GenerateNameIfNeeded();
			ApplyGeneratedName();
			WritePayload();
		}

		/// <summary>
		/// Applies the name received in the spawn state.
		/// </summary>
		/// <remarks>
		/// The race a spawner may have overridden is the NPC's, which it reads as it links; when this behaviour starts first,
		/// <see cref="NPC"/> applies the name again once it has (<see cref="ApplyGeneratedName"/>).
		/// </remarks>
		protected override void OnClientStarted()
		{
			if (!base.IsStarted(NetworkRole.Server))
			{
				ApplyGeneratedName();
			}
		}

		/// <summary>The pool's reset: Nucleus unlinks the system as the object despawns.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
			bool asServer = serverStartRun;
			serverStartRun = false;
			ResetState(asServer);
		}

		/// <summary>
		/// Forgets the generated name so the next occupant of this pool slot draws its own.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <see cref="nameGenerated"/> is a once-only latch and <see cref="GenerateNameIfNeeded"/>
		/// returns early on it, so without this every NPC that ever came out of a given pool slot
		/// would wear the name the first occupant drew — on the server, in the spawn payload, and
		/// therefore on every client's name label too.
		/// </para>
		/// <para>
		/// The GameObject name is put back rather than left alone: a prefab whose settings cannot
		/// produce a name makes <see cref="ApplyGeneratedName"/> keep the current name, and the
		/// previous occupant's name would then survive as this object's identity.
		/// </para>
		/// </remarks>
		/// <param name="asServer">True if called on the server.</param>
		public void ResetState(bool asServer)
		{
			nameGenerated = false;
			nameSeed = 0;
			selectedGender = CharacterGender.Unspecified;
			biomeID = 0;
			variantIndex = 0;
			generatedName = null;

			if (!string.IsNullOrEmpty(authoredName))
			{
				gameObject.name = authoredName;
			}
		}

		/// <inheritdoc />
		bool IParkableSceneBehaviour.CanPark => true;

		/// <inheritdoc />
		/// <remarks>None: the generated name is kept in these fields while parked and is a function of the authored name.</remarks>
		bool IParkableSceneBehaviour.TryCaptureParkedState(out ParkedSceneState state)
		{
			state = default;
			return false;
		}

		/// <inheritdoc />
		bool IParkableSceneBehaviour.RestoreParkedState(in ParkedSceneState state) => false;

		/// <summary>
		/// Ensures the seed and gender have been rolled and returns the gender. Server only; on a
		/// client the gender arrives in the spawn state (<see cref="SceneObjectNamerComponent.Gender"/>).
		/// </summary>
		/// <returns>The selected generated name gender.</returns>
		public CharacterGender EnsureGeneratedGender()
		{
			GenerateNameIfNeeded();
			return selectedGender;
		}

		/// <summary>
		/// Reads the seed and gender, and for a biome-driven mode the biome and climate variant, from the spawn state
		/// (<see cref="SceneObjectNamerComponent"/>).
		/// </summary>
		private void ReadPayload()
		{
			SceneObjectNamerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			nameSeed = component.Seed.Value;
			selectedGender = (CharacterGender)component.Gender.Value;
			if (settings.UsesBiome)
			{
				biomeID = component.BiomeID.Value;
				variantIndex = component.Variant.Value;
			}
			nameGenerated = true;
		}

		/// <summary>
		/// Writes the seed and gender, plus the biome ID and variant when the
		/// mode names from a biome — so a client never has to agree with the server about a biome map
		/// or the weather to reproduce the name.
		/// </summary>
		private void WritePayload()
		{
			GenerateNameIfNeeded();

			SceneObjectNamerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			component.Seed.Value = nameSeed;
			component.Gender.Value = (byte)selectedGender;
			if (settings.UsesBiome)
			{
				component.BiomeID.Value = biomeID;
				component.Variant.Value = variantIndex;
			}
		}

		/// <summary>
		/// Rolls the seed and gender once on the server.
		/// </summary>
		private void GenerateNameIfNeeded()
		{
			if (nameGenerated)
			{
				return;
			}

			/* An authored name is not generated at all. A zero seed is what both peers read as "keep
			 * the current name" (see ApplyGeneratedName), so nothing is resolved, nothing is logged,
			 * and the payload keeps its fixed five bytes. */
			if (settings.Mode == SceneObjectNamingMode.Authored)
			{
				nameSeed = 0;
				selectedGender = CharacterGender.Unspecified;
				nameGenerated = true;
				return;
			}

			// Without the Naming module nothing is generated: the authored name stands (a zero seed, as above).
			ISceneObjectNameSource source = SceneObjectNames.Source;
			if (source == null)
			{
				nameSeed = 0;
				selectedGender = CharacterGender.Unspecified;
				nameGenerated = true;
				return;
			}
			RaceTemplate ownRace = GetComponent<NPC>()?.RaceTemplate;
			nameSeed = source.DeriveSeed(settings, authoredName);
			selectedGender = settings.Mode == SceneObjectNamingMode.Character
				? source.PickGender(settings, ownRace, nameSeed)
				: CharacterGender.Unspecified;
			if (settings.UsesBiome)
			{
				source.ResolvePlace(settings, transform.position, gameObject.scene, out biomeID, out variantIndex);
			}
			nameGenerated = true;
		}

		/// <summary>
		/// Regenerates the name from the seed and gender and applies it to the object and, on a
		/// client, to its name label. Keeps the authored name when the settings cannot name the object.
		/// </summary>
		/// <remarks>Internal for <see cref="NPC"/>, which applies it again once it has read a race a spawner overrode.</remarks>
		internal void ApplyGeneratedName()
		{
			if (!nameGenerated || nameSeed == 0)
			{
				return;
			}

			ISceneObjectNameSource source = SceneObjectNames.Source;
			if (source == null)
			{
				return;
			}
			// A merchant is titled as a merchant unless the settings say otherwise.
			IGeneratedNameBearer bearer = GetComponent<IGeneratedNameBearer>();
			Interactable interactable = GetComponent<Interactable>();
			string autoProfession = bearer != null ? bearer.NameProfession
				: interactable == null || string.IsNullOrWhiteSpace(interactable.Title) ? null : interactable.Title;
			if (!source.TryBuild(settings, GetComponent<NPC>()?.RaceTemplate, nameSeed, selectedGender, autoProfession,
				settings.UsesBiome ? biomeID : 0, variantIndex, gameObject.scene, out string name, out string error))
			{
				Log.Warning("SceneObjectNamer", $"'{authoredName}' keeps its authored name: {error}.");
				return;
			}

			if (bearer != null)
			{
				name = bearer.FitName(name);
			}
			generatedName = name;
			gameObject.name = name;

#if !UNITY_SERVER
			/* The plate is optional on a character, and a character is optional on the object: the
			 * three interactable NPC prefabs carry this component with a plate, a Switch carries it
			 * with neither. */
			ICharacter character = transform.GetComponent<ICharacter>();
			if (character != null && character.CharacterNameplate != null)
			{
				character.CharacterNameplate.SetLine(NameplateSlot.Name, name);
			}
#endif
		}
	}
}
