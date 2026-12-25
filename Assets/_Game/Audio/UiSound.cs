namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The sounds of the interface: what every button, tab, window and message plays. Called by the factories of the UI
    /// (UiKit, ScreenKit) and by the screens. Static, because the UI is built from static factories; without a board
    /// every call does nothing. Which sound belongs to what is said by the pure <see cref="UiCues"/>.
    /// </summary>
    public static class UiSound
    {
        /// <summary>A button was pressed (pointer, keyboard or gamepad).</summary>
        public static void Press(ButtonVoice voice)
        {
            var id = UiCues.Press(voice);
            if (id == SoundId.None) return;
            if (voice == ButtonVoice.Back) backFrame = UnityEngine.Time.frameCount;
            SoundBoard.Play(id);
        }

        private static int backFrame = -1;

        /// <summary>
        /// A window opened or closed. A window closed by its own back button stays with that button's sound: one action,
        /// one sound; Esc and the menu keys have no button and get the window's.
        /// </summary>
        public static void Window(SoundId id)
        {
            if (id == SoundId.None) return;
            if ((id == SoundId.UiClose || id == SoundId.UiMapClose) && backFrame == UnityEngine.Time.frameCount) return;
            SoundBoard.Play(id);
        }

        /// <summary>The pointer moved onto a button that can be pressed.</summary>
        public static void Hover() => SoundBoard.Play(SoundId.UiHover);

        /// <summary>A switch was thrown; <paramref name="on"/> is its new state.</summary>
        public static void Toggle(bool on) => SoundBoard.Play(on ? SoundId.UiToggleOn : SoundId.UiToggleOff);

        /// <summary>A press that is refused and explained in the window itself, without a message.</summary>
        public static void Denied() => SoundBoard.Play(SoundId.UiDenied);

        /// <summary>A small input of a minigame.</summary>
        public static void Blip() => SoundBoard.Play(SoundId.MinigameBlip);

        /// <summary>The sound of a message, unless something heard since play number <paramref name="since"/> says the same.</summary>
        public static void Toast(ToastTone tone, int since)
        {
            int count = SoundBoard.PlayedTotal - since;
            for (int back = 0; back < count && back < SoundBoard.Remembered; back++)
                if (UiCues.Covers(SoundBoard.Recent(back), tone)) return;
            SoundBoard.Play(UiCues.Toast(tone));
        }

        /// <summary>A stage of the cannon is delivered.</summary>
        public static void Stage() => SoundBoard.Play(SoundId.StageComplete);

        /// <summary>A payout arrived; <paramref name="delay"/> puts it behind a larger sound of the same moment.</summary>
        public static void Credits(float delay) => SoundBoard.PlayAt(SoundId.Credits, default, 1, 1, delay);

        /// <summary>A material was unlocked; <paramref name="delay"/> as in <see cref="Credits"/>.</summary>
        public static void Material(float delay) => SoundBoard.PlayAt(SoundId.MaterialUnlocked, default, 1, 1, delay);
    }
}
