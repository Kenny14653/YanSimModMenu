// Alternate Timeline Mode, part 2: the timelines (their menu entries) and the scripts of the playable ones.

using System.Collections.Generic;

namespace YanSimModMenu.Story
{
    public class TimelineInfo
    {
        public string Id, Name, Question, Description, Preview, Characters, Differences, Difficulty, Playtime, Features, Setting;
        public string[] EndingTitles;      // shown as ??? until reached
        public bool Playable;              // false: planned, can't be started yet
        public string Requires = "";       // id of a timeline that must be completed first
        public string Script = "";         // the story, for playable timelines
    }

    public static class Timelines
    {
        public static readonly List<TimelineInfo> All = new List<TimelineInfo>
        {
            new TimelineInfo
            {
                Id = "secret_revealed", Name = "The Secret Revealed", Question = "What if a rival discovered Ayano's secret?",
                Setting = "202X, Osana's week",
                Description = "On Monday morning Osana Najimi finds a page that fell out of Ayano's bag: Taro's whole timetable, written out in neat handwriting, with notes about every girl who talks to him. She doesn't go to a teacher. She starts watching.",
                Preview = "Osana: \"Is this yours? ...Why do you know what time Taro leaves the bathroom?\"",
                Characters = "Ayano Aishi, Osana Najimi, Raibaru Fumetsu, Taro Yamada, Info-chan",
                Differences = "Osana knows something is wrong from day one. She grows suspicious when she sees you bloody, armed, or carrying something; when students go missing; and when you lie to her. At high suspicion she follows you, asks around, and gathers evidence. What you say to her matters all week.",
                Difficulty = "Medium", Playtime = "One in-game week (2-4 hours)",
                Features = "Suspicion meter, Osana following and investigating you, branching conversations that remember earlier choices, documents to find, six endings",
                EndingTitles = new[] { "Partners in Crime", "The Blackmailer", "Exposed", "Unresolved Doubts", "A Dangerous Friendship", "Silenced", "The Confession" },
                Playable = true,
                Script = SecretRevealed.Text,
            },
            new TimelineInfo
            {
                Id = "love_never_happened", Name = "The Love That Never Happened", Question = "What if Ryoba never met Jokichi?", Setting = "1980s",
                Description = "Ryoba Aishi grows up without ever meeting Jokichi Yudasei. Someone else catches her eye, and the Aishi condition has to find a different shape.",
                Preview = "Ryoba: \"Mother says the feeling will come. It never did... until today.\"",
                Characters = "Ryoba Aishi, a new love interest, the Aishi family", Differences = "No Jokichi; a new love interest; new rivals and weekly goals",
                Difficulty = "Medium", Playtime = "Planned: a full 1980s-style campaign", Features = "Planned: new love interest, Aishi family conflicts, alternate newspaper, four endings",
                EndingTitles = new[] { "A Different Love", "The Lonely Path", "The Aishi Curse", "A New Beginning" }, Playable = false, Requires = "secret_revealed",
            },
            new TimelineInfo
            {
                Id = "someone_elses_senpai", Name = "Someone Else's Senpai", Question = "What if Senpai fell in love with someone else?", Setting = "202X",
                Description = "Taro has already fallen for another student before Ayano can act. His heart is no longer a prize waiting to be claimed.",
                Preview = "Taro: \"I think... I really like her, you know?\"",
                Characters = "Ayano, Taro, his new love interest", Differences = "Taro is already in love; relationship milestones replace rival weeks",
                Difficulty = "Medium", Playtime = "Planned", Features = "Planned: relationship progression, Ayano's choices, five endings",
                EndingTitles = new[] { "Letting Go", "A New Obsession", "A Different Future", "True Love", "The Other Couple" }, Playable = false, Requires = "secret_revealed",
            },
            new TimelineInfo
            {
                Id = "council_takeover", Name = "The Student Council Takeover", Question = "What if the student council became the main antagonist?", Setting = "202X",
                Description = "The student council notices the pattern behind the incidents at Akademi and starts an investigation of its own, with new rules, patrols and interrogations.",
                Preview = "Megami: \"As of today, every student will account for their whereabouts.\"",
                Characters = "The four council members and Megami Saikou", Differences = "Council authority, loyalty and investigation systems",
                Difficulty = "Hard", Playtime = "Planned", Features = "Planned: council policies, member loyalty, five endings",
                EndingTitles = new[] { "The Council Wins", "The Perfect Student", "Internal Collapse", "The New President", "The Final Investigation" }, Playable = false, Requires = "secret_revealed",
            },
            new TimelineInfo
            {
                Id = "aishi_secret", Name = "The Aishi Family Secret", Question = "What if Akademi discovered the truth about the Aishi family?", Setting = "202X",
                Description = "Old records surface, and the Aishi name starts to mean something at school. Ryoba moves to contain it; Ayano has to decide what she is.",
                Preview = "Newspaper: \"Family Linked To Decades Of Disappearances?\"",
                Characters = "Ayano, Ryoba, the school administration", Differences = "Family reputation and evidence systems",
                Difficulty = "Hard", Playtime = "Planned", Features = "Planned: historical documents, family reputation, five endings",
                EndingTitles = new[] { "The Truth", "Generational Secrets", "The Family Falls", "The Inheritance", "Breaking the Cycle" }, Playable = false, Requires = "secret_revealed",
            },
            new TimelineInfo
            {
                Id = "life_without_senpai", Name = "A Life Without Senpai", Question = "What if Ayano decided to abandon Senpai?", Setting = "202X",
                Description = "Ayano decides not to build her life around Taro. For the first time she has to find out who she is without him.",
                Preview = "Ayano: \"What do people do... when they aren't watching someone?\"",
                Characters = "Ayano, new friends, the Aishi family", Differences = "Personal development replaces rival elimination",
                Difficulty = "Easy", Playtime = "Planned", Features = "Planned: friendships, clubs, grades and personal goals, five endings",
                EndingTitles = new[] { "A Normal Life", "New Love", "The Best Version", "The Unfinished Past", "The Aishi Rebellion" }, Playable = false, Requires = "secret_revealed",
            },
        };

