using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Lamps, lanterns, torches, candles, fires, and light that is none of these.</summary>
	/// <remarks>
	/// What sits on a wall or hangs from a ceiling has its foot on the floor below: the Height setting says how far up it is.
	/// So a room is furnished with lamps as it is with chairs, by a place on its floor.
	/// </remarks>
	internal static partial class LightsTypes
	{
		private static readonly string[] hangs = { "Post", "Two on a post", "Crook", "Tripod", "Wall", "Ceiling" };
		private static readonly string[] stands = { "Table or ground", "Pillar", "Post", "Niche", "Shelf" };

		internal static void Add(List<StructureType> list)
		{
			AddHung(list);
			AddSet(list);
			AddFires(list);
			AddCandles(list);
			AddMagic(list);
			AddGroups(list);
		}

		// ── What each land builds with ──

		private static Facing PostOf(StructureBuild b)
		{
			if (b.Is("jungle")) return b.Random.Pick(Facing.Bamboo, Facing.Thatch);
			if (b.Is("desert")) return b.Random.Pick(Facing.Adobe, Facing.Thatch);
			if (b.Is("swamp")) return Facing.Log;
			if (b.Is("ice")) return b.Random.Pick(Facing.Ice, Facing.Bone);
			if (b.Is("elven")) return Facing.Marble;
			if (b.Is("blight")) return b.Random.Pick(Facing.Bone, Facing.Metal);
			if (b.Is("volcanic")) return b.Random.Pick(Facing.Stone, Facing.Metal);
			if (b.Is("mediterranean", "mountain")) return b.Random.Pick(Facing.Stone, Facing.Timber);
			if (b.Is("coastal")) return b.Random.Pick(Facing.Timber, Facing.Log);
			return b.Random.Pick(Facing.Timber, Facing.Timber, Facing.Stone, Facing.Metal);
		}

		private static Facing PillarOf(StructureBuild b)
		{
			if (b.Is("jungle")) return b.Random.Pick(Facing.Log, Facing.Adobe);
			if (b.Is("desert")) return Facing.Adobe;
			if (b.Is("swamp")) return Facing.Log;
			if (b.Is("ice")) return Facing.Ice;
			if (b.Is("elven")) return Facing.Marble;
			if (b.Is("blight")) return Facing.Bone;
			if (b.Is("volcanic")) return Facing.Stone;
			if (b.Is("coastal")) return b.Random.Pick(Facing.Any, Facing.Timber, Facing.Coral);
			if (b.Is("mountain", "steppe")) return b.Random.Pick(Facing.Any, Facing.Stone);
			if (b.Is("mediterranean")) return b.Random.Pick(Facing.Brick, Facing.Stone);
			return b.Random.Pick(Facing.Stone, Facing.Timber, Facing.Brick);
		}

		private static Facing NicheOf(StructureBuild b)
		{
			if (b.Is("elven")) return Facing.Marble;
			if (b.Is("desert", "steppe", "jungle", "mediterranean")) return Facing.Adobe;
			return b.Is("temperate", "northern", "coastal") ? b.Random.Pick(Facing.Stone, Facing.Timber) : Facing.Stone;
		}

		private static Facing CrookOf(StructureBuild b)
		{
			if (b.Is("jungle")) return Facing.Bamboo;
			if (b.Is("swamp", "blight")) return Facing.Log;
			return b.Is("volcanic", "mediterranean", "elven") ? Facing.Metal : b.Random.Pick(Facing.Timber, Facing.Metal);
		}

		private static Facing WallArmOf(StructureBuild b)
		{
			if (b.Is("jungle")) return Facing.Bamboo;
			if (b.Is("swamp")) return Facing.Log;
			if (b.Is("ice", "blight")) return Facing.Bone;
			if (b.Is("elven")) return Facing.Marble;
			return b.Is("northern", "steppe") ? Facing.Timber : Facing.Metal;
		}

		/// <summary>The arm that a post of this make carries.</summary>
		private static Facing ArmOn(Facing post)
		{
			switch (post)
			{
				case Facing.Stone:
				case Facing.Ice:
				case Facing.Metal: return Facing.Metal;
				case Facing.Bamboo:
				case Facing.Bone:
				case Facing.Log:
				case Facing.Marble: return post;
				default: return Facing.Timber;
			}
		}

		private static Facing LanternOf(StructureBuild b)
		{
			if (b.Is("jungle")) return b.Random.Pick(Facing.Bamboo, Facing.Cloth, Facing.Thatch);
			if (b.Is("desert", "mediterranean")) return b.Random.Pick(Facing.Adobe, Facing.Metal);
			if (b.Is("elven")) return Facing.Marble;
			if (b.Is("swamp", "blight")) return b.Random.Pick(Facing.Crystal, Facing.Thatch);
			if (b.Is("coastal")) return b.Random.Pick(Facing.Coral, Facing.Metal);
			return b.Is("ice", "northern", "steppe") ? b.Random.Pick(Facing.Bone, Facing.Metal) : Facing.Metal;
		}

		private static Vector3 All(float size) => new Vector3(size, size, size);

		private static Vector3 Turned(float degrees, float radius, float y = 0f)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * radius, y, c * radius);
		}

		// ── A lamp that hangs ──

		/// <param name="lamp">The part, its ring at the pivot.</param>
		/// <param name="post">The post it always goes on; Any leaves it to the land.</param>
		private static Action<StructureBuild> Hung(LightsPart lamp, Facing make = Facing.Any, Facing post = Facing.Any, bool weed = false) => b =>
		{
			float height = b.Number("Height");
			int mount = b.Whole("Mount");
			switch (mount)
			{
				case 0:
				case 1:
					Facing of = post == Facing.Any ? PostOf(b) : post;
					b.Add(LightsPart.Post, 0f, 0f, 0f, 0f, of);
					if (weed) b.Add(LightsPart.Weed, 0f, 0f, 0f, b.Random.Range(4) * 90f);
					for (int side = 0; side <= mount; side++)
					{
						using (b.At(0f, LightsParts.PostTop - 0.2f, 0f, mount == 0 ? 0f : 90f + 180f * side))
						{
							b.Add(LightsPart.Arm, 0f, 0f, 0f, 0f, ArmOn(of));
							b.Swaying(lamp, new Vector3(0f, 0f, 0.52f), 0f, 4f, null, 0.35f, make);
						}
					}
					break;
				case 2:
					b.Add(LightsPart.Crook, 0f, 0f, 0f, 0f, CrookOf(b));
					if (weed) b.Add(LightsPart.Weed, 0f, 0f, 0f, 0f, Facing.Any, new Vector3(0.7f, 0.8f, 0.7f));
					b.Swaying(lamp, new Vector3(0f, 2.1f, 0.45f), 0f, 5f, null, 0.35f, make);
					break;
				case 3:
					b.Add(LightsPart.Tripod, 0f, 0f, 0f, 0f, b.Is("volcanic", "blight", "elven") ? Facing.Metal : Facing.Timber);
					b.Add(LightsPart.Chain, 0f, 1.55f, 0f, 0f, Facing.Metal, new Vector3(1f, 0.6f, 1f));
					b.Swaying(lamp, new Vector3(0f, 1.31f, 0f), 0f, 3f, null, 0.4f, make);
					break;
				case 4:
					b.Afloat();
					using (b.At(0f, height > 0f ? height : 2.1f, 0f))
					{
						b.Add(LightsPart.WallArm, 0f, 0f, 0f, 0f, WallArmOf(b));
						b.Swaying(lamp, new Vector3(0f, 0f, 0.42f), 0f, 3f, null, 0.35f, make);
					}
					break;
				default:
					b.Afloat();
					float top = height > 0f ? height : 3.2f;
					Facing links = b.Is("jungle", "desert", "steppe") ? Facing.Cloth : Facing.Metal;
					for (int i = 0; i < 2; i++) b.Add(LightsPart.Chain, 0f, top - 0.4f * i, 0f, 90f * i, links);
					b.Swaying(lamp, new Vector3(0f, top - 0.8f, 0f), 0f, 3f, null, 0.3f, make);
					break;
			}
		};

		private static StructureType Hanging(string id, string name, string description, Action<StructureBuild> build, int mount = 0) =>
			new StructureType("lights." + id, name, description, build)
				.Size(1.9f, 1.9f, 5.4f).Budget(3800, 7)
				.Choice("Mount", hangs, mount, "What it hangs from. Wall: put it at the foot of the wall, the front away from it. Ceiling: on the floor below.")
				.Number("Height", 1f, 5f, 0f, "How high the bracket or the ceiling hook is, in metres. 0: bracket 2.1, ceiling 3.2.");

		// ── A lamp that stands ──

		private static Action<StructureBuild> Set(LightsPart lamp, Facing make = Facing.Any, Facing pillar = Facing.Any, Facing post = Facing.Any, float large = 1.25f) => b =>
		{
			// Only what goes on a wall as well has a height to choose.
			float asked = b.Type.Setting("Height") != null ? b.Number("Height") : 0f, height = asked > 0f ? asked : 1.35f;
			float yaw = b.Random.Between(-12f, 12f);
			int mount = b.Whole("Mount");
			switch (mount)
			{
				case 0:
					b.Add(lamp, 0f, 0f, 0f, yaw, make);
					break;
				case 1:
					b.Add(LightsPart.Pillar, 0f, 0f, 0f, 0f, pillar == Facing.Any ? PillarOf(b) : pillar);
					b.Add(lamp, 0f, LightsParts.PillarTop, 0f, yaw, make, All(large));
					break;
				case 2:
					b.Add(LightsPart.Post, 0f, 0f, 0f, 0f, post == Facing.Any ? PostOf(b) : post, new Vector3(1f, 0.8f, 1f));
					b.Add(lamp, 0f, LightsParts.PostTop * 0.8f, 0f, yaw, make, All(large));
					break;
				default:
					b.Afloat();
					Facing shelf = b.Is("volcanic", "blight", "mountain") ? Facing.Stone : b.Is("elven", "mediterranean") ? Facing.Metal : Facing.Timber;
					b.Add(mount == 3 ? LightsPart.Niche : LightsPart.Shelf, 0f, height, 0f, 0f, mount == 3 ? NicheOf(b) : shelf);
					b.Add(lamp, 0f, height, 0.2f, yaw, make);
					break;
			}
		};

		private static StructureType Standing(string id, string name, string description, Action<StructureBuild> build, int mount = 1, bool walls = true)
		{
			StructureType type = new StructureType("lights." + id, name, description, build).Size(1.4f, 1.4f, 5f).Budget(3500, 6);
			if (!walls) return type.Choice("Mount", new[] { stands[0], stands[1], stands[2] }, mount, "What it stands on.");
			return type.Choice("Mount", stands, mount, "What it stands on. Niche and shelf go on a wall: put them at its foot, the front away from it.")
				.Number("Height", 0.6f, 4f, 0f, "How high the niche or the shelf is, in metres. 0: 1.35.");
		}

		// ── The lists ──

		private static void AddHung(List<StructureType> list)
		{
			list.Add(Hanging("lantern-iron", "Iron lantern", "A candle behind glass in an iron frame, on a post, a crook, a wall bracket or a chain.", Hung(LightsPart.Lantern, Facing.Metal))
				.InPlaceOf("LanternPost", "LanternStand", "HangingBracket", "HangingLantern", "WallLantern", "CrookLantern"));
			list.Add(Hanging("lantern-horn", "Horn lantern", "Panes scraped from horn turn its light to amber.", Hung(LightsPart.Lantern, Facing.Bone, Facing.Log))
				.In("coastal", "northern", "steppe").InPlaceOf("AmberLamp"));
			list.Add(Hanging("lantern-paper", "Paper lantern", "Oiled paper over split bamboo ribs.", Hung(LightsPart.Lantern, Facing.Bamboo, Facing.Bamboo))
				.In("jungle", "mountain", "temperate").InPlaceOf("PaperLantern", "PaperLanternPost"));
			list.Add(Hanging("lantern-silk", "Silk lantern", "Painted silk with a tassel, for halls and feast days.", Hung(LightsPart.Lantern, Facing.Cloth), 5).In("jungle", "steppe", "desert", "elven"));
			list.Add(Hanging("pierced-jar", "Pierced jar", "A clay jar full of holes that throws stars on the walls.", Hung(LightsPart.Lantern, Facing.Adobe, Facing.Adobe))
				.In("desert", "mediterranean", "jungle").InPlaceOf("PiercedJar", "PiercedJarPillar"));
			list.Add(Hanging("gourd-lantern", "Gourd lantern", "A dried gourd with holes cut in it and a candle inside.", Hung(LightsPart.Lantern, Facing.Thatch), 2)
				.In("jungle", "swamp", "temperate").InPlaceOf("GourdLantern"));
			list.Add(Hanging("glowjar", "Glow jar", "A jar of things that shine by themselves, corked and hung up.", Hung(LightsPart.Lantern, Facing.Crystal, Facing.Log), 2)
				.In("swamp", "blight", "jungle", "elven").InPlaceOf("Glowjar"));
			list.Add(Hanging("leaf-lantern", "Leaf lantern", "Leaves of silver closed round a light, as elves make them.", Hung(LightsPart.Lantern, Facing.Marble, Facing.Marble)).In("elven", "temperate"));
			list.Add(Hanging("float-lantern", "Net float lantern", "A glass float in its net with a light in it.", Hung(LightsPart.Lantern, Facing.Coral), 2).In("coastal", "swamp"));
			list.Add(Hanging("cruse", "Double cruse", "Two iron leaves of fish oil, one to burn and one to catch the drip.", Hung(LightsPart.Cruse), 4)
				.In("northern", "coastal", "mountain").InPlaceOf("IronCruse", "IronCrusePost"));
			list.Add(Hanging("fat-cup", "Fat cup", "An iron cup of tallow on a long hook.", Hung(LightsPart.FatCup)).In("northern", "mountain", "steppe").InPlaceOf("SergeLamp"));
			list.Add(Hanging("dish-lamp", "Spouted dish lamp", "A flat dish with a wick in its spout, hung from a twisted hook.", Hung(LightsPart.DishLamp), 2).In("mountain", "northern", "steppe").InPlaceOf("Kriseilu"));
			list.Add(Hanging("frog-lamp", "Frog lamp", "A miner's flat oil lamp on its hook.", Hung(LightsPart.FrogLamp), 4).In("mountain", "volcanic", "northern").InPlaceOf("FrogLamp"));
			list.Add(Hanging("ember-pan", "Ember pan", "A pan of embers that never quite goes out.", Hung(LightsPart.EmberPan, Facing.Any, Facing.Log)).In("northern", "volcanic", "blight").InPlaceOf("Gledpan"));
			list.Add(Hanging("wheel-lamp", "Wheel lamp", "A lamp among the spokes of an iron wheel.", Hung(LightsPart.WheelLamp, Facing.Any, Facing.Stone)).In("mediterranean", "temperate", "volcanic").InPlaceOf("WheelLamp"));
			list.Add(Hanging("polycandelon", "Ring of glass cups", "A pierced bronze ring with a glass of oil in every hole.", Hung(LightsPart.Polycandelon), 5).In("mediterranean", "desert", "temperate").InPlaceOf("Polycandelon"));
			list.Add(Hanging("kandil", "Copper kandil", "Three wicks in tinned copper, on three legs as often as on a chain.", Hung(LightsPart.Kandil), 3).In("desert", "steppe", "mediterranean").InPlaceOf("CopperKandil"));
			list.Add(Hanging("plummet", "Plummet light", "A glass drop on a line, plumb and pale.", Hung(LightsPart.Plummet, Facing.Any, Facing.Timber)).In("mountain", "ice", "elven").InPlaceOf("Plummet"));
			list.Add(Hanging("bellglow", "Bellglow", "A drowned bell with a cold light under it, on a weedy post.", Hung(LightsPart.Bellglow, Facing.Any, Facing.Log, true)).In("coastal", "swamp").InPlaceOf("Bellglow"));
			list.Add(Hanging("sunken-lamp", "Drowned lamp", "A green jar in a cage the water had for a hundred years.", Hung(LightsPart.SunkenCage, Facing.Any, Facing.Log, true)).In("swamp", "coastal").InPlaceOf("DrownedLamp"));
			list.Add(Hanging("lurelight", "Lurelight", "A caged light that things in the dark come to.", Hung(LightsPart.OrbCage, Facing.Metal, Facing.Bone)).In("blight", "ice", "volcanic").InPlaceOf("Lurelight"));
			list.Add(Hanging("wisp-lantern", "Wisp basket", "Bog iron bent round a pale wisp that would rather leave.", Hung(LightsPart.OrbCage, Facing.Log, Facing.Log, true), 2).In("swamp", "blight").InPlaceOf("WispLantern"));
		}

		private static void AddSet(List<StructureType> list)
		{
			list.Add(Standing("clay-lamp", "Clay lamp", "A many-spouted lamp of baked clay.", Set(LightsPart.OilLamp, Facing.Adobe), 3).In("desert", "mediterranean", "jungle").InPlaceOf("ClayLamp", "ClayLampPost", "NicheLamp", "NicheLampPost"));
			list.Add(Standing("saucer-lamp", "Saucer lamp", "A stone saucer, oil and a wick: the oldest lamp there is.", Set(LightsPart.OilLamp), 0).InPlaceOf("PohoLamp"));
			list.Add(Standing("lucerna", "Lucerna", "A bronze lamp with a ring of wicks.", Set(LightsPart.OilLamp, Facing.Metal), 3).In("mediterranean", "desert", "temperate").InPlaceOf("Lucerna", "LucernaPost"));
			list.Add(Standing("chiragh", "Chiragh", "A bowl cut from stone, a wick in its butter.", Set(LightsPart.OilLamp, Facing.Stone)).In("mountain", "steppe", "desert").InPlaceOf("Chiragh", "ChiraghPillar"));
			list.Add(Standing("shell-lamp", "Shell lamp", "A great shell of oil with a floating wick.", Set(LightsPart.OilLamp, Facing.Coral, Facing.Coral)).In("coastal", "jungle").InPlaceOf("Shellwick"));
			list.Add(Standing("salt-lamp", "Salt lamp", "Hollowed rock salt that glows like a coal.", Set(LightsPart.OilLamp, Facing.Crystal), 3).In("desert", "mountain", "steppe", "volcanic").InPlaceOf("SaltLamp", "SaltLampCairn"));
			list.Add(Standing("crescent-lamp", "Crescent lamp", "A half moon of soapstone, a row of moss wicks along its edge.", Set(LightsPart.OilLamp, Facing.Marble)).In("ice", "northern", "mountain").InPlaceOf("LampCairn"));
			list.Add(Standing("skull-lamp", "Skull lamp", "Somebody thinks this is funny.", Set(LightsPart.OilLamp, Facing.Bone, Facing.Bone)).In("blight", "swamp", "volcanic"));
			list.Add(Standing("brim-lamp", "Brimstone lamp", "A cup of sulphur with a low blue flame.", Set(LightsPart.OilLamp, Facing.Brick, Facing.Adobe, Facing.Adobe), 3).In("volcanic", "desert").InPlaceOf("BrimLamp", "BrimLampPost"));
			list.Add(Standing("castor-lamp", "Hooded castor lamp", "A clay saucer under a hood that keeps the wind off.", Set(LightsPart.HoodLamp, Facing.Adobe, Facing.Adobe, Facing.Thatch), 4).In("desert", "jungle", "mediterranean").InPlaceOf("CastorLamp", "CastorLampPost"));
			list.Add(Standing("vigil-lamp", "Vigil lamp", "A candle under a squat stone hood, lit for somebody who is away.", Set(LightsPart.HoodLamp, Facing.Stone, Facing.Stone)).In("temperate", "mountain", "northern").InPlaceOf("VigilLamp"));
			list.Add(new StructureType("lights.stone-lantern", "Stone lantern", "A fire box of stone under a curled cap, for gardens and temple paths.", b => b.Add(LightsPart.StandingLantern, 0f, 0f, 0f, b.Random.Range(4) * 90f, Facing.Stone, All(b.Number("Scale"))))
				.In("jungle", "mountain", "temperate").InPlaceOf("StoneLantern").Size(1.4f, 1.4f, 2.7f).Budget(1500, 3).Number("Scale", 0.6f, 1.6f, 1f, "How large."));
			list.Add(Standing("tuff-lantern", "Pierced tuff lantern", "Soft stone cut through with stars.", Set(LightsPart.StandingLantern, Facing.Adobe, Facing.Adobe, Facing.Adobe, 1f), 1, false).In("desert", "volcanic", "steppe").InPlaceOf("CarvedLantern"));
			list.Add(Standing("fanal", "Fanal", "The stern lantern of a ship that no longer needs it.", Set(LightsPart.StandingLantern, Facing.Metal, Facing.Timber, Facing.Timber, 1f), 1, false).In("coastal", "mediterranean").InPlaceOf("Fanal"));
			list.Add(Standing("ice-lantern", "Ice lantern", "A shell of clear ice frozen in a bucket, a candle in it.", Set(LightsPart.StandingLantern, Facing.Ice, Facing.Ice, Facing.Ice, 1f), 1, false).In("ice", "northern", "mountain").InPlaceOf("IceLantern"));
			list.Add(Standing("naphtha-lamp", "Naphtha lamp", "A perforated clay lantern that smells of the marsh its oil comes from.", Set(LightsPart.StandingLantern, Facing.Reed, Facing.Adobe, Facing.Reed, 1f), 2, false).In("swamp", "desert", "steppe").InPlaceOf("NaphthaLamp"));
			list.Add(Standing("wayside-lantern", "Wayside lantern", "A light in a gabled box that shows travellers they are nearly there.", Set(LightsPart.StandingLantern, Facing.Timber, Facing.Timber, Facing.Timber, 1f), 2, false).In("temperate", "northern", "mountain").InPlaceOf("WaysideLantern"));
			list.Add(Standing("moon-lantern", "Moon lantern", "A pale globe held in marble leaves.", Set(LightsPart.StandingLantern, Facing.Marble, Facing.Marble, Facing.Marble, 1f), 1, false).In("elven", "ice"));
			list.Add(Standing("floor-lantern", "Floor lantern", "A tall paper lantern in a lacquered frame that stands beside a mat.", Set(LightsPart.StandingLantern, Facing.Bamboo, Facing.Any, Facing.Any, 1f), 0, false).In("jungle", "mountain", "temperate"));
			list.Add(Standing("nodule-lamp", "Nodule lamp", "A stone broken open, green light in its hollow.", Set(LightsPart.Nodule, Facing.Any, Facing.Bone, Facing.Bone), 2, false).In("blight", "volcanic", "ice").InPlaceOf("NoduleLamp"));
			list.Add(new StructureType("lights.horn-bole", "Horn bole", "A box of flagstones with a horn-paned shutter before its lamp.", b =>
			{
				if (b.Whole("Mount") == 0) b.Add(LightsPart.HornBole, 0f, 0f, 0f, 0f, Facing.Stone);
				else OnWall(b, LightsPart.HornBole, Facing.Any);
			}).In("northern", "coastal", "mountain").InPlaceOf("HornBole", "HornBolePillar").Size(0.9f, 0.9f, 5f).Budget(3000, 4)
				.Choice("Mount", new[] { "Pillar", "Wall" }, 0, "Its own pillar, or a wall.").Number("Height", 0.6f, 4f, 1.4f, "How high it sits on the wall."));
			list.Add(new StructureType("lights.candle-niche", "Candle niche", "Candles crowded into a hole in the wall.", b =>
			{
				b.Afloat();
				float height = b.Number("Height");
				b.Add(LightsPart.Niche, 0f, height, 0f, 0f, NicheOf(b));
				b.Add(LightsPart.Candles, 0f, height, 0.19f, 0f, Facing.Any, new Vector3(0.9f, 0.9f, 0.7f));
			}).InPlaceOf("CandleNiche").Size(0.9f, 0.9f, 5f).Budget(3500, 6).Number("Height", 0.6f, 4f, 1.35f, "How high the niche is on the wall."));
			list.Add(new StructureType("lights.street-lamp", "Street lamp", "A glazed lamp on a fluted iron post, for towns with a lamplighter.", StreetLamp)
				.In("temperate", "mediterranean", "coastal", "elven").Size(1.9f, 1.9f, 4.8f).Budget(6000, 5).Number("Tall", 2.4f, 3.6f, 3f, "How tall the post is.").Whole("Heads", 1, 4, 1, "One on top, or lanterns round it."));
		}

		private static void StreetLamp(StructureBuild b)
		{
			Facing make = b.Is("elven") ? Facing.Marble : Facing.Metal;
			float tall = b.Number("Tall");
			int heads = b.Whole("Heads");
			b.Add(LightsPart.Post, 0f, 0f, 0f, 0f, make, new Vector3(1f, tall / LightsParts.PostTop, 1f));
			if (heads == 1)
			{
				b.Add(LightsPart.StreetHead, 0f, tall, 0f);
				return;
			}
			for (int i = 0; i < heads; i++)
			{
				using (b.At(0f, tall - 0.2f, 0f, 90f + 360f / heads * i))
				{
					b.Add(LightsPart.Arm, 0f, 0f, 0f, 0f, make);
					b.Swaying(LightsPart.Lantern, new Vector3(0f, 0f, 0.52f), 0f, 2f, null, 0.35f, make);
				}
			}
		}

		private static void AddFires(List<StructureType> list)
		{
			list.Add(Torch("torch", "Torch", "Pitch-soaked rags on a stout pole.", Facing.Timber, Facing.Any).InPlaceOf("TorchPost"));
			list.Add(Torch("cane-torch", "Cane torch", "A split cane with a clay cup of oil in its fingers.", Facing.Bamboo, Facing.Bamboo).In("jungle", "coastal"));
			list.Add(Torch("candlenut-torch", "Candlenut torch", "Oily kernels threaded on a leaf rib; one lights the next.", Facing.Reed, Facing.Bamboo).In("jungle", "coastal").InPlaceOf("TuituiTorch"));
			list.Add(Torch("leaf-torch", "Leaf sheath torch", "Kernels bound in leaves, set in a socket of stone.", Facing.Thatch, Facing.Thatch).In("jungle", "volcanic", "coastal").InPlaceOf("KukuiTorch"));
			list.Add(Torch("bark-torch", "Bark torch", "A roll of birch bark in a split stake.", Facing.Log, Facing.Log).In("northern", "temperate", "ice").InPlaceOf("BarkTorch"));
			list.Add(Torch("cresset", "Cresset", "Pine knots in an iron basket, high on a pole.", Facing.Metal, Facing.Any).InPlaceOf("Cresset"));
			list.Add(Torch("splinter-fork", "Splinter fork", "An iron fork full of burning splinters.", Facing.Bone, Facing.Metal).In("mountain", "northern", "steppe", "volcanic"));
			list.Add(new StructureType("lights.wall-torch", "Wall torch", "A torch in its iron rings.", b => OnWall(b, LightsPart.WallTorch, b.Is("elven") ? Facing.Marble : Facing.Any))
				.InPlaceOf("WallTorch").Size(0.8f, 0.9f, 5.2f).Budget(1500, 4).Number("Height", 1f, 4f, 1.9f, "How high it is on the wall."));
			list.Add(new StructureType("lights.pine-splinter", "Pine splinter", "Heartwood wedged in a crack and lit: poor people's torch.", b => OnWall(b, LightsPart.WallTorch, Facing.Log))
				.In("northern", "mountain", "temperate", "steppe").InPlaceOf("TeaTorch").Size(0.8f, 0.9f, 5.2f).Budget(1000, 4).Number("Height", 1f, 4f, 1.7f, "How high it is on the wall."));
			list.Add(new StructureType("lights.fire-bowl", "Fire bowl", "A great bowl of coals and split wood for gates, halls and temples.", b =>
			{
				int form = b.Whole("Form");
				if (form < 0) form = b.Is("elven", "mediterranean") ? 3 : b.Is("desert", "jungle", "steppe") ? 2 : b.Is("blight") ? 4 : b.Random.Range(2);
				b.Add(LightsPart.FireBowl, 0f, 0f, 0f, b.Random.Range(8) * 45f, new[] { Facing.Metal, Facing.Stone, Facing.Adobe, Facing.Marble, Facing.Bone }[form], All(b.Number("Scale")));
			}).InPlaceOf("Brazier").Size(1.9f, 1.9f, 3.6f).Budget(3000, 5).Choice("Form", new[] { "Iron", "Stone", "Clay", "Gilded dish", "Ribs" }, -1, "How it is made.").Number("Scale", 0.7f, 1.6f, 1f, "How large."));
			list.Add(new StructureType("lights.fire-basket", "Fire basket", "An iron basket of burning logs that lights a whole yard.", b => b.Add(LightsPart.FireBasket, 0f, 0f, 0f, b.Random.Range(12) * 30f, Facing.Any, All(b.Number("Scale"))))
				.Size(1.4f, 1.4f, 2.6f).Budget(3000, 5).Number("Scale", 0.7f, 1.4f, 1f, "How large."));
			list.Add(new StructureType("lights.fire-pit", "Fire pit", "A fire to sit round, with a ring of stone or an iron dish, and logs for seats.", FirePit)
				.Size(5.2f, 5.2f, 1.8f).Budget(6000, 7).Choice("Form", new[] { "Stones", "Kerb", "Iron dish" }, -1, "What holds the fire.").Whole("Seats", 0, 5, 3, "Logs to sit on round it."));
			list.Add(new StructureType("lights.hill-beacon", "Hill beacon", "A turf wall on a cairn round a fire that is seen from the next hill.", b => b.Add(LightsPart.FirePit, 0f, 0f, 0f, b.Random.Range(12) * 30f, Facing.Thatch))
				.In("mountain", "northern", "coastal", "steppe").InPlaceOf("WartFire").Size(3.9f, 3.9f, 3f).Budget(8200, 7));
			list.Add(new StructureType("lights.tray-fire", "Tray fire", "Fire in a painted clay tray on three legs.", b => b.Add(LightsPart.TrayFire, 0f, 0f, 0f, b.Random.Range(12) * 30f))
				.In("jungle", "desert", "coastal").InPlaceOf("TrayFire").Size(1.2f, 1.2f, 1.4f).Budget(2500, 6));
			list.Add(new StructureType("lights.kokeul", "Kokeul", "A little clay fireplace that burns pine knots for their light.", b =>
			{
				if (b.Whole("Mount") == 0) b.Add(LightsPart.Kokeul, 0f, 0f, 0f, 0f, Facing.Adobe);
				else OnWall(b, LightsPart.Kokeul, Facing.Any);
			}).In("mountain", "steppe", "northern").InPlaceOf("Kokeul", "KokeulPillar").Size(1f, 1f, 5f).Budget(3000, 5)
				.Choice("Mount", new[] { "Pillar", "Wall" }, 0, "A pillar of its own, or a wall.").Number("Height", 0.6f, 3f, 1.1f, "How high the fire is on the wall."));
			list.Add(new StructureType("lights.lamp-pillar", "Lamp pillar", "A tall stone shaft with ring over ring of little lamps, lit on feast days.", b => b.Add(LightsPart.LampPillar, 0f, 0f, 0f, 0f, Facing.Any, All(b.Number("Scale"))))
				.In("jungle", "desert", "mediterranean").InPlaceOf("LampPillar").Size(2.4f, 2.4f, 7.2f).Budget(8000, 4).Number("Scale", 0.7f, 1.5f, 1f, "How large."));
			list.Add(new StructureType("lights.hearthwarden", "Hearth warden", "A squat stone keeper that carries the fire on its head.", b => b.Add(LightsPart.Hearthwarden, 0f, 0f, 0f, 0f, Facing.Any, All(b.Number("Scale"))))
				.In("volcanic", "jungle", "mountain").InPlaceOf("Hearthwarden").Size(1.8f, 1.8f, 3.2f).Budget(3500, 5).Number("Scale", 0.7f, 1.5f, 1f, "How large."));
			list.Add(new StructureType("lights.hearth-bowl", "Hearth on a pillar", "Fire in a bowl cut from one stone, at the height of a hand held out to it.", b =>
			{
				b.Add(LightsPart.Pillar, 0f, 0f, 0f, b.Random.Range(4) * 90f, PillarOf(b));
				b.Add(LightsPart.HearthBowl, 0f, LightsParts.PillarTop - 0.01f, 0f, b.Random.Range(8) * 45f);
			}).In("northern", "mountain", "ice", "volcanic", "coastal").InPlaceOf("SlabHearth", "SoapstoneBowl").Size(1.4f, 1.4f, 2.4f).Budget(4500, 6));
		}

		private static void OnWall(StructureBuild b, LightsPart part, Facing make)
		{
			b.Afloat();
			b.Add(part, 0f, b.Number("Height"), 0f, 0f, make);
		}

		private static StructureType Torch(string id, string name, string description, Facing head, Facing post) =>
			new StructureType("lights." + id, name, description, b =>
			{
				float tall = b.Number("Tall");
				b.Add(LightsPart.Post, 0f, 0f, 0f, b.Random.Range(4) * 90f, post == Facing.Any ? PostOf(b) : post, new Vector3(1f, tall / LightsParts.PostTop, 1f));
				b.Add(LightsPart.TorchHead, 0f, tall, 0f, b.Random.Range(8) * 45f, head);
			}).Size(1.2f, 1.2f, 4.6f).Budget(3600, 6).Number("Tall", 1.2f, 3.6f, 2.1f, "How high the fire is.");

		private static void FirePit(StructureBuild b)
		{
			int form = b.Whole("Form");
			if (form < 0) form = b.Is("elven", "mediterranean") ? 1 : b.Random.Range(3);
			b.Add(LightsPart.FirePit, 0f, 0f, 0f, b.Random.Range(12) * 30f, new[] { Facing.Any, Facing.Stone, Facing.Metal }[form]);
			int seats = b.Whole("Seats");
			for (int i = 0; i < seats; i++)
			{
				float angle = 360f / seats * i;
				b.Add(LightsPart.LogSeat, Turned(angle + b.Random.Between(-9f, 9f), 1.85f), angle + b.Random.Between(-8f, 8f));
			}
		}

		private static void AddCandles(List<StructureType> list)
		{
			list.Add(new StructureType("lights.candelabrum", "Standing candelabrum", "As tall as a person: wrought branches of candles, or one cup of oil on a bronze stem.", b =>
				b.Add(LightsPart.FloorCandelabrum, 0f, 0f, 0f, 0f, b.Whole("Form") == 0 || b.Whole("Form") < 0 && !b.Is("mediterranean", "desert") ? Facing.Any : Facing.Metal))
				.InPlaceOf("Candelabrum").Size(1f, 0.8f, 2f).Budget(3000, 4).Choice("Form", new[] { "Branches", "Oil tripod" }, -1, "How it is made."));
			list.Add(new StructureType("lights.candlestick", "Candlestick", "For a table or a night stand.", b =>
				b.Add(LightsPart.Candelabrum, 0f, 0f, 0f, b.Random.Between(-20f, 20f), b.Whole("Form") < 0 ? b.Is("ice", "blight", "northern") ? Facing.Bone : b.Random.Pick(Facing.Any, Facing.Metal) : new[] { Facing.Any, Facing.Metal, Facing.Bone }[b.Whole("Form")]))
				.Size(0.6f, 0.6f, 0.8f).Budget(1500, 4).Choice("Form", new[] { "Chamberstick", "Three branches", "Antler" }, -1, "How it is made."));
			list.Add(new StructureType("lights.candles", "Candles", "A crowd of candles in their own wax, on a floor, a sill or an altar.", b =>
				b.Add(LightsPart.Candles, 0f, 0f, 0f, b.Random.Range(12) * 30f, b.Tick("Many") ? Facing.Stone : Facing.Any))
				.Size(0.8f, 0.8f, 0.6f).Budget(2000, 2).Tick("Many", false, "A whole heap of them."));
			list.Add(new StructureType("lights.floating-candles", "Floating candles", "Candles that hang over a hall with nothing to hold them.", b =>
			{
				b.Afloat();
				int groups = b.Whole("Groups");
				for (int i = 0; i < groups; i++) b.Swaying(LightsPart.Candles, Turned(i * 137.5f, groups == 1 ? 0f : 0.75f * (float)Math.Sqrt(i + 0.5f), b.Number("Height") + b.Random.Between(-0.3f, 0.3f)), b.Random.Range(12) * 30f, 2f, null, 0.15f, Facing.Crystal);
			}).In("elven", "temperate", "ice").Size(6f, 6f, 9f).Budget(9000, 3).Whole("Groups", 1, 7, 3, "How many swarms of candles.").Number("Height", 2f, 8f, 3f, "How high over the floor."));
			list.Add(new StructureType("lights.candle-rack", "Candle maker's rack", "Candles hung to harden over a trough of tallow.", b => b.Add(LightsPart.CandleRack, 0f, 0f, 0f))
				.InPlaceOf("CandleRack").Size(1.8f, 0.8f, 1.8f).Budget(4000, 4));
			list.Add(new StructureType("lights.votive-rack", "Votive rack", "Steps of iron with a candle for everybody somebody misses.", b => b.Add(LightsPart.CandleRack, 0f, 0f, 0f, 0f, Facing.Metal))
				.Size(1.5f, 0.8f, 1.4f).Budget(3500, 4));
			list.Add(new StructureType("lights.sconce", "Sconce", "Candles on the wall of a house that can afford them.", b =>
				OnWall(b, LightsPart.Sconce, b.Whole("Form") < 0 ? b.Is("elven", "mediterranean") ? Facing.Marble : b.Is("northern", "steppe", "swamp", "jungle") ? Facing.Timber : Facing.Any : new[] { Facing.Any, Facing.Marble, Facing.Timber }[b.Whole("Form")]))
				.Size(0.7f, 0.6f, 5f).Budget(1500, 4).Choice("Form", new[] { "Iron", "Mirror", "Wood" }, -1, "How it is made.").Number("Height", 1f, 4f, 1.7f, "How high it is on the wall."));
			list.Add(new StructureType("lights.chandelier", "Chandelier", "Light for a whole hall from one hook.", b =>
			{
				int form = b.Whole("Form");
				if (form < 0) form = b.Is("elven") ? 4 : b.Is("mediterranean", "desert") ? 3 : b.Is("ice", "blight", "steppe") ? 2 : b.Random.Range(3);
				float top = b.Number("Height");
				b.Afloat();
				b.Add(LightsPart.Chain, 0f, top, 0f, 0f, Facing.Metal);
				b.Swaying(LightsPart.Chandelier, new Vector3(0f, top - 0.38f, 0f), b.Random.Range(12) * 30f, 1.2f, null, 0.15f, new[] { Facing.Timber, Facing.Metal, Facing.Bone, Facing.Marble, Facing.Crystal }[form], All(b.Number("Scale")));
			}).Size(2.8f, 2.8f, 12.4f).Budget(5000, 5).Choice("Form", new[] { "Cartwheel", "Iron rings", "Antlers", "Gilded", "Crystal" }, -1, "How it is made.").Number("Scale", 0.8f, 1.6f, 1f, "How large.").Number("Height", 2.8f, 12f, 4.2f, "How high the hook is."));
		}

		private static void AddMagic(List<StructureType> list)
		{
			list.Add(new StructureType("lights.glowcaps", "Glowcaps", "Mushrooms that light their own patch of the dark.", b =>
			{
				int patches = b.Whole("Patches");
				for (int i = 0; i < patches; i++) b.Add(LightsPart.Mushrooms, Turned(i * 137.5f, 0.55f * (float)Math.Sqrt(i)), b.Random.Range(24) * 15f, Facing.Any, All(b.Random.Between(0.65f, 1.15f)));
			}).In("swamp", "blight", "elven", "jungle").Size(5f, 5f, 1f).Budget(14000, 5).Whole("Patches", 1, 8, 3, "How many troops of them."));
			list.Add(new StructureType("lights.glowcap-giant", "Giant glowcap", "One cap as wide as a cart wheel over a walker's head, with its young round it.", b =>
			{
				float size = b.Number("Scale");
				b.Add(LightsPart.Mushrooms, 0f, 0f, 0f, b.Random.Range(12) * 30f, Facing.Log, All(size));
				if (b.Chance(0.6f)) b.Add(LightsPart.Mushrooms, Turned(b.Random.Between(0f, 360f), 0.95f * size), 0f, Facing.Any, All(0.8f));
			}).In("swamp", "blight", "elven").Size(4.6f, 4.6f, 5f).Budget(6000, 5).Number("Scale", 0.7f, 1.8f, 1f, "How large."));
			list.Add(new StructureType("lights.glowcap-shelf", "Glowcap shelves", "Shining brackets that grow out of a damp wall.", b => OnWall(b, LightsPart.Mushrooms, Facing.Stone))
				.In("swamp", "blight", "jungle").Size(1.1f, 0.7f, 5f).Budget(1500, 3).Number("Height", 0.6f, 4f, 1.4f, "How high they grow."));
			list.Add(new StructureType("lights.crystals", "Shining crystals", "Crystals that hold light, from a knee-high cluster to a spire taller than any person.", b =>
			{
				float size = b.Number("Scale");
				bool spire = b.Whole("Form") == 1 || b.Whole("Form") < 0 && b.Chance(0.4f);
				b.Add(LightsPart.Crystals, 0f, 0f, 0f, b.Random.Range(12) * 30f, spire ? Facing.Stone : Facing.Any, All(size));
				if (spire) b.Add(LightsPart.Crystals, Turned(b.Random.Between(0f, 360f), 1.05f * size), 0f, Facing.Any, All(size * 0.6f));
			}).In("mountain", "ice", "blight", "elven").Size(4.4f, 4.4f, 5f).Budget(3000, 3).Choice("Form", new[] { "Cluster", "Spire" }, -1, "How they grow.").Number("Scale", 0.5f, 1.5f, 1f, "How large."));
			list.Add(Standing("crystal-lamp", "Crystal lamp", "A crystal in iron claws, on a post or a pillar.", Set(LightsPart.CrystalHead, large: 1f), 2, false).InPlaceOf("CrystalPost"));
			list.Add(new StructureType("lights.wizard-light", "Wizard light", "An orb that stays where it was told to, a ring of runes turning about it.", b =>
			{
				float height = b.Number("Height");
				b.Afloat();
				if (b.Tick("Disc")) b.Add(LightsPart.WizardLight, 0f, 0f, 0f, 0f, Facing.Stone);
				b.Add(LightsPart.WizardLight, 0f, height, 0f);
				b.Turning(LightsPart.WizardLight, new Vector3(0f, height + 0.03f, 0f), 0f, new Vector3(0f, 1f, 0f), 24f, Facing.Metal);
			}).In("elven", "temperate", "ice", "volcanic").Size(1f, 1f, 5f).Budget(2500, 4).Number("Height", 0.8f, 4f, 1.7f, "How high it hovers.").Tick("Disc", true, "The rune disc in the floor under it."));
			list.Add(new StructureType("lights.spirit-bowl", "Spirit bowl", "Cold fire over a bronze bowl.", b => b.Add(LightsPart.SpiritLamp, 0f, 0f, 0f, b.Random.Range(12) * 30f, Facing.Any, All(b.Number("Scale"))))
				.In("blight", "ice", "elven", "swamp").Size(1.2f, 1.2f, 2.2f).Budget(1500, 3).Number("Scale", 0.6f, 1.4f, 1f, "How large."));
			list.Add(new StructureType("lights.wisps", "Will-o'-the-wisps", "Lost lights over wet ground. Don't follow them.", b =>
			{
				b.Afloat();
				int groups = b.Whole("Groups");
				for (int i = 0; i < groups; i++) b.Swaying(LightsPart.SpiritLamp, Turned(i * 137.5f, 1.1f * (float)Math.Sqrt(i), b.Random.Between(-0.35f, 0.4f)), b.Random.Range(12) * 30f, 6f, null, 0.12f, Facing.Crystal);
			}).In("swamp", "blight").Size(6.5f, 6.5f, 2.4f).Budget(4000, 2).Whole("Groups", 1, 6, 2, "How many of them."));
			list.Add(Standing("sun-lens", "Sun lens", "A lens that drinks the day and gives it back after dark.", Set(LightsPart.SunLens, large: 1f), 1, false).In("desert", "mediterranean", "elven").InPlaceOf("SunLens"));
		}

		private static void AddGroups(List<StructureType> list)
		{
			list.Add(new StructureType("lights.garland", "Lantern garland", "Lines of small lanterns from pole to pole over a street or a square.", Garland)
				.Size(24.9f, 12.9f, 4.6f).Budget(60000, 7).Whole("Spans", 1, 6, 3, "Lengths of 4 m in a line.").Whole("Lines", 1, 4, 1, "Lines beside one another, 4 m apart.")
				.Number("Height", 2.6f, 4f, 3.2f, "How high the lines are tied.").Tick("Poles", true, "Poles to hold them. Without, they are tied to houses."));
			list.Add(new StructureType("lights.lantern-tree", "Lantern tree", "A pole with arms all round it and a lantern on every one.", LanternTree)
				.Size(2.2f, 2.2f, 4.8f).Budget(26000, 7).Whole("Tiers", 1, 3, 2, "Rings of arms.").Whole("Arms", 3, 6, 4, "Arms in a ring."));
			list.Add(new StructureType("lights.lantern-arch", "Lantern arch", "Two posts and a beam hung with lanterns, over the way into a street or a market.", LanternArch)
				.Size(5f, 1.2f, 3.6f).Budget(9000, 8).Number("Wide", 2.4f, 4f, 3f, "From post to post.").Whole("Lanterns", 1, 5, 3, "How many hang from the beam."));
			list.Add(new StructureType("lights.lamp-steps", "Lamp steps", "Three steps of stone crowded with little lamps, for a feast or a grave.", LampSteps)
				.Size(2.6f, 1.8f, 1.6f).Budget(12000, 6).Whole("Lamps", 4, 16, 10, "How many burn."));
		}

		private static void Garland(StructureBuild b)
		{
			int spans = b.Whole("Spans"), lines = b.Whole("Lines");
			float height = b.Number("Height");
			Facing post = PostOf(b), make = b.Is("jungle", "elven", "steppe") || b.Chance(0.4f) ? Facing.Bamboo : Facing.Metal;
			if (!b.Tick("Poles")) b.Afloat();
			for (int line = 0; line < lines; line++)
			{
				float z = (line - (lines - 1) * 0.5f) * 4f;
				for (int i = 0; i <= spans; i++)
				{
					float x = (i - spans * 0.5f) * 4f;
					if (b.Tick("Poles")) b.Add(LightsPart.Post, x, 0f, z, b.Random.Range(4) * 90f, post, new Vector3(1f, (height + 0.12f) / LightsParts.PostTop, 1f));
					if (i < spans) b.Add(LightsPart.Garland, x + 2f, height, z, 0f, make);
				}
			}
		}

		private static void LanternTree(StructureBuild b)
		{
			Facing post = PostOf(b), lamp = LanternOf(b);
			int tiers = b.Whole("Tiers"), arms = b.Whole("Arms");
			b.Add(LightsPart.Post, 0f, 0f, 0f, 0f, post, new Vector3(1f, (2.0f + 0.8f * tiers) / LightsParts.PostTop, 1f));
			for (int t = 0; t < tiers; t++)
			{
				for (int i = 0; i < arms; i++)
				{
					using (b.At(0f, 2.55f + 0.8f * t, 0f, 360f / arms * (i + 0.5f * (t & 1)), 1.15f - 0.2f * t))
					{
						b.Add(LightsPart.Arm, 0f, 0f, 0f, 0f, ArmOn(post));
						b.Swaying(LightsPart.Lantern, new Vector3(0f, 0f, 0.52f), 0f, 4f, null, 0.35f, lamp, All(0.85f));
					}
				}
			}
		}

		private static void LanternArch(StructureBuild b)
		{
			float half = b.Number("Wide") * 0.5f;
			Facing post = PostOf(b), lamp = LanternOf(b);
			for (int k = -1; k <= 1; k += 2) b.Add(LightsPart.Post, k * half, 0f, 0f, 0f, post, new Vector3(1f, 1.25f, 1f));
			b.Add(LightsPart.Lintel, 0f, 3f, 0f, 0f, Facing.Any, new Vector3(half + 0.25f, 1f, 1f));
			int count = b.Whole("Lanterns");
			for (int i = 0; i < count; i++)
			{
				float x = ((i + 0.5f) / count - 0.5f) * (half * 2f - 0.3f);
				bool low = (i & 1) == 1;
				if (low) b.Add(LightsPart.Chain, x, 3f, 0f, 0f, Facing.Metal, new Vector3(1f, 0.6f, 1f));
				b.Swaying(LightsPart.Lantern, new Vector3(x, low ? 2.76f : 3f, 0f), 0f, 4f, null, 0.33f, lamp);
			}
		}

		private static void LampSteps(StructureBuild b)
		{
			b.Add(LightsPart.LampSteps, 0f, 0f, 0f);
			int lamps = b.Whole("Lamps");
			Facing make = b.Is("coastal") ? Facing.Coral : b.Is("blight") ? Facing.Bone : b.Is("ice", "mountain") ? Facing.Stone : b.Is("desert", "jungle", "mediterranean") ? Facing.Adobe : Facing.Any;
			for (int i = 0; i < lamps; i++)
			{
				int step = i % 3, row = (lamps + 2 - step) / 3;
				float half = 1f - 0.25f * step, x = row < 2 ? 0f : ((i / 3) / (row - 1f) - 0.5f) * 2f * (half - 0.14f);
				var at = new Vector3(x, 0.22f * (step + 1), 0.55f - 0.32f * step + b.Random.Between(-0.03f, 0.03f));
				if (b.Chance(0.35f)) b.Add(LightsPart.Candles, at, b.Random.Range(12) * 30f, Facing.Any, new Vector3(0.6f, 0.75f, 0.6f));
				else b.Add(LightsPart.OilLamp, at, b.Random.Between(-40f, 40f), make, All(0.75f));
			}
		}
	}
}
