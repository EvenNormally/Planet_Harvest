using System.Collections.Generic;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Excavation sites in the running game: feeds <see cref="ExcavationSites"/> with the mined cells, finishes a site once
    /// it is dug free (host and solo decide, like the workshop grant), pays the reward and starts the animation. A guest
    /// only counts for its own display; list, reward and animation come from the host.
    /// </summary>
    public sealed partial class EarthMining
    {
        [SerializeField, Tooltip("Belohnungen der Grabungsstätten; leer = Vorgabewerte")] private ExcavationRewards excavationRewards;
        public ExcavationRewards DigRewards => excavationRewards ? excavationRewards : ExcavationRewards.Defaults;

        /// <summary>The buried ruins of this world; empty on worlds without any. Set once the landscape stands.</summary>
        public ExcavationSites Digs { get; private set; }
        /// <summary>Ruins in the scene: asleep, playing their animation, awake.</summary>
        public SiteStage DigStage { get; private set; }
        /// <summary>Reach (m) in which looking at a ruin or its earth names the site.</summary>
        public const float SiteLookReach = 24;
        /// <summary>Site the player looks at, −1 = none (a few times a second).</summary>
        public int AimedSite { get; private set; } = -1;
        /// <summary>Sites finished by this machine since the start (tests: exactly one reward per site).</summary>
        public int SitesPaid { get; private set; }

        private const float SiteCheckSeconds = .2f;
        private float nextSiteCheck;

        /// <summary>Called once after the landscape (and with it the cities) was built.</summary>
        private void PrepareSites()
        {
            DigStage = new GameObject("Grabungsstätten").AddComponent<SiteStage>();
            DigStage.transform.SetParent(planet.transform.parent, false);
            var stage = DigStage;
            var models = Elevator.Models ? Elevator.Models.Coast : null;
            Digs = new ExcavationSites(planet.Earth?.Baked?.Structures, planet.Data.IsOriginalSolid, planet.Data.IsRemoved,
                model => stage.MasonryOf(models, model));
            DigStage.Initialize(planet, landscape.Settlements, Digs);
            planet.CellMined += SiteCellMined;
            planet.CellRestored += SiteCellRestored;
        }

        private void ReleaseSites()
        {
            if (planet)
            {
                planet.CellMined -= SiteCellMined;
                planet.CellRestored -= SiteCellRestored;
            }
            if (DigStage) Destroy(DigStage.gameObject);
        }

        private void SiteCellMined(Vector3Int cell) => Digs.OnCell(cell, true);
        private void SiteCellRestored(Vector3Int cell) => Digs.OnCell(cell, false);

        /// <summary>Every frame: a slice of counting; the host finishes what is dug free. No allocation while nothing is finished.</summary>
        private void StepSites()
        {
            if (Digs == null || Digs.Count == 0) return;
            if (Time.unscaledTime >= nextSiteCheck)
            {
                nextSiteCheck = Time.unscaledTime + SiteCheckSeconds;
                bool onPlanet = Location == Station.CrewLocation.Planet;
                if (onPlanet) Digs.Approach(planet.transform.InverseTransformPoint(transform.position));
                AimedSite = onPlanet && Menu == FieldMenu.Closed ? LookForSite() : -1;
            }
            Digs.Step();
            if (Crew == null || Crew.IsGuest || Elevator == null || !Digs.TryNextCleared(out int site)) return;
            FinishSite(site);
        }

        /// <summary>The site whose masonry or earth the crosshair rests on; other things in between hide it.</summary>
        private int LookForSite()
        {
            int mask = PhysicsLayers.InteractionMask | (PhysicsLayers.Structure > 0 ? 1 << PhysicsLayers.Structure : 0);
            if (!Physics.Raycast(view.transform.position, view.transform.forward, out var hit, SiteLookReach, mask, QueryTriggerInteraction.Ignore)) return -1;
            int layer = hit.collider.gameObject.layer;
            if (layer != GroundLayer.Layer && layer != PhysicsLayers.Structure) return -1;
            // A little into the hit body: the face of the last cell at the edge still belongs to the site.
            return Digs.SiteAt(planet.transform.InverseTransformPoint(hit.point - hit.normal * .3f));
        }

        /// <summary>
        /// Host and solo: books a finished site exactly once. Credits for the site, and with the last site of a city its
        /// bonus and dynamite for every crew member. No material is given away (material balance).
        /// </summary>
        private void FinishSite(int site)
        {
            int volume = Digs.Volume(site);
            if (!Digs.MarkDone(site)) return;
            var rewards = DigRewards;
            int credits = rewards.ForSite(volume), city = Digs.CityCompletedBy(site);
            int cityCredits = city >= 0 ? rewards.CityCredits : 0, dynamite = city >= 0 ? rewards.CityDynamite : 0;
            Elevator.Freight.Refund(credits + cityCredits);
            if (dynamite > 0)
            {
                Equipment.Consumables.Give(ConsumableKind.Dynamite, dynamite);
                Crew.GiveConsumables(ConsumableKind.Dynamite, dynamite);
            }
            SitesPaid++;
            ShowFinishedSite(site, credits, city, cityCredits, dynamite);
            Crew.AnnounceSite(site, credits, city, cityCredits, dynamite);
        }

        /// <summary>Guest: the host finished a site; the list follows with the next update, the animation starts now.</summary>
        internal void SiteFinishedByHost(int site, int credits, int city, int cityCredits, int dynamite)
        {
            if (Digs == null || !Digs.IsSite(site)) return;
            Digs.MarkDone(site);
            ShowFinishedSite(site, Mathf.Max(0, credits), city, Mathf.Max(0, cityCredits), Mathf.Max(0, dynamite));
        }

        /// <summary>Animation, sound and message, on every machine once.</summary>
        private void ShowFinishedSite(int site, int credits, int city, int cityCredits, int dynamite)
        {
            DigStage.Play(site);
            Vector3 place = planet.transform.TransformPoint(Digs.PlaceOf(site));
            if (feedback) feedback.SiteFreed(Vector3.Distance(place, view.transform.position));
            // A celebration goes ahead of what waits (UI/Toaster), so the city is told first and shown after its last site.
            if (Digs.IsCity(city))
                celebrations.Enqueue(UI.Localization.Format("site.cityFreed", UI.SiteText.City(Digs.GroupName(city)), cityCredits, dynamite));
            celebrations.Enqueue(UI.Localization.Format("site.freed", UI.SiteText.Name(Digs, site), credits));
        }

        private readonly Queue<string> celebrations = new Queue<string>();

        /// <summary>The HUD takes the messages that deserve the bright plate; false when there is none.</summary>
        public bool TakeCelebration(out string message)
        {
            message = celebrations.Count > 0 ? celebrations.Dequeue() : null;
            return message != null;
        }

        /// <summary>
        /// Loading, joining or an update of the host: the finished sites. A full state counts the ground again; nothing is
        /// paid or played, the ruins stand in their end state at once.
        /// </summary>
        internal void RestoreExcavated(int[] done, bool full)
        {
            if (full) SettleFinds();
            if (Digs == null) return;
            Digs.Restore(done);
            if (full) Digs.Recount();
            if (DigStage) DigStage.Refresh();
        }
    }
}