        public static TimelineInfo Get(string id) { return All.Find(t => t.Id == id); }
    }

    // ======================================================================
    //  TIMELINE 2: THE SECRET REVEALED (Osana's week, 202X)
    //  Days: 1 Monday ... 5 Friday. Times are hours (12.5 = 12:30 PM).
    //  World names (from the game): day, hour, near (metres to Osana), sees (Osana can see Ayano),
    //  alive (Osana alive), murders, deaths_today, reputation, bloody, armed, insane, carrying,
    //  senpai_near, rival_witnessed, playing.
    //  The game also raises suspicion by itself (see TimelineMode.cs: what Osana sees, missing students,
    //  rumors) and adds evidence while she investigates.
    // ======================================================================
    public static class SecretRevealed
    {
        public const string Text = @"
timeline secret_revealed
var suspicion 0
var trust 0
var evidence 0
var lies 0
gameflag broke_deal

char Osana 11
char Raibaru 10
char Taro 1
char Info-chan 100

doc page ""The page Osana found""
A page torn from a small notebook, folded in four. The handwriting is very neat.
7:05 - Senpai arrives. Takes the left path past the fountain.
8:00 - Senpai sits by the window. Third seat. Do not let anyone take the second seat.
12:30 - Senpai eats on the rooftop WITH HER. Find out what she puts in the bento.
3:30 - Senpai walks her home. Every day. EVERY DAY.
At the bottom, pressed so hard the pen tore the paper: She has to go.
enddoc

doc infochan1 ""Message from Info-chan""
From: Info-chan
You dropped something important, Ayano. Osana Najimi picked it up in front of the shoe lockers at 7:10 AM.
She hasn't shown it to anyone. Yet.
She's the kind of girl who can't let go of a mystery... or of Taro.
Whatever you do this week, do it carefully. I'm watching too.
enddoc

doc notebook ""Osana's notebook (borrowed)""
A pink notebook with a cat sticker. Most of it is homework. The last pages are not.
- Ayano Aishi. Class 2-1. Quiet. Too quiet? Always near Taro. ALWAYS.
- Monday: She lied about the page? Or I misread? Check handwriting.
- Raibaru says I'm paranoid. Raibaru says that about everything.
- If something happens to me, this notebook is in my desk. (Why did I write that. That's stupid.)
enddoc

doc report ""Osana's investigation notes""
Interviews (written in a hurry):
Class 3-2 boy: saw Ayano near the incinerator 'a lot'.
Cooking club girl: Ayano asked her what Osana likes to eat. Why would she ask that?
Gardening club: someone has been digging in the garden after school.
Conclusion: I need one more thing. Something nobody can argue with.
enddoc

doc letter ""An unsent letter""
Found tucked inside Osana's English textbook.
Taro, you idiot. You never notice anything. Not when someone stares at you, not when someone writes down your whole day, not when I spend three hours on a stupid bento.
I'm not going to say it. I'm going to say it on Friday. Under the tree. If I chicken out, burn this.
- O.
enddoc

doc diary ""Osana's diary, Thursday""
Today Ayano and I talked on the roof until the sun went down. She is the strangest person I have ever met.
She told me she doesn't know what normal feels like. I think she meant it.
I don't know if I should be scared of her or sorry for her. Maybe both.
I haven't told Raibaru. I don't know why.
enddoc

ending partners normal ""Partners in Crime"" grade B
summary: Osana keeps your secret - and starts keeping score. She tells herself she is only protecting Taro, and that the girls who disappear around him deserved it. Every week she asks a little less about what you did.
future: Two girls who should never have trusted each other now cannot afford to stop. Taro never notices anything.
endending

ending blackmailer normal ""The Blackmailer"" grade C
summary: Osana holds the page, the notebook and the rest of it over your head. You keep away from Taro; she keeps quiet. For now.
future: A secret shared is a leash. Some week, one of you will have to let go of it - and only one of you will walk away.
endending

ending exposed normal ""Exposed"" grade D
summary: Osana goes to the teachers with everything she has. The page, the notes, what she saw. The police arrive before the end of the day.
future: The Aishi name is in every newspaper by Saturday. Taro never learns how much of his life was written down by someone else.
endending

ending doubts normal ""Unresolved Doubts"" grade B
summary: Friday ends without a confrontation. Osana never finds the one thing nobody can argue with, and she never quite stops looking.
future: The page stays folded in her desk. Every time Ayano walks past, Osana's eyes follow her a second too long.
endending

ending friendship secret ""A Dangerous Friendship"" grade A
summary: You never lie to her, and she never tells. Somewhere between the roof and the walk home, suspicion turned into something neither of you has a word for.
future: Osana knows exactly what you are, and she chooses to stay. That might be the most dangerous thing anyone has ever done at Akademi.
endending

ending silenced secret ""Silenced"" grade C
summary: The girl who found the page will never show it to anyone. The page itself is still somewhere in her desk.
future: Raibaru keeps asking questions. So does Info-chan. Secrets have a way of outliving the people who kept them.
endending

ending confession true ""The Confession"" grade S
summary: You tell Osana everything, on your own, before she can prove it. She does not run. She asks you, very quietly, whether you want to stop. And for the first time, you answer honestly.
future: Osana confesses to Taro under the tree. Ayano watches from far away, and for once, does nothing at all. It is the hardest thing she has ever done. It is the start of something else.
endending

# ------------------------------------------------------------------ MONDAY
event opening
when playing && day == 1 && hour < 8.6
narr: Monday. 7:10 AM. Something is wrong: your notebook page about Senpai's day is gone.
narr: Through the window of the shoe lockers you see her. Osana Najimi. Holding a folded page. Reading it. Reading it again.
narr: She looks up. For one second, your eyes meet. Then she puts the page in her bag and walks away very fast.
doc page
objective Find out what Osana will do with the page. She will want to talk.
set suspicion = 10
endevent

event mon_glance
when playing && alive && day == 1 && hour >= 7.2 && hour < 13 && near < 6 && sees && fired.opening
Osana: ...
Osana: It's you, isn't it. Ayano. From 2-1.
Osana: Don't look at me like that. I'm not scared of you. I just... We'll talk later. At lunch. Don't make it weird.
endevent

event mon_talk
when playing && alive && day == 1 && hour >= 13 && hour < 18 && near < 4.5
priority 5
Osana: Hey. You. Come here a second.
Osana: I found this in front of the shoe lockers this morning.
narr: She holds up the page. Your handwriting. Senpai's timetable. The last line.
Osana: Is this yours? ...Why do you know what time Taro leaves the bathroom?
choice ""It's mine. I... really admire him. I know how it looks."" -> honest
choice ""I've never seen that before."" -> lie
choice ""Where did you get that? Give it back. Now."" -> angry
choice ""Someone's been leaving those around. I think someone is stalking Senpai."" -> frame
:honest
Ayano: It's mine. I admire him. I know how it looks.
Osana: ""She has to go"" - that's admiring?! Who has to go? Me?!
Ayano: It's just a stupid thing I wrote when I was upset. I'm sorry.
Osana: ...You're really weird, you know that? But at least you didn't lie.
set trust += 5
set suspicion += 5
flag honest
goto done
:lie
Ayano: I've never seen that before.
Osana: Really. Because it fell out of YOUR bag. I saw it happen.
Osana: Fine. Fine! Keep lying. I'll find out anyway.
set suspicion += 15
set lies += 1
flag lied
goto done
:angry
Ayano: Give it back.
Osana: E-excuse me?! Don't order me around! It's evidence now!
narr: She steps back, clutching her bag. Two students turn to look.
set trust -= 10
set suspicion += 15
flag angry
goto done
:frame
Ayano: There have been pages like that around school. I think someone is following Senpai. I've been trying to find out who.
Osana: ...Someone's stalking Taro?! Why didn't you tell anyone?
Ayano: Who would believe me?
Osana: Hmph. Fine. But if I find out you're making this up...
if reputation < -20 -> frame_bad
set suspicion -= 5
set lies += 1
flag frame_stalker
goto done
:frame_bad
narr: She doesn't believe you. Your reputation follows you everywhere.
set suspicion += 10
set lies += 1
flag frame_stalker
:done
Osana: I'm keeping this page. Don't even think about taking it.
objective Keep Osana from turning suspicion into proof. Her suspicion grows when she sees you bloody, armed, carrying something, or acting strange.
endevent

event mon_infochan
when playing && day == 1 && hour >= 16 && fired.mon_talk
narr: Your phone buzzes. A message from an unknown number.
doc infochan1
endevent

# ------------------------------------------------------------------ TUESDAY
event tue_morning
when playing && alive && day == 2 && hour >= 7.1 && hour < 13 && near < 6 && fired.mon_talk
if flag.lied -> lied
if flag.angry -> angry
if flag.frame_stalker -> frame
Osana: Morning. I thought about what you said yesterday.
Osana: I still think it's creepy. But... you told me the truth. That's more than most people do.
choice ""Thank you for not telling anyone."" -> thanks
choice ""Why do you care so much?"" -> why
:thanks
Osana: I didn't say I wouldn't. I said I haven't. Yet.
set trust += 5
end
:why
Osana: Because it's TARO. I've known him since we were five. Somebody has to look out for that idiot.
set trust += 3
end
:lied
Osana: I compared the handwriting on the page with your homework in the class box. They're the same.
Osana: So you lied to me. Great. Just great.
choice ""All right. It's mine. I panicked."" -> admit
choice ""Lots of people write like that."" -> double
:admit
Osana: ...Fine. At least now you're honest. Don't do it again.
set lies -= 1
set suspicion -= 5
set trust += 3
unflag lied
flag honest
end
:double
Osana: Wow. Okay. Keep digging, Ayano.
set suspicion += 10
set lies += 1
end
:angry
Osana: Don't. Talk to me. Raibaru is right there, by the way, so don't try anything.
narr: Raibaru Fumetsu is watching you from the doorway with her arms folded.
Raibaru: Is she bothering you, Osana?
Osana: Not yet.
set suspicion += 5
end
:frame
Osana: I told Raibaru about the stalker. She's going to keep an eye out.
Osana: So if it's you... she'll see.
set suspicion += 5
flag raibaru_watch
endevent

event tue_rumor
when playing && alive && day == 2 && hour >= 12 && murders >= 1 && near < 5
Osana: Did you hear? Someone didn't come home last night. People are saying all kinds of things.
Osana: Some people are saying your name, Ayano.
choice ""That's horrible. I hope they're okay."" -> worry
choice ""People say a lot of things."" -> cold
choice ""Have you looked at the delinquents? They're always fighting."" -> blame
:worry
if insane -> creepy
Osana: ...Yeah. Me too.
set trust += 3
end
:creepy
narr: You try to look worried. Osana takes a step back.
Osana: Why are you smiling like that?
set suspicion += 15
end
:cold
Osana: That's all you have to say?
set suspicion += 10
end
:blame
Osana: Huh. Maybe. Maybe not.
set lies += 1
set suspicion += 5
flag blamed_others
endevent

event tue_overhear
when playing && alive && day == 2 && hour >= 15.4 && suspicion >= 25
narr: From the end of the hallway you hear Osana's voice.
Osana: Raibaru, I need a favor. Keep an eye on Ayano Aishi. Don't ask why. Just... tell me where she goes.
Raibaru: Osana, is this about Taro again?
Osana: It's ALWAYS about Taro! ...I mean - just do it, okay?
narr: In the empty classroom later, Osana's notebook is lying on her desk.
doc notebook
flag raibaru_watch
set evidence += 1
endevent

event tue_invite
when playing && alive && day == 2 && hour >= 15.4 && trust >= 10 && !flag.lied && near < 5
Osana: Hey. Are you good at English?
Osana: I'm not asking because I like you. I'm asking because I'm going to fail the quiz on Thursday.
choice ""I'll help you study. Wednesday, after school?"" -> yes
choice ""I'm busy."" -> no
:yes
Osana: ...Fine. Wednesday. Don't be late. And don't tell Taro.
flag study
set trust += 5
end
:no
Osana: Whatever. Forget I asked.
set trust -= 3
endevent

# ------------------------------------------------------------------ WEDNESDAY
event wed_confront
when playing && alive && day == 3 && hour >= 13 && hour < 18 && near < 4
priority 8
Osana: Okay. No more games.
Osana: The page. The way you look at Taro. The way you look at ME. Students disappearing.
if evidence >= 1 -> evidence
Osana: I can't prove anything. But I know something is wrong with you, Ayano. So I'm asking once.
goto ask
:evidence
Osana: I've been writing it all down. Raibaru has been watching. I'm close, Ayano.
:ask
Osana: What are you hiding?
choice ""The truth. All of it. Not here - but I'll tell you."" -> truth
choice ""Nothing. You've made yourself paranoid over a scrap of paper."" if lies < 2 -> convince
choice ""Nothing. You've made yourself paranoid over a scrap of paper."" if lies >= 2 -> convince_fail
choice ""What if we stopped fighting? We could be friends."" -> friends
choice ""Keep asking questions and you'll regret it."" -> threaten
choice ""You were right about the stalker. I know who it is."" if flag.frame_stalker -> manipulate
choice ""...Do what you want. Tell whoever you want."" -> giveup
:truth
Ayano: I'm not like other people, Osana. I don't feel things the way they do. Except for him.
narr: You tell her about the feeling. About the colors coming back when he's near. About what you're afraid you'll do. You don't tell her about everything you have already done.
if trust >= 15 -> truth_ok
Osana: That's... You're serious. Oh my god, you're serious.
Osana: I need to think. Don't follow me.
set suspicion += 15
flag confessed
end
:truth_ok
Osana: ...That's the scariest thing anyone has ever said to me.
Osana: But you said it. You didn't have to. Okay. Okay. I won't tell anyone. Not yet.
set trust += 20
flag confessed
end
:convince
Ayano: You found a weird page and you've been seeing ghosts ever since. Look at yourself, Osana.
Osana: I... maybe. Maybe I am being stupid.
set suspicion -= 20
flag convinced
end
:convince_fail
Ayano: You're being paranoid.
Osana: You've lied to me twice. Don't you DARE call me paranoid.
set suspicion += 15
end
:friends
Osana: Friends? With YOU?
Osana: ...I'll think about it. But I'm still watching you.
set trust += 10
flag friend_offer
end
:threaten
narr: You step close. Close enough that she can't look away.
Osana: Are you... threatening me?
narr: She's shaking. But she doesn't step back.
Osana: Now I KNOW. Thank you, Ayano. You just told me everything.
set trust -= 30
set suspicion += 20
flag threatened
end
:manipulate
Ayano: It's one of the boys in 3-2. He's been following Taro home. I saw him take pictures.
Osana: Which boy?! I'll - I'll kill him! ...Not literally.
narr: She storms off to find a boy who has done nothing at all.
set suspicion -= 15
set lies += 1
flag manipulated
end
:giveup
Osana: ...What?
Osana: You're not even going to try?
set suspicion += 30
flag gave_up
endevent

event wed_study
when playing && alive && day == 3 && hour >= 15.4 && flag.study && near < 6
Osana: You came. ...Sit. Don't touch my pencils.
narr: For an hour you go through irregular verbs. She is terrible at them. She laughs at herself, once, and seems surprised by it.
Osana: Can I ask you something? You and Taro. What is it about him?
choice ""He makes the world feel real. Nothing else does."" -> honest
choice ""It's nothing. I barely know him."" -> deny
choice ""You love him too. You should tell him."" -> blessing
:honest
Osana: ...That's not a crush. That's something else.
set trust += 5
set suspicion += 5
end
:deny
Osana: Liar. But okay.
set lies += 1
end
:blessing
Osana: W-what?! I don't - it's not like that! ...Is it that obvious?
Osana: Friday. I'm going to tell him on Friday. Under the cherry tree. If I don't chicken out.
narr: She shows you a letter she never sent.
doc letter
set trust += 15
flag blessing
endevent

event wed_tail
when playing && alive && day == 3 && hour >= 16 && suspicion >= 50 && !fired.wed_study
toast Osana is following you.
narr: Footsteps behind you. When you turn, Osana is pretending to read the notice board.
Osana: What? It's a free country. I can walk where I want.
do tail 45
endevent

# ------------------------------------------------------------------ THURSDAY
event thu_investigation
when playing && alive && day == 4 && hour >= 8 && suspicion >= 60
narr: Osana spends the morning going from class to class with her notebook, asking questions. People point at you while she writes.
doc report
set evidence += 1
endevent

event thu_tail
when playing && alive && day == 4 && hour >= 13.5 && suspicion >= 50
toast Osana is following you again.
do tail 60
endevent

event thu_blackmail
when playing && alive && day == 4 && hour >= 13 && near < 5 && flag.threatened && evidence >= 1
priority 6
Osana: I made copies. Of the page, of my notes, everything. If anything happens to me, they go to the police. Raibaru knows where.
Osana: So here's how this works now. You stay away from Taro. Five metres. Always. You don't talk to him, you don't follow him, you don't look at him.
Osana: And maybe I keep my mouth shut.
choice ""...Fine."" -> agree
choice ""You won't do it. You don't have the nerve."" -> defy
:agree
flag blackmail
objective Stay away from Taro until Friday is over. Osana is watching.
do keep_away
end
:defy
Osana: Try me.
set suspicion += 10
flag defied
endevent

event thu_partners
when playing && alive && day == 4 && hour >= 13 && near < 5 && flag.confessed && trust >= 30
priority 6
Osana: I didn't sleep. I kept thinking about what you said.
Osana: Here's the thing. I don't want Taro to get hurt. And there are a LOT of girls looking at Taro.
Osana: If you... help me keep them away from him... I'll keep your secret. Nobody else has to get hurt. Deal?
choice ""Deal."" -> deal
choice ""No. I'm not doing this with you."" -> nodeal
:deal
Osana: Don't make me regret this.
flag partners
set trust += 10
end
:nodeal
Osana: ...Then I don't know what we are.
endevent

event thu_roof
when playing && alive && day == 4 && hour >= 15.4 && trust >= 40 && !flag.threatened && near < 6
priority 4
Osana: Come up to the roof with me. I want to show you something. Don't be weird about it.
narr: The sun goes down over the city. She doesn't say anything for a long time.
Osana: You know what's funny? You're the only person I've talked to all week who didn't pretend.
Osana: Raibaru thinks I'm obsessed with you. Maybe I am. Not like that! Just... I want to understand you.
choice ""I don't know what normal feels like, Osana."" -> open
choice ""You shouldn't get close to me."" -> warn
:open
Osana: ...Then maybe I'll show you.
narr: She pushes her pink notebook across to you. ""You might as well read what I wrote about you. It's only fair.""
doc notebook
doc diary
flag closeness
set trust += 15
end
:warn
Osana: Too late, idiot.
flag closeness
set trust += 5
endevent

# ------------------------------------------------------------------ ANY TIME
event witnessed
when playing && alive && rival_witnessed
priority 20
narr: Osana saw it. She saw everything.
Osana: I KNEW IT. I knew it, I knew it -
set suspicion = 100
set evidence += 3
flag saw_crime
endevent

event silenced
when playing && !alive && fired.mon_talk
priority 30
narr: Osana Najimi will not be telling anyone anything.
ending silenced
endevent

event broke_deal
when playing && alive && flag.blackmail && flag.broke_deal
priority 15
Osana: Five metres, Ayano. I SAID five metres.
Osana: Deal's off.
set suspicion = 100
set evidence += 2
unflag blackmail
endevent

# ------------------------------------------------------------------ FRIDAY
event fri_final
when playing && alive && day == 5 && ((hour >= 15.4 && near < 6) || hour >= 17.6)
priority 10
narr: Friday. After school. Osana finds you before you can find her.
if flag.saw_crime -> exposed
if flag.gave_up -> exposed
if suspicion >= 100 && evidence >= 3 && !flag.partners -> exposed
if flag.blackmail -> blackmail
if flag.partners -> partners
if flag.confessed && flag.blessing && flag.closeness && murders == 0 && doc.letter && doc.diary && doc.notebook -> true_path
if flag.closeness && trust >= 50 && lies == 0 && suspicion < 40 -> friendship
if flag.confessed && trust >= 50 -> confession_choice
goto doubts
:exposed
Osana: I'm done, Ayano. I'm going to the teachers. I have the page, my notes, and everything I saw.
Osana: Don't come near me.
ending exposed
:blackmail
Osana: You kept your distance. Good girl. Same rules next week. And the week after that.
ending blackmailer
:partners
Osana: So. Nobody touched Taro this week. I guess that means we did it.
Osana: Don't smile at me like that. It's creepy. ...Same time next week?
ending partners
:true_path
Osana: Before I go to the tree... I wanted to ask you something.
Osana: Do you want to stop? Being like this. If you could.
choice ""Yes. I don't know how. But yes."" -> confession
choice ""Go. Tell him. I won't stop you. I'll be here after."" -> friendship_end
:confession_choice
Osana: You told me the truth on Wednesday. I haven't told anyone. I don't know what that makes me.
choice ""It makes you braver than me."" -> partners_soft
choice ""Then let's not stop telling each other the truth."" -> doubts_soft
:partners_soft
Osana: Don't make me cry, you weirdo. ...Fine. Your secret's safe. As long as Taro's safe.
ending partners
:doubts_soft
Osana: ...Okay. But I'm still keeping the page.
ending doubts
:confession
narr: You tell her everything. Everything you have done, and everything you wanted to do. It takes a long time.
Osana: Thank you. For telling me.
Osana: I'm still going to the tree. And you're going to watch from far away, and you're not going to do anything. Promise me.
Ayano: I promise.
ending confession
:friendship_end
Osana: ...You're the strangest friend I've ever had. Wish me luck, okay?
ending friendship
:friendship
Osana: I'm not going to the tree today. I don't know why. I just... want to walk home with you instead.
ending friendship
:doubts
Osana: I know there's something. I know it. I just can't prove it.
Osana: This isn't over, Ayano.
ending doubts
endevent
";
    }
}
