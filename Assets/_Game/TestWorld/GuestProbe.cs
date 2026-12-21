using System;
using System.Collections.Generic;
using PlanetHarvest.Core;
using PlanetHarvest.Net;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.TestWorld
{
    /// <summary>
    /// A guest without a game of its own: a second TCP link inside this process that says hello, receives the world and sends
    /// intents like a real guest. It shows what the host sends and decides; how a guest's screen looks needs a second instance.
    /// </summary>
    public sealed class GuestProbe : IDisposable
    {
        private readonly TcpCrewTransport link = new TcpCrewTransport();
        private readonly VoxelData data;
        private readonly string world, id;
        private int epoch;
        private bool greeted;

        public GuestProbe(VoxelPlanet planet, string id)
        {
            data = planet.Data;
            world = planet.WorldKey;
            this.id = id;
            link.Received += OnPacket;
        }

        /// <summary>The world arrived; every later update keeps <see cref="Buildings"/> and <see cref="Cells"/> current.</summary>
        public bool Ready => Seat > 0;
        public int Seat { get; private set; }
        public HashSet<Vector3Int> Cells { get; } = new HashSet<Vector3Int>();
        public Buildings.BuildingsSnapshot Buildings { get; private set; }
        public int Chains { get; private set; }
        public int Updates { get; private set; }
        /// <summary>Localization key of the last notice or refusal the host sent.</summary>
        public string Notice { get; private set; }
        public long BytesReceived => link.BytesReceived;

        public void Join(int port) => link.Join("127.0.0.1", port, Time.unscaledTime);

        public void Tick()
        {
            link.Tick(Time.unscaledTime);
            if (greeted || !link.Joined) return;
            greeted = true;
            link.Send(CrewPeers.HostPeer, JsonUtility.ToJson(new CrewPacket
            {
                kind = "hello", world = world, version = ExpeditionSnapshot.CurrentVersion, id = id, name = "Gast-Probe"
            }));
        }

        /// <summary>An intent from a guest that stands at <paramref name="feet"/> (world) and looks along <paramref name="forward"/>.</summary>
        internal void Send(string kind, Vector3 feet, Vector3 up, Vector3 forward, Action<CrewPacket> fill = null)
        {
            var packet = new CrewPacket
            {
                kind = kind, epoch = epoch, position = feet + up * 1.1f, eye = feet + up * 1.7f, forward = forward.normalized,
                rotation = Quaternion.LookRotation(Vector3.Cross(up, Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward).normalized, up)
            };
            fill?.Invoke(packet);
            link.Send(CrewPeers.HostPeer, JsonUtility.ToJson(packet));
        }

        /// <summary>An intent on a chain node ("beam_upgrade" …) by a guest that stands at that node.</summary>
        public void SendBeamNode(string kind, int chain, int node, int nodesSeen, int tier, Vector3 foot, Vector3 up) =>
            Send(kind, foot, up, Vector3.Cross(up, Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward), packet =>
            {
                packet.choice = chain;
                packet.contact = new Vector3Int(node, nodesSeen, tier);
            });

        /// <summary>An intent with an id and a text (a planned route, a name) by a guest that stands at <paramref name="foot"/>.</summary>
        public void SendText(string kind, int id, string text, Vector3 foot, Vector3 up) =>
            Send(kind, foot, up, Vector3.Cross(up, Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward), packet =>
            {
                packet.choice = id;
                packet.text = text;
            });

        private void OnPacket(int peer, string json)
        {
            var packet = JsonUtility.FromJson<CrewPacket>(json);
            switch (packet.kind)
            {
                case "terrain":
                    if (packet.epoch != epoch) { epoch = packet.epoch; Cells.Clear(); }
                    Take(packet.text);
                    break;
                case "world":
                    if (packet.epoch != epoch) { epoch = packet.epoch; Cells.Clear(); }
                    Take(packet.state);
                    Seat = packet.seat;
                    break;
                case "update":
                    Updates++;
                    Take(packet.state);
                    break;
                case "notice":
                case "reject":
                    Notice = packet.world;
                    break;
            }
        }

        private void Take(string delta)
        {
            if (!string.IsNullOrEmpty(delta)) Cells.UnionWith(data.DecodeRemoved(Convert.FromBase64String(delta)));
        }

        private void Take(ExpeditionSnapshot state)
        {
            if (state == null) return;
            if (state.removed != null) Cells.UnionWith(state.removed);
            Take(state.terrain);
            if (state.buildings != null && state.buildings.nextId > 0) Buildings = state.buildings;
            if (state.logistics?.lines != null && state.logistics.lines.Length > 0) Chains = state.logistics.lines.Length;
        }

        public void Dispose()
        {
            link.Received -= OnPacket;
            link.Dispose();
        }
    }
}
