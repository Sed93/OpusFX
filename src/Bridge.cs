// OpusFX for SPT 5.0 - between our data and the IL2CPP game. Code made by Claude (Opus).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using U = UnityEngine;

namespace OpusFX
{
    /// The one thing the game itself sees of us: it passes the frames on.
    public class Pulse : MonoBehaviour
    {
        public Pulse(IntPtr p) : base(p) { }
        private static readonly List<IEnumerator> _running = new List<IEnumerator>();
        [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] internal static void Run(IEnumerator e) { _running.Add(e); }
        private void Update()
        {
            if (Plugin.Headless) { Plugin.I.Update(); return; }
            for (int i = 0; i < _running.Count; i++) { IEnumerator e = _running[i]; bool more = false; Plugin.Safe("Loading", () => more = e.MoveNext()); if (!more) _running.RemoveAt(i--); }
            Plugin.Safe("Fresh skins", Bridge.Tick); Plugin.I.Update();
        }
        private void FixedUpdate() { Plugin.I.FixedUpdate(); }
        private void LateUpdate() { if (Plugin.Headless) return; Plugin.Safe("Blood in the air", Effect.Tick); }
    }

    internal static class Bridge
    {
        /// "as" for things of the game. The normal one only sees what we already called it, not what it is.
        internal static T As<T>(this object o) where T : Il2CppObjectBase { return o is Il2CppObjectBase b ? b.TryCast<T>() : null; }

        internal static Il2CppStructArray<B> To<A, B>(ReadOnlySpan<A> a) where A : unmanaged where B : unmanaged { ReadOnlySpan<B> b = MemoryMarshal.Cast<A, B>(a); var r = new Il2CppStructArray<B>(b.Length); b.CopyTo(r.AsSpan()); return r; }
        internal static A[] From<B, A>(Il2CppArrayBase<B> b) where A : unmanaged where B : unmanaged { if (b == null) return new A[0]; return MemoryMarshal.Cast<B, A>(new Il2CppStructArray<B>(b.Pointer).AsSpan()).ToArray(); }
        private static void Into<B, A>(Il2CppArrayBase<B> b, List<A> l) where A : unmanaged where B : unmanaged { l.Clear(); l.AddRange(From<B, A>(b)); }
        private static ReadOnlySpan<T> S<T>(List<T> l) { return CollectionsMarshal.AsSpan(l); }

        internal static Il2CppStructArray<U.Vector3> Game(this Vector3[] a) { return To<Vector3, U.Vector3>(a); }
        internal static Il2CppStructArray<U.Vector2> Game(this Vector2[] a) { return To<Vector2, U.Vector2>(a); }
        internal static Il2CppStructArray<U.Vector4> Game(this Vector4[] a) { return To<Vector4, U.Vector4>(a); }
        internal static Il2CppStructArray<U.Matrix4x4> Game(this Matrix4x4[] a) { return To<Matrix4x4, U.Matrix4x4>(a); }
        internal static Il2CppStructArray<U.BoneWeight> Game(this BoneWeight[] a) { return To<BoneWeight, U.BoneWeight>(a); }
        internal static Il2CppReferenceArray<T> Game<T>(this T[] a) where T : Il2CppObjectBase { return new Il2CppReferenceArray<T>(a); }
        internal static Vector3[] Ours(this Il2CppStructArray<U.Vector3> a) { return From<U.Vector3, Vector3>(a); }
        internal static Vector2[] Ours(this Il2CppStructArray<U.Vector2> a) { return From<U.Vector2, Vector2>(a); }
        internal static Matrix4x4[] Ours(this Il2CppStructArray<U.Matrix4x4> a) { return From<U.Matrix4x4, Matrix4x4>(a); }
        internal static int[] Ours(this Il2CppStructArray<int> a) { return From<int, int>(a); }

        private static readonly HashSet<string> _missing = new HashSet<string>();
        /// Something small the 5.0 engine may have been built without. Asked once, then left alone.
        internal static void Try(string what, Action a) { if (_missing.Contains(what)) return; try { a(); } catch (Exception e) { _missing.Add(what); Plugin.Log.LogInfo("Not in this game version: " + what + " (" + e.GetType().Name + ")"); } }
        private struct Fresh { internal SkinnedMeshRenderer S; internal int Until; }
        private static readonly List<Fresh> _fresh = new List<Fresh>();
        /// Another model on the same renderer. The 5.0 engine keeps the space it made for the old one for a frame and does not draw at all when the size is different: clothes blinked with every hit. Off and on again makes it start over.
        internal static void Swap(SkinnedMeshRenderer s, Mesh m)
        {
            bool on = s.enabled; if (on) s.enabled = false; s.sharedMesh = m; if (!on) return; s.enabled = true;
            Try("fresh skin", () => { s.forceMatrixRecalculationPerRender = true; _fresh.Add(new Fresh { S = s, Until = Time.frameCount + 3 }); });
        }
        internal static void Tick() { for (int i = _fresh.Count - 1; i >= 0; i--) if (Time.frameCount > _fresh[i].Until) { SkinnedMeshRenderer s = _fresh[i].S; _fresh.RemoveAt(i); bool again = false; foreach (Fresh f in _fresh) if (f.S == s) again = true; if (s != null && !again) s.forceMatrixRecalculationPerRender = false; } }
        internal static void SameLayers(Renderer from, Renderer to) { Try("light layers", () => to.renderingLayerMask = from.renderingLayerMask); }

