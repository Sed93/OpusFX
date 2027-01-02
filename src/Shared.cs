// OpusFX - one fall for everybody. One PC works out how a body goes down and the others follow it.
// This file knows nothing about Fika, that is in Link.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Vector3 = OpusFX.Vector3;
using Quaternion = OpusFX.Quaternion;

namespace OpusFX
{
    /// Where the twelve big parts of a body are at one moment, and small enough to send.
    internal sealed class Pose12
    {
        internal const int Count = 12; internal const ushort Torn = 1 << 12;
        internal int Body; internal ushort Turn; internal float Time; internal bool End; internal ushort Mask;
        internal readonly Vector3[] P = new Vector3[Count]; internal readonly Quaternion[] Q = new Quaternion[Count];
        internal bool Has(int i) { return (Mask >> i & 1) != 0; }

        /// A place next to the hips, in millimetres.
        internal static short Short(float metres) { return (short)Mathf.Clamp(Mathf.RoundToInt(metres * 1000f), -32000, 32000); }
        internal static float Long(short mm) { return mm / 1000f; }

        /// A turn in four bytes: the biggest of the four numbers follows from the other three.
        internal static uint Small(Quaternion q)
        {
            float[] v = { q.x, q.y, q.z, q.w }; int big = 0; for (int i = 1; i < 4; i++) if (Mathf.Abs(v[i]) > Mathf.Abs(v[big])) big = i;
            float sign = v[big] < 0f ? -1f : 1f; uint r = (uint)big; for (int i = 0; i < 4; i++) if (i != big) r = r << 10 | (uint)Mathf.Clamp(Mathf.RoundToInt((v[i] * sign / .70711f * .5f + .5f) * 1023f), 0, 1023);
            return r;
        }
        internal static Quaternion Big(uint r)
        {
            var v = new float[4]; int big = (int)(r >> 30); float sum = 0f; int shift = 20;
            for (int i = 0; i < 4; i++) if (i != big) { v[i] = ((r >> shift & 1023) / 1023f - .5f) * 2f * .70711f; sum += v[i] * v[i]; shift -= 10; }
            v[big] = Mathf.Sqrt(Mathf.Max(0f, 1f - sum)); return new Quaternion(v[0], v[1], v[2], v[3]);
        }
    }

    /// What came in about one body. Played a moment late, so there is always a next one to move to.
    internal sealed class Track
    {
        internal const float Late = .09f;
        private readonly List<Pose12> _all = new List<Pose12>(); private float _clock; private bool _any;
        internal float Heard; internal int Took;
        internal Pose12 Last { get { return _all.Count > 0 ? _all[_all.Count - 1] : null; } }

        internal void Add(Pose12 p, float now)
        {
            float off = now - p.Time; if (!_any) { _clock = off; _any = true; } else _clock = off < _clock ? off : _clock + (off - _clock) * .02f; // the quickest one tells how far apart the clocks are
            Heard = now; Took++; int i = _all.Count; while (i > 0 && _all[i - 1].Time > p.Time) i--; if (i > 0 && _all[i - 1].Time == p.Time) { _all[i - 1].End |= p.End; return; }
            _all.Insert(i, p); while (_all.Count > 40) _all.RemoveAt(0);
        }

        internal bool Over(float now) { Pose12 l = Last; return l != null && l.End && now - _clock - Late >= l.Time; }

        /// Two poses and how far we are between them.
        internal bool At(float now, out Pose12 a, out Pose12 b, out float t)
        {
            a = b = null; t = 0f; if (_all.Count == 0) return false; float at = now - _clock - Late;
            while (_all.Count > 2 && _all[1].Time < at - .5f) _all.RemoveAt(0);
            int i = 0; while (i < _all.Count && _all[i].Time <= at) i++;
            if (i == 0) { a = b = _all[0]; return true; }
            if (i == _all.Count) { a = b = _all[i - 1]; return true; }
            a = _all[i - 1]; b = _all[i]; t = (at - a.Time) / Mathf.Max(.0001f, b.Time - a.Time); return true;
        }
    }

