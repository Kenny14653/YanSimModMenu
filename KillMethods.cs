// Kill methods (0.28): attack with any weapon and the victim dies the way the Life Note easter egg kills,
// by the game's own Life Note code (the "Shinigami" that carries out what's written in the notebook).
//
// Press the Kill Method key (default L) to switch between:
//   Normal          - the weapon's own attack, untouched.
//   Burning         - Life Note fate 1: bursts into flames.
//   Electrocution   - Life Note fate 2: electrocuted.
//   Falcon Punch    - Life Note fate 3: knocked away by a Falcon Punch.
//   Ebola           - Life Note fate 4: dies of the Ebola effect.
//   Blood Explosion - Life Note fate 5: screams, then bursts apart (dismembered).
//   Turn to Stone   - Life Note fate 6: turned to stone.
//
// Only attacks YOU start with a weapon in hand are changed (the attack prompt on a student).
// Everything else - the Nemesis, the iron maiden, the freezer, events - works as normal.
// If the Life Note's Shinigami isn't in the scene, the normal attack happens and a message says so.

using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace YanSimModMenu
{
    public static class KillMethods
    {
        public enum Method { Normal, Burning, Electrocution, FalconPunch, Ebola, BloodExplosion, TurnToStone }
        public static readonly string[] Names = { "Normal", "Burning", "Electrocution", "Falcon Punch", "Ebola", "Blood Explosion", "Turn to Stone" };

        public static Method Current = Method.Normal;
        public static Action<string> Toast = s => { };

        static ManualLogSource log;
        static bool inTalkInput, attackCalled;
        static readonly Dictionary<StudentScript, float> pendingDramatic = new Dictionary<StudentScript, float>();
        static readonly HashSet<StudentScript> victims = new HashSet<StudentScript>();
        static YandereScript lastYandere;
        public static int Patched;

        public static void Init(Harmony h, ManualLogSource l)
        {
            log = l;
            Patched = 0;
            try
            {
                h.Patch(AccessTools.Method(typeof(StudentScript), "UpdateTalkInput"),
                    prefix: new HarmonyMethod(typeof(KillMethods), "TalkPrefix"),
                    finalizer: new HarmonyMethod(typeof(KillMethods), "TalkFinalizer"));
                Patched++;
                h.Patch(AccessTools.Method(typeof(StudentScript), "AttackReaction"),
                    prefix: new HarmonyMethod(typeof(KillMethods), "AttackPrefix"));
                Patched++;
                log.LogInfo("Kill methods ready (" + Patched + " hooks).");
            }
            catch (Exception e) { log.LogWarning("Kill methods couldn't start: " + e.Message); }
        }

        public static void Cycle()
        {
            Current = (Method)(((int)Current + 1) % Names.Length);
            Toast("Kill method: " + Names[(int)Current]);
        }

        // UpdateTalkInput is where the game turns the attack button into an attack. Usually it calls AttackReaction
        // straight away. For students who get a "dramatic" reaction (Raibaru), it only sets things up and calls
        // AttackReaction later from UpdateRoutine, after the close-up camera; that later call is remembered here.
        static void TalkPrefix(StudentScript __instance, out StudentScript __state)
        {
            inTalkInput = true;
            attackCalled = false;
            __state = null;
            try { if (__instance.Yandere != null) __state = __instance.Yandere.TargetStudent; } catch (Exception) { }
        }

        static Exception TalkFinalizer(StudentScript __instance, StudentScript __state, Exception __exception)
        {
            inTalkInput = false;
            try
            {
                YandereScript y = __instance.Yandere;
                if (!attackCalled && __state == null && y != null && y.TargetStudent == __instance && __instance.DramaticReaction)
                    pendingDramatic[__instance] = Time.time;
            }
            catch (Exception) { }
            return __exception;
        }

        static bool IsDown(StudentScript s)
        {
            if (s == null) return true;
            if (!s.enabled) return true;   // turned to stone
            if (s.Dying || s.Burning || s.Electrocuted || s.DeathType != DeathType.None) return true;
            RagdollScript r = s.Ragdoll;
            return r != null && r.enabled;
        }

        // Runs when an attack on a student starts. Returning false skips the normal attack.
        static bool AttackPrefix(StudentScript __instance)
        {
            try { return AttackPrefixInner(__instance); }
            catch (Exception e)
            {
                if (log != null) log.LogWarning("[Kill method] " + e.Message);
                try { return !IsDown(__instance); } catch (Exception) { return true; }
            }
        }

        static bool AttackPrefixInner(StudentScript __instance)
        {
            StudentScript s = __instance;
            bool fromTalk = inTalkInput;
            if (fromTalk) attackCalled = true;
            bool dramatic = false;
            float t;
            if (!fromTalk && pendingDramatic.TryGetValue(s, out t))
            {
                pendingDramatic.Remove(s);
                dramatic = Time.time - t < 20f && !s.Teacher;   // never the teacher's "take down Yandere-chan" call
            }
            if (Current == Method.Normal || (!fromTalk && !dramatic)) return true;   // not an attack the player started

            YandereScript y = s.Yandere;
            if (y == null || !y.Armed || IsDown(s) || y.Struggling) return true;

            // Exactly what the game does when a Life Note fate comes true (StudentScript.LateUpdate):
            // TargetStudent = victim; Shinigami.Effect = fate - 1; Shinigami.Attack(); TargetStudent = null.
            GazerEyesScript sh = null;
            try { sh = s.StudentManager != null ? s.StudentManager.Shinigami : null; if (sh == null) sh = y.GazerEyes; } catch (Exception) { }
            if (sh == null) { Toast("The Life Note isn't available in this scene; normal attack used."); return true; }

            bool started = false, failed = false;
            int keepEffect = sh.Effect;
            try
            {
                // The normal attack hides the victim's prompt first; without it the dead student's prompt
                // stays the "nearest prompt" and blocks everyone else's.
                if (s.Prompt != null)
                {
                    s.Prompt.Hide();
                    s.Prompt.enabled = false;
                    if (y.NearestPrompt == s.Prompt) y.NearestPrompt = null;
                }
                y.TargetStudent = s;
                started = true;
                if (Current == Method.TurnToStone) SafeTurnToStone(s, y);   // the game's own version breaks on some models
                else { sh.Effect = (int)Current - 1; sh.Attack(); }
            }
            catch (Exception e)
            {
                failed = true;
                log.LogWarning("[Kill method] " + Names[(int)Current] + " on " + s.Name + " hit an error: " + e.Message);
            }
            finally { try { sh.Effect = keepEffect; } catch (Exception) { } }

            if (started && failed && !IsDown(s))
            {
                // The effect didn't take. Hand back to the game's normal attack with everything as the game left it.
                y.TargetStudent = s;
                Toast(Names[(int)Current] + " didn't work on " + s.Name + "; normal attack used.");
                return true;
            }

            // Done: let go of the victim like the Life Note does, and make sure Yandere-chan can move again.
            victims.Add(s);
            lastYandere = y;
            if (!IsDown(s)) watch[s] = Time.time + 2.5f;   // e.g. the Falcon Punch lands a moment later
            FreeYandere(y, dramatic);
            if (dramatic) { try { s.DramaticReaction = false; if (s.DramaticCamera != null) s.DramaticCamera.gameObject.SetActive(false); } catch (Exception) { } }
            log.LogInfo("[Kill method] " + s.Name + ": " + Names[(int)Current] + " (Life Note)" + (dramatic ? " after the close-up" : "") + ".");
            return false;
        }

        static void FreeYandere(YandereScript y, bool dramatic)
        {
            try
            {
                y.TargetStudent = null;
                if (dramatic) { y.StruggleIminent = false; y.Invisible = false; }
                if (!y.Attacking && !y.Struggling) y.CanMove = true;   // she could move when she pressed attack
            }
            catch (Exception e) { log.LogWarning("[Kill method] Couldn't free Yandere-chan: " + e.Message); }
        }

        // StudentScript.TurnToStone, step by step, but each step on its own and only on materials that exist.
        // (The game's version stops halfway on models with fewer than 3 materials, like the nurse, leaving a grey
        // student who still walks around and fights.)
        static void SafeTurnToStone(StudentScript s, YandereScript y)
        {
            Texture stone = y.Stone;
            CosmeticScript c = s.Cosmetic;
            if (c != null)
            {
                Step(() => Stone(c.RightEyeRenderer, stone, true));
                Step(() => Stone(c.LeftEyeRenderer, stone, true));
                Step(() => Stone(c.HairRenderer, stone, true));
            }
            Step(() =>
            {
                Material[] m = s.MyRenderer.materials;
                int n = Mathf.Min(3, m.Length);
                for (int i = 0; i < n; i++) m[i].mainTexture = stone;
                if (s.Teacher && m.Length > 3 && c != null && c.TeacherAccessories != null && c.TeacherAccessories.Length > 8 &&
                    c.TeacherAccessories[8] != null && c.TeacherAccessories[8].activeInHierarchy) m[3].mainTexture = stone;
                for (int i = 0; i < Mathf.Min(2, m.Length); i++) m[i].SetFloat("_BlendAmount", 0f);
            });
            Step(() => { if (s.PickPocket != null) { s.PickPocket.enabled = false; s.PickPocket.Prompt.Hide(); s.PickPocket.Prompt.enabled = false; } });
            Step(() => { if (s.DetectionMarker != null) UnityEngine.Object.Destroy(s.DetectionMarker.gameObject); });
            Step(() => { if (y.Petrify != null) AudioSource.PlayClipAtPoint(y.Petrify, s.transform.position + Vector3.up); });
            Step(() => { if (y.Pebbles != null) UnityEngine.Object.Instantiate(y.Pebbles, s.Hips.position, Quaternion.identity); });
            // the important part: stop the student completely
            Step(() => { Behaviour pf = PathfindingField.GetValue(s) as Behaviour; if (pf != null) pf.enabled = false; });
            Step(() => { if (s.ShoeRemoval != null) s.ShoeRemoval.enabled = false; });
            Step(() => s.CharacterAnimation.Stop());
            Step(() => s.SpeechLines.Stop());
            Step(() => { s.Prompt.Hide(); s.Prompt.enabled = false; });
            Step(() => s.enabled = false);
        }

        static readonly System.Reflection.FieldInfo PathfindingField = AccessTools.Field(typeof(StudentScript), "Pathfinding");

        static void Stone(Renderer r, Texture tex, bool white)
        {
            if (r == null) return;
            Material[] m = r.materials;
            for (int i = 0; i < Mathf.Min(2, m.Length); i++) { m[i].mainTexture = tex; if (white && i == 0) m[i].color = Color.white; }
        }

        static void Step(Action a)
        {
            try { a(); } catch (Exception e) { log.LogInfo("[Kill method] (stone step skipped: " + e.Message + ")"); }
        }

        // Backup: if anything points Yandere-chan back at someone this mod killed while she's free, let go of them.
        // Never touches a struggle or an attack in progress.
        static readonly Dictionary<StudentScript, float> watch = new Dictionary<StudentScript, float>();

        public static void Update()
        {
            if (watch.Count > 0)
            {
                List<StudentScript> due = null;
                foreach (KeyValuePair<StudentScript, float> kv in watch) if (kv.Key == null || Time.time >= kv.Value) (due ?? (due = new List<StudentScript>())).Add(kv.Key);
                if (due != null) foreach (StudentScript st in due)
                {
                    watch.Remove(st);
                    if (st == null || IsDown(st)) continue;
                    // The effect missed: give the student their prompt back so they can be attacked again.
                    try { victims.Remove(st); st.Prompt.enabled = true; } catch (Exception) { }
                    Toast(st.Name + " survived; try again.");
                    log.LogInfo("[Kill method] " + st.Name + " survived the effect; prompt restored.");
                }
            }
            YandereScript y = lastYandere;
            if (y == null || victims.Count == 0) return;
            StudentScript t = y.TargetStudent;
            if (t != null && victims.Contains(t) && IsDown(t) && !y.Attacking && !y.Struggling && !y.StruggleIminent)
            {
                y.TargetStudent = null;
                log.LogInfo("[Kill method] Cleared a leftover target (" + t.Name + ").");
            }
        }

        public static void OnSceneLoaded()
        {
            inTalkInput = false;
            pendingDramatic.Clear();
            watch.Clear();
            victims.Clear();
            lastYandere = null;
        }
    }
}
