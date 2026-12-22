using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Co-op side of the network (LOGISTIKNETZ_PLAN.md chapter 12): the layout carries a running number (stamp) and is sent
    /// only when it changed; the content of the chains travels packed (<see cref="BeamContentWriter"/>) and belongs to one stamp.
    /// </summary>
    public sealed partial class BeamNetwork
    {
        private readonly BeamContentWriter content = new BeamContentWriter();
        private readonly List<BeamChain> chainList = new List<BeamChain>();
        private readonly List<HarvestInventory> loopList = new List<HarvestInventory>();
        private ulong layoutHash;

        /// <summary>Number of the present layout (host: <see cref="StampLayout"/>, guest: the one it received); 0 = none yet.</summary>
        public int LayoutStamp { get; private set; }

        /// <summary>
        /// Host: checks the layout (nodes, tiers, links, targets, rules, names) and counts the stamp up when anything in it
        /// changed, wherever the change came from.
        /// </summary>
        public int StampLayout()
        {
            ulong hash = LayoutHash();
            if (LayoutStamp > 0 && hash == layoutHash) return LayoutStamp;
            layoutHash = hash;
            return ++LayoutStamp;
        }

        /// <summary>Host: the guests get the whole network with this stamp now.</summary>
        internal void ContentSent()
        {
            CollectContent();
            content.Reset(chainList, loopList);
        }

        /// <summary>Host: content that changed since the last call (null = nothing); only valid for the stamp the guests have.</summary>
        internal string CaptureContent()
        {
            CollectContent();
            return content.Write(chainList, loopList);
        }

        /// <summary>Guest: the layout just restored has this stamp.</summary>
        internal void LayoutReceived(int stamp) => LayoutStamp = stamp;

        /// <summary>Guest: content of the layout with <paramref name="stamp"/>; for another layout it is out of date and ignored.</summary>
        internal void ApplyContent(int stamp, string packed)
        {
            if (stamp != LayoutStamp || string.IsNullOrEmpty(packed)) return;
            CollectContent();
            BeamContentWriter.Read(packed, chainList, loopList);
        }

        private void CollectContent()
        {
            chainList.Clear();
            loopList.Clear();
            for (int l = 0; l < lines.Count; l++) chainList.Add(lines[l].Chain);
            for (int j = 0; j < junctions.Count; j++) loopList.Add(junctions[j].Logic.Loop);
        }

        private ulong LayoutHash()
        {
            ulong hash = 14695981039346656037UL;
            void Add(int value) => hash = BeamContentWriter.Mix(hash, (uint)value);
            void AddFloat(float value) => hash = BeamContentWriter.Mix(hash, (uint)BitConverter.SingleToInt32Bits(value));
            void AddPlace(Vector3 value) { AddFloat(value.x); AddFloat(value.y); AddFloat(value.z); }
            Add(License);
            Add(active);
            Add(nextLine);
            Add(nextJunction);
            Add(lines.Count);
            for (int l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                Add(line.Id);
                Add(line.Port);
                Add(line.EndpointId);
                Add(line.Branch ? line.From.Id : 0);
                Add((line.Water ? 1 : 0) | (line.LegacyFeeders ? 2 : 0) | (line.MastStart ? 4 : 0));
                Add(line.Name.Length);
                for (int c = 0; c < line.Name.Length; c++) Add(line.Name[c]);
                Add(line.Feeders.Count);
                for (int f = 0; f < line.Feeders.Count; f++) Add(line.Feeders[f].GetHashCode());
                Add(line.Nodes.Count);
                for (int i = 0; i < line.Nodes.Count; i++)
                {
                    AddPlace(line.Nodes[i]);
                    AddFloat(line.Yaws[i]);
                    AddFloat(line.Foundations[i]);
                    Add(line.Tier(i));
                }
            }
            Add(junctions.Count);
            for (int j = 0; j < junctions.Count; j++)
            {
                var junction = junctions[j];
                Add(junction.Id);
                AddPlace(junction.Local);
                AddFloat(junction.Yaw);
                AddFloat(junction.Foundation);
                Add(junction.Logic.Tier);
                Add((int)junction.Logic.Rule);
                Add(junction.Order.Count);
                for (int o = 0; o < junction.Order.Count; o++) Add(junction.Order[o]);
            }
            return hash;
        }
    }
}
