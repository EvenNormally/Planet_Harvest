using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// The game tables of a world (#547): air hockey and table football, played in the world on the model. The host (or
    /// the solo player) advances the pure rules; who plays follows from the poses (a body at a side anchor that holds
    /// <see cref="Emote.Play"/>, <see cref="SeatRule"/>), a side without a player is played by the rules' own opponent.
    /// Guests send only their input and show the state the host sends, advancing it in between with the same rules.
    /// Display and play only: never saved, no reward, no touch on the economy or any material.
    /// </summary>
    public sealed class GameTables : MonoBehaviour
    {
        /// <summary>State packets per second while a table runs, and seconds a guest's input stays valid without a new one.</summary>
        public const float SendRate = 30, InputSeconds = .5f;
        /// <summary>Seconds an abandoned game waits before the next players start a fresh one.</summary>
        public const float KeepSeconds = 20;
        /// <summary>Seconds the final score stays before a new game starts with the players still at the table.</summary>
        public const float RematchSeconds = 5;

        /// <summary>One table: the rules, who stands at it and the parts of its model.</summary>
        public sealed class Table
        {
            public int Id;
            public BuildingKind Kind;
            public ITableGame Game;
            public Transform Root, Field, SideA, SideB;
            /// <summary>Crew seat at side A and B (-1 = nobody, the rules' own opponent plays).</summary>
            public readonly int[] Players = { -1, -1 };
            internal readonly TableInput[] Inputs = new TableInput[2];
            internal readonly float[] InputAt = { -10, -10 };
            internal float[] State;
            internal float LeftAt = float.NegativeInfinity, OverAt = -1, NextSend, PacketAt = float.NegativeInfinity;
            internal int GoalsHeard, HitsHeard, BouncesHeard;
            internal bool WasOver;
            /// <summary>Guest: counters, end and winner as the host last sent them (what is heard never comes from the
            /// guest's own run ahead, which the next packet may take back), and whether a first packet synced them.</summary>
            internal int NetGoals, NetHits, NetBounces, NetWinner = -1;
            internal bool NetOver, Synced;
            /// <summary>The model had its field and sides when the parts were last looked up.</summary>
            internal bool Whole;
            internal readonly List<Transform> Puck = new List<Transform>(), MalletA = new List<Transform>(), MalletB = new List<Transform>(),
                Ball = new List<Transform>();
            internal readonly List<Transform>[] Rods = new List<Transform>[FoosballRules.Rods];
            internal readonly Vector3[] RodRest = new Vector3[FoosballRules.Rods];
            internal readonly Quaternion[] RodTurn = new Quaternion[FoosballRules.Rods];
            internal TextMeshPro Board;
            internal SoundLoop Hum, Roll;
            internal int Shown = -1;

            /// <summary>Somebody stands at the table.</summary>
            public bool Manned => Players[0] >= 0 || Players[1] >= 0;
            public Transform Side(int side) => side == 0 ? SideA : SideB;
        }

        private readonly List<Table> tables = new List<Table>();
        private EarthMining miner;
        private int revision = -1;

        public IReadOnlyList<Table> Tables => tables;

        public void Initialize(EarthMining owner) => miner = owner;

        private bool Guest => miner.Crew && miner.Crew.IsGuest;

        public Table Find(int id)
        {
            for (int i = 0; i < tables.Count; i++) if (tables[i].Id == id) return tables[i];
            return null;
        }

        /// <summary>The table of a building (null while its model is not there yet).</summary>
        public Table Of(Building building)
        {
            if (building == null || !Furnishings.IsTable(building.Kind)) return null;
            Refresh();
            return Find(building.Id);
        }

        private void Refresh()
        {
            var registry = miner ? miner.Buildings : null;
            if (!registry) return;
            // The registry keeps a building's root and swaps only its model when the ground under it changes (moved to a
            // slope, lowered): the parts of a table that lost them are looked up again, the game and whoever plays stay.
            for (int i = 0; i < tables.Count; i++)
            {
                var table = tables[i];
                if (!table.Whole || !table.Root || (table.Field && table.SideA && table.SideB)) continue;
                Bind(table, table.Root);
            }
            if (registry.Ledger.Revision == revision) return;
            revision = registry.Ledger.Revision;
            for (int i = tables.Count - 1; i >= 0; i--)
            {
                var building = registry.Ledger.Find(tables[i].Id);
                var root = building != null ? registry.RootOf(building.Id) : null;
                // gone, or rebuilt at a new place: the table starts over with its new model
                if (building != null && root && root == tables[i].Root) continue;
                Drop(tables[i]);
                tables.RemoveAt(i);
            }
            for (int i = 0; i < registry.Ledger.Count; i++)
            {
                var building = registry.Ledger[i];
                if (!Furnishings.IsTable(building.Kind) || Find(building.Id) != null) continue;
                var root = registry.RootOf(building.Id);
                if (!root) { revision = -1; continue; }
                tables.Add(Build(building, root));
            }
        }

        private static Table Build(Building building, Transform root)
        {
            var table = new Table { Id = building.Id, Kind = building.Kind, Game = Furnishings.NewGame(building.Kind), Root = root };
            table.State = new float[table.Game.StateLength];
            for (int rod = 0; rod < FoosballRules.Rods; rod++) table.Rods[rod] = new List<Transform>();
            Bind(table, root);
            table.GoalsHeard = table.Game.Goals;
            table.HitsHeard = table.Game.Hits;
            table.BouncesHeard = table.Game.Bounces;
            return table;
        }

        /// <summary>Looks up the parts of a table's model (again after the registry swapped the model under the same root).</summary>
        private static void Bind(Table table, Transform root)
        {
            table.Field = FunParts.Find(root, Furnishings.Field);
            table.SideA = FunParts.Find(root, Furnishings.SideA);
            table.SideB = FunParts.Find(root, Furnishings.SideB);
            // stays true once the model was whole: a swap that is not finished yet is looked at again in the next frame
            if (table.Field && table.SideA && table.SideB) table.Whole = true;
            table.Puck.Clear();
            table.MalletA.Clear();
            table.MalletB.Clear();
            table.Ball.Clear();
            FunParts.All(root, Furnishings.Puck, table.Puck);
            FunParts.All(root, Furnishings.MalletA, table.MalletA);
            FunParts.All(root, Furnishings.MalletB, table.MalletB);
            FunParts.All(root, Furnishings.Ball, table.Ball);
            for (int rod = 0; rod < FoosballRules.Rods; rod++)
            {
                table.Rods[rod].Clear();
                if (table.Kind != BuildingKind.Foosball) continue;
                FunParts.All(root, Furnishings.RodName(FoosballRules.RodSide(rod), rod % 4), table.Rods[rod]);
                if (table.Rods[rod].Count == 0) continue;
                table.RodRest[rod] = table.Rods[rod][0].localPosition;
                table.RodTurn[rod] = table.Rods[rod][0].localRotation;
            }
            var board = FunParts.Find(root, Furnishings.Board);
            if (table.Board && (!board || table.Board.transform.parent != board))
            {
                Destroy(table.Board.gameObject);
                table.Board = null;
            }
            if (board && !table.Board)
            {
                // The air hockey frame is open (0.72 × 0.22 m); the football counter stands just below its anchor.
                bool hockey = table.Kind == BuildingKind.AirHockey;
                table.Board = UI.WorldLabel.Create(board, "Punktestand", hockey ? Vector3.zero : Vector3.up * .06f, new Vector2(.7f, .2f),
                    TextAlignmentOptions.Center);
                table.Board.fontSize = 1.5f;
            }
            table.Shown = -1;
        }

        private static void Drop(Table table)
        {
            table.Hum?.Cut();
            table.Roll?.Cut();
            if (table.Board) Destroy(table.Board.gameObject);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < tables.Count; i++) Drop(tables[i]);
        }

        // ------------------------------------------------------------------ input

        /// <summary>The local player's input for the table it stands at (host and solo: straight into the game).</summary>
        public void SetLocalInput(Table table, int side, TableInput input)
        {
            if (table == null || (uint)side > 1) return;
            table.Inputs[side] = input;
            table.InputAt[side] = Time.unscaledTime;
        }

        /// <summary>Host: the input a guest sent. Counts only for the side the guest really stands at.</summary>
        internal void SetGuestInput(int id, int crewSeat, float x, float y, bool kick)
        {
            var table = Find(id);
            if (table == null || float.IsNaN(x) || float.IsNaN(y)) return;
            for (int side = 0; side < 2; side++)
            {
                if (table.Players[side] != crewSeat) continue;
                table.Inputs[side] = new TableInput(Mathf.Clamp(x, -2, 2), Mathf.Clamp(y, -2, 2), kick);
                table.InputAt[side] = Time.unscaledTime;
            }
        }

        /// <summary>Guest: the state the host sent for a table.</summary>
        internal void Receive(int id, float[] state, int playerA, int playerB, Vector3 inputA, Vector3 inputB)
        {
            var table = Find(id);
            if (table == null || state == null || state.Length != table.Game.StateLength) return;
            for (int i = 0; i < state.Length; i++) if (float.IsNaN(state[i]) || float.IsInfinity(state[i])) return;
            table.Game.Read(state);
            table.NetGoals = table.Game.Goals;
            table.NetHits = table.Game.Hits;
            table.NetBounces = table.Game.Bounces;
            table.NetOver = table.Game.Over;
            table.NetWinner = table.Game.Winner;
            if (!table.Synced)
            {
                // a game that already runs (or is over) when this guest first hears of it makes no sound for the past
                table.Synced = true;
                table.GoalsHeard = table.NetGoals;
                table.HitsHeard = table.NetHits;
                table.BouncesHeard = table.NetBounces;
                table.WasOver = table.NetOver;
            }
            table.Players[0] = playerA >= 0 && playerA < CrewRoster.MaxPlayers ? playerA : -1;
            table.Players[1] = playerB >= 0 && playerB < CrewRoster.MaxPlayers ? playerB : -1;
            int local = miner.Crew.LocalSeat;
            // the own side keeps the own input (shown at once), the other side runs on with what the host used
            if (table.Players[0] != local) table.Inputs[0] = new TableInput(inputA.x, inputA.y, inputA.z > .5f);
            if (table.Players[1] != local) table.Inputs[1] = new TableInput(inputB.x, inputB.y, inputB.z > .5f);
            table.PacketAt = Time.unscaledTime;
        }

        // ------------------------------------------------------------------ run

        /// <summary>The crew seat whose body stands at a side anchor holding the play emote (-1 = nobody; the lowest seat wins).</summary>
        private int PlayerAt(Transform anchor)
        {
            if (!anchor) return -1;
            var crew = miner.Crew;
            Vector3 centre = SeatRule.SideCentre(anchor.position, anchor.up);
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                if (crew && seat != crew.LocalSeat)
                {
                    var mate = crew.MemberAt(seat);
                    if (mate == null || mate.Location != Station.CrewLocation.Planet) continue;
                    if (SeatRule.Holds(centre, mate.Position, EmoteCode.State(mate.Act), Emote.Play)) return seat;
                }
                else if (miner.Fun && miner.Fun.Held == Emote.Play && miner.Location == Station.CrewLocation.Planet &&
                         SeatRule.Holds(centre, miner.transform.position, Emote.Play, Emote.Play)) return seat;
            }
            return -1;
        }

        private void Update()
        {
            if (!miner) return;
            Refresh();
            float now = Time.unscaledTime, seconds = Time.deltaTime;
            bool guest = Guest;
            for (int i = 0; i < tables.Count; i++)
            {
                var table = tables[i];
                if (!table.Root) continue;
                if (guest) RunGuest(table, now, seconds);
                else RunHost(table, now, seconds);
                Show(table);
                Sounds(table, guest);
            }
        }

        private void RunHost(Table table, float now, float seconds)
        {
            bool was = table.Manned;
            table.Players[0] = PlayerAt(table.SideA);
            table.Players[1] = PlayerAt(table.SideB);
            if (!table.Manned)
            {
                if (!was) return;
                table.LeftAt = now;
                // one last packet: the guests learn at once that both sides are free
                if (miner.Crew)
                {
                    table.Game.Write(table.State);
                    miner.Crew.SendTable(table.Id, table.State, -1, -1, default, default);
                }
                return;
            }
            // a table that stood empty for a while, or a finished game, starts fresh
            if (!was && now - table.LeftAt > KeepSeconds) Restart(table);
            if (table.Game.Over)
            {
                if (table.OverAt < 0) table.OverAt = now;
                else if (now - table.OverAt > RematchSeconds) Restart(table);
            }
            var a = Input(table, 0, now);
            var b = Input(table, 1, now);
            table.Game.Advance(seconds, a, b);
            var crew = miner.Crew;
            if (crew && now >= table.NextSend)
            {
                table.NextSend = now + 1 / SendRate;
                table.Game.Write(table.State);
                crew.SendTable(table.Id, table.State, table.Players[0], table.Players[1], a, b);
            }
        }

        private void Restart(Table table)
        {
            table.Game.Reset();
            table.OverAt = -1;
        }

        /// <summary>A side's input: its player's (while fresh), else the rules' own opponent.</summary>
        private static TableInput Input(Table table, int side, float now)
        {
            if (table.Players[side] < 0) return table.Game.Bot(side);
            // a player whose input stopped coming keeps the last target and lets go of the kick
            if (now - table.InputAt[side] > InputSeconds) return new TableInput(table.Inputs[side].X, table.Inputs[side].Y);
            return table.Inputs[side];
        }

        private void RunGuest(Table table, float now, float seconds)
        {
            // no packet for a while: the table rests as the host last said
            if (now - table.PacketAt > .5f)
            {
                if (now - table.PacketAt > 1.5f) table.Players[0] = table.Players[1] = -1;
                return;
            }
            // an empty table rests on the host as well
            if (table.Manned) table.Game.Advance(seconds, table.Inputs[0], table.Inputs[1]);
        }

        // ------------------------------------------------------------------ view

        private static void Place(List<Transform> parts, Transform field, Vector3 local)
        {
            if (!field) return;
            Vector3 world = field.TransformPoint(local);
            for (int i = 0; i < parts.Count; i++) if (parts[i]) parts[i].position = world;
        }

        private void Show(Table table)
        {
            if (table.Game is AirHockeyRules hockey)
            {
                Place(table.Puck, table.Field, new Vector3(hockey.Puck.x, 0, hockey.Puck.y));
                Place(table.MalletA, table.Field, new Vector3(hockey.MalletA.x, 0, hockey.MalletA.y));
                Place(table.MalletB, table.Field, new Vector3(hockey.MalletB.x, 0, hockey.MalletB.y));
            }
            else if (table.Game is FoosballRules football)
            {
                Place(table.Ball, table.Field, new Vector3(football.Ball.x, FoosballRules.BallRadius, football.Ball.y));
                for (int rod = 0; rod < FoosballRules.Rods; rod++)
                {
                    var parts = table.Rods[rod];
                    if (parts.Count == 0) continue;
                    // the rod slides along its own axis (model z) and turns round it; side B kicks the other way
                    float spin = football.Spin(rod) * (FoosballRules.RodSide(rod) == 0 ? 1 : -1);
                    Vector3 position = table.RodRest[rod] + table.RodTurn[rod] * new Vector3(0, 0, football.Slide(rod));
                    var rotation = table.RodTurn[rod] * Quaternion.AngleAxis(spin, Vector3.forward);
                    for (int i = 0; i < parts.Count; i++) if (parts[i]) parts[i].SetLocalPositionAndRotation(position, rotation);
                }
            }
            if (!table.Board) return;
            int shown = table.Game.ScoreA * 16 + table.Game.ScoreB + (table.Game.Over ? 256 : 0);
            if (shown == table.Shown) return;
            table.Shown = shown;
            UI.WorldLabel.Write(table.Board, UI.Localization.Format("fun.table.score", table.Game.ScoreA, table.Game.ScoreB));
            // the strip shows who won: side A plays orange, side B blue
            UI.WorldLabel.Accent(table.Board, !table.Game.Over ? UI.UiKit.Muted : table.Game.Winner == 0 ? UI.UiKit.Orange : UI.UiKit.Cyan);
        }

        private void Sounds(Table table, bool guest)
        {
            var game = table.Game;
            Vector3 at = table.Field ? table.Field.position : table.Root.position;
            bool hockey = table.Kind == BuildingKind.AirHockey;
            // A guest hears what the host counted: its own run ahead between two packets may be taken back and repeated.
            int hits = guest ? table.NetHits : game.Hits, bounces = guest ? table.NetBounces : game.Bounces,
                goals = guest ? table.NetGoals : game.Goals;
            bool over = guest ? table.NetOver : game.Over;
            if (hits != table.HitsHeard) SoundBoard.PlayAt(hockey ? SoundId.HockeyMallet : SoundId.FoosballKick, at);
            if (bounces != table.BouncesHeard) SoundBoard.PlayAt(hockey ? SoundId.HockeyWall : SoundId.FoosballBounce, at);
            if (goals != table.GoalsHeard) SoundBoard.PlayAt(SoundId.TableGoal, at);
            table.HitsHeard = hits;
            table.BouncesHeard = bounces;
            table.GoalsHeard = goals;
            if (over && !table.WasOver)
            {
                SoundBoard.PlayAt(SoundId.TableWin, at);
                miner.Confetti(at + table.Root.up * .4f, table.Root.up);
                if (miner.Fun) miner.Fun.TableWon(table, guest ? table.NetWinner : game.Winner);
            }
            table.WasOver = over;
            bool running = table.Manned && !game.Over;
            if (hockey)
            {
                if (running || table.Hum != null)
                {
                    table.Hum ??= new SoundLoop(SoundId.HockeyAir, .4f);
                    if (running) table.Hum.SetAt(at, 1);
                    else table.Hum.Stop();
                }
            }
            else if (game is FoosballRules football)
            {
                float speed = running ? football.BallVelocity.magnitude : 0;
                if (speed > .05f || table.Roll != null)
                {
                    table.Roll ??= new SoundLoop(SoundId.FoosballRoll, .12f);
                    if (speed > .05f) table.Roll.SetAt(at, Mathf.Clamp01(speed / 2.5f), Mathf.Lerp(.8f, 1.25f, Mathf.Clamp01(speed / 4)));
                    else table.Roll.Stop();
                }
            }
        }
    }
}
