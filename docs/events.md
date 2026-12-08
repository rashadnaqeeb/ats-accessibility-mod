# Events and history

What the game does by itself is announced by one dispatcher, with a switch per event, and kept in a history the player can step through. Code: `src/Events/`. Strings: `assets/locale/en/events.json`. Tests: `tests/EventPipelineTests.cs`, `tests/EventHistoryTests.cs`.

## For the player

- An event is spoken queued. It never cuts off what is being said.
- Events that happen together are said together: identical ones as one line with a count ("Glade revealed x3"), urgent ones first (a villager lost, the hearth out).
- Wherever the game has its own words, those are spoken: its alerts, its news, its names of seasons, glades, buildings and goods.
- One moment, one line. Where the game publishes news of something an event also says, only one of the two is spoken. When the game pauses itself (its autopause options), its "paused" notice is wrapped around the line that says why, and is no line of its own.
- Nothing is announced in the first two seconds after a settlement loads. The alerts already standing on the HUD at that moment are then said as one line, "Alerts: ...".
- Each event has a switch under "Game events" in the mod settings (Ctrl+M), grouped by topic. All are on at first except "Villagers arrived" and "Blight cyst spawned".

### The history

Every spoken event is kept, the last 200, each with the place it happened at when it has one. The history starts over with each settlement.

- Alt+Up: the previous event. Alt+Down: the next event.
- Stepping always starts at the newest line: the first Alt+Up or Alt+Down after any other key of the player's reads it. While they keep stepping, the history keeps their place, whatever arrives. A modifier pressed alone is not another key.
- Alt+Left and Alt+Right: the previous and next review buffer. The event history is the only one so far; switching to it says "Events" and its newest line.
- Shift+Home, on the settlement map: straight after stepping, move the map cursor to the place of the line stepped to; otherwise to the newest event that has a place. The scanner's Backspace brings the cursor back. An event with no place says "No location".

The Alt+arrow keys work everywhere, under popups too. A news item or an alert with a longer description has it after the line in the history; it is not spoken when the event happens.

## The events

Settlement, by settings group:

- Time: year changed; season changed (storm included).
- Villagers: newcomers waiting; villager lost (died, left, exiled, with the game's reason); villagers arrived (off).
- Orders: order available; ready to deliver; completed; failed.
- Trade: trader arrived (extra traders too); trader about to leave (30 seconds of game time before, once per visit); trader departed; port expedition departed.
- Glades: glade revealed, one line for the glades a tree or an effect opens together: the danger, then what came into view in the game's names, grouped with counts, "3 Clay Deposits" (glade events worst first, buildings (not a ruin's roads, farm fields and decorations, which only the details page lists), then deposits, ore, springs, ponds, fertile soil, and what the glade granted in the game's own news of it). A second setting under it gives the short line: the danger and the glade events only; glade event resolved; glade event about to grow worse (30 seconds of game time before each strike, once; a threat that returns every minute or sooner only the first time); glade event grows worse (its timer ran out and the next effects apply); reward chase started and ended; places that effects reveal (fertile soil, springs, relics).
- Buildings: construction complete (not roads); hearth ignited or gone out; hearth level; hearth corrupted; a pick waiting at the Forsaken Altar during the storm; sacrifice stopped for lack of the good; production building idle.
- Threats: hostility level; impatience (each whole point); Sealed Forest plague; blight cyst spawned.
- Progress: reputation; blueprint available; cornerstone available.
- The game's alerts and news: the two lists on the game's HUD, passed through.

World map: a new cycle; the cycle's calendar changing; after a won Queen's Hand trial, the game's banner telling the player to enter the Citadel. Both say the world map's own cycle line (`WorldReadouts.Cycle()`).

Not events, because a screen says them: game won or lost (the result popup), every popup the game opens by itself.

## Add an event

One call, from your area's `RegisterSettings` (it must run before the saved settings load):

```csharp
GameEvents.Settlement("trader_departed", "trade", "events.setting.trader_departed", e =>
	e.On(GameMB.TradeService.OnTraderDepartured, visit =>
		e.Say(Loc.T("events.trader.departed"), place)));
```

