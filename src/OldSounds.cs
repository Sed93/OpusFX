// The dying sounds from before 5.6, for everybody who likes those better.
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
    /// Groans while he falls, then one sound of ours on the ground and a last breath.
    internal class OldDying : IDying
    {
        public Body Body { get; }
        private readonly Transform _head;
        private readonly Rigidbody _hips;
        private readonly GameObject _go;
        private readonly AudioSource _voice, _throat, _grunt;
        private readonly AudioLowPassFilter _wall;
        private readonly TagBank _hurt;
        private readonly Struggle _struggle;
        private readonly Sound _fight, _last;
        private readonly Struggle.Kind _kind;
        private readonly float _start, _groanVolume; private float _cut;
        private readonly string _who;
        private readonly float _lastFrom; private readonly bool _rattle;
        private float _pitch, _lastPitch = .9f, _nextListen, _loudest = .001f;
        private float _taken, _down = -1f, _began = -1f, _duckUntil, _nextGrunt, _nextLook, _muffle = 1f, _fade = 1f;
        private bool _groaning, _breathing, _silent;

        internal OldDying(Body b, Death d, Struggle struggle)
        {
            Body = b;
            _head = b.Bones.TryGetValue("Base HumanHead", out Transform t) && t != null ? t : b.Root;
            if (b.Bones.TryGetValue("Base HumanPelvis", out Transform p) && p != null && p.GetComponent<RigidbodySpawner>() is RigidbodySpawner ps && ps != null) _hips = ps.Rigidbody;
            BaseSpeaker speaker = d.Player != null ? d.Player.Speaker : null;
            BetterSource speech = d.Player != null ? d.Player.SpeechSource : null;

            _go = new GameObject("OpusFX voice");
            _go.transform.position = _head.position;
            AudioSource like = speech != null ? speech.Source1 : null;
            _voice = Source(_go, like); _grunt = Source(_go, like); _throat = Source(_go, like);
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
            _hurt = hurt;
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
                if (name == "OWN") { second.Clip.LoadAudioData(); _fight = new Sound { Clip = second.Clip, Length = second.Clip.length }; }
                else _fight = Sound.Old(name);
                _kind = name == "C2" ? Struggle.Kind.Gasp : name == "C4" ? Struggle.Kind.Weak : name == "OWN" ? Struggle.Kind.Agony : Struggle.Kind.Choke;
                if (_fight != null) _cut = Mathf.Min(5f, _fight.Length) * UnityEngine.Random.Range(.75f, 1f);
            }
            if (fights || UnityEngine.Random.value < .4f * Mathf.Min(1f, Plugin.StruggleChance.Value / 50f)) 
            {
                // Half of them rattle, tuned to their voice. The others just breathe out the way they always did.
                if (breath != null && UnityEngine.Random.value < .5f)
                {
                    breath.Clip.LoadAudioData();
                    float length = Mathf.Min(breath.Clip.length, UnityEngine.Random.Range(2.4f, 3.4f));
                    _last = new Sound { Clip = breath.Clip, Length = length };
                    _lastFrom = UnityEngine.Random.Range(0f, Mathf.Max(0f, breath.Clip.length - length - .2f));
                }
                else { _last = Sound.Old("B1"); _rattle = true; }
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
                _pitch = _fight != null && _fight.Beat == null ? 1f : (his > 0f && other > 0f ? Mathf.Clamp(his / other, .78f, 1.1f) : .9f) * UnityEngine.Random.Range(.97f, 1.03f);
                _lastPitch = _last == null ? _pitch : _last.Beat == null ? .92f : .95f * (his > 0f && _last.Pitch > 0f ? Mathf.Clamp(his / _last.Pitch, .78f, 1.1f) : Mathf.Min(_pitch, .95f));
                if (_last != null) _struggle.Begin(_fight, _kind, _cut, _last, _pitch);
                if (Plugin.LogHits.Value && _last != null) Plugin.Log.LogInfo("On the ground: " + (_fight != null ? _kind + " for " + (_cut / _pitch).ToString("0.0") + " s" : "last breath") + (_rattle ? ", then a rattle" : ", then his own breath") + ", pitch " + _pitch.ToString("0.00") + (his > 0f ? " for a voice of " + his.ToString("0") + " Hz" : "") + ", movement " + _struggle.State);
                AudioClip clip = _fight != null ? _fight.Clip : _last != null ? _last.Clip : null;
                _breathing = _fight == null;
                if (clip != null) { _throat.clip = clip; _throat.pitch = _fight != null ? _pitch : _lastPitch; _throat.time = _fight != null ? 0f : _lastFrom; _throat.Play(); }
            }
            if (_struggle.Longer > 0f) { _cut += _struggle.Longer; _struggle.Longer = 0f; if (!_breathing) _throat.loop = true; } // he crawls: his sound goes on for as long as he does
            float age = _began < 0f ? 0f : (now - _began) * _pitch, end = _last == null ? .5f : _cut + _last.Length;
            if (!_breathing && _began >= 0f && age >= _cut)
            {
                _breathing = true; _loudest = .001f;
                _throat.Stop(); _throat.loop = false; _throat.clip = _last.Clip; _throat.volume = 0f; _throat.pitch = _lastPitch; _throat.time = _lastFrom; _throat.Play();
            }
            float duck = now < _duckUntil ? .15f : 1f;
            _voice.volume = Mathf.MoveTowards(_voice.volume, _began < 0f && _groaning ? _groanVolume * volume * duck : 0f, dt * (_began < 0f ? 4f : 1.2f));
            // Weaker and weaker: a little under his groans at first, about half of that at the end, and only a whisper for the last breath.
            float level = (_groanVolume > 0f ? _groanVolume : .34f) * (_breathing ? (_last != null && _last.Beat == null ? 1.1f : .42f) * Mathf.Clamp01((end - age) / 1.2f) : Mathf.Lerp(1f, .6f, age / Mathf.Max(.1f, _cut)) * Mathf.Clamp01((_cut - age) / .45f));
            _throat.volume = _began < 0f ? 0f : Mathf.MoveTowards(_throat.volume, level * volume * duck, dt * (_breathing ? .8f : 2.5f));
            if (now >= _nextListen && volume > 0f)
            {
                _nextListen = now + .035f;
                if (_began < 0f) { if (_groaning && _voice.isPlaying) Ear.Listen(_voice, _who); }
                else
                {
                    Sound now2 = _breathing ? _last : _fight;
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

        public void Dispose() { _struggle.Stop(); if (_go != null) UnityEngine.Object.Destroy(_go); }
    }
}
