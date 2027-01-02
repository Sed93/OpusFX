// OpusFX.Server 1.0.2 - a page on the SPT server with the settings of the headless. Made by Claude (Opus).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Servers.Http;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Web;
using SPTarkov.Server.Web.Services;
using SPTarkov.Server.Web.Utils;

namespace OpusFX.Server
{
    public record Metadata : IModMetadata, IModBlazorMetadata
    {
        public string ModGuid { get; init; } = "local.opusfx.server";
        public string Name { get; init; } = "OpusFX";
        public string Author { get; init; } = "Sed";
        public List<string> Contributors { get; init; }
        public SemanticVersioning.Version Version { get; init; } = new SemanticVersioning.Version("1.0.2");
        public SemanticVersioning.Range SptVersion { get; init; } = new SemanticVersioning.Range("~5.0.0");
        public bool HasPrepatcher { get; init; }
        public List<string> Incompatibilities { get; init; }
        public Dictionary<string, SemanticVersioning.Range> ModDependencies { get; init; }
        public string Url { get; init; } = "https://github.com/Sed93/OpusFX";
        public string License { get; init; } = "CC BY-NC-SA 4.0";
        public string WWWRootUrl { get; init; }
        public string HomePage { get; init; } = "/opusfx/";
        public string HomePageDescription { get; init; } = "OpusFX settings of the headless";
    }

    /// What a headless sends: its settings as text, or nothing when they are still the same.
    public record Report : IRequestData { [JsonPropertyName("list")] public string List { get; set; } }

    /// The headless asks every few seconds whether somebody moved a slider.
    [Injectable]
    public class Routes(JsonUtil json, Desk desk) : StaticRouter(json, [new RouteAction<Report>("/opusfx/headless", (url, body, session, output, stop) => new ValueTask<string>(desk.Answer(session.ToString(), body?.List, stop)))]);

    /// Keeps what the headless told, and what it still has to change.
    [Injectable(InjectionType.Singleton)]
    public class Desk(IServiceProvider services, SaveServer saves, ISptLogger<Desk> log)
    {
        private sealed class Host { internal string Name; internal DateTime Seen; internal JsonArray List; internal readonly JsonObject Todo = new(); internal TaskCompletionSource Bell = New(); }
        private static TaskCompletionSource New() => new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Dictionary<string, Host> _hosts = new(); private readonly object _one = new(); private object _fika; private bool _looked;

        /// Fika knows who is a headless. It is looked up by name, so this also loads without it.
        private System.Collections.IDictionary Headless()
        {
            if (!_looked) { _looked = true; Type t = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "FikaServer")?.GetType("FikaServer.Services.Headless.HeadlessService"); if (t != null) _fika = services.GetService(t); if (_fika == null) log.Warning("[OpusFX] No Fika with a headless here, the page stays empty."); }
            return _fika?.GetType().GetProperty("HeadlessClients")?.GetValue(_fika) as System.Collections.IDictionary;
        }
        private object Of(string id) { System.Collections.IDictionary all = Headless(); if (all != null) foreach (System.Collections.DictionaryEntry e in all) if (e.Key.ToString() == id) return e.Value; return null; }

        /// Nothing to do? Then the answer waits until there is, for a while. That way a slider counts at once, and hardly any questions are asked.
        internal async Task<string> Answer(string id, string list, CancellationToken stop)
        {
            string now = Heard(id, list); Task bell; lock (_one) { if (!string.IsNullOrEmpty(list) || !_hosts.TryGetValue(id, out Host h) || h.List == null || h.Todo.Count > 0) return now; bell = h.Bell.Task; }
            await Task.WhenAny(bell, Task.Delay(20000, stop)); return Heard(id, null);
        }

        private string Heard(string id, string list)
        {
            if (Of(id) == null) return "{\"wait\":true}"; // only a headless has something to say here
            lock (_one)
            {
                if (!_hosts.TryGetValue(id, out Host h)) { h = new Host { Name = NameOf(id) }; _hosts[id] = h; }
                h.Seen = DateTime.UtcNow;
                if (!string.IsNullOrEmpty(list) && list.Length < 200000) try { if (JsonNode.Parse(list) is JsonArray a && a.Count < 200 && a.All(x => x is JsonObject)) { if (h.List == null) log.Info("[OpusFX] The settings of " + h.Name + " are at /opusfx/"); h.List = a; foreach (string done in h.Todo.Where(t => Same(Find(h, t.Key)?["value"], t.Value)).Select(t => t.Key).ToList()) h.Todo.Remove(done); } } catch (JsonException) { }
                return new JsonObject { ["need"] = h.List == null, ["set"] = h.Todo.DeepClone() }.ToJsonString();
            }
        }

        private string NameOf(string id) { try { string n = saves.GetProfile(new MongoId(id))?.CharacterData?.PmcData?.Info?.Nickname; return string.IsNullOrEmpty(n) ? "Headless" : n; } catch { return "Headless"; } }
        private static JsonObject Find(Host h, string key) => h.List?.OfType<JsonObject>().FirstOrDefault(x => x["key"]?.ToString() == key);
        private static double? Number(JsonNode n) => n is JsonValue v ? v.TryGetValue(out bool b) ? (b ? 1 : 0) : v.TryGetValue(out double d) ? d : null : null;
        private static bool Same(JsonNode a, JsonNode b) => Number(a) is double x && Number(b) is double y && Math.Abs(x - y) < .0005;

