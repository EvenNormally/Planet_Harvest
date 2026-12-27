using PlanetHarvest.Audio;
using PlanetHarvest.Characters;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// Everything the player does for fun (#543 ff.): the emote wheel, the emote that is held, sitting on furniture,
    /// playing at a game table, high-fives and nudges. Lives beside <see cref="EarthMining"/> on the player, which asks
    /// <see cref="Step"/> once per frame while the player is on foot with free hands; as long as this returns true the
    /// frame belongs to the fun (no tool, no interaction). Nothing here is saved; other players see it through the
    /// display flags of the pose (<see cref="EmoteCode"/>).
    /// Runs its LateUpdate after the crew placed its figures (0) and before the figures animate (300).
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed partial class FunDriver : MonoBehaviour, UI.IEmoteWheelSource
    {
        /// <summary>Pixels of mouse travel from the middle of the wheel to its rim.</summary>
        public const float WheelPixels = EmoteWheelInput.WheelPixels;
        /// <summary>How far the move control must be pushed to end an emote.</summary>
        public const float MoveEnds = .3f;

        private EarthMining miner;
        private RadialPlayer player;
        private EmoteView view;
        private int stepFrame = -1;

        // wheel
        private readonly EmoteWheelInput wheel = new EmoteWheelInput();
        private bool keyWasDown;

        // emote
        private Emote held;
        private float heldUntil, viewUntil;
        private bool dancing;
        private SoundLoop danceLoop;

        public bool WheelOpen => wheel.Open;
        /// <summary>Pointer of the wheel in units of its radius (y up) and the field under it (-1 = none).</summary>
        public Vector2 Pointer => wheel.Pointer;
        public int WheelSlot => wheel.Slot;
        /// <summary>The emote the local player holds right now.</summary>
        public Emote Held => held;
        /// <summary>The player is shown from outside (emote, seat).</summary>
        public bool Viewing => view != null && view.Active;
        /// <summary>The own figure while it is shown (tests, pictures).</summary>
        public CharacterRig OwnRig => view?.Rig;

        /// <summary>What the local player does for fun right now (key list of the HUD).</summary>
        public UI.GuideFun State => Table != null
            ? Table.Table.Kind == Buildings.BuildingKind.AirHockey ? UI.GuideFun.Hockey : UI.GuideFun.Football
            : Seat != null ? UI.GuideFun.Seat : Viewing || held != Emote.None ? UI.GuideFun.Emote : UI.GuideFun.None;

        /// <summary>The storm rescue of the platform may take the body: a seat or a game table lets go at once.</summary>
        public bool Rescue()
        {
            if (Seat == null && Table == null) return false;
            LeaveTable();
            StandUp(false);
            return true;
        }

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            player = owner.GetComponent<RadialPlayer>();
            view = new EmoteView(owner, player);
            Tables = gameObject.AddComponent<GameTables>();
            Tables.Initialize(owner);
        }

        private void OnDestroy()
        {
            view?.Dispose();
            danceLoop?.Cut();
            StopCrewSounds();
        }

        /// <summary>The player can start an emote: on foot on the ground, not swimming.</summary>
        private bool CanEmote => player && player.IsGrounded && !player.IsSwimming && !player.Flying && miner.Riding == null;

        /// <summary>
        /// One frame on foot with a closed menu. True: the frame is taken (wheel open, emote held, sitting, playing).
        /// </summary>
        public bool Step()
        {
            if (!miner || !player) return false;
            stepFrame = Time.frameCount;
            bool key = EmoteWheelInput.KeyDown(), pressed = key && !keyWasDown;
            keyWasDown = key;
            if (StepTable()) return true;
            if (WheelOpen)
            {
                wheel.Move();
                if (!key) CloseWheel(true);
                return true;
            }
            if (pressed && (CanEmote || Seat != null))
            {
                OpenWheel();
                return true;
            }
            if (StepSeat()) return true;
            if (!Viewing) return StepMate();
            // walking on, jumping, the tool or the interact key end the emote; the press still counts for the game
            if (player.RawMove.sqrMagnitude > MoveEnds * MoveEnds || player.JumpPressed || player.MinePressed || player.InteractPressed ||
                !player.IsGrounded || player.IsSwimming)
            {
                EndEmote();
                return false;
            }
            float now = Time.unscaledTime;
            if (held != Emote.None ? now >= heldUntil : now >= viewUntil)
            {
                EndEmote();
                return false;
            }
            if (miner.Equipment && miner.Equipment.gameObject.activeSelf) miner.Equipment.gameObject.SetActive(false);
            return true;
        }

        private void OpenWheel()
        {
            wheel.Begin();
            player.LookLocked = true;
        }

        private void CloseWheel(bool choose)
        {
            if (!wheel.Open) return;
            int entry = wheel.End(choose);
            player.LookLocked = false;
            if (entry >= 0) Perform(EmoteWheelRule.Entries[entry]);
        }

        /// <summary>Plays an entry of the wheel (also the way tests and the developer panel start an emote).</summary>
        public void Perform(EmoteEntry entry)
        {
            if (!miner || !player) return;
            if (Seat != null)
            {
                // seated: gestures only, the seat keeps its own pose
                if (!entry.IsHeld) Gesture(entry.Gesture);
                return;
            }
            if (!CanEmote) return;
            if (entry.IsHeld)
            {
                Hold(entry.Held, entry.Seconds > 0 ? Time.unscaledTime + entry.Seconds : float.PositiveInfinity);
                return;
            }
            // a gesture on the move: the others see it, the player walks on in first person
            bool moving = player.RawMove.sqrMagnitude > MoveEnds * MoveEnds;
            if (held != Emote.None) Release();
            if (!moving)
            {
                player.Posed = true;
                view.Begin();
                viewUntil = Time.unscaledTime + EmoteWheelRule.GestureSeconds;
            }
            Gesture(entry.Gesture);
        }

        private void Gesture(Gesture gesture)
        {
            miner.Crew.ShowGesture(gesture);
            view.Play(gesture);
            Vector3 at = player.transform.position;
            GestureSound(gesture, at, true);
            if (gesture == Characters.Gesture.HighFive) OwnHandUp();
        }

        private void Hold(Emote emote, float until)
        {
            held = emote;
            heldUntil = until;
            player.Posed = true;
            view.Begin();
            view.Hold(emote);
            miner.Crew.ShowEmote(emote);
            if (emote == Emote.SitGround) SoundBoard.Play(SoundId.EmoteSit);
        }

        /// <summary>Lets the held emote go without leaving the outside view.</summary>
        private void Release()
        {
            held = Emote.None;
            view.Hold(Emote.None);
            if (miner.Crew) miner.Crew.ShowEmote(Emote.None);
        }

        /// <summary>Ends emote and outside view (not a seat: see <see cref="StandUp"/>).</summary>
        public void EndEmote()
        {
            if (Seat != null) return;
            Release();
            viewUntil = 0;
            if (player) player.Posed = false;
            view?.End();
            if (miner && miner.Equipment && !miner.Equipment.gameObject.activeSelf && miner.Riding == null)
                miner.Equipment.gameObject.SetActive(true);
        }

        /// <summary>Everything off at once (menu, vehicle, travel, cutscene).</summary>
        public void Cancel()
        {
            CloseWheel(false);
            LeaveTable();
            // a menu or the build mode: step in front of the seat; a vehicle or a journey takes the body itself
            StandUp(miner.Riding == null && miner.Location == Station.CrewLocation.Planet);
            if (Viewing || held != Emote.None) EndEmote();
        }

        private void LateUpdate()
        {
            if (!miner || !player) return;
            // a frame that was not on foot with free hands (menu, build mode, vehicle, lift …) ends the fun
            if (stepFrame != Time.frameCount && (WheelOpen || Viewing || held != Emote.None || Seat != null || Table != null))
            {
                Cancel();
                keyWasDown = false;
            }
            HoldSeat();
            HoldTable();
            StepTrampolines();
            view.Tick(Time.unscaledDeltaTime);
            WatchCrew();
            DanceSound();
        }

        /// <summary>The dance groove of the own helmet radio: on while the player dances.</summary>
        private void DanceSound()
        {
            dancing = held == Emote.Dance;
            if (!dancing && danceLoop == null) return;
            danceLoop ??= new SoundLoop(SoundId.EmoteDance, .2f);
            if (dancing) danceLoop.Set(1);
            else danceLoop.Stop();
        }

        /// <summary>The sound of a gesture at a place; <paramref name="own"/>: the local player's (heard in the head).</summary>
        internal static void GestureSound(Gesture gesture, Vector3 at, bool own)
        {
            SoundId id = gesture switch
            {
                Characters.Gesture.Clap => SoundId.EmoteClap,
                Characters.Gesture.Point => SoundId.EmotePoint,
                Characters.Gesture.Shrug => SoundId.EmoteShrug,
                _ => SoundId.None
            };
            if (id == SoundId.None) return;
            if (own) SoundBoard.Play(id);
            else SoundBoard.PlayAt(id, at);
        }
    }
}
