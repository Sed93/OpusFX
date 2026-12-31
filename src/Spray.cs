// OpusFX for SPT 5.0 - blood in the air. Code made by Claude (Opus).
// The 5.0 game was built without most of Unity's particle settings (cone, picture sheets, fading, bouncing), so this draws its own.
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using U = UnityEngine;

namespace OpusFX
{
    /// From a to b, picked at random, times a curve over the time the layer runs.
    internal struct Span
    {
        internal float A, B; internal Func<float, float> Curve;
        internal Span(float a, float b, Func<float, float> curve = null) { A = a; B = b; Curve = curve; }
        internal float At(float part) { float v = A == B ? A : UnityEngine.Random.Range(A, B); return Curve != null ? v * Curve(part) : v; }
        public static implicit operator Span(float v) { return new Span(v, v); }
        public static Span operator *(Span s, float k) { return new Span(s.A * k, s.B * k, s.Curve); }
    }

    internal enum Look { Flat, Stretched, Fan }
    internal struct Puffed { internal float At, Least, Most; internal Puffed(float at, float least, float most) { At = at; Least = least; Most = most; } }

    /// One kind of drop in an effect.
    internal class Layer
    {
        private struct Drop { internal Vector3 P, V; internal float Age, Life, X, Y, Roll, Spin; internal int Cell; }

        internal string Name; internal Material M; internal float Duration = .1f; internal bool Loop;
        internal Span Life, Size, SizeY, Speed, Spin; internal bool Wide; internal float Gravity, Alpha = 1f, Cone, Radius = .025f; internal int Max = 500;
        internal Span Rate; internal List<Puffed> Bursts = new List<Puffed>();
        internal int Across = 1, Down = 1; internal bool Film; internal float From = 1f, To = 1f; internal float Limit = -1f, Dampen;
        internal bool Fades = true; internal float[] Alphas = { 0f, 1f, .55f, 1f, 1f, 0f }; internal Vector3 Last = new Vector3(.7f, .7f, .7f);
        internal bool Bounces, Breaks; internal Look Look; internal float Length, Pull;
        internal Vector3 At; internal Quaternion Turn = Quaternion.identity; internal float Light = .735f;

        private Drop[] _d = new Drop[16]; private int _n; private float _t = -1f, _owed; private bool _on, _bad;
        private GameObject _go; private Mesh _mesh; private Il2CppStructArray<U.Vector3> _v; private Il2CppStructArray<U.Vector2> _u; private Il2CppStructArray<U.Color> _c; private int _room, _drawn;

        internal bool Alive { get { return _on || _n > 0; } }
        internal Layer Copy() { var l = (Layer)MemberwiseClone(); l.Bursts = new List<Puffed>(Bursts); l._d = new Drop[16]; l._n = 0; l._t = -1f; l._owed = 0f; l._on = l._bad = false; l._go = null; l._mesh = null; l._v = null; l._u = null; l._c = null; l._room = l._drawn = 0; return l; }
        internal void Play() { _n = 0; _t = -1f; _owed = 0f; _on = true; }

        private void Add(Drop d) { if (_n >= Max) return; if (_n == _d.Length) Array.Resize(ref _d, _n * 2); _d[_n++] = d; }

        /// One drop from outside, exactly where and how fast it is told.
        internal void Emit(Vector3 at, Vector3 v, float life, float size) { Add(new Drop { P = at, V = v, Life = Mathf.Max(.01f, life), X = size, Y = size, Cell = Cell() }); }

        private int Cell() { return Film ? UnityEngine.Random.Range(0, Down) : Across * Down > 1 ? UnityEngine.Random.Range(0, Across * Down) : 0; }

