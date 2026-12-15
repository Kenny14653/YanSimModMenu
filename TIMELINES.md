# Alternate Timeline Mode

"What if...?" stories that play inside the real game. Open the timeline screen with **F9** or the
**ALTERNATE TIMELINES** button on the title screen.

## Status in 0.24

| Timeline | Status |
|---|---|
| **The Secret Revealed** (what if a rival discovered Ayano's secret?) | **Playable**: all of Osana's week, 20 story events, 6 documents, 7 endings |
| The Love That Never Happened | Planned, not playable. The menu shows it as planned and has no Start button |
| Someone Else's Senpai | Planned, not playable |
| The Student Council Takeover | Planned, not playable |
| The Aishi Family Secret | Planned, not playable |
| A Life Without Senpai | Planned, not playable |

## How to play The Secret Revealed

1. On the title screen, press **F9** (or the ALTERNATE TIMELINES button) and select *The Secret Revealed*.
2. Press **Start on my next new game**.
3. Start a **new 202X story game** in any save slot. The timeline begins on Monday morning and stays with that save slot.
4. Play the week as usual. Osana talks to you when the story needs her to. The game pauses during conversations.
   * **Enter** or **Next** goes on; **1-6** or a click picks an answer.
   * **L** opens the journal: documents you found, every decision you made, where you stand with Osana, and the endings.
5. The story ends on Friday after school, or earlier if something decides it. The ending screen shows the title, grade, what happened and what happens next. **Return to the title screen** or **Keep playing** the normal game.

Loading another save slot plays that slot normally. If you load an earlier day of the timeline's slot, the story goes back to that day too. It keeps one checkpoint per day.

### What changes in this timeline

* On Monday, Osana finds a page about Senpai that Ayano dropped. She doesn't report it. She watches.
* **Suspicion (0-100)** goes up when Osana can see you while you are bloody, armed, carrying or dragging something, or visibly unhinged (at most 40 a day). It also goes up when students go missing (5 each, at most 15 a day), when your reputation is below -33 at the start of a day, and with what you say to her. Some answers lower it.
* **Trust**, **lies** and **evidence** are tracked as well. Her lines change depending on what you told her earlier: lying on Monday is caught on Tuesday, threats lead to blackmail, and honesty opens the study date and the roof scene.
* At high suspicion Osana **follows you** for a while, using the game's own follower behaviour. Anything she sees you doing while she follows you becomes evidence.
* If you agree to her blackmail and then stay near Senpai for 20 seconds, the deal is off.
* If Osana sees a murder, she is certain. If she dies, the story ends with **Silenced**.

### Endings

* **Normal:** Partners in Crime, The Blackmailer, Exposed, Unresolved Doubts
* **Secret:** A Dangerous Friendship, Silenced
* **True:** The Confession. It needs honesty, her trust, no murders this week, and three of her documents.

The grade comes from the ending, and drops one step if her suspicion ended at 75 or more (except for the true ending). Records of the endings you reached are kept across all save slots.

## Where things are saved

`BepInEx\config\AlternateTimelines\`
* `secret_revealed\profile_<slot>.json`: the story state, all decisions, and the daily checkpoints. Starting the timeline again on the same slot keeps the old save as `.previous`.
* `records.json`: the endings reached, best grade, how many times, and when first reached.

## Architecture

* **StoryCore.cs** (no Unity): a small story language and its runner.
  * A script declares variables, characters, documents and endings, and a list of **events**.
  * Each event has a `when` condition, for example `day == 3 && hour >= 13 && near < 4`, and steps:
    * dialogue lines
    * `choice "text" [if cond] -> label`
    * `set`, `flag`, `doc`, `objective`
    * `if cond -> label`, `goto`
    * `ending`
    * `do <game action>`
  * The runner picks the highest-priority event whose condition holds and steps through it. Every choice is recorded (decision memory). Conditions can read the story's own variables, `flag.x`, `fired.event`, `doc.x` and `choice.label`, as well as names the game provides.
* **Timelines.cs** (no Unity): the timeline screen entries for all six timelines, plus the full script of The Secret Revealed.
* **TimelineMode.cs** (game side):
  * Reads the game world for the story: weekday, clock, Osana's distance and line of sight (`StudentScript.CanSeeObject`), Ayano's blood, weapon, carrying and sanity, deaths, reputation, Senpai's distance, and whether Osana witnessed a murder.
  * Adds the suspicion Osana gains on her own and runs the follow and blackmail actions.
  * Draws the dialogue box (with the game's own portraits), HUD, journal, timeline screen and ending screen, and handles the saves.
* New timelines are new scripts. The engine and screens are shared.

## Known limits (honest list)

* **Experimental:** Osana following you uses the game's own follower state, set up the same way the game does when Ayano asks a student to follow her. It ends with the game's own `StopFollowing()`, which makes her say the game's stop-following line. While she follows you, the game shows its follow countdown over her. She won't start following you during one of her scripted events, while you already have a follower, or during class.
* Conversations only start when Ayano can move and isn't attacking. They don't happen during class.
* The game's own Osana events, police, and ending checks still run as usual. The timeline adds a story on top of the week; it doesn't remove anything.
* **No new cutscenes, animations or voice lines.** Story scenes are dialogue boxes with the game's portraits.
  * About Blender: new animations or models would have to be built into Unity AssetBundles for this exact Unity version (6000.2.8), with the game's own rigs. Blender alone can't produce something the game can load, and the character models would have to be extracted from the game.
  * A possible later step is pre-rendered video cutscenes played with Unity's video player. That would need the same model extraction, so it isn't done.
* Newspapers for this timeline are documents in the journal. They don't replace the game's own newspaper screen.
* The other five timelines aren't written yet. Their entries show their premise and planned endings, but they can't be started.
