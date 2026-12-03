using System;
using UnityEngine;

namespace PlanetHarvest.Player
{
    /// <summary>What the mine button did this frame for the equipped tool's <see cref="ToolInput"/>.</summary>
    public enum TriggerEvent : byte
    {
        None,
        /// <summary>A hold started (continuous, charge, sweep) or a plan was armed (first click).</summary>
        Begin,
        /// <summary>Still held (continuous: cut this frame; charge: heat up).</summary>
        Hold,
        /// <summary>Use the tool once (tap, throw, the release of charge and sweep, the second click of a plan).</summary>
        Fire,
        /// <summary>A continuous hold ended.</summary>
        Release,
        /// <summary>A running hold or armed plan was dropped (tool switched, cancelled).</summary>
        Cancel
    }

    /// <summary>
    /// The input rule of the hand tools (Plan 3.3, decision 2) as pure logic: only <see cref="ToolInput.Continuous"/>
    /// repeats while the button is held. Tap and throw fire once per press, charge and sweep fire once on release, a plan
    /// fires on the second press. Holding a button for any time never gives a second <see cref="TriggerEvent.Fire"/>.
    /// Release is derived from the previous held state, so callers only pass "pressed this frame" and "held".
    /// </summary>
    public sealed class ToolTrigger
    {
        private bool wasHeld, holding, blocked;

        /// <summary>Mode of the last update.</summary>
        public ToolInput Mode { get; private set; }
        /// <summary>A plan waits for its confirming click.</summary>
        public bool Armed { get; private set; }
        /// <summary>A continuous, charge or sweep hold is running.</summary>
        public bool Holding => holding;
        /// <summary>Time of the last <see cref="TriggerEvent.Begin"/>.</summary>
        public float BeganAt { get; private set; }

        public TriggerEvent Update(ToolInput mode, bool pressed, bool held, float time)
        {
            bool down = pressed || (held && !wasHeld);
            bool released = wasHeld && !held && !pressed;
            wasHeld = held || pressed;
            if (mode != Mode)
            {
                bool active = Armed || holding;
                Mode = mode;
                Armed = holding = false;
                // The press that was running when the tool changed belongs to the old tool.
                blocked = held && !pressed;
                if (active) return TriggerEvent.Cancel;
            }
            if (blocked)
            {
                if (held && !pressed) return TriggerEvent.None;
                blocked = false;
                if (!pressed) return TriggerEvent.None;
            }
            switch (mode)
            {
                case ToolInput.Continuous:
                    if (down && !holding) return Begin(time);
                    if (holding && held) return TriggerEvent.Hold;
                    if (holding && (released || !held))
                    {
                        holding = false;
                        return TriggerEvent.Release;
                    }
                    return TriggerEvent.None;
                case ToolInput.Charge:
                case ToolInput.Sweep:
                    if (down && !holding) return Begin(time);
                    if (holding && held) return TriggerEvent.Hold;
                    if (holding)
                    {
                        holding = false;
                        return TriggerEvent.Fire;
                    }
                    return TriggerEvent.None;
                case ToolInput.Plan:
                    if (!down) return TriggerEvent.None;
                    if (Armed)
                    {
                        Armed = false;
                        return TriggerEvent.Fire;
                    }
                    Armed = true;
                    BeganAt = time;
                    return TriggerEvent.Begin;
                default:
                    // Tap and throw: once per press, never while held.
                    return down ? TriggerEvent.Fire : TriggerEvent.None;
            }
        }

        private TriggerEvent Begin(float time)
        {
            holding = true;
            BeganAt = time;
            return TriggerEvent.Begin;
        }

        /// <summary>
        /// Drops a running hold or armed plan (right mouse button, menus, death). A button still held stays blocked until it
        /// is let go, so the cancelled press cannot fire afterwards.
        /// </summary>
        public void Cancel()
        {
            Armed = holding = false;
            blocked = wasHeld;
        }
    }

    /// <summary>
    /// Recharge per tool (pure, used by the local player and by the host for every guest with the same numbers).
    /// <see cref="HandToolCatalog.Charges"/> uses may follow each other at once (chain rift), then the stage's repeat time
    /// applies; a pause of one repeat time refills them.
    /// </summary>
    public sealed class ToolCooldowns
    {
        private readonly float[] readyAt = new float[HandToolCatalog.ToolCount];
        private readonly float[] lastUse = new float[HandToolCatalog.ToolCount];
        private readonly int[] used = new int[HandToolCatalog.ToolCount];