    /// Strength that can be switched off: a body that follows somebody else's has none of its own.
    internal static class Muscle
    {
        internal static bool Off;
        internal static void Push(this Rigidbody r, Vector3 f, ForceMode m = ForceMode.Force) { if (!Off) r.AddForce(f, m); }
        internal static void Twist(this Rigidbody r, Vector3 f, ForceMode m = ForceMode.Force) { if (!Off) r.AddTorque(f, m); }
        internal static void PushAt(this Rigidbody r, Vector3 f, Vector3 at, ForceMode m = ForceMode.Force) { if (!Off) r.AddForceAtPosition(f, at, m); }
    }

    /// One body, as seen by everybody in the raid.
    internal sealed class Share
    {
        internal int Id; internal ushort Turn; internal bool Mine, Theirs, Ended, Known; internal float ClaimAt, Since, NextSend, CalmSince, Started; internal Action Later; internal Track Track; internal Rigidbody[] Rb; internal Transform[] Bone;
        internal Vector3[] Rest; internal readonly Vector3[] P = new Vector3[Pose12.Count]; internal readonly Quaternion[] Q = new Quaternion[Pose12.Count]; internal readonly bool[] Can = new bool[Pose12.Count]; internal int Mended; internal float OtherHit = -9f; internal bool Stuck; internal bool[] Gone = new bool[Pose12.Count]; internal int GoneSeen; internal Vector3 Lay; internal int Sent; internal float Miss, Worst; internal int Steps;
        /// Being pulled along right now.
        internal bool Pulled { get { return Theirs && !Ended; } }
    }

    internal interface IKnob { BepInEx.Configuration.ConfigEntryBase Base { get; } float Number { get; } void Force(float? n); }

    /// One setting. The player's own, unless the host has another.
    internal sealed class Knob<V> : IKnob
    {
        internal readonly BepInEx.Configuration.ConfigEntry<V> Entry; private bool _forced; private V _host;
        internal Knob(BepInEx.Configuration.ConfigEntry<V> e) { Entry = e; }
        internal V Value { get { return _forced && Plugin.SameFalls.Entry.Value ? _host : Entry.Value; } }
        public BepInEx.Configuration.ConfigEntryBase Base { get { return Entry; } }
        public float Number { get { object v = Entry.Value; return v is bool b ? (b ? 1f : 0f) : Convert.ToSingle(v); } }
        public void Force(float? n) { _forced = n.HasValue; if (n.HasValue) _host = typeof(V) == typeof(bool) ? (V)(object)(n.Value > .5f) : typeof(V) == typeof(int) ? (V)(object)(int)Math.Round(n.Value) : (V)(object)n.Value; }
    }

    /// The settings that decide what happens, and not just how it looks here. In a raid with others those of the host count.
    internal static class Rules
    {
        private static IKnob[] _all = new IKnob[0];
        internal static void Set(params IKnob[] all) { _all = all; }
        internal static IEnumerable<BepInEx.Configuration.ConfigEntryBase> Entries { get { return _all.Select(k => k.Base); } }
        internal static float[] Now() { return _all.Select(k => k.Number).ToArray(); }
        internal static void Take(float[] v)
        {
            if (v == null || v.Length != _all.Length) { Plugin.Log.LogWarning("The settings of the host do not fit."); return; }
            int other = 0; for (int i = 0; i < v.Length; i++) { if (float.IsNaN(v[i]) || float.IsInfinity(v[i])) return; if (Mathf.Abs(v[i] - _all[i].Number) > .0001f) other++; }
            for (int i = 0; i < v.Length; i++) _all[i].Force(v[i]);
            Plugin.Log.LogInfo("The settings of the host count now, " + (other == 0 ? "they are the same as yours." : other + " are different from yours. Yours come back after the raid."));
        }
        internal static void Own() { foreach (IKnob k in _all) k.Force(null); }
    }

    internal static class Shared
    {
        private static readonly string[] Names = { "Pelvis", "Spine2", "Spine3", "Head", "LUpperarm", "RUpperarm", "LForearm1", "RForearm1", "LThigh1", "RThigh1", "LCalf", "RCalf" };
        /// Which part hangs on which.
        private static readonly int[] On1 = { -1, 0, 1, 2, 2, 2, 4, 5, 0, 0, 8, 9 };
        private const float Every = .04f, Longest = 60f;

        /// Somebody is there to share with. Filled in by Link.
        internal static bool Ready; internal static int Heads = 1; internal static Action<Pose12> Send; internal static Action<Cut> Say;
        internal static bool On { get { return Ready && Send != null && Plugin.SameFalls.Value; } }