        private void Born(float part, Vector3 at, Quaternion turn, float scale)
        {
            float r = Mathf.Sqrt(UnityEngine.Random.value), a = UnityEngine.Random.value * Mathf.PI * 2f, x = Mathf.Cos(a) * r, y = Mathf.Sin(a) * r, lean = Cone * Mathf.Deg2Rad * r;
            Vector3 way = turn * new Vector3(Mathf.Cos(a) * Mathf.Sin(lean), Mathf.Sin(a) * Mathf.Sin(lean), Mathf.Cos(lean));
            float size = Size.At(part) * scale;
            Add(new Drop { P = at + turn * new Vector3(x * Radius * scale, y * Radius * scale, 0f), V = way * (Speed.At(part) * scale), Life = Mathf.Max(.01f, Life.At(part)), X = size, Y = Wide ? SizeY.At(part) * scale : size, Roll = Look == Look.Stretched ? 0f : UnityEngine.Random.value * Mathf.PI * 2f, Spin = Spin.At(0f), Cell = Cell() });
        }

        internal void Tick(float dt, Vector3 at, Quaternion turn, float scale, bool emits)
        {
            if (_bad) return;
            if (!emits) _on = false;
            Vector3 pull = new Vector3(0f, -9.81f * Gravity * dt, 0f); int mask = Bounces || Breaks ? EFTHardSettings.Instance.ENVIRONMENT_HIT_MASK : 0; float slow = Limit >= 0f ? 1f - Mathf.Pow(1f - Dampen, dt * 30f) : 0f;
            for (int i = _n - 1; i >= 0; i--)
            {
                ref Drop d = ref _d[i]; d.Age += dt; if (d.Age >= d.Life) { _d[i] = _d[--_n]; continue; }
                d.V += pull; if (slow > 0f) { float s = d.V.magnitude; if (s > Limit) d.V *= Mathf.Lerp(s, Limit, slow) / s; }
                Vector3 to = d.P + d.V * dt; d.Roll += d.Spin * dt;
                if (mask != 0 && (d.V.sqrMagnitude > .01f) && Physics.Linecast(d.P, to, out RaycastHit hit, mask))
                {
                    if (Breaks) { _d[i] = _d[--_n]; continue; }
                    Vector3 n = hit.normal; float into = Vector3.Dot(d.V, n); Vector3 along = d.V - n * into; d.V = (along - n * (into * .15f)) * .5f; to = (Vector3)hit.point + n * (d.X * .25f); if (d.V.sqrMagnitude < .02f) { d.V = Vector3.zero; d.Spin = 0f; }
                }
                d.P = to;
            }
            if (!_on) return;
            float before = _t, now = before < 0f ? 0f : before + dt; _t = now;
            if (now > Duration) { if (!Loop) { _on = false; now = Duration; } else { _t = now = now % Duration; before = -1f; } }
            float part = now / Duration;
            foreach (Puffed b in Bursts) if (b.At > before && b.At <= now) { int k = Mathf.RoundToInt(UnityEngine.Random.Range(b.Least, b.Most)); while (k-- > 0) Born(part, at, turn, scale); }
            if (before >= 0f && Rate.B > 0f) { _owed += Rate.At(part) * dt; while (_owed >= 1f) { _owed -= 1f; Born(part, at, turn, scale); } }
        }

        private float Fade(float t)
        {
            if (!Fades) return Alpha;
            for (int i = 2; i < Alphas.Length; i += 2) if (t <= Alphas[i]) { float a = Alphas[i - 2], b = Alphas[i]; return Alpha * Mathf.Lerp(Alphas[i - 1], Alphas[i + 1], b > a ? (t - a) / (b - a) : 1f); }
            return 0f;
        }

