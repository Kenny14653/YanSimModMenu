# Endless Mode

Endless Mode lets you keep playing 1980s Custom Mode with no last week. Every week brings a new rival
with her own generated name, look, personality, difficulty, friends and Student Info. The week
counter keeps going: 11, 12 … 100 … 500.

It's part of Yan Sim Mod Menu (version 0.23 and later). Nothing else needs to be installed.

## How it works (and why it's built this way)

The game's 1980s mode has **ten rival slots**. Week N's rival is student 10+N, and her routine, her
week's events, her intro cutscene and her diary all belong to that student number. After week 10 the
game goes to its ending (cutscene 11, then the confession or the credits).

Endless Mode keeps its own week counter and does three things:

1. **It never lets the game reach the ending.** When the game is about to show cutscene 11 after
   week 10, Endless Mode sends it to school week 2 instead. Campaign week 11 is played in school
   week 2, week 12 in school week 3, and so on (slots 2 to 10, over and over).
2. **It puts a new rival in the slot.** Before each new week, the slot's student gets a brand-new
   generated identity in `Custom.json`, which the game reads every time a scene loads. The game also
   forgets everything it recorded about that student number: dead, expelled, kidnapped, arrested,
   reputation, learned likes, friendship, tasks, the basement and the memorial.
3. **It keeps the campaign in its own files.** Every week is saved to disk, and old rivals live in
   history files that are only read when you look at them.

The rival's **routine and weekly events are her school week's own**, so they always work. The game's
events are built around specific spots and animations, and generating new ones would break them.
What changes every week is who she is: name, look, personality, likes, friends, who's watching her,
her Student Info, the intro narration, her diary and that week's suggested elimination method.

## Install

1. Install the mod menu as usual: put `YanSimModMenu.dll` in `BepInEx\plugins`.
2. Start the game. `BepInEx\LogOutput.log` should say `Endless Mode ready`.

## Start a campaign

1. In the game, go to **1980s Mode → Custom Mode** and press **Save** once. The campaign is built
   from your Custom Mode files.
2. Open the Endless Mode window, either with the **ENDLESS MODE** button at the top right of the
   title screen or with **F8**.
3. On the **New** tab, choose your settings and press **Start new Endless campaign**.
4. In the game, go to **1980s Mode → Custom Mode → Load**, then start a **new game on an empty
   profile**. The campaign attaches itself to that profile, and your other profiles are left alone.
5. Play. The bottom-left corner shows `ENDLESS  Week N | rival | difficulty`.

## Continue, or switch campaigns

On the **Campaign** tab, pick a campaign, press **Play / continue**, then load that campaign's profile
in the game. Each campaign has its own students, rivals, history and statistics. Switching writes that
campaign's current week into the Custom Mode files.

## The Endless Mode window (F8)

| Tab | What's there |
|---|---|
| Campaign | Your campaigns: play, duplicate, export, delete (press twice to confirm), import, roll back |
| New | Settings for a new campaign, and saved presets |
| Rival | This week's rival: personality, difficulty, look, likes, friends, watchers, suitor, method, Student Info |
| History | Every earlier rival, 15 per page (only that page is read from disk). Click one for details and the outcome |
| Students | The current school, 20 per page, with crushes and best friends, plus who is dead or gone while you're in the game |
| Stats | Weeks, rivals met and resolved, students generated, each kind of outcome, police investigations, special rivals, playtime and rank, plus the longest campaign across all of them |
| Help | A short version of this page |

## Settings

**Campaign**
- Starting week number (only the label; the campaign starts at the beginning)
- Starting difficulty
- Difficulty scaling: slow, normal or fast
- How often special rivals appear
- The most transfer students per week

**Gameplay**
- Rival protection (watchers)
- Special rivals
- Returning rivals
- Relationships that change every week
- Transfer students
- Each week's elimination method
- Writing the intro narration and diary

**Randomize**
- A new identity for the whole school at the start
- Names, looks, natural hair colors only, personas, crushes, friendships and rival personalities
- Random difficulty (off means every rival uses the starting difficulty)

Settings can be saved as presets.

## Difficulty

Each week's difficulty is picked from bands that get harder as the campaign goes on:

