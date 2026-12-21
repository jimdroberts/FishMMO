using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The knowledge a character owns, through the serializer the network actually uses to ship it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The Knowledge tab is fed by the owner-only ability component: the known base-ability template ids and the known
	/// ability-event ids are each a replicated set of template ids. A bought template reaches the client only as an id in
	/// that set, and the client resolves it back to a template by that id, so the id must be real (non-zero) and must
	/// survive the wire unchanged.
	/// </para>
	/// <para>
	/// These tests round-trip the merchant's own template ids through the generated serializers
	/// (<see cref="FishMMO.UnitTests.Harness.WireRoundTrip"/>) and resolve them back through the lookup the client uses.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class KnowledgeSyncWireTests
	{
		private const string MerchantPath =
			"Assets/FishMMO/Modules/Commerce/Templates/NPCs/Human/Merchants/GeneralGoods/GeneralGoods.asset";

		/// <summary>Entries pushed into the static cache by a test, removed again on teardown.</summary>
		private readonly List<ICachedObject> cached = new List<ICachedObject>();

		[TearDown]
		public void TearDown()
		{
			foreach (ICachedObject entry in cached)
			{
				entry.RemoveFromCache();
			}
			cached.Clear();
		}

		/// <summary>The merchant template a player buys ability templates from.</summary>
		private static MerchantTemplate Merchant()
		{
			MerchantTemplate merchant = AssetDatabase.LoadAssetAtPath<MerchantTemplate>(ProjectFiles.Path(MerchantPath));
			LogAssert.IsNotNull(merchant, $"the merchant template must exist at {MerchantPath}");
			return merchant;
		}

		/// <summary>
		/// Registers a template the way the addressables loader does, so its <c>ID</c> is real.
		/// </summary>
		/// <remarks>
		/// The id is what travels the wire and what the client looks the template back up by. An
		/// asset loaded through <c>AssetDatabase</c> reports zero until this runs, and a zero id
		/// would make these tests pass over a value no client ever receives.
		/// </remarks>
		private T Cached<T>(T template) where T : UnityEngine.ScriptableObject, ICachedObject
		{
			template.AddToCache(template.name);
			cached.Add(template);
			return template;
		}

		/// <summary>Writes and reads a value through the generated network serializers.</summary>
		public static T RoundTrip<T>(T value) => FishMMO.UnitTests.Harness.WireRoundTrip.RoundTrip(value);

		/// <summary>
		/// The harness itself. If the serializers do not work under the test runner, every other failure in this fixture
		/// says nothing about the game.
		/// </summary>
		[Test]
		public void TheGenericWriterIsInitialisedAtAll()
		{
			LogAssert.AreEqual(1234567, RoundTrip(1234567),
				"a plain int must survive a round trip, or the generated serializers never registered");
		}

		/// <summary>Guards the fixture: the content these tests round-trip must exist.</summary>
		[Test]
		public void TheMerchantSellsTemplatesAndEventsWithRealIDs()
		{
			MerchantTemplate merchant = Merchant();

			LogAssert.IsNotNull(merchant.Abilities, "the merchant must declare an abilities list");
			LogAssert.IsTrue(merchant.Abilities.Count > 0, "the merchant must actually sell ability templates");

			foreach (AbilityTemplate template in merchant.Abilities)
			{
				LogAssert.IsNotNull(template, "the merchant must not carry an empty offer slot");
				Cached(template);
				LogAssert.AreNotEqual(0, template.ID,
					$"'{template.name}' must receive a deterministic id, or the wire carries zero");
			}

			foreach (AbilityEvent abilityEvent in merchant.AbilityEvents)
			{
				LogAssert.IsNotNull(abilityEvent, "the merchant must not carry an empty event slot");
				Cached(abilityEvent);
				LogAssert.AreNotEqual(0, abilityEvent.ID,
					$"'{abilityEvent.name}' must receive a deterministic id, or the wire carries zero");
			}
		}

		/// <summary>
		/// The login sync: every known template the server has arrives as the id it was sent as, and the client can name it.
		/// </summary>
		/// <remarks>
		/// The known-template set is what puts a previously bought template back into the Knowledge tab. Built here from
		/// the merchant's own offers.
		/// </remarks>
		[Test]
		public void EveryTemplateTheMerchantSellsSurvivesTheLoginSync()
		{
			MerchantTemplate merchant = Merchant();
			List<AbilityTemplate> sold = new List<AbilityTemplate>(merchant.Abilities);
			LogAssert.IsTrue(sold.Count > 0, "the merchant must sell at least one template");

			foreach (AbilityTemplate template in sold)
			{
				Cached(template);
				int id = RoundTrip(template.ID);
				LogAssert.AreEqual(template.ID, id,
					$"'{template.name}' must arrive with the id it was sent with");

				/* The client's handler resolves each id through this lookup and drops what it cannot
				 * name — the last place the row can be lost before the panel sees it. */
				LogAssert.AreSame(template, BaseAbilityTemplate.Get<BaseAbilityTemplate>(id),
					$"the abilities panel's lookup must find the '{template.name}' the server sent");
			}
		}

		/// <summary>
		/// The event half of the same sync, which the Knowledge tab's Effects filter reads.
		/// </summary>
		[Test]
		public void EveryAbilityEventTheMerchantSellsSurvivesTheLoginSync()
		{
			MerchantTemplate merchant = Merchant();
			List<AbilityEvent> sold = new List<AbilityEvent>(merchant.AbilityEvents);
			LogAssert.IsTrue(sold.Count > 0, "the merchant must sell at least one ability event");

			foreach (AbilityEvent abilityEvent in sold)
			{
				Cached(abilityEvent);
				int id = RoundTrip(abilityEvent.ID);
				LogAssert.AreEqual(abilityEvent.ID, id,
					$"'{abilityEvent.name}' must arrive with the id it was sent with");
				LogAssert.AreSame(abilityEvent, AbilityEvent.Get<AbilityEvent>(id),
					$"the abilities panel must be able to name '{abilityEvent.name}'");
			}
		}
	}
}
