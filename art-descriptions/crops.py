"""Write the Farm Field's crops into data/buildings1.json. plant = the PlantView prefab of FarmRecipeModel.plant."""
import json
C = {
"Swamp Wheat": ("Four low seedlings grow in the field, with jagged leaves of pale straw yellow.", "Thick tufts of tall, saw-edged brown leaves fill the field, with thin golden spikes poking out above them."),
"Berries": ("Four low seedlings grow in the field, their saw-toothed leaves yellow-green at the edges and blue-green along the middle.", "One round, shaggy green bush grows in the middle of the field, dotted with clusters of shiny red berries."),
"Crystal Tree": ("Four low plants grow in the field, each with grey-green leaves cupped around a cluster of bright blue crystals.", "A small, gnarled tree grows in the field, its twisted trunk brown at the roots and icy blue above, with sharp blue crystals sprouting all along its branches and a few ragged, pale blue leaves hanging from them."),
"Flax": ("Four low seedlings grow in the field, with smooth, rounded leaves of cool sea green, each rimmed in white.", "Tall green stalks stand in the field, topped by a dense cloud of soft blue, five-petaled flowers."),
"Herbs": ("Four low seedlings with broad, smooth, plain green leaves nearly cover the field.", "Thick green stems rise from the field and bend over at the top like shepherds' crooks, each hung with one large violet flower shaped like a bell."),
"Maggots": ("Curved, hollow husks lie scattered over the field, ringed in cream and brown and tapering to a point, like small broken horns.", "Fat, pale grubs lie on the field, ringed and glossy, cream at one end and grey at the other, curling half out of the earth."),
"Roots": ("Four low seedlings grow in the field, with ragged green leaves near the ground and long, thin blades like grass arching out above them.", "Swollen, pale yellow roots push up out of the field, bulging and twisting around each other and ending in long, curling tips like tentacles."),
"Moss Broccoli": ("Four low seedlings grow in the field, their leaves dark blue-green in the middle with wide yellow-green edges.", "Big heads of lumpy green balls are heaped on the field, each ball wrinkled like a tiny cabbage, with round, flat leaves spread beneath them."),
"Mushrooms": ("A crowd of tiny mushrooms covers the field, with cream-colored stems and pointed caps spotted in dark brown and orange.", "A cluster of thick mushrooms stands in the field, with ribbed, cream-colored stems and broad caps spotted in dark brown and orange."),
"Resin Tree": ("Four low plants grow in the field, with sea-green leaves rimmed in white, and a few bare, forked brown twigs stick up behind them.", "A small fir tree stands in the field, a neat green cone with its ragged branches in tiers like skirts."),
"Salt Plant": ("Four stiff little plants grow in the field, their pointed leaves dark grey in the middle and frosted white at the edges.", "Dense clumps of chalk-white, blunt-ended spikes bristle from the field, like coral or frost."),
}
f = "data/buildings1.json"; d = json.load(open(f)); e = d["buildings/Farmfield"]
e["states"] = {"crop": ["none", "planted", "ready"], "plant": list(C), "plowed": ["no", "yes"]}
slot = {"crop=none": "Nothing is growing in the field."}
for p, (a, b) in C.items(): slot[f"crop=planted&plant={p}"] = a; slot[f"crop=ready&plant={p}"] = b
e["text"] = [e["text"][0], slot, {"plowed=yes": "Little gold four-pointed stars twinkle above the soil."}]
json.dump(d, open(f, "w"), indent=1, ensure_ascii=False); print(len(d))
