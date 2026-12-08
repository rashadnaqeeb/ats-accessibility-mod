# Writing the descriptions

## Say it plainly

The owner's rule, and it outranks everything else in this file. They are blind, and metaphors made them picture the wrong thing: "a small Stonehenge wearing a turtle shell" for a stone shelter with a domed roof. samples.json holds the style they approved. Match it.

1. Say what is there in ordinary words. No "like a", "as if", "as though", "as X as a Y", "wearing", "crossed with", "fit for", "something out of".
2. A comparison may stay only when it names a shape or a hybrid faster than plain words: "shaped like an L", "horseshoe-shaped", "a bird with wings like a bat's", "half kitten, half shark". Never two for one thing, and never as decoration. Most descriptions need none. First try the plain word: rounded, domed, pointed, curved, forked, hooked, ribbed, star-shaped.
3. Things do not act or feel like people. A building is not cheerful, proud, snug, cozy, jolly, menacing or dignified. A chimney does not poke, a stove does not squat, a roof does not sweep, swoop or hug, a ramp does not climb, ivy does not spill. They stand, lie, hang, lean, rise, curve, stick out, cover, lead up to. Legs, feet and arms belong to creatures: a building has posts.
4. A creature or person may have a real expression, pose and action that the picture shows: angry, weeping, crouching, shouting. Paintings and biomes may say in one plain sentence what the light or mood is. No decorative comparisons there either.
5. Plain adjectives: bright red, not blazing or startling. Dark red, not blood red. Large, not enormous, unless it truly is.
6. Short sentences, one idea each where possible. Plain does not mean choppy: vary how they begin, and let some run on.
7. Leave out the story: not "as if it had tumbled out", only where it lies.
8. Keep the details that make the thing itself. Plain is not vague: material, color, shape, number and place all stay. Text gets shorter because the decoration goes, not the facts.

The reader is a blind player of Against the Storm. They press a key on a thing in the game and hear what it looks like. They cannot check you, so accuracy comes first: write only what you can see in the images. Leave out what you cannot make out. Never fill in from knowledge of the game or from the thing's name.

## Form

1. Start straight with the description, never with "X is" or the thing's name: "A small, dark stone building in two parts: a closed room on the left, and a lower, open-sided room on the right." That opening may be a phrase. Everything after it is full sentences.
2. The finished text is one flowing paragraph, correct in grammar in every state. Order it as an eye would travel: overall shape, size and mood first, then top to bottom or front to back.
3. Present tense, this moment only. The player has no earlier state in mind. Banned: now, still, already, yet, again, no longer, has become, has been added, new, also, instead, upgraded, extra.
4. Every description stands alone. The player may hear only this one, in any order. Never refer to another description, and never name a style the player would have to know: not "in the harpies' style", "typical human windows", "the usual blue roof", "like the Cookhouse". Describe the thing itself: "white walls, purple roofs, and brass and blue pipework along every edge".
5. Comparisons: see "Say it plainly".
6. Color is welcome, in plain words.
7. Length: 60 to 140 words for a building, creature, monument or painting. 30 to 80 for a small or simple thing. 12 to 40 for a good or an icon. Detail is wanted; padding is not. No counting for its own sake.
8. Words the game shows players only: geyser (not spring), pond (not lake), glade event (not relic), species (not race), Blightrot. Never "model", "texture", "sprite", "tile", "render", "asset". Do not explain what the thing does in play.
9. Plain, precise English. No "seems to", "appears to be", "the image shows", "we see". No em dashes. British or American spelling: American.
10. Two versions of nearly the same thing (small and large, plain and purified) each get a full description of their own.

## Can the listener build it?

This is the test that matters most. The listener has no picture. They build the thing in their head, in the order you say it. Every sentence must give them something they can place.

1. The first one or two sentences give the frame: what the thing is, its overall shape and rough size, and its main parts and how they sit together. Not a mood, not a riddle, not a striking detail. "A small sawmill shaped like a short tunnel, with a big water wheel sticking up through its roof."
2. Every later part is attached to a part already named: on top of, outside each wall, inside the front arch, between the towers. Nothing floats. If you cannot say where a detail is, or it needs a long explanation, drop it.
3. Finish one part before starting the next, and go in an order a hand could follow. Do not jump from roof to ground and back.
4. and 5. See "Say it plainly".
6. One or two facts to a sentence. Do not pack a thing's material, color, number, position and a likeness in front of its noun.
7. Use the plainest name for a part that the listener can be sure of. A gable, a lintel, a buttress or a finial needs a few words of where and what, or a plainer word.
8. No cleverness that has to be solved, and nothing said for effect that is not there to be seen.


For a person or creature: what it is, its build and stance first, then head, body, limbs, tail. For a painting: what the scene is and who or what is in it first, then where things are, then light and mood. For land: what covers the ground, what grows, how it is laid out, then color and mood.

## Reading the images

- Pictures on plain grey are clean studio views: usually two three-quarter views, then front and back. Glow and fire are missing there.
- Pictures with ground around the thing come from the running game, with real light and effects. Ignore the small orange puff of fire at the lower left of every such picture, the mist at the edges, the orange or pale light beams in the sky, and anything standing nearby: buildings, villagers, grass, rocks with glowing jets, trees. They are not part of the thing. If something appears only in the game picture and not in the studio picture, and it is not light, fire, smoke or water, it is not part of the thing.
- Some studio pictures show a flat square of dirt under the thing. Mention it only if it is clearly part of it.
- The studio shows a building at rest. Its window panes are painted amber or orange even then, so do not call them dark: at rest describe the painted glass, and when it works or is lived in, light spills out of the windows. If working changes only smoke or sparks you cannot see in the pictures, leave the working state out.
- In the studio, ghosts and villagers may stand with their arms out. Take the pose from the game picture.

## File format

JSON, one object, keyed exactly as in your batch list:

{"buildings/Cookhouse": {"states": {"working": ["no", "yes"]}, "text": ["Opening phrase.", "A sentence.", {"working=no": "The windows are dark.", "working=yes": "Orange light glows in the windows."}, "A sentence."]}}

- No states: leave "states" out, and "text" holds one or more strings.
- A slot (an object) goes where its sentence belongs in the paragraph. Its keys are conditions: "level=0,1" means either; "storm=yes&working=no" needs both. At most one may match in any state. If none matches, the slot says nothing.
- A state swaps a sentence. If an upgrade puts a skull where bare plaster was, one slot holds both sentences.
- Every string in a slot must make sense whatever its neighbours say: name the thing, do not open with It, They, He, She, This or These.
- Use only the states given in your batch list, and only if you can see a difference. If a state looks the same, leave it out.
- The assembler adds scaffolding and Blightrot cysts to buildings by itself. Do not write those.

samples.json holds the approved style. Check your file with: python3 assemble.py data/YOURFILE.json
Read whole paragraphs as they will be spoken with: python3 assemble.py data/YOURFILE.json "buildings/Cookhouse" working=yes
