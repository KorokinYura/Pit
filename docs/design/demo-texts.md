# The demo's texts

**Planned.** The English texts of the [demo's quests](demo-story.md). A quest's texts move to its asset (`QuestAsset`) and leave this file when the quest is built.

- A quest's text says why, its objectives say what and how many. So a text names no numbers.
- **NPC** lines are said one after another before the quest is taken, **Met** when a character talks to the NPC while the quest is taken, **Done** when it is claimed at the NPC. A main quest has a short order for a text, signed by Odo.

## The outpost's soldiers

- **At the gate:** New one? Don't learn the name yet. / Stay on the path. The vipers don't. / The rats ate my boots. I was wearing them.
- **Across the road:** Road's closed. The work is behind you. / Nobody passes. Sergeant's orders.
- **The archer:** Three arrows left. I'm saving one for the cook. / Loud, aren't you? The foxes think so too.
- **The knight:** I used to guard a castle. Now I guard a stew. / The dummy has lasted longer than most.

## The training

### `report_to_the_sergeant`: Report to the sergeant

The duke's outpost takes on sellswords. Find Sergeant Bruna by the fire.

- **Done:** You're the sellsword? You're late. The last one came early, and we buried him, so I won't hold it against you.
- **Done:** Count Vane gave his knights to the king and kept too few for himself. Now a robber knight sits in Greywatch and wants money for the count.
- **Done:** The duke doesn't pay robbers. He's taking the castle back. I'm short of men. That's why I'm talking to you.

### `straw_man`: Straw man

Hit the training dummy until the sergeant has seen enough.

- **NPC:** That's a dummy. It doesn't hit back. Enjoy it, you won't meet many like that.
- **Done:** Good. Now something that moves.

### `rats_in_the_stores`: Rats in the stores

Rats are eating the siege before it has started. Kill a few outside the palisade and pick up what they leave.

- **NPC:** Every sack here is counted, and every morning one is lighter. Go and see to the rats.
- **Done:** Better. Here, put this on. The man who wore it before you never complained.

### `worth_teaching`: Worth teaching

Put on what the sergeant gave you. Fight until you have learned something, then put it to use.

- **NPC:** You fight like you're chopping wood. Kill a few more, and think about what you're doing.
- **Done:** There. That's a start.

### `without_thinking`: Without thinking

More rats. Let your hands do the work this time.

- **NPC:** In the line you don't think about every blow. You'd be dead before you finished the thought.
- **Done:** Take these. Red keeps you standing, blue keeps you casting. Drink before you need it, not after.

### `no_water_today`: No water today

The outpost drinks from the pond, and vipers have moved in around it. Kill enough of them that a man can fill a bucket.

- **NPC:** Two men went for water this week. One came back, and he can't feel his hand.
- **NPC:** The bite won't kill you. What comes after it will. When your hands go cold, drink the red one.
- **Done:** Good. Tonight we boil something other than leather.

### `nothing_stays_buried`: Nothing stays buried

We bury our dead by the old wood, and the foxes dig them up. Thin them out.

- **NPC:** One fox is nothing. Hit it, then look who else is coming.
- **Done:** The dead thank you. They're the only ones here with time for it.

### `fat_on_our_bread`: Fat on our bread

The stolen grain goes to a ruined house on the far side of the wood. The rats there have grown big on it. Clear the way.

- **NPC:** These won't wait for you to start. Nothing out there ever taught them to be afraid.
- **Done:** Still standing. Take these. Drink some, keep some. You'll need them after you've left me.

### `the_rat_king`: The rat king

The rats don't eat all they steal. They carry it down to the cellar of the ruined house, to something. Kill it.

- **NPC:** I sent a man down there. He came back up and asked to be sent to the war instead.
- **NPC:** If it goes badly, get up and go again. It isn't going anywhere.
- **Done:** That's a tooth? Keep it. The smith in the village will know what to do with it.
- **Done:** This is where I stop holding your hand. From now on the orders come from Odo, the quartermaster. He has never seen a battle, but he can tell you what one costs.

### `something_to_hold`: Something to hold

The sergeant writes that you have a fang the size of a knife. Have the forge make a proper weapon of it. You will need it. Odo

### `two_is_a_company`: Two is a company

One sellsword is a nuisance. Two is a company. Hire another in the tavern and go to the fields together. The duke pays for this one. Only this one. Odo

## The main chain

### `bread_for_an_army`: Bread for an army

The wheat stands, and nobody cuts it, because there are boars in it. An army that isn't fed goes home. Clear the boars out. Try not to trample the wheat. Odo

### `meat_will_do`: Meat will do

The bread will take a week. The men won't wait a week. Bring the boars as well. Odo

### `timber`: Timber

A ram needs an oak, and an oak needs a woodcutter who is still alive. Ours won't leave their camp because of the wolves. Give them a reason to. Odo

### `the_pack_leader`: The pack leader

Two crews went for the big oaks, and neither came back. The cutters say the wolves there wait for a sign before they attack. Find the one that gives it. Odo

### `no_word_from_the_mine`: No word from the mine

The carts from the mine came every week, then every other week. The last one came without a driver. I have written to the settlement and had no answer. Go and see. Odo

- **Met (Wen):** Quiet. No, they won't come in here. They only go where the work is.
- **Met (Wen):** The war needs iron, so we dug deeper. We broke into a cave that was on no map. The first ones fell ill that week.
- **Met (Wen):** They died, and in the morning they came to work. Every week there were more of them on the shift, and fewer of us.
- **Met (Wen):** The foreman still keeps the count. While he counts, they work.

### `the_shift_goes_on`: The shift goes on

I have read your report twice. Put the miners to rest and bring the ore they have dug. We still need it. Odo

### `the_foreman`: The foreman

The clerk says they won't stop while the foreman keeps the count. Find him. Odo

### `cut_the_road`: Cut the road

Greywatch eats better than we do, and everything it eats comes by this road. Rask's men take a share of every cart and call it a toll. Close the road. Odo

### `count_the_nails`: Count the nails

They took a wagon of ours, with nails for the ladders, and now they build huts with them. Bring the crates back. I know how many nails there were. Odo

### `under_seal`: Under seal

Rask writes to his men on the road. The brutes carry the letters, with a thorn on the wax. I would like to read what he writes. Odo

### `the_breach`: The breach

Rask asks his men for masons, because the north wall was never mended, and for patience, because he still expects a ransom. He has run out of time. The wall is open now, and the duke's men go in with you. Find Sir Konrad Rask and end this. Odo

- **Met (Bruna):** You're still alive. Good. I had a bet on it, and I won't say which way.
- **Met (Bruna):** They call him the Shrike. You'll see why on the wall. Don't look up for long.

### The closing message

Sir Konrad Rask is dead, and the duke's banner hangs over Greywatch.

Count Vane was found in his own cellar, thinner than his portrait. He asked if the war was won. Nobody wanted to be the one to answer.

The duke sends his thanks. Odo sends the bill for the nails.

**Thank you for playing the demo of Pit.** The roads stay open, and there is always work.

### The last quest: О чём поют киты?

No description.

## Side quests

### `nobodys_dogs`: Nobody's dogs

The dogs of the empty farms have gone wild. Marta wants them gone, and doesn't want to watch.

- **NPC:** They were good dogs. When the war came, the neighbors took the sheep and left. The dogs had nothing to guard, and then nothing to eat.
- **Done:** Did one of them have a white ear? No. Don't tell me.

### `tusks_for_the_fence`: Tusks for the fence

Marta hangs boar tusks on her fence. Bring her more.

- **NPC:** It doesn't scare the boars. It makes me feel better.
- **Done:** Thank you. They'll go up tonight.

### `webs_in_the_crowns`: Webs in the crowns

Spiders live in the trees Hask has to fell. Kill them before the trees come down with them.

- **NPC:** You put the axe in, the tree shakes, and they come down on you. I've had men quit over wolves. Over spiders they don't even ask for their pay.
- **Done:** Good. We can work now.

### `winter_coats`: Winter coats

The cutters sleep on the ground, and the nights are getting cold. Bring bear hides.

- **NPC:** Coats are on Odo's list. So is everything else.
- **Done:** These will do. Thank you.

### `lights_out`: Lights out

The bats come out of the shaft at every lamp. Kill enough of them for Wen to light his.

- **NPC:** I've sat in the dark for weeks. The dead don't mind a light. The bats do, and the dead come to see what the noise is.
- **Done:** There. I'd forgotten what the room looks like.

### `paid_in_full`: Paid in full

Every miner carried a tag with his number. Bring the tags to Wen, and he will close the wage book.

- **NPC:** I kept the book. Some of them are owed three months. Their wives are in the village, and somebody will have to tell them. With a tag I can at least pay.
- **Done:** Number forty was my brother. Go on, put it down with the others.

### `the_drowned`: The drowned

The swamp gives back the people it took. Sedge asks you to return them.

- **NPC:** I pulled two of them out myself, years ago, and buried them properly. They're out there again.
- **Done:** Quieter. It won't last, but I'll sleep tonight.

### `toad_skins`: Toad skins

Sedge boils a salve from toad skins. The toads have grown, and she has not.

- **NPC:** They used to fit in my hand. Now I'd fit in one of them.
- **Done:** Good. Wash your hands before you touch your eyes.

### `black_moss`: Black moss

A black moss grows on the drowned, and Sedge has never seen it anywhere else. Bring her some.

- **NPC:** I know everything that grows here. This doesn't. It comes down with the water from the hills.
- **Done:** It's still growing. Put it down. No, not near the food.

### `shoot_back`: Shoot back

Finn can't leave the ditch while the archers are watching. Give them something else to watch.

- **NPC:** Get down. No, lower. I've been here two days. I've counted them, and I've named them. I don't like any of them.
- **Done:** I can stand up. I forgot I was this tall.

### `the_big_ones`: The big ones

The brutes break the carts, and sometimes the drivers. Finn wants fewer of them on the road.

- **NPC:** You hear them before you see them. If you see them first, something has gone wrong.
- **Done:** Good. That's a few drivers who'll get home.

## Repeatable quests

- `boars_again`, **Boars again:** There are always more boars. There is never more wheat. Odo
- `wolves_again`, **Wolves again:** The wolves come back as fast as the trees go down. Keep the cutters working. Odo
- `another_cart`, **Another cart:** The dead still turn up for work. Bring what they dig. Odo
- `road_duty`, **Road duty:** Somebody is always ready to collect a toll. Remind them whose road it is. Odo
- `off_the_path`, **Off the path:** The toads have come up to the path through the swamp. Clear it. Odo
