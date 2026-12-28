using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>What the Dungeons page works out and says: the search, the kits' shares, whose land it is, for whom it is made, and the order of the setup.</summary>
	public class DungeonPageLogicTests
	{
		private static readonly SpaceForm[] Built = { SpaceForm.Built }, Open = { SpaceForm.Open };

		private static BiomeSuite Swamp => BiomeSuites.Find("Swamp");
		private static BiomeSuite Desert => BiomeSuites.Find("Desert");

		// ── Finding a land ────────────────────────────────────────────

		[Test]
		public void TheSearch_FindsALandByItsNameFirst_ThenByWhatIsInIt()
		{
			Assert.AreEqual(BiomeSuites.All.Count, DungeonKitBook.Find("  ").Count);
			List<BiomeSuite> found = DungeonKitBook.Find("swamp");
			StringAssert.Contains("Swamp", found[0].Biome);
			CollectionAssert.Contains(found, Swamp);
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				Assert.AreEqual(suite.Biome, DungeonKitBook.Find(DungeonKitBook.Spaced(suite.Biome)).First(one => DungeonKitBook.Spaced(one.Biome).Length == DungeonKitBook.Spaced(suite.Biome).Length).Biome);
				CollectionAssert.Contains(DungeonKitBook.Find(suite.Presets[0].Name), suite, suite.Presets[0].Name);
				CollectionAssert.Contains(DungeonKitBook.Find(suite.Recipes[0].Title), suite, suite.Recipes[0].Title);
			}
			Assert.AreEqual(0, DungeonKitBook.Find("nothing is called this").Count);
		}

		[Test]
		public void Notes_NameKitsAsPeopleDo()
		{
			foreach (KitRecipe recipe in BiomeSuites.Recipes())
			{
				string plain = DungeonKitBook.Plain($"There was no room for {recipe.Address}, so {recipe.Address} is smaller.");
				Assert.AreEqual($"There was no room for \"{recipe.Title}\", so \"{recipe.Title}\" is smaller.", plain);
			}
			Assert.AreEqual("Nothing to change here.", DungeonKitBook.Plain("Nothing to change here."));
		}

		[Test]
		public void WhoLivesInAReadyMadeDungeon_ReadsAsASentence()
		{
			var preset = new SuitePreset { Races = new List<string> { "hill giant", "orc" }, Boss = "elder giant" };
			preset.Settings.Fits = 0f;
			Assert.AreEqual(". Hill Giant, Orc, boss: Elder Giant.", DungeonKitBook.Living(preset));
			preset.Races.Clear();
			preset.Boss = null;
			Assert.AreEqual(".", DungeonKitBook.Living(preset));
		}

		// ── The mix ───────────────────────────────────────────────────

		[Test]
		public void Shares_AddUpToAHundred()
		{
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				foreach (SuitePreset preset in suite.Presets)
				{
					Assert.AreEqual(100, DungeonMixRules.Percent(preset.MakeSettings().Mix).Sum(), preset.Name);
				}
			}
			Assert.AreEqual(0, DungeonMixRules.Percent(null).Length);
			var none = new DungeonMix { Kits = new List<DungeonMixKit> { new DungeonMixKit { Kit = "a", Share = 0f } } };
			Assert.AreEqual(0, DungeonMixRules.Percent(none)[0]);
		}

		[Test]
		public void KitsCanBeAdded_UntilThereIsNoRoomForAnother()
		{
			var settings = new DungeonSettings();
			for (int i = 0; i < DungeonMix.MostKits; i++)
			{
				Assert.IsNull(DungeonMixRules.Add(settings, "kit" + i, Built));
			}
			Assert.AreEqual(1f, settings.Mix.Kits[0].Share);
			Assert.Greater(settings.Mix.Changes, 0, "more than one kit is seen on the way");
			StringAssert.Contains(DungeonMix.MostKits.ToString(), DungeonMixRules.Add(settings, "one more", Built));
			Assert.AreEqual(DungeonMix.MostKits, settings.Mix.Kits.Count);
			while (settings.Mix.Kits.Count > 1)
			{
				DungeonMixRules.Remove(settings.Mix, 0);
			}
			Assert.AreEqual(0, settings.Mix.Changes);
		}

		[Test]
		public void AKitsLastKindOfRoom_CannotBeTakenAway()
		{
			var kit = new DungeonMixKit { Kit = "a", Share = 1f, Forms = new List<SpaceForm> { SpaceForm.Built } };
			DungeonMixRules.SetForm(kit, SpaceForm.Cave, true);
			DungeonMixRules.SetForm(kit, SpaceForm.Built, false);
			DungeonMixRules.SetForm(kit, SpaceForm.Cave, false);
			CollectionAssert.AreEqual(new[] { SpaceForm.Cave }, kit.Forms);
		}

		[Test]
		public void WhatAMixCannotDo_IsSaid()
		{
			var settings = new DungeonSettings { SecretRooms = 0 };
			Assert.IsEmpty(DungeonMixRules.Problems(settings), "a dungeon without kits has nothing wrong with them");
			DungeonMixRules.Add(settings, Swamp.Recipes[0].Address, Open);
			StringAssert.Contains("roof", string.Join(" ", DungeonMixRules.Problems(settings)));
			settings.Mix.Kits[0].Forms = new List<SpaceForm>(Built);
			Assert.IsEmpty(DungeonMixRules.Problems(settings));
			settings.Mix.Kits[0].Where = MixPlace.Secret;
			string words = string.Join(" ", DungeonMixRules.Problems(settings));
			StringAssert.Contains("hidden rooms only", words);
			StringAssert.Contains("there are none", words);
			settings.Mix.Kits[0].Share = 0f;
			StringAssert.Contains("nothing is left", string.Join(" ", DungeonMixRules.Problems(settings)));
		}

		[Test]
		public void NoReadyMadeDungeon_AsksForWhatItCannotHave()
		{
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				foreach (SuitePreset preset in suite.Presets)
				{
					Assert.IsEmpty(DungeonMixRules.Problems(preset.MakeSettings()), $"{suite.Biome}, {preset.Name}");
				}
			}
		}

		// ── Whose land it is ──────────────────────────────────────────

		[Test]
		public void ADungeonOfItsEntrancesLand_IsNotRemarkedOn_AndAnotherIsWithoutBeingRefused()
		{
			DungeonSettings swamp = Swamp.Presets[0].MakeSettings();
			CollectionAssert.Contains(DungeonLands.Of(swamp), "Swamp");
			Assert.IsNull(DungeonLands.Other(swamp, "Swamp"));
			string words = DungeonLands.Other(swamp, "Desert");
			StringAssert.Contains("Swamp", words);
			StringAssert.Contains("Desert", words);
			StringAssert.Contains("You can leave it so", words);
			Assert.IsNull(DungeonLands.Other(new DungeonSettings(), "Desert"), "a dungeon with no kits is of no land");
			Assert.IsNull(DungeonLands.Other(swamp, null), "nobody knows what land the entrance is in");
			Assert.AreEqual("Swamp, because the entrance stands in the Swamp.", DungeonLands.Why("Swamp", true));
		}

		// ── For whom it is made ───────────────────────────────────────

		[Test]
		public void ADungeonMadeForSomebody_HasRoomForThem_AndTheUsualSizeComesBack()
		{
			var settings = new DungeonSettings();
			DungeonGuest person = DungeonSizes.Of("Human", "Humanoid", 1.8f, 1.08f), giant = DungeonSizes.Of("Hill Giant", "Giant", 5.5f, 1.08f), dragon = DungeonSizes.Of("Dragon", "Draconic", 3.5f, 1f);
			Assert.AreEqual(dragon.Height, dragon.Width, "a dragon is as wide as it is tall");
			DungeonSizes.Fit(settings, person);
			Assert.IsFalse(DungeonSizes.IsResized(settings));
			foreach (DungeonGuest guest in new[] { giant, dragon })
			{
				DungeonSizes.Fit(settings, guest);
				Assert.IsTrue(DungeonSizes.IsResized(settings));
				Assert.GreaterOrEqual(DungeonScale.Of(settings), DungeonScale.For(guest.Height, guest.Width) - 0.001f, guest.Name);
				StringAssert.Contains("times the usual size", DungeonSizes.Words(settings, default));
			}
			DungeonSizes.Fit(settings, default);
			Assert.IsFalse(DungeonSizes.IsResized(settings));
			StringAssert.Contains("the usual size", DungeonSizes.Words(settings, default));
		}

		[Test]
		public void WhoNeedsTheMostRoom_IsNotAlwaysTheTallest()
		{
			var tall = new DungeonGuest("Tall", 4f, 1f);
			var wide = new DungeonGuest("Wide", 3.6f, 3.6f);
			Assert.AreEqual("Wide", DungeonSizes.Biggest(new[] { tall, wide }).Name);
			Assert.IsFalse(DungeonSizes.Biggest(new DungeonGuest[0]).Known);
		}

		[Test]
		public void WhoDoesNotFit_IsNamed()
		{
			var settings = new DungeonSettings();
			DungeonPlan plan = DungeonGenerator.Generate(settings, 7);
			var person = new DungeonGuest("Human", 1.9f);
			var giant = new DungeonGuest("Hill Giant", 6f);
			Assert.IsEmpty(DungeonSizes.Problems(plan, new[] { person }, person));
			List<(string words, bool wrong)> problems = DungeonSizes.Problems(plan, new[] { person, giant, giant }, new DungeonGuest("Old Wyrm", 40f, 40f));
			Assert.AreEqual(2, problems.Count, "each once");
			StringAssert.StartsWith("Hill Giant, 6 m", problems[0].words);
			StringAssert.StartsWith("Old Wyrm, 40 m", problems[1].words);
			Assert.IsTrue(problems[1].wrong);
			DungeonSizes.FitAll(settings, new[] { person, giant }, default);
			Assert.IsEmpty(DungeonSizes.Problems(DungeonGenerator.Generate(settings, 7), new[] { person, giant }, default));
		}

		// ── Setting up ────────────────────────────────────────────────

		private static DungeonSetupStep Step(string name, HashSet<string> made, List<string> order, bool optional = false, bool works = true) => new DungeonSetupStep
		{
			Name = name,
			Optional = optional,
			Look = () => new DungeonSetupState(made.Contains(name), made.Contains(name) ? "There." : "Missing."),
			Do = (progress, notes) =>
			{
				if (!progress("working", 0.5f))
				{
					return null;
				}
				order.Add(name);
				if (works)
				{
					made.Add(name);
				}
				return null;
			},
		};

		[Test]
		public void SettingUp_MakesWhatIsMissing_InOrder_AndNotWhatMayBeLeftOut()
		{
			var made = new HashSet<string> { "One" };
			var order = new List<string>();
			var setup = new DungeonSetup(new[] { Step("One", made, order), Step("Two", made, order), Step("Three", made, order), Step("Extra", made, order, true) });
			Assert.AreEqual(1, setup.Next());
			Assert.IsNull(setup.WhyNot(1));
			StringAssert.Contains("two", setup.WhyNot(2));
			Assert.IsNull(setup.WhyNot(3), "what can be left out can be made at any time");
			float last = 0f;
			Assert.IsNull(setup.MakeAll((words, done) =>
			{
				Assert.GreaterOrEqual(done, last);
				last = done;
				return true;
			}, new List<string>()));
			CollectionAssert.AreEqual(new[] { "Two", "Three" }, order);
		}

		[Test]
		public void SettingUp_StopsAtWhatFails_OrWhenToldTo()
		{
			var made = new HashSet<string>();
			var order = new List<string>();
			var setup = new DungeonSetup(new[] { Step("One", made, order, works: false), Step("Two", made, order) });
			StringAssert.StartsWith("One: ", setup.MakeAll((words, done) => true, new List<string>()));
			CollectionAssert.AreEqual(new[] { "One" }, order);
			StringAssert.Contains("Stopped", setup.Make(0, (words, done) => false, new List<string>()));
			setup = new DungeonSetup(new[] { new DungeonSetupStep { Name = "Art", ByHand = "Press the other button.", Look = () => new DungeonSetupState(false, "Missing.") } });
			Assert.AreEqual("Press the other button.", setup.WhyNot(0));
		}

		// ── Ways of laying it out, and sizes ──────────────────────────

		[Test]
		public void EveryWayOfLayingOut_HasAName_ALine_AndADrawing()
		{
			CollectionAssert.AreEquivalent(Enum.GetValues(typeof(DungeonStyle)).Cast<DungeonStyle>().Where(style => style != DungeonStyle.Any), DungeonStyles.All);
			Assert.AreEqual(DungeonStyles.All.Count, DungeonStyles.All.Select(DungeonStyles.Words).Distinct().Count());
			foreach (DungeonStyle style in DungeonStyles.All)
			{
				Assert.LessOrEqual(DungeonStyles.Words(style).Length, 38, "it has to fit a tile");
				StringAssert.EndsWith(".", DungeonStyles.About(style));
				RoomDraft plan = DungeonStyles.Plan(style);
				Assert.Greater(plan.Columns * plan.Rows, 40, style.ToString());
			}
		}

		[Test]
		public void ALargerDungeon_HasMoreOfEverything_AndCanBeMade()
		{
			foreach (string biome in new[] { "Swamp", "Desert", "Castle", "Cave" })
			{
				foreach (SuitePreset preset in BiomeSuites.Find(biome).Presets)
				{
					int before = 0;
					foreach (DungeonSize size in new[] { DungeonSize.Small, DungeonSize.Normal, DungeonSize.Large })
					{
						DungeonWish wish = DungeonWish.Of(biome, preset);
						Assert.AreEqual((preset.Settings.Style, preset.Size), (wish.Style, wish.Size));
						wish.Size = size;
						DungeonSettings s = wish.Settings(), clamped = s.Clamped();
						Assert.Greater(s.MainRooms + s.SideRooms, before, preset.Name);
						before = s.MainRooms + s.SideRooms;
						Assert.AreEqual((s.MainRooms, s.SideRooms, s.Floors, s.LockedDoors, s.MiniBosses), (clamped.MainRooms, clamped.SideRooms, clamped.Floors, clamped.LockedDoors, clamped.MiniBosses), "it asks for what there can be");
						Assert.IsNotNull(DungeonGenerator.Generate(s, 5), preset.Name);
						if (size == preset.Size)
						{
							Assert.AreEqual(preset.Settings.MainRooms, s.MainRooms);
						}
					}
				}
			}
		}

		// ── Rooms: drawing them ───────────────────────────────────────

		private static RoomPreset Parsed(RoomDraft draft)
		{
			Assert.IsTrue(RoomPreset.TryParse(draft.Write(), out RoomPreset preset, out string why), why + "\n" + draft.Write());
			return preset;
		}

		[Test]
		public void EveryRoomOfTheGame_CanBePutOnTheTable_AndIsTheSameAfterwards()
		{
			Assert.Greater(RoomLibrary.Shared.All.Count, 0);
			foreach (RoomPreset room in RoomLibrary.Shared.All)
			{
				Assert.AreEqual(room.Write(), Parsed(RoomDraft.Read(room.Write())).Write(), room.Id);
			}
		}

		[Test]
		public void FourQuarterTurns_AndTwoMirrors_BringARoomBack()
		{
			foreach (RoomPreset room in RoomLibrary.Shared.All)
			{
				RoomDraft draft = RoomDraft.Read(room.Write());
				for (int i = 0; i < 4; i++)
				{
					draft.TurnRight();
					Parsed(draft);
				}
				Assert.AreEqual(room.Write(), Parsed(draft).Write(), room.Id);
				draft.Mirror();
				Parsed(draft);
				draft.Mirror();
				Assert.AreEqual(room.Write(), Parsed(draft).Write(), room.Id);
			}
		}

		private static string Use(RoomDraft room, RoomTool tool, int column, int row, int level = 0, int side = 0, float x = 0.5f, float y = 0.5f)
			=> new RoomBrush { Tool = tool, Side = side }.Use(room, level, column, row, x, y, true, out _, out _);

		[Test]
		public void ARoomDrawnWithEveryTool_CanBeUsed()
		{
			RoomDraft room = RoomDraft.Plain(9, 8);
			Assert.AreEqual(2, Parsed(room).Levels);
			Assert.IsNull(Use(room, RoomTool.Raised1, 4, 3));
			Assert.IsNull(Use(room, RoomTool.Raised2, 5, 3));
			Assert.IsNull(Use(room, RoomTool.Step, 6, 3, side: 3));
			Assert.IsNull(Use(room, RoomTool.Water, 2, 2));
			Assert.IsNull(Use(room, RoomTool.Rubble, 2, 3));
			Assert.IsNull(Use(room, RoomTool.Pier, 3, 5));
			Assert.IsNull(Use(room, RoomTool.LowWall, 6, 5, x: 0.5f, y: 0.05f));
			Assert.IsNull(Use(room, RoomTool.Landmark, 4, 1, side: 2));
			Assert.IsNull(Use(room, RoomTool.Mark, 4, 5));
			Assert.IsNull(Use(room, RoomTool.Door, 4, 7));
			RoomPreset made = Parsed(room);
			RoomLayout layout = made.Lay(0, 0, 0);
			Assert.AreEqual((1, 1, 1, 1), (layout.Piers.Count, layout.Lows.Count, layout.Landmarks.Count, layout.Marks.Count));
			// A round corner is put where the outermost cell of a corner is.
			room = RoomDraft.Plain(9, 8);
			Assert.IsNull(Use(room, RoomTool.Floor, 0, 0));
			Assert.IsNull(Use(room, RoomTool.Round3, 0, 0));
			Assert.IsNull(Use(room, RoomTool.Floor, 8, 7));
			Assert.IsNull(Use(room, RoomTool.Round2, 8, 7));
			Assert.AreEqual(2, Parsed(room).Lay(0, 0, 0).Arcs.Count);
			// Half of one is none: the rest becomes plain floor.
			Assert.IsNull(Use(room, RoomTool.Floor, 1, 0));
			Assert.AreEqual(1, Parsed(room).Lay(0, 0, 0).Arcs.Count);
		}

		[Test]
		public void AStair_BringsTheFloorsAtItsEnds_AndGoesWithEitherOfItsCells()
		{
			RoomDraft room = RoomDraft.Plain(8, 7);
			Assert.IsNull(Use(room, RoomTool.Stair, 3, 3, side: 1));
			Assert.AreEqual('>', room[0, 3, 3]);
			Assert.AreEqual('>', room[0, 4, 3]);
			Assert.IsTrue(RoomDraft.IsFloor(room[1, 5, 3]));
			Assert.AreEqual(1, Parsed(room).Lay(0, 0, 0).Stairs.Count);
			Assert.IsNull(Use(room, RoomTool.Floor, 4, 3));
			Assert.IsFalse(RoomDraft.IsFlight(room[0, 3, 3]));
			// At the edge the room grows for it.
			Assert.IsNull(Use(room, RoomTool.Stair, 7, 5, side: 1));
			Assert.AreEqual(10, room.Columns);
		}

		[Test]
		public void DrawingBesideTheMap_MakesItLarger_UpToTheMost()
		{
			RoomDraft room = RoomDraft.Plain(5, 5);
			var brush = new RoomBrush { Tool = RoomTool.Floor };
			Assert.IsNull(brush.Use(room, 0, -1, 2, 0.5f, 0.5f, true, out int right, out int down));
			Assert.AreEqual((1, 0, 6, '.', ':'), (right, down, room.Columns, room[0, 0, 2], room[1, 0, 2]), "the room is open over the new cell as beside it");
			room = RoomDraft.Plain(RoomPreset.MostCells, 5);
			Assert.IsNotNull(Use(room, RoomTool.Floor, -1, 2));
			Assert.AreEqual(RoomPreset.MostCells, room.Columns);
			Assert.IsNotNull(Use(RoomDraft.Plain(5, 5), RoomTool.Pier, 9, 9), "nothing stands on no floor");
		}

		[Test]
		public void TakingAway_TakesWhatStandsThereFirst()
		{
			RoomDraft room = RoomDraft.Plain(6, 6);
			Use(room, RoomTool.Landmark, 3, 3);
			Use(room, RoomTool.Erase, 3, 3);
			Assert.AreEqual((0, '.'), (room.Things.Count, room[0, 3, 3]));
			Use(room, RoomTool.Erase, 3, 3);
			Assert.AreEqual((' ', ' '), (room[0, 3, 3], room[1, 3, 3]));
		}

		[Test]
		public void LinesAndLevels_CanBeAddedTakenOutAndStretched()
		{
			RoomDraft room = RoomDraft.Plain(6, 6);
			Use(room, RoomTool.Landmark, 4, 3);
			room.SetStretch(true, 3, 2);
			Assert.AreEqual(2, Parsed(room).MostX);
			room.Double(true, 2);
			Assert.AreEqual((7, 5, 2), (room.Columns, room.Things[0].Column, room.StretchOf(true, 4)));
			Parsed(room);
			room.Remove(true, 4);
			Assert.AreEqual((6, 4, 0), (room.Columns, room.Things[0].Column, Parsed(room).MostX));
			room.AddLevel();
			Assert.AreEqual(3, Parsed(room).Levels);
			room.RemoveLevel(2);
			Assert.AreEqual(2, Parsed(room).Levels);
		}

		[Test]
		public void WhatIsWrong_IsFoundOnTheMap_AndSaidWithoutTheRoomsName()
		{
			Assert.IsTrue(RoomBook.TryPlace("My room: level 1, column 12, row 3: a flight climbs into nothing.", out int level, out int column, out int row));
			Assert.AreEqual((1, 12, 3), (level, column, row));
			Assert.IsFalse(RoomBook.TryPlace("it has no name", out _, out _, out _));
			Assert.AreEqual("Level 1 has no map.", RoomBook.Sentence("My room: level 1 has no map.", "My room"));
		}

		[Test]
		public void ABarredWindow_IsOnTheMap_AndSaysWhatItIs()
		{
			DungeonPlan plan = RoomSolid.Plan(RoomLibrary.Shared.All[0], RoomLibrary.Shared.All[0].Forms[0], "Any kit");
			Cell at = plan.AllCells().First(c => plan[c].Use == CellUse.Floor && plan[c].Cut == CellCut.None && plan[c][0] == EdgeKind.Wall);
			plan.SetEdge(at, 0, EdgeKind.Window);
			var map = new DungeonMapModel(plan);
			Assert.AreEqual(1, map.Floors[at.Y].Lines.Count(line => line.Kind == EdgeKind.Window));
			StringAssert.StartsWith("Barred window", map.DoorWords(at, 0));
		}

		// ── Rooms: which a dungeon uses ───────────────────────────────

		private static string Room(string name)
		{
			RoomDraft room = RoomDraft.Plain();
			room.Name = name;
			return room.Write();
		}

		[Test]
		public void WhatADungeonSaysOfARoom_IsWhatItsLibraryDoes()
		{
			RoomPreset known = RoomLibrary.Shared.All[0];
			var settings = new DungeonSettings();
			Assert.AreEqual(1f, RoomBook.Times(settings, known.Id));
			RoomBook.SetTimes(settings, known.Id, 0f);
			Assert.AreEqual((0f, 0f), (RoomBook.Times(settings, known.Id), RoomLibrary.Shared.With(settings.OwnRooms).Get(known.Id).Weight));
			RoomBook.SetTimes(settings, known.Id, RoomBook.More);
			Assert.AreEqual(1, settings.OwnRooms.Count);
			Assert.AreEqual(known.Weight * RoomBook.More, RoomLibrary.Shared.With(settings.OwnRooms).Get(known.Id).Weight, 0.001f);
			// A room of its own goes before what is said of it, whichever came first.
			RoomBook.SetTimes(settings, "My hall", RoomBook.More);
			RoomBook.Give(settings, Room("My hall"));
			RoomLibrary own = RoomLibrary.Shared.With(settings.OwnRooms);
			CollectionAssert.IsEmpty(own.Problems);
			Assert.AreEqual(RoomBook.More, own.Get("My hall").Weight, 0.001f);
			RoomBook.SetTimes(settings, known.Id, 1f);
			RoomBook.Take(settings.OwnRooms, "my hall");
			CollectionAssert.IsEmpty(settings.OwnRooms);
		}

		[Test]
		public void TheProjectsRooms_GoIntoADungeonBeingMade_AndNotOverItsOwn()
		{
			var settings = new DungeonSettings();
			string own = Room("My hall") + "land Altar 3,3 s 1\n";
			RoomBook.Give(settings, own);
			RoomBook.GiveAll(settings, new[] { Room("My hall"), Room("My stair") });
			Assert.AreEqual(2, settings.OwnRooms.Count);
			Assert.AreEqual(own, RoomBook.Own(settings, "My hall"));
			List<RoomEntry> all = RoomBook.List(settings, new[] { Room("My hall"), Room("My stair"), Room("A later one") });
			Assert.AreEqual((RoomSource.Dungeon, RoomSource.Project, RoomSource.Project), (all[0].Source, all[1].Source, all[2].Source));
			Assert.AreEqual((true, true, false), (all[0].Known, all[1].Known, all[2].Known));
			Assert.AreEqual(3 + RoomLibrary.Shared.All.Count, all.Count);
			Assert.IsTrue(all.All(room => room.Problem == null));
			Assert.AreEqual(3, RoomBook.Find(all, null, null, "my hall").Count + RoomBook.Find(all, null, null, "later").Count + RoomBook.Find(all, null, null, "my stair").Count);
			Assert.IsTrue(RoomBook.Find(all, RoomRole.Boss, null, null).All(room => room.Draft.Roles.Contains(RoomRole.Boss)));
			Assert.AreEqual("My hall 2", RoomBook.Free("My hall", all.Select(room => room.Name)));
		}

		[Test]
		public void EveryRoom_CanBeStoodUpByItself_AndDrawn()
		{
			foreach (RoomPreset room in RoomLibrary.Shared.All)
			{
				foreach (SpaceForm form in room.Forms)
				{
					DungeonPlan plan = RoomSolid.Plan(room, form, "Any kit");
					var map = new DungeonMapModel(plan);
					Assert.Greater(map.Floors.Sum(floor => floor.Strips.Count), 0, room.Id);
					Assert.IsFalse(plan.AllCells().Any(c => plan[c][0] == EdgeKind.Undecided), room.Id);
					Assert.IsNotNull(DungeonPlanCodec.Read(DungeonPlanCodec.Write(plan)), room.Id);
				}
			}
		}

		[Test]
		public void MadeForSomebody_SaysForWhom_AndKnowsWhoIsNot()
		{
			DungeonGuest person = new DungeonGuest("Person", 1.8f), ogre = new DungeonGuest("Ogre", 4f), wyrm = new DungeonGuest("Wyrm", 4.6f, 4.6f);
			var settings = new DungeonSettings();
			Assert.AreEqual((true, false, false), (DungeonSizes.IsFor(settings, person), DungeonSizes.IsFor(settings, ogre), DungeonSizes.IsForBoss(settings, wyrm)));
			Assert.IsTrue(DungeonSizes.IsFor(settings, default), "nobody needs no room");
			StringAssert.StartsWith("Made for everybody up to ", DungeonSizes.ForWhom(settings));
			DungeonSizes.FitAll(settings, new List<DungeonGuest> { person, ogre }, wyrm);
			Assert.AreEqual((true, true, false, true), (DungeonSizes.IsFor(settings, person), DungeonSizes.IsFor(settings, ogre), DungeonSizes.IsFor(settings, wyrm), DungeonSizes.IsForBoss(settings, wyrm)));
			StringAssert.StartsWith("Made for everybody up to 4 m. The boss's room holds one of ", DungeonSizes.ForWhom(settings));
			// Larger than any room that can be asked for: whether some room holds it has to be looked at.
			DungeonGuest vast = new DungeonGuest("Vast Wyrm", 9f, 9f);
			DungeonSizes.FitBoss(settings, vast);
			Assert.AreEqual((DungeonScale.TallestBoss, false), (settings.BossFits, DungeonSizes.IsForBoss(settings, vast)));
		}
	}
}
