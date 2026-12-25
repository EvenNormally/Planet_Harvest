using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The tools of the local player: hits and impacts, running and charging tools, switching, dig shapes, refusals; and
    /// what follows a moment after an action of the player (the result of a scan, a sale, the host's answer to a purchase).
    /// Added to the player by <see cref="ExpeditionAudio"/>, which calls <see cref="Initialize"/> once. What is heard once
    /// at a click is played by EarthMining itself; here is everything that runs or has to be watched. The rules are in
    /// <see cref="ToolTone"/>.
    /// </summary>
    public sealed class ToolSound : MonoBehaviour
    {
        /// <summary>Seconds after loading or joining in which the hotbar and the capsules find their state silently.</summary>
        public const float QuietSeconds = .5f;
        /// <summary>Seconds from a scan to its result, from an unloading to its sale, and the longest wait for an answer.</summary>
        public const float ScanSeconds = .45f, SaleSeconds = .2f, SaleWait = 1.5f, PurchaseWait = 3;
        private const float SwarmReach = 40;

        private EarthMining miner;
        private HandCues hand;
        private ToolRun run;
        private MiningTool running;
        private readonly SoundLoop loop = new SoundLoop(SoundId.None, .1f), load = new SoundLoop(SoundId.None, .1f),
            unload = new SoundLoop(SoundId.UnloadLoop, .08f);
        private readonly SoundVoices swarms = new SoundVoices(3);
        private readonly bool[] swarmOut = new bool[EarthMining.SwarmPlaces];
        private readonly Vector3[] swarmAt = new Vector3[EarthMining.SwarmPlaces];
        private int seenLoads = -1, newestCapsule;
        private float quiet, scanAge = -1, saleAge = -1, purchaseAge = -1;
        private long soldBefore;
        private int ownedBefore;
        private bool skillAsked;

        public void Initialize(EarthMining owner)
        {
            miner = owner;
        }

        /// <summary>A use of a tool took hold: its own sound and the material under it.</summary>
        public void Hit(MiningTool tool, MaterialId material, float heat, Vector3 point)
        {
            SoundBoard.Play(ToolTone.Hit(tool), tool == MiningTool.PlasmaDrill ? ToolTone.ShotVolume(heat) : 1);
            // A swarm only flies out; where it lands is all a guest ever knows of its place.
            if (tool == MiningTool.NaniteSwarm) swarmAt[0] = point;
            else SoundBoard.Play(ExpeditionAudio.ImpactOf(material));
        }

        /// <summary>A scan has begun: its result is heard when it is there.</summary>
        public void AwaitScan() => scanAge = 0;

        /// <summary>The backpack is about to be unloaded: if something of it is sold, a chime follows.</summary>
        public void AwaitSale()
        {
            soldBefore = miner.Elevator.Freight.SoldVolume;
            saleAge = 0;
        }

        /// <summary>A guest asked for a purchase (a skill or anything else): it is heard when the host has granted it.</summary>
        public void AwaitPurchase(bool skill)
        {
            skillAsked = skill;
            ownedBefore = miner.Holdings(skill);
            purchaseAge = 0;
        }

        private void LateUpdate()
        {
            if (!miner || !miner.Equipment || !miner.Elevator) return;
            float seconds = Time.deltaTime;
            if (miner.WorldLoads != seenLoads)
            {
                seenLoads = miner.WorldLoads;
                quiet = QuietSeconds;
                scanAge = saleAge = purchaseAge = -1;
                System.Array.Clear(swarmOut, 0, swarmOut.Length);
            }
            else if (quiet > 0) quiet -= seconds;
            Switch(seconds);
            Run(seconds);
            Swarms();
            Await(seconds);
            Capsules();
            float held = miner.AtIntake ? miner.UnloadProgress : 0;
            if (held > 0 && held < 1) unload.Set(1, Mathf.Lerp(.85f, 1.15f, held));
            else unload.Stop();
        }

        private void Switch(float seconds)
        {
            var entry = miner.Equipment.Current;
            if (quiet > 0 || miner.TitleOpen) hand.Take(entry, miner.HandsBusy);
            else SoundBoard.Play(hand.Step(entry, miner.HandsBusy, seconds));
        }

        // ------------------------------------------------------------------ held tools

        private void Run(float seconds)
        {
            var tool = miner.Equipment.Tools.Active;
            if (!run.Running) running = tool;
            bool held = miner.ToolHeld && tool == running && ToolTone.Loop(tool) != SoundId.None;
            bool digs = ToolTone.Load(running) != SoundId.None;
            var state = miner.ContinuousState;
            var cue = run.Step(held, digs && state == ContinuousState.Cutting, ToolTone.LoopAfter(running), seconds);
            if (cue == RunCue.Start)
            {
                SoundBoard.Play(ToolTone.Start(running));
                loop.Sound = ToolTone.Loop(running);
                load.Sound = ToolTone.Load(running);
            }
            else if (cue == RunCue.Stop) SoundBoard.Play(ToolTone.Stop(running), .7f);
            loop.Fade = load.Fade = run.Loops ? .1f : .06f;
            if (held && digs)
            {
                // The bank keeps the pause between two refusals while the button stays down.
                if (state == ContinuousState.PackFull) SoundBoard.Play(SoundId.RefusePackFull);
                else if (state == ContinuousState.Locked) SoundBoard.Play(SoundId.RefuseTooHard);
                if (run.Bites) SoundBoard.Play(ExpeditionAudio.ImpactOf(miner.Target), .55f);
            }
            if (!run.Loops)
            {
                loop.Stop();
                load.Stop();
                return;
            }
            if (digs)
            {
                float pitch = Mathf.Lerp(1, 1.06f, run.Load);
                loop.Set(1, pitch);
                // A stronger stage moves more rock.
                int stage = miner.Equipment.Tools.Level(running);
                load.Set(run.Load * Mathf.Lerp(.75f, 1, stage / (float)HandToolCatalog.MaxStage), pitch);
            }
            else if (HandToolCatalog.Input(running) == ToolInput.Charge)
                loop.Set(Mathf.Lerp(.6f, 1, miner.ToolHeat), ToolTone.ChargePitch(miner.ToolHeat));
            else loop.Set(1);
        }

        // ------------------------------------------------------------------ swarms

        /// <summary>
        /// Solo and host hear every swarm where it eats. A guest knows of its own only, that it is out and where it was let
        /// go, as long as the canister is in its hand.
        /// </summary>
        private void Swarms()
        {
            swarms.Begin(SoundBoard.EarPosition(miner.transform.position));
            bool guest = miner.Crew && miner.Crew.IsGuest;
            bool canister = miner.Equipment.Tools.Active == MiningTool.NaniteSwarm;
            for (int i = 0; i < swarmOut.Length; i++)
            {
                bool flies, ended;
                if (guest)
                {
                    flies = i == 0 && canister && miner.Crew.OwnToolOut;
                    ended = canister;
                }
                else
                {
                    flies = miner.SwarmAt(i, out var place);
                    ended = miner.SwarmEnded(i);
                    if (flies) swarmAt[i] = place;
                }
                if (flies) swarms.Offer(i, SoundId.NaniteLoop, swarmAt[i], 1, .93f + .02f * i, SwarmReach);
                else if (swarmOut[i] && ended) SoundBoard.PlayAt(SoundId.NaniteDone, swarmAt[i]);
                swarmOut[i] = flies;
            }
            swarms.End();
        }

        // ------------------------------------------------------------------ what follows

        private void Await(float seconds)
        {
            if (scanAge >= 0)
            {
                scanAge += seconds;
                if (scanAge >= ScanSeconds && !miner.Searching)
                {
                    scanAge = -1;
                    SoundBoard.Play(miner.ScanFound ? SoundId.ScanFound : SoundId.ScanEmpty);
                }
            }
            if (saleAge >= 0)
            {
                saleAge += seconds;
                if (saleAge >= SaleSeconds && miner.Elevator.Freight.SoldVolume > soldBefore)
                {
                    saleAge = -1;
                    SoundBoard.Play(SoundId.SaleChime);
                }
                else if (saleAge > SaleWait) saleAge = -1;
            }
            if (purchaseAge < 0) return;
            purchaseAge += seconds;
            if (miner.Holdings(skillAsked) > ownedBefore)
            {
                purchaseAge = -1;
                SoundBoard.Play(skillAsked ? SoundId.SkillBought : SoundId.Purchase);
            }
            else if (purchaseAge > PurchaseWait) purchaseAge = -1;
        }

        /// <summary>Salvage capsules that were not there before; their ids only ever rise.</summary>
        private void Capsules()
        {
            var capsules = miner.Capsules;
            int newest = quiet > 0 ? 0 : newestCapsule;
            for (int i = 0; i < capsules.Count; i++)
            {
                int id = capsules.Id(i);
                if (id <= newest) continue;
                newest = id;
                if (quiet <= 0)
                    SoundBoard.PlayAt(SoundId.CapsuleDrop, SalvageCapsuleView.FloatPoint(miner.Planet.transform, capsules.Position(i)));
            }
            newestCapsule = newest;
        }

        private void OnDisable()
        {
            loop.Stop();
            load.Stop();
            unload.Stop();
            swarms.Stop();
        }
    }
}