        internal static void GetVertices(this Mesh m, List<Vector3> l) { Into(m.vertices, l); }
        internal static void GetNormals(this Mesh m, List<Vector3> l) { Into(m.normals, l); }
        internal static void GetTangents(this Mesh m, List<Vector4> l) { Into(m.tangents, l); }
        internal static void GetUVs(this Mesh m, int channel, List<Vector2> l) { Into(m.uv, l); }
        internal static void GetBoneWeights(this Mesh m, List<BoneWeight> l) { Into(m.boneWeights, l); }
        internal static void GetTriangles(this Mesh m, List<int> l, int part) { Into(m.GetTriangles(part), l); }
        internal static void SetVertices(this Mesh m, List<Vector3> l) { m.vertices = To<Vector3, U.Vector3>(S(l)); }
        internal static void SetNormals(this Mesh m, List<Vector3> l) { m.normals = To<Vector3, U.Vector3>(S(l)); }
        internal static void SetTangents(this Mesh m, List<Vector4> l) { m.tangents = To<Vector4, U.Vector4>(S(l)); }
        internal static void SetUVs(this Mesh m, int channel, List<Vector2> l) { m.uv = To<Vector2, U.Vector2>(S(l)); }
        internal static void SetTriangles(this Mesh m, List<int> l, int part, bool bounds = true) { m.SetTriangles(To<int, int>(S(l)), part); }
    }

    /// Reads models that exist on the graphics card only.
    /// Mesh.GetVertexBuffer can not be used on 5.0: the object it returns has an engine address where the game expects an object of its own, and the first look at it ends the game. The addresses themselves are fine, so this works with those.
    internal static class Card
    {
        private static bool _asked, _off, _proven;
        private static string Note { get { return System.IO.Path.Combine(BepInEx.Paths.CachePath, "OpusFX.card.txt"); } }

        /// If the game ended in the middle of the very first try, it is never tried again.
        internal static bool Works
        {
            get
            {
                if (_asked) return !_off; _asked = true;
                try { if (System.IO.File.Exists(Note)) { string had = System.IO.File.ReadAllText(Note).Trim(); _proven = had == "ok"; _off = had == "trying"; } } catch (Exception) { }
                if (_off) Plugin.Log.LogWarning("Reading models from the graphics card ended the game last time, so that stays off. Clothes and heads that need it stay whole. Delete " + Note + " to try again.");
                return !_off;
            }
        }

        internal static void Ask() { if (!Works) throw new Exception("only on the graphics card, and that can not be read here"); }
        private static void Mark(string what) { try { System.IO.File.WriteAllText(Note, what); } catch (Exception) { } }

        internal static byte[] Points(Mesh m, int stream, out int wide) { return Read(m, U.Mesh.GetVertexBufferImpl_Injected(m.m_CachedPtr, stream), m.vertexCount, out wide); }
        internal static byte[] Corners(Mesh m) { return Read(m, U.Mesh.GetIndexBufferImpl_Injected(m.m_CachedPtr), 3, out int _); }

        private static unsafe byte[] Read(Mesh m, IntPtr buffer, int least, out int wide)
        {
            wide = 0; if (buffer == IntPtr.Zero) throw new Exception("the graphics card does not have it");
            if (!_proven) Mark("trying");
            try
            {
                if (!GraphicsBuffer.IsValidBuffer_Injected(buffer)) throw new Exception("the graphics card does not have it");
                int count = GraphicsBuffer.get_count_Injected(buffer); wide = GraphicsBuffer.get_stride_Injected(buffer);
                if (count < least || wide <= 0 || wide > 256 || (long)count * wide > 64L << 20) throw new Exception("strange size, " + count + " x " + wide);
                var o = new byte[count * wide];
                fixed (byte* p = o) { var span = new U.Bindings.ManagedSpanWrapper(p, o.Length); GraphicsBuffer.InternalGetData_Injected(buffer, ref span, 0, 0, o.Length, 1); }
                if (!_proven) { _proven = true; Mark("ok"); }
                return o;
            }
            finally { GraphicsBuffer.DestroyBuffer_Injected(buffer); if (!_proven) Mark("no"); }
        }
    }
}
