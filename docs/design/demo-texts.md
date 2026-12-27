# The demo's texts

**Planned.** The English texts of the [demo's quests](demo-story.md). A quest's texts move to its asset (`QuestAsset`) and leave this file when the quest is built.

- A quest's text says why, its objectives say what and how many. So a text names no numbers.
- **NPC** lines are said one after another before the quest is taken, **Done** when it is claimed at the NPC, **Met** when the character has reached the NPC the quest sends it to.

## The training

### `report_to_the_sergeant`: Report to the sergeant

The duke's outpost takes on sellswords. Find Sergeant Bruna by the fire.

- **Done:** You're the sellsword? You're late. The last one came early, and we buried him, so I won't hold it against you.
- **Done:** Bandits hold Greywatch, and the duke wants it back. I'm short of men. That's why I'm talking to you.

### `straw_man`: Straw man

Hit the training dummy until the sergeant has seen enough.

- **NPC:** That's a dummy. It doesn't hit back. Enjoy it, you won't meet many like that.
- **Done:** Good. It looks worse than you do.

### `rats_in_the_stores`: Rats in the stores

Rats are eating the siege before it has started. Kill a few outside the palisade, pick up what they leave and put on what you are given.

- **NPC:** Every sack here is counted, and every morning one is lighter. Go and see to the rats.
- **Done:** Better. The man who wore that before you never complained about it.

### `worth_teaching`: Worth teaching

Fight until you have learned something, then put it to use.

- **NPC:** You swing like you're chopping wood. Kill a few more and come to think about what you're doing.
- **Done:** There. Now you're worth the bread. Not the meat yet.

### `without_thinking`: Without thinking

More rats. Let your hands do the work this time.

- **NPC:** In a line you don't think about every blow. You'd be dead before you finished the thought.
- **Done:** Take these. Red keeps you standing, blue keeps you casting. Drink before you need it, not after.

### `the_rat_king`: The rat king

The rats don't eat all they steal. They carry it down the burrow to something. Kill it.

- **NPC:** I sent a man down there. He came back up and asked to be sent to the war instead.
- **NPC:** If it goes badly, get up and go again. It isn't going anywhere.
- **Done:** That's a tooth? Keep it. The smith in the village will know what to do with it.
- **Done:** This is where I stop holding your hand. From now on the orders come from Odo, the quartermaster. He has never seen a battle, but he can tell you what one costs.

### `something_to_hold`: Something to hold

The sergeant writes that you have a fang the size of a knife. Have the forge make a proper weapon of it. The duke arms his own men, not his sellswords. Odo

### `two_is_a_company`: Two is a company

One sellsword is a nuisance. Two are a company. Hire another in the tavern and go to the fields together. The duke pays for this one. Only this one. Odo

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

The carts from the mine came every week, then every other week, and now they don't come. I have written three letters. Go and find out who is asleep up there. Odo

- **Met (Wen):** Quiet. No, they won't come in here. They only go where the work is.
- **Met (Wen):** The duke wanted more iron, so we dug deeper. We broke into a place somebody had closed on purpose.
- **Met (Wen):** They died that night, all of them. In the morning the shift began on time.

### `the_shift_goes_on`: The shift goes on

I have read your report twice. If the miners are dead, they don't need the ore. Put them to rest and bring what they have dug. Odo

### `the_foreman`: The foreman

The clerk says they will not stop while the foreman keeps the count. So stop the count. Odo

### `cut_the_road`: Cut the road

Greywatch eats better than we do, and everything it eats comes by this road. The bandits call it a toll. Close the road. Odo

### `count_the_nails`: Count the nails

They took a wagon of ours, with nails for the ladders, and now they build huts with them. Bring the crates back. I know how many nails there were. Odo

### `under_seal`: Under seal

Their brutes carry letters to the castle, sealed, with a thorn on the wax. A man who seals his letters has something to say. Bring me one. Odo

### `the_breach`: The breach

The letter complains that the north wall was never mended. It is mended even less now. The duke's men go in first. Go in after them, find Sir Konrad Rask, and end this. Odo

- **NPC (Bruna):** You're still alive. Good. I had a bet on it, and I won't say which way.
- **NPC (Bruna):** They call him the Shrike. You'll see why on the wall. Don't look up for long.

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

- **NPC:** They were good dogs. The soldiers ate the sheep, so there was nothing left to guard. Then there was nothing left to eat.
- **Done:** Did one of them have a white ear? No. Don't tell me.

### `tusks_for_the_fence`: Tusks for the fence

Marta hangs boar tusks on her fence. Bring her more.

- **NPC:** It doesn't scare the boars. It makes me feel better.
- **Done:** That's one side done.

### `webs_in_the_crowns`: Webs in the crowns

Spiders live in the trees Hask has to fell. Kill them before the trees come down with them.

- **NPC:** You put the axe in, the tree shakes, and they come down on you. I've had men quit over wolves. Over spiders they don't even ask for their pay.
- **Done:** Good. Now it's only the trees that can kill us.

### `winter_coats`: Winter coats

The siege may last until the snow, and the cutters sleep on the ground. Bring bear hides.

- **NPC:** The duke promised coats. The duke has a coat.
- **Done:** Still warm. I'd rather not think about it.

### `lights_out`: Lights out

The bats come out of the shaft at every lamp. Kill enough of them for Wen to light his.

- **NPC:** I've sat in the dark for days. The dead don't mind the light, but the bats do, and then the dead look at what the bats are doing.
- **Done:** There. Now I can see the door. I'm not sure that's better.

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
- **Done:** Don't touch your eyes. I mean it.

### `old_silver`: Old silver

The drowned carry silver that nobody here has ever minted. Bring it to Sedge.

- **NPC:** The water brings it down from the hills. It's grave silver. You put it on the eyes, so they stay shut.
- **Done:** There's no duke on it, and no king. Whoever they were, they were buried by people who were afraid of them.

### `shoot_back`: Shoot back

Finn can't leave the ditch while the archers are watching. Give them something else to watch.

- **NPC:** Get down. No, lower. I've been here two days. I've counted them, and I've named them. I don't like any of them.
- **Done:** I can stand up. I forgot I was this tall.

### `the_big_ones`: The big ones

The brutes break the carts, and sometimes the drivers. Finn wants fewer of them on the road before the army comes.

- **NPC:** You hear them before you see them. If you see them first, something has gone wrong.
- **Done:** The army will be grateful. It won't say so.

## Repeatable quests

- `boars_again`, **Boars again:** There are always more boars. There is never more wheat. Odo
- `wolves_again`, **Wolves again:** The ram is built. The duke would like a second one. Odo
- `another_cart`, **Another cart:** The dead still turn up for work now and then. So does the ore. Odo
- `road_duty`, **Road duty:** Somebody is always ready to collect a toll. Remind them whose road it is. Odo
