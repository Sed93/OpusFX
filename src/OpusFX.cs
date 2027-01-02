// OpusFX 5.6.0 - gore and dying for SPT 5.0. Code and art made by Claude (Opus).
// Cosmetic only: never touches health, damage, kills or inventories.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Configuration;
using BepInEx.Logging;
using Comfort.Common;
using DeferredDecals;
using EFT;
using Il2CppSystems.Effects;
using EFT.Ballistics;
using EFT.Interactive;
using EFT.InventoryLogic;
using Diz.Resources;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;


namespace OpusFX
{
    /// The F12 menu looks for a class with exactly this name and reads these fields.
    internal sealed class ConfigurationManagerAttributes { public Action<ConfigEntryBase> CustomDrawer; public bool? HideDefaultButton, HideSettingName, IsAdvanced, ShowRangeAsPercent; public string Category, DispName; public int? Order; }

    internal enum Limb { Head, LeftArm, RightArm, LeftLeg, RightLeg, LeftShin, RightShin, LeftHand, RightHand }

    [BepInPlugin("local.opusfx", "OpusFX", "5.6.0")]
    [BepInDependency("com.janky.hollywoodfx", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.fika.core", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BasePlugin
    {
        internal static new ManualLogSource Log;
        internal static Plugin I; internal static bool Headless; internal static Knob<bool> SameFalls;

        internal static Knob<bool> OldSounds, Voices, Dismember, DismemberDead, Falling, ArmsMove, Always, LogHits, Stumps, Reactions, Helmets, Faces, Murphy;
        internal static Knob<float> VoiceVolume, StruggleChance, StruggleForce, TurnChance, CrawlChance, StaggerSpeed, Violence, AmmoImpact, ArmSwing, StumbleChance, WalkChance, LimbMult, FightTime, BulletMult, WholeLeg, HalfHead, Patience, RunOn, Fountain, BloodAmount, BloodBright, CutBright, SplatSize, BlastMult, BlastForce, HelmetChance;
        internal static Knob<int> MaxPieces, ExtraSteps;
        internal static Knob<bool> WallBlood, Holes, OpenUp, Halves;
        internal static Knob<float> WallSize, WallRuns, Clots, Mist, HoleSize, HoleExit, HalfChance, GutCount, GoreAmount;

        internal readonly Bodies Bodies = new Bodies();
        private Harmony _harmony;
        private static readonly HashSet<string> Reported = new HashSet<string>();

        public override void Load()
        {
            I = this; Log = base.Log;
            Headless = Application.isBatchMode;
            ClassInjector.RegisterTypeInIl2Cpp<Pulse>(); AddComponent<Pulse>();
            // First two texts: where it is saved in the config file. Those never change, so nobody loses his settings. The rest is what the menu shows, top to bottom.
            const string A = "1. Dismemberment", B = "2. Body reactions", H = "3. Helmets", T = "4. Testing", F = "5. Falling", S = "6. Dying sounds", G = "7. On the ground", X = "8. Fun";

            Menu("0. More settings");
            if (!Headless) Config.Bind("0. Hint", "Advanced settings", false, new ConfigDescription("Some settings are for fine tuning and stay hidden until you ask for them. This is the same box as \"Advanced settings\" at the top of this window, and it counts for all mods.", null, new ConfigurationManagerAttributes { Category = _menu, DispName = "Fine tuning", Order = _order--, CustomDrawer = AdvancedHint, HideDefaultButton = true }));

            Menu("1. Bullet wounds");
            Holes = Add(A, "Bullet holes in bodies", true, "Bullet holes", "Every bullet leaves a real hole in clothes, gear and body. Hits from before the kill show up when he dies. The rest of this list, and explosions tearing bodies open or in half, only work with this on.");
            HoleSize = Add(A, "Bullet hole size", 1f, "Hole size", "How big the holes are, both where the bullet goes in and where it comes out. 1 = normal, 2 = twice as big.", .4f, 2.5f);
            GoreAmount = Add(A, "Gore around wounds", 1f, "Gore around holes", "Torn flesh, soaked cloth and blood running down around every hole. More hits in one place make it worse. 0 = clean holes, 2 = a lot. Lower it if many bodies slow the game down.", 0f, 2f);
            HoleExit = Add(A, "Exit wound chance percent", 75f, "Exit wound chance", "How often a normal rifle round comes out the other side and tears a bigger hole there. Weak rounds do it less, heavy ones always.", 0f, 100f);
            OpenUp = Add(A, "Open chest and belly", true, "Chest and belly tear open", "A few hits close together, or one really heavy round, tear the body open: ribs, lungs, heart, liver and guts. Needs bullet holes on.");

            Menu("2. Heads, arms and legs");
            Dismember = Add(A, "Enabled", true, "Can be shot off", "The main switch: hits that kill can take off a head, arm or leg. The caliber and ammo decide the chance.");
            DismemberDead = Add(A, "Also on dead bodies", true, "On dead bodies too", "Shooting or blowing up a dead body can take parts off too. Off = only the shot that kills can do it.");
            BulletMult = Add(A, "Bullet chance multiplier", 1f, "Chance from bullets", "Multiplies the chance of each caliber. 1 = normal, 0 = never.", 0f, 10f);
            BlastMult = Add(A, "Explosion chance multiplier", 1f, "Chance from explosions", "Multiplies the chance. Also counts for bodies torn open or in half. 1 = normal, 0 = never.", 0f, 3f);
            HalfHead = Add(A, "Half head chance percent", 75f, "Only part of the head", "When a headshot opens the head: how often only a part of it goes. Heavy rounds take the whole head more often. Dead bodies always lose it in stages, except to the heaviest rounds.", 0f, 100f);
            Faces = Add(A, "Broken faces", true, "Broken faces", "When a part of the head is gone, the rest of the face shows it: hanging jaw, eyes rolled away, blood from nose and mouth.");
            MaxPieces = Add(A, "Max loose pieces", 40, "Max loose pieces", "How many limbs and chunks can lie around at once. The oldest disappear first. Lower it if the game runs badly.", 0, 120);
            LimbMult = Add(A, "Arm and leg chance multiplier", 1f, "Extra chance for arms and legs", "Bullets on arms and legs only, on top of \"Chance from bullets\". Heads are not affected.", 0f, 5f, true);
            WholeLeg = Add(A, "Whole leg chance percent", 10f, "Whole leg instead of knee", "When a leg comes off: how often all of it, up to the hip. The rest splits at the knee. Only the very heaviest rounds and mines double it, hits below the knee never do it.", 0f, 100f, true);

            Menu("3. Explosions");
            Halves = Add(A, "Explosions tear bodies in half", true, "Tear bodies in half", "A grenade or mine right next to somebody cuts him in two at the waist. Further away it opens his chest or belly. Needs bullet holes on.");
            HalfChance = Add(A, "Torn in half chance percent", 85f, "Torn in half chance", "For an explosion right on him. It gets less with distance, up to about 2.5 m.", 0f, 100f);
            GutCount = Add(A, "Hanging guts", 1f, "Hanging guts", "How many guts hang out of a body that was torn open or in half. 0 = none, 2 = a lot.", 0f, 2f);
            Reactions = Add(B, "Enabled", true, "Throw dead bodies", "Explosions throw dead bodies. Bullets push them too, unless HollywoodFX already does that.");
            BlastForce = Add(B, "Explosion force", 1f, "Throw force", "How hard explosions throw dead bodies. 0 = not at all, 1 = normal, 3 = they fly.", 0f, 3f);

            Menu("4. Blood");
            BloodAmount = Add(A, "Blood amount", 1f, "Blood amount", "The big one for all blood: pools, splatter, soaked clothes and what flies through the air. 0 = none, 1 = normal, 3 = a lot.", 0f, 3f);
            BloodBright = Add(A, "Blood brightness", .5f, "Blood brightness", "Colour of blood in the air and on walls. Lower = darker and deeper red, higher = brighter. New blood gets the new colour.", .1f, 1.5f);
            Stumps = Add(A, "Blood from stumps", true, "Bleeding stumps", "Stumps bleed: spurts, a growing pool, splatter and soaked clothes.");
            Fountain = Add(A, "Neck fountain", 1f, "Neck fountain", "When the whole head is gone the neck pumps blood into the air, with the heartbeat, for a few seconds. How strong. 0 = none.", 0f, 2f);
            Clots = Add(A, "Flying clots", 1f, "Flying clots", "Thick dark lumps that fly out of a hit. 0 = none, 1 = normal, 3 = a lot.", 0f, 3f);
            Mist = Add(A, "Red mist", 1f, "Red mist", "The red cloud that hangs in the air for a moment after a hit. 0 = none, 1 = normal, 3 = thick.", 0f, 3f);
            SplatSize = Add(A, "Splat size", .45f, "Burst size", "Size of the burst when a head or limb comes off, and of the spurts after it.", .2f, 3f, true);
            CutBright = Add(A, "Cut brightness", 1f, "Raw flesh brightness", "Colour of the cut on bodies and loose limbs. Lower = darker. Works right away.", .2f, 2.5f, true);

            Menu("5. Blood on walls and floors");
            WallBlood = Add(A, "Blood on walls and floors", true, "Splats and pools", "Kill shots and shots into dead bodies throw blood on whatever is behind them, and dead bodies bleed a pool that slowly spreads.");
            WallSize = Add(A, "Wall splat size", 1f, "Splat size", "How big the splats on walls and floors are. 1 = normal.", .3f, 2.5f);
            WallRuns = Add(A, "Blood runs down walls", 1f, "Runs down the wall", "How many lines of blood run down from a splat on a wall. 0 = none, 1 = normal, 3 = a lot.", 0f, 3f);

            Menu("6. Falling");
            Falling = Add(F, "Enabled", true, "Realistic falling", "Bots keep a little muscle when they die: they crumple, stagger or buckle on a hit leg. Fatal headshots drop them on the spot.");
            SameFalls = Add(F, "Same for everybody", true, "Same fall for everybody", "With Fika: everyone who has OpusFX sees the same fall and the same limbs come off. The host or headless needs OpusFX too, and his settings count for everybody while you play. Yours come back afterwards. Blood, sound and wound looks stay your own.");
            StumbleChance = Add(F, "Stagger chance percent", 50f, "Stagger chance", "How often a body shot makes them stagger a few steps first. The rest crumple.", 0f, 100f);
            WalkChance = Add(F, "Stagger chance while moving", 80f, "Stagger chance when moving", "Same, for bots that were walking or running: they stagger on the way they were going.", 0f, 100f);
            ArmsMove = Add(F, "Arms and pain", true, "Arms and pain", "Arms fight along: out for balance, to the wound, and to the ground at the end. The body sways and winces.");
            AmmoImpact = Add(B, "Ammo power matters", 1f, "Ammo power matters", "How much the round that hits decides: weight, speed and damage. A 9 mm lets him stumble on, a .338 ends it. 0 = every round does the same.", 0f, 1.5f, true);
            FightTime = Add(F, "Fight time", 1.3f, "Fight for balance", "How long they fight for balance. 1 = about 0.75 s for a crumple and 1.7 s for a stagger.", .4f, 2f, true);
            ExtraSteps = Add(F, "Extra steps", 4, "Extra steps", "A stagger gets 1 to this many steps on top, random each time. 0 = none.", 0, 6, true);
            RunOn = Add(F, "Runs on when hit chance percent", 90f, "Runs on when hit running", "How often somebody shot while running keeps going for a few more steps, bent over, until he goes down or runs into a wall.", 0f, 100f);
            StaggerSpeed = Add(F, "Stagger speed", 1.2f, "Stagger speed", "How fast and how far they stumble around. 1 = calm, 1.4 = all over the place.", .4f, 1.4f, true);
            Violence = Add(F, "Stagger violence", 1.3f, "Stagger violence", "How hard they are thrown around while they fight for balance. 0 = calm.", 0f, 1.6f, true);
            ArmSwing = Add(F, "Arm swing", 1.3f, "Arm swing", "How much the arms swing while he staggers. 0 = held out quietly.", 0f, 2f, true);

            Menu("7. Dying");
            StruggleChance = Add(G, "Struggle chance percent", 65f, "Struggle chance", "How often they still fight on the ground before they go limp: choking, gasping, crawling. Fatal headshots never do.", 0f, 100f);
            Voices = Add(S, "Enabled", true, "Dying sounds", "Bots groan in their own voice while they go down, grunt when hit again, and choke on their blood on the ground. Fatal headshots stay silent.");
            OldSounds = Add(S, "Old sounds", false, "Use the old sounds", "Off: every bot coughs and groans in his own voice and slowly drowns. On: the dying sounds from before version 5.6. Counts from the next kill on, and only for what you hear yourself.");
            VoiceVolume = Add(S, "Volume", 1f, "Volume", "How loud the dying sounds are. 1 = as loud as the game's own pain sounds, 0 = silent.", 0f, 2f);
            StruggleForce = Add(G, "Struggle strength", 1.2f, "Struggle strength", "How hard they move while they struggle on the ground. Lower = weaker.", .3f, 1.5f, true);
            TurnChance = Add(G, "Turn over chance percent", 35f, "Turn over chance", "How often a bot that landed on his face manages to turn himself over. The others struggle face down.", 0f, 100f, true);
            CrawlChance = Add(G, "Crawl chance percent", 45f, "Crawl chance", "How often a bot that still fights on the ground tries to crawl away on his belly. One that lies on his back rolls over first. He needs at least one good arm.", 0f, 100f);

            Menu("8. Extras");
            Helmets = Add(H, "Enabled", true, "Helmets fly off", "Fatal headshots can knock the helmet off. Looks only: the real one stays in the body's inventory.");
            HelmetChance = Add(H, "Chance percent", 40f, "Helmet chance", "How often a fatal headshot knocks the helmet off.", 0f, 100f);
            Murphy = Add(X, "Murphy mode", false, "Murphy mode", "Not realistic at all. A bot you killed stays on his feet and dances for as long as you keep shooting him, and only drops when you stop. He is dead either way.");
            Patience = Add(X, "Murphy waits this long", .6f, "Murphy patience", "Seconds without a hit before he finally goes down. Raise it for slow guns.", .2f, 2.5f);

            if (!Headless && IL2CPPChainloader.Instance.Plugins.ContainsKey("com.fika.core"))
                Config.Bind("8. Headless", "Settings page", false, new ConfigDescription("Playing on a headless? Then its settings count, not yours. This opens them in your browser. The server needs OpusFX.Server for it.", null, new ConfigurationManagerAttributes { Category = _menu, DispName = "Settings of the headless", Order = _order--, CustomDrawer = e => { if (GUILayout.Button("Open in the browser", GUILayout.ExpandWidth(true))) Safe("Settings page", Panel.Open); }, HideDefaultButton = true }));

            Menu("9. Reset and testing");
            Config.Bind("9. Reset", "Reset everything", false, new ConfigDescription("Puts every OpusFX setting back to its default.", null, new ConfigurationManagerAttributes { Category = _menu, Order = _order--, CustomDrawer = ResetButton, HideDefaultButton = true, HideSettingName = true }));
            Always = Add(T, "Every hit takes the part off", false, "Every hit takes the part off", "For testing: any bullet in a head, arm or leg removes it, on the kill or on the body.", true);
            LogHits = Add(T, "Write hits to the log", false, "Write hits to the log", "For testing: writes what every hit did to BepInEx/LogOutput.log.", true);

            Rules.Set(Dismember, DismemberDead, BulletMult, BlastMult, HalfHead, LimbMult, WholeLeg, Halves, HalfChance, Reactions, BlastForce, Falling, StumbleChance, WalkChance, ArmsMove, AmmoImpact, FightTime, ExtraSteps, RunOn,
                StaggerSpeed, Violence, ArmSwing, StruggleChance, StruggleForce, TurnChance, CrawlChance, Helmets, HelmetChance, Murphy, Patience, Always);
            if (Headless) { Log.LogInfo("Headless: nothing to look at here, but its settings count for everybody."); Safe("Fika", () => Net.Join(true)); return; }

            CutBright.Entry.SettingChanged += (o, e) => Safe("Cut colour", Art.Redden);
            OldSounds.Entry.SettingChanged += (o, e) => Safe("Old sounds", Sound.Warm);
            BloodBright.Entry.SettingChanged += (o, e) => Safe("Wall blood colour", Blood.Shade);

            _harmony = new Harmony("local.opusfx");
            Hook("death", typeof(Player), "OnDead", null, nameof(Hooks.AfterDeath), true);
            Hook("limb hits", typeof(Player), "ApplyDamageInfo", null, nameof(Hooks.BeforeDamage), false);
            Hook("hits on bodies", typeof(ClientGameWorld), "ShotDelegate", null, nameof(Hooks.AfterShot), true);
            Hook("explosions", typeof(ExplosionSharedMethods), "Explosion", null, nameof(Hooks.BeforeExplosion), false);
            Hook("ragdoll time limit", typeof(Corpse), "CheckCorpseIsStill", null, nameof(Hooks.AfterStillCheck), true);
            Hook("blood of others", typeof(DeferredDecalRenderer), "AddCubeToMesh", null, nameof(Hooks.BeforeDecal), false);
            Hook("raid start", typeof(GameWorld), "OnGameStarted", null, nameof(Hooks.AfterRaidStart), true);
            Hook("raid end", typeof(GameWorld), "Dispose", null, nameof(Hooks.BeforeRaidEnd), false);
            Safe("Fika", () => Net.Install(_harmony)); Safe("Fika", () => Net.Join(false));
        }

        private string _menu; private int _order = 1000;
        /// The settings that follow go under this heading, in the order they are written.
        private void Menu(string heading) { _menu = heading; }
        private Knob<V> Add<V>(string section, string key, V normal, string name, string text, AcceptableValueBase range, bool advanced)
        {
            bool percent = range is AcceptableValueRange<float> r && r.MinValue == 0f && r.MaxValue == 100f; object n = normal;
            string back = n is bool on ? (on ? "on" : "off") : Convert.ToString(n, System.Globalization.CultureInfo.InvariantCulture) + (percent ? "%" : "");
            var look = new ConfigurationManagerAttributes { Category = _menu, DispName = name, Order = _order--, IsAdvanced = advanced }; if (percent) look.ShowRangeAsPercent = true;
            return new Knob<V>(Config.Bind(section, key, normal, new ConfigDescription(text + " Default: " + back + ".", range, look)));
        }
        private Knob<bool> Add(string section, string key, bool normal, string name, string text, bool advanced = false) { return Add(section, key, normal, name, text, null, advanced); }
        private Knob<float> Add(string section, string key, float normal, string name, string text, float from, float to, bool advanced = false) { return Add(section, key, normal, name, text, new AcceptableValueRange<float>(from, to), advanced); }
        private Knob<int> Add(string section, string key, int normal, string name, string text, int from, int to, bool advanced = false) { return Add(section, key, normal, name, text, new AcceptableValueRange<int>(from, to), advanced); }

        private float _sure = -9f;

        private static ConfigEntry<bool> _advanced; private bool _rebuild;
        /// Nobody finds the box at the top of the window by himself. So say it here, and do it with one click.
        private void AdvancedHint(ConfigEntryBase e)
        {
            if (_advanced == null && IL2CPPChainloader.Instance.Plugins.TryGetValue("com.bepis.bepinex.configurationmanager", out PluginInfo info) && info.Instance is BasePlugin window) window.Config.TryGetEntry("Filtering", "Show advanced", out _advanced);
            bool on = _advanced != null && _advanced.Value; GUILayout.Label(on ? "All settings are shown." : "There is more! Tick \"Advanced settings\" at the top of this window.", GUILayout.ExpandWidth(true));
            if (_advanced != null && GUILayout.Button(on ? "Hide them" : "Show them", GUILayout.ExpandWidth(false))) { _advanced.Value = !on; _rebuild = true; }
        }
        /// The window only looks at its box again when it is told to. Not while it is being drawn.
        private void Rebuild()
        {
            object window = IL2CPPChainloader.Instance.Plugins["com.bepis.bepinex.configurationmanager"].Instance;
            window.GetType().GetMethod("BuildFilteredSettingList", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(window, null);
        }

        /// Asks once more before it does anything, a wrong click would throw away everybody's tuning.
        private void ResetButton(ConfigEntryBase e)
        {
            bool sure = Time.realtimeSinceStartup - _sure < 4f;
            if (!GUILayout.Button(sure ? "Sure? Click again to reset everything" : "Reset all settings to default", GUILayout.ExpandWidth(true))) return;
            if (!sure) { _sure = Time.realtimeSinceStartup; return; }
            _sure = -9f;
            Safe("Reset", () =>
            {
                Config.SaveOnConfigSet = false;
                try { foreach (ConfigDefinition k in Config.Keys.ToList()) Config[k].BoxedValue = Config[k].DefaultValue; }
                finally { Config.SaveOnConfigSet = true; Config.Save(); }
                Log.LogInfo("All settings are back to default.");
            });
        }

        private void Hook(string what, Type type, string method, Type[] args, string mine, bool postfix)
        {
            try
            {
                MethodInfo target = AccessTools.DeclaredMethod(type, method, args);
                if (target == null) throw new MissingMethodException(type.FullName, method);
                var h = new HarmonyMethod(typeof(Hooks), mine);
                _harmony.Patch(target, postfix ? null : h, postfix ? h : null);
                Log.LogInfo("Hook ready: " + what);
            }
            catch (Exception e) { Log.LogError("Hook failed (" + what + "), that part stays off: " + e.Message); }
        }

        /// Runs one feature step. A failure is logged once and never reaches the game or the other features.
        internal static void Safe(string what, Action a)
        {
            long t = System.Diagnostics.Stopwatch.GetTimestamp();
            try { a(); }
            catch (Exception e) { if (Reported.Add(what)) Log.LogError(what + " failed: " + e); }
            Cost.Add(what, System.Diagnostics.Stopwatch.GetTimestamp() - t);
        }

        internal void FixedUpdate()
        {
            if (Headless) return;
            Safe("Falling", Bodies.FixedTick);
            Safe("Falling", () => Bodies.Forces(Time.fixedDeltaTime));
            Safe("Falling", () => Shared.Fixed(Time.fixedDeltaTime));
        }
        internal void Update() { if (Headless) { Safe("Link", Net.Call); Safe("Settings page", Panel.Tick); return; } if (_rebuild) { _rebuild = false; Safe("Settings window", Rebuild); } Safe("Link", Net.Call); Cost.Frame(); Safe("Update", Bodies.Tick); if (Art.Ready) Safe("Light meter", LightMeter.Tick); }

        internal void LoadArt() { if (!Art.Started) Pulse.Run(Art.Load()); }
    }

    /// How long everything took. Only slow frames end up in the log, at most one line every two seconds.
    internal static class Cost
    {
        private static readonly Dictionary<string, long> _now = new Dictionary<string, long>(); private static float _next; private static string _worst; private static float _ms; private static int _slow, _all, _gc; private static double _own;
        // On 5.0 the game's own thread counts as a background thread, so it is known by its number.
        private static int _main = -1; private static readonly Dictionary<string, long> _sum = new Dictionary<string, long>(); private static int _frames; private static float _since, _time;
        private static readonly string[] Whole = { "Update", "Falling", "Blood in the air", "Loading", "Fresh skins", "Light meter", "Limb hit", "Shot on body", "Death", "Explosion", "Blood of others", "Rest check" };
        internal static void Add(string what, long ticks) { if (Environment.CurrentManagedThreadId != _main) return; _now.TryGetValue(what, out long t); _now[what] = t + ticks; }

        internal static void Frame()
        {
            _main = Environment.CurrentManagedThreadId;
            float ms = Time.unscaledDeltaTime * 1000f; _all++; long o = 0; foreach (string w in Whole) if (_now.TryGetValue(w, out long a)) o += a; double own = Ms(o);
            if (ms > 28f) { _slow++; _own += own; if (ms > _ms) { _ms = ms; _worst = own.ToString("0.0") + " ms of it this mod (" + string.Join(", ", _now.Where(x => x.Key != "Update" && x.Key != "Falling" && Ms(x.Value) > .4).OrderByDescending(x => x.Value).Take(6).Select(x => x.Key + " " + Ms(x.Value).ToString("0.0")).ToArray()) + ")"; } }
            foreach (KeyValuePair<string, long> x in _now) { _sum.TryGetValue(x.Key, out long t); _sum[x.Key] = t + x.Value; }
            _now.Clear(); _frames++; _time += ms;
            if (Time.unscaledTime - _since > 10f)
            {
                long all = 0; foreach (string w in Whole) if (_sum.TryGetValue(w, out long a)) all += a; double each = Ms(all) / _frames;
                if (Plugin.LogHits.Value && Plugin.I.Bodies.Count > 0) Plugin.Log.LogInfo("Load: " + each.ToString("0.00") + " of " + (_time / _frames).ToString("0.0") + " ms a frame is this mod, " + Plugin.I.Bodies.Count + " bodies, " + Gut.Awake + " guts moving. Most: " + string.Join(", ", _sum.Where(x => x.Key != "Update" && x.Key != "Falling").OrderByDescending(x => x.Value).Take(6).Select(x => x.Key + " " + (Ms(x.Value) / _frames).ToString("0.00")).ToArray()));
                _sum.Clear(); _frames = 0; _time = 0f; _since = Time.unscaledTime;
            }
            if (Time.unscaledTime < _next) return;
            int gc = GC.CollectionCount(0);
            if (_slow > 0 && Plugin.LogHits.Value) Plugin.Log.LogInfo("Slow: " + _slow + " of " + _all + " frames, this mod " + (_own / _slow).ToString("0.0") + " ms each, memory cleaned " + (gc - _gc) + "x. Worst " + _ms.ToString("0") + " ms, " + _worst);
            _next = Time.unscaledTime + 2f; _slow = _all = 0; _ms = 0f; _own = 0.0; _worst = null; _gc = gc;
        }
        private static double Ms(long t) { return t * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
    }

    /// Playing with others through Fika. Nothing of Fika is needed to run without it, everything is looked up by name.
    /// Whoever is not the host sees copies of the bots: hits, deaths and bodies come in another way there.
    internal static class Net
    {
        internal static bool On; private static FieldInfo _data;
        private class Late { internal CorpseSyncPacket Packet; internal float Remote, Since, Seen; }
        private static readonly Dictionary<int, Late> _late = new Dictionary<int, Late>(); private static readonly HashSet<int> _theirs = new HashSet<int>();

        internal static void Install(Harmony h)
        {
            Assembly fika = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Fika.Core"); if (fika == null) return;
            On = true;
            Plugin.Log.LogInfo("Fika " + fika.GetName().Version.ToString(3) + " is here.");
            Put(h, "hits on bodies as a guest", fika, "Fika.Core.Main.ClientClasses.FikaClientGameWorld", "ShotDelegate", null, new HarmonyMethod(typeof(Hooks), nameof(Hooks.AfterShot)));
            Put(h, "own hits as a guest", fika, "Fika.Core.Main.Players.ObservedPlayer", "ApplyClientShot", null, new HarmonyMethod(typeof(Net), nameof(AfterMyHit)));
            Put(h, "hits by others", fika, "Fika.Core.Main.Players.ObservedPlayer", "HandleDamagePacket", null, new HarmonyMethod(typeof(Net), nameof(AfterTheirHit)));
            _data = fika.GetType("Fika.Core.Networking.Packets.World.CorpsePositionPacket")?.GetField("Data");
            if (_data != null && _data.FieldType == typeof(CorpseSyncPacket)) Put(h, "where the host has the body", fika, "Fika.Core.Networking.FikaClient", "OnCorpsePositionPacketReceived", new HarmonyMethod(typeof(Net), nameof(BeforeBody)), null);
            else Plugin.Log.LogError("Hook failed (where the host has the body): Fika sends it in another way now");
            try { h.Patch(AccessTools.DeclaredMethod(typeof(ObservedCorpse), "BeginNetworkAuthority"), new HarmonyMethod(typeof(Net), nameof(BeforeFreeze))); Plugin.Log.LogInfo("Hook ready: bodies fall here"); }
            catch (Exception e) { Plugin.Log.LogError("Hook failed (bodies fall here), they follow the host: " + e.Message); }
            try { h.Patch(AccessTools.DeclaredMethod(typeof(ObservedCorpse), "CheckCorpseIsStill"), null, new HarmonyMethod(typeof(Hooks), nameof(Hooks.AfterStillCheck))); Plugin.Log.LogInfo("Hook ready: ragdoll time limit as a guest"); }
            catch (Exception e) { Plugin.Log.LogError("Hook failed (ragdoll time limit as a guest), that part stays off: " + e.Message); }
        }

        private static void Put(Harmony h, string what, Assembly fika, string type, string method, HarmonyMethod before, HarmonyMethod after)
        {
            try
            {
                MethodInfo m = AccessTools.DeclaredMethod(fika.GetType(type) ?? throw new TypeLoadException(type), method) ?? throw new MissingMethodException(type, method);
                h.Patch(m, before, after); Plugin.Log.LogInfo("Hook ready: " + what);
            }
            catch (Exception e) { Plugin.Log.LogError("Hook failed (" + what + "), that part stays off: " + e.Message); }
        }

        // Link.cs is made for Fika's own types, so nothing may look at it when Fika is not there.
        internal static bool Linked;
        internal static void Join(bool headless) { if (!IL2CPPChainloader.Instance.Plugins.ContainsKey("com.fika.core")) return; LinkInstall(headless); Linked = true; }
        internal static int IdOf(Player p) { return Linked ? LinkId(p) : 0; }
        internal static void Call() { if (Linked) LinkTick(); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] private static void LinkInstall(bool h) { Link.Install(h); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] private static int LinkId(Player p) { return Link.IdOf(p); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] private static void LinkTick() { Link.Tick(); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] private static bool LinkHeard(int id) { return Link.Heard(id); }

        internal static void Forget() { _late.Clear(); _theirs.Clear(); _given.Clear(); _last.Clear(); }

        private static readonly HashSet<IntPtr> _given = new HashSet<IntPtr>();
        private static bool BeforeFreeze(ObservedCorpse __instance) { return __instance == null || _given.Contains(__instance.Pointer); }

        /// The last bullet somebody got. What the host says about a death does not always have it.
        internal class Bullet { internal string Ammo, Caliber; internal Vector3 At, Dir; internal EBodyPart Part; internal float Time; }
        private static readonly Dictionary<IntPtr, Bullet> _last = new Dictionary<IntPtr, Bullet>();
        private static void Note(Player p, DamageInfo d, EBodyPart part)
        {
            if (p == null || d == null || d.DamageType != EDamageType.Bullet) return; Weapon w = d.Weapon.As<Weapon>();
            _last[p.Pointer] = new Bullet { Ammo = d.SourceId, Caliber = w != null ? w.AmmoCaliber : null, At = d.HitPoint, Dir = d.Direction, Part = part, Time = Time.time };
        }
        internal static Bullet LastHit(Player p) { return On && _last.TryGetValue(p.Pointer, out Bullet b) && Time.time - b.Time < 2f ? b : null; }

        // Our own shots are worked out here and sent to the host.
        private static void AfterMyHit(Player __instance, DamageInfo __0, EBodyPart __1) { Plugin.Safe("Last bullet", () => Note(__instance, __0, __1)); Hooks.BeforeDamage(__instance, __0, __1); }

        // Everybody else's come from the host.
        private static void AfterTheirHit(Player __instance)
        {
            Plugin.Safe("Hit from the host", () =>
            {
                DamageInfo d = __instance != null ? __instance.LastDamageInfo : null; if (d == null) return;
                if (d.Player != null && d.Player.iPlayer != null && d.Player.iPlayer.IsYourPlayer) return; // seen already
                Note(__instance, d, __instance.LastBodyPart); Hooks.BeforeDamage(__instance, d, __instance.LastBodyPart);
            });
        }

        /// The host tells 30 times a second where his version of a body is, and the game drags ours there.
        /// A body that is dying in front of us falls by itself instead. It comes to rest where we saw it fall.
        private static bool BeforeBody(object[] __args)
        {
            bool go = true;
            Plugin.Safe("Body from the host", () =>
            {
                var p = (CorpseSyncPacket)_data.GetValue(__args[0]); if (Linked && LinkHeard(p.Id)) { go = false; return; } if (_theirs.Contains(p.Id)) return;
                GameWorld w = Singleton<GameWorld>.Instance; if (w == null || !w.ObservedPlayersCorpses.TryGetValue(p.Id, out ObservedCorpse c) || c == null) return;
                if (Plugin.I.Bodies.Ours(c)) { go = false; _late.Remove(p.Id); return; }
                if (!_late.TryGetValue(p.Id, out Late l)) _late[p.Id] = l = new Late { Since = Time.time };
                l.Packet = p; l.Seen = Time.time; go = false; // just died: OpusFX gets to know him within a few frames
            });
            return go;
        }

        /// Bodies that turned out not to be ours go back to the host, with the last thing he said about them.
        internal static void Tick()
        {
            if (_late.Count == 0) return; GameWorld w = Singleton<GameWorld>.Instance; if (w == null) { _late.Clear(); return; }
            foreach (int id in _late.Keys.ToList())
            {
                Late l = _late[id]; if (!w.ObservedPlayersCorpses.TryGetValue(id, out ObservedCorpse c) || c == null) { if (Time.time - l.Since > 5f) _late.Remove(id); continue; }
                if (Plugin.I.Bodies.Ours(c)) { _late.Remove(id); continue; }
                if (Time.time - l.Since < 1f) continue;
                _late.Remove(id); _theirs.Add(id); _given.Add(c.Pointer); c.BeginNetworkAuthority(); if (l.Packet.Done) { CorpseTransformSyncs t = l.Packet.TransformSyncs; c.ApplyTransformSyncs(ref t); c.CompleteNetworkSync(); }
                if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Body " + id + " follows the host");
            }
        }

        /// Our version of the body lies still: the game may finish it, right where it is.
        internal static void Finish(Body b)
        {
            if (b.Finished) return; ObservedCorpse c = b.Corpse.As<ObservedCorpse>(); float now = Time.time, age = now - b.Born;
            // On the PC that hosts it is an ordinary body, and it is only finished when it really lies still.
            if (c == null) { CorpseRagdoll q = b.Corpse != null ? b.Corpse.Ragdoll : null; if (age > 1f && (q == null || q._isPhysicsDone) && !Plugin.I.Bodies.Held(b.Corpse, false)) b.Finished = true; return; }
            CorpseRagdoll r = c.Ragdoll; if (r == null || !c.HasRagdoll) { if (age > 5f) b.Finished = true; return; }
            // The game puts a body that fell here to rest by itself, just like in an own raid. From then on nothing of the host may move it.
            if (!r._isPhysicsDone || age < 1f || Plugin.I.Bodies.Held(c, false)) return;
            b.Finished = true; c._isDone = true; c._isStill = true; c._networkAuthority = false; c._isSettling = false;
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Body lies still after " + age.ToString("0.0") + " s, done " + r._isPhysicsDone);
        }

        /// A body that was finished is hit again and has to move: the game must not hold it in place.
        internal static void Free(Body b) { if (!On || !b.Finished) return; ObservedCorpse c = b.Corpse.As<ObservedCorpse>(); if (c == null) return; c._networkAuthority = false; c._isSettling = false; c._isStill = false; }
    }

    internal static class Hooks
    {

        internal static void BeforeDamage(Player __instance, DamageInfo __0, EBodyPart __1)
        {
            if (__0.DamageType != EDamageType.Bullet || __0.Damage < 1f) return;
            if (__1 != EBodyPart.Head && __instance != null && !__instance.IsYourPlayer && !__0.BlockedBy.HasValue && !__0.DeflectedBy.HasValue) { Vector3 p = __0.HitPoint, v = __0.Direction; string shot = __0.SourceId; Plugin.Safe("Bullet mark", () => Plugin.I.Bodies.MarkHit(__instance, p, v, shot)); }
            if (__1 != EBodyPart.LeftArm && __1 != EBodyPart.RightArm && __1 != EBodyPart.LeftLeg && __1 != EBodyPart.RightLeg) return;
            if (__instance == null || __instance.IsYourPlayer) return;
            Vector3 dir = __0.Direction, at = __0.HitPoint; string ammo = __0.SourceId; var w = __0.Weapon.As<Weapon>(); bool low = Low(__0.BodyPartColliderType) || (__1 == EBodyPart.LeftArm || __1 == EBodyPart.RightArm ? Wrist(__instance, __1 == EBodyPart.LeftArm, at) : Below(__0.HitCollider, __0.HittedBallisticCollider.As<BodyPartCollider>(), __instance, at));
            Plugin.Safe("Limb hit", () => Plugin.I.Bodies.LimbHit(__instance, __1, w != null ? w.AmmoCaliber : Round.Of(ammo).Caliber, ammo, dir, at, low));
        }

        /// Below the knee? The game does not always say, so also look at what was hit and where the knee is.
        internal static bool Below(Collider c, BodyPartCollider part, Player p, Vector3 at)
        {
            if (part != null && Low(part.BodyPartColliderType)) return true;
            for (Transform t = c != null ? c.transform : null; t != null; t = t.parent)
            {
                if (t.name.Contains("Calf") || t.name.Contains("Foot") || t.name.Contains("Toe")) return true;
                if (t.name.Contains("Thigh") || t.name.Contains("Pelvis")) break;
            }
            if (p == null || p.PlayerBody == null || p.PlayerBody.SkeletonRootJoint == null) return false;
            float best = 9f; bool low = false;
            foreach (Transform knee in p.PlayerBody.SkeletonRootJoint.Bones.Values)
            {
                if (knee == null || (knee.name != "Base HumanLCalf" && knee.name != "Base HumanRCalf") || knee.parent == null || knee.childCount == 0) continue;
                float d = Vector3.Distance(knee.position, at);
                if (d < best) { best = d; low = Vector3.Dot(at - knee.position, knee.position - knee.parent.position) > 0f; }
            }
            return low;
        }

        /// On the hand, or close to the wrist? The game only knows arms.
        internal static bool Wrist(Transform palm, Vector3 at) { if (palm == null || palm.parent == null) return false; Vector3 along = (palm.position - palm.parent.position).normalized; return Vector3.Dot(at - palm.position, along) > -.075f && (at - palm.position).sqrMagnitude < .0625f; }
        private static bool Wrist(Player p, bool left, Vector3 at)
        {
            if (p == null || p.PlayerBody == null || p.PlayerBody.SkeletonRootJoint == null) return false; string name = left ? "Base HumanLPalm" : "Base HumanRPalm";
            foreach (Transform t in p.PlayerBody.SkeletonRootJoint.Bones.Values) if (t != null && t.name == name) return Wrist(t, at); return false;
        }

        internal static bool Low(EBodyPartColliderType t) { return t == EBodyPartColliderType.LeftCalf || t == EBodyPartColliderType.RightCalf; }

        internal static void AfterDeath(Player __instance, EDamageType damageType)
        {
            Plugin.Safe("Death", () =>
            {
                if (__instance == null || __instance.IsYourPlayer || __instance.As<LocalPlayer>() == null) return;
                DamageInfo d = __instance.LastDamageInfo;
                var w = d.Weapon.As<Weapon>(); string ammo = d.SourceId, caliber = w != null ? w.AmmoCaliber : null; Vector3 at = d.HitPoint, way = d.Direction;
                Net.Bullet last = damageType == EDamageType.Bullet || damageType == EDamageType.Sniper ? Net.LastHit(__instance) : null;
                if (last != null) { if (string.IsNullOrEmpty(ammo)) ammo = last.Ammo; if (caliber == null) caliber = last.Caliber; if (at == Vector3.zero) at = last.At; if (way == Vector3.zero) way = last.Dir; }
                bool guess = false;
                if (damageType == EDamageType.Bullet || damageType == EDamageType.Sniper)
                {
                    Vector3 body = __instance.Position + Vector3.up; Player by = __instance.LastAggressor.As<Player>();
                    if (string.IsNullOrEmpty(ammo) && by != null) { Weapon gun = by.HandsController != null ? by.HandsController.Item.As<Weapon>() : null; Magazine mag = gun != null ? gun.GetCurrentMagazine() : null; Item round = mag != null ? mag.FirstRealAmmo() : null; if (round != null) ammo = round.StringTemplateId; if (caliber == null && gun != null) caliber = gun.AmmoCaliber; }
                    if (way.sqrMagnitude < .01f) { way = by != null ? body - (by.Position + Vector3.up * 1.4f) : Vector3.zero; if (way.sqrMagnitude < .25f) { Vector2 any = UnityEngine.Random.insideUnitCircle.normalized; way = new Vector3(any.x, -.05f, any.y); } way = way.normalized; }
                    guess = (at - body).sqrMagnitude > 9f;
                }
                if (caliber == null) caliber = Round.Of(ammo).Caliber;
                Plugin.I.Bodies.Died(new Death
                {
                    Player = __instance, Corpse = __instance.Corpse, Skin = __instance.PlayerBody, Type = damageType, Part = __instance.LastBodyPart, Point = at,
                    Dir = way, Caliber = caliber, Ammo = ammo, Guess = guess, Run = Paces.Of(__instance), Frame = Time.frameCount, Until = Time.time + 2f
                });
            });
        }

        private static readonly HashSet<string> Skipped = new HashSet<string>();
        internal static void AfterShot(Shot shotResult)
        {
            if (shotResult == null) return;
            Collider c = shotResult.HitCollider;
            if (c == null) return;
            var part = shotResult.HittedBallisticCollider.As<BodyPartCollider>(); bool layer = c.gameObject.layer == LayersMaskController.DeadbodyLayer;
            if (!layer && part == null && (shotResult.HittedBallisticCollider == null || (shotResult.HittedBallisticCollider.TypeOfMaterial != MaterialType.Body && shotResult.HittedBallisticCollider.TypeOfMaterial != MaterialType.BodyArmor))) return;
            Plugin.Safe("Shot on body", () =>
            {
                Player p = (part != null ? part.Player.As<Player>() : null) ?? c.GetComponentInParent<Player>(); if (!layer && p != null && p.HealthController != null && p.HealthController.IsAlive) return; // a living one goes another way
                Corpse body = c.GetComponentInParent<Corpse>(); if (body == null && p != null) body = p.Corpse;
                if (body != null) { Plugin.I.Bodies.Shot(shotResult, c, body); return; }
                string path = ""; Transform t = c.transform; for (int i = 0; i < 6 && t != null; i++, t = t.parent) path = t.name + "/" + path;
                if (Plugin.LogHits.Value && Skipped.Add(path)) Plugin.Log.LogInfo("Shot at a body that is not one: " + path + " layer " + LayerMask.LayerToName(c.gameObject.layer) + ", player " + (p != null));
            });
        }

        internal static void BeforeExplosion(IExplosiveItem grenadeItem, UnityEngine.Vector3 explosionPosition)
        {
            if (grenadeItem == null) return;
            Plugin.Safe("Explosion", () =>
            {
                float r = grenadeItem.MaxExplosionDistance;
                if (grenadeItem.IsDummy || r <= 0f) return;
                Plugin.I.Bodies.Exploded(explosionPosition, Mathf.Clamp(r, 2f, 9f));
            });
        }

        /// The game freezes every body after 15 seconds, also one that is still standing.
        internal static int StillAsked; private static bool _asleep, _refused; private static float _after = -1f;
        internal static string StillSaid { get { return _after < 0f ? "never asked" : (_asleep ? "asleep" : "time is up") + " after " + _after.ToString("0.0") + " s" + (_refused ? ", refused" : ", agreed"); } }
        internal static void AfterStillCheck(Corpse __instance, bool __0, float __1, ref bool __result)
        {
            StillAsked++; if (!__result) return; long t = System.Diagnostics.Stopwatch.GetTimestamp();
            _asleep = __0; _after = __1; _refused = Plugin.I.Bodies.Held(__instance, __0); if (_refused) __result = false;
            Cost.Add("Rest check", System.Diagnostics.Stopwatch.GetTimestamp() - t);
        }

        internal static void AfterRaidStart() { Plugin.Safe("Raid start", Plugin.I.LoadArt); }
        internal static bool BeforeDecal(DeferredDecalRenderer __instance, UnityEngine.Vector3 __0, UnityEngine.Vector3 __1, DeferredDecalRenderer.SingleDecal __3)
        {
            if (__3 == null || (__3 != __instance._environmentBlood && __3 != __instance._bleedingDecal)) return true;
            bool ours = false; Plugin.Safe("Blood of others", () => ours = Blood.Theirs(__0, __1, __3.DecalSize));
            return !ours;
        }

        internal static void BeforeRaidEnd() { Plugin.Safe("Raid end", Plugin.I.Bodies.Clear); Plugin.Safe("Raid end, sounds", Desk.Clear); }
    }

    /// Blood on walls and floors. Our own pictures, put into the game's own decal system, so the wall lights them like everything else on it.
    /// Some of it stays wet for a while: runs crawl down the wall and pools spread.
    internal static class Blood
    {
        private class Sheet { internal Material M; internal DeferredDecalRenderer.ManagedMesh Mesh; internal int Count, Next; internal bool Dirty; internal float Wide, High, Sent; }
        private class Wet { internal int A, B; internal bool Floor; internal Vector3 Foot; internal Vector3 P, N, Down; internal float Wide, Long, Start, Time, X, Seen = -1f;}
        private class Puddle { internal int Slot; internal Vector3 P, N, Down; internal float Want, Size, Round, Slow, Rest, Born, From, Fill; internal int Turn; internal List<Puddle> Kids; internal Vector4 Tile; }
        private struct Due { internal float At; internal RaycastHit Hit; internal Vector3 Dir; internal float Size; internal int Kind; internal bool Runs; }
        private const int Mini = 0, Spatter = 1, Big = 2;
        private static Sheet _floor, _dry, _big, _film, _trail, _wet, _smear, _pool, _core;
        private static readonly List<Puddle> _puddles = new List<Puddle>(); private static readonly List<int> _used = new List<int>();
        private static readonly List<Wet> _flows = new List<Wet>(); private static readonly Stack<int> _free = new Stack<int>(); private static readonly List<Due> _due = new List<Due>();
        private static readonly Il2CppStructArray<UnityEngine.Vector3> _v = new Il2CppStructArray<UnityEngine.Vector3>(24); private static readonly Queue<Vector3> _soaked = new Queue<Vector3>();
        private static int _frame, _casts, _theirs;

        internal static bool Works { get { return Art.Ready && Plugin.WallBlood.Value && Plugin.BloodAmount.Value > 0f && Art.Picture("wall_n") != null && Ready(); } }

        private static float Any(float a, float b) { return UnityEngine.Random.Range(a, b); }

        private static bool Ready()
        {
            Effects fx = Singleton<Effects>.Instance;
            DeferredDecalRenderer d = fx != null ? fx.DeferredDecals : null;
            if (d == null || d._environmentBlood == null || d._environmentBlood.DecalMaterial == null) return false;
            Il2CppSystem.Collections.Generic.Dictionary<Material, DeferredDecalRenderer.ManagedMesh> all = d._meshesDict;
            if (_dry != null && _dry.M != null && _wet.M != null && all.TryGetValue(_dry.M, out DeferredDecalRenderer.ManagedMesh now) && now != null && now.Pointer == _dry.Mesh.Pointer) return true;
            Forget();
            // The order is what makes it look like one liquid: loose drops at the bottom, the big sheets over them, then the smooth middles of those sheets, then what runs down.
            _floor = Make(d, all, 260, "floor"); _dry = Make(d, all, 900, "wall"); _big = Make(d, all, 200, "wash"); _film = Make(d, all, 200, "film"); _trail = Make(d, all, 500, "wall"); _wet = Make(d, all, 200, "wall"); _smear = Art.Picture("smear") != null ? Make(d, all, 220, "smear") : null; _smeared = 0;
            // Last of all the pools: first every edge, then every middle. The middles cover the edges inside them, so pools that touch are one pool.
            _pool = Make(d, all, 240, "pool"); _core = Make(d, all, 240, "core"); foreach (Sheet p in new[] { _pool, _core }) p.M.SetColor("_SpecularColor", new Color(.04f, .034f, .034f, .55f));
            for (int i = _wet.Count - 1; i >= 0; i--) _free.Push(i);
            // Tell the game to draw the two new sheets as well.
            foreach (DeferredDecalRenderer.CameraData c in d._cameras.Values) c.IsStaticBufferDirty = true;
            Material g = d._environmentBlood.DecalMaterial;
            Plugin.Log.LogInfo("Wall blood ready. " + g.shader.name + ", the game's own: colour " + g.GetColor("_Color") + ", gloss " + g.GetColor("_SpecularColor") + " " + g.GetFloat("_SpecSmoothness"));
            return true;
        }

        private static Sheet Make(DeferredDecalRenderer d, Il2CppSystem.Collections.Generic.Dictionary<Material, DeferredDecalRenderer.ManagedMesh> all, int count, string picture)
        {
            var m = new Material(d._environmentBlood.DecalMaterial) { name = "OpusFX wall blood" };
            m.SetTexture("_MainTex", Art.Picture(picture)); m.SetTexture("_BumpMap", Art.Picture(picture + "_n") ?? Flat());
            m.SetColor("_SpecularColor", new Color(.04f, .034f, .034f, .42f)); m.SetFloat("_NormalPower", 3f); // the last number is the shine, _SpecSmoothness does nothing in this shader
            var s = new Sheet { M = m, Mesh = new DeferredDecalRenderer.ManagedMesh(count), Count = count, Wide = Art.Sizes.TryGetValue(picture, out Vector2 full) ? full.x : Art.Picture(picture).width, High = Art.Sizes.TryGetValue(picture, out full) ? full.y : Art.Picture(picture).height };
            all.Add(m, s.Mesh); Shade(m);
            return s;
        }

        private static Texture2D _flat;
        private static Texture2D Flat()
        {
            if (_flat != null) return _flat;
            _flat = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = "OpusFX flat" };
            _flat.SetPixels32(Enumerable.Repeat(new Color32(255, 128, 255, 128), 16).ToArray()); _flat.Apply(false, true);
            return _flat;
        }
        private static void PutPool(int slot, Vector3 p, Vector3 n, Vector3 down, float wide, float tall, Vector4 tile) { Put(_pool, slot, p, n, down, wide, tall, tile, .07f); Put(_core, slot, p, n, down, wide, tall, tile, .07f); }

        private static void Shade(Material m) { float b = Mathf.Clamp(Plugin.BloodBright.Value * 2f, .25f, 2f); m.SetColor("_Color", new Color(b, b, b, 1f)); }
        internal static void Shade() { if (_dry != null && _dry.M != null) foreach (Sheet s in new[] { _floor, _dry, _big, _film, _trail, _wet, _smear, _pool, _core }) if (s != null) Shade(s.M); }

        internal static void Forget() { _flows.Clear(); _puddles.Clear(); _soaked.Clear(); _wetFloor.Clear(); _floorPuddles.Clear(); _gulps.Clear(); _free.Clear(); _due.Clear(); _film = _trail = _big = _floor = _smear = _pool = _core = _dry = _wet = null; }

        /// One of the pictures on a sheet, four to a row. Not one that was used just before.
        private static Vector4 Pick(Sheet s, int first, int count, int size)
        {
            int i, tries = 0; do i = first + UnityEngine.Random.Range(0, count); while (_used.Contains(i + (int)s.Wide * 100 + (int)s.High * 1000) && tries++ < 12);
            _used.Add(i + (int)s.Wide * 100 + (int)s.High * 1000); if (_used.Count > 9) _used.RemoveAt(0);
            float x = i % 4 * size, y = i / 4 * size, e = 1.5f; return new Vector4((x + e) / s.Wide, 1f - (y + size - e) / s.High, (x + size - e) / s.Wide, 1f - (y + e) / s.High);
        }
        private static Vector4 Tile(int x, int y, int w, int h) { const float n = 2048f, e = 1.5f; return new Vector4((x + e) / n, 1f - (y + h - e) / n, (x + w - e) / n, 1f - (y + e) / n); }

        /// One picture on a surface. down: where the bottom of the picture points.
        private static void Put(Sheet s, int slot, Vector3 p, Vector3 n, Vector3 down, float wide, float tall, Vector4 tile, float deep = .06f)
        {
            Vector3 right = Vector3.Cross(down, n).normalized; down = Vector3.Cross(n, right);
            var size = new Vector3(wide, deep, tall); int k = slot * 24;
            DeferredDecalMeshHelper.GenerateVerts(_v, p, size, right, n, down);
            float easy = Mathf.Abs(n.y) > .6f ? 1.6f : 1.3f; Vector4 a = right, b = n * easy, c = down; size.y *= easy; a.w = p.x; b.w = p.y; c.w = p.z;
            DeferredDecalRenderer.ManagedMesh m = s.Mesh; _v.AsSpan().CopyTo(m.Vertices.AsSpan().Slice(k, 24)); m.Normals.AsSpan().Slice(k, 24).Fill(size); m.Tangents.AsSpan().Slice(k, 24).Fill(tile); Fill(m.Uvs0, k, a); Fill(m.Uvs1, k, b); Fill(m.Uvs2, k, c);
            s.Dirty = true;
        }
        private static void Fill(Il2CppSystem.Collections.Generic.List<UnityEngine.Vector4> l, int k, Vector4 v) { if (k + 24 > l.Count) throw new ArgumentOutOfRangeException("k"); new Il2CppStructArray<UnityEngine.Vector4>(l._items.Pointer).AsSpan().Slice(k, 24).Fill(v); }
        private static int Slot(Sheet s) { int i = s.Next; s.Next = (i + 1) % s.Count; return i; }

        private static int _smeared;
        /// Blood that somebody drags himself through: one piece of the trail, from here to there, this wide in metres.
        internal static void Smear(RaycastHit hit, Vector3 along, float wide, float length)
        {
            if (!Works || _smear == null || hit.normal.y < .6f || !Holds(hit)) return;
            Vector3 n = hit.normal, down = Vector3.ProjectOnPlane(along, n); if (down.sqrMagnitude < .0001f) return; down = Quaternion.AngleAxis(Any(-7f, 7f), n) * down.normalized;
            int k = _smeared++ % 4; const float e = .0008f; float x = k * .25f; var tile = new Vector4(x + e, e, x + .25f - e, 1f - e); if (Any(0f, 1f) < .5f) { tile = new Vector4(tile.z, tile.y, tile.x, tile.w); } // mirrored, so no two look the same
            // His blood fills about two thirds of the picture.
            Put(_smear, Slot(_smear), hit.point, n, down, wide * .5f / .64f, length * .5f, tile, .08f);
        }

        // ---- what comes out of a wound


        /// Blood that leaves a body along with the bullet. power 1 = a good 5.56 through the chest.
        internal static void Burst(Vector3 at, Vector3 dir, float power, bool head)
        {
            Plugin.Safe("Clots and mist", () => Cloud(at, dir, Mathf.Clamp(power, .4f, 2.2f), head));
            if (!Works) return;
            if (_frame != Time.frameCount) { _frame = Time.frameCount; _casts = _theirs = 0; }
            if (_casts++ > 2) return; // a load of buckshot is one cloud, not nine
            float amount = Plugin.BloodAmount.Value; Vector3 d = dir.sqrMagnitude > .01f ? dir.normalized : Vector3.up;
            power = Mathf.Clamp(power, .4f, 2.2f);
            Throw(at, (d + UnityEngine.Random.insideUnitSphere * .05f).normalized * 15f, 1.1f, Big, (head ? 1.25f : .85f) * Mathf.Lerp(.7f, 1.2f, power / 2.2f), true);
            if (head || power > 1.3f) Throw(at, (d + UnityEngine.Random.insideUnitSphere * .3f).normalized * 13f, 1f, Big, Any(.5f, .8f), true);
            for (int i = 0; i < (head ? 4 : 2); i++) Throw(at, d * Any(.4f, 2.6f) + UnityEngine.Random.insideUnitSphere * .9f, 1f, i == 0 ? Big : Mini, Any(.55f, 1f), false); // what just falls
            // It goes everywhere: the walls next to him, the ceiling, and some of it back.
            if (head) for (int i = 0; i < 2; i++) Strand.Shoot(null, at, d + UnityEngine.Random.insideUnitSphere * .55f + Vector3.up * .35f, Any(2.6f, 4.8f), Any(.12f, .26f), Any(.014f, .024f));
            int around = head ? Mathf.RoundToInt(Mathf.Lerp(6f, 11f, power / 2.2f)) : power > .8f ? 3 : 1;
            for (int i = 0; i < around; i++)
            {
                Vector3 side = Vector3.ProjectOnPlane(UnityEngine.Random.onUnitSphere, d).normalized;
                Throw(at, (side + d * Any(-.35f, .6f) + Vector3.up * Any(-.05f, .45f)).normalized * Any(5f, 9.5f), .9f, head && i < 3 ? Big : i % 2 == 0 ? Spatter : Mini, head ? Any(.5f, .85f) : Any(.5f, .8f), i < 4);
            }
            int more = Mathf.RoundToInt((head ? 15 : 9) * Mathf.Lerp(.6f, 1.4f, power / 2.2f) * Mathf.Min(2f, amount));
            for (int i = 0; i < more; i++)
                Throw(at, (d + UnityEngine.Random.insideUnitSphere * (head ? .62f : .38f)).normalized * Any(3.5f, 12f), .9f, i % 3 == 0 ? Spatter : Mini, Any(.6f, 1.1f), i < more / 2);
        }

        /// An explosion right at a body: blood on everything around it.
        private struct Gulp { internal Vector3 At, V; internal int Kind; internal float Size; internal bool Runs; }
        private static readonly Queue<Gulp> _gulps = new Queue<Gulp>();
        internal static void Blast(Vector3 at, Vector3 from, float power, float share)
        {
            Vector3 away = at - from; away = away.sqrMagnitude > .001f ? away.normalized : Vector3.up;
            Plugin.Safe("Clots and mist", () => Cloud(at, away, 2.2f * power, true));
            if (!Works) return;
            float much = power * share * Mathf.Clamp(Plugin.BloodAmount.Value, .3f, 1.6f); int big = Mathf.RoundToInt(13f * much), mid = Mathf.RoundToInt(20f * much), small = Mathf.RoundToInt(38f * much);
            for (int i = 0; i < big + mid + small; i++)
            {
                Vector3 v = (UnityEngine.Random.onUnitSphere + away * .75f + Vector3.up * .1f).normalized; if (i % 3 == 0) { v.y = -Mathf.Abs(v.y) * .6f; v.Normalize(); } // a third goes over the floor
                if (_gulps.Count < 300) _gulps.Enqueue(new Gulp { At = at, V = v * Any(4f, 14f), Kind = i < big ? Big : i < big + mid ? Spatter : Mini, Size = i < 2 ? 1.35f : Any(.55f, 1.15f), Runs = i < big + 5 });
            }
        }

        /// Thick clots that fly past you, and a red mist that hangs for a moment. Not tied to the splat size setting.
        private static void Cloud(Vector3 at, Vector3 dir, float power, bool head)
        {
            Camera cam = Camera.main;
            if (Art.Cloud == null || cam == null || (cam.transform.position - at).sqrMagnitude > 45f * 45f || _cloudAt == Time.frameCount) return;
            _clouds.RemoveAll(c => c == null);
            if (_clouds.Count >= 9 || (!head && Time.time < _cloudNext)) return;
            _cloudAt = Time.frameCount; _cloudNext = Time.time + .12f;
            float clots = Plugin.Clots.Value * (head ? 1f : .38f) * Mathf.Lerp(.6f, 1.35f, power / 2.2f), mist = Plugin.Mist.Value * (head ? 1f : .5f) * Mathf.Lerp(.7f, 1.25f, power / 2.2f);
            if (clots <= .01f && mist <= .01f) return;
            Vector3 d = dir.sqrMagnitude > .01f ? dir.normalized : Vector3.up;
            Effect go = Art.Cloud.Make(at, Quaternion.LookRotation((d + Vector3.up * (head ? .35f : .1f)).normalized)); _clouds.Add(go.Go);
            Art.Tint(go, at, false);
            foreach (Layer p in go.Layers)
            {
                Puffed b = p.Bursts[0]; float k = p.Name == "clots" ? clots : mist; p.Bursts[0] = new Puffed(b.At, b.Least * k, b.Most * k);
                if (!head) p.Size *= .7f;
            }
            go.Play();
            UnityEngine.Object.Destroy(go.Go, 6f);
        }
        private static int _cloudAt; private static float _cloudNext; private static readonly List<GameObject> _clouds = new List<GameObject>();

        private static bool Holds(RaycastHit hit)
        {
            BallisticCollider c = hit.collider != null ? hit.collider.GetComponentInParent<BallisticCollider>() : null;
            return c == null || (c.TypeOfMaterial != MaterialType.Grate && c.TypeOfMaterial != MaterialType.Chainfence);
        }

        private static Effect _air; private static Layer _gulp, _drop; private static float _airLight;

        /// The same gulp, but in the air, where you can see it: one big drop and a few small ones that nearly keep up.
        private static void Fly(Vector3 at, Vector3 v, float seconds, int kind, float size)
        {
            if (Art.Air == null || Plugin.Clots.Value <= 0f || v.sqrMagnitude < 4f || seconds < .03f) return;
            if (_air == null || _air.Go == null) { _air = Art.Air.Make(at, Quaternion.identity); _gulp = _air.Find("gulp"); _drop = _air.Find("drop"); _air.Play(); _airLight = 0f; }
            if (Time.time > _airLight) { _airLight = Time.time + .1f; Art.Tint(_air, at, false); }
            float k = Mathf.Sqrt(Plugin.Clots.Value);
            _gulp.Emit(at, v, seconds, (kind == Big ? Any(.040f, .062f) : kind == Spatter ? Any(.024f, .038f) : Any(.013f, .024f)) * size * k);
            for (int i = 0; i < (kind == Big ? 5 : 2); i++)
                _drop.Emit(at, (v + UnityEngine.Random.insideUnitSphere * (v.magnitude * .11f)) * Any(.75f, 1.02f), seconds * .97f, Any(.007f, .019f) * k);
        }

        /// Something wet lands here.
        internal static void Splash(RaycastHit hit, Vector3 dir, float size) { if (Works && _due.Count < 160) _due.Add(new Due { At = Time.time, Hit = hit, Dir = dir, Size = size, Kind = size > 1f ? Spatter : Mini, Runs = false }); }

        /// Follows one gulp of blood until it lands.
        private static void Throw(Vector3 at, Vector3 v, float seconds, int kind, float size, bool runs)
        {
            const float step = .06f; float gone = 0f; int through = 0; Vector3 start = at, first = v;
            for (float t = 0f; t < seconds; t += step)
            {
                Vector3 s = v * step + Physics.gravity * (.5f * step * step);
                if (Physics.Raycast(at, s.normalized, out RaycastHit hit, s.magnitude, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK))
                {
                    gone += hit.distance; float far = Mathf.Clamp01((gone - .4f) / 5f); if (through == 0) Fly(start, first, t + step * hit.distance / Mathf.Max(.001f, s.magnitude), kind, size);
                    if (kind == Big && far > .75f) kind = Spatter; // too far to arrive in one piece
                    if (_due.Count < 160) _due.Add(new Due { At = Time.time + t + step * hit.distance / Mathf.Max(.001f, s.magnitude), Hit = hit, Dir = v.normalized, Size = size * Mathf.Lerp(1f, .6f, far), Kind = kind, Runs = runs && far < .6f });
                    // A grating holds nothing: a few drops stay on the bars, the rest falls through.
                    if (!Holds(hit) && through++ < 2) { kind = Mini; at = hit.point + v.normalized * .08f; v = Vector3.Lerp(v, Physics.gravity * .3f, .4f); continue; }
                    return;
                }
                gone += s.magnitude; at += s; v += Physics.gravity * step;
            }
        }

        /// Blood that the game or HollywoodFX wants to put somewhere. It becomes ours, so everything on a wall has the same look. True when it was taken over.
        internal static bool Theirs(Vector3 at, Vector3 n, Vector2 size)
        {
            if (!Works) return false;
            if (_frame != Time.frameCount) { _frame = Time.frameCount; _casts = _theirs = 0; }
            if (_theirs++ < 4) Land(new RaycastHit { point = at, normal = n.normalized }, -n + UnityEngine.Random.insideUnitSphere * .9f, Mathf.Clamp((size.x + size.y) * .5f * 2.2f, .45f, .95f), Mini, false);
            return true;
        }

        /// A single drop or a small patch.
        internal static bool Mark(RaycastHit hit, bool splatter, float size)
        {
            if (!Works) return false;
            if (splatter || hit.normal.y < .7f) Land(hit, -hit.normal + UnityEngine.Random.insideUnitSphere * .8f, size * 3.2f, Mini, Any(0f, 1f) < .35f);
            else { _poured++; PutPool(Slot(_pool), hit.point, hit.normal, Aside(hit.normal), size * 1.4f, size * 1.4f, Pick(_pool, 0, 12, 512)); }
            return true;
        }

        private static Vector3 Aside(Vector3 n) { Vector3 v; do v = Vector3.ProjectOnPlane(UnityEngine.Random.onUnitSphere, n); while (v.sqrMagnitude < .05f); return v.normalized; }

        private static readonly Queue<Vector4> _wetFloor = new Queue<Vector4>(); private static readonly List<Puddle> _floorPuddles = new List<Puddle>();
        private static void Land(RaycastHit hit, Vector3 dir, float size, int kind, bool runs)
        {
            Vector3 n = hit.normal, along = Vector3.ProjectOnPlane(dir, n); float slant = along.magnitude; bool wall = Mathf.Abs(n.y) < .5f;
            size *= Plugin.WallSize.Value;
            // Keep shooting and the whole wall goes: every new hit lands a bit further out, so the stain grows instead of getting blacker.
            int full = 0; foreach (Vector3 q in _soaked) if ((q - hit.point).sqrMagnitude < .3f) full++;
            if (kind == Big)
            {
                if (full >= 2) hit.point += Vector3.ProjectOnPlane(UnityEngine.Random.insideUnitSphere.normalized, n) * Any(.1f, Mathf.Min(.75f, .2f + .07f * full));
                if (full >= 14) kind = Spatter;
                if (full >= 2 && Any(0f, 1f) < Mathf.Min(.85f, .22f * full)) runs = false;
                _soaked.Enqueue(hit.point); if (_soaked.Count > 60) _soaked.Dequeue();
            }
            // The pictures shoot out toward their top. What hits straight on may lie any way.
            Vector3 down = slant > .4f ? -along.normalized : Aside(n);
            int i = UnityEngine.Random.Range(0, 4); float half, tall;
            if (n.y > .6f && (kind != Mini || Any(0f, 1f) < .5f))
            {
                half = (kind == Big ? Any(.55f, .8f) : kind == Spatter ? Any(.3f, .5f) : Any(.14f, .3f)) * size; tall = half * (1f + .5f * slant);
                float near = 0f; foreach (Vector4 q in _wetFloor) if (((Vector3)q - hit.point).sqrMagnitude < .12f) near += q.w;
                if (near > 1.5f)
                {
                    // Enough here already. It runs together, and more of it only makes the puddle bigger.
                    Puddle has = null; foreach (Puddle p in _floorPuddles) if (Mathf.Abs(p.P.y - hit.point.y) < .1f && (p.P - hit.point).sqrMagnitude < .20f) { has = p; break; }
                    if (has != null) { if (has.Want < .62f) { has.Want += half * .035f; has.Rest = Time.time + 4f; if (!_puddles.Contains(has)) _puddles.Add(has); } return; }
                    if (_floorPuddles.Count < 24 && n.y > .9f && Holds(hit)) { int had = _poured; Pool(hit, Any(.26f, .38f), Any(1.6f, 3f)); if (_poured > had) _floorPuddles.Add(_puddles[_puddles.Count - 1]); }
                    return;
                }
                _wetFloor.Enqueue(new Vector4(hit.point.x, hit.point.y, hit.point.z, half * half * (kind == Big ? 1.5f : 2.2f))); if (_wetFloor.Count > 140) _wetFloor.Dequeue();
                Put(_floor, Slot(_floor), hit.point, n, down, half, tall, Pick(_floor, slant > .4f ? 6 : 0, 6, 1024), .08f); return;
            }
            if (kind == Big) { half = Any(.74f, .98f) * size; tall = half * (1f + .4f * slant); int slot = Slot(_big); Vector4 which = Pick(_big, slant > .4f ? 12 : 0, 12, 1024); Put(_big, slot, hit.point, n, down, half, tall, which, .09f); Put(_film, slot, hit.point, n, down, half, tall, which, .09f);
                float inner = half * Any(.4f, .6f); if (full < 2 || Any(0f, 1f) < .3f) Put(_dry, Slot(_dry), hit.point, n, down, inner, inner * (1f + .45f * slant), Tile(i * 512, slant > .4f ? 512 : 0, 512, 512)); }
            else if (kind == Spatter) { half = Any(.32f, .5f) * size; tall = half * (1f + .8f * slant); Put(_dry, Slot(_dry), hit.point, n, down, half, tall, Tile((slant > .4f ? 2 + i % 2 : i % 2) * 512, 1024, 512, 512)); }
            else if (Any(0f, 1f) < .82f) { half = Any(.2f, .36f) * size; tall = half * (1f + .8f * slant); Put(_dry, Slot(_dry), hit.point, n, slant > .4f ? down : Aside(n), half, tall, Tile((slant > .4f ? 2 + i % 2 : i % 2) * 512, 1024, 512, 512)); }
            else { half = Any(.10f, .2f) * size; tall = half * (1f + .6f * slant); Put(_dry, Slot(_dry), hit.point, n, down, half, tall, Tile(1536 + (slant > .4f ? 1 : 0) * 256, 1536 + i % 2 * 256, 256, 256)); }

            if (!runs || !wall || Plugin.WallRuns.Value <= 0f) return;
            float want = (kind == Big ? Any(4f, 9f) : kind == Spatter ? Any(0f, 2.2f) : Any(-.6f, 1.3f)) * Plugin.WallRuns.Value;
            for (int k = 0; k < Mathf.RoundToInt(want); k++) Run(hit, half, size, kind);
        }

        // ---- what keeps moving

        private static void Run(RaycastHit hit, float half, float size, int kind)
        {
            if (_free.Count < 2) return;
            Vector3 n = hit.normal, down = Vector3.ProjectOnPlane(Vector3.down, n).normalized, side = Vector3.Cross(down, n);
            float reach = kind == Big ? .42f : kind == Spatter ? .5f : .12f;
            Vector3 p = hit.point + side * (Any(-1f, 1f) * half * reach) + down * (Any(-.1f, .3f) * half);
            float want = (kind == Big ? Any(.2f, 1.3f) : Any(.08f, .4f)) * Mathf.Lerp(.8f, 1.2f, size), ok = 0f;
            // Is the floor close? Then some of them make it all the way down and feed a pool.
            bool floor = Physics.Raycast(p + n * .05f, Vector3.down, out RaycastHit ground, 2f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) && ground.normal.y > .8f && Holds(ground);
            if (floor) { if (want < ground.distance && ground.distance < 1.7f && Any(0f, 1f) < (kind == Big ? .45f : .15f)) want = ground.distance; floor = want >= ground.distance - .02f; if (floor) want = ground.distance; }
            // Only as far as there is wall: it may end, or there is a window or the floor.
            for (float t = 0f; t <= want + .04f; t += .08f)
            {
                if (!Physics.Raycast(p + down * t + n * .08f, -n, out RaycastHit w, .14f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) || Vector3.Dot(w.normal, n) < .9f) break;
                if (t == 0f) p = w.point;
                ok = t;
            }
            if (ok < .07f) return;
            if (floor && ok < want - .13f) floor = false;
            float wide = Any(.010f, .019f) * (kind == Big ? 1.1f : .8f), length = floor ? want : Mathf.Min(want, ok);
            _flows.Add(new Wet { A = _free.Pop(), B = _free.Pop(), P = p, N = n, Down = down, Wide = wide, Long = Mathf.Max(length, wide * 3f), Start = Time.time + Any(.05f, 1.3f), Time = Any(3.5f, 11f) * Mathf.Sqrt(length / .5f), X = UnityEngine.Random.Range(0, 16) * 64, Floor = floor, Foot = floor ? ground.point + n * .02f : Vector3.zero });
        }

        /// A run arrived on the floor. All runs that come down close together feed the same pool, and it grows away from the wall.
        private static void Feed(Wet w)
        {
            foreach (Puddle p in _puddles)
                if (Mathf.Abs(p.P.y - w.Foot.y) < .1f && (p.P - w.Foot).sqrMagnitude < (p.Want + .10f) * (p.Want + .10f))
                { if (p.Born > 0f || p.Want > .55f) return; // the pool of a body: it is much bigger already, and stays where it is
                  p.Want = Mathf.Min(.55f, Mathf.Sqrt(p.Want * p.Want + .0085f)); if (p.Size < .05f) p.P = Vector3.Lerp(p.P, w.Foot + w.N * p.Want * .3f, .12f); p.Rest = Time.time + 6f; p.Slow = 5f; return; }
            Spread(w.Foot, Vector3.up, Any(.09f, .15f), 5f);
        }

        private static void Spread(Vector3 at, Vector3 n, float want, float slow)
        {
            int slot = Slot(_pool); _puddles.RemoveAll(x => x.Slot == slot); // who had this place before must not draw there any more, or the two take turns
            _poured++; _puddles.Add(new Puddle { Slot = slot, P = at, N = n, Down = Aside(n), Want = want, Size = .02f, Round = Any(.85f, 1.12f), Slow = slow, Rest = Time.time + slow * 2f, Tile = Pick(_pool, 0, 12, 512) });
            if (_puddles.Count > 200) _puddles.RemoveAt(0);
        }

        /// How much of its picture every pool fills, as the width of a circle just as big. Without it "one metre" would be anything.
        private static readonly float[] Fills = { .32f, .40f, .45f, .47f, .41f, .40f, .44f, .44f, .46f, .40f, .38f, .45f };
        private const float Full = 35f;

        /// The pool of somebody who bleeds out, so many metres wide in the end.
        internal static object Bleed(RaycastHit hit, float metres, bool kid = false)
        {
            int had = _poured; Pool(hit, .5f, 20f); if (_poured == had) return null;
            Puddle p = _puddles[_puddles.Count - 1]; if (p.Born > 0f) return null; int i = Mathf.RoundToInt(p.Tile.x * 4f) + 4 * Mathf.RoundToInt((1f - p.Tile.w) * 3f);
            p.Fill = Fills[Mathf.Clamp(i, 0, 11)]; p.Want = metres * .5f / p.Fill; p.Born = Time.time; p.Rest = Time.time + Full; p.From = 0f; p.Turn = _poured; if (kid) return p;
            // Two smaller ones that start later and to the side: together they never look like one round blot.
            p.Kids = new List<Puddle>(); float a = Any(0f, 6.28f);
            for (int k = 0; k < 2; k++)
            {
                a += Any(1.7f, 3.4f); Vector3 at = p.P + Vector3.ProjectOnPlane(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), p.N) * (metres * Any(.30f, .42f));
                if (!Physics.Raycast(at + Vector3.up * .15f, Vector3.down, out RaycastHit side, .4f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK)) continue;
                if (Bleed(side, metres * Any(.42f, .66f), true) is Puddle q) { q.Born = Time.time + Any(1.5f, 5f); q.Rest = q.Born + Full; p.Kids.Add(q); }
            }
            p.Turn = _poured; return p;
        }

        /// He is not lying there any more: it stays the way it is. Gives back how much of it had come out, 0 to 1.
        internal static float Leave(object pool)
        {
            Puddle p = pool as Puddle; if (p == null) return 1f; float share = p.Want > 0f ? Mathf.Clamp01(p.Size / p.Want) : 1f;
            Stop(p); if (p.Kids != null) foreach (Puddle q in p.Kids) Stop(q); return share;
        }
        private static void Stop(Puddle p) { p.Want = p.From = p.Size; p.Rest = 0f; }

        /// Has the body moved away from the middle of it?
        internal static bool Away(object pool, Vector3 from, float far) { return pool is Puddle p && Vector3.ProjectOnPlane(from - p.P, p.N).sqrMagnitude > far * far; }

        /// More blood into a pool that is there already. False when it is too far away by now, or its place was given to a newer one.
        internal static bool More(object pool, float metres, Vector3 from)
        {
            Puddle p = pool as Puddle; if (p == null || !Works || _pool == null || _poured - p.Turn > 220 || Vector3.ProjectOnPlane(from - p.P, p.N).sqrMagnitude > .25f) return false;
            float want = metres * .5f / p.Fill; if (want <= p.Want) return true;
            if (p.Kids != null) foreach (Puddle q in p.Kids) { q.From = q.Size; q.Want *= want / p.Want; q.Born = Time.time; q.Rest = Time.time + Full; if (!_puddles.Contains(q)) _puddles.Add(q); }
            p.From = p.Size; p.Want = want; p.Born = Time.time; p.Rest = Time.time + Full; if (!_puddles.Contains(p)) _puddles.Add(p); return true;
        }
        private static int _poured; // every pool takes a place, after 240 of them the first place is used again

        /// A pool that spreads slowly.
        internal static void Pool(RaycastHit hit, float size, float seconds)
        {
            // Nothing can stand on a grating, so the pool forms on whatever is below it.
            for (int i = 0; i < 3 && Works && !Holds(hit); i++) if (!Physics.Raycast(hit.point + Vector3.down * .06f, Vector3.down, out hit, 6f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK)) return;
            if (Works && Holds(hit) && hit.normal.y > .8f) Spread(hit.point, hit.normal, size * 1.35f, seconds / 3.2f);
        }

        private static void Draw(Sheet s, Wet w, int a, int b, float u)
        {
            // Quick at first, then it hesitates and creeps. The round head keeps its shape, only the trail gets longer.
            float e = 1f - Mathf.Pow(1f - u, 2.6f); e = Mathf.Clamp01(e + .018f * Mathf.Sin(u * 21f + w.X) * (1f - u));
            float at = Mathf.Max(w.Long * e, w.Wide * 1.5f), top = 1f - 1537.5f / 2048f, seam = 1f - 1984f / 2048f; float x0 = (w.X + 1f) / 2048f, x1 = (w.X + 63f) / 2048f;
            Put(s, b, w.P + w.Down * at, w.N, w.Down, w.Wide, w.Wide, new Vector4(x0, 1f - 2047f / 2048f, x1, seam), .04f);
            float trail = Mathf.Max(.001f, at - w.Wide);
            Put(s, a, w.P + w.Down * (trail * .5f), w.N, w.Down, w.Wide, trail * .5f, new Vector4(x0, seam, x1, Mathf.Lerp(seam, top, Mathf.Clamp01(.25f + trail / w.Long * .75f))), .04f);
        }

        internal static void Tick()
        {
            for (int i = 0; i < 18 && _gulps.Count > 0; i++) { Gulp g = _gulps.Dequeue(); Throw(g.At, g.V, 1.1f, g.Kind, g.Size, g.Runs); }
            if (_dry == null || (_due.Count == 0 && _flows.Count == 0 && _puddles.Count == 0 && !_dry.Dirty && !_big.Dirty && !_floor.Dirty && !_pool.Dirty && !_film.Dirty && !_trail.Dirty && !_wet.Dirty && !_core.Dirty && (_smear == null || !_smear.Dirty))) return;
            if (!Ready() || _dry == null) return;
            for (int i = _due.Count - 1; i >= 0; i--) if (Time.time >= _due[i].At) { Due d = _due[i]; _due.RemoveAt(i); Land(d.Hit, d.Dir, d.Size, d.Kind, d.Runs); }
            for (int i = _flows.Count - 1; i >= 0; i--)
            {
                Wet w = _flows[i]; float u = (Time.time - w.Start) / w.Time;
                if (u < 0f) continue;
                if (u >= 1f)
                {
                    int a = Slot(_trail), b = Slot(_trail); Draw(_trail, w, a, b, 1f);
                    Put(_wet, w.A, Vector3.zero, Vector3.up, Vector3.forward, 0f, 0f, default(Vector4), 0f); _free.Push(w.A);
                    { Put(_wet, w.B, Vector3.zero, Vector3.up, Vector3.forward, 0f, 0f, default(Vector4), 0f); _free.Push(w.B); }
                    if (w.Floor) Feed(w);
                    _flows.RemoveAt(i); continue;
                }
                if (Time.time - w.Seen < (u < .3f ? 0f : .05f)) continue; // slow ones do not need every frame
                w.Seen = Time.time; Draw(_wet, w, w.A, w.B, u);
            }
            for (int i = _puddles.Count - 1; i >= 0; i--)
            {
                Puddle p = _puddles[i]; float old = p.Size; if (p.Born > 0f) p.Size = Mathf.Max(.02f, p.From + (p.Want - p.From) * Mathf.Pow(Mathf.Clamp01((Time.time - p.Born) / Full), .41f)); else p.Size += (p.Want - p.Size) * (1f - Mathf.Exp(-Time.deltaTime / p.Slow));
                if (Mathf.CeilToInt(old * 700f) != Mathf.CeilToInt(p.Size * 700f)) PutPool(p.Slot, p.P, p.N, p.Down, p.Size, p.Size * p.Round, p.Tile);
                if (Time.time > p.Rest && p.Want - p.Size < .006f) _puddles.RemoveAt(i);
            }
            foreach (Sheet s in new[] { _floor, _dry, _big, _film, _trail, _wet, _smear, _pool, _core }) if (s != null && s.Dirty && Time.unscaledTime >= s.Sent) { s.Dirty = false; s.Sent = Time.unscaledTime + (s == _wet || s == _pool || s == _core ? .025f : .05f); s.Mesh.UpdateInnerMesh(); }
        }
    }

    /// Reads how bright the picture is, before the game's camera effects. A tiny copy of the screen, a few times per second.
    internal static class LightMeter
    {
        private static Camera _on; private static CommandBuffer _copy; private static RenderTexture _small; private static bool _waiting, _off; private static float _next, _got = -9f; private static Color[] _seen;
        private const int W = 64, H = 36;

        internal static void Tick()
        {
            if (_off) return;
            Camera c = Camera.main;
            if (c == null) return;
            if (c != _on)
            {
                if (_small == null) { _small = new RenderTexture(W, H, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "OpusFX light", filterMode = FilterMode.Bilinear }; _small.Create(); }
                if (_on != null && _copy != null) _on.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, _copy);
                _copy = new CommandBuffer { name = "OpusFX light" };
                _copy.Blit(BuiltinRenderTextureType.CurrentActive, _small);
                c.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, _copy);
                _on = c; _next = Time.unscaledTime + .5f;
            }
            if (_waiting || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + .15f; _waiting = true;
            try { AsyncGPUReadback.Request(_small, 0, TextureFormat.RGBAFloat, (Action<AsyncGPUReadbackRequest>)Seen); }
            catch (Exception e) { _off = true; if (_copy != null) _on.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, _copy); Plugin.Log.LogInfo("The screen can not be read here, blood in the air guesses its light. " + e.Message); }
        }

        private static unsafe void Seen(AsyncGPUReadbackRequest x)
        {
            _waiting = false;
            try
            {
                if (x.hasError || x.layerDataSize < W * H * 16) return; IntPtr raw = x.GetDataRaw(0); if (raw == IntPtr.Zero) return;
                var seen = new Color[W * H]; new ReadOnlySpan<Color>((void*)raw, W * H).CopyTo(seen); _seen = seen; _got = Time.unscaledTime;
            }
            catch (Exception e) { _off = true; Plugin.Log.LogInfo("The screen can not be read here, blood in the air guesses its light. " + e.Message); }
        }

        /// The usual brightness of the picture left and right of this spot. Zero when unknown.
        internal static float At(Vector3 p)
        {
            Camera c = Camera.main;
            if (c == null || _seen == null || _seen.Length < W * H || Time.unscaledTime - _got > 1.5f) return 0f;
            Vector3 v = c.WorldToViewportPoint(p);
            if (v.z < 0f || v.x < -.1f || v.x > 1.1f) return 0f;
            int x0 = Mathf.Clamp((int)((v.x - .16f) * W), 0, W - 1), x1 = Mathf.Clamp((int)((v.x + .16f) * W), 0, W - 1);
            var l = new List<float>();
            for (int y = H / 6; y < H * 5 / 6; y++) for (int x = x0; x <= x1; x++) { Color q = _seen[y * W + x]; float b = q.r * .3f + q.g * .59f + q.b * .11f; if (b >= 0f && b < 1000f) l.Add(b); }
            if (l.Count < 20) return 0f;
            l.Sort();
            return l[l.Count * 6 / 10];
        }
    }

    /// Everything to look at that is not the game's own: stumps, blood. Made for this mod and stored inside the dll.
    internal static class Art
    {
        /// Where a stump sits: on which bone, and where the same model goes on the part that came off.
        internal class Fit { internal string Model, Holder; internal Vector3 At, LooseAt; internal Quaternion Turn, LooseTurn; internal float Size, Back; }

        private static Quaternion Q(float x, float y, float z, float w) { return new Quaternion(x, y, z, w); }

        internal static readonly Dictionary<Limb, Fit> Fits = new Dictionary<Limb, Fit>
        {
            { Limb.Head, new Fit { Model = "neck", Holder = "Base HumanNeck", At = new Vector3(-0.0630f, 0.0017f, -0.0003f), Turn = Q(-0.5053f, 0.4929f, 0.5068f, 0.4949f), LooseAt = new Vector3(0.0482f, -0.0152f, -0.0004f), LooseTurn = Q(-0.4153f, 0.5723f, 0.4153f, 0.5723f), Size = 0.9f, Back = 0.012f } },
            { Limb.LeftArm, new Fit { Model = "arm", Holder = "Base HumanLUpperarm", At = new Vector3(-0.2845f, -0.0000f, 0.0000f), Turn = Q(0.6741f, -0.6741f, -0.2134f, -0.2134f), LooseAt = new Vector3(-0.0040f, -0.0000f, 0.0000f), LooseTurn = Q(0.6727f, -0.6727f, -0.2179f, -0.2179f), Size = 0.85f, Back = 0.012f } },
            { Limb.LeftLeg, new Fit { Model = "leg", Holder = "Base HumanPelvis", At = new Vector3(0.0561f, 0.0150f, 0.0909f), Turn = Q(0.4971f, 0.4958f, 0.5601f, -0.4397f), LooseAt = new Vector3(-0.0620f, 0.0000f, 0.0000f), LooseTurn = Q(-0.4815f, 0.4815f, 0.5178f, 0.5178f), Size = 0.75f, Back = 0f } },
            { Limb.LeftShin, new Fit { Model = "leg", Holder = "Base HumanLThigh2", At = new Vector3(-0.2081f, 0.0000f, 0.0000f), Turn = Q(-0.4801f, 0.4801f, 0.5191f, 0.5191f), LooseAt = new Vector3(-0.0120f, -0.0000f, -0.0000f), LooseTurn = Q(-0.4785f, 0.4785f, 0.5206f, 0.5206f), Size = 0.5f, Back = 0.012f } },
            { Limb.LeftHand, new Fit { Model = "arm", Holder = "Base HumanLForearm3", At = new Vector3(-0.0717f, 0f, 0f), Turn = Q(0.6741f, -0.6741f, -0.2134f, -0.2134f), LooseAt = new Vector3(-0.0040f, 0f, 0f), LooseTurn = Q(0.6727f, -0.6727f, -0.2179f, -0.2179f), Size = 0.5f, Back = 0.008f } },
            { Limb.RightHand, new Fit { Model = "arm", Holder = "Base HumanRForearm3", At = new Vector3(-0.0717f, 0f, 0f), Turn = Q(-0.2124f, 0.2124f, 0.6745f, 0.6745f), LooseAt = new Vector3(-0.0040f, 0f, 0f), LooseTurn = Q(-0.2168f, 0.2168f, 0.6730f, 0.6730f), Size = 0.5f, Back = 0.008f } },
            { Limb.RightArm, new Fit { Model = "arm", Holder = "Base HumanRUpperarm", At = new Vector3(-0.2845f, -0.0000f, 0.0000f), Turn = Q(-0.2124f, 0.2124f, 0.6745f, 0.6745f), LooseAt = new Vector3(-0.0040f, -0.0000f, 0.0000f), LooseTurn = Q(-0.2168f, 0.2168f, 0.6730f, 0.6730f), Size = 0.85f, Back = 0.012f } },
            { Limb.RightLeg, new Fit { Model = "leg", Holder = "Base HumanPelvis", At = new Vector3(0.0561f, 0.0150f, -0.0909f), Turn = Q(0.5601f, 0.4397f, 0.4971f, -0.4958f), LooseAt = new Vector3(-0.0620f, 0.0000f, -0.0000f), LooseTurn = Q(0.5178f, -0.5178f, -0.4815f, -0.4815f), Size = 0.75f, Back = 0f } },
            { Limb.RightShin, new Fit { Model = "leg", Holder = "Base HumanRThigh2", At = new Vector3(-0.2081f, 0.0000f, -0.0000f), Turn = Q(0.5191f, -0.5191f, -0.4801f, -0.4801f), LooseAt = new Vector3(-0.0120f, 0.0000f, -0.0000f), LooseTurn = Q(-0.5206f, 0.5206f, 0.4785f, 0.4785f), Size = 0.5f, Back = 0.012f } },
        };

        internal static readonly Dictionary<string, float> Radius = new Dictionary<string, float> { { "arm", .056f }, { "leg", .1f }, { "neck", .062f } };
        internal static bool Started, Ready;
        internal static Effect Air, Burst, Flow, Neck, Cloud;
        internal static readonly Dictionary<string, Material> Flesh = new Dictionary<string, Material>();
        internal static readonly Dictionary<string, Mesh> Models = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Texture2D> Pictures = new Dictionary<string, Texture2D>();
        private static bool _shadersChecked;

        internal static IEnumerator Load()
        {
            Started = true;
            BinaryReader r = null;
            Plugin.Safe("Art file", () => r = new BinaryReader(typeof(Art).Assembly.GetManifestResourceStream("art.bin")));
            if (r == null) yield break;
            int count = 0; var packed = new List<KeyValuePair<string, byte[]>>();
            Plugin.Safe("Art file", () => count = r.ReadInt32());
            for (int i = 0; i < count; i++)
            {
                Plugin.Safe("Picture", () =>
                {
                    string name = Word(r);
                    byte[] data = r.ReadBytes(r.ReadInt32());
                    if (name == "gyri") { Cutter.Folds = data; return; }
                    bool raw = name.EndsWith("_n") || name.EndsWith("_s"); // bumps and gloss are numbers, not colours
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, raw) { name = "OpusFX " + name, wrapMode = raw || name.EndsWith("_c") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, anisoLevel = 4 };
                    if (data[0] != 0x89 && data[0] != 0xFF) { packed.Add(new KeyValuePair<string, byte[]>(name, data)); UnityEngine.Object.Destroy(t); return; }
                    if (!ImageConversion.LoadImage(t, data)) throw new Exception(name + " is not readable"); t.Apply(false, true);
                    Pictures[name] = t;
                });
                yield return null; // one per frame, so loading does not hitch
            }
            // Pictures stored the way graphics cards want them: unpacked on another thread, then handed over as they are.
            for (int turnOf = 0; turnOf < packed.Count; turnOf++)
            {
                KeyValuePair<string, byte[]> p = packed[turnOf]; bool slow = _slowPictures;
                byte[] d = p.Value; int size = BitConverter.ToInt32(d, 12); byte[] raw = new byte[size];
                var work = System.Threading.Tasks.Task.Run(() => { using (var z = new System.IO.Compression.DeflateStream(new MemoryStream(d, 16, d.Length - 16), System.IO.Compression.CompressionMode.Decompress)) for (int at = 0, got; at < size && (got = z.Read(raw, at, size - at)) > 0; at += got) { } });
                while (!work.IsCompleted) yield return null;
                int w = BitConverter.ToInt32(d, 0), h = BitConverter.ToInt32(d, 4); Sizes[p.Key] = new Vector2(w, h); bool done = _slowPictures;
                if (_slowPictures)
                {
                    int level = 0; while (Mathf.Max(w >> level, h >> level) > 3100) level++; var plain = new byte[(w >> level) * (h >> level) * 4];
                    var turn = System.Threading.Tasks.Task.Run(() => Unpack(raw, w, h, level, plain)); while (!turn.IsCompleted) yield return null;
                    Plugin.Safe("Picture", () =>
                    {
                        if (turn.IsFaulted) throw turn.Exception.InnerException;
                        var t = new Texture2D(w >> level, h >> level, TextureFormat.RGBA32, true, p.Key.EndsWith("_n")) { name = "OpusFX " + p.Key, wrapMode = p.Key.StartsWith("in_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, anisoLevel = 4 };
                        t.SetPixels32(Bridge.To<byte, UnityEngine.Color32>(plain)); t.Apply(true, true); Pictures[p.Key] = t;
                    });
                }
                if (!done) Plugin.Safe("Picture", () =>
                {
                    if (work.IsFaulted) throw work.Exception.InnerException;
                    var t = new Texture2D(BitConverter.ToInt32(d, 0), BitConverter.ToInt32(d, 4), TextureFormat.DXT5, BitConverter.ToInt32(d, 8), p.Key.EndsWith("_n")) { name = "OpusFX " + p.Key, wrapMode = p.Key.StartsWith("in_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, anisoLevel = 4 };
                    try { t.LoadRawTextureData(raw); t.Apply(false, true); Pictures[p.Key] = t; }
                    catch (Exception e) { _slowPictures = true; UnityEngine.Object.Destroy(t); Plugin.Log.LogInfo("Unpacking the pictures myself. " + e.Message); }
                });
                if (slow != _slowPictures) turnOf--; // this one once more, the other way
                yield return null;
            }
            Plugin.Safe("Models", () =>
            {
                int models = r.ReadInt32();
                for (int i = 0; i < models; i++)
                {
                    string name = Word(r);
                    int points = r.ReadInt32(), corners = r.ReadInt32();
                    var v = new Vector3[points]; var n = new Vector3[points]; var u = new Vector2[points]; var f = new int[corners];
                    for (int k = 0; k < points; k++) v[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int k = 0; k < points; k++) n[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int k = 0; k < points; k++) u[k] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    for (int k = 0; k < corners; k++) f[k] = r.ReadInt32();
                    var m = new Mesh { name = "OpusFX " + name, vertices = v.Game(), normals = n.Game(), uv = u.Game(), triangles = f };
                    m.RecalculateTangents(); m.RecalculateBounds();
                    if (name.StartsWith("in_")) Bend(m, v);
                    Models[name] = m;
                }
                r.Close();
                Models["fan"] = Fan();
            });
            Plugin.Safe("Blood effects", Mix);
            Ready = Models.ContainsKey("arm") && Models.ContainsKey("leg") && Models.ContainsKey("neck");
            Plugin.Safe("Sounds", Sound.Warm); yield return null;
            Plugin.Safe("Pieces", Gibs.Warm);
            Pulse.Run(Warm());
            Plugin.Log.LogInfo("Art loaded: " + Pictures.Count + " pictures, " + Models.Count + " models, blood " + (Burst != null && Flow != null));
        }

        /// Code is compiled the first time it runs, and every kind of game object we touch is looked up the first time it is touched. Without this both happen in the middle of the first fight.
        private static IEnumerator Warm()
        {
            var all = new List<System.Reflection.MethodBase>(); var kinds = new List<Type>(); var seen = new HashSet<Type>(); var had = new HashSet<System.Reflection.MethodBase>();
            Plugin.Safe("Warming up", () =>
            {
                const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
                foreach (Type t in typeof(Art).Assembly.GetTypes()) if (!t.ContainsGenericParameters && !t.IsInterface) { all.AddRange(t.GetMethods(any)); all.AddRange(t.GetConstructors(any).Where(c => !c.IsStatic)); }
                // What we call in the game: 0x0A are plain calls, 0x2B those with a type filled in.
                foreach (int table in new[] { 0x0A000000, 0x2B000000 })
                    for (int i = 1; i < 20000; i++)
                    {
                        System.Reflection.MethodBase m; try { m = typeof(Art).Module.ResolveMethod(table | i); } catch (ArgumentOutOfRangeException) { break; } catch (Exception) { continue; }
                        if (m == null || m.ContainsGenericParameters) continue; Type k = m.DeclaringType; all.Add(m);
                        if (k != null && !k.ContainsGenericParameters && k.Assembly != typeof(object).Assembly && !k.Assembly.GetName().Name.StartsWith("System") && seen.Add(k)) kinds.Add(k);
                    }
            });
            int n = 0, not = 0; var clock = System.Diagnostics.Stopwatch.StartNew(); double spent = 0.0, longest = 0.0;
            foreach (Type k in kinds)
            {
                try { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(k.TypeHandle); } catch (Exception) { not++; }
                double t = clock.Elapsed.TotalMilliseconds; if (t > 3.0) { spent += t; longest = Math.Max(longest, t); yield return null; clock.Restart(); }
            }
            foreach (System.Reflection.MethodBase m in all)
            {
                if (m.IsAbstract || m.ContainsGenericParameters || !had.Add(m)) continue;
                try
                {
                    Type k = m.DeclaringType; var with = new List<RuntimeTypeHandle>(); if (k != null && k.IsGenericType) with.AddRange(k.GetGenericArguments().Select(x => x.TypeHandle)); if (m.IsGenericMethod) with.AddRange(m.GetGenericArguments().Select(x => x.TypeHandle));
                    if (with.Count > 0) System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle, with.ToArray()); else System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); n++;
                }
                catch (Exception) { not++; } // one that cannot be made ready now is made ready later
                double t = clock.Elapsed.TotalMilliseconds; if (t > 3.0) { spent += t; longest = Math.Max(longest, t); yield return null; clock.Restart(); }
            }
            Plugin.Log.LogInfo("Warmed up: " + n + " methods and " + kinds.Count + " kinds of game objects in " + spent.ToString("0") + " ms, spread out, longest " + longest.ToString("0") + " ms" + (not > 0 ? ", " + not + " not possible" : ""));
        }

        private static bool _slowPictures; internal static readonly Dictionary<string, Vector2> Sizes = new Dictionary<string, Vector2>();

        /// DXT5, the way it is stored, to plain colours. level: how many times smaller.
        internal static void Unpack(byte[] d, int w, int h, int level, Span<byte> o)
        {
            int at = 0; for (int i = 0; i < level; i++) { at += Mathf.Max(1, (w + 3) / 4) * Mathf.Max(1, (h + 3) / 4) * 16; w >>= 1; h >>= 1; }
            Span<byte> a = stackalloc byte[8], c = stackalloc byte[12];
            for (int by = 0; by < h; by += 4) for (int bx = 0; bx < w; bx += 4, at += 16)
            {
                a[0] = d[at]; a[1] = d[at + 1];
                if (a[0] > a[1]) for (int i = 1; i < 7; i++) a[i + 1] = (byte)(((7 - i) * a[0] + i * a[1]) / 7); else { for (int i = 1; i < 5; i++) a[i + 1] = (byte)(((5 - i) * a[0] + i * a[1]) / 5); a[6] = 0; a[7] = 255; }
                ulong bits = 0; for (int i = 0; i < 6; i++) bits |= (ulong)d[at + 2 + i] << (8 * i);
                for (int i = 0; i < 2; i++) { int v = d[at + 8 + i * 2] | d[at + 9 + i * 2] << 8, r = v >> 11, g = v >> 5 & 63, b = v & 31; c[i * 3] = (byte)(r << 3 | r >> 2); c[i * 3 + 1] = (byte)(g << 2 | g >> 4); c[i * 3 + 2] = (byte)(b << 3 | b >> 2); }
                for (int i = 0; i < 3; i++) { c[6 + i] = (byte)((2 * c[i] + c[3 + i]) / 3); c[9 + i] = (byte)((c[i] + 2 * c[3 + i]) / 3); }
                uint pick = BitConverter.ToUInt32(d, at + 12);
                for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                {
                    int i = y * 4 + x; if (bx + x >= w || by + y >= h) continue; int k = (int)(pick >> (2 * i) & 3) * 3, to = ((by + y) * w + bx + x) * 4;
                    o[to] = c[k]; o[to + 1] = c[k + 1]; o[to + 2] = c[k + 2]; o[to + 3] = a[(int)(bits >> (3 * i) & 7)];
                }
            }
        }

        internal static Texture2D Picture(string name) { return Pictures.TryGetValue(name, out Texture2D t) ? t : null; }

        private static string Word(BinaryReader r) { return System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())); }

        internal static readonly string[] Trunk = { "Base HumanPelvis", "Base HumanSpine1", "Base HumanSpine2", "Base HumanSpine3" };

        /// The insides bend with the back: every point hangs on the two bones above and below it.
        private static void Bend(Mesh m, Vector3[] v)
        {
            var at = new[] { .928f, .975f, 1.135f, 1.317f }; var w = new BoneWeight[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int k = 0; while (k < 2 && v[i].y > at[k + 1]) k++;
                float t = Mathf.Clamp01((v[i].y - at[k]) / (at[k + 1] - at[k]));
                w[i] = t <= .5f ? new BoneWeight { boneIndex0 = k, weight0 = 1f - t, boneIndex1 = k + 1, weight1 = t } : new BoneWeight { boneIndex0 = k + 1, weight0 = t, boneIndex1 = k, weight1 = 1f - t };
            }
            m.boneWeights = w.Game();
            Matrix4x4 M(float a, float b, float c, float d, float e, float f, float g, float h, float i, float j, float k, float l) { return new Matrix4x4 { m00 = a, m01 = b, m02 = c, m03 = d, m10 = e, m11 = f, m12 = g, m13 = h, m20 = i, m21 = j, m22 = k, m23 = l, m33 = 1f }; }
            m.bindposes = Bridge.Game(new[]
            {
                M(0f, -.999994f, .003489f, .928047f, 0f, .003489f, .999994f, .011982f, -1f, 0f, 0f, .28f),
                M(-.000015f, -.983881f, .178823f, .962855f, .000784f, .178823f, .983881f, -.155914f, -1f, .000155f, .000769f, .279864f),
                M(-.011339f, -.976679f, .214404f, 1.121968f, -.023101f, .214616f, .976425f, -.190208f, -.999669f, .006119f, -.024996f, .271764f),
                M(.006837f, -.987494f, -.157505f, 1.284506f, .01246f, -.157412f, .987454f, .290599f, -.999899f, -.008714f, .011228f, .294545f)
            });
        }

        /// Ribs, spine, organs and a wall of meat around them, hung on this body's own bones.
        internal static List<SkinnedMeshRenderer> Innards(Dictionary<string, Transform> bones, Transform root, SkinnedMeshRenderer like, List<GameObject> all)
        {
            var o = new List<SkinnedMeshRenderer>(); var on = new Transform[4];
            for (int i = 0; i < 4; i++) if (!bones.TryGetValue(Trunk[i], out on[i]) || on[i] == null) return o;
            foreach (string name in new[] { "in_meat", "in_bone", "in_belly", "in_chest" })
            {
                if (!Models.TryGetValue(name, out Mesh m) || !Flesh.TryGetValue(name, out Material f)) continue;
                var go = new GameObject("OpusFX " + name) { layer = like != null ? like.gameObject.layer : root.gameObject.layer };
                go.transform.SetParent(on[2], false);
                var s = go.AddComponent<SkinnedMeshRenderer>();
                s.bones = on; s.rootBone = on[2]; s.sharedMesh = m; s.sharedMaterial = f; s.localBounds = new Bounds(Vector3.zero, Vector3.one * 1.1f); s.shadowCastingMode = ShadowCastingMode.Off;
                if (like != null) { s.lightProbeUsage = like.lightProbeUsage; s.reflectionProbeUsage = like.reflectionProbeUsage; Bridge.SameLayers(like, s); }
                all.Add(go); o.Add(s);
            }
            return o;
        }

        /// Three crossed sheets that all start at one point and run forward: a jet of blood with some depth to it.
        private static Mesh Fan()
        {
            var v = new List<Vector3>(); var u = new List<Vector2>(); var f = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI / 3f; var side = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * .5f; int n = v.Count;
                v.Add(-side); v.Add(side); v.Add(side + Vector3.forward); v.Add(-side + Vector3.forward);
                u.Add(new Vector2(.05f, 0f)); u.Add(new Vector2(.05f, 1f)); u.Add(new Vector2(1f, 1f)); u.Add(new Vector2(1f, 0f));
                f.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            var m = new Mesh { name = "OpusFX fan" };
            m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(f, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------ blood in the air

        private static Material Wet(string picture)
        {
            Shader s = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Mobile/Particles/Alpha Blended") ?? Shader.Find("Sprites/Default");
            if (s == null) throw new Exception("no see-through shader found");
            var m = new Material(s) { name = "OpusFX " + picture, mainTexture = Pictures[picture] };
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(.735f, .735f, .735f, .5f)); // times two in the shader is exactly one
            if (m.HasProperty("_InvFade")) m.SetFloat("_InvFade", 3f);
            return m;
        }

        private static Span Between(float a, float b) { return new Span(a, b); }

        /// One layer of an effect. Everything lives in the world, so a rolling body does not drag its blood along.
        private static Layer Layer(Effect on, string name, Material m, int burst, float rate, float flow, float lifeA, float lifeB, float sizeA, float sizeB, float speedA, float speedB, float cone, float gravity, float alpha)
        {
            var l = new Layer { Name = name, M = m, Duration = Mathf.Max(.1f, flow), Life = Between(lifeA, lifeB), Size = Between(sizeA, sizeB), Speed = Between(speedA, speedB), Cone = cone, Gravity = gravity, Alpha = alpha, Rate = rate };
            if (burst > 0) l.Bursts.Add(new Puffed(0f, Mathf.Max(1, burst * 3 / 4), burst));
            on.Layers.Add(l); return l;
        }

        private static void Tiles(Layer p, int x, int y) { p.Across = x; p.Down = y; }

        private static Layer Stretch(Layer p, float length, float speed)
        {
            if (p.Name == "strings" || p.Name == "stream") Tiles(p, 1, 4); // one of four strings, picked at random
            p.Look = Look.Stretched; p.Length = length; p.Pull = speed; return p;
        }

        private static void Grow(Layer p, float from, float to) { p.From = from; p.To = to; }

        /// Plays our little fluid film once: a ball of blood that opens up, tears into strings and breaks into drops.
        private static Layer Film(Layer p, int kinds) { p.Film = true; p.Across = 12; p.Down = kinds; p.Fades = false; Grow(p, .85f, 1.15f); return p; }

        private static void Jet(Layer p) { Film(p, 3); p.Look = Look.Fan; }

        private static void Puff(Layer p) { Grow(p, .35f, 1.3f); p.Limit = .25f; p.Dampen = .12f; }

        private static void Scraps(Layer p) { Tiles(p, 2, 2); p.Spin = Between(-6f, 6f); p.Bounces = true; }

        /// Mist: comes up quickly, drifts, turns a little and thins out.
        private static void Hang(Layer p, float up) { p.Last = new Vector3(.8f, .75f, .75f); p.Alphas = new[] { 0f, 0f, up, 1f, .45f, .55f, 1f, 0f }; p.Spin = Between(-.35f, .35f); }

        private static void Mix()
        {
            Material burst = Wet("burst"), jet = Wet("jet"), strand = Wet("strand"), drop = Wet("drop"), mist = Wet("mist"), chunk = Wet("chunk");

            // A head: the film, big, a few times over; jets out of the wound; strings, drops and spray; haze that hangs for a moment; scraps.
            var a = new Effect();
            Puff(Layer(a, "haze", mist, 16, 0f, 0f, .6f, 1.5f, .45f, 1.15f, .3f, 1.9f, 60f, .05f, .42f));
            Layer splash = Film(Layer(a, "splash", burst, 3, 0f, .2f, .30f, .80f, 1f, 1f, .2f, 1.9f, 55f, .35f, 1f), 6);
            // Never round: stretched one way or the other, and not all at the same moment.
            splash.Wide = true; splash.Size = Between(1.1f, 2.9f); splash.SizeY = Between(.9f, 2.1f); splash.Radius = .09f;
            splash.Bursts = new List<Puffed> { new Puffed(0f, 2, 3), new Puffed(.035f, 0, 2), new Puffed(.085f, 0, 2) };
            Layer jets = Layer(a, "jet", jet, 5, 0f, .2f, .28f, .75f, .6f, 2.1f, .3f, 1.9f, 58f, .4f, 1f); Jet(jets);
            jets.Bursts = new List<Puffed> { new Puffed(0f, 2, 5), new Puffed(.045f, 0, 3), new Puffed(.11f, 0, 2) };
            Stretch(Layer(a, "strings", strand, 14, 0f, 0f, .35f, .7f, .045f, .09f, 1.6f, 4.2f, 50f, 1f, 1f), 2.4f, .03f);
            Stretch(Layer(a, "drops", drop, 46, 0f, 0f, .5f, 1.1f, .008f, .022f, .8f, 4.4f, 60f, 1f, 1f), 1f, .02f);
            Stretch(Layer(a, "spray", drop, 230, 0f, 0f, .35f, .95f, .003f, .010f, .5f, 5f, 65f, 1f, 1f), 1f, .02f);
            Scraps(Layer(a, "bits", chunk, 14, 0f, 0f, 2.4f, 3.4f, .012f, .034f, .9f, 3.4f, 55f, 1f, 1f));
            Burst = a;

            // Clots and mist, for every hit that counts.
            Material clot = Wet("clot"), fog = Wet("fog");
            var c = new Effect();
            Layer big = Layer(c, "clots", clot, 34, 0f, 0f, 1.1f, 2f, .042f, .053f, 1.2f, 6.2f, 44f, 1f, 1f); Tiles(big, 4, 2); big.Spin = Between(-5f, 5f); big.Breaks = true;
            Layer pop = Layer(c, "mist", fog, 9, 0f, 0f, .45f, .95f, .5f, 1.1f, .6f, 3.2f, 38f, 0f, .62f); Tiles(pop, 2, 2); Puff(pop); Hang(pop, .08f);
            Layer hang = Layer(c, "mist far", fog, 8, 0f, 0f, 2.2f, 4.6f, .8f, 1.7f, .4f, 2.6f, 50f, .012f, .26f); Tiles(hang, 2, 2); Puff(hang); Hang(hang, .16f);
            Cloud = c;

            // Every gulp that is thrown: long drops that fly exactly where the marks will be.
            var air = new Effect();
            foreach (string kind in new[] { "gulp", "drop" })
            {
                Layer fly = Stretch(Layer(air, kind, kind == "gulp" ? strand : drop, 0, 0f, 0f, 1f, 1f, .03f, .03f, 0f, 0f, 0f, 1f, 1f), kind == "gulp" ? 2.2f : 1.4f, .021f); if (kind == "gulp") Tiles(fly, 1, 4);
                fly.Fades = false; fly.Max = 900; fly.Loop = true;
            }
            Air = air;

            // A stump: pumped jets that fall apart.
            var f = new Effect();
            Puff(Layer(f, "haze", mist, 4, 0f, 0f, .4f, .9f, .15f, .4f, .2f, .8f, 30f, .05f, .32f));
            Film(Layer(f, "splash", burst, 1, 0f, 0f, .3f, .5f, .4f, .9f, .1f, .5f, 40f, .3f, 1f), 6);
            Jet(Layer(f, "jet", jet, 2, 6f, .35f, .34f, .55f, .4f, .8f, .3f, .9f, 10f, .5f, 1f));
            Stretch(Layer(f, "stream", strand, 0, 50f, .35f, .3f, .6f, .035f, .07f, 1.1f, 2.4f, 10f, 1f, 1f), 2.4f, .03f);
            Stretch(Layer(f, "drops", drop, 24, 120f, .35f, .4f, .9f, .004f, .015f, .5f, 2.5f, 24f, 1f, 1f), 1f, .02f);
            Flow = f;

            // A neck without a head: two arteries, a few centimetres apart, that pump and arc.
            var n = new Effect();
            for (int side = -1; side <= 1; side += 2)
            {
                Layer main = Layer(n, "stream", strand, 0, 1f, PumpTime, .8f, 1.35f, .055f, .12f, 1f, 1f, 4f, 1f, 1f); Stretch(main, 2.1f, .03f); At(main, side, 7f);
                Layer loose = Layer(n, "drops", drop, 0, 1f, PumpTime, .7f, 1.45f, .009f, .030f, 1f, 1f, 8f, 1f, 1f); Stretch(loose, 1.1f, .03f); At(loose, side, 9f);
                Layer gush = Layer(n, "jet", jet, 0, 0f, PumpTime, .34f, .6f, .5f, .9f, .5f, 1.2f, 9f, .6f, 1f); Jet(gush); At(gush, side, 8f);
            }
            Stretch(Layer(n, "spray", drop, 0, 1f, PumpTime, .5f, 1.25f, .004f, .012f, 1f, 1f, 20f, 1f, 1f), 1f, .02f);
            Puff(Layer(n, "haze", mist, 0, 1f, PumpTime, .5f, 1.1f, .2f, .5f, .3f, 1.1f, 24f, .1f, .3f));
            Neck = n;
        }

        internal const float PumpTime = 7.5f;

        private static void At(Layer p, int side, float lean) { p.At = new Vector3(side * .022f, 0f, 0f); p.Turn = Quaternion.Euler(0f, side * lean, 0f); p.Radius = .006f; }

        /// How hard the heart still pushes at this moment. The beats get weaker and further apart.
        internal static float[] Beats()
        {
            var b = new List<float>(); float t = 0f, gap = UnityEngine.Random.Range(.50f, .62f);
            while (t < PumpTime - .3f) { b.Add(t); t += gap * UnityEngine.Random.Range(.9f, 1.12f); gap *= 1.09f; }
            return b.ToArray();
        }
        internal static float Push(float[] beats, float t)
        {
            float last = 0f; foreach (float b in beats) if (b <= t) last = b;
            float s = t - last; return Mathf.Exp(-t / 3.6f) * (.30f + .70f * Mathf.Min(1f, s / .06f) * Mathf.Exp(-Mathf.Max(0f, s - .06f) * 3.6f)) * Mathf.Clamp01((PumpTime - t) / 1f);
        }

        /// Sets one fountain going: speed, amount and size all follow the same heartbeat, different every time.
        internal static void Pump(Effect go, float[] beats, float power)
        {
            float amount = Mathf.Sqrt(Mathf.Clamp(Plugin.BloodAmount.Value, .3f, 3f)), high = 4.3f * Mathf.Sqrt(power); int k = 0;
            Func<float, float> v = x => Mathf.Sqrt(Push(beats, x * PumpTime)), q = x => Push(beats, x * PumpTime), z = x => .45f + .55f * Push(beats, x * PumpTime);
            foreach (Layer p in go.Layers)
            {
                float strong = k++ < 3 ? 1f : .74f; p.Max = 1400; // one side always wins
                if (p.Name == "jet")
                {
                    float wide = 1.3f * strong * Mathf.Sqrt(power); p.Size = new Span(wide, wide, z); p.Bursts = beats.Take(8).Select(b => new Puffed(b + .02f, 1, 1)).ToList();
                    continue;
                }
                float fast = high * strong * (p.Name == "spray" ? .85f : 1f);
                if (p.Name != "haze") p.Speed = new Span(fast * (p.Name == "stream" ? .86f : .55f), fast * 1.08f, v);
                float much = (p.Name == "stream" ? 430f : p.Name == "drops" ? 380f : p.Name == "spray" ? 480f : 18f) * amount * power; p.Rate = new Span(much, much, q);
            }
        }

        /// Tarkov does not light flying particles, they turn black in the shade. So each splat gets its brightness from what is on the screen around it.
        internal static string Tint(Effect splat, Vector3 at, bool chaos)
        {
            string where = Place(at, out float f);
            float guess = .13f * f, seen = LightMeter.At(at), light = seen > 0f ? Mathf.Clamp(seen / .2f * .8f, guess * .5f, guess * 3f) : guess;
            float t = light * Plugin.BloodBright.Value * 2f, amount = Mathf.Clamp(Plugin.BloodAmount.Value, .3f, 3f);
            foreach (Layer p in splat.Layers)
            {
                float k = t * (p.Name == "drops" || p.Name == "spray" ? 1.7f : p.Name == "bits" ? .7f : 1f);
                p.Light = k * .5f; // the shader doubles it
                float more = (p.Name == "splash" || p.Name == "jet" ? Mathf.Sqrt(amount) : amount) * (chaos ? UnityEngine.Random.Range(.55f, 1.5f) : 1f);
                for (int i = 0; i < p.Bursts.Count; i++) { Puffed b = p.Bursts[i]; float least = i == 0 ? 1f : 0f; p.Bursts[i] = new Puffed(b.At, Mathf.Max(least, b.Least * more), Mathf.Max(least, b.Most * more)); }
                // Each part of a burst leans its own way, so no two of them open up alike.
                if (chaos) p.Turn = Quaternion.Euler(UnityEngine.Random.Range(-34f, 34f), UnityEngine.Random.Range(-34f, 34f), 0f);
            }
            return where + ", light seen " + seen.ToString("0.0000") + ", used " + light.ToString("0.000");
        }

        /// Tarkov has no light values to ask for at a point, so: inside or outside, how high the sun is, and whether it reaches the spot.
        private static string Place(Vector3 at, out float strength)
        {
            strength = .5f;
            int solid = EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK;
            bool roof = Physics.Raycast(at + Vector3.up * .3f, Vector3.up, 40f, solid);
            var env = EFT.EnvironmentEffect.EnvironmentManager.Instance;
            TOD_Sky sky = MonoBehaviourSingleton<TOD_Sky>.Instance;
            if (sky == null || (roof && (env == null || env.GetEnvironmentByPos(at) == EnvironmentType.Indoor))) return "indoor";
            Vector3 sun = sky.SunDirection;
            if (sky.IsDay && sun.y < 0f) sun = -sun; // always point towards the sun
            float day = Mathf.Clamp01(Mathf.InverseLerp(-.05f, .3f, sun.y));
            bool lit = day > .1f && !Physics.Raycast(at + sun * .3f, sun, 120f, solid);
            // Tarkov's cloud cover runs from about -1 (clear) to 1 (closed).
            var weather = EFT.Weather.WeatherController.Instance;
            float cover = weather != null && weather.WeatherCurve != null ? weather.WeatherCurve.Cloudiness : 0f;
            float grey = Mathf.InverseLerp(-.4f, .6f, cover);
            strength = Mathf.Lerp(.35f, Mathf.Lerp(lit ? 2f : 1.3f, lit ? 1.1f : .9f, grey), day);
            return (lit ? "sun side" : "outdoor shade") + ", day " + day.ToString("0.00") + ", clouds " + cover.ToString("0.00") + ", strength " + strength.ToString("0.00");
        }

        // ------------------------------------------------------------ the cut

        /// Colour of the cut, also when the setting changes during a raid.
        internal static void Redden()
        {
            float c = Plugin.CutBright.Value;
            foreach (Material m in Flesh.Values) m.SetColor("_Color", new Color(.68f * c, .66f * c, .66f * c, 1f));
        }

        /// The cuts use the same shader as the game's own bodies, taken from the body that is hit, so they get the same light.
        internal static void CheckShaders(IEnumerable<SkinnedMeshRenderer> body)
        {
            if (_shadersChecked) return;
            const string family = "p0/Reflective/Bumped Specular SMap";
            Material like = body.SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m != null && m.shader != null && m.shader.name.StartsWith(family));
            Shader s = Shader.Find(family + "_Decal") ?? (like != null ? like.shader : null) ?? Shader.Find(family) ?? Shader.Find("Standard");
            if (s == null) return; // try again on the next body
            _shadersChecked = true;
            foreach (string name in new[] { "arm", "leg", "neck", "head", "wound", "in_bone", "in_meat", "in_belly", "in_chest", "in_gut" })
            {
                var m = new Material(s) { name = "OpusFX " + name };
                Set(m, "_MainTex", name + "_c"); Set(m, "_BumpMap", name + "_n"); Set(m, "_SpecMap", name + "_s");
                if (like != null && like.HasProperty("_Cube") && m.HasProperty("_Cube")) m.SetTexture("_Cube", like.GetTexture("_Cube"));
                foreach (var v in new[] { P("_Glossness", 1f), P("_Specularness", 2f), P("_BumpTiling", 1f), P("_DecalPower", 0f), P("_Cutoff", .5f), P("_StencilType", 1f), P("_Glossiness", .6f), P("_Metallic", 0f) })
                    if (m.HasProperty(v.Key)) m.SetFloat(v.Key, v.Value);
                foreach (var v in new[] { P("_SpecColor", new Color(.45f, .34f, .33f)), P("_ReflectColor", new Color(.18f, .12f, .12f, .5f)), P("_DefVals", new Color(1f, 1f, 0f, 0f)), P("_SpecVals", new Color(1f, 1f, 0f, 0f)), P("_EmissionColor", Color.black), P("_Temperature", new Color(.1f, .27f, .4f, 0f)) })
                    if (m.HasProperty(v.Key)) m.SetColor(v.Key, v.Value);
                Flesh[name] = m;
            }
            Redden();
            Plugin.Log.LogInfo("Cut material uses " + s.name + (like != null ? ", bodies use " + like.shader.name : ", no body material seen"));
        }

        private static KeyValuePair<string, T> P<T>(string k, T v) { return new KeyValuePair<string, T>(k, v); }
        private static void Set(Material m, string property, string picture) { if (m.HasProperty(property) && Pictures.TryGetValue(picture, out Texture2D t)) m.SetTexture(property, t); }

        internal static Transform Put(string name, Fit fit, Transform on, Vector3 at, Quaternion turn, int layer, SkinnedMeshRenderer like)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(on, false);
            go.transform.localPosition = at; go.transform.localRotation = turn; go.transform.localScale = Vector3.one * fit.Size;
            Dress(go, Models[fit.Model], fit.Model, like);
            return go.transform;
        }

        internal static void Dress(GameObject go, Mesh mesh, string flesh, SkinnedMeshRenderer like)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Flesh[flesh];
            if (like != null) { r.lightProbeUsage = like.lightProbeUsage; r.reflectionProbeUsage = like.reflectionProbeUsage; Bridge.SameLayers(like, r); }
        }
    }

    // ================================================================ cutting the game's own models

    /// Lists that are used over and over. Every thread has its own.
    internal static class Shelf<T>
    {
        [ThreadStatic] private static Stack<List<T>> _free;
        internal static List<T> Take(int size) { if (_free == null) _free = new Stack<List<T>>(); List<T> l = _free.Count > 0 ? _free.Pop() : new List<T>(size); if (l.Capacity < size) l.Capacity = size + size / 4; return l; }
        internal static void Back(List<T> l) { if (l == null) return; l.Clear(); if (_free.Count < 24) _free.Push(l); }
    }

    /// A model as plain numbers, so it can be cut on another thread without stopping the game.
    internal class Flat
    {
        internal List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        internal List<Vector4> T = new List<Vector4>();
        internal List<Vector2> U = new List<Vector2>();
        internal List<BoneWeight> W = new List<BoneWeight>();
        internal List<int>[] F;
        internal Matrix4x4[] Binds;
        internal object Owner; // who may change this one in place: one round of holes copies a model once, not once per hole
        internal string[] Bones;

        internal static Flat Of(Mesh m, string[] bones)
        {
            var f = new Flat { Bones = bones, Binds = m.bindposes.Ours() };
            m.GetVertices(f.V); m.GetNormals(f.N); m.GetTangents(f.T); m.GetUVs(0, f.U); m.GetBoneWeights(f.W);
            int n = f.V.Count;
            while (f.N.Count < n) f.N.Add(Vector3.up);
            while (f.T.Count < n) f.T.Add(new Vector4(1f, 0f, 0f, 1f));
            while (f.U.Count < n) f.U.Add(Vector2.zero);
            if (f.W.Count != n) throw new Exception(m.name + " has no bones");
            f.F = new List<int>[m.subMeshCount];
            for (int i = 0; i < f.F.Length; i++) { f.F[i] = new List<int>(); m.GetTriangles(f.F[i], i); }
            return f;
        }

        /// Clothes out of a mod often keep no copy of their model in memory. The graphics card still has it.
        internal static Flat Read(Mesh m, string[] bones) { return m.isReadable ? Of(m, bones) : FromCard(m, bones); }

        internal static Flat FromCard(Mesh m, string[] bones)
        {
            Card.Ask(); int n = m.vertexCount; var f = new Flat { Bones = bones, Binds = m.bindposes.Ours() }; if (f.Binds.Length == 0) throw new Exception("no bones to be found");
            var data = new byte[m.vertexBufferCount][]; var wide = new int[data.Length];
            for (int i = 0; i < data.Length; i++) data[i] = Card.Points(m, i, out wide[i]);
            float[] Take(VertexAttribute a, int want, float rest)
            {
                var o = new float[n * want]; if (!m.HasVertexAttribute(a)) return null;
                int at = m.GetVertexAttributeStream(a), off = m.GetVertexAttributeOffset(a), has = m.GetVertexAttributeDimension(a); VertexAttributeFormat k = m.GetVertexAttributeFormat(a); byte[] d = data[at];
                for (int i = 0; i < n; i++) for (int j = 0; j < want; j++)
                {
                    int p = i * wide[at] + off; if (j >= has) { o[i * want + j] = rest; continue; }
                    switch (k)
                    {
                        case VertexAttributeFormat.Float32: o[i * want + j] = BitConverter.ToSingle(d, p + j * 4); break;
                        case VertexAttributeFormat.Float16: o[i * want + j] = Mathf.HalfToFloat(BitConverter.ToUInt16(d, p + j * 2)); break;
                        case VertexAttributeFormat.UNorm8: o[i * want + j] = d[p + j] / 255f; break;
                        case VertexAttributeFormat.SNorm8: o[i * want + j] = Mathf.Max(-1f, (sbyte)d[p + j] / 127f); break;
                        case VertexAttributeFormat.UNorm16: o[i * want + j] = BitConverter.ToUInt16(d, p + j * 2) / 65535f; break;
                        case VertexAttributeFormat.SNorm16: o[i * want + j] = Mathf.Max(-1f, BitConverter.ToInt16(d, p + j * 2) / 32767f); break;
                        case VertexAttributeFormat.UInt8: case VertexAttributeFormat.SInt8: o[i * want + j] = d[p + j]; break;
                        case VertexAttributeFormat.UInt16: case VertexAttributeFormat.SInt16: o[i * want + j] = BitConverter.ToUInt16(d, p + j * 2); break;
                        default: o[i * want + j] = BitConverter.ToInt32(d, p + j * 4); break;
                    }
                }
                return o;
            }
            float[] v = Take(VertexAttribute.Position, 3, 0f), nn = Take(VertexAttribute.Normal, 3, 0f), t = Take(VertexAttribute.Tangent, 4, 1f), u = Take(VertexAttribute.TexCoord0, 2, 0f), w = Take(VertexAttribute.BlendWeight, 4, 0f), b = Take(VertexAttribute.BlendIndices, 4, 0f);
            if (v == null || b == null) throw new Exception("the graphics card does not have its bones");
            for (int i = 0; i < n; i++)
            {
                f.V.Add(new Vector3(v[i * 3], v[i * 3 + 1], v[i * 3 + 2])); f.N.Add(nn != null ? new Vector3(nn[i * 3], nn[i * 3 + 1], nn[i * 3 + 2]) : Vector3.up);
                f.T.Add(t != null ? new Vector4(t[i * 4], t[i * 4 + 1], t[i * 4 + 2], t[i * 4 + 3]) : new Vector4(1f, 0f, 0f, 1f)); f.U.Add(u != null ? new Vector2(u[i * 2], u[i * 2 + 1]) : Vector2.zero);
                var q = new BoneWeight { boneIndex0 = (int)b[i * 4], boneIndex1 = (int)b[i * 4 + 1], boneIndex2 = (int)b[i * 4 + 2], boneIndex3 = (int)b[i * 4 + 3], weight0 = w != null ? w[i * 4] : 1f, weight1 = w != null ? w[i * 4 + 1] : 0f, weight2 = w != null ? w[i * 4 + 2] : 0f, weight3 = w != null ? w[i * 4 + 3] : 0f };
                if (Mathf.Max(Mathf.Max(q.boneIndex0, q.boneIndex1), Mathf.Max(q.boneIndex2, q.boneIndex3)) >= bones.Length || Mathf.Min(Mathf.Min(q.boneIndex0, q.boneIndex1), Mathf.Min(q.boneIndex2, q.boneIndex3)) < 0) throw new Exception("its bones make no sense");
                f.W.Add(q);
            }
            byte[] x; bool small = m.indexFormat == IndexFormat.UInt16; x = Card.Corners(m);
            f.F = new List<int>[m.subMeshCount];
            for (int i = 0; i < f.F.Length; i++)
            {
                SubMeshDescriptor part = m.GetSubMesh(i); var l = new List<int>(part.indexCount); if (part.topology != MeshTopology.Triangles) throw new Exception("not made of triangles");
                for (int k = 0; k < part.indexCount; k++) { int c = (small ? BitConverter.ToUInt16(x, (part.indexStart + k) * 2) : BitConverter.ToInt32(x, (part.indexStart + k) * 4)) + part.baseVertex; if (c < 0 || c >= n) throw new Exception("its triangles make no sense"); l.Add(c); }
                f.F[i] = l;
            }
            return f;
        }

        internal Flat Copy()
        {
            return new Flat { V = new List<Vector3>(V), N = new List<Vector3>(N), T = new List<Vector4>(T), U = new List<Vector2>(U), W = new List<BoneWeight>(W), F = F.Select(x => new List<int>(x)).ToArray(), Binds = Binds, Bones = Bones };
        }

        internal Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V); m.SetNormals(N); m.SetTangents(T); m.SetUVs(0, U);
            m.boneWeights = W.ToArray().Game(); m.bindposes = Binds.Game();
            m.subMeshCount = F.Length;
            for (int i = 0; i < F.Length; i++) m.SetTriangles(F[i], i, false);
            m.RecalculateBounds();
            return m;
        }

        private static float Of(BoneWeight w, HashSet<int> set)
        {
            return (set.Contains(w.boneIndex0) ? w.weight0 : 0f) + (set.Contains(w.boneIndex1) ? w.weight1 : 0f) + (set.Contains(w.boneIndex2) ? w.weight2 : 0f) + (set.Contains(w.boneIndex3) ? w.weight3 : 0f);
        }
        internal float Share(int i, HashSet<int> set) { return Of(W[i], set); }

        internal int Middle(int a, int b, float t)
        {
            V.Add(Vector3.Lerp(V[a], V[b], t)); N.Add(Vector3.Lerp(N[a], N[b], t).normalized); U.Add(Vector2.Lerp(U[a], U[b], t));
            Vector4 x = Vector4.Lerp(T[a], T[b], t); x.w = T[a].w; T.Add(x);
            W.Add(W[t < .5f ? a : b]);
            return V.Count - 1;
        }

        /// Throws out points nothing uses any more.
        internal void Tidy()
        {
            int all = V.Count; List<int> map = Shelf<int>.Take(all); for (int i = 0; i < all; i++) map.Add(-1);
            var o = new Flat { V = Shelf<Vector3>.Take(all), N = Shelf<Vector3>.Take(all), T = Shelf<Vector4>.Take(all), U = Shelf<Vector2>.Take(all), W = Shelf<BoneWeight>.Take(all) };
            foreach (List<int> f in F)
                for (int k = 0; k < f.Count; k++)
                {
                    int i = f[k];
                    if (map[i] < 0) { map[i] = o.V.Count; o.V.Add(V[i]); o.N.Add(N[i]); o.T.Add(T[i]); o.U.Add(U[i]); o.W.Add(W[i]); }
                    f[k] = map[i];
                }
            Shelf<int>.Back(map); Shelf<Vector3>.Back(V); Shelf<Vector3>.Back(N); Shelf<Vector4>.Back(T); Shelf<Vector2>.Back(U); Shelf<BoneWeight>.Back(W);
            V = o.V; N = o.N; T = o.T; U = o.U; W = o.W;
        }
    }

    /// Simple model without bones: the inside of a wound.
    internal class Shell
    {
        internal readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); internal readonly List<Vector2> U = new List<Vector2>(); internal readonly List<int> F = new List<int>();
        internal bool Out, Wide; internal float R; internal Vector3 Mid, Look; // where it opens, for the gore around it
        internal List<BoneWeight> W; internal string[] Bones; internal Matrix4x4[] Binds;
        internal int Add(Vector3 v, Vector2 u) { V.Add(v); U.Add(u); return V.Count - 1; }
        internal void Tri(int a, int b, int c) { F.Add(a); F.Add(b); F.Add(c); }

        internal static long Key(Vector3 p) { return ((long)Mathf.RoundToInt(p.x * 20000f) & 0x1FFFFF) | (((long)Mathf.RoundToInt(p.y * 20000f) & 0x1FFFFF) << 21) | (((long)Mathf.RoundToInt(p.z * 20000f) & 0x1FFFFF) << 42); }

        /// Points on the same spot share one normal, so no seams show.
        internal void Smooth()
        {
            var sum = new Dictionary<long, Vector3>();
            for (int i = 0; i < F.Count; i += 3)
            {
                Vector3 n = Vector3.Cross(V[F[i + 1]] - V[F[i]], V[F[i + 2]] - V[F[i]]);
                for (int k = 0; k < 3; k++) { long key = Key(V[F[i + k]]); sum.TryGetValue(key, out Vector3 s); sum[key] = s + n; }
            }
            N.Clear();
            foreach (Vector3 v in V) { sum.TryGetValue(Key(v), out Vector3 s); N.Add(s.sqrMagnitude > 0f ? s / s.magnitude : Vector3.up); }
        }

        internal Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetTriangles(F, 0); if (W != null) { m.boneWeights = W.ToArray().Game(); m.bindposes = Binds.Game(); }
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }

    /// Where the cut runs: a flat plane made uneven by a few layers of waves. The same for every layer of clothing, so they all break along the same line.
    internal class Break
    {
        internal Vector3 C, X, Y, Z; // middle, side, away from the body, front
        internal float Off, Fine, Coarse;
        private readonly Vector3[] _k = new Vector3[15]; private readonly float[] _o = new float[15];
        internal readonly Vector3 A1, A2, A3; internal readonly float Seed;

        internal Break(int seed, Vector3 c, Vector3 y, Vector3 front, float off, float fine, float coarse)
        {
            C = c; Y = y / y.magnitude; Off = off; Fine = fine; Coarse = coarse;
            Vector3 f = front - Y * Vector3.Dot(front, Y); Z = f / f.magnitude; X = Vector3.Cross(Y, Z);
            var r = new System.Random(seed); Seed = (float)r.NextDouble() * 6.28f;
            Vector3 Any() { Vector3 v; do v = new Vector3((float)r.NextDouble() - .5f, (float)r.NextDouble() - .5f, (float)r.NextDouble() - .5f); while (v.magnitude < .1f || v.magnitude > .5f); return v / v.magnitude; }
            for (int i = 0; i < 15; i++) { _k[i] = Any() * (i < 5 ? 38f : i < 10 ? 95f : 230f); _o[i] = (float)r.NextDouble() * 6.28f; }
            A1 = Any() * 54f; A2 = Any() * 49f; A3 = Any() * 88f;
        }

        /// The same break, further into the head. Everything the first one took lies inside it.
        internal Break Deeper(float by) { var b = (Break)MemberwiseClone(); b.Off -= by; return b; }

        internal float Waves(Vector3 p, int layers = 3)
        {
            float s = 0f;
            for (int i = 0; i < layers * 5; i++) s += (i < 5 ? 1f : i < 10 ? .55f : .3f) * .447f * Mathf.Sin(Vector3.Dot(p, _k[i]) + _o[i]);
            return s;
        }

        internal float Height(Vector3 p) { return Vector3.Dot(p - C, Y); }

        /// Above zero is what comes off.
        internal float At(Vector3 p)
        {
            float d = Height(p) - Off + Fine * Waves(p);
            if (Coarse > 0f) d += Coarse * (Mathf.Sin(Vector3.Dot(p, A1) + Seed) * Mathf.Sin(Vector3.Dot(p, A2) + Seed * 1.7f) + .4f * Mathf.Abs(Mathf.Sin(Vector3.Dot(p, A3) + Seed * 2.3f)));
            return d;
        }
    }

    /// The outline of a hole: how far it reaches in every direction, and how high its edge is.
    internal class Outline
    {
        internal const int K = 120;
        internal readonly float[] R = new float[K], H = new float[K];
        internal Vector2 Mid; internal float Mean; internal int Points;

        internal static Outline Of(List<Vector3> rim, Break b, bool centre)
        {
            if (rim.Count < 16) return null;
            var o = new Outline { Points = rim.Count };
            var q = new List<Vector3>(rim.Count * 2);
            for (int i = 0; i + 1 < rim.Count; i += 2)
                for (int t = 0; t <= 4; t++) { Vector3 p = Vector3.Lerp(rim[i], rim[i + 1], t / 4f) - b.C; q.Add(new Vector3(Vector3.Dot(p, b.X), Vector3.Dot(p, b.Y), Vector3.Dot(p, b.Z))); }
            if (centre)
            {
                float x0 = q.Min(p => p.x), x1 = q.Max(p => p.x), z0 = q.Min(p => p.z), z1 = q.Max(p => p.z);
                o.Mid = new Vector2((x0 + x1) / 2f, (z0 + z1) / 2f);
            }
            for (int i = 0; i < K; i++) o.R[i] = -1f;
            foreach (Vector3 p in q)
            {
                float x = p.x - o.Mid.x, z = p.z - o.Mid.y, r = Mathf.Sqrt(x * x + z * z);
                int k = Index(x, z);
                if (r > o.R[k]) { o.R[k] = r; o.H[k] = p.y; }
            }
            int known = o.R.Count(r => r >= 0f);
            if (known < K / 4) return null;
            var R = (float[])o.R.Clone(); var H = (float[])o.H.Clone();
            for (int i = 0; i < K; i++)
            {
                if (R[i] >= 0f) continue;
                int a = 1, c = 1;
                while (R[(i - a + K) % K] < 0f) a++;
                while (R[(i + c) % K] < 0f) c++;
                float t = a / (float)(a + c);
                o.R[i] = Mathf.Lerp(R[(i - a + K) % K], R[(i + c) % K], t); o.H[i] = Mathf.Lerp(H[(i - a + K) % K], H[(i + c) % K], t);
            }
            R = (float[])o.R.Clone();
            var w = new float[9];
            for (int i = 0; i < K; i++)
            {
                for (int k = 0; k < 9; k++) w[k] = R[(i + k - 4 + K) % K];
                Array.Sort(w);
                if (Mathf.Abs(R[i] - w[4]) > .012f) o.R[i] = w[4];
            }
            o.Mean = o.R.Average();
            return o;
        }

        internal static int Index(float x, float z) { float a = Mathf.Atan2(z, x) / (2f * Mathf.PI); if (a < 0f) a += 1f; return Mathf.Clamp((int)(a * K), 0, K - 1); }
        internal float Reach(float x, float z)
        {
            float a = Mathf.Atan2(z, x) / (2f * Mathf.PI); if (a < 0f) a += 1f;
            a = a * K - .5f; int i = Mathf.FloorToInt(a);
            return Mathf.Lerp(R[(i + K) % K], R[(i + 1 + K) % K], a - i);
        }
    }

    internal static class Cutter
    {
        internal class Result { internal Flat Model; internal readonly List<Vector3> Rim = new List<Vector3>(); internal Shell Cap, Band, Face; internal Outline Edge; internal bool Changed; }

        /// Cuts a model along the break and keeps one side. Runs on another thread.
        /// toLocal: from the model to the space of the break. able: how much each point belongs to the part that can come off, null = all of it.
        internal static Result Cut(Flat src, Matrix4x4 toLocal, Break b, HashSet<int> able, bool keepLoose, bool ragged, bool head, Grimace face = null, bool bend = false)
        {
            var o = new Result { Model = src };
            Flat f = src; bool bent = bend && face != null; if (bent) { f = src.Copy(); face.Bend(f, toLocal); }
            List<Vector3> P = Shelf<Vector3>.Take(f.V.Count + 400); List<float> D = Shelf<float>.Take(f.V.Count + 400), E = Shelf<float>.Take(f.V.Count + 400);
            void Measure()
            {
                for (int i = P.Count; i < f.V.Count; i++)
                {
                    Vector3 p = toLocal.MultiplyPoint3x4(f.V[i]);
                    float e = able == null ? 1f : f.Share(i, able), d = b.At(p);
                    if (able != null) d = Mathf.Min(d, (e - .35f) * .1f);
                    P.Add(p); D.Add(d); E.Add(e);
                }
            }
            Measure();
            void Done() { Shelf<Vector3>.Back(P); Shelf<float>.Back(D); Shelf<float>.Back(E); }
            bool hit = false; foreach (float d in D) if (d >= 0f) { hit = true; break; }
            if (!hit && !keepLoose) { Done(); return o; } // nothing to cut here, so nothing is copied either
            if (!bent) f = src.Copy();
            if (!hit) { foreach (List<int> x in f.F) x.Clear(); f.Tidy(); o.Model = f; o.Changed = true; Done(); return o; }

            // Smaller triangles near the break, or it can not be ragged.
            if (ragged)
                for (int pass = 0; pass < 2; pass++)
                {
                    float near = head ? (pass == 0 ? .065f : .03f) : .02f, longest = head ? (pass == 0 ? .006f : .0045f) : .008f;
                    longest *= longest;
                    var mid = new Dictionary<long, int>();
                    int Half(int i, int j) { long k = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i; if (!mid.TryGetValue(k, out int m)) mid[k] = m = f.Middle(i, j, .5f); return m; }
                    for (int s = 0; s < f.F.Length; s++)
                    {
                        List<int> t = f.F[s], n = Shelf<int>.Take(t.Count + 600);
                        for (int i = 0; i < t.Count; i += 3)
                        {
                            int x = t[i], y = t[i + 1], z = t[i + 2];
                            bool close = Mathf.Abs(D[x]) < near || Mathf.Abs(D[y]) < near || Mathf.Abs(D[z]) < near || (D[x] >= 0f) != (D[y] >= 0f) || (D[x] >= 0f) != (D[z] >= 0f);
                            if (!close || Mathf.Max((P[x] - P[y]).sqrMagnitude, Mathf.Max((P[y] - P[z]).sqrMagnitude, (P[z] - P[x]).sqrMagnitude)) < longest) { n.Add(x); n.Add(y); n.Add(z); continue; }
                            int xy = Half(x, y), yz = Half(y, z), zx = Half(z, x);
                            n.Add(x); n.Add(xy); n.Add(zx); n.Add(xy); n.Add(y); n.Add(yz); n.Add(zx); n.Add(yz); n.Add(z); n.Add(xy); n.Add(yz); n.Add(zx);
                        }
                        f.F[s] = n; Shelf<int>.Back(t);
                    }
                    Measure();
                }

            var far = head ? OneHole(f, P, D) : null;
            if (keepLoose) for (int i = 0; i < D.Count; i++) D[i] = D[i] == 0f ? -.00001f : -D[i];
            Clip(f, P, D, E, far, o.Rim);

            if (head)
            {
                o.Edge = Outline.Of(o.Rim, b, false);
                if (o.Edge != null)
                {
                    o.Cap = Inside(o.Edge, b);
                    Clear(f, P, o.Edge, b, toLocal);
                    o.Band = Raw(f, P, D, far, toLocal, b);
                    if (face != null) o.Face = face.Dress(f, P, toLocal, b);
                }
            }
            f.Tidy();
            o.Model = f; o.Changed = true; Done();
            return o;
        }

        /// An uneven break can nick a nose or an ear on the way. Only the biggest hole stays. Gives back how far every point is from it.
        private static List<float> OneHole(Flat f, List<Vector3> P, List<float> D)
        {
            var weld = new Dictionary<long, int>(); var id = new int[P.Count]; var up = new List<int>();
            for (int i = 0; i < P.Count; i++) { long k = Shell.Key(P[i]); if (!weld.TryGetValue(k, out int w)) { weld[k] = w = up.Count; up.Add(w); } id[i] = w; }
            int Root(int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }
            // Loose parts first: eyes and teeth are separate from the skin. Small ones that the cut touches go completely, big ones are cut like the rest.
            foreach (List<int> t in f.F)
                for (int i = 0; i < t.Count; i++) up[Root(id[t[i]])] = Root(id[t[i % 3 == 2 ? i - 2 : i + 1]]);
            var count = new Dictionary<int, int>(); var low = new Dictionary<int, Vector3>(); var high = new Dictionary<int, Vector3>(); var top = new Dictionary<int, float>(); var part = new int[P.Count];
            for (int i = 0; i < P.Count; i++)
            {
                int q = part[i] = Root(id[i]);
                if (!count.TryGetValue(q, out int c)) { count[q] = 1; low[q] = high[q] = P[i]; top[q] = D[i]; continue; }
                count[q] = c + 1; low[q] = Vector3.Min(low[q], P[i]); high[q] = Vector3.Max(high[q], P[i]); top[q] = Mathf.Max(top[q], D[i]);
            }
            int skin = count.OrderByDescending(x => x.Value).First().Key;
            for (int i = 0; i < P.Count; i++) if (part[i] != skin && (high[part[i]] - low[part[i]]).magnitude < .085f && top[part[i]] > -.014f) D[i] = .05f;
            for (int i = 0; i < up.Count; i++) up[i] = i;
            foreach (List<int> t in f.F)
                for (int i = 0; i < t.Count; i++) { int a = t[i], b = t[i % 3 == 2 ? i - 2 : i + 1]; if (D[a] >= 0f && D[b] >= 0f) up[Root(id[a])] = Root(id[b]); }
            var size = new Dictionary<int, int>();
            for (int i = 0; i < P.Count; i++) if (D[i] >= 0f) { int r = Root(id[i]); size.TryGetValue(r, out int n); size[r] = n + 1; }
            if (size.Count == 0) return null;
            var own = new HashSet<int>(); for (int i = 0; i < P.Count; i++) if (part[i] == skin && D[i] >= 0f) own.Add(Root(id[i]));
            int big = size.OrderByDescending(x => own.Contains(x.Key) ? x.Value + 1000000 : x.Value).First().Key;
            var hole = new List<Vector3>(); var stray = new List<int>();
            for (int i = 0; i < P.Count; i++) if (D[i] >= 0f) { if (Root(id[i]) == big) { if (D[i] < .012f) hole.Add(P[i]); } else if (part[i] == skin) stray.Add(i); }
            foreach (int i in stray) D[i] = -.0005f;
            var far = new List<float>(P.Count);
            for (int i = 0; i < P.Count; i++) far.Add(0f);
            if (stray.Count > 0)
                for (int i = 0; i < P.Count; i++)
                {
                    if (D[i] < -.06f || D[i] >= 0f) continue;
                    float best = 1f;
                    foreach (Vector3 h in hole) best = Mathf.Min(best, (h - P[i]).sqrMagnitude);
                    far[i] = Mathf.Max(0f, Mathf.Sqrt(best) - .004f);
                }
            return far;
        }

        internal static void Clip(Flat f, List<Vector3> P, List<float> D, List<float> E, List<float> far, List<Vector3> rim)
        {
            var made = new Dictionary<long, int>();
            int Edge(int i, int j)
            {
                if (i > j) { int s = i; i = j; j = s; }
                long k = ((long)i << 32) | (uint)j;
                if (made.TryGetValue(k, out int m)) return m;
                float t = D[i] / (D[i] - D[j]);
                m = f.Middle(i, j, t);
                P.Add(Vector3.Lerp(P[i], P[j], t)); D.Add(0f); E.Add(Mathf.Lerp(E[i], E[j], t)); if (far != null) far.Add(Mathf.Lerp(far[i], far[j], t));
                return made[k] = m;
            }
            for (int s = 0; s < f.F.Length; s++)
            {
                List<int> t = f.F[s]; List<int> n = Shelf<int>.Take(t.Count + 64);
                for (int i = 0; i < t.Count; i += 3)
                {
                    int off = (D[t[i]] >= 0f ? 1 : 0) + (D[t[i + 1]] >= 0f ? 1 : 0) + (D[t[i + 2]] >= 0f ? 1 : 0);
                    if (off == 3) continue;
                    if (off == 0) { n.Add(t[i]); n.Add(t[i + 1]); n.Add(t[i + 2]); continue; }
                    int one = 0;
                    for (int k = 0; k < 3; k++) if (D[t[i + k]] >= 0f == (off == 1)) one = k;
                    int a = t[i + one], b = t[i + (one + 1) % 3], c = t[i + (one + 2) % 3], x = Edge(a, b), y = Edge(a, c);
                    if (off == 1) { n.Add(x); n.Add(b); n.Add(c); n.Add(x); n.Add(c); n.Add(y); } else { n.Add(a); n.Add(x); n.Add(y); }
                    rim.Add(P[x]); rim.Add(P[y]);
                }
                f.F[s] = n; Shelf<int>.Back(t);
            }
        }

        /// The mouth and the eye sockets are bags inside the head. What would stick through the wound goes.
        private static void Clear(Flat f, List<Vector3> P, Outline o, Break b, Matrix4x4 toLocal)
        {
            float mean = o.H.Average();
            bool Inner(int i)
            {
                Vector3 q = P[i] - b.C; float x = Vector3.Dot(q, b.X), z = Vector3.Dot(q, b.Z), k = Mathf.Sqrt(x * x + z * z) / o.Reach(x, z);
                if (k >= .86f) return false;
                // Skin on the outside looks outward. Only what looks inward is one of those bags.
                Vector3 n = toLocal.MultiplyVector(f.N[i]); float len = Mathf.Sqrt(x * x + z * z) * n.magnitude;
                if (len > 1e-6f && (Vector3.Dot(n, b.X) * x + Vector3.Dot(n, b.Z) * z) / len > .1f) return false;
                return Vector3.Dot(q, b.Y) > o.H[Outline.Index(x, z)] * k * k + mean * (1f - k * k) - .028f;
            }
            foreach (List<int> t in f.F)
            {
                int w = 0;
                for (int i = 0; i < t.Count; i += 3) if (!Inner(t[i]) && !Inner(t[i + 1]) && !Inner(t[i + 2])) { t[w++] = t[i]; t[w++] = t[i + 1]; t[w++] = t[i + 2]; }
                t.RemoveRange(w, t.Count - w);
            }
        }

        /// Torn skin and running blood: a thin layer on the skin next to the hole, with its own ragged edge.
        private static Shell Raw(Flat f, List<Vector3> P, List<float> D, List<float> far, Matrix4x4 toLocal, Break b)
        {
            var o = new Shell(); var g = new Flat { F = new[] { new List<int>() } }; var p = new List<Vector3>(); var d = new List<float>(); var e = new List<float>(); var deep = new List<float>(); var map = new Dictionary<int, int>();
            float wide = b.Seed;
            foreach (List<int> t in f.F)
                for (int i = 0; i < t.Count; i += 3)
                {
                    if (D[t[i]] < -.06f && D[t[i + 1]] < -.06f && D[t[i + 2]] < -.06f) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int j = t[i + k];
                        if (!map.TryGetValue(j, out int m))
                        {
                            map[j] = m = g.V.Count;
                            g.V.Add(P[j]); g.N.Add(toLocal.MultiplyVector(f.N[j]).normalized); g.T.Add(Vector4.zero); g.U.Add(Vector2.zero); g.W.Add(default(BoneWeight));
                            Vector3 q = P[j] - b.C; float a = Mathf.Atan2(Vector3.Dot(q, b.Z), Vector3.Dot(q, b.X));
                            float run = Mathf.Clamp(Mathf.Sin(a * 17f + wide) + .8f * Mathf.Sin(a * 29f + 2f * wide) + .7f * Mathf.Sin(a * 47f + 3f * wide) - .8f, 0f, 1.4f);
                            float depth = Mathf.Min(D[j], -far[j]), w = .0025f + .005f * Mathf.Clamp(b.Waves(P[j] * 1.3f, 2) + .35f, 0f, 2.2f) + .046f * run * Mathf.Clamp(1f - Vector3.Dot(g.N[m], b.Y), .2f, 1.2f);
                            p.Add(P[j]); d.Add(-depth - w); e.Add(1f); deep.Add(-depth);
                        }
                        g.F[0].Add(m);
                    }
                }
            Clip(g, p, d, e, deep, new List<Vector3>());
            var used = new Dictionary<int, int>();
            foreach (int j in g.F[0])
            {
                if (!used.TryGetValue(j, out int m))
                {
                    Vector3 q = p[j] - b.C; float a = Mathf.Atan2(Vector3.Dot(q, b.Z), Vector3.Dot(q, b.X)) / (2f * Mathf.PI);
                    used[j] = m = o.Add(p[j] + g.N[j] * (.0011f * Mathf.Clamp(1f - (deep[j] - .006f) / .02f, .45f, 1f)), new Vector2(a * 3f, 1f - (790f + Mathf.Clamp01(deep[j] / .06f) * 150f) / 1024f));
                    o.N.Add(g.N[j]);
                }
                o.F.Add(m);
            }
            return o;
        }

        internal static byte[] Folds; // height of the brain folds, 192 x 192
        private static readonly float[,] Rings =
        {
            { .965f, -.016f }, { .99f, -.004f }, { 1.004f, .0008f }, { .985f, .0006f }, { .955f, -.0028f }, { .922f, -.0032f }
        };

        /// What is inside a head: torn edge, broken skull, brain. Built to fit the hole.
        private static Shell Inside(Outline o, Break b)
        {
            const int K = Outline.K;
            var s = new Shell(); var g = new System.Random((int)(b.Seed * 10000f)); float Rnd(float x, float y) { return x + (y - x) * (float)g.NextDouble(); }
            var c = new float[K]; var n = new float[K]; var bone = new float[K]; var raw = new float[K];
            float p1 = Rnd(0f, 6.28f), p2 = Rnd(0f, 6.28f), p3 = Rnd(0f, 6.28f), mean = o.H.Average();
            for (int i = 0; i < K; i++) raw[i] = Rnd(0f, 1f);
            for (int i = 0; i < K; i++)
            {
                float a = (i + .5f) / K * 2f * Mathf.PI; c[i] = Mathf.Cos(a); n[i] = Mathf.Sin(a);
                float shard = .5f * raw[i] + .25f * raw[(i + 1) % K] + .25f * raw[(i + K - 1) % K], big = Mathf.Clamp(Mathf.Sin(a * 2f + p1) + .6f * Mathf.Sin(a * 5f + p2) + .5f * Mathf.Sin(a * 11f + p3), -1f, 1.4f);
                bone[i] = -.0025f + .0125f * Mathf.Clamp(big * .7f + shard * .8f, 0f, 1.5f); // the skull stands high in places and is gone in others
            }
            var rows = new List<int[]>();
            Vector3 Spot(float f, int i, float h) { return b.C + (b.X * c[i] + b.Z * n[i]) * (o.R[i] * f) + b.Y * h; }
            void Row(float f, Func<int, float> h)
            {
                var r = new int[K + 1]; float q = Mathf.Min(f, 1f) * .488f;
                for (int j = 0; j <= K; j++) { int i = j % K; r[j] = s.Add(Spot(f, i, h(i)), new Vector2((.5f + c[i] * q) * .75f, 1f - (.5f + n[i] * q) * .75f)); }
                rows.Add(r);
            }
            for (int k = 0; k < 6; k++) { float y = Rings[k, 1]; Row(Rings[k, 0], i => o.H[i] + y); }
            Row(.915f, i => o.H[i] + bone[i]); Row(.885f, i => o.H[i] + bone[i] * .95f); Row(.862f, i => o.H[i] + bone[i] * .8f); Row(.845f, i => o.H[i] - .006f);
            foreach (float f in new[] { .82f, .78f, .73f, .68f, .62f, .56f, .5f, .44f, .38f, .32f, .26f, .2f, .13f, .06f })
                Row(f, i =>
                {
                    Vector3 x = Spot(f, i, 0f); float e = Mathf.Clamp01((.84f - f) / .16f), fold = .5f;
                    if (Folds != null) fold = Folds[Mathf.Clamp((int)((.5f + n[i] * f * .488f) * 192f), 0, 191) * 192 + Mathf.Clamp((int)((.5f + c[i] * f * .488f) * 192f), 0, 191)] / 255f;
                    return o.H[i] * f * f + mean * (1f - f * f) - .006f - .009f * e + e * (.006f * (fold - .5f) * 2f + .013f * Mathf.Sin(Vector3.Dot(x, b.A1) * 1.9f + p1) * Mathf.Sin(Vector3.Dot(x, b.A2) * 1.9f + p2) + .004f * b.Waves(x) + .003f);
                });
            float low = rows[rows.Count - 1].Take(K).Average(i => Vector3.Dot(s.V[i] - b.C, b.Y));
            int mid = s.Add(b.C + b.Y * low, new Vector2(.375f, .625f));
            for (int r = 0; r + 1 < rows.Count; r++)
                for (int j = 0; j < K; j++) { int a = rows[r][j], a2 = rows[r][j + 1], d = rows[r + 1][j], d2 = rows[r + 1][j + 1]; s.Tri(a, d2, d); s.Tri(a, a2, d2); }
            int[] last = rows[rows.Count - 1];
            for (int j = 0; j < K; j++) s.Tri(last[j], last[j + 1], mid);
            if (Vector3.Dot(Vector3.Cross(s.V[last[1]] - s.V[last[0]], s.V[mid] - s.V[last[0]]), b.Y) < 0f)
                for (int i = 0; i < s.F.Count; i += 3) { int t = s.F[i + 1]; s.F[i + 1] = s.F[i + 2]; s.F[i + 2] = t; }
            // strips of scalp and meat over the edge
            for (int k = 0; k < 9; k++)
            {
                int i = g.Next(K); Vector3 st = b.X * c[i] + b.Z * n[i], sd = b.Z * c[i] - b.X * n[i], p = Spot(Rnd(.93f, 1f), i, o.H[i] + .001f);
                float w = Rnd(.01f, .022f), len = Rnd(.007f, .017f), el = Rnd(-.1f, .35f), bend = Rnd(1.3f, 2.2f), tw = Rnd(-.7f, .7f), u0 = Rnd(0f, .9f); int prev = -1;
                for (int q = 0; q <= 6; q++)
                {
                    float t = q / 6f, a = el - bend * t; Vector3 dr = st * Mathf.Cos(a) + b.Y * Mathf.Sin(a) + sd * (tw * t * .6f); dr /= dr.magnitude;
                    if (q > 0) p += dr * (len / 6f);
                    float half = w * (1f - .4f * t) * Rnd(.8f, 1.15f) * (q < 6 ? .5f : .2f), th = .0012f * (1f - t) + .0004f, v = 1f - (790f + t * 160f) / 1024f;
                    Vector3 un = Vector3.Cross(sd, dr);
                    int now = s.Add(p + sd * half, new Vector2(u0, v)); s.Add(p + un * th, new Vector2(u0 + .02f, v)); s.Add(p - sd * half, new Vector2(u0 + .04f, v)); s.Add(p - un * th, new Vector2(u0 + .02f, v));
                    if (prev >= 0)
                        for (int z = 0; z < 4; z++)
                        {
                            int z2 = (z + 1) % 4, a1 = prev + z, a2 = prev + z2, b1 = now + z, b2 = now + z2;
                            Vector3 face = Vector3.Cross(s.V[a2] - s.V[a1], s.V[b2] - s.V[a1]), away = (s.V[a1] + s.V[b2]) * .5f - p;
                            if (Vector3.Dot(face, away) >= 0f) { s.Tri(a1, a2, b2); s.Tri(a1, b2, b1); } else { s.Tri(a1, b2, a2); s.Tri(a1, b1, b2); }
                        }
                    prev = now;
                }
            }
            s.Smooth();
            return s;
        }
    }

    /// What a shot through the head does to the rest of the face: jaw hanging, eyes gone their own ways, one side sagging, blood out of nose and mouth.
    /// The game's heads have no face bones, so the points themselves are moved. All heads share one size and place, which is why fixed spots work.
    internal class Grimace
    {
        internal static readonly Vector3 M = new Vector3(-.0738f, .0258f, 0f), X = new Vector3(0f, 0f, -1f), Y = Vector3.left, Z = Vector3.up; // the head bone's middle, right, up, front
        private const float Seam = -.0875f; // where the lips meet
        private readonly float _jaw, _skew, _twist, _sag; private readonly float[] _roll = new float[2], _yaw = new float[2], _lid = new float[2]; private readonly int _side; private readonly int _seed;
        private readonly List<float[]> _runs = new List<float[]>(); private bool _open;

        internal Grimace(int seed, Vector3 toWound)
        {
            var r = new System.Random(seed); float R(float a, float b) { return a + (b - a) * (float)r.NextDouble(); }
            _seed = seed; float w = Vector3.Dot(toWound, X); _side = Mathf.Abs(w) < .15f ? (r.Next(2) == 0 ? -1 : 1) : w > 0f ? 1 : -1;
            _jaw = R(11f, 19f) * Mathf.Deg2Rad; _skew = R(.002f, .007f) * _side; _twist = R(.02f, .09f) * _side; _sag = R(.003f, .0065f);
            for (int k = 0; k < 2; k++)
            {
                bool hurt = (k == 1 ? 1 : -1) == _side;
                _roll[k] = (hurt ? R(16f, 30f) : R(4f, 22f)) * Mathf.Deg2Rad; _yaw[k] = R(2f, 14f) * (k == 1 ? 1f : -1f) * Mathf.Deg2Rad;
                _lid[k] = hurt ? R(-.0015f, .002f) : R(.002f, .0055f); // one wide open, the other half shut
            }
            // x, y, length, width, wobble
            _runs.Add(new[] { R(.006f, .009f), -.066f, R(.022f, .05f), R(.0022f, .0036f), R(0f, 6f) });
            if (R(0f, 1f) < .6f) _runs.Add(new[] { R(-.009f, -.006f), -.066f, R(.016f, .035f), R(.0018f, .003f), R(0f, 6f) });
            _runs.Add(new[] { _side * R(.014f, .021f), -.092f, R(.03f, .06f), R(.0028f, .0048f), R(0f, 6f) });
            if (R(0f, 1f) < .55f) _runs.Add(new[] { _side * -R(.002f, .016f), -.094f, R(.02f, .04f), R(.002f, .0035f), R(0f, 6f) });
            _runs.Add(new[] { _side * R(.022f, .034f), -.024f, R(.03f, .065f), R(.0018f, .0032f), R(0f, 6f) });
        }

        private static float Smooth(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }
        private static Vector3 In(Vector3 p) { p -= M; return new Vector3(Vector3.Dot(p, X), Vector3.Dot(p, Y), Vector3.Dot(p, Z)); }
        private static Vector3 Dir(Vector3 p) { return new Vector3(Vector3.Dot(p, X), Vector3.Dot(p, Y), Vector3.Dot(p, Z)); }
        private static Vector3 Out(Vector3 q) { return M + X * q.x + Y * q.y + Z * q.z; }
        private static Vector3 Pitch(Vector3 v, float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector3(v.x, v.y * c - v.z * s, v.y * s + v.z * c); }
        private static Vector3 Turn(Vector3 v, float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector3(v.x * c + v.z * s, v.y, v.z * c - v.x * s); }

        private Vector3 Jaw(Vector3 q, float w)
        {
            if (w <= 0f) return q;
            var hinge = new Vector3(0f, -.062f, .012f);
            return hinge + Turn(Pitch(q - hinge, _jaw * w), _twist * w) + new Vector3(_skew * w, 0f, 0f);
        }

        /// How far every point around the mouth is from the start points, walking along the skin.
        private static float[] Walk(Flat f, int[] id, int count, Vector3[] q, Func<Vector3, bool> start)
        {
            var d = new float[count]; var at = new Vector3[count]; for (int i = 0; i < count; i++) d[i] = 9f;
            for (int i = 0; i < q.Length; i++) at[id[i]] = q[i];
            bool Near(Vector3 v) { return Mathf.Abs(v.x) < .055f && Mathf.Abs(v.y - Seam) < .034f && v.z > .03f; }
            var a = new List<int>(); var b = new List<int>(); var l = new List<float>();
            foreach (List<int> t in f.F)
                for (int i = 0; i < t.Count; i++)
                {
                    int x = id[t[i]], y = id[t[i % 3 == 2 ? i - 2 : i + 1]];
                    if (x == y || !Near(at[x]) || !Near(at[y])) continue;
                    a.Add(x); b.Add(y); l.Add((at[x] - at[y]).magnitude);
                }
            for (int i = 0; i < count; i++) if (Near(at[i]) && start(at[i])) d[i] = 0f;
            for (int round = 0; round < 80; round++)
            {
                bool any = false;
                for (int e = 0; e < a.Count; e++)
                {
                    float x = d[a[e]], y = d[b[e]], w = l[e];
                    if (x + w < y - 1e-6f) { d[b[e]] = x + w; any = true; } else if (y + w < x - 1e-6f) { d[a[e]] = y + w; any = true; }
                }
                if (!any) break;
            }
            return d;
        }

        internal void Bend(Flat f, Matrix4x4 to)
        {
            int n = f.V.Count; var q = new Vector3[n]; var m = new Vector3[n];
            for (int i = 0; i < n; i++) { q[i] = In(to.MultiplyPoint3x4(f.V[i])); m[i] = Dir(to.MultiplyVector(f.N[i])); }
            // the eyes are loose parts
            var weld = new Dictionary<long, int>(); var id = new int[n]; var up = new List<int>();
            for (int i = 0; i < n; i++) { long k = Shell.Key(f.V[i]); if (!weld.TryGetValue(k, out int w)) { weld[k] = w = up.Count; up.Add(w); } id[i] = w; }
            int Root(int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }
            foreach (List<int> t in f.F) for (int i = 0; i < t.Count; i++) up[Root(id[t[i]])] = Root(id[t[i % 3 == 2 ? i - 2 : i + 1]]);
            var low = new Dictionary<int, Vector3>(); var high = new Dictionary<int, Vector3>();
            for (int i = 0; i < n; i++) { int k = Root(id[i]); if (!low.ContainsKey(k)) low[k] = high[k] = q[i]; else { low[k] = Vector3.Min(low[k], q[i]); high[k] = Vector3.Max(high[k], q[i]); } }
            var eye = new int[n];
            for (int i = 0; i < n; i++) { int k = Root(id[i]); Vector3 mid = (low[k] + high[k]) * .5f; eye[i] = (high[k] - low[k]).magnitude < .05f && Mathf.Abs(Mathf.Abs(mid.x) - .032f) < .012f && Mathf.Abs(mid.y + .015f) < .015f ? (mid.x > 0f ? 2 : 1) : 0; }
            int bag = 0;
            for (int i = 0; i < n; i++) if (eye[i] == 0 && Mathf.Abs(q[i].y - Seam) < .008f && Mathf.Abs(q[i].x) < .03f && q[i].z > .075f && m[i].z < -.1f) bag++;
            bool open = bag >= 6; if (open) _open = true;

            float[] nose = Walk(f, id, up.Count, q, v => v.y > Seam + .024f), chin = Walk(f, id, up.Count, q, v => v.y < Seam - .024f);
            var moved = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = q[i];
                if (eye[i] > 0)
                {
                    int k = eye[i] - 1; int part = Root(id[i]); Vector3 mid = (low[part] + high[part]) * .5f; mid.z = high[part].z - .0135f;
                    if (high[part].y - low[part].y > .015f) p = mid + Turn(Pitch(p - mid, -_roll[k]), _yaw[k]);
                    if ((k == 1 ? 1 : -1) == _side) p.z += .0022f;
                    moved[i] = p; continue;
                }
                // lower face
                float side = Mathf.Abs(p.x), soft = Mathf.Lerp(.0008f, .02f, Smooth(.018f, .036f, side)), jaw = Smooth(-soft, soft, Seam - p.y);
                // Between nose and chin height says little, the lips touch. Which way along the skin is shorter says everything.
                float up2 = nose[id[i]], down = chin[id[i]];
                if (up2 < 1f && down < 1f) { float s2 = Mathf.Lerp(.004f, .018f, Smooth(.016f, .034f, side)); jaw = Mathf.Lerp(Smooth(-s2, s2, (up2 - down) * .5f), jaw, Smooth(.034f, .046f, side)); }
                jaw *= Smooth(-.012f, .045f, p.z) * Smooth(-.172f, -.140f, p.y + Mathf.Max(0f, p.z - .06f) * .8f);
                if (!open) jaw *= .22f;
                Vector3 d = Jaw(p, jaw);
                // one side gives way
                float hurt = Smooth(-.012f, .05f, p.x * _side) * Smooth(-.02f, .05f, p.z);
                d.y -= _sag * hurt * Smooth(-.13f, -.03f, p.y); d.z -= _sag * .5f * hurt * Smooth(-.09f, -.05f, p.y);
                // lids and brows
                for (int k = 0; k < 2; k++)
                {
                    float ex = (p.x - (k == 1 ? .032f : -.032f)) / .017f, ey = (p.y + .009f) / .0075f, g = Mathf.Exp(-(ex * ex + ey * ey)) * Smooth(.04f, .07f, p.z);
                    d.y -= _lid[k] * 1.5f * g; d.z += Mathf.Max(0f, _lid[k]) * .45f * g;
                    float bx = (p.x - (k == 1 ? .02f : -.02f)) / .02f, by = (p.y - .012f) / .012f; d.y += .0032f * Mathf.Exp(-(bx * bx + by * by)) * Smooth(.04f, .07f, p.z); // inner brows up
                }
                moved[i] = d;
            }

            // back into the model, and new normals where something moved
            var c0 = new Vector3(to.m00, to.m10, to.m20); var c1 = new Vector3(to.m01, to.m11, to.m21); var c2 = new Vector3(to.m02, to.m12, to.m22); var at = new Vector3(to.m03, to.m13, to.m23); float s = Vector3.Dot(c0, c0);
            Vector3 Back(Vector3 v) { return new Vector3(Vector3.Dot(v, c0), Vector3.Dot(v, c1), Vector3.Dot(v, c2)) / s; }
            var sum = new Vector3[up.Count]; var old = new Vector3[up.Count];
            foreach (List<int> t in f.F)
                for (int i = 0; i < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2]; Vector3 x = Vector3.Cross(moved[b] - moved[a], moved[c] - moved[a]), y = Vector3.Cross(q[b] - q[a], q[c] - q[a]);
                    sum[id[a]] += x; sum[id[b]] += x; sum[id[c]] += x; old[id[a]] += y; old[id[b]] += y; old[id[c]] += y;
                }
            for (int i = 0; i < n; i++)
            {
                f.V[i] = Back(Out(moved[i]) - at);
                Vector3 a = old[id[i]], b = sum[id[i]];
                if (a.magnitude < 1e-12f || b.magnitude < 1e-12f) continue;
                // the artist's normal keeps its detail and only turns along with the surface
                Vector3 k = m[i] + (b / b.magnitude - a / a.magnitude); if (k.magnitude > .1f) f.N[i] = Back(X * k.x + Y * k.y + Z * k.z).normalized;
            }
        }

        private float Blood(Vector3 q, Break b, Vector3 p)
        {
            if (q.z < .02f) return -1f;
            float best = -1f;
            foreach (float[] r in _runs)
            {
                float y = r[1]; if (_open && y < -.09f) y -= .018f * Mathf.Clamp01(_jaw / .33f);
                float t = (y - q.y) / r[2]; if (t < -.2f || t > 1.1f) continue;
                float x = r[0] + (_open && r[1] < -.09f ? _skew : 0f) + .0017f * Mathf.Sin(t * 3.2f + r[4]) + .0004f * Mathf.Sin(t * 11f + r[4]), w = r[3] * (1.15f - .5f * t + (t > .85f ? .35f : 0f)) * (1f + .25f * Mathf.Sin(t * 23f + r[4]));
                w *= Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Clamp01((t - .8f) / .3f), 2f))) * Mathf.Clamp01((t + .2f) / .2f);
                best = Mathf.Max(best, w - Mathf.Abs(q.x - x));
            }
            // spatter, thicker towards the wound
            float near = Mathf.Clamp01(1f + b.At(p) / .10f);
            best = Mathf.Max(best, .0042f * (b.Waves(p * 2.1f) - 2.05f + near * .75f));
            return best;
        }

        /// Blood on the skin and, when the jaw hangs, the inside of the mouth.
        internal Shell Dress(Flat f, List<Vector3> P, Matrix4x4 to, Break b)
        {
            var o = new Shell(); var g = new Flat { F = new[] { new List<int>() } }; var p = new List<Vector3>(); var d = new List<float>(); var map = new Dictionary<int, int>();
            foreach (List<int> t in f.F)
                for (int i = 0; i < t.Count; i += 3)
                {
                    bool any = false;
                    for (int k = 0; k < 3 && !any; k++) any = Blood(In(P[t[i + k]]), b, P[t[i + k]]) > -.007f;
                    if (!any) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int j = t[i + k];
                        if (!map.TryGetValue(j, out int m)) { map[j] = m = g.V.Count; g.V.Add(P[j]); g.N.Add(to.MultiplyVector(f.N[j]).normalized); g.T.Add(Vector4.zero); g.U.Add(Vector2.zero); g.W.Add(default(BoneWeight)); }
                        g.F[0].Add(m);
                    }
                }
            for (int pass = 0; pass < 3; pass++)
            {
                var half = new Dictionary<long, int>(); var n = new List<int>();
                int Half(int i, int j) { long k = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i; if (!half.TryGetValue(k, out int m)) half[k] = m = g.Middle(i, j, .5f); return m; }
                List<int> t = g.F[0];
                for (int i = 0; i < t.Count; i += 3)
                {
                    int x = t[i], y = t[i + 1], z = t[i + 2]; float longest = Mathf.Max((g.V[x] - g.V[y]).magnitude, Mathf.Max((g.V[y] - g.V[z]).magnitude, (g.V[z] - g.V[x]).magnitude));
                    if (longest < .0022f) { n.Add(x); n.Add(y); n.Add(z); continue; }
                    int xy = Half(x, y), yz = Half(y, z), zx = Half(z, x); n.AddRange(new[] { x, xy, zx, xy, y, yz, zx, yz, z, xy, yz, zx });
                }
                g.F[0] = n;
            }
            var e = new List<float>();
            for (int i = 0; i < g.V.Count; i++) { p.Add(g.V[i]); d.Add(-Blood(In(g.V[i]), b, g.V[i])); e.Add(1f); }
            Cutter.Clip(g, p, d, e, null, new List<Vector3>());
            var used = new Dictionary<int, int>();
            foreach (int j in g.F[0])
            {
                if (!used.TryGetValue(j, out int m)) { Vector3 q = In(p[j]); used[j] = m = o.Add(p[j] + g.N[j] * .0008f, new Vector2(.86f + q.x * .6f, .62f + q.y * .8f)); o.N.Add(g.N[j]); }
                o.F.Add(m);
            }
            if (_open && b.At(Out(new Vector3(0f, Seam, .09f))) < -.012f) Mouth(o);
            return o;
        }

        private void Mouth(Shell o)
        {
            var s = new Shell(); var r = new System.Random(_seed + 5); float R(float a, float b) { return a + (b - a) * (float)r.NextDouble(); }
            // a dark pocket behind the lips
            const int A = 14, B = 7; float gap = Mathf.Sin(_jaw) * .1f;
            for (int y = 0; y <= B; y++)
                for (int x = 0; x <= A; x++)
                {
                    float a = x % A / (float)A * 2f * Mathf.PI, t = y / (float)B, w = Mathf.Cos(t * 1.5708f);
                    var q = new Vector3(Mathf.Cos(a) * .030f * w + _skew * .4f, Seam - gap * .5f + Mathf.Sin(a) * (.012f + gap * .5f) * w, .098f - .06f * Mathf.Sin(t * 1.5708f) - 14f * Mathf.Pow(Mathf.Cos(a) * .030f * w, 2f));
                    s.Add(q, new Vector2(.87f + .05f * Mathf.Cos(a) * w, .419f + .02f * Mathf.Sin(a) * w));
                }
            for (int y = 0; y < B; y++) for (int x = 0; x < A; x++) { int i = y * (A + 1) + x; s.Tri(i, i + 1, i + A + 1); s.Tri(i + 1, i + A + 2, i + A + 1); }
            Vector3 face = Vector3.Cross(s.V[s.F[1]] - s.V[s.F[0]], s.V[s.F[2]] - s.V[s.F[0]]), inward = new Vector3(_skew * .4f, Seam - gap * .5f, .07f) - s.V[s.F[0]];
            if (Vector3.Dot(face, inward) < 0f) for (int i = 0; i < s.F.Count; i += 3) { int t = s.F[i + 1]; s.F[i + 1] = s.F[i + 2]; s.F[i + 2] = t; }
            // tongue
            Blob(s, Jaw(new Vector3(R(-.003f, .003f), Seam - .012f, .080f), 1f), new Vector3(.014f, .006f, .021f), new Vector2(.18f, .55f), .03f, 0f);
            // teeth: the upper row stays, the lower one hangs with the jaw. A few are gone.
            for (int row = 0; row < 2; row++)
            {
                int n = row == 0 ? 10 : 10; float step = row == 0 ? .0062f : .0054f;
                for (int i = 0; i < n; i++)
                {
                    if (R(0f, 1f) < (row == 0 ? .10f : .16f)) continue;
                    float x = (i - (n - 1) * .5f) * step, z = (row == 0 ? .1055f : .1035f) - 26f * x * x, h = row == 0 ? (Mathf.Abs(x) < .007f ? .0052f : .0044f) : .0040f;
                    var q = new Vector3(x, Seam + (row == 0 ? -.0012f : .0012f), z); if (row == 1) q = Jaw(q, 1f);
                    Blob(s, q, new Vector3(step * .49f, h, .0030f), new Vector2(R(.82f, .94f), .316f), .03f, Mathf.Atan2(-52f * x, 1f) + R(-.08f, .08f));
                }
            }
            s.Smooth();
            int at = o.V.Count;
            for (int i = 0; i < s.V.Count; i++) { o.V.Add(Out(s.V[i])); o.U.Add(s.U[i]); o.N.Add(X * s.N[i].x + Y * s.N[i].y + Z * s.N[i].z); }
            foreach (int i in s.F) o.F.Add(at + i);
        }

        private static void Blob(Shell s, Vector3 at, Vector3 size, Vector2 uv, float spread, float turn)
        {
            const int A = 8, B = 5; int o = s.V.Count;
            for (int y = 0; y <= B; y++)
                for (int x = 0; x <= A; x++)
                {
                    float a = x % A / (float)A * 2f * Mathf.PI, b = y / (float)B * Mathf.PI, k = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(b)), .55f);
                    float Box(float v) { return Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), .6f); }
                    s.Add(at + Turn(new Vector3(Box(Mathf.Cos(a)) * k * size.x, Mathf.Cos(b) * size.y, Box(Mathf.Sin(a)) * k * size.z), turn), uv + new Vector2(Mathf.Cos(a) * k, Mathf.Cos(b)) * spread);
                }
            Vector3 c = Vector3.zero; for (int i = o; i < s.V.Count; i++) c += s.V[i]; c /= s.V.Count - o;
            for (int y = 0; y < B; y++)
                for (int x = 0; x < A; x++)
                {
                    int i = o + y * (A + 1) + x; int[] q = { i, i + 1, i + A + 1, i + 1, i + A + 2, i + A + 1 };
                    for (int k = 0; k < 6; k += 3)
                    {
                        Vector3 f = Vector3.Cross(s.V[q[k + 1]] - s.V[q[k]], s.V[q[k + 2]] - s.V[q[k]]);
                        if (Vector3.Dot(f, s.V[q[k]] + s.V[q[k + 1]] + s.V[q[k + 2]] - c * 3f) >= 0f) s.Tri(q[k], q[k + 1], q[k + 2]); else s.Tri(q[k], q[k + 2], q[k + 1]);
                    }
                }
        }
    }

    /// Pieces of a head that flew apart: the bot's own skin outside, meat inside, broken bone around the edge.
    internal class Shard { internal Mesh SkinMesh, InsideMesh; internal Shell Skin, Inside; internal Vector3 Middle; }

    internal static class Shatter
    {
        internal static List<Shard> Break(Flat whole, Matrix4x4 to, int seed, int cuts, int lumps)
        {
            var r = new System.Random(seed); float R(float a, float b) { return a + (b - a) * (float)r.NextDouble(); }
            Vector3 Any() { Vector3 v; do v = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)); while (v.magnitude < .2f || v.magnitude > 1f); return v / v.magnitude; }
            var pieces = new List<Flat> { whole }; var used = new List<Vector3>();
            for (int i = 0; i < cuts; i++)
            {
                // Across the earlier cracks, so there are pieces and not slices.
                Vector3 n = Any(); foreach (Vector3 u in used) n -= u * (Vector3.Dot(n, u) * .8f); n /= Mathf.Max(.05f, n.magnitude); used.Add(n);
                int only = i < 2 ? -1 : pieces.IndexOf(pieces.OrderByDescending(p => p.V.Count).First()); // later cracks only split the biggest one
                var next = new List<Flat>();
                for (int k = 0; k < pieces.Count; k++)
                {
                    if (only >= 0 && k != only) { next.Add(pieces[k]); continue; }
                    Vector3 mid = Middle(pieces[k], to) + Any() * .012f;
                    var b = new Break(r.Next(1, 1000000), mid, n, Mathf.Abs(n.y) > .8f ? Vector3.right : Vector3.up, 0f, .0035f, .009f);
                    foreach (bool side in new[] { false, true }) { Flat p = Cutter.Cut(pieces[k], to, b, null, side, true, false).Model; if (p.F.Sum(x => x.Count) >= 90) next.Add(p); }
                }
                pieces = next;
            }
            var o = new List<Shard>();
            var made = new Shard[pieces.Count]; int[] seeds = pieces.Select(p => r.Next()).ToArray();
            System.Threading.Tasks.Parallel.For(0, pieces.Count, i => { made[i] = Make(pieces[i], to, new System.Random(seeds[i])); });
            o.AddRange(made);
            for (int i = 0; i < lumps; i++) o.Add(Lump(Middle(whole, to) + Any() * .03f, R(.016f, .032f), r));
            return o;
        }

        private static Vector3 Middle(Flat f, Matrix4x4 to)
        {
            Vector3 s = Vector3.zero; int n = 0;
            foreach (List<int> t in f.F) foreach (int i in t) { s += to.MultiplyPoint3x4(f.V[i]); n++; }
            return n > 0 ? s / n : Vector3.zero;
        }

        private static Shard Make(Flat f, Matrix4x4 to, System.Random r)
        {
            var s = new Shard { Skin = new Shell(), Inside = new Shell(), Middle = Middle(f, to) }; int n = f.V.Count;
            var weld = new Dictionary<long, int>(); var id = new int[n]; var sum = new List<Vector3>(); var at = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                Vector3 p = to.MultiplyPoint3x4(f.V[i]) - s.Middle, m = to.MultiplyVector(f.N[i]); m /= Mathf.Max(1e-6f, m.magnitude);
                s.Skin.V.Add(p); s.Skin.N.Add(m); s.Skin.U.Add(f.U[i]);
                long k = Shell.Key(p); if (!weld.TryGetValue(k, out int w)) { weld[k] = w = sum.Count; sum.Add(Vector3.zero); at.Add(p); }
                id[i] = w; sum[w] += m;
            }
            // the same shape a little further in, looking inward
            float a1 = (float)r.NextDouble() * 6f, a2 = (float)r.NextDouble() * 6f;
            for (int w = 0; w < sum.Count; w++)
            {
                Vector3 m = sum[w] / Mathf.Max(1e-6f, sum[w].magnitude), q = at[w];
                float deep = .0125f + .006f * Mathf.Sin(q.x * 120f + a1) * Mathf.Sin(q.y * 105f + a2) + .003f * Mathf.Sin(q.z * 290f + a1);
                Vector3 c = q + s.Middle - Grimace.M; s.Inside.Add(q - m * deep, new Vector2(.375f + Mathf.Clamp(c.z * 2.7f, -.29f, .29f), .625f + Mathf.Clamp(c.y * 2.7f, -.29f, .29f)));
            }
            var edge = new Dictionary<long, int>(); var from = new List<int[]>();
            foreach (List<int> t in f.F)
                for (int i = 0; i < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2];
                    s.Skin.Tri(a, b, c); s.Inside.Tri(id[a], id[c], id[b]);
                    foreach (var e in new[] { new[] { id[a], id[b], id[c] }, new[] { id[b], id[c], id[a] }, new[] { id[c], id[a], id[b] } })
                    {
                        long k = e[0] < e[1] ? ((long)e[0] << 32) | (uint)e[1] : ((long)e[1] << 32) | (uint)e[0];
                        edge.TryGetValue(k, out int had); edge[k] = had + 1; if (had == 0) from.Add(e);
                    }
                }
            // broken bone between outside and inside
            var rim = new List<Vector3>();
            foreach (int[] e in from)
            {
                long k = e[0] < e[1] ? ((long)e[0] << 32) | (uint)e[1] : ((long)e[1] << 32) | (uint)e[0];
                if (edge[k] != 1) continue;
                Vector3 a = at[e[0]], b = at[e[1]], a2_ = s.Inside.V[e[0]], b2 = s.Inside.V[e[1]], away = (a + b) * .5f - at[e[2]]; float u = .82f + .1f * Mathf.Abs(Mathf.Sin(a.x * 90f + a.y * 70f));
                // bone on the outside, wet meat below it
                float cut = .30f + .28f * Mathf.Abs(Mathf.Sin(a.x * 60f + a.z * 85f + a1)); Vector3 am = Vector3.Lerp(a, a2_, cut) + away.normalized * .0012f, bm = Vector3.Lerp(b, b2, cut) + away.normalized * .0012f;
                Strip(s.Inside, a, b, bm, am, away, new Vector2(u, .30f), new Vector2(.012f, .03f));
                Strip(s.Inside, am, bm, b2, a2_, away, new Vector2(.80f + (u - .82f), .60f), new Vector2(.012f, .05f));
                rim.Add(a);
            }
            s.Inside.Smooth();
            Stain(f, to, s, rim, r);
            return s;
        }

        private static void Strip(Shell s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 away, Vector2 uv, Vector2 size)
        {
            int i0 = s.Add(a, uv), i1 = s.Add(b, uv + new Vector2(size.x, 0f)), i2 = s.Add(c, uv + size), i3 = s.Add(d, uv + new Vector2(0f, size.y));
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), away) >= 0f) { s.Tri(i0, i1, i2); s.Tri(i0, i2, i3); } else { s.Tri(i0, i2, i1); s.Tri(i0, i3, i2); }
        }

        /// Blood on the skin, thick along the break and thinning out in blotches.
        private static void Stain(Flat f, Matrix4x4 to, Shard s, List<Vector3> rim, System.Random r)
        {
            var w = new Break(r.Next(1, 1000000), Vector3.zero, Vector3.up, Vector3.right, 0f, 0f, 0f); var g = new Flat { F = new[] { new List<int>() } }; var near = new List<float>();
            for (int i = 0; i < s.Skin.V.Count; i++)
            {
                float best = 1f; for (int k = 0; k < rim.Count; k += 2) best = Mathf.Min(best, (rim[k] - s.Skin.V[i]).sqrMagnitude);
                near.Add(Mathf.Sqrt(best)); g.V.Add(s.Skin.V[i]); g.N.Add(s.Skin.N[i]); g.T.Add(Vector4.zero); g.U.Add(new Vector2(near[i], 0f)); g.W.Add(default(BoneWeight));
            }
            var half = new Dictionary<long, int>(); int Half(int i, int j) { long k = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i; if (!half.TryGetValue(k, out int m)) half[k] = m = g.Middle(i, j, .5f); return m; }
            var dry = new List<float>();
            float Dry(int i) { while (dry.Count <= i) dry.Add(float.NaN); float v = dry[i]; if (float.IsNaN(v)) dry[i] = v = Wet(i); return v; }
            float Wet(int i) { return -(.0010f - g.U[i].x * .17f + .0046f * (w.Waves(g.V[i] * 2.1f) - .25f)); }
            for (int i = 0; i < s.Skin.F.Count; i += 3)
            {
                int x = s.Skin.F[i], y = s.Skin.F[i + 1], z = s.Skin.F[i + 2];
                if (Mathf.Min(near[x], Mathf.Min(near[y], near[z])) > .06f) continue;
                Cover(x, y, z, 0);
            }
            void Cover(int x, int y, int z, int pass)
            {
                float a = Dry(x), b = Dry(y), c = Dry(z), low = Mathf.Min(a, Mathf.Min(b, c)), high = Mathf.Max(a, Mathf.Max(b, c)), size = Mathf.Max((g.V[x] - g.V[y]).magnitude, Mathf.Max((g.V[y] - g.V[z]).magnitude, (g.V[z] - g.V[x]).magnitude));
                if (low > size * .55f + .0006f) return;
                if (pass >= 2 || size < .0032f || high < -.003f) { g.F[0].Add(x); g.F[0].Add(y); g.F[0].Add(z); return; }
                int xy = Half(x, y), yz = Half(y, z), zx = Half(z, x); Cover(x, xy, zx, pass + 1); Cover(xy, y, yz, pass + 1); Cover(zx, yz, z, pass + 1); Cover(xy, yz, zx, pass + 1);
            }
            var p = new List<Vector3>(g.V); var d = new List<float>(); var e = new List<float>(); for (int i = 0; i < p.Count; i++) { d.Add(Dry(i)); e.Add(1f); }
            Cutter.Clip(g, p, d, e, null, new List<Vector3>());
            var map = new Dictionary<int, int>();
            foreach (int j in g.F[0])
            {
                if (!map.TryGetValue(j, out int m)) { map[j] = m = s.Inside.Add(p[j] + g.N[j] * .0009f, new Vector2(.86f + p[j].x * .5f, .62f + p[j].y * .5f)); s.Inside.N.Add(g.N[j]); }
                s.Inside.F.Add(m);
            }
        }

        /// What was in there.
        private static Shard Lump(Vector3 mid, float size, System.Random r)
        {
            const int A = 16, B = 10; var s = new Shard { Inside = new Shell(), Middle = mid }; float p1 = (float)r.NextDouble() * 6f, p2 = (float)r.NextDouble() * 6f, flat = .55f + .4f * (float)r.NextDouble(); var c = new Vector2(.2f + .35f * (float)r.NextDouble(), .45f + .35f * (float)r.NextDouble());
            for (int y = 0; y <= B; y++)
                for (int x = 0; x <= A; x++)
                {
                    float a = x % A / (float)A * 2f * Mathf.PI, b = y / (float)B * Mathf.PI; var d = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b));
                    float k = .72f + .2f * Mathf.Sin(d.x * 3.7f + d.z * 2.9f + p1) + .16f * Mathf.Sin(d.y * 5.1f - d.x * 4.3f + p2) + .08f * Mathf.Sin(d.z * 10f + d.y * 8f + p1);
                    s.Inside.Add(new Vector3(d.x, d.y * flat, d.z) * (k * size), c + new Vector2(d.x, d.z) * .09f);
                }
            for (int y = 0; y < B; y++) for (int x = 0; x < A; x++) { int i = y * (A + 1) + x; s.Inside.Tri(i, i + 1, i + A + 1); s.Inside.Tri(i + 1, i + A + 2, i + A + 1); }
            s.Inside.Smooth();
            return s;
        }
    }

    /// One cut of one head, worked out before it is needed.
    internal class Prep
    {
        internal Slice S; internal Mesh[] Originals; internal Flat[] Start, After; internal Mesh[] Made; internal bool Kit, Failed, Built, Used; internal volatile bool Computed; internal int Rank;
        internal readonly Queue<Action> Build = new Queue<Action>();

        internal void Compute()
        {
            After = new Flat[Start.Length];
            for (int i = 0; i < Start.Length; i++)
            {
                var t = new Tailored { Head = true }; t.States.Add(Start[i]);
                Tailor.Work(t, new[] { S }); After[i] = t.States[1];
            }
            S.Ready = true;
        }

        /// Turning numbers into real models has to happen on the game's own thread, so it is done in small bites.
        internal void Plan()
        {
            Made = new Mesh[After.Length];
            for (int i = 0; i < After.Length; i++) { int k = i; if (!ReferenceEquals(After[k], Start[k])) Build.Enqueue(() => Made[k] = After[k].Build("OpusFX head")); }
            if (S.Chunk) foreach (Shell shell in new[] { S.Cap, S.Band, S.FaceBlood }) { Shell x = shell; if (x != null && x.F.Count > 0) Build.Enqueue(() => S.Models.Add(x.Build("OpusFX inside"))); }
            if (S.Shards != null) foreach (Shard shard in S.Shards) { Shard x = shard; if (x.Skin != null) Build.Enqueue(() => x.SkinMesh = x.Skin.Build("OpusFX shard")); Build.Enqueue(() => x.InsideMesh = x.Inside.Build("OpusFX shard inside")); }
        }

        internal void Drop()
        {
            if (Used) return;
            Used = true; Build.Clear();
            if (Made != null) foreach (Mesh m in Made) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (Mesh m in S.Models) if (m != null) UnityEngine.Object.Destroy(m);
            if (S.Shards != null) foreach (Shard x in S.Shards) { if (x.SkinMesh != null) UnityEngine.Object.Destroy(x.SkinMesh); if (x.InsideMesh != null) UnityEngine.Object.Destroy(x.InsideMesh); }
        }
    }

    /// Keeps cuts in stock for the heads that are around, so that a head can come apart in the very frame it is hit.
    internal static class HeadShop
    {
        private class Stock { internal Mesh[] Originals; internal Flat[] Flats; internal readonly Prep[] Sides = new Prep[4]; internal Prep Whole; internal float Seen; }
        private static readonly Dictionary<int, Stock> _stock = new Dictionary<int, Stock>();
        private static readonly List<Prep> _wait = new List<Prep>();
        private static System.Threading.Tasks.Task _task; private static Prep _now; private static float _next;
        private static readonly Vector3 Up = Vector3.left, Front = Vector3.up, Side = new Vector3(0f, 0f, -1f);
        private static readonly Vector3[] Ways = { -Front, Front, Side, -Side };

        internal static void Clear()
        {
            foreach (Stock s in _stock.Values) { foreach (Prep p in s.Sides) if (p != null) p.Drop(); if (s.Whole != null) s.Whole.Drop(); }
            foreach (Prep p in _wait) p.Drop();
            _stock.Clear(); _wait.Clear();
        }

        internal static void Order(Prep p) { _wait.Add(p); }

        internal static void Tick()
        {
            if (_task != null && _task.IsCompleted)
            {
                if (_task.IsFaulted) { _now.Failed = true; Exception e = _task.Exception.InnerException; Plugin.Safe("Preparing a head", () => throw e); } else { _now.Plan(); _now.Computed = true; }
                _task = null;
                if (_now.Used) _now.Drop();
            }
            // one model per frame, first for the one that is needed soonest
            if (_now != null && _now.Computed && !_now.Built && !_now.Used)
            {
                if (_now.Build.Count > 0) _now.Build.Dequeue()();
                if (_now.Build.Count == 0) { _now.Built = true; _now = null; }
                else if (_now.Rank == 0 && _now.Build.Count > 0) _now.Build.Dequeue()();
                return;
            }
            if (_task != null) return;
            _wait.RemoveAll(p => p.Used);
            if (_wait.Count > 0)
            {
                Prep p = _wait[0]; foreach (Prep x in _wait) if (x.Rank < p.Rank) p = x;
                _wait.Remove(p); _now = p;
                _task = Tailor.Alone(() => p.Compute());
                return;
            }
            if (Time.time < _next) return;
            _next = Time.time + .5f;
            Look(); Plugin.Safe("Learning clothes", Clothes);
        }

        /// One piece of clothing of somebody near, every now and then.
        private static void Clothes()
        {
            GameWorld w = Singleton<GameWorld>.Instance; Camera cam = Camera.main; if (w == null || cam == null || !Plugin.Holes.Value) return;
            foreach (Player p in w.AllAlivePlayersList.Where(x => x != null && !x.IsYourPlayer && x.PlayerBody != null).OrderBy(x => (x.Transform.position - cam.transform.position).sqrMagnitude).Take(6))
            {
                if ((p.Transform.position - cam.transform.position).sqrMagnitude > 90f * 90f) return;
                foreach (SkinnedMeshRenderer s in p.PlayerBody.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.GetComponentInParent<WeaponPrefab>() == null && Tailor.Learn(s)) return;
            }
        }

        /// Which heads are near? One look every half second, and only one thing is ordered at a time.
        private static void Look()
        {
            GameWorld w = Singleton<GameWorld>.Instance; Camera cam = Camera.main;
            if (w == null || cam == null || !Plugin.Dismember.Value) return;
            foreach (Player p in w.AllAlivePlayersList.Where(x => x != null && !x.IsYourPlayer && x.PlayerBody != null).OrderBy(x => (x.Transform.position - cam.transform.position).sqrMagnitude).Take(14))
            {
                if ((p.Transform.position - cam.transform.position).sqrMagnitude > 200f * 200f) break;
                Stock s = Of(p.PlayerBody);
                if (s == null) continue;
                s.Seen = Time.time;
                if (Fill(s)) return;
            }
        }

        private static Stock Of(PlayerBody body)
        {
            if (body.BodySkins == null || !body.BodySkins.TryGetValue(EBodyModelPart.Head, out EFT.Visual.LoddedSkin skin) || skin == null || skin._lods == null) return null;
            var skins = skin._lods.Where(l => l != null).SelectMany(l => l.GetComponentsInChildren<SkinnedMeshRenderer>(true)).Where(r => r.sharedMesh != null && (r.sharedMesh.isReadable || Card.Works)).ToList();
            if (skins.Count == 0) return null;
            int key = skins[0].sharedMesh.GetInstanceID();
            if (_stock.TryGetValue(key, out Stock s)) return s;
            if (skins.Any(r => r.bones.Length == 0 || r.bones.Any(t => t == null))) return null;
            if (_stock.Count >= 14)
            {
                KeyValuePair<int, Stock> old = _stock.OrderBy(x => x.Value.Seen).First();
                foreach (Prep p in old.Value.Sides) if (p != null) p.Drop(); if (old.Value.Whole != null) old.Value.Whole.Drop();
                _stock.Remove(old.Key);
            }
            var some = skins.GroupBy(r => r.sharedMesh.GetInstanceID()).Select(g => g.First()).ToList();
            return _stock[key] = new Stock { Originals = some.Select(r => r.sharedMesh).ToArray(), Flats = some.Select(r => Flat.Read(r.sharedMesh, r.bones.Select(t => t.name).ToArray())).ToArray() };
        }

        private static bool Fill(Stock s)
        {
            for (int i = 0; i < 5; i++)
            {
                if (i == 1 && (s.Whole == null || s.Whole.Used)) { Order(s.Whole = Full(s.Originals, s.Flats, 3, true)); return true; }
                int k = i == 0 ? 0 : i - 1; if (s.Sides[k] != null && !s.Sides[k].Used) continue;
                Vector3 y = (Ways[k] * .75f + Up * .8f + UnityEngine.Random.insideUnitSphere * .22f).normalized;
                Order(s.Sides[k] = Part(s.Originals, s.Flats, 2, true, Break(y, .9f), !Plugin.Faces.Value ? null : new Grimace(UnityEngine.Random.Range(1, 1000000), y), true));
                return true;
            }
            return false;
        }

        internal static Break Break(Vector3 y, float power)
        {
            float off = Mathf.Lerp(.046f, .022f, Mathf.Clamp01((power - .5f) / 1.8f)) + UnityEngine.Random.Range(-.006f, .006f) + .02f * Mathf.Max(0f, Vector3.Dot(y, Front));
            return new Break(UnityEngine.Random.Range(1, 1000000), new Vector3(-.0738f, .0258f, 0f), y, Mathf.Abs(Vector3.Dot(y, Front)) > .9f ? Up : Front, off, .0052f, .017f);
        }

        internal static Prep Part(Mesh[] originals, Flat[] start, int rank, bool kit, Break cut, Grimace face, bool first)
        {
            var gone = new HashSet<string> { "Base HumanHead" };
            return new Prep { Originals = originals, Start = start, Rank = rank, Kit = kit, S = new Slice { Limb = Limb.Head, Chunk = true, CutBone = "Base HumanHead", Holder = "Base HumanNeck", Gone = gone, Able = gone, Body = cut, Face = face, First = first } };
        }

        internal static Prep Full(Mesh[] originals, Flat[] start, int rank, bool kit)
        {
            Art.Fit fit = Art.Fits[Limb.Head]; int seed = UnityEngine.Random.Range(1, 1000000); var gone = new HashSet<string> { "Base HumanHead" };
            return new Prep { Originals = originals, Start = start, Rank = rank, Kit = kit, S = new Slice { Limb = Limb.Head, Holder = fit.Holder, CutBone = "Base HumanHead", Gone = gone, Able = new HashSet<string>(gone) { fit.Holder },
                Body = new Break(seed, fit.At, fit.Turn * Vector3.up, fit.Turn * Vector3.forward, 0f, .0028f, .004f), Loose = new Break(seed + 1, fit.LooseAt, fit.LooseTurn * Vector3.up, fit.LooseTurn * Vector3.forward, 0f, .0028f, .004f) } };
        }

        /// The cut in stock that comes closest to this shot.
        internal static Prep Best(IEnumerable<Mesh> heads, Vector3 y)
        {
            Stock s = Find(heads); Prep best = null; float near = .72f;
            if (s != null) foreach (Prep p in s.Sides) if (p != null && p.Built && !p.Used) { float d = Vector3.Dot(p.S.Body.Y, y); if (d > near) { near = d; best = p; } }
            return best;
        }
        internal static Prep Whole(IEnumerable<Mesh> heads) { Stock s = Find(heads); return s != null && s.Whole != null && s.Whole.Built && !s.Whole.Used ? s.Whole : null; }
        private static Stock Find(IEnumerable<Mesh> heads) { foreach (Mesh m in heads) if (m != null && _stock.TryGetValue(m.GetInstanceID(), out Stock s)) return s; return null; }
    }

    /// One thing that was cut off a body, in the order it happened.
    internal class Slice
    {
        internal bool Waist, Worn;
        internal Limb Limb; internal bool Chunk; internal string Holder, CutBone; internal HashSet<string> Gone, Able; internal Break Body, Loose; internal Vector3 Dir;
        internal Outline Edge, LooseEdge; internal int EdgeSize, LooseSize; internal Shell Cap, Band, FaceBlood; internal bool Shown, First; internal Grimace Face; internal List<Shard> Shards; internal int ShardSize; internal volatile bool Ready; internal bool Taken; internal readonly List<Mesh> Models = new List<Mesh>();
    }

    /// One of the game's models on this body, and what it looks like after every slice.
    internal class Tailored
    {
        internal Flat Raw { get { return _raw ?? (States.Count > 0 ? States[0] : null); } set { _raw = value; } } private Flat _raw;
        internal bool Low; // a simpler version of the same clothes, for when he is far away
        internal bool Bag; // the backpack
        internal bool Gear; // worn over the clothes: vest, armour, backpack
        internal Mesh Original, Made; internal readonly List<Flat> States = new List<Flat>(); internal bool Head, Dead, Fresh; internal int Organ; internal readonly List<Mesh> Old = new List<Mesh>();
    }

    internal class LoosePart { internal Slice Slice; internal Tailored From; internal SkinnedMeshRenderer On; internal Flat Done; }

    /// Cuts everything a body wears. The work happens on another thread; until it is done the old way (clothes pulled into the joint) covers for it.
    internal class Tailor
    {
        internal readonly List<Slice> Slices = new List<Slice>();
        private readonly Dictionary<int, Tailored> _by = new Dictionary<int, Tailored>();
        private readonly List<LoosePart> _loose = new List<LoosePart>();
        private readonly List<Mesh> _mine = new List<Mesh>();
        private readonly List<SkinnedMeshRenderer> _on = new List<SkinnedMeshRenderer>();
        private System.Threading.Tasks.Task _task; private List<LoosePart> _busy; private float _begun;
        internal bool Any { get { return Slices.Count > 0 || Holes.Count > 0 || _punch != null || _build.Count > 0 || _parts.Count > 0 || Late.Count > 0; } }
        internal readonly List<Hole> Holes = new List<Hole>(), Punched = new List<Hole>(); internal bool Reading;
        private List<Hole> _punch; private readonly Queue<Tailored> _build = new Queue<Tailored>(); private readonly List<Mesh> _stale = new List<Mesh>();

        /// Models that newer holes replaced. Only while nothing else can be wearing them.
        internal void Sweep()
        {
            for (int i = _stale.Count - 1; i >= 0; i--)
            {
                Mesh m = _stale[i];
                if (m != null && _on.Any(s => s != null && s.sharedMesh == m)) continue;
                _stale.RemoveAt(i); _mine.Remove(m);
                if (m != null) { _by.Remove(m.GetInstanceID()); UnityEngine.Object.Destroy(m); }
            }
        }

        internal Mesh[] HeadMeshes { get { return _by.Values.Distinct().Where(t => t.Head).Select(t => t.Original).ToArray(); } }
        internal bool Idle { get { return _task == null && _build.Count == 0; } }
        private static int _jobs, _frame; private static double _spent; private bool _cutting;
        /// New models cost time on the main thread. All bodies together get a few milliseconds per frame, the rest waits for the next one.
        private static bool MayBuild() { if (_frame != Time.frameCount) { _frame = Time.frameCount; _spent = 0.0; } return _spent < 2.0; }
        private void BuildNext()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Tailored t = _build.Dequeue(); Mesh old = t.Made; t.Fresh = false;
            t.Made = Mine(t.States[t.States.Count - 1].Build(t.Original.name + " cut")); _by[t.Made.GetInstanceID()] = t; if (old != null) _stale.Add(old);
            _spent += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }
        /// The body is gone while its job may still run: that must not block the others.
        internal void Leave() { if (_task != null) { _task = null; _jobs = Math.Max(0, _jobs - 1); } _build.Clear(); _parts.Clear(); _punch = null; _cutting = false; }
        private readonly Queue<LoosePart> _parts = new Queue<LoosePart>();
        private void BuildParts()
        {
            while (_parts.Count > 0 && MayBuild()) { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); LoosePart p = _parts.Dequeue(); if (p.On != null) p.On.sharedMesh = Mine(p.Done.Build("OpusFX loose")); _spent += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
        }
        private bool CutDone()
        {
            _cutting = false;
            foreach (LoosePart p in _busy) if (p.On != null && p.Done != null) _parts.Enqueue(p);
            foreach (Slice s in Slices) if (s.Ready) s.Worn = true;
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Cut ready after " + Mathf.RoundToInt((Time.realtimeSinceStartup - _begun) * 1000f) + " ms, " + Slices.Count + " on this body");
            return true;
        }

        /// Puts a prepared cut on this body, right now. False when it does not fit what is already gone.
        internal bool Take(Prep p)
        {
            if (p == null || !p.Built || p.Used || _task != null) return false;
            var heads = _by.Values.Distinct().Where(t => t.Head && !t.Dead).ToList();
            if (heads.Count == 0) return false;
            foreach (Tailored t in heads)
            {
                int i = Array.IndexOf(p.Originals, t.Original);
                if (i < 0 || !(p.Kit ? t.States.All(x => ReferenceEquals(x, t.States[0])) : ReferenceEquals(t.States[t.States.Count - 1], p.Start[i]))) return false;
            }
            foreach (Tailored t in heads)
            {
                int i = Array.IndexOf(p.Originals, t.Original);
                while (t.States.Count < Slices.Count + 1) t.States.Add(t.States[t.States.Count - 1]);
                t.States.Add(p.After[i]);
                if (p.Made[i] != null) { t.Made = Mine(p.Made[i]); _by[t.Made.GetInstanceID()] = t; }
            }
            Slices.Add(p.S); p.Used = true; p.S.Taken = true;
            foreach (Mesh m in p.S.Models) Mine(m);
            return true;
        }

        /// What comes next for this head, worked out in advance: a deeper cut, or all of it.
        internal Prep Next(bool whole, Slice open)
        {
            var heads = _by.Values.Distinct().Where(t => t.Head && !t.Dead).ToList();
            if (heads.Count == 0 || heads.Any(t => t.States.Count <= Slices.Count)) return null;
            Mesh[] m = heads.Select(t => t.Original).ToArray(); Flat[] f = heads.Select(t => t.States[t.States.Count - 1]).ToArray();
            return whole ? HeadShop.Full(m, f, 0, false) : HeadShop.Part(m, f, 0, false, open.Body.Deeper(UnityEngine.Random.Range(.030f, .038f)), open.Face, false);
        }

        private static readonly Dictionary<int, Flat> _known = new Dictionary<int, Flat>(); private static readonly HashSet<int> _hopeless = new HashSet<int>(); internal static void Forget() { _known.Clear(); _hopeless.Clear(); }
        /// A thread of its own: the shared ones are busy whenever the game loads something, and then a hole came seconds too late.
        internal static System.Threading.Tasks.Task Alone(Action a) { return System.Threading.Tasks.Task.Factory.StartNew(a, System.Threading.CancellationToken.None, System.Threading.Tasks.TaskCreationOptions.LongRunning, System.Threading.Tasks.TaskScheduler.Default); }
        /// Reads clothes ahead of time, so that the first hit does not have to.
        internal static bool Learn(SkinnedMeshRenderer s)
        {
            Mesh m = s.sharedMesh; if (m == null || !(m.isReadable || Card.Works) || m.vertexCount == 0 || m.vertexCount > 60000 || _known.ContainsKey(m.GetInstanceID()) || _hopeless.Contains(m.GetInstanceID())) return false; Transform[] bones = s.bones; if (bones.Length == 0 || bones.Any(x => x == null)) return false;
            try { _known[m.GetInstanceID()] = Flat.Read(m, bones.Select(x => x.name).ToArray()); } catch { _hopeless.Add(m.GetInstanceID()); return false; } return true;
        }
        internal Tailored Find(Mesh m) { return m != null && _by.TryGetValue(m.GetInstanceID(), out Tailored t) ? t : null; }

        /// Reads a model the first time it is seen. Has to happen while its bones are still the real ones.
        internal Tailored Track(SkinnedMeshRenderer s, bool head)
        {
            Mesh m = s.sharedMesh;
            if (m == null) return null;
            Tailored t = Find(m);
            if (t != null) return t;
            if (m.vertexCount == 0 || m.vertexCount > 60000) return _by[m.GetInstanceID()] = new Tailored { Original = m, Dead = true };
            Transform[] bones = s.bones;
            if (bones.Length == 0 || bones.Any(x => x == null || x.name == "OpusFX cut" || x.name == "cut")) return null; // not dressed yet
            t = new Tailored { Original = m, Head = head, Organ = m.name == "OpusFX in_bone" ? 1 : m.name == "OpusFX in_belly" || m.name == "OpusFX in_chest" ? 2 : m.name.StartsWith("OpusFX in_") ? 3 : 0 };
            string[] names = bones.Select(x => x.name).ToArray();
            if (_known.TryGetValue(m.GetInstanceID(), out Flat had) && had.Bones.Length == names.Length)
            {
                t.States.Add(had.Bones.SequenceEqual(names) ? had : new Flat { V = had.V, N = had.N, T = had.T, U = had.U, W = had.W, F = had.F, Binds = had.Binds, Bones = names }); t.Raw = t.States[0]; return _by[m.GetInstanceID()] = t;
            }
            try { t.States.Add(Flat.Read(m, names)); if (!m.name.StartsWith("OpusFX")) { if (_known.Count > 90) _known.Clear(); _known[m.GetInstanceID()] = t.States[0]; } if (!m.isReadable && Plugin.LogHits.Value) Plugin.Log.LogInfo("Read from the graphics card: " + m.name + ", " + m.vertexCount + " points"); }
            catch (Exception e) { t.Dead = true; if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Stays whole: " + m.name + ", " + e.Message); }
            if (t.States.Count > 0) t.Raw = t.States[0];
            return _by[m.GetInstanceID()] = t;
        }

        /// Models that could not be read, so they were not cut either.
        internal string Unread() { List<string> l = _by.Values.Distinct().Where(t => t.Dead && t.Original != null).Select(t => t.Original.name).ToList(); return l.Count == 0 ? null : string.Join(", ", l.ToArray()); }

        internal readonly List<Hole> Missed = new List<Hole>(), Past = new List<Hole>(); internal readonly List<Tailored> Late = new List<Tailored>();
        /// Is he still wearing what was cut? Says what had to be put back on.
        internal bool Lost(SkinnedMeshRenderer s) { Tailored t = Find(s.sharedMesh); return t != null && t.Made != null && s.sharedMesh != t.Made && _build.Count == 0; }

        internal void Wear(SkinnedMeshRenderer s)
        {
            Tailored t = Find(s.sharedMesh);
            if (t == null || t.Made == null || s.sharedMesh == t.Made) return;
            Bridge.Swap(s, t.Made);
            if (!_on.Contains(s)) _on.Add(s);
        }

        internal void Off(SkinnedMeshRenderer s) { Tailored t = Find(s.sharedMesh); if (t != null && t.Original != null && s.sharedMesh != t.Original) Bridge.Swap(s, t.Original); }

        internal void Ask(LoosePart p) { _loose.Add(p); }

        /// Gear that was looted off the body goes back to the game's pool and has to be whole again.
        internal void Check(Transform root, Func<HashSet<SkinnedMeshRenderer>> worn)
        {
            HashSet<SkinnedMeshRenderer> skins = null;
            for (int i = _on.Count - 1; i >= 0; i--)
                if (_on[i] == null) _on.RemoveAt(i); else if (!_on[i].transform.IsChildOf(root) && !(skins ?? (skins = worn())).Contains(_on[i])) { Off(_on[i]); _on.RemoveAt(i); }
        }

        internal void Undo()
        {
            foreach (SkinnedMeshRenderer s in _on) if (s != null) Off(s);
            _on.Clear();
            foreach (Mesh m in _mine) if (m != null) UnityEngine.Object.Destroy(m);
            _mine.Clear();
        }

        internal Mesh Mine(Mesh m) { _mine.Add(m); return m; }

        /// True when something new is ready to be put on.
        internal bool Tick()
        {
            if (_parts.Count > 0) BuildParts();
            if (_build.Count > 0)
            {
                while (_build.Count > 0 && MayBuild()) BuildNext();
                if (_build.Count > 0) return false;
                if (_cutting) return CutDone();
                Punched.AddRange(_punch);
                foreach (Hole h in _punch) { if (h.Cavity > 0f) Past.RemoveAll(q => q.Cavity > 0f && (q == h.Parent || (h.Parent != null && q.Parent == h.Parent))); Past.Add(h); }
                _punch = null;
                return true;
            }
            if (_task != null)
            {
                if (!_task.IsCompleted) return false;
                System.Threading.Tasks.Task did = _task; _task = null; _jobs = Math.Max(0, _jobs - 1);
                if (did.IsFaulted) Plugin.Safe("Cutting", () => throw did.Exception.InnerException);
                if (_punch != null)
                {
                    foreach (Hole h in _punch) if (h.Shells.Count == 0 && h.Cavity <= 0f && h.Tries < 3) Missed.Add(h);
                    _punch.RemoveAll(h => h.Shells.Count == 0); foreach (Hole h in _punch) h.Pose = null; // not needed any more
                    foreach (Tailored t in _by.Values.Distinct()) if (t.Fresh) _build.Enqueue(t);
                    if (Plugin.LogHits.Value && _punch.Count > 0) Plugin.Log.LogInfo(_punch.Count + " bullet hole" + (_punch.Count > 1 ? "s" : "") + " in " + _build.Count + " models after " + Mathf.RoundToInt((Time.realtimeSinceStartup - _begun) * 1000f) + " ms, " + _punch[0].Bone);
                    if (_build.Count == 0) _punch = null;
                    return false;
                }
                foreach (Tailored t in _by.Values.Distinct()) if (t.Fresh) _build.Enqueue(t);
                if (_build.Count == 0) return CutDone();
                _cutting = true; return false;
            }
            var todo = _by.Values.Distinct().Where(t => !t.Dead && t.States.Count > 0 && t.States.Count <= Slices.Count).ToList();
            if (todo.Count == 0 && _loose.Count == 0)
            {
                if (Late.Count > 0 && _jobs < 3)
                {
                    List<Tailored> late = Late.ToList(), every = _by.Values.Distinct().ToList(); List<Hole> past = Past.ToList(); Late.Clear(); _punch = new List<Hole>(); _begun = Time.realtimeSinceStartup;
                    _jobs++; _task = Tailor.Alone(() => { foreach (Tailored t in late) { Punch.Again(t, past, every); if (t.Fresh) t.States[t.States.Count - 1].Tidy(); } });
                    return false;
                }
                if (Holes.Count == 0 || Reading || _jobs >= 2) return false; // holes: two bodies at a time
                _punch = Holes.Take(12).ToList(); Holes.RemoveRange(0, _punch.Count); _begun = Time.realtimeSinceStartup;
                List<Hole> now = _punch; List<Tailored> all = _by.Values.Distinct().ToList();
                _jobs++; _task = Tailor.Alone(() => { foreach (Hole h in now) Punch.Work(all, h); foreach (Tailored t in all) if (t.Fresh) t.States[t.States.Count - 1].Tidy(); });
                return false;
            }
            if (_jobs >= 3) return false; // what comes off goes first
            _busy = _loose.ToList(); _loose.Clear();
            var slices = Slices.ToArray(); List<LoosePart> loose = _busy; _begun = Time.realtimeSinceStartup;
            _jobs++; _task = Tailor.Alone(() =>
            {
                Exception first = null;
                foreach (Tailored t in todo) try { Work(t, slices); } catch (Exception e) { t.Dead = true; first = first ?? e; }
                foreach (Slice s in slices)
                {
                    if (s.Waist && !s.Ready && s.Edge != null) try { s.Cap = Waist.End(s.Edge, s.Body, false, 11); s.Band = Waist.End(s.Edge, s.Body, true, 12); } catch (Exception e) { first = first ?? e; }
                    s.Ready = true;
                }
                foreach (LoosePart p in loose) try { Work(p, slices); } catch (Exception e) { first = first ?? e; }
                if (first != null) throw first;
            });
            return false;
        }

        private static HashSet<int> Which(Flat f, HashSet<string> names) { var s = new HashSet<int>(); for (int i = 0; i < f.Bones.Length; i++) if (names.Contains(f.Bones[i])) s.Add(i); return s; }

        internal static void Work(Tailored t, Slice[] slices)
        {
            for (int k = t.States.Count - 1; k < slices.Length; k++)
            {
                Slice s = slices[k]; Flat f = t.States[k]; Cutter.Result r = null;
                if (s.Waist)
                {
                    Flat q = t.Head ? null : Waist.Split(f, s, t.Organ > 0, t.Bag);
                    if (q != null) t.Fresh = true;
                    t.States.Add(q ?? f); continue;
                }
                HashSet<int> gone = Which(f, s.Gone);
                int holder = Array.IndexOf(f.Bones, s.Holder), cut = Array.IndexOf(f.Bones, s.CutBone);
                if (f.V.Count > 0 && gone.Count > 0 && (holder >= 0 || cut >= 0) && Enumerable.Range(0, f.V.Count).Any(i => f.Share(i, gone) > .2f))
                {
                    if (s.Chunk) { if (cut >= 0) r = Cutter.Cut(f, f.Binds[cut], s.Body, t.Head ? null : gone, false, true, t.Head, t.Head ? s.Face : null, s.First); }
                    else r = Cutter.Cut(f, f.Binds[holder >= 0 ? holder : cut], holder >= 0 ? s.Body : s.Loose, Which(f, s.Able), false, true, false);
                }
                // The part that comes off does not vanish, it flies apart.
                if (t.Head && s.Limb == Limb.Head && cut >= 0 && f.V.Count > s.ShardSize)
                {
                    Flat off = s.Chunk ? Cutter.Cut(Bent(f, s, cut), f.Binds[cut], s.Body, null, true, true, false).Model : Cutter.Cut(f, f.Binds[cut], s.Loose, Which(f, s.Able), true, true, false).Model;
                    int faces = off.F.Sum(x => x.Count) / 3;
                    if (faces > 40) { s.ShardSize = f.V.Count; s.Shards = Shatter.Break(off, f.Binds[cut], (int)(s.Body.Seed * 100000f) + 7 + slices.Length, s.Chunk ? 2 : 4, s.Chunk ? 1 : 3); }
                }
                if (r == null || !r.Changed) { t.States.Add(f); continue; }
                if (!s.Chunk)
                {
                    if (holder >= 0) Move(r.Model, gone, holder);
                    // The widest layer decides how wide the stump gets.
                    lock (s) { Outline o = holder >= 0 && f.V.Count > s.EdgeSize ? Outline.Of(Near(r.Rim, s.Body), s.Body, true) : null; if (o != null) { s.Edge = o; s.EdgeSize = f.V.Count; } }
                }
                else if (r.Cap != null && f.V.Count > s.EdgeSize) { s.EdgeSize = f.V.Count; s.Cap = r.Cap; s.Band = r.Band; s.FaceBlood = r.Face; s.Edge = r.Edge; }
                t.States.Add(r.Model); t.Fresh = true;
            }
        }

        /// The first cut also bends the face, so its pieces have to come from the bent face too.
        private static Flat Bent(Flat f, Slice s, int cut) { if (!s.First || s.Face == null) return f; Flat c = f.Copy(); s.Face.Bend(c, f.Binds[cut]); return c; }

        private static void Work(LoosePart p, Slice[] slices)
        {
            int k = Array.IndexOf(slices, p.Slice);
            if (p.From == null || p.From.Dead || k < 0 || k >= p.From.States.Count) return;
            Slice s = p.Slice; Flat f = p.From.States[k]; int cut = Array.IndexOf(f.Bones, s.CutBone);
            if (cut < 0) return;
            Cutter.Result r = Cutter.Cut(f, f.Binds[cut], s.Loose, Which(f, s.Able), true, true, false);
            if (!r.Changed) return;
            HashSet<int> gone = Which(f, s.Gone), rest = new HashSet<int>(Enumerable.Range(0, f.Bones.Length).Where(i => !gone.Contains(i)));
            Move(r.Model, rest, cut);
            Outline o = f.V.Count > s.LooseSize ? Outline.Of(Near(r.Rim, s.Loose), s.Loose, true) : null;
            if (o != null) { s.LooseEdge = o; s.LooseSize = f.V.Count; }
            p.Done = r.Model;
        }

        private static List<Vector3> Near(List<Vector3> rim, Break b)
        {
            var o = new List<Vector3>(rim.Count);
            for (int i = 0; i + 1 < rim.Count; i += 2) if (Mathf.Abs(b.Height(rim[i])) < .016f && Mathf.Abs(b.Height(rim[i + 1])) < .016f) { o.Add(rim[i]); o.Add(rim[i + 1]); }
            return o;
        }

        /// Cloth near the cut hangs on both sides of the joint. What stays now follows only the side it stays on.
        internal static void Move(Flat f, HashSet<int> from, int to)
        {
            for (int i = 0; i < f.W.Count; i++)
            {
                BoneWeight w = f.W[i];
                if (from.Contains(w.boneIndex0)) w.boneIndex0 = to;
                if (from.Contains(w.boneIndex1)) w.boneIndex1 = to;
                if (from.Contains(w.boneIndex2)) w.boneIndex2 = to;
                if (from.Contains(w.boneIndex3)) w.boneIndex3 = to;
                f.W[i] = w;
            }
        }

        /// The stump model, stretched to the shape of the sleeve or trouser leg it sits in.
        internal static Mesh Fitted(Mesh model, float radius, Outline o, bool flipped)
        {
            float[] sorted = o.R.OrderBy(q => q).ToArray(); float wide = sorted[sorted.Length / 2] * 1.18f;
            Vector3[] v = model.vertices.Ours(); float tall = o.Mean / radius, z = flipped ? -1f : 1f;
            for (int i = 0; i < v.Length; i++)
            {
                float x0 = v[i].x, z0 = v[i].z * z, deep = Mathf.Max(0f, -v[i].y * tall);
                // Pouches and holsters widen the outline a lot in one place, flesh does not. Below the edge it gets narrow quickly, so it never shows through the cloth.
                float k = Mathf.Min(o.Reach(x0, z0), wide) / radius * (.975f - .34f * Mathf.Clamp01(deep / .03f));
                v[i] = new Vector3(o.Mid.x + x0 * k, v[i].y > 0f ? v[i].y * tall : -deep * .7f, (o.Mid.y + z0 * k) * z);
            }
            var m = new Mesh { name = "OpusFX fitted", vertices = v.Game(), uv = model.uv, triangles = model.triangles };
            // Seams keep their shared normals: only slightly bent, so the old ones still do.
            m.normals = model.normals; m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }

    // ================================================================ bullet holes

    /// How the body was standing or lying when it was hit: every bone, in the world.
    internal class Pose
    {
        internal readonly Dictionary<string, Matrix4x4> Bones = new Dictionary<string, Matrix4x4>(); internal readonly Dictionary<Tailored, Vector3[]> Cloth = new Dictionary<Tailored, Vector3[]>(); internal int Frame;
        internal static Pose Of(IEnumerable<KeyValuePair<string, Transform>> bones)
        {
            var p = new Pose { Frame = Time.frameCount }; foreach (KeyValuePair<string, Transform> b in bones) if (b.Value != null && b.Key.IndexOf("Digit", StringComparison.Ordinal) < 0 && !p.Bones.ContainsKey(b.Key)) p.Bones.Add(b.Key, b.Value.localToWorldMatrix); return p;
        }
    }

    /// One bullet through a body, seen from the bone it hit, so it stays right however the body lies.
    internal class Hole
    {
        internal string Bone; internal Vector3 At, Dir; internal float Power, Size; internal int Seed; internal bool Through; internal float Time;
        internal float Cavity; internal Hole Parent; internal readonly List<Hole> Hits = new List<Hole>(); // an opened chest or belly: how wide, the first one it grew from, and the bullets that went in
        internal float First, Last; internal Flat Back; internal object Open, Worn; internal int Tries;
        internal Pose Pose; internal Vector3 World, Way; internal bool Aimed; internal Vector3 RestAt, RestDir; // the same shot on a body that stands straight, which is how its clothes were made
        internal readonly List<Shell> Shells = new List<Shell>();
        internal Vector3 From { get { return Aimed ? RestAt : At; } } internal Vector3 Along { get { return Aimed ? RestDir : Dir; } }
    }

    /// Cuts a small ragged hole through everything along the bullet's path and builds the torn channel that fits it. Runs on another thread.
    internal static class Punch
    {
        private struct Skin { internal float T; internal bool Front; internal Vector3 N; }
        private class Opening
        {
            internal bool Exit, Big; internal readonly List<Vector3> Rim = new List<Vector3>(); internal float Deep { get { return .022f + (Big ? R * .75f : 0f); } } internal float R, First, Last; internal Vector3 N; internal float[] A = new float[5], O = new float[5];
            /// The same opening in gear. A big one only where the gear lies right on the clothes, a bullet hole all the way through, but small and without flesh.
            internal Opening Over() { var e = new Opening { Exit = Exit, Big = Big, R = Big ? R : Mathf.Min(R * .85f, Exit ? .021f : .0125f), First = Exit ? First : First - (Big ? .075f : .15f), Last = Exit ? Last + (Big ? .075f : .15f) : Last, N = N }; for (int i = 0; i < 5; i++) { e.A[i] = A[i]; e.O[i] = O[i]; } return e; }
            internal float Edge(float a) { float s = 0f; for (int i = 0; i < 5; i++) s += A[i] * Mathf.Sin(a * (i * 2 + 2 + (i > 2 ? 3 : 0)) + O[i]); return R * (1f + s); }
        }

        /// The same holes once more, in a model that was put on later.
        internal static int Again(Tailored t, List<Hole> holes, List<Tailored> all)
        {
            int n = 0; if (t.Dead || t.Head || t.Organ > 0 || t.States.Count == 0) return 0;
            foreach (Hole h in holes)
            {
                List<Opening> open = (t.Gear ? h.Worn : h.Open) as List<Opening>; Flat was = t.States[t.States.Count - 1];
                if (open == null || !Way(was, h.Bone, all, out Matrix4x4 m)) continue;
                Vector3 z = h.Along / h.Along.magnitude, x = Vector3.Cross(z, Mathf.Abs(z.y) < .8f ? Vector3.up : Vector3.right); x /= x.magnitude; Vector3 y = Vector3.Cross(z, x), o = h.From - z * .3f; List<Vector3> P = Shelf<Vector3>.Take(was.V.Count + 400);
                foreach (Vector3 v in was.V) { Vector3 p = m.MultiplyPoint3x4(v) - o; P.Add(new Vector3(Vector3.Dot(p, x), Vector3.Dot(p, y), Vector3.Dot(p, z))); }
                float big = m.m00 * m.m00 + m.m10 * m.m10 + m.m20 * m.m20;
                Flat f = Cut(was, P, open, new Vector3(m.m00 * z.x + m.m10 * z.y + m.m20 * z.z, m.m01 * z.x + m.m11 * z.y + m.m21 * z.z, m.m02 * z.x + m.m12 * z.y + m.m22 * z.z) / big, holes); Shelf<Vector3>.Back(P);
                if (f != null) { t.States[t.States.Count - 1] = f; t.Fresh = true; n++; }
            }
            return n;
        }

        private static Matrix4x4 Back(Matrix4x4 m)
        {
            float a = m.m00, b = m.m01, c = m.m02, d = m.m10, e = m.m11, f = m.m12, g = m.m20, h = m.m21, i = m.m22, det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g); var o = new Matrix4x4(); if (Mathf.Abs(det) < 1e-20f) return Matrix4x4.identity; det = 1f / det;
            o.m00 = (e * i - f * h) * det; o.m01 = (c * h - b * i) * det; o.m02 = (b * f - c * e) * det; o.m10 = (f * g - d * i) * det; o.m11 = (a * i - c * g) * det; o.m12 = (c * d - a * f) * det; o.m20 = (d * h - e * g) * det; o.m21 = (b * g - a * h) * det; o.m22 = (a * e - b * d) * det;
            o.m03 = -(o.m00 * m.m03 + o.m01 * m.m13 + o.m02 * m.m23); o.m13 = -(o.m10 * m.m03 + o.m11 * m.m13 + o.m12 * m.m23); o.m23 = -(o.m20 * m.m03 + o.m21 * m.m13 + o.m22 * m.m23); o.m33 = 1f; return o;
        }

        private static Matrix4x4 Mix(Matrix4x4[] m, BoneWeight w)
        {
            var o = new Matrix4x4(); void Add(int i, float v) { if (v <= 0f) return; Matrix4x4 a = m[i]; o.m00 += a.m00 * v; o.m01 += a.m01 * v; o.m02 += a.m02 * v; o.m03 += a.m03 * v; o.m10 += a.m10 * v; o.m11 += a.m11 * v; o.m12 += a.m12 * v; o.m13 += a.m13 * v; o.m20 += a.m20 * v; o.m21 += a.m21 * v; o.m22 += a.m22 * v; o.m23 += a.m23 * v; }
            Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3); o.m33 = 1f; return o;
        }

        private static bool Now(Flat f, Pose p, out Matrix4x4[] m)
        {
            m = new Matrix4x4[f.Bones.Length]; int known = 0; Matrix4x4 any = default(Matrix4x4);
            for (int i = 0; i < m.Length; i++) if (p.Bones.TryGetValue(f.Bones[i], out Matrix4x4 b)) { m[i] = b * f.Binds[i]; any = m[i]; known++; }
            if (known == 0) return false; for (int i = 0; i < m.Length; i++) if (m[i].m33 == 0f) m[i] = any; return true;
        }

        /// Where on the cloth did it hit? The clothes are bent the way the body was, and the bullet flies through them.
        private static void Aim(List<Tailored> all, Hole h)
        {
            if (h.Parent != null) { h.Aimed = h.Parent.Aimed; h.RestAt = h.Parent.RestAt; h.RestDir = h.Parent.RestDir; return; }
            if (h.Pose == null || h.Aimed) return;
            Vector3 z = h.Way / h.Way.magnitude, x = Vector3.Cross(z, Mathf.Abs(z.y) < .8f ? Vector3.up : Vector3.right); x /= x.magnitude; Vector3 y = Vector3.Cross(z, x), o = h.World; float best = 9f; Flat on = null; int ta = 0, tb = 0, tc = 0; float wa = 0f, wb = 0f, wc = 0f; Tailored which = null;
            foreach (Tailored t in all)
            {
                if (t.Dead || t.Head || t.Gear || t.Low || t.Organ > 0 || t.States.Count == 0) continue;
                Flat f = t.Raw; if (!h.Pose.Cloth.TryGetValue(t, out Vector3[] v))
                {
                    v = null;
                    if (Now(f, h.Pose, out Matrix4x4[] m)) { v = new Vector3[f.V.Count]; for (int i = 0; i < v.Length; i++) { BoneWeight w = f.W[i]; Vector3 p = f.V[i]; Vector3 q = m[w.boneIndex0].MultiplyPoint3x4(p) * w.weight0; if (w.weight1 > 0f) q += m[w.boneIndex1].MultiplyPoint3x4(p) * w.weight1; if (w.weight2 > 0f) q += m[w.boneIndex2].MultiplyPoint3x4(p) * w.weight2; if (w.weight3 > 0f) q += m[w.boneIndex3].MultiplyPoint3x4(p) * w.weight3; v[i] = q; } }
                    h.Pose.Cloth[t] = v;
                }
                if (v == null) continue;
                foreach (List<int> q in f.F)
                    for (int i = 0; i < q.Count; i += 3)
                    {
                        Vector3 a = v[q[i]] - o, b = v[q[i + 1]] - o, c = v[q[i + 2]] - o; float ax = a.x * x.x + a.y * x.y + a.z * x.z, bx = b.x * x.x + b.y * x.y + b.z * x.z, cx = c.x * x.x + c.y * x.y + c.z * x.z;
                        if ((ax > 0f && bx > 0f && cx > 0f) || (ax < 0f && bx < 0f && cx < 0f)) continue;
                        float ay = a.x * y.x + a.y * y.y + a.z * y.z, by = b.x * y.x + b.y * y.y + b.z * y.z, cy = c.x * y.x + c.y * y.y + c.z * y.z, u = bx * cy - by * cx, k = cx * ay - cy * ax, w = ax * by - ay * bx, sum = u + k + w;
                        if ((u < 0f || k < 0f || w < 0f) && (u > 0f || k > 0f || w > 0f) || Mathf.Abs(sum) < 1e-12f) continue;
                        if (Vector3.Dot(Vector3.Cross(b - a, c - a), z) >= 0f) continue; // the far side
                        float deep = (Vector3.Dot(a, z) * u + Vector3.Dot(b, z) * k + Vector3.Dot(c, z) * w) / sum; if (deep < -.16f || deep > .16f) continue;
                        float far = Mathf.Abs(deep + .01f); if (far < best) { best = far; on = f; which = t; ta = q[i]; tb = q[i + 1]; tc = q[i + 2]; wa = u / sum; wb = k / sum; wc = w / sum; }
                    }
            }
            if (on == null || !Way(on, h.Bone, all, out Matrix4x4 to) || !Now(on, h.Pose, out Matrix4x4[] now)) return;
            int near = wa >= wb && wa >= wc ? ta : wb >= wc ? tb : tc; Matrix4x4 rest = Back(Mix(now, on.W[near]));
            Vector3 at = on.V[ta] * wa + on.V[tb] * wb + on.V[tc] * wc, way = to.MultiplyVector(rest.MultiplyVector(z)); if (way.sqrMagnitude < 1e-12f) return;
            h.RestAt = to.MultiplyPoint3x4(at); h.RestDir = way / way.magnitude; h.Aimed = true;
        }

        /// Every point of the wound hangs on the same bones as the cloth next to it, so the two never part.
        private static void Hang(Shell c, List<Tailored> all, Hole h)
        {
            Flat best = null; Matrix4x4 to = default(Matrix4x4); List<int> near = null; Vector3 low = c.V[0], high = c.V[0]; foreach (Vector3 v in c.V) { low = Vector3.Min(low, v); high = Vector3.Max(high, v); }
            Vector3 mid = (low + high) * .5f; float reach = (high - low).magnitude * .5f + .02f; reach *= reach;
            foreach (Tailored t in all)
            {
                if (t.Dead || t.Head || t.Gear || t.Low || t.Organ > 0 || t.States.Count == 0) continue;
                Flat f = t.States[t.States.Count - 1]; if (!Way(f, h.Bone, all, out Matrix4x4 m)) continue; var l = new List<int>();
                for (int i = 0; i < f.V.Count; i++) if ((m.MultiplyPoint3x4(f.V[i]) - mid).sqrMagnitude < reach) l.Add(i);
                if (l.Count > (near == null ? 5 : near.Count)) { near = l; best = f; to = m; }
            }
            if (best == null) return;
            if (near.Count > 260) { int step = near.Count / 200; near = near.Where((q, i) => i % step == 0).ToList(); }
            Vector3[] at = near.Select(i => to.MultiplyPoint3x4(best.V[i])).ToArray(); var used = new Dictionary<int, int>(); var bones = new List<int>(); int Use(int i, float w) { if (w <= 0f) return 0; if (!used.TryGetValue(i, out int k)) { used[i] = k = bones.Count; bones.Add(i); } return k; }
            c.W = new List<BoneWeight>(c.V.Count);
            foreach (Vector3 v in c.V)
            {
                int k = 0; float d = 9f; for (int i = 0; i < at.Length; i++) { float x = at[i].x - v.x, y = at[i].y - v.y, z = at[i].z - v.z, q = x * x + y * y + z * z; if (q < d) { d = q; k = i; } }
                BoneWeight w = best.W[near[k]]; w.boneIndex0 = Use(w.boneIndex0, w.weight0); w.boneIndex1 = Use(w.boneIndex1, w.weight1); w.boneIndex2 = Use(w.boneIndex2, w.weight2); w.boneIndex3 = Use(w.boneIndex3, w.weight3); c.W.Add(w);
            }
            Matrix4x4 back = Back(to); c.Bones = bones.Select(i => best.Bones[i]).ToArray(); c.Binds = bones.Select(i => best.Binds[i] * back).ToArray();
        }

        internal static bool Work(List<Tailored> all, Hole h)
        {
            Aim(all, h);
            var g = new System.Random(h.Seed); float Any(float a, float b) { return a + (b - a) * (float)g.NextDouble(); }
            Vector3 z = h.Along / h.Along.magnitude, x = Vector3.Cross(z, Mathf.Abs(z.y) < .8f ? Vector3.up : Vector3.right); x /= x.magnitude; Vector3 y = Vector3.Cross(z, x), o = h.From - z * .3f;
            var on = new List<KeyValuePair<Tailored, List<Vector3>>>(); var hits = new List<Skin>();
            foreach (Tailored t in all)
            {
                if (t.Dead || t.Head || t.Organ > 0 || t.States.Count == 0) continue;
                Flat f = t.States[t.States.Count - 1];
                if (f.V.Count == 0 || !Way(f, h.Bone, all, out Matrix4x4 m)) continue; List<Vector3> P = Shelf<Vector3>.Take(f.V.Count + 400); // everything as (sideways, upward, along the bullet)
                float a0 = x.x * m.m00 + x.y * m.m10 + x.z * m.m20, a1 = x.x * m.m01 + x.y * m.m11 + x.z * m.m21, a2 = x.x * m.m02 + x.y * m.m12 + x.z * m.m22, a3 = x.x * (m.m03 - o.x) + x.y * (m.m13 - o.y) + x.z * (m.m23 - o.z);
                float b0 = y.x * m.m00 + y.y * m.m10 + y.z * m.m20, b1 = y.x * m.m01 + y.y * m.m11 + y.z * m.m21, b2 = y.x * m.m02 + y.y * m.m12 + y.z * m.m22, b3 = y.x * (m.m03 - o.x) + y.y * (m.m13 - o.y) + y.z * (m.m23 - o.z);
                float c0 = z.x * m.m00 + z.y * m.m10 + z.z * m.m20, c1 = z.x * m.m01 + z.y * m.m11 + z.z * m.m21, c2 = z.x * m.m02 + z.y * m.m12 + z.z * m.m22, c3 = z.x * (m.m03 - o.x) + z.y * (m.m13 - o.y) + z.z * (m.m23 - o.z);
                bool close = false; float around = .11f + h.Cavity * 1.6f; around *= around;
                foreach (Vector3 v in f.V) { float px = a0 * v.x + a1 * v.y + a2 * v.z + a3, py = b0 * v.x + b1 * v.y + b2 * v.z + b3; close |= px * px + py * py < around; P.Add(new Vector3(px, py, c0 * v.x + c1 * v.y + c2 * v.z + c3)); }
                if (!close) { Shelf<Vector3>.Back(P); continue; }
                on.Add(new KeyValuePair<Tailored, List<Vector3>>(t, P));
                if (t.Gear) continue; // flesh belongs to the body, not to what it carries
                foreach (List<int> q in f.F)
                    for (int i = 0; i < q.Count; i += 3)
                    {
                        Vector3 a = P[q[i]], b = P[q[i + 1]], c = P[q[i + 2]];
                        float u = b.x * c.y - b.y * c.x, v = c.x * a.y - c.y * a.x, w = a.x * b.y - a.y * b.x, s = u + v + w;
                        if ((u < 0f || v < 0f || w < 0f) && (u > 0f || v > 0f || w > 0f) || Mathf.Abs(s) < 1e-12f) continue;
                        if ((u < 0f || v < 0f || w < 0f) && (u > 0f || v > 0f || w > 0f)) continue; Vector3 n = Vector3.Cross(b - a, c - a); hits.Add(new Skin { T = (a.z * u + b.z * v + c.z * w) / s, Front = n.z < 0f, N = n / Mathf.Max(1e-12f, n.magnitude) });
                    }
            }
            void Free() { foreach (KeyValuePair<Tailored, List<Vector3>> q in on) Shelf<Vector3>.Back(q.Value); }
            if (hits.Count == 0 && h.Parent == null) { Free(); return false; }
            hits.Sort((p, q) => p.T.CompareTo(q.T));
            var open = new List<Opening>();
            Opening Group(bool front, float from, float to)
            {
                Opening e = null;
                foreach (Skin q in hits)
                {
                    if (q.Front != front || q.T < from || q.T > to) continue;
                    if (e == null) { e = new Opening { First = q.T, Last = q.T, N = q.N }; continue; }
                    if (q.T - e.Last > .035f) break;
                    e.Last = q.T; if (front) e.N = q.N; // going in, the last layer is the skin; coming out, the first one is
                }
                return e;
            }
            Opening enter = Group(true, .3f - .17f, .3f + .13f);
            if (h.Parent != null) enter = new Opening { First = h.Parent.First, Last = h.Parent.Last, N = -Vector3.forward }; // the skin there is gone already
            if (enter == null && h.Cavity > 0f) enter = new Opening { First = .3f, Last = .3f, N = -Vector3.forward }; // torn open right where a hole was
            if (enter == null)
            {
                // It went into a hole that is there already. It can still come out on the other side.
                if (!h.Through) { Free(); return false; }
                enter = new Opening { First = .3f, Last = .3f, R = -1f };
            }
            if (enter.R >= 0f) { enter.R = h.Cavity > 0f ? h.Cavity * h.Size : (.0085f + .0030f * h.Power) * Any(.88f, 1.15f) * h.Size; enter.Big = h.Cavity > 0f; open.Add(enter); h.First = enter.First; h.Last = enter.Last; }
            Opening leave = h.Through && h.Cavity <= 0f ? Group(false, enter.Last + .05f, enter.Last + .5f) : null;
            if (leave != null) { leave.Exit = true; leave.R = (.013f + .0155f * h.Power) * Any(.8f, 1.25f) * h.Size; open.Add(leave); }
            if (open.Count == 0) { Free(); return false; }
            foreach (Opening e in open)
                for (int i = 0; i < 5; i++) { e.A[i] = Any(.03f, e.Exit ? .13f : e.Big ? .11f : .08f) / (1f + i * .45f); e.O[i] = Any(0f, 6.28f); }

            List<Opening> worn = open.Select(e => e.Over()).ToList(); h.Open = open; h.Worn = worn;
            foreach (KeyValuePair<Tailored, List<Vector3>> q in on)
            {
                Flat was = q.Key.States[q.Key.States.Count - 1]; Way(was, h.Bone, all, out Matrix4x4 m); float big = m.m00 * m.m00 + m.m10 * m.m10 + m.m20 * m.m20;
                Flat f = Cut(was, q.Value, q.Key.Gear ? worn : open, new Vector3(m.m00 * z.x + m.m10 * z.y + m.m20 * z.z, m.m01 * z.x + m.m11 * z.y + m.m21 * z.z, m.m02 * z.x + m.m12 * z.y + m.m22 * z.z) / big, all); Shelf<Vector3>.Back(q.Value);
                if (f != null) { q.Key.States[q.Key.States.Count - 1] = f; q.Key.Fresh = true; }
            }
            if (h.Cavity > 0f && h.Parent == null) h.Back = Lining(all);
            bool trunk = h.Bone.Contains("Spine") || h.Bone.Contains("Pelvis");
            foreach (Opening e in open) { Shell c = e.Big ? Mouth(e, o, x, y, z, Any) : Channel(e, o, x, y, z, Any); if (c != null) { c.Out = e.Exit; c.Wide = e.Big; c.R = e.R; c.Mid = o + z * (e.Exit ? e.Last : e.First); Vector3 way = e.Exit ? z : -z, flat = x * e.N.x + y * e.N.y + z * e.N.z; if (Vector3.Dot(flat, way) < 0f) flat = -flat; c.Look = flat.sqrMagnitude > .2f ? flat / flat.magnitude + way * .4f : way; Hang(c, all, h); h.Shells.Add(c); } }
            foreach (Tailored t in all)
            {
                if (t.Organ == 0 || t.Organ > 2 || !trunk || t.Dead || t.States.Count == 0 || !Way(t.States[t.States.Count - 1], h.Bone, all, out Matrix4x4 m)) continue;
                Flat f = Shoot(t, h, m, o, x, y, z, all);
                if (f != null) { t.States[t.States.Count - 1] = f; t.Fresh = true; }
            }
            return true;
        }

        /// From a model to the bone. A vest may not hang on that very bone; then it goes by way of a bone it shares with something that does.
        private static bool Way(Flat f, string bone, List<Tailored> all, out Matrix4x4 m)
        {
            int k = Array.IndexOf(f.Bones, bone); m = default(Matrix4x4);
            if (k >= 0) { m = f.Binds[k]; return true; }
            foreach (Tailored t in all)
            {
                if (t.States.Count == 0) continue;
                Flat a = t.States[0]; int i = Array.IndexOf(a.Bones, bone);
                if (i < 0) continue;
                for (int j = 0; j < f.Bones.Length; j++) { int n = Array.IndexOf(a.Bones, f.Bones[j]); if (n >= 0) { m = a.Binds[i] * a.Binds[n].inverse * f.Binds[j]; return true; } }
            }
            return false;
        }

        /// The clothes turned inside out, a little smaller and only around the trunk. Seen through an opening it is the wall of the body, however wide the jacket is.
        private static Flat Lining(List<Tailored> all)
        {
            Tailored best = null; int most = 0; var trunk = new HashSet<string> { "Base HumanPelvis", "Base HumanSpine1", "Base HumanSpine2", "Base HumanSpine3", "Base HumanRibcage", "Base HumanNeck", "Base HumanLCollarbone", "Base HumanRCollarbone" };
            HashSet<int> Of(Flat q) { var o = new HashSet<int>(); for (int i = 0; i < q.Bones.Length; i++) if (trunk.Contains(q.Bones[i])) o.Add(i); return o; }
            foreach (Tailored t in all)
            {
                if (t.Dead || t.Head || t.Gear || t.Organ > 0 || t.States.Count == 0 || Array.IndexOf(t.States[0].Bones, "Base HumanSpine3") < 0) continue;
                Flat q = t.States[0]; HashSet<int> on = Of(q); int n = 0; float low = 9f, high = -9f; int k = Array.IndexOf(q.Bones, "Base HumanSpine3");
                for (int i = 0; i < q.V.Count; i += 3) if (q.Share(i, on) > .6f) { n++; float y = q.Binds[k].MultiplyPoint3x4(q.V[i]).x; low = Mathf.Min(low, y); high = Mathf.Max(high, y); }
                if (high - low > .42f && n > most) { most = n; best = t; } // a whole jacket or shirt, not a pouch
            }
            if (best == null) return null;
            Flat f = best.States[best.States.Count - 1].Copy(); HashSet<int> mine = Of(f); int b = Array.IndexOf(f.Bones, "Base HumanSpine3"); Matrix4x4 m = f.Binds[b]; float size = Mathf.Sqrt(m.m00 * m.m00 + m.m10 * m.m10 + m.m20 * m.m20);
            // Only what faces away from the middle of the body. Button folds and pocket linings look inward and would hang in the opening.
            bool Outside(int i, int j, int k)
            {
                Vector3 p = m.MultiplyPoint3x4(f.V[i]), n = Vector3.Cross(m.MultiplyPoint3x4(f.V[j]) - p, m.MultiplyPoint3x4(f.V[k]) - p); float fy = p.y - (.2806f - .1595f * (1.2845f - p.x)), fz = p.z - .0135f;
                return n.y * fy + n.z * fz > .25f * Mathf.Sqrt(fy * fy + fz * fz) * n.magnitude;
            }
            for (int s = 0; s < f.F.Length; s++)
            {
                var keep = new List<int>(f.F[s].Count);
                for (int i = 0; i < f.F[s].Count; i += 3) { int x = f.F[s][i], y = f.F[s][i + 1], z = f.F[s][i + 2]; if (Outside(x, y, z) && f.Share(x, mine) > .35f && f.Share(y, mine) > .35f && f.Share(z, mine) > .35f) { keep.Add(x); keep.Add(z); keep.Add(y); } }
                f.F[s] = keep;
            }
            for (int i = 0; i < f.V.Count; i++) { f.V[i] -= f.N[i] * (.007f / size); f.N[i] = -f.N[i]; f.U[i] *= 3f; }
            f.Tidy();
            return f;
        }

        private static float Field(Vector3 p, List<Opening> open)
        {
            float best = -.06f;
            foreach (Opening e in open)
            {
                if (p.z < e.First - e.Deep || p.z > e.Last + e.Deep) continue;
                best = Mathf.Max(best, e.Edge(Mathf.Atan2(p.y, p.x)) - Mathf.Sqrt(p.x * p.x + p.y * p.y));
            }
            return best;
        }

        private static float Near(Vector3 a, Vector3 b) { float x = b.x - a.x, y = b.y - a.y, l = x * x + y * y, t = l < 1e-12f ? 0f : Mathf.Clamp01(-(a.x * x + a.y * y) / l); x = a.x + x * t; y = a.y + y * t; return Mathf.Sqrt(x * x + y * y); }

        private static Flat Own(Flat src, object owner) { if (owner != null && src.Owner == owner) return src; Flat f = src.Copy(); f.Owner = owner; return f; }

        /// Takes the cloth around the hole out, cuts that, and puts it back. The rest of the jacket is not even looked at.
        private static Flat Cut(Flat src, List<Vector3> P, List<Opening> open, Vector3 along, object owner)
        {
            bool Touches(Vector3 a, Vector3 b, Vector3 c, float more, out float r)
            {
                r = 0f; float low = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), high = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                foreach (Opening e in open)
                {
                    if (high < e.First - e.Deep || low > e.Last + e.Deep) continue;
                    float reach = e.R * more;
                    if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > reach || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < -reach || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > reach || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < -reach) continue;
                    float u = b.x * c.y - b.y * c.x, v = c.x * a.y - c.y * a.x, w = a.x * b.y - a.y * b.x; bool inside = (u >= 0f && v >= 0f && w >= 0f) || (u <= 0f && v <= 0f && w <= 0f);
                    if (inside || Mathf.Min(Near(a, b), Mathf.Min(Near(b, c), Near(c, a))) < reach) { r = e.R; return true; }
                }
                return false;
            }
            float wide = 0f, low = 9f, high = -9f; foreach (Opening e in open) { wide = Mathf.Max(wide, e.R * 1.8f); low = Mathf.Min(low, e.First - e.Deep); high = Mathf.Max(high, e.Last + e.Deep); }
            bool Beside(Vector3 a, Vector3 b, Vector3 c) { return (a.x > wide && b.x > wide && c.x > wide) || (a.x < -wide && b.x < -wide && c.x < -wide) || (a.y > wide && b.y > wide && c.y > wide) || (a.y < -wide && b.y < -wide && c.y < -wide) || (a.z < low && b.z < low && c.z < low) || (a.z > high && b.z > high && c.z > high); }
            List<int> take = Shelf<int>.Take(600); bool any = false;
            for (int s = 0; s < src.F.Length; s++)
            {
                List<int> q = src.F[s];
                for (int i = 0; i < q.Count; i += 3)
                {
                    Vector3 a = P[q[i]], b = P[q[i + 1]], c = P[q[i + 2]]; if (Beside(a, b, c) || !Touches(a, b, c, 1.8f, out _)) continue;
                    take.Add(s); take.Add(i); if (!any) any = Touches(a, b, c, 1.35f, out _);
                }
            }
            if (!any) { Shelf<int>.Back(take); return null; }
            Flat f = Own(src, owner); var g = new Flat { F = new List<int>[f.F.Length], Bones = f.Bones, Binds = f.Binds }; List<Vector3> Q = Shelf<Vector3>.Take(take.Count * 2); var map = new Dictionary<int, int>(); var back = new List<int>();
            for (int s = 0; s < g.F.Length; s++) g.F[s] = Shelf<int>.Take(64);
            for (int k = 0; k < take.Count; k += 2)
                for (int j = 0; j < 3; j++)
                {
                    int i = f.F[take[k]][take[k + 1] + j];
                    if (!map.TryGetValue(i, out int m)) { map[i] = m = g.V.Count; back.Add(i); g.V.Add(f.V[i]); g.N.Add(f.N[i]); g.T.Add(f.T[i]); g.U.Add(f.U[i]); g.W.Add(f.W[i]); Q.Add(P[i]); }
                    g.F[take[k]].Add(m);
                }
            // Out with the old triangles: the last one takes the place of the one that goes.
            for (int k = take.Count - 2; k >= 0; k -= 2) { List<int> q = f.F[take[k]]; int i = take[k + 1], z = q.Count - 3; q[i] = q[z]; q[i + 1] = q[z + 1]; q[i + 2] = q[z + 2]; q.RemoveRange(z, 3); }
            Shelf<int>.Back(take); Carve(g, Q, open, along); Shelf<Vector3>.Back(Q);
            int had = back.Count; for (int i = 0; i < had; i++) f.V[back[i]] = g.V[i];
            for (int i = had; i < g.V.Count; i++) { back.Add(f.V.Count); f.V.Add(g.V[i]); f.N.Add(g.N[i]); f.T.Add(g.T[i]); f.U.Add(g.U[i]); f.W.Add(g.W[i]); }
            for (int s = 0; s < g.F.Length; s++) { List<int> q = f.F[s]; foreach (int i in g.F[s]) q.Add(back[i]); Shelf<int>.Back(g.F[s]); }
            return f;
        }

        private static void Carve(Flat f, List<Vector3> P, List<Opening> open, Vector3 along)
        {
            bool Touches(Vector3 a, Vector3 b, Vector3 c, float more, out float r)
            {
                r = 0f; float low = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), high = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                foreach (Opening e in open)
                {
                    if (high < e.First - e.Deep || low > e.Last + e.Deep) continue;
                    float reach = e.R * more;
                    if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > reach || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < -reach || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > reach || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < -reach) continue;
                    float u = b.x * c.y - b.y * c.x, v = c.x * a.y - c.y * a.x, w = a.x * b.y - a.y * b.x; bool inside = (u >= 0f && v >= 0f && w >= 0f) || (u <= 0f && v <= 0f && w <= 0f);
                    if (inside || Mathf.Min(Near(a, b), Mathf.Min(Near(b, c), Near(c, a))) < reach) { r = e.R; return true; }
                }
                return false;
            }
            for (int pass = 0; pass < 6; pass++)
            {
                var mid = new Dictionary<long, int>(); bool split = false;
                int Half(int i, int j) { long k = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i; if (!mid.TryGetValue(k, out int m)) { mid[k] = m = f.Middle(i, j, .5f); f.W[m] = Blend(f.W[i], f.W[j]); P.Add((P[i] + P[j]) * .5f); } return m; }
                for (int s = 0; s < f.F.Length; s++)
                {
                    List<int> q = f.F[s]; List<int> n = null;
                    for (int i = 0; i < q.Count; i += 3)
                    {
                        int a = q[i], b = q[i + 1], c = q[i + 2];
                        if (Touches(P[a], P[b], P[c], 1.6f, out float r))
                        {
                            float most = Mathf.Max(r * .42f, .0032f);
                            if (Mathf.Max((P[a] - P[b]).sqrMagnitude, Mathf.Max((P[b] - P[c]).sqrMagnitude, (P[c] - P[a]).sqrMagnitude)) > most * most)
                            {
                                if (n == null) { n = Shelf<int>.Take(q.Count + 600); for (int k = 0; k < i; k++) n.Add(q[k]); }
                                int ab = Half(a, b), bc = Half(b, c), ca = Half(c, a); split = true;
                                n.Add(a); n.Add(ab); n.Add(ca); n.Add(ab); n.Add(b); n.Add(bc); n.Add(ca); n.Add(bc); n.Add(c); n.Add(ab); n.Add(bc); n.Add(ca); continue;
                            }
                        }
                        if (n != null) { n.Add(a); n.Add(b); n.Add(c); }
                    }
                    if (n != null) { f.F[s] = n; Shelf<int>.Back(q); }
                }
                if (!split) break;
            }
            List<float> D = Shelf<float>.Take(P.Count + 200), E = Shelf<float>.Take(P.Count + 200);
            foreach (Vector3 p in P) { D.Add(Field(p, open)); E.Add(1f); }
            var rim = new List<Vector3>(); Cutter.Clip(f, P, D, E, null, rim); Shelf<float>.Back(D); Shelf<float>.Back(E);
            if (open[0].Big) foreach (Vector3 p in rim) if (p.z < open[0].Last + open[0].Deep) open[0].Rim.Add(p);
            // The bullet pushes the cloth in where it enters, and tears it outward in rags where it leaves.
            for (int i = 0; i < f.V.Count; i++)
                foreach (Opening e in open)
                {
                    Vector3 p = P[i]; if (p.z < e.First - e.Deep || p.z > e.Last + e.Deep) continue;
                    float a = Mathf.Atan2(p.y, p.x), edge = e.Edge(a), t = 1f - (Mathf.Sqrt(p.x * p.x + p.y * p.y) - edge) / (edge * (e.Exit ? .75f : e.Big ? .3f : .5f));
                    if (t <= 0f) continue;
                    t = Mathf.Min(1f, t); float rag = .5f + .5f * Mathf.Sin(a * 7f + e.O[1]) * Mathf.Sin(a * 4f + e.O[2]);
                    f.V[i] += along * (t * t * (e.Exit ? Mathf.Min(.009f, e.R * .30f) * (.25f + rag) : e.Big ? -.005f * rag : .0022f));
                }
        }

        /// The middle of an edge hangs on the bones of both ends, or a crack opens next to it when the body bends.
        private static BoneWeight Blend(BoneWeight a, BoneWeight b)
        {
            var id = new int[8]; var w = new float[8]; int n = 0;
            void Add(int i, float v) { if (v <= 0f) return; for (int k = 0; k < n; k++) if (id[k] == i) { w[k] += v * .5f; return; } id[n] = i; w[n++] = v * .5f; }
            Add(a.boneIndex0, a.weight0); Add(a.boneIndex1, a.weight1); Add(a.boneIndex2, a.weight2); Add(a.boneIndex3, a.weight3); Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
            for (int i = 0; i < Mathf.Min(4, n); i++) for (int k = i + 1; k < n; k++) if (w[k] > w[i]) { float v = w[i]; w[i] = w[k]; w[k] = v; int t = id[i]; id[i] = id[k]; id[k] = t; }
            float s = Mathf.Max(1e-6f, w[0] + w[1] + w[2] + w[3]);
            return new BoneWeight { boneIndex0 = id[0], boneIndex1 = id[1], boneIndex2 = id[2], boneIndex3 = id[3], weight0 = w[0] / s, weight1 = w[1] / s, weight2 = w[2] / s, weight3 = w[3] / s };
        }

        /// The edge of an opened chest or belly: torn skin, fat and meat all around, and nothing at the bottom, so the inside shows.
        private static Shell Mouth(Opening e, Vector3 o, Vector3 x, Vector3 y, Vector3 z, Func<float, float, float> any)
        {
            const int n = 72; var low = new float[n]; var high = new float[n]; var seen = new bool[n]; int known = 0;
            foreach (Vector3 p in e.Rim)
            {
                int i = ((int)Mathf.Floor(Mathf.Atan2(p.y, p.x) / (2f * Mathf.PI) * n) % n + n) % n;
                if (!seen[i]) { seen[i] = true; known++; low[i] = high[i] = p.z; } else { low[i] = Mathf.Min(low[i], p.z); high[i] = Mathf.Max(high[i], p.z); }
            }
            if (known < n / 5) return null;
            for (int i = 0; i < n; i++)
            {
                if (seen[i]) continue;
                int a = 1, b = 1; while (!seen[(i - a + n) % n]) a++; while (!seen[(i + b) % n]) b++;
                float t = a / (float)(a + b); low[i] = Mathf.Lerp(low[(i - a + n) % n], low[(i + b) % n], t); high[i] = Mathf.Lerp(high[(i - a + n) % n], high[(i + b) % n], t);
            }
            var s = new Shell(); var jag = new float[n]; for (int i = 0; i < n; i++) jag[i] = any(0f, 1f); float p1 = any(0f, 6.28f), p2 = any(0f, 6.28f);
            Vector3[] ring = { new Vector3(1.05f, -2f, .97f), new Vector3(.985f, -1f, .84f), new Vector3(.985f, .001f, .765f), new Vector3(1.0f, .008f, .66f), new Vector3(1.02f, .017f, .52f), new Vector3(.985f, .026f, .38f), new Vector3(1.05f, .036f, .22f), new Vector3(1.30f, .048f, .06f) };
            for (int k = 0; k < ring.Length; k++)
                for (int i = 0; i <= n; i++)
                {
                    int j = i % n; float a = (j + .5f) * 2f * Mathf.PI / n, r = e.Edge(a) * ring[k].x, d = ring[k].y, rag = .5f + .5f * Mathf.Sin(a * 7f + e.O[1]) * Mathf.Sin(a * 4f + e.O[2]);
                    if (k == 0) r += .0022f + .0035f * jag[j];
                    if (d > .002f) { float lump = Mathf.Sin(a * 5f + p1 + k * 1.3f) * .5f + Mathf.Sin(a * 13f + p2 + k * 2f) * .35f + (jag[(j * 3 + k * 5) % n] - .5f) * .5f; r += lump * .0055f; d += lump * .0035f; }
                    float up = (low[j] + low[(j + 1) % n] + low[(j + n - 1) % n]) / 3f - .005f * rag, skin = (high[j] + high[(j + 1) % n] + high[(j + n - 1) % n]) / 3f;
                    s.Add(o + x * (Mathf.Cos(a) * r) + y * (Mathf.Sin(a) * r) + z * (d <= -2f ? up + .0008f : d <= -1f ? up - .0012f : skin + d), new Vector2(i / (float)n * 6f, ring[k].z));
                }
            for (int k = 0; k + 1 < ring.Length; k++) for (int i = 0; i < n; i++) { int a = k * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1; s.Tri(a, b, c); s.Tri(b, d, c); }
            // The walls look toward the middle.
            int w = 3 * (n + 1); Vector3 way = Vector3.Cross(s.V[w + 1] - s.V[w], s.V[w + n + 1] - s.V[w]), mid = o + z * high[0];
            if (Vector3.Dot(way, mid - s.V[w] + z * Vector3.Dot(s.V[w] - mid, z)) < 0f) for (int i = 0; i < s.F.Count; i += 3) { int v = s.F[i + 1]; s.F[i + 1] = s.F[i + 2]; s.F[i + 2] = v; }
            s.Smooth();
            return s;
        }

        /// What bullets do in there: ribs break, organs get torn.
        private static Flat Shoot(Tailored t, Hole h, Matrix4x4 m, Vector3 o, Vector3 x, Vector3 y, Vector3 z, object owner)
        {
            Flat src = t.States[t.States.Count - 1], f = null; int n = src.V.Count; if (t.Organ > 2) return null; List<Vector3> q = Shelf<Vector3>.Take(n);
            for (int i = 0; i < n; i++) q.Add(m.MultiplyPoint3x4(src.V[i]));
            try {
            var ways = new List<KeyValuePair<Vector4, Vector3>>(); // where from and how wide, which way
            if (h.Cavity <= 0f) ways.Add(new KeyValuePair<Vector4, Vector3>(new Vector4(o.x, o.y, o.z, .012f + .008f * h.Power), z));
            foreach (Hole b in h.Hits) if (b.Bone == h.Bone) { Vector3 d = b.Dir / b.Dir.magnitude, c = b.At - d * .3f; ways.Add(new KeyValuePair<Vector4, Vector3>(new Vector4(c.x, c.y, c.z, .012f + .008f * b.Power), d)); }
            if (t.Organ == 1)
            {
                var sum = new Dictionary<int, Vector4>(); var gone = new HashSet<int>();
                for (int i = 0; i < n; i++) { int id = Mathf.FloorToInt(src.U[i].y); sum.TryGetValue(id, out Vector4 v); sum[id] = v + new Vector4(q[i].x, q[i].y, q[i].z, 1f); }
                foreach (KeyValuePair<int, Vector4> p in sum)
                {
                    Vector3 c = new Vector3(p.Value.x, p.Value.y, p.Value.z) / p.Value.w; Vector3 l = c - o; float deep = Vector3.Dot(l, z), side = (l - z * deep).magnitude;
                    if (h.Cavity > 0f && deep < h.Last + .085f && side < h.Cavity * h.Size * .50f) gone.Add(p.Key);
                    foreach (var w in ways) { l = c - (Vector3)w.Key; if ((l - w.Value * Vector3.Dot(l, w.Value)).magnitude < w.Key.w * .95f) gone.Add(p.Key); }
                }
                if (gone.Count == 0) return null;
                f = Own(src, owner);
                for (int s = 0; s < f.F.Length; s++) { var keep = new List<int>(f.F[s].Count); for (int i = 0; i < f.F[s].Count; i += 3) if (!gone.Contains(Mathf.FloorToInt(f.U[f.F[s][i]].y))) { keep.Add(f.F[s][i]); keep.Add(f.F[s][i + 1]); keep.Add(f.F[s][i + 2]); } f.F[s] = keep; }
                f.Tidy(); return f;
            }
            if (t.Organ != 2 || ways.Count == 0) return null;
            Matrix4x4 r = m; float big = r.m00 * r.m00 + r.m10 * r.m10 + r.m20 * r.m20; var moved = new HashSet<int>(); int number = 0;
            foreach (var w in ways)
            {
                Vector3 d = w.Value, along = new Vector3(r.m00 * d.x + r.m10 * d.y + r.m20 * d.z, r.m01 * d.x + r.m11 * d.y + r.m21 * d.z, r.m02 * d.x + r.m12 * d.y + r.m22 * d.z) / big; float wide = w.Key.w * 1.6f, seed = h.Seed % 97 + number++;
                for (int i = 0; i < n; i++)
                {
                    Vector3 l = q[i] - (Vector3)w.Key; float deep = Vector3.Dot(l, d); l -= d * deep; float a = l.magnitude;
                    if (a > wide || deep < 0f || deep > .62f) continue;
                    Vector3 nn = src.N[i]; bool front = Vector3.Dot(nn, along) < .15f;
                    if (f == null) f = Own(src, owner);
                    float k = 1f - a / wide; k = k * k * (3f - 2f * k); float lump = .7f + .5f * Mathf.Sin(q[i].x * 310f + seed) * Mathf.Sin(q[i].y * 270f + seed * 2f) + .25f * Mathf.Sin(q[i].z * 520f + seed);
                    f.V[i] += along * (k * lump * (front ? .026f : .012f)); moved.Add(i);
                }
            }
            if (f == null) return null;
            // New bumps need new normals.
            var turn = new Dictionary<long, Vector3>();
            foreach (List<int> l in f.F)
                for (int i = 0; i < l.Count; i += 3)
                {
                    if (!moved.Contains(l[i]) && !moved.Contains(l[i + 1]) && !moved.Contains(l[i + 2])) continue;
                    Vector3 c = Vector3.Cross(f.V[l[i + 1]] - f.V[l[i]], f.V[l[i + 2]] - f.V[l[i]]);
                    for (int k = 0; k < 3; k++) { long key = Shell.Key(f.V[l[i + k]]); turn.TryGetValue(key, out Vector3 v); turn[key] = v + c; }
                }
            foreach (int i in moved) if (turn.TryGetValue(Shell.Key(f.V[i]), out Vector3 v) && v.sqrMagnitude > 0f) f.N[i] = v / v.magnitude;
            return f;
            } finally { Shelf<Vector3>.Back(q); }
        }

        /// The inside of a hole: torn edge, meat, and dark at the bottom. In the bone's own space.
        private static Shell Channel(Opening e, Vector3 o, Vector3 x, Vector3 y, Vector3 z, Func<float, float, float> any)
        {
            int n = e.Exit ? 44 : 24; float inward = e.Exit ? -1f : 1f, deep = e.Exit ? Mathf.Clamp(e.R * 1.35f, .018f, .055f) : Mathf.Clamp(e.R * 2.6f, .02f, .045f);
            float skin = e.Exit ? e.First : e.Last, top = e.Exit ? e.Last : e.First, tilt = Mathf.Abs(e.N.z) < .35f ? .35f * Mathf.Sign(e.N.z == 0f ? 1f : e.N.z) : e.N.z;
            var s = new Shell(); float p1 = any(0f, 6.28f), p2 = any(0f, 6.28f), p3 = any(0f, 6.28f);
            var jag = new float[n]; for (int i = 0; i < n; i++) jag[i] = any(0f, 1f);
            // radius, depth below the skin (below zero = above the outermost layer), place on the picture
            var ring = new List<Vector3>();
            if (e.Exit) { ring.Add(new Vector3(1.09f, -2f, .97f)); ring.Add(new Vector3(1.00f, -1f, .86f)); ring.Add(new Vector3(.93f, -.5f, .79f)); } else { ring.Add(new Vector3(1.13f, -2f, .97f)); ring.Add(new Vector3(.94f, -1f, .82f)); }
            ring.Add(new Vector3(.99f, .0015f, .74f)); ring.Add(new Vector3(1.10f, deep * .28f, .58f)); ring.Add(new Vector3(1.0f, deep * .52f, .40f)); ring.Add(new Vector3(.74f, deep * .76f, .22f)); ring.Add(new Vector3(.42f, deep * .90f, .10f));
            for (int k = 0; k < ring.Count; k++)
                for (int i = 0; i <= n; i++)
                {
                    int j = i % n; float a = j * 2f * Mathf.PI / n, r = e.Edge(a) * ring[k].x, d = ring[k].y;
                    if (k == 0) r *= 1f + (e.Exit ? .24f : .17f) * (jag[j] + jag[(j + 1) % n]);
                    if (d > .002f) { float lump = Mathf.Sin(a * 3f + p1 + k) * .10f + Mathf.Sin(a * 7f + p2 + k * 2f) * .07f + (jag[(j * 3 + k * 5) % n] - .5f) * .10f; r *= 1f + lump; d *= 1f + .8f * lump; }
                    float px = Mathf.Cos(a) * r, py = Mathf.Sin(a) * r, bend = Mathf.Clamp(-(e.N.x * px + e.N.y * py) / tilt, -r * 1.3f, r * 1.3f);
                    float t = d <= -2f ? top - inward * (e.Exit ? .0004f + .7f * Mathf.Min(.009f, e.R * .30f) * (.25f + .5f + .5f * Mathf.Sin(a * 7f + e.O[1]) * Mathf.Sin(a * 4f + e.O[2])) : .0005f) : d <= -1f ? top - inward * (e.Exit ? .0012f + Mathf.Min(.009f, e.R * .30f) * (.25f + .5f + .5f * Mathf.Sin(a * 7f + e.O[1]) * Mathf.Sin(a * 4f + e.O[2])) : -.0010f) : d < 0f ? top - inward * .0008f : skin + inward * d;
                    t += bend * (d > .01f ? Mathf.Max(0f, 1f - d / deep) : 1f);
                    s.Add(o + x * px + y * py + z * t, new Vector2(i / (float)n * (e.Exit ? 3f : 1f), ring[k].z));
                }
            float cx = e.R * any(-.22f, .22f), cy = e.R * any(-.22f, .22f); int mid = s.Add(o + x * cx + y * cy + z * (skin + inward * deep), new Vector2(.5f, .01f));
            for (int k = 0; k + 1 < ring.Count; k++) for (int i = 0; i < n; i++) { int a = k * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1; if (e.Exit) { s.Tri(a, c, b); s.Tri(b, c, d); } else { s.Tri(a, b, c); s.Tri(b, d, c); } }
            for (int i = 0; i < n; i++) { int a = (ring.Count - 1) * (n + 1) + i; if (e.Exit) s.Tri(a, mid, a + 1); else s.Tri(a, a + 1, mid); }
            // It has to face whoever looks into the hole.
            Vector3 way = Vector3.Cross(s.V[s.F[s.F.Count - 2]] - s.V[s.F[s.F.Count - 3]], s.V[s.F[s.F.Count - 1]] - s.V[s.F[s.F.Count - 3]]);
            if (Vector3.Dot(way, z) * inward > 0f) for (int i = 0; i < s.F.Count; i += 3) { int v = s.F[i + 1]; s.F[i + 1] = s.F[i + 2]; s.F[i + 2] = v; }
            s.Smooth();
            return s;
        }
    }

    // ================================================================ gore around the wounds

    /// Blood and torn flesh in the clothes themselves. The game has a painter that draws into the picture of whatever somebody
    /// wears; this one gives it other things to paint: torn meat around a hole, cloth that soaks through, blood that runs down.
    internal static class Gore
    {
        private class Stain
        {
            internal Body Body; internal Transform Bone; internal Vector3 At, Look; internal float R, Full, Next, Turn, TurnSoak; internal int Kind, Step; internal string Pic, Soak; internal object Of; internal Job Wet, Raw;
            internal Vector3 World { get { return Bone.TransformPoint(At); } }
        }
        private class Run { internal Body Body; internal Transform Bone; internal Vector3 At, Look; internal float Wide, Next, Slow, Lean; internal int Left; }
        internal class Job { internal Transform Bone; internal Vector3 At, Look; internal string Pic; internal float Wide, High, Deep, Turn; internal bool Down, Old; internal Vector3 Way; }
        /// Everything painted on one body, in order. Each piece of clothing knows how far it is: what shows up later, like the simpler model for a distance, catches up.
        internal class Book { internal readonly List<Job> All = new List<Job>(); internal readonly Dictionary<SkinnedMeshRenderer, int> Read = new Dictionary<SkinnedMeshRenderer, int>(); internal int Had = -1, Behind; internal float Fresh; internal List<SkinnedMeshRenderer> Clothes; internal readonly HashSet<SkinnedMeshRenderer> Thick = new HashSet<SkinnedMeshRenderer>(); internal float LookAt; }
        private static readonly int _decal = Shader.PropertyToID("_Decal"), _point = Shader.PropertyToID("_Point"), _right = Shader.PropertyToID("_Right"), _fwd = Shader.PropertyToID("_Fwd"), _up = Shader.PropertyToID("_Up"), _decalsTex = Shader.PropertyToID("_DecalsTex"), _power = Shader.PropertyToID("_DecalPower");
        private static readonly List<Stain> _stains = new List<Stain>(); private static readonly List<Run> _runs = new List<Run>(); private static readonly List<Body> _bodies = new List<Body>(); private static readonly HashSet<RenderTexture> _big = new HashSet<RenderTexture>(); private static CommandBuffer _wipe; private static int _turn, _waiting;
        private static readonly float[] Grown = { .42f, .62f, .80f, .93f, 1f }, Wait = { .25f, 1.1f, 2.6f, 4.5f, 7f };
        private static readonly int[] Under = { 3, 2, 1, 0 };
        private static float Any(float a, float b) { return UnityEngine.Random.Range(a, b); }
        private static string One(string kind, int n) { return kind + UnityEngine.Random.Range(0, n); }
        private static bool On { get { return Plugin.GoreAmount.Value > .01f && Art.Ready; } }

        internal static void Forget() { _stains.Clear(); _runs.Clear(); _bodies.Clear(); _big.Clear(); _waiting = 0; }

        /// The moment of the hit: something has to be there at once, the hole itself takes a blink.
        internal static void Hit(Hole h, Body b)
        {
            if (!On || h == null || !b.Bones.TryGetValue(h.Bone, out Transform bone) || bone == null) return;
            float k = Mathf.Sqrt(Plugin.GoreAmount.Value); Paint(b, new Job { Bone = bone, At = h.At, Look = -h.Dir, Pic = One("ge", 6), Wide = (.030f + .010f * h.Power) * k * Any(.8f, 1.2f), Deep = .07f, Turn = Any(0f, 6.28f) });
        }

        /// A hole is there. Seen from the cloth around it, wherever that has gone since.
        internal static void Around(Body b, Hole h, Shell s, Transform bone)
        {
            if (!On || s.R <= 0f) return;
            Vector3 at, look; Transform on = bone;
            if (s.W == null || s.W.Count == 0) { at = bone.TransformPoint(s.Mid); look = bone.TransformDirection(s.Look); }
            else
            {
                BoneWeight w = s.W[0]; var m = new Matrix4x4(); void Add(int i, float v) { if (v <= 0f) return; if (!b.Bones.TryGetValue(s.Bones[i], out Transform t) || t == null) t = bone; Matrix4x4 q = t.localToWorldMatrix * s.Binds[i]; for (int k = 0; k < 16; k++) m[k] += q[k] * v; }
                Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3); at = m.MultiplyPoint3x4(s.Mid); look = m.MultiplyVector(s.Look);
                if (b.Bones.TryGetValue(s.Bones[w.boneIndex0], out Transform first) && first != null) on = first;
            }
            if (look.sqrMagnitude < 1e-8f) return; look.Normalize();
            float big = Plugin.GoreAmount.Value, k2 = Mathf.Sqrt(big); int kind = s.Wide ? 2 : s.Out ? 1 : 0; object of = s.Wide ? (object)(h.Parent ?? h) : null; bool again = of != null && _stains.RemoveAll(x => x.Of == of) > 0;
            var n = new Stain { Body = b, Bone = on, At = on.InverseTransformPoint(at), Look = on.InverseTransformDirection(look), R = s.R, Kind = kind, Turn = Any(0f, 6.28f), TurnSoak = Any(0f, 6.28f), Of = of, Pic = kind == 2 ? One("gr", 4) : kind == 1 ? One("gx", 6) : One("ge", 6), Soak = One("gs", 5) };
            n.Full = (kind == 2 ? s.R * 1.25f + Any(.05f, .09f) : kind == 1 ? Any(.075f, .12f) + s.R : Any(.035f, .055f) + .014f * h.Power) * k2;
            // Close to others the cloth between them does not hold: it turns into one mess.
            Stain mess = null;
            if (kind != 2)
            {
                int near = 0; Vector3 mid = Vector3.zero; foreach (Stain x in _stains) { if (x.Body != b || x.Bone == null || x.Kind >= 2) continue; Vector3 p = x.World; if ((p - at).sqrMagnitude > .0036f) continue; near++; mid += p; }
                if (near >= 2)
                {
                    mid = (mid + at) / (near + 1); Vector3 where = on.InverseTransformPoint(mid); Stain old = _stains.FirstOrDefault(x => x.Body == b && x.Kind == 3 && x.Bone != null && (x.World - mid).sqrMagnitude < .0016f);
                    if (old == null) { old = new Stain { Body = b, Bone = on, Look = n.Look, Kind = 3, Step = Grown.Length, Turn = n.TurnSoak, Pic = One("gm", 4) }; _stains.Add(old); }
                    old.Bone = on; old.At = where; old.Look = n.Look; old.R = Mathf.Min(.115f, .034f + .0085f * near) * k2; mess = old;
                }
            }
            // One wet patch for all holes close by: it grows with every hit. Each with its own would drown the flesh of the others.
            if (kind != 2)
            {
                Stain host = null; float best = 9f; foreach (Stain x in _stains) { if (x.Body != b || x.Soak == null || x.Bone == null) continue; float d = (x.World - at).magnitude; if (d < Mathf.Max(.045f, x.Full * .62f) && d < best) { best = d; host = x; } }
                if (host != null) { n.Soak = null; n.Step = Grown.Length - 1; host.Full = Mathf.Min(.23f, host.Full + (kind == 1 ? .009f : .005f) * k2); if (host.Step >= Grown.Length - 1) { host.Step = Grown.Length - 2; host.Next = Time.time + .8f; } }
            }
            int here = 0; foreach (Stain x in _stains) if (x.Body == b) here++;
            if (here >= 170) for (int i = 0; i < _stains.Count; i++) if (_stains[i].Body == b && _stains[i].Kind < 2 && _stains[i].Soak == null) { _stains.RemoveAt(i); break; }
            _stains.Add(n); Draw(n); if (mess != null) Flesh(mess);
            int runs = kind == 2 ? (again ? (UnityEngine.Random.value < .3f ? 1 : 0) : 3) : kind == 1 ? UnityEngine.Random.Range(1, 3) : UnityEngine.Random.value < .4f ? 1 : 0;
            for (int i = 0; i < runs && _runs.Count < 12; i++)
            {
                Vector3 g = Vector3.ProjectOnPlane(Vector3.down, look), side = Vector3.Cross(look, g); if (g.sqrMagnitude < .04f) break; g.Normalize(); side.Normalize();
                _runs.Add(new Run { Body = b, Bone = on, At = on.InverseTransformPoint(at + g * s.R * .9f + side * (s.R * Any(-.7f, .7f))), Look = n.Look, Wide = Any(.0032f, .0062f) * k2, Next = Time.time + Any(.1f, 1.6f), Slow = Any(.05f, .16f), Left = Mathf.RoundToInt(Any(9f, 34f) * k2) });
            }
        }

        /// First the wet cloth, then the wound on top of it, and the wounds close by once more: the wet cloth went over them.
        private static void Draw(Stain s)
        {
            if (s.Soak == null) { Flesh(s); return; }
            if (s.Wet != null) s.Wet.Old = true;
            s.Wet = Paint(s.Body, new Job { Bone = s.Bone, At = s.At, Look = s.Look, Pic = s.Soak, Wide = s.Full * Grown[s.Step], Deep = s.Kind == 2 ? .10f : .06f, Turn = s.TurnSoak }); s.Next = Time.time + Wait[s.Step] * Any(.8f, 1.2f);
            Vector3 at = s.World; int n = 0;
            foreach (int kind in Under) foreach (Stain x in _stains) if (x.Kind == kind && x.Body == s.Body && x.Bone != null && (x == s || x.Raw != null) && (x.World - at).magnitude < s.Wet.Wide + x.R * 2f && (x == s || n++ < 60)) Flesh(x);
        }
        private static void Flesh(Stain s)
        {
            float k = Mathf.Sqrt(Plugin.GoreAmount.Value), wide = s.Kind == 3 ? s.R : s.Kind == 2 ? s.R * 2.06f : s.Kind == 1 ? Mathf.Clamp(s.R / .27f, .07f, .17f) * k : s.R * 5.4f * k; if (s.Raw != null) s.Raw.Old = true;
            s.Raw = Paint(s.Body, new Job { Bone = s.Bone, At = s.At, Look = s.Look, Pic = s.Pic, Wide = wide, Deep = s.Kind == 2 ? .10f : .06f, Turn = s.Turn });
        }

        private static Job Paint(Body b, Job j)
        {
            if (j.High <= 0f) j.High = j.Wide; if (b.Gore == null) b.Gore = new Book(); if (!_bodies.Contains(b)) _bodies.Add(b); List<Job> l = b.Gore.All;
            // What was painted over is not needed again. Where everybody was in the list moves with it.
            if (l.Count > 700)
            {
                foreach (SkinnedMeshRenderer s in b.Gore.Read.Keys.ToList()) { int at = b.Gore.Read[s], n = 0; for (int i = 0; i < at && i < l.Count; i++) if (!l[i].Old) n++; b.Gore.Read[s] = n; }
                l.RemoveAll(x => x.Old); if (l.Count > 650) { int drop = l.Count - 600; l.RemoveRange(0, drop); foreach (SkinnedMeshRenderer s in b.Gore.Read.Keys.ToList()) b.Gore.Read[s] = Mathf.Max(0, b.Gore.Read[s] - drop); }
            }
            l.Add(j); return j;
        }

        internal static void Tick()
        {
            if (!On || _bodies.Count == 0) return;
            float now = Time.time;
            for (int i = _stains.Count - 1; i >= 0; i--)
            {
                Stain s = _stains[i]; if (s.Bone == null || s.Body.Corpse == null) { _stains.RemoveAt(i); continue; }
                if (s.Step >= Grown.Length - 1 || now < s.Next || _waiting > 160) continue; s.Step++; Draw(s);
            }
            for (int i = _runs.Count - 1; i >= 0; i--)
            {
                Run r = _runs[i]; if (r.Bone == null || r.Body.Corpse == null || r.Left <= 0) { _runs.RemoveAt(i); continue; }
                if (now < r.Next || _waiting > 160) continue;
                Vector3 at = r.Bone.TransformPoint(r.At), look = r.Bone.TransformDirection(r.Look).normalized, g = Vector3.ProjectOnPlane(Vector3.down, look); float steep = g.magnitude; if (steep < .22f) { r.Next = now + .5f; r.Left--; continue; } // lies flat now: it stays where it is
                g /= steep; r.Lean = Mathf.Clamp(r.Lean + Any(-.13f, .13f), -.35f, .35f); Vector3 way = (g + Vector3.Cross(look, g) * r.Lean).normalized; at += way * .0095f; r.At = r.Bone.InverseTransformPoint(at); r.Left--; r.Next = now + r.Slow / steep * Any(.6f, 1.6f) * (r.Left < 6 ? 2.2f : 1f);
                Paint(r.Body, new Job { Bone = r.Bone, At = r.At, Look = r.Look, Pic = "gd0", Wide = r.Wide * (r.Left < 1 ? 1.5f : Any(.85f, 1.1f)), High = .0105f, Deep = .055f, Down = true, Way = r.Bone.InverseTransformDirection(way) });
            }
            Effects fx = Singleton<Effects>.Instance; TextureDecalsPainter p = fx != null ? fx.TexDecals : null; Material ink = p != null ? p._drawInterceptionMaterial : null; if (ink == null) return;
            int left = 14; _waiting = 0; _turn++;
            for (int i = _bodies.Count - 1; i >= 0; i--) if (_bodies[i].Root == null || _bodies[i].Corpse == null) _bodies.RemoveAt(i);
            for (int i = 0; i < _bodies.Count; i++)
            {
                Body b = _bodies[(i + _turn) % _bodies.Count]; Book book = b.Gore; if (book.All.Count != book.Had) { book.Had = book.All.Count; book.Fresh = now + 2f; } bool fresh = now < book.Fresh; if (!fresh) { if (((_turn + (int)(b.Born * 60f)) & 7) != 0) continue; if (book.Behind == 0 && now <= book.LookAt && book.Clothes != null) continue; }
                int behind = 0; if (now > book.LookAt || book.Clothes == null) { book.LookAt = now + (fresh ? 1.5f : 5f); book.Clothes = Bodies.Paintable(b); foreach (SkinnedMeshRenderer s in book.Clothes) { Tailored t = b.Tailor.Find(s.sharedMesh); if (t != null && t.Gear) book.Thick.Add(s); } }
                foreach (SkinnedMeshRenderer s in book.Clothes)
                {
                    if (s == null) continue; book.Read.TryGetValue(s, out int at); if (at >= book.All.Count) continue; behind++;
                    if (!s.enabled || !s.isVisible || !s.gameObject.activeInHierarchy) continue;
                    Bounds box = s.bounds; bool thick = book.Thick.Contains(s); for (; at < book.All.Count && left > 0; at++) if (Do(p, ink, s, box, book.All[at], thick)) left--;
                    book.Read[s] = at; _waiting += book.All.Count - at; if (at >= book.All.Count) behind--;
                }
                book.Behind = behind;
            }
        }

        /// The game's own pictures for this are small. Clothes that get gore get sharper ones.
        private static void Sharp(TextureDecalsPainter p, SkinnedMeshRenderer s)
        {
            const int size = 1024; RenderTexture work = p._renderTargetTex;
            if (work == null || work.width < size) { foreach (RenderTexture x in new[] { work, p._tmpTex }) if (x != null) { x.Release(); UnityEngine.Object.Destroy(x); } p._renderTargetTex = new RenderTexture(size, size, 24) { name = "OpusFX clothes 1" }; p._tmpTex = new RenderTexture(size, size, 0) { name = "OpusFX clothes 2" }; p._renderTargetTex.Create(); p._tmpTex.Create(); }
            Il2CppSystem.Collections.Generic.Dictionary<Renderer, RenderTexture> all = p._renderers; all.TryGetValue(s, out RenderTexture old); if (old != null && old.width >= size) return; if (_big.Count >= 90) return;
            var big = new RenderTexture(size, size, 0) { name = "OpusFX clothes" }; big.Create(); if (_wipe == null) _wipe = new CommandBuffer { name = "OpusFX clothes" }; _wipe.Clear();
            if (old != null) _wipe.Blit(old, big); else { _wipe.SetRenderTarget(big); _wipe.ClearRenderTarget(false, true, Color.clear); }
            Graphics.ExecuteCommandBuffer(_wipe); Material m = s.material; m.SetTexture(_decalsTex, big); m.SetFloat(_power, 1f); all[s] = big; _big.Add(big); if (old != null) { old.Release(); UnityEngine.Object.Destroy(old); }
        }

        private static bool Do(TextureDecalsPainter p, Material m, SkinnedMeshRenderer s, Bounds box, Job j, bool thick)
        {
            if (j.Bone == null || j.Old) return false; Vector3 at = j.Bone.TransformPoint(j.At); float far = Mathf.Max(j.Wide, j.High) + (thick ? .17f : 0f), deep = j.Deep; if (box.SqrDistance(at) > far * far) return false;
            Texture2D t = Art.Picture(j.Pic); if (t == null) return false;
            Vector3 look = j.Bone.TransformDirection(j.Look).normalized, down = j.Down ? Vector3.ProjectOnPlane(j.Bone.TransformDirection(j.Way), look) : Vector3.Cross(look, Mathf.Abs(look.y) < .9f ? Vector3.up : Vector3.right);
            if (down.sqrMagnitude < 1e-6f) return false; down.Normalize(); if (!j.Down) down = Quaternion.AngleAxis(j.Turn * Mathf.Rad2Deg, look) * down; Vector3 right = Vector3.Cross(down, look).normalized;
            if (thick) { at += look * .055f; deep = .125f; } // pouches stand off the body: the same mark, further out
            Sharp(p, s); m.SetTexture(_decal, t); m.SetVector(_point, (Vector4)at); m.SetVector(_right, new Vector4(right.x, right.y, right.z, j.Wide)); m.SetVector(_fwd, new Vector4(down.x, down.y, down.z, j.High)); m.SetVector(_up, new Vector4(look.x, look.y, look.z, deep));
            p.DrawDecal(s); return true;
        }
    }

    // ================================================================ torn in half

    /// The cut through the waist. Both halves stay in one model; every point just ends up on the bones of its own side.
    internal static class Waist
    {
        internal const string Upper = "Base HumanSpine2", Lower = "Base HumanSpine1";
        internal static readonly Vector3 Middle = new Vector3(.06799f, .03011f, -.00246f), Up = new Vector3(-.97668f, .21462f, .00612f), Front = new Vector3(.2144f, .97642f, -.025f);

        /// From the upper bone's space to the lower one's, for a body standing straight.
        internal static Vector3 Down(Vector3 p) { return new Vector3(.999277f * p.x - .036549f * p.y - .010475f * p.z - .162408f, .036286f * p.x + .999047f * p.y - .024283f * p.z, .011353f * p.x + .023885f * p.y + .99965f * p.z); }

        private static Matrix4x4 M(params float[] v) { var m = new Matrix4x4(); for (int i = 0; i < 12; i++) m[i / 4, i % 4] = v[i]; m[3, 3] = 1f; return m; }
        /// From each bone's space to that of the bone above the cut, for a body standing straight.
        private static readonly KeyValuePair<string, Matrix4x4>[] Rest = { new KeyValuePair<string, Matrix4x4>(Upper, M(1.000000f, 0.000000f, 0.000000f, 0.000000f, 0.000000f, 1.000000f, 0.000000f, 0.000000f, 0.000000f, 0.000000f, 1.000000f, 0.000000f)), new KeyValuePair<string, Matrix4x4>(Lower, M(0.999277f, 0.036286f, 0.011353f, 0.162290f, -0.036549f, 0.999046f, 0.023885f, -0.005936f, -0.010475f, -0.024283f, 0.999650f, -0.001701f)), new KeyValuePair<string, Matrix4x4>("Base HumanSpine3", M(0.930618f, 0.365314f, 0.022256f, -0.186132f, -0.365882f, 0.930104f, 0.032192f, 0.000000f, -0.008940f, -0.038101f, 0.999234f, 0.000000f)), new KeyValuePair<string, Matrix4x4>("Base HumanPelvis", M(0.977421f, 0.210995f, 0.011339f, 0.209172f, -0.211208f, 0.977168f, 0.023101f, -0.012374f, -0.006206f, -0.024974f, 0.999669f, -0.002084f)) };

        internal static Flat Split(Flat f, Slice s, bool organ, bool bag)
        {
            if (f.V.Count == 0) return null;
            var up = new HashSet<int>(); var down = new HashSet<int>();
            for (int i = 0; i < f.Bones.Length; i++) (s.Gone.Contains(f.Bones[i]) ? up : down).Add(i);
            if (up.Count == 0 || down.Count == 0) return null; // hangs on one half only
            int First(HashSet<int> from, params string[] names) { foreach (string n in names) { int i = Array.IndexOf(f.Bones, n); if (i >= 0 && from.Contains(i)) return i; } return from.Min(); }
            int k = First(up, Upper, "Base HumanSpine3", "Base HumanRibcage", "Base HumanNeck"), low = First(down, Lower, "Base HumanPelvis");
            if (bag) { Flat whole = f.Copy(); Tailor.Move(whole, down, k); return whole; } // it hangs on the shoulders, the waist does not hold it
            // Gear does not always hang on the bone next to the cut. Then it goes by way of another one.
            Matrix4x4 m = default(Matrix4x4); bool known = false;
            foreach (KeyValuePair<string, Matrix4x4> way in Rest) { int i = Array.IndexOf(f.Bones, way.Key); if (i < 0) continue; m = way.Value * f.Binds[i]; known = true; break; }
            if (!known) return null;
            bool above = false, below = false;
            for (int i = 0; i < f.V.Count && !(above && below); i++) { float h = s.Body.Height(m.MultiplyPoint3x4(f.V[i])); above |= h > 0f; below |= h < 0f; }
            if (!above || !below)
            {
                // All of it is on one side, but a few points may still hang on the other half and would be pulled along.
                HashSet<int> wrong = above ? down : up; bool any = false;
                foreach (BoneWeight w in f.W) if ((w.weight0 > 0f && wrong.Contains(w.boneIndex0)) || (w.weight1 > 0f && wrong.Contains(w.boneIndex1)) || (w.weight2 > 0f && wrong.Contains(w.boneIndex2)) || (w.weight3 > 0f && wrong.Contains(w.boneIndex3))) { any = true; break; }
                if (!any) return null;
                Flat c = f.Copy(); Tailor.Move(c, wrong, above ? k : low); return c;
            }
            Cutter.Result a = Cutter.Cut(f, m, s.Body, null, false, !organ, false), b = Cutter.Cut(f, m, s.Body, null, true, !organ, false);
            Tailor.Move(a.Model, up, low); Tailor.Move(b.Model, down, k);
            if (!organ && f.V.Count > s.EdgeSize)
            {
                Outline o = Outline.Of(a.Rim, s.Body, true);
                if (o != null && o.Mean > .07f && o.Mean < .26f) { s.Edge = o; s.EdgeSize = f.V.Count; }
            }
            int n = a.Model.V.Count; Flat r = a.Model, q = b.Model;
            r.V.AddRange(q.V); r.N.AddRange(q.N); r.T.AddRange(q.T); r.U.AddRange(q.U); r.W.AddRange(q.W);
            for (int i = 0; i < r.F.Length; i++) foreach (int v in q.F[i]) r.F[i].Add(v + n);
            return r;
        }

        /// The raw end of one half: torn skin around it, lumps of meat, dark in the middle.
        internal static Shell End(Outline o, Break b, bool upper, int seed)
        {
            const int n = 64; var g = new System.Random(seed); float Any(float x, float y) { return x + (y - x) * (float)g.NextDouble(); }
            var s = new Shell(); float side = upper ? -1f : 1f; // which way the raw end looks
            var wave = new Vector4[7]; for (int i = 0; i < 7; i++) wave[i] = new Vector4(Any(12f, 58f) * (i % 2 == 0 ? 1f : -1f), Any(-46f, 46f), Any(0f, 6.28f), Any(.3f, 1f));
            float[] ring = { 1.035f, 1.0f, .975f, .93f, .84f, .72f, .58f, .43f, .28f, .14f }, tall = { -.010f, .001f, .004f, .006f, -.001f, -.010f, -.018f, -.024f, -.028f, -.030f }, v = { .98f, .86f, .79f, .72f, .62f, .52f, .42f, .33f, .24f, .15f };
            var jag = new float[n]; for (int i = 0; i < n; i++) jag[i] = Any(-1f, 1f);
            Vector3 At(float x, float z, float h) { Vector3 p = b.C + b.X * x + b.Z * z + b.Y * (h * side); return upper ? p : Down(p); }
            for (int k = 0; k < ring.Length; k++)
                for (int i = 0; i <= n; i++)
                {
                    int j = i % n; float a = j * 2f * Mathf.PI / n, r = o.Reach(Mathf.Cos(a), Mathf.Sin(a)) * ring[k], x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, lump = 0f;
                    foreach (Vector4 w in wave) lump += w.w * Mathf.Sin(x * w.x + z * w.y + w.z);
                    float h = tall[k] + (k > 2 ? lump * .0050f : 0f) + (k < 4 ? jag[(j * (k + 1)) % n] * .0035f : 0f);
                    s.Add(At(o.Mid.x + x, o.Mid.y + z, h), new Vector2(i / (float)n * 6f, v[k]));
                }
            int mid = s.Add(At(o.Mid.x, o.Mid.y, -.030f), new Vector2(3f, .1f));
            for (int k = 0; k + 1 < ring.Length; k++) for (int i = 0; i < n; i++) { int a = k * (n + 1) + i, c = a + n + 1; s.Tri(a, a + 1, c); s.Tri(a + 1, c + 1, c); }
            for (int i = 0; i < n; i++) s.Tri((ring.Length - 1) * (n + 1) + i, (ring.Length - 1) * (n + 1) + i + 1, mid);
            Vector3 out_ = upper ? -b.Y : Down(b.C + b.Y) - Down(b.C); int t = (6 * (n + 1)); Vector3 way = Vector3.Cross(s.V[t + 1] - s.V[t], s.V[t + n + 1] - s.V[t]);
            if (Vector3.Dot(way, out_) < 0f) for (int i = 0; i < s.F.Count; i += 3) { int q = s.F[i + 1]; s.F[i + 1] = s.F[i + 2]; s.F[i + 2] = q; }
            s.Smooth();
            return s;
        }
    }

    /// A strand of gut: a heavy wet rope that hangs, drags over the floor, and lies still in the end. It can hold two halves together for a moment.
    internal class Gut
    {
        private const int N = 15, K = 7, Sub = 6, Rows = (N - 1) * Sub + 1; private const float Dt = .02f;
        private readonly Vector3[] _p = new Vector3[N], _o = new Vector3[N]; private readonly float[] _floor = new float[N]; private readonly float _seg, _thick, _seed;
        private Transform _a, _b; private readonly Vector3 _la, _lb; private readonly GameObject _go; private readonly Mesh _mesh; private readonly Vector3[] _v = new Vector3[Rows * (K + 1)], _n = new Vector3[Rows * (K + 1)], _c = new Vector3[Rows + 2];
        private float _still, _age; private int _turn; private Vector3 _lastA; private bool _dirty = true;
        private readonly bool _loop; internal bool Asleep, Gone; internal static int Awake; private bool _counted;
        private static readonly float[] Cos = Enumerable.Range(0, K + 1).Select(k => Mathf.Cos(k * 2f * Mathf.PI / K)).ToArray(), Sin = Enumerable.Range(0, K + 1).Select(k => Mathf.Sin(k * 2f * Mathf.PI / K)).ToArray();
        private void Count(bool on) { if (on == _counted) return; _counted = on; Awake += on ? 1 : -1; }

        internal Gut(Transform a, Vector3 la, Transform b, Vector3 lb, float length, float thick, Vector3 push, int layer, SkinnedMeshRenderer like)
        {
            _a = a; _la = la; _b = b; _lb = lb; _loop = b != null; _seg = length / (N - 1); _thick = thick; _seed = UnityEngine.Random.Range(0f, 100f);
            Vector3 p = a.TransformPoint(la), q = b != null ? b.TransformPoint(lb) : p + push.normalized * length * .4f;
            for (int i = 0; i < N; i++)
            {
                float t = i / (N - 1f); _p[i] = Vector3.Lerp(p, q, t) + UnityEngine.Random.insideUnitSphere * _seg * .5f; _o[i] = _p[i] - (push * t + UnityEngine.Random.insideUnitSphere * .5f) * Dt; _floor[i] = -9999f;
            }
            _lastA = p;
            _go = new GameObject("OpusFX gut") { layer = layer }; _mesh = new Mesh { name = "OpusFX gut" }; _mesh.MarkDynamic();
            var u = new Vector2[_v.Length]; var f = new List<int>(); const int rows = Rows;
            for (int i = 0; i < rows; i++) for (int k = 0; k <= K; k++) u[i * (K + 1) + k] = new Vector2(k / (float)K, i * _seg / Sub * 5f + _seed);
            for (int i = 0; i + 1 < rows; i++) for (int k = 0; k < K; k++) { int x = i * (K + 1) + k; f.Add(x); f.Add(x + 1); f.Add(x + K + 1); f.Add(x + 1); f.Add(x + K + 2); f.Add(x + K + 1); }
            Snap(); Shape(); _all.Add(this); Count(true); _mesh.vertices = _v.Game(); _mesh.normals = _n.Game(); _mesh.uv = u.Game(); _mesh.SetTriangles(f, 0); _mesh.RecalculateTangents(); _mesh.RecalculateBounds();
            Art.Dress(_go, _mesh, "in_gut", like);
        }

        internal void Dispose() { Gone = true; Count(false); _all.Remove(this); if (_go != null) UnityEngine.Object.Destroy(_go); if (_mesh != null) UnityEngine.Object.Destroy(_mesh); }

        internal void Step()
        {
            if (Gone) return;
            if (_a == null || _go == null) { Dispose(); return; }
            Vector3 a = _a.TransformPoint(_la);
            if (Asleep) { if ((a - _lastA).sqrMagnitude < .0016f) return; Asleep = false; _still = 0f; }
            Count(true);
            _age += Dt; _turn++; float moved = 0f;
            if (_b != null && (_b.TransformPoint(_lb) - a).magnitude > _seg * (N - 1) * 1.22f) _b = null; // it tears
            int solid = EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK;
            for (int i = 1; i < N; i++)
            {
                Vector3 p = _p[i], v = (p - _o[i]) * .982f; v = Vector3.ClampMagnitude(v, .16f); _o[i] = p; p += v + Physics.gravity * (Dt * Dt);
                if ((i + _turn) % 6 == 0) _floor[i] = Physics.Raycast(p + Vector3.up * .28f, Vector3.down, out RaycastHit hit, 1.6f, solid) ? hit.point.y + _thick * .8f : -9999f;
                _p[i] = p;
            }
            _p[0] = a;
            for (int k = 0; k < 6; k++)
            {
                if (_b != null) _p[N - 1] = _b.TransformPoint(_lb);
                for (int i = 0; i + 1 < N; i++)
                {
                    Vector3 d = _p[i + 1] - _p[i]; float l = d.magnitude; if (l < 1e-6f) continue;
                    d *= (l - _seg) / l; if (i == 0) _p[1] -= d; else { _p[i] += d * .5f; _p[i + 1] -= d * .5f; }
                    if (i + 2 < N) { Vector3 e = _p[i + 2] - _p[i]; float w = e.magnitude, least = _seg * 1.25f; if (w < least && w > 1e-6f) { e *= (least - w) / w * .3f; if (i > 0) _p[i] -= e; _p[i + 2] += e; } } // does not fold flat
                }
            }
            for (int i = 1; i < N; i++)
            {
                if (_p[i].y < _floor[i]) { _p[i].y = _floor[i]; Vector3 v = _p[i] - _o[i]; _o[i] = _p[i] - new Vector3(v.x * .35f, 0f, v.z * .35f); }
                moved = Mathf.Max(moved, (_p[i] - _o[i]).sqrMagnitude);
            }
            _still = moved < .0000025f && (a - _lastA).sqrMagnitude < 1e-7f ? _still + Dt : 0f; _lastA = a; _dirty = true;
            if (_still > .4f || _age > 7f) { Asleep = true; _age = 4.5f; Count(false); }
        }

        // What it looks like is worked out on another thread: this frame the shape, next frame the picture.
        private static readonly List<Gut> _all = new List<Gut>(), _work = new List<Gut>(); private static System.Threading.Tasks.Task _job;
        private readonly Vector3[] _q = new Vector3[N]; private readonly float[] _qf = new float[N]; private Bounds _box;
        private void Snap() { Array.Copy(_p, _q, N); Array.Copy(_floor, _qf, N); _dirty = false; }
        private Il2CppStructArray<UnityEngine.Vector3> _gv, _gn;
        private void Put()
        {
            if (_gv == null) { _gv = new Il2CppStructArray<UnityEngine.Vector3>(_v.Length); _gn = new Il2CppStructArray<UnityEngine.Vector3>(_n.Length); }
            System.Runtime.InteropServices.MemoryMarshal.Cast<Vector3, UnityEngine.Vector3>(_v).CopyTo(_gv.AsSpan()); System.Runtime.InteropServices.MemoryMarshal.Cast<Vector3, UnityEngine.Vector3>(_n).CopyTo(_gn.AsSpan());
            _mesh.vertices = _gv; _mesh.normals = _gn; _mesh.bounds = _box;
        }

        internal static void DrawAll()
        {
            if (_job != null)
            {
                if (!_job.IsCompleted) return;
                System.Threading.Tasks.Task did = _job; _job = null;
                if (did.IsFaulted) { _work.Clear(); throw did.Exception.InnerException; }
                foreach (Gut x in _work) if (!x.Gone && x._go != null) x.Put();
            }
            _work.Clear();
            foreach (Gut x in _all) if (!x.Gone && x._dirty && x._go != null && (Awake <= 8 || ((Time.frameCount + (int)x._seed) & 1) == 0)) { x.Snap(); _work.Add(x); }
            if (_work.Count > 0) _job = System.Threading.Tasks.Task.Run(() => { foreach (Gut x in _work) x.Shape(); });
        }

        private void Shape()
        {
            Vector3 P(int i) { return i < 0 ? _q[0] * 2f - _q[1] : i >= N ? _q[N - 1] * 2f - _q[N - 2] : _q[i]; }
            Vector3 side = Steady(_q[1] - _q[0]);
            // The rope hangs straight, what you see curls around it, the way guts do.
            for (int r = 0; r < Rows; r++)
            {
                int i = Mathf.Min(r / Sub, N - 2); float t = r / (float)Sub - i; Vector3 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
                Vector3 at = .5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)), way = (c - a) * (1f - t) + (d - b) * t;
                side = Vector3.ProjectOnPlane(side, way); side = side.sqrMagnitude < 1e-8f ? Steady(way) : side.normalized; Vector3 up = Vector3.Cross(way, side).normalized;
                float l = r * _seg / Sub, far = Mathf.Min(1f, r / 9f) * (_loop ? Mathf.Min(1f, (Rows - 1 - r) / 9f) : 1f) * _thick * (1.5f + .8f * Mathf.Sin(l * 9f + _seed * 3f)), x = Mathf.Sin(l * 36f + _seed + 1.8f * Mathf.Sin(l * 11f + _seed)), y = Mathf.Sin(l * 25f + _seed * 1.7f + 1.5f * Mathf.Sin(l * 13f + _seed * .6f));
                Vector3 off = side * (x * far) + up * (y * far); float low = _qf[Mathf.Min(i + 1, N - 1)];
                at += off; if (low > -9000f && at.y < low) at.y = low; _c[r + 1] = at;
            }
            _c[0] = _c[1] * 2f - _c[2]; _c[Rows + 1] = _c[Rows] * 2f - _c[Rows - 1]; side = Steady(_c[2] - _c[1]);
            Vector3 low_ = _c[1], high_ = _c[1]; for (int r = 2; r <= Rows; r++) { low_ = Vector3.Min(low_, _c[r]); high_ = Vector3.Max(high_, _c[r]); } _box = new Bounds((low_ + high_) * .5f, high_ - low_ + Vector3.one * .12f);
            for (int r = 0; r < Rows; r++)
            {
                Vector3 way = _c[r + 2] - _c[r]; if (way.sqrMagnitude < 1e-12f) way = Vector3.down; way.Normalize();
                side = Vector3.ProjectOnPlane(side, way); side = side.sqrMagnitude < 1e-8f ? Steady(way) : side.normalized; Vector3 up = Vector3.Cross(way, side);
                float l2 = r * _seg / Sub, end = (Rows - 1 - r) * _seg / Sub / _thick, tip = _loop || end > 1.1f ? 1f : Mathf.Sqrt(Mathf.Max(0f, 1f - (1.1f - end) * (1.1f - end) / 1.21f)), wide = _thick * tip * (1f + .13f * Mathf.Sin(l2 * 58f + _seed) * Mathf.Sin(l2 * 21f + _seed) + .12f * Mathf.Sin(l2 * 14f + _seed * 2f));
                for (int k = 0; k <= K; k++) { float cq = Cos[k], sq = Sin[k]; Vector3 o = new Vector3(side.x * cq + up.x * sq, side.y * cq + up.y * sq, side.z * cq + up.z * sq); _v[r * (K + 1) + k] = _c[r + 1] + o * wide; _n[r * (K + 1) + k] = o; }
            }
        }

        private static Vector3 Steady(Vector3 way) { Vector3 v = Vector3.Cross(way, Mathf.Abs(way.normalized.y) < .8f ? Vector3.up : Vector3.right); return v.sqrMagnitude < 1e-12f ? Vector3.right : v.normalized; }
    }

    /// Lumps of meat and bits of gut that fly out of a blast. Made once, used over and over.
    internal static class Gibs
    {
        private static readonly List<Mesh> _meat = new List<Mesh>(), _gut = new List<Mesh>();
        internal static Mesh Any(bool gut) { if (_meat.Count == 0) { for (int i = 0; i < 8; i++) _meat.Add(Lump(40 + i).Build("OpusFX lump")); for (int i = 0; i < 6; i++) _gut.Add(Curl(70 + i).Build("OpusFX bit of gut")); } List<Mesh> l = gut ? _gut : _meat; int k = UnityEngine.Random.Range(0, l.Count); if (l[k] == null) { l[k] = (gut ? Curl(70 + k) : Lump(40 + k)).Build("OpusFX bit"); } return l[k]; }

        internal static void Warm() { Any(false); }

        /// About one unit across, torn and stringy.
        internal static Shell Lump(int seed)
        {
            var g = new System.Random(seed); float Any(float x, float y) { return x + (y - x) * (float)g.NextDouble(); }
            const int n = 18, m = 11; var s = new Shell(); var w = new Vector4[9]; for (int i = 0; i < 9; i++) w[i] = new Vector4(Any(-1f, 1f), Any(-1f, 1f), Any(-1f, 1f), Any(0f, 6.28f));
            Vector3 size = new Vector3(Any(.36f, .5f), Any(.2f, .32f), Any(.26f, .42f));
            for (int j = 0; j <= m; j++)
                for (int i = 0; i <= n; i++)
                {
                    float a = (i % n) * 2f * Mathf.PI / n, b = j * Mathf.PI / m; Vector3 d = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a)); float r = 1f;
                    for (int k = 0; k < 9; k++) { float f = k < 3 ? 2.4f : k < 6 ? 4.6f : 8.5f, q = Mathf.Sin(f * (d.x * w[k].x + d.y * w[k].y + d.z * w[k].z) + w[k].w); r += (k < 3 ? .20f * q : k < 6 ? -.16f * Mathf.Abs(q) : .035f * q); }
                    s.Add(new Vector3(d.x * size.x, d.y * size.y, d.z * size.z) * r, new Vector2(i / (float)n * 2f, .3f + .5f * Mathf.Abs(j / (float)m * 2f - 1f)));
                }
            for (int j = 0; j < m; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i, c = a + n + 1; s.Tri(a, a + 1, c); s.Tri(a + 1, c + 1, c); }
            s.Smooth(); return s;
        }

        internal static Shell Curl(int seed)
        {
            var g = new System.Random(seed); float Any(float x, float y) { return x + (y - x) * (float)g.NextDouble(); }
            const int n = 44, K = 8; var s = new Shell(); float turn = Any(4.5f, 9f), rise = Any(-.16f, .16f), wide = Any(.07f, .092f), p1 = Any(0f, 6.28f);
            Vector3 P(float t) { float a = t * turn; return new Vector3(Mathf.Cos(a) * (.40f - .16f * t + .11f * Mathf.Sin(a * 2.7f + p1)), rise * t + .035f * Mathf.Sin(a * 2.3f + p1), Mathf.Sin(a) * (.34f - .13f * t + .10f * Mathf.Cos(a * 2.3f + p1))); }
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n; Vector3 at = P(t), way = P(t + .01f) - P(t - .01f); way /= way.magnitude; Vector3 side = Vector3.Cross(way, Vector3.up); side /= side.magnitude; Vector3 up = Vector3.Cross(way, side);
                float e = Mathf.Min(t, 1f - t) * 8f, r = wide * (e >= 1f ? 1f : Mathf.Sqrt(Mathf.Max(0f, 1f - (1f - e) * (1f - e)))) * (1f + .1f * Mathf.Sin(t * 19f + p1));
                for (int k = 0; k <= K; k++) { float q = (k % K) * 2f * Mathf.PI / K; s.Add(at + (side * Mathf.Cos(q) + up * Mathf.Sin(q)) * r, new Vector2(k / (float)K, t * 2f)); }
            }
            for (int i = 0; i < n; i++) for (int k = 0; k < K; k++) { int a = i * (K + 1) + k, c = a + K + 1; s.Tri(a, a + 1, c); s.Tri(a + 1, c + 1, c); }
            s.Smooth(); return s;
        }
    }

    /// A thick string of blood that shoots out of a wound, arcs through the air and falls apart on whatever it meets.
    internal class Strand
    {
        private static readonly List<Strand> _all = new List<Strand>(); private static Material _look;
        private struct Bead { internal Vector3 P, V; }
        private readonly List<Bead> _b = new List<Bead>(); private readonly Transform _on; private readonly Vector3 _at, _way; private readonly float _speed, _seed, _until, _dies; private readonly GameObject _go; private readonly LineRenderer _line; private Vector3[] _p = new Vector3[0]; private int _hits;

        internal static void Shoot(Transform on, Vector3 at, Vector3 way, float speed, float seconds, float wide)
        {
            if (Plugin.BloodAmount.Value <= 0f || _all.Count >= 14 || !Art.Flesh.TryGetValue("wound", out Material m) || m == null) return;
            _all.Add(new Strand(on, at, way, speed, seconds, wide, m));
        }

        private Strand(Transform on, Vector3 at, Vector3 way, float speed, float seconds, float wide, Material m)
        {
            if (_look == null) { _look = new Material(m) { name = "OpusFX strand" }; foreach (string t in new[] { "_MainTex", "_BumpMap", "_SpecMap" }) if (_look.HasProperty(t)) { _look.SetTextureScale(t, new Vector2(1f, .16f)); _look.SetTextureOffset(t, new Vector2(0f, .58f)); } }
            _on = on; _at = on != null ? on.InverseTransformPoint(at) : at; _way = on != null ? on.InverseTransformDirection(way.normalized) : way.normalized; _speed = speed; _seed = UnityEngine.Random.Range(0f, 50f); _until = Time.time + seconds; _dies = Time.time + seconds + 2.5f;
            _go = new GameObject("OpusFX strand"); _line = _go.AddComponent<LineRenderer>(); _line.sharedMaterial = _look; _line.useWorldSpace = true; Bridge.Try("line light", () => _line.generateLightingData = true); Bridge.Try("line picture", () => _line.textureMode = LineTextureMode.Tile); Bridge.Try("line corners", () => _line.numCornerVertices = 1); Bridge.Try("line ends", () => _line.numCapVertices = 3); _line.shadowCastingMode = ShadowCastingMode.Off;
            _line.startWidth = wide; _line.endWidth = wide * .7f; Bridge.Try("line shape", () => _line.widthCurve = new AnimationCurve(new Keyframe(0f, .5f * wide), new Keyframe(.12f, wide), new Keyframe(.4f, .6f * wide), new Keyframe(.62f, .95f * wide), new Keyframe(.85f, .5f * wide), new Keyframe(1f, .7f * wide))); _line.positionCount = 0;
        }

        private bool Step(float dt)
        {
            float now = Time.time;
            for (int i = 0; i < _b.Count; i++)
            {
                Bead x = _b[i]; Vector3 to = x.P + x.V * dt; x.V += Physics.gravity * dt;
                if (Physics.Linecast(x.P, to, out RaycastHit hit, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK)) { if (_hits++ % 3 == 0) Blood.Splash(hit, x.V.normalized, _hits == 1 ? 1.1f : .7f); _b.RemoveRange(0, i + 1); i = -1; continue; } // the oldest come first
                x.P = to; _b[i] = x;
            }
            if (now < _until && (_on != null || _way != Vector3.zero))
            {
                Vector3 way = _on != null ? _on.TransformDirection(_way) : _way, side = Vector3.Cross(way, Vector3.up); float t = now * 9f + _seed, left = Mathf.Clamp01((_until - now) / .5f);
                way += side * (.10f * Mathf.Sin(t)) + Vector3.up * (.08f * Mathf.Sin(t * 1.7f)); _b.Add(new Bead { P = _on != null ? _on.TransformPoint(_at) : _at, V = way * (_speed * Mathf.Lerp(.45f, 1f, left) * (1f + .15f * Mathf.Sin(t * 2.3f))) });
            }
            return now < _dies && (now < _until || _b.Count > 1) && _go != null;
        }

        internal static void Fixed(float dt) { for (int i = _all.Count - 1; i >= 0; i--) { Strand s = _all[i]; if (s.Step(dt)) continue; if (s._go != null) UnityEngine.Object.Destroy(s._go); _all.RemoveAt(i); } }

        internal static void Draw()
        {
            float ahead = Time.time - Time.fixedTime;
            foreach (Strand s in _all)
            {
                if (s._line == null) continue;
                int n = s._b.Count; if (s._p.Length < n) s._p = new Vector3[n + 16];
                for (int i = 0; i < n; i++) s._p[i] = s._b[i].P + s._b[i].V * ahead;
                s._line.positionCount = n < 2 ? 0 : n; if (n > 1) for (int i = 0; i < n; i++) s._line.SetPosition(i, s._p[i]);
            }
        }

        internal static void Clear() { foreach (Strand s in _all) if (s._go != null) UnityEngine.Object.Destroy(s._go); _all.Clear(); }
    }

    /// What a round does to a body, worked out from the game's own numbers for it. 1 is about a good 5.56.
    internal class Round
    {
        internal float Power = .9f, Soft = 1f, PerHit = .9f; internal string Caliber;
        private static readonly Dictionary<string, Round> Known = new Dictionary<string, Round>();
        private static readonly Round Unknown = new Round();

        internal static Round Of(string template)
        {
            if (string.IsNullOrEmpty(template)) return Unknown;
            if (Known.TryGetValue(template, out Round r)) return r;
            r = Unknown;
            Plugin.Safe("Reading ammo", () =>
            {
                if (!Singleton<ItemFactory>.Instance.ItemTemplates.TryGetValue(template, out ItemTemplate t) || !(t.As<AmmoTemplate>() is AmmoTemplate a) || a.Damage <= 0) return;
                bool shot = a.ammoType == "buckshot";
                float energy = .0005f * a.BulletMassGram * a.InitialSpeed * a.InitialSpeed;
                float power = shot ? (a.Caliber == "Caliber23x75" ? 2.6f : a.Caliber == "Caliber20g" ? 1.35f : 1.6f) : energy < 50f ? .6f : Mathf.Sqrt(energy / 1800f) * Mathf.Sqrt(a.Damage / 60f);
                // Soft rounds open up in the body and tear, hard ones slip through.
                float soft = 1f + Mathf.Clamp((a.Damage - a.PenetrationPower) / 80f, 0f, 1.5f);
                r = new Round { Power = Mathf.Clamp(power, .3f, 3.2f), Soft = Mathf.Clamp(soft / 1.3f, .7f, 2f), Caliber = a.Caliber };
                r.PerHit = Mathf.Min(1.7f, shot ? .4f : r.Power);
            });
            Known[template] = r;
            return r;
        }

        internal float Felt { get { return Mathf.Pow(Power, Plugin.AmmoImpact.Value); } }
        internal float FeltHit { get { return Mathf.Pow(PerHit, Plugin.AmmoImpact.Value); } }
    }

    /// How fast everybody is really going, looked at a few times a second.
    internal static class Paces
    {
        private class Pace { internal Vector3 At, Speed; internal float Time; }
        private static readonly Dictionary<IntPtr, Pace> _all = new Dictionary<IntPtr, Pace>(); private static float _next;
        internal static void Tick()
        {
            float now = Time.time; if (now < _next) return; _next = now + .12f; GameWorld w = Singleton<GameWorld>.Instance; if (w == null) { _all.Clear(); return; }
            foreach (Player p in w.AllAlivePlayersList)
            {
                if (p == null || p.IsYourPlayer) continue; Vector3 at = p.Position;
                if (!_all.TryGetValue(p.Pointer, out Pace a)) { _all[p.Pointer] = new Pace { At = at, Time = now }; continue; }
                float dt = now - a.Time; if (dt < .05f) continue; Vector3 v = (at - a.At) / dt; v.y = 0f;
                a.Speed = dt > .5f || v.sqrMagnitude > 64f ? Vector3.zero : a.Speed * .4f + v * .6f; a.At = at; a.Time = now; // faster than anybody runs = put somewhere else
            }
            if (_all.Count > 200) _all.Clear();
        }
        internal static Vector3 Of(Player p) { return p != null && _all.TryGetValue(p.Pointer, out Pace a) && Time.time - a.Time < .5f ? Vector3.ClampMagnitude(a.Speed, 5.5f) : Vector3.zero; }
        internal static void Forget() { _all.Clear(); }
    }

    internal class Death
    {
        internal Player Player; internal Corpse Corpse; internal PlayerBody Skin; internal EDamageType Type; internal EBodyPart Part;
        internal Vector3 Point, Dir; internal string Caliber, Ammo; internal bool Guess; internal Vector3 Run; internal int Frame; internal float Until; internal List<Wound> Wounds; internal List<Hole> Marks;
    }

    /// A stump that still has to be fitted to the clothes around it.
    internal class Face { internal Slice Slice; internal MeshFilter On; internal string Model; internal bool Loose; }
    internal class Wound { internal bool Low; internal EBodyPart Part; internal string Caliber, Ammo; internal Vector3 Dir, At; internal float Time; }
    internal class Blast { internal Vector3 Pos; internal float Radius; internal int Frame; internal float Time; }
    internal class Push { internal Body Body; internal Blast Blast; internal Vector3 Point, Force; internal string Bone; internal float Until;  internal Half Half; }

    internal class Body
    {
        internal Corpse Corpse; internal Transform Root; internal PlayerBody Skin;
        internal readonly Dictionary<string, Transform> Bones = new Dictionary<string, Transform>();
        internal readonly HashSet<Limb> Cut = new HashSet<Limb>();
        internal readonly Dictionary<Limb, int> Hits = new Dictionary<Limb, int>();
        internal readonly List<Renderer> Hidden = new List<Renderer>();
        internal readonly List<Collider> Colliders = new List<Collider>();
        internal readonly List<RigidbodySpawner> Loose = new List<RigidbodySpawner>();
        internal readonly List<GameObject> Extras = new List<GameObject>();
        internal readonly Dictionary<Limb, GameObject> Folds = new Dictionary<Limb, GameObject>();
        internal readonly Dictionary<Limb, Transform> Stumps = new Dictionary<Limb, Transform>();
        internal readonly Tailor Tailor = new Tailor();
        internal readonly List<Face> Faces = new List<Face>(); internal readonly List<SkinnedMeshRenderer> ToRead = new List<SkinnedMeshRenderer>(); internal readonly List<GameObject> Channels = new List<GameObject>(); internal int HoleCount; internal bool Innards; internal readonly List<Hole> Trunk = new List<Hole>(); internal readonly List<Cavity> Cavities = new List<Cavity>(); internal readonly List<Gut> Guts = new List<Gut>(); internal Pose Pose; internal float NextSweep, ShotAt; internal int Shots, NoBone, Beyond; internal bool Asked = true; internal Gore.Book Gore; internal readonly List<Hole> Seen = new List<Hole>(); internal float NextKeep; internal bool Told; internal readonly HashSet<int> Other = new HashSet<int>(); internal float Blown = -9f, NextLook; internal Vector3 BlownFrom = Vector3.one * 99999f; internal readonly HashSet<long> Looked = new HashSet<long>(); internal Half Half;
        internal Slice Open; // half a head
        internal int HeadStage, NextFor; internal Prep Next; internal float HeadAt = -9f, HeadLate; internal Vector3 HeadPush; internal readonly List<GameObject> Inside = new List<GameObject>();
        internal readonly Dictionary<Limb, float> LegAt = new Dictionary<Limb, float>(); // when it was decided how much of a leg goes
        internal readonly List<Severed> Pending = new List<Severed>();
        internal float Metres, Drained; internal int Moves; internal object Puddle; internal Transform Wound; internal bool Standing, Up, Air, Own, Tall, Finished; internal float Limp = Time.time, CalmSince = Time.time, NextSink, NextWall, AtWall, TallSince, NextSwing, Quiet; internal int Swings; internal int BareAt, Luck; internal bool Crawls; internal float CrawlAt = -9f; internal Vector3 PoolHips, Tip; internal Rigidbody[] Heavy; internal int Saves; internal float NextAir, Born = Time.time, HalvedAt = -9f; internal float HeldUntil, FastUntil, SlowUntil, AwakeSince, AwakeUntil;
        internal bool WantHelmet; internal Vector3 HelmetDir;
        internal Share Share; internal readonly List<Shared.Cut> Untold = new List<Shared.Cut>(); internal Piece Helmet; internal Slot HelmetSlot; internal Item HelmetItem;
    }

    /// A chest or belly that was torn open. It grows with every hit.
    internal class Cavity { internal Hole First, Waiting; internal float Wide; internal int Hits; internal readonly List<GameObject> Edge = new List<GameObject>(); }

    /// On its way to being torn in two.
    internal class Half { internal Vector3 From; internal float Power, Until; internal Slice Slice; internal bool Apart; internal Transform Top; internal readonly Dictionary<string, Transform> Above = new Dictionary<string, Transform>(), Below = new Dictionary<string, Transform>(); }

    /// A body that still has some muscle left. It holds the pose it died in, tries to keep its hips over its feet, takes steps to catch itself,
    /// and loses all of that within a second or two. Tuned in a simulation of Tarkov's own skeleton.
    internal class Fall
    {
        internal enum Style { Drop, Crumple, Stagger, Leg }

        private static readonly string[] Names = { "Pelvis", "Spine2", "Spine3", "Head", "LUpperarm", "RUpperarm", "LForearm1", "RForearm1", "LThigh1", "RThigh1", "LCalf", "RCalf" };
        private static readonly int[] Parents = { -1, 0, 1, 2, 2, 2, 4, 5, 0, 0, 8, 9 };
        private const int Pelvis = 0, Chest = 2;

        internal readonly Body Body;
        internal readonly bool Ready;
        internal readonly string Why = "";
        private readonly Style _style;
        internal readonly bool Murphy; private bool _homed; private Vector3 _home; private float _lastHit; // stays up until the shooting stops
        private bool Kept { get { return Murphy && (!_sprint || _t > _runEnd) && _t - _lastHit < Plugin.Patience.Value; } }
        private readonly Rigidbody[] _rb = new Rigidbody[12];
        private readonly float[] _inertia = new float[12];
        private readonly Quaternion[] _rel = new Quaternion[12];
        private readonly bool[] _off = new bool[12];
        private readonly Leg[] _legs = new Leg[2];
        internal readonly float Speed;
        internal readonly int Extra; internal int Steps;
        private readonly bool _carry;
        // Running on: which way, until when. Then the wall: when he hit it, and how it faces.
        private readonly bool _sprint; private readonly float _runEnd; private Vector3 _runWay; private readonly Vector3 _aim; private float _crash = -1f, _impact, _nextLook, _nextSmear; private Vector3 _wallN, _wallAt; private int _smears;
        private float Press { get { return _crash < 0f ? 0f : Smooth((_t - _crash) / .18f); } }
        private readonly float _reach = .3f; private float _stepTime = .27f;
        private readonly Vector3 _run, _lean, _chestOff;
        private readonly Vector3 _dir, _upPelvis, _upChest;
        private readonly Struggle _reachFor;
        private readonly float _mass, _height; private float _time;
        private readonly Transform[] _palms = new Transform[2];
        private readonly bool[] _holds = new bool[2], _wants = new bool[2]; private int _main = -1; private float _letGo = -1f, _dropped = -1f, _onIt, _tried; private readonly bool _folds; private readonly Vector3 _frontHip; private readonly Vector3[] _hinge = new Vector3[4];
        private readonly bool _arms;
        private readonly Vector3 _front;
        private readonly float[] _ph = new float[8];
        private readonly float _beat;
        private float _wince, _nextWince = .15f;
        // One lurch after another: a rush, a near stop, never quite the same way.
        private float _pace, _nextLurch, _dip, _kickUntil; private Vector3 _way, _whip, _kick; private readonly float[] _fling = new float[2]; private readonly Vector3[] _throw = new Vector3[2];

        private void Lurch(float dt)
        {
            float fade = Mathf.Exp(-6f * dt), wild = Plugin.Violence.Value;
            _whip *= fade; _fling[0] *= fade; _fling[1] *= fade; _dip *= Mathf.Exp(-5f * dt);
            if (_t < _nextLurch) return;
            _nextLurch = _t + UnityEngine.Random.Range(.35f, .75f);
            if (_folds) wild *= .5f;
            float q = UnityEngine.Random.value, usual = Speed < .6f ? 1.55f : Mathf.Clamp(Speed * 1.1f, 1.5f, 2.6f);
            _pace = (Murphy ? .32f : 1f) * Mathf.Min(2.7f, 1.25f * Plugin.StaggerSpeed.Value * usual * (q < .45f ? UnityEngine.Random.Range(1.15f, 1.6f) : q < .8f ? UnityEngine.Random.Range(.75f, 1.05f) : UnityEngine.Random.Range(.25f, .5f)));
            Vector3 main = Speed > .6f ? (_run / Speed * .8f + _dir * .35f).normalized : _dir;
            _way = Quaternion.Euler(0f, UnityEngine.Random.Range(-34f, 34f) * (_folds ? .55f : 1f), 0f) * main;
            float any = UnityEngine.Random.Range(0f, 6.28f);
            _whip = (_way * (UnityEngine.Random.Range(.2f, .55f) * (UnityEngine.Random.value < .33f ? -1f : 1f)) + new Vector3(Mathf.Cos(any), 0f, Mathf.Sin(any)) * UnityEngine.Random.Range(.1f, .35f)) * wild;
            if (UnityEngine.Random.value < .4f) _dip = UnityEngine.Random.Range(.1f, .2f) * wild; // a knee gives way for a moment
            // A kick through the chest and the arms, gone in a tenth of a second.
            Vector3 u = _whip.sqrMagnitude > .0001f ? _whip.normalized : _way;
            _kickUntil = _t + .09f;
            _kick = (Vector3.Cross(Vector3.up, u) * UnityEngine.Random.Range(.6f, 1.1f) + Vector3.up * (UnityEngine.Random.Range(.3f, .9f) * (UnityEngine.Random.value < .5f ? -1f : 1f))) * (650f * wild);
            for (int k = 0; k < 2; k++)
            {
                _fling[k] = UnityEngine.Random.Range(.15f, .35f) * wild;
                _throw[k] = (u * UnityEngine.Random.Range(-.6f, 1f) + Vector3.up * UnityEngine.Random.Range(-.3f, .5f) + UnityEngine.Random.insideUnitSphere * .5f) * (100f * wild);
            }
        }
        internal string ArmsText { get { return (_sprint ? ", runs on" : "") + (!_arms ? "" : (_wants[0] && _wants[1] ? ", both hands to the wound" : _main >= 0 ? ", " + (_main == 0 ? "left" : "right") + " hand to the wound" : ", arms free")); } }
        private bool _overEdge; private float _t, _nextCare, _wait = .12f;
        private int _last, _stepping = -1; private readonly bool _midStride;
        private Vector3 _before; private float _went; private float _hitUntil = .06f, _lostAt = -1f; private int _hits; private readonly float _power;
        internal string Ended { get { return (_tried > 0f ? ", hands on the wound " + (100f * _onIt / _tried).ToString("0") + "% of the time" : "") + (_dropped >= 0f ? ", dropped the gun at " + _dropped.ToString("0.00") + " s" : _reachFor != null && _reachFor.Hands.Busy(1) ? ", still has the gun" : "") + (_midStride ? ", caught in mid-stride" : "") + (_lostAt >= 0f ? ", balance lost at " + _lostAt.ToString("0.0") + " s" : "") + ", " + _went.ToString("0.0") + " m" + (_hits > 0 ? ", hit " + _hits + "x while falling" : ""); } }

        /// Another bullet landed. HollywoodFX pushes hard for each one, which would sweep him off his feet.
        internal void Hit(Vector3 dir, Vector3 at, float power)
        {
            _hits++; if (Murphy && _t < _time - .45f) _lastHit = _t; _hitUntil = _t + .05f; _jolt = .2f * Mathf.Clamp(power, 1f, 2.2f);
            if (_style != Style.Stagger || _t > _time - .5f) return;
            // It turns him, folds him, and costs him strength.
            if (!Murphy) _time = Mathf.Max(_t + .75f, _time - .16f * power * Plugin.FightTime.Value);
            Vector3 push = Flat(dir), off = Flat(at - _rb[Chest].worldCenterOfMass); if (push.sqrMagnitude < .01f) return; push.Normalize();
            float wild = Mathf.Max(.4f, Plugin.Violence.Value) * power;
            _whip += push * (.35f * power); _dip = Mathf.Max(_dip, .1f * power); _kickUntil = _t + .08f;
            _kick = (Vector3.Cross(Vector3.up, push) * .7f + Vector3.up * (Mathf.Clamp(Vector3.Dot(Vector3.Cross(off, push), Vector3.up), -.2f, .2f) * 6f)) * (650f * wild);
            for (int k = 0; k < 2; k++) _throw[k] = (push * .7f + UnityEngine.Random.insideUnitSphere * .6f) * (100f * wild);
            _way = (_way * .4f + push * .6f).normalized; _pace = Mathf.Max(_pace, Mathf.Min(2.7f, 1.7f * power) * (Murphy ? .4f : 1f));
        }
        private float _jolt = .2f;

        /// Turns the shove of a bullet into a jolt he can stagger through.
        private void Steady()
        {
            Vector3 com = Vector3.zero;
            foreach (Rigidbody r in _rb) com += r.velocity * (r.mass / _mass);
            if (_t <= _hitUntil)
            {
                Vector3 shove = Flat(com - _before);
                float most = _t <= .06f ? .8f * Mathf.Clamp(_power, .7f, 2.2f) : _jolt, size = shove.magnitude;
                if (size > most)
                {
                    Vector3 cut = shove * (1f - most / size);
                    // Murphy is hit all the time. Calmed down after every bullet he would stand there like a statue, so only the shove goes and the rest shakes him.
                    if (!Muscle.Off && Murphy) { foreach (Rigidbody r in _rb) { Vector3 own = Vector3.ClampMagnitude(r.velocity - com, 2.6f); r.velocity = com - cut + own; r.angularVelocity = Vector3.ClampMagnitude(r.angularVelocity, 9f); } }
                    else if (!Muscle.Off) foreach (Rigidbody r in _rb) { r.velocity = com - cut + Vector3.ClampMagnitude((r.velocity - com) * .1f, .5f); r.angularVelocity *= .2f; }
                    com -= cut;
                }
            }
            _before = com;
        }
        private readonly int _solid;

        private class Leg
        {
            internal Transform Foot, Hip; internal Rigidbody Calf; internal bool Bad, Void; // Void: there is nothing under this foot
            internal Vector3 Plant, From, To; internal float Lift, Began;
        }

        internal Fall(Body b, Style style, string bad, Death d, Struggle reach, bool murphy = false)
        {
            Murphy = murphy;
            Body = b; _style = style; _power = Round.Of(d.Ammo).Felt; _reachFor = reach != null && reach.Ready ? reach : null;
            _solid = EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK;
            for (int i = 0; i < 12; i++)
            {
                if (!b.Bones.TryGetValue("Base Human" + Names[i], out Transform t) || t == null) { Why = "no bone " + Names[i]; return; }
                var s = t.GetComponent<RigidbodySpawner>();
                _rb[i] = s != null ? s.Rigidbody : null;
                if (_rb[i] == null || _rb[i].isKinematic) { Why = "no physics on " + Names[i]; return; }
                _off[i] = b.Loose.Contains(s);
                Vector3 n = _rb[i].inertiaTensor;
                _inertia[i] = Mathf.Max(.001f, (n.x + n.y + n.z) / 3f);
                _mass += _rb[i].mass;
            }
            // The hit itself may move them, but not send them flying: that would leave nothing to balance.
            Vector3 com = Vector3.zero, run = style != Style.Drop && d.Run.magnitude > 1.8f && d.Run.magnitude > b.Corpse.Ragdoll._velocity.magnitude ? d.Run : b.Corpse.Ragdoll._velocity;
            foreach (Rigidbody r in _rb) com += r.velocity * (r.mass / _mass);
            bool drop = style == Style.Drop;
            Vector3 kept = run * (drop ? .6f : 1f) + Vector3.ClampMagnitude(com - run, drop ? .4f : 1.2f * Mathf.Clamp(_power, .7f, 2.2f));
            foreach (Rigidbody r in _rb) { r.velocity = kept + Vector3.ClampMagnitude((r.velocity - com) * .4f, 3f); r.angularVelocity *= .4f; }
            // The game's own push comes a frame later, so it needs the same limit.
            CorpseRagdoll doll = b.Corpse.Ragdoll;
            if (doll._hasImpulse) doll._impulseThrust = Mathf.Min(doll._impulseThrust, drop ? 12f : 30f * Mathf.Clamp(_power, .7f, 2.2f));
            Ready = true; _before = kept;
            run.y = 0f; _run = run; Speed = run.magnitude;
            if (drop) return;

            for (int i = 1; i < 12; i++) _rel[i] = Quaternion.Inverse(_rb[Parents[i]].rotation) * _rb[i].rotation;
            Vector3 dir = d.Dir; dir.y = 0f;
            _dir = dir.sqrMagnitude > .001f ? dir.normalized : -b.Root.forward;
            _upPelvis = Quaternion.Inverse(_rb[Pelvis].rotation) * Vector3.up;
            _upChest = Quaternion.Inverse(_rb[Chest].rotation) * Vector3.up;
            _time = (style == Style.Crumple ? .75f : style == Style.Leg ? 1f : 1.7f) * Plugin.FightTime.Value * UnityEngine.Random.Range(.85f, 1.15f);
            _height = _rb[Pelvis].worldCenterOfMass.y;
            _lean = _dir;
            _carry = style == Style.Stagger && Speed > .6f;
            if (_carry)
            {
                // He was on the move: that carries on, with quicker and longer steps, while he leans against it.
                _time = Mathf.Min(2.1f, 1.35f + .2f * Speed) * Plugin.FightTime.Value * UnityEngine.Random.Range(.85f, 1.1f);
                _lean = _run / Speed * -.25f + _dir * .4f;
                _stepTime = Mathf.Max(.19f, .27f - .025f * Speed);
                _reach = .38f; _wait = .02f;
                _runWay = _aim = _run / Speed;
                if (Speed > 2.1f && UnityEngine.Random.value * 100f < Plugin.RunOn.Value)
                {
                    _sprint = true; _runEnd = Mathf.Min(1.9f, .8f + .22f * Speed); _time = Mathf.Max(_time, _runEnd + .9f);
                    // Hurt people drift, and they end up on what is beside them. A wall not far off his way pulls him a little.
                    float best = 99f, far = Mathf.Min(3.8f, Speed * .92f) * _runEnd * .85f; Vector3 from = _rb[Chest].worldCenterOfMass;
                    if (UnityEngine.Random.value < .8f)
                        for (int k = -3; k <= 3; k++)
                        {
                            Vector3 way = Quaternion.Euler(0f, k * 12f, 0f) * _runWay;
                            if (!Physics.Raycast(from, way, out RaycastHit wall, far, _solid) || Mathf.Abs(wall.normal.y) > .4f || wall.distance < .7f) continue;
                            float cost = wall.distance + Mathf.Abs(k) * .6f; if (cost < best) { best = cost; _aim = way; }
                        }
                }
            }
            // Little rounds let him stumble on for longer, heavy ones cut it short.
            if (style == Style.Stagger && !_sprint && Plugin.AmmoImpact.Value > 0f) _time *= Mathf.Max(.35f, 1.3f - .42f * _power);
            if (style == Style.Stagger && Plugin.ExtraSteps.Value > 0)
            {
                Extra = UnityEngine.Random.Range(1, Plugin.ExtraSteps.Value + 1);
                if (_power != 1f) Extra = Mathf.RoundToInt(Extra * Mathf.Max(.2f, 1.3f - .42f * _power));
                _time += Extra * (_stepTime + (_carry ? .01f : .04f)) / .8f * (style == Style.Stagger ? .8f : 1f); // steps are taken during the first 80% of the time
            }
            if (style == Style.Stagger) for (int i = 0; i < 12; i++) { int k = i; Bridge.Try("fast legs", () => { float had = _rb[k].maxAngularVelocity; _rb[k].maxAngularVelocity = Mathf.Max(had, 16f); _spin[k] = had; }); } // legs have to swing fast enough
            _chestOff = Flat(_rb[Chest].worldCenterOfMass - _rb[Pelvis].worldCenterOfMass);
            int standing = 0, air = -1; float highest = 0f, airFloor = 0f;
            for (int k = 0; k < 2; k++)
            {
                string side = k == 0 ? "L" : "R";
                if (!b.Bones.TryGetValue("Base Human" + side + "Foot", out Transform foot) || foot == null) { Ready = false; Why = "no foot"; return; }
                var leg = _legs[k] = new Leg { Foot = foot, Hip = _rb[8 + k].transform, Calf = _rb[10 + k], Bad = side == bad || _off[8 + k] || _off[10 + k] };
                leg.Plant = foot.position;
                if (!Floor(foot.position, out float y)) { leg.Lift = .09f; leg.Void = true; continue; }
                float above = foot.position.y - y;
                leg.Lift = above > .35f ? .1f : Mathf.Clamp(above, .05f, .16f);
                if (!leg.Bad && above > .16f && above > highest) { highest = above; air = k; airFloor = y; }
                leg.Plant.y = y + leg.Lift;
                if (_rb[Pelvis].worldCenterOfMass.y - y > .6f) standing++;
            }
            if (standing == 0) { Ready = false; Why = "not standing"; return; }
            if (style == Style.Stagger && air >= 0)
            {
                // Caught in mid-stride: the foot in the air is already taking a step, so let it finish that.
                Leg l = _legs[air];
                Vector3 hips = _rb[Pelvis].worldCenterOfMass;
                l.Lift = .1f; l.From = l.Plant = l.Foot.position;
                l.To = hips + Flat(l.Hip.position - _rb[Pelvis].transform.position) * 1.1f + _run * _reach;
                l.To.y = airFloor + .1f;
                _stepping = _last = air; Steps = 1; _midStride = true;
            }

            // What the arms do: out for balance, one hand to the wound, or both.
            for (int i = 0; i < 8; i++) _ph[i] = UnityEngine.Random.Range(0f, 6.28f);
            _beat = UnityEngine.Random.Range(.9f, 1.4f);
            _front = Quaternion.Inverse(_rb[Chest].rotation) * Flat(b.Root.forward).normalized;
            _arms = Plugin.ArmsMove.Value;
            _folds = _arms && !murphy && style != Style.Crumple && _reachFor != null && _reachFor.HasWound;
            _frontHip = Quaternion.Inverse(_rb[Pelvis].rotation) * Flat(b.Root.forward).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, Flat(b.Root.forward).normalized);
            for (int i = 1; i < 4; i++) _hinge[i] = Quaternion.Inverse(_rb[Parents[i]].rotation) * across;
            if (_arms)
                for (int k = 0; k < 2; k++)
                    if (!_off[6 + k]) b.Bones.TryGetValue(k == 0 ? "Base HumanLPalm" : "Base HumanRPalm", out _palms[k]);
            if (_reachFor != null && _reachFor.HasWound)
            {
                int hand = _reachFor.Nearest; if (_palms[hand] == null) hand = _reachFor.Hurt >= 0 ? -1 : 1 - hand;
                if (hand >= 0 && _palms[hand] != null)
                {
                    if (murphy) hand = -1; // his arms have to fly
                    if (hand >= 0) {_main = hand; _wants[hand] = true;
                    if (_reachFor.Hurt < 0 && _palms[1 - hand] != null) _wants[1 - hand] = _reachFor.OnTrunk; }
                }
            }
            // The gun: he drops it when he needs that hand, and mostly also when he does not.
            if (_arms && style != Style.Crumple && _reachFor != null && (_wants[1] || _reachFor.Hurt == 1 || UnityEngine.Random.value < .7f)) _letGo = _wants[1] ? UnityEngine.Random.Range(.06f, .2f) : UnityEngine.Random.Range(.15f, .8f);
        }

        /// He bends over the wound. What has to point up in the end is then not his back but something behind it.
        private float Fold { get { return _reachFor != null && _style != Style.Crumple ? (_reachFor.Bow + (_sprint ? Mathf.Max(0f, 42f - _reachFor.Bow) * (_crash < 0f ? 1f : 1f - .7f * Press) : 0f)) * Smooth(_t / (_sprint ? .3f : .4f)) : 0f; } }
        private static Vector3 Tip(Vector3 up, Vector3 front, float degrees) { if (degrees <= 0f) return up; float a = degrees * Mathf.Deg2Rad; return (up * Mathf.Cos(a) - front * Mathf.Sin(a)).normalized; }
        private Vector3 Bowed { get { return Tip(_upChest, _front, Fold); } }

        private void Arms(float x, float tone)
        {
            if (tone <= 0f) return;
            if (_letGo > 0f && _t > _letGo) { Joint tie = Body.Corpse.Ragdoll._weaponJoint; if (tie != null) { UnityEngine.Object.Destroy(tie); _dropped = _t; _letGo = -1f; } }
            for (int k = 0; k < 2; k++) _holds[k] = _wants[k] && _t > .1f && !_reachFor.Hands.Busy(k);
            Vector3 chest = _rb[Chest].worldCenterOfMass, front = Flat(_rb[Chest].rotation * _front), left = _rb[4].transform.position, right = _rb[5].transform.position;
            front /= Mathf.Max(.2f, front.magnitude);
            Vector3 side = Flat(right - left); side /= Mathf.Max(.2f, side.magnitude);
            Vector3 speed = Flat(_rb[Chest].velocity), ahead = speed / Mathf.Max(.4f, speed.magnitude);
            Vector3 wound = _holds[0] || _holds[1] ? _reachFor.Wound : chest;
            float feet = Mathf.Min(_legs[0].Foot.position.y, _legs[1].Foot.position.y), tilt = 1f - (_rb[Chest].rotation * Bowed).y;
            // Hands only go out in front once the ground is near. High up it looks like sleepwalking.
            float down = (_style == Style.Stagger ? Smooth((_t - (_time - .65f)) / .4f) : Smooth((x - .62f) / .25f)) * Smooth((1.02f - (chest.y - feet)) / .3f), swing = Plugin.ArmSwing.Value, power = Mathf.Sqrt(tone), w = 6.283f * _beat * _t;
            for (int k = 0; k < 2; k++)
            {
                if (_palms[k] == null) continue;
                Rigidbody upper = _rb[4 + k], fore = _rb[6 + k];
                Vector3 shoulder = k == 0 ? left : right, o = k == 0 ? -side : side, hand = _palms[k].position, to; bool hurt = _reachFor != null && _reachFor.Hurt == k; float fall = _holds[k] && k == _main ? 0f : down;
                to = shoulder;
                if (_holds[k])
                    // Pressed on the wound, trembling a little.
                    to = wound + o * (_holds[0] && _holds[1] ? .04f : 0f) + Vector3.up * (.012f * Mathf.Sin(w * 2f + _ph[k]));
                if (!_holds[k])
                {
                    float gap = Vector3.Dot(shoulder - _wallAt, _wallN);
                    if (_crash > 0f && !hurt && gap > 0f && gap < .55f && down < .5f) to = shoulder - _wallN * Mathf.Max(0f, gap - .03f) + o * .1f + Vector3.up * .06f; // flat against the wall
                    else if (hurt) to = shoulder - o * .06f + front * .17f + Vector3.up * (-.34f + .01f * Mathf.Sin(w + _ph[k])); // held against the belly, elbow bent
                    else
                    {
                        // Close to the body. It only comes out as far as he is losing his balance.
                        float need = Mathf.Clamp01((tilt - .06f) * 3.5f + Mathf.Abs(Vector3.Dot(speed, o)) * .35f) * Mathf.Min(1.5f, swing);
                        to = shoulder + o * (.12f + .17f * need) + front * (.13f + .06f * need + .05f * swing * Mathf.Cos(w * .8f + _ph[k + 2])) + Vector3.up * (-.43f + .2f * need + .04f * swing * Mathf.Sin(w * .9f + _ph[k + 4]));
                        to += (o * (_fling[k] * .3f) - _way * (_fling[k] * .4f)) * swing;
                    }
                }
                // Going down: hands reach for the ground.
                to = Vector3.Lerp(to, chest + ahead * .42f + o * .2f - Vector3.up * .38f, fall);
                to = shoulder + Vector3.ClampMagnitude(to - shoulder, .5f);

                if (_folds && !_holds[k] && !hurt && fall < .3f && !(_crash > 0f))
                {
                    // The other arm stays tucked in front of the belly too. It only comes out while he is really tipping over.
                    float tip = Mathf.Clamp01((tilt - .16f) * 3f);
                    to = Vector3.Lerp(shoulder + Vector3.ClampMagnitude(chest + front * .2f + o * .05f - Vector3.up * .16f - shoulder, .5f), to, tip);
                }
                float mass = fore.mass * (hurt ? .4f : .75f);
                bool press = _holds[k] && fall < .3f;
                if (press && (to - hand).sqrMagnitude < .025f) _reachFor.Press(k);
                bool firm = press || (_folds && fall < .3f); float soft = Mathf.Min(1f, .02f / Mathf.Max(.001f, Time.fixedDeltaTime)), tired = firm && _t < _time ? Mathf.Max(power, .9f) : power;
                if (press) { _tried += Time.fixedDeltaTime; if ((to - hand).sqrMagnitude < .0144f) _onIt += Time.fixedDeltaTime; }
                // It keeps up with the spot on his body, also while the chest turns away under it.
                Vector3 with = firm ? _rb[Chest].GetPointVelocity(hand) : _rb[Chest].velocity;
                Vector3 pull = Vector3.ClampMagnitude((to - hand) * (firm ? 480f * soft * soft : 190f) - (firm ? 26f * soft : 15f) * (fore.GetPointVelocity(hand) - with), firm ? 150f : 80f) * (mass * tired * Mathf.Min(1f, _t / .12f));
                if (firm)
                {
                    // The elbow stays beside the ribs.
                    Vector3 elbow = fore.transform.position, beside = shoulder + o * .1f + front * .08f - Vector3.up * .24f;
                    Vector3 guide = Vector3.ClampMagnitude((beside - elbow) * 160f - 6f * (upper.GetPointVelocity(elbow) - with), 30f) * (upper.mass * .6f * tired);
                    upper.PushAt(guide, elbow); _rb[Chest].Push(guide * -.9f);
                }
                fore.PushAt(pull, hand); _rb[Chest].Push(pull * -.8f);
                Vector3 carry = Vector3.up * (9.81f * .95f * power);
                upper.Push(carry * upper.mass); fore.Push(carry * fore.mass);
                _rb[Chest].Push(carry * (-.6f * (upper.mass + fore.mass)));
            }
        }

        private readonly float[] _spin = new float[12];
        internal void Done() { for (int i = 0; i < 12; i++) if (_spin[i] > 0f && _rb[i] != null) { int k = i; Bridge.Try("fast legs", () => _rb[k].maxAngularVelocity = _spin[k]); } }

        /// The middle between the feet he can stand on.
        private Vector3 Standing()
        {
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (Leg l in _legs) if (!l.Bad && !l.Void) { sum += l.Foot.position; n++; }
            return n > 0 ? sum / n : _rb[Pelvis].worldCenterOfMass;
        }

        private bool Floor(Vector3 at, out float y)
        {
            bool hit = Physics.Raycast(at + Vector3.up * .5f, Vector3.down, out RaycastHit h, 1.4f, _solid);
            y = hit ? h.point.y : at.y - .1f;
            return hit;
        }

        /// A floor this foot can come down on from where it was. Looks around a little too: gratings have holes, steps have edges.
        private bool Ground(Vector3 at, float was, out float y)
        {
            for (int i = 0; i < 5; i++) if (Floor(at + new Vector3(i == 1 ? .07f : i == 2 ? -.07f : 0f, 0f, i == 3 ? .07f : i == 4 ? -.07f : 0f), out y) && Mathf.Abs(y - was) < .45f) return true;
            y = was; return false;
        }

        private static float Smooth(float x) { return Mathf.SmoothStep(0f, 1f, x); }
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// One physics step. False when there is no life left in it.
        internal bool Step(float dt)
        {
            if (Body.Corpse == null || Body.Corpse.Ragdoll == null) return false;
            if (_t >= _nextCare) { _nextCare = _t + .1f; if (!Bodies.Revive(Body, "while he staggers")) return false; }
            foreach (Rigidbody r in _rb) if (r == null) return false; else if (r.isKinematic) { if (!Bodies.Revive(Body, "while he staggers")) return false; break; }
            _t += dt; if (Murphy && Body.Share != null && Body.Share.Pulled) _lastHit = _t; // somebody else keeps him dancing
            float soft = Mathf.Min(1f, .02f / dt); // slow computers take long steps, and stiff legs would start to shake
            bool kept = Kept;
            if (kept) _time = _t + 1.35f; // the end stays just out of reach
            if (kept) { _whip = Vector3.ClampMagnitude(_whip, .42f); _dip = Mathf.Min(_dip, .09f); }
            float x = Murphy ? (kept ? .1f : Mathf.Clamp01(1f - (_time - _t) / 1.5f)) : _t / _time;
            if (_t > _time + Mathf.Min(.35f * _time, .6f)) return false;
            Steady();
            bool stagger = _style == Style.Stagger;
            // However long he fights for balance, the end of it is quick: no sinking down in slow motion.
            float close = Mathf.Min(.55f * _time, .85f), ending = Mathf.Clamp01((_t - (_time - close * 1.05f)) / (close * 1.05f));
            float life = 1f - Smooth((_t - (_time - close)) / close), tone = Mathf.Clamp01((_time + .5f - _t) / Mathf.Min(_time + .5f, 2.2f));
            if (stagger)
            {
                Lurch(dt);
                if (_t < _kickUntil && life > .3f)
                {
                    // Murphy takes hit after hit: the more he is bent already, the less the next one twists him.
                    Vector3 kick = _kick * (kept ? .6f / Mathf.Max(1f, _power) * Smooth(((_rb[Chest].rotation * _upChest).y - .72f) / .2f) : 1f);
                    _rb[Chest].Twist(kick, ForceMode.Acceleration); _rb[Pelvis].Twist(kick * -.35f, ForceMode.Acceleration);
                    if (!_off[3]) _rb[3].Twist(kick * .5f, ForceMode.Acceleration);
                    for (int k = 0; k < 2; k++)
                    {
                        if (_off[6 + k] || _holds[k]) continue;
                        Vector3 thrown = _throw[k] * (_rb[6 + k].mass * .4f);
                        _rb[6 + k].Push(thrown); _rb[Chest].Push(thrown * -.6f);
                    }
                }
            }

            // Muscles: every joint pulls back to the pose they died in, weaker and weaker.
            for (int i = 1; i < 12; i++)
            {
                if (_off[i]) continue;
                int p = Parents[i];
                float k = tone;
                if (i >= 8) { k *= stagger ? .5f : .35f; if (_legs[i % 2].Bad) k = 0f; }
                else if (i >= 4) k *= _palms[i % 2] != null ? (_folds ? .05f : .16f) : .45f;
                else k *= stagger ? 2.2f : 1.5f;
                if (k <= 0f) continue;
                Quaternion e = _rb[p].rotation * (_folds && i < 4 ? Quaternion.AngleAxis(i == 3 ? 14f * Smooth(_t / .4f) : Fold * .3f, _hinge[i]) * _rel[i] : _rel[i]) * Quaternion.Inverse(_rb[i].rotation);
                if (e.w < 0f) e = new Quaternion(-e.x, -e.y, -e.z, -e.w);
                var axis = new Vector3(e.x, e.y, e.z);
                float m = axis.magnitude;
                Vector3 err = m < 1e-5f ? Vector3.zero : axis * (2f * Mathf.Atan2(m, e.w) / m);
                Vector3 acc = Vector3.ClampMagnitude(220f * k * err - 20f * Mathf.Sqrt(k) * (_rb[i].angularVelocity - _rb[p].angularVelocity), 250f);
                _rb[i].Twist(acc, ForceMode.Acceleration);
                _rb[p].Twist(-acc * Mathf.Min(1f, _inertia[i] / _inertia[p]), ForceMode.Acceleration);
            }
            _wince *= Mathf.Exp(-7f * dt);
            if (_t > _nextWince) { _wince = UnityEngine.Random.Range(-.3f, .3f); _nextWince = _t + UnityEngine.Random.Range(.3f, .7f); }
            if (_arms) Arms(x, tone);
            if (life <= 0f) return true;

            // Are there feet to stand on, and are the hips still close enough to them?
            Vector3 pelvis = _rb[Pelvis].worldCenterOfMass, mid = Vector3.zero; int feet = 0;
            for (int k = 0; k < 2; k++)
            {
                Leg l = _legs[k];
                bool moving = _stepping == k;
                float above = l.Foot.position.y - (l.Plant.y - l.Lift);
                if (l.Bad || l.Void || above > (moving ? .6f : .24f) || above < -.4f) continue;
                // A foot on its way counts for where it is by now, not for where it left.
                if (moving) { Vector3 at = Vector3.Lerp(l.From, l.To, Smooth((_t - l.Began) / _stepTime)); at.y = l.To.y; mid += at; }
                else mid += l.Plant;
                feet++;
            }
            float ground = 0f;
            // Murphy hangs on invisible strings: with both feet off he still knows where the floor is.
            bool under = kept && Floor(pelvis + Vector3.down * .5f, out ground);
            if (feet == 0 && under) { mid = new Vector3(pelvis.x, ground + .09f, pelvis.z); feet = 1; }
            if (feet == 0) { if (_lostAt < 0f) _lostAt = _t; return true; }
            Vector3 off = Flat(pelvis - mid / feet);
            float hold = life * (1f - Smooth((off.magnitude - .28f - (_sprint && _crash < 0f ? .3f : 0f) - .12f * Press - (stagger ? .15f * Mathf.Max(0f, 1f - _t / .6f) : 0f)) / .3f));
            if (under) hold = Mathf.Max(hold, .8f);
            if (hold <= .001f) { if (_lostAt < 0f) _lostAt = _t; return true; }

            float height = _style == Style.Crumple ? 1f - .55f * Smooth(x) : _style == Style.Leg ? 1f - .45f * Smooth(x) : .93f - .3f * Smooth(ending) - _dip - (_crash > 0f ? .3f * Smooth(ending) : 0f);
            float floor = mid.y / feet - .09f, target = floor + (_height - floor) * height;
            float az = Mathf.Clamp(60f * (target - pelvis.y) - 11f * _rb[Pelvis].velocity.y, -6f, 12f);
            Vector3 up = Vector3.up * (_mass * (9.81f * .92f + az) * hold);
            _rb[Pelvis].Push(up * .55f); _rb[Chest].Push(up * .45f);
            Upright(Pelvis, _folds ? Tip(_upPelvis, _frontHip, Fold * .4f) : _upPelvis, x, hold); Upright(Chest, Bowed, x, hold);

            if (stagger) LookForWall(pelvis);
            // The hips drift the way the bullet went.
            Vector3 speed = Flat(_rb[Pelvis].velocity), want = _dir * ((stagger ? .95f : _style == Style.Crumple ? .12f : .2f) * (1f - .4f * x));
            if (stagger)
            {
                want = _way * (_pace * (1f - .35f * x) * (1f - .9f * Smooth(ending)));
                // The body may not run away from its feet, or it looks like he is being dragged.
                float behind = Vector3.Dot(pelvis - Standing(), want.sqrMagnitude > .0001f ? want.normalized : _way);
                want *= 1f - .75f * Smooth((behind - .14f) / .22f);
                if (_sprint && _crash < 0f) want = RunOn(want, Smooth(ending), dt);
                else if (_crash > 0f) want = Vector3.ProjectOnPlane(_runWay, _wallN) * (_impact * .45f * (1f - Smooth((_t - _crash) / .7f))) - _wallN * (.55f * (1f - .5f * Smooth(ending)));
                if (kept && _crash < 0f)
                {
                    // He dances on the spot instead of being shot across the map.
                    if (!_homed) { _homed = true; _home = pelvis; }
                    want = want * .8f + Vector3.ClampMagnitude(Flat(_home - pelvis) * 1.6f, 1.6f);
                }
                _stepTime = Mathf.Max(.16f, .25f - .045f * speed.magnitude); _went += speed.magnitude * dt;
            }
            if (stagger)
            {
                // The back: chest kept over the hips, pushing off against them.
                Vector3 bend = Flat(_rb[Chest].worldCenterOfMass - pelvis) - _chestOff * Mathf.Max(0f, 1f - x) - _lean * (.1f * x) - (_folds ? Flat(_rb[Chest].rotation * _front) * (.2f * Mathf.Sin(Fold * Mathf.Deg2Rad)) : Vector3.zero);
                Vector3 push = Vector3.ClampMagnitude(bend * -180f - Flat(_rb[Chest].velocity - _rb[Pelvis].velocity) * 13f, 22f) * (_mass * .55f * hold);
                _rb[Chest].Push(push); _rb[Pelvis].Push(-push);
            }
            if (stagger)
            {
                Vector3 a = Vector3.ClampMagnitude((want - speed) * 9f, 11f) * (hold * _mass);
                _rb[Pelvis].Push(a * .5f); _rb[Chest].Push(a * .4f);
            }
            else _rb[Pelvis].Push(Vector3.ClampMagnitude((want - speed) * 4f - off * 8f, 6f) * (hold * _mass * .4f));

            // And the feet try to catch up.
            if (stagger && _stepping < 0 && _t > _wait && hold > .25f)
            {
                int k = 1 - _last;
                if (!_legs[0].Bad && !_legs[1].Bad)
                {
                    // The foot that is left farthest behind goes first.
                    float a = Vector3.Dot(pelvis - _legs[0].Plant, speed), b = Vector3.Dot(pelvis - _legs[1].Plant, speed), v = Mathf.Max(.3f, speed.magnitude);
                    if (Mathf.Abs(a - b) / v > .12f) k = a > b ? 0 : 1;
                }
                Leg l = _legs[k];
                _last = k;
                if (!l.Bad)
                {
                    Steps++;
                    l.From = l.Plant; l.Began = _t; _stepping = k;
                    l.To = pelvis + Flat(l.Hip.position - _rb[Pelvis].transform.position) * 1.1f + speed * .36f + new Vector3(UnityEngine.Random.Range(-.05f, .05f), 0f, UnityEngine.Random.Range(-.05f, .05f));
                    l.To.y = l.Plant.y;
                    // Past the edge of a roof or a platform he steps into nothing, and down he goes.
                    l.Void = !Ground(l.To, l.Plant.y - l.Lift, out float y); l.To.y = y + l.Lift; if (l.Void && !_overEdge) { _overEdge = true; if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Stepped over an edge"); }
                }
            }
            for (int k = 0; k < 2; k++)
            {
                Leg l = _legs[k];
                if (l.Bad) continue;
                if (l.Void && _stepping != k) continue;
                Vector3 to = l.Plant;
                if (_stepping == k)
                {
                    float f = (_t - l.Began) / _stepTime;
                    if (f >= 1f) { to = l.Plant = l.To; _stepping = -1; _wait = _t + (_carry ? .01f : .04f); }
                    else to = Vector3.Lerp(l.From, l.To, Smooth(f)) + Vector3.up * (.13f * Mathf.Sin(Mathf.PI * f));
                }
                Vector3 foot = l.Foot.position;
                Vector3 acc = Vector3.ClampMagnitude((to - foot) * ((stagger ? 900f : 320f) * soft * soft) - (stagger ? 48f : 26f) * soft * l.Calf.GetPointVelocity(foot), stagger ? 260f : 70f) * hold;
                l.Calf.PushAt(acc * (l.Calf.mass * .8f), foot);
                if (stagger && _stepping == k)
                {
                    // The knee leads the way.
                    Rigidbody thigh = _rb[8 + k];
                    Vector3 hip = l.Hip.position, knee = l.Calf.transform.position;
                    Vector3 lead = hip + Vector3.ClampMagnitude(Flat(l.To - hip), .45f) * .6f + Vector3.down * .36f;
                    Vector3 lift = Vector3.ClampMagnitude((lead - knee) * 150f - 10f * (thigh.GetPointVelocity(knee) - _rb[Pelvis].velocity), 60f) * (thigh.mass * .8f * hold);
                    thigh.PushAt(lift, knee); _rb[Pelvis].Push(lift * -.6f);
                }
            }

            return true;
        }

        /// His legs carry on as if nothing had happened, only slower and slower, and not quite straight.
        private Vector3 RunOn(Vector3 otherwise, float ending, float dt)
        {
            float run = 1f - Smooth((_t - .55f * _runEnd) / (.7f * _runEnd));
            _runWay = (_runWay + Vector3.ClampMagnitude(_aim - _runWay, .8f * dt)).normalized; Vector3 weave = Vector3.Cross(Vector3.up, _runWay) * (.18f * Mathf.Sin(_t * 5.5f + _ph[0]));
            return Vector3.Lerp(otherwise, (_runWay + weave) * (Mathf.Min(3.8f, Speed * .92f) * (1f - .25f * _t / Mathf.Max(.1f, _runEnd))), run) * (1f - .8f * ending);
        }

        /// Walls in his way. He does not turn round in front of one, he goes right into it, hangs there for a moment and slides down.
        private void LookForWall(Vector3 pelvis)
        {
            if (_crash > 0f) { Smear(); return; }
            if (_t < _nextLook || Kept) return; _nextLook = _t + .02f;
            Vector3 chest = _rb[Chest].worldCenterOfMass, v = Flat(_rb[Chest].velocity * .5f + _rb[Pelvis].velocity * .5f); float speed = v.magnitude; if (speed < .8f) return;
            Vector3 way = v / speed; RaycastHit hit;
            // Bent over, the head and shoulders are first. A low wall gets him at the hips.
            if (!Physics.Raycast(chest, way, out hit, .34f + speed * .04f, _solid) && !Physics.Raycast(pelvis + Vector3.up * .05f, way, out hit, .3f + speed * .04f, _solid)) return;
            float into = -Vector3.Dot(v, hit.normal); if (Mathf.Abs(hit.normal.y) > .45f || into < .7f) return;
            _crash = _t; _impact = speed; _wallN = Flat(hit.normal).normalized; _wallAt = hit.point; if (_runWay == Vector3.zero) _runWay = way;
            float hard = Mathf.Clamp01(into / 3.5f);
            // One shoulder takes it: the chest turns, the head whips on.
            float turn = Vector3.Dot(Vector3.Cross(way, _wallN), Vector3.up); turn = Mathf.Abs(turn) > .1f ? Mathf.Sign(turn) : UnityEngine.Random.value < .5f ? -1f : 1f;
            _rb[Chest].Twist(Vector3.up * (turn * 9f * hard), ForceMode.VelocityChange); if (!_off[3]) _rb[3].Push(way * (1.6f * hard), ForceMode.VelocityChange);
            _whip = _wallN * (.25f * hard); _dip = Mathf.Max(_dip, .12f * hard); _nextLurch = _t + .8f; _kickUntil = _t;
            if (_main >= 0) _wants[1 - _main] = false; // the other hand goes to the wall
            _time = Mathf.Min(Mathf.Max(_time, _t + .9f), _t + UnityEngine.Random.Range(1.1f, 1.7f)); Stopped = "ran into a wall at " + speed.ToString("0.0") + " m/s";
            if (hard > .25f && _reachFor != null && _reachFor.HasWound) Plugin.Safe("Blood on the wall", () => Blood.Mark(hit, true, .05f + .07f * hard));
        }
        internal string Stopped = "";

        /// Sliding down he leaves a trail.
        private void Smear()
        {
            if (_t < _nextSmear || _smears >= 6 || _reachFor == null || !_reachFor.HasWound) return; _nextSmear = _t + .16f;
            Vector3 at = _rb[Chest].worldCenterOfMass; if (_rb[Chest].velocity.y > -.25f || !Physics.Raycast(at, -_wallN, out RaycastHit hit, .5f, _solid)) return;
            _smears++; Plugin.Safe("Blood on the wall", () => Blood.Mark(hit, true, UnityEngine.Random.Range(.03f, .06f)));
        }

        private void Upright(int i, Vector3 localUp, float x, float hold)
        {
            // Swaying, with sudden winces.
            Vector3 sway = _arms ? (new Vector3(Mathf.Sin(_t * 5.1f + _ph[6]), 0f, Mathf.Sin(_t * 4.3f + _ph[7])) * .13f + _dir * _wince) * (_style == Style.Stagger ? 1f : .5f) : Vector3.zero;
            if (_style == Style.Stagger) sway += _whip * (i == Chest ? 1f : .45f);
            Vector3 target = (Vector3.up + _lean * ((_style == Style.Leg ? .15f : .35f) * x) + sway * (_sprint && _crash < 0f ? .5f : 1f) - _wallN * (.2f * Press)).normalized;
            bool kept = Kept;
            Vector3 acc = Vector3.Cross(_rb[i].rotation * localUp, target) * (kept ? 420f : _style == Style.Stagger ? 230f : 140f) - (kept ? 24f : 15f) * _rb[i].angularVelocity;
            _rb[i].Twist(Vector3.ClampMagnitude(acc * hold, kept ? 450f : 260f), ForceMode.Acceleration);
        }
    }

    /// The sounds made for this mod, and how loud each one is from moment to moment, so the body can move with it.
    internal class Sound
    {
        internal AudioClip Clip; internal float[] Beat, Data; internal int Rate; internal float Length, Pitch;
        private static Dictionary<string, Sound> _all, _old;

        internal static Sound Get(string name)
        {
            if (_all == null) _all = Load("sounds.bin");
            return _all.TryGetValue(name, out Sound s) ? s : null;
        }

        /// The way they were before 5.6.
        internal static Sound Old(string name) { if (_old == null) _old = Load("oldsounds.bin"); return _old.TryGetValue(name, out Sound s) ? s : null; }

        internal static void Warm() { if (_all == null) _all = Load("sounds.bin"); if (Plugin.OldSounds.Value) Old("B1"); }
        private static Dictionary<string, Sound> Load(string from)
        {
            var all = new Dictionary<string, Sound>();
            using (var r = new BinaryReader(typeof(Sound).Assembly.GetManifestResourceStream(from)))
            {
                int count = r.ReadInt32(), rate = r.ReadInt32(), step = rate / 50;
                for (int i = 0; i < count; i++)
                {
                    string name = new string(new[] { (char)r.ReadByte(), (char)r.ReadByte() });
                    float pitch = r.ReadSingle();
                    var data = new float[r.ReadInt32()];
                    for (int k = 0; k < data.Length; k++) data[k] = r.ReadInt16() / 32768f;
                    var s = new Sound { Pitch = pitch, Data = data, Rate = rate, Length = data.Length / (float)rate, Clip = AudioClip.Create("OpusFX " + name, data.Length, 1, rate, false) };
                    s.Clip.SetData(data, 0); s.Clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    var raw = new float[data.Length / step];
                    for (int k = 0; k < raw.Length; k++) { float sum = 0f; for (int j = 0; j < step; j++) sum += data[k * step + j] * data[k * step + j]; raw[k] = Mathf.Sqrt(sum / step); }
                    var smooth = new float[raw.Length];
                    for (int k = 0; k < raw.Length; k++) smooth[k] = raw[Mathf.Max(0, k - 1)] * .25f + raw[k] * .5f + raw[Mathf.Min(raw.Length - 1, k + 1)] * .25f;
                    float loud = Mathf.Max(.001f, smooth.OrderBy(v => v).ElementAt((int)(smooth.Length * .97f)));
                    for (int k = 0; k < smooth.Length; k++) smooth[k] = Mathf.Min(1f, smooth[k] / loud);
                    s.Beat = smooth;
                    all[name] = s;
                }
            }
            return all;
        }

        /// For a clip of the game: how loud it is right now, filled in while it plays.
        internal float Live;

        internal float At(float time)
        {
            if (Beat == null) return Live;
            float i = time * 50f; int k = (int)i;
            if (i < 0f || k >= Beat.Length - 1) return 0f;
            return Mathf.Lerp(Beat[k], Beat[k + 1], i - k);
        }
    }

    /// A small mixing desk: the tone of one voice for everything, gentle compression, and the same loudness for every piece.
    internal static class Desk
    {
        internal const float Level = .14f; private static readonly float[] F = { 200f, 450f, 1000f, 2300f, 5200f };

        private static void Filter(float[] x, double b0, double b1, double b2, double a0, double a1, double a2)
        {
            b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0; double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < x.Length; i++) { double v = x[i], y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = v; y2 = y1; y1 = y; x[i] = (float)y; }
        }

        private static void Turn(float[] x, int hz, float f, float db)
        {
            double a = Math.Pow(10, db / 40.0), w = 2 * Math.PI * f / hz, al = Math.Sin(w) / 1.6, c = Math.Cos(w); Filter(x, 1 + al * a, -2 * c, 1 - al * a, 1 + al / a, -2 * c, 1 - al / a);
        }

        /// How much there is of each part of the sound, from deep to sharp.
        internal static float[] Tone(float[] x, int hz)
        {
            var t = new float[F.Length]; float mean = 0f;
            for (int k = 0; k < F.Length; k++)
            {
                var y = (float[])x.Clone(); double w = 2 * Math.PI * F[k] / hz, al = Math.Sin(w) / 2.4, sum = 0; Filter(y, al, 0, -al, 1 + al, -2 * Math.Cos(w), 1 - al);
                foreach (float v in y) sum += v * v; t[k] = 20f * (float)Math.Log10(Math.Max(1e-6, Math.Sqrt(sum / y.Length))); mean += t[k] / F.Length;
            }
            for (int k = 0; k < t.Length; k++) t[k] -= mean;
            return t;
        }

        internal static void Match(float[] x, int hz, float[] tone)
        {
            for (int again = 0; again < 2; again++) { float[] now = Tone(x, hz); for (int k = 0; k < F.Length; k++) Turn(x, hz, F[k], Math.Max(-7f, Math.Min(7f, (tone[k] - now[k]) * .6f))); }
        }

        private static void Dull(float[] x, int hz, float open) { float g = 1f - (float)Math.Exp(-2.0 * Math.PI * 1500.0 * open / hz), p = 0f, q = 0f; for (int i = 0; i < x.Length; i++) { p += g * (x[i] - p); q += g * (p - q); x[i] = q; } }

        /// Loudness while there is something to hear.
        internal static float Loud(float[] x, int hz)
        {
            int w = hz / 50, n = x.Length / w; var l = new float[n]; float top = 0f, all = 0f; int c = 0;
            for (int i = 0; i < n; i++) { float sum = 0f; for (int k = 0; k < w; k++) sum += x[i * w + k] * x[i * w + k]; l[i] = (float)Math.Sqrt(sum / w); top = Math.Max(top, l[i]); }
            foreach (float v in l) if (v > top * .15f) { all += v * v; c++; }
            return c == 0 ? 0f : (float)Math.Sqrt(all / c);
        }

        /// Deep rumble out, the loud parts held back a little, and all of it to one loudness. False when there is next to nothing in it.
        internal static bool Master(float[] x, int hz, bool squeeze = true)
        {
            double w = 2 * Math.PI * 90 / hz, al = Math.Sin(w) / 1.414, c = Math.Cos(w); Filter(x, (1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al);
            float l = Loud(x, hz); if (l < .02f) return false;
            float up = 1f - (float)Math.Exp(-1.0 / (.008 * hz)), down = 1f - (float)Math.Exp(-1.0 / (.12 * hz)), e = 0f, gain = 1f; const float knee = 6f;
            for (int i = 0; i < x.Length; i++)
            {
                float z = x[i] * x[i]; e += (z - e) * (z > e ? up : down);
                if (squeeze && (i & 7) == 0) { float over = 10f * (float)Math.Log10(Math.Max(1e-12f, e / (l * l))) + 8f; over = over < -knee / 2f ? 0f : over > knee / 2f ? over : (over + knee / 2f) * (over + knee / 2f) / (2f * knee); gain = (float)Math.Pow(10, -over * .6f / 20f); }
                x[i] *= gain;
            }
            float to = Level / Math.Max(.001f, Loud(x, hz)); for (int i = 0; i < x.Length; i++) x[i] = .9f * (float)Math.Tanh(x[i] * to / .9f);
            return true;
        }

        /// The holes inside a clip closed to a short breath, nothing in front of it and nothing after it.
        internal static float[] Tight(float[] x, int hz)
        {
            int w = hz / 100, n = x.Length / w; var l = new float[n]; float top = 0f; for (int i = 0; i < n; i++) { float sum = 0f; for (int k = 0; k < w; k++) sum += x[i * w + k] * x[i * w + k]; l[i] = (float)Math.Sqrt(sum / w); top = Math.Max(top, l[i]); }
            var keep = new bool[n]; for (int i = 0; i < n; i++) if (l[i] > top * .1f) for (int k = Math.Max(0, i - 3); k <= Math.Min(n - 1, i + 12); k++) keep[k] = true;
            var y = new List<float>(x.Length); int fade = w;
            for (int i = 0; i < n;)
            {
                if (!keep[i]) { i++; continue; }
                int j = i; while (j < n && keep[j]) j++;
                for (int k = i * w; k < j * w; k++) y.Add(x[k] * Math.Min(1f, Math.Min((k - i * w + 1) / (float)fade, (j * w - k) / (float)(fade * 4))));
                i = j;
            }
            return y.ToArray();
        }

        private static readonly float[] Usual = { .6f, 5.1f, 3.4f, -1.5f, -7.6f };
        internal static void Even(float[] x, int hz) { float[] now = Tone(x, hz); for (int k = 0; k < F.Length; k++) Turn(x, hz, F[k], Math.Max(-5f, Math.Min(5f, (Usual[k] - now[k]) * .6f))); }

        internal static float[] Half(float[] x, int hz, int to) { float step = hz / (float)to; var y = new float[(int)(x.Length / step)]; for (int i = 0; i < y.Length; i++) { int a = (int)(i * step), b = Math.Max(a + 1, (int)((i + 1) * step)); float sum = 0f; int m = 0; for (int k = a; k < b && k < x.Length; k++) { sum += x[k]; m++; } y[i] = sum / Math.Max(1, m); } return y; }

        /// A deep voice has little to lose at the top: it is muffled less, or only mud is left of it. 1 for a bright one.
        internal static float Open(float[] tone) { return 1f + .9f * Math.Max(0f, Math.Min(1f, (-4f - (tone[3] + tone[4]) * .5f) / 2.5f)); }

        /// His voice through a throat full of blood: duller, broken up by bubbles, and the wet sound rises and falls with his own.
        internal static float[] Drown(float[] x, int hz, float[] wet, int wetHz, float much, int seed, float layer, float open)
        {
            var y = new float[x.Length]; var dice = new System.Random(seed); double a1 = dice.NextDouble() * 6, a2 = dice.NextDouble() * 6, a3 = dice.NextDouble() * 6;
            float g = 1f - (float)Math.Exp(-2.0 * Math.PI * (3600f - 2300f * much) * open / hz), up = 1f - (float)Math.Exp(-1.0 / (.01 * hz)), down = 1f - (float)Math.Exp(-1.0 / (.07 * hz)), p = 0f, q = 0f, e = 0f, we = .01f, at = (float)dice.NextDouble() * wet.Length * .5f;
            for (int i = 0; i < x.Length; i++)
            {
                p += g * (x[i] - p); q += g * (p - q); float v = Math.Abs(q); e += (v - e) * (v > e ? up : down);
                at += wetHz / (float)hz; if (at >= wet.Length - 2) at = 0f; int k = (int)at; float w = wet[k] + (wet[k + 1] - wet[k]) * (at - k), aw = Math.Abs(w); we += (aw - we) * (aw > we ? up : down);
                double t = i / (double)hz; float bubble = (float)(.5 + .17 * (Math.Sin(t * 71 + a1) + Math.Sin(t * 113 + a2) + Math.Sin(t * 43 + a3)));
                y[i] = q * (1f - .75f * much * Math.Max(0f, Math.Min(1f, bubble * 1.5f - .25f))) + w / (we + .01f) * e * layer * much;
            }
            float d = 1f - (float)Math.Exp(-2.0 * Math.PI * (3000f - 1500f * much) * open / hz), o = 0f; for (int i = 0; i < y.Length; i++) { o += d * (y[i] - o); y[i] = o; }
            float to = Level * (1f - .25f * much) / Math.Max(.001f, Loud(y, hz)); for (int i = 0; i < y.Length; i++) y[i] = .9f * (float)Math.Tanh(y[i] * to / .9f);
            return y;
        }

        // Our own sounds in the tone of each voice, once per voice.
        private static readonly Dictionary<string, AudioClip> Done = new Dictionary<string, AudioClip>(); private static readonly Dictionary<string, System.Threading.Tasks.Task<float[]>> Busy = new Dictionary<string, System.Threading.Tasks.Task<float[]>>();

        internal static AudioClip Ours(string voice, Sound s, float[] tone, bool dull = false)
        {
            if (voice == null || s == null || s.Data == null) return null; string key = voice + "|" + s.Clip.name + (dull ? "|dull" : "");
            if (Done.TryGetValue(key, out AudioClip c)) return c;
            if (!Busy.TryGetValue(key, out var t)) { if (tone == null) return null; float[] d = s.Data; int hz = s.Rate; bool squeeze = !s.Clip.name.EndsWith("B1"); Busy[key] = System.Threading.Tasks.Task.Run(() => { var x = (float[])d.Clone(); Match(x, hz, tone); if (dull) Dull(x, hz, Open(tone)); return Master(x, hz, squeeze) ? x : null; }); return null; }
            if (!t.IsCompleted) return null;
            Busy.Remove(key); return Done[key] = t.IsCompletedSuccessfully && t.Result != null ? Blend.Clip("tuned", t.Result, s.Rate) : null;
        }

        internal static void Clear() { foreach (AudioClip c in Done.Values) if (c != null) UnityEngine.Object.Destroy(c); Done.Clear(); Busy.Clear(); Blend.Clear(); }
    }

    /// One clip of a voice after it went over the desk. Made while the game runs, kept in memory only.
    internal class Blend
    {
        internal AudioClip Whole, Wet, Drowned; internal readonly AudioClip[] Fit = new AudioClip[3]; internal float FitEnd; private float[][] _fit; internal float[] Tone; private float[] _whole, _wet, _drowned; private int _hz, _gurgleRate; private float[] _gurgle; internal float End; internal bool Ready, Failed, Cough;
         private volatile bool _done; private bool _asked; private const int Rate = 22050;
        private static readonly Dictionary<int, Blend> All = new Dictionary<int, Blend>();

        internal static Blend Of(AudioClip c)
        {
            int id = c.GetInstanceID();
            if (!All.TryGetValue(id, out Blend b) || (b.Ready && b.Whole == null)) All[id] = b = new Blend();
            return b;
        }

        /// A step further, without waiting for anything.
        internal void Step(AudioClip c)
        {
            if (Ready || Failed) return;
            if (!_asked)
            {
                if (c.loadType != AudioClipLoadType.DecompressOnLoad || c.length > 12f) { Failed = true; return; } // the others can not be read
                if (c.loadState == AudioDataLoadState.Unloaded) { c.LoadAudioData(); return; }
                if (c.loadState == AudioDataLoadState.Failed) { Failed = true; return; }
                if (c.loadState != AudioDataLoadState.Loaded) return;
                int n = c.samples, ch = c.channels, hz = c.frequency; var raw = new Il2CppStructArray<float>(n * ch);
                if (!c.GetData(raw, 0)) { Failed = true; return; }
                var x = new float[n * ch]; raw.AsSpan().CopyTo(x); _asked = true; Sound g = Sound.Get("C1"); _gurgle = g?.Data; _gurgleRate = g == null ? 0 : g.Rate;
                System.Threading.Tasks.Task.Run(() => { try { Make(x, ch, hz); } catch { _whole = null; } _done = true; });
                return;
            }
            if (!_done) return;
            if (_whole == null) { Failed = true; return; }
            Whole = Clip("whole", _whole, _hz); if (_wet != null) { Wet = Clip("wet", _wet, Rate); Drowned = Clip("drowned", _drowned, Rate); } if (_fit != null) for (int i = 0; i < 3; i++) Fit[i] = Clip("fit", _fit[i], i == 0 ? _hz : Rate); _fit = null; _whole = _wet = _drowned = _gurgle = null; Ready = true;
        }

        internal static void Clear() { foreach (Blend b in All.Values) { foreach (AudioClip c in new[] { b.Whole, b.Wet, b.Drowned, b.Fit[0], b.Fit[1], b.Fit[2] }) if (c != null) UnityEngine.Object.Destroy(c); } All.Clear(); }

        internal static AudioClip Clip(string name, float[] d, int rate) { AudioClip a = AudioClip.Create("OpusFX " + name, d.Length, 1, rate, false); a.SetData(d, 0); a.hideFlags = HideFlags.DontUnloadUnusedAsset; return a; }

        private void Make(float[] raw, int ch, int hz)
        {
            if (ch > 1) { var one = new float[raw.Length / ch]; for (int i = 0; i < one.Length; i++) { float sum = 0f; for (int k = 0; k < ch; k++) sum += raw[i * ch + k]; one[i] = sum / ch; } raw = one; ch = 1; }
            Tone = Desk.Tone(raw, hz); if (!Desk.Master(raw, hz)) return;
            float step = hz / (float)Rate; int n = (int)(raw.Length / ch / step); var x = new float[n];
            for (int i = 0; i < n; i++) { int a = (int)(i * step), b = Math.Max(a + 1, (int)((i + 1) * step)); float sum = 0f; int m = 0; for (int k = a; k < b && k * ch < raw.Length; k++) { sum += raw[k * ch]; m++; } x[i] = m > 0 ? sum / m : 0f; }
            // Where he really starts and stops.
            int w = Rate / 50, c = n / w; if (c < 5) return; var l = new float[c]; float top = 0f;
            for (int i = 0; i < c; i++) { float sum = 0f; for (int k = 0; k < w; k++) sum += x[i * w + k] * x[i * w + k]; l[i] = (float)Math.Sqrt(sum / w); top = Math.Max(top, l[i]); }
            int from = 0, to = c - 1; while (from < c - 2 && l[from] < top * .2f) from++; while (to > from + 1 && l[to] < top * .12f) to--;
            if (top < .002f) return;
            End = (to + 1) * w / (float)Rate; _hz = hz; if (_gurgle != null) { _wet = Desk.Drown(x, Rate, _gurgle, _gurgleRate, .5f, raw.Length, Cough ? 0f : .7f, Cough ? Desk.Open(Tone) : 1f); _drowned = Desk.Drown(x, Rate, _gurgle, _gurgleRate, 1f, raw.Length + 1, Cough ? 0f : .7f, Cough ? Desk.Open(Tone) : 1f);
                // The same once more for the quick ways to go: no holes in it, a more even tone, nothing but his voice.
                float[] t = Desk.Tight(raw, hz); if (t.Length > hz / 5) { Desk.Even(t, hz); if (Desk.Master(t, hz)) { float[] h = Desk.Half(t, hz, Rate); float open = Desk.Open(Desk.Tone(t, hz)); FitEnd = t.Length / (float)hz; _fit = new[] { t, Desk.Drown(h, Rate, _gurgle, _gurgleRate, .5f, raw.Length + 2, 0f, open), Desk.Drown(h, Rate, _gurgle, _gurgleRate, 1f, raw.Length + 3, 0f, open) }; } }
            } _whole = raw;
        }
    }

    /// Listens to a bot while he groans and finds out how high his voice is, so the other sounds can be tuned to it.
    internal static class Ear
    {
        private static readonly Dictionary<string, List<float>> Voices = new Dictionary<string, List<float>>();
        private static readonly Il2CppStructArray<float> Filled = new Il2CppStructArray<float>(2048); private static readonly float[] Heard = new float[2048];

        /// How loud the source is at this moment. Also learns the pitch when a voice is given.
        internal static float Listen(AudioSource a, string voice)
        {
            a.GetOutputData(Filled, 0); Filled.AsSpan().CopyTo(Heard); // the game can not write into an array of ours
            float sum = 0f; foreach (float v in Heard) sum += v * v;
            float loud = Mathf.Sqrt(sum / Heard.Length);
            if (voice == null || a.volume < .02f || loud < .012f * a.volume) return loud;
            float hz = Pitch(Heard, AudioSettings.outputSampleRate);
            if (hz <= 0f) return loud;
            if (!Voices.TryGetValue(voice, out List<float> l)) Voices[voice] = l = new List<float>();
            if (l.Count >= 240) l.RemoveAt(0);
            l.Add(hz);
            return loud;
        }

        internal static float Of(string voice) { return voice != null && Voices.TryGetValue(voice, out List<float> l) && l.Count >= 6 ? l.OrderBy(v => v).ElementAt(l.Count / 2) : 0f; }

        /// Looks for the shift at which the wave repeats itself. 0 when there is no clear tone.
        internal static float Pitch(float[] x, float rate)
        {
            int step = Mathf.Max(1, (int)(rate / 11000f)), n = x.Length / step; rate /= step;
            var y = new float[n];
            for (int i = 0; i < n; i++) { float s = 0f; for (int j = 0; j < step; j++) s += x[i * step + j]; y[i] = s / step; }
            int lo = (int)(rate / 420f), hi = Math.Min((int)(rate / 75f), n / 2), w = n - hi;
            float best = 0f; var c = new float[hi];
            for (int k = lo; k < hi; k++)
            {
                float a = 1e-9f, b = 1e-9f, m = 0f;
                for (int i = 0; i < w; i++) { a += y[i] * y[i]; b += y[i + k] * y[i + k]; m += y[i] * y[i + k]; }
                c[k] = m / (float)Math.Sqrt(a * b); if (c[k] > best) best = c[k];
            }
            if (best < .62f) return 0f;
            for (int k = lo + 1; k < hi - 1; k++) if (c[k] > best * .93f && c[k] >= c[k + 1]) return rate / k;
            return 0f;
        }
    }

    /// The hands of one body: the gun grip opens, and a hand that presses on something lies flat on it.
    internal class Hands
    {
        // A relaxed left hand, bone by bone; the right one is its mirror image.
        private static readonly float[] Relaxed = { -0.7294f, 0.0272f, 0.019f, 0.6833f, 0.5806f, 0.3273f, 0.0345f, 0.7447f, -0.0119f, -0.0001f, 0.0791f, 0.9968f, 0.0133f, -0.0172f, 0.1574f, 0.9873f, 0.0215f, -0.0207f, 0.1855f, 0.9822f, -0.0038f, 0.0022f, 0.246f, 0.9693f, 0.0056f, -0.0078f, 0.1934f, 0.9811f, -0.0075f, -0.0415f, 0.2305f, 0.9722f, 0.0068f, -0.0303f, 0.2223f, 0.9745f, 0.0074f, 0.0001f, 0.2506f, 0.9681f, -0.0208f, -0.1153f, 0.2256f, 0.9671f, -0.0131f, -0.0237f, 0.3098f, 0.9504f, -0.006f, -0.0113f, 0.1279f, 0.9917f, -0.0791f, -0.1733f, 0.2609f, 0.9464f, 0.0004f, -0.049f, 0.3207f, 0.9459f, 0.0074f, 0.0105f, 0.1158f, 0.9932f };
        private readonly Body _body;
        private readonly Transform[] _palm = new Transform[2], _arm = new Transform[2];
        private readonly Transform[,] _finger = new Transform[2, 15];
        private readonly Quaternion[,] _start = new Quaternion[2, 16];
        private readonly Quaternion[] _flat = new Quaternion[2];
        // Two bones in the forearm roll the wrist. They stay the way he held his gun when he died, palm up under a barrel for example, unless somebody lets go of them.
        private readonly Transform[,] _roll = new Transform[2, 2]; private readonly Quaternion[,] _rolled = new Quaternion[2, 2];
        private readonly Vector3[] _inward = new Vector3[2], _along = new Vector3[2];
        private readonly float[] _touched = { -9f, -9f }, _press = new float[2], _open = new float[2];
        private readonly bool[] _ok = new bool[2];

        internal Hands(Body b)
        {
            _body = b;
            for (int k = 0; k < 2; k++)
            {
                string side = "Base Human" + (k == 0 ? "L" : "R");
                if (!b.Bones.TryGetValue(side + "Palm", out _palm[k]) || _palm[k] == null || _palm[k].parent == null) continue;
                _arm[k] = _palm[k].parent; _start[k, 0] = _palm[k].localRotation;
                for (int i = 0; i < 2; i++) if (b.Bones.TryGetValue(side + "Forearm" + (i + 2), out _roll[k, i]) && _roll[k, i] != null) _rolled[k, i] = _roll[k, i].localRotation;
                bool all = true;
                for (int i = 0; i < 15; i++)
                {
                    if (!b.Bones.TryGetValue(side + "Digit" + (i / 3 + 1) + (i % 3 + 1), out _finger[k, i]) || _finger[k, i] == null) { all = false; break; }
                    _start[k, i + 1] = _finger[k, i].localRotation;
                }
                if (!all) continue;
                // Which way the fingers point and which way the palm faces, in the palm's own directions.
                Vector3 fingers = _finger[k, 6].position - _palm[k].position, thumb = _finger[k, 3].position - _finger[k, 12].position;
                Vector3 face = k == 0 ? Vector3.Cross(thumb, fingers) : Vector3.Cross(fingers, thumb);
                Quaternion back = Quaternion.Inverse(_palm[k].rotation);
                _flat[k] = Quaternion.Inverse(Quaternion.LookRotation(back * fingers, back * face));
                _ok[k] = true;
            }
        }

        private static Quaternion Relax(int k, int bone)
        {
            int i = bone * 4; float m = k == 0 ? 1f : -1f;
            return new Quaternion(Relaxed[i] * m, Relaxed[i + 1] * m, Relaxed[i + 2], Relaxed[i + 3]);
        }

        /// True while this hand is still tied to the gun.
        internal bool Busy(int k) { return k == 1 && _body.Corpse != null && _body.Corpse.Ragdoll != null && _body.Corpse.Ragdoll._weaponJoint != null; }

        /// Called while a hand presses on something: the way into the body, and where the fingers should point.
        internal void Touch(int k, Vector3 inward, Vector3 along) { _inward[k] = inward; _along[k] = along; _touched[k] = Time.time; }

        /// Somebody else moves them now, finger by finger.
        internal bool Led;
        /// A hand without any strength, by the order of Motion.Fine.
        internal static Quaternion Slack(int k, int j, Quaternion now) { return j < 2 ? Quaternion.AngleAxis((j == 0 ? 4f : 7f) * (k == 0 ? -1f : 1f), Vector3.right) : j == 2 ? Relax(k, 0) : j > 5 ? Relax(k, j - 5) : now; }

        internal void Tick(float dt)
        {
            if (Led) return;
            for (int k = 0; k < 2; k++)
            {
                if (!_ok[k] || _palm[k] == null || _arm[k] == null) continue;
                bool on = Time.time - _touched[k] < .12f && !Busy(k);
                _press[k] = Mathf.MoveTowards(_press[k], on ? 1f : 0f, dt * (on ? 4f : 1.6f));
                if (on || _open[k] > 0f) _open[k] = Mathf.MoveTowards(_open[k], 1f, dt * 3.5f);
                if (_open[k] <= 0f) continue;
                float open = Mathf.SmoothStep(0f, 1f, _open[k]);
                for (int i = 0; i < 2; i++) if (_roll[k, i] != null) _roll[k, i].localRotation = Quaternion.Slerp(_rolled[k, i], Quaternion.AngleAxis((i == 0 ? 4f : 7f) * (k == 0 ? -1f : 1f), Vector3.right), open);
                Quaternion rest = _arm[k].rotation * Relax(k, 0), turn = Quaternion.Slerp(_arm[k].rotation * _start[k, 0], rest, open);
                if (_press[k] > 0f)
                {
                    Vector3 along = Vector3.ProjectOnPlane(_along[k], _inward[k]);
                    // A wrist only bends so far.
                    if (along.sqrMagnitude > .01f) turn = Quaternion.Slerp(turn, Quaternion.RotateTowards(rest, Quaternion.LookRotation(along, _inward[k]) * _flat[k], 65f), Mathf.SmoothStep(0f, 1f, _press[k]));
                }
                _palm[k].rotation = turn;
                for (int i = 0; i < 15; i++) if (_finger[k, i] != null) _finger[k, i].localRotation = Quaternion.Slerp(_start[k, i + 1], Relax(k, i + 1), open);
            }
        }
    }

    /// Lying down and not dead yet: a struggle that moves with the sound, one last breath, and then nothing.
    internal class Struggle
    {
        internal enum Kind { Choke, Agony, Gasp, Weak, Last }

        private const int Pelvis = 0, Belly = 1, Chest = 2, Head = 3;
        private static readonly string[] Names = { "Pelvis", "Spine2", "Spine3", "Head", "LUpperarm", "RUpperarm", "LForearm1", "RForearm1", "LThigh1", "RThigh1", "LCalf", "RCalf" };
        internal readonly bool Ready;
        internal readonly Hands Hands;
        internal readonly bool HasWound;
        internal readonly int Nearest; // the hand that gets to the wound most easily
        internal readonly int Hurt = -1; // the arm that was hit, that one grabs nothing any more
        internal readonly float Bow; // how far he bends over it, in degrees
        private readonly int _limb = -1; private readonly float _limbAt; // on an arm or a leg: which bone, and how far along it
        private readonly int _woundOn; private readonly Vector3 _wound; private readonly float _thick; private readonly Transform _neck;
        private readonly Body _body;
        private readonly Rigidbody[] _rb = new Rigidbody[12];
        private readonly RigidbodySpawner[] _parts = new RigidbodySpawner[12];
        private readonly float[] _inertia = new float[12];
        private readonly Quaternion[] _frame = new Quaternion[4];
        private readonly Transform[] _foot = new Transform[2], _palm = new Transform[2];
        private readonly float[] _ph = new float[6];
        private float _side; private int _arm;
        private Sound _a, _b; private Kind _kind; private float _la, _lb, _speed, _t, _spasm, _jolt, _floor, _nextFloor, _face; private bool _turns; private float _nextCare; private readonly bool[] _near = new bool[2]; private readonly float[] _under = new float[2];
        private bool _on;

        /// Made while he still stands, to learn which way every part of him faces.
        internal Struggle(Body b, Death d)
        {
            _body = b; Hands = new Hands(b);
            for (int i = 0; i < 12; i++)
            {
                if (!b.Bones.TryGetValue("Base Human" + Names[i], out Transform t) || t == null) return;
                _parts[i] = t.GetComponent<RigidbodySpawner>();
                _rb[i] = _parts[i] != null ? _parts[i].Rigidbody : null;
                if (_rb[i] == null) return;
                Vector3 n = _rb[i].inertiaTensor; _inertia[i] = Mathf.Max(.001f, (n.x + n.y + n.z) / 3f);
            }
            for (int k = 0; k < 2; k++)
            {
                string s = k == 0 ? "L" : "R";
                if (!b.Bones.TryGetValue("Base Human" + s + "Foot", out _foot[k]) || !b.Bones.TryGetValue("Base Human" + s + "Palm", out _palm[k]) || _foot[k] == null || _palm[k] == null) return;
            }
            Vector3 hips = (P(8) + P(9)) * .5f, hipSide = P(9) - P(8), shoulderSide = P(5) - P(4);
            Quaternion pelvis = Facing(hipSide, P(Belly) - hips), chest = Facing(shoulderSide, P(Head) - P(Chest));
            _frame[Pelvis] = Quaternion.Inverse(_rb[Pelvis].rotation) * pelvis;
            _frame[Belly] = Quaternion.Inverse(_rb[Belly].rotation) * Quaternion.Slerp(pelvis, chest, .5f);
            _frame[Chest] = Quaternion.Inverse(_rb[Chest].rotation) * chest;
            Vector3 up = chest * Vector3.up, look = Vector3.ProjectOnPlane(b.Root.forward, up);
            _frame[Head] = Quaternion.Inverse(_rb[Head].rotation) * (look.sqrMagnitude > .2f ? Quaternion.LookRotation(look, up) : chest);
            foreach (int i in new[] { 1, 2, 3, 4, 5, 8, 9 }) { int on = i < 4 ? i - 1 : i < 6 ? Chest : Pelvis; _off[i] = Quaternion.Inverse(_rb[on].rotation * _frame[on]) * (P(i) - P(on)); } // how he is built
            Plugin.Safe("The game's own crawl", () => Motion.Learn(b.Bones["Base HumanPelvis"].parent));
            // How far elbows and knees are bent now, because that is where the game measures their limits from.
            for (int k = 0; k < 2; k++) { _bend[k] = Vector3.Angle(P(6 + k) - P(4 + k), _palm[k].position - P(6 + k)); _bend[2 + k] = Vector3.Angle(P(10 + k) - P(8 + k), _foot[k].position - P(10 + k)); }
            for (int i = 0; i < 6; i++) _ph[i] = UnityEngine.Random.Range(0f, 6.28f);
            _side = UnityEngine.Random.value < .5f ? -1f : 1f; _arm = UnityEngine.Random.Range(0, 2);
            b.Bones.TryGetValue("Base HumanNeck", out _neck);
            PlayerBody skin = b.Skin;
            if (skin != null && skin.Equipment != null)
                foreach (EquipmentSlot e in new[] { EquipmentSlot.ArmorVest, EquipmentSlot.TacticalVest }) { Slot slot = skin.Equipment.GetSlot(e); if (slot != null && slot.ContainedItem != null) _thick = Mathf.Min(.055f, _thick + .035f); }

            if (d.Part == EBodyPart.Chest || d.Part == EBodyPart.Stomach)
            {
                _woundOn = Vector3.Dot(d.Point - P(Chest), D(Chest, 0f, 1f, 0f)) > -.02f ? Chest : Belly;
                Vector3 v = d.Point - P(_woundOn);
                float right = Vector3.Dot(v, D(_woundOn, 1f, 0f, 0f)), high = Vector3.Dot(v, D(_woundOn, 0f, 1f, 0f)), front = Vector3.Dot(v, D(_woundOn, 0f, 0f, 1f));
                if (v.sqrMagnitude < .25f)
                {
                    HasWound = true;
                    high = _woundOn == Chest ? Mathf.Clamp(high, -.02f, .19f) : Mathf.Clamp(high, -.08f, .16f);
                    // On the skin, or on the vest over it. Nobody can press on his own back: then it is where the bullet came out.
                    if (Mathf.Abs(right) > .12f && front > -.06f && front < .12f) { right = Mathf.Sign(right) * (.17f + _thick); front = Mathf.Max(front, .04f); }
                    else { right = Mathf.Clamp(right, -.13f, .13f); front = Surface(right); }
                    _wound = new Vector3(right, high, front);
                }
                if (!HasWound) { HasWound = true; right = UnityEngine.Random.Range(-.07f, .07f); _wound = new Vector3(right, .06f, Surface(right)); } // where exactly is not known
                Bow = d.Part == EBodyPart.Stomach ? 38f : 27f;
            }
            else if (d.Part == EBodyPart.LeftArm || d.Part == EBodyPart.RightArm)
            {
                int k = d.Part == EBodyPart.LeftArm ? 0 : 1; Hurt = k; _woundOn = Chest; HasWound = true; Bow = 20f;
                float over = Along(P(4 + k), P(6 + k), d.Point, out float a), under = Along(P(6 + k), _palm[k].position, d.Point, out float c);
                bool gone = b.Cut.Contains(k == 0 ? Limb.LeftArm : Limb.RightArm), known = Mathf.Min(over, under) < .25f && !d.Guess;
                _limb = !gone && known && under < over ? 6 + k : 4 + k; _limbAt = gone ? .25f : !known ? .6f : _limb == 6 + k ? Mathf.Clamp(c, .1f, .75f) : Mathf.Clamp(a, .3f, .9f);
            }
            else if (d.Part == EBodyPart.LeftLeg || d.Part == EBodyPart.RightLeg)
            {
                int k = d.Part == EBodyPart.LeftLeg ? 0 : 1; _woundOn = Pelvis; HasWound = true; Bow = 34f; _limb = 8 + k;
                bool known = Along(P(8 + k), P(10 + k), d.Point, out float a) < .3f && !d.Guess; _limbAt = known ? Mathf.Clamp(a, .12f, .5f) : .3f; // lower than that he does not get while he stands
            }
            if (_limb >= 0) Nearest = Hurt >= 0 ? 1 - Hurt : _limb - 8;
            else Nearest = HasWound && Mathf.Abs(_wound.x) > .07f ? (_wound.x > 0f ? 0 : 1) : UnityEngine.Random.Range(0, 2);
            if (_limb < 0 && Mathf.Abs(_wound.x) <= .07f && Hands.Busy(Nearest)) Nearest = 0;
            if (Hands.Busy(_arm)) _arm = 0;
            if (HasWound) _arm = Nearest;
            Ready = true;
        }

        /// How far the front of the trunk is from the spine, this far off the middle.
        private static float Along(Vector3 a, Vector3 b, Vector3 at, out float t) { Vector3 l = b - a; t = Mathf.Clamp01(Vector3.Dot(at - a, l) / Mathf.Max(.0001f, l.sqrMagnitude)); return (a + l * t - at).magnitude; }
        private Vector3 OnLimb
        {
            get
            {
                int k = _limb % 2; float sg = k == 0 ? -1f : 1f;
                if (_limb >= 8) return Vector3.Lerp(P(_limb), P(_limb + 2), _limbAt) + D(Pelvis, sg * .03f, 0f, .1f);
                return Vector3.Lerp(P(_limb), _limb >= 6 ? _palm[k].position : P(_limb + 2), _limbAt) + D(Chest, sg * .02f, 0f, .06f);
            }
        }
        private float Surface(float right) { return .17f + _thick - Mathf.Max(0f, Mathf.Abs(right) - .06f) * .6f; }

        private Vector3 Spot(int on, float right, float up, float front) { return P(on) + D(on, right, up, front); }
        /// Where the wound is now, just off the surface.
        internal bool OnTrunk { get { return _limb < 0; } }
        internal Vector3 Wound { get { return _limb >= 0 ? OnLimb : Spot(_woundOn, _wound.x * 1.05f, _wound.y, _wound.z + .015f); } }
        /// Lays the hand flat on the wound.
        internal void Press(int k)
        {
            if (_limb < 0) { Lay(k, _woundOn, _wound.x, _wound.z); return; }
            float sg = _limb % 2 == 0 ? -1f : 1f;
            if (_limb >= 8) Hands.Touch(k, D(Pelvis, -sg * .2f, 0f, -.95f).normalized, D(Pelvis, -sg * .35f, -.9f, 0f));
            else Hands.Touch(k, D(Chest, -sg * .25f, 0f, -.95f).normalized, D(Chest, sg * .95f, .2f, .1f)); // round the arm, fingers to the outside
        }
        private void Lay(int k, int on, float right, float front)
        {
            float sg = k == 0 ? -1f : 1f;
            Hands.Touch(k, D(on, -right, 0f, -front).normalized, D(on, -sg * .9f, .45f, .1f));
        }

        private Vector3 P(int i) { return _parts[i].transform.position; }
        private static Quaternion Facing(Vector3 right, Vector3 up) { return Quaternion.LookRotation(Vector3.Cross(right, up), up); }
        /// A direction as he feels it: right, up, forward.
        private Vector3 D(int i, float right, float up, float front) { return _rb[i].rotation * (_frame[i] * new Vector3(right, up, front)); }
        private bool Off(int i) { return _body.Loose.Contains(_parts[i]); }

        internal void Begin(Sound a, Kind kind, float cut, Sound b, float speed)
        {
            _a = a; _kind = kind; _la = a != null ? cut : 0f; _b = b; _lb = b.Length; _speed = speed; _t = 0f; _spasm = 0f; _face = 0f; _on = Ready;
        }

        internal string State { get { return !Ready ? "off: parts missing" : _body.Corpse == null || _body.Corpse.Ragdoll == null ? "off: no ragdoll" : _body.Corpse.Ragdoll._isPhysicsDone ? "on, the game had frozen the body" : "on"; } }
        internal bool Going { get { return _on; } }
        internal float Live; // how loud his own voice is right now
        /// The dice say he will try to get away, before he is even down.
        internal bool MayCrawl { get { return _on && (Whole(0) || Whole(1)) && Fate() * 100f < Plugin.CrawlChance.Value; } }
        internal float Longer; // so much more than his sound lasts
        internal void Stop() { Solid(); Bind(); if (_on && _crawls) Plugin.Log.LogInfo("Cut short after " + _t.ToString("0.0") + " s, " + (_turns && !_rolled ? "still rolling over" : "crawled " + _far.ToString("0.0") + " m, " + _pulls + " pulls")); _on = false; }
        internal void Jolt() { _jolt = 1f; }

        internal void Step(float dt)
        {
            if (!_on || _body.Corpse == null || _body.Corpse.Ragdoll == null) return;
            if (Time.time >= _nextCare) { _nextCare = Time.time + .1f; if (!Bodies.Revive(_body, "while he struggles")) { _on = false; Solid(); Bind(); return; } }
            foreach (Rigidbody r in _rb)
            {
                if (r != null && !r.isKinematic) continue;
                // The game put him to rest in the middle of it. Then he goes on, unless there is nothing left to move.
                if (r != null && Bodies.Revive(_body, "in the middle of it") && !r.isKinematic) break;
                if (_crawls) Plugin.Log.LogInfo("Given up after " + _t.ToString("0.0") + " s, " + (r == null ? "put away" : "frozen") + " by the game"); _on = false; Solid(); Bind(); return;
            }
            _t += dt * _speed;
            float t = _t;
            if (t > _la + _lb) { _on = false; Solid(); Bind(); _body.Limp = _body.CalmSince = Time.time; Bodies.Rouse(_body); if (Plugin.LogHits.Value || _crawls) Plugin.Log.LogInfo("Struggle over after " + _t.ToString("0.0") + " s" + (_crawls ? ", crawled " + _far.ToString("0.0") + " m in " + _crawled.ToString("0.0") + " s, something in his way for " + _stuck.ToString("0.0") + " s, " + _pulls + " pulls, off by " + (_miss / Mathf.Max(1, _seen) * 100f).ToString("0.0") + " cm, " + _joints + " joints loose" + (_round >= 0f ? ", the game's own movement, worst joint off by " + _most.ToString("0") + " degrees (" + Names[_mostAt] + "), slipped past something " + _slips + "x" : "") + (_keeps >= 0 ? ", one hand on the wound" : "") : "")); return; }
            bool first = t < _la;
            float x = first ? t : t - _la, len = first ? _la : _lb;
            Kind kind = first ? _kind : Kind.Last;
            float beat = Mathf.Max((first ? _a : _b).At(x) * (Live > 0f ? .5f : 1f), Mathf.Max(_jolt, Live)); _jolt = Mathf.Max(0f, _jolt - dt * 5f);
            _spasm += (Mathf.Clamp01(beat * 1.15f) - _spasm) * (1f - Mathf.Exp(-dt / (beat > _spasm ? .035f : .16f)));
            float j = _spasm;

            Plugin.Safe("Ankles", () => Ankles(dt));
            // Strength: comes in, fades over the struggle, flares once more for the last breath, and is gone.
            float tone = first ? Smooth(t / .35f) * (1f - .35f * Smooth(x / len)) : .65f * (_la <= 0f ? Smooth(t / .3f) : 1f) * (1f - Smooth((x - .25f * len) / (len * .75f)));
            tone *= Plugin.StruggleForce.Value;
            if (tone <= .002f) { Solid(); if (t > .5f) Bind(); return; }
            bool floors = Time.time > _nextFloor;
            if (floors)
            {
                _nextFloor = Time.time + .3f;
                _floor = Physics.Raycast(_rb[Pelvis].worldCenterOfMass + Vector3.up * .3f, Vector3.down, out RaycastHit hit, 1.5f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) ? hit.point.y : _rb[Pelvis].worldCenterOfMass.y - .12f;
            }
            foreach (Rigidbody r in _rb) if (r.IsSleeping()) r.WakeUp();

            float w1 = Mathf.Sin(t * 2.1f + _ph[0]), w2 = Mathf.Sin(t * 3.3f + _ph[1]), w3 = Mathf.Sin(t * 1.3f + _ph[2]);
            float bend, lean = 0f, twist = 0f, nod, turn, kneeA, kneeB, power = 1f;
            switch (kind)
            {
                case Kind.Choke: // curls up around every cough
                    bend = .45f + .75f * j; lean = .12f * w1; twist = .15f * w3; nod = .35f + .6f * j; turn = .25f * w1; kneeA = .5f + .3f * j; kneeB = .12f + .08f * w3; break;
                case Kind.Agony: // writhes, legs kicking
                    bend = -.15f + .35f * w1; lean = .3f * w2; twist = .4f * w3; nod = -.35f + .4f * w2; turn = .5f * w3; kneeA = .4f + .4f * w2; kneeB = .4f - .4f * w2; break;
                case Kind.Gasp: // the chest heaves up for every breath, heels push
                    bend = .12f - .7f * j; lean = .1f * w1; twist = .18f * w3; nod = -.25f - .5f * j; turn = .3f * w3; kneeA = .4f + .3f * w3; kneeB = .25f - .25f * w3; break;
                case Kind.Weak: // hardly any strength left, one arm feels over the ground
                    bend = .15f + .35f * j; lean = .2f * w3; twist = .25f * w3; nod = .1f + .3f * j + .15f * w3; turn = .4f * w3; kneeA = .3f + .25f * w3; kneeB = .1f; power = .6f; break;
                default: // one last breath
                    bend = .05f - .4f * j; nod = -.2f - .35f * j; turn = .15f; kneeA = .12f; kneeB = .05f; power = .6f; break;
            }

            // Rolling from shoulder to shoulder, until he comes to rest on one side.
            // Still up, against a wall or on his knees: he has to come down first. Any strength he had now would only keep him there.
            if (_face == 0f && (P(Chest).y - _floor > .45f || P(Pelvis).y - _floor > .40f)) { if (Plugin.LogHits.Value && !_waits) Plugin.Log.LogInfo("Not down yet, chest at " + (P(Chest).y - _floor).ToString("0.00") + " m, hips at " + (P(Pelvis).y - _floor).ToString("0.00") + " m"); _waits = true; _up = t; Solid(); return; }
            if (_face == 0f && _lay < .35f && t < _up + 2.2f * _speed && _la > 0f && (Whole(0) || Whole(1)) && Fate() * 100f < Plugin.CrawlChance.Value)
            {
                // First he has to be down, all of him, and lie there for a moment without any strength. Nobody crawls away in the middle of a fall.
                float quick = 0f; for (int i = 0; i < 4; i++) quick = Mathf.Max(quick, ((Vector3)_rb[i].velocity).sqrMagnitude);
                bool down2 = P(Chest).y - _floor < .42f && P(Head).y - _floor < .5f; _lay = down2 && quick < .2f ? _lay + dt : 0f; return;
            }
            if (_face == 0f)
            {
                // Face down, some manage to turn over first. The others fight on where they lie.
                bool prone = D(Chest, 0f, 0f, 1f).y < -.25f; Plugin.Safe("Lets go of his gun", LetGo);
                // The same dice for everybody, so the trail he leaves is there on every PC.
                float dice = Fate();
                _crawls = _la > 0f && (Whole(0) || Whole(1)) && dice * 100f < Plugin.CrawlChance.Value; bool on = Plugin.I.Bodies.OnSomebody(_body); if (on && _crawls) Plugin.Log.LogInfo("Lies on somebody else, stays there"); if (on) _crawls = false; if (_crawls && Walled()) { _crawls = false; Plugin.Log.LogInfo("Went down at a wall, stays there"); } _body.Crawls = _crawls;
                _turns = _crawls ? !prone : !on && prone && _la > 0f && UnityEngine.Random.value * 100f < Plugin.TurnChance.Value;
                _face = _crawls || (prone && !_turns) ? -1f : 1f; _begin = _turns ? 999f : t;
                // A dice nobody sees: 1 to 3 and he only makes it onto his side, 4 to 6 and he goes all the way onto his back. To crawl he always needs all of it.
                int eyes = _body.Luck != 0 ? new System.Random(_body.Luck ^ 0x5bd1e995).Next(1, 7) : UnityEngine.Random.Range(1, 7); _rest = _turns && !_crawls && eyes <= 3 ? 1.45f : .3f;
                if (_crawls)
                {
                    // His choking can be over in two seconds. Getting away takes longer: the roll first, and then a few good pulls.
                    float wants = t + ((_turns ? 1.9f : 0f) + 5f + 2.5f * (_body.Luck != 0 ? (float)new System.Random(_body.Luck ^ 0x2545f491).NextDouble() : UnityEngine.Random.value)) * _speed; if (wants > _la) { Longer = wants - _la; _la = wants; }
                }
                _turnAt = t;
                if (_crawls) { if (Plugin.LogHits.Value) Plugin.Log.LogInfo(prone ? "Landed face down, crawls" : "Rolls over and crawls"); }
                else if (prone && Plugin.LogHits.Value) Plugin.Log.LogInfo("Landed face down, " + (_turns ? "rolls a " + eyes + (eyes <= 3 ? ": half way, onto his side" : ": all the way, onto his back") : "stays down"));
            }
            if ((_crawls || _turns) && _unbound && Time.time >= _nextEdge) { _nextEdge = Time.time + .1f; if (Hangs()) { Drop(); return; } }
            if (_turns && !_rolled && first && Over((t - _turnAt) / _speed, dt, floors)) return; // nothing else pulls at him until he is over
            if (_crawls && _turns && _begin > 900f && (_rolled || !first || t - _turnAt > 4.2f)) _begin = t;
            float until = Mathf.Min(_la + (_turns ? .7f : .4f) * _lb, _quit + 1.2f); // the last pull comes with the last breath
            if (_crawls && t < until && t > _begin && (_crawled > 0f || D(Chest, 0f, 0f, 1f).y < (_turns ? 0f : -.35f)) && Crawl(t - _begin, dt, 1f - Smooth((t - until + 1.6f) / 1.6f))) return;
            Solid(); if (!_crawls || _crawled > 0f || t - _begin > .4f) Bind();
            if (_crawls && _crawled > 0f) return; // that was all he had: he goes limp right where he is
            if (_crawls && _crawled <= 0f) { bend = lean = twist = 0f; kneeA = kneeB = .1f; kind = Kind.Weak; } // he wants to get away: no curling up before that
            // While he is face down, curling up would only lift his hips.
            float down = Mathf.Clamp01(-1.3f * D(Chest, 0f, 0f, 1f).y);
            if (bend > 0f) bend *= 1f - .8f * down;
            kneeA *= 1f - .75f * down; kneeB *= 1f - .75f * down; nod -= .25f * down;
            if (_la > 0f && (_kind != Kind.Gasp || _turns || _face < 0f))
            {
                float calm = Smooth((t - .62f * _la) / (.25f * _la));
                kneeA = Mathf.Lerp(kneeA, .62f * (1f - .75f * down), calm); kneeB = Mathf.Lerp(kneeB, .42f * (1f - .75f * down), calm); bend = Mathf.Lerp(bend, bend * .6f + .3f, calm); nod = nod * (1f - calm * .7f) + .25f * calm;
                Roll(t, dt, calm, Mathf.Max(Mathf.Min(1f, tone) * (_kind == Kind.Agony ? 1f : .8f), first ? 0f : .7f * (1f - Smooth((x - .55f * len) / (.45f * len)))));
            }

            // The back and the neck.
            for (int i = Belly; i <= Head; i++)
            {
                float share = i == Belly ? .45f : .55f, k = i == Head ? .5f : 1f;
                float f = i == Head ? nod : bend * share, l = i == Head ? 0f : lean * share * _side, w = (i == Head ? turn : twist * share) * _side;
                Vector3 right = D(i - 1, 1f, 0f, 0f), up = D(i - 1, 0f, 1f, 0f), front = D(i - 1, 0f, 0f, 1f);
                Vector3 u = (up + front * f + right * l).normalized, z = Vector3.ProjectOnPlane(front + right * w - up * f, u).normalized;
                Vector3 err = Vector3.Cross(D(i, 0f, 1f, 0f), u) + Vector3.Cross(D(i, 0f, 0f, 1f), z) * .6f;
                Vector3 acc = Vector3.ClampMagnitude(2200f * k * (i == Head ? .9f : 1f) * err - 40f * (_rb[i].angularVelocity - _rb[i - 1].angularVelocity), 2000f * k) * (Mathf.Min(1f, tone) * power);
                _rb[i].Twist(acc, ForceMode.Acceleration);
                _rb[i - 1].Twist(-acc * Mathf.Min(1f, _inertia[i] / _inertia[i - 1]), ForceMode.Acceleration);
            }

            // Heels drawn up and pushed out again.
            for (int k = 0; k < 2; k++)
            {
                if (Off(8 + k) || Off(10 + k)) continue;
                float knee = (k == 0) == (_side > 0f) ? kneeA : kneeB, sg = k == 0 ? -1f : 1f;
                Vector3 hip = P(8 + k), foot = _foot[k].position, kn = P(10 + k), up = D(Pelvis, 0f, 1f, 0f), front = D(Pelvis, 0f, 0f, 1f), right = D(Pelvis, sg, 0f, 0f), v = _rb[Pelvis].velocity;
                Vector3 to = hip - up * (.88f - .42f * knee) + front * (.3f * knee) + right * .06f;
                // The heels stay on the ground, whatever is under them. Only kicking lifts one at a time.
                if (floors) _under[k] = Physics.Raycast(foot + Vector3.up * .35f, Vector3.down, out RaycastHit ground, 1.2f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) ? ground.point.y : _floor;
                to.y = _under[k] + .09f + (kind == Kind.Agony ? .07f * Mathf.Max(0f, Mathf.Sin(t * 5f + k * 3.14159f)) : 0f);
                Vector3 kneeTo = hip + front * (.38f * Mathf.Min(1f, knee * 1.6f)) - up * (.42f - .2f * knee) + right * .08f;
                Vector3 f1 = Vector3.ClampMagnitude((to - foot) * 136f - 9f * (_rb[10 + k].GetPointVelocity(foot) - v), 54f) * (_rb[10 + k].mass * .9f * tone * power);
                Vector3 f2 = Vector3.ClampMagnitude((kneeTo - kn) * 112f - 8f * (_rb[8 + k].GetPointVelocity(kn) - v), 48f) * (_rb[8 + k].mass * .8f * tone * power);
                _rb[10 + k].PushAt(f1, foot); _rb[8 + k].PushAt(f2, kn); _rb[Pelvis].Push((f1 + f2) * -.9f);
            }

            // The hands: to the throat, to the wound, or clawing over the ground.
            if (Hands.Busy(_arm) && Hurt < 0) _arm = 1 - _arm;
            for (int k = 0; k < 2; k++)
            {
                if (Off(6 + k) || Off(4 + k)) continue;
                float sg = k == 0 ? -1f : 1f, q = Mathf.Sin(t * 2.6f + _ph[3 + k]); bool main = k == _arm, touch = false, throat = false;
                Vector3 shoulder = P(4 + k), hand = _palm[k].position, to;
                if (kind == Kind.Choke && _neck != null && _limb < 0)
                {
                    // Each hand reaches across to the far side of the neck. The second one only joins in for the coughs.
                    if (main || (j > .35f && !Hands.Busy(k))) { to = _neck.position + D(Chest, sg * -.03f, .02f + .01f * q, .1f); touch = throat = true; }
                    else to = Spot(Chest, sg * .12f, .06f + .04f * q, .2f + _thick);
                }
                else if (k == Hurt) to = Spot(Belly, sg * .08f, .04f + .015f * q, .17f + _thick); // the hurt arm stays with him
                else if (main && (kind != Kind.Last || x < .5f * len))
                {
                    touch = true;
                    if (HasWound) to = Wound + D(_woundOn, 0f, .012f * q, 0f);
                    else if (kind == Kind.Agony || kind == Kind.Weak) to = Spot(Belly, sg * .04f, .06f + .02f * q, .185f + _thick);
                    else to = Spot(Chest, sg * .04f, .11f + .02f * q, .185f + _thick);
                }
                else if (kind == Kind.Agony) to = Spot(Chest, sg * (.34f + .1f * q), .21f, .25f + .12f * w2);
                else
                {
                    float pace = kind == Kind.Gasp ? 2.2f : 1.5f;
                    Vector3 along = D(Chest, sg * .75f, .55f, 0f); along.y = 0f; along /= Mathf.Max(.25f, along.magnitude);
                    to = shoulder + along * (.36f + .12f * Mathf.Sin(t * pace + _ph[3 + k]));
                    to.y = _floor + .05f + .05f * Mathf.Max(0f, Mathf.Cos(t * pace + _ph[3 + k]));
                }
                to = Above(shoulder + Vector3.ClampMagnitude(to - shoulder, .52f));
                Rigidbody upper = _rb[4 + k], fore = _rb[6 + k], chest = _rb[Chest];
                float force = tone * (kind == Kind.Last ? .5f : power);
                Vector3 off = to - hand;
                Vector3 pull = Vector3.ClampMagnitude(off * (touch ? 480f : 130f) - (touch ? 26f : 13f) * (fore.GetPointVelocity(hand) - chest.velocity), touch ? 150f : 55f) * (fore.mass * .7f * force);
                fore.PushAt(pull, hand); chest.Push(pull * -.85f);
                if (!touch) { _near[k] = false; continue; }

                // The weight of the arm is carried, and the elbow stays beside the ribs instead of inside them.
                Vector3 lift = Vector3.up * (9.32f * Mathf.Min(1f, tone));
                fore.Push(lift * fore.mass); upper.Push(lift * upper.mass * .9f); chest.Push(lift * -(fore.mass * .85f + upper.mass * .85f));
                Vector3 elbow = P(6 + k), beside = shoulder + (throat || Hurt >= 0 ? D(Chest, sg * .06f, -.2f, .18f) : D(Chest, sg * .13f, -.24f, .07f));
                Vector3 guide = Vector3.ClampMagnitude((beside - elbow) * 160f - 6f * (upper.GetPointVelocity(elbow) - chest.velocity), 30f) * (upper.mass * .6f * force);
                upper.PushAt(guide, elbow); chest.Push(guide * -.9f);

                // Close enough: the hand lies down flat on it.
                float gap = off.magnitude;
                if (gap < .14f) _near[k] = true; else if (gap > .24f) _near[k] = false;
                if (!_near[k]) continue;
                if (throat) Hands.Touch(k, D(Chest, sg * .35f, 0f, -.9f).normalized, D(Chest, -sg * .8f, .55f, 0f));
                else if (HasWound) Press(k);
                else Lay(k, kind == Kind.Agony || kind == Kind.Weak ? Belly : Chest, sg * .04f, .185f);
            }
        }

        private bool _crawls, _blocked; private float _begin, _yaw, _nextAhead, _far, _stuck, _crawled; private Vector3 _from;
        /// Whoever fell without a stagger still has his gun in his hand, and would drag it along, right through himself.
        private void LetGo()
        {
            Joint tie = _body.Corpse.Ragdoll._weaponJoint; if (tie == null) return;
            foreach (Rigidbody gun in new[] { tie.GetComponent<Rigidbody>(), tie.connectedBody }) if (gun != null) gun.maxDepenetrationVelocity = .8f; // it may lie half inside him, and should not jump out
            UnityEngine.Object.Destroy(tie); if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Lets go of his gun on the ground");
        }
        private float _lay, _fate = -1f;
        private float Fate() { if (_fate < 0f) _fate = _body.Luck != 0 ? (float)new System.Random(_body.Luck).NextDouble() : UnityEngine.Random.value; return _fate; }
        private bool Whole(int k) { return !Off(4 + k) && !Off(6 + k); }
        private bool Arm(int k) { return k != Hurt && !Off(4 + k) && !Off(6 + k); }

        private readonly Quaternion[] _ankle = new Quaternion[2], _slack = new Quaternion[2]; private readonly bool[] _knows = new bool[2]; private float _limp;
        /// The feet have no physics of their own and stay at a right angle to the shin, as if he still stood on them. Lying down they go slack and the toes point away.
        private void Ankles(float dt)
        {
            if (_limp >= 1f) return; _limp = Mathf.Min(1f, _limp + dt / .7f); float f = Smooth(_limp);
            for (int k = 0; k < 2; k++)
            {
                if (Off(10 + k) || _foot[k].parent == null) continue;
                if (!_knows[k])
                {
                    if (!_body.Bones.TryGetValue(k == 0 ? "Base HumanLToe" : "Base HumanRToe", out Transform toe) || toe == null) { _limp = 1f; return; }
                    _knows[k] = true; _ankle[k] = _slack[k] = _foot[k].localRotation; Vector3 toes = (toe.position - _foot[k].position).normalized, shin = (_foot[k].position - P(10 + k)).normalized, axis = Vector3.Cross(toes, shin); float open = Vector3.Angle(toes, shin) - 32f;
                    if (open > 0f && axis.sqrMagnitude > .01f) _slack[k] = Quaternion.Inverse(_foot[k].parent.rotation) * (Quaternion.AngleAxis(open, axis.normalized) * _foot[k].rotation);
                }
                _foot[k].localRotation = Quaternion.Slerp(_ankle[k], _slack[k], f);
            }
        }

        /// The game measures how far a joint may turn from the pose he died in. From there no arm reaches past his head and no knee comes up beside him.
        private bool _free;
        private void Loosen()
        {
            if (_free) { Unbind(); return; } _free = true;
            void Set(int i, float low, float high, float swing1, float swing2)
            {
                if (Off(i) || _parts[i] == null) return;
                foreach (CharacterJoint j in _parts[i].GetComponents<CharacterJoint>())
                {
                    if (j == null) continue; var l = new SoftJointLimit { limit = low }; j.lowTwistLimit = l; l.limit = high; j.highTwistLimit = l;
                    if (swing1 > 0f) { l.limit = swing1; j.swing1Limit = l; l.limit = swing2; j.swing2Limit = l; } _joints++;
                    _limits.Add((j, i));
                }
            }
            Set(3, -65f, 65f, 45f, 45f); Set(1, -35f, 30f, 22f, 22f); Set(2, -35f, 30f, 22f, 22f); // his shoulders can not go ahead of his hips otherwise
            for (int k = 0; k < 2; k++)
            {
                Set(4 + k, -140f, 140f, 115f, 115f); if (Motion.Crawl != null && _crawls) Set(8 + k, -100f, 125f, 100f, 90f); else Set(8 + k, -60f, 100f, 45f, 35f);
                // An elbow opens until the arm is straight and closes until the hand is at the shoulder, and not one step further. The same for the knee.
                float open = Mathf.Max(3f, _bend[k] - 4f), shut = Mathf.Max(10f, 142f - _bend[k]); Set(6 + k, k == 0 ? -shut : -open, k == 0 ? open : shut, 0f, 0f);
                Set(10 + k, -Mathf.Max(10f, 135f - _bend[2 + k]), Mathf.Max(3f, _bend[2 + k] - 3f), 0f, 0f);
            }
            Unbind();
        }
        private int _joints; private readonly List<(CharacterJoint J, int Part)> _limits = new List<(CharacterJoint, int)>(); private bool _unbound;

        /// While he is led, the movement itself knows how far an elbow goes. A limit would only catch a limb on the wrong side and never let it back.
        private void Unbind() { if (_unbound) return; _unbound = true; Plugin.Safe("Joints without limits", () => { foreach (var x in _limits) Limits(x.J, -177f, 177f, 177f, 177f); foreach (Rigidbody b in _rb) if (b != null) b.maxDepenetrationVelocity = .8f; Apart(); }); }
        /// How far every part may still turn from the way he lies there: twist and swing. The back hardly at all, or he gets wrung out like a towel.
        private static readonly float[] Twists = { 0f, 7f, 7f, 60f, 45f, 45f, 22f, 22f, 25f, 25f, 22f, 22f }, Swings = { 0f, 9f, 9f, 60f, 40f, 40f, 6f, 6f, 25f, 25f, 6f, 6f };

        /// Limp again. A joint measures from the pose it was tied together in, and tied anew it measures from the way he lies now. Nothing is beyond its limit then, so nothing jumps back.
        /// The old limits, from when he stood, threw him up on his feet or wrung his back.
        private void Bind()
        {
            if (!_unbound) return; _unbound = false; _ended = Time.time; if (_crawled > 0f && !_falls) { _calm = _ended + 2.5f; if (!_sinking.Contains(this)) _sinking.Add(this); }
            float room = _falls ? 2f : _crawled > 0f ? 1f : 1.7f;
            Plugin.Safe("Joints with limits", () =>
            {
                foreach (Rigidbody b in _rb) if (b != null) b.maxDepenetrationVelocity = .3f;
                foreach (var x in _limits)
                {
                    if (x.J == null) continue; Rigidbody on = x.J.connectedBody; if (on == null) continue; bool own = x.J.autoConfigureConnectedAnchor; Vector3 at = x.J.connectedAnchor;
                    x.J.connectedBody = null; Limits(x.J, -Twists[x.Part] * room, Twists[x.Part] * room, Swings[x.Part] * room, Swings[x.Part] * room); x.J.connectedBody = on; if (!own) x.J.connectedAnchor = at;
                }
                if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Limp, " + _limits.Count + " joints tied anew");
            });
        }
        private static void Limits(CharacterJoint j, float low, float high, float swing1, float swing2)
        {
            if (j == null) return; var l = new SoftJointLimit { limit = low }; j.lowTwistLimit = l; l.limit = high; j.highTwistLimit = l; l.limit = swing1; j.swing1Limit = l; l.limit = swing2; j.swing2Limit = l;
        }
        private float _calm, _ended, _nextEdge, _up; private bool _falls; private bool _waits;
        /// No floor under his hips, or none under his chest and belly: he is over an edge.
        private bool Hangs()
        {
            bool None(int i) { return !Physics.Raycast(P(i) + Vector3.up * .3f, Vector3.down, .8f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK); }
            return None(Pelvis) || (None(Chest) && None(Belly));
        }
        /// Then nothing holds him up any longer, and he falls like anybody else.
        private void Drop()
        {
            Plugin.Log.LogInfo("Falls over an edge after " + _t.ToString("0.0") + " s, crawled " + _far.ToString("0.0") + " m");
            _on = false; _falls = true; Solid(); Bind(); _sinking.Remove(this); foreach (Rigidbody b in _rb) if (b != null) b.maxDepenetrationVelocity = 3f;
            _body.Limp = _body.CalmSince = Time.time; _body.HeldUntil = Mathf.Max(_body.HeldUntil, Time.time + 6f); Bodies.Rouse(_body);
        }
        /// Nobody jumps when he dies. For a moment after the crawl nothing on him gets any faster than somebody who sinks down.
        private static readonly List<Struggle> _sinking = new List<Struggle>();
        internal static void Sink() { for (int i = _sinking.Count - 1; i >= 0; i--) { Struggle s = _sinking[i]; if (s._body.Corpse == null || Time.time > s._calm + (s._digs ? 6f : 0f)) { _sinking.RemoveAt(i); continue; } if (s._on && s._unbound) continue; if (Time.time <= s._calm) s.Calm(); Plugin.Safe("Out of the ground", s.Dig); } }
        private void Calm()
        {
            // Slowly at first: a dead weight settles, it does not twitch.
            float k = Smooth((Time.time - _ended - .5f) / 1.8f), fast = Mathf.Lerp(.35f, 2f, k), turn = Mathf.Lerp(.9f, 4f, k);
            foreach (Rigidbody b in _rb)
            {
                if (b == null || b.isKinematic) continue; Vector3 v = b.velocity; float y = Mathf.Clamp(v.y, -1.2f, .1f + .2f * k); v.y = 0f; v = Vector3.ClampMagnitude(v, fast); v.y = y; b.velocity = v; b.angularVelocity = Vector3.ClampMagnitude(b.angularVelocity, turn);
            }
        }
        private bool _apart;
        /// One leg does not get caught behind the other while he turns over.
        private void Apart()
        {
            if (_apart) return; _apart = true;
            foreach (int a in new[] { 8, 10 }) foreach (int b in new[] { 9, 11 }) if (_parts[a] != null && _parts[b] != null)
                foreach (Collider x in _parts[a].GetComponents<Collider>()) foreach (Collider y in _parts[b].GetComponents<Collider>()) if (x != null && y != null) Physics.IgnoreCollision(x, y, true);
            // And the arm he lies on does not push him up once it is solid again.
            for (int a = 4; a < 8; a++) for (int b = 0; b < 3; b++) if (_parts[a] != null && _parts[b] != null)
                foreach (Collider x in _parts[a].GetComponents<Collider>()) foreach (Collider y in _parts[b].GetComponents<Collider>()) if (x != null && y != null) Physics.IgnoreCollision(x, y, true);
        }

        private readonly float[] _bend = new float[4]; private readonly Vector3[] _off = new Vector3[12], _to = new Vector3[12], _dir = new Vector3[12], _grip = new Vector3[2], _gripFrom = new Vector3[2], _hinge = new Vector3[4];
        private readonly Quaternion[] _pose = new Quaternion[4]; private readonly float[] _under2 = new float[2], _under3 = new float[2]; private readonly bool[] _reaches = new bool[2], _steps = new bool[2], _out = new bool[2];
        private Vector3 _way, _root; private float _gait, _pulled, _rise, _miss; private int _pulls, _seen, _keeps = -1;

        /// He ran into a wall, or went down right beside one: no room for arms and legs there.
        private bool Walled()
        {
            int solid = EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK;
            foreach (int i in new[] { Chest, Pelvis }) for (int k = 0; k < 8; k++)
            {
                Vector3 way = Quaternion.AngleAxis(k * 45f, Vector3.up) * Vector3.forward;
                if (Physics.Raycast(P(i) + Vector3.up * .15f, way, out RaycastHit hit, .6f, solid) && Mathf.Abs(hit.normal.y) < .6f) return true;
            }
            return false;
        }
        /// Something solid and upright ahead of him, at the height of his head.
        private bool Wall(Vector3 way) { return Physics.Raycast(P(Chest) + Vector3.up * .12f, way, out RaycastHit hit, .62f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) && Mathf.Abs(hit.normal.y) < .6f; }
        /// The floor right below. Only when there is none he is under it, and then it is the one above. So nobody is pulled up through a car he lies under.
        private static float Under(Vector3 at, float otherwise) { return Physics.Raycast(at + Vector3.up * .03f, Vector3.down, out RaycastHit hit, .7f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) ? hit.point.y : Ground(at, otherwise); }
        private static float Ground(Vector3 at, float otherwise) { return Physics.Raycast(at + Vector3.up * .45f, Vector3.down, out RaycastHit hit, 1f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) ? hit.point.y : otherwise; }

        /// Two bones between a joint and where the hand or the foot has to be. Gives back the elbow or the knee.
        private static Vector3 Bend(Vector3 a, ref Vector3 h, float l1, float l2, Vector3 pole, float most = .985f)
        {
            Vector3 d = h - a; float l = Mathf.Max(.0001f, d.magnitude), far = Mathf.Clamp(l, Mathf.Abs(l1 - l2) + .03f, most * (l1 + l2)); d /= l; h = a + d * far;
            float x = (l1 * l1 - l2 * l2 + far * far) / (2f * far); return a + d * x + Vector3.ProjectOnPlane(pole, d).normalized * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
        }

        /// Elbows and knees are hinges. Given how a limb hangs on him at rest and where its upper half points now, this is the way the hinge lies then.
        /// It turns toward what the lower half needs, but no further than a shoulder or a hip can, and the lower half has to live with that.
        private static Vector3 Turned(Vector3 rest, Vector3 hinge, Vector3 upper, ref Vector3 lower, float most)
        {
            Vector3 lies = Quaternion.FromToRotation(rest, upper) * hinge; lies = Vector3.ProjectOnPlane(lies, upper).normalized; Vector3 need = Vector3.Cross(upper, lower); float bent = Vector3.Angle(upper, lower);
            if (need.sqrMagnitude > .0004f) { need = need.normalized; lies = Quaternion.AngleAxis(Mathf.Clamp(Mathf.Atan2(Vector3.Dot(Vector3.Cross(lies, need), upper), Vector3.Dot(lies, need)) * Mathf.Rad2Deg, -most, most), upper) * lies; }
            lower = Quaternion.AngleAxis(bent, lies) * upper; return lies;
        }

        private static Quaternion Lying(Vector3 fwd, Vector3 right, float pitch, float yaw, float roll)
        {
            Vector3 u = (fwd * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch) + right * yaw).normalized; return Quaternion.LookRotation(Vector3.ProjectOnPlane(right * Mathf.Sin(roll) - Vector3.up * Mathf.Cos(roll), u).normalized, u);
        }

        /// Away from here, on his belly, slowly. A hand comes down and holds on, and only then does the body move, just as far as that arm pulls it.
        /// Every part is led along the movement, the same way a body follows the one on another PC. Pushing him and moving his arms on top of that looked like a worm.
        private bool Crawl(float t, float dt, float go)
        {
            if (_way == Vector3.zero)
            {
                _way = D(Chest, 0f, 1f, 0f); _way.y = 0f; if (_way.sqrMagnitude < .2f) { _way = Vector3.zero; return false; } _way = _way.normalized;
                if (Wall(_way)) { _crawls = false; _body.Crawls = false; Plugin.Log.LogInfo("A wall right in front of him, stays there"); return false; }
                _from = _root = P(Pelvis); _root.y = Ground(_root, _floor); for (int k = 0; k < 2; k++) _grip[k] = _palm[k].position;
                // An arm that was hit is no good for this. And some press on their chest or belly all the way.
                bool presses = HasWound && OnTrunk && (_body.Luck != 0 ? new System.Random(_body.Luck ^ 0x1b873593).NextDouble() : UnityEngine.Random.value) < .3;
                _keeps = Hurt >= 0 ? Hurt : presses ? Nearest : -1; if (_keeps >= 0 && !Whole(1 - _keeps)) _keeps = -1;
                Plugin.Safe("Loose joints", Loosen);
            }
            _crawled += dt; _body.CrawlAt = Time.time; Motion clip = Motion.Crawl;
            if (Time.time >= _nextAhead)
            {
                // A wall is where it ends. Somebody else who lies there he crawls around, on the side that is free. An edge he does not see, he goes over it and falls.
                _nextAhead = Time.time + .15f; if (_quit > 900f && Wall(_way)) { _quit = _t; Plugin.Log.LogInfo("Gives up at a wall"); }
                int solid = EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK; Vector3 c = P(Chest), r0 = Vector3.Cross(Vector3.up, _way);
                bool Free(Vector3 way) { return !Physics.Raycast(c + Vector3.up * .12f, way, out RaycastHit wall, .6f, solid) && !Plugin.I.Bodies.Somebody(_body, c + way * .55f); }
                _blocked = !Free(_way); if (!_blocked) _yaw = 0f; else if (_yaw == 0f) _yaw = Free((_way + r0 * 1.3f).normalized) ? 1f : Free((_way - r0 * 1.3f).normalized) ? -1f : _side;
                float low = Ground(P(Pelvis), _floor), high = Ground(c, low); _root.y = Mathf.MoveTowards(_root.y, low, .03f); _rise = Mathf.Clamp(Mathf.Atan2(high - low, .4f), -.5f, .5f);
            }
            if (_blocked) { _stuck += dt; _way = (Quaternion.AngleAxis(50f * _yaw * dt, Vector3.up) * _way).normalized; }
            Vector3 fwd = _way, right = Vector3.Cross(Vector3.up, fwd);

            if (clip != null) return Played(clip, t, dt, go, fwd);

            // One round is a pull with each arm. Towards the end he gets slower, and the last one does not come.
            if (go > .05f) _gait += (.45f + .55f * go) / (_gait < .5f ? 1.3f : 1.9f) * dt; // getting the first hand out goes quicker
            float half = _gait * 2f, n = Mathf.Floor(half), at = n + Smooth((half - n - .25f) / .6f); int holds = (int)n % 2 == 0 ? 1 : 0; // the other arm reaches out meanwhile
            _root += fwd * (.16f * (at - _pulled) * (_blocked ? .15f : Whole(holds) && holds != _keeps ? (n < 1f ? .35f : 1f) : 0f)); _pulled = at;
            float s = Mathf.Sin(6.283f * _gait);
            _pose[0] = Lying(fwd, right, _rise + .05f, -.10f * s, .10f * s); _pose[1] = Lying(fwd, right, _rise + .11f, .02f * s, 0f); _pose[2] = Lying(fwd, right, _rise + .15f, .12f * s, -.16f * s); _pose[3] = Lying(fwd, right, _rise + .45f, .10f * Mathf.Sin(3.14159f * _gait), 0f);
            _to[0] = _root + Vector3.up * .155f; for (int i = 1; i < 4; i++) _to[i] = _to[i - 1] + _pose[i - 1] * _off[i];
            for (int k = 0; k < 2; k++)
            {
                float sg = k == 0 ? -1f : 1f; Vector3 wide = right * sg; _to[4 + k] = _to[2] + _pose[2] * _off[4 + k]; _to[8 + k] = _to[0] + _pose[0] * _off[8 + k];
                // The arm: out from under him, round the side and forward. Then that hand stays where it is.
                float a = Mathf.Repeat(_gait + k * .5f, 1f); Vector3 hand;
                if (a < .42f)
                {
                    Vector3 aim = _to[4 + k] + fwd * .40f + wide * .10f; if (!_reaches[k]) { _reaches[k] = true; _gripFrom[k] = _palm[k].position; _under2[k] = Ground(aim, _root.y); }
                    aim.y = _under2[k] + .055f; float f = Smooth(a / .42f); hand = Vector3.Lerp(_gripFrom[k], aim, f) + (wide * .15f + Vector3.up * .07f) * Mathf.Sin(3.14159f * f); _grip[k] = hand;
                }
                else { if (_reaches[k]) { _reaches[k] = false; _out[k] = true; _grip[k].y = _under2[k] + .05f; if (Whole(k) && k != _keeps) _pulls++; } hand = _grip[k]; if (Whole(k) && k != _keeps) Hands.Touch(k, Vector3.down, (fwd + wide * .15f).normalized); }
                // Elbow out to the side, forearm coming back in: that is how a man lies on his arms. Never under him.
                Vector3 elbow = Bend(_to[4 + k], ref hand, (P(6 + k) - P(4 + k)).magnitude, (_palm[k].position - P(6 + k)).magnitude, wide + Vector3.up * .15f); elbow.y = Mathf.Max(elbow.y, _root.y + .075f);
                Vector3 upper = (elbow - _to[4 + k]).normalized, fore = (hand - elbow).normalized;
                if (k == _keeps)
                {
                    // This one stays pressed to the wound under him, and the other does all the work.
                    upper = _pose[2] * new Vector3(.62f * sg, -.66f, .26f).normalized; fore = _pose[2] * new Vector3(-.84f * sg, .30f, .12f).normalized; elbow = _to[4 + k] + upper * (P(6 + k) - P(4 + k)).magnitude; elbow.y = Mathf.Max(elbow.y, _root.y + .075f);
                }
                Pass(k, k == _keeps || !_out[k]);
                _hinge[2 + k] = Turned(_pose[2] * new Vector3(.63f * sg, -.27f, .73f).normalized, _pose[2] * new Vector3(-.58f, -.79f * sg, .21f * sg).normalized, upper, ref fore, 75f);
                _to[6 + k] = elbow; _dir[4 + k] = upper; _dir[6 + k] = fore;
                // The legs only drag along behind him. The one on the other side draws up a little every time this arm reaches out.
                float b = Mathf.Repeat(_gait + (1 - k) * .5f, 1f), draw = b < .55f ? Mathf.Sin(3.14159f * Smooth(b / .55f)) : 0f, l1 = (P(10 + k) - P(8 + k)).magnitude, l2 = (_foot[k].position - P(10 + k)).magnitude;
                if (!_steps[k] || b < .02f) { _steps[k] = true; _under3[k] = Ground(_to[8 + k] - fwd * .8f, _root.y); }
                Vector3 foot = _to[8 + k] - fwd * ((l1 + l2) * (.996f - .030f * draw)) + wide * (.04f + .15f * draw); foot.y = _under3[k] + .10f;
                Vector3 knee = Bend(_to[8 + k], ref foot, l1, l2, wide + Vector3.up * .1f, .996f); knee.y = Mathf.Max(knee.y, _root.y + .11f); Vector3 thigh = (knee - _to[8 + k]).normalized, shin = (foot - knee).normalized;
                // A hip does not turn any further than this. What is missing for a flat shin, the foot comes off the floor.
                _hinge[k] = Turned(_pose[0] * Vector3.down, _pose[0] * Vector3.right, thigh, ref shin, 40f); _to[10 + k] = knee; _dir[8 + k] = thigh; _dir[10 + k] = shin;
            }
            Vector3 gone = P(Pelvis) - _from; gone.y = 0f; _far = gone.magnitude; if (Muscle.Off) return true; // he follows somebody else's

            Lead(.85f * Smooth(t / .5f) * Smooth(go * 1.6f), dt, t > 1.2f && go > .9f); return true;
        }

        private readonly Quaternion[] _lift = new Quaternion[12]; private float _worst, _most, _snag, _quit = 999f; private int _worstAt, _mostAt;
        private static readonly int[] HangsOn = { -1, 0, 1, 2, 2, 2, 4, 5, 0, 0, 8, 9 };
        private readonly Quaternion[] _spin = new Quaternion[12], _was = new Quaternion[12]; private readonly Vector3[] _link = new Vector3[12]; private Vector3 _hipsWere; private bool _full; private float _round = -1f, _blend = 1f;
        private readonly Transform[,] _small = new Transform[2, 21]; private readonly Quaternion[,] _smallWas = new Quaternion[2, 21];

        /// The way he lies right now, joint by joint. Everything that comes next grows out of this.
        private void Remember()
        {
            _hipsWere = P(Pelvis); _was[0] = _rb[0].rotation; for (int i = 0; i < 12; i++) _lift[i] = Quaternion.identity;
            for (int i = 1; i < 12; i++) { Quaternion on = Quaternion.Inverse(_rb[HangsOn[i]].rotation); _was[i] = on * _rb[i].rotation; _link[i] = on * (P(i) - P(HangsOn[i])); }
        }

        /// From the way he lay to the way the movement wants him, every joint by its share. Done joint by joint nothing is bent the long way round, and nothing gets longer or shorter.
        private void Mix(float w)
        {
            if (w >= 1f) return; Vector3 at = Vector3.Lerp(_hipsWere, _to[0], w); Quaternion before = _spin[0]; var wants = new Quaternion[12]; for (int i = 0; i < 12; i++) wants[i] = _spin[i];
            _spin[0] = Quaternion.Slerp(_was[0], before, w); _to[0] = at;
            for (int i = 1; i < 12; i++)
            {
                int on = HangsOn[i]; _spin[i] = _spin[on] * Quaternion.Slerp(_was[i], Quaternion.Inverse(wants[on]) * wants[i], w); Vector3 hangs = _to[on] + _spin[on] * _link[i]; _to[i] = Vector3.Lerp(hangs, _to[i], w * w * w);
            }
            for (int i = 0; i < 4; i++) _pose[i] = _spin[i] * _frame[i];
        }

        private readonly float[] _ends = new float[12]; private float _nextEnds;
        private Vector3 End(int i) { return i < 6 || i == 8 || i == 9 ? P(i + 2) : i < 8 ? _palm[i - 6].position : _foot[i - 10].position; }

        /// No arm and no leg goes through the floor, on the way into the movement and all along it. Snow and dirt are not flat: every hand, elbow, knee and foot has its own floor.
        private void Rise(float w)
        {
            if (Time.time >= _nextEnds) { _nextEnds = Time.time + .1f; for (int i = 4; i < 12; i++) _ends[i] = Mathf.Min(Under(End(i), _root.y), _root.y + .35f); }
            float some = Smooth(w * 3f);
            for (int i = 4; i < 12; i++)
            {
                bool arm = i < 8, upper = i < 6 || i == 8 || i == 9; Vector3 ends = upper ? P(i + 2) : arm ? _palm[i - 6].position : _foot[i - 10].position; float low = Mathf.Max(_root.y, _ends[i]) + (arm ? upper ? .065f : .05f : upper ? .10f : .09f) * some, l = (ends - P(i)).magnitude; Vector3 dir = _spin[i] * Vector3.left;
                if (!upper && w < 1f) _to[i] = Vector3.Lerp(_to[i - 2] + _spin[i - 2] * Vector3.left * (P(i) - P(i - 2)).magnitude, _to[i], w * w * w);
                Quaternion up = Quaternion.identity; Vector3 flat = new Vector3(dir.x, 0f, dir.z);
                if (l > .05f && _to[i].y + dir.y * l < low && flat.sqrMagnitude > .0001f) { float y = Mathf.Clamp((low - _to[i].y) / l, -.95f, .95f); up = Quaternion.FromToRotation(dir, flat.normalized * Mathf.Sqrt(1f - y * y) + Vector3.up * y); }
                _lift[i] = up = Quaternion.RotateTowards(_lift[i], up, 130f * Time.fixedDeltaTime); _spin[i] = up * _spin[i]; if (upper) _spin[i + 2] = up * _spin[i + 2];
            }
        }

        /// An arm or a leg bone that points this way, with its hinge like that. The first axis of every such bone runs back along it, the third one is the hinge.
        private static Quaternion Along(Vector3 dir, Vector3 hinge) { dir = dir.normalized; hinge = Vector3.ProjectOnPlane(hinge, dir).normalized; return Quaternion.LookRotation(hinge, Vector3.Cross(hinge, dir * -1f)); }

        /// The crawl of the game itself, played slowly, on a body that hardly has the strength for it.
        private bool Played(Motion clip, float t, float dt, float go, Vector3 fwd)
        {
            Quaternion lies = Quaternion.LookRotation((fwd + Vector3.up * Mathf.Tan(_rise)).normalized, Vector3.up); Vector3 p; Quaternion q;
            if (_round < 0f)
            {
                // It starts with the picture that is closest to the way his joints are now.
                Remember(); float best = 1e9f, most = 0f; var all = new Quaternion[12];
                for (int f = 0; f < 48; f++)
                {
                    float off = 0f, worst = 0f; for (int i = 0; i < 12; i++) clip.At(f / 48f, i, out p, out all[i]);
                    for (int i = 1; i < 12; i++) { float turn = Quaternion.Angle(_was[i], Quaternion.Inverse(all[HangsOn[i]]) * all[i]); off += turn * turn; if (i > 3) worst = Mathf.Max(worst, turn); }
                    if (off < best) { best = off; most = worst; _round = f / 48f; }
                }
                clip.At(_round, 0, out p, out q); Vector3 back = lies * p; _root.x = _hipsWere.x - back.x; _root.z = _hipsWere.z - back.z; _blend = Mathf.Clamp(.6f + most / 110f, 1f, 2.1f); _limp = 1f; Hands.Led = true;
                for (int k = 0; k < 2; k++) for (int j = 0; j < 21; j++) if (_body.Bones.TryGetValue("Base Human" + (k == 0 ? "L" : "R") + Motion.Fine[j], out Transform s) && s != null) { _small[k, j] = s; _smallWas[k, j] = s.localRotation; }
                if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Into the crawl in " + _blend.ToString("0.0") + " s, the joint that is furthest off has to turn " + most.ToString("0") + " degrees");
            }
            float w = Smooth(t / _blend), speed = go > .05f ? (.20f + .22f * go) * (_keeps >= 0 ? .8f : 1f) * Smooth((t - .4f * _blend) / (.6f * _blend)) : 0f, was = _round; _round += speed * dt / clip.Length; if ((int)(_round * 2f) > (int)(was * 2f)) _pulls++;
            if (!_blocked) _root += fwd * (clip.Travel * (_round - was));
            for (int i = 0; i < 12; i++)
            {
                clip.At(_round, i, out p, out q); _to[i] = _root + lies * p + Vector3.up * .04f; _spin[i] = lies * q; if (i < 4) _pose[i] = _spin[i] * _frame[i];
                _to[i].y = Mathf.Max(_to[i].y, _root.y + (i == 6 || i == 7 ? .065f : i > 9 ? .09f : i > 7 ? .11f : .15f)); // the parts of a body are thicker than its bones
            }
            // With the last of his strength the head goes down. Otherwise he would lie there dead and look ahead.
            if (go < 1f) { _spin[3] = Quaternion.Slerp(_spin[3], _pose[2] * Quaternion.AngleAxis(-6f, Vector3.right) * Quaternion.Inverse(_frame[3]), Smooth((1f - go) * 1.25f)); _pose[3] = _spin[3] * _frame[3]; }
            if (_keeps >= 0)
            {
                int k = _keeps; float sg = k == 0 ? -1f : 1f;
                Vector3 upper = _pose[2] * new Vector3(.62f * sg, -.66f, .26f).normalized, fore = _pose[2] * new Vector3(-.84f * sg, .30f, .12f).normalized; _to[6 + k] = _to[4 + k] + upper * (P(6 + k) - P(4 + k)).magnitude; _to[6 + k].y = Mathf.Max(_to[6 + k].y, _root.y + .075f);
                Vector3 hinge = Turned(_pose[2] * new Vector3(.63f * sg, -.27f, .73f).normalized, _pose[2] * new Vector3(-.58f, -.79f * sg, .21f * sg).normalized, upper, ref fore, 75f); _spin[4 + k] = Along(upper, hinge * -1f); _spin[6 + k] = Along(fore, hinge * -1f);
            }
            for (int k = 0; k < 2; k++) Pass(k, k == _keeps || t < _blend + .2f || _slip[k] > 0f); Mix(w); Rise(w);
            Vector3 gone = P(Pelvis) - _from; gone.y = 0f; _far = gone.magnitude; float end = Smooth(go * 1.6f);
            if (go > .02f) for (int k = 0; k < 2; k++) for (int j = 0; j < 21; j++)
            {
                Transform s = _small[k, j]; if (s == null || Off(j > 2 && j < 6 ? 10 + k : 6 + k)) continue; Quaternion now = Quaternion.Slerp(_smallWas[k, j], j > 5 || (k == _keeps && j < 3) ? Hands.Slack(k, j, _smallWas[k, j]) : clip.Small(_round, k, j), w);
                if (j != 3) s.localRotation = now; // the shin hangs on the third one: moving that would tug at his leg every step
            }
            if (Muscle.Off) return true; _full = true; Lead(.88f * Smooth(t / .3f) * end, dt, t > _blend && go > .9f); _full = false; if (t > .4f) Slip(dt);
            // Caught on something, and there is no way out of it. Then he does not pull any longer.
            _snag = t > _blend && _worst > 60f ? _snag + dt : 0f; if (_snag > 1f && _quit > 900f) { _quit = _t; Plugin.Log.LogInfo("Gives up, something holds his " + Names[_worstAt] + ", " + _worst.ToString("0") + " degrees off"); }
            if (t > _blend && go > .9f && _worst > _most) { _most = _worst; _mostAt = _worstAt; } return true;
        }

        /// Every part goes where the movement has it and turns the way it should lie, as fast as a man can and no faster.
        private void Lead(float much, float dt, bool count)
        {
            float stiff = .4f * Mathf.Min(1f, dt / .02f) / dt; _worst = 0f;
            for (int i = 0; i < 12; i++)
            {
                if (Off(i)) continue;
                Vector3 p = P(i), turn;
                if (i < 4 || _full)
                {
                    Quaternion e = i < 4 ? _pose[i] * Quaternion.Inverse(_rb[i].rotation * _frame[i]) : _spin[i] * Quaternion.Inverse(_rb[i].rotation); if (e.w < 0f) e = new Quaternion(-e.x, -e.y, -e.z, -e.w); var v = new Vector3(e.x, e.y, e.z); float m = v.magnitude; turn = m < .0005f ? Vector3.zero : v * (2f * Mathf.Atan2(m, e.w) / m); float deg = 2f * Mathf.Atan2(m, e.w) * Mathf.Rad2Deg; _offs[i] = deg; if (i > 3 && deg > _worst) { _worst = deg; _worstAt = i; }
                }
                else
                {
                    Vector3 end = i < 6 ? P(i + 2) : i < 8 ? _palm[i - 6].position : i < 10 ? P(i + 2) : _foot[i - 10].position, now = (end - p).normalized, then = _dir[i].normalized; turn = Vector3.Cross(now, then); float m = turn.magnitude; turn = m < .0005f ? Vector3.zero : turn * (Mathf.Atan2(m, Vector3.Dot(now, then)) / m);
                    if (i < 6 || i == 8 || i == 9)
                    {
                        // The whole limb turns until the hinge lies the right way. Without it the shin can not go where it should.
                        Vector3 need = _hinge[i > 7 ? i - 8 : i - 2], have = Vector3.ProjectOnPlane(_rb[i].rotation * (i > 7 ? Vector3.forward : Vector3.back), then); // the third axis of the bone, in every arm and leg of the game
                        if (have.sqrMagnitude > .01f) turn += then * Mathf.Atan2(Vector3.Dot(Vector3.Cross(have, need), then), Vector3.Dot(have, need));
                    }
                }
                if (count) { _miss += (_to[i] - p).magnitude; _seen++; }
                turn = Vector3.ClampMagnitude(turn * stiff, 7f); Vector3 want = Vector3.ClampMagnitude((_to[i] - p) * stiff, 2.2f); want.y = Mathf.Min(want.y, .7f); want += Vector3.Cross(turn, (Vector3)_rb[i].worldCenterOfMass - p); want.y += 9.81f * dt;
                Vector3 goes = Vector3.Lerp(_rb[i].velocity, want, much); goes.y = Mathf.Min(goes.y, 1f); _rb[i].velocity = goes; _rb[i].angularVelocity = Vector3.Lerp(_rb[i].angularVelocity, turn, much);
            }
        }

        private readonly bool[] _passes = new bool[4]; private readonly float[] _slip = new float[4], _offs = new float[12]; private int _slips;
        /// An arm that has to come out from under him must not push against the floor meanwhile: it would prop him up like a pole.
        private void Pass(int k, bool on)
        {
            if (_passes[k] == on) return; _passes[k] = on; int a = k < 2 ? 4 + k : 6 + k; foreach (int i in new[] { a, a + 2 }) if (_rb[i] != null && !Off(i)) _rb[i].detectCollisions = !on;
        }
        /// An arm or a leg that catches on something on the floor is turned right round by it and does not come back. So it slips past, and is solid again once it is where it belongs.
        private void Slip(float dt)
        {
            for (int k = 0; k < 4; k++)
            {
                int a = k < 2 ? 4 + k : 6 + k; float off = Mathf.Max(_offs[a], _offs[a + 2]);
                if (off > 35f && _slip[k] <= 0f) { _slip[k] = .5f; _slips++; } else if (off > 20f && _slip[k] > 0f) _slip[k] = .3f; else _slip[k] = Mathf.Max(0f, _slip[k] - dt);
                if (k > 1) Pass(k, _slip[k] > 0f);
            }
        }
        private void Solid()
        {
            for (int k = 0; k < 4; k++) { int q = k; if (_passes[k]) Plugin.Safe("Solid arms", () => { if (Buried(q) < .01f) Pass(q, false); else { _digs = true; if (!_sinking.Contains(this)) { _sinking.Add(this); if (_calm < Time.time) { _ended = Time.time - 9f; _calm = Time.time + .1f; } } } }); }
        }
        private bool _digs;
        /// How deep an arm or a leg is under the ground. A floor only holds from above: made solid down there, the limb would hang below it for good.
        private float Buried(int k)
        {
            float deep = -9f; int a = k < 2 ? 4 + k : 6 + k;
            foreach (int i in new[] { a, a + 2 }) { if (_rb[i] == null || Off(i)) continue; float r = k < 2 ? .03f : .05f; foreach (Vector3 at in new[] { P(i), End(i) }) { float floor = Under(at, at.y - 1f); deep = Mathf.Max(deep, floor <= at.y ? Mathf.Min(0f, floor + r - at.y) : floor + r - at.y); } }
            return deep;
        }
        /// Whatever is down there comes up again, and is solid from then on.
        private void Dig()
        {
            bool any = false;
            for (int k = 0; k < 4; k++)
            {
                float deep = Buried(k); int a = k < 2 ? 4 + k : 6 + k; if (deep < (_passes[k] ? .01f : .07f)) { if (_passes[k]) Pass(k, false); continue; }
                any = true; Pass(k, true); foreach (int i in new[] { a, a + 2 }) { Rigidbody b = _rb[i]; if (b == null || b.isKinematic || Off(i)) continue; Vector3 v = b.velocity; v.y = Mathf.Max(v.y, Mathf.Clamp(deep * 7f, .2f, 1.3f)); b.velocity = v; }
            }
            _digs = any;
        }

        private bool _rolled; private float _rho = 99f, _hips, _goal;
        /// Turning over, led from start to end: the shoulders go first and the hips follow, arms folded in front of him, knees a little bent.
        /// rho is how far he has turned: nothing on his belly, half a round on his back. True as long as he is at it.
        private bool Over(float t, float dt, bool look)
        {
            if (_rho > 50f)
            {
                _way = D(Chest, 0f, 1f, 0f); _way.y = 0f; if (_way.sqrMagnitude < .2f) { _way = Vector3.zero; return t < 1.5f; } _way = _way.normalized;
                Vector3 front = D(Chest, 0f, 0f, 1f), r0 = Vector3.Cross(Vector3.up, _way), from = P(Chest) + Vector3.up * .1f; int solid = EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK; _rho = Mathf.Atan2(Vector3.Dot(front, r0), -front.y);
                // He moves to the one side while he faces the other. Not into a wall that is right beside him.
                float s = _side; if (Physics.Raycast(from, r0 * -s, out RaycastHit _, .7f, solid) && !Physics.Raycast(from, r0 * s, out RaycastHit _, .7f, solid)) s = -s;
                if (_crawls) { _goal = 0f; if (Mathf.Abs(_rho) > 2.6f) { float way = -s; if (_rho * way < 0f) _rho += way * 6.2832f; } } else { _goal = s * (3.14159f - _rest); _side = -s; }
                _hips = _rho; _root = P(Pelvis); _root.y = Ground(_root, _floor); Plugin.Safe("Loose joints", Loosen); Remember();
            }
            if (look) _root.y = Mathf.MoveTowards(_root.y, Ground(P(Pelvis), _floor), .06f); Pass(0, true); Pass(1, true);
            Vector3 fwd = _way, right = Vector3.Cross(Vector3.up, fwd); float left = _goal - _rho, sign = Mathf.Sign(left);
            float step = sign * Mathf.Min(Mathf.Abs(left), 2.4f * Smooth(t / .44f) * dt * Mathf.Min(1f, .25f + Mathf.Abs(left) * 1.5f)); _rho += step; _root -= right * (.15f * step);
            _hips = Mathf.MoveTowards(_hips, Mathf.Abs(_goal - _rho) < .02f ? _goal : _rho - sign * .35f, 2.75f * dt); if (Mathf.Abs(_goal - _hips) < .03f && Mathf.Abs(_goal - _rho) < .03f) _stay += dt;
            float High(float r) { float q = Mathf.Sin(r); return .15f + .02f * Mathf.Cos(r) + .07f * q * q; }
            _pose[0] = Lying(fwd, right, 0f, 0f, _hips); _pose[1] = Lying(fwd, right, 0f, 0f, (_hips + _rho) * .5f); _pose[2] = Lying(fwd, right, .02f, 0f, _rho); _pose[3] = Lying(fwd, right, 0f, 0f, _rho);
            _to[0] = _root + Vector3.up * High(_hips); for (int i = 1; i < 4; i++) _to[i] = _to[i - 1] + _pose[i - 1] * _off[i];
            for (int k = 0; k < 2; k++)
            {
                float sg = k == 0 ? -1f : 1f; _to[4 + k] = _to[2] + _pose[2] * _off[4 + k]; _to[8 + k] = _to[0] + _pose[0] * _off[8 + k];
                Vector3 upper = _pose[2] * new Vector3(.42f * sg, -.72f, .50f).normalized, fore = _pose[2] * new Vector3(-.72f * sg, .42f, .45f).normalized, thigh = _pose[0] * new Vector3(.06f * sg, -1f, .18f).normalized, shin = _pose[0] * new Vector3(.03f * sg, -1f, -.22f).normalized;
                _hinge[2 + k] = Turned(_pose[2] * new Vector3(.63f * sg, -.27f, .73f).normalized, _pose[2] * new Vector3(-.58f, -.79f * sg, .21f * sg).normalized, upper, ref fore, 75f); _hinge[k] = Turned(_pose[0] * Vector3.down, _pose[0] * Vector3.right, thigh, ref shin, 40f);
                _dir[4 + k] = upper; _dir[6 + k] = fore; _dir[8 + k] = thigh; _dir[10 + k] = shin; _to[6 + k] = _to[4 + k] + upper * (P(6 + k) - P(4 + k)).magnitude; _to[10 + k] = _to[8 + k] + thigh * (P(10 + k) - P(8 + k)).magnitude;
            }
            for (int i = 4; i < 12; i++) _to[i].y = Mathf.Max(_to[i].y, _root.y + .07f);
            if (_stay > .15f && (_worst < 35f || _stay > 1.2f) || t > 4f) { _rolled = true; _way = Vector3.zero; if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Turned over in " + t.ToString("0.0") + " s, chest " + (P(Chest).y - _root.y).ToString("0.00") + " m above the floor, worst joint off by " + _worst.ToString("0") + " degrees (" + Names[_worstAt] + ")"); return false; }
            for (int i = 0; i < 4; i++) _spin[i] = _pose[i] * Quaternion.Inverse(_frame[i]);
            for (int k = 0; k < 2; k++) { _spin[4 + k] = Along(_dir[4 + k], _hinge[2 + k] * -1f); _spin[6 + k] = Along(_dir[6 + k], _hinge[2 + k] * -1f); _spin[8 + k] = Along(_dir[8 + k], _hinge[k]); _spin[10 + k] = Along(_dir[10 + k], _hinge[k]); }
            Mix(Smooth(t / .8f)); Rise(Smooth(t / .8f)); if (!Muscle.Off) { _full = true; Lead(.88f * Smooth(t / .3f), dt, false); _full = false; if (t > .4f) Slip(dt); } return true;
        }
        private float _stay, _turnAt;

        private float _rest = .3f;
        private void Roll(float t, float dt, float calm, float strength)
        {
            Vector3 axis = Vector3.ProjectOnPlane(D(Chest, 0f, 1f, 0f) + D(Pelvis, 0f, 1f, 0f), Vector3.up);
            float length = axis.magnitude;
            if (length < .8f) return; // not lying down flat
            axis /= length;
            Vector3 side = Vector3.Cross(axis, Vector3.up);
            bool gasp = _kind == Kind.Gasp;
            float pace = _kind == Kind.Agony ? 2f : _kind == Kind.Choke ? 2.7f : 9f, wide = _kind == Kind.Agony ? 1.25f : _kind == Kind.Choke ? 1f : .8f;
            float swing = Mathf.Sin(6.283f * t / pace) * _side; swing = Mathf.Sign(swing) * Mathf.Pow(Mathf.Abs(swing), .7f);
            // On his back or side a lung shot lies still and only heaves; the others rock and end up on one side.
            float angle = _face < 0f ? Mathf.Lerp((gasp ? .45f * Mathf.Sin(6.283f * t / 3f) * _side : wide * .8f * swing), .2f * _side, calm) : gasp ? .9f * _side : Mathf.Lerp(wide * swing, 1.5f * _side, calm);
            if (_crawls) angle = 0f; else if (_turns) angle = _rest > 1f ? _rest * _side : Mathf.Lerp(.35f * swing, _rest * _side, calm); // and there he stays
            const float limit = 90f;
            Vector3 want = Vector3.up * (Mathf.Cos(angle) * _face) + side * Mathf.Sin(angle);
            foreach (int i in new[] { Chest, Pelvis })
            {
                Vector3 front = Vector3.ProjectOnPlane(D(i, 0f, 0f, 1f), axis);
                float off = Vector3.Dot(Vector3.Cross(front, want), axis);
                if (Vector3.Dot(front, want) < 0f) off = Mathf.Sign(off);
                // No more braking than the part can take in one physics step.
                float brake = Mathf.Min(4.8f, .5f * _inertia[i] / dt);
                float twist = Mathf.Clamp(180f * off - brake * Vector3.Dot(_rb[i].angularVelocity, axis), -limit, limit) * (i == Chest ? 1f : .75f) * strength;
                _rb[i].Twist(axis * twist);
            }
        }

        private Vector3 Above(Vector3 v) { v.y = Mathf.Max(v.y, _floor + .05f); return v; }
        private static float Smooth(float x) { return Mathf.SmoothStep(0f, 1f, x); }
    }

    /// Whatever sounds he dies with: these are the strings the rest of the mod pulls.
    internal interface IDying { Body Body { get; } bool Fighting { get; } void Silence(); void Fixed(float dt); void Hurt(float power); bool Tick(bool standing); void Dispose(); }

    /// The end of one bot: groans in his own voice while he falls, grunts when hit again, then the struggle on the ground.
    internal class Dying : IDying
    {
        public Body Body { get; }
        private readonly Transform _head;
        private readonly Rigidbody _hips;
        private readonly GameObject _go;
        private readonly AudioSource _voice, _throat, _grunt, _own;
        private readonly AudioLowPassFilter _wall;
        private readonly TagBank _hurt;
        private readonly Struggle _struggle;
        private readonly Sound _last; private Sound _fight;
        private readonly Struggle.Kind _kind;
        private readonly float _start, _groanVolume; private float _cut;
        private readonly string _who;
        private readonly float _lastFrom; private readonly bool _rattle, _quiet;
        private float _pitch, _lastPitch = .9f, _nextListen, _loudest = .001f;
        // How loud his own voice is, and how loud our sounds are next to it. Every voice of the game is recorded differently.
        // Everything that went over the desk, so it carries in a raid. All of it stops at the same point, or the gurgle would catch up with his voice.
        private static float Boost { get { return Mathf.Min(2.8f, 1f / (.36f * Mathf.Max(.1f, Plugin.VoiceVolume.Value))); } }
        private const float Share = .5f, Ours = .092f; // ours next to his own voice, and how loud ours are recorded
        private float His { get { float m = _ownMean.Mean; return m > 0f ? m : _hisLevel.Mean * .6f; } } private Level _ownMean;
        private struct Level { internal float Top, Sum; internal int Count; internal void Add(float l) { Top = Mathf.Max(Top, l); if (l > .15f * Top && l > .0005f) { Sum += l * l; Count++; } } internal float Mean { get { return Count > 5 ? Mathf.Sqrt(Sum / Count) : 0f; } } }
        private Level _hisLevel, _ourLevel; private float _gain = .3f, _nextLevel; private int _round; private static readonly Dictionary<string, float> Gains = new Dictionary<string, float>();

        private float _taken, _down = -1f, _began = -1f, _duckUntil, _nextGrunt, _nextLook, _muffle = 1f, _fade = 1f;
        private bool _groaning, _breathing, _silent;

        internal Dying(Body b, Death d, Struggle struggle)
        {
            Body = b;
            _head = b.Bones.TryGetValue("Base HumanHead", out Transform t) && t != null ? t : b.Root;
            if (b.Bones.TryGetValue("Base HumanPelvis", out Transform p) && p != null && p.GetComponent<RigidbodySpawner>() is RigidbodySpawner ps && ps != null) _hips = ps.Rigidbody;
            BaseSpeaker speaker = d.Player != null ? d.Player.Speaker : null;
            BetterSource speech = d.Player != null ? d.Player.SpeechSource : null;

            _go = new GameObject("OpusFX voice");
            _go.transform.position = _head.position;
            AudioSource like = speech != null ? speech.Source1 : null;
            _voice = Source(_go, like); _grunt = Source(_go, like); _throat = Source(_go, like); _own = Source(_go, like); _glue = Source(_go, like);
            _wall = _go.AddComponent<AudioLowPassFilter>(); // Unity only accepts this after the sources
            if (_wall != null) _wall.cutoffFrequency = 22000f;

            // The game has already started his death cry. The groans follow when that is over.
            _start = Time.time + (speaker != null ? Mathf.Clamp(speaker.ReleaseTime - Time.time - .1f, .1f, 2.5f) : .1f);
            TagBank hurt = null; TaggedClip groan = null, second = null, breath = null;
            _who = speaker != null ? speaker.PlayerVoice : null;
            Plugin.Safe("Voice of the bot", () => { hurt = Bank(speaker, EPhraseTrigger.OnBeingHurt); TagBank agony = Bank(speaker, EPhraseTrigger.OnAgony); groan = Pick(agony); for (int i = 0; i < 6 && (second == null || second == groan); i++) second = Pick(agony);
                TagBank breaths = Bank(speaker, EPhraseTrigger.OnBreath);
                if (breaths != null && breaths.Clips != null)
                    breath = breaths.Clips.Where(c => c != null && c.Clip != null && c.Clip.length > 3f && (c.Mask & (int)(ETagStatus.Dying | ETagStatus.BadlyInjured)) != 0).OrderByDescending(c => c.Mask & (int)ETagStatus.Dying).FirstOrDefault(); });
            Plugin.Safe("His own coughs", () => { Own(_coughs, speaker, EPhraseTrigger.OnCough); Own(_coughs, speaker, EPhraseTrigger.OnTearGasCough); Own(_groans, speaker, EPhraseTrigger.HurtNearDeath); Own(_groans, speaker, EPhraseTrigger.OnAgony); });
            _hurt = hurt; if (_who != null && Gains.TryGetValue(_who, out float known)) _gain = known; // heard this voice before
            if (groan != null) { _voice.clip = groan.Clip; _groanVolume = Mathf.Min(.42f, groan.Volume * .85f); groan.Clip.LoadAudioData(); }

            // What happens on the ground depends on where he was hit.
            _struggle = struggle;
            _pitch = 1f;
            float power = Round.Of(d.Ammo).Felt;
            bool fights = UnityEngine.Random.value * 100f < Plugin.StruggleChance.Value * (power < 1.45f ? 1f : power < 2.2f ? .7f : .3f);
            string name = "";
            if (fights)
            {
                // "OWN": he writhes to a groan of his own.
                string[] pool = d.Part == EBodyPart.Chest ? new[] { "C1", "C1", "C2", "C2", "C3", "C5", "C5", "OWN" } : d.Part == EBodyPart.Stomach ? new[] { "OWN", "OWN", "C4", "C4", "C1" } : new[] { "OWN", "OWN", "C4", "C2" };
                name = pool[UnityEngine.Random.Range(0, pool.Length)];
                if (name == "OWN" && second == null) name = "C4";
                if (name == "OWN" && _groans.Count >= 3) _fight = Sound.Get("C4"); // his groans all go over the desk
                else if (name == "OWN") { second.Clip.LoadAudioData(); _fight = new Sound { Clip = second.Clip, Length = second.Clip.length }; }
                else _fight = Sound.Get(name);
                _kind = name == "C2" ? Struggle.Kind.Gasp : name == "C4" ? Struggle.Kind.Weak : name == "OWN" ? Struggle.Kind.Agony : Struggle.Kind.Choke;
                if (_fight != null) _cut = Mathf.Min(5f, _fight.Length) * UnityEngine.Random.Range(.75f, 1f);
            }
            if (fights || UnityEngine.Random.value < .4f * Mathf.Min(1f, Plugin.StruggleChance.Value / 50f)) 
            {
                // Fewer than half of those who fought rattle at the end. The others just run out of air: nothing healthy comes after that.
                if (fights && UnityEngine.Random.value > .45f && Sound.Get("B1") is Sound still) { _quiet = true; _last = new Sound { Clip = still.Clip, Length = 1.3f, Beat = new float[80] }; }
                else if (!fights && breath != null && UnityEngine.Random.value < .5f)
                {
                    breath.Clip.LoadAudioData();
                    float length = Mathf.Min(breath.Clip.length, UnityEngine.Random.Range(2.4f, 3.4f));
                    _last = new Sound { Clip = breath.Clip, Length = length };
                    _lastFrom = UnityEngine.Random.Range(0f, Mathf.Max(0f, breath.Clip.length - length - .2f));
                }
                else { _last = Sound.Get("B1"); _rattle = _last != null; if (_rattle) Breathe(); }
            }
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Dying: hit in the " + d.Part + " with power " + power.ToString("0.0") + (_struggle.HasWound ? ", hand can reach it" : "") + (d.Guess ? ", place guessed" : "") + ", " + (_fight != null ? name + " " + _kind : _last != null ? "one last breath" : "quiet") + (_struggle.Ready ? "" : ", but no movement: parts missing"));
        }

        private static AudioSource Source(GameObject go, AudioSource like)
        {
            AudioSource a = go.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 1f; a.dopplerLevel = 0f; a.volume = 0f;
            a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 1.5f; a.maxDistance = 60f;
            if (like != null) Plugin.Safe("Voice settings", () => Copy(like, a));
            return a;
        }

        private static void Copy(AudioSource like, AudioSource a)
        {
            a.outputAudioMixerGroup = like.outputAudioMixerGroup;
            a.maxDistance = Mathf.Clamp(like.maxDistance, 20f, 90f); a.minDistance = Mathf.Max(.5f, like.minDistance);
            a.rolloffMode = like.rolloffMode;
            if (like.rolloffMode == AudioRolloffMode.Custom) a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, like.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
        }

        private static TagBank Bank(BaseSpeaker speaker, EPhraseTrigger what)
        {
            if (speaker == null || string.IsNullOrEmpty(speaker.PlayerVoice)) return null;
            if (!Singleton<IEasyAssets>.Instance.TryGetAsset(out Voice voice, InGameBundles.TakePhrasePath(speaker.PlayerVoice)) || voice == null || voice.Banks == null) return null;
            foreach (TagBank b in voice.Banks) if (b != null && b.Trigger == what) return b;
            return null;
        }

        private static TaggedClip Pick(TagBank bank)
        {
            if (bank == null || bank.Clips == null) return null;
            TaggedClip[] all = bank.Clips.Where(c => c != null && c.Clip != null).ToArray();
            return all.Length == 0 ? null : all[UnityEngine.Random.Range(0, all.Length)];
        }

        public bool Fighting { get { return !_silent && _struggle.Going; } }
        public void Silence() { _silent = true; _struggle.Stop(); }

        public void Fixed(float dt) { if (!_silent && !Body.Cut.Contains(Limb.Head)) _struggle.Step(dt); }

        // ---- in his own voice: the game has coughs and groans for everybody, played from the game itself. Ours is only what gurgles underneath.
        private readonly List<TaggedClip> _coughs = new List<TaggedClip>(), _groans = new List<TaggedClip>(); private TaggedClip _ownLast, _ownBefore, _ownNext; private bool _nextCough; private Blend _tail; private float _fading, _worse; private int _stage; private bool _gets, _dull; private bool Quick { get { return !_gets && _kind != Struggle.Kind.Weak; } } private bool Strict { get { return _gets || _kind != Struggle.Kind.Weak; } } private AudioSource _glue; private int _step; private float _ownStart, _nextStep, _nextOwn, _ownUntil, _ownLevel, _ownTop = .001f, _nextOwnListen; private int _ownCount;
        private bool HasOwn { get { return _coughs.Count + _groans.Count > 0; } }

        private static void Own(List<TaggedClip> to, BaseSpeaker speaker, EPhraseTrigger what)
        {
            TagBank bank = Bank(speaker, what); if (bank == null || bank.Clips == null) return;
            foreach (TaggedClip c in bank.Clips) if (c != null && c.Clip != null && c.Clip.length > .15f && c.Clip.length < 5f && to.Count < 16) { to.Add(c); c.Clip.LoadAudioData(); }
        }

        /// One after the other with a breath in between, never the same one twice in a row, and less and less of it towards the end.
        private void Voice(float now, float age, float volume, float duck)
        {
            bool on = _began >= 0f && !_breathing && !_silent;
            // It only ever gets worse. How long he crawls is known late, so that must not make him better again.
            if (on && !_gets && age < 1f) _gets = _fight != null && _struggle.MayCrawl;
            if (on) _worse = Mathf.Max(_worse, Mathf.Clamp01(age / Mathf.Max(_gets ? 6.5f * _pitch : .5f, _cut))); float gone = _worse;
            // The glue is made on the side, one clip at a time.
            if (HasOwn && now >= _nextStep && _step < 400) { _nextStep = now + .02f; int all = _coughs.Count + _groans.Count, i = _step++ % all; AudioClip k = (i < _coughs.Count ? _coughs[i] : _groans[i - _coughs.Count]).Clip; if (k != null) { Blend m = Blend.Of(k); m.Cough = i < _coughs.Count; m.Step(k); }
                if (_step % 4 == 0 || i == all - 1) { float[] tone = HisTone(); if (tone != null) { Desk.Ours(_who, _fight, tone); Desk.Ours(_who, _last, tone); } } }
            if (on && HasOwn)
            {
                float left = (_cut - age) / Mathf.Max(.3f, _pitch);
                if (_ownNext == null && now > _ownUntil - .1f && now > _nextOwn - .9f)
                {
                    // How he goes decides what it is mostly: coughing, groaning, or both.
                    float cough = _kind == Struggle.Kind.Choke ? .78f : _kind == Struggle.Kind.Gasp ? .45f : _kind == Struggle.Kind.Weak ? .25f : .08f; cough *= 1f - .35f * gone;
                    _nextCough = _groans.Count == 0 || (_coughs.Count > 0 && UnityEngine.Random.value < cough); List<TaggedClip> from = _nextCough ? _coughs : _groans;
                    float room = left - Mathf.Max(0f, _nextOwn - now); TaggedClip c = null; for (int i = 0; i < 12 && (c == null || c == _ownLast || c.Clip.length > room + .4f); i++) c = from[UnityEngine.Random.Range(0, from.Count)];
                    if (c.Clip.length < room + .5f) { c = Strict ? Short(from, room) ?? Ready(c, from, room) : Ready(c, from, room); _ownNext = c; } else _nextOwn = now + 1.5f;
                }
                if (_ownNext != null && now >= _nextOwn)
                {
                    TaggedClip c = _ownNext; _ownNext = null; _ownBefore = _ownLast; _ownLast = c; _ownCount++; _ownStart = now; _ownUntil = now + c.Clip.length; _ownLevel = Loud(c, gone) * UnityEngine.Random.Range(.88f, 1f); _ownTop = .001f;
                    Blend own = Blend.Of(c.Clip); _tail = own.Ready ? own : null; if (_tail != null) _ownUntil = Mathf.Min(_ownUntil, now + own.End + .15f);
                    // Once there is blood in his throat it stays there: never a clear sound again, and less and less air for it.
                    _stage = Mathf.Max(_stage, Strict ? gone < .22f ? 0 : gone < .6f ? 1 : 2 : _ownCount == 1 ? 0 : gone < .45f ? 1 : 2); int drowned = _stage; if (drowned > 0) _ownUntil = Mathf.Min(_ownUntil, now + (_tail != null ? .1f : 0f) + (drowned == 1 ? UnityEngine.Random.Range(1.5f, 2.1f) : UnityEngine.Random.Range(.9f, 1.4f)));
                    if (_kind == Struggle.Kind.Weak) _ownLevel *= .8f; bool fit = Quick && _tail != null && own.Fit[0] != null; if (fit) _ownUntil = now + own.FitEnd + .02f;
                    if (Strict) _ownUntil = Mathf.Min(_ownUntil, now + Mathf.Min(left, drowned == 0 ? 1.5f : 1.45f));
                    _own.Stop(); _own.clip = fit ? own.Fit[drowned] : _tail == null ? c.Clip : drowned == 0 || own.Wet == null ? own.Whole : drowned == 1 ? own.Wet : own.Drowned; _own.pitch = UnityEngine.Random.Range(.98f, 1.01f) * Mathf.Lerp(1f, .93f, gone); _own.volume = _ownLevel * volume * duck; _own.Play(); if (_nextCough) _struggle.Jolt();
                    float wait = _kind == Struggle.Kind.Choke ? UnityEngine.Random.Range(.8f, 1.7f) : _kind == Struggle.Kind.Agony ? UnityEngine.Random.Range(.8f, 1.5f) : UnityEngine.Random.Range(1f, 2f); if (Quick) wait = UnityEngine.Random.Range(.45f, .9f); else if (_gets && gone < .4f) wait *= .6f; _nextOwn = _ownUntil + wait * (1f + .7f * gone);
                }
            }
            bool fits = Quick && _tail != null && _tail.Fit[0] != null && _ownUntil - _ownStart < 1.4f; // ends by itself
            _own.volume = on ? _ownLevel * volume * duck * Mathf.SmoothStep(0f, 1f, (_ownUntil - now) / (fits ? .12f : _gets ? .3f : .45f)) : Mathf.MoveTowards(_own.volume, 0f, Time.deltaTime * .45f);
            // His body goes along with it.
            if (now >= _nextOwnListen) { _nextOwnListen = now + .035f; if (now < _ownUntil && on && _own.volume > .02f) { float l = Ear.Listen(_own, _who) / _own.volume; _ownTop = Mathf.Max(_ownTop * .99f, l); _struggle.Live = Mathf.Clamp01(l / _ownTop); if (_ownMean.Count < 600) _ownMean.Add(l); } else _struggle.Live = 0f; }
        }

        /// One that went over the desk, when there is one. The others are as loud as the game has them.
        private TaggedClip Ready(TaggedClip c, List<TaggedClip> from, float room)
        {
            if (Blend.Of(c.Clip).Ready) return c; TaggedClip best = null; int seen = 0;
            foreach (TaggedClip o in from) if (o.Clip != null && o != _ownLast && o.Clip.length < room + .5f && Blend.Of(o.Clip).Ready && UnityEngine.Random.Range(0, ++seen) == 0) best = o;
            return best ?? c;
        }

        /// While he crawls: he starts with a short one, and the long ones stay out of it.
        private TaggedClip Short(List<TaggedClip> from, float room)
        {
            var can = new List<TaggedClip>(); foreach (TaggedClip o in from) if (o.Clip != null && o != _ownLast && o != _ownBefore) { Blend b = Blend.Of(o.Clip); if (b.Ready && (Quick && b.Fit[0] != null ? b.FitEnd : b.End) < room + .2f) can.Add(o); }
            if (can.Count == 0) return null;
            bool quick = Quick; float Long(TaggedClip o) { Blend b = Blend.Of(o.Clip); return quick && b.Fit[0] != null ? b.FitEnd : b.End; } can.Sort((a, b) => Long(a).CompareTo(Long(b)));
            return can[UnityEngine.Random.Range(0, _ownCount == 0 ? Math.Max(1, can.Count / 3) : Math.Max(1, can.Count * 2 / 3))];
        }

        private float[] HisTone()
        {
            float[] t = null; int n = 0;
            foreach (List<TaggedClip> l in new[] { _coughs, _groans }) foreach (TaggedClip o in l) { if (o.Clip == null) continue; Blend b = Blend.Of(o.Clip); if (!b.Ready) continue; t ??= new float[b.Tone.Length]; for (int k = 0; k < t.Length; k++) t[k] += b.Tone[k]; n++; }
            if (n < Mathf.Min(4, Mathf.Max(2, (_coughs.Count + _groans.Count) / 2)) && _step < 3 * (_coughs.Count + _groans.Count) || n < 2) return null;
            for (int k = 0; k < t.Length; k++) t[k] /= n;
            return t;
        }

        /// Our sound in his tone when it is ready.
        private AudioClip Tuned(Sound s) { AudioClip c = Desk.Ours(_who, s, null); _tuned = c != null; return c ?? s.Clip; } private bool _tuned;

        private static float Loud(TaggedClip c, float gone) { if (Blend.Of(c.Clip).Ready) return .36f * Boost * Mathf.Lerp(.95f, .6f, gone); return Mathf.Min(.42f, c.Volume * .85f) * Mathf.Lerp(.95f, .6f, gone); }

        // ---- the rattle comes breath by breath: every one shorter of air than the one before, and longer and longer pauses between them.
        private struct Breath { internal float At, Long, Loud, Pitch, From, Peak; }
        private readonly List<Breath> _breaths = new List<Breath>(); private float _rattleLong, _rattleAt; private int _breath = -1;

        private void Breathe()
        {
            int n = UnityEngine.Random.value < .25f ? 2 : UnityEngine.Random.value < .6f ? 3 : 4; float at = 0f, loud = 1f, pitch = UnityEngine.Random.Range(1f, 1.05f);
            for (int i = 0; i < n; i++)
            {
                bool final = i == n - 1; float length = final ? UnityEngine.Random.Range(1f, 1.4f) : UnityEngine.Random.Range(.45f, .95f);
                _breaths.Add(new Breath { At = at, Long = length, Loud = loud * UnityEngine.Random.Range(.8f, 1.1f), Pitch = pitch, From = i == 0 ? .05f : UnityEngine.Random.Range(.05f, .9f), Peak = final ? .15f : UnityEngine.Random.Range(.2f, .5f) });
                at += length + (final ? 0f : UnityEngine.Random.Range(.2f, .45f) * (1f + i * .8f)); loud *= UnityEngine.Random.Range(.55f, .8f); pitch *= UnityEngine.Random.Range(.92f, .98f);
            }
            _rattleLong = at;
        }

        /// How loud the rattle is at this moment.
        private float Rattle(float now)
        {
            float t = now - _rattleAt;
            for (int i = _breaths.Count - 1; i >= 0; i--)
            {
                Breath b = _breaths[i]; if (t < b.At) continue;
                if (i != _breath) { _breath = i; if (i > 0) { _throat.Stop(); _throat.time = b.From; _throat.Play(); } }
                float k = (t - b.At) / b.Long; if (k >= 1f) return 0f;
                _throat.pitch = _lastPitch * b.Pitch * Mathf.Lerp(1.04f, .93f, k);
                float shape = k < b.Peak ? Mathf.SmoothStep(0f, 1f, k / b.Peak) : Mathf.Pow(1f - (k - b.Peak) / (1f - b.Peak), 1.4f);
                // Wet and uneven, never one steady noise.
                return b.Loud * shape * (1f - .6f * Mathf.Clamp01((.5f + .17f * (Mathf.Sin(t * 37f + _pitch * 50f) + Mathf.Sin(t * 23.3f + b.From * 40f) + Mathf.Sin(t * 58.7f))) * 1.5f - .25f));
            }
            return 0f;
        }

        /// Hit again while he can still feel it.
        public void Hurt(float power)
        {
            if (_silent) return;
            _struggle.Jolt();
            // On the ground he cannot take much more: a few rounds and it is over.
            if (_began >= 0f && (_taken += power) > 2.6f) { Silence(); return; }
            if (Time.time < _nextGrunt || Time.time < _start - .1f || _breathing) return;
            TaggedClip c = Pick(_hurt);
            _nextGrunt = Time.time + UnityEngine.Random.Range(.45f, .9f);
            if (c == null || !Plugin.Voices.Value) return;
            _duckUntil = Time.time + c.Clip.length * .9f;
            _grunt.volume = Mathf.Min(.42f, c.Volume * .85f) * Plugin.VoiceVolume.Value * _muffle;
            _grunt.PlayOneShot(c.Clip);
        }

        /// Every frame. False when it is over.
        public bool Tick(bool standing)
        {
            if (_go == null || _head == null || Body.Corpse == null || Body.Cut.Contains(Limb.Head)) return false;
            float now = Time.time, dt = Time.deltaTime;
            _go.transform.position = _head.position;
            _struggle.Hands.Tick(dt);
            if (now >= _nextLook)
            {
                // Behind a wall: duller and softer.
                _nextLook = now + .25f;
                Camera cam = Camera.main;
                bool behind = cam != null && Physics.Linecast(cam.transform.position, _head.position + Vector3.up * .15f, LayersMaskController.HighPolyWithTerrainMask);
                _muffle = behind ? .45f : 1f; if (_wall != null) _wall.cutoffFrequency = behind ? 1100f : 22000f;
            }
            if (_silent) { _fade -= dt * 12f; if (_fade <= 0f) return false; }
            if (standing) _down = -1f; else if (_down < 0f) _down = now;

            float volume = Plugin.Voices.Value ? Plugin.VoiceVolume.Value * _muffle * _fade : 0f;
            if (!_groaning && now > _start) { _groaning = true; if (_voice.clip != null) _voice.Play(); }

            // On the ground, once he has stopped tumbling, the struggle takes over from the groaning.
            if (_began < 0f && _down >= 0f && now > _start && !_silent && now > _down + .15f && (_hips == null || _hips.velocity.sqrMagnitude < .5f || now > _down + 1f))
            {
                _began = now;
                // Tuned to his own voice, as far as that still sounds like a man.
                float his = Ear.Of(_who), other = _fight != null ? _fight.Pitch : _last != null ? _last.Pitch : 0f;
                _pitch = _fight != null && _fight.Beat == null ? 1f : (his > 0f && other > 0f ? Mathf.Clamp(his / other, .72f, 1.08f) : .84f) * UnityEngine.Random.Range(.97f, 1.03f);
                _lastPitch = _last == null ? _pitch : _last.Beat == null ? .92f : .95f * (his > 0f && _last.Pitch > 0f ? Mathf.Clamp(his / _last.Pitch, .72f, 1.08f) : Mathf.Min(_pitch, .95f));
                if (_last != null) _struggle.Begin(_fight, _kind, _cut, _last, _pitch);
                if (Plugin.LogHits.Value && _last != null) Plugin.Log.LogInfo("On the ground: " + (_fight != null ? _kind + " for " + (_cut / _pitch).ToString("0.0") + " s" : "last breath") + (_quiet ? ", then nothing" : _rattle ? ", then a rattle" : ", then his own breath") + ", pitch " + _pitch.ToString("0.00") + (his > 0f ? " for a voice of " + his.ToString("0") + " Hz" : "") + ", movement " + _struggle.State);
                if (_fight != null && _fight == Sound.Get("C5")) { Sound calm = Sound.Get("C3"); if (calm != null) _fight = calm; }
                AudioClip clip = _fight != null ? Tuned(_fight) : _last != null ? Tuned(_last) : null;
                if (_hisLevel.Mean > 0f && (_who == null || !Gains.ContainsKey(_who))) _gain = Mathf.Clamp(His / Ours * Share, .05f, .6f);
                _breathing = _fight == null; _nextOwn = now + (_fight != null && _fight.Beat == null ? _fight.Length + .3f : UnityEngine.Random.Range(.02f, .15f));
                if (clip != null) { _throat.clip = clip; _throat.pitch = _fight != null ? _pitch : _lastPitch; _throat.time = _fight != null ? 0f : _lastFrom; _throat.Play(); _rattleAt = now; }
            }
            if (_struggle.Longer > 0f) { _cut += _struggle.Longer; _struggle.Longer = 0f; _gets = true; if (_throat != null && !_breathing && (_fight == null || _fight.Beat != null || !HasOwn)) _throat.loop = true; } // he crawls: his sound goes on for as long as he does
            float age = _began < 0f ? 0f : (now - _began) * _pitch, end = _last == null ? .5f : _cut + (_rattle ? _rattleLong * _pitch : _last.Length);
            if (!_breathing && _began >= 0f && age >= _cut)
            {
                _breathing = true; _loudest = .001f;
                // What he was making goes on and fades away under the last breath while that one comes up: no hole between them.
                if (_throat.isPlaying && _throat.volume > .002f) { _glue.clip = _throat.clip; _glue.pitch = _throat.pitch; _glue.loop = true; _glue.volume = _fading = _throat.volume; _glue.time = _throat.time; _glue.Play(); }
                _throat.Stop(); _throat.loop = false; _throat.clip = Tuned(_last); _throat.volume = 0f; _throat.pitch = _lastPitch; _throat.time = _lastFrom; _throat.Play(); _rattleAt = now;
            }
            float duck = now < _duckUntil ? .15f : 1f;
            if (_fading > 0f) { _fading = Mathf.Max(0f, _fading * Mathf.Exp(-dt / (Strict && !_quiet ? .15f : .45f)) - dt * .004f); _glue.volume = _silent || volume <= 0f ? 0f : _fading * duck; if (_fading <= 0f) _glue.Stop(); }
            _voice.volume = Mathf.MoveTowards(_voice.volume, _began < 0f && _groaning ? _groanVolume * volume * duck : 0f, dt * (_began < 0f ? 4f : 1.2f));
            // Weaker and weaker: a little under his groans at first, about half of that at the end, and only a whisper for the last breath.
            float level = (_groanVolume > 0f ? _groanVolume : .34f) * (_breathing ? (_last != null && _last.Beat == null ? 1.1f : .5f) * (_quiet ? 0f : _rattle ? Rattle(now) : Mathf.Clamp01((end - age) / 1.2f)) : Mathf.Lerp(1f, .6f, age / Mathf.Max(.1f, _cut)) * (_last != null && _last.Beat != null ? 1f : Mathf.Clamp01((_cut - age) / .45f)));
            // One sound at a time, and each flows into the next: while he coughs or groans ours is gone, and it comes up softly in between.
            bool ours2 = (_breathing ? _last : _fight) is Sound plays && plays.Beat != null; if (ours2) level *= Boost * (_tuned ? _breathing ? .5f : .28f : _gain * .65f) * (HasOwn && !_breathing && (now < _ownUntil - (Strict ? .03f : .35f) || now > _nextOwn - (_gets ? .3f : Strict ? .2f : .15f)) ? 0f : 1f);
            Voice(now, age, volume, duck);
            // Heard this voice for the first time: ours may not have been ready when he went down. It takes over as soon as nobody hears the change.
            if (!_tuned && ours2 && !_breathing && _throat.volume < .01f && Desk.Ours(_who, _fight, null) is AudioClip ready) { _tuned = true; float at = _throat.time; _throat.clip = ready; _throat.time = Mathf.Min(at, ready.length - .05f); _throat.Play(); }
            // While he crawls the pauses are empty at first, and fill up with the same dull wet sound his voice has by then. Never rougher than what comes after it.
            if (Strict && ours2 && !_breathing && HasOwn)
            {
                level *= (_gets ? Mathf.Clamp01((_worse - .3f) / .4f) : Mathf.Clamp01((_worse - .1f) / .4f));
                if (!_dull && _tuned && _throat.volume < .01f && Desk.Ours(_who, _fight, HisTone(), true) is AudioClip dull) { _dull = true; float at = _throat.time; _throat.clip = dull; _throat.time = Mathf.Min(at, dull.length - .05f); _throat.Play(); }
            }
            // His sound goes round while he crawls. A little higher or lower every time, so nobody hears it start again.
            if (_throat.loop && _throat.clip != null) { int round = (int)((now - _began) * _pitch / Mathf.Max(.5f, _throat.clip.length)); if (round != _round) { _round = round; _throat.pitch = _pitch * UnityEngine.Random.Range(.96f, 1.03f); } }
            _throat.volume = _began < 0f ? 0f : !ours2 ? Mathf.MoveTowards(_throat.volume, level * volume * duck, dt * (_breathing ? .8f : 2.5f)) : Mathf.Lerp(_throat.volume, level * volume * duck, 1f - Mathf.Exp(-dt / (_breathing && _rattle ? .025f : level * volume * duck < _throat.volume ? .09f : _breathing ? .6f : Strict ? .18f : .3f)));
            if (now >= _nextListen && volume > 0f)
            {
                _nextListen = now + .035f;
                if (_began < 0f) { if (_groaning && _voice.isPlaying) { float l = Ear.Listen(_voice, _who); if (_voice.volume > .05f) _hisLevel.Add(l / _voice.volume); } }
                else
                {
                    Sound now2 = _breathing ? _last : _fight;
                    if (now2 != null && now2.Beat != null && now >= _nextLevel && _throat.volume > .05f)
                    {
                        _nextLevel = now + .1f; _ourLevel.Add(Ear.Listen(_throat, null) / _throat.volume); float ours = _ourLevel.Mean;
                        if (!_tuned && His > 0f && ours > 0f) { _gain = Mathf.MoveTowards(_gain, Mathf.Clamp(His / ours * Share, .05f, 1.1f), .06f); if (_who != null) Gains[_who] = _gain; }
                    }
                    if (now2 != null && now2.Beat == null)
                    {
                    float loud = Ear.Listen(_throat, _breathing ? null : _who) / Mathf.Max(.02f, _throat.volume);
                    _loudest = Mathf.Max(_loudest * .995f, loud);
                    now2.Live = Mathf.Clamp01(loud / _loudest);
                    }
                }
            }
            return _began < 0f || age < end;
        }

        public void Dispose() { if (Plugin.LogHits.Value && _ourLevel.Count > 5) Plugin.Log.LogInfo("His voice " + His.ToString("0.000") + ", our sounds " + _ourLevel.Mean.ToString("0.000") + ", played at " + (_gain * 100f).ToString("0") + "%, " + _ownCount + " of his own, mastered " + _tuned + ", out of " + _coughs.Count + " coughs and " + _groans.Count + " groans"); _struggle.Stop(); if (_go != null) UnityEngine.Object.Destroy(_go); }
    }

    internal class Severed { internal Limb Limb; internal Transform Bone; internal Vector3 Dir; internal float Speed, Until; }

    internal class Piece { internal GameObject Go; internal Rigidbody Rb; internal float FreezeAt; internal bool Frozen, Bloody, Pooled; internal int Marks; internal float NextMark; internal Vector3 LastMark, Center; internal readonly List<Mesh> Baked = new List<Mesh>(); }

    internal class Bodies
    {
        // Chance that a lethal limb or head hit takes the part off.
        private static readonly Dictionary<string, float> Chances = new Dictionary<string, float>
        {
            { "Caliber12g", .85f }, { "Caliber23x75", 1f }, { "Caliber20g", .75f }, { "Caliber127x99", 1f }, { "Caliber127x108", 1f },
            { "Caliber86x70", .8f }, { "Caliber127x55", .65f }, { "Caliber68x51", .55f }, { "Caliber762x54R", .5f }, { "Caliber762x51", .5f },
            { "Caliber366TKM", .35f }, { "Caliber762x35", .25f }, { "Caliber762x39", .25f }, { "Caliber9x39", .22f }, { "Caliber127x33", .25f },
            { "Caliber556x45NATO", .18f }, { "Caliber545x39", .15f }, { "Caliber9x33R", .12f }, { "Caliber1143x23ACP", .06f }
        };
        private const float OtherCaliber = .03f, Thin = 2f; // a wrist goes twice as easily as an elbow

        private static readonly Dictionary<Limb, string> CutBone = new Dictionary<Limb, string>
        {
            { Limb.Head, "Base HumanHead" }, { Limb.LeftArm, "Base HumanLForearm1" }, { Limb.RightArm, "Base HumanRForearm1" },
            { Limb.LeftLeg, "Base HumanLThigh1" }, { Limb.RightLeg, "Base HumanRThigh1" }, { Limb.LeftShin, "Base HumanLCalf" }, { Limb.RightShin, "Base HumanRCalf" },
            { Limb.LeftHand, "Base HumanLPalm" }, { Limb.RightHand, "Base HumanRPalm" }
        };

        private readonly List<Death> _deaths = new List<Death>();
        private readonly List<Blast> _blasts = new List<Blast>();
        private readonly List<Push> _pushes = new List<Push>();
        private readonly Dictionary<int, Body> _bodies = new Dictionary<int, Body>();
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly List<KeyValuePair<GameObject, float>> _fx = new List<KeyValuePair<GameObject, float>>();
        private readonly List<int> _gone = new List<int>();
        private float _nextSweep;
        private bool? _hfxPushes;

        /// Hits on arms and legs of living bots, kept for a few seconds: the bullet that kills is mostly in the chest or head.
        private readonly Dictionary<Player, List<Wound>> _wounds = new Dictionary<Player, List<Wound>>();
        private const float WoundTime = 4f;

        internal void LimbHit(Player p, EBodyPart part, string caliber, string ammo, Vector3 dir, Vector3 at, bool low)
        {
            if (!_wounds.TryGetValue(p, out List<Wound> l)) _wounds[p] = l = new List<Wound>();
            l.RemoveAll(x => Time.time - x.Time > WoundTime);
            if (l.Count < 24) l.Add(new Wound { Low = low, Part = part, Caliber = caliber, Ammo = ammo, Dir = dir, At = at, Time = Time.time });
        }

        /// One roll for one bullet.
        private static bool Hit(Body b, Limb limb, string caliber, string ammo, Vector3 at, float scale, string when)
        {
            // The round itself counts, and a part that was hit before is weaker every time.
            b.Hits.TryGetValue(limb, out int before); b.Hits[limb] = before + 1;
            scale *= Mathf.Lerp(1f, Round.Of(ammo).Soft, Mathf.Min(1f, Plugin.AmmoImpact.Value)) * (1f + Mathf.Min(before, 7) * (limb == Limb.Head ? .35f : .8f));
            float chance = Plugin.Always.Value ? 1f : BulletChance(caliber, at, limb != Limb.Head) * scale;
            bool yes = Roll(chance);
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo(limb + " hit " + when + ", " + (caliber ?? "unknown caliber") + (before > 0 ? " no. " + (before + 1) : "") + ", chance " + Mathf.RoundToInt(Mathf.Clamp01(chance) * 100f) + "%: " + (yes ? "OFF" : "stays"));
            return yes;
        }

        /// Does somebody else lie there?
        /// Does he lie on top of somebody else? Then there is no floor under his legs to crawl on.
        internal bool OnSomebody(Body me)
        {
            int on = 0;
            foreach (string mine in Lies) if (me.Bones.TryGetValue(mine, out Transform a) && a != null)
            {
                Vector3 p = a.position; bool there = false;
                foreach (Body b in _bodies.Values)
                {
                    if (b == me || b.Corpse == null || there) continue;
                    foreach (string n in Lies) if (b.Bones.TryGetValue(n, out Transform t) && t != null) { Vector3 d = p - (Vector3)t.position; if (d.y > .07f && d.y < .6f && d.x * d.x + d.z * d.z < .07f) { there = true; break; } }
                }
                if (there) on++;
            }
            return on >= 2;
        }
        private static readonly string[] Lies = { "Base HumanPelvis", "Base HumanSpine2", "Base HumanSpine3", "Base HumanLThigh1", "Base HumanRThigh1", "Base HumanLCalf", "Base HumanRCalf", "Base HumanLFoot", "Base HumanRFoot" };
        internal bool Somebody(Body me, Vector3 at)
        {
            foreach (Body b in _bodies.Values) if (b != me && b.Corpse != null) foreach (string n in Art.Trunk) if (b.Bones.TryGetValue(n, out Transform t) && t != null && (t.position - at).sqrMagnitude < .09f) return true;
            return false;
        }
        internal int Count { get { return _bodies.Count; } }
        internal bool Ours(Corpse c) { return c != null && _bodies.TryGetValue(c.GetInstanceID(), out Body b) && b.Own; }
        internal bool Held(Corpse c, bool asleep) { return c != null && _bodies.TryGetValue(c.GetInstanceID(), out Body b) && (b.Standing || b.Up || (b.Share != null && b.Share.Pulled) || Fights(b) || Adrift(b) || Sinks(b, asleep) || (Time.time < b.HeldUntil && !asleep)); }

        /// Dead weight that is still on its way down: up on his knees, or not calm for long enough yet.
        private static bool Sinks(Body b, bool asleep)
        {
            if (!b.Own || Time.time - b.Limp > 12f || (!b.Tall && Time.time - b.CalmSince > .7f)) return false;
            if (asleep) Rouse(b); return true;
        }

        /// Every fixed step, for the first seconds after the last strength is gone.
        private void Sink(Body b)
        {
            float now = Time.time, age = now - b.Limp; if (!b.Own || b.Up || b.Standing || b.Corpse == null || age > 12f) return;
            if (b.Heavy == null)
            {
                b.Heavy = new Rigidbody[3]; int i = 0;
                foreach (string n in new[] { "Base HumanPelvis", "Base HumanSpine3", "Base HumanHead" }) { RigidbodySpawner p = b.Bones.TryGetValue(n, out Transform t) && t != null ? t.GetComponent<RigidbodySpawner>() : null; b.Heavy[i++] = p != null ? p.Rigidbody : null; }
            }
            Rigidbody hips = b.Heavy[0], chest = b.Heavy[1], head = b.Heavy[2]; if (hips == null || chest == null) { b.Tall = false; return; }
            if (now >= b.NextSink)
            {
                b.NextSink = now + .1f; Vector3 c = chest.worldCenterOfMass; bool was = b.Tall;
                b.Tall = age < 9f && b.HalvedAt < 0f && Physics.Raycast(c, Vector3.down, out RaycastHit floor, 3f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) && floor.distance > .42f;
                if (b.Tall && !was) b.TallSince = now;
                if (b.Tall || now - b.CalmSince < .7f) Revive(b, b.Tall ? "on his knees" : "before he lies still");
                if (was && !b.Tall && Plugin.LogHits.Value) Plugin.Log.LogInfo(age < 9f ? "Went down " + age.ToString("0.0") + " s after the last strength was gone" : "Stays up, something holds him");
            }
            float fast = 0f; foreach (Rigidbody x in b.Heavy) if (x != null && !x.isKinematic) fast = Mathf.Max(fast, ((Vector3)x.velocity).sqrMagnitude); if (fast > .02f) b.CalmSince = now;
            if (!b.Tall || age < .25f || hips.isKinematic || chest.isKinematic) return;
            // He tips over to the side he already leans to, slowly at first.
            Vector3 lean = chest.worldCenterOfMass - hips.worldCenterOfMass; lean.y = 0f; Vector3 v = chest.velocity; v.y = 0f;
            if (b.Tip == Vector3.zero) { b.Tip = lean * 4f + v; if (b.Tip.sqrMagnitude < .02f) { b.Tip = UnityEngine.Random.insideUnitSphere; b.Tip.y = 0f; } b.Tip = b.Tip.sqrMagnitude > .0001f ? b.Tip.normalized : Vector3.forward; }
            if (now >= b.NextWall)
            {
                // Not into the wall he leans on, that would only hold him up. Along it and away from it.
                b.NextWall = now + .1f; if (Physics.Raycast(chest.worldCenterOfMass, b.Tip, out RaycastHit wall, .6f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK) && Mathf.Abs(wall.normal.y) < .6f) { Vector3 away = wall.normal; away.y = 0f; away = away.normalized; b.Tip = (Vector3.ProjectOnPlane(b.Tip, away) * .6f + away).normalized; b.NextWall = now + 1.5f; b.AtWall = now + 1.5f; }
            }
            if (now - b.TallSince > 1.3f && now >= b.NextSwing)
            {
                // He props himself up, on a straight arm mostly. Pushing him that way only makes it hold better: over the side, then, and over the other one if that does not do it.
                b.Swings++; b.NextSwing = b.AtWall = b.NextWall = now + 1f; Vector3 way = lean.sqrMagnitude > .0025f ? lean.normalized : b.Tip; b.Tip = Quaternion.AngleAxis(b.Swings % 2 == 0 ? 100f : -100f, Vector3.up) * way;
            }
            if (lean.sqrMagnitude > .01f && now > b.AtWall) b.Tip = Vector3.Lerp(b.Tip, lean.normalized, .05f).normalized;
            if (Vector3.Dot(v, b.Tip) > 1.3f) return;
            Vector3 push = b.Tip * (Mathf.Lerp(6f, 20f, (age - .25f) / 1.5f) + 12f * Mathf.Clamp01((age - 2.5f) / 2f)); chest.Push(push, ForceMode.Acceleration); if (head != null && !head.isKinematic) head.Push(push, ForceMode.Acceleration); hips.Push(push * -.25f, ForceMode.Acceleration);
        }

        private bool Fights(Body b) { foreach (IDying v in _dying) if (v.Body == b && v.Fighting) return true; return false; }

        /// Nothing under him: he can not be lying still, whatever the game thinks.
        private static bool Adrift(Body b)
        {
            if (Time.time < b.NextAir) return b.Air; b.NextAir = Time.time + .08f; bool was = b.Air; b.Air = false;
            if (Time.time - Mathf.Max(b.Born, Mathf.Max(b.Blown, b.HalvedAt)) > 14f) return false;
            bool chest = Over(b, "Base HumanSpine3"), hips = Over(b, "Base HumanPelvis"); b.Air = b.HalvedAt > 0f ? chest || hips : chest && hips;
            if (was && !b.Air) { Rouse(b); b.HeldUntil = Mathf.Max(b.HeldUntil, Time.time + 6f); } // he lands: from here on the game may judge again, with a clean slate
            return b.Air;
        }
        private static bool Over(Body b, string bone) { return b.Bones.TryGetValue(bone, out Transform t) && t != null && !Physics.Raycast(t.position + Vector3.up * .1f, Vector3.down, .65f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK); }

        /// Takes back every "this part lies still" the game has written down.
        internal static void Rouse(Body b)
        {
            CorpseRagdoll r = b.Corpse != null ? b.Corpse.Ragdoll : null; if (r == null || r._isPhysicsDone || r._rigidbodySleepHierarchy == null) return;
            for (int i = 0; i < r._rigidbodySleepHierarchy.Count; i++) { EFT.AssetsManager.PlayerRigidbodySleepHierarchy h = r._rigidbodySleepHierarchy[i]; if (h != null && h.MustBeSleeping && h.RigidbodySpawner != null && h.RigidbodySpawner.Rigidbody != null) h.WakeUp(); }
        }

        /// The game takes one part away per frame and goes on with its round when nothing is left. Set up again before that round is over, he would lose his new parts as well, and with them every way to move.
        private static bool Bare(Body b, CorpseRagdoll r)
        {
            if (b.BareAt == 0) b.BareAt = Time.frameCount; return Time.frameCount - b.BareAt > r._rigidbodySpawners.Length + 3;
        }
        private static void Again(Body b, CorpseRagdoll r) { b.BareAt = 0; r._velocity = Vector3.zero; r.Start(); Loosen(b); Plugin.Safe("Waking up gently", () => Gently(b, r)); }
        /// His arms and legs may lie half inside each other by now. Set up again they would push each other away, and he jumps.
        private static void Gently(Body b, CorpseRagdoll r)
        {
            b.Quiet = Time.time + 1f; var all = new List<Collider>();
            foreach (RigidbodySpawner s in r._rigidbodySpawners) { if (s == null) continue; if (s.Rigidbody != null) s.Rigidbody.maxDepenetrationVelocity = .8f; foreach (Collider c in s.GetComponents<Collider>()) if (c != null) all.Add(c); }
            for (int i = 0; i < all.Count; i++) for (int k = 0; k < i; k++) Physics.IgnoreCollision(all[i], all[k], true);
        }
        /// A shot moves a dead body, but nobody flies off because of it. Explosions are something else.
        private static void Hush(Body b)
        {
            if (Time.time > b.Quiet || Time.time - b.Blown < 3f || b.Corpse == null || b.Corpse.Ragdoll == null || b.Corpse.Ragdoll._rigidbodySpawners == null) return;
            foreach (RigidbodySpawner s in b.Corpse.Ragdoll._rigidbodySpawners)
            {
                Rigidbody x = s != null ? s.Rigidbody : null; if (x == null || x.isKinematic) continue; Vector3 v = x.velocity; float y = Mathf.Min(v.y, .8f); v.y = 0f; v = Vector3.ClampMagnitude(v, 2.2f); v.y = y; x.velocity = v; x.angularVelocity = Vector3.ClampMagnitude(x.angularVelocity, 8f);
            }
        }
        /// Notes early that he is put away, so the next hit does not have to wait.
        private static void Note(Body b)
        {
            CorpseRagdoll r = b.Corpse != null ? b.Corpse.Ragdoll : null; if (r == null || r._rigidbodySpawners == null) return;
            bool bare = r._isPhysicsDone; if (bare) foreach (RigidbodySpawner s in r._rigidbodySpawners) if (s != null && s.Rigidbody != null) { bare = false; break; }
            if (!bare) b.BareAt = 0; else if (b.BareAt == 0) b.BareAt = Time.frameCount;
        }

        /// The game put him to rest although he is not done. Everything moves again. False when there is nothing left to move.
        internal static bool Revive(Body b, string when)
        {
            CorpseRagdoll r = b.Corpse != null ? b.Corpse.Ragdoll : null; if (r == null || r._rigidbodySpawners == null || b.Saves >= 40 || (b.Finished && Time.time - b.ShotAt > 5f && !b.Tall && !b.Up && !(b.Share != null && b.Share.Pulled))) return false;
            int have = 0, still = 0; foreach (RigidbodySpawner s in r._rigidbodySpawners) { Rigidbody rb = s != null ? s.Rigidbody : null; if (rb == null) continue; have++; if (rb.isKinematic) still++; }
            if (still == 0 && have > 0) { Rouse(b); if (r._isPhysicsDone && b.AwakeUntil < Time.time + 5f) { if (b.AwakeUntil <= 0f) b.AwakeSince = Time.time; b.AwakeUntil = Time.time + 10f; } return true; }
            if (have > 0 && have < r._rigidbodySpawners.Length || have == 0 && !Bare(b, r)) return false; // being put away right now
            b.Saves++; if (Plugin.LogHits.Value && b.Saves < 6) Plugin.Log.LogInfo("Frozen " + when + " (" + (have == 0 ? "put away" : still + " of " + have + " parts") + ", done " + r._isPhysicsDone + ", asked " + Hooks.StillAsked + "x, last: " + Hooks.StillSaid + "), moves on");
            if (have == 0) { Again(b, r); return false; }
            Net.Free(b); foreach (RigidbodySpawner s in r._rigidbodySpawners) { Rigidbody rb = s.Rigidbody; if (!rb.isKinematic) continue; rb.isKinematic = false; rb.collisionDetectionMode = r._collisionDetectionMode; PhysicsExtensions.UpdateController.SupportRigidbody(rb); rb.WakeUp(); }
            b.AwakeSince = Time.time; b.AwakeUntil = Time.time + 10f; return true;
        }

        /// Looks after bodies in the air. If one stopped there anyway it goes on falling.
        private static void Fly(Body b) { if (!b.Up && !b.Standing && b.Saves < 12 && b.Corpse != null && Adrift(b)) Revive(b, "in the air"); }

        internal void Died(Death d) { if (_wounds.TryGetValue(d.Player, out List<Wound> l)) { d.Wounds = l; _wounds.Remove(d.Player); } if (_marks.TryGetValue(d.Player, out List<Hole> k)) { d.Marks = k; _marks.Remove(d.Player); } _deaths.Add(d); }

        internal void Exploded(Vector3 pos, float radius)
        {
            var boom = new Blast { Pos = pos, Radius = radius, Frame = Time.frameCount, Time = Time.time }; if (_blasts.Count < 16) _blasts.Add(boom); if (_recent.Count < 40) _recent.Add(boom);
        }

        // ---------------------------------------------------------------- per frame

        private float _nextWall;
        internal void Tick()
        {
            if (Art.Ready && Time.time >= _nextWall) { _nextWall = Time.time + 3f; Plugin.Safe("Wall blood", () => { bool ready = Blood.Works; }); }
            Plugin.Safe("Who runs how fast", Paces.Tick);
            TickCuts();
            if (Net.On) Plugin.Safe("Bodies of the host", Net.Tick);
            // Everything runs a frame late, when the game and HollywoodFX are done with the body.
            long begun = System.Diagnostics.Stopwatch.GetTimestamp(); bool Full() { return (System.Diagnostics.Stopwatch.GetTimestamp() - begun) * 1000.0 / System.Diagnostics.Stopwatch.Frequency > 4.0; }
            for (int i = _deaths.Count - 1; i >= 0; i--)
            {
                if (Full()) break;
                Death d = _deaths[i];
                if (d.Frame >= Time.frameCount) continue;
                // The host can be quicker than the grenade we see.
                if (Net.On && (d.Type == EDamageType.Explosion || d.Type == EDamageType.Landmine || d.Type == EDamageType.Artillery) && Time.time < d.Until - 1.6f && d.Player != null && !_recent.Any(x => Time.time - x.Time < 3f && Vector3.Distance(x.Pos, d.Player.Transform.position) < 14f)) continue;
                Corpse c = d.Corpse;
                if (c == null && d.Player != null) c = d.Player.Corpse;
                if (c == null && d.Player != null && Time.time < d.Until) continue;
                _deaths.RemoveAt(i);
                if (c != null) Plugin.Safe("Kill effects", () =>
                {
                    int id = Net.IdOf(d.Player); Body b = Register(c, d.Skin); Player by = id != 0 ? d.Player.LastAggressor.As<Player>() : null;
                    string who = d.Player != null ? d.Player.ProfileId : null; if (!string.IsNullOrEmpty(who)) { uint h = 2166136261; foreach (char x in who) h = (h ^ x) * 16777619; h ^= h >> 15; b.Luck = (int)(h & 0x7fffffff); } // his own number: another one every raid, the same one on every PC
                    Shared.Born(b, id, by != null && by.IsYourPlayer, Metres(d)); try { Shared.Dice(id, b.Luck, () => Killed(b, d)); } finally { Shared.Known(b); }
                });
            }
            for (int i = _blasts.Count - 1; i >= 0; i--)
            {
                Blast b = _blasts[i];
                if (b.Frame >= Time.frameCount - 1) continue; // deaths from this blast are handled first
                _blasts.RemoveAt(i);
                Plugin.Safe("Blast on bodies", () => BlastBodies(b));
            }
            for (int i = _soon.Count - 1; i >= 0; i--) if (Time.time >= _soon[i].At) { Action a = _soon[i].Do; _soon.RemoveAt(i); Plugin.Safe("Blown open", a); }
            while (_heavy.Count > 0 && !Full()) Plugin.Safe("Blast on a body", _heavy.Dequeue());
            for (int i = _pushes.Count - 1; i >= 0; i--)
            {
                Push p = _pushes[i];
                bool done = true;
                Plugin.Safe("Body push", () => done = TryPush(p));
                if (done || Time.time > p.Until) _pushes.RemoveAt(i);
            }
            foreach (Body b in _bodies.Values) if ((Time.time < b.FastUntil || b.WantHelmet) && Time.time >= b.NextLook) { b.NextLook = Time.time + (_bodies.Count > 3 ? .07f : .03f); Plugin.Safe("Keep hidden", () => Refresh(b)); }
            Plugin.Safe("Painting gore", Gore.Tick);
            Plugin.Safe("Blood", TickBlood); Plugin.Safe("Strands of blood", Strand.Draw);
            Plugin.Safe("Voices", TickVoices);
            if (Time.time >= _nextSweep) { _nextSweep = Time.time + .2f; Plugin.Safe("Cleanup", Sweep); }
            Plugin.Safe("Looking after a body", SweepNext);
        }

        private Body Register(Corpse c, PlayerBody skin)
        {
            int id = c.GetInstanceID();
            if (_bodies.TryGetValue(id, out Body b)) return b;
            b = new Body { Corpse = c, Root = c.transform, Skin = skin };
            if (b.Skin != null && b.Skin.SkeletonRootJoint != null)
                foreach (Transform t in b.Skin.SkeletonRootJoint.Bones.Values)
                    if (t != null && !b.Bones.ContainsKey(t.name)) b.Bones.Add(t.name, t);
            _bodies.Add(id, b);
            return b;
        }

        // ---------------------------------------------------------------- what happens when

        private void Killed(Body b, Death d)
        {
            b.Own = true; b.Limp = b.CalmSince = Time.time;
            bool blast = d.Type == EDamageType.Explosion || d.Type == EDamageType.Landmine || d.Type == EDamageType.Artillery || d.Type == EDamageType.ThermobaricExplosion;
            bool shot = d.Type == EDamageType.Bullet || d.Type == EDamageType.Sniper || d.Type == EDamageType.Btr;
            Limb? limb = ToLimb(d.Part);

            if (Plugin.Helmets.Value && shot && d.Part == EBodyPart.Head && Roll(Plugin.HelmetChance.Value / 100f))
                WantHelmet(b, d.Dir);

            Transform hit = Bone(b, BoneOf(d.Part));
            if (d.Guess) d.Point = hit.position - d.Dir * .1f + UnityEngine.Random.insideUnitSphere * .04f;
            // What comes off is decided in one place. When that is not here, we hear of it in a moment.
            if (Shared.May(b)) KillGore(b, d, blast, shot, limb); else b.Share.Later = () => Plugin.Safe("Kill effects", () => KillGore(b, d, blast, shot, limb));
            if (d.Marks != null) Plugin.Safe("Bullet holes", () => { foreach (Hole h in d.Marks) if (Time.time - h.Time < 25f) AddHole(b, h); });
            if (shot && d.Guess && (d.Marks == null || d.Marks.Count == 0) && d.Part != EBodyPart.Head) Plugin.Safe("Bullet holes", () => AddHole(b, Posed(b, MakeHole(n => b.Bones.TryGetValue(n, out Transform t) ? t : null, d.Point, d.Dir, Round.Of(d.Ammo).Felt), d.Point, d.Dir)));
            // The pool does not need to know where the bullet went in, or that you are close: you may walk up to him later.
            if (Art.Ready && _leaks.Count < 40 && (shot || blast || d.Type == EDamageType.GrenadeFragment || d.Type == EDamageType.HeavyBleeding || d.Type == EDamageType.LightBleeding || d.Type == EDamageType.Melee))
                { b.Metres = b.Drained = Metres(d); b.Wound = hit; _leaks.Add(new Leak { Body = b, Bone = hit, Next = Time.time + .3f, Until = Time.time + 60f, Metres = b.Metres }); }
            if (shot && Art.Ready && !TooFar(d.Point)) Plugin.Safe("Blood behind the hit", () =>
            {
                Blood.Burst(d.Point + d.Dir.normalized * .12f, d.Dir, Round.Of(d.Ammo).Felt, d.Part == EBodyPart.Head);
            });
            if (Plugin.Falling.Value) Shared.Roll(b.Share != null ? b.Share.Id * 7919 + 18 : 0, () => Plugin.Safe("Fall", () => StartFall(b, d, blast, shot)));
        }

        private void KillGore(Body b, Death d, bool blast, bool shot, Limb? limb)
        {
            if (!Plugin.Dismember.Value || !Art.Ready) return;
            Vector3 center = b.Root.position + Vector3.up;
            if (!blast && d.Type == EDamageType.GrenadeFragment)
            {
                blast = Near(b, 2.6f) != null;
                if (!blast && limb.HasValue && Roll(.2f * Plugin.BlastMult.Value)) TakeOff(b, limb.Value, d.Dir, 3f, false, 1f);
            }
            if (blast)
            {
                Vector3 from = center - (d.Dir.sqrMagnitude > .01f ? d.Dir.normalized : Vector3.up);
                Blast did = Near(b, 10f); if (did != null) from = did.Pos; else if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Killed by an explosion, but where it was is not known");
                BlowApart(b, from, 1f, d.Type == EDamageType.Landmine); Plugin.Safe("Blown open", () => BlowOpen(b, from, d.Type == EDamageType.Landmine ? 1.4f : 1f));
            }
            else if (shot)
            {
                if (d.Part == EBodyPart.Head && Hit(b, Limb.Head, d.Caliber, d.Ammo, d.Point, 1f, "on the kill")) TakeOff(b, Limb.Head, d.Dir, 4f, false, Round.Of(d.Ammo).Felt);
                if (d.Wounds != null)
                    foreach (Wound w in d.Wounds)
                    {
                        // A single hit below the knee is enough to split there.
                        Limb? l = ToLimb(w.Part); bool arm = l == Limb.LeftArm || l == Limb.RightArm, lowHit = arm ? w.Low : d.Wounds.Any(o => o.Part == w.Part && o.Low);
                        if (l == null || b.Cut.Contains(l.Value) || Time.time - w.Time > WoundTime + .5f) continue;
                        if (Hit(b, l.Value, w.Caliber, w.Ammo, w.At, arm && lowHit ? Thin : 1f, lowHit && arm ? "at the wrist before death" : "before death")) TakeOff(b, l.Value, w.Dir, 4f, lowHit, Round.Of(w.Ammo).Felt);
                    }
                // A really heavy round near the shoulder takes the arm along.
                Round round = Round.Of(d.Ammo);
                if (d.Part == EBodyPart.Chest && round.Felt > 1.45f)
                    foreach (Limb arm in new[] { Limb.LeftArm, Limb.RightArm })
                    {
                        if (b.Cut.Contains(arm) || !b.Bones.TryGetValue(arm == Limb.LeftArm ? "Base HumanLUpperarm" : "Base HumanRUpperarm", out Transform shoulder) || shoulder == null) continue;
                        if (Vector3.Distance(shoulder.position, d.Point) < .24f && Roll(Mathf.Min(.6f, .13f * round.Felt * round.Soft) * Plugin.LimbMult.Value * Plugin.BulletMult.Value)) Off(b, arm, d.Dir, 5f);
                    }
            }
        }

        internal void Shot(Shot s, Collider hit, Corpse c)
        {
            if (!_bodies.TryGetValue(c.GetInstanceID(), out Body b)) { PlayerBody skin = c.PlayerBody; if (skin == null || skin.SkeletonRootJoint == null) { if (Plugin.LogHits.Value) Plugin.Log.LogInfo("A body without a skeleton: " + c.name); return; } b = Register(c, skin); if (Plugin.LogHits.Value) Plugin.Log.LogInfo("A body that was not known yet"); }
            b.Shots++; b.ShotAt = Time.time; b.Asked = false; if (b.Crawls && !b.Up) b.Quiet = Mathf.Max(b.Quiet, Time.time + .7f);
            bool mine = s.Player != null && s.Player.iPlayer != null && s.Player.iPlayer.IsYourPlayer; if (b.Share != null) Shared.Hit(b, mine, s.Player != null);
            Round round = Round.Of(s.Ammo != null ? (string)s.Ammo.TemplateId : null);
            foreach (Fall f in _falls) if (f.Body == b) f.Hit(s.Direction.normalized, s.HitPoint, round.FeltHit);
            var where = s.HittedBallisticCollider.As<BodyPartCollider>();
            foreach (IDying v in _dying) if (v.Body == b) { if (where != null && where.BodyPartType == EBodyPart.Head) v.Silence(); else v.Hurt(round.FeltHit); }
            if (Plugin.Reactions.Value && !HollywoodPushes())
                _pushes.Add(new Push { Body = b, Point = s.HitPoint, Force = s.Direction.normalized * (b.Up || b.Standing || b.Tall ? 40f : 9f * Mathf.Clamp(round.Felt, .6f, 2.5f)), Bone = Spawner(hit), Until = Time.time + 1f });

            if (where == null || where.BodyPartType != EBodyPart.Head) Plugin.Safe("Bullet holes", () => AddHole(b, Posed(b, MakeHole(n => b.Bones.TryGetValue(n, out Transform t) ? t : null, s.HitPoint, s.Direction, round.Felt), s.HitPoint, s.Direction)));
            if (Art.Ready && !TooFar(s.HitPoint)) Plugin.Safe("Blood behind the hit", () => Blood.Burst(s.HitPoint + s.Direction.normalized * .12f, s.Direction, round.Felt * .85f, where != null && where.BodyPartType == EBodyPart.Head));
            if (!Plugin.Dismember.Value || !Plugin.DismemberDead.Value || !Art.Ready) return;
            var part = s.HittedBallisticCollider.As<BodyPartCollider>();
            var ammo = s.Ammo.As<Ammo>();
            Limb? limb = (part != null ? ToLimb(part.BodyPartType) : null) ?? LimbOf(hit.transform, b.Root);
            if (limb == null || ammo == null || b.Cut.Contains(limb.Value) || !Shared.May(b) || (Shared.On && b.Share == null && !mine)) return;
            bool arm = limb == Limb.LeftArm || limb == Limb.RightArm, low = arm ? b.Bones.TryGetValue(CutBone[limb == Limb.LeftArm ? Limb.LeftHand : Limb.RightHand], out Transform palm) && Hooks.Wrist(palm, s.HitPoint) : Hooks.Below(hit, part, null, s.HitPoint);
            if (Hit(b, limb.Value, ammo.Caliber, ammo.TemplateId, s.HitPoint, arm && low ? .7f * Thin : .7f, arm && low ? "at the wrist of the body" : "on the body")) TakeOff(b, limb.Value, s.Direction, 4f, low, round.Felt, true);
        }

        private readonly Queue<Action> _heavy = new Queue<Action>();
        private void BlastBodies(Blast x)
        {
            foreach (Body b in _bodies.Values)
            {
                if (b.Corpse == null) continue;
                Vector3 center = Bone(b, "Base HumanPelvis").position;
                float dist = Vector3.Distance(center, x.Pos);
                if (dist > x.Radius || Physics.Linecast(x.Pos + Vector3.up * .2f, center + Vector3.up * .15f, LayersMaskController.HighPolyWithTerrainMask)) continue;
                _falls.RemoveAll(f => f.Body == b); b.Up = false; if (b.Standing) { b.Standing = false; b.HeldUntil = Time.time + 8f; }
                foreach (IDying v in _dying) if (v.Body == b) v.Silence();
                if (Plugin.Reactions.Value) _pushes.Add(new Push { Body = b, Blast = x, Until = Time.time + 1f });
                if (Plugin.Dismember.Value && Plugin.DismemberDead.Value && Art.Ready && dist < 5f) { Body it = b; float far = dist; if (_heavy.Count < 60) _heavy.Enqueue(() => { if (it.Corpse == null || it.Root == null || it.BlownFrom == x.Pos) return; if (far < 2.5f && it.Cut.Count == 0) BlowApart(it, x.Pos, .6f, false); Plugin.Safe("Blown open", () => BlowOpen(it, x.Pos, .9f)); }); }
            }
        }

        private void BlowApart(Body b, Vector3 from, float scale, bool mine)
        {
            foreach (Limb l in new[] { Limb.LeftLeg, Limb.RightLeg, Limb.LeftArm, Limb.RightArm, Limb.Head })
            {
                bool leg = l == Limb.LeftLeg || l == Limb.RightLeg;
                float chance = l == Limb.Head ? (mine ? 0f : .12f) : leg ? (mine ? .75f : .35f) : .3f;
                Transform t = Bone(b, CutBone[l]); chance *= Mathf.Lerp(2.3f, .8f, Mathf.Clamp01((Vector3.Distance(t.position, from) - .4f) / 2.2f)); // right next to it, hardly anything stays on
                if (!Roll(chance * scale * Plugin.BlastMult.Value)) continue;
                TakeOff(b, l, (t.position - from).normalized + Vector3.up * .5f, 6f, !leg && l != Limb.Head && Roll(.4f), mine ? 3f : 1.7f);
            }
        }

        private static float BulletChance(string caliber, Vector3 at, bool armOrLeg)
        {
            // The game leaves out the "Caliber" its own database uses.
            if (!string.IsNullOrEmpty(caliber) && !caliber.StartsWith("Caliber")) caliber = "Caliber" + caliber;
            if (string.IsNullOrEmpty(caliber) || !Chances.TryGetValue(caliber, out float c)) c = OtherCaliber;
            // Pellets spread and slow down: point blank is brutal, long range is not.
            if (caliber == "Caliber12g" || caliber == "Caliber20g")
            {
                Camera cam = Camera.main;
                if (cam != null) c *= Mathf.Lerp(1f, .25f, Mathf.InverseLerp(12f, 40f, Vector3.Distance(cam.transform.position, at)));
            }
            // A burst puts many bullets in a leg, so what is fair for a head is far too much there. Shotguns and .50 keep nearly all of it.
            if (armOrLeg) c *= (caliber == "Caliber12g" || caliber == "Caliber20g" ? .85f : c) * Plugin.LimbMult.Value;
            return c * Plugin.BulletMult.Value;
        }

        private static string Spawner(Collider c) { var s = c.GetComponentInParent<RigidbodySpawner>(); return s != null ? s.name : c.name; }

        private static bool Roll(float chance) { return UnityEngine.Random.value < chance; }

        /// For hits on gear: the limb by the bone it hangs on.
        private static Limb? LimbOf(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
            {
                string n = t.name;
                if (n.StartsWith("Base HumanHead")) return Limb.Head;
                if (n.StartsWith("Base HumanLPalm") || n.StartsWith("Base HumanLForearm") || n.StartsWith("Base HumanLUpperarm")) return Limb.LeftArm;
                if (n.StartsWith("Base HumanRPalm") || n.StartsWith("Base HumanRForearm") || n.StartsWith("Base HumanRUpperarm")) return Limb.RightArm;
                if (n.StartsWith("Base HumanLThigh")) return Limb.LeftLeg;
                if (n.StartsWith("Base HumanRThigh")) return Limb.RightLeg;
            }
            return null;
        }

        private static Limb? ToLimb(EBodyPart p)
        {
            switch (p)
            {
                case EBodyPart.Head: return Limb.Head;
                case EBodyPart.LeftArm: return Limb.LeftArm;
                case EBodyPart.RightArm: return Limb.RightArm;
                case EBodyPart.LeftLeg: return Limb.LeftLeg;
                case EBodyPart.RightLeg: return Limb.RightLeg;
                default: return null;
            }
        }

        /// How wide his pool gets. Belly, chest and thigh bleed most, a heavy round and more holes add to it.
        private static float Metres(Death d)
        {
            float w = d.Part == EBodyPart.Stomach ? 1.3f : d.Part == EBodyPart.Chest ? 1.25f : d.Part == EBodyPart.LeftLeg || d.Part == EBodyPart.RightLeg ? 1.15f : d.Part == EBodyPart.Head ? 1.05f : d.Part == EBodyPart.LeftArm || d.Part == EBodyPart.RightArm ? .8f : 1f;
            w *= Mathf.Lerp(.75f, 1.25f, Round.Of(d.Ammo).Felt / 2f) * (1f + .06f * Mathf.Min(4, d.Marks != null ? Mathf.Max(0, d.Marks.Count - 1) : 0));
            return Mathf.Clamp(w * UnityEngine.Random.Range(.88f, 1.12f), .6f, 1.5f);
        }

        private static string BoneOf(EBodyPart p)
        {
            switch (p)
            {
                case EBodyPart.Head: return "Base HumanHead"; case EBodyPart.Chest: return "Base HumanSpine3"; case EBodyPart.Stomach: return "Base HumanSpine1";
                case EBodyPart.LeftArm: return "Base HumanLUpperarm"; case EBodyPart.RightArm: return "Base HumanRUpperarm";
                case EBodyPart.LeftLeg: return "Base HumanLThigh1"; case EBodyPart.RightLeg: return "Base HumanRThigh1"; default: return "Base HumanPelvis";
            }
        }

        private static Transform Bone(Body b, string name)
        {
            return b.Bones.TryGetValue(name, out Transform t) && t != null ? t : b.Root;
        }

        // ---------------------------------------------------------------- falling

        private readonly List<Fall> _falls = new List<Fall>();
        private readonly List<IDying> _dying = new List<IDying>();

        private void TickVoices()
        {
            for (int i = _dying.Count - 1; i >= 0; i--)
            {
                IDying v = _dying[i];
                bool on = false;
                Plugin.Safe("Dying sounds", () => on = v.Tick(_falls.Any(f => f.Body == v.Body)));
                if (!on) { v.Dispose(); _dying.RemoveAt(i); }
            }
        }

        private void StartFall(Body b, Death d, bool blast, bool shot)
        {
            if (blast || b.Corpse == null || b.Corpse.Ragdoll == null || b.Corpse.Ragdoll._isPhysicsDone) return;
            bool left = b.Cut.Contains(Limb.LeftLeg) || b.Cut.Contains(Limb.LeftShin), right = b.Cut.Contains(Limb.RightLeg) || b.Cut.Contains(Limb.RightShin);
            Fall.Style style; string bad = null;
            if ((shot && d.Part == EBodyPart.Head) || b.Cut.Contains(Limb.Head) || (left && right)) style = Fall.Style.Drop;
            else if (left || right || d.Part == EBodyPart.LeftLeg || d.Part == EBodyPart.RightLeg)
            {
                style = Fall.Style.Leg;
                bad = left || (!right && d.Part == EBodyPart.LeftLeg) ? "L" : "R";
            }
            else style = Roll((b.Corpse.Ragdoll._velocity.magnitude > .6f ? Plugin.WalkChance.Value : Plugin.StumbleChance.Value) / 100f) ? Fall.Style.Stagger : Fall.Style.Crumple;

            bool murphy = Plugin.Murphy.Value && shot && !left && !right;
            if (murphy) { style = Fall.Style.Stagger; bad = null; }

            Struggle struggle = null;
            if (style != Fall.Style.Drop && d.Part != EBodyPart.Head && !b.Cut.Contains(Limb.Head))
            {
                Plugin.Safe("Reading the body", () => struggle = new Struggle(b, d));
                if (struggle != null && _dying.Count < 6) Plugin.Safe("Dying sounds", () => _dying.Add(Plugin.OldSounds.Value ? new OldDying(b, d, struggle) : new Dying(b, d, struggle)));
            }

            var f = new Fall(b, style, bad, d, struggle, murphy);
            if (!f.Ready) { if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Fall: limp, " + f.Why); return; }
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Fall: " + style + (bad != null ? " on leg " + bad : "") + f.ArmsText + ", was moving " + f.Speed.ToString("0.0") + " m/s" + (f.Extra > 0 ? ", " + f.Extra + " extra steps" : ""));
            if (style != Fall.Style.Drop && _falls.Count < 6) { _falls.Add(f); b.Up = true; b.Standing = f.Murphy; b.HeldUntil = f.Murphy ? float.MaxValue : 0f; }
        }

        internal void FixedTick()
        {
            Plugin.Safe("Strands of blood", () => Strand.Fixed(Time.fixedDeltaTime));
            float limp = Time.time - 12f; foreach (Body b in _bodies.Values) if (b.Own && b.Limp > limp) { Muscle.Off = b.Share != null && b.Share.Theirs; Plugin.Safe("Going down", () => Sink(b)); Muscle.Off = false; }
            foreach (Body b in _bodies.Values) if (b.Guts.Count > 0) Plugin.Safe("Guts", () => { foreach (Gut g in b.Guts) g.Step(); });
        }

        /// Everything that pushes a body around, once for every step of the game's physics.
        internal void Forces(float dt)
        {
            Plugin.Safe("Sinking down", Struggle.Sink); foreach (Body b in _bodies.Values) if (b.Quiet > 0f && Time.time < b.Quiet) Plugin.Safe("Quiet", () => Hush(b));
            foreach (IDying v in _dying) { Muscle.Off = v.Body.Share != null && v.Body.Share.Theirs; Plugin.Safe("Struggle", () => v.Fixed(dt)); Muscle.Off = false; }
            Balance(dt);
        }

        private void Balance(float dt)
        {
            for (int i = _falls.Count - 1; i >= 0; i--)
            {
                bool on = false;
                Fall f = _falls[i];
                Muscle.Off = f.Body.Share != null && f.Body.Share.Theirs; Plugin.Safe("Balance", () => on = f.Step(dt)); Muscle.Off = false;
                if (on) continue;
                f.Done(); f.Body.Up = false; f.Body.Limp = f.Body.CalmSince = Time.time; f.Body.Tip = Vector3.zero; Rouse(f.Body); if (!f.Murphy) f.Body.HeldUntil = Mathf.Max(f.Body.HeldUntil, Time.time + 6f);
                if (f.Murphy) { f.Body.Standing = false; f.Body.HeldUntil = Time.time + 8f; }
                if (Plugin.LogHits.Value && f.Steps > 0) Plugin.Log.LogInfo("Stagger over after " + f.Steps + " steps" + f.Ended + (f.Stopped != "" ? ", " + f.Stopped : ""));
                _falls.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- dismemberment

        /// Decides how much goes. Legs nearly always split at the knee, heads mostly lose only a part.
        private void TakeOff(Body b, Limb limb, Vector3 dir, float speed, bool low, float power, bool dead = false)
        {
            if (b.Corpse == null || b.Cut.Contains(limb) || !Shared.May(b)) return;
            if (limb == Limb.LeftLeg || limb == Limb.RightLeg)
            {
                if (Plugin.Murphy.Value && (b.Standing || (!dead && speed < 5f))) return; // he needs those
                Limb shin = limb == Limb.LeftLeg ? Limb.LeftShin : Limb.RightShin;
                // One decision per leg and burst. Otherwise every pellet gets its own try and the whole leg always goes in the end.
                if (b.LegAt.TryGetValue(limb, out float last) && Time.time - last < .7f) return;
                b.LegAt[limb] = Time.time;
                bool whole = !low && Roll(Plugin.WholeLeg.Value / 100f * (power > 2.2f ? 2f : 1f));
                if (Plugin.LogHits.Value) Plugin.Log.LogInfo(limb + ": " + (low ? "hit below the knee" : "hit above the knee") + ", takes " + (whole ? "the whole leg" : b.Cut.Contains(shin) ? "nothing more" : "it off at the knee"));
                if (!whole) { if (!b.Cut.Contains(shin)) Off(b, shin, dir, speed); return; }
            }
            if (limb == Limb.LeftArm || limb == Limb.RightArm)
            {
                Limb hand = limb == Limb.LeftArm ? Limb.LeftHand : Limb.RightHand;
                // One decision for a burst here too: first the hand, and not the rest of the arm with the next pellet.
                if (b.LegAt.TryGetValue(limb, out float last) && Time.time - last < .7f) return;
                b.LegAt[limb] = Time.time; bool wrist = low && !b.Cut.Contains(hand) && !(power > 2.2f && Roll(.5f));
                if (Plugin.LogHits.Value) Plugin.Log.LogInfo(limb + ": " + (low ? "hit at the wrist" : "hit above the wrist") + ", takes it off at the " + (wrist ? "wrist" : "elbow"));
                if (wrist) { Off(b, hand, dir, speed); return; }
            }
            if (limb == Limb.Head)
            {
                // All pellets of one shot count as one.
                if (Time.time - b.HeadAt < .4f) return;
                b.HeadAt = Time.time;
                // A dead body goes in stages: a piece, then half of it, then the rest. Only really heavy rounds skip that. On the kill the slider decides.
                bool part = dead || b.HeadStage > 0 ? b.HeadStage < 2 && power < HeavyRound : Roll(Plugin.HalfHead.Value / 100f * (1f - .7f * Mathf.Clamp01((power - 1.2f) / 1.2f)));
                if (part)
                {
                    bool done = false;
                    Shared.Same(b, seed => Plugin.Safe("Half head", () => done = OpenHead(b, dir, power)), seed => { if (done) Shared.Tell(b, Shared.HalfHead, dir, power, seed); });
                    if (done) { b.HeadStage++; return; }
                }
                b.HeadStage = 3;
            }
            Off(b, limb, dir, speed);
        }

        /// It comes off here, and for everybody else.
        private void Off(Body b, Limb limb, Vector3 dir, float speed)
        {
            bool had = b.Cut.Contains(limb); Shared.Same(b, seed => Sever(b, limb, dir, speed), seed => { if (!had && b.Cut.Contains(limb)) Shared.Tell(b, (int)limb, dir, speed, seed); });
        }

        /// Somebody else decided it.
        internal void Told(Body b, int what, Vector3 dir, float power, int seed)
        {
            if (b.Corpse == null || b.Root == null || !Plugin.Dismember.Value || !Art.Ready) return;
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Body " + b.Share.Id + ", told by another player: " + (what == Shared.HalfHead ? "half head" : what == Shared.InTwo ? "torn in half" : ((Limb)what).ToString()) + " off");
            if (what == Shared.InTwo) { if (b.Half == null && Plugin.Halves.Value) { b.Half = new Half { From = dir, Power = power, Until = Time.time + 12f }; ReadAll(b); Show(b); } return; }
            if (what == Shared.HalfHead || what == (int)Limb.Head) { b.HeadAt = Time.time; foreach (IDying v in _dying) if (v.Body == b) v.Silence(); }
            if (what == Shared.HalfHead) { if (b.Cut.Contains(Limb.Head)) return; bool done = false; Shared.Roll(seed, () => Plugin.Safe("Half head", () => done = OpenHead(b, dir, power))); if (done) { b.HeadStage++; return; } what = (int)Limb.Head; power = 4f; }
            if (what < 0 || what > (int)Limb.RightHand) return; if (what == (int)Limb.Head) b.HeadStage = 3; Shared.Roll(seed, () => Sever(b, (Limb)what, dir, power));
        }

        private const float HeavyRound = 2f; // .338, .50, 23 mm
        private static readonly Vector3 HeadMiddle = new Vector3(-.0738f, .0258f, 0f), HeadUp = Vector3.left, HeadFront = Vector3.up; // the way the head bone points

        /// Takes a piece out of the bot's own head, on the side where the bullet leaves.
        private bool OpenHead(Body b, Vector3 dir, float power)
        {
            if (!b.Bones.TryGetValue(CutBone[Limb.Head], out Transform bone) || bone == null) return false;
            SkinnedMeshRenderer[] skins = b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Art.CheckShaders(skins);
            var gone = new HashSet<string>(bone.GetComponentsInChildren<Transform>(true).Select(t => t.name));
            TrackAll(b, skins, gone);
            HashSet<SkinnedMeshRenderer> heads = Heads(b);
            if (!heads.Any(s => { Tailored t = b.Tailor.Find(s.sharedMesh); return t != null && !t.Dead; })) { Plugin.Log.LogInfo("This head can not be cut, taking all of it."); return false; }

            Vector3 way = dir.sqrMagnitude > .01f ? bone.InverseTransformDirection(dir.normalized) : HeadUp;
            Vector3 y = (way * .75f + HeadUp * .8f + UnityEngine.Random.insideUnitSphere * .3f).normalized;
            float up = Vector3.Dot(y, HeadUp);
            if (up < .3f) y = (y + HeadUp * (.35f - up)).normalized;
            float off = Mathf.Lerp(.046f, .022f, Mathf.Clamp01((power - .5f) / 1.8f)) + UnityEngine.Random.Range(-.006f, .006f) + .02f * Mathf.Max(0f, Vector3.Dot(y, HeadFront));
            Prep prep = b.Open != null ? (b.Next != null && b.Next.S.Chunk ? b.Next : null) : HeadShop.Best(b.Tailor.HeadMeshes, y);
            bool taken = false;
            if (prep != null) { prep.S.Gone = gone; prep.S.Able = gone; prep.S.Dir = dir; taken = b.Tailor.Take(prep); }
            Break cut = taken ? prep.S.Body : b.Open != null ? b.Open.Body.Deeper(UnityEngine.Random.Range(.030f, .038f)) : new Break(UnityEngine.Random.Range(1, 1000000), HeadMiddle, y, Mathf.Abs(Vector3.Dot(y, HeadFront)) > .9f ? HeadUp : HeadFront, off, .0052f, .017f);
            y = cut.Y; off = cut.Off;
            Grimace face = taken ? null : b.Open != null ? b.Open.Face : !Plugin.Faces.Value ? null : new Grimace(UnityEngine.Random.Range(1, 1000000), y);
            if (taken) b.Open = prep.S;
            else b.Open = new Slice { Face = face, First = b.Open == null, Limb = Limb.Head, Chunk = true, CutBone = bone.name, Holder = "Base HumanNeck", Gone = gone, Able = gone, Body = cut, Dir = dir };
            if (!taken) b.Tailor.Slices.Add(b.Open);

            var wound = new GameObject("OpusFX wound");
            wound.transform.SetParent(bone, false);
            wound.transform.localPosition = HeadMiddle + y * (off - .01f); wound.transform.localRotation = Quaternion.FromToRotation(Vector3.up, y);
            b.Extras.Add(wound); b.Stumps[Limb.Head] = wound.transform;
            WantHelmet(b, dir); KeepHidden(b); HideOnWound(b);
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Half head, stage " + (b.HeadStage + 1) + ", power " + power.ToString("0.0") + (taken ? ", was ready" : ", has to be cut first"));
            if (Plugin.Stumps.Value) Plugin.Safe("Stump blood", () => StartBleeding(b, Limb.Head, bone, dir));
            if (taken) Plugin.Safe("Putting on the cut", () => PutOn(b));
            return true;
        }

        /// The pieces are ready: now the head may go. Until then it stays, or it would just blink out of existence.
        private static void FinishHead(Body b)
        {
            b.HeadLate = 0f;
            if (b.Stumps.TryGetValue(Limb.Head, out Transform stump) && stump != null) { var m = stump.GetComponent<MeshRenderer>(); if (m != null) m.enabled = true; }
            if (b.Folds.TryGetValue(Limb.Head, out GameObject fold) && fold != null && b.Bones.TryGetValue(CutBone[Limb.Head], out Transform bone) && bone != null) Fold(b, bone, fold.transform, b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true));
        }

        private void ThrowShards(Body b, Slice s)
        {
            List<Shard> all = s.Shards; s.Shards = null;
            if (all == null || Plugin.MaxPieces.Value <= 0 || !b.Bones.TryGetValue(CutBone[Limb.Head], out Transform bone) || bone == null) return;
            SkinnedMeshRenderer like = Heads(b).FirstOrDefault(h => h != null && h.sharedMaterial != null);
            Vector3 dir = s.Dir.sqrMagnitude > .01f ? s.Dir.normalized : Vector3.up, centre = Vector3.zero; foreach (Shard x in all) centre += x.Middle; centre /= all.Count;
            int turn = 0; Vector3 was = bone.position; Quaternion wasTurned = bone.rotation;
            foreach (Shard one in all.OrderByDescending(q => q.Skin != null ? q.Skin.V.Count : 0))
            {
                Shard x = one;
                Action make = () =>
                {
                var go = new GameObject("OpusFX shard") { layer = LayersMaskController.ShellsLayer };
                go.transform.SetPositionAndRotation(was + wasTurned * x.Middle, wasTurned);
                var piece = new Piece { Go = go, Bloody = Plugin.Stumps.Value };
                int show = like != null ? like.gameObject.layer : b.Root.gameObject.layer;
                if (x.Skin != null && like != null)
                {
                    Mesh m = x.SkinMesh ?? x.Skin.Build("OpusFX shard"); piece.Baked.Add(m);
                    var skin = new GameObject("skin") { layer = show }; skin.transform.SetParent(go.transform, false);
                    skin.AddComponent<MeshFilter>().sharedMesh = m; var r = skin.AddComponent<MeshRenderer>(); r.sharedMaterials = like.sharedMaterials; r.lightProbeUsage = like.lightProbeUsage; Bridge.SameLayers(like, r);
                }
                Mesh inside = x.InsideMesh ?? x.Inside.Build("OpusFX shard inside"); piece.Baked.Add(inside);
                var meat = new GameObject("inside") { layer = show }; meat.transform.SetParent(go.transform, false); Art.Dress(meat, inside, "head", like);
                var box = go.AddComponent<BoxCollider>(); box.center = inside.bounds.center; box.size = Vector3.Max(inside.bounds.size * .7f, Vector3.one * .02f);
                piece.Center = box.center;
                // Out from the middle and along with the bullet. Small ones fly further.
                float small = Mathf.Clamp01(1f - inside.bounds.size.magnitude / .28f);
                Launch(piece, dir, Mathf.Lerp(1.3f, 3.2f, small), Mathf.Lerp(.9f, .15f, small));
                Vector3 off = wasTurned * (x.Middle - centre); if (off.sqrMagnitude > 1e-6f) piece.Rb.velocity += off.normalized * UnityEngine.Random.Range(.8f, 2.2f);
                piece.Rb.angularVelocity *= Mathf.Lerp(1f, 2f, small);
                };
                // A few per frame, building them all at once would be felt.
                if (x.InsideMesh != null || turn++ < 3) make(); else _later.Enqueue(make);
            }
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Head flew apart into " + all.Count + " pieces");
        }

        // ---------------------------------------------------------------- bullet holes

        private readonly Dictionary<Player, List<Hole>> _marks = new Dictionary<Player, List<Hole>>();
        private static readonly string[] HoleBones = { "Pelvis", "Spine1", "Spine1", "Spine2", "Spine2", "Spine3", "Spine3", "Neck", "LUpperarm", "LForearm1", "RUpperarm", "RForearm1", "LForearm1", "LPalm", "RForearm1", "RPalm", "LThigh1", "LCalf", "RThigh1", "RCalf", "LCalf", "LFoot", "RCalf", "RFoot" };

        /// Which bone is this hit closest to? Seen from there it stays in place, whatever the body does afterwards.
        private static Hole MakeHole(Func<string, Transform> bone, Vector3 at, Vector3 dir, float power)
        {
            float best = .3f; Transform on = null;
            for (int i = 0; i < HoleBones.Length; i += 2)
            {
                Transform a = bone("Base Human" + HoleBones[i]), c = bone("Base Human" + HoleBones[i + 1]);
                if (a == null || c == null) continue;
                Vector3 l = c.position - a.position; float t = Mathf.Clamp01(Vector3.Dot(at - a.position, l) / Mathf.Max(1e-6f, l.sqrMagnitude)), d = (a.position + l * t - at).magnitude * (i < 8 ? .72f : 1f);
                if (d < best) { best = d; on = a; }
            }
            if (on == null || dir.sqrMagnitude < .01f) return null;
            power = Mathf.Clamp(power, .4f, 2.4f);
            return new Hole { Bone = on.name, At = on.InverseTransformPoint(at), Dir = on.InverseTransformDirection(dir.normalized), Power = power, Size = Plugin.HoleSize.Value, Seed = UnityEngine.Random.Range(1, 1000000), Time = Time.time, Through = Roll(Plugin.HoleExit.Value / 100f * Mathf.Clamp(power / .95f, .3f, 1.6f)) };
        }

        /// A hit on somebody who is still alive. Shown when he dies.
        private Pose _livePose; private Player _livePoseOf;
        private static Hole Posed(Body b, Hole h, Vector3 at, Vector3 way)
        {
            if (h == null) return null; if (b.Pose == null || b.Pose.Frame != Time.frameCount) b.Pose = Pose.Of(b.Bones); h.Pose = b.Pose; h.World = at; h.Way = way; return h;
        }

        internal void MarkHit(Player p, Vector3 at, Vector3 dir, string ammo)
        {
            if (!Plugin.Holes.Value || p.PlayerBody == null || p.PlayerBody.SkeletonRootJoint == null) return;
            var bones = p.PlayerBody.SkeletonRootJoint.Bones.Values;
            Hole h = MakeHole(n => bones.FirstOrDefault(t => t != null && t.name == n), at, dir, Round.Of(ammo).Felt);
            if (h == null) return;
            if (_livePose == null || _livePoseOf != p || _livePose.Frame != Time.frameCount) { _livePose = Pose.Of(bones.Where(t => t != null).Select(t => new KeyValuePair<string, Transform>(t.name, t))); _livePoseOf = p; }
            h.Pose = _livePose; h.World = at; h.Way = dir;
            if (!_marks.TryGetValue(p, out List<Hole> l)) _marks[p] = l = new List<Hole>();
            l.Add(h); if (l.Count > 14) l.RemoveAt(0);
        }

        private void AddHole(Body b, Hole h, bool opens = true)
        {
            if (h == null) b.NoBone++;
            if (h == null || !Plugin.Holes.Value || !Art.Ready || TooFar(b.Root.position)) return;
            if (!b.Bones.TryGetValue(h.Bone, out Transform bone) || bone == null) return;
            foreach (Limb l in b.Cut) if (b.Bones.TryGetValue(CutBone[l], out Transform cut) && cut != null && bone.IsChildOf(cut)) return;
            if (b.HoleCount++ == 0)
            {
                b.ToRead.AddRange(Dressed(b).Where(s => s.sharedMesh != null && s.GetComponentInParent<WeaponPrefab>() == null)); b.Tailor.Reading = b.ToRead.Count > 0;
                Art.CheckShaders(b.ToRead);
            }
            bool inside = false;
            if (opens && Plugin.OpenUp.Value && Array.IndexOf(Art.Trunk, h.Bone) >= 0) Plugin.Safe("Opening the body", () => inside = Open(b, h, bone));
            if (inside) return;
            // Right next to one that is there already: nobody would see another one.
            foreach (Hole o in b.Seen) if (o.Bone == h.Bone && Vector3.Dot(o.Dir, h.Dir) > .8f && Vector3.ProjectOnPlane(o.At - h.At, h.Dir.normalized).sqrMagnitude < .00012f) return;
            if (b.Tailor.Holes.Count >= 90) return;
            if (b.Seen.Count >= 320)
            {
                // More holes than cloth. From here on every hit tears an opening that is there already further open.
                b.Beyond++; if (b.Cavities.Count > 0 && Array.IndexOf(Art.Trunk, h.Bone) >= 0) { Cavity c = b.Cavities[b.Beyond % b.Cavities.Count]; Grow(b, c, bone.TransformPoint(h.At), bone.TransformDirection(h.Dir).normalized, h.Power); } return;
            }
            b.Seen.Add(h); b.Tailor.Holes.Add(h); Plugin.Safe("Gore of a hit", () => Gore.Hit(h, b));
        }

        /// The small holes that were there before the big one: their meat would float in the opening.
        private static void Tidy(Body b, Hole h, Transform bone, float wide)
        {
            Vector3 at = bone.TransformPoint(h.At), dir = bone.TransformDirection(h.Dir).normalized;
            foreach (GameObject g in b.Channels)
            {
                MeshFilter f = g != null ? g.GetComponent<MeshFilter>() : null;
                if (f == null || f.sharedMesh == null || b.Cavities.Any(c => c.Edge.Contains(g))) continue;
                Vector3 l = g.transform.TransformPoint(f.sharedMesh.bounds.center) - at; float deep = Vector3.Dot(l, dir);
                if (deep < .1f && (l - dir * deep).magnitude < wide * h.Size * 1.05f + .012f) UnityEngine.Object.Destroy(g);
            }
        }

        private static void Back(Body b, Flat f, SkinnedMeshRenderer like)
        {
            var go = new GameObject("OpusFX in_back") { layer = like != null ? like.gameObject.layer : b.Root.gameObject.layer };
            go.transform.SetParent(b.Bones[Art.Trunk[2]], false); b.Extras.Add(go); if (b.Half != null) { UnityEngine.Object.Destroy(go); return; } // both ends are closed already
            var s = go.AddComponent<SkinnedMeshRenderer>(); Mesh m = b.Tailor.Mine(f.Build("OpusFX in_back"));
            s.bones = f.Bones.Select(n => b.Bones.TryGetValue(n, out Transform t) && t != null ? t : b.Bones[Art.Trunk[2]]).ToArray(); s.rootBone = b.Bones[Art.Trunk[2]]; s.sharedMesh = m;
            s.sharedMaterials = Enumerable.Repeat(Art.Flesh["in_meat"], Mathf.Max(1, m.subMeshCount)).ToArray(); s.localBounds = new Bounds(Vector3.zero, Vector3.one * 1.2f); s.shadowCastingMode = ShadowCastingMode.Off;
            if (like != null) { s.lightProbeUsage = like.lightProbeUsage; s.reflectionProbeUsage = like.reflectionProbeUsage; Bridge.SameLayers(like, s); }
        }

        // ---------------------------------------------------------------- explosions

        /// The closer, the worse: torn in half, or chest and belly blown open, and splinters everywhere.
        private readonly List<(float At, Action Do)> _soon = new List<(float, Action)>();
        private float _crowdAt = -9f; private int _crowd;
        private void BlowOpen(Body b, Vector3 from, float scale)
        {
            if (Time.time - _crowdAt > .4f) { _crowdAt = Time.time; _crowd = 0; }
            float share = Mathf.Max(.2f, 1f / (1f + .5f * _crowd));
            if (!Plugin.Holes.Value || b.Half != null || !b.Bones.TryGetValue("Base HumanSpine2", out Transform waist) || waist == null || !b.Bones.TryGetValue("Base HumanSpine3", out Transform chest) || chest == null || !b.Bones.TryGetValue("Base HumanSpine1", out Transform belly) || belly == null) return;
            if (Time.time - b.Blown < .15f || b.BlownFrom == from) return; // the same blast, by another road
            b.BlownFrom = from;
            b.Blown = Time.time; _crowd++; float d = Closest(b, from), near = 1f - Mathf.Clamp01((d - .55f) / 1.9f); scale *= Mathf.Max(0f, Plugin.BlastMult.Value);
            if (d > 6f || scale <= 0f) return;
            Plugin.Safe("Blood of a blast", () => Blood.Blast(waist.position, from, Mathf.Lerp(.5f, 1f, near), share));
            bool half = Plugin.Halves.Value && Shared.May(b) && Roll(Plugin.HalfChance.Value / 100f * near * Mathf.Min(1.25f, scale * 1.12f));
            // Splinters, on the side of the blast.
            int bits = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(3f, 9f, near) * Mathf.Min(1.4f, scale) * Mathf.Sqrt(share)));
            string[] on = { "Spine1", "Spine2", "Spine3", "Spine3", "LThigh1", "RThigh1", "LUpperarm", "RUpperarm", "Pelvis" };
            for (int i = 0; i < bits; i++)
            {
                if (!b.Bones.TryGetValue("Base Human" + on[UnityEngine.Random.Range(0, on.Length)], out Transform t) || t == null) continue;
                Vector3 aim = t.position + UnityEngine.Random.insideUnitSphere * .09f, way = (aim - from).normalized;
                AddHole(b, Posed(b, MakeHole(n => b.Bones.TryGetValue(n, out Transform q) ? q : null, aim - way * .09f, way, UnityEngine.Random.Range(.45f, 1.1f)), aim - way * .09f, way), false);
            }
            if (half) { b.Half = new Half { From = from, Power = Mathf.Lerp(.6f, 1.25f, near), Until = Time.time + 12f }; ReadAll(b); Show(b); Shared.Tell(b, Shared.InTwo, from, b.Half.Power, 0); }
            else if (Plugin.OpenUp.Value && Roll(Mathf.Lerp(.25f, .95f, near) * Mathf.Min(1.3f, scale)))
            {
                // Somebody else decides whether he is torn in half, and that takes a moment to get here.
                if (Shared.May(b)) Open(); else _soon.Add((Time.time + .5f, () => { if (b.Corpse != null && b.Half == null) Open(); }));
            }
            void Open()
            {
                bool low = Roll(.55f); Tear(b, low ? belly : chest, from, Mathf.Lerp(.065f, .108f, near)); if (Roll(near * .6f)) Tear(b, low ? chest : belly, from, Mathf.Lerp(.06f, .09f, near));
                if (low) Hang(b, belly, from, UnityEngine.Random.Range(2, 5));
            }
            if (half || b.Cavities.Count > 0) Meat(b, waist.position, from, Mathf.RoundToInt((half ? 14 : 7) * Mathf.Sqrt(share)), near);
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Explosion at " + d.ToString("0.0") + " m: " + (half ? "torn in half" : b.Cavities.Count > 0 ? "torn open" : "splinters") + ", " + bits + " splinters, half chance " + Mathf.RoundToInt(Mathf.Clamp01(Plugin.HalfChance.Value / 100f * near * Mathf.Min(1.25f, scale * 1.12f)) * 100f) + "%");
        }

        /// Lumps of meat and gut all over the place.
        private void Meat(Body b, Vector3 at, Vector3 from, int count, float near)
        {
            count = Mathf.Min(count, Plugin.MaxPieces.Value / 2); SkinnedMeshRenderer like = Like(b); int show = like != null ? like.gameObject.layer : b.Root.gameObject.layer; Vector3 away = (at - from).normalized;
            for (int i = 0; i < count; i++)
            {
                bool gut = i % 3 == 0; int turn = i;
                Action make = () =>
                {
                    float size = gut ? UnityEngine.Random.Range(.10f, .17f) : Mathf.Lerp(.04f, .13f, Mathf.Pow(UnityEngine.Random.value, 1.8f));
                    var go = new GameObject("OpusFX meat") { layer = LayersMaskController.ShellsLayer }; go.transform.SetPositionAndRotation(at + UnityEngine.Random.insideUnitSphere * .12f, UnityEngine.Random.rotation);
                    var piece = new Piece { Go = go, Bloody = Plugin.Stumps.Value }; var look = new GameObject("look") { layer = show }; look.transform.SetParent(go.transform, false); look.transform.localScale = Vector3.one * size;
                    Art.Dress(look, Gibs.Any(gut), gut ? "in_gut" : turn % 3 == 1 ? "in_meat" : "wound", like); look.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    var box = go.AddComponent<BoxCollider>(); box.size = new Vector3(.75f, gut ? .24f : .45f, .62f) * size;
                    Launch(piece, (away * .8f + UnityEngine.Random.onUnitSphere).normalized, Mathf.Lerp(2f, 5.5f, near), Mathf.Lerp(.1f, .5f, size / .17f));
                    if (piece.Rb != null) piece.Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; piece.FreezeAt = Time.time + 5f;
                };
                if (i < 3) make(); else _later.Enqueue(make);
            }
        }

        /// From the blast to the nearest part of him: a grenade at his feet is right on him, however far the waist is.
        private static float Closest(Body b, Vector3 from)
        {
            float best = 99f;
            foreach (string n in new[] { "Pelvis", "Spine2", "Spine3", "Head", "LCalf", "RCalf", "LFoot", "RFoot", "LThigh1", "RThigh1" }) if (b.Bones.TryGetValue("Base Human" + n, out Transform t) && t != null) best = Mathf.Min(best, Vector3.Distance(t.position, from));
            return best;
        }

        /// The blast that did it. A body can take a moment to appear, so blasts are remembered for a while.
        private Blast Near(Body b, float within)
        {
            _recent.RemoveAll(x => Time.time - x.Time > 3f); Blast best = null; float least = within;
            foreach (Blast x in _recent) { float d = Closest(b, x.Pos); if (d < least) { least = d; best = x; } }
            return best;
        }
        private readonly List<Blast> _recent = new List<Blast>();

        private static void ReadAll(Body b)
        {
            if (b.HoleCount++ > 0) return;
            b.ToRead.AddRange(Dressed(b).Where(s => s.sharedMesh != null && s.GetComponentInParent<WeaponPrefab>() == null)); b.Tailor.Reading = b.ToRead.Count > 0;
            Art.CheckShaders(b.ToRead);
        }

        private static SkinnedMeshRenderer Like(Body b) { return b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(false).FirstOrDefault(s => s.sharedMesh != null && s.enabled && !s.name.StartsWith("OpusFX")); }

        /// Hangs ribs and organs into the body, once.
        private static void Show(Body b)
        {
            if (b.Innards) return;
            b.Innards = true; b.ToRead.AddRange(Art.Innards(b.Bones, b.Root, Like(b), b.Extras)); b.Tailor.Reading = b.ToRead.Count > 0;
        }

        /// One big opening on the side the blast came from.
        private void Tear(Body b, Transform bone, Vector3 from, float wide)
        {
            Vector3 aim = bone.position + (bone.name.EndsWith("Spine3") ? bone.up * .03f : Vector3.zero) + UnityEngine.Random.insideUnitSphere * .03f, way = (aim - from).normalized;
            // Along the body there is no surface to tear, so never too steep.
            if (b.Bones.TryGetValue("Base HumanNeck", out Transform neck) && b.Bones.TryGetValue("Base HumanPelvis", out Transform hips) && neck != null && hips != null) { Vector3 axis = (neck.position - hips.position).normalized; float along = Vector3.Dot(way, axis); if (Mathf.Abs(along) > .45f) { way -= axis * (along - .45f * Mathf.Sign(along)); if (way.sqrMagnitude < .05f) way = Vector3.Cross(axis, UnityEngine.Random.onUnitSphere); way.Normalize(); } }
            Cavity same = SameHeight(b, aim, wide); if (same != null) { Grow(b, same, aim - way * .12f, way, 1.6f, Mathf.Min(.112f, Mathf.Max(same.Wide, wide))); return; }
            if (b.Cavities.Count >= 2) return;
            ReadAll(b); Show(b);
            var h = new Hole { Bone = bone.name, At = bone.InverseTransformPoint(aim - way * .12f), Dir = bone.InverseTransformDirection(way), Power = 1.6f, Size = Mathf.Clamp(Plugin.HoleSize.Value, .6f, 1.4f), Seed = UnityEngine.Random.Range(1, 1000000), Time = Time.time, Cavity = wide }; Posed(b, h, aim - way * .12f, way);
            for (int i = 0; i < 4; i++) { Vector3 at = aim + UnityEngine.Random.insideUnitSphere * .07f; h.Hits.Add(new Hole { Bone = bone.name, At = bone.InverseTransformPoint(at), Dir = bone.InverseTransformDirection((at - from).normalized), Power = UnityEngine.Random.Range(.8f, 1.9f) }); }
            b.Cavities.Add(new Cavity { First = h, Wide = wide, Waiting = h }); b.Tailor.Holes.Add(h);
        }

        /// Guts out of an open belly.
        private static void Hang(Body b, Transform bone, Vector3 from, int count)
        {
            count = Mathf.Min(Mathf.RoundToInt(count * Plugin.GutCount.Value), Mathf.Max(1, 18 - Gut.Awake)); SkinnedMeshRenderer like = Like(b); Vector3 way = (from - bone.position).normalized;
            for (int i = 0; i < count && b.Guts.Count < 14; i++)
            {
                Vector3 at = bone.position + way * .06f + UnityEngine.Random.insideUnitSphere * .035f;
                Vector3 to = bone.position + way * .06f + UnityEngine.Random.insideUnitSphere * .05f; bool loop = i % 2 == 0;
                b.Guts.Add(new Gut(bone, bone.InverseTransformPoint(at), loop ? bone : null, bone.InverseTransformPoint(to), UnityEngine.Random.Range(.38f, .85f), UnityEngine.Random.Range(.0125f, .0175f), way * UnityEngine.Random.Range(1.2f, 3f) + Vector3.up * .6f, like != null ? like.gameObject.layer : bone.gameObject.layer, like));
            }
        }

        /// Reads the clothes, cuts them, and only then lets go of the waist, so nothing stretches in between.
        private void TickHalf(Body b)
        {
            Half h = b.Half;
            if (h.Apart || b.Corpse == null) return;
            if (h.Slice == null)
            {
                if (b.Tailor.Reading || b.ToRead.Count > 0) return;
                Transform top = b.Bones[Waist.Upper]; var gone = new HashSet<string>(top.GetComponentsInChildren<Transform>(true).Select(t => t.name)); // everything that goes with the chest
                h.Slice = new Slice { Waist = true, Limb = (Limb)99, CutBone = Waist.Upper, Holder = Waist.Upper, Gone = gone, Able = gone, Body = new Break(UnityEngine.Random.Range(1, 1000000), Waist.Middle + Waist.Up * UnityEngine.Random.Range(-.02f, .035f), (Waist.Up + UnityEngine.Random.insideUnitSphere * .16f).normalized, Waist.Front, 0f, .0075f, .020f) };
                b.Tailor.Slices.Add(h.Slice); return;
            }
            CorpseRagdoll r = b.Corpse.Ragdoll;
            if (!h.Slice.Worn || r == null || r._jointSpawners == null) { if (Time.time > h.Until) h.Apart = true; return; }
            h.Apart = true; b.HalvedAt = Time.time; Part(b, h, r);
        }

        /// An opening in the belly reaches over the waist and hangs on bones of both halves. From now on each one keeps to its own half:
        /// where the bones of the other were, he gets a mark that stays with him.
        private static void Sides(Body b, Half h, Transform top, Transform low)
        {
            h.Top = top;
            foreach (KeyValuePair<string, Transform> k in b.Bones)
            {
                Transform t = k.Value; string n = k.Key; if (t == null || !(n.Contains("Spine") || n.Contains("Pelvis") || n.Contains("Ribcage") || n.Contains("Thigh") || n.Contains("Neck") || n.Contains("Collarbone"))) continue;
                bool up = t.IsChildOf(top); var go = new GameObject("OpusFX mark"); go.transform.SetParent(up ? low : top, false); go.transform.position = t.position; go.transform.rotation = t.rotation; b.Extras.Add(go); (up ? h.Above : h.Below)[n] = go.transform;
            }
            foreach (GameObject g in b.Channels)
            {
                SkinnedMeshRenderer s = g != null ? g.GetComponent<SkinnedMeshRenderer>() : null; if (s == null) continue;
                bool up = g.transform.IsChildOf(top); Transform[] bones = s.bones; bool any = false;
                for (int i = 0; i < bones.Length; i++) { Transform t = bones[i]; if (t == null) continue; Transform to = Side(h, up, t.name, t); if (to != t) { bones[i] = to; any = true; } }
                if (any) s.bones = bones;
            }
        }
        private static Transform Side(Half h, bool up, string bone, Transform t) { return h == null || h.Top == null ? t : (up ? h.Below : h.Above).TryGetValue(bone, out Transform mark) && mark != null ? mark : t; }

        private void Part(Body b, Half h, CorpseRagdoll r)
        {
            Transform top = b.Bones[Waist.Upper], low = b.Bones[Waist.Lower]; int freed = 0;
            var keep = new List<CharacterJointSpawner>();
            foreach (CharacterJointSpawner j in r._jointSpawners)
            {
                if (j == null || j.connectedBody == null || j.transform.IsChildOf(top) == j.connectedBody.transform.IsChildOf(top)) { keep.Add(j); continue; }
                foreach (Joint x in j.GetComponents<Joint>()) UnityEngine.Object.Destroy(x);
                freed++;
            }
            // Out of the game's own list too, or it puts the joint back the next time the body moves.
            r._jointSpawners = keep.ToArray().Game();
            foreach (IDying v in _dying) if (v.Body == b) v.Silence();
            _falls.RemoveAll(f => f.Body == b); b.Standing = b.Up = false;
            foreach (SkinnedMeshRenderer s in b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true; // two halves, one model: its box has to follow both
            SkinnedMeshRenderer like = Like(b); int layer = like != null ? like.gameObject.layer : b.Root.gameObject.layer;
            foreach (bool upper in new[] { false, true })
            {
                Shell end = upper ? h.Slice.Band : h.Slice.Cap; if (end == null) continue;
                var go = new GameObject("OpusFX end") { layer = layer }; go.transform.SetParent(upper ? top : low, false); Art.Dress(go, b.Tailor.Mine(end.Build("OpusFX end")), "wound", like); b.Extras.Add(go);
            }
            foreach (GameObject g in b.Extras) if (g != null && g.name == "OpusFX in_back") UnityEngine.Object.Destroy(g);
            Plugin.Safe("Openings at the waist", () => Sides(b, h, top, low));
            string left = b.Tailor.Unread(); if (left != null && Plugin.LogHits.Value) Plugin.Log.LogInfo("Could not cut: " + left);
            h.Slice.Cap = h.Slice.Band = null;
            for (int i = 0; i < 6; i++)
            {
                bool up = i % 2 == 0; Transform t = up ? top : low; Vector3 way = up ? -top.TransformDirection(Waist.Up) : low.TransformDirection(Vector3.left), at = up ? top.TransformPoint(Waist.Middle) : low.TransformPoint(Waist.Down(Waist.Middle));
                Strand.Shoot(t, at + UnityEngine.Random.insideUnitSphere * .05f, way + UnityEngine.Random.insideUnitSphere * .8f, UnityEngine.Random.Range(2.2f, 4.6f), UnityEngine.Random.Range(.3f, i < 2 ? 1.6f : .8f), UnityEngine.Random.Range(.016f, .030f));
            }
            _pushes.Add(new Push { Body = b, Point = top.position, Until = Time.time + 1.5f, Half = h });

            Vector3 mid = Waist.Middle; float wide = h.Slice.Edge != null ? h.Slice.Edge.Mean * .55f : .07f; int n = Mathf.Min(Mathf.RoundToInt(UnityEngine.Random.Range(7, 11) * Plugin.GutCount.Value), Mathf.Max(2, 20 - Gut.Awake));
            for (int i = 0; i < n; i++)
            {
                Vector2 q = UnityEngine.Random.insideUnitCircle * wide; Vector3 at = mid + h.Slice.Body.X * q.x + h.Slice.Body.Z * q.y; Vector2 q2 = UnityEngine.Random.insideUnitCircle * wide; Vector3 to = mid + h.Slice.Body.X * q2.x + h.Slice.Body.Z * q2.y;
                bool both = i < 2, upper = !both && i % 2 == 0, loop = !both && i % 4 > 1; float thick = UnityEngine.Random.Range(.0135f, .0185f);
                b.Guts.Add(both ? new Gut(low, Waist.Down(at - h.Slice.Body.Y * .02f), top, to + h.Slice.Body.Y * .02f, UnityEngine.Random.Range(.7f, 1.2f), thick, Vector3.zero, layer, like)
                    : loop ? new Gut(upper ? top : low, upper ? at + h.Slice.Body.Y * .02f : Waist.Down(at - h.Slice.Body.Y * .02f), upper ? top : low, upper ? to + h.Slice.Body.Y * .02f : Waist.Down(to - h.Slice.Body.Y * .02f), UnityEngine.Random.Range(.45f, .95f), thick, (upper ? -top.TransformDirection(Waist.Up) : low.TransformDirection(Vector3.left)) * UnityEngine.Random.Range(1.2f, 3f), layer, like)
                    : new Gut(upper ? top : low, upper ? at + h.Slice.Body.Y * .02f : Waist.Down(at - h.Slice.Body.Y * .02f), null, Vector3.zero, UnityEngine.Random.Range(.3f, .8f), thick, (upper ? -top.TransformDirection(Waist.Up) : low.TransformDirection(Vector3.left)) * UnityEngine.Random.Range(.8f, 2.4f), layer, like));
            }
            _bleeders.Add(new Bleeder { Body = b, Limb = Limb.Head, Bone = low, Start = Time.time, NextDrop = Time.time + .5f, NextSpurt = Time.time + 99f });
            if (_leaks.Count < 40) foreach (Transform t in new[] { top, low }) _leaks.Add(new Leak { Body = b, Bone = t, Next = Time.time + .5f, Until = Time.time + 40f, Size = UnityEngine.Random.Range(.75f, 1.05f) });
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Torn in half: " + freed + " joint" + (freed == 1 ? "" : "s") + " let go, " + b.Guts.Count + " strands, ends " + (h.Slice.Edge != null ? "fitted " + h.Slice.Edge.Mean.ToString("0.000") : "MISSING"));
        }

        /// An opening at about this height that a new one would run into, from whatever side.
        private static Cavity SameHeight(Body b, Vector3 middle, float wide, Cavity only = null)
        {
            if (!b.Bones.TryGetValue("Base HumanNeck", out Transform neck) || !b.Bones.TryGetValue("Base HumanPelvis", out Transform hips) || neck == null || hips == null) return b.Cavities.FirstOrDefault();
            Vector3 axis = (neck.position - hips.position).normalized; Cavity best = null; float least = 9f;
            foreach (Cavity c in b.Cavities)
            { if (only != null && c != only) continue;
                if (!b.Bones.TryGetValue(c.First.Bone, out Transform t) || t == null) continue;
                float d = Mathf.Abs(Vector3.Dot(t.TransformPoint(c.First.At) + t.TransformDirection(c.First.Dir).normalized * .12f - middle, axis)); if (d < c.Wide + wide + .035f && d < least) { least = d; best = c; }
            }
            return best;
        }

        private static void Grow(Body b, Cavity c, Vector3 at, Vector3 dir, float power, float atLeast = 0f)
        {
            if (c.Wide >= (b.Seen.Count >= 320 ? .139f : .111f) && c.Hits > 16) return;
            Transform on = b.Bones[c.First.Bone]; c.Hits++; c.Wide = Mathf.Max(atLeast, Mathf.Min(b.Seen.Count >= 320 ? .14f : .112f, c.Wide + (.004f + .005f * power) * (.10f / (c.Wide + .03f))));
            var hit = new Hole { Bone = c.First.Bone, At = on.InverseTransformPoint(at), Dir = on.InverseTransformDirection(dir), Power = power };
            if (c.Waiting != null && b.Tailor.Holes.Contains(c.Waiting)) { c.Waiting.Cavity = c.Wide; c.Waiting.Hits.Add(hit); return; }
            c.Waiting = new Hole { Bone = c.First.Bone, At = c.First.At, Dir = c.First.Dir, Power = power, Size = c.First.Size, Seed = c.First.Seed, Time = Time.time, Cavity = c.Wide, Parent = c.First };
            c.Waiting.Hits.Add(hit); b.Tailor.Holes.Add(c.Waiting);
        }

        /// Hits add up. Enough of them in one place and the body tears open there; more of them make it wider and wreck what is inside.
        private bool Open(Body b, Hole h, Transform bone)
        {
            Vector3 at = bone.TransformPoint(h.At), dir = bone.TransformDirection(h.Dir).normalized;
            Vector3 World(Hole o, out Vector3 d) { Transform t = b.Bones[o.Bone]; d = t.TransformDirection(o.Dir).normalized; return t.TransformPoint(o.At); }
            foreach (Cavity c in b.Cavities)
            {
                Vector3 mid = World(c.First, out Vector3 cd), l = mid - at;
                if (Vector3.Dot(cd, dir) < .4f || (l - dir * Vector3.Dot(l, dir)).magnitude > c.Wide + .03f) continue;
                bool well = (l - dir * Vector3.Dot(l, dir)).magnitude < c.Wide * .9f; Grow(b, c, at, dir, h.Power); return well;
            }
            b.Trunk.Add(h);
            float sum = 0f; Vector3 middle = Vector3.zero; int n = 0;
            foreach (Hole o in b.Trunk) { Vector3 p = World(o, out Vector3 d); Vector3 l = p - at; l -= dir * Vector3.Dot(l, dir); if (Vector3.Dot(d, dir) < .25f || l.magnitude > .105f) continue; sum += o.Power; middle += l; n++; }
            if (sum < 3.1f && !(h.Power > 1.75f && Roll(.55f))) return false;
            Cavity same = SameHeight(b, at + dir * .12f, .068f); Vector3 spot = at + middle / n;
            bool other = same != null && b.Cavities.Count < 4 && b.Cavities.All(c => { Vector3 p = World(c.First, out Vector3 d); return Vector3.Dot(d, dir) < .6f && (p - spot).magnitude > c.Wide + .085f || SameHeight(b, at + dir * .12f, .068f, c) == null; });
            if (same != null && !other) { if (Vector3.Dot(b.Bones[same.First.Bone].TransformDirection(same.First.Dir).normalized, dir) > .1f) Grow(b, same, at, dir, h.Power); return false; }
            if (b.Cavities.Count >= (other ? 4 : 3)) return false;
            var first = new Hole { Bone = h.Bone, At = bone.InverseTransformPoint(at + middle / n), Dir = h.Dir, Power = h.Power, Size = Mathf.Clamp(h.Size, .6f, 1.5f), Seed = h.Seed + 1, Time = Time.time, Cavity = Mathf.Lerp(.045f, .068f, Mathf.InverseLerp(.8f, 2.2f, h.Power)) };
            Posed(b, first, at + middle / n, dir);
            first.Hits.Add(new Hole { Bone = h.Bone, At = h.At, Dir = h.Dir, Power = h.Power });
            if (!b.Innards)
            {
                b.Innards = true; SkinnedMeshRenderer like = b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(false).FirstOrDefault(s => s.sharedMesh != null && s.enabled);
                b.ToRead.AddRange(Art.Innards(b.Bones, b.Root, like, b.Extras)); b.Tailor.Reading = b.ToRead.Count > 0;
            }
            b.Cavities.Add(new Cavity { First = first, Wide = first.Cavity, Waiting = first }); b.Tailor.Holes.Add(first);
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Torn open at " + h.Bone + ", " + n + " hits, power " + sum.ToString("0.0") + (other ? ", another side" : ""));
            return true;
        }

        /// Reading a model takes a moment the first time, so two per frame.
        private static void Read(Body b)
        {
            HashSet<SkinnedMeshRenderer> heads = Heads(b), skins = Skins(b);
            for (int n = 0; b.ToRead.Count > 0 && n < (b.Half != null ? 4 : 2); )
            {
                SkinnedMeshRenderer s = b.ToRead[0]; b.ToRead.RemoveAt(0);
                if (s == null || s.sharedMesh == null || b.Tailor.Find(s.sharedMesh) != null) continue;
                Tailored t = b.Tailor.Track(s, heads.Contains(s)); Mark(t, s, skins); if (t != null) t.Bag = IsBag(b, s); n++;
            }
            b.Tailor.Reading = b.ToRead.Count > 0;
        }

        private void ShowHoles(Body b)
        {
            if (b.Cut.Count == 0 && b.Open == null) b.Tailor.Sweep();
            if (b.Tailor.Punched.Count == 0) return;
            SkinnedMeshRenderer like = b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(false).FirstOrDefault(s => s.sharedMesh != null && s.enabled);
            foreach (Hole h in b.Tailor.Punched)
            {
                if (!b.Bones.TryGetValue(h.Bone, out Transform bone) || bone == null || b.Cut.Any(l => b.Bones.TryGetValue(CutBone[l], out Transform cut) && cut != null && bone.IsChildOf(cut))) continue;
                Cavity wide = h.Cavity > 0f ? b.Cavities.FirstOrDefault(c => c.First == h || c.First == h.Parent) : null;
                if (wide != null) { foreach (GameObject g in wide.Edge) if (g != null) UnityEngine.Object.Destroy(g); wide.Edge.Clear(); Tidy(b, h, bone, wide.Wide); if (h.Back != null) Back(b, h.Back, like); }
                foreach (Shell shell in h.Shells)
                {
                    var go = new GameObject("OpusFX hole") { layer = like != null ? like.gameObject.layer : b.Root.gameObject.layer };
                    go.transform.SetParent(bone, false);
                    Mesh wound = b.Tailor.Mine(shell.Build("OpusFX hole"));
                    if (shell.W == null) Art.Dress(go, wound, "wound", like);
                    else
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = wound; var r = go.AddComponent<SkinnedMeshRenderer>(); bool up = b.Half != null && b.Half.Top != null && bone.IsChildOf(b.Half.Top); r.bones = shell.Bones.Select(q => b.Bones.TryGetValue(q, out Transform t) && t != null ? Side(b.Half, up, q, t) : bone).ToArray(); r.rootBone = bone; r.sharedMesh = wound; r.sharedMaterial = Art.Flesh["wound"]; Bridge.Try("skin quality", () => r.quality = SkinQuality.Auto);
                        Bounds box = wound.bounds; box.Expand(.12f); r.localBounds = box; if (like != null) { r.lightProbeUsage = like.lightProbeUsage; r.reflectionProbeUsage = like.reflectionProbeUsage; Bridge.SameLayers(like, r); }
                    }
                    go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    b.Extras.Add(go); b.Channels.Add(go); if (wide != null) wide.Edge.Add(go);
                    Plugin.Safe("Gore around a wound", () => Gore.Around(b, h, shell, bone));
                }
            }
            b.Tailor.Punched.Clear();
        }

        /// The body itself and the clothes it wears, without anything from the equipment slots.
        private static HashSet<SkinnedMeshRenderer> Skins(Body b)
        {
            var o = new HashSet<SkinnedMeshRenderer>();
            if (b.Skin != null && b.Skin.BodySkins != null)
                foreach (EFT.Visual.LoddedSkin skin in b.Skin.BodySkins.Values) if (skin != null && skin._lods != null) foreach (var l in skin._lods) if (l != null) { foreach (SkinnedMeshRenderer s in l.GetComponentsInChildren<SkinnedMeshRenderer>(true)) o.Add(s); if (l.SkinnedMeshRenderer != null) o.Add(l.SkinnedMeshRenderer); }
            return o;
        }
        /// What the painter can paint on.
        internal static List<SkinnedMeshRenderer> Paintable(Body b) { return Dressed(b).Where(s => s != null && !s.name.StartsWith("OpusFX") && s.sharedMaterial != null && s.sharedMaterial.shader != null && s.sharedMaterial.shader.name.Contains("_Decal") && s.sharedMaterial.HasProperty("_DecalsTex")).ToList(); }

        /// Everything he wears, also what does not hang under the body itself.
        private static List<SkinnedMeshRenderer> Dressed(Body b)
        {
            var l = new List<SkinnedMeshRenderer>(); var had = new HashSet<IntPtr>(); foreach (SkinnedMeshRenderer s in b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s != null && had.Add(s.Pointer)) l.Add(s); foreach (SkinnedMeshRenderer s in Skins(b)) if (s != null && had.Add(s.Pointer)) l.Add(s); return l;
        }

        /// The game dresses a body again when it likes. The cut clothes go back on, and clothes it had not worn before get the same holes.
        private static void Keep(Body b)
        {
            HashSet<SkinnedMeshRenderer> skins = null, heads = null; int back = 0, fresh = 0; string names = "";
            foreach (SkinnedMeshRenderer s in Dressed(b))
            {
                Mesh m = s.sharedMesh; if (m == null) continue;
                if (b.Tailor.Lost(s)) { b.Tailor.Wear(s); back++; names += " " + m.name; continue; }
                if (b.HoleCount == 0 || b.Tailor.Reading || b.Tailor.Find(m) != null || b.Other.Contains(m.GetInstanceID())) continue;
                if (m.name.StartsWith("OpusFX") || s.GetComponentInParent<WeaponPrefab>() != null) { b.Other.Add(m.GetInstanceID()); continue; }
                if (skins == null) { skins = Skins(b); heads = Heads(b); }
                Tailored t = b.Tailor.Track(s, heads.Contains(s)); if (t == null) continue;
                Mark(t, s, skins); t.Bag = IsBag(b, s); if (t.Dead || t.Head) continue;
                if (b.Tailor.Past.Count > 0) b.Tailor.Late.Add(t); fresh++; names += " " + m.name;
            }
            if (fresh > 0 && b.Tailor.Missed.Count > 0) { foreach (Hole h in b.Tailor.Missed) { h.Tries++; h.Aimed = false; if (h.Pose != null) h.Pose.Cloth.Clear(); b.Tailor.Holes.Add(h); } b.Tailor.Missed.Clear(); }
            if (Plugin.LogHits.Value && back + fresh > 0) Plugin.Log.LogInfo("The game changed his clothes: " + back + " put back on, " + fresh + " that were not on before get " + b.Tailor.Past.Count + " holes:" + names);
            if (b.Told || b.Tailor.Past.Count == 0 || !Plugin.LogHits.Value) return;
            b.Told = true; if (skins == null) skins = Skins(b);
            Plugin.Log.LogInfo("Wearing: " + string.Join(", ", Dressed(b).Where(s => s.sharedMesh != null && s.enabled && s.gameObject.activeInHierarchy && !s.name.StartsWith("OpusFX")).Select(s => { Tailored t = b.Tailor.Find(s.sharedMesh); return s.sharedMesh.name + (t == null ? " (UNKNOWN)" : t.Dead ? " (UNREADABLE " + s.sharedMesh.vertexCount + ")" : t.Made == s.sharedMesh ? "" : " (whole)") + (skins.Contains(s) ? "" : " gear") + (s.transform.IsChildOf(b.Root) ? "" : " ELSEWHERE"); }).ToArray()));
        }

        private static bool IsBag(Body b, SkinnedMeshRenderer s)
        {
            if (b.Skin == null || b.Skin.SlotViews == null || !b.Skin.SlotViews.TryGetByKey(EquipmentSlot.Backpack, out PlayerBody.SlotView view) || view == null) return false;
            if (view.Model != null && s.transform.IsChildOf(view.Model.transform)) return true;
            if (view.Renderers != null) foreach (Renderer x in view.Renderers) if (x != null && x.Pointer == s.Pointer) return true;
            return false;
        }

        private static void Mark(Tailored t, SkinnedMeshRenderer s, HashSet<SkinnedMeshRenderer> skins) { if (t == null) return; string n = t.Original != null ? t.Original.name.ToLowerInvariant() : ""; t.Low = n.Contains("lod1") || n.Contains("lod2") || n.Contains("lod3"); if (t.Organ == 0 && skins.Count > 0) t.Gear = !skins.Contains(s); }

        private static HashSet<SkinnedMeshRenderer> Heads(Body b)
        {
            var o = new HashSet<SkinnedMeshRenderer>();
            if (b.Skin != null && b.Skin.BodySkins != null && b.Skin.BodySkins.TryGetValue(EBodyModelPart.Head, out EFT.Visual.LoddedSkin skin) && skin != null && skin._lods != null)
                foreach (var l in skin._lods) if (l != null) foreach (SkinnedMeshRenderer s in l.GetComponentsInChildren<SkinnedMeshRenderer>(true)) o.Add(s);
            return o;
        }

        private static void TrackAll(Body b, SkinnedMeshRenderer[] skins, HashSet<string> gone)
        {
            HashSet<SkinnedMeshRenderer> heads = null, mine = null; long set = (long)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(gone) << 32;
            foreach (SkinnedMeshRenderer s in skins)
            {
                Mesh m = s != null ? s.sharedMesh : null; long id = m != null ? set ^ (uint)m.GetInstanceID() : 0L;
                if (m == null || b.Looked.Contains(id) || b.Tailor.Find(m) != null) continue;
                Transform[] bones = s.bones; if (bones.Length == 0 || bones.Any(t => t == null)) continue; // not dressed yet
                if (s.GetComponentInParent<WeaponPrefab>() != null || !bones.Any(t => gone.Contains(t.name))) { b.Looked.Add(id); continue; }
                if (heads == null) { heads = Heads(b); mine = Skins(b); }
                Tailored t = b.Tailor.Track(s, heads.Contains(s)); Mark(t, s, mine); if (t != null) t.Bag = IsBag(b, s);
            }
        }

        /// Glasses, headsets and masks that sit on the part that is gone.
        private static void HideOnWound(Body b)
        {
            if (b.Open == null || !b.Bones.TryGetValue(CutBone[Limb.Head], out Transform bone) || bone == null) return;
            foreach (MeshRenderer r in bone.GetComponentsInChildren<MeshRenderer>(true))
                if (!r.name.StartsWith("OpusFX") && r.GetComponentInParent<WeaponPrefab>() == null && b.Open.Body.At(bone.InverseTransformPoint(r.bounds.center)) > -.035f) Hide(b, r);
        }

        private readonly Queue<Action> _later = new Queue<Action>();

        private readonly List<Body> _busy = new List<Body>();
        private void TickCuts()
        {
            for (int i = 0; i < 3 && _later.Count > 0; i++) Plugin.Safe("Pieces of the head", _later.Dequeue());
            Plugin.Safe("Preparing heads", HeadShop.Tick); Plugin.Safe("Drawing guts", Gut.DrawAll);
            _busy.Clear(); foreach (Body b in _bodies.Values) if (b.ToRead.Count > 0 || b.Half != null || b.Open != null || b.HeadLate > 0f || b.Tailor.Any) _busy.Add(b);
            foreach (Body b in _busy)
            {
                if (b.ToRead.Count > 0 && b.Corpse != null) Plugin.Safe("Reading the clothes", () => Read(b));
                if (b.Half != null && !b.Half.Apart) Plugin.Safe("Torn in half", () => TickHalf(b));
                // After every stage the next one is prepared right away.
                if (b.Corpse != null && b.Open != null && b.Open.Shown && b.NextFor != b.Tailor.Slices.Count && !b.Cut.Contains(Limb.Head) && b.Tailor.Idle)
                {
                    if (b.Next != null) b.Next.Drop();
                    b.Next = b.Tailor.Next(b.HeadStage >= 2, b.Open);
                    if (b.Next != null) { b.NextFor = b.Tailor.Slices.Count; HeadShop.Order(b.Next); }
                }
                bool fresh = false; if (b.Corpse != null && b.Tailor.Any) Plugin.Safe("New models", () => fresh = b.Tailor.Tick());
                if (fresh) Plugin.Safe("Putting on the cut", () => PutOn(b));
                else if (b.HeadLate > 0f && Time.time > b.HeadLate) Plugin.Safe("Head off", () => FinishHead(b));
            }
        }

        private void PutOn(Body b)
        {
            if (b.HeadLate > 0f && b.Tailor.Slices.Any(x => x.Limb == Limb.Head && !x.Chunk && x.Ready)) FinishHead(b);
            foreach (Slice x in b.Tailor.Slices) if (x.Shards != null && x.Ready) Plugin.Safe("Pieces of the head", () => ThrowShards(b, x));
            foreach (SkinnedMeshRenderer s in Dressed(b)) b.Tailor.Wear(s);
            Plugin.Safe("Bullet holes", () => ShowHoles(b));
            for (int i = b.Faces.Count - 1; i >= 0; i--)
            {
                Face f = b.Faces[i]; Outline o = f.Loose ? f.Slice.LooseEdge : f.Slice.Edge;
                if (f.On == null) { b.Faces.RemoveAt(i); continue; }
                if (o == null || o.Mean < .015f || o.Mean > .2f) continue;
                f.On.sharedMesh = b.Tailor.Mine(Tailor.Fitted(Art.Models[f.Model], Art.Radius[f.Model], o, f.Loose));
                f.On.transform.localScale = Vector3.one;
                b.Faces.RemoveAt(i);
            }
            Slice h = b.Open;
            if (h == null || h.Shown || h.Cap == null || b.Cut.Contains(Limb.Head) || !b.Bones.TryGetValue(CutBone[Limb.Head], out Transform bone) || bone == null) return;
            h.Shown = true;
            foreach (GameObject g in b.Inside) if (g != null) UnityEngine.Object.Destroy(g); // the earlier, smaller hole
            b.Inside.Clear();
            SkinnedMeshRenderer like = Heads(b).FirstOrDefault(s => s != null);
            if (h.Models.Count == 0) foreach (Shell shell in new[] { h.Cap, h.Band, h.FaceBlood }) if (shell != null && shell.F.Count > 0) h.Models.Add(b.Tailor.Mine(shell.Build("OpusFX inside")));
            foreach (Mesh model in h.Models)
            {
                var go = new GameObject("OpusFX inside") { layer = like != null ? like.gameObject.layer : b.Root.gameObject.layer };
                go.transform.SetParent(bone, false);
                Art.Dress(go, model, "head", like);
                b.Extras.Add(go); b.Inside.Add(go);
            }
            h.Cap = h.Band = h.FaceBlood = null;
        }

        private void Sever(Body b, Limb limb, Vector3 dir, float speed)
        {
            if (b.Corpse == null || b.Cut.Contains(limb)) return;
            if (!b.Bones.TryGetValue(CutBone[limb], out Transform bone) || bone == null || bone.parent == null) { Plugin.Log.LogWarning(limb + " not removed: bone " + CutBone[limb] + " not found."); return; }
            b.Cut.Add(limb);
            foreach (GameObject go in b.Channels) if (go != null && go.transform.IsChildOf(bone)) UnityEngine.Object.Destroy(go);
            SkinnedMeshRenderer[] skins = b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Art.CheckShaders(skins);
            if (limb == Limb.Head) WantHelmet(b, dir);
            Slice slice = null;
            Plugin.Safe("Planning the cut", () => slice = Plan(b, limb, bone, skins, dir));

            // The loose limb is copied from the clothes, so it has to happen before they are folded away.
            bool thrown = false;
            if (limb != Limb.Head) Plugin.Safe("Clothed limb", () => thrown = CopyLimb(b, limb, bone, dir, speed));

            // The skeleton itself is left alone, so physics stays sane.
            var fold = new GameObject("OpusFX cut");
            fold.transform.SetParent(bone.parent, false);
            // The clothes end just behind the face of the stump, so nothing pokes through it.
            Art.Fit fit = Art.Fits[limb];
            fold.transform.localPosition = fit.Back > 0f && bone.parent.name == fit.Holder ? fit.At - fit.Turn * Vector3.up * fit.Back : bone.localPosition;
            fold.transform.localScale = Vector3.zero;
            b.Extras.Add(fold);
            b.Folds[limb] = fold;
            SkinnedMeshRenderer sample = null;
            bool late = limb == Limb.Head && slice != null && !slice.Taken && Plugin.MaxPieces.Value > 0 && Heads(b).Any(h => { Tailored t = b.Tailor.Find(h.sharedMesh); return t != null && !t.Dead; });
            if (late) { b.HeadLate = Time.time + .45f; b.HeadPush = dir; sample = Heads(b).FirstOrDefault(h => h.enabled); } // see FinishHead
            else sample = Fold(b, bone, fold.transform, skins);
            KeepHidden(b);
            foreach (Collider c in bone.GetComponentsInChildren<Collider>(true))
                if (c.enabled && c.GetComponentInParent<WeaponPrefab>() == null) { c.enabled = false; b.Colliders.Add(c); }
            foreach (RigidbodySpawner r in bone.GetComponentsInChildren<RigidbodySpawner>(true)) b.Loose.Add(r);
            Loosen(b);
            if ((limb == Limb.RightArm || limb == Limb.RightHand) && b.Corpse.Ragdoll != null && b.Corpse.Ragdoll._weaponJoint != null) UnityEngine.Object.Destroy(b.Corpse.Ragdoll._weaponJoint);

            Plugin.Safe("Stump", () => AddCap(b, limb, sample));
            if (late && b.Stumps.TryGetValue(limb, out Transform hidden) && hidden != null) hidden.GetComponent<MeshRenderer>().enabled = false;
            if (!thrown)
            {
                // The game may be changing the body's clothes right now. Then try again for a moment.
                if (limb != Limb.Head) b.Pending.Add(new Severed { Limb = limb, Bone = bone, Dir = dir, Speed = speed, Until = Time.time + .5f });
            }
            if (Plugin.Stumps.Value) Plugin.Safe("Stump blood", () => StartBleeding(b, limb, bone, dir));
            if (limb == Limb.Head && Plugin.LogHits.Value) Plugin.Log.LogInfo("Whole head, " + (slice != null && slice.Taken ? "was ready" : "has to be cut first"));
            if (slice != null && slice.Taken) Plugin.Safe("Putting on the cut", () => PutOn(b));
        }

        private static Slice Plan(Body b, Limb limb, Transform bone, SkinnedMeshRenderer[] skins, Vector3 dir)
        {
            Art.Fit fit = Art.Fits[limb];
            var gone = new HashSet<string>(bone.GetComponentsInChildren<Transform>(true).Select(t => t.name));
            TrackAll(b, skins, gone);
            var able = new HashSet<string>(gone);
            // Near these joints the cloth belongs mostly to the part that stays, and still has to end at the cut.
            if (limb != Limb.LeftLeg && limb != Limb.RightLeg) able.Add(fit.Holder);
            if (limb == Limb.LeftHand) able.Add("Base HumanLForearm2");
            if (limb == Limb.RightHand) able.Add("Base HumanRForearm2");
            if (limb == Limb.LeftShin) able.Add("Base HumanLThigh1");
            if (limb == Limb.RightShin) able.Add("Base HumanRThigh1");
            if (limb == Limb.Head)
            {
                Prep prep = b.Open != null ? (b.Next != null && !b.Next.S.Chunk ? b.Next : null) : HeadShop.Whole(b.Tailor.HeadMeshes);
                if (prep != null) { prep.S.Gone = gone; prep.S.Able = able; prep.S.Dir = dir; if (b.Tailor.Take(prep)) return prep.S; }
            }
            int seed = UnityEngine.Random.Range(1, 1000000);
            var s = new Slice
            {
                Limb = limb, Holder = fit.Holder, CutBone = bone.name, Gone = gone, Able = able, Dir = dir,
                Body = new Break(seed, fit.At, fit.Turn * Vector3.up, fit.Turn * Vector3.forward, 0f, .0028f, .004f),
                Loose = new Break(seed + 1, fit.LooseAt, fit.LooseTurn * Vector3.up, fit.LooseTurn * Vector3.forward, 0f, .0028f, .004f)
            };
            b.Tailor.Slices.Add(s);
            return s;
        }

        private static Slice SliceOf(Body b, Limb limb) { return b.Tailor.Slices.FirstOrDefault(s => s.Limb == limb && !s.Chunk); }

        /// Skinned meshes: everything past the cut goes into one point. Solid gear on it (glasses, headset, watch) is hidden, held weapons are not.
        private static SkinnedMeshRenderer Fold(Body b, Transform bone, Transform fold, SkinnedMeshRenderer[] skins)
        {
            var gone = new HashSet<Transform>(bone.GetComponentsInChildren<Transform>(true));
            SkinnedMeshRenderer sample = null;
            foreach (SkinnedMeshRenderer s in skins)
            {
                if (s.name == "OpusFX stump") continue;
                Transform[] bones = s.bones;
                bool changed = false;
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i] != null && gone.Contains(bones[i])) { bones[i] = fold; changed = true; }
                if (!changed) continue;
                s.bones = bones;
                if (sample == null && s.enabled) sample = s;
            }
            foreach (Renderer r in bone.GetComponentsInChildren<Renderer>(true))
                if ((r.As<MeshRenderer>() != null || r.As<SkinnedMeshRenderer>() != null) && r.GetComponentInParent<WeaponPrefab>() == null) Hide(b, r);
            return sample;
        }

        private static void KeepHidden(Body b) { b.FastUntil = Time.time + .6f; b.SlowUntil = Time.time + 6f; }

        private static void WantHelmet(Body b, Vector3 dir) { if (b.Helmet == null) { b.WantHelmet = true; b.HelmetDir = dir; KeepHidden(b); } }

        /// The game rebuilds a body's clothes and gear shortly after death, which would bring lost parts back. So keep at it for a few seconds.
        private void Refresh(Body b)
        {
            if (b.Corpse == null) return;
            if (b.WantHelmet) { if (b.Helmet == null) KnockHelmet(b, b.HelmetDir); if (b.Helmet != null || Time.time > b.FastUntil) b.WantHelmet = false; }
            if (b.Helmet != null && b.HelmetSlot.ContainedItem == b.HelmetItem && b.Skin.SlotViews.TryGetByKey(EquipmentSlot.Headwear, out PlayerBody.SlotView view) && view != null && view.Renderers != null)
                foreach (Renderer r in view.Renderers) if (r != null) Hide(b, r);
            HideOnWound(b);
            SkinnedMeshRenderer[] skins = b.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (b.Tailor.Any) Plugin.Safe("Redressing", () =>
            {
                foreach (Slice s in b.Tailor.Slices) TrackAll(b, skins, s.Gone);
                foreach (SkinnedMeshRenderer s in skins) b.Tailor.Wear(s);
            });
            if (b.Folds.Count == 0) return;
            for (int i = b.Pending.Count - 1; i >= 0; i--)
            {
                Severed p = b.Pending[i];
                bool ok = p.Bone == null;
                if (!ok) Plugin.Safe("Clothed limb", () => ok = CopyLimb(b, p.Limb, p.Bone, p.Dir, p.Speed));
                if (!ok && Time.time < p.Until) continue;
                b.Pending.RemoveAt(i);
                if (!ok) Plugin.Log.LogWarning(p.Limb + " came off without a loose limb: its clothes were not ready.");
            }
            foreach (KeyValuePair<Limb, GameObject> f in b.Folds)
                if (f.Value != null && !(f.Key == Limb.Head && b.HeadLate > 0f) && b.Bones.TryGetValue(CutBone[f.Key], out Transform bone) && bone != null) Fold(b, bone, f.Value.transform, skins);
        }

        /// The invisible part has no colliders any more, so keep it from dragging the body through the floor.
        private static void Loosen(Body b)
        {
            foreach (RigidbodySpawner s in b.Loose)
            {
                Rigidbody rb = s != null ? s.Rigidbody : null;
                if (rb == null) continue;
                rb.useGravity = false; rb.drag = 3f; rb.angularDrag = 5f;
            }
        }

        private static void AddCap(Body b, Limb limb, SkinnedMeshRenderer sample)
        {
            Art.Fit fit = Art.Fits[limb];
            Transform t = Art.Put("OpusFX stump", fit, Bone(b, fit.Holder), fit.At, fit.Turn, sample != null ? sample.gameObject.layer : b.Root.gameObject.layer, sample);
            b.Extras.Add(t.gameObject);
            b.Stumps[limb] = t;
            Slice cut = SliceOf(b, limb);
            if (cut != null) b.Faces.Add(new Face { Slice = cut, On = t.GetComponent<MeshFilter>(), Model = fit.Model });
        }

        /// A loose limb made of the bot's own clothes: the same models, but with everything except this limb folded into the cut.
        private bool CopyLimb(Body b, Limb limb, Transform bone, Vector3 dir, float speed)
        {
            if (Plugin.MaxPieces.Value <= 0) return true;
            if (b.Skin == null || b.Skin.BodySkins == null) return false;
            bool shin = limb == Limb.LeftShin || limb == Limb.RightShin, leg = shin || limb == Limb.LeftLeg || limb == Limb.RightLeg, hand = limb == Limb.LeftHand || limb == Limb.RightHand;
            Transform fold = b.Folds.TryGetValue(limb, out GameObject f) && f != null ? f.transform : null;

            var parts = new List<SkinnedMeshRenderer>();
            foreach (EBodyModelPart k in leg ? new[] { EBodyModelPart.Feet } : new[] { EBodyModelPart.Body, EBodyModelPart.Hands })
            {
                if (!b.Skin.BodySkins.TryGetValue(k, out EFT.Visual.LoddedSkin skin) || skin == null || skin._lods == null || skin._lods.Length == 0 || skin._lods[0] == null) continue;
                foreach (SkinnedMeshRenderer s in skin._lods[0].GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.sharedMesh != null && !s.forceRenderingOff && s.sharedMaterial != null) parts.Add(s);
            }
            var gone = new HashSet<Transform>(bone.GetComponentsInChildren<Transform>(true));
            var bones = parts.Select(s => s.bones).ToList();
            // Clothes that are already folded, or not on the skeleton yet, have nothing to copy.
            if (!bones.Any(x => x.Any(t => t != null && gone.Contains(t))) || (fold != null && bones.Any(x => x.Contains(fold)))) return false;

            var go = new GameObject("OpusFX limb") { layer = LayersMaskController.ShellsLayer };
            var piece = new Piece { Go = go, Bloody = Plugin.Stumps.Value };
            try
            {
                go.transform.SetPositionAndRotation(bone.position, bone.rotation);
                Transform end = Child("cut", go, bone);
                end.localPosition += Art.Fits[limb].LooseTurn * Vector3.up * .012f; // inside the cut face
                end.localScale = Vector3.zero;
                var copy = new Dictionary<Transform, Transform>();
                Slice cut = SliceOf(b, limb);
                for (int i = 0; i < parts.Count; i++)
                {
                    SkinnedMeshRenderer s = parts[i];
                    if (!bones[i].Any(t => t != null && gone.Contains(t))) continue;
                    var part = new GameObject("part") { layer = b.Root.gameObject.layer };
                    part.transform.SetParent(go.transform, false);
                    var n = part.AddComponent<SkinnedMeshRenderer>();
                    Tailored from = b.Tailor.Find(s.sharedMesh);
                    n.sharedMesh = from != null ? from.Original : s.sharedMesh;
                    if (from != null && !from.Dead && cut != null) b.Tailor.Ask(new LoosePart { Slice = cut, From = from, On = n });
                    n.sharedMaterials = s.sharedMaterials;
                    n.bones = bones[i].Select(t =>
                    {
                        if (t == null || !gone.Contains(t)) return end;
                        if (!copy.TryGetValue(t, out Transform c)) copy[t] = c = Child(t.name, go, t);
                        return c;
                    }).ToArray();
                    n.rootBone = go.transform;
                    n.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.4f);
                    n.lightProbeUsage = s.lightProbeUsage; n.reflectionProbeUsage = s.reflectionProbeUsage; Bridge.SameLayers(s, n);
                    n.shadowCastingMode = ShadowCastingMode.On;
                }
                Plugin.Safe("Limb cut", () => CapLimb(b, limb, go));

                // One capsule from joint to joint, so it lands and rolls like a limb.
                string side = limb == Limb.LeftLeg || limb == Limb.LeftArm || limb == Limb.LeftShin || limb == Limb.LeftHand ? "L" : "R";
                string[] chain = shin ? new[] { "Calf", "Foot", "Toe" } : leg ? new[] { "Thigh1", "Calf", "Foot", "Toe" } : hand ? new[] { "Palm", "Digit31", "Digit33" } : new[] { "Forearm1", "Palm", "Digit21" };
                Vector3 last = bone.position, sum = Vector3.zero; int count = 0;
                for (int i = 1; i < chain.Length; i++)
                {
                    if (!b.Bones.TryGetValue("Base Human" + side + chain[i], out Transform t) || t == null) continue;
                    float length = Vector3.Distance(last, t.position), radius = hand ? .022f : !leg ? .04f : i == 1 && !shin ? .075f : .05f;
                    if (length > .02f)
                    {
                        var c = new GameObject("shape") { layer = go.layer };
                        c.transform.SetParent(go.transform, false);
                        c.transform.position = (last + t.position) * .5f;
                        c.transform.rotation = Quaternion.FromToRotation(Vector3.up, t.position - last);
                        var cap = c.AddComponent<CapsuleCollider>();
                        cap.radius = radius; cap.height = length + radius;
                        sum += c.transform.position; count++;
                    }
                    last = t.position;
                }
                if (count == 0) throw new Exception("no joints found");
                piece.Center = go.transform.InverseTransformPoint(sum / count);
                // The knee of a leg that already lost its shin, or the wrist of an arm that lost its hand.
                Limb below = limb == Limb.LeftLeg ? Limb.LeftShin : limb == Limb.RightLeg ? Limb.RightShin : limb == Limb.LeftArm ? Limb.LeftHand : Limb.RightHand;
                if (!hand && !shin && b.Stumps.TryGetValue(below, out Transform knee) && knee != null && knee.parent != null && copy.TryGetValue(knee.parent, out Transform on))
                {
                    var k = new GameObject("cut face") { layer = knee.gameObject.layer };
                    k.transform.SetParent(on, false); k.transform.localPosition = knee.localPosition; k.transform.localRotation = knee.localRotation; k.transform.localScale = knee.localScale;
                    Art.Dress(k, knee.GetComponent<MeshFilter>().sharedMesh, leg ? "leg" : "arm", null);
                }
                Launch(piece, dir, speed, shin ? 3f : leg ? 5f : hand ? .6f : 2f);
            }
            catch { Remove(piece); throw; }
            return true;
        }

        private static Transform Child(string name, GameObject parent, Transform pose)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent.transform, false);
            t.SetPositionAndRotation(pose.position, pose.rotation);
            t.localScale = pose.lossyScale;
            return t;
        }

        /// The cut end of a loose limb: the same model as the stump, turned around to face the other way.
        private static void CapLimb(Body b, Limb limb, GameObject go)
        {
            Art.Fit fit = Art.Fits[limb];
            Transform t = Art.Put("cut face", fit, go.transform, fit.LooseAt, fit.LooseTurn * Quaternion.Euler(180f, 0f, 0f), b.Root.gameObject.layer, null);
            Slice cut = SliceOf(b, limb);
            if (cut != null) b.Faces.Add(new Face { Slice = cut, On = t.GetComponent<MeshFilter>(), Model = fit.Model, Loose = true });
        }

        // ---------------------------------------------------------------- blood

        private class Bleeder
        {
            internal Body Body; internal Limb Limb; internal Transform Bone; internal float Start, NextDrop, NextSpurt, Power, NextRain; internal float[] Beats; internal int Soaked, Pools; internal Vector3 Last, PoolAt = Vector3.one * 9999f;
        }

        private const float BleedTime = 9f, SpurtTime = 5f;
        private readonly List<Bleeder> _bleeders = new List<Bleeder>();
        private readonly Il2CppSystem.Collections.Generic.List<BodyRenderer> _clothes = new Il2CppSystem.Collections.Generic.List<BodyRenderer>();

        private void StartBleeding(Body b, Limb limb, Transform bone, Vector3 dir)
        {
            float amount = Plugin.BloodAmount.Value;
            if (amount <= 0f || TooFar(bone.position)) return;
            var x = new Bleeder { Body = b, Limb = limb, Bone = bone, Start = Time.time, NextDrop = Time.time + .5f, NextSpurt = Time.time + .5f };
            if (_bleeders.Count < 24) _bleeders.Add(x);
            Spurt(limb == Limb.Head ? Art.Burst : Art.Flow, x, 1f, limb == Limb.Head ? dir : Vector3.zero);
            if (limb == Limb.Head && b.Cut.Contains(Limb.Head)) Plugin.Safe("Neck fountain", () => StartFountain(x));
            if (limb != Limb.Head && (_crowd < 4 || Time.time - _crowdAt > .5f)) Spurt(Art.Burst, x, limb == Limb.LeftLeg || limb == Limb.RightLeg ? .8f : .6f, dir); // the moment it comes off

            // Splatter on whatever is behind and below the part that comes off.
            Vector3 d = dir.sqrMagnitude > .01f ? dir.normalized : Vector3.up;
            if (Blood.Works) { Blood.Burst(bone.position, d, limb == Limb.Head ? 1.7f : 1.2f, limb == Limb.Head); return; }
            int rays = Mathf.RoundToInt((limb == Limb.Head ? 14 : 9) * amount);
            for (int i = 0; i < rays; i++)
            {
                Vector3 way = (d + UnityEngine.Random.insideUnitSphere * .75f + Vector3.down * UnityEngine.Random.Range(0f, .7f)).normalized;
                if (Physics.Raycast(bone.position, way, out RaycastHit hit, 4f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK))
                    Paint(hit, true, UnityEngine.Random.Range(.07f, .3f) * Mathf.Lerp(1f, .55f, hit.distance / 4f));
            }
        }

        private static bool TooFar(Vector3 at) { Camera c = Camera.main; return c == null || (c.transform.position - at).sqrMagnitude > 80f * 80f; }

        /// Which way blood leaves the stump.
        private static Vector3 Outward(Bleeder x)
        {
            if (x.Body.Stumps.TryGetValue(x.Limb, out Transform t) && t != null) return t.up;
            Vector3 v = x.Limb == Limb.LeftLeg || x.Limb == Limb.RightLeg ? Bone(x.Body, "Base HumanPelvis").position - Bone(x.Body, "Base HumanSpine2").position : x.Bone.position - x.Bone.parent.position;
            return v.sqrMagnitude > .0001f ? v.normalized : Vector3.up;
        }

        private static Vector3 Wound(Bleeder x) { return x.Body.Stumps.TryGetValue(x.Limb, out Transform t) && t != null ? t.position + t.up * .015f : x.Bone.position; }

        private void StartFountain(Bleeder x)
        {
            // Less pressure when the head went in stages and the heart had stopped long before.
            x.Power = Plugin.Fountain.Value * (x.Body.Open != null ? .55f : 1f);
            if (x.Power <= .01f || Art.Neck == null || !x.Body.Stumps.TryGetValue(Limb.Head, out Transform neck) || neck == null) { x.Power = 0f; return; }
            x.Beats = Art.Beats();
            Effect go = Art.Neck.Make(neck.position + neck.up * .012f, Quaternion.LookRotation(neck.up, neck.forward), neck.parent);
            Art.Pump(go, x.Beats, x.Power);
            string light = Art.Tint(go, neck.position, false);
            go.Play();
            _fx.Add(new KeyValuePair<GameObject, float>(go.Go, Time.time + Art.PumpTime + 1.6f));
            if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Neck fountain, " + x.Beats.Length + " beats, power " + x.Power.ToString("0.00") + ", " + light);
        }

        /// What the fountain throws up comes down somewhere: follow a few drops and paint where they land.
        private void Rain(Bleeder x)
        {
            float t = Time.time - x.Start;
            if (x.Beats == null || t > Art.PumpTime || Time.time < x.NextRain || !x.Body.Stumps.TryGetValue(Limb.Head, out Transform neck) || neck == null) return;
            float push = Art.Push(x.Beats, t);
            x.NextRain = Time.time + Mathf.Lerp(.30f, .07f, push);
            Vector3 at = neck.position + neck.up * .02f, v = (neck.up + UnityEngine.Random.insideUnitSphere * .22f).normalized * (4.3f * Mathf.Sqrt(x.Power * push) * UnityEngine.Random.Range(.6f, 1.08f));
            for (int i = 0; i < 24; i++)
            {
                Vector3 step = v * .06f + Physics.gravity * (.5f * .06f * .06f);
                if (Physics.Raycast(at, step.normalized, out RaycastHit hit, step.magnitude, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK)) { Paint(hit, UnityEngine.Random.value < .5f, UnityEngine.Random.Range(.05f, .15f)); return; }
                at += step; v += Physics.gravity * .06f;
            }
        }

        private void Spurt(Effect src, Bleeder x, float size, Vector3 dir = default(Vector3))
        {
            if (src == null || _fx.Count >= 14) return;
            Effect go = src.Make(Wound(x), Quaternion.LookRotation((Outward(x) + (dir.sqrMagnitude > .01f ? dir.normalized * .9f : Vector3.zero) + UnityEngine.Random.insideUnitSphere * (src == Art.Burst ? .35f : 0f)).normalized), x.Bone.parent, size * Plugin.SplatSize.Value);
            string light = Art.Tint(go, x.Bone.position, src == Art.Burst);
            go.Play();
            if (Plugin.LogHits.Value && size >= 1f) Plugin.Log.LogInfo("Splat: " + x.Limb + ", " + light);
            _fx.Add(new KeyValuePair<GameObject, float>(go.Go, Time.time + 4f));
        }

        /// Under a body that has come to rest a pool starts to spread.
        private class Leak { internal Body Body; internal Transform Bone; internal float Next, Until, Size, Metres; internal Vector3 Last, Mark, Smeared; internal int Marks, Smears; }
        private readonly List<Leak> _leaks = new List<Leak>();

        /// What he loses in the end, in metres of pool. Shots after death add a little, an open chest or belly empties him.
        private static float Drain(Body b)
        {
            float m = Mathf.Min(1.6f, b.Metres + .03f * Mathf.Min(8, b.Shots)); if (b.Cavities.Count > 0) m = Mathf.Max(m, 1.6f) + .12f * Mathf.Min(2, b.Cavities.Count - 1) + .01f * Mathf.Min(10, b.Shots);
            return Mathf.Min(1.9f, m);
        }

        private void KeepBleeding(Body b)
        {
            if (b.Metres <= 0f || b.Wound == null || b.HalvedAt > 0f) return; float m = Drain(b);
            if (b.Puddle != null && b.Moves < 5 && Blood.Away(b.Puddle, b.Wound.position, .24f) && (Bone(b, "Base HumanPelvis").position - b.PoolHips).sqrMagnitude > .0324f) // an arm that flops over is not enough
            {
                // He rolled or crawled away from it, or somebody dragged him. What is still in him comes out where he is now.
                float gone = Blood.Leave(b.Puddle); b.Puddle = null; b.Moves++; float left = Mathf.Max(.5f, m * Mathf.Sqrt(1f - .8f * gone * gone));
                if (_leaks.Count < 40) _leaks.Add(new Leak { Body = b, Bone = b.Wound, Next = Time.time + .1f, Until = Time.time + 58.9f, Metres = left });
                b.Drained = m; if (Plugin.LogHits.Value) Plugin.Log.LogInfo("He moved, " + (gone * 100f).ToString("0") + "% of his pool stays there, " + left.ToString("0.00") + " m where he is now"); return;
            }
            if (m < b.Drained + .05f) return;
            Leak open = _leaks.FirstOrDefault(x => x.Body == b && x.Metres > 0f); if (open != null) { open.Metres = b.Drained = m; return; }
            float amount = Mathf.Sqrt(Mathf.Max(.2f, Plugin.BloodAmount.Value)); b.Drained = m;
            if (Blood.More(b.Puddle, m * amount, b.Wound.position)) { if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Pool grows to " + m.ToString("0.00") + " m"); return; }
            if (_leaks.Count < 40) _leaks.Add(new Leak { Body = b, Bone = b.Wound, Next = Time.time + .3f, Until = Time.time + 58.9f, Metres = m }); // he was moved: a new one where he lies now
        }

        private void TickLeaks()
        {
            for (int i = _leaks.Count - 1; i >= 0; i--)
            {
                Leak x = _leaks[i];
                if (x.Body.Corpse == null || x.Bone == null || Time.time > x.Until) { _leaks.RemoveAt(i); if (Plugin.LogHits.Value && x.Body.Corpse != null) Plugin.Log.LogInfo("No pool under this body: " + (x.Body.Standing ? "he still stands" : "he never lay still on a floor")); continue; }
                if (Time.time < x.Next) continue;
                x.Next = Time.time + .25f; Vector3 at = x.Bone.position; bool still = (at - x.Last).sqrMagnitude < .0004f; x.Last = at;
                bool crawls = x.Body.Crawls, drags = Time.time - x.Body.CrawlAt < .5f; int floor = EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK;
                if (drags && Plugin.BloodAmount.Value > 0f && !TooFar(at))
                {
                    // He pulls himself through his own blood: a broad smear where the wound drags over the floor, and a thin one from a leg.
                    Vector3 way = at - x.Smeared; way.y = 0f; float gone = way.magnitude;
                    if (x.Smears == 0 || gone > .6f) { x.Smeared = at; x.Smears = Mathf.Max(1, x.Smears); }
                    else if (gone > .13f && x.Smears < 26)
                    {
                        float amount = Mathf.Sqrt(Mathf.Clamp(Plugin.BloodAmount.Value, .2f, 2.5f)), wet = Mathf.Lerp(1f, .72f, x.Smears / 14f); x.Smears++; Vector3 mid = (at + x.Smeared) * .5f + Vector3.Cross(Vector3.up, way / gone) * UnityEngine.Random.Range(-.025f, .025f);
                        if (Physics.Raycast(mid + Vector3.up * .15f, Vector3.down, out RaycastHit under2, 1f, floor)) Blood.Smear(under2, way, UnityEngine.Random.Range(.26f, .36f) * amount * wet, gone * 2.7f); if (Plugin.LogHits.Value && x.Smears == 3) Plugin.Log.LogInfo("Smears his blood over the floor");
                        if (x.Smears % 2 == 0 && x.Body.Bones.TryGetValue(x.Smears % 4 == 0 ? "Base HumanLCalf" : "Base HumanRCalf", out Transform knee) && knee != null && Physics.Raycast(knee.position + Vector3.up * .15f, Vector3.down, out RaycastHit under3, .6f, floor)) Blood.Smear(under3, way, UnityEngine.Random.Range(.07f, .13f) * amount, gone * UnityEngine.Random.Range(2f, 3.4f));
                        x.Smeared = at;
                    }
                }
                if (!still && x.Marks < (crawls ? 40 : 18) && (at - x.Mark).sqrMagnitude > (crawls ? .018f : .05f) && !TooFar(at) && Plugin.BloodAmount.Value > 0f && Physics.Raycast(at + Vector3.up * .1f, Vector3.down, out RaycastHit under, 2.2f, floor) && under.normal.y > .7f)
                {
                    x.Mark = at; x.Marks++; int drops = UnityEngine.Random.Range(crawls ? 2 : 1, crawls ? 5 : 4); float side = crawls ? .2f : .12f;
                    Vector3 mid = under.point; for (int k = 0; k < drops; k++) { under.point = mid + Vector3.ProjectOnPlane(new Vector3(UnityEngine.Random.Range(-side, side), 0f, UnityEngine.Random.Range(-side, side)), under.normal); Paint(under, true, UnityEngine.Random.Range(.035f, .085f) * (crawls ? 2.1f : 1f)); } // drops, so they never take the place of a pool
                }
                if (!still || x.Body.Standing || Time.time - x.Body.CrawlAt < .5f || Time.time < x.Until - 58.8f || !Physics.Raycast(at + Vector3.up * .1f, Vector3.down, out RaycastHit hit, 1.5f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK)) continue;
                _leaks.RemoveAt(i); if (x.Metres > 0f) { x.Body.PoolHips = Bone(x.Body, "Base HumanPelvis").position; x.Body.Puddle = Blood.Bleed(hit, x.Metres * Mathf.Sqrt(Mathf.Max(.2f, Plugin.BloodAmount.Value))) ?? x.Body.Puddle; if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Pool: up to " + x.Metres.ToString("0.00") + " m"); continue; }
                Blood.Pool(hit, x.Size * Mathf.Sqrt(Mathf.Max(.2f, Plugin.BloodAmount.Value)), UnityEngine.Random.Range(22f, 38f));
            }
        }

        private void TickBlood()
        {
            Plugin.Safe("Pools", TickLeaks);
            Plugin.Safe("Wall blood", Blood.Tick);
            float amount = Plugin.BloodAmount.Value;
            for (int i = _bleeders.Count - 1; i >= 0; i--)
            {
                Bleeder x = _bleeders[i];
                float age = Time.time - x.Start, part = age / BleedTime;
                if (part >= 1f || x.Body.Corpse == null || x.Bone == null || amount <= 0f) { _bleeders.RemoveAt(i); continue; }

                // Spurts like a heartbeat, weaker and slower each time.
                if (x.Power > 0f) Rain(x);
                else if (age < SpurtTime && Time.time >= x.NextSpurt)
                {
                    float left = 1f - age / SpurtTime;
                    x.NextSpurt = Time.time + Mathf.Lerp(1.3f, .65f, left);
                    Spurt(Art.Flow, x, Mathf.Lerp(.3f, .85f, left));
                }
                // The pool: many overlapping patches under the stump, spreading outward.
                if (Time.time >= x.NextDrop)
                {
                    x.NextDrop = Time.time + Mathf.Lerp(.22f, .7f, part) / Mathf.Max(.35f, amount);
                    Vector2 off = UnityEngine.Random.insideUnitCircle * Mathf.Lerp(.05f, .38f, Mathf.Sqrt(part)) * Mathf.Sqrt(Mathf.Max(1f, amount));
                    Vector3 from = x.Bone.position + Outward(x) * .1f + new Vector3(off.x, .25f, off.y);
                    if (Blood.Works)
                    {
                        x.NextDrop = Time.time + .4f;
                        Vector3 now = x.Bone.position;
                        if (age > 1f && (now - x.Last).sqrMagnitude < .0025f && (x.PoolAt - now).sqrMagnitude > .3f && x.Pools < 3 && Physics.Raycast(now + Outward(x) * .08f + Vector3.up * .25f, Vector3.down, out RaycastHit floor, 1.8f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK))
                        { x.PoolAt = now; Blood.Pool(floor, UnityEngine.Random.Range(.34f, .52f) * Mathf.Sqrt(amount) * (x.Pools++ > 0 ? .7f : 1f), UnityEngine.Random.Range(16f, 26f)); }
                        x.Last = now;
                    }
                    else if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 1.8f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK))
                        Paint(hit, false, Mathf.Lerp(.12f, .36f, Mathf.Sqrt(part)) * UnityEngine.Random.Range(.8f, 1.1f));
                }
                // Clothes around the cut. Late, because the game redresses a body right after death and that would wash it off.
                if (x.Soaked < 3 && age > 1.2f + x.Soaked * .8f) { x.Soaked++; Plugin.Safe("Soaked clothes", () => Soak(x)); }
            }
            foreach (Piece p in _pieces) if (p.Bloody && !p.Pooled && p.Marks < 14 && (p.Frozen || Time.time >= p.NextMark)) Trail(p);
        }

        private void Soak(Bleeder x)
        {
            Effects fx = Singleton<Effects>.Instance;
            if (fx == null || x.Body.Skin == null) return;
            _clothes.Clear();
            x.Body.Skin.GetBodyRenderersNonAlloc(_clothes);
            Vector3 inward = -Outward(x), side = Vector3.Cross(inward, UnityEngine.Random.onUnitSphere).normalized;
            fx.PlayerMeshesHit(_clothes, x.Bone.position + inward * (.06f + x.Soaked * .05f) + side * .08f, -side);
        }

        /// Loose arms and legs leave marks where they roll, and a small pool where they stop.
        private static void Trail(Piece p)
        {
            if (p.Go == null || p.Marks >= 14 || Plugin.BloodAmount.Value <= 0f) return;
            Vector3 at = p.Go.transform.TransformPoint(p.Center);
            if (p.Frozen)
            {
                if (p.Pooled) return;
                p.Pooled = true;
                for (int i = 0; i < 4; i++) Drop(at + Vector3.Scale(UnityEngine.Random.insideUnitSphere, new Vector3(.15f, 0f, .15f)), UnityEngine.Random.Range(.12f, .24f));
                return;
            }
            if (Time.time < p.NextMark || (at - p.LastMark).sqrMagnitude < .06f) return;
            p.NextMark = Time.time + .1f;
            if (Drop(at, UnityEngine.Random.Range(.06f, .16f))) { p.LastMark = at; p.Marks++; }
        }

        private static bool Drop(Vector3 at, float size)
        {
            if (!Physics.Raycast(at + Vector3.up * .1f, Vector3.down, out RaycastHit hit, .5f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK)) return false;
            Paint(hit, false, size);
            return true;
        }

        // The game's own blood marks, with a size of our choosing.

        private static void Paint(RaycastHit hit, bool splatter, float size)
        {
            if (Blood.Mark(hit, splatter, size)) return;
            Effects fx = Singleton<Effects>.Instance;
            DeferredDecalRenderer d = fx != null ? fx.DeferredDecals : null;
            if (d == null) return;
            DeferredDecalRenderer.SingleDecal own = splatter ? d._environmentBlood : d._bleedingDecal;
            if (own == null || own.DecalMaterial == null) return;
            Il2CppSystem.Collections.Generic.Dictionary<Material, DeferredDecalRenderer.ManagedMesh> meshes = d._meshesDict;
            if (!meshes.TryGetValue(own.DecalMaterial, out DeferredDecalRenderer.ManagedMesh mesh))
            {
                // First blood of the raid: let the game set its material up, that also draws one normal mark.
                if (splatter) d.EmitBloodOnEnvironment(hit.point, hit.normal); else d.EmitBleeding(hit.point, hit.normal);
                return;
            }
            Vector2 old = own.DecalSize;
            own.DecalSize = new Vector2(size, size);
            try { d.AddCubeToMesh(hit.point, hit.normal, mesh, own, d._decalProjectorHeight); }
            finally { own.DecalSize = old; }
        }

        // ---------------------------------------------------------------- helmet

        private void KnockHelmet(Body b, Vector3 dir)
        {
            if (!Plugin.Helmets.Value || b.Helmet != null || b.Skin == null || b.Skin.SlotViews == null) return;
            if (!b.Skin.SlotViews.TryGetByKey(EquipmentSlot.Headwear, out PlayerBody.SlotView view) || view == null || view.Renderers == null) return;
            Slot slot = b.Skin.Equipment != null ? b.Skin.Equipment.GetSlot(EquipmentSlot.Headwear) : null;
            if (slot == null || slot.ContainedItem == null) return;

            var farLods = new HashSet<Renderer>();
            foreach (Renderer r in view.Renderers)
            {
                LODGroup g = r != null ? r.GetComponentInParent<LODGroup>() : null;
                if (g == null) continue;
                LOD[] lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (Renderer x in lods[i].renderers) if (x != null) farLods.Add(x);
                if (lods.Length > 0) foreach (Renderer x in lods[0].renderers) farLods.Remove(x);
            }

            Transform head = Bone(b, "Base HumanHead");
            var piece = new Piece { Go = new GameObject("OpusFX helmet") { layer = LayersMaskController.ShellsLayer } };
            piece.Go.transform.SetPositionAndRotation(head.position, head.rotation);
            var box = new Bounds(); bool any = false;
            foreach (Renderer r in view.Renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || farLods.Contains(r)) continue;
                Mesh mesh = null;
                if (r.As<SkinnedMeshRenderer>() is SkinnedMeshRenderer s && s.sharedMesh != null) { mesh = new Mesh(); s.BakeMesh(mesh, true); piece.Baked.Add(mesh); }
                else if (r.As<MeshRenderer>() != null) { var f = r.GetComponent<MeshFilter>(); mesh = f != null ? f.sharedMesh : null; }
                if (mesh == null) continue;
                var part = new GameObject("part") { layer = piece.Go.layer };
                part.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                part.transform.localScale = r.transform.lossyScale;
                part.transform.SetParent(piece.Go.transform, true);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                Bounds m = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = piece.Go.transform.InverseTransformPoint(part.transform.TransformPoint(corner));
                    if (any) box.Encapsulate(p); else { box = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            if (!any || box.size.magnitude > 1.5f) { Remove(piece); return; }
            // Turn around the helmet's own middle, not around the neck.
            var col = piece.Go.AddComponent<BoxCollider>();
            col.center = box.center; col.size = box.size * .85f;
            foreach (Renderer r in view.Renderers) if (r != null) Hide(b, r);
            b.Helmet = piece; b.HelmetSlot = slot; b.HelmetItem = slot.ContainedItem;
            Launch(piece, dir, 2.5f, 1.5f);
        }

        // ---------------------------------------------------------------- loose pieces

        private void Launch(Piece p, Vector3 dir, float speed, float mass)
        {
            Vector3 d = dir.sqrMagnitude > .01f ? dir.normalized : Vector3.up;
            p.Rb = p.Go.AddComponent<Rigidbody>();
            p.Rb.mass = mass; p.Rb.angularDrag = .4f; p.Rb.maxDepenetrationVelocity = 2f;
            p.Rb.interpolation = RigidbodyInterpolation.Interpolate;
            p.Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            p.Rb.velocity = d * speed * UnityEngine.Random.Range(.6f, 1.1f) + Vector3.up * UnityEngine.Random.Range(1f, 2.2f) + UnityEngine.Random.insideUnitSphere * .8f;
            p.Rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 7f;
            PhysicsExtensions.UpdateController.SupportRigidbody(p.Rb);
            p.FreezeAt = Time.time + 12f;
            _pieces.Add(p);
            while (_pieces.Count > Mathf.Max(1, Plugin.MaxPieces.Value)) { Remove(_pieces[0]); }
        }

        private static void Freeze(Piece p)
        {
            if (p.Frozen || p.Rb == null) return;
            p.Frozen = true;
            PhysicsExtensions.UpdateController.UnsupportRigidbody(p.Rb);
            p.Rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            p.Rb.isKinematic = true;
        }

        private void Remove(Piece p)
        {
            _pieces.Remove(p);
            if (p.Rb != null) Freeze(p);
            foreach (Mesh m in p.Baked) if (m != null) UnityEngine.Object.Destroy(m);
            p.Baked.Clear();
            if (p.Go != null) UnityEngine.Object.Destroy(p.Go);
        }

        // ---------------------------------------------------------------- body reactions

        private bool HollywoodPushes()
        {
            if (_hfxPushes.HasValue) return _hfxPushes.Value;
            bool on = false;
            if (IL2CPPChainloader.Instance.Plugins.TryGetValue("com.janky.hollywoodfx", out PluginInfo info) && info.Instance is BasePlugin other)
                foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> k in other.Config)
                    if (k.Key.Key.StartsWith("Enable Ragdoll Effects") && k.Value.BoxedValue is bool v) on = v;
            Plugin.Log.LogInfo(on ? "HollywoodFX already moves bodies on bullet hits, leaving that to it." : "Moving bodies on bullet hits.");
            _hfxPushes = on;
            return on;
        }

        /// Returns false while the body is still busy settling, so it is tried again next frame.
        private static bool TryPush(Push p)
        {
            Body b = p.Body;
            CorpseRagdoll r = b.Corpse != null ? b.Corpse.Ragdoll : null;
            if (r == null || r._rigidbodySpawners == null) return true;
            if (r._isPhysicsDone)
            {
                Net.Free(b); int have = r._rigidbodySpawners.Count(s => s != null && s.Rigidbody != null);
                if (have == 0) { if (!Bare(b, r)) return false; Again(b, r); }         // fully put away: let the game set it up again
                else if (have < r._rigidbodySpawners.Length) return false;             // being put away right now
                else if (b.AwakeUntil <= 0f)                                           // settled but still assembled: just unfreeze it
                {
                    foreach (RigidbodySpawner s in r._rigidbodySpawners)
                    {
                        s.Rigidbody.isKinematic = false;
                        s.Rigidbody.collisionDetectionMode = r._collisionDetectionMode;
                        PhysicsExtensions.UpdateController.SupportRigidbody(s.Rigidbody);
                    }
                    b.AwakeSince = Time.time; b.AwakeUntil = Time.time + 8f;
                }
            }
            if (Shared.On && b.Share != null && b.Share.Theirs) return true; // the push happens where he is worked out, here it would only pull at him
            foreach (RigidbodySpawner s in r._rigidbodySpawners)
            {
                Rigidbody rb = s != null ? s.Rigidbody : null;
                if (rb == null || rb.isKinematic || b.Loose.Contains(s)) continue;
                if (p.Half != null)
                {
                    bool up = b.Bones.TryGetValue(Waist.Upper, out Transform top) && s.transform.IsChildOf(top); Vector3 off = (rb.worldCenterOfMass - p.Half.From); off.y = 0f; off = off.sqrMagnitude > .001f ? off.normalized : UnityEngine.Random.onUnitSphere;
                    rb.AddForce((up ? off * 2.8f + Vector3.up * 4.6f : off * 1.1f + Vector3.up * .7f) * (p.Half.Power * Plugin.BlastForce.Value), ForceMode.VelocityChange);
                    if (up) rb.AddTorque(Vector3.Cross(Vector3.up, off) * (3.5f * p.Half.Power), ForceMode.VelocityChange);
                    continue;
                }
                if (p.Blast != null)
                {
                    Vector3 away = rb.worldCenterOfMass - p.Blast.Pos;
                    float near = 1f - Mathf.Clamp01(away.magnitude / p.Blast.Radius);
                    rb.AddForce((away.normalized + Vector3.up * .6f) * (Mathf.Lerp(.8f, 6.5f, near) * Plugin.BlastForce.Value), ForceMode.VelocityChange);
                }
                else if (s.name == p.Bone) rb.AddForceAtPosition(p.Force, p.Point, ForceMode.Impulse);
            }
            return true;
        }

        /// Freezes a body again that TryPush unfroze.
        private static void Settle(Body b)
        {
            if (b.AwakeUntil <= 0f || Time.time < b.AwakeSince + 1f) return;
            CorpseRagdoll r = b.Corpse.Ragdoll;
            if (r == null || !r._isPhysicsDone) { b.AwakeUntil = 0f; return; } // restarted by the game or HollywoodFX, they finish it
            if (b.Up || Adrift(b) || Time.time < b.AwakeUntil && r._rigidbodySpawners.Any(s => s != null && s.Rigidbody != null && !s.Rigidbody.IsSleeping())) return;
            b.AwakeUntil = 0f;
            foreach (RigidbodySpawner s in r._rigidbodySpawners) if (s != null && s.Rigidbody != null) r.StopRigidbody(s.Rigidbody);
        }

        // ---------------------------------------------------------------- putting things back

        private static void Hide(Body b, Renderer r)
        {
            if (r.forceRenderingOff) return;
            r.forceRenderingOff = true;
            b.Hidden.Add(r);
        }

        private void Sweep()
        {
            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                Piece p = _pieces[i];
                if (p.Go == null) { Remove(p); continue; }
                if (!p.Frozen && (p.Rb.IsSleeping() || Time.time > p.FreezeAt)) Freeze(p);
            }
            for (int i = _fx.Count - 1; i >= 0; i--)
                if (_fx[i].Key == null || Time.time > _fx[i].Value) { if (_fx[i].Key != null) UnityEngine.Object.Destroy(_fx[i].Key); _fx.RemoveAt(i); }

        }
        private readonly List<int> _round = new List<int>(); private int _turn;
        private void SweepNext()
        {
            if (_turn >= _round.Count) { _round.Clear(); _round.AddRange(_bodies.Keys); _turn = 0; if (_round.Count == 0) return; }
            int key = _round[_turn++]; if (!_bodies.TryGetValue(key, out Body b)) return;
            if (b.Corpse == null || b.Root == null) { _bodies.Remove(key); Restore(b); return; }
            if (Time.time < b.NextSweep) return; bool calm = Time.time - Mathf.Max(b.Born, b.ShotAt) > 15f; b.NextSweep = Time.time + (calm ? .6f : .2f);
            if (!b.Asked && Time.time - b.ShotAt > 2.5f) { b.Asked = true; if (Plugin.LogHits.Value) Plugin.Log.LogInfo("This body: " + b.Shots + " shots, " + b.Tailor.Past.Count + " wounds, " + b.Cavities.Count + " openings, " + b.Tailor.Missed.Count + " found no cloth, " + b.NoBone + " near no bone, " + b.Beyond + " over the limit, " + b.Tailor.Holes.Count + " waiting, " + b.Cut.Count + " parts off" + (b.Tailor.Reading ? ", still reading" : "") + (TooFar(b.Root.position) ? ", too far" : "")); }
            {
                Plugin.Safe("Bleeding on", () => KeepBleeding(b)); if (Time.time < b.SlowUntil) Refresh(b);
                Plugin.Safe("Put away", () => Note(b)); Plugin.Safe("Falling on", () => Fly(b)); if (Net.On && b.Own && !b.Finished) Plugin.Safe("Body at rest", () => Net.Finish(b)); Settle(b);
                if (b.HoleCount > 0 || b.Tailor.Any || b.Cut.Count > 0) { b.Tailor.Check(b.Root, () => Skins(b)); if (Time.time >= b.NextKeep) { b.NextKeep = Time.time + (calm ? 1.5f : _bodies.Count > 6 ? 1.2f : .4f); Plugin.Safe("Clothes", () => Keep(b)); } }
                // Gear that was looted off the body goes back to the game's pool, so it has to be visible again.
                for (int i = b.Hidden.Count - 1; i >= 0; i--)
                {
                    Renderer r = b.Hidden[i];
                    if (r != null && r.transform.IsChildOf(b.Root)) continue;
                    if (r != null) r.forceRenderingOff = false;
                    b.Hidden.RemoveAt(i);
                }
                // Helmet taken from the inventory: the one on the floor goes too.
                if (b.Helmet != null && b.Helmet.Go != null && b.HelmetSlot.ContainedItem != b.HelmetItem) Remove(b.Helmet);
            }
        }

        private void Restore(Body b)
        {
            b.Tailor.Leave();
            if (b.Next != null) { b.Next.Drop(); b.Next = null; }
            Plugin.Safe("Whole again", b.Tailor.Undo);
            foreach (Renderer r in b.Hidden) if (r != null) r.forceRenderingOff = false;
            foreach (Collider c in b.Colliders) if (c != null) c.enabled = true;
            foreach (RigidbodySpawner s in b.Loose)
            {
                Rigidbody rb = s != null ? s.Rigidbody : null;
                if (rb == null) continue;
                rb.useGravity = s.useGravity; rb.drag = s.drag; rb.angularDrag = s.angularDrag;
            }
            foreach (Gut g in b.Guts) g.Dispose();
            b.Guts.Clear();
            foreach (GameObject g in b.Extras) if (g != null) UnityEngine.Object.Destroy(g);
            if (b.Helmet != null) Remove(b.Helmet);
        }

        internal void Clear()
        {
            foreach (Body b in _bodies.Values) Plugin.Safe("Restore body", () => Restore(b));
            foreach (IDying v in _dying) v.Dispose();
            _dying.Clear(); _bodies.Clear(); _wounds.Clear(); _marks.Clear(); _bleeders.Clear(); _leaks.Clear(); Strand.Clear(); Gore.Forget(); Blood.Forget(); Net.Forget(); Shared.Forget(); Paces.Forget(); _falls.Clear(); _deaths.Clear(); _heavy.Clear(); _soon.Clear(); _blasts.Clear(); _pushes.Clear();
            _later.Clear(); HeadShop.Clear(); Tailor.Forget();
            while (_pieces.Count > 0) Remove(_pieces[0]);
            foreach (KeyValuePair<GameObject, float> f in _fx) if (f.Key != null) UnityEngine.Object.Destroy(f.Key);
            _fx.Clear(); _hfxPushes = null; Effect.Clear();
        }
    }
}
