// OpusFX for SPT 5.0 - our own vector maths. Code made by Claude (Opus).
// In the IL2CPP game every UnityEngine.Vector3 operation is a call into the engine: slow, and not allowed on our worker threads.
// These have the same memory layout and turn into the engine's own types by themselves wherever the game wants one.
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using U = UnityEngine;

namespace OpusFX
{
    internal static class Same { [MethodImpl(MethodImplOptions.AggressiveInlining)] internal static B As<A, B>(A a) where A : struct where B : struct { return Unsafe.As<A, B>(ref a); } }

    [StructLayout(LayoutKind.Sequential)]
    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y;
        public Vector2(float a, float b) { x = a; y = b; }
        public static implicit operator Vector2(U.Vector2 v) { return Same.As<U.Vector2, Vector2>(v); }
        public static implicit operator U.Vector2(Vector2 v) { return Same.As<Vector2, U.Vector2>(v); }
        public static implicit operator Vector2(Vector3 v) { return new Vector2(v.x, v.y); }
        public static implicit operator Vector2(Vector4 v) { return new Vector2(v.x, v.y); }
        public static Vector2 zero { get { return default(Vector2); } }
        public static Vector2 one { get { return new Vector2(1f, 1f); } }
        public float sqrMagnitude { get { return x * x + y * y; } }
        public float magnitude { get { return MathF.Sqrt(x * x + y * y); } }
        public Vector2 normalized { get { float m = magnitude; return m > 1E-05f ? new Vector2(x / m, y / m) : zero; } }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return new Vector2(a.x + b.x, a.y + b.y); }
        public static Vector2 operator -(Vector2 a, Vector2 b) { return new Vector2(a.x - b.x, a.y - b.y); }
        public static Vector2 operator -(Vector2 a) { return new Vector2(-a.x, -a.y); }
        public static Vector2 operator *(Vector2 a, float f) { return new Vector2(a.x * f, a.y * f); }
        public static Vector2 operator *(float f, Vector2 a) { return new Vector2(a.x * f, a.y * f); }
        public static Vector2 operator /(Vector2 a, float f) { return new Vector2(a.x / f, a.y / f); }
        public static bool operator ==(Vector2 a, Vector2 b) { return (a - b).sqrMagnitude < 9.99999944E-11f; }
        public static bool operator !=(Vector2 a, Vector2 b) { return !(a == b); }
        public static float Dot(Vector2 a, Vector2 b) { return a.x * b.x + a.y * b.y; }
        public static float Distance(Vector2 a, Vector2 b) { return (a - b).magnitude; }
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
        public bool Equals(Vector2 o) { return x.Equals(o.x) && y.Equals(o.y); }
        public override bool Equals(object o) { return o is Vector2 v && Equals(v); }
        public override int GetHashCode() { return HashCode.Combine(x, y); }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public Vector3(float a, float b) { x = a; y = b; z = 0f; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public static implicit operator Vector3(U.Vector3 v) { return Unsafe.As<U.Vector3, Vector3>(ref v); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public static implicit operator U.Vector3(Vector3 v) { return Unsafe.As<Vector3, U.Vector3>(ref v); }
        public static implicit operator Vector3(Vector2 v) { return new Vector3(v.x, v.y, 0f); }
        public static implicit operator Vector3(Vector4 v) { return new Vector3(v.x, v.y, v.z); }
        public float this[int i] { get { return i == 0 ? x : i == 1 ? y : i == 2 ? z : throw new IndexOutOfRangeException(); } set { if (i == 0) x = value; else if (i == 1) y = value; else if (i == 2) z = value; else throw new IndexOutOfRangeException(); } }
        public static Vector3 zero { get { return default(Vector3); } }
        public static Vector3 one { get { return new Vector3(1f, 1f, 1f); } }
        public static Vector3 up { get { return new Vector3(0f, 1f, 0f); } }
        public static Vector3 down { get { return new Vector3(0f, -1f, 0f); } }
        public static Vector3 left { get { return new Vector3(-1f, 0f, 0f); } }
        public static Vector3 right { get { return new Vector3(1f, 0f, 0f); } }
        public static Vector3 forward { get { return new Vector3(0f, 0f, 1f); } }
        public static Vector3 back { get { return new Vector3(0f, 0f, -1f); } }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public float magnitude { get { return MathF.Sqrt(x * x + y * y + z * z); } }
        public Vector3 normalized { get { float m = magnitude; return m > 1E-05f ? new Vector3(x / m, y / m, z / m) : default(Vector3); } }
        public void Normalize() { this = normalized; }
        public static Vector3 Normalize(Vector3 v) { return v.normalized; }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator +(Vector3 a, U.Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator +(U.Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator -(Vector3 a, U.Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator -(U.Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator -(Vector3 a) { return new Vector3(-a.x, -a.y, -a.z); }
        public static Vector3 operator *(Vector3 a, float f) { return new Vector3(a.x * f, a.y * f, a.z * f); }
        public static Vector3 operator *(float f, Vector3 a) { return new Vector3(a.x * f, a.y * f, a.z * f); }
        public static Vector3 operator *(U.Quaternion q, Vector3 p) { return (Quaternion)q * p; }
        public static Vector3 operator /(Vector3 a, float f) { return new Vector3(a.x / f, a.y / f, a.z / f); }
        public static bool operator ==(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude < 9.99999944E-11f; }
        public static bool operator !=(Vector3 a, Vector3 b) { return !(a == b); }
        public static float Dot(Vector3 a, Vector3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static Vector3 Cross(Vector3 a, Vector3 b) { return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public static float Distance(Vector3 a, Vector3 b) { return (a - b).magnitude; }
        public static Vector3 Scale(Vector3 a, Vector3 b) { return new Vector3(a.x * b.x, a.y * b.y, a.z * b.z); }
        public static Vector3 Min(Vector3 a, Vector3 b) { return new Vector3(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Min(a.z, b.z)); }
        public static Vector3 Max(Vector3 a, Vector3 b) { return new Vector3(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), Mathf.Max(a.z, b.z)); }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t); }
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) { return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t); }
        public static Vector3 ClampMagnitude(Vector3 v, float max) { float s = v.sqrMagnitude; if (s <= max * max) return v; float m = MathF.Sqrt(s); return new Vector3(v.x / m * max, v.y / m * max, v.z / m * max); }
        public static Vector3 Project(Vector3 v, Vector3 n) { float s = Dot(n, n); if (s < Mathf.Epsilon) return zero; float d = Dot(v, n); return new Vector3(n.x * d / s, n.y * d / s, n.z * d / s); }
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) { float s = Dot(n, n); if (s < Mathf.Epsilon) return v; float d = Dot(v, n); return new Vector3(v.x - n.x * d / s, v.y - n.y * d / s, v.z - n.z * d / s); }
        public static float Angle(Vector3 a, Vector3 b) { float s = (float)Math.Sqrt(a.sqrMagnitude * b.sqrMagnitude); return s < 1E-15f ? 0f : (float)Math.Acos(Mathf.Clamp(Dot(a, b) / s, -1f, 1f)) * 57.29578f; }
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float step) { Vector3 d = b - a; float s = d.sqrMagnitude; if (s == 0f || (step >= 0f && s <= step * step)) return b; return a + d / MathF.Sqrt(s) * step; }
        public bool Equals(Vector3 o) { return x.Equals(o.x) && y.Equals(o.y) && z.Equals(o.z); }
        public override bool Equals(object o) { return o is Vector3 v && Equals(v); }
        public override int GetHashCode() { return HashCode.Combine(x, y, z); }
        public string ToString(string f) { var c = System.Globalization.CultureInfo.InvariantCulture; return "(" + x.ToString(f, c) + ", " + y.ToString(f, c) + ", " + z.ToString(f, c) + ")"; }
        public override string ToString() { return ToString("F2"); }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Vector4 : IEquatable<Vector4>
    {
        public float x, y, z, w;
        public Vector4(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; }
        public Vector4(float a, float b, float c) { x = a; y = b; z = c; w = 0f; }
        public static implicit operator Vector4(U.Vector4 v) { return Same.As<U.Vector4, Vector4>(v); }
        public static implicit operator U.Vector4(Vector4 v) { return Same.As<Vector4, U.Vector4>(v); }
        public static implicit operator Vector4(Vector3 v) { return new Vector4(v.x, v.y, v.z, 0f); }
        public static implicit operator Vector4(Vector2 v) { return new Vector4(v.x, v.y, 0f, 0f); }
        public float this[int i] { get { return i == 0 ? x : i == 1 ? y : i == 2 ? z : i == 3 ? w : throw new IndexOutOfRangeException(); } set { if (i == 0) x = value; else if (i == 1) y = value; else if (i == 2) z = value; else if (i == 3) w = value; else throw new IndexOutOfRangeException(); } }
        public static Vector4 zero { get { return default(Vector4); } }
        public float sqrMagnitude { get { return x * x + y * y + z * z + w * w; } }
        public static Vector4 operator +(Vector4 a, Vector4 b) { return new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w); }
        public static Vector4 operator -(Vector4 a, Vector4 b) { return new Vector4(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w); }
        public static Vector4 operator *(Vector4 a, float f) { return new Vector4(a.x * f, a.y * f, a.z * f, a.w * f); }
        public static Vector4 operator *(float f, Vector4 a) { return a * f; }
        public static Vector4 operator /(Vector4 a, float f) { return new Vector4(a.x / f, a.y / f, a.z / f, a.w / f); }
        public static bool operator ==(Vector4 a, Vector4 b) { return (a - b).sqrMagnitude < 9.99999944E-11f; }
        public static bool operator !=(Vector4 a, Vector4 b) { return !(a == b); }
        public static Vector4 Lerp(Vector4 a, Vector4 b, float t) { return a + (b - a) * Mathf.Clamp01(t); }
        public bool Equals(Vector4 o) { return x.Equals(o.x) && y.Equals(o.y) && z.Equals(o.z) && w.Equals(o.w); }
        public override bool Equals(object o) { return o is Vector4 v && Equals(v); }
        public override int GetHashCode() { return HashCode.Combine(x, y, z, w); }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; }
        public static implicit operator Quaternion(U.Quaternion q) { return Same.As<U.Quaternion, Quaternion>(q); }
        public static implicit operator U.Quaternion(Quaternion q) { return Same.As<Quaternion, U.Quaternion>(q); }
        public static Quaternion identity { get { return new Quaternion(0f, 0f, 0f, 1f); } }
        public static Quaternion operator *(Quaternion a, Quaternion b) { return new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z); }
        public static Quaternion operator *(U.Quaternion a, Quaternion b) { return (Quaternion)a * b; }
        public static Quaternion operator *(Quaternion a, U.Quaternion b) { return a * (Quaternion)b; }
        public static Vector3 operator *(Quaternion q, Vector3 p)
        {
            float x = q.x * 2f, y = q.y * 2f, z = q.z * 2f, xx = q.x * x, yy = q.y * y, zz = q.z * z, xy = q.x * y, xz = q.x * z, yz = q.y * z, wx = q.w * x, wy = q.w * y, wz = q.w * z;
            return new Vector3((1f - (yy + zz)) * p.x + (xy - wz) * p.y + (xz + wy) * p.z, (xy + wz) * p.x + (1f - (xx + zz)) * p.y + (yz - wx) * p.z, (xz - wy) * p.x + (yz + wx) * p.y + (1f - (xx + yy)) * p.z);
        }
        public static Vector3 operator *(Quaternion q, U.Vector3 p) { return q * (Vector3)p; }
        public static float Dot(Quaternion a, Quaternion b) { return a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w; }
        public Quaternion normalized { get { float m = MathF.Sqrt(Dot(this, this)); return m < Mathf.Epsilon ? identity : new Quaternion(x / m, y / m, z / m, w / m); } }
        public static Quaternion Inverse(Quaternion q) { return new Quaternion(-q.x, -q.y, -q.z, q.w); }
        public static Quaternion AngleAxis(float angle, Vector3 axis) { float m = axis.magnitude; if (m < 1E-06f) return identity; float h = angle * Mathf.Deg2Rad * .5f, s = MathF.Sin(h) / m; return new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(h)); }
        public static Quaternion Euler(float x, float y, float z) { return AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward); }
        public static Quaternion Euler(Vector3 e) { return Euler(e.x, e.y, e.z); }
        public static float Angle(Quaternion a, Quaternion b) { float d = Mathf.Min(Mathf.Abs(Dot(a, b)), 1f); return d > .999999f ? 0f : MathF.Acos(d) * 2f * Mathf.Rad2Deg; }
        public static Quaternion SlerpUnclamped(Quaternion a, Quaternion b, float t)
        {
            float d = Dot(a, b); if (d < 0f) { d = -d; b = new Quaternion(-b.x, -b.y, -b.z, -b.w); }
            float p, q; if (d < .95f) { float o = MathF.Acos(d), s = MathF.Sin(o); p = MathF.Sin((1f - t) * o) / s; q = MathF.Sin(t * o) / s; } else { p = 1f - t; q = t; }
            return new Quaternion(a.x * p + b.x * q, a.y * p + b.y * q, a.z * p + b.z * q, a.w * p + b.w * q).normalized;
        }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) { return SlerpUnclamped(a, b, Mathf.Clamp01(t)); }
        public static Quaternion RotateTowards(Quaternion a, Quaternion b, float step) { float n = Angle(a, b); return n == 0f ? b : SlerpUnclamped(a, b, Mathf.Min(1f, step / n)); }
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b); if (a == Vector3.zero || b == Vector3.zero) return identity;
            if (d < -.99999f) { Vector3 s = Vector3.Cross(Vector3.right, a); if (s.sqrMagnitude < 1E-06f) s = Vector3.Cross(Vector3.up, a); return AngleAxis(180f, s); }
            Vector3 c = Vector3.Cross(a, b); return new Quaternion(c.x, c.y, c.z, 1f + d).normalized;
        }
        public static Quaternion LookRotation(Vector3 f) { return LookRotation(f, Vector3.up); }
        public static Quaternion LookRotation(Vector3 f, Vector3 up)
        {
            f = f.normalized; if (f == Vector3.zero) return identity; Vector3 r = Vector3.Cross(up, f); if (r.sqrMagnitude < 1E-10f) return FromToRotation(Vector3.forward, f); r = r.normalized; Vector3 u = Vector3.Cross(f, r);
            float t = r.x + u.y + f.z;
            if (t > 0f) { float s = MathF.Sqrt(t + 1f) * 2f; return new Quaternion((u.z - f.y) / s, (f.x - r.z) / s, (r.y - u.x) / s, .25f * s); }
            if (r.x > u.y && r.x > f.z) { float s = MathF.Sqrt(1f + r.x - u.y - f.z) * 2f; return new Quaternion(.25f * s, (u.x + r.y) / s, (f.x + r.z) / s, (u.z - f.y) / s); }
            if (u.y > f.z) { float s = MathF.Sqrt(1f + u.y - r.x - f.z) * 2f; return new Quaternion((u.x + r.y) / s, .25f * s, (f.y + u.z) / s, (f.x - r.z) / s); }
            { float s = MathF.Sqrt(1f + f.z - r.x - u.y) * 2f; return new Quaternion((f.x + r.z) / s, (f.y + u.z) / s, .25f * s, (r.y - u.x) / s); }
        }
    }

    /// Column after column in memory, the same as the engine's.
    [StructLayout(LayoutKind.Sequential)]
    public struct Matrix4x4
    {
        public float m00, m10, m20, m30, m01, m11, m21, m31, m02, m12, m22, m32, m03, m13, m23, m33;
        public static implicit operator Matrix4x4(U.Matrix4x4 m) { return Same.As<U.Matrix4x4, Matrix4x4>(m); }
        public static implicit operator U.Matrix4x4(Matrix4x4 m) { return Same.As<Matrix4x4, U.Matrix4x4>(m); }
        public static Matrix4x4 identity { get { return new Matrix4x4 { m00 = 1f, m11 = 1f, m22 = 1f, m33 = 1f }; } }
        public float this[int i] { get { if ((uint)i > 15u) throw new IndexOutOfRangeException(); return Unsafe.Add(ref m00, i); } set { if ((uint)i > 15u) throw new IndexOutOfRangeException(); Unsafe.Add(ref m00, i) = value; } }
        public float this[int row, int column] { get { return this[row + column * 4]; } set { this[row + column * 4] = value; } }
        public Vector3 MultiplyPoint3x4(Vector3 p) { return new Vector3(m00 * p.x + m01 * p.y + m02 * p.z + m03, m10 * p.x + m11 * p.y + m12 * p.z + m13, m20 * p.x + m21 * p.y + m22 * p.z + m23); }
        public Vector3 MultiplyVector(Vector3 p) { return new Vector3(m00 * p.x + m01 * p.y + m02 * p.z, m10 * p.x + m11 * p.y + m12 * p.z, m20 * p.x + m21 * p.y + m22 * p.z); }
        public Vector4 GetColumn(int i) { return new Vector4(this[i * 4], this[i * 4 + 1], this[i * 4 + 2], this[i * 4 + 3]); }
        public Vector4 GetRow(int i) { return new Vector4(this[i], this[i + 4], this[i + 8], this[i + 12]); }
        public void SetColumn(int i, Vector4 v) { this[i * 4] = v.x; this[i * 4 + 1] = v.y; this[i * 4 + 2] = v.z; this[i * 4 + 3] = v.w; }
        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b)
        {
            Matrix4x4 r;
            r.m00 = a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20 + a.m03 * b.m30; r.m01 = a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21 + a.m03 * b.m31; r.m02 = a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22 + a.m03 * b.m32; r.m03 = a.m00 * b.m03 + a.m01 * b.m13 + a.m02 * b.m23 + a.m03 * b.m33;
            r.m10 = a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20 + a.m13 * b.m30; r.m11 = a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21 + a.m13 * b.m31; r.m12 = a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22 + a.m13 * b.m32; r.m13 = a.m10 * b.m03 + a.m11 * b.m13 + a.m12 * b.m23 + a.m13 * b.m33;
            r.m20 = a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20 + a.m23 * b.m30; r.m21 = a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21 + a.m23 * b.m31; r.m22 = a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22 + a.m23 * b.m32; r.m23 = a.m20 * b.m03 + a.m21 * b.m13 + a.m22 * b.m23 + a.m23 * b.m33;
            r.m30 = a.m30 * b.m00 + a.m31 * b.m10 + a.m32 * b.m20 + a.m33 * b.m30; r.m31 = a.m30 * b.m01 + a.m31 * b.m11 + a.m32 * b.m21 + a.m33 * b.m31; r.m32 = a.m30 * b.m02 + a.m31 * b.m12 + a.m32 * b.m22 + a.m33 * b.m32; r.m33 = a.m30 * b.m03 + a.m31 * b.m13 + a.m32 * b.m23 + a.m33 * b.m33;
            return r;
        }
        public static Matrix4x4 operator *(U.Matrix4x4 a, Matrix4x4 b) { return (Matrix4x4)a * b; }
        public static Matrix4x4 operator *(Matrix4x4 a, U.Matrix4x4 b) { return a * (Matrix4x4)b; }
        public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s)
        {
            Vector3 a = q * new Vector3(s.x, 0f, 0f), b = q * new Vector3(0f, s.y, 0f), c = q * new Vector3(0f, 0f, s.z);
            return new Matrix4x4 { m00 = a.x, m10 = a.y, m20 = a.z, m01 = b.x, m11 = b.y, m21 = b.z, m02 = c.x, m12 = c.y, m22 = c.z, m03 = p.x, m13 = p.y, m23 = p.z, m33 = 1f };
        }
        /// For anything made of moving, turning and scaling, which is all a bone does.
        public Matrix4x4 inverse
        {
            get
            {
                double a = m00, b = m01, c = m02, d = m10, e = m11, f = m12, g = m20, h = m21, i = m22, det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
                if (det == 0.0) return default(Matrix4x4); double k = 1.0 / det;
                var r = new Matrix4x4 { m00 = (float)((e * i - f * h) * k), m01 = (float)((c * h - b * i) * k), m02 = (float)((b * f - c * e) * k), m10 = (float)((f * g - d * i) * k), m11 = (float)((a * i - c * g) * k), m12 = (float)((c * d - a * f) * k), m20 = (float)((d * h - e * g) * k), m21 = (float)((b * g - a * h) * k), m22 = (float)((a * e - b * d) * k), m33 = 1f };
                r.m03 = -(r.m00 * m03 + r.m01 * m13 + r.m02 * m23); r.m13 = -(r.m10 * m03 + r.m11 * m13 + r.m12 * m23); r.m23 = -(r.m20 * m03 + r.m21 * m13 + r.m22 * m23); return r;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BoneWeight
    {
        public float weight0, weight1, weight2, weight3; public int boneIndex0, boneIndex1, boneIndex2, boneIndex3;
        public static implicit operator BoneWeight(U.BoneWeight v) { return Same.As<U.BoneWeight, BoneWeight>(v); }
        public static implicit operator U.BoneWeight(BoneWeight v) { return Same.As<BoneWeight, U.BoneWeight>(v); }
    }

    public struct Bounds
    {
        public Vector3 center, extents;
        public Bounds(Vector3 c, Vector3 size) { center = c; extents = size * .5f; }
        public static implicit operator Bounds(U.Bounds v) { return Same.As<U.Bounds, Bounds>(v); }
        public static implicit operator U.Bounds(Bounds v) { return Same.As<Bounds, U.Bounds>(v); }
        public Vector3 size { get { return extents * 2f; } set { extents = value * .5f; } }
        public Vector3 min { get { return center - extents; } }
        public Vector3 max { get { return center + extents; } }
        public void SetMinMax(Vector3 a, Vector3 b) { extents = (b - a) * .5f; center = a + extents; }
        public void Encapsulate(Vector3 p) { SetMinMax(Vector3.Min(min, p), Vector3.Max(max, p)); }
        public void Encapsulate(Bounds b) { Encapsulate(b.min); Encapsulate(b.max); }
        public void Expand(float a) { a *= .5f; extents += new Vector3(a, a, a); }
        public float SqrDistance(Vector3 p) { Vector3 q = Vector3.Max(min, Vector3.Min(max, p)); return (q - p).sqrMagnitude; }
        public bool Contains(Vector3 p) { Vector3 a = min, b = max; return p.x >= a.x && p.y >= a.y && p.z >= a.z && p.x <= b.x && p.y <= b.y && p.z <= b.z; }
    }

    public static class Mathf
    {
        public const float PI = 3.14159274f, Deg2Rad = .0174532924f, Rad2Deg = 57.29578f, Infinity = float.PositiveInfinity, Epsilon = 1.401298E-45f;
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Min(float a, float b) { return a < b ? a : b; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Max(float a, float b) { return a > b ? a : b; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public static int Min(int a, int b) { return a < b ? a : b; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public static int Max(int a, int b) { return a > b ? a : b; }
        public static float Min(params float[] v) { if (v.Length == 0) return 0f; float m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] < m) m = v[i]; return m; }
        public static float Max(params float[] v) { if (v.Length == 0) return 0f; float m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] > m) m = v[i]; return m; }
        public static int Min(params int[] v) { if (v.Length == 0) return 0; int m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] < m) m = v[i]; return m; }
        public static int Max(params int[] v) { if (v.Length == 0) return 0; int m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] > m) m = v[i]; return m; }
        public static float Abs(float a) { return MathF.Abs(a); }
        public static int Abs(int a) { return Math.Abs(a); }
        public static float Sqrt(float a) { return MathF.Sqrt(a); }
        public static float Sin(float a) { return MathF.Sin(a); }
        public static float Cos(float a) { return MathF.Cos(a); }
        public static float Tan(float a) { return MathF.Tan(a); }
        public static float Acos(float a) { return MathF.Acos(a); }
        public static float Asin(float a) { return MathF.Asin(a); }
        public static float Atan(float a) { return MathF.Atan(a); }
        public static float Atan2(float a, float b) { return MathF.Atan2(a, b); }
        public static float Pow(float a, float b) { return MathF.Pow(a, b); }
        public static float Exp(float a) { return MathF.Exp(a); }
        public static float Log(float a) { return MathF.Log(a); }
        public static float Floor(float a) { return MathF.Floor(a); }
        public static float Ceil(float a) { return MathF.Ceiling(a); }
        public static float Round(float a) { return MathF.Round(a); }
        public static int FloorToInt(float a) { return (int)MathF.Floor(a); }
        public static int CeilToInt(float a) { return (int)MathF.Ceiling(a); }
        public static int RoundToInt(float a) { return (int)MathF.Round(a); }
        public static float Sign(float a) { return a >= 0f ? 1f : -1f; }
        public static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        public static int Clamp(int v, int a, int b) { return v < a ? a : v > b ? b : v; }
        public static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * Clamp01(t); }
        public static float LerpUnclamped(float a, float b, float t) { return a + (b - a) * t; }
        public static float InverseLerp(float a, float b, float v) { return a != b ? Clamp01((v - a) / (b - a)) : 0f; }
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = -2f * t * t * t + 3f * t * t; return b * t + a * (1f - t); }
        public static float MoveTowards(float a, float b, float step) { return Abs(b - a) <= step ? b : a + Sign(b - a) * step; }
        public static float Repeat(float t, float l) { return Clamp(t - Floor(t / l) * l, 0f, l); }
        public static float HalfToFloat(ushort h) { return (float)BitConverter.UInt16BitsToHalf(h); }
        public static ushort FloatToHalf(float f) { return BitConverter.HalfToUInt16Bits((System.Half)f); }
    }
}
