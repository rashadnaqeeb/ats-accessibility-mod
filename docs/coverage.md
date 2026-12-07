# Coverage: every game view and who covers it

Kept by the orchestrator. One line per popup class or other view of the game, with the thread that owns it and its state. From K1's survey of 2026-12-07. A view is covered when a `PopupScreen<T>` or `ViewScreen<T>` is registered for it (see `docs/screens.md`). The parity review (R1) checks this list against the game's classes at the end.

States: done (tested in the game), untested (registered, not yet tested), open (nothing yet).

## Popups, settlement

- AltarPanel: S5, open
- BlackMarketPopup: S5, open
- PerkCrafterPopup (cornerstone forge): S5, open
- SealPanel: S6, open
- TraderAssaultPopup: S5, open
- TraderAssaultResultPopup: S5, open
- TraderPanel: S5, open
- SaveIOErrorPopup: K1, untested
- OrderPickPopup: S4, done
- OrdersPopup: S4, done
- ResolvePopup: S5, open
- GameResultPopup: S4, done
- RewardsPackPopup: S4, done
- TradeRoutesPopup: S5, open
- MetaLevelUpPopup: W2, open
- NewcomersPopup: S4, done
- ReputationRewardsPopup (blueprints): S4, done
- RewardPickPopup (cornerstones): S4, done
- WildcardPopup: S4, done
- ConsumptionPopup: S5, open
- CornerstonesLimitPickPopup: S4, done
- PaymentsPopup: S5, open
- RecipesPopup: S5, open
- GameMenuPopup: K1, done
- TrendsPopup: S5, open

## Popups, world map

- GenderPickPopup: W2, open
- HomePopup (capital): W2, open
- CycleEffectsPickPopup, with the ModifiersRewardsPopup controller that drives it: W1, open
- WorldMenuPopup: K1, done
- DevPasswordPopup: K1, untested
- ExperimentalLandingPopup: K1, untested
- CustomGameLayoutsPopup: W2, open
- CustomGamePopup: W2, open
- SeasonalEffectsPickPopup: W1, open
- GamesHistoryPopup: W2, open
- ModifierPickPopup: W1, open
- WorldEventPopup: W1, open
- WorldEventRewardsPopup: W1, open
- CapitalUpgradePopup: W2, open
- DailyChallengePopup: W2, open
- IronmanContractPopup: W2, open
- IronmanResultPopup: W2, open
- IronmanUpgradePopup: W2, open
- WorldCycleEndPopup: W1, open
- MetaRewardsPopup: W2, open

## Popups, both scenes

- GoalsPopup (deeds): W2, open
- WikiPopup (encyclopedia): E2, open
- OptionsPopup: K1, done
- DecisionPopup: K1, done
- TwitchErrorPopup: K1, untested

## Popups, main menu

- ProfilesPopup: W2, open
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
  - BuildingPanel (abstract base: header, move, sleep, previous and next, construction, workers, upgrades, effects): S1, open
  - ProductionBuildingPanel (abstract: tabs, stats): S1, open
  - WorkshopPanel: S1, open
  - CampPanel: S1, open
  - FarmPanel: S1, open
  - GathererHutPanel: S1, open
  - CollectorPanel: S1, open
  - MinePanel: S1, open
  - BlightPostPanel, with the shared BlightFuelPanel section: S1, open
  - SimplePanel (roads, farm fields, spawners, and trading post, black market, seal and altar under construction): S1, open
  - DecorationPanel: S1, open
  - ExtractorPanel: S1, open
  - RainCatcherPanel: S1, open
  - HearthPanel: S6, open
  - RelicPanel (glade events): S6, open
  - PortPanel: S6, open
  - StoragePanel: S7, open
  - ShrinePanel: S7, open
  - InstitutionPanel: S7, open
  - HousePanel: S7, open
  - PoroPanel: S7, open
  - HydrantPanel (adds S1's shared BlightFuelPanel section): S7, open
  - FishingHutPanel (adds BaitPanel and NearbyLakesPanel to S1's sections): S7, open
  - VillagerPanel: S2, open
  - AutomatonPanel: S2, open
  - DepositPanel: S2, open
  - OrePanel: S2, open
  - SpringPanel: S2, open
  - LakePanel: S2, open
- EmbarkScreen with BuildingsPickScreen and TownNamePanel: W1, open
- Shared widgets that take over the pointer (GoodsMenu, IngredientsMenu, every RadialMenu, GoodSlider, SimpleStorageGoodSlotTooltip, BuildingsSmallListTooltip), in `src/Screens/Common/PickerScreens.cs`: K1, done. BuildingsListTooltip is never used by the game.
- TutorialTooltip and the tutorial overlays: E2, open
- Intro scene: E2, open
- Ironman end cutscene: W2, open
- LoadingScreen: no screen by design; all screens are suspended while it is up
- Settlement HUD: S3, open
- World map HUD: W1, open

S6 and S7 do not register screens for building panels: they register sections for their panel class through S1's seam (`docs/buildings.md`).