        private static readonly Dictionary<int, Body> _by = new Dictionary<int, Body>(); private static readonly Dictionary<int, List<Pose12>> _early = new Dictionary<int, List<Pose12>>();
        private static readonly Dictionary<int, List<Cut>> _cuts = new Dictionary<int, List<Cut>>();
        internal static void Forget() { _by.Clear(); _early.Clear(); _cuts.Clear(); }

        // ---- what comes off

        /// Something that came off a body: an arm or a leg by its number, or one of these two.
        internal const int HalfHead = 20, InTwo = 21;
        internal struct Cut { internal int Body, What, Seed; internal Vector3 Dir; internal float Power; }

        /// May it be decided here what happens to this body? Only on the PC that is in charge of it.
        internal static bool May(Body b) { return !On || b.Share == null || b.Share.Mine; }

        internal static void Roll(int seed, Action a) { if (seed == 0) { a(); return; } UnityEngine.Random.InitState(seed); try { a(); } finally { UnityEngine.Random.InitState(Environment.TickCount ^ seed); } }
        /// Does it with dice the others can throw again, so a stump looks the same everywhere.
        internal static void Same(Body b, Action<int> a, Action<int> after) { int seed = On ? UnityEngine.Random.Range(1, int.MaxValue) : 0; Roll(seed, () => a(seed)); after(seed); }
        internal static void Tell(Body b, int what, Vector3 dir, float power, int seed)
        {
            if (!On || Say == null) return; var c = new Cut { What = what, Dir = dir, Power = power, Seed = seed };
            if (b.Share == null) { if (b.Untold.Count < 12) b.Untold.Add(c); return; } // hit in the moment he died, he has no number yet
            if (b.Share.Mine) { c.Body = b.Share.Id; Say(c); }
        }

        internal static void Got(Cut c)
        {
            if (!On) return; if (_by.TryGetValue(c.Body, out Body b) && b.Share != null && b.Share.Known) { Plugin.Safe("Cut from a player", () => Plugin.I.Bodies.Told(b, c.What, c.Dir, c.Power, c.Seed)); return; }
            if (!_cuts.TryGetValue(c.Body, out List<Cut> l)) { if (_cuts.Count > 30) _cuts.Clear(); _cuts[c.Body] = l = new List<Cut>(); } if (l.Count < 12) l.Add(c);
        }

        /// The same dice for everybody: who dies here staggers, groans and holds himself the same way on every PC.
        internal static void Dice(int id, int luck, Action a)
        {
            if (id == 0) { a(); return; }
            // His number in the raid alone is not enough: those are the same in every raid, and so was what happened to the first ten.
            uint h = (uint)(luck != 0 ? luck : id * 7919 + 17); h ^= h >> 16; h *= 0x85ebca6b; h ^= h >> 13; h *= 0xc2b2ae35; h ^= h >> 16; UnityEngine.Random.InitState((int)h); try { a(); } finally { UnityEngine.Random.InitState(Environment.TickCount ^ id * 31); }
        }

        internal static void Born(Body b, int id, bool mine, float metres)
        {
            if (id == 0) return; float now = Time.time; b.Share = new Share { Id = id, CalmSince = now, Started = now }; _by[id] = b; Plugin.Safe("Measuring a body", () => { if (Find(b, b.Share)) Measure(b.Share); });
            // Whoever shot him works it out. Nobody of us? Then the one who stands closest, and the others hear of it before it is their turn.
            if (mine) Claim(b); else b.Share.ClaimAt = now + Mathf.Min(1f, .25f + metres * .004f);
        }

        /// He is ready for what others said about him already.
        internal static void Known(Body b)
        {
            Share s = b.Share; if (s == null) return; s.Known = true;
            foreach (Cut u in b.Untold) { Cut c = u; c.Body = s.Id; if (On && Say != null) Say(c); } b.Untold.Clear();
            if (_early.TryGetValue(s.Id, out List<Pose12> l)) { _early.Remove(s.Id); foreach (Pose12 p in l) Got(p); }
            if (_cuts.TryGetValue(s.Id, out List<Cut> k)) { _cuts.Remove(s.Id); foreach (Cut c in k) Got(c); }
        }

