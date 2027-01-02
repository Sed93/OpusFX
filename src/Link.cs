// OpusFX - the messages between players, through Fika. Only touched when Fika is there.
using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using Fika.Core.Main.Players;
using Fika.Core.Modding;
using Fika.Core.Modding.Events;
using Fika.Core.Networking;
using Fika.Core.Networking.LiteNetLib;
using Fika.Core.Networking.LiteNetLib.Utils;
using Fika.Core.Networking.Packets.World;
using UnityEngine;
using Vector3 = OpusFX.Vector3;

namespace OpusFX
{
    /// "I have OpusFX too."
    public struct OpusHello : INetSerializable
    {
        public byte Version;
        public void Serialize(NetDataWriter w) { w.Put(Version); }
        public void Deserialize(NetDataReader r) { Version = r.GetByte(); }
    }

    /// One moment of one falling body, about 145 bytes.
    public struct OpusPose : INetSerializable
    {
        internal Pose12 Pose;
        public void Serialize(NetDataWriter w)
        {
            Pose12 p = Pose; w.Put(p.Body); w.Put(p.Turn); w.Put(p.Time); w.Put(p.End); w.Put(p.Mask); Vector3 o = p.P[0]; w.Put(o.x); w.Put(o.y); w.Put(o.z);
            for (int i = 0; i < Pose12.Count; i++) if (p.Has(i)) { Vector3 d = p.P[i] - o; if (i > 0) { w.Put(Pose12.Short(d.x)); w.Put(Pose12.Short(d.y)); w.Put(Pose12.Short(d.z)); } w.Put(Pose12.Small(p.Q[i])); }
        }
        public void Deserialize(NetDataReader r)
        {
            var p = new Pose12 { Body = r.GetInt(), Turn = r.GetUShort(), Time = r.GetFloat(), End = r.GetBool(), Mask = r.GetUShort() }; var o = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
            for (int i = 0; i < Pose12.Count; i++) if (p.Has(i)) { p.P[i] = i == 0 ? o : o + new Vector3(Pose12.Long(r.GetShort()), Pose12.Long(r.GetShort()), Pose12.Long(r.GetShort())); p.Q[i] = Pose12.Big(r.GetUInt()); }
            Pose = p;
        }
    }

