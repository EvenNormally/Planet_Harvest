using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// Logistics and the cannon's surroundings: tractor beams, ports and containers, the loader arm, platform and shaft,
    /// the station, finds on the sea floor. The shot itself is <see cref="CannonVoice"/>. Everything is read from
    /// the state host and guests have anyway; what a loaded or joined world already holds makes no sound.
    /// Added to the player by <see cref="ExpeditionAudio"/>, which calls <see cref="Initialize"/> once.
    /// </summary>
    public sealed class LogisticsSound : MonoBehaviour
    {
        /// <summary>After a load or a join the world settles this long (s, and at least these frames) before changes are news.</summary>
        public const float SettleSeconds = .5f;
        private const int SettleFrames = 5;

        private EarthMining miner;
        private Logistics.EarthElevator seenCannon;
        private readonly BeamSound beams = new BeamSound();
        private readonly YardSound yard = new YardSound();
        private readonly StationSound station = new StationSound();
        private bool[] found = System.Array.Empty<bool>();
        private int seenLoads = -1, seenFinds = -1, settling;
        private float quietUntil;

        /// <summary>The state is taken over without a sound right now (title, just loaded or joined; tests wait for its end).</summary>
        public bool Quiet { get; private set; } = true;

        public void Initialize(EarthMining owner)
        {
            miner = owner;
        }

        private void Update()
        {
            if (!miner) return;
            Quiet = Settles();
            float seconds = Time.deltaTime;
            Vector3 ear = SoundBoard.EarPosition(miner.transform.position);
            if (miner.Beams) beams.Step(miner.Beams, ear, Quiet, seconds);
            if (miner.Elevator && miner.Elevator.Freight != null)
            {
                yard.Step(miner, ear, Quiet, seconds);
                if (miner.Hub && miner.Hub.Pad) station.Step(miner, ear, Quiet);
            }
            Finds();
        }

        private void OnDisable()
        {
            beams.Stop();
            yard.Stop();
            station.Stop();
        }

        private bool Settles()
        {
            if (seenLoads != miner.WorldLoads || seenCannon != miner.Elevator)
            {
                seenLoads = miner.WorldLoads;
                seenCannon = miner.Elevator;
                settling = SettleFrames;
                quietUntil = Time.unscaledTime + SettleSeconds;
            }
            if (settling > 0) settling--;
            return miner.TitleOpen || settling > 0 || Time.unscaledTime < quietUntil;
        }

        /// <summary>The sea fell below another find.</summary>
        private void Finds()
        {
            var finds = miner.Finds;
            if (finds == null) return;
            bool quiet = Quiet;
            if (found.Length != finds.Count)
            {
                found = new bool[finds.Count];
                quiet = true;
            }
            if (!quiet && finds.Revision == seenFinds) return;
            seenFinds = finds.Revision;
            bool fresh = false;
            for (int i = 0; i < found.Length; i++)
            {
                bool now = finds.IsDiscovered(i);
                fresh |= now && !found[i];
                found[i] = now;
            }
            if (fresh && !quiet) SoundBoard.Play(SoundId.FindDiscovered);
        }
    }
}