        private static void Now(Share s) { Action a = s.Later; s.Later = null; if (a != null) a(); }

        /// From now on this PC says how he moves.
        internal static void Claim(Body b)
        {
            Share s = b.Share; if (s == null) return; s.ClaimAt = 0f; if (!On) { Now(s); return; } if (s.Mine) { s.Ended = false; s.Started = s.CalmSince = Time.time; return; }
            s.Turn++; s.Mine = true; s.Theirs = false; s.Ended = false; s.Track = null; s.Sent = 0; s.NextSend = 0f; s.Started = s.CalmSince = Time.time;
            if (!b.Up && s.Known) { b.Limp = b.CalmSince = Time.time; b.Tip = Vector3.zero; } // from here on he falls by our rules
            Now(s);
        }

        /// Who shoots him says how he moves. Two at once do not take him from each other with every bullet: the one who has him keeps him while he goes on shooting.
        internal static void Hit(Body b, bool mine, bool player)
        {
            Share s = b.Share; float now = Time.time; if (!mine) { if (player) s.OtherHit = now; return; }
            if (s.Pulled && now - s.OtherHit < 1.5f) return; Claim(b);
        }

        internal static void Got(Pose12 p)
        {
            if (!On) return;
            if (!_by.TryGetValue(p.Body, out Body b) || b.Share == null || !b.Share.Known)
            {
                if (!_early.TryGetValue(p.Body, out List<Pose12> l)) { if (_early.Count > 30) _early.Clear(); _early[p.Body] = l = new List<Pose12>(); }
                if (l.Count < 60) l.Add(p); return; // he still lives here, for a moment
            }
            Share s = b.Share; if (p.Turn < s.Turn) return; float now = Time.time;
            if (s.Mine || !s.Theirs || p.Turn > s.Turn || s.Track == null) { s.Mine = false; s.Theirs = true; s.Turn = p.Turn; s.ClaimAt = 0f; s.Track = new Track(); s.Since = now; s.Miss = s.Worst = 0f; s.Steps = 0; s.Ended = false; Now(s); }
            if (s.Ended && !p.End) { s.Ended = false; s.Since = now; }
            s.Track.Add(p, now);
        }

        private static bool Find(Body b, Share s)
        {
            if (s.Bone == null) { s.Bone = new Transform[Pose12.Count]; for (int i = 0; i < Pose12.Count; i++) s.Bone[i] = b.Bones.TryGetValue("Base Human" + Names[i], out Transform t) ? t : null; }
            if (s.Rb == null) s.Rb = new Rigidbody[Pose12.Count]; if (s.Bone[0] == null) return false;
            // What came off is only still there for the game, nobody sees it. It must not count, or pull at the rest.
            if (s.GoneSeen != b.Loose.Count) { s.GoneSeen = b.Loose.Count; for (int i = 1; i < Pose12.Count; i++) if (s.Bone[i] != null) foreach (RigidbodySpawner l in b.Loose) if (l != null && l.transform == s.Bone[i]) { s.Gone[i] = true; s.Rb[i] = null; } }
            for (int i = 0; i < Pose12.Count; i++) if (s.Rb[i] == null && s.Bone[i] != null && !s.Gone[i]) { RigidbodySpawner p = s.Bone[i].GetComponent<RigidbodySpawner>(); if (p != null && !b.Loose.Contains(p)) s.Rb[i] = p.Rigidbody; }
            return true;
        }

        /// How far the parts are from each other as long as nothing pulls at them.
        private static void Measure(Share s)
        {
            s.Rest = new Vector3[Pose12.Count]; for (int i = 1; i < Pose12.Count; i++) if (s.Bone[i] != null && s.Bone[On1[i]] != null) s.Rest[i] = Quaternion.Inverse(s.Bone[On1[i]].rotation) * (s.Bone[i].position - s.Bone[On1[i]].position);
        }