        private void Room(int drops)
        {
            int per = Look == Look.Fan ? 3 : 1; _room = Mathf.Max(8, Mathf.Min(Max, Mathf.Max(drops, _room * 2))); int quads = _room * per;
            if (_go == null)
            {
                _go = new GameObject("OpusFX " + Name); _mesh = new Mesh { name = "OpusFX " + Name }; _mesh.MarkDynamic(); _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var r = _go.AddComponent<MeshRenderer>(); r.sharedMaterial = M; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            _mesh.Clear(); _v = new Il2CppStructArray<U.Vector3>(quads * 4); _u = new Il2CppStructArray<U.Vector2>(quads * 4); _c = new Il2CppStructArray<U.Color>(quads * 4);
            var f = new int[quads * 6]; for (int i = 0; i < quads; i++) { int k = i * 6, p = i * 4; f[k] = p; f[k + 1] = p + 1; f[k + 2] = p + 2; f[k + 3] = p; f[k + 4] = p + 2; f[k + 5] = p + 3; }
            _mesh.vertices = _v; _mesh.uv = _u; _mesh.colors = _c; _mesh.triangles = f; _drawn = 0;
        }

        internal void Draw(Vector3 eye, Vector3 ahead, Vector3 right, Vector3 up, float half)
        {
            if (_bad || (_n == 0 && _drawn == 0)) return;
            if (_n > _room) Room(_n);
            int per = Look == Look.Fan ? 12 : 4, k = 0; Vector3 home = _n > 0 ? _d[0].P : default(Vector3), low = home, high = home; float widest = 0f;
            Span<U.Vector3> v = _v.AsSpan(); Span<U.Vector2> uv = _u.AsSpan(); Span<U.Color> c = _c.AsSpan(); float tint = Light / .735f, w = 1f / Across, h = 1f / Down;
            for (int i = 0; i < _n; i++)
            {
                ref Drop d = ref _d[i]; float t = d.Age / d.Life, ease = t * t * (3f - 2f * t), grow = From + (To - From) * ease, x = d.X * grow, y = d.Y * grow, reach;
                int col, row; if (Film) { col = Mathf.Min(Across - 1, (int)((.03f + .969f * t) * Across)); row = d.Cell; } else { col = d.Cell % Across; row = d.Cell / Across; }
                float u0 = col * w, u1 = u0 + w, v1 = 1f - row * h, v0 = v1 - h, alpha = Fade(t);
                Vector3 shade = Fades ? Vector3.Lerp(Vector3.one, Last, t) : Vector3.one; var colour = new U.Color { r = shade.x * tint, g = shade.y * tint, b = shade.z * tint, a = alpha };
                Vector3 p = d.P - home; low = Vector3.Min(low, d.P); high = Vector3.Max(high, d.P);
                if (Look == Look.Fan)
                {
                    Vector3 z = d.V.sqrMagnitude > 1E-06f ? d.V.normalized : up, a = Vector3.Cross(Mathf.Abs(z.y) > .95f ? Vector3.right : Vector3.up, z).normalized, b = Vector3.Cross(z, a); reach = x;
                    for (int s = 0; s < 3; s++)
                    {
                        float at = d.Roll + s * Mathf.PI / 3f; Vector3 side = (a * Mathf.Cos(at) + b * Mathf.Sin(at)) * (x * .5f), end = p + z * x;
                        Quad(v, uv, c, k + s * 4, p - side, p + side, end + side, end - side, u0 + (u1 - u0) * .05f, u1, v0, v1, colour);
                    }
                }
                else if (Look == Look.Stretched)
                {
                    float speed = d.V.magnitude, l = x * Length + speed * Pull; Vector3 z = speed > .001f ? d.V / speed : up, side = Vector3.Cross(z, eye - d.P); side = side.sqrMagnitude > 1E-10f ? side.normalized * (x * .5f) : right * (x * .5f); reach = l;
                    Vector3 head = p + z * (x * .5f), tail = head - z * l; Quad(v, uv, c, k, tail - side, tail + side, head + side, head - side, u0, u1, v0, v1, colour);
                }
                else
                {
                    // Never more than half the screen, a cloud right in front of you would hide everything.
                    float far = Mathf.Max(.05f, Vector3.Dot(d.P - eye, ahead)), most = far * half, big = Mathf.Max(x, y); if (big > most) { x *= most / big; y *= most / big; }
                    float s = Mathf.Sin(d.Roll), o = Mathf.Cos(d.Roll); Vector3 a = (right * o + up * s) * (x * .5f), b = (up * o - right * s) * (y * .5f); reach = Mathf.Max(x, y);
                    Quad(v, uv, c, k, p - a - b, p - a + b, p + a + b, p + a - b, u0, u1, v0, v1, colour);
                }
                if (reach > widest) widest = reach; k += per;
            }
            if (k < _drawn) v.Slice(k, _drawn - k).Clear();
            _drawn = k; _mesh.vertices = _v; _mesh.uv = _u; _mesh.colors = _c;
            Vector3 edge = Vector3.one * widest; _mesh.bounds = new Bounds((low + high) * .5f - home, high - low + edge * 2f); _go.transform.position = home;
        }

        private static void Quad(Span<U.Vector3> v, Span<U.Vector2> uv, Span<U.Color> c, int k, Vector3 a, Vector3 b, Vector3 d, Vector3 e, float u0, float u1, float v0, float v1, U.Color colour)
        {
            v[k] = a; v[k + 1] = b; v[k + 2] = d; v[k + 3] = e; c[k] = colour; c[k + 1] = colour; c[k + 2] = colour; c[k + 3] = colour;
            uv[k] = new Vector2(u0, v0); uv[k + 1] = new Vector2(u0, v1); uv[k + 2] = new Vector2(u1, v1); uv[k + 3] = new Vector2(u1, v0);
        }

        internal void Broken() { _bad = true; _on = false; _n = 0; }
        internal void Drop_() { _on = false; _n = 0; if (_go != null) UnityEngine.Object.Destroy(_go); if (_mesh != null) UnityEngine.Object.Destroy(_mesh); _go = null; _mesh = null; }
    }

