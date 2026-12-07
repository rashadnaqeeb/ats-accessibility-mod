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
- OrderPickPopup: S4, open
- OrdersPopup: S4, open
- ResolvePopup: S5, open
- GameResultPopup: S4, open
- RewardsPackPopup: S4, open
- TradeRoutesPopup: S5, open
- MetaLevelUpPopup: W2, open
- NewcomersPopup: S4, open
- ReputationRewardsPopup (blueprints): S4, open
- RewardPickPopup (cornerstones): S4, open
- WildcardPopup: S4, open
- ConsumptionPopup: S5, open
- CornerstonesLimitPickPopup: S4, open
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
- BuildingPanel and its subclasses for production buildings: S1, open
- RelicPanel (glade events), PortPanel, and the hearth's panel: S6, open
- PoroPanel, ShrinePanel, and the panels for storage, institution, house, fishing hut, water, hydrant, farm field: S7, open
- VillagerPanel, AutomatonPanel, DepositPanel, OrePanel, SpringPanel, LakePanel (opened by picking the object on the map): S2, open
- EmbarkScreen with BuildingsPickScreen and TownNamePanel: W1, open
- Shared widgets that take over the pointer (GoodSlider, GoodsMenu, IngredientsMenu, RadialMenu and subclasses, SimpleStorageGoodSlotTooltip, BuildingsListTooltip, BuildingsSmallListTooltip): K1, open
- TutorialTooltip and the tutorial overlays: E2, open
- Intro scene: E2, open
- Ironman end cutscene: W2, open
- LoadingScreen: no screen by design; all screens are suspended while it is up
- Settlement HUD: S3, open
- World map HUD: W1, open

S1 decides the exact split of `BuildingPanel` subclasses between S1, S6 and S7 and reports it; this file is then corrected.
