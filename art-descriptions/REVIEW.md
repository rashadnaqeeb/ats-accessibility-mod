# The plain-language pass

The owner, who is blind, finds the descriptions full of metaphor where it does not belong. They approved the style in samples.json ("much better"). Your job: bring every description in your files to that style.

1. Read GUIDE.md fully, above all "Say it plainly", and samples.json. For the kind of change wanted, compare "buildings/Grill" in out/before/buildings4.json with the same key in samples.json.
2. Take your entries one at a time. Read the text, look at its pictures (paths in out/batches/FILE.json under the same key; newer in-game pictures with effects in out/batches_live.json; world map landmarks in "out/game/world NAME.png"), and rewrite it plainly. A metaphor often hides a shape: look at the picture and write the shape, do not just delete the words. Nearly every entry needs work; leave one alone only if it already reads like samples.json.
3. Keep the order that works: what it is, its overall shape and main parts first, then each part attached to one already named. Keep the true details. Correct anything the pictures show to be wrong. Add nothing you cannot see.
4. Keep every state and condition working. A slot's sentence must be true in all the states it covers, name its thing, and make sense whatever its neighbors say. Entries with the same look and the same text keep the same text.
5. Never start with "X is" or the thing's name. No "now", "still", "no longer". No em dashes.
6. Check: python3 assemble.py data/FILE.json out/batches/FILE.json. Fix every problem, and look at every "figure of speech?" line: change it unless it is literal ("wheels turn like..." is not; "a frog carved in stone" is) or allowed by rule 2 or 4. The list is a net, not the limit: figures it misses go too.
7. Then read your texts through once, as the player hears them. They should sound like a person calmly telling a friend what they see: not a list of parts, not a poem.

Entries in samples.json stay as they are. Change only the data files you were given. Keep the JSON valid at every save, and save often. Scratch files go in a new folder of your own under /tmp. Start no subagents. Do not launch the game. Do not run git.

Reply with: how many entries you read and rewrote, errors corrected, how many comparisons you kept and why, and doubts. Keep it short.