    /// A few layers that belong together. The one that is kept in Art is the recipe, Make gives a running copy.
    internal class Effect
    {
        private static readonly List<Effect> _all = new List<Effect>();
        internal readonly List<Layer> Layers = new List<Layer>(); internal GameObject Go; private bool _waits;

        internal Effect Make(Vector3 at, Quaternion turn, Transform parent = null, float scale = 1f)
        {
            var e = new Effect { Go = new GameObject("OpusFX effect") }; Transform t = e.Go.transform; if (parent != null) t.SetParent(parent, false); t.position = at; t.rotation = turn; t.localScale = Vector3.one * scale;
            foreach (Layer l in Layers) e.Layers.Add(l.Copy()); e._waits = true; _all.Add(e); return e;
        }
        internal void Play() { _waits = false; foreach (Layer l in Layers) l.Play(); }
        internal Layer Find(string name) { return Layers.Find(l => l.Name == name); }

        internal static void Tick()
        {
            if (_all.Count == 0) return;
            float dt = Mathf.Min(Time.deltaTime, .1f); Camera cam = Camera.main; Vector3 eye = default(Vector3), ahead = Vector3.forward, right = Vector3.right, up = Vector3.up; float half = 1f;
            if (cam != null) { Transform c = cam.transform; eye = c.position; Quaternion q = c.rotation; ahead = q * Vector3.forward; right = q * Vector3.right; up = q * Vector3.up; half = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad); }
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                Effect e = _all[i]; bool here = e.Go != null, any = here;
                Vector3 at = default(Vector3); Quaternion turn = Quaternion.identity; float scale = 1f; if (here) { Transform t = e.Go.transform; at = t.position; turn = t.rotation; scale = ((Vector3)t.lossyScale).x; }
                if (!e._waits || !here) foreach (Layer l in e.Layers)
                {
                    try { l.Tick(dt, at + turn * (l.At * scale), turn * l.Turn, scale, here); if (cam != null) l.Draw(eye, ahead, right, up, half); }
                    catch (Exception x) { l.Broken(); Plugin.Safe("Blood in the air (" + l.Name + ")", () => throw x); }
                    any |= l.Alive;
                }
                if (!any) { foreach (Layer l in e.Layers) l.Drop_(); _all.RemoveAt(i); }
            }
        }
        internal static void Clear() { foreach (Effect e in _all) { foreach (Layer l in e.Layers) l.Drop_(); if (e.Go != null) UnityEngine.Object.Destroy(e.Go); } _all.Clear(); }
    }
}
