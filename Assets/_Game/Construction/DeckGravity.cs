using PlanetHarvest.Logistics;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// Gravity on the planet for a walking body: radial, but over the decks of the constructions (<see cref="DeckField"/>) and
    /// over the platform of the cannon along the deck's own up (#567). The platform is 35 m wide: resting on the planet heart
    /// its rim would lean by 41° against a radial pull. Only the direction changes, never the strength.
    /// </summary>
    public sealed class DeckGravity : IGravityProvider
    {
        private readonly Transform planet;
        private readonly DeckField field;
        private readonly EarthElevator elevator;

        public DeckGravity(Transform planet, ModuleLedger modules, BuildSites sites, EarthElevator elevator)
        {
            this.planet = planet;
            this.elevator = elevator;
            field = new DeckField(modules, sites);
        }

        public Vector3 Up(Vector3 position)
        {
            Vector3 radial = RadialGravity.Up(position, planet.position);
            Vector3 pull = planet.TransformDirection(field.Pull(planet.InverseTransformPoint(position), out float total));
            var rig = elevator ? elevator.Rig : null;
            if (rig != null)
            {
                Vector3 local = elevator.transform.InverseTransformPoint(position);
                float aside = new Vector2(local.x, local.z).magnitude - elevator.PlatformRadius;
                if (rig.BalconyRadius > 0)
                    aside = Mathf.Min(aside, new Vector2(local.x - rig.BalconyCentre.x, local.z - rig.BalconyCentre.z).magnitude - rig.BalconyRadius);
                float platform = DeckField.Weight(Mathf.Max(0, aside), local.y - rig.DeckHeight);
                pull += elevator.transform.up * platform;
                total += platform;
            }
            return DeckField.Mix(radial, pull, total);
        }

        public Vector3 Acceleration(Vector3 position, float strength) =>
            // At the exact centre there is no direction to fall in, except on a deck.
            (position - planet.position).sqrMagnitude < 1e-6f ? Vector3.zero : -Up(position) * strength;

        public Vector3 FrameVelocity(Vector3 position) => Vector3.zero;

        public Quaternion FrameTurn => Quaternion.identity;
    }
}
