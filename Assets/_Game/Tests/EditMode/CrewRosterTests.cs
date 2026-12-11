using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Tests
{
    /// <summary>Crew of up to four: seats by id, return to the own seat, full crew, version 22 → 23 with the balance.</summary>
    public class CrewRosterTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void NewMembersTakeFreeSeatsUntilTheCrewIsFull()
        {
            var roster = new CrewRoster();
            Assert.IsTrue(roster.IsHeld(0) && roster.IsPresent(0), "the host holds seat 0");
            Assert.AreEqual(1, roster.Claim("111", "Ada", out var a));
            Assert.AreEqual(2, roster.Claim("222", "Bo", out var b));
            Assert.AreEqual(3, roster.Claim("333", "Cy", out var c));
            Assert.AreEqual(SeatClaim.Fresh, a);
            Assert.AreEqual(SeatClaim.Fresh, b);
            Assert.AreEqual(SeatClaim.Fresh, c);
            Assert.AreEqual(-1, roster.Claim("444", "Dee", out var full), "a fifth player gets no seat");
            Assert.AreEqual(SeatClaim.Full, full);
            Assert.AreEqual(3, roster.PresentGuests);
            Assert.AreEqual("Bo", roster.NameOf(2));
        }

        [Test]
        public void AReturningMemberGetsItsOwnSeatBack()
        {
            var roster = new CrewRoster();
            roster.Claim("111", "Ada", out _);
            roster.Claim("222", "Bo", out _);
            roster.Release(1);
            Assert.IsTrue(roster.IsHeld(1), "the seat keeps its state while Ada is away");
            Assert.IsFalse(roster.IsPresent(1));
            Assert.AreEqual(3, roster.Claim("333", "Cy", out var other), "a newcomer does not take Ada's seat");
            Assert.AreEqual(SeatClaim.Fresh, other);
            Assert.AreEqual(1, roster.Claim("111", "Ada", out var back));
            Assert.AreEqual(SeatClaim.Returning, back);
            Assert.AreEqual(-1, roster.Claim("222", "Bo", out _), "the same account twice gets no second seat");
        }

        [Test]
        public void AbsentMembersWithOtherIdsKeepTheirSeats()
        {
            var roster = new CrewRoster();
            roster.Restore(1, "111", "Ada");
            roster.Restore(2, "222", "Bo");
            roster.Restore(3, "333", "Cy");
            Assert.AreEqual(-1, roster.Claim("444", "Dee", out var claim), "all seats belong to absent members");
            Assert.AreEqual(SeatClaim.Full, claim);
            Assert.AreEqual(2, roster.Claim("222", null, out claim));
            Assert.AreEqual(SeatClaim.Returning, claim);
            Assert.AreEqual("Bo", roster.NameOf(2), "a return without name keeps the saved one");
        }

        [Test]
        public void ASeatWithoutIdGoesToTheFirstJoinerWithoutOwnSeat()
        {
            var roster = new CrewRoster();
            // A version 22 guest (no id) and a known member.
            roster.Restore(1, string.Empty, string.Empty);
            roster.Restore(2, "222", "Bo");
            Assert.AreEqual(2, roster.Claim("222", "Bo", out var own), "an own seat comes first");
            Assert.AreEqual(SeatClaim.Returning, own);
            Assert.AreEqual(1, roster.Claim("555", "Eve", out var inherited));
            Assert.AreEqual(SeatClaim.Inherited, inherited);
            Assert.AreEqual("555", roster.IdOf(1), "the seat belongs to Eve from now on");
            // LAN guests have no id: the same rule lets them rejoin their seat.
            var lan = new CrewRoster();
            Assert.AreEqual(1, lan.Claim(null, null, out _));
            lan.Release(1);
            Assert.AreEqual(1, lan.Claim(string.Empty, string.Empty, out var again));
            Assert.AreEqual(SeatClaim.Inherited, again);
        }

        [Test]
        public void VersionTwentyTwoGuestBecomesSeatOneAndStaysInTheBalance()
        {
            var program = TestFreight.Act1();
            var guest = new MinerSnapshot();
            guest.amounts[(int)MaterialId.Stone] = 7 * Unit;
            var host = new MinerSnapshot();
            host.amounts[(int)MaterialId.Stone] = 2 * Unit;
            var state = new ExpeditionSnapshot
            {
                version = 22, host = host, guest = guest,
                freight = new Progression.FreightSnapshot
                {
                    deliveredByMaterial = new long[HarvestInventory.MaterialSlots],
                    loadsByMaterial = new long[HarvestInventory.MaterialSlots]
                }
            };
            long before = state.Booked(MaterialId.Stone);
            state.Upgrade(program);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.IsNull(state.guest, "the old slot is empty after the migration");
            Assert.AreEqual(1, state.guests.Length);
            var seat = state.GuestAt(1);
            Assert.AreSame(guest, seat);
            Assert.AreEqual(string.Empty, seat.id, "no id: the first joiner without own seat carries on with it");
            Assert.AreEqual(0, state.host.seat);
            Assert.AreEqual(before, state.Booked(MaterialId.Stone), "the guest's backpack stays in the balance");
            Assert.AreEqual(9 * Unit, state.Booked(MaterialId.Stone));
        }

        [Test]
        public void AbsentMembersCountInTheBalance()
        {
            var state = new ExpeditionSnapshot { version = ExpeditionSnapshot.CurrentVersion, host = new MinerSnapshot() };
            var away = new MinerSnapshot { seat = 2, id = "222" };
            away.amounts[(int)MaterialId.Soil] = 5 * Unit;
            var here = new MinerSnapshot { seat = 1, id = "111", online = true };
            here.amounts[(int)MaterialId.Soil] = 3 * Unit;
            state.guests = new[] { here, away };
            Assert.AreEqual(8 * Unit, state.Booked(MaterialId.Soil));
            var extracted = new long[HarvestInventory.MaterialSlots];
            extracted[(int)MaterialId.Soil] = 8 * Unit;
            Assert.DoesNotThrow(() => state.ValidateBalance(TestFreight.Act1(), extracted));
        }
    }
}
