using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Fun
{
    /// <summary>The part of <see cref="FunDriver"/> at a game table: standing at a side, the view over the field, the input (#547).</summary>
    public sealed partial class FunDriver
    {
        /// <summary>A side of a game table the local player plays at.</summary>
        public sealed class TablePlace
        {
            public GameTables.Table Table;
            public int Side;
        }

        /// <summary>Metres of mallet travel per pixel of mouse travel, and metres per second at full stick.</summary>
        public const float MalletPerPixel = .0022f, MalletStick = 1.6f;
        /// <summary>Share of the rods' way per pixel of mouse travel and per second at full stick or key.</summary>
        public const float SlidePerPixel = .0045f, SlideStick = 2.6f;
        /// <summary>Seconds a kick stays pressed at least, so the host sees a short click.</summary>
        public const float KickHold = .1f;
        /// <summary>Guest: inputs sent per second.</summary>
        public const float InputRate = 30;

        private float targetX, targetY, kickUntil, nextInput, pitchBeforeTable;
        private Vector3 eyesBeforeTable;
        private bool eyesMoved;

        /// <summary>The side the local player plays at (null = none).</summary>
        public TablePlace Table { get; private set; }
        public GameTables Tables { get; private set; }

        /// <summary>E at a game table: takes the nearer side if it is free.</summary>
        private void TakeSide(Building building, Transform root)
        {
            var table = Tables.Of(building);
            if (table == null || !table.SideA || !table.SideB) return;
            Vector3 here = player.transform.position;
            int side = (table.SideA.position - here).sqrMagnitude <= (table.SideB.position - here).sqrMagnitude ? 0 : 1;
            for (int attempt = 0; attempt < 2; attempt++, side = 1 - side)
            {
                var anchor = table.Side(side);
                if (Taken(SeatRule.SideCentre(anchor.position, anchor.up), Emote.Play) >= 0) continue;
                Stand(table, side);
                return;
            }
            SoundBoard.Play(SoundId.UiDenied);
            miner.Notify(UI.Localization.Text("fun.tableFull"));
        }

        private void Stand(GameTables.Table table, int side)
        {
            if (Viewing || held != Emote.None) EndEmote();
            Table = new TablePlace { Table = table, Side = side };
            held = Emote.Play;
            heldUntil = float.PositiveInfinity;
            player.Seated = true;
            player.LookLocked = true;
            pitchBeforeTable = player.Pitch;
            var eyes = miner.View.transform;
            eyesBeforeTable = eyes.localPosition;
            eyesMoved = true;
            if (miner.Equipment) miner.Equipment.gameObject.SetActive(false);
            miner.Crew.ShowEmote(Emote.Play);
            // the mallet starts where it lies, the rods in the middle
            if (table.Game is AirHockeyRules hockey)
            {
                var mallet = side == 0 ? hockey.MalletA : hockey.MalletB;
                targetX = mallet.x;
                targetY = mallet.y;
            }
            else targetX = targetY = 0;
            PlaceAtTable();
        }

        private void PlaceAtTable()
        {
            var anchor = Table.Table.Side(Table.Side);
            Vector3 up = anchor.up;
            Vector3 forward = Vector3.ProjectOnPlane(anchor.forward, up).normalized;
            Vector3 centre = SeatRule.SideCentre(anchor.position, up);
            player.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(forward, up));
            // the eyes look down over the field
            var field = Table.Table.Field ? Table.Table.Field : Table.Table.Root;
            bool hockey = Table.Table.Kind == BuildingKind.AirHockey;
            Vector3 eye = anchor.position + up * (hockey ? 1.72f : 1.62f) - forward * (hockey ? .25f : .12f);
            // a little short of the middle, so the own half fills the picture
            Vector3 aim = field.position - forward * (hockey ? .28f : .05f);
            miner.View.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye, up));
        }

        /// <summary>Leaves the table (the game goes on with the rules' own opponent or rests).</summary>
        public void LeaveTable()
        {
            if (Table == null) return;
            var anchor = Table.Table.Side(Table.Side);
            Table = null;
            held = Emote.None;
            if (miner.Crew) miner.Crew.ShowEmote(Emote.None);
            if (!player) return;
            player.Seated = false;
            player.LookLocked = false;
            if (eyesMoved && miner.View) miner.View.transform.localPosition = eyesBeforeTable;
            eyesMoved = false;
            // only on the planet: a journey or a loaded save has put the body elsewhere already
            if (anchor && miner.Location == Station.CrewLocation.Planet)
            {
                Vector3 up = anchor.up;
                player.Teleport(SeatRule.SideCentre(anchor.position, up) + up * .05f,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(anchor.forward, up).normalized, up), player.Gravity);
            }
            // after the teleport, which levels the view
            player.Pitch = pitchBeforeTable;
            if (miner.Equipment && miner.Riding == null) miner.Equipment.gameObject.SetActive(true);
        }

        /// <summary>A frame at the table: the mouse or stick plays, the interact key or a jump leaves.</summary>
        private bool StepTable()
        {
            if (Table == null) return false;
            var table = Table.Table;
            if (!table.Root || player.InteractPressed || player.JumpPressed)
            {
                LeaveTable();
                return true;
            }
            // the host put somebody else at this side (two took it at once): the higher crew seat leaves
            int owner = table.Players[Table.Side];
            int local = miner.Crew.LocalSeat;
            if (owner >= 0 && owner != local && SeatRule.Yields(local, owner))
            {
                LeaveTable();
                return true;
            }
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            var keys = Keyboard.current;
            Vector2 delta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            Vector2 stick = pad != null ? pad.leftStick.ReadValue() : Vector2.zero;
            if (keys != null)
            {
                if (keys.wKey.isPressed) stick.y += 1;
                if (keys.sKey.isPressed) stick.y -= 1;
                if (keys.dKey.isPressed) stick.x += 1;
                if (keys.aKey.isPressed) stick.x -= 1;
                stick = Vector2.ClampMagnitude(stick, 1);
            }
            float dt = Time.unscaledDeltaTime;
            // seen from side A the table's x runs to the left and its y towards the player
            float sign = Table.Side == 0 ? -1 : 1;
            bool kick = false;
            if (table.Game is AirHockeyRules)
            {
                targetX += sign * (delta.x * MalletPerPixel + stick.x * MalletStick * dt);
                targetY += sign * (delta.y * MalletPerPixel + stick.y * MalletStick * dt);
                targetX = Mathf.Clamp(targetX, -AirHockeyRules.HalfWidth, AirHockeyRules.HalfWidth);
                targetY = Table.Side == 0 ? Mathf.Clamp(targetY, 0, AirHockeyRules.HalfLength) : Mathf.Clamp(targetY, -AirHockeyRules.HalfLength, 0);
            }
            else
            {
                // rods are pushed away from the player and pulled back
                targetY = Mathf.Clamp(targetY + sign * (delta.y * SlidePerPixel + stick.y * SlideStick * dt), -1, 1);
                targetX = 0;
                if (player.MinePressed)
                    kickUntil = Time.unscaledTime + KickHold;
                kick = Time.unscaledTime < kickUntil;
            }
            var input = new TableInput(targetX, targetY, kick);
            Tables.SetLocalInput(table, Table.Side, input);
            if (miner.Crew.IsGuest && Time.unscaledTime >= nextInput)
            {
                nextInput = Time.unscaledTime + 1 / InputRate;
                miner.Crew.SendTableInput(table.Id, input);
            }
            return true;
        }

        /// <summary>Keeps body and eyes at the table every frame (the controller would turn the eyes back).</summary>
        private void HoldTable()
        {
            if (Table == null) return;
            var anchor = Table.Table.Root ? Table.Table.Side(Table.Side) : null;
            if (!anchor || miner.Location != Station.CrewLocation.Planet)
            {
                LeaveTable();
                return;
            }
            PlaceAtTable();
        }

        /// <summary>Games the local player won at a table so far.</summary>
        public int TableWins { get; private set; }

        /// <summary>A game ended: the local player waves to the crew if it won.</summary>
        internal void TableWon(GameTables.Table table, int winner)
        {
            if (Table == null || Table.Table != table || Table.Side != winner) return;
            TableWins++;
            miner.Crew.ShowGesture(Characters.Gesture.Wave);
        }
    }
}