| Weeks | Usually |
|---|---|
| 1–5 | Very Easy, Easy, Normal |
| 6–10 | mostly Normal, some Easy and Hard |
| 11–20 | Normal and Hard, a little Very Hard |
| 21–50 | Hard, Normal, Very Hard |
| 51–100 | more Hard and Very Hard |
| 100+ | about 20% Normal, 45% Hard, 35% Very Hard, and it stops getting harder there |

Difficulty changes the rival's **persona** (cowardly or loner → lovestruck → heroic, strict, sleuth
or protective), her **strength**, how many **friends** she has, and how many students **watch** her.
Watchers give up some of their free time to follow her, and from Hard up they watch for two parts of
the day.

Every rival is hard in one of three ways:
- **socially protected:** more watchers, weaker;
- **physically tough:** stronger, heroic;
- **observant:** a sleuth or strict, fewer watchers.

There are always limits: at most 5 watchers, strength 8, and never only Very Hard rivals.

## Rival personalities

Each school week has personalities that fit what that rival does all day. A rival never has the same
personality as one of the last four weeks.

| School week | Spends her day | Personalities |
|---|---|---|
| 1 | in the plaza | popular, sweet and innocent, manipulative queen bee, Senpai's childhood friend |
| 2 | with the boys | rebellious tomboy, daredevil |
| 3 | in the library | quiet and mysterious, shy and awkward, aspiring novelist, mysterious transfer student |
| 4 | on the track | athlete, disciplined perfectionist, club leader and team captain |
| 5 | by the pool | spoiled heiress, elegant and aloof, exchange student |
| 6 | on stage | aspiring idol, dramatic actress, rock singer |
| 7 | helping teachers | academic genius, teacher's pet, cold and ambitious |
| 8 | in the halls with admirers | elegant lady, kind-hearted princess, two-faced charmer, hopeless romantic |
| 9 | posing by the pool | confident model, naive starlet |
| 10 | standing guard | detective, justice-obsessed hall monitor |

Two rivals with the same personality still differ: each personality has several descriptions and
backstories, and every rival also gets her own likes, look, difficulty, friends and name.

### Special rivals
- **Legendary:** Very Hard, five watchers.
- **Mystery:** her backstory is hidden.
- **Celebrity:** many friends and watchers.
- **Detective:** a sleuth who asks about missing students.
- **Bodyguard:** her two closest watchers become Protective that week.
- **Returning:** an earlier rival you didn't kill comes back with the same name and look but a new
  personality. Her Student Info says which week she first appeared, and she gets a new history entry,
  so the old one is never overwritten.
- **Secret:** appears every 50th week.

## The school over time

- **Transfer students:** students who are dead, expelled or arrested are replaced, up to the weekly
  limit. Each new student keeps the old one's gender, class, seat, club and schedule, and gets a new
  name, look, persona, likes and Student Info. Students who are kidnapped or in the basement are never
  replaced.
- **Relationships:** each week a few students get a new crush, lose one, make a best friend, or fall
  out with one. The game itself has no field for friends, so friendships are written into Student
  Info and remembered in the campaign files. Crushes are real game data.
- **Suitors:** each rival's suitor (students 22, 27, 32 … 72) keeps his crush on whoever is in his
  rival's slot, so matchmaking stays possible. If he's gone, the Rival tab says so.
- **Kept the same:** genders, classes, seats, clubs and schedules always come from the school the
  campaign started with. Watchers are added fresh each week and removed the next.

## Saves, backups and recovery

