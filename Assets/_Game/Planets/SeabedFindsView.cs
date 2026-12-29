using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// The landmarks of the sea floor in the scene (<see cref="SeabedFinds"/>): built when somebody comes near and switched
    /// off again far away, like the ruins (<see cref="CoastSettlements"/>), on the layer <see cref="PhysicsLayers.Structure"/>.
    /// They stand there from the start, a diver meets them under water. A model that has not been imported is left out.
    /// </summary>
    public sealed class SeabedFindsView : MonoBehaviour
    {
        private VoxelPlanet planet;
        private CoastModelSet models;
        private Material finish;
        private SeabedFinds.Place[] places = Array.Empty<SeabedFinds.Place>();
        private CoastSettlements.Footprint[] footprints = Array.Empty<CoastSettlements.Footprint>();
        private Transform[] instances = Array.Empty<Transform>();
        private readonly List<SeabedFinds.Place> standing = new List<SeabedFinds.Place>();
        private readonly List<Vector3> focus = new List<Vector3>();
        private float nextCheck;

        /// <summary>The landmarks that have a model: only those can be found.</summary>
        public IReadOnlyList<SeabedFinds.Place> Standing => standing;

        public void Build(VoxelPlanet moon, CoastModelSet models, Material finish)
        {
            planet = moon;
            this.models = models;
            this.finish = finish;
            transform.SetPositionAndRotation(moon.transform.position, moon.transform.rotation);
            places = SeabedFinds.Choose(moon.Earth, OreDistribution.ScatterKey(moon.WorldKey));
            instances = new Transform[places.Length];
            footprints = new CoastSettlements.Footprint[places.Length];
            string missing = null;
            for (int i = 0; i < places.Length; i++)
            {
                var pose = new BakedWorld.Structure { Model = places[i].Model, Position = places[i].Position, Rotation = places[i].Rotation, Scale = 1 };
                footprints[i] = new CoastSettlements.Footprint(i, pose, places[i].Spec);
                if (!models || !models.Find(places[i].Model)) missing = missing == null ? places[i].Model : missing + ", " + places[i].Model;
                else standing.Add(places[i]);
            }
            if (missing != null) Debug.LogWarning("Meeresfunde ohne Modell (Planet Harvest/Modelle/Küstenstädte importieren): " + missing);
        }

        /// <summary>
        /// Planet-local point on or next to a landmark: no plants or props there. Also without a model, so the plants do not
        /// depend on what is imported. Safe on worker threads.
        /// </summary>
        public bool IsReserved(Vector3 local) => CoastSettlements.IsReserved(footprints, local);

        /// <summary>Metres of bare ground round a landmark: kelp stands up to 15 m tall and would hide what the water uncovers.</summary>
        public const float Clearing = 6;

        /// <summary>Planet-local point inside the clearing of a landmark: no plants there. Depends on the world only.</summary>
        public bool KeepsPlantsOut(Vector3 local) => CoastSettlements.IsReserved(footprints, local, Clearing);

        private void Update()
        {
            if (!planet || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .5f;
            Refresh();
        }

        /// <summary>Builds and switches the landmarks by distance to the camera and the players now.</summary>
        public void Refresh()
        {
            focus.Clear();
            var view = Camera.main;
            if (view) focus.Add(transform.InverseTransformPoint(view.transform.position));
            foreach (var player in Player.RadialPlayer.Active) if (player) focus.Add(transform.InverseTransformPoint(player.transform.position));
            for (int i = 0; i < places.Length; i++)
            {
                float best = float.MaxValue;
                for (int k = 0; k < focus.Count; k++) best = Mathf.Min(best, (focus[k] - places[i].Position).magnitude);
                var instance = instances[i];
                bool shown = instance && instance.gameObject.activeSelf;
                bool active = best < CoastSettlements.ActiveDistance + (shown ? CoastSettlements.Hysteresis : 0);
                if (active == shown) continue;
                if (instance) instance.gameObject.SetActive(active);
                else if (active) Spawn(i);
            }
        }

        private void Spawn(int find)
        {
            var prefab = models ? models.Find(places[find].Model) : null;
            if (!prefab) return;
            var instance = ModelLibrary.Spawn(prefab, transform, finish, true);
            instance.localPosition = places[find].Position;
            instance.localRotation = places[find].Rotation;
            foreach (var part in instance.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = PhysicsLayers.Structure;
            instances[find] = instance;
        }
    }
}
