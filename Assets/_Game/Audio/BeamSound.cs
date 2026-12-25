using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The tractor beams of the base (<see cref="BeamTone"/>): the nearest chains hum, packets are plucked at the masts beside
    /// the listener, a chain that jams or tears says so once, a mast that sinks groans, and the ports of the cannon draw in.
    /// Reads the state host and guests show; driven by <see cref="LogisticsSound"/>.
    /// </summary>
    internal sealed class BeamSound
    {
        /// <summary>A section or target is out of reach for this long (s) before it counts as torn: a new link takes a frame to connect.</summary>
        private const float TearAfter = .1f;

        /// <summary>What was seen of a chain in the last frame.</summary>
        private struct Chain
        {
            public float Step, Torn;
            public JamWatch Jam;
            /// <summary>Beams between masts and to the target, and beams from sources.</summary>
            public int Beams, Feeds;
            /// <summary>The chain held together; the tear was not told yet.</summary>
            public bool Whole;
            public Vector3 Head, Tail;
        }

        private readonly SeenList<Chain> chains = new SeenList<Chain>(64);
        private readonly SoundVoices hum = new SoundVoices(BeamTone.HumVoices, .5f), ports = new SoundVoices(BeamTone.PortVoices, .35f);
        private int links, sinks;

        /// <summary>One frame. <paramref name="quiet"/>: take over what stands without a sound (loaded, joined).</summary>
        public void Step(BeamNetwork beams, Vector3 ear, bool quiet, float seconds)
        {
            chains.Begin();
            hum.Begin(ear);
            var lines = beams.Lines;
            int total = 0;
            bool lost = false, torn = false, jammed = false, passes = false;
            Vector3 lostAt = default, tornAt = default, jammedAt = default, passAt = default;
            float nearest = BeamTone.PacketReach * BeamTone.PacketReach;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.NodeCount == 0) continue;
                ref var known = ref chains.See(line.Id, i, out bool fresh);
                int own = line.MastCount + (line.HasTarget ? 1 : 0), feeds = line.FeederList.Count;
                float before = known.Step, step = line.Chain.StepProgress;
                Vector3 head = beams.Orb(line, 0), tail = beams.Orb(line, line.NodeCount - 1);
                total += own + feeds;
                if (!fresh && !quiet)
                {
                    if (own < known.Beams) { lost = true; lostAt = known.Tail; }
                    else if (feeds < known.Feeds) { lost = true; lostAt = known.Head; }
                }
                known.Step = step;
                known.Beams = own;
                known.Feeds = feeds;
                known.Head = head;
                known.Tail = tail;

                bool apart = line.Broken || line.HasTarget && line.HasMast && !line.ShownConnected;
                known.Torn = apart ? known.Torn + seconds : 0;
                if (!apart) known.Whole = true;
                else if (quiet) known.Whole = false;
                else if (known.Whole && known.Torn >= TearAfter)
                {
                    known.Whole = false;
                    torn = true;
                    tornAt = Gap(beams, line, tail);
                }

                if (quiet) known.Jam.Know();
                else if (known.Jam.Step(line.Jammed, seconds))
                {
                    jammed = true;
                    jammedAt = Gap(beams, line, tail);
                }

                float reach = line.Reach + BeamTone.HumReach;
                if ((line.Middle - ear).sqrMagnitude > reach * reach) continue;
                Hum(line, ear);
                if (!quiet && !fresh && BeamTone.Passes(before, step)) passes |= Passing(beams, line, ear, ref nearest, ref passAt);
            }
            // A whole chain that went took all its beams with it.
            while (chains.TakeGone(out _, out var gone))
            {
                if (gone.Beams + gone.Feeds == 0) continue;
                lost = true;
                lostAt = gone.Tail;
            }
            hum.End();
            // Splitting or joining chains moves beams from one to the other: only fewer beams on the whole planet are a loss.
            bool fewer = total < links;
            links = total;
            Ports(beams, ear);
            bool sank = beams.SinkCount != sinks;
            sinks = beams.SinkCount;
            if (quiet) return;
            if (passes) SoundBoard.PlayAt(SoundId.BeamPacket, passAt);
            if (lost && fewer) SoundBoard.PlayAt(SoundId.BeamBreak, lostAt);
            else if (torn) SoundBoard.PlayAt(SoundId.BeamBreak, tornAt);
            if (jammed) SoundBoard.PlayAt(SoundId.BeamJam, jammedAt);
            if (sank) SoundBoard.PlayAt(SoundId.MastSink, beams.SunkAt);
        }

        /// <summary>Everything silent (the owner goes).</summary>
        public void Stop()
        {
            hum.Stop();
            ports.Stop();
        }

        /// <summary>One voice per chain, at the point of its beams nearest to the ear.</summary>
        private void Hum(BeamLine line, Vector3 ear)
        {
            float best = BeamTone.HumReach * BeamTone.HumReach;
            int at = -1;
            Vector3 place = default;
            for (int k = 0; k <= line.MastCount && k < line.Spans.Length; k++)
            {
                ref var span = ref line.Spans[k];
                if (!span.Open || span.Length < .01f) continue;
                Vector3 point = BeamTone.Nearest(span.From, span.To, ear);
                float square = (point - ear).sqrMagnitude;
                if (square >= best) continue;
                best = square;
                at = k;
                place = point;
            }
            if (at < 0) return;
            bool flows = line.Spans[at].Carried != MaterialId.None;
            hum.Offer(line.Id, SoundId.BeamHum, place, BeamTone.HumLevel(flows, line.Jammed), BeamTone.HumPitch(line.Id, line.Water), BeamTone.HumReach);
        }

        /// <summary>The mast nearest to the ear that a packet goes through; true when it is nearer than those before.</summary>
        private static bool Passing(BeamNetwork beams, BeamLine line, Vector3 ear, ref float nearest, ref Vector3 place)
        {
            var chain = line.Chain;
            bool found = false;
            for (int node = 1; node < line.NodeCount; node++)
            {
                int slot = node * chain.SlotsPerSegment - 1;
                if (slot >= chain.SlotCount) break;
                if (!chain.MovedIn(slot) || chain.Slot(slot) == MaterialId.None) continue;
                Vector3 at = beams.Orb(line, node);
                float square = (at - ear).sqrMagnitude;
                if (square >= nearest) continue;
                nearest = square;
                place = at;
                found = true;
            }
            return found;
        }

        /// <summary>Where a chain is held up: at the mast before the first beam that is out of reach, else at its end.</summary>
        private static Vector3 Gap(BeamNetwork beams, BeamLine line, Vector3 tail)
        {
            int closed = line.Chain.FirstClosedLink;
            return closed >= 0 && closed < line.NodeCount ? beams.Orb(line, closed) : tail;
        }

        private void Ports(BeamNetwork beams, Vector3 ear)
        {
            ports.Begin(ear);
            for (int port = 1; port <= beams.PortCount; port++)
                if (beams.PortFlowing(port))
                    ports.Offer(port, SoundId.PortFlow, beams.PortPoint(port), .9f, 1 + (port % 3 - 1) * .03f, BeamTone.PortReach);
            ports.End();
        }
    }
}