- **Where:** everything is in `BepInEx\config\EndlessMode\campaigns\<campaign>\`.
  - `campaign.json`: settings, counters, statistics and the current rival (about 20 KB after 500 weeks)
  - `population.json`: every student's identity, friendships and the school settings
  - `baseline.json`: the school as the campaign started
  - `history\week_000123.json`: one file per finished week
  - `backups\week_000123\`: the campaign as each of the last 12 weeks started
  - `original_files\`: your own Custom Mode files from before the campaign, plus the cutscene pictures
    and voice files it moved aside
- **Crash safety:** files are written to a temporary file first and then swapped in. The previous
  version is kept as `.bak` and used if the newest one can't be read. Each week's population and game
  files are written before `campaign.json`, so a crash leaves the old week intact. If the game shows
  the same week's cutscene again after a crash, the same week is written again; nothing is advanced
  twice. Every week is generated from the campaign seed and week number, so it comes out the same
  every time.
- **Older saves:** if you load a game save from the week before, the window warns you. Press
  **Roll back** on the Campaign tab, then reload the save.
- **Your other saves:** Endless Mode never touches 202X or 1980s story saves. It only acts in Custom
  Mode, on the campaign's own profile.
- **Export / import:** an export is one `.yendless` file in `BepInEx\config\EndlessMode\exports`. Put
  one there to import it.
- **Deleting a campaign:** this puts your original Custom Mode files back.

## Checks and repairs

Before any week is written, every student is checked:
- gender, class, seat and club are unchanged;
- schedule length is unchanged and never more than 10 blocks;
- the name is unique;
- the hairstyle, eye shape and accessory are ones the game already uses for that gender, and colors
  are between 0 and 255;
- the persona is valid;
- the crush points to a real student who isn't themselves;
- likes and dislikes are valid;
- Student Info isn't empty;
- the rival loves Senpai.

Anything wrong is fixed on its own (a new name, a new look, the original value). After four rounds,
anyone still broken gets the campaign's starting version of themselves with a new name. Every fix is
written to `LogOutput.log`. Name generation can't loop forever: after 400 tries it adds a generation
mark (II, III …).

**Tested:** a 500-week simulation on your real Custom Mode files, outside the game, with a fake game
that killed, expelled, kidnapped and matchmade along the way. All 500 weeks passed the checks with
nothing to repair, and there were 1,012 unique names. It took about 0.1 s per week, memory stayed
around 26 MB, and the slots ran 1, 2 … 10, 2 … 10. It has **not** been played in the real game for
more than its first weeks yet (see below).

## What is fully done, what is experimental, what isn't supported

**Done**
- Unlimited weeks (going on past week 10)
- New rival every week
- Valid character data with a working routine
- Campaign files, history and backups
- Statistics and rival history
- Multiple campaigns, duplicate, export and import
- Presets
- Difficulty bands
- Special rivals
- Transfer students
- Weekly relationship changes
- Checks and repair

**Experimental (written and compiled against your game, not played long-term yet)**
- **Wrap after week 10:** going from week 10 back to school week 2. Anything the game ties to a
  specific earlier week (for example who died in week 1) still points at that slot.
- **Resetting a recycled student ID:** released prisoners, memorial and reputation.
- **Roll back after loading an older save.**

**Not supported**
- **A native button in the game's main menu.** The menu is built into the game's scenes; use the
  ENDLESS MODE button on the title screen or F8.
- **Newly generated event cutscenes.** Each week uses its school week's own events. The intro
  narration and diary are written for each rival.
- **The new rival's Student Info portrait.** The game only draws portraits when Custom Mode retakes
  them. Until then the picture shows whoever was in that slot before. To refresh it, go to
  **1980s Mode → Custom Mode → Load → Save**. That makes the game retake every portrait from the
  current files.
- **Random clubs.** Changing clubs breaks routines, so they never change.
- **Age.** The game has no age field.
- **Separate confidence, intelligence or reputation values.** The game has no such fields;
  difficulty works through persona, strength and watchers instead.

## Troubleshooting

| Problem | What to do |
|---|---|
| No ENDLESS MODE button and F8 does nothing | Check `LogOutput.log` for `Endless Mode ready`. If it says `Endless Mode couldn't start`, send me the line. |
| "Custom.json has fewer than 21 students" | Open 1980s Mode → Custom Mode in the game and press Save once. |
| The game ended after week 10 anyway | The campaign wasn't running on that profile. On the Campaign tab, check which profile it belongs to. |
| Yellow warning about the week not matching | You loaded a save from a different week. Load the newest save, or use Roll back. |
| The rival's portrait shows someone else | See "not supported" above: Custom Mode → Load → Save retakes portraits. |
| You want your normal Custom Mode back | Campaign tab → Stop playing this campaign. Deleting the campaign also puts your original files back. |