    /// An arm, a leg, a head or half a body that came off.
    public struct OpusCut : INetSerializable
    {
        internal Shared.Cut Cut;
        public void Serialize(NetDataWriter w) { w.Put(Cut.Body); w.Put((byte)Cut.What); w.Put(Cut.Seed); w.Put(Cut.Power); w.Put(Cut.Dir.x); w.Put(Cut.Dir.y); w.Put(Cut.Dir.z); }
        public void Deserialize(NetDataReader r) { Cut = new Shared.Cut { Body = r.GetInt(), What = r.GetByte(), Seed = r.GetInt(), Power = r.GetFloat(), Dir = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()) }; }
    }

    /// The settings of the host.
    public struct OpusRules : INetSerializable
    {
        internal float[] All;
        public void Serialize(NetDataWriter w) { w.Put((byte)All.Length); foreach (float f in All) w.Put(f); }
        public void Deserialize(NetDataReader r) { All = new float[r.GetByte()]; for (int i = 0; i < All.Length; i++) All[i] = r.GetFloat(); }
    }

    internal static class Link
    {
        private const byte Version = 4;
        /// The host says he has OpusFX with a message Fika itself knows, about a body that does not exist. Players without OpusFX ignore it.
        private const int Nobody = -55500000;

        private static IFikaNetworkManager _net; private static FikaServer _host; private static readonly HashSet<NetPeer> _with = new HashSet<NetPeer>();
        private static readonly Dictionary<int, (ushort Turn, int Who)> _who = new Dictionary<int, (ushort, int)>();
        private static float[] _rules; private static float _next; private static GameWorld _world; private static bool _told, _headless;

        internal static void Install(bool headless)
        {
            _headless = headless;
            FikaEventDispatcher.SubscribeEvent<FikaNetworkManagerCreatedEvent>(e => Plugin.Safe("Link up", () => Up(e.Manager)));
            FikaEventDispatcher.SubscribeEvent<FikaNetworkManagerDestroyedEvent>(e => Plugin.Safe("Link down", Down));
            Plugin.Log.LogInfo(headless ? "Headless: only passing falls on between the players." : "Falls are shared with others who have OpusFX.");
        }

        private static void Up(IFikaNetworkManager net)
        {
            Down(); _net = net; _host = net as FikaServer;
            if (_host != null) { _host.RegisterPacket<OpusHello, NetPeer>(Hello); _host.RegisterPacket<OpusPose, NetPeer>(FromPeer); _host.RegisterPacket<OpusCut, NetPeer>(CutFromPeer); }
            else { net.RegisterPacket<OpusPose>(p => Plugin.Safe("Fall from the host", () => Shared.Got(p.Pose))); net.RegisterPacket<OpusRules>(x => Plugin.Safe("Settings of the host", () => Rules.Take(x.All))); net.RegisterPacket<OpusCut>(c => Plugin.Safe("Cut from the host", () => Shared.Got(c.Cut))); }
        }

        private static void Down() { _net = null; _host = null; _with.Clear(); _who.Clear(); _world = null; _told = false; _rules = null; Rules.Own(); Shared.Ready = false; Shared.Send = null; Shared.Say = null; Shared.Forget(); }

        internal static int IdOf(Player p) { FikaPlayer f = p != null ? p.As<FikaPlayer>() : null; return f != null ? f.NetId : 0; }

        // ---- as the host

        /// Every few seconds, all raid long: who loses the connection and comes back is a stranger, and has to say hello again.
        internal static void Tick()
        {
            if (_host == null || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 3f; Lost();
            GameWorld w = Singleton<GameWorld>.Instance; if (w == null) return; if (_world != w) { _world = w; _who.Clear(); if (_headless) Plugin.Safe("Settings", Plugin.I.Config.Reload); } Changed();
            var p = new CorpsePositionPacket(); p.Data.Id = Nobody - Version; _host.SendData(ref p, DeliveryMethod.ReliableOrdered, false);
        }

        private static void Lost()
        {
            int n = _with.RemoveWhere(x => x.ConnectionState != ConnectionState.Connected); if (n > 0) Plugin.Log.LogInfo("Lost " + n + " player with OpusFX, " + _with.Count + " now.");
        }

        /// Turned a slider in the middle of a raid? Then it turns for everybody.
        private static void Changed()
        {
            float[] now = Rules.Now(); bool same = _rules != null; for (int i = 0; same && i < now.Length; i++) same = now[i] == _rules[i]; if (same) return;
            _rules = now; foreach (NetPeer x in _with) if (x.ConnectionState == ConnectionState.Connected) { var p = new OpusRules { All = now }; _host.SendDataToPeer(ref p, DeliveryMethod.ReliableOrdered, x); }
        }

        private static void Hello(OpusHello h, NetPeer from)
        {
            Plugin.Safe("Hello", () =>
            {
                if (h.Version != Version) { if (!_told) Plugin.Log.LogWarning("Somebody has another version of OpusFX, his falls are his own."); _told = true; return; }
                if (!_with.Add(from)) return; var r = new OpusRules { All = _rules ?? (_rules = Rules.Now()) }; _host.SendDataToPeer(ref r, DeliveryMethod.ReliableOrdered, from); Plugin.Log.LogInfo("A player with OpusFX, " + _with.Count + " now."); if (!_headless) { Shared.Ready = true; Shared.Send = Mine; Shared.Say = c => Pass(new OpusCut { Cut = c }, null); }
            });
        }

        /// The first who speaks for a body keeps it, until somebody shoots it again.
        private static bool Allowed(Pose12 p, int who)
        {
            if (_who.TryGetValue(p.Body, out var w) && (p.Turn < w.Turn || (p.Turn == w.Turn && who != w.Who))) return false; _who[p.Body] = (p.Turn, who); return true;
        }

        private static void FromPeer(OpusPose p, NetPeer from) { Plugin.Safe("Fall from a player", () => { if (!Allowed(p.Pose, from.Id)) return; Pass(p, from); if (!_headless) Shared.Got(p.Pose); }); }
        private static void Mine(Pose12 p) { Shared.Heads = _with.Count; if (_host != null && Allowed(p, -1)) Pass(new OpusPose { Pose = p }, null); }
        private static void CutFromPeer(OpusCut c, NetPeer from) { Plugin.Safe("Cut from a player", () => { Pass(c, from); if (!_headless) Shared.Got(c.Cut); }); }
        private static void Pass(OpusCut c, NetPeer not) { foreach (NetPeer x in _with) if (x != not && x.ConnectionState == ConnectionState.Connected) _host.SendDataToPeer(ref c, DeliveryMethod.ReliableOrdered, x); }
        private static void Pass(OpusPose p, NetPeer not)
        {
            foreach (NetPeer x in _with) if (x != not && x.ConnectionState == ConnectionState.Connected) _host.SendDataToPeer(ref p, p.Pose.End ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable, x);
        }

        // ---- as a guest

        /// True when this was the host saying hello, and not a body.
        internal static bool Heard(int id)
        {
            if (id > Nobody || id < Nobody - 255) return false; if (_net == null || _host != null) return true;
            if (id != Nobody - Version) { if (!_told) Plugin.Log.LogWarning("The host has another version of OpusFX, falls are not shared."); _told = true; return true; }
            var h = new OpusHello { Version = Version }; _net.SendData(ref h, DeliveryMethod.ReliableOrdered, false);
            if (!_told) Plugin.Log.LogInfo("The host has OpusFX too, falls are shared."); _told = true;
            Shared.Send = p => { var x = new OpusPose { Pose = p }; _net.SendData(ref x, p.End ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable, false); }; Shared.Say = c => { var x = new OpusCut { Cut = c }; _net.SendData(ref x, DeliveryMethod.ReliableOrdered, false); }; Shared.Ready = true; return true;
        }
    }
}
