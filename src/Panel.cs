// OpusFX - the settings page on the SPT server. Only a headless uses this: it has no screen and no F12.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using BepInEx.Configuration;
using SPTushonka.Common.Http;
using UnityEngine;

namespace OpusFX
{
    internal static class Panel
    {
        private static Task<string> _asked; private static float _next = 5f; private static int _failed; private static string _told; private static bool _need = true, _met;

        /// Tells the server what is set here, and does what the page says. The server may take its time, the game does not wait for it.
        internal static void Tick()
        {
            if (_asked != null)
            {
                if (!_asked.IsCompleted) return; Task<string> t = _asked; _asked = null; JsonObject m = null;
                try { m = t.IsCompletedSuccessfully ? JsonNode.Parse(t.Result) as JsonObject : null; } catch (JsonException) { }
                if (m == null || (m["need"] == null && m["wait"] == null)) { if (++_failed == 3) Plugin.Log.LogInfo("No settings page on the server. With OpusFX.Server there is one at /opusfx/."); _next = Time.unscaledTime + (_failed < 3 ? 10f : 60f); _need = true; return; }
                _failed = 0; _next = Time.unscaledTime + (Time.unscaledTime - _since > 3f ? .2f : 5f); if (m["wait"] != null) { _need = true; return; }
                if (!_met) { _met = true; Plugin.Log.LogInfo("The settings page on the server is at " + RequestHandler.Host + "/opusfx/"); }
                _need = (bool)m["need"]; if (m["set"] is JsonObject set && set.Count > 0) { Plugin.Safe("Settings from the page", () => Take(set)); _need = true; _next = 0f; }
            }
            if (Time.unscaledTime < _next) return;
            string list = Tell(), body; if (list == _told && !_need) body = "{}"; else { body = new JsonObject { ["list"] = list }.ToJsonString(); _told = list; }
            _since = Time.unscaledTime; _asked = Task.Run(() => Ask(body));
        }

        private static float _since, _said = -99f;
        /// Straight to the server. RequestHandler would write two lines into the log for every single question.
        private static async Task<string> Ask(string body) { byte[] back = await RequestHandler.HttpClient.PostAsync("/opusfx/headless", Encoding.UTF8.GetBytes(body)).ConfigureAwait(false); return back == null ? null : Encoding.UTF8.GetString(back); }

        private static string Name(ConfigEntryBase e) { return e.Definition.Section + "|" + e.Definition.Key; }

        private static string Tell()
        {
            var all = new JsonArray();
            foreach (ConfigEntryBase e in Rules.Entries)
            {
                if (e == Plugin.Always.Entry) continue; // only for testing
                var look = e.Description.Tags.OfType<ConfigurationManagerAttributes>().FirstOrDefault(); object range = e.Description.AcceptableValues;
                var o = new JsonObject { ["key"] = Name(e), ["group"] = look?.Category ?? e.Definition.Section, ["name"] = look?.DispName ?? e.Definition.Key, ["text"] = e.Description.Description, ["more"] = look?.IsAdvanced == true, ["type"] = e.SettingType == typeof(bool) ? "bool" : e.SettingType == typeof(int) ? "int" : "float", ["value"] = Value(e.BoxedValue), ["normal"] = Value(e.DefaultValue) };
                if (range is AcceptableValueRange<float> f) { o["min"] = f.MinValue; o["max"] = f.MaxValue; o["percent"] = f.MinValue == 0f && f.MaxValue == 100f; } else if (range is AcceptableValueRange<int> n) { o["min"] = n.MinValue; o["max"] = n.MaxValue; }
                all.Add((JsonNode)o);
            }
            return all.ToJsonString();
        }
        private static JsonNode Value(object v) { return v is bool b ? JsonValue.Create(b) : v is int i ? JsonValue.Create(i) : JsonValue.Create(Math.Round(Convert.ToDouble(v), 3)); }

        private static void Take(JsonObject set)
        {
            int n = 0;
            foreach (ConfigEntryBase e in Rules.Entries)
            {
                if (!set.TryGetPropertyValue(Name(e), out JsonNode x) || !(x is JsonValue v)) continue;
                if (e.SettingType == typeof(bool)) { if (!v.TryGetValue(out bool on)) continue; e.BoxedValue = on; }
                else { if (!v.TryGetValue(out double d) || double.IsNaN(d) || double.IsInfinity(d)) continue; e.BoxedValue = e.SettingType == typeof(int) ? (object)(int)Math.Round(d) : (float)d; } // kept within its range by the setting itself
                n++;
            }
            if (Time.unscaledTime - _said > 20f) { _said = Time.unscaledTime; Plugin.Log.LogInfo(n + " changed on the settings page."); }
        }

        internal static void Open() { Application.OpenURL(RequestHandler.Host.TrimEnd('/') + "/opusfx/"); }
    }
}
