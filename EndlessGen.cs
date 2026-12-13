// Endless Mode, part 2: making rivals and students, checking them, and advancing the week.
// No Unity here either: the game is reached through IGameState (EndlessMode.cs implements it).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YanSimModMenu.Endless
{
    [Flags]
    public enum StudentStatus { None = 0, Dead = 1, Dying = 2, Kidnapped = 4, Expelled = 8, Arrested = 16, Missing = 32, Prisoner = 64 }

    // What Endless Mode needs from the running game.
    public interface IGameState
    {
        int RivalEliminationID { get; }      // RivalEliminationType of the week that just ended
        int SpecificEliminationID { get; }   // RivalSpecificEliminationType
        int PoliceVisits { get; }
        StudentStatus Status(int id);
        void ResetStudent(int id);           // forget everything the game recorded about this student ID
    }

    public static partial class Gen
    {
        public static Action<string> Log = s => { };

        public static readonly string[] DifficultyNames = { "Very Easy", "Easy", "Normal", "Hard", "Very Hard" };
        public static readonly string[] PersonaEnum =
        {
            "None", "Loner", "TeachersPet", "Heroic", "Coward", "Evil", "SocialButterfly", "Lovestruck",
            "Dangerous", "Strict", "PhoneAddict", "Fragile", "Spiteful", "Sleuth", "Vengeful", "Protective",
            "Violent", "LandlineUser", "Nemesis"
        };
        public static readonly string[] PersonaNames =
        {
            "None", "Loner", "Teacher's Pet", "Heroic", "Coward", "Evil", "Social Butterfly", "Lovestruck",
            "Dangerous", "Strict", "Phone Addict", "Fragile", "Spiteful", "Sleuth", "Vengeful", "Protective",
            "Violent", "Landline User", "Nemesis"
        };
        public static readonly string[] TopicNames =
        {
            "", "Cooking", "Drama", "Occult", "Art", "Music", "Martial Arts", "Photography", "Science", "Sports",
            "Gardening", "Video Games", "Anime", "Cosplay", "Memes", "Kittens", "Justice", "Violence",
            "Reading", "Fashion", "Family", "Gossip", "School", "Solitude", "Nature", "Money"
        };
        public static readonly string[] ElimNames =
        {
            "", "Attacked", "Befriended", "Betrayed", "Bullied", "Burned", "Crushed", "Drowned", "Electrocuted", "Expelled",
            "Fan", "Framed", "Kidnapped", "Matchmade", "Murder-suicide", "Poisoned", "Pool", "Pushed", "Rejected",
            "Suicide", "Exploded", "Frozen", "Smothered"
        };
        public static readonly string[] OutcomeNames =
        {
            "Unknown", "Murdered", "Murdered (witnessed)", "Arrested", "Befriended", "Expelled", "Matchmade", "Rejected",
            "Ruined", "Suicide (bullied)", "Suicide (staged)", "Vanished", "Accident"
        };
        static readonly int[] ClubTopic = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 0, 0, 0, 0 };
        static readonly string[] FreeTimeDest = { "Hangout", "Patrol", "LunchSpot" };
        static readonly int[] WatcherPersonas = { 3, 13, 9, 15 };   // Heroic, Sleuth, Strict, Protective
        static readonly int[] NoWatcherClubs = { 12, 13, 14 };      // Council, Bully, Delinquent

        // Methods that suit each slot (her spots and routine); the game's own picks first.
        static readonly int[][] RivalFitMethods =
        {
            new[] { 18, 4, 13, 2, 12, 1 }, new[] { 5, 20, 18, 1, 17 }, new[] { 6, 22, 11, 12, 9 }, new[] { 15, 17, 6, 21, 18 },
            new[] { 7, 8, 4, 9, 13 }, new[] { 8, 6, 5, 4, 18 }, new[] { 9, 11, 15, 17, 21 }, new[] { 4, 13, 18, 3, 19 },
            new[] { 13, 7, 4, 14, 8 }, new[] { 2, 3, 12, 14, 22, 1 },
        };

        static readonly string[] Surnames =
        {
            "Aoki", "Arai", "Fujita", "Fukuda", "Goto", "Hara", "Hasegawa", "Hayashi", "Hirano", "Ikeda", "Inoue", "Ishida",
            "Ishikawa", "Ito", "Kato", "Kikuchi", "Kimura", "Kinoshita", "Kobayashi", "Kondo", "Kubo", "Maeda", "Masuda",
            "Matsuda", "Matsumoto", "Miura", "Miyamoto", "Mori", "Murakami", "Nakajima", "Nakamura", "Nakano", "Nishimura",
            "Noguchi", "Ogawa", "Okada", "Okamoto", "Ono", "Ota", "Saito", "Sakai", "Sakamoto", "Sasaki", "Sato", "Shimizu",
            "Sugiyama", "Suzuki", "Takahashi", "Takeda", "Tamura", "Tanaka", "Taniguchi", "Ueda", "Wada", "Watanabe",
            "Yamada", "Yamaguchi", "Yamamoto", "Yamashita", "Yoshida", "Yoshikawa", "Kurosawa", "Shirakawa", "Amano", "Hoshino",
            "Asano", "Endo", "Fujii", "Hamada", "Hattori", "Iwasaki", "Kaneko", "Kawaguchi", "Kojima", "Matsui", "Mizuno",
            "Morita", "Nagai", "Nomura", "Ogura", "Sano", "Shibata", "Sugawara", "Takagi", "Tsuda", "Uchida", "Yano"
        };
        static readonly string[] GirlNames =
        {
            "Akemi", "Ayaka", "Chiharu", "Chika", "Emiko", "Eri", "Fumiko", "Hana", "Haruka", "Hikari", "Hitomi", "Izumi",
            "Junko", "Kaede", "Kanako", "Kaori", "Kasumi", "Kazuko", "Keiko", "Kiyomi", "Kumiko", "Mai", "Mariko", "Masako",
            "Megumi", "Michiko", "Midori", "Mika", "Minako", "Misaki", "Miyuki", "Momoko", "Nanami", "Naoko", "Natsuki",
            "Noriko", "Reiko", "Rie", "Rumiko", "Sachiko", "Sakura", "Sayaka", "Setsuko", "Shiori", "Sumire", "Tamaki",
            "Tomoko", "Yoko", "Yoshiko", "Yuka", "Yukari", "Yuko", "Yumi", "Yuri", "Akane", "Ayumi", "Etsuko", "Hiromi",
            "Atsuko", "Chieko", "Harumi", "Kyoko", "Mayumi", "Nobuko", "Sanae", "Tomoe", "Wakana", "Yasuko", "Rika",
            "Asami", "Fuyuko", "Kiriko", "Madoka", "Nozomi", "Ritsuko", "Satsuki", "Shizuka", "Takako", "Yuriko"
        };
        static readonly string[] BoyNames =
        {
            "Akira", "Daichi", "Daisuke", "Eiji", "Fumio", "Goro", "Hajime", "Haruto", "Hideki", "Hiroshi", "Ichiro", "Isamu",
            "Jiro", "Jun", "Kazuo", "Keiji", "Kenji", "Kenta", "Koji", "Makoto", "Masaru", "Minoru", "Noboru", "Osamu",
            "Ryo", "Ryota", "Satoshi", "Shigeru", "Shin", "Shota", "Susumu", "Takashi", "Takeshi", "Taro", "Tatsuya",
            "Tetsuya", "Tomoya", "Toru", "Tsuyoshi", "Yasuo", "Yoshio", "Yuji", "Yusuke", "Yutaka", "Kaito", "Ren",
            "Hayato", "Kazuki", "Masato", "Nobuyuki", "Ryuji", "Seiji", "Tadashi", "Tomohiro", "Yoshiki", "Akihiko"
        };

        static T Pick<T>(Random r, IList<T> list) { return list[r.Next(list.Count)]; }

        public class Archetype
        {
            public string Key, Label, Tag;
            public int[] Likes, Dislikes;
            public string[] Desc, Back;
        }

        static Archetype A(string key, string label, string tag, int[] likes, int[] dislikes, string[] desc, string[] back)
        {
            return new Archetype { Key = key, Label = label, Tag = tag, Likes = likes, Dislikes = dislikes, Desc = desc, Back = back };
        }

        // Topic IDs: 1 Cooking 2 Drama 3 Occult 4 Art 5 Music 6 Martial Arts 7 Photography 8 Science 9 Sports
        // 10 Gardening 11 Video Games 12 Anime 13 Cosplay 14 Memes 15 Kittens 16 Justice 17 Violence 18 Reading
        // 19 Fashion 20 Family 21 Gossip 22 School 23 Solitude 24 Nature 25 Money
        static readonly Archetype[][] RivalArchetypes =
        {
            new[] {  // week 1: chats in the plaza
                A("social", "Popular and outgoing", "social", new[] { 21, 19, 5, 20 }, new[] { 23, 3, 17 },
                  new[] { "Bubbly and impossible to dislike, she collects friends the way other girls collect stickers.",
                          "The center of every conversation, she hears every rumor at school before it spreads." },
                  new[] { "Her family moved house every year when she was small, so she learned to make friends fast.",
                          "She grew up helping at her parents' busy tea shop, chatting with customers from the age of six." }),
                A("sweet", "Sweet and innocent", "sweet", new[] { 15, 1, 20, 24 }, new[] { 17, 21, 14 },
                  new[] { "Gentle, trusting and a little naive, she believes the best about everyone she meets.",
                          "Soft-spoken and endlessly kind, she apologizes to doors she bumps into." },
                  new[] { "The youngest of five sisters, she has been protected her whole life and has never seen the world's ugly side.",
                          "She grew up on a quiet farm in the countryside and still writes letters to her grandmother every week." }),
                A("queenbee", "Manipulative queen bee", "schemer", new[] { 21, 19, 25 }, new[] { 16, 22, 23 },
                  new[] { "Sweet to your face and merciless behind your back, she quietly rules the school's social scene.",
                          "Charming, popular and always smiling, she decides who is in and who is out." },
                  new[] { "She learned in middle school that a well-placed rumor is more powerful than any grade.",
                          "Her mother is a famous socialite, and she has been studying how to work a room since she could walk." }),
            },
            new[] {  // week 2: tomboy with a reckless hobby
                A("tomboy", "Rebellious tomboy", "rebel", new[] { 9, 6, 11, 17 }, new[] { 19, 2, 22 },
                  new[] { "Loud, blunt and fearless, she would rather arm-wrestle the boys than gossip with the girls.",
                          "A scrappy tomboy who has never backed down from a dare in her life." },
                  new[] { "Raised by her father, a motorcycle mechanic, she grew up surrounded by engines and motor oil.",
                          "She has three older brothers and learned early that she had to fight for everything." }),
                A("daredevil", "Thrill-seeking daredevil", "rebel", new[] { 9, 8, 24, 7 }, new[] { 22, 18, 23 },
                  new[] { "She lives for the next thrill, and her favorite hobby involves fireworks she definitely shouldn't own.",
                          "Restless and reckless, she climbs anything tall and lights anything that will burn." },
                  new[] { "Her uncle runs a fireworks workshop, and she has been sneaking into it since she was nine.",
                          "She broke her arm three times before she turned twelve and has the scars to brag about." }),
            },
            new[] {  // week 3: library volunteer
                A("mysterious", "Quiet and mysterious", "quiet", new[] { 18, 3, 23, 4 }, new[] { 21, 9, 14 },
                  new[] { "She rarely speaks, and when she does, people remember it. Nobody knows much about her.",
                          "Pale, silent and unreadable, she seems to know things she shouldn't." },
                  new[] { "She transferred from a girls' school in the mountains and has never said why she left.",
                          "Her family runs an old shrine, and strange stories follow her wherever she goes." }),
                A("awkward", "Shy and socially awkward", "quiet", new[] { 18, 12, 11, 15 }, new[] { 21, 19, 2 },
                  new[] { "Painfully shy, she stammers when spoken to and hides behind whatever book she is reading.",
                          "She is brilliant on paper and hopeless in conversation, and she knows it." },
                  new[] { "She spent most of middle school in the hospital and made friends with characters in novels instead.",
                          "An only child of two busy doctors, she grew up talking mostly to the family cat." }),
                A("writer", "Artistic aspiring novelist", "artist", new[] { 18, 4, 2, 23 }, new[] { 25, 9, 14 },
                  new[] { "A dreamy aspiring novelist who scribbles notes about everyone she watches.",
                          "She sees a story in everything, and her classmates keep turning up in her notebooks." },
                  new[] { "She won a national essay contest at twelve and has been rewriting the same mystery novel ever since.",
                          "Her late father was a newspaper columnist, and she still keeps his old typewriter on her desk." }),
            },
            new[] {  // week 4: athlete who cooks her own food and stretches on the track
                A("athlete", "Athletic and competitive", "athlete", new[] { 9, 1, 24, 6 }, new[] { 11, 23, 14 },
                  new[] { "Competitive to the bone, she treats every race, test and argument as something to win.",
                          "A tireless runner chasing a place on the national team." },
                  new[] { "Her older brother made the national team, and she has been chasing his records ever since.",
                          "She started running to escape a noisy home and never stopped." }),
                A("disciplined", "Disciplined perfectionist", "athlete", new[] { 9, 1, 22, 24 }, new[] { 21, 11, 25 },
                  new[] { "Up before dawn every day, she plans her meals, her training and her life down to the minute.",
                          "Strict with herself and everyone around her, she cooks every one of her own meals." },
                  new[] { "A knee injury nearly ended her running career in middle school; she fought her way back and never slowed down again.",
                          "Her grandmother was an Olympic gymnast, and the family expects great things." }),
            },
            new[] {  // week 5: sunbathes by the pool
                A("heiress", "Spoiled heiress", "rich", new[] { 25, 19, 21 }, new[] { 22, 1, 10 },
                  new[] { "Used to getting everything she wants, she treats the school like her family's private resort.",
                          "Spoiled, glamorous and bored by anything that isn't about her." },
                  new[] { "Heiress to a department-store fortune, she has never once carried her own bag.",
                          "Her father owns half the hotels in the prefecture, and she makes sure everyone knows it." }),
                A("elegant", "Elegant and aloof", "elegant", new[] { 19, 4, 5, 25 }, new[] { 14, 11, 17 },
                  new[] { "Cool, polished and untouchable, she treats most of her classmates as if they were furniture.",
                          "Graceful and distant, she seems to float above the rest of the school." },
                  new[] { "She was raised abroad by a strict governess and came back to Japan speaking three languages.",
                          "She spent her childhood in boarding schools in Switzerland and finds Japanese schools painfully ordinary." }),
            },
            new[] {  // week 6: rehearses on stage
                A("idol", "Bubbly aspiring idol", "performer", new[] { 5, 2, 19, 12 }, new[] { 23, 8, 3 },
                  new[] { "Bright, loud and always performing, she is certain she will be famous before she graduates.",
                          "She sings in the hallways, dances between classes and signs autographs nobody asked for." },
                  new[] { "She has auditioned for every talent agency in Tokyo, and three have already called her back.",
                          "She won a children's singing contest on television at eight and has been chasing that spotlight ever since." }),
                A("actress", "Dramatic actress", "performer", new[] { 2, 13, 18, 5 }, new[] { 9, 8, 14 },
                  new[] { "Every hallway is her stage; she can cry on cue and does so more often than strictly necessary.",
                          "Theatrical in everything, she narrates her own life as if the audience were watching." },
                  new[] { "Her mother was a famous stage actress in the sixties, and she intends to be even bigger.",
                          "She has played the lead in every school play since kindergarten and doesn't plan to stop now." }),
                A("rocker", "Rebellious rock singer", "rebel", new[] { 5, 19, 23 }, new[] { 22, 16, 10 },
                  new[] { "She sings in a rock band nobody at school is supposed to know about, and has the leather jacket to prove it.",
                          "Moody and magnetic, she writes songs about everything that annoys her, which is most things." },
                  new[] { "She ran away from home at fourteen to follow a band on tour and has never quite come back.",
                          "Her parents want her to take over the family bank; she wants to play stadiums." }),
            },
            new[] {  // week 7: top student, helps the teachers
                A("genius", "Intelligent and academic", "brain", new[] { 22, 8, 18, 16 }, new[] { 14, 11, 21 },
                  new[] { "The top student in her year, she corrects the teachers' math under her breath.",
                          "Brilliant and a little bit smug about it, she has never scored less than perfect." },
                  new[] { "Both of her parents are university professors, and dinner at her house is basically a seminar.",
                          "She skipped a grade in elementary school and has been the youngest in every room since." }),
                A("pet", "Teacher's pet perfectionist", "brain", new[] { 22, 16, 20, 10 }, new[] { 17, 14, 21 },
                  new[] { "She hands in homework a week early and reminds the teacher when they forget to assign any.",
                          "Polite, tidy and painfully earnest, she is every teacher's favorite and every slacker's nightmare." },
                  new[] { "She promised her late grandfather that she would graduate first in her class, and she means to keep that promise.",
                          "Her older sister failed her entrance exams, and she has sworn never to make the same mistake." }),
                A("ambitious", "Cold and ambitious", "schemer", new[] { 22, 25, 16 }, new[] { 15, 12, 14 },
                  new[] { "Polite, efficient and utterly ruthless about her future, she has her career planned to the year.",
                          "She smiles at the teachers and looks straight through everyone else." },
                  new[] { "Her family's company is waiting for her to take over, and failure has never been an option.",
                          "She grew up poor, won a scholarship, and will not let anyone take her chance away." }),
            },
            new[] {  // week 8: walks the halls with admirers
                A("lady", "Elegant and sophisticated", "elegant", new[] { 19, 4, 5, 10 }, new[] { 17, 14, 11 },
                  new[] { "Graceful in everything she does, she is admired by boys and girls alike.",
                          "Considered the perfect lady by the whole school; her admirers follow her from class to class." },
                  new[] { "She has trained in tea ceremony and flower arranging since she could walk.",
                          "Her family has served the same noble household for ten generations, and she was raised to its standards." }),
                A("princess", "Kind-hearted school princess", "sweet", new[] { 20, 15, 10, 1 }, new[] { 17, 21, 25 },
                  new[] { "Kind to everyone, she somehow makes each of her many admirers feel like her favorite.",
                          "Warm, generous and beloved, she can't walk ten steps without someone offering to carry her books." },
                  new[] { "She volunteers every Sunday at the orphanage where her mother grew up.",
                          "She was a sickly child, and she treats every healthy day as a gift to share." }),
                A("twofaced", "Two-faced charmer", "schemer", new[] { 19, 21, 25, 2 }, new[] { 16, 23, 22 },
                  new[] { "Everyone adores her; very few have noticed that her admirers do all of her chores.",
                          "Charming in public and cutting in private, she keeps a list of everyone who has crossed her." },
                  new[] { "She grew up in her older sister's shadow and decided never to come second at anything again.",
                          "Her parents' messy divorce taught her that everyone wants something, so she gets it first." }),
            },
            new[] {  // week 9: poses for photos by the pool
                A("model", "Confident model", "glam", new[] { 19, 7, 25, 9 }, new[] { 18, 22, 3 },
                  new[] { "Confident, glamorous and very aware of it, she is already a minor celebrity in magazines.",
                          "She knows exactly which side is her good side, and so does every photographer in town." },
                  new[] { "A scout spotted her at a train station when she was fifteen, and she has been working ever since.",
                          "Her mother was a model in the seventies and manages her daughter's career like a general." }),
                A("starlet", "Naive starlet", "sweet", new[] { 7, 19, 15, 12 }, new[] { 17, 21, 8 },
                  new[] { "Sweet, trusting and only half aware of how famous she is becoming.",
                          "She still blushes every time someone asks for her autograph." },
                  new[] { "She took the modeling job to pay off her family's debts and still sends every yen home.",
                          "She was discovered while handing out flyers for her family's bakery." }),
            },
            new[] {  // week 10: junior detective on guard
                A("detective", "Sharp-eyed detective", "sleuth", new[] { 16, 18, 8, 7 }, new[] { 17, 21, 14 },
                  new[] { "Nothing escapes her; she keeps a notebook of every strange thing she sees at school.",
                          "Calm, logical and relentless, she has a habit of asking one question too many." },
                  new[] { "She helped the police solve a real murder case last year and has been waiting for the next one ever since.",
                          "She has read every detective novel in the city library, twice." }),
                A("justice", "Justice-obsessed hall monitor", "sleuth", new[] { 16, 22, 6 }, new[] { 17, 25, 21 },
                  new[] { "Stern and principled, she believes every rule exists for a reason and every crime leaves a trace.",
                          "She patrols the school like a police officer and writes up students for running in the halls." },
                  new[] { "Her father is a police inspector who taught her to read a crime scene before she could ride a bike.",
                          "Someone she loved was hurt and the culprit was never caught; she swore it would never happen again." }),
            },
        };

        static readonly string[] RivalRoutineLine =
        {
            "She spends every free minute chatting with friends in the school plaza.",
            "She hangs around with the boys before and after class, and smells faintly of gasoline.",
            "She volunteers in the school library and wanders its shelves whenever class isn't in session.",
            "She jogs before class, cooks her own lunch, and stretches on the track after school.",
            "She spends her free time sunbathing by the school pool.",
            "She rehearses on the auditorium stage before and after class.",
            "She spends her breaks helping the teachers.",
            "She strolls the halls with a crowd of admirers wherever she goes.",
            "She poses for photographers by the pool between classes.",
            "She stands guard around the school, watching for anything out of place.",
        };

        static readonly string[][] PersonaLines =
        {
            new[] { "An ordinary student who blends into the crowd.", "Unremarkable at first glance, and happy to keep it that way." },
            new[] { "Keeps to {himself} and seems happiest when nobody notices {him}.", "A quiet loner who eats lunch alone and likes it that way." },
            new[] { "Always the first to volunteer, {he} runs straight to a teacher at the first sign of trouble.", "Sits in the front row and has never once forgotten {his} homework." },
            new[] { "Brave to a fault, {he} would step in to protect anyone who is being hurt.", "Has a strong sense of justice and won't stand by while someone is in danger." },
            new[] { "Easily startled, {he} would rather run than face anything frightening.", "Jumps at {his} own shadow and avoids trouble at all costs." },
            new[] { "Has a cruel streak and enjoys watching other people squirm.", "Something about {his} smile makes classmates uneasy." },
            new[] { "Can't go five minutes without talking to someone, and knows everybody's business.", "Friendly with everyone, {he} spreads news faster than the school bulletin board." },
            new[] { "Hopelessly romantic, {he} daydreams through most of {his} classes.", "Fills the margins of every notebook with love poems." },
            new[] { "Rumored to be far more dangerous than {he} looks.", "Classmates whisper that it's best not to make {him} angry." },
            new[] { "Takes rules seriously and expects everyone else to do the same.", "Stern and disciplined, {he} never lets a broken rule slide." },
            new[] { "Never without some gadget in {his} hands.", "Always fiddling with the latest electronic toy." },
            new[] { "Sensitive and easily hurt, {he} takes every unkind word to heart.", "Delicate and anxious, {he} needs a lot of reassurance." },
            new[] { "Holds grudges for years and never forgets an insult.", "Petty and proud, {he} keeps score of every slight." },
            new[] { "Notices everything and loves solving mysteries.", "Carries a notebook full of observations about {his} classmates." },
            new[] { "If someone hurts the people {he} cares about, {he} will make them pay.", "Forgives nothing and forgets even less." },
            new[] { "Fiercely loyal, {he} looks out for {his} friends like family.", "Will stand between {his} friends and any danger without a second thought." },
            new[] { "Has a short temper and settles arguments with {his} fists.", "Known for starting fights, and for finishing them." },
            new[] { "Runs to the nearest payphone whenever something interesting happens.", "Spends every break on the school payphone, and is always first to call for help." },
            new[] { "Seems to have a personal grudge against someone at school.", "Watches everyone with cold, unfriendly eyes." },
        };

        static readonly string[][] ClubLines =
        {
            new[] { "Isn't in any club, and spends free periods wherever {his} friends are.", "Has never joined a club, much to the teachers' disappointment." },
            new[] { "A Cooking Club member whose snacks rarely survive until lunch.", "Brings homemade treats from the Cooking Club for the whole class." },
            new[] { "A Drama Club member who treats every hallway as a stage.", "Has been in every Drama Club production since first year." },
            new[] { "An Occult Club member who swears {he} has seen a ghost in the old school building.", "Spends club time in the Occult Club, drawing circles in chalk." },
            new[] { "An Art Club member with paint permanently under {his} fingernails.", "Fills sketchbook after sketchbook in the Art Club." },
            new[] { "Plays in the Light Music Club and hums constantly.", "A Light Music Club member who never goes anywhere without {his} instrument." },
            new[] { "Trains with the Martial Arts Club and is much stronger than {he} looks.", "A Martial Arts Club member who practices kata in the courtyard." },
            new[] { "A Photography Club member who is never without a camera.", "Develops photos for the Photography Club in a closet at home." },
            new[] { "A Science Club member who has set off the fire alarm more than once.", "Builds strange machines in the Science Club." },
            new[] { "Runs with the Sports Club every morning before class.", "A Sports Club member who never walks when {he} can sprint." },
            new[] { "A Gardening Club member who talks to the plants when nobody is looking.", "Tends the school flower beds with the Gardening Club." },
            new[] { "A Gaming Club member and the reigning arcade champion of the neighborhood.", "Spends club time in the Gaming Club, chasing high scores." },
            new[] { "Serves on the Student Council and takes the job very seriously.", "A Student Council member who knows every rule by heart." },
            new[] { "Part of the clique that runs the school's social pecking order.", "Runs with the school's meanest crowd." },
            new[] { "One of the delinquents who loiter behind the school.", "Hangs out with the delinquents and skips class more than {he} attends." },
            new[] { "Writes for the school newspaper and is always looking for a scoop.", "A Newspaper Club reporter with an eye for scandal." },
        };

        // "{He} <like>" / "{he} <dislike>"
        static readonly string[] TopicLikePhrase =
        {
            "", "bakes something new every weekend", "never misses a school play", "reads tarot cards for {his} friends",
            "fills sketchbooks with drawings", "always has a cassette playing on {his} Walkman", "practices karate in {his} spare time",
            "takes photos of everything", "reads science magazines cover to cover", "never misses a chance to play sports",
            "tends a little garden at home", "spends {his} allowance at the arcade", "never misses an episode of {his} favorite anime",
            "sews costumes of {his} favorite characters", "always has a joke ready", "feeds the stray cats behind the school",
            "believes in doing the right thing no matter what", "loves action movies and a good fight", "always has a novel in {his} bag",
            "follows every fashion trend", "talks about {his} family constantly", "lives for the latest gossip", "actually enjoys studying",
            "treasures quiet time alone", "goes hiking every holiday", "is always thinking about money"
        };
        static readonly string[] TopicDislikePhrase =
        {
            "", "thinks cooking is a waste of time", "finds theater unbearably dull", "refuses to listen to ghost stories",
            "can't see the point of art", "can't stand loud music", "thinks martial arts are for brutes", "hates having {his} picture taken",
            "falls asleep in every science class", "avoids anything that involves running", "is allergic to most flowers",
            "thinks video games rot the brain", "thinks cartoons are for little kids", "thinks dressing up is embarrassing",
            "has no patience for silly jokes", "is wary of cats", "thinks rules are made to be bent", "hates any kind of violence",
            "hasn't finished a book in years", "doesn't care what {he} wears", "doesn't like to talk about {his} family", "hates gossip",
            "can't wait for school to end", "hates being alone", "would rather stay indoors", "thinks money talk is vulgar"
        };

        static readonly string[] Quirks =
        {
            "Always carries an umbrella, rain or shine.", "Has never once been late to school.", "Is terrified of thunderstorms.",
            "Collects erasers shaped like food.", "Hums old enka songs when {he} thinks nobody is listening.", "Writes in a diary every single night.",
            "Is saving up for a motorcycle.", "Can name every player on the Yomiuri Giants.", "Talks in {his} sleep, according to {his} siblings.",
            "Never goes anywhere without a lucky charm.", "Once got lost in the school building for an entire afternoon.", "Is the oldest of six siblings.",
            "Is an only child and a little spoiled.", "Writes letters to a pen pal in America.", "Has a pet turtle named after a famous wrestler.",
            "Can't swim, and is embarrassed about it.", "Knows the train timetable for the whole city by heart.", "Practices calligraphy every evening.",
            "Works part-time at {his} family's ramen shop.", "Wants to be a pilot one day.", "Wants to be a doctor, like {his} grandmother.",
            "Is a surprisingly good dancer.", "Is very superstitious.", "Never takes off a wristwatch {his} grandfather gave {him}.",
            "Draws comics in the back of {his} notebooks.", "Keeps snacks hidden in {his} desk.", "Is always the last to leave the classroom.",
            "Laughs louder than anyone in class.", "Has a famous cousin {he} refuses to talk about.", "Is secretly afraid of the dark.",
            "Gets carsick on every school trip.", "Plays shogi with {his} grandfather every Sunday.", "Can't sing, but does anyway.",
            "Has perfect handwriting.", "Is always borrowing pencils and never giving them back.", "Is convinced {he} was a samurai in a past life."
        };

        static readonly string[] FriendLines =
        {
            "{His} best friend is {X}; the two are almost never apart.", "Has been inseparable from {X} since elementary school.",
            "Shares everything with {his} best friend, {X}.", "Walks home with {X} every day."
        };
        static readonly string[] FeudLines =
        {
            "Can't stand {X}, and everyone knows it.", "Has been feuding with {X} since the first day of school.",
            "Never misses a chance to argue with {X}."
        };
        static readonly string[] CrushLines =
        {
            "Has a not-so-secret crush on {X}.", "Blushes whenever {X} walks by.", "Is working up the courage to confess to {X}."
        };
        static readonly string[] MutualLines = { "{He} and {X} are obviously sweet on each other.", "Everyone except {him} and {X} can see they're made for each other." };
        static readonly string[] SuitorLines =
        {
            "Has admired {X} from afar for years, but has never told her.", "Is hopelessly in love with {X}, though she barely knows he exists."
        };

        public class Shade { public string Name; public int R, G, B; public bool Natural; }
        static Shade S(string n, int r, int g, int b, bool nat) { return new Shade { Name = n, R = r, G = g, B = b, Natural = nat }; }

        static readonly Shade[] HairShades =
        {
            S("jet black", 22, 22, 26, true), S("soft black", 38, 32, 32, true), S("dark brown", 62, 42, 30, true),
            S("chestnut", 110, 66, 40, true), S("light brown", 152, 108, 72, true), S("auburn", 132, 54, 34, true),
            S("copper", 182, 92, 46, true), S("honey blonde", 212, 170, 102, true), S("platinum blonde", 228, 222, 204, true),
            S("ash gray", 150, 150, 152, true), S("silver", 202, 204, 214, true),
            S("rose pink", 236, 122, 162, false), S("sky blue", 112, 172, 232, false), S("lavender", 172, 142, 222, false),
            S("mint green", 122, 212, 182, false), S("crimson", 178, 32, 48, false), S("teal", 32, 150, 152, false),
            S("violet", 112, 62, 172, false), S("sunset orange", 240, 132, 52, false), S("navy blue", 42, 52, 112, false),
        };
        static readonly Shade[] EyeShades =
        {
            S("dark brown", 70, 42, 26, true), S("brown", 112, 70, 40, true), S("hazel", 140, 110, 52, true), S("amber", 200, 140, 40, true),
            S("gray", 128, 134, 142, true), S("black", 28, 26, 30, true), S("blue", 62, 112, 200, true), S("green", 62, 142, 82, true),
            S("violet", 132, 82, 192, false), S("red", 182, 32, 42, false), S("gold", 222, 182, 52, false), S("teal", 42, 160, 160, false),
            S("pink", 222, 112, 162, false), S("ice blue", 152, 202, 232, false),
        };


        // Extra personalities beyond the slot's own. Week slot (1-10) each fits, because her routine stays the slot's.
        static readonly KeyValuePair<int, Archetype>[] ExtraArchetypes =
        {
            new KeyValuePair<int, Archetype>(1, A("childhood", "Senpai's childhood friend", "sweet", new[] { 20, 1, 24, 15 }, new[] { 21, 17, 25 },
                new[] { "She grew up next door to Senpai and has loved him since they were six.", "Warm and familiar, she treats Senpai like he already belongs to her." },
                new[] { "Their mothers are best friends, and the two families spend every summer together.", "She still keeps the plastic ring Senpai gave her at a festival when they were small." })),
            new KeyValuePair<int, Archetype>(3, A("transfer", "Mysterious transfer student", "quiet", new[] { 23, 3, 18, 24 }, new[] { 21, 2, 19 },
                new[] { "She transferred in without warning and answers every question with another question.", "Calm, guarded and hard to read, she seems to be looking for something at Akademi." },
                new[] { "Her school records from before this year are oddly incomplete.", "She has changed schools four times in three years, and never says why." })),
            new KeyValuePair<int, Archetype>(4, A("captain", "Club leader and team captain", "athlete", new[] { 9, 22, 16, 1 }, new[] { 14, 11, 23 },
                new[] { "Captain of everything she joins, she organizes, motivates and shouts at people for their own good.", "A born leader who runs her team like a small army." },
                new[] { "She led her middle-school relay team to a national title.", "Her father coached high-school baseball, and she grew up on the bench beside him." })),
            new KeyValuePair<int, Archetype>(5, A("exchange", "Exchange student", "elegant", new[] { 4, 5, 19, 24 }, new[] { 14, 21, 11 },
                new[] { "Fresh from a year abroad, she is fascinated by everything and fluent in three languages.", "Worldly and curious, she makes even simple lunches sound like an adventure." },
                new[] { "Her parents are diplomats, and she has lived in five countries.", "She spent last year in Paris and has not stopped talking about it." })),
            new KeyValuePair<int, Archetype>(8, A("romantic", "Hopeless romantic", "sweet", new[] { 20, 2, 18, 5 }, new[] { 17, 25, 14 },
                new[] { "She believes in destiny, love letters and happy endings, in that order.", "Dreamy and devoted, she has already planned the wedding." },
                new[] { "She has read every romance novel in the school library, some of them twice.", "Her grandparents married a week after they met, and she intends to beat that." })),
        };

        static List<Archetype> SlotArchetypes(int slot)
        {
            List<Archetype> l = RivalArchetypes[slot - 1].ToList();
            l.AddRange(ExtraArchetypes.Where(x => x.Key == slot).Select(x => x.Value));
            return l;
        }

        public static Archetype FindArchetype(string key)
        {
            foreach (Archetype[] w in RivalArchetypes) foreach (Archetype a in w) if (a.Key == key) return a;
            foreach (KeyValuePair<int, Archetype> kv in ExtraArchetypes) if (kv.Value.Key == key) return kv.Value;
            return null;
        }

        // ------------------------------------------------------------------
        //  Small helpers over a School
        // ------------------------------------------------------------------
        public static bool IsRivalId(int id) { return id >= 11 && id <= 20; }
        static bool IsMale(JObj s) { return s != null && s.Int("Gender") == 1; }
        static string Name(JObj s) { return s == null ? "" : s.Str("Name"); }
        public static int ClubOf(JObj s)
        {
            object v = s == null ? null : s["Club"];
            if (v is string) { string[] clubs = { "None", "Cooking", "Drama", "Occult", "Art", "LightMusic", "MartialArts", "Photography", "Science", "Sports", "Gardening", "Gaming", "Council", "Bully", "Delinquent", "Newspaper" }; int i = Array.IndexOf(clubs, (string)v); if (i >= 0) return i; }
            return Json.ToInt(v);
        }
        public static int PersonaOf(JObj s)
        {
            object v = s == null ? null : s["Persona"];
            if (v is string) { int i = Array.IndexOf(PersonaEnum, (string)v); if (i >= 0) return i; }
            return Json.ToInt(v, -1);
        }
        static void SetPersona(JObj s, int p) { object old = s["Persona"]; s["Persona"] = old is string && !char.IsDigit(((string)old).FirstOrDefault()) ? (object)PersonaEnum[p] : Json.Like(old, p); }
        static void SetNum(JObj s, string k, double v) { if (s.Has(k)) s[k] = Json.Like(s[k], v); }

        static List<int> Regulars(School sc) { List<int> l = new List<int>(); for (int i = 2; i < Math.Min(sc.Count, 90); i++) if (sc.Student(i) != null) l.Add(i); return l; }

        // Each rival's suitor: the boy whose crush is on her. 1980s mode's own are students 22, 27, 32 ... 72;
        // a file that lost them (older Custom Mode Editor versions did that) gets those back.
        static readonly int[] DefaultSuitors = { 22, 27, 32, 37, 42, 47, 57, 62, 67, 72 };

        public static Dictionary<int, int> Suitors(School baseline)
        {
            Dictionary<int, int> m = new Dictionary<int, int>();
            for (int w = 1; w <= 10; w++)
            {
                int id = DefaultSuitors[w - 1];
                JObj s = baseline.Student(id);
                if (s != null && IsMale(s) && baseline.Student(10 + w) != null) m[id] = 10 + w;
            }
            foreach (int i in Regulars(baseline))
            {
                int c = baseline.Student(i).Int("Crush");
                if (!IsRivalId(i) && IsRivalId(c))
                {
                    foreach (int k in m.Where(kv => kv.Value == c && kv.Key != i).Select(kv => kv.Key).ToList()) m.Remove(k);
                    m[i] = c;
                }
            }
            return m;
        }

        static string Pron(string text, bool male)
        {
            return text.Replace("{He}", male ? "He" : "She").Replace("{he}", male ? "he" : "she")
                       .Replace("{His}", male ? "His" : "Her").Replace("{his}", male ? "his" : "her")
                       .Replace("{him}", male ? "him" : "her").Replace("{himself}", male ? "himself" : "herself");
        }

        // ------------------------------------------------------------------
        //  Looks: a set taken from a baseline student of the same gender, plus fresh colors
        // ------------------------------------------------------------------
        public class Pools
        {
            public List<JObj>[] Kits = { new List<JObj>(), new List<JObj>() };
            public List<JObj> RivalKits = new List<JObj>();
            public HashSet<string>[] Hair = { new HashSet<string>(), new HashSet<string>() };
            public HashSet<string>[] Acc = { new HashSet<string>(), new HashSet<string>() };
            public HashSet<string> EyeTypes = new HashSet<string>(), Stockings = new HashSet<string>();
            public Dictionary<int, List<object>> ClubPersonas = new Dictionary<int, List<object>>();
            public bool HasColors;
        }

        public static Pools MakePools(School baseline)
        {
            Pools p = new Pools();
            for (int id = 1; id < baseline.Count; id++)
            {
                JObj s = baseline.Student(id);
                if (s == null) continue;
                int g = IsMale(s) ? 1 : 0;
                p.Hair[g].Add(s.Str("Hairstyle")); p.Acc[g].Add(s.Str("Accessory"));
                p.EyeTypes.Add(s.Str("EyeType")); p.Stockings.Add(s.Str("Stockings"));
                if (s.Has("HairR")) p.HasColors = true;
                if (id < 2 || id >= 90) continue;
                JObj kit = new JObj();
                foreach (string k in new[] { "Hairstyle", "EyeType", "Stockings", "Accessory" }) if (s.Has(k)) kit[k] = s[k];
                if (IsRivalId(id)) { JObj rk = new JObj(); rk["Hairstyle"] = s["Hairstyle"]; rk["EyeType"] = s["EyeType"]; p.RivalKits.Add(rk); continue; }
                p.Kits[g].Add(kit);
                int c = ClubOf(s);
                if (!p.ClubPersonas.ContainsKey(c)) p.ClubPersonas[c] = new List<object>();
                p.ClubPersonas[c].Add(s["Persona"]);
            }
            return p;
        }

        static void GiveLook(Random r, Pools p, JObj s, bool rival, bool natural, bool useRivalKit)
        {
            int g = IsMale(s) ? 1 : 0;
            JObj kit = null;
            if (rival && useRivalKit && p.RivalKits.Count > 0) kit = Pick(r, p.RivalKits);
            else if (p.Kits[g].Count > 0) kit = Pick(r, p.Kits[g]);
            if (kit != null)
                foreach (KeyValuePair<string, object> kv in kit)
                {
                    if (!s.Has(kv.Key)) continue;
                    // "Rival" stockings are looked up by the wearer's ID: a rival keeps hers, nobody else gets them.
                    if (kv.Key == "Stockings" && (rival || Json.Str(kv.Value) == "Rival")) continue;
                    s[kv.Key] = kv.Value;
                }
            if (!s.Has("HairR")) return;
            Shade h = PickShade(r, HairShades, natural, rival ? 0.35 : 0.18);
            Shade e = PickShade(r, EyeShades, natural, rival ? 0.3 : 0.12);
            s["Color"] = "Custom"; SetNum(s, "HairR", Jit(r, h.R)); SetNum(s, "HairG", Jit(r, h.G)); SetNum(s, "HairB", Jit(r, h.B));
            s["Eyes"] = "Custom"; SetNum(s, "EyeR", Jit(r, e.R)); SetNum(s, "EyeG", Jit(r, e.G)); SetNum(s, "EyeB", Jit(r, e.B));
        }

        static Shade PickShade(Random r, Shade[] shades, bool naturalOnly, double fantasy)
        {
            bool nat = naturalOnly || r.NextDouble() >= fantasy;
            List<Shade> pool = shades.Where(x => x.Natural == nat).ToList();
            return Pick(r, pool.Count > 0 ? pool : shades.ToList());
        }
        static int Jit(Random r, int v) { return Math.Max(0, Math.Min(255, v + r.Next(-14, 15))); }

        public static string ShadeName(bool eyes, int r, int g, int b)
        {
            return (eyes ? EyeShades : HairShades).OrderBy(x => (x.R - r) * (x.R - r) + (x.G - g) * (x.G - g) + (x.B - b) * (x.B - b)).First().Name;
        }

        public static string LookText(JObj s)
        {
            if (s == null) return "";
            string hair = s.Str("Color") == "Custom" ? ShadeName(false, s.Int("HairR"), s.Int("HairG"), s.Int("HairB")) + " hair" : "natural hair color";
            string eyes = s.Str("Eyes") == "Custom" ? ShadeName(true, s.Int("EyeR"), s.Int("EyeG"), s.Int("EyeB")) + " eyes" : "natural eye color";
            return hair + ", " + eyes + " (hairstyle " + s.Str("Hairstyle") + ", " + s.Str("EyeType") + " eyes)";
        }

        // ------------------------------------------------------------------
        //  Names: never the same full name twice in one campaign
        // ------------------------------------------------------------------
        static string NewName(Random r, bool male, Campaign c, School school, int self)
        {
            HashSet<string> used = new HashSet<string>(c.UsedNames, StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < school.Count; i++) if (i != self && school.Student(i) != null) used.Add(Name(school.Student(i)));
            string[] firsts = male ? BoyNames : GirlNames;
            for (int guard = 0; guard < 400; guard++)
            {
                string n = Pick(r, firsts) + " " + Pick(r, Surnames);
                if (!used.Contains(n)) { c.UsedNames.Add(n); return n; }
            }
            // Thousands of names used: add a generation mark rather than loop forever.
            for (int k = 2; k < 100000; k++)
            {
                string n = Pick(r, firsts) + " " + Pick(r, Surnames) + " " + Roman(k);
                if (!used.Contains(n)) { c.UsedNames.Add(n); return n; }
            }
            return "Student " + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        static string Roman(int n)
        {
            string[] r = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
            int[] v = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < v.Length; i++) while (n >= v[i]) { b.Append(r[i]); n -= v[i]; }
            return b.ToString();
        }

        // ------------------------------------------------------------------
        //  Difficulty: picked per week from bands that get harder, with a ceiling
        // ------------------------------------------------------------------
        public static int PickDifficulty(Random r, Campaign c)
        {
            EndlessSettings s = c.Settings;
            if (!s.RandomDifficulty) return s.StartDifficulty;
            double scale = s.Scaling == 0 ? 0.5 : (s.Scaling == 2 ? 2.0 : 1.0);
            int eff = (int)Math.Max(1, c.Week * scale + (s.StartDifficulty - 2) * 15);
            int[] w;                                       // Very Easy, Easy, Normal, Hard, Very Hard
            if (eff <= 5) w = new[] { 30, 40, 30, 0, 0 };
            else if (eff <= 10) w = new[] { 0, 25, 50, 25, 0 };
            else if (eff <= 20) w = new[] { 0, 10, 40, 40, 10 };
            else if (eff <= 50) w = new[] { 0, 0, 35, 45, 20 };
            else if (eff <= 100) w = new[] { 0, 0, 25, 45, 30 };
            else w = new[] { 0, 0, 20, 45, 35 };          // the ceiling: never only Very Hard
            int roll = r.Next(w.Sum());
            for (int i = 0; i < 5; i++) { if (roll < w[i]) return i; roll -= w[i]; }
            return 2;
        }

        // ------------------------------------------------------------------
        //  Student Info
        // ------------------------------------------------------------------
        static List<int> Likes(School sc, int id) { return Enumerable.Range(1, 25).Where(t => sc.GetTopic(id, t) == 2).ToList(); }
        static List<int> Dislikes(School sc, int id) { return Enumerable.Range(1, 25).Where(t => sc.GetTopic(id, t) == 1).ToList(); }

        public static int FriendOf(List<object> rel, int id)
        {
            foreach (object o in rel) { List<object> a = o as List<object>; if (a != null && a.Count >= 3 && Json.Str(a[2]) == "friend") { if (Json.ToInt(a[0]) == id) return Json.ToInt(a[1]); if (Json.ToInt(a[1]) == id) return Json.ToInt(a[0]); } }
            return 0;
        }
        static int FeudOf(List<object> rel, int id)
        {
            foreach (object o in rel) { List<object> a = o as List<object>; if (a != null && a.Count >= 3 && Json.Str(a[2]) == "feud") { if (Json.ToInt(a[0]) == id) return Json.ToInt(a[1]); if (Json.ToInt(a[1]) == id) return Json.ToInt(a[0]); } }
            return 0;
        }

        static string Join(IEnumerable<string> parts, bool male) { return Pron(string.Join(" ", parts.Where(p => !string.IsNullOrEmpty(p)).ToArray()), male).Trim(); }

        public static string StudentInfo(Random r, School sc, List<object> rel, int id, string extra)
        {
            JObj s = sc.Student(id);
            bool male = IsMale(s);
            int persona = Math.Max(0, Math.Min(PersonaLines.Length - 1, PersonaOf(s)));
            int club = ClubOf(s);
            List<int> likes = Likes(sc, id).OrderBy(x => r.Next()).ToList(), dislikes = Dislikes(sc, id).OrderBy(x => r.Next()).ToList();
            string interest = "";
            if (likes.Count > 0)
            {
                interest = "{He} " + TopicLikePhrase[likes[0]] + (likes.Count > 1 ? " and " + TopicLikePhrase[likes[1]] : "");
                if (dislikes.Count > 0) interest += ", but {he} " + TopicDislikePhrase[dislikes[0]];
                interest += ".";
            }
            string relLine = "";
            int crush = s.Int("Crush");
            if (crush > 1 && sc.Student(crush) != null && crush != id)
            {
                if (IsRivalId(crush)) relLine = Pick(r, SuitorLines).Replace("{X}", Name(sc.Student(crush)));
                else if (sc.Student(crush).Int("Crush") == id) relLine = Pick(r, MutualLines).Replace("{X}", Name(sc.Student(crush)));
                else relLine = Pick(r, CrushLines).Replace("{X}", Name(sc.Student(crush)));
            }
            int f = FriendOf(rel, id), e = FeudOf(rel, id);
            string friend = f > 0 && sc.Student(f) != null ? Pick(r, FriendLines).Replace("{X}", Name(sc.Student(f))) : "";
            string feud = e > 0 && sc.Student(e) != null ? Pick(r, FeudLines).Replace("{X}", Name(sc.Student(e))) : "";
            string quirk = Pick(r, Quirks);
            string clubLine = club >= 0 && club < ClubLines.Length ? Pick(r, ClubLines[club]) : "";
            List<string> parts = new List<string> { Pick(r, PersonaLines[persona]), extra, clubLine, interest, relLine, friend, feud, quirk };
            string text = Join(parts, male);
            foreach (string d in new[] { quirk, feud, clubLine, friend, interest })
            {
                if (text.Length <= 300) break;
                parts.Remove(d);
                text = Join(parts, male);
            }
            return text;
        }

        // ------------------------------------------------------------------
        //  A new identity for a regular student (transfer student, or a fresh school)
        // ------------------------------------------------------------------
        public static void NewStudent(Random r, Campaign c, School pop, Pools p, int id, Dictionary<int, int> suitors)
        {
            JObj s = pop.Student(id);
            EndlessSettings st = c.Settings;
            if (st.RandomNames) { s["Name"] = NewName(r, IsMale(s), c, pop, id); if (s.Str("RealName").Length > 0) s["RealName"] = s["Name"]; }
            if (st.RandomLooks) GiveLook(r, p, s, false, st.NaturalHairOnly, false);
            if (st.RandomPersonas)
            {
                List<object> pool;
                if (p.ClubPersonas.TryGetValue(ClubOf(s), out pool) && pool.Count > 0) s["Persona"] = Pick(r, pool);
            }
            int clubTopic = ClubOf(s) >= 0 && ClubOf(s) < ClubTopic.Length ? ClubTopic[ClubOf(s)] : 0;
            List<int> order = Enumerable.Range(1, 25).OrderBy(x => r.Next()).ToList();
            List<int> likes = new List<int>(), dislikes = new List<int>();
            if (clubTopic > 0) { order.Remove(clubTopic); likes.Add(clubTopic); }
            int nl = 3 + r.Next(3), nd = 3 + r.Next(3);
            foreach (int t in order) { if (likes.Count < nl) likes.Add(t); else if (dislikes.Count < nd) dislikes.Add(t); }
            for (int t = 1; t <= 25; t++) pop.SetTopic(id, t, likes.Contains(t) ? 2 : dislikes.Contains(t) ? 1 : 0);
            // A suitor keeps his crush on his rival; everyone else starts with no crush.
            if (s.Has("Crush")) s["Crush"] = Json.Like(s["Crush"], suitors.ContainsKey(id) ? suitors[id] : 0);
        }

        // ------------------------------------------------------------------
        //  This week's rival
        // ------------------------------------------------------------------
        public static JObj MakeRival(Random r, Campaign c, School pop, School baseline, Pools p, int slot, Func<int, JObj> history, int difficulty)
        {
            int id = 10 + slot;
            JObj s = pop.Student(id);
            EndlessSettings st = c.Settings;
            bool male = IsMale(s);

            // ---- special rival? ----
            string special = "";
            if (st.SpecialRivals)
            {
                if (c.Week > 1 && c.ShownWeek % 50 == 0) special = "Secret";
                else
                {
                    double chance = new[] { 0.0, 0.06, 0.12, 0.2 }[st.SpecialFrequency] + (c.Week > 100 ? 0.05 : 0);
                    if (c.Week > 1 && r.NextDouble() < chance)
                    {
                        List<string> kinds = new List<string> { "Mystery", "Celebrity", "Detective", "Bodyguard" };
                        if (c.Week >= 20) kinds.Add("Legendary");
                        if (st.ReturningRivals && c.ResolvedWeeks.Count > 0) { kinds.Add("Returning"); kinds.Add("Returning"); }
                        special = Pick(r, kinds);
                    }
                }
            }
            if (special == "Legendary" || special == "Secret") difficulty = 4;
            if (special == "Detective" || special == "Bodyguard" || special == "Celebrity") difficulty = Math.Max(difficulty, 3);

            // ---- personality: one that fits the slot, not the same as the last few weeks ----
            List<string> recent = (c.Stats.Arr("RecentArchetypes") ?? new List<object>()).Select(Json.Str).ToList();
            List<Archetype> options = SlotArchetypes(slot);
            List<Archetype> fresh = options.Where(a => !recent.Contains(a.Key)).ToList();
            Archetype arch = st.RandomArchetypes ? Pick(r, fresh.Count > 0 ? fresh : options) : options[0];
            recent.Add(arch.Key);
            while (recent.Count > 4) recent.RemoveAt(0);
            c.Stats["RecentArchetypes"] = recent.Cast<object>().ToList();

            // ---- identity ----
            JObj returning = null;
            if (special == "Returning")
            {
                int from = Pick(r, c.ResolvedWeeks);
                returning = history(from);
                bool nameTaken = returning != null && Enumerable.Range(1, pop.Count - 1).Any(i => i != id && pop.Student(i) != null && Name(pop.Student(i)).Equals(returning.Str("Name"), StringComparison.OrdinalIgnoreCase));
                if (returning == null || nameTaken || returning.Int("Gender") != (male ? 1 : 0)) { special = "Mystery"; returning = null; }
            }
            if (returning != null)
            {
                s["Name"] = returning.Str("Name");
                JObj look = returning.Obj("Look");
                if (look != null)
                    foreach (string k in new[] { "Hairstyle", "EyeType", "Color", "Eyes", "HairR", "HairG", "HairB", "EyeR", "EyeG", "EyeB" })
                        if (look.Has(k) && s.Has(k) && Valid(p, s, k, look[k])) s[k] = look[k];
            }
            else
            {
                s["Name"] = st.RandomNames ? NewName(r, male, c, pop, id) : s["Name"];
                if (st.RandomLooks) GiveLook(r, p, s, true, st.NaturalHairOnly, true);
            }
            if (s.Str("RealName").Length > 0) s["RealName"] = s["Name"];

            // ---- how hard she is: different rivals are hard in different ways ----
            int style = r.Next(3);                       // 0 social, 1 physical, 2 perceptive
            string[] styleNames = { "socially protected", "physically tough", "observant" };
            int persona;
            if (special == "Detective") persona = 13;
            else if (special == "Legendary") persona = style == 1 ? 3 : 13;
            else
                switch (difficulty)
                {
                    case 0: persona = r.Next(2) == 0 ? 4 : 1; break;                       // Coward / Loner
                    case 1: persona = r.Next(3) == 0 ? 4 : 7; break;                       // mostly Lovestruck
                    case 2: persona = 7; break;                                            // Lovestruck, like story mode
                    case 3: persona = style == 0 ? 6 : (style == 1 ? 3 : 9); break;        // Social Butterfly / Heroic / Strict
                    default: persona = style == 0 ? 15 : (style == 1 ? 3 : 13); break;    // Protective / Heroic / Sleuth
                }
            if (st.RandomPersonas) SetPersona(s, persona);
            int strength = new[] { 0, 1, 3, 5, 7 }[difficulty] + (style == 1 ? 1 : (style == 0 ? -1 : 0));
            SetNum(s, "Strength", Math.Max(0, Math.Min(8, strength)));
            int watchers = !st.RivalProtection ? 0 : Math.Max(0, Math.Min(5, new[] { 0, 1, 2, 3, 4 }[difficulty] + (style == 0 ? 1 : (style == 2 ? -1 : 0))
                + (special == "Celebrity" || special == "Bodyguard" ? 2 : 0) + (special == "Legendary" ? 5 : 0)));
            int friends = difficulty <= 1 ? 1 : (difficulty == 2 ? 2 : 3);
            if (special == "Celebrity") friends = 4;

            // ---- likes ----
            List<int> likes = arch.Likes.OrderBy(x => r.Next()).Take(Math.Min(arch.Likes.Length, 3 + r.Next(2))).ToList();
            List<int> dislikes = arch.Dislikes.ToList();
            foreach (int t in Enumerable.Range(1, 25).OrderBy(x => r.Next())) { if (likes.Count >= 5) break; if (!likes.Contains(t) && !dislikes.Contains(t) && r.Next(3) == 0) likes.Add(t); }
            for (int t = 1; t <= 25; t++) pop.SetTopic(id, t, likes.Contains(t) ? 2 : dislikes.Contains(t) ? 1 : 0);
            if (s.Has("Crush")) s["Crush"] = Json.Like(s["Crush"], 1);   // she loves Senpai, or she won't confess

            JObj rec = new JObj();
            rec["Week"] = (long)c.Week; rec["ShownWeek"] = (long)c.ShownWeek; rec["Slot"] = (long)slot; rec["StudentID"] = (long)id;
            rec["Name"] = s.Str("Name"); rec["Gender"] = (long)(male ? 1 : 0);
            rec["Archetype"] = arch.Key; rec["Personality"] = arch.Label;
            rec["Special"] = special;
            if (returning != null) { rec["ReturningFromWeek"] = returning["Week"]; rec["ReturningFromShownWeek"] = returning["ShownWeek"]; }
            rec["Difficulty"] = (long)difficulty; rec["DifficultyName"] = DifficultyNames[difficulty]; rec["DifficultyStyle"] = styleNames[style];
            rec["Persona"] = PersonaNames[Math.Max(0, PersonaOf(s))]; rec["Strength"] = s["Strength"];
            rec["WatcherCount"] = (long)watchers; rec["FriendCount"] = (long)friends;
            rec["Likes"] = likes.Select(t => (object)TopicNames[t]).ToList(); rec["Dislikes"] = dislikes.Select(t => (object)TopicNames[t]).ToList();
            JObj look2 = new JObj();
            foreach (string k in new[] { "Hairstyle", "EyeType", "Accessory", "Color", "Eyes", "HairR", "HairG", "HairB", "EyeR", "EyeG", "EyeB" }) if (s.Has(k)) look2[k] = s[k];
            rec["Look"] = look2; rec["LookText"] = LookText(s);
            rec["Desc"] = special == "Mystery" || special == "Secret" ? "" : Pick(r, arch.Desc);
            rec["Back"] = special == "Mystery" || special == "Secret" ? "" : Pick(r, arch.Back);
            return rec;
        }

        static bool Valid(Pools p, JObj s, string k, object v)
        {
            int g = IsMale(s) ? 1 : 0;
            if (k == "Hairstyle") return p.Hair[g].Contains(Json.Str(v));
            if (k == "EyeType") return p.EyeTypes.Contains(Json.Str(v));
            if (k.StartsWith("Hair") || k.StartsWith("Eye")) { int n = Json.ToInt(v, -1); return !(v is long || v is double) || (n >= 0 && n <= 255); }
            return true;
        }

        public static string RivalInfo(School sc, List<object> rel, JObj rec, int suitor)
        {
            int slot = rec.Int("Slot");
            string special = rec.Str("Special");
            List<string> parts = new List<string>();
            if (special == "Returning") parts.Add("A returning rival, first seen in week " + rec.Int("ReturningFromShownWeek") + ", and changed since then.");
            if (special == "Mystery") parts.Add("Nobody knows where she came from, and her records are mostly blank.");
            if (special == "Secret") parts.Add("???");
            parts.Add(rec.Str("Desc"));
            string back = rec.Str("Back");
            parts.Add(back);
            if (special == "Legendary") parts.Add("Rumors about her have spread to every school in the city.");
            if (special == "Detective") parts.Add("She has started asking questions about the missing students.");
            if (special == "Celebrity") parts.Add("She is never alone; half the school wants to be her friend.");
            if (special == "Bodyguard") parts.Add("Two loyal classmates follow her everywhere.");
            parts.Add(slot >= 1 && slot <= RivalRoutineLine.Length ? RivalRoutineLine[slot - 1] : "");
            int f = FriendOf(rel, rec.Int("StudentID"));
            string friend = f > 0 && sc.Student(f) != null ? "Best friends with " + Name(sc.Student(f)) + "." : "";
            string suit = suitor > 0 && sc.Student(suitor) != null ? "Secretly adored by " + Name(sc.Student(suitor)) + "." : "";
            parts.Add(friend); parts.Add(suit);
            bool male = rec.Int("Gender") == 1;
            string text = Join(parts, male);
            foreach (string d in new[] { suit, friend, back })
            {
                if (text.Length <= 360) break;
                parts.Remove(d);
                text = Join(parts, male);
            }
            if (male) text = text.Replace("She ", "He ").Replace(" she ", " he ").Replace(" her ", " his ").Replace("Her ", "His ").Replace("herself", "himself");
            return text;
        }

        // ------------------------------------------------------------------
        //  Relationships
        // ------------------------------------------------------------------
        static void RemoveRelations(List<object> rel, int id)
        {
            rel.RemoveAll(o => { List<object> a = o as List<object>; return a == null || a.Count < 3 || Json.ToInt(a[0]) == id || Json.ToInt(a[1]) == id; });
        }

        static void AddRelation(List<object> rel, int a, int b, string kind, int week)
        {
            rel.Add(new List<object> { (long)a, (long)b, kind, (long)week });
        }

        static bool Present(IGameState g, int id) { return g == null || g.Status(id) == StudentStatus.None; }

        // ------------------------------------------------------------------
        //  Advance to the next week (the heart of it)
        // ------------------------------------------------------------------
        public class WeekResult { public JObj Finished; public JObj Rival; public School Game; public List<string> Notes = new List<string>(); public List<int> Transfers = new List<int>(); }

        public static int NextSlot(int slot) { return slot >= 10 ? 2 : slot + 1; }

        // The same campaign week always gives the same results, so rebuilding a week (after a crash, or
        // switching campaigns) writes exactly the same files.
        public static Random WeekRandom(Campaign c, int purpose) { return new Random(unchecked(c.Seed * 7919 + c.Week * 104729 + purpose * 15485863)); }

        // Records how last week's rival was dealt with. Returns the history entry.
        public static JObj RecordOutcome(Campaign c, IGameState g)
        {
            JObj rec = c.CurrentRival;
            if (rec == null) return null;
            int id = rec.Int("StudentID");
            int how = g.RivalEliminationID, spec = g.SpecificEliminationID;
            StudentStatus st = g.Status(id);
            string outcome = how > 0 && how < OutcomeNames.Length ? OutcomeNames[how] : "";
            if (outcome.Length == 0)
            {
                if ((st & StudentStatus.Dead) != 0) outcome = "Murdered";
                else if ((st & StudentStatus.Kidnapped) != 0) outcome = "Vanished";
                else if ((st & StudentStatus.Expelled) != 0) outcome = "Expelled";
                else if ((st & StudentStatus.Arrested) != 0) outcome = "Arrested";
                else outcome = "Unknown";
            }
            rec["Outcome"] = outcome;
            rec["Method"] = spec > 0 && spec < ElimNames.Length ? ElimNames[spec] : "";
            rec["StatusAtEnd"] = st.ToString();
            rec["Resolved"] = true;
            c.AddStat("RivalsResolved");
            string cat;
            switch (outcome)
            {
                case "Matchmade": cat = "Matchmade"; break;
                case "Befriended": cat = "Befriended"; break;
                case "Expelled": cat = "Expelled"; break;
                case "Rejected": cat = "Rejected"; break;
                case "Unknown": cat = "Other"; break;
                case "Ruined": cat = "Ruined"; break;
                default: cat = "Eliminated"; break;
            }
            c.AddStat(cat);
            if (cat != "Eliminated" && cat != "Other" && (st & (StudentStatus.Dead | StudentStatus.Kidnapped)) == 0) c.ResolvedWeeks.Add(rec.Int("Week"));
            int police = g.PoliceVisits;
            c.AddStat("Investigations", Math.Max(0, police - c.Stat("PoliceVisitsSeen")));
            c.Stats["PoliceVisitsSeen"] = (long)police;
            return rec;
        }

        public static WeekResult PrepareWeek(Campaign c, School pop, School baseline, IGameState g, Func<int, JObj> history, bool firstWeek)
        {
            WeekResult res = new WeekResult();
            Random r = WeekRandom(c, 0);
            Pools p = MakePools(baseline);
            Dictionary<int, int> suitors = Suitors(baseline);
            List<object> rel = pop.Misc != null && pop.Misc.Arr("EndlessRelations") != null ? pop.Misc.Arr("EndlessRelations") : new List<object>();
            if (pop.Misc != null) pop.Misc.Remove("EndlessRelations");
            int slot = c.Slot, rivalId = 10 + slot;

            // 1. The slot's student becomes someone new: the game forgets the old one.
            if (!firstWeek && g != null) g.ResetStudent(rivalId);
            RemoveRelations(rel, rivalId);

            // 2. Students who are gone (dead, expelled, arrested...) are replaced by transfer students.
            if (!firstWeek && c.Settings.PopulationChanges && g != null)
            {
                List<int> gone = Regulars(pop).Where(i => !IsRivalId(i) && !suitors.ContainsKey(i))
                    .Where(i => { StudentStatus s = g.Status(i); return s != StudentStatus.None && (s & (StudentStatus.Kidnapped | StudentStatus.Prisoner | StudentStatus.Dying)) == 0; })
                    .OrderBy(i => r.Next()).Take(c.Settings.TransfersPerWeek).ToList();
                foreach (int id in gone)
                {
                    g.ResetStudent(id);
                    RemoveRelations(rel, id);
                    foreach (int o in Regulars(pop)) { JObj os = pop.Student(o); if (os.Int("Crush") == id) os["Crush"] = Json.Like(os["Crush"], 0); }
                    NewStudent(r, c, pop, p, id, suitors);
                    pop.Student(id)["Info"] = StudentInfo(r, pop, rel, id, "Transferred to Akademi in week " + c.ShownWeek + ".");
                    res.Transfers.Add(id);
                    c.AddStat("StudentsGenerated");
                }
                if (gone.Count > 0) res.Notes.Add(gone.Count + " transfer student(s) replaced students who were gone.");
            }

            // 3. The rival.
            int diff = PickDifficulty(r, c);
            JObj rec = MakeRival(r, c, pop, baseline, p, slot, history, diff);
            c.AddStat("RivalsEncountered");
            c.AddStat("StudentsGenerated");
            if (rec.Str("Special").Length > 0) c.AddStat("SpecialRivals");

            // 4. Her friends (from her own class or anyone of her gender who is still here).
            int friends = rec.Int("FriendCount");
            JObj rs = pop.Student(rivalId);
            List<int> cands = Regulars(pop).Where(i => i != rivalId && !IsRivalId(i) && IsMale(pop.Student(i)) == IsMale(rs) && Present(g, i)).ToList();
            List<int> sameClass = cands.Where(i => pop.Student(i).Str("Class") == rs.Str("Class")).OrderBy(x => r.Next()).ToList();
            List<int> chosen = sameClass.Concat(cands.Except(sameClass).OrderBy(x => r.Next())).Take(friends).ToList();
            if (c.Settings.RandomRelationships)
            {
                foreach (int f in chosen) AddRelation(rel, rivalId, f, chosen.IndexOf(f) == 0 ? "friend" : "rivalfriend", c.Week);
                rec["Friends"] = chosen.Select(f => (object)Name(pop.Student(f))).ToList();
            }

            // 5. Relationships around the school change a little every week.
            List<int> touched = new List<int>();
            if (!firstWeek && c.Settings.DynamicRelationships)
            {
                List<int> pool = Regulars(pop).Where(i => !IsRivalId(i) && !suitors.ContainsKey(i) && Present(g, i)).ToList();
                int changes = 2 + r.Next(3);
                for (int k = 0; k < changes && pool.Count > 2; k++)
                {
                    int a = Pick(r, pool);
                    JObj sa = pop.Student(a);
                    double roll = r.NextDouble();
                    if (roll < 0.45 && c.Settings.RandomCrushes)
                    {
                        List<int> others = pool.Where(o => o != a && IsMale(pop.Student(o)) != IsMale(sa)).ToList();
                        if (others.Count > 0) { int t = Pick(r, others); sa["Crush"] = Json.Like(sa["Crush"], t); touched.Add(a); touched.Add(t); }
                    }
                    else if (roll < 0.6)
                    {
                        int old = sa.Int("Crush");
                        if (old > 1 && !IsRivalId(old)) { sa["Crush"] = Json.Like(sa["Crush"], 0); touched.Add(a); }
                    }
                    else if (roll < 0.85)
                    {
                        if (FriendOf(rel, a) == 0)
                        {
                            List<int> others = pool.Where(o => o != a && FriendOf(rel, o) == 0 && IsMale(pop.Student(o)) == IsMale(sa)).ToList();
                            if (others.Count > 0) { int t = Pick(r, others); AddRelation(rel, a, t, "friend", c.Week); touched.Add(a); touched.Add(t); }
                        }
                    }
                    else
                    {
                        int fr = FriendOf(rel, a);
                        if (fr > 0)
                        {
                            rel.RemoveAll(o => { List<object> x = o as List<object>; return x != null && Json.Str(x[2]) == "friend" && ((Json.ToInt(x[0]) == a && Json.ToInt(x[1]) == fr) || (Json.ToInt(x[0]) == fr && Json.ToInt(x[1]) == a)); });
                            AddRelation(rel, a, fr, "feud", c.Week);
                            touched.Add(a); touched.Add(fr);
                        }
                    }
                }
                if (touched.Count > 0) res.Notes.Add("Relationships changed for " + touched.Distinct().Count() + " students.");
            }

            // 6. Student Info: the rival, the suitor, her friends, transfer students and anyone whose relationships changed.
            int suitor = suitors.Where(kv => kv.Value == rivalId).Select(kv => kv.Key).FirstOrDefault();
            rec["Suitor"] = suitor > 0 && pop.Student(suitor) != null ? Name(pop.Student(suitor)) : "";
            if (suitor > 0 && !Present(g, suitor)) rec["SuitorNote"] = "Her suitor is gone, so matchmaking isn't possible this week.";
            rs["Info"] = RivalInfo(pop, rel, rec, suitor);
            rec["Info"] = rs["Info"];
            foreach (int i in touched.Concat(chosen).Concat(suitor > 0 ? new[] { suitor } : new int[0]).Distinct())
                if (pop.Student(i) != null && !IsRivalId(i) && Present(g, i)) pop.Student(i)["Info"] = StudentInfo(r, pop, rel, i, res.Transfers.Contains(i) ? "Transferred to Akademi in week " + c.ShownWeek + "." : "");

            // 7. The week's elimination method (calendar; enforced if the game's canon-eliminations rule is on).
            if (c.Settings.CanonMethod)
            {
                int m = Pick(r, RivalFitMethods[slot - 1]);
                pop.SetMiscAt("CanonEliminations", slot, m);
                rec["CanonMethod"] = ElimNames[m];
            }

            if (pop.Misc != null) pop.Misc["EndlessRelations"] = rel;
            res.Rival = rec;
            res.Game = BuildGameFiles(pop, baseline, rec, g, WeekRandom(c, 1), res.Notes);
            return res;
        }

        // The files the game reads this week: everyone's identity from the population, everyone's
        // schedule from the baseline, plus this week's watchers.
        public static School BuildGameFiles(School pop, School baseline, JObj rec, IGameState g, Random r, List<string> notes)
        {
            School game = pop.Clone();
            if (game.Misc != null) game.Misc.Remove("EndlessRelations");
            for (int id = 0; id < Math.Min(game.Count, baseline.Count); id++)
            {
                JObj s = game.Student(id), b = baseline.Student(id);
                if (s == null || b == null) continue;
                foreach (string k in new[] { "Gender", "Class", "Seat", "Club", "ScheduleBlocks" }) if (b.Has(k)) s[k] = Json.Clone(b[k]);
            }
            int rivalId = rec.Int("StudentID");
            List<object> rel = pop.Misc != null ? pop.Misc.Arr("EndlessRelations") ?? new List<object>() : new List<object>();
            HashSet<int> friends = new HashSet<int>(rel.OfType<List<object>>().Where(a => Json.ToInt(a[0]) == rivalId).Select(a => Json.ToInt(a[1])));
            int want = rec.Int("WatcherCount");
            List<int> cands = new List<int>();
            for (int id = 2; id < Math.Min(game.Count, 90); id++)
            {
                if (IsRivalId(id) || game.Student(id) == null || !Present(g, id)) continue;
                if (NoWatcherClubs.Contains(ClubOf(game.Student(id)))) continue;
                if (WatcherBlocks(game.Student(id)).Count > 0) cands.Add(id);
            }
            cands = cands.OrderBy(x => friends.Contains(x) ? 0 : 1).ThenBy(x => WatcherPersonas.Contains(PersonaOf(game.Student(x))) ? 0 : 1).ThenBy(x => r.Next()).Take(want).ToList();
            int blocks = rec.Int("Difficulty") >= 3 ? 2 : 1;
            List<object> names = new List<object>();
            foreach (int id in cands)
            {
                foreach (JObj b in WatcherBlocks(game.Student(id)).OrderBy(x => r.Next()).Take(blocks)) { b["destination"] = "Guard"; b["action"] = "Guard"; }
                names.Add(Name(game.Student(id)));
            }
            // A bodyguard rival's two closest watchers protect her (this week only).
            if (rec.Str("Special") == "Bodyguard") foreach (int id in cands.Take(2)) SetPersona(game.Student(id), 15);
            rec["Watchers"] = names;
            if (want > 0 && cands.Count < want) notes.Add("Only " + cands.Count + " of " + want + " watchers had free time to follow the rival.");
            return game;
        }

        static List<JObj> WatcherBlocks(JObj s)
        {
            List<JObj> l = new List<JObj>();
            List<object> sb = s.Arr("ScheduleBlocks");
            if (sb == null) return l;
            foreach (JObj b in sb.OfType<JObj>())
            {
                double t = b.Num("time");
                if (t < 7.5 || t > 18) continue;
                if (FreeTimeDest.Contains(b.Str("destination"))) l.Add(b);
            }
            return l;
        }

        // ------------------------------------------------------------------
        //  Checking the week before it is written, and fixing what's wrong
        // ------------------------------------------------------------------
        public static List<string> Validate(School game, School baseline, int rivalId, Pools p)
        {
            List<string> bad = new List<string>();
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int id = 1; id < Math.Min(game.Count, 100); id++)
            {
                JObj s = game.Student(id), b = baseline.Student(id);
                if (s == null) { if (b != null) bad.Add(id + ":missing"); continue; }
                if (b != null)
                    foreach (string k in new[] { "Gender", "Class", "Seat", "Club" })
                        if (Json.Str(s[k]) != Json.Str(b[k])) bad.Add(id + ":" + k);
                List<object> sb = s.Arr("ScheduleBlocks"), bb = b == null ? null : b.Arr("ScheduleBlocks");
                if (sb != null && sb.Count > 10) bad.Add(id + ":schedule-too-long");
                if (sb != null && bb != null && sb.Count != bb.Count) bad.Add(id + ":schedule");
                string n = s.Str("Name").Trim();
                if (n.Length == 0) bad.Add(id + ":Name");
                else if (id < 90 && !names.Add(n)) bad.Add(id + ":Name-duplicate");
                int g = IsMale(s) ? 1 : 0;
                if (!p.Hair[g].Contains(s.Str("Hairstyle"))) bad.Add(id + ":Hairstyle");
                if (!p.EyeTypes.Contains(s.Str("EyeType"))) bad.Add(id + ":EyeType");
                if (!p.Acc[g].Contains(s.Str("Accessory"))) bad.Add(id + ":Accessory");
                foreach (string k in new[] { "HairR", "HairG", "HairB", "EyeR", "EyeG", "EyeB" })
                    if (s.Has(k) && (s.Int(k) < 0 || s.Int(k) > 255)) bad.Add(id + ":" + k);
                int per = PersonaOf(s);
                if (per < 0 || per >= PersonaEnum.Length) bad.Add(id + ":Persona");
                int cr = s.Int("Crush");
                if (cr != 0 && (cr == id || cr < 0 || cr >= game.Count || game.Student(cr) == null)) bad.Add(id + ":Crush");
                for (int t = 1; t <= 25; t++) { int v = game.GetTopic(id, t); if (v < 0 || v > 2) { bad.Add(id + ":Topics"); break; } }
                if (id >= 2 && id < 90 && s.Has("Info") && s.Str("Info").Trim().Length == 0) bad.Add(id + ":Info");
            }
            JObj rv = game.Student(rivalId);
            if (rv == null) bad.Add(rivalId + ":rival-missing");
            else if (rv.Int("Crush") != 1) bad.Add(rivalId + ":rival-crush");
            return bad;
        }

        // Fix each problem on its own; if that fails, the student goes back to the campaign's starting
        // version of themselves (known to work) with a new name. Gives up after a few rounds.
        public static List<string> Repair(School game, School pop, School baseline, int rivalId, Pools p, Campaign c, Random r)
        {
            List<string> log = new List<string>();
            for (int round = 0; round < 4; round++)
            {
                List<string> bad = Validate(game, baseline, rivalId, p);
                if (bad.Count == 0) return log;
                foreach (string item in bad)
                {
                    int id = int.Parse(item.Substring(0, item.IndexOf(':')), CultureInfo.InvariantCulture);
                    string what = item.Substring(item.IndexOf(':') + 1);
                    JObj s = game.Student(id), b = baseline.Student(id), ps = pop.Student(id);
                    if (b == null) continue;
                    log.Add("Fixed " + what + " of student " + id + (round > 0 ? " (round " + (round + 1) + ")" : ""));
                    if (s == null || what == "missing") { game.Students[id] = Json.Clone(b); continue; }
                    switch (what)
                    {
                        case "Gender": case "Class": case "Seat": case "Club": s[what] = Json.Clone(b[what]); break;
                        case "schedule": case "schedule-too-long": s["ScheduleBlocks"] = Json.Clone(b["ScheduleBlocks"]); break;
                        case "Name": case "Name-duplicate":
                            s["Name"] = NewName(r, IsMale(s), c, game, id);
                            if (ps != null) ps["Name"] = s["Name"];
                            break;
                        case "Hairstyle": case "EyeType": case "Accessory":
                            if (round < 2) GiveLook(r, p, s, IsRivalId(id), c.Settings.NaturalHairOnly, IsRivalId(id));
                            else foreach (string k in new[] { "Hairstyle", "EyeType", "Accessory", "Stockings" }) if (b.Has(k)) s[k] = b[k];
                            if (ps != null) foreach (string k in new[] { "Hairstyle", "EyeType", "Accessory", "Stockings", "Color", "Eyes", "HairR", "HairG", "HairB", "EyeR", "EyeG", "EyeB" }) if (s.Has(k)) ps[k] = s[k];
                            break;
                        case "Persona": s["Persona"] = b["Persona"]; if (ps != null) ps["Persona"] = b["Persona"]; break;
                        case "Crush": case "rival-crush":
                            s["Crush"] = Json.Like(s["Crush"], IsRivalId(id) ? 1 : (IsRivalId(b.Int("Crush")) ? b.Int("Crush") : 0));
                            if (ps != null) ps["Crush"] = s["Crush"];
                            break;
                        case "Topics": for (int t = 1; t <= 25; t++) { game.SetTopic(id, t, baseline.GetTopic(id, t)); pop.SetTopic(id, t, baseline.GetTopic(id, t)); } break;
                        case "Info": s["Info"] = b.Has("Info") && b.Str("Info").Length > 0 ? b["Info"] : "A student at Akademi."; if (ps != null) ps["Info"] = s["Info"]; break;
                        default:
                            if (what.StartsWith("Hair") || what.StartsWith("Eye")) { s[what] = Json.Like(s[what], 0); if (ps != null) ps[what] = s[what]; }
                            break;
                    }
                }
            }
            List<string> left = Validate(game, baseline, rivalId, p);
            if (left.Count > 0)
            {
                // Last resort: everyone still broken gets their starting identity back (plus a fresh name).
                foreach (int id in left.Select(x => int.Parse(x.Substring(0, x.IndexOf(':')), CultureInfo.InvariantCulture)).Distinct())
                {
                    JObj b = baseline.Student(id);
                    if (b == null) continue;
                    JObj fresh = (JObj)Json.Clone(b);
                    fresh["Name"] = NewName(r, IsMale(fresh), c, game, id);
                    if (IsRivalId(id) && fresh.Has("Crush")) fresh["Crush"] = Json.Like(fresh["Crush"], 1);
                    game.Students[id] = fresh;
                    pop.Students[id] = Json.Clone(fresh);
                    log.Add("Student " + id + " couldn't be fixed and was reset to the campaign's starting template.");
                }
            }
            return log;
        }

        // ------------------------------------------------------------------
        //  The week's intro narration (Custom Mode cutscene text) and the rival's diary
        // ------------------------------------------------------------------
        public static List<string> CutsceneLines(JObj rec)
        {
            int d = rec.Int("Difficulty");
            string special = rec.Str("Special");
            List<string> l = new List<string>
            {
                "Week " + rec.Int("ShownWeek") + ". Another girl has fallen in love with my Senpai.",
                "Her name is " + rec.Str("Name") + "...",
            };
            if (special == "Returning") l.Add("No... I know her. She was here before, in week " + rec.Int("ReturningFromShownWeek") + ". She came back.");
            else if (special == "Mystery") l.Add("Nobody seems to know anything about her. Not even where she came from.");
            else if (special == "Secret") l.Add("There's something about her I can't put my finger on. Something hidden.");
            else l.Add("Everyone says she's the " + rec.Str("Personality").ToLowerInvariant() + " type.");
            if (special == "Legendary") l.Add("They talk about her like she's a legend. I can't let that scare me.");
            if (special == "Detective") l.Add("And she's been asking questions. About the students who disappeared.");
            if (special == "Celebrity") l.Add("She's never alone. Half the school follows her around.");
            if (special == "Bodyguard") l.Add("Two of her classmates never let her out of their sight.");
            string[] how =
            {
                "She doesn't look like much of a threat.",
                "She shouldn't be too much trouble... if I'm careful.",
                "She's just like the others. I know what to do.",
                "This one won't be easy. People are watching out for her.",
                "This one is dangerous. One mistake, and everything is over.",
            };
            l.Add(how[Math.Max(0, Math.Min(4, d))]);
            if (rec.Str("CanonMethod").Length > 0) l.Add("Maybe this time... " + MethodHint(rec.Str("CanonMethod")));
            l.Add("Just like the last girl, she plans to confess to him at 6:00 PM on Friday.");
            l.Add("One way or another, I must eliminate her before the end of the week...");
            return l.Take(15).ToList();
        }

        static string MethodHint(string m)
        {
            switch (m)
            {
                case "Matchmade": return "she could fall for someone else instead.";
                case "Befriended": return "I could make her my friend, and change her mind.";
                case "Betrayed": return "I could befriend her... and then betray her.";
                case "Rejected": return "I could make sure Senpai turns her down.";
                case "Expelled": return "I could get her expelled.";
                case "Bullied": return "the bullies could do my work for me.";
                case "Framed": return "I could make everyone believe she's a criminal.";
                case "Kidnapped": return "she could simply... disappear.";
                default: return "an accident could happen to her. " + m + ", perhaps.";
            }
        }

        // Fill the likes / dislikes slots of the game's diary file, keeping its layout.
        public static string Diary(string original, JObj rec)
        {
            if (string.IsNullOrEmpty(original)) return null;
            Regex rx = new Regex(@"\[c\]\[(?<col>[0-9A-Fa-f]{6})\](?<txt>.*?)\[-\]\[/c\]", RegexOptions.Singleline);
            MatchCollection ms = rx.Matches(original);
            if (ms.Count < 2) return null;
            string likes = string.Join(", ", (rec.Arr("Likes") ?? new List<object>()).Select(Json.Str).ToArray());
            string dislikes = string.Join(", ", (rec.Arr("Dislikes") ?? new List<object>()).Select(Json.Str).ToArray());
            int k = 0;
            return rx.Replace(original, m => { k++; string t = k == 1 ? likes : (k == 2 ? dislikes : m.Groups["txt"].Value); return "[c][" + m.Groups["col"].Value + "]" + t + "[-][/c]"; });
        }
    }

    // ======================================================================
    //  Creating a campaign, advancing it, and writing the game's files
    // ======================================================================
    public class Engine
    {
        public readonly CampaignStore Store;
        public readonly string JsonDir, CustomModeDir;
        public Action<string> Log = s => { };

        public Engine(CampaignStore store, string jsonDir, string customModeDir) { Store = store; JsonDir = jsonDir; CustomModeDir = customModeDir; }

        public Campaign Create(string name, EndlessSettings settings, int seed)
        {
            School baseline = School.LoadGame(JsonDir);
            if (baseline.Count < 21) throw new InvalidOperationException("Custom.json has fewer than 21 students. Open 1980s mode > Custom Mode in the game and press Save once first.");
            Campaign c = new Campaign
            {
                Id = Store.NewId(), Name = name, Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Seed = seed, Settings = settings, Week = 1, Slot = 1,
            };
            Directory.CreateDirectory(Store.Dir(c.Id));
            // Keep a copy of the game's own files as they were, so nothing is lost.
            string orig = Path.Combine(Store.OriginalFilesDir(c.Id), "JSON");
            Directory.CreateDirectory(orig);
            foreach (string n in new[] { "Custom.json", "CustomTopics.json", "Misc.json" })
                if (File.Exists(Path.Combine(JsonDir, n))) File.Copy(Path.Combine(JsonDir, n), Path.Combine(orig, n), true);

            // Students watching a rival ("Guard") are chosen fresh every week, so the starting school has none.
            int guards = 0;
            for (int i = 1; i < baseline.Count; i++)
            {
                JObj s = baseline.Student(i);
                if (s == null || Gen.IsRivalId(i) || s.Arr("ScheduleBlocks") == null) continue;
                foreach (JObj b in s.Arr("ScheduleBlocks").OfType<JObj>())
                    if (b.Str("destination") == "Guard") { b["destination"] = "Hangout"; b["action"] = "Socialize"; guards++; }
            }
            if (guards > 0) Log(guards + " rival-watching blocks in the starting school were turned back into free time.");
            Dictionary<int, int> canon = Gen.Suitors(baseline);
            foreach (KeyValuePair<int, int> kv in canon)
            {
                JObj s = baseline.Student(kv.Key);
                if (s.Has("Crush") && s.Int("Crush") != kv.Value) { s["Crush"] = Json.Like(s["Crush"], kv.Value); Log("Student " + kv.Key + " is the week " + (kv.Value - 10) + " rival's suitor again."); }
            }
            for (int w = 1; w <= 10; w++) { JObj rv = baseline.Student(10 + w); if (rv != null && rv.Has("Crush")) rv["Crush"] = Json.Like(rv["Crush"], 1); }
            School pop = baseline.Clone();
            Store.SaveSchool(c.Id, "baseline", baseline);
            Random r = new Random(seed);
            if (settings.NewSchoolAtStart)
            {
                Gen.Pools p = Gen.MakePools(baseline);
                Dictionary<int, int> suitors = Gen.Suitors(baseline);
                List<object> rel = new List<object>();
                List<int> regs = new List<int>();
                for (int i = 2; i < Math.Min(pop.Count, 90); i++) if (pop.Student(i) != null && !Gen.IsRivalId(i)) regs.Add(i);
                foreach (int i in regs) { Gen.NewStudent(r, c, pop, p, i, suitors); c.AddStat("StudentsGenerated"); }
                // About a third of the school has a crush on someone; a few best friends.
                foreach (int i in regs)
                {
                    if (suitors.ContainsKey(i) || r.Next(3) != 0 || !settings.RandomCrushes) continue;
                    JObj s = pop.Student(i);
                    List<int> others = regs.Where(o => o != i && pop.Student(o).Int("Gender") != s.Int("Gender")).ToList();
                    if (others.Count > 0) s["Crush"] = Json.Like(s["Crush"], others[r.Next(others.Count)]);
                }
                if (settings.RandomRelationships)
                    foreach (int i in regs.OrderBy(x => r.Next()))
                    {
                        if (Gen.FriendOf(rel, i) > 0 || r.NextDouble() > 0.5) continue;
                        List<int> others = regs.Where(o => o != i && Gen.FriendOf(rel, o) == 0 && pop.Student(o).Int("Gender") == pop.Student(i).Int("Gender")).ToList();
                        if (others.Count > 0) rel.Add(new List<object> { (long)i, (long)others[r.Next(others.Count)], "friend", 1L });
                    }
                foreach (int i in regs) pop.Student(i)["Info"] = Gen.StudentInfo(r, pop, rel, i, "");
                if (pop.Misc != null) pop.Misc["EndlessRelations"] = rel;
            }
            Gen.WeekResult wr = Gen.PrepareWeek(c, pop, baseline, null, w => Store.ReadHistory(c.Id, w), true);
            Finish(c, pop, baseline, wr);
            Log("Created Endless campaign \"" + name + "\" (" + c.Id + ").");
            return c;
        }

        // The week that just ended goes into the history, and the next week is made.
        public Gen.WeekResult Advance(Campaign c, IGameState g, int newSlot)
        {
            School baseline = Store.LoadSchool(c.Id, "baseline");
            School pop = Store.LoadSchool(c.Id, "population");
            Store.Backup(c);
            JObj done = Gen.RecordOutcome(c, g);
            if (done != null) Store.WriteHistory(c.Id, done);
            c.WeeksCompleted++;
            c.Week++;
            c.Slot = newSlot;
            Gen.WeekResult wr = Gen.PrepareWeek(c, pop, baseline, g, w => Store.ReadHistory(c.Id, w), false);
            wr.Finished = done;
            Finish(c, pop, baseline, wr);
            JObj glob = Store.Global();
            if (c.WeeksCompleted > glob.Int("LongestCampaign")) { glob["LongestCampaign"] = (long)c.WeeksCompleted; glob["LongestCampaignName"] = c.Name; }
            glob["TotalWeeks"] = (long)(glob.Int("TotalWeeks") + 1);
            Store.SaveGlobal(glob);
            return wr;
        }

        void Finish(Campaign c, School pop, School baseline, Gen.WeekResult wr)
        {
            List<string> fixes = Gen.Repair(wr.Game, pop, baseline, 10 + c.Slot, Gen.MakePools(baseline), c, Gen.WeekRandom(c, 2));
            foreach (string f in fixes) Log(f);
            wr.Notes.AddRange(fixes);
            // A fix may have renamed the rival: keep the record in step with what the game reads.
            JObj rv = wr.Game.Student(10 + c.Slot);
            if (rv != null && rv.Str("Name") != wr.Rival.Str("Name")) { wr.Rival["Name"] = rv.Str("Name"); wr.Rival["Info"] = rv.Str("Info"); }
            c.CurrentRival = wr.Rival;
            c.WeekConfirmed = false;
            c.LastNote = string.Join(" ", wr.Notes.ToArray());
            // Order matters for crashes: population and game files first, campaign.json last.
            Store.SaveSchool(c.Id, "population", pop);
            WriteGame(c, wr.Game);
            Store.SaveCampaign(c);
        }

        // Rebuilds and writes the current week (switching campaigns, or the game came back to the same week).
        public void WriteCurrent(Campaign c, IGameState g)
        {
            School baseline = Store.LoadSchool(c.Id, "baseline");
            School pop = Store.LoadSchool(c.Id, "population");
            if (c.CurrentRival == null) throw new InvalidOperationException("This campaign has no current rival.");
            List<string> notes = new List<string>();
            School game = Gen.BuildGameFiles(pop, baseline, c.CurrentRival, g, Gen.WeekRandom(c, 1), notes);
            Gen.Repair(game, pop, baseline, 10 + c.Slot, Gen.MakePools(baseline), c, Gen.WeekRandom(c, 2));
            WriteGame(c, game);
            Store.SaveCampaign(c);
        }

        void WriteGame(Campaign c, School game)
        {
            game.SaveGame(JsonDir);
            if (!c.Settings.WriteCutscene || CustomModeDir == null || !Directory.Exists(CustomModeDir)) return;
            try
            {
                int slot = c.Slot;
                if (slot >= 2)
                {
                    string dir = Path.Combine(Path.Combine(CustomModeDir, "Cutscenes"), slot.ToString(CultureInfo.InvariantCulture));
                    Directory.CreateDirectory(dir);
                    // The cutscene's pictures and voice lines belong to the old text: put them aside (once).
                    foreach (string f in Directory.GetFiles(dir))
                    {
                        string n = Path.GetFileName(f);
                        if (n.Equals("bgm.wav", StringComparison.OrdinalIgnoreCase)) continue;
                        string keep = Path.Combine(Path.Combine(Store.OriginalFilesDir(c.Id), "Cutscenes"), slot.ToString(CultureInfo.InvariantCulture));
                        Directory.CreateDirectory(keep);
                        if (!File.Exists(Path.Combine(keep, n))) File.Copy(f, Path.Combine(keep, n));
                        if (!n.Equals("Script.txt", StringComparison.OrdinalIgnoreCase)) File.Delete(f);
                    }
                    File.WriteAllText(Path.Combine(dir, "Script.txt"), string.Join("\n", Gen.CutsceneLines(c.CurrentRival).ToArray()));
                }
                string diary = Path.Combine(Path.Combine(CustomModeDir, "Diaries"), "Diary" + slot + ".txt");
                string keepDiary = Path.Combine(Path.Combine(Store.OriginalFilesDir(c.Id), "Diaries"), "Diary" + slot + ".txt");
                if (File.Exists(diary) && !File.Exists(keepDiary)) { Directory.CreateDirectory(Path.GetDirectoryName(keepDiary)); File.Copy(diary, keepDiary); }
                string template = File.Exists(keepDiary) ? File.ReadAllText(keepDiary) : (File.Exists(diary) ? File.ReadAllText(diary) : null);
                string text = Gen.Diary(template, c.CurrentRival);
                if (text != null) File.WriteAllText(diary, text);
            }
            catch (Exception e) { Log("Couldn't write the week's cutscene/diary text: " + e.Message); }
        }

        // Puts back the game's own Custom Mode files (when a campaign is deleted, or on request).
        public void RestoreOriginalFiles(string id)
        {
            string orig = Store.OriginalFilesDir(id);
            if (!Directory.Exists(orig)) return;
            foreach (string n in new[] { "Custom.json", "CustomTopics.json", "Misc.json" })
            {
                string f = Path.Combine(Path.Combine(orig, "JSON"), n);
                if (File.Exists(f)) File.Copy(f, Path.Combine(JsonDir, n), true);
            }
            foreach (string sub in new[] { "Cutscenes", "Diaries" })
            {
                string from = Path.Combine(orig, sub);
                if (!Directory.Exists(from) || CustomModeDir == null) continue;
                foreach (string f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar, '/');
                    string to = Path.Combine(Path.Combine(CustomModeDir, sub), rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.Copy(f, to, true);
                }
            }
        }
    }
}