        /// For the page: every headless with its settings, those that are still on their way included.
        internal JsonObject State()
        {
            lock (_one)
            {
                var all = new JsonArray();
                foreach (var (id, h) in _hosts)
                {
                    if (h.List == null) continue; object fika = Of(id); var list = (JsonArray)h.List.DeepClone(); foreach (JsonNode x in list) if (h.Todo.TryGetPropertyValue(x["key"]?.ToString() ?? "", out JsonNode v)) x["value"] = v.DeepClone();
                    bool here = fika != null && DateTime.UtcNow - h.Seen < TimeSpan.FromSeconds(40);
                    all.Add((JsonNode)new JsonObject { ["id"] = id, ["name"] = h.Name, ["on"] = here, ["raid"] = here && fika.GetType().GetProperty("State")?.GetValue(fika)?.ToString() == "IN_RAID", ["todo"] = h.Todo.Count, ["list"] = list });
                }
                return new JsonObject { ["hosts"] = all, ["fika"] = Headless() != null, ["silent"] = (Headless()?.Count ?? 0) > 0 && all.Count == 0 };
            }
        }

        /// Only settings that exist, and only values they allow.
        internal bool Set(string id, string key, JsonNode value)
        {
            lock (_one)
            {
                if (id == null || key == null || !_hosts.TryGetValue(id, out Host h) || Find(h, key) is not JsonObject s || Number(value) is not double v || double.IsNaN(v) || double.IsInfinity(v)) return false;
                string type = s["type"]?.ToString(); if (type != "bool") v = Math.Clamp(v, Math.Min(Number(s["min"]) ?? 0, Number(s["max"]) ?? 0), Math.Max(Number(s["min"]) ?? 0, Number(s["max"]) ?? 0));
                h.Todo[key] = type == "bool" ? JsonValue.Create(v > .5) : type == "int" ? JsonValue.Create((int)Math.Round(v)) : JsonValue.Create(Math.Round(v, 3)); h.Bell.TrySetResult(); h.Bell = New(); return true;
            }
        }
    }

    /// The same sign-in as the server's own admin pages, and only for administrators.
    [Injectable(InjectionType.Singleton)]
    public class Page(AuthService auth, HttpConfig http, Desk desk) : IHttpListener
    {
        private static readonly byte[] Html = Read();
        private static byte[] Read() { using Stream s = typeof(Page).Assembly.GetManifestResourceStream("page.html"); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
        private static bool Is(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

        public bool CanHandle(HttpContext c) { string p = (c.Request.Path.Value ?? "").TrimEnd('/'); return !c.WebSockets.IsWebSocketRequest && (Is(p, "/opusfx") || Is(p, "/opusfx/state") || Is(p, "/opusfx/set")); }

        /// 0 = come in, 1 = sign in first, 2 = needs a new password, 3 = not an administrator.
        private async Task<int> Ask(HttpContext c)
        {
            // Mods answer before the server works out who is asking, so that is done here. The server's own PC gets in without a password, unless its settings say otherwise.
            AuthenticateResult r = await c.AuthenticateAsync("SptWebCookie"); var w = http.WebAuthenticationConfig; bool home = !w.Enabled || (!w.RequireCredentialsOnLocalhost && LocalVisitor.IsLocal(c));
            ClaimsPrincipal who = r.Succeeded ? r.Principal : home ? auth.CreateAutomaticPrincipal() : null;
            return who?.Identity == null || !who.Identity.IsAuthenticated ? 1 : AuthService.MustChangePassword(who) ? 2 : who.HasClaim("isAdministrator", "true") ? 0 : 3;
        }

        public async Task HandleAsync(MongoId session, HttpContext c, CancellationToken stop)
        {
            string p = c.Request.Path.Value.TrimEnd('/'); int door = await Ask(c); c.Response.Headers.CacheControl = "no-store"; c.Response.Headers["X-Frame-Options"] = "DENY"; c.Response.Headers["X-Content-Type-Options"] = "nosniff";
            if (Is(p, "/opusfx"))
            {
                if (door is 1 or 2) { c.Response.Redirect((door == 1 ? "/login" : "/change-password") + "?returnUrl=%2Fopusfx%2F"); return; }
                if (door == 3) { c.Response.StatusCode = 403; await c.Response.WriteAsync("This page is for administrators.", stop); return; }
                c.Response.ContentType = "text/html; charset=utf-8"; await c.Response.Body.WriteAsync(Html, stop); return;
            }
            if (door != 0) { c.Response.StatusCode = 401; return; }
            if (Is(p, "/opusfx/set"))
            {
                // Another site open in the same browser must not get in with the user's sign-in.
                bool ours = Uri.TryCreate(c.Request.Headers.Origin.ToString(), UriKind.Absolute, out Uri from) && Is(from.Authority, c.Request.Host.Value ?? "");
                if (!HttpMethods.IsPost(c.Request.Method) || !ours || c.Request.ContentLength is null or > 20000) { c.Response.StatusCode = 400; return; }
                JsonObject m = null; try { m = await JsonNode.ParseAsync(c.Request.Body, cancellationToken: stop) as JsonObject; } catch (JsonException) { }
                bool ok = m?["set"] is JsonObject; if (ok) foreach (var (key, value) in (JsonObject)m["set"]) ok &= desk.Set(m["id"]?.ToString(), key, value);
                if (!ok) c.Response.StatusCode = 400; return;
            }
            c.Response.ContentType = "application/json"; await c.Response.WriteAsync(desk.State().ToJsonString(), Encoding.UTF8, stop);
        }
    }
}
