using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Landmarks of the sea floor in the running game: feeds <see cref="SeabedDiscovery"/> with the water lines and tells
    /// the crew what the falling water has uncovered. Every machine works it out from the synchronised water, so there is
    /// nothing to save or send, and nothing is paid.
    /// </summary>
    public sealed partial class EarthMining
    {
        /// <summary>The landmarks of this world; empty on worlds without any. Set once the landscape stands.</summary>
        public SeabedDiscovery Finds { get; private set; }
        /// <summary>Landmark the player looks at within <see cref="SiteLookReach"/>, −1 = none (a few times a second).</summary>
        public int AimedFind { get; private set; } = -1;

        private const float FindMargin = 1;
        private float nextFindCheck;
        private int seenWater = -1;

        private void PrepareFinds()
        {
            Finds = new SeabedDiscovery(landscape.Finds ? landscape.Finds.Standing : null);
            SettleFinds();
        }

        /// <summary>A loaded or joined state: what lies dry already is known without a message.</summary>
        private void SettleFinds()
        {
            if (Finds == null || landscape.Water == null) return;
            Finds.Settle(landscape.Water);
            seenWater = landscape.Water.Revision;
        }

        private void StepFinds()
        {
            if (Finds == null || Finds.Count == 0 || Time.unscaledTime < nextFindCheck) return;
            nextFindCheck = Time.unscaledTime + SiteCheckSeconds;
            AimedFind = Location == Station.CrewLocation.Planet && Menu == FieldMenu.Closed ? LookForFind() : -1;
            var water = landscape.Water;
            if (water == null || water.Revision == seenWater) return;
            seenWater = water.Revision;
            while (Finds.TryNext(water, out int find))
            {
                var place = Finds.PlaceOf(find);
                if (feedback) feedback.SiteFreed(Vector3.Distance(planet.transform.TransformPoint(place.Position), view.transform.position));
                celebrations.Enqueue(UI.Localization.Format("find.discovered", UI.FindText.Name(place.Model)));
            }
        }

        private int LookForFind()
        {
            if (PhysicsLayers.Structure <= 0) return -1;
            int mask = PhysicsLayers.InteractionMask | 1 << PhysicsLayers.Structure;
            if (!Physics.Raycast(view.transform.position, view.transform.forward, out var hit, SiteLookReach, mask, QueryTriggerInteraction.Ignore) ||
                hit.collider.gameObject.layer != PhysicsLayers.Structure) return -1;
            return Finds.At(planet.transform.InverseTransformPoint(hit.point), FindMargin);
        }
    }
}
