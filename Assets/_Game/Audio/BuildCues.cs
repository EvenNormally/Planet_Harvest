namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The sounds that follow from the state of the build mode: on, off, another entry, something picked up to be moved,
    /// the ghost locking in somewhere else. Fed once per frame with what the mode shows; opening the build panel only
    /// suspends the mode and is silent. Pure logic without Unity objects, no allocation.
    /// </summary>
    public sealed class BuildCues
    {
        /// <summary>Shortest time between two snaps (seconds): a quick sweep over the grid ticks, it does not rattle.</summary>
        public const float SnapGap = .14f;
        /// <summary>Place of a ghost that says nothing: the aim is lost for a moment, the last place stays.</summary>
        public const int Unknown = 0;
        /// <summary>The ghost is free, off every anchor: the next anchor sounds even if it is the last one again.</summary>
        public const int Free = -1;

        private int choice, place;
        private bool moving;
        private float snappedAt = float.NegativeInfinity;

        /// <summary>Takes over a state without a sound (a loaded world).</summary>
        public void Reset(int choice, bool moving, int place)
        {
            this.choice = choice;
            this.moving = moving;
            this.place = place;
        }

        /// <summary>One frame of the build mode; returns the sound to play or None.</summary>
        /// <param name="choice">What is being placed, 0 = the mode is off.</param>
        /// <param name="suspended">The build panel covers the mode.</param>
        /// <param name="moving">An existing object is being moved.</param>
        /// <param name="place">Grid cell or anchor the ghost stands on, <see cref="Unknown"/> or <see cref="Free"/>.</param>
        /// <param name="time">Seconds, running on.</param>
        public SoundId Step(int choice, bool suspended, bool moving, int place, float time)
        {
            if (suspended) return SoundId.None;
            if (choice != this.choice || moving != this.moving)
            {
                bool wasOn = this.choice != 0;
                Reset(choice, moving, place);
                if (choice == 0) return SoundId.BuildClose;
                if (moving) return SoundId.MoveLift;
                return wasOn ? SoundId.BuildPick : SoundId.BuildOpen;
            }
            if (choice == 0 || place == Unknown || place == this.place) return SoundId.None;
            if (place == Free)
            {
                this.place = Free;
                return SoundId.None;
            }
            // Too soon: the place is still new in the next frame.
            if (time - snappedAt < SnapGap) return SoundId.None;
            bool first = this.place == Unknown;
            this.place = place;
            if (first) return SoundId.None;
            snappedAt = time;
            return SoundId.BuildSnap;
        }

        /// <summary>A place from the numbers that tell it apart; never <see cref="Unknown"/> or <see cref="Free"/>.</summary>
        public static int Place(int kind, int a, int b, int c)
        {
            unchecked
            {
                int hash = ((kind * 397 ^ a) * 397 ^ b) * 397 ^ c;
                return hash == Unknown || hash == Free ? 1 : hash;
            }
        }
    }
}
