// OpusFX - movements recorded for the game's own skeleton. Nothing of them is in this mod: they are read from the game while it runs.
using System;
using System.Collections.Generic;
using UnityEngine;
using Vector3 = OpusFX.Vector3;
using Quaternion = OpusFX.Quaternion;

namespace OpusFX
{
    /// How somebody crawls in this game, thirty pictures a second, as places and turns of the twelve parts a body has.
    internal sealed class Motion
    {
        internal static Motion Crawl; private static int _tries;
        private const string Name = "Prone_0_Aim_Fast"; private const float Rate = 30f;
        private static readonly string[] Parts = { "Pelvis", "Spine2", "Spine3", "Head", "LUpperarm", "RUpperarm", "LForearm1", "RForearm1", "LThigh1", "RThigh1", "LCalf", "RCalf", "LFoot", "RFoot" };
        internal const int Count = 14;
        /// The small bones without physics: they only hang on the others, each one turned a little against the one before it.
        internal static readonly string[] Fine = { "Forearm2", "Forearm3", "Palm", "Thigh2", "Foot", "Toe", "Digit11", "Digit12", "Digit13", "Digit21", "Digit22", "Digit23", "Digit31", "Digit32", "Digit33", "Digit41", "Digit42", "Digit43", "Digit51", "Digit52", "Digit53" };
        private Quaternion[,,] _s;

        private Vector3[,] _p; private Quaternion[,] _q; private int _frames; internal float Length, Travel;

        /// Made once, with the first body that has a whole skeleton.
        internal static void Learn(Transform root)
        {
            if (Crawl != null || _tries >= 4 || root == null) return; _tries++; long begun = System.Diagnostics.Stopwatch.GetTimestamp();
            AnimationClip clip = null; foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<AnimationClip>())) if (o != null && o.name == Name) { clip = o.As<AnimationClip>(); if (clip != null) break; }
            if (clip == null) { Plugin.Log.LogInfo("The game's crawl is not loaded here, using the one that is worked out."); return; }
            string why = null;
            foreach (bool with in new[] { true, false })
            {
                var go = new GameObject("OpusFX crawl"); go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; var bones = new Dictionary<string, Transform>();
                try
                {
                    Copy(root, go.transform, bones); if (with) { Animator a = go.AddComponent<Animator>(); a.applyRootMotion = false; }
                    Motion m = Bake(clip, go, bones, out why); if (m != null) { Crawl = m; break; }
                }
                catch (Exception e) { why = e.Message; }
                finally { UnityEngine.Object.Destroy(go); go.SetActive(false); }
            }
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - begun) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (Crawl != null) Plugin.Log.LogInfo("The game's own crawl is ready: " + Crawl._frames + " pictures, " + Crawl.Length.ToString("0.0") + " s, " + Crawl.Travel.ToString("0.00") + " m, read in " + ms.ToString("0") + " ms");
            else Plugin.Log.LogInfo("The game's crawl can not be read (" + why + "), using the one that is worked out.");
        }

        private static void Copy(Transform from, Transform to, Dictionary<string, Transform> bones)
        {
            var go = new GameObject(from.name); Transform t = go.transform; t.SetParent(to, false); t.localPosition = from.localPosition; t.localRotation = from.localRotation; t.localScale = UnityEngine.Vector3.one; bones[from.name] = t;
            for (int i = 0; i < from.childCount; i++) { Transform c = from.GetChild(i); if (c != null && c.name.StartsWith("Base Human")) Copy(c, t, bones); }
        }

        private static Motion Bake(AnimationClip clip, GameObject go, Dictionary<string, Transform> bones, out string why)
        {
            why = null; float length = clip.length; int n = Mathf.RoundToInt(length * Rate); if (n < 10 || n > 400) { why = "length " + length; return null; }
            var b = new Transform[Count]; for (int i = 0; i < Count; i++) if (!bones.TryGetValue("Base Human" + Parts[i], out b[i])) { why = "no " + Parts[i]; return null; } if (!bones.TryGetValue("Root_Joint", out Transform joint)) { why = "no root"; return null; }
            var m = new Motion { _frames = n, Length = length, _p = new Vector3[n + 1, Count], _q = new Quaternion[n + 1, Count], _s = new Quaternion[n + 1, 2, Fine.Length] }; var small = new Transform[2, Fine.Length]; for (int k = 0; k < 2; k++) for (int j = 0; j < Fine.Length; j++) small[k, j] = bones.TryGetValue("Base Human" + (k == 0 ? "L" : "R") + Fine[j], out Transform x) ? x : null; Vector3 first = Vector3.zero, last = Vector3.zero;
            for (int f = 0; f <= n; f++)
            {
                clip.SampleAnimation(go, Mathf.Min(length - .0005f, f / Rate)); Vector3 at = joint.position; if (f == 0) first = at; last = at; at.y = 0f;
                for (int i = 0; i < Count; i++) { m._p[f, i] = (Vector3)b[i].position - at; m._q[f, i] = b[i].rotation; }
                for (int k = 0; k < 2; k++) for (int j = 0; j < Fine.Length; j++) m._s[f, k, j] = small[k, j] != null ? (Quaternion)small[k, j].localRotation : Quaternion.identity;
            }
            m.Travel = (last - first).magnitude;
            // Is that really somebody who lies on his belly and gets ahead?
            Vector3 hips = m._p[0, 0], head = m._p[0, 3]; float moved = 0f; for (int f = 1; f <= n; f++) moved = Mathf.Max(moved, (m._p[f, 10] - m._p[0, 10]).magnitude);
            if (hips.y < .05f || hips.y > .4f || head.y > .6f || head.z - hips.z < .3f || m.Travel < .3f || moved < .1f) { why = "hips at " + hips.y.ToString("0.00") + ", head " + (head.z - hips.z).ToString("0.00") + " ahead, travels " + m.Travel.ToString("0.00") + ", knee moves " + moved.ToString("0.00"); return null; }
            for (int i = 0; i < Count; i++) { m._p[n, i] = m._p[0, i]; m._q[n, i] = m._q[0, i]; } for (int k = 0; k < 2; k++) for (int j = 0; j < Fine.Length; j++) m._s[n, k, j] = m._s[0, k, j]; // round and round without a jolt
            return m;
        }

        /// Where a part is at this moment of the round, seen from the place he has got to. Between two pictures it is somewhere in between.
        internal void At(float round, int i, out Vector3 p, out Quaternion q)
        {
            float f = Mathf.Repeat(round, 1f) * _frames; int a = Mathf.Min((int)f, _frames - 1); f -= a; p = Vector3.Lerp(_p[a, i], _p[a + 1, i], f); q = Quaternion.Slerp(_q[a, i], _q[a + 1, i], f);
        }

        internal Quaternion Small(float round, int k, int j) { float f = Mathf.Repeat(round, 1f) * _frames; int a = Mathf.Min((int)f, _frames - 1); return Quaternion.Slerp(_s[a, k, j], _s[a + 1, k, j], f - a); }
    }
}
