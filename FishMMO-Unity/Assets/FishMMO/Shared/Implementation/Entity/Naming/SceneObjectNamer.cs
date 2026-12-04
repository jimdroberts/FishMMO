using UnityEngine;
using FishNet.Object;
using FishNet.Connection;
using FishNet.Serializing;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Gives a scene object a generated name — a character, city, dungeon, point of interest or
	/// legendary item name — from the name generator, using the object's race and the settings
	/// authored on the prefab.
	///
	/// <para>The server rolls a seed and a gender and ships those (4 + 1 bytes); every peer then
	/// regenerates the same name from the same templates, so the name itself never crosses the wire.
	/// The race comes from the object's <see cref="IFactionController"/> unless the settings override
	/// it, which is how one prefab names itself correctly at any spawner.</para>
	///
	/// <para>On an object placed in a world scene it lets the object park while no player is near
	/// (<see cref="IParkableSceneBehaviour"/>): the seed is derived from the authored name, so the name a
	/// woken object builds again is the one it had, and nothing here runs while it is away.</para>
	/// </summary>
	public class SceneObjectNamer : NetworkBehaviour, IParkableSceneBehaviour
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
		/// under). Call after taking the object from the pool and before spawning it; a zero seed does nothing.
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
		}

		/// <summary>
		/// Captures the authored name so a pooled reuse has something to fall back to.
		/// </summary>
		private void Awake()
		{
			authoredName = gameObject.name;
		}

		/// <summary>
		/// Rolls the seed and gender, then applies the name. Runs on every spawn including pool reuse.
		/// </summary>
		public override void OnStartServer()
		{
			base.OnStartServer();

			GenerateNameIfNeeded();
			ApplyGeneratedName();
		}

		/// <summary>
		/// Applies the name received in the payload.
		/// </summary>
		/// <remarks>
		/// Not done in <see cref="ReadPayload"/>: this behaviour precedes <c>FactionController</c> in
		/// every NPC prefab's component order, so when its payload is read the faction has not yet read
		/// the race a spawner may have overridden. By the time start callbacks run every behaviour's
		/// payload has been read and the race is correct.
		/// </remarks>
		public override void OnStartClient()
		{
			base.OnStartClient();

			if (!base.IsServerInitialized)
			{
				ApplyGeneratedName();
			}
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
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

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
		/// client the gender arrives in the payload.
		/// </summary>
		/// <returns>The selected generated name gender.</returns>
		public CharacterGender EnsureGeneratedGender()
		{
			GenerateNameIfNeeded();
			return selectedGender;
		}

		/// <summary>
		/// Reads the seed and gender, and for a biome-driven mode the biome and climate variant. The
		/// length follows only from the authored settings, identical on both peers, so the behaviours
		/// after this one in the payload stay aligned whatever the values are.
		/// </summary>
		/// <param name="connection">Network connection.</param>
		/// <param name="reader">Network reader for payload.</param>
		public override void ReadPayload(NetworkConnection connection, Reader reader)
		{
			nameSeed = reader.ReadInt32Unpacked();
			selectedGender = (CharacterGender)reader.ReadUInt8Unpacked();
			if (settings.UsesBiome)
			{
				biomeID = reader.ReadInt32Unpacked();
				variantIndex = reader.ReadUInt8Unpacked();
			}
			nameGenerated = true;
		}

		/// <summary>
		/// Writes the seed and gender (five bytes), plus the biome ID and variant (five more) when the
		/// mode names from a biome — so a client never has to agree with the server about a biome map
		/// or the weather to reproduce the name.
		/// <para>
		/// Both 32-bit values are written UNPACKED, which is what makes those counts true. A seed is
		/// full entropy by construction and the biome registry's ID returns the same deterministic
		/// hash every other template id uses, so neither is ever small: FishNet's signed-packed form
		/// zigzags them past 2^28 and spends five bytes on each, making the block six and six. This
		/// is paid per NPC spawn per observer, the highest object count in the game.
		/// </para>
		/// </summary>
		/// <param name="connection">Network connection.</param>
		/// <param name="writer">Network writer for payload.</param>
		public override void WritePayload(NetworkConnection connection, Writer writer)
		{
			GenerateNameIfNeeded();

			writer.WriteInt32Unpacked(nameSeed);
			writer.WriteUInt8Unpacked((byte)selectedGender);
			if (settings.UsesBiome)
			{
				writer.WriteInt32Unpacked(biomeID);
				writer.WriteUInt8Unpacked(variantIndex);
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
		private void ApplyGeneratedName()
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
			Interactable interactable = GetComponent<Interactable>();
			string autoProfession = interactable == null || string.IsNullOrWhiteSpace(interactable.Title) ? null : interactable.Title;
			if (!source.TryBuild(settings, GetComponent<NPC>()?.RaceTemplate, nameSeed, selectedGender, autoProfession,
				settings.UsesBiome ? biomeID : 0, variantIndex, gameObject.scene, out string name, out string error))
			{
				Log.Warning("SceneObjectNamer", $"'{authoredName}' keeps its authored name: {error}.");
				return;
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
