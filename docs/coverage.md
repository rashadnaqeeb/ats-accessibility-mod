# Coverage: every game view and who covers it

Kept by the orchestrator. One line per popup class or other view of the game, with the thread that owns it and its state. From K1's survey of 2026-12-07. A view is covered when a `PopupScreen<T>` or `ViewScreen<T>` is registered for it (see `docs/screens.md`). The parity review (R1) checks this list against the game's classes at the end.

States: done (tested in the game), untested (registered, not yet tested), open (nothing yet).

## Popups, settlement

- AltarPanel: S5, done
- BlackMarketPopup: S5, done
- PerkCrafterPopup (cornerstone forge): S5, done
- SealPanel: S6, done
- TraderAssaultPopup: S5, done
- TraderAssaultResultPopup: S5, done
- TraderPanel: S5, done
- SaveIOErrorPopup: K1, untested
- OrderPickPopup: S4, done
- OrdersPopup: S4, done
- ResolvePopup: dead in the game (no object of the class in the scene or in resources, checked live by T1), no screen
- GameResultPopup: S4, done
- RewardsPackPopup: S4, done
- TradeRoutesPopup: S5, done
- MetaLevelUpPopup: W2, done
- NewcomersPopup: S4, done
- ReputationRewardsPopup (blueprints): S4, done
- RewardPickPopup (cornerstones): S4, done
- WildcardPopup: S4, done
- ConsumptionPopup: S5, done
- CornerstonesLimitPickPopup: S4, done
- PaymentsPopup: S5, done
- RecipesPopup: S5, done
- GameMenuPopup: K1, done
- TrendsPopup: S5, done

## Popups, world map

- GenderPickPopup: W2, done
- HomePopup (the conversation with the Queen's hand): W2, done
- CycleEffectsPickPopup, with the ModifiersRewardsPopup controller that drives it: W1, done
- WorldMenuPopup: K1, done
- DevPasswordPopup: K1, untested
- ExperimentalLandingPopup: K1, untested
- CustomGameLayoutsPopup: W2, done
- CustomGamePopup: W2, done
- SeasonalEffectsPickPopup: W1, done
- GamesHistoryPopup: W2, done
- ModifierPickPopup: W1, done
- WorldEventPopup: W1, done
- WorldEventRewardsPopup: W1, done
- CapitalUpgradePopup: W2, done
- DailyChallengePopup: W2, done
- IronmanContractPopup: W2, done
- IronmanResultPopup: W2, done
- IronmanUpgradePopup: W2, done
- WorldCycleEndPopup: W1, done
- MetaRewardsPopup: W2, done

## Popups, both scenes

- GoalsPopup (deeds): W2, done
- WikiPopup (encyclopedia): E2, open
- OptionsPopup: K1, done
- DecisionPopup: K1, done
- TwitchErrorPopup: K1, untested

## Popups, main menu

- ProfilesPopup: W2, done
- VotingPopup: K1, untested
- RoadmapPopup: K1, done
- UpdatesPopup: K1, done
- EarlyAccessPopup: K1, untested
- EarlyAccessEventPopup: K1, untested
- DemoAdPopup: K1, untested
- DLCLandingPopup: K1, done
- DLCDowngradePopup: K1, untested
- DemoLandingPopup: K1, done
- SaveCorruptionPopup: K1, untested
- SaveUpgradeDecisionPopup: K1, untested
- GameSaveSupportPopup: K1, untested (has a hold button)
- MetaSaveSupportPopup: K1, done
- WorldSaveSupportPopup: K1, untested
- CapitalSaveSupportPopup: K1, untested

## Other views

- Main menu canvas: K1, done
- KeyBindingPrompt: K1, done
- ReportController (feedback form): K1, done
- Credits scene: K1, done
- ErrorPopup (not a Popup): K1, untested
- Preview panels (27 concrete classes, all through `PreviewPanel.currentPreview`, one up at a time). Split by S1, 2026-12-07:
  - BuildingPanel (abstract base: header, move, sleep, previous and next, construction, workers, upgrades, effects): S1, done
  - ProductionBuildingPanel (abstract: tabs, stats): S1, done
  - WorkshopPanel: S1, done
  - CampPanel: S1, done
  - FarmPanel: S1, done
  - GathererHutPanel: S1, done
  - CollectorPanel: S1, untested (no building uses it)
  - MinePanel: S1, done, recipes untested (no ore on the test map)
  - BlightPostPanel, with the shared BlightFuelPanel section: S1, done
  - SimplePanel (roads, farm fields, spawners, and trading post, black market, seal and altar under construction): S1, done
  - DecorationPanel: S1, done
  - ExtractorPanel: S1, done
  - RainCatcherPanel: S1, done
  - HearthPanel: S6, done
  - RelicPanel (glade events): S6, done
  - PortPanel: S6, done
  - StoragePanel: S7, done
  - ShrinePanel: S7, done
  - InstitutionPanel: S7, done
  - HousePanel: S7, done
  - PoroPanel: S7, done
  - HydrantPanel (adds S1's shared BlightFuelPanel section): S7, done
  - FishingHutPanel (adds BaitPanel and NearbyLakesPanel to S1's sections): S7, done
  - VillagerPanel: S2, done
  - AutomatonPanel: S2, untested
  - DepositPanel: S2, done
  - OrePanel: S2, untested (no ore on the test map)
  - SpringPanel: S2, done
  - LakePanel: S2, done
- EmbarkScreen with BuildingsPickScreen and TownNamePanel: W1, done
- Shared widgets that take over the pointer (GoodsMenu, IngredientsMenu, every RadialMenu, GoodSlider, SimpleStorageGoodSlotTooltip, BuildingsSmallListTooltip), in `src/Screens/Common/PickerScreens.cs`: K1, done. BuildingsListTooltip is never used by the game.
- TutorialTooltip and the tutorial overlays: E2, open
- Intro scene: E2, open
- Ironman end cutscene: W2, done
- CapitalHUD (the capital itself: level, experience, buttons for upgrades, deeds, home and history; a world-scene view, not a popup): W2, done
- LoadingScreen: no screen by design; all screens are suspended while it is up
- Settlement HUD (six stops) and the quick readouts: S3, done
- World map HUD: W1, done

S6 and S7 do not register screens for building panels: they register sections for their panel class through S1's seam (`docs/buildings.md`).
