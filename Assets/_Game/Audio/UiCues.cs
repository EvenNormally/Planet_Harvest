namespace PlanetHarvest.Audio
{
    /// <summary>What a button sounds like when it is pressed; a button has exactly one voice.</summary>
    public enum ButtonVoice
    {
        /// <summary>The button is silent: its action plays the sound itself (toggles, starting a game).</summary>
        None,
        Click,
        /// <summary>Back, close, cancel.</summary>
        Back,
        /// <summary>Changes the page or the filter of a window.</summary>
        Tab,
        /// <summary>Steps a value on or back.</summary>
        Step,
        /// <summary>Chooses an entry of the build catalogue.</summary>
        Pick,
        /// <summary>Punches a card at a station desk.</summary>
        Punch,
        /// <summary>Moves items between backpack and vehicle.</summary>
        Move
    }

    /// <summary>Tone of a message, from the least to the most important.</summary>
    public enum ToastTone { Notice, Done, Refused, Celebrate }

    /// <summary>
    /// Pure rules of the interface sounds: the voice of a button, the tone of a message, and which larger sound already
    /// says what a message would say. No Unity objects, no state.
    /// </summary>
    public static class UiCues
    {
        /// <summary>Seconds after a finished stage at which its payout and its new material are heard.</summary>
        public const float CreditsAfterStage = .6f, MaterialAfterStage = 1.2f;
        /// <summary>Frames before a message in which a larger sound counts as belonging to it.</summary>
        public const int CoverFrames = 3;

        public static SoundId Press(ButtonVoice voice)
        {
            switch (voice)
            {
                case ButtonVoice.None: return SoundId.None;
                case ButtonVoice.Back: return SoundId.UiBack;
                case ButtonVoice.Tab: return SoundId.UiTab;
                case ButtonVoice.Step: return SoundId.UiStep;
                case ButtonVoice.Pick: return SoundId.BuildPick;
                case ButtonVoice.Punch: return SoundId.CardPunch;
                case ButtonVoice.Move: return SoundId.InventoryMove;
                default: return SoundId.UiClick;
            }
        }

        public static SoundId Toast(ToastTone tone)
        {
            switch (tone)
            {
                case ToastTone.Done: return SoundId.ToastDone;
                case ToastTone.Refused: return SoundId.ToastRefused;
                case ToastTone.Celebrate: return SoundId.ToastCelebrate;
                default: return SoundId.ToastNotice;
            }
        }

        /// <summary>The tone that sounds when several messages arrive together: the most important one.</summary>
        public static ToastTone Stronger(ToastTone a, ToastTone b) => a > b ? a : b;

        /// <summary>
        /// Whether a sound just <paramref name="heard"/> already says what a message of this tone reports, so the message
        /// itself stays silent: one event, one sound.
        /// </summary>
        public static bool Covers(SoundId heard, ToastTone tone)
        {
            switch (tone)
            {
                case ToastTone.Celebrate: return Celebrates(heard);
                case ToastTone.Refused: return Refuses(heard);
                case ToastTone.Done: return Celebrates(heard) || Completes(heard);
                default: return Celebrates(heard) || Completes(heard) || Refuses(heard) || Answers(heard);
            }
        }

        private static bool Celebrates(SoundId id)
        {
            switch (id)
            {
                case SoundId.StageComplete:
                case SoundId.MaterialUnlocked:
                case SoundId.Milestone:
                case SoundId.Achievement:
                case SoundId.Discovery:
                case SoundId.SiteFreed:
                case SoundId.FindDiscovered:
                case SoundId.Purchase:
                case SoundId.SkillBought:
                case SoundId.VehicleDelivered:
                case SoundId.UnlockCard:
                    return true;
                default: return false;
            }
        }

        private static bool Completes(SoundId id)
        {
            switch (id)
            {
                case SoundId.Credits:
                case SoundId.UnloadDone:
                case SoundId.SaleChime:
                case SoundId.SaveDone:
                case SoundId.ScanFound:
                case SoundId.TeleportOut:
                case SoundId.TeleportIn:
                case SoundId.PlaceSmall:
                case SoundId.PlaceLarge:
                case SoundId.PlacePart:
                case SoundId.Upgrade:
                case SoundId.Demolish:
                case SoundId.LinkSet:
                case SoundId.OrbitArrival:
                case SoundId.ContainerFull:
                case SoundId.ToolWallTake:
                case SoundId.BayFlash:
                    return true;
                default: return false;
            }
        }

        private static bool Refuses(SoundId id)
        {
            switch (id)
            {
                case SoundId.UiDenied:
                case SoundId.PlaceInvalid:
                case SoundId.FireRefused:
                case SoundId.RefusePackFull:
                case SoundId.RefuseRecharging:
                case SoundId.RefuseTooHard:
                case SoundId.RefuseNothing:
                case SoundId.Overheat:
                case SoundId.SaveFailed:
                case SoundId.ScanEmpty:
                case SoundId.UnloadEmpty:
                case SoundId.ContainerFull:
                case SoundId.GrappleFizzle:
                case SoundId.VehicleStall:
                case SoundId.VehicleFull:
                    return true;
                default: return false;
            }
        }

        /// <summary>Sounds that answer an own action, whose notice only spells it out.</summary>
        private static bool Answers(SoundId id)
        {
            switch (id)
            {
                case SoundId.CrewJoin:
                case SoundId.CrewLeave:
                case SoundId.BuildOpen:
                case SoundId.BuildClose:
                case SoundId.BuildPick:
                case SoundId.BuildSnap:
                case SoundId.BuildLevel:
                case SoundId.MoveLift:
                case SoundId.DemolishMode:
                case SoundId.LinkPick:
                case SoundId.LinkUndo:
                case SoundId.LogisticsView:
                case SoundId.DigMode1:
                case SoundId.DigMode2:
                case SoundId.DigMode3:
                case SoundId.ToolOption:
                case SoundId.ScanFilter:
                case SoundId.ScanPing:
                case SoundId.SonarPing:
                case SoundId.HoldCancel:
                case SoundId.Freed:
                case SoundId.ProspectSign:
                case SoundId.DeviceSwitchOn:
                case SoundId.DeviceSwitchOff:
                case SoundId.UiToggleOn:
                case SoundId.UiToggleOff:
                case SoundId.VehicleMount:
                case SoundId.VehicleDismount:
                case SoundId.CollectorCall:
                case SoundId.TitleDelete:
                case SoundId.LockOpen:
                    return true;
                default: return false;
            }
        }

        /// <summary>
        /// Whether the next step of the guidance changed because the step shown before is done. A new building only
        /// interrupts the guidance (<paramref name="interrupted"/>); a step that comes back was not reached by finishing one.
        /// </summary>
        /// <param name="before">Text shown before, null for none.</param>
        /// <param name="now">Text shown from now on, null when the guidance is finished or silent.</param>
        /// <param name="interrupted">The new step is the interruption itself.</param>
        /// <param name="wasInterruption">The step shown before was the interruption: it is done when it goes.</param>
        /// <param name="known">The new step was already shown in this world.</param>
        public static bool StepDone(string before, string now, bool interrupted, bool wasInterruption, bool known)
        {
            if (before == null || before == now || interrupted) return false;
            return wasInterruption || !known;
        }
    }
}