        /// Nobody gets longer than he is: a part that was pulled out of its joint goes back in.
        private static void Together(Body b, Share s)
        {
            if (s.Rest == null) return;
            for (int i = 1; i < Pose12.Count; i++)
            {
                Transform t = s.Bone[i], on = s.Bone[On1[i]]; if (t == null || on == null || s.Gone[i] || s.Gone[On1[i]] || (i == 1 && b.HalvedAt > 0f)) continue;
                Vector3 at = on.position + on.rotation * s.Rest[i]; if ((t.position - at).sqrMagnitude < .0144f) continue;
                t.position = at; s.Mended++; Rigidbody r = s.Rb[i], h = s.Rb[On1[i]]; if (r == null) continue; r.position = at; if (!r.isKinematic) r.velocity = h != null && !h.isKinematic ? h.velocity : Vector3.zero;
            }
        }

        /// Last thing in every step of the physics.
        internal static void Fixed(float dt)
        {
            if (_by.Count == 0) return; float now = Time.time;
            foreach (Body b in _by.Values)
            {
                Share s = b.Share; if (s == null || b.Corpse == null) continue;
                if (s.ClaimAt > 0f && now >= s.ClaimAt) Claim(b);
                if (s.Mine && !s.Ended) Plugin.Safe("Sending a fall", () => Tell(b, s, now));
                else if (s.Mine && now >= s.NextSend) { s.NextSend = now + .5f; if (s.Bone != null && s.Bone[0] != null && Vector3.Distance(s.Bone[0].position, s.Lay) > .06f && Ground(s)) { s.Ended = false; s.Started = s.CalmSince = now; } } // a grenade, or the floor gave way
                else if (s.Pulled) Plugin.Safe("Following a fall", () => Pull(b, s, now, dt));
            }
        }

        /// When somebody leaves the raid his map goes first and his bodies drop into nothing. That is not news for anybody else.
        private static bool Ground(Share s) { return Physics.Raycast(s.Bone[0].position + Vector3.up * .5f, Vector3.down, out RaycastHit _, 40f, EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK); }

        private static void Tell(Body b, Share s, float now)
        {
            if (now < s.NextSend || !On || !Find(b, s)) return; s.NextSend = now + Every; if (s.Sent % 5 == 0 && !Ground(s)) return;
            float fast = 0f; foreach (Rigidbody r in s.Rb) if (r != null && !r.isKinematic) fast = Mathf.Max(fast, ((Vector3)r.velocity).sqrMagnitude); if (fast > .01f || b.Up || b.Standing || b.Tall) s.CalmSince = now;
            bool end = now - s.CalmSince > .8f || now - s.Started > Longest;
            if (end) Together(b, s);
            var p = new Pose12 { Body = s.Id, Turn = s.Turn, Time = now, End = end };
            for (int i = 0; i < Pose12.Count; i++) if (s.Bone[i] != null && !s.Gone[i]) { p.Mask |= (ushort)(1 << i); p.P[i] = s.Bone[i].position; p.Q[i] = s.Bone[i].rotation; }
            if (b.HalvedAt > 0f) p.Mask |= Pose12.Torn;
            if ((p.Mask & 1) == 0) { p.Mask |= 1; p.P[0] = s.Bone[0].position; p.Q[0] = s.Bone[0].rotation; }
            Send(p); s.Sent++; if (!end) return;
            s.Ended = true; s.Lay = p.P[0]; if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Body " + s.Id + " told to " + Heads + (Heads == 1 ? " other, " : " others, ") + s.Sent + " times, " + (now - s.Started).ToString("0.0") + " s");
        }

