using System;
using System.Collections.Generic;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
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

        public GuestProbe(VoxelPlanet planet, string id, BeamSettings beams)
        {
            this.beams = beams;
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
        public int Chains => chains.Count;
        /// <summary>How often the whole beam network arrived, and the characters of packed content in between.</summary>
        public int Layouts { get; private set; }
        public long BeamBytes { get; private set; }
        private readonly BeamSettings beams;
        private readonly List<BeamChain> chains = new List<BeamChain>();
        private readonly List<HarvestInventory> loops = new List<HarvestInventory>();
        private int beamStamp;
        public int Updates { get; private set; }
        /// <summary>Felled plants as this guest knows them: the join snapshot plus the plants of every later update.</summary>
        public Planets.Flora.FloraState Flora { get; } = new Planets.Flora.FloraState();
        /// <summary>Plants that came with updates (not with the join snapshot).</summary>
        public int PlantsReceived { get; private set; }
        /// <summary>The host's last logistics statistic (#301), empty until one arrived.</summary>
        public string LogisticsStats { get; private set; } = string.Empty;
        /// <summary>Localization key of the last notice or refusal the host sent.</summary>
        public string Notice { get; private set; }
        /// <summary>Number of notices and refusals received so far (a test waits for the next one).</summary>
        public int Notices { get; private set; }
        public long BytesReceived => link.BytesReceived;
        /// <summary>Finished excavation sites as this guest knows them; null until the world arrived.</summary>
        public int[] Excavated { get; private set; }
        /// <summary>Sites whose animation the host announced, in order (once per site).</summary>
        public List<int> SitesShown { get; } = new List<int>();

        /// <summary>Nudges the host announced (#544) and the crew seat of the last one.</summary>
        public int Nudges { get; private set; }
        public int NudgedSeat { get; private set; } = -1;
        /// <summary>Game table packets (#547): how many, the last table, its state and who plays its two sides.</summary>
        public int Tables { get; private set; }
        public int TableId { get; private set; }
        public float[] TableState { get; private set; }
        public Vector2Int TablePlayers { get; private set; } = new Vector2Int(-1, -1);

        /// <summary>A pose with display flags (emote, gesture) of a guest that stands at <paramref name="feet"/> and faces <paramref name="forward"/>.</summary>
        public void SendPose(Vector3 feet, Vector3 up, Vector3 forward, int act) => SendFacing("pose", feet, up, forward, act, null);

        /// <summary>The guest nudges the crew member at <paramref name="seat"/>.</summary>
        public void SendNudge(int seat, Vector3 feet, Vector3 up, Vector3 forward) =>
            SendFacing("nudge", feet, up, forward, 0, packet => packet.choice = seat);

        /// <summary>The guest's input at a game table, with the pose and flags that put it at its side.</summary>
        public void SendTableInput(int building, float x, float y, bool kick, Vector3 feet, Vector3 up, Vector3 forward, int act) =>
            SendFacing("table_input", feet, up, forward, act, packet =>
            {
                packet.choice = building;
                packet.target = new Vector3(x, y, kick ? 1 : 0);
            });

        private void SendFacing(string kind, Vector3 feet, Vector3 up, Vector3 forward, int act, Action<CrewPacket> fill) =>
            Send(kind, feet, up, forward, packet =>
            {
                packet.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up).normalized, up);
                packet.act = act;
                fill?.Invoke(packet);
            });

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

        /// <summary>
        /// An intent with a choice by a guest aboard the station that stands at <paramref name="stationLocal"/> (the pose
        /// aboard travels station-local, as <see cref="ExpeditionCrew"/> expects it).
        /// </summary>
        public void SendAboard(string kind, int choice, Vector3 stationLocal) =>
            Send(kind, Vector3.zero, Vector3.up, Vector3.forward, packet =>
            {
                packet.choice = choice;
                packet.location = (int)Station.CrewLocation.Station;
                packet.position = stationLocal;
            });

        /// <summary>"plant": one aim packet of a guest that stands at <paramref name="feet"/> and holds its tool at a plant.</summary>
        public void SendPlant(Planets.Flora.PlantId plant, Vector3 feet, Vector3 up, Vector3 forward) =>
            Send("plant", feet, up, forward, packet => packet.contact = new Vector3Int(plant.Sector, plant.Index, 0));

        /// <summary>An intent with an id and a text (a planned route, a name) by a guest that stands at <paramref name="foot"/>.</summary>
        public void SendText(string kind, int id, string text, Vector3 foot, Vector3 up) =>
            Send(kind, foot, up, Vector3.Cross(up, Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward), packet =>
            {
                packet.choice = id;
                packet.text = text;
            });

        /// <summary>
        /// "build": a funnel or mast at a world point by a guest that stands at <paramref name="feet"/>, packed like
        /// <see cref="ExpeditionCrew.RequestPlacement"/> does it (<paramref name="source"/> without an id = none).
        /// </summary>
        public void SendBuild(VoxelPlanet planet, Vector3 target, Vector3 normal, BeamPart part, BeamLinkRef source, int tier, int port,
            int endpoint, Vector3 feet, Vector3 up) =>
            Send("build", feet, up, target - feet, packet =>
            {
                packet.choice = port;
                packet.target = planet.transform.InverseTransformPoint(target);
                packet.normal = planet.transform.InverseTransformDirection(normal);
                packet.contact = new Vector3Int(tier, (int)part << 1, endpoint);
                packet.zone = source.id;
                packet.depth = source.device;
                packet.filter = source.outlet;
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
                    Flora.Restore(packet.state?.flora);
                    Seat = packet.seat;
                    TakeBeams(packet);
                    break;
                case "update":
                    Updates++;
                    if (!string.IsNullOrEmpty(packet.logisticsStats)) LogisticsStats = packet.logisticsStats;
                    Take(packet.state);
                    for (int i = 0; packet.felled != null && i + 1 < packet.felled.Length; i += 2)
                    {
                        Flora.Remove(new Planets.Flora.PlantId(packet.felled[i], packet.felled[i + 1]));
                        PlantsReceived++;
                    }
                    TakeBeams(packet);
                    break;
                case "site":
                    SitesShown.Add(packet.choice);
                    break;
                case "nudge":
                    Nudges++;
                    NudgedSeat = packet.seat;
                    break;
                case "table":
                    Tables++;
                    TableId = packet.choice;
                    TableState = packet.table;
                    TablePlayers = new Vector2Int(packet.contact.x, packet.contact.y);
                    break;
                case "notice":
                case "reject":
                    Notice = packet.world;
                    Notices++;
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
            if (state.excavatedSent) Excavated = state.excavated ?? Array.Empty<int>();
            if (state.buildings != null && state.buildings.nextId > 0) Buildings = state.buildings;
        }

        /// <summary>The beam network the way a guest keeps it: the layout when it changed, otherwise the packed content.</summary>
        private void TakeBeams(CrewPacket packet)
        {
            if (packet.beamLayout)
            {
                Layouts++;
                beamStamp = packet.beamStamp;
                chains.Clear();
                loops.Clear();
                foreach (var line in packet.state.logistics.lines ?? Array.Empty<BeamLineSnapshot>())
                {
                    var chain = new BeamChain(beams.HopperCubicMetres, beams.SlotsPerSegment, beams.StepSeconds) { Water = line.water, Direct = line.mastStart };
                    chain.Restore(line.chain);
                    chains.Add(chain);
                }
                foreach (var junction in packet.state.logistics.junctions ?? Array.Empty<BeamJunctionSnapshot>())
                {
                    var loop = new BeamJunction(junction.id, junction.tier, junction.water).Loop;
                    for (int m = 1; junction.loop != null && m < junction.loop.Length; m++) if (junction.loop[m] > 0) loop.TryAdd((MaterialId)m, junction.loop[m]);
                    loops.Add(loop);
                }
            }
            else if (packet.beamStamp == beamStamp && !string.IsNullOrEmpty(packet.beamContent))
            {
                BeamContentWriter.Read(packet.beamContent, chains, loops);
                BeamBytes += packet.beamContent.Length;
            }
        }

        /// <summary>Volume of a material in the beams (packets, hoppers, holding loops) as this guest knows it.</summary>
        public long InBeams(MaterialId material)
        {
            long sum = 0;
            foreach (var chain in chains) sum += chain.Lane.AmountOf(material) + chain.Hopper.AmountOf(material);
            foreach (var loop in loops) sum += loop.AmountOf(material);
            return sum;
        }

        public void Dispose()
        {
            link.Received -= OnPacket;
            link.Dispose();
        }
    }
}
