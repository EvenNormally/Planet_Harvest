using PlanetHarvest.Characters;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Player
{
    /// <summary>
    /// Shows the local player from outside while an emote plays or the player sits (#544): the own figure stands where
    /// the body is, the camera circles it with the look input. The first-person view has no body, so this is the only
    /// place the player sees the own miner. Display only; the body itself is posed or seated by the caller.
    /// </summary>
    public sealed class EmoteView
    {
        /// <summary>Distance of the camera from the figure and the height of the point it circles above the capsule centre (metres).</summary>
        public const float Distance = 3.4f, PivotRise = .15f;
        /// <summary>Seconds the camera takes out of the head and the least distance in front of a wall.</summary>
        public const float EaseSeconds = .28f, Closest = .7f;
        /// <summary>Where the camera starts: in front of the figure, a little to the side and above (degrees).</summary>
        public const float StartYaw = 155, StartPitch = 14;

        private readonly RadialPlayer player;
        private readonly Transform eyes;
        private readonly System.Func<Art.ModelLibrary> models;
        private readonly System.Func<HarvestInventory> pack;
        private CharacterAvatar figure;
        private Material finish;
        private Vector3 eyesHome;
        private float orbit, pitchBefore, shown;
        private Emote emote;

        public bool Active { get; private set; }
        /// <summary>The own figure (null until first shown, or without character models).</summary>
        public CharacterRig Rig => figure ? figure.Rig : null;

        /// <summary>What the camera must not pass on its way out of the head: the ground on the planet (default).</summary>
        public int ProbeMask { get; set; } = GroundLayer.GroundMask & ~(1 << 2);

        /// <summary>On the planet: the player's own view, the models of the cannon and the real backpack.</summary>
        public EmoteView(EarthMining miner, RadialPlayer player)
            : this(player, miner.View ? miner.View.transform : null, () => miner.Elevator ? miner.Elevator.Models : null, () => miner.Inventory)
        {
        }

        /// <summary>Anywhere a player walks (lobby room): <paramref name="models"/> is asked when the figure is first shown,
        /// <paramref name="pack"/> (may be null) fills the backpack.</summary>
        public EmoteView(RadialPlayer player, Transform eyes, System.Func<Art.ModelLibrary> models, System.Func<HarvestInventory> pack)
        {
            this.player = player;
            this.eyes = eyes;
            this.models = models;
            this.pack = pack;
            CharacterProfile.LookChanged += OnLook;
        }

        public void Dispose()
        {
            CharacterProfile.LookChanged -= OnLook;
            if (figure) Object.Destroy(figure.gameObject);
            if (finish) Object.Destroy(finish);
        }

        private void OnLook(CharacterLook look)
        {
            if (figure) figure.Apply(look);
        }

        /// <summary>Starts showing the player from outside (no effect when already on).</summary>
        public void Begin()
        {
            if (Active || !eyes) return;
            Active = true;
            eyesHome = eyes.localPosition;
            pitchBefore = player.Pitch;
            player.Pitch = StartPitch;
            player.TakeYaw();
            orbit = StartYaw;
            shown = 0;
            var library = figure ? null : models?.Invoke();
            if (library)
            {
                finish = Art.FieldProps.Finish();
                figure = CharacterAvatar.Create("Eigene Figur", library, CharacterProfile.Current.Look, finish);
            }
            if (!figure) return;
            figure.gameObject.SetActive(true);
            Place();
            var rig = figure.Rig;
            if (!rig) return;
            rig.SetMode(BodyMode.Ground);
            rig.SetUpper(UpperAction.None);
            rig.SetMotionNow(0, 0);
            rig.SetGrounded(true);
            rig.PlantFeet(true, true);
            var carried = pack?.Invoke();
            if (carried != null) rig.SetPack(carried);
            // a figure that was switched off forgot its animator state
            emote = Emote.None;
            rig.SetEmote(Emote.None);
        }

        /// <summary>The emote the own figure holds.</summary>
        public void Hold(Emote value)
        {
            emote = value;
            var rig = Rig;
            if (!rig || !Active) return;
            rig.SetUpper(value == Emote.Play ? UpperAction.Hold : UpperAction.None);
            rig.SetEmote(value);
        }

        public void Play(Gesture gesture)
        {
            var rig = Rig;
            if (rig && Active) rig.Play(gesture);
        }

        /// <summary>Back into the head: the view looks where it looked before.</summary>
        public void End()
        {
            if (!Active) return;
            Active = false;
            player.TakeYaw();
            player.Pitch = pitchBefore;
            if (eyes) eyes.localPosition = eyesHome;
            if (figure)
            {
                if (figure.Rig) figure.Rig.SetEmote(Emote.None);
                figure.gameObject.SetActive(false);
            }
            emote = Emote.None;
        }

        private void Place()
        {
            if (figure) figure.transform.SetPositionAndRotation(player.transform.position, player.transform.rotation);
        }

        /// <summary>Every frame after the body was placed and before the figures animate (LateUpdate).</summary>
        public void Tick(float seconds)
        {
            if (!Active || !eyes) return;
            Place();
            Vector3 centre = player.transform.position;
            Vector3 up = player.Gravity != null ? player.Gravity.Up(centre) : player.transform.up;
            orbit = Mathf.Repeat(orbit + player.TakeYaw(), 360);
            // never under the ground the figure stands on
            player.Pitch = Mathf.Clamp(player.Pitch, -20, 75);
            var rotation = Quaternion.AngleAxis(orbit, up) * player.transform.rotation * Quaternion.Euler(player.Pitch, 0, 0);
            Vector3 pivot = centre + up * PivotRise, back = rotation * Vector3.back;
            float wanted = Distance;
            if (Physics.SphereCast(pivot, .25f, back, out var hit, Distance, ProbeMask, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(Closest, hit.distance - .1f);
            shown = wanted < shown ? wanted : Mathf.MoveTowards(shown, wanted, Distance / EaseSeconds * seconds);
            eyes.SetPositionAndRotation(pivot + back * shown, rotation);
        }
    }
}