        private static void Pull(Body b, Share s, float now, float dt)
        {
            if (!Find(b, s) || s.Track == null) return;
            if (!s.Track.Last.End && now - s.Track.Heard > 1.2f) { s.Theirs = false; s.Track = null; s.ClaimAt = now + UnityEngine.Random.Range(.1f, .6f); return; } // nothing more is coming: he goes on by himself
            bool over = s.Track.Over(now); if (!s.Track.At(now + dt, out Pose12 x, out Pose12 y, out float t)) return;
            // Torn in two there but not here yet, or the other way round: then only the hips and legs follow.
            bool torn = (y.Mask & Pose12.Torn) != 0, legs = torn != b.HalvedAt > 0f;
            for (int i = 0; i < Pose12.Count; i++)
            {
                s.Can[i] = !s.Gone[i] && !(legs && i > 0 && i < 8) && x.Has(i) && y.Has(i) && s.Bone[i] != null; if (!s.Can[i]) continue; s.P[i] = Vector3.Lerp(x.P[i], y.P[i], t); s.Q[i] = Quaternion.Slerp(x.Q[i], y.Q[i], t);
                int on = On1[i]; if (i == 0 || s.Rest == null || !s.Can[on] || (i == 1 && torn)) continue;
                Vector3 fits = s.P[on] + s.Q[on] * s.Rest[i]; s.P[i] = fits + Vector3.ClampMagnitude(s.P[i] - fits, .06f); // never further apart than he is long
            }
            float far = 0f; int n = 0; bool frozen = false;
            for (int i = 0; i < Pose12.Count; i++) if (s.Can[i]) { far = Mathf.Max(far, Vector3.Distance(s.Bone[i].position, s.P[i])); if (s.Rb[i] == null || s.Rb[i].isKinematic) frozen = true; n++; }
            if (n == 0) return; if (now - s.Since > .6f) { s.Miss += far; s.Worst = Mathf.Max(s.Worst, far); s.Steps++; }

            bool late = over && now - s.Track.Heard > 1.5f; if (late && far >= .02f && now - s.Track.Heard < 4f) { Put(s, 1f - Mathf.Exp(-5f * dt)); return; } // the last bit he glides, nobody should see him jump
            if (over && (far < .02f || late))
            {
                Together(b, s); s.Ended = true;
                if (Plugin.LogHits.Value) Plugin.Log.LogInfo("Body " + s.Id + " followed, " + s.Track.Took + " heard, off by " + (s.Steps > 0 ? s.Miss / s.Steps * 100f : 0f).ToString("0.0") + " cm, at most " + (s.Worst * 100f).ToString("0") + ", at the end " + (far * 100f).ToString("0.0") + (s.Mended > 0 ? ", put together " + s.Mended + "x" : "")); return;
            }
            if (frozen) { if (far > .03f && !Bodies.Revive(b, "while he follows")) s.Rb = null; if (far <= .03f || s.Rb == null) { s.Stuck = true; return; } }
            if (s.Stuck) { s.Stuck = false; s.Since = now; } // he can move again: gently
            if (far > 1.5f && now - s.Since > .5f) { Put(s, 1f); return; } // too far off to walk there

            Together(b, s);
            // Our own fall runs over into theirs, nobody should see where.
            float k = Mathf.Clamp01((now - s.Since) / .35f); k = k * k * (3f - 2f * k); float top = Mathf.Lerp(3f, 14f, k);
            for (int i = 0; i < Pose12.Count; i++)
            {
                Rigidbody r = s.Rb[i]; if (r == null || r.isKinematic || !s.Can[i]) continue;
                Vector3 want = Vector3.ClampMagnitude((s.P[i] - s.Bone[i].position) * (1f / dt), top); want.y += 9.81f * dt;
                Quaternion off = s.Q[i] * Quaternion.Inverse(s.Bone[i].rotation); if (off.w < 0f) off = new Quaternion(-off.x, -off.y, -off.z, -off.w);
                var axis = new Vector3(off.x, off.y, off.z); float sin = axis.magnitude; Vector3 turn = sin < .0005f ? Vector3.zero : Vector3.ClampMagnitude(axis * (2f * Mathf.Atan2(sin, off.w) / (sin * dt)), top * 2f);
                // The speed of a part is that of its weight, which swings around the bone.
                want += Vector3.Cross(turn, (Vector3)r.worldCenterOfMass - s.Bone[i].position);
                if (r.maxAngularVelocity < 30f) r.maxAngularVelocity = 30f; r.WakeUp(); r.velocity = Vector3.Lerp(r.velocity, want, k); r.angularVelocity = Vector3.Lerp(r.angularVelocity, turn, k);
            }
        }

        private static void Put(Share s, float much)
        {
            for (int i = 0; i < Pose12.Count; i++)
            {
                if (!s.Can[i]) continue; Vector3 at = Vector3.Lerp(s.Bone[i].position, s.P[i], much); Quaternion turn = Quaternion.Slerp(s.Bone[i].rotation, s.Q[i], much); s.Bone[i].position = at; s.Bone[i].rotation = turn; Rigidbody r = s.Rb[i]; if (r == null) continue;
                r.position = at; r.rotation = turn; if (!r.isKinematic) { r.velocity = Vector3.zero; r.angularVelocity = Vector3.zero; }
            }
        }
    }
}