        public ToolCooldowns() => Reset();

        public void Reset()
        {
            for (int i = 0; i < readyAt.Length; i++)
            {
                readyAt[i] = float.NegativeInfinity;
                lastUse[i] = float.NegativeInfinity;
                used[i] = 0;
            }
        }

        /// <summary>Seconds until the tool may be used again (0 when ready).</summary>
        public float ReadyIn(MiningTool tool, float now) =>
            (uint)tool < (uint)readyAt.Length ? Mathf.Max(0, readyAt[(int)tool] - now) : 0;

        public bool Ready(MiningTool tool, float now, float slack = 0) =>
            (uint)tool < (uint)readyAt.Length && now >= readyAt[(int)tool] - slack;

        /// <summary>
        /// Books one use if the tool is ready (<paramref name="slack"/>: tolerance for network jitter on the host).
        /// False if it is still recharging; nothing is booked then.
        /// </summary>
        public bool TryUse(MiningTool tool, int stage, float now, float slack = 0)
        {
            if (!Ready(tool, now, slack)) return false;
            int i = (int)tool;
            var spec = HandToolCatalog.Stage(tool, stage);
            if (now - lastUse[i] >= spec.RepeatSeconds) used[i] = 0;
            used[i]++;
            lastUse[i] = now;
            if (used[i] >= HandToolCatalog.Charges(tool, stage))
            {
                used[i] = 0;
                readyAt[i] = now + spec.RepeatSeconds;
            }
            else readyAt[i] = now;
            return true;
        }

        /// <summary>Puts a tool on its recharge without a use (singularity: starts when the charge is thrown).</summary>
        public void Hold(MiningTool tool, float until)
        {
            if ((uint)tool < (uint)readyAt.Length) readyAt[(int)tool] = Mathf.Max(readyAt[(int)tool], until);
        }
    }

    /// <summary>
    /// Heat of a charging tool (plasma drill, gravity grapple), pure. Heat rises from the start value to 1 in the stage's
    /// charge time; the plasma drill overheats when it is held at full heat for <see cref="OverheatHoldSeconds"/> and is
    /// then locked for <see cref="OverheatLockSeconds"/>. Venting (right mouse button) drops the heat without a break.
    /// </summary>
    public sealed class ChargeMeter
    {
        public const float OverheatHoldSeconds = .6f, OverheatLockSeconds = 3;

        private float full;

        public float Heat { get; private set; }
        public float LockedUntil { get; private set; } = float.NegativeInfinity;

        public bool Locked(float now) => now < LockedUntil;

        /// <summary>Heat after holding <paramref name="seconds"/> from <paramref name="start"/> (host check of guests).</summary>
        public static float HeatAfter(float start, float seconds, float chargeSeconds) =>
            Mathf.Clamp01(start + Mathf.Max(0, seconds) / Mathf.Max(.05f, chargeSeconds));

        /// <summary>One frame of holding. Returns false when the tool overheats now (heat lost, locked).</summary>
        public bool Charge(float dt, float chargeSeconds, float now, bool canOverheat)
        {
            if (Locked(now)) return true;
            Heat = HeatAfter(Heat, dt, chargeSeconds);
            if (Heat < 1)
            {
                full = 0;
                return true;
            }
            full += Mathf.Max(0, dt);
            if (!canOverheat || full < OverheatHoldSeconds) return true;
            Heat = 0;
            full = 0;
            LockedUntil = now + OverheatLockSeconds;
            return false;
        }

        /// <summary>Ends a charge: returns the heat at the release and keeps <paramref name="residual"/> of it.</summary>
        public float Release(float residual)
        {
            float heat = Heat;
            Heat = heat * Mathf.Clamp01(residual);
            full = 0;
            return heat;
        }

        /// <summary>Drops all heat (venting, tool switched).</summary>
        public void Vent()
        {
            Heat = 0;
            full = 0;
        }

        public void Reset()
        {
            Vent();
            LockedUntil = float.NegativeInfinity;
        }
    }
}
