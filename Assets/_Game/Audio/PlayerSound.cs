using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The body of the local player: steps by ground, jump and landing, dash, thrusters, swimming, gravity lift, teleport,
    /// mounting, and the uplink of the backpack. Added to the player by <see cref="ExpeditionAudio"/>, which calls
    /// <see cref="Initialize"/> once. It only watches what <see cref="RadialPlayer"/> and the game count; the rules of the
    /// feet are in <see cref="StepSound"/>.
    /// </summary>
    public sealed class PlayerSound : MonoBehaviour
    {
        /// <summary>Half the height of the body (m): from its centre to the soles.</summary>
        private const float SoleBelow = 1.1f;
        /// <summary>Seconds until a loop takes over from the sound that starts it.</summary>
        private const float ThrustLead = .1f, LiftLead = .4f;
        /// <summary>The thrusters pulse at their climb rate: a shorter gap (s) is no end.</summary>
        private const float ThrustGap = .08f;
        /// <summary>Seconds from leaving to arriving, between two strokes at the surface and below, between two treads.</summary>
        private const float ArriveSeconds = .9f, StrokeSeconds = .84f, DiveStrokeSeconds = 1.1f, TreadSeconds = 1.5f;
        /// <summary>Swimming at the edge of the water flips to and fro: one splash in this time (s).</summary>
        private const float SplashGap = .6f;

        private EarthMining miner;
        private RadialPlayer player;
        private Rigidbody body;
        private StepCadence cadence;
        private SlideStop slide;
        private readonly SoundLoop thrust = new SoundLoop(SoundId.ThrustLoop, .2f), lift = new SoundLoop(SoundId.LiftLoop, .3f),
            uplink = new SoundLoop(SoundId.UplinkLoop, .4f);
        private int seenLoads = -1, jumps, airJumps, dashes, landings;
        private float quiet, walked, climbed, teleported, arriving = -1;
        private bool thrusting, swimming, lifted, mounted;
        private float thrustAge, thrustOff, liftAge, stroke, tread, splashAge = SplashGap;

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            player = owner.GetComponent<RadialPlayer>();
            body = owner.GetComponent<Rigidbody>();
        }

        private void LateUpdate()
        {
            if (!miner || !player || !body || !miner.Planet) return;
            float seconds = Time.deltaTime;
            if (miner.WorldLoads != seenLoads)
            {
                seenLoads = miner.WorldLoads;
                quiet = ToolSound.QuietSeconds;
            }
            else if (quiet > 0) quiet -= seconds;
            if (quiet > 0)
            {
                Take();
                return;
            }
            Travel(seconds);
            Lift(seconds);
            bool rides = miner.Riding != null;
            if (rides != mounted) SoundBoard.Play(rides ? SoundId.VehicleMount : SoundId.VehicleDismount);
            mounted = rides;
            Swim(seconds);
            Thrust(seconds);
            Feet(seconds);
            if (miner.UplinkStatus == UplinkStatus.Conveying)
                uplink.Set(1, Mathf.Lerp(.95f, 1.05f, miner.UplinkLevel / (float)PackUplink.MaxLevel));
            else uplink.Stop();
        }

        /// <summary>Takes the state as it is, without a sound (after loading or joining).</summary>
        private void Take()
        {
            Count();
            teleported = miner.LastTeleport;
            arriving = -1;
            thrusting = false;
            swimming = player.IsSwimming;
            lifted = miner.OnLift;
            liftAge = 0;
            mounted = miner.Riding != null;
            cadence.Stand();
            Silence();
        }

        private void Count()
        {
            jumps = player.JumpCount;
            airJumps = player.AirJumpCount;
            dashes = player.DashCount;
            landings = player.LandingCount;
            walked = player.Walked;
            if (!player.Climbing) climbed = player.Climbed;
        }

        // ------------------------------------------------------------------ feet

        private void Feet(float seconds)
        {
            if (player.JumpCount != jumps) SoundBoard.Play(SoundId.JumpUp);
            if (player.AirJumpCount != airJumps) SoundBoard.Play(SoundId.JumpAir);
            if (player.DashCount != dashes) SoundBoard.Play(SoundId.Dash);
            bool landed = player.LandingCount != landings;
            float way = player.Walked - walked;
            Count();
            // In the saddle the vehicle lands, not the feet (VehicleLand).
            if (landed && miner.Riding != null) landed = false;
            if (landed)
            {
                var touch = StepSound.Landing(player.LandingSpeed, out float volume);
                // A bump in the ground does not break the rhythm; a touchdown is a step of its own.
                landed = touch != SoundId.None;
                if (landed)
                {
                    SoundBoard.Play(touch, volume);
                    cadence.Land();
                }
            }
            if (miner.Riding != null)
            {
                cadence.Stand();
                return;
            }
            if (player.Climbing)
            {
                cadence.Stand();
                if (player.Climbed - climbed < WallClimb.GripWay) return;
                climbed = player.Climbed;
                var hold = player.ClimbHold;
                if (hold.collider) SoundBoard.Play(Ground(miner, player, hold, player.transform.position, player.transform.up), .7f);
                return;
            }
            bool stands = player.TryFooting(out var ground);
            float speed = stands ? player.WalkingSpeed : 0;
            // A dash ends as abruptly as a sprint, but on its own sound.
            if (slide.Step(speed, stands && !player.Dashing, seconds)) SoundBoard.Play(SoundId.StepScuff);
            if (landed || !cadence.Step(way, speed, StepSound.OwnShare, seconds)) return;
            bool aboard = miner.Location == CrewLocation.Station;
            SoundBoard.Play(aboard ? SoundId.StepDeck : Ground(miner, player, ground, player.transform.position, player.transform.up),
                StepSound.Volume(speed), StepSound.Pitch(speed));
        }

        /// <summary>The step of a miner of the crew on the planet, on what lies under the feet (one call per step).</summary>
        internal static SoundId Ground(EarthMining miner, RadialPlayer own, in RaycastHit hit, Vector3 centre, Vector3 up)
        {
            if (own.Water != null && own.Water(centre - up * SoleBelow, out float depth) && depth > StepSound.WadeDepth)
                return SoundId.StepWade;
            var planet = miner.Planet;
            if (hit.collider.GetComponentInParent<VoxelPlanet>() != planet)
            {
                // Ruins, and the bodies of boulders and trunks; everything else one can stand on is built of metal.
                int layer = hit.collider.gameObject.layer;
                return layer == PhysicsLayers.Structure || layer == PhysicsLayers.IgnoreRaycast ? SoundId.StepStone : SoundId.StepDeck;
            }
            var material = planet.Data.MaterialAt(planet.CellAt(hit));
            // The smooth surface may lie in the empty cell over the rock.
            for (int i = 1; i <= 2 && material == MaterialId.None; i++)
                material = planet.Data.MaterialAt(Vector3Int.FloorToInt(
                    planet.transform.InverseTransformPoint(hit.point - up * (.6f * i)) / planet.CellSize));
            return StepSound.On(material);
        }

        // ------------------------------------------------------------------ air and water

        private void Thrust(float seconds)
        {
            if (player.Thrusting)
            {
                if (!thrusting)
                {
                    thrusting = true;
                    thrustAge = 0;
                    SoundBoard.Play(SoundId.ThrustStart);
                }
                thrustOff = 0;
            }
            else if (thrusting)
            {
                thrustOff += seconds;
                if (thrustOff > ThrustGap || player.IsGrounded || player.IsSwimming)
                {
                    thrusting = false;
                    SoundBoard.Play(player.ThrustFuel < .02f ? SoundId.ThrustEmpty : SoundId.ThrustStop);
                }
            }
            thrustAge += seconds;
            thrust.Fade = thrusting ? .2f : .05f;
            // The last of the fuel sounds thin.
            if (thrusting && thrustAge >= ThrustLead) thrust.Set(1, Mathf.Lerp(.85f, 1.1f, player.ThrustFuel));
            else if (!thrusting) thrust.Stop();
        }

        private void Swim(float seconds)
        {
            splashAge += seconds;
            Vector3 up = player.transform.up, velocity = body.linearVelocity;
            if (player.IsSwimming != swimming)
            {
                swimming = player.IsSwimming;
                stroke = StrokeSeconds * .6f;
                tread = 0;
                // Who mounts, rides or is carried out of the water does not climb out of it.
                if (splashAge >= SplashGap && !mounted && !lifted)
                {
                    splashAge = 0;
                    if (swimming) SoundBoard.Play(SoundId.WaterEnter, Mathf.Lerp(.55f, 1, Mathf.InverseLerp(1, 10, -Vector3.Dot(velocity, up))));
                    else SoundBoard.Play(SoundId.WaterLeave);
                }
            }
            if (!swimming) return;
            bool dives = player.Water != null && player.Water(player.transform.position + up * .5f, out float depth) && depth > 0;
            if (velocity.sqrMagnitude > .36f)
            {
                tread = 0;
                stroke += seconds;
                if (stroke < (dives ? DiveStrokeSeconds : StrokeSeconds)) return;
                stroke = 0;
                SoundBoard.Play(SoundId.SwimStroke, dives ? .5f : 1, dives ? .85f : 1);
                return;
            }
            stroke = StrokeSeconds * .6f;
            tread += seconds;
            if (dives || tread < TreadSeconds) return;
            tread = 0;
            SoundBoard.Play(SoundId.SwimTread);
        }

        // ------------------------------------------------------------------ lift and teleporter

        private void Lift(float seconds)
        {
            if (miner.OnLift != lifted)
            {
                lifted = miner.OnLift;
                liftAge = 0;
                SoundBoard.Play(lifted ? SoundId.LiftStart : SoundId.LiftEnd);
            }
            liftAge += seconds;
            lift.Fade = lifted ? .3f : .1f;
            if (lifted && liftAge >= LiftLead) lift.Set(1);
            else if (!lifted) lift.Stop();
        }

        private void Travel(float seconds)
        {
            if (!Mathf.Approximately(miner.LastTeleport, teleported))
            {
                teleported = miner.LastTeleport;
                arriving = 0;
                SoundBoard.Play(SoundId.TeleportOut);
            }
            if (arriving < 0) return;
            arriving += seconds;
            if (arriving < ArriveSeconds) return;
            arriving = -1;
            SoundBoard.Play(SoundId.TeleportIn);
        }

        private void Silence()
        {
            thrust.Stop();
            lift.Stop();
            uplink.Stop();
        }

        private void OnDisable() => Silence();
    }
}
