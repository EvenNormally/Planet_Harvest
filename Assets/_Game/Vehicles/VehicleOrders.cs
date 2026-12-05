using System;
using System.IO;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>State of a vehicle build order. Values are save and network data (<see cref="VehicleSnapshot.order"/>): append only.</summary>
    public enum VehicleOrderState
    {
        /// <summary>No open order for this type.</summary>
        None = 0,
        /// <summary>Paid; the vehicle is being built (<see cref="VehicleSnapshot.orderSeconds"/> remain).</summary>
        Building = 1,
        /// <summary>Built, but the delivery site is blocked; checked again every <see cref="VehicleOrders.RetrySeconds"/>.</summary>
        Waiting = 2,
        /// <summary>
        /// Version 19: paid at a workshop and waiting for its place (the bay inside, or a free assembly zone in front of
        /// it). The full build time is still ahead (<see cref="VehicleSnapshot.orderSeconds"/> = total).
        /// </summary>
        Queued = 3
    }

    /// <summary>Why a vehicle cannot be ordered now (shop card state).</summary>
    public enum OrderBlock
    {
        Ok = 0,
        /// <summary>Not at a workshop or the station bank.</summary>
        NotAtShop = 1,
        /// <summary>One vehicle per type: this one is already owned.</summary>
        Owned = 2,
        /// <summary>An order for this type is open (button locked; a second click charges nothing).</summary>
        Pending = 3,
        /// <summary>Contracts or delivered material missing (<see cref="VehicleBay.Unlocked"/>).</summary>
        Locked = 4,
        Credits = 5,
        /// <summary>Unknown type or no state.</summary>
        Invalid = 6
    }

    /// <summary>What one tick of an order did.</summary>
    public enum OrderStep
    {
        /// <summary>Nothing visible changed (time runs, or the site is still blocked).</summary>
        None = 0,
        /// <summary>The build finished, but the site is blocked: the order waits now.</summary>
        Waiting = 1,
        /// <summary>The vehicle stands on its site and is owned.</summary>
        Delivered = 2,
        /// <summary>The order was dropped without delivery (the type became owned another way, developer only).</summary>
        Dropped = 3,
        /// <summary>A workshop order got its place: the build starts there.</summary>
        Placed = 4,
        /// <summary>The workshop of the order is gone: the order finishes at the base parking site.</summary>
        MovedToBase = 5
    }

    /// <summary>
    /// Build orders of vehicles (Plan 4.1), pure logic on <see cref="VehicleSnapshot"/> without Unity objects. One
    /// vehicle per <see cref="VehicleKind"/> and at most one order per type. Ordering charges the price at once and
    /// stores it in the order; the vehicle is owned only after delivery. Delivery happens when the build time has run
    /// out and the delivery site is valid; otherwise the order waits and checks again every
    /// <see cref="RetrySeconds"/>, so nothing ever appears inside an obstacle and nothing is charged twice. Cancelling
    /// refunds exactly what was paid. The order lives in the vehicle's snapshot, so it survives saving, loading and
    /// joining and delivers exactly once. Only the host advances orders; a guest shows the replicated state.
    /// </summary>
    public static class VehicleOrders
    {
        /// <summary>Build time: <see cref="BaseSeconds"/> + <see cref="SecondsPerThousandCredits"/> per 1 000 Cr, at most <see cref="MaxSeconds"/>.</summary>
        public const float BaseSeconds = .75f, SecondsPerThousandCredits = .25f, MaxSeconds = 8;
        /// <summary>Seconds between two checks of a blocked delivery site.</summary>
        public const float RetrySeconds = .5f;
        /// <summary>Longest total build time an order may carry (<see cref="VehicleSnapshot.orderTotal"/>, the drone assembly cap).</summary>
        public const float MaxTotalSeconds = AssemblyPhases.MaxSeconds;

        /// <summary>Build time of a vehicle with this price (hover bike, 150 Cr: 0.79 s).</summary>
        public static float Duration(int price)
        {
            float seconds = BaseSeconds + SecondsPerThousandCredits * Math.Max(0, price) / 1000f;
            return Math.Min(seconds, MaxSeconds);
        }

        /// <summary>Build time of a vehicle type at a workshop.</summary>
        public static float Duration(VehicleKind kind) =>
            (uint)kind < (uint)VehicleBay.Count ? Duration(VehicleBay.Spec(kind).Price) : MaxSeconds;

        public static VehicleOrderState State(VehicleSnapshot state) => state == null ? VehicleOrderState.None : (VehicleOrderState)state.order;

        /// <summary>An order is open (building or waiting): the buy button of the type is locked.</summary>
        public static bool Open(VehicleSnapshot state) => state != null && state.order != (int)VehicleOrderState.None;

        /// <summary>Build seconds left (0 while waiting or without an order).</summary>
        public static float Remaining(VehicleSnapshot state) =>
            state != null && state.order == (int)VehicleOrderState.Building ? Math.Max(0, state.orderSeconds) : 0;

        /// <summary>The vehicle is built and waits for a free delivery site ("exit blocked").</summary>
        public static bool Waiting(VehicleSnapshot state) => state != null && state.order == (int)VehicleOrderState.Waiting;

        /// <summary>Whether the type could be ordered now (shop card state); same checks as <see cref="TryOrder"/>.</summary>
        public static OrderBlock Check(VehicleKind kind, VehicleSnapshot state, EarthFreight wallet, bool atShop)
        {
            if ((uint)kind >= (uint)VehicleBay.Count || state == null) return OrderBlock.Invalid;
            if (!atShop) return OrderBlock.NotAtShop;
            if (state.owned) return OrderBlock.Owned;
            if (Open(state)) return OrderBlock.Pending;
            if (!VehicleBay.Unlocked(kind, wallet)) return OrderBlock.Locked;
            if (wallet.Credits < VehicleBay.Spec(kind).Price) return OrderBlock.Credits;
            return OrderBlock.Ok;
        }

        /// <summary>
        /// Orders a vehicle (host decides; also the guest's intent): checks unlock, credits, ownership and that no order
        /// is open, charges the price once and starts the build. <paramref name="duration"/> is the build time
        /// (<see cref="Duration(VehicleKind)"/> at a workshop, 0 at the station bank), clamped to 0 … <see cref="MaxSeconds"/>.
        /// <paramref name="atBase"/> marks bank orders, which always deliver at the base parking site.
        /// </summary>
        public static bool TryOrder(VehicleKind kind, VehicleSnapshot state, EarthFreight wallet, bool atShop, float duration, bool atBase)
        {
            if (Check(kind, state, wallet, atShop) != OrderBlock.Ok) return false;
            int price = VehicleBay.Spec(kind).Price;
            if (!wallet.Spend(price)) return false;
            state.order = (int)VehicleOrderState.Building;
            state.orderSeconds = duration >= 0 ? Math.Min(duration, MaxSeconds) : 0;
            state.orderPaid = price;
            state.orderAtBase = atBase;
            return true;
        }

        // ------------------------------------------------------------------ workshop orders (version 19)

        /// <summary>Small vehicles are built in the bay inside the workshop hall; heavy ones by drones in front of it.</summary>
        public static bool BuiltInBay(VehicleKind kind) => (uint)kind < (uint)VehicleBay.Count && !VehicleBay.Spec(kind).Heavy;

        /// <summary>
        /// Build time of a workshop order: <see cref="AssemblyPhases.SmallDuration"/> in the bay (hover bike 4.2 s),
        /// <see cref="AssemblyPhases.Duration"/> for the drone assembly (giant drill 24 s … leviathan 90 s).
        /// </summary>
        public static float AssemblyDuration(VehicleKind kind)
        {
            if ((uint)kind >= (uint)VehicleBay.Count) return AssemblyPhases.SmallMaxSeconds;
            int price = VehicleBay.Spec(kind).Price;
            return BuiltInBay(kind) ? AssemblyPhases.SmallDuration(price) : AssemblyPhases.Duration(price);
        }

        /// <summary>The order belongs to a workshop building (bay or drone assembly), not to the base.</summary>
        public static bool AtWorkshop(VehicleSnapshot state) => state != null && Open(state) && state.orderWorkshop > 0 && !state.orderAtBase;

        /// <summary>Paid at a workshop, no place yet (bay occupied, no free zone).</summary>
        public static bool Queued(VehicleSnapshot state) => state != null && state.order == (int)VehicleOrderState.Queued;

        /// <summary>
        /// Progress 0..1 of a workshop order for the assembly picture: 0 while queued, rising while building, 1 while
        /// the finished vehicle waits for its release. Orders without a total (older ones) count as 1.
        /// </summary>
        public static float Progress(VehicleSnapshot state)
        {
            if (state == null || !Open(state)) return 0;
            if (state.order == (int)VehicleOrderState.Queued) return 0;
            if (state.order == (int)VehicleOrderState.Waiting) return 1;
            return AssemblyPhases.Progress(state.orderSeconds, state.orderTotal);
        }

        /// <summary>
        /// Orders a vehicle at workshop building <paramref name="workshop"/> (host decides; also the guest's intent):
        /// same checks as <see cref="TryOrder"/>, the price is charged once. The order starts <see cref="VehicleOrderState.Queued"/>
        /// with the whole build time ahead and gets its place through <see cref="Assign"/>.
        /// </summary>
        public static bool TryOrderAt(VehicleKind kind, VehicleSnapshot state, EarthFreight wallet, bool atShop, int workshop)
        {
            if (workshop <= 0 || Check(kind, state, wallet, atShop) != OrderBlock.Ok) return false;
            int price = VehicleBay.Spec(kind).Price;
            if (!wallet.Spend(price)) return false;
            float total = Math.Min(Math.Max(AssemblyDuration(kind), .01f), MaxTotalSeconds);
            state.order = (int)VehicleOrderState.Queued;
            state.orderSeconds = total;
            state.orderTotal = total;
            state.orderPaid = price;
            state.orderAtBase = false;
            state.orderWorkshop = workshop;
            state.orderPlaced = false;
            state.orderPosition = Vector3.zero;
            state.orderRotation = default;
            return true;
        }

        /// <summary>
        /// Gives a queued workshop order its place (bay pose or assembly zone): the build starts there and the place
        /// stays fixed until delivery (saved, so loading and a guest see the same spot). False for any other order.
        /// </summary>
        public static bool Assign(VehicleSnapshot state, Pose place)
        {
            if (!AtWorkshop(state) || state.orderPlaced || state.owned) return false;
            Quaternion rotation = place.rotation;
            float norm = Quaternion.Dot(rotation, rotation);
            if (!(norm > .99f && norm < 1.01f) || float.IsNaN(place.position.x + place.position.y + place.position.z)) return false;
            state.orderPlaced = true;
            state.orderPosition = place.position;
            state.orderRotation = rotation;
            state.order = (int)VehicleOrderState.Building;
            return true;
        }

        /// <summary>
        /// The workshop of an order is gone (removed, moved away): the order finishes at the base parking site with the
        /// seconds it has left (at most <see cref="MaxSeconds"/>), nothing is charged or refunded.
        /// </summary>
        public static bool ToBase(VehicleSnapshot state)
        {
            if (!AtWorkshop(state)) return false;
            state.orderAtBase = true;
            state.orderWorkshop = 0;
            state.orderPlaced = false;
            state.orderPosition = Vector3.zero;
            state.orderRotation = default;
            state.orderSeconds = state.order == (int)VehicleOrderState.Waiting ? 0 : Math.Min(Math.Max(0, state.orderSeconds), MaxSeconds);
            state.order = (int)VehicleOrderState.Building;
            return true;
        }

        /// <summary>
        /// Host tick of a placed workshop order: the build time runs; at its end <paramref name="clear"/> says whether
        /// the place can be released (nobody stands inside, nothing parks there). Then the vehicle is owned and stands
        /// on its place; otherwise the order waits and asks again every <see cref="RetrySeconds"/>. Never charges.
        /// Queued orders (no place yet) do nothing here.
        /// </summary>
        public static OrderStep AdvancePlaced(VehicleKind kind, VehicleSnapshot state, float seconds, Func<VehicleKind, bool> clear)
        {
            if (state == null || !Open(state)) return OrderStep.None;
            if (state.owned)
            {
                Clear(state);
                return OrderStep.Dropped;
            }
            if (!AtWorkshop(state) || !state.orderPlaced) return OrderStep.None;
            if (seconds > 0) state.orderSeconds = Math.Max(0, state.orderSeconds - seconds);
            if (state.orderSeconds > 0) return OrderStep.None;
            if (clear == null || clear(kind))
            {
                Deliver(state, new Pose(state.orderPosition, state.orderRotation));
                return OrderStep.Delivered;
            }
            bool first = state.order != (int)VehicleOrderState.Waiting;
            state.order = (int)VehicleOrderState.Waiting;
            state.orderSeconds = RetrySeconds;
            return first ? OrderStep.Waiting : OrderStep.None;
        }

        /// <summary>Cancels an open order before delivery and refunds exactly what was paid (100 %).</summary>
        public static bool Cancel(VehicleSnapshot state, EarthFreight wallet)
        {
            if (state == null || wallet == null || !Open(state) || state.owned) return false;
            wallet.Refund(state.orderPaid);
            Clear(state);
            return true;
        }

        /// <summary>
        /// Host tick of one order. When the build time is over, <paramref name="site"/> gives the delivery site; only a
        /// valid site delivers (the vehicle becomes owned, parked on the site's pose). A blocked site makes the order
        /// wait and ask again after <see cref="RetrySeconds"/>. Nothing is charged here.
        /// </summary>
        public static OrderStep Advance(VehicleKind kind, VehicleSnapshot state, float seconds, Func<VehicleKind, PlacementResult> site)
        {
            if (state == null || !Open(state)) return OrderStep.None;
            if (state.owned)
            {
                // Only developer tools hand out a vehicle while its order is open: drop the order, never a second vehicle.
                Clear(state);
                return OrderStep.Dropped;
            }
            if (seconds > 0) state.orderSeconds = Math.Max(0, state.orderSeconds - seconds);
            if (state.orderSeconds > 0) return OrderStep.None;
            var result = site != null ? site(kind) : PlacementResult.Invalid("place.noGround");
            if (result.Valid)
            {
                Deliver(state, result.Pose);
                return OrderStep.Delivered;
            }
            bool first = state.order != (int)VehicleOrderState.Waiting;
            state.order = (int)VehicleOrderState.Waiting;
            state.orderSeconds = RetrySeconds;
            return first ? OrderStep.Waiting : OrderStep.None;
        }

        /// <summary>
        /// Finale (Plan §8 F1): an open order counts as delivered at once, build time or a blocked site do not matter;
        /// the vehicle stands on <paramref name="pose"/> and is owned. Nothing is charged or refunded. False without an
        /// open order (an order of a type that is owned already is dropped, like <see cref="Advance"/> does).
        /// </summary>
        public static bool Complete(VehicleSnapshot state, Pose pose)
        {
            if (state == null || !Open(state)) return false;
            if (state.owned)
            {
                Clear(state);
                return false;
            }
            Deliver(state, pose);
            return true;
        }

        private static void Deliver(VehicleSnapshot state, Pose pose)
        {
            Quaternion rotation = pose.rotation;
            float norm = Quaternion.Dot(rotation, rotation);
            state.owned = true;
            state.rider = -1;
            state.position = pose.position;
            state.rotation = norm > .99f && norm < 1.01f ? rotation : Quaternion.identity;
            state.level = 0;
            state.workLevel = 0;
            state.slew = 0;
            Clear(state);
        }

        /// <summary>Removes the order fields (no refund).</summary>
        public static void Clear(VehicleSnapshot state)
        {
            if (state == null) return;
            state.order = (int)VehicleOrderState.None;
            state.orderSeconds = 0;
            state.orderPaid = 0;
            state.orderAtBase = false;
            state.orderWorkshop = 0;
            state.orderTotal = 0;
            state.orderPlaced = false;
            state.orderPosition = Vector3.zero;
            state.orderRotation = default;
        }

        /// <summary>
        /// Save and network validation of the order fields of one vehicle entry: a known state (0 … <see cref="VehicleOrderState.Queued"/>),
        /// no order fields without an order, a non-negative workshop id, a total of at most <see cref="MaxTotalSeconds"/>,
        /// remaining seconds within the total (at least the older <see cref="MaxSeconds"/>), a valid pose when placed.
        /// </summary>
        public static void Validate(VehicleSnapshot state)
        {
            if (state == null) return;
            if (state.order < (int)VehicleOrderState.None || state.order > (int)VehicleOrderState.Queued)
                throw new InvalidDataException("Ungültiger Fertigungsauftrag.");
            if (state.orderWorkshop < 0 || !(state.orderTotal >= 0 && state.orderTotal <= MaxTotalSeconds))
                throw new InvalidDataException("Ungültiger Fertigungsauftrag.");
            // A missing rotation arrives as (0, 0, 0, 0): never a valid pose, so such an order counts as not placed.
            if (state.orderPlaced && !Core.MinerSnapshot.ValidPose(state.orderPosition, state.orderRotation))
                throw new InvalidDataException("Ungültiger Montageplatz.");
            if (state.order == (int)VehicleOrderState.None)
            {
                if (state.orderPaid != 0 || state.orderSeconds != 0 || state.orderAtBase || state.orderWorkshop != 0 ||
                    state.orderTotal != 0 || state.orderPlaced)
                    throw new InvalidDataException("Ungültiger Fertigungsauftrag.");
                return;
            }
            if (state.owned || state.orderPaid < 0 ||
                !(state.orderSeconds >= 0 && state.orderSeconds <= Math.Max(state.orderTotal, MaxSeconds)))
                throw new InvalidDataException("Ungültiger Fertigungsauftrag.");
        }
    }
}