- The first argument is the event's name. With the group it is the saved settings path, `events.trade.trader_departed.enabled`: do not rename it once released.
- The group is one of `time`, `villagers`, `orders`, `trade`, `glades`, `buildings`, `threats`, `progress`, `game`, `world`. A new group needs a string `events.group.<name>` in `events.json`: ask E1 or the orchestrator.
- The third argument is the string key of the switch's name. Put it in your own area's table.
- The last argument is the hook. It runs each time a settlement has finished loading, so `GameMB` services are there and are this settlement's own. Use `GameEvents.WorldMap(...)` for the world map; its hook runs when the world map has loaded.
- Optional: `on: false` for an event that is off until the player wants it; `priority` (lower is spoken first among events that happen together; 0 is normal, -10 urgent, 10 and up can wait); `repeatSeconds` (the same text is not said again within that time).

Nothing else is needed: the switch appears in the settings, and the line is queued, collapsed, ordered and kept in the history.

### Inside the hook

`e` is an `EventScope`:

- `e.On(observable, handler)`: subscribe to one of the game's observables. The subscription ends with the settlement and with the module. Never subscribe yourself.
- `e.Every(seconds, poll)`: look at the game on a timer, for what it has no observable for. Real seconds, running while the game is paused. Remember what you saw in a local variable of the hook, and treat the first look as a baseline.
- `e.Defer(action)`: run once on the next frame, when the game has finished what it was doing.
- `e.Say(text, place, detail)`: announce. It answers the line while it waits to be spoken, or null when it was dropped. `text` is already localized: the game's text, or `Loc.T` of your string. `place` is a `Vector2Int` field the history can jump to. `detail` goes to the history only.
- `e.Keep(...)` keeps a line without speaking it; `e.SayUnkept(text)` speaks without keeping; `e.SayAs(otherEvent, ...)` speaks under another event's switch.
- Several of a thing the game names only in the singular: `Plurals.Name(kind, model, name, count)` (`src/Localization`), "3 Clay Deposits" from `plurals.json`, else "Clay Deposit x3". A counted string of your own is a plural entry, said with `Plurals.Text(key, count, args)`. See `docs/strings.md`, "Plural forms".
- A glade's contents, in the game's names and its tooltip's order: `UI.Tooltips.GladeContents.Of(glades)`. The reveal event, the fogged tile, the scanner and the details page all use it.
- A further setting of an event, beside its switch: `EventSettings.AddOption(def, setting)`.
- `GameFeeds.ClaimThisFrame()` makes everything the game publishes in this frame part of your line; `GameFeeds.TakeClaimed(texts)` collects it (see `GladeReveal`).
- `e.Starting` is true in the first two seconds, when `Say` is silent.

### Rules

- Never speak from a hook with `Tts`. `Say` is the only way out, so every event queues and has a switch.
- Use the game's wording when it has one. The texts of its alerts are in `MB.Settings.monitorsConfig`; `SettlementEvents.GameText(key, args)` fills one in.
- Do not announce what a screen says. If the game opens a popup, the popup's screen is the announcement.
- If the game also raises an alert or publishes news for your event, the player would hear it twice. Tell E1, who pairs them in `GameFeeds`:
  - an alert: the event calls `GameFeeds.Said(itsEvent)` when it speaks and is named in `OwnerOf`; the alert is then left out, or spoken under the event's switch when the event has not spoken (a save loaded in that state);
  - news the game publishes just before raising the event: the handler takes it with `GameFeeds.TakeNewsOfThisFrame()` and says the game's text itself;
  - news the game publishes at another moment: `SaidByItsOwnEvent`;
  - a moment the game may autopause at: pass the line to `GameFeeds.MayPause(e.Say(...))`, and the game's "paused" news goes around it;
  - an event that is only worth saying when the game published no news of it: `GameFeeds.LastNewsFrame` and `LastNewsAt` (see the glade event threat and the blight cyst).
- A hook that throws while subscribing loses only its own event, and is logged. A handler that throws is logged once.
- State lives in the hook's local variables, so it starts fresh with each settlement and nothing survives a reload.

## How it works

- `GameEvents`: the registrations and the tick. It follows the game's services object: a new one is a new visit, which disposes the old visit's subscriptions and runs every hook again.
- `Core/EventPipeline`: no Unity and no game types. Lines wait a quarter of a second from the first one, then identical lines of one event collapse, lines are ordered by priority, repeats inside an event's repeat time are dropped, and each line goes to speech and to the history.
- `EventSettings`: the "Game events" part of the settings tree.
- `EventHistoryBuffer`: the history, a `Buffer` of the buffers layer (`src/Buffers`). Other areas can add buffers of their own to `BufferManager.Instance`; the Alt+arrow keys step through all of them.
- `SettlementEvents`, `GameFeeds`, `WorldEvents`: the registrations.
- `EventsRegistration`: what `ModuleMain` calls.
