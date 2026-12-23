using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The scene behind the title screen (ENTSCHEIDUNGEN.md #260): a small alien crew works a dig site beside the
    /// elevator. Two drill into the ground (sparks, chips, ore lumps that fly into their packs), one cuts a boulder with a
    /// beam, one carries ore round the site, a drone circles above, and the borrowed player camera swings slowly round
    /// it all. Everything is show: no voxel is mined, nothing is booked, nothing is saved, so the world under the title
    /// stays untouched. It runs on unscaled time because the title freezes a solo game.
    /// The ground is found by ray casts against the planet (the carrier's in every frame, everyone stands on their feet);
    /// until the terrain round the site is meshed the show waits
    /// (<see cref="Ready"/>), then builds once. Radial throughout: "up" is always away from the planet centre.
    /// </summary>
    [DefaultExecutionOrder(210)]
    public sealed class TitleShow : MonoBehaviour
    {
        /// <summary>Distance of the dig site from the spawn, away from the elevator (metres).</summary>
        public const float SiteDistance = 10;
        /// <summary>Seconds after which the show builds with whatever ground it finds.</summary>
        public const float BuildPatience = 3;
        private const float CameraRadius = 11, CameraSwing = 58, CarrierRadius = 6.2f, DroneRadius = 3.6f;
        private const int ArcSamples = 25, PathSamples = 40, LumpsPerDriller = 2;
        private const float LumpSeconds = 3.4f;
        /// <summary>Metres per second of the carrier, the ground speed of the clip "Stroll".</summary>
        public const float CarrierSpeed = 1.5f;

        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly int DigState = Animator.StringToHash("Rig|Dig");
        private static readonly int WalkState = Animator.StringToHash("Rig|Walk");
        private static readonly int IdleState = Animator.StringToHash("Rig|Idle");
        private static readonly int CheerState = Animator.StringToHash("Rig|Cheer");
        private static readonly Color[] OreColours =
        {
            new Color(.93f, .52f, .2f), new Color(.36f, .86f, .95f), new Color(.9f, .42f, .82f), new Color(.95f, .8f, .28f)
        };
        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private static readonly Vector3 ToolRest = new Vector3(.24f, -.1f, .5f);

        private EarthMining mining;
        private VoxelPlanet planet;
        private float started, builtAt;

        // Borrowed camera.
        private Camera view;
        private Vector3 viewLocalPosition;
        private Quaternion viewLocalRotation;

        // Site frame (world space): centre of the planet, site point on the ground and its tangent frame.
        private Vector3 centre, site, up, forward, side;
        private readonly float[] arcFloor = new float[ArcSamples];

        private Material suit, glow, beamFinish, lumpFinish;
        private Mesh lumpMesh, streakMesh;

        private struct Driller
        {
            public Transform Body, Tool, Lump0, Lump1;
            public Animator Motion;
            public Characters.CharacterRig Rig;
            public long[] Load;
            public Vector3 Work, Pack;
            public float Offset;
            public int Cheered;
        }

        private Driller[] drillers = new Driller[0];
        private Transform beam, beamTip, laserBody;
        private Vector3 beamFrom, beamTo;
        private Transform carrier, drone;
        private Characters.CharacterRig carrierRig;
        /// <summary>Distance of the ground under the carrier from the planet centre (kept where a ray finds none).</summary>
        private float carrierFloor;

        /// <summary>The scene is built and the camera is on it.</summary>
        public bool Ready { get; private set; }
        /// <summary>Aliens at work (0 while waiting for the terrain).</summary>
        public int Actors { get; private set; }

        /// <summary>The miner that carries ore round the site; null without the character models or without ground.</summary>
        public Characters.CharacterRig Carrier => carrierRig;

        public static TitleShow Begin(EarthMining owner)
        {
            var show = new GameObject("Titelszene").AddComponent<TitleShow>();
            show.mining = owner;
            show.started = Time.unscaledTime;
            return show;
        }

        /// <summary>Gives the camera back and removes the scene.</summary>
        public void End()
        {
            RestoreCamera();
            if (this) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            RestoreCamera();
            if (suit) Destroy(suit);
            if (glow) Destroy(glow);
            if (beamFinish) Destroy(beamFinish);
            if (lumpFinish) Destroy(lumpFinish);
            if (lumpMesh) Destroy(lumpMesh);
            if (streakMesh) Destroy(streakMesh);
        }

        private void LateUpdate()
        {
            if (!mining) return;
            float now = Time.unscaledTime;
            if (!Ready)
            {
                if (!TryBuild(now - started >= BuildPatience)) return;
                Ready = true;
                builtAt = now;
            }
            float t = now - builtAt;
            PoseDrillers(t);
            PoseLaser(t);
            PoseCarrier(t);
            PoseDrone(t);
            PoseCamera(t);
        }

        // ------------------------------------------------------------------ building

        /// <summary>Nearest point of the planet's terrain on the radial line through <paramref name="near"/>.</summary>
        private bool Ground(Vector3 near, out Vector3 point)
        {
            Vector3 radial = (near - centre).normalized;
            int count = Physics.RaycastNonAlloc(near + radial * 40, -radial, Hits, 90, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            point = near;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance >= nearest || Hits[i].collider.GetComponentInParent<VoxelPlanet>() != planet) continue;
                nearest = Hits[i].distance;
                point = Hits[i].point;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        private Vector3 Polar(float degrees, float radius)
        {
            float a = degrees * Mathf.Deg2Rad;
            return site + (forward * Mathf.Cos(a) + side * Mathf.Sin(a)) * radius;
        }

        /// <summary>
        /// Builds the scene once the ground is there. Returns false to try again next frame; with
        /// <paramref name="anyway"/> it builds with the spots that have ground (or just takes the camera).
        /// </summary>
        private bool TryBuild(bool anyway)
        {
            planet = mining.Planet;
            view = mining.View;
            if (!planet || !view) return false;
            centre = planet.transform.position;
            // The spawn sets the rigidbody; while the title freezes time no physics step has moved the transform yet.
            var body = mining.GetComponent<Rigidbody>();
            Vector3 home = body ? body.position : mining.transform.position;
            Vector3 homeUp = (home - centre).normalized;
            Vector3 away = mining.Elevator ? Vector3.ProjectOnPlane(home - mining.Elevator.transform.position, homeUp) : Vector3.zero;
            if (away.sqrMagnitude < .25f) away = Vector3.ProjectOnPlane(planet.transform.right, homeUp);
            if (away.sqrMagnitude < .01f) away = Vector3.ProjectOnPlane(planet.transform.forward, homeUp);
            away.Normalize();
            Physics.SyncTransforms();
            if (!Ground(home, out var homeGround) && !anyway) return false;
            bool siteFound = Ground(home + away * SiteDistance, out site);
            if (!siteFound && !anyway) return false;
            if (!siteFound) site = homeGround + away * SiteDistance;
            up = (site - centre).normalized;
            forward = Vector3.ProjectOnPlane(away, up).normalized;
            side = Vector3.Cross(up, forward);

            // Every spot needs ground before the scene builds (unless patience ran out).
            var work0 = Polar(-38, 2.3f);
            var work1 = Polar(155, 2.9f);
            var laserStand = Polar(96, 4.6f);
            var boulderSpot = Polar(48, 1.5f);
            bool g0 = Ground(work0, out work0), g1 = Ground(work1, out work1);
            bool g2 = Ground(laserStand, out laserStand), g3 = Ground(boulderSpot, out boulderSpot);
            bool hasPath = true;
            for (int i = 0; i < PathSamples && hasPath; i++) hasPath = Ground(Polar(i * 360f / PathSamples, CarrierRadius), out _);
            if (!anyway && !(g0 && g1 && g2 && g3 && hasPath)) return false;

            float siteRadius = (site - centre).magnitude;
            for (int i = 0; i < ArcSamples; i++)
            {
                float angle = Mathf.Lerp(-CameraSwing, CameraSwing, i / (ArcSamples - 1f));
                arcFloor[i] = Ground(Polar(angle, CameraRadius), out var floor) ? (floor - centre).magnitude : siteRadius;
            }

            var models = mining.Elevator ? mining.Elevator.Models : null;
            suit = FieldProps.Finish();
            glow = FieldProps.Finish();
            glow.SetFloat(GlowId, 2.4f);
            lumpFinish = FieldProps.Finish();
            lumpFinish.SetFloat(GlowId, .8f);
            beamFinish = FieldProps.Finish();
            beamFinish.SetFloat(GlowId, 4.5f);
            lumpMesh = Octahedron("Titel · Brocken", new Vector3(1, .82f, 1));
            streakMesh = Octahedron("Titel · Funke", new Vector3(.3f, .3f, 2.4f));

            var crew = new System.Collections.Generic.List<Driller>(2);
            if (g0) crew.Add(BuildDriller(models, work0, -16, 0, 0));
            if (g1) crew.Add(BuildDriller(models, work1, 22, 1.7f, 1));
            drillers = crew.ToArray();
            if (g2 && g3) BuildLaser(models, laserStand, boulderSpot);
            if (hasPath) BuildCarrier(models);
            BuildDrone(models);
            Actors = drillers.Length + (laserBody ? 1 : 0) + (carrier ? 1 : 0);

            viewLocalPosition = view.transform.localPosition;
            viewLocalRotation = view.transform.localRotation;
            return true;
        }

        private Transform Alien(ModelLibrary models, string name, Vector3 ground, Vector3 facing, int state, out Animator motion)
            => Alien(models, name, ground, facing, state, -1, out motion, out _);

        /// <summary>
        /// A miner of the show. With the playable characters built (<paramref name="character"/> ≥ 0), that character with
        /// its own face and animations; otherwise the alien crew figure with <paramref name="state"/>.
        /// </summary>
        private Transform Alien(ModelLibrary models, string name, Vector3 ground, Vector3 facing, int state, int character,
            out Animator motion, out Characters.CharacterRig rig)
        {
            Vector3 radial = (ground - centre).normalized;
            Vector3 look = Vector3.ProjectOnPlane(facing, radial);
            if (look.sqrMagnitude < 1e-4f) look = Vector3.ProjectOnPlane(forward, radial);
            var pose = Quaternion.LookRotation(look.normalized, radial);
            rig = null;
            motion = null;
            if (character >= 0 && models && models.Characters)
            {
                var avatar = Characters.CharacterAvatar.Create(name, models, Characters.CharacterLook.Default(character), suit, transform);
                avatar.transform.SetPositionAndRotation(ground + radial * Characters.CharacterAvatar.CentreHeight, pose);
                rig = avatar.Rig;
                if (rig && rig.Animator)
                {
                    motion = rig.Animator;
                    motion.updateMode = AnimatorUpdateMode.UnscaledTime;
                    motion.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    motion.Update(Random.value * 2);
                    rig.PlantFeet(true, true);
                    return avatar.transform;
                }
                Destroy(avatar.gameObject);
                rig = null;
            }
            var body = CrewAvatar.Create(name, models, suit);
            body.SetParent(transform, true);
            body.SetPositionAndRotation(ground + radial * Characters.CharacterAvatar.CentreHeight, pose);
            if (models && models.CrewController)
            {
                motion = body.GetComponentInChildren<Animator>();
                if (!motion) motion = body.gameObject.AddComponent<Animator>();
                motion.runtimeAnimatorController = models.CrewController;
                motion.updateMode = AnimatorUpdateMode.UnscaledTime;
                motion.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                motion.applyRootMotion = false;
                motion.Play(state, 0, Random.value);
            }
            return body;
        }

        private Driller BuildDriller(ModelLibrary models, Vector3 work, float turn, float offset, int colour)
        {
            // The alien stands behind its work spot as seen from the camera side, so it faces the camera.
            Vector3 radial = (work - centre).normalized;
            Vector3 back = Quaternion.AngleAxis(turn, radial) * -forward;
            Vector3 stand = Ground(work + back * .95f, out var found) ? found : work + back * .95f;
            // The effects start above the grass.
            var driller = new Driller { Work = work + radial * .4f, Offset = offset };
            driller.Body = Alien(models, "Titel · Bohrer", stand, work - stand, DigState, colour == 0 ? 0 : 1, out driller.Motion, out driller.Rig);
            if (driller.Rig)
            {
                driller.Rig.HoldTool((int)MiningTool.Drill, models, suit);
                driller.Rig.SetUpper(Characters.UpperAction.Drill);
                driller.Load = new long[HarvestInventory.MaterialSlots];
            }
            else if (models)
            {
                // The hand drill points down at the work spot; it shakes while it bites (PoseDrillers).
                var holder = new GameObject("Titel · Handbohrer").transform;
                holder.SetParent(driller.Body, false);
                holder.localPosition = ToolRest;
                holder.localRotation = Quaternion.Euler(58, 0, 0);
                if (models.Spawn(GameModel.HandDrill, holder, suit)) driller.Tool = holder;
                else Destroy(holder.gameObject);
            }
            driller.Pack = driller.Body.position + driller.Body.up * .35f - driller.Body.forward * .38f;
            Sparks("Funken", driller.Work, radial, new Color(1f, .62f, .2f), 16, .9f, glow, streakMesh, .09f);
            Sparks("Splitter", driller.Work, radial, new Color(.52f, .46f, .42f), 7, 1.3f, suit, lumpMesh, .11f);
            driller.Lump0 = Lump(OreColours[colour % OreColours.Length]);
            driller.Lump1 = Lump(OreColours[(colour + 2) % OreColours.Length]);
            return driller;
        }

        private void BuildLaser(ModelLibrary models, Vector3 stand, Vector3 boulderSpot)
        {
            Vector3 radial = (boulderSpot - centre).normalized;
            var boulder = new GameObject("Titel · Fels").transform;
            boulder.SetParent(transform, false);
            boulder.SetPositionAndRotation(boulderSpot, Quaternion.LookRotation(Vector3.ProjectOnPlane(side, radial).normalized, radial));
            var rock = models ? ModelLibrary.Spawn(models.Prop(PropModel.Boulder), boulder, suit) : null;
            if (!rock) FieldProps.Part(boulder, "Fels", PrimitiveType.Sphere, Vector3.up * .45f, new Vector3(1.5f, 1.1f, 1.3f), new Color(.5f, .47f, .5f), suit);
            laserBody = Alien(models, "Titel · Laser", stand, boulderSpot - stand, IdleState, 2, out _, out var laserRig);
            if (laserRig)
            {
                laserRig.HoldTool((int)MiningTool.PlasmaDrill, models, suit);
                laserRig.SetUpper(Characters.UpperAction.Hold);
            }
            beamFrom = laserBody.position + laserBody.forward * .55f + laserBody.up * .12f;
            beamTo = boulderSpot + radial * .55f;
            beam = FieldProps.Part(transform, "Titel · Strahl", PrimitiveType.Cube, Vector3.zero, Vector3.one, new Color(.35f, .95f, 1f), beamFinish).transform;
            beam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beamTip = FieldProps.Part(transform, "Titel · Strahlpunkt", PrimitiveType.Sphere, Vector3.zero, Vector3.one * .3f, new Color(.7f, 1f, 1f), beamFinish).transform;
            beamTip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beamTip.position = beamTo;
            Sparks("Strahlfunken", beamTo, (beamFrom - beamTo).normalized + radial, new Color(.5f, .95f, 1f), 22, .7f, glow, streakMesh, .07f);
        }

        private void BuildCarrier(ModelLibrary models)
        {
            Ground(Polar(0, CarrierRadius), out var start);
            carrierFloor = (start - centre).magnitude;
            carrier = Alien(models, "Titel · Träger", start, side, WalkState, 3, out _, out carrierRig);
            if (carrierRig)
            {
                // a full pack of crystal and stone instead of a lump on the back
                var full = new long[HarvestInventory.MaterialSlots];
                full[(int)MaterialId.Stone] = 6;
                full[(int)MaterialId.CopperOre] = 4;
                full[(int)MaterialId.Crystal] = 2;
                carrierRig.SetPack(full, 12);
                carrierRig.SetMotionNow(CarrierSpeed, 0);
                return;
            }
            var load = Lump(OreColours[1]);
            load.SetParent(carrier, false);
            load.localPosition = new Vector3(0, .42f, -.42f);
            load.localScale = Vector3.one * .46f;
            load.gameObject.SetActive(true);
        }

        private void BuildDrone(ModelLibrary models)
        {
            if (!models) return;
            var holder = new GameObject("Titel · Drohne").transform;
            holder.SetParent(transform, false);
            if (models.Spawn(GameModel.TowDrone, holder, suit)) drone = holder;
            else Destroy(holder.gameObject);
        }

        private Transform Lump(Color colour)
        {
            var lump = new GameObject("Titel · Erzbrocken", typeof(MeshFilter), typeof(MeshRenderer));
            lump.transform.SetParent(transform, false);
            lump.GetComponent<MeshFilter>().sharedMesh = lumpMesh;
            var renderer = lump.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = lumpFinish;
            var props = new MaterialPropertyBlock();
            props.SetColor(TintId, colour);
            renderer.SetPropertyBlock(props);
            lump.SetActive(false);
            return lump.transform;
        }

        /// <summary>Looping mesh particles on unscaled time, thrown outwards and pulled back to the ground.</summary>
        private void Sparks(string name, Vector3 point, Vector3 direction, Color colour, float rate, float life, Material finish,
            Mesh mesh, float size)
        {
            var system = new GameObject("Titel · " + name).AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.transform.SetParent(transform, false);
            system.transform.SetPositionAndRotation(point, Quaternion.LookRotation(direction.normalized));
            var main = system.main;
            main.useUnscaledTime = true;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .5f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size * 1.3f);
            main.startRotation3D = true;
            main.startColor = colour;
            main.gravityModifier = 0;
            var emission = system.emission;
            emission.rateOverTime = rate;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38;
            shape.radius = .08f;
            // Radial gravity: the pull goes to the planet centre, never along world Y.
            Vector3 down = (centre - point).normalized * 9;
            var force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = down.x; force.y = down.y; force.z = down.z;
            var fade = system.sizeOverLifetime;
            fade.enabled = true;
            fade.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .15f));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.alignment = ParticleSystemRenderSpace.Velocity;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial = finish;
            system.Play();
        }

        private static Mesh Octahedron(string name, Vector3 scale)
        {
            var points = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] faces = { 0,2,4, 2,1,4, 1,3,4, 3,0,4, 2,0,5, 1,2,5, 3,1,5, 0,3,5 };
            var vertices = new Vector3[faces.Length];
            var colors = new Color32[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = Vector3.Scale(points[faces[i]], scale) * .5f;
                colors[i] = new Color32(255, 255, 255, 255);
                triangles[i] = i;
            }
            var mesh = new Mesh { name = name, vertices = vertices, colors32 = colors, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ posing (per frame, no allocations)

        private static float Smooth(float t) => t * t * (3 - 2 * t);

        private void PoseDrillers(float t)
        {
            for (int i = 0; i < drillers.Length; i++)
            {
                ref var driller = ref drillers[i];
                PoseLump(driller.Lump0, driller, t + driller.Offset);
                PoseLump(driller.Lump1, driller, t + driller.Offset + LumpSeconds * .5f);
                if (driller.Tool)
                    driller.Tool.localPosition = ToolRest + new Vector3(0, .012f * Mathf.Sin(t * 47 + i), .05f * Mathf.Sin(t * 8.5f + i * 2));
                // Every fourth lump is worth a cheer.
                int landed = Mathf.FloorToInt((t + driller.Offset) / LumpSeconds);
                if (!driller.Motion || landed == driller.Cheered) continue;
                driller.Cheered = landed;
                if (driller.Rig)
                {
                    // the pack fills lump by lump, then is emptied
                    int fill = Mathf.Max(0, landed) % 13;
                    driller.Load[(int)MaterialId.Stone] = fill - fill / 3;
                    driller.Load[(int)(i == 0 ? MaterialId.IronOre : MaterialId.CopperOre)] = fill / 3;
                    driller.Rig.SetPack(driller.Load, 12);
                    bool cheer = landed % 4 == 3;
                    driller.Rig.SetCheer(cheer);
                    driller.Rig.SetUpper(cheer ? Characters.UpperAction.None : Characters.UpperAction.Drill);
                    continue;
                }
                if (landed % 4 == 3) driller.Motion.CrossFadeInFixedTime(CheerState, .25f);
                else if (landed % 4 == 0) driller.Motion.CrossFadeInFixedTime(DigState, .25f);
            }
        }

        /// <summary>An ore lump: pops out of the ground, arcs into the driller's pack and shrinks away.</summary>
        private void PoseLump(Transform lump, in Driller driller, float time)
        {
            float u = Mathf.Repeat(time, LumpSeconds) / LumpSeconds;
            bool shown = u < .62f;
            if (lump.gameObject.activeSelf != shown) lump.gameObject.SetActive(shown);
            if (!shown) return;
            float flight = Smooth(Mathf.InverseLerp(.12f, .56f, u));
            Vector3 radial = (driller.Work - centre).normalized;
            lump.position = Vector3.LerpUnclamped(driller.Work, driller.Pack, flight) + radial * (Mathf.Sin(flight * Mathf.PI) * 1.5f + .12f);
            float grow = Mathf.Min(1, u / .1f), shrink = 1 - Mathf.InverseLerp(.5f, .62f, u);
            lump.localScale = Vector3.one * (.3f * grow * shrink);
            lump.rotation = Quaternion.AngleAxis(time * 190, radial) * Quaternion.AngleAxis(time * 130, side);
        }

        private void PoseLaser(float t)
        {
            if (!beam) return;
            // The beam cuts in bursts and flickers while it burns.
            bool burning = Mathf.Repeat(t, 5.2f) < 3.9f;
            if (beam.gameObject.activeSelf != burning)
            {
                beam.gameObject.SetActive(burning);
                beamTip.gameObject.SetActive(burning);
            }
            if (!burning) return;
            float width = .05f + .018f * Mathf.Sin(t * 43) + .012f * Mathf.Sin(t * 17.3f);
            Vector3 line = beamTo - beamFrom;
            beam.SetPositionAndRotation(beamFrom + line * .5f, Quaternion.LookRotation(line));
            beam.localScale = new Vector3(width, width, line.magnitude);
            beamTip.localScale = Vector3.one * (.24f + .1f * Mathf.Sin(t * 31));
        }

        private void PoseCarrier(float t)
        {
            if (!carrier) return;
            // Round the site, on the real ground of every frame.
            float a = t * CarrierSpeed / CarrierRadius;
            Vector3 spot = Polar(a * Mathf.Rad2Deg, CarrierRadius);
            if (Ground(spot, out var ground)) carrierFloor = (ground - centre).magnitude;
            Vector3 radial = (spot - centre).normalized;
            Vector3 heading = Vector3.ProjectOnPlane(side * Mathf.Cos(a) - forward * Mathf.Sin(a), radial);
            carrier.SetPositionAndRotation(centre + radial * (carrierFloor + Characters.CharacterAvatar.CentreHeight),
                Quaternion.LookRotation(heading.normalized, radial));
        }

        private void PoseDrone(float t)
        {
            if (!drone) return;
            float a = t * .42f;
            // Circles behind the crew (seen from the camera side), clear of the camera's own arc.
            Vector3 spot = site - forward * 3.5f + (forward * Mathf.Cos(a) + side * Mathf.Sin(a)) * DroneRadius;
            Vector3 radial = (spot - centre).normalized;
            Vector3 heading = Vector3.ProjectOnPlane(-forward * Mathf.Sin(a) + side * Mathf.Cos(a), radial).normalized;
            drone.SetPositionAndRotation(spot + radial * (5.2f + .35f * Mathf.Sin(t * 1.7f)),
                Quaternion.LookRotation(heading, radial) * Quaternion.Euler(0, 0, -14));
        }

        private void PoseCamera(float t)
        {
            if (!view) return;
            // A slow pendulum on the side away from the elevator, so the tower stands behind the crew.
            float swing = Mathf.Sin(t * .075f + .6f);
            float angle = swing * CameraSwing;
            Vector3 spot = Polar(angle, CameraRadius + .9f * Mathf.Sin(t * .11f));
            Vector3 radial = (spot - centre).normalized;
            float sample = (swing * .5f + .5f) * (ArcSamples - 1);
            int index = Mathf.Min((int)sample, ArcSamples - 2);
            float floor = Mathf.Lerp(arcFloor[index], arcFloor[index + 1], sample - index);
            float height = Mathf.Max(floor + 1.9f, (site - centre).magnitude + 3.3f + .5f * Mathf.Sin(t * .13f));
            Vector3 eye = centre + radial * height;
            // The crew sits right of the middle: the menu column covers the left third of the picture.
            var look = Quaternion.LookRotation(site + up * .9f - eye, radial) * Quaternion.Euler(0, -19, 0);
            view.transform.SetPositionAndRotation(eye, look);
        }

        private void RestoreCamera()
        {
            if (!Ready || !view) { view = null; return; }
            view.transform.localPosition = viewLocalPosition;
            view.transform.localRotation = viewLocalRotation;
            view = null;
        }
    }
}
