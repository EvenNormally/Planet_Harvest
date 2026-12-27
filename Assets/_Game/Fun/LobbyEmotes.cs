using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// Emotes while the crew waits in the lobby room (#550): the same wheel, the same eight emotes and the same view from
    /// outside as on the planet, without anything the planet needs. What the others see travels in <see cref="Act"/>
    /// with the lobby pose, packed like the display flags of a crew pose (<see cref="EmoteCode"/>). No seats, tables,
    /// nudges or high-five clap here: the room has no furniture and its poses come only ten times a second.
    /// Runs its LateUpdate before the figures animate (300), like <see cref="FunDriver"/>.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class LobbyEmotes : MonoBehaviour, UI.IEmoteWheelSource
    {
        /// <summary>Where the gesture counter sits in <see cref="Act"/>, and every bit a lobby pose may carry.</summary>
        public const int CounterShift = ExpeditionCrew.ActCounterShift, ActBits = EmoteCode.Bits | 7 << CounterShift;

        private RadialPlayer player;
        private EmoteView view;
        private readonly EmoteWheelInput wheel = new EmoteWheelInput();
        private bool keyWasDown;
        private Emote held;
        private float heldUntil, viewUntil;
        private int gestureCode, gestureCounter;
        private SoundLoop danceLoop;

        public bool WheelOpen => wheel.Open;
        public Vector2 Pointer => wheel.Pointer;
        public int WheelSlot => wheel.Slot;
        /// <summary>The emote the local player holds right now.</summary>
        public Emote Held => held;
        /// <summary>The player is shown from outside.</summary>
        public bool Viewing => view != null && view.Active;
        /// <summary>The own figure while it is shown (tests).</summary>
        public CharacterRig OwnRig => view?.Rig;
        /// <summary>Display flags of the local player for the lobby pose: last gesture, its counter and the held emote.</summary>
        public int Act => EmoteCode.GestureBits(gestureCode) | gestureCounter << CounterShift | EmoteCode.StateBits(held);

        /// <summary>The emote a figure in the room shows for flags from the wire (seats and tables do not exist here).</summary>
        public static Emote Shown(int act)
        {
            var emote = EmoteCode.State(act);
            return emote == Emote.SitSeat || emote == Emote.Play ? Emote.None : emote;
        }

        public void Initialize(RadialPlayer body, Transform eyes, ModelLibrary models)
        {
            player = body;
            // the room is built from plain boxes: the camera stays in front of everything but the players
            view = new EmoteView(body, eyes, () => models, null) { ProbeMask = PhysicsLayers.BodyMask };
        }

        private void OnDestroy()
        {
            view?.Dispose();
            danceLoop?.Cut();
        }

        private void Update()
        {
            if (!player || view == null) return;
            // a dialog or the freed mouse takes the input: nothing is held open or shown meanwhile
            if (!player.Captured)
            {
                keyWasDown = false;
                Cancel();
                return;
            }
            bool key = EmoteWheelInput.KeyDown(), pressed = key && !keyWasDown;
            keyWasDown = key;
            if (wheel.Open)
            {
                wheel.Move();
                if (!key) CloseWheel(true);
                return;
            }
            if (pressed && player.IsGrounded)
            {
                wheel.Begin();
                player.LookLocked = true;
                return;
            }
            if (!Viewing) return;
            // walking on, jumping or the interact key end the emote; the press still counts for the room
            if (player.RawMove.sqrMagnitude > FunDriver.MoveEnds * FunDriver.MoveEnds || player.JumpPressed || player.InteractPressed ||
                !player.IsGrounded)
            {
                EndEmote();
                return;
            }
            float now = Time.unscaledTime;
            if (held != Emote.None ? now >= heldUntil : now >= viewUntil) EndEmote();
        }

        private void CloseWheel(bool choose)
        {
            if (!wheel.Open) return;
            int entry = wheel.End(choose);
            player.LookLocked = false;
            if (entry >= 0) Perform(EmoteWheelRule.Entries[entry]);
        }

        /// <summary>Plays an entry of the wheel (also the way tests start an emote).</summary>
        public void Perform(EmoteEntry entry)
        {
            if (!player || view == null || !player.IsGrounded) return;
            if (entry.IsHeld)
            {
                held = entry.Held;
                heldUntil = entry.Seconds > 0 ? Time.unscaledTime + entry.Seconds : float.PositiveInfinity;
                player.Posed = true;
                view.Begin();
                view.Hold(held);
                if (held == Emote.SitGround) SoundBoard.Play(SoundId.EmoteSit);
                return;
            }
            // a gesture on the move: the others see it, the player walks on in first person
            bool moving = player.RawMove.sqrMagnitude > FunDriver.MoveEnds * FunDriver.MoveEnds;
            if (held != Emote.None)
            {
                held = Emote.None;
                view.Hold(Emote.None);
            }
            if (!moving)
            {
                player.Posed = true;
                view.Begin();
                viewUntil = Time.unscaledTime + EmoteWheelRule.GestureSeconds;
            }
            gestureCode = (int)entry.Gesture;
            gestureCounter = (gestureCounter + 1) & 7;
            view.Play(entry.Gesture);
            FunDriver.GestureSound(entry.Gesture, player.transform.position, true);
        }

        /// <summary>Ends emote and outside view.</summary>
        public void EndEmote()
        {
            held = Emote.None;
            viewUntil = 0;
            if (view != null)
            {
                view.Hold(Emote.None);
                view.End();
            }
            if (player) player.Posed = false;
        }

        /// <summary>Everything off at once (dialog, leaving the room).</summary>
        public void Cancel()
        {
            if (wheel.Open)
            {
                wheel.End(false);
                if (player) player.LookLocked = false;
            }
            if (Viewing || held != Emote.None) EndEmote();
        }

        private void LateUpdate()
        {
            if (view == null) return;
            view.Tick(Time.unscaledDeltaTime);
            bool dancing = held == Emote.Dance;
            if (!dancing && danceLoop == null) return;
            danceLoop ??= new SoundLoop(SoundId.EmoteDance, .2f);
            if (dancing) danceLoop.Set(1);
            else danceLoop.Stop();
        }
    }
}
