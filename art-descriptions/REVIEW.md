# Reviewing the descriptions

The descriptions are accurate but many are hard to picture. The owner, who is blind, felt it at once in the Lumber Mill. Your job is to make every description in your files one that a listener can build in their head.

1. Read GUIDE.md fully, above all "Can the listener build it?", and samples.json.
2. Take your entries one at a time. First read only the text, in its first state (python3 assemble.py data/FILE.json "KEY"), as someone who has never seen the thing. After each sentence ask: what am I picturing, and where does this part go? Note every place where you have to guess, go back, or swap one picture for another.
3. Then look at the pictures: the paths are in out/batches/FILE.json under the same key, and newer in-game pictures with effects, where there are any, in out/batches_live.json; world map landmarks are in "out/game/world NAME.png". Check that the frame in the opening is true: shape, size, main parts, how they sit together.
4. If the text passes the test, leave it. Expect that many do not. Rewrite those: usually a new opening that gives the frame, a new order, each part attached to a named part, fights between comparisons removed, some details dropped. Keep what is vivid and right. Keep roughly the length; shorter is fine, longer is not.
5. Correct anything the pictures show to be wrong. Add nothing you cannot see.
6. Keep every state and its condition working. A slot's sentence must be true in all the states it covers and make sense whatever its neighbors say. Entries with the same look (and the same text) keep the same text.
7. Do not turn the set into one mold: the order changes, the wording stays varied and warm. The opening still starts straight with the thing, never "X is".
8. Entries in samples.json are approved: leave them, except where one plainly fails the test; then fix it in your data file and say so.
9. When done: python3 assemble.py data/FILE.json out/batches/FILE.json, fix what it reports, and read your rewritten entries once more in several states, text only, as in step 2.

Change only the data files you were given. Keep the JSON valid at every save, and save often. Scratch files go in a new subfolder of your scratchpad. Start no subagents. Do not launch the game.

Reply with: how many entries you read and how many you rewrote, factual errors you corrected, and doubts. Nothing else.
