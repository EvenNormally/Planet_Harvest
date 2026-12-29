using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import rules for the playable miners (Tools/Blender/charaktere, manifest/CH_Player_&lt;Name&gt;.json): Z-up export like
    /// every kit model (axis conversion baked), generic rig with the avatar of the model itself, the clips of the manifest
    /// with their loop flags, and a LODGroup over Body_LOD0..2 on the model root. Materials are imported only to learn the
    /// slot names; <see cref="CharacterAssetBuilder"/> puts the game materials on the prefabs.
    /// </summary>
    public sealed class CharacterModelImport : AssetPostprocessor
    {
        public const string ModelFolder = "Assets/_Game/Art/Models/Characters";
        public const string TextureFolder = "Assets/_Game/Art/Textures/Characters";
        public const string ManifestFolder = "Tools/Blender/charaktere/manifest";
        /// <summary>Share of the screen height a level is shown down to (lodBias 1); below the last one the miner disappears.</summary>
        private static readonly float[] Heights = { .22f, .07f, .004f };

        [Serializable]
        public sealed class ClipEntry
        {
            public string name;
            public int frames;
            public bool loop;
            /// <summary>Ground speed at which the standing foot does not slide (m/s) and metres per cycle; 0 = no locomotion
            /// or an older manifest.</summary>
            public float speed, stride;
        }

        [Serializable]
        public sealed class Manifest
        {
            public string name;
            public string fbx;
            public float[] faceRect;
            public ClipEntry[] clips;
        }

        /// <summary>Clips that move over ground and their agreed speeds (KIT_READY.md), for manifests without the key.</summary>
        private static readonly (string clip, float speed)[] Speeds =
        {
            ("Stroll", 1.5f), ("Walk", 4), ("Run", 7), ("WalkBack", 3), ("StrafeLeft", 3.5f), ("StrafeRight", 3.5f)
        };

        /// <summary>Ground speed of a locomotion clip: manifest, else the agreed speed; 0 for every other clip.</summary>
        public static float SpeedOf(Manifest manifest, string clip)
        {
            var entry = manifest?.clips?.FirstOrDefault(c => c.name == clip);
            if (entry != null && entry.speed > 0) return entry.speed;
            foreach (var (name, speed) in Speeds) if (name == clip) return speed;
            return 0;
        }

        public static bool IsCharacterModel(string path) =>
            !string.IsNullOrEmpty(path) && path.Replace('\\', '/').StartsWith(ModelFolder + "/CH_Player_", StringComparison.Ordinal) &&
            path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        public static Manifest Find(string fbxPath)
        {
            string file = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", ManifestFolder,
                Path.GetFileNameWithoutExtension(fbxPath) + ".json");
            return File.Exists(file) ? JsonUtility.FromJson<Manifest>(File.ReadAllText(file)) : null;
        }

        public static IEnumerable<Manifest> All()
        {
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", ManifestFolder);
            if (!Directory.Exists(folder)) return Enumerable.Empty<Manifest>();
            return Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => JsonUtility.FromJson<Manifest>(File.ReadAllText(p))).Where(m => m != null && !string.IsNullOrEmpty(m.fbx));
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TextureFolder + "/", StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            bool relief = assetPath.EndsWith("_Normal.png", StringComparison.Ordinal);
            importer.textureType = relief ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !relief;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        private void OnPreprocessModel()
        {
            if (!IsCharacterModel(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;   // the relief is baked in this space
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.isReadable = false;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.skinWeights = ModelImporterSkinWeights.Standard;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            importer.resampleCurves = true;
        }

        private void OnPreprocessAnimation()
        {
            if (!IsCharacterModel(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            var manifest = Find(assetPath);
            var takes = importer.importedTakeInfos;
            if (takes == null || takes.Length == 0) return;
            var clips = new List<ModelImporterClipAnimation>();
            foreach (var take in takes)
            {
                // Blender names takes "<Rig>|<Action>" or after the NLA strip; the game uses the plain action name.
                string name = take.name.Contains("|") ? take.name.Substring(take.name.LastIndexOf('|') + 1) : take.name;
                var entry = manifest?.clips?.FirstOrDefault(c => c.name == name);
                clips.Add(new ModelImporterClipAnimation
                {
                    name = name, takeName = take.name,
                    firstFrame = take.startTime * take.sampleRate, lastFrame = take.stopTime * take.sampleRate,
                    loopTime = entry?.loop ?? SpeedOf(null, name) > 0, loopPose = false, lockRootRotation = true, lockRootHeightY = false,
                    keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true
                });
            }
            importer.clipAnimations = clips.ToArray();
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!IsCharacterModel(assetPath)) return;
            var levels = new Renderer[3];
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int lod = renderer.name.EndsWith("LOD2", StringComparison.Ordinal) ? 2 : renderer.name.EndsWith("LOD1", StringComparison.Ordinal) ? 1 : 0;
                levels[lod] = renderer;
                renderer.updateWhenOffscreen = false;
                renderer.skinnedMotionVectors = false;
                renderer.shadowCastingMode = lod == 0 ? ShadowCastingMode.On : lod == 1 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            if (levels.Any(l => !l)) return;
            var group = root.GetComponent<LODGroup>() ?? root.AddComponent<LODGroup>();
            group.SetLODs(new[]
            {
                new LOD(Heights[0], new[] { levels[0] }), new LOD(Heights[1], new[] { levels[1] }), new LOD(Heights[2], new[] { levels[2] })
            });
            group.RecalculateBounds();
        }
    }
}
