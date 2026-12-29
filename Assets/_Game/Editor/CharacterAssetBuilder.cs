using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetHarvest.Art;
using PlanetHarvest.Characters;
using PlanetHarvest.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Builds everything the playable miners need from the imported models (Art/Models/Characters/CH_Player_*.fbx):
    /// the materials (MAT_CharacterVisor/Pack/Glass, MAT_CharacterSuit_&lt;Name&gt; with the baked textures; lamps use FieldGlow), one animator controller
    /// (clips of the orange miner) with an override per character and an upper-body mask, the prefabs
    /// PF_PlayerCharacter_&lt;Name&gt; and PF_CharacterPreview, the CharacterDefinition assets and the CharacterCatalog,
    /// linked into the ModelLibrary. Safe to run again: existing assets are updated in place (their GUIDs stay).
    /// </summary>
    public static class CharacterAssetBuilder
    {
        public static readonly string[] Names = { "Orange", "Blue", "Yellow", "Green", "Red" };
        private static readonly string[] Keys = { "orange", "blue", "yellow", "green", "red" };
        private static readonly Color[] Suits =
        {
            new Color32(238, 120, 31, 255), new Color32(125, 165, 200, 255), new Color32(242, 174, 28, 255), new Color32(134, 153, 84, 255),
            new Color32(194, 36, 42, 255)
        };

        private const string MaterialFolder = "Assets/_Game/Art/Materials/Characters";
        private const string AnimationFolder = "Assets/_Game/Art/Animations/Characters";
        private const string PrefabFolder = "Assets/_Game/Prefabs/Characters";
        private const string DataFolder = "Assets/_Game/ScriptableObjects/Characters";
        private const string LibraryPath = "Assets/_Game/ScriptableObjects/ModelLibrary.asset";

        /// <summary>Clips of the locomotion blend and their direction (right, ahead); each sits at its own ground speed.</summary>
        private static readonly (string clip, float x, float y)[] Locomotion =
        {
            ("Idle", 0, 0), ("Stroll", 0, 1), ("Walk", 0, 1), ("Run", 0, 1), ("WalkBack", 0, -1), ("StrafeLeft", -1, 0), ("StrafeRight", 1, 0)
        };
        private static readonly string[] OtherClips =
            { "JumpUp", "Fall", "Land", "Cheer", "Swim", "SwimTread", "Ride", "Hold", "Drill", "Climb", "ClimbHang" };
        /// <summary>Upper-body triggers, in the order of <c>Characters.Gesture</c>.</summary>
        private static readonly string[] Gestures = { "Switch", "Interact", "Deliver", "Wave", "Clap", "Point", "Shrug", "HighFive" };
        /// <summary>Whole-body emote loops and their value of the parameter "Emote" (<c>Characters.Emote</c>).</summary>
        private static readonly (string clip, int emote)[] EmoteLoops = { ("Dance", 1), ("SitGround", 2), ("SitSeat", 3) };
        private static readonly string[] UpperBones =
            { "Chest", "Neck", "Head", "HelmetSocket", "Shoulder_", "UpperArm_", "LowerArm_", "Hand_", "Fingers_", "Thumb_", "ToolSocket" };

        [MenuItem("Planet Harvest/Charaktere/Assets erzeugen")]
        public static void BuildAll()
        {
            foreach (var folder in new[] { MaterialFolder, AnimationFolder, PrefabFolder, DataFolder }) Ensure(folder);
            var materials = Materials();
            var models = Names.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterModelImport.ModelFolder}/CH_Player_{n}.fbx")).ToArray();
            if (models.Any(m => !m)) throw new FileNotFoundException("Charaktermodelle fehlen (Tools/Blender/charaktere/build_characters.py).");
            // checked before the controller is taken apart: an old export without a clip changes nothing
            foreach (var model in models)
                foreach (var clip in Locomotion.Select(l => l.clip).Concat(OtherClips).Concat(Gestures).Concat(EmoteLoops.Select(e => e.clip)))
                    Clip(model, clip);
            var manifests = CharacterModelImport.All().ToDictionary(m => m.name);
            manifests.TryGetValue("CH_Player_" + Names[0], out var first);
            var mask = Mask(models[0]);
            var controller = Controller(models[0], mask, first);
            var definitions = new CharacterDefinition[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                RuntimeAnimatorController runtime = i == 0 ? controller : Override(controller, models[i], Names[i]);
                materials["PH_finish"] = Suit(Names[i]);
                var prefab = Prefab(Names[i], models[i], runtime, materials);
                var rect = manifests.TryGetValue("CH_Player_" + Names[i], out var manifest) && manifest.faceRect?.Length == 4
                    ? new Vector4(manifest.faceRect[0], manifest.faceRect[1], manifest.faceRect[2], manifest.faceRect[3])
                    : new Vector4(.15f, .12f, .85f, .92f);
                SetRig(prefab, rect, Gait(models[i], manifest), SoleRest(models[i]));
                definitions[i] = Definition(i, prefab, rect);
            }
            var catalog = LoadOrCreate<CharacterCatalog>($"{DataFolder}/CharacterCatalog.asset");
            catalog.Configure(definitions);
            EditorUtility.SetDirty(catalog);
            PreviewPrefab();
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(LibraryPath);
            if (library)
            {
                var so = new SerializedObject(library);
                so.FindProperty("characters").objectReferenceValue = catalog;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Charakter] Assets erzeugt: " + string.Join(", ", Names));
        }

        private static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Dictionary<string, Material> Materials()
        {
            var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/FieldGlow.mat");
            return new Dictionary<string, Material>
            {
                ["PH_glow_lamp"] = glow,
                ["PH_visor"] = MaterialAsset("MAT_CharacterVisor", CharacterRig.VisorShader, m => m.enableInstancing = false),
                ["PH_pack"] = MaterialAsset("MAT_CharacterPack", CharacterRig.PackShader, null),
                ["PH_glass"] = MaterialAsset("MAT_CharacterGlass", "Planet Harvest/Character Glass", null),
            };
        }

        /// <summary>The shell of one miner with its baked colour and relief (Tools/Blender/figur_neu/spiel.py).</summary>
        private static Material Suit(string name)
        {
            Texture2D Map(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{CharacterModelImport.TextureFolder}/TX_Character_{name}_{kind}.png")
                ?? throw new FileNotFoundException($"Textur TX_Character_{name}_{kind} fehlt (Tools/Blender/charaktere/build_characters.py).");
            Texture2D colour = Map("Color"), relief = Map("Normal");
            return MaterialAsset("MAT_CharacterSuit_" + name, "Planet Harvest/Character Suit", m =>
            {
                m.SetTexture("_BaseMap", colour);
                m.SetTexture("_BumpMap", relief);
            });
        }

        private static Material MaterialAsset(string name, string shaderName, System.Action<Material> setup)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find(shaderName) ?? throw new MissingReferenceException("Shader fehlt: " + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            setup?.Invoke(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static AvatarMask Mask(GameObject model)
        {
            string path = $"{AnimationFolder}/AM_UpperBody.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (!mask)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, path);
            }
            var transforms = model.GetComponentsInChildren<Transform>(true).Where(t => t != model.transform).ToArray();
            mask.transformCount = transforms.Length;
            for (int i = 0; i < transforms.Length; i++)
            {
                mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(transforms[i], model.transform));
                mask.SetTransformActive(i, UpperBones.Any(b => transforms[i].name.StartsWith(b, System.StringComparison.Ordinal)));
            }
            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static AnimationClip Clip(GameObject model, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(model)).OfType<AnimationClip>().FirstOrDefault(c => c.name == name)
            ?? throw new MissingReferenceException($"Clip {name} fehlt in {model.name}.");

        private static AnimatorController Controller(GameObject model, AvatarMask mask, CharacterModelImport.Manifest manifest)
        {
            string path = $"{AnimationFolder}/AC_PlayerCharacter.controller";
            // rebuilt from scratch each time (states are code-defined); the asset keeps its GUID
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path))
                if (sub && sub != controller && !(sub is AnimatorController)) Object.DestroyImmediate(sub, true);
            controller.layers = new AnimatorControllerLayer[0];
            controller.parameters = new AnimatorControllerParameter[0];
            controller.AddParameter("Forward", AnimatorControllerParameterType.Float);
            controller.AddParameter("Side", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = "Pace", type = AnimatorControllerParameterType.Float, defaultFloat = 1 });
            controller.AddParameter("Air", AnimatorControllerParameterType.Int);
            controller.AddParameter("Upper", AnimatorControllerParameterType.Int);
            controller.AddParameter("Cheer", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Mode", AnimatorControllerParameterType.Int);
            controller.AddParameter("Emote", AnimatorControllerParameterType.Int);
            foreach (var trigger in Gestures) controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);

            // --- base layer
            var baseMachine = new AnimatorStateMachine { name = "Basis", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(baseMachine, controller);
            controller.AddLayer(new AnimatorControllerLayer { name = "Basis", stateMachine = baseMachine, defaultWeight = 1 });
            var tree = new BlendTree
            {
                name = "Fortbewegung", blendType = BlendTreeType.FreeformDirectional2D, blendParameter = "Side", blendParameterY = "Forward",
                useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            // in m/s; GaitBlend maps the real speed to a point of this tree and to the playback factor "Pace"
            foreach (var (clip, x, y) in Locomotion)
                tree.AddChild(Clip(model, clip), new Vector2(x, y) * CharacterModelImport.SpeedOf(manifest, clip));
            var locomotion = baseMachine.AddState("Fortbewegung");
            locomotion.motion = tree;
            locomotion.speedParameter = "Pace";
            locomotion.speedParameterActive = true;
            locomotion.writeDefaultValues = false;
            var jump = State(baseMachine, "JumpUp", model);
            var fall = State(baseMachine, "Fall", model);
            var land = State(baseMachine, "Land", model);
            var cheer = State(baseMachine, "Cheer", model);
            baseMachine.defaultState = locomotion;
            Transition(locomotion, jump, .06f, ("Air", AnimatorConditionMode.Equals, 1));
            Transition(locomotion, fall, .15f, ("Air", AnimatorConditionMode.Equals, 2));
            Transition(jump, fall, .2f, ("Air", AnimatorConditionMode.Equals, 2));
            Transition(jump, land, .08f, ("Air", AnimatorConditionMode.Equals, 0));
            Transition(fall, land, .06f, ("Air", AnimatorConditionMode.Equals, 0));
            Transition(fall, jump, .1f, ("Air", AnimatorConditionMode.Equals, 1));
            Transition(land, jump, .06f, ("Air", AnimatorConditionMode.Equals, 1));
            var back = land.AddTransition(locomotion);
            back.hasExitTime = true;
            back.exitTime = .7f;
            back.duration = .15f;
            Transition(locomotion, cheer, .2f, ("Cheer", AnimatorConditionMode.If, 0));
            Transition(cheer, locomotion, .25f, ("Cheer", AnimatorConditionMode.IfNot, 0));

            // swimming (strokes blend in with the forward speed, either way) and riding replace the ground states
            var swimTree = new BlendTree
            {
                name = "Schwimmen", blendType = BlendTreeType.Simple1D, blendParameter = "Forward", useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(swimTree, controller);
            swimTree.AddChild(Clip(model, "Swim"), -RadialPlayer.SwimSpeed);
            swimTree.AddChild(Clip(model, "SwimTread"), 0);
            swimTree.AddChild(Clip(model, "Swim"), RadialPlayer.SwimSpeed);
            var swim = baseMachine.AddState("Schwimmen");
            swim.motion = swimTree;
            swim.writeDefaultValues = false;
            var ride = State(baseMachine, "Ride", model);
            // climbing: hands and boots stay on the rock at the clip's own speed, the rig sets the pace (Characters/RockHold)
            var climb = State(baseMachine, "Climb", model);
            var hang = State(baseMachine, "ClimbHang", model);
            foreach (var state in new[] { climb, hang })
            {
                state.speedParameter = "Pace";
                state.speedParameterActive = true;
            }
            foreach (var (state, mode) in new[] { (swim, 1), (ride, 2), (climb, 3), (hang, 4) })
            {
                var enter = baseMachine.AddAnyStateTransition(state);
                enter.AddCondition(AnimatorConditionMode.Equals, mode, "Mode");
                enter.duration = .25f;
                enter.canTransitionToSelf = false;
                Transition(state, locomotion, .3f, ("Mode", AnimatorConditionMode.Equals, 0));
            }

            // held emotes (dance, sitting): like a mode, only on the ground; any move of the player sets the parameter back
            foreach (var (clip, value) in EmoteLoops)
            {
                var state = State(baseMachine, clip, model);
                var enter = baseMachine.AddAnyStateTransition(state);
                enter.AddCondition(AnimatorConditionMode.Equals, value, "Emote");
                enter.AddCondition(AnimatorConditionMode.Equals, 0, "Mode");
                enter.duration = .25f;
                enter.canTransitionToSelf = false;
                Transition(state, locomotion, .25f, ("Emote", AnimatorConditionMode.NotEqual, value));
            }

            // --- upper body layer (mask: chest, head, arms)
            var upperMachine = new AnimatorStateMachine { name = "Oberkoerper", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(upperMachine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = "Oberkoerper", stateMachine = upperMachine, defaultWeight = 1, avatarMask = mask, blendingMode = AnimatorLayerBlendingMode.Override
            });
            var empty = upperMachine.AddState("Leer");
            empty.writeDefaultValues = false;
            upperMachine.defaultState = empty;
            var hold = State(upperMachine, "Hold", model);
            var drill = State(upperMachine, "Drill", model);
            Transition(empty, hold, .2f, ("Upper", AnimatorConditionMode.Equals, 1));
            Transition(empty, drill, .12f, ("Upper", AnimatorConditionMode.Equals, 2));
            Transition(hold, drill, .1f, ("Upper", AnimatorConditionMode.Equals, 2));
            Transition(drill, hold, .15f, ("Upper", AnimatorConditionMode.Equals, 1));
            Transition(hold, empty, .25f, ("Upper", AnimatorConditionMode.Equals, 0));
            Transition(drill, empty, .25f, ("Upper", AnimatorConditionMode.Equals, 0));
            foreach (var gesture in Gestures)
            {
                var state = State(upperMachine, gesture, model);
                var any = upperMachine.AddAnyStateTransition(state);
                any.AddCondition(AnimatorConditionMode.If, 0, gesture);
                any.duration = .1f;
                any.canTransitionToSelf = false;
                var done = state.AddTransition(empty);
                done.hasExitTime = true;
                done.exitTime = .92f;
                done.duration = .08f;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorState State(AnimatorStateMachine machine, string clip, GameObject model)
        {
            var state = machine.AddState(clip);
            state.motion = Clip(model, clip);
            state.writeDefaultValues = false;
            return state;
        }

        private static void Transition(AnimatorState from, AnimatorState to, float duration, (string parameter, AnimatorConditionMode mode, float value) condition)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            t.AddCondition(condition.mode, condition.value, condition.parameter);
        }

        /// <summary>Same states, this character's own clips (bone lengths differ per build).</summary>
        private static AnimatorOverrideController Override(AnimatorController controller, GameObject model, string name)
        {
            string path = $"{AnimationFolder}/AOC_{name}.overrideController";
            var over = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (!over)
            {
                over = new AnimatorOverrideController(controller);
                AssetDatabase.CreateAsset(over, path);
            }
            over.runtimeAnimatorController = controller;
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            over.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++) pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, Clip(model, pairs[i].Key.name));
            over.ApplyOverrides(pairs);
            EditorUtility.SetDirty(over);
            return over;
        }

        private static GameObject Prefab(string name, GameObject model, RuntimeAnimatorController controller, Dictionary<string, Material> materials)
        {
            string path = $"{PrefabFolder}/PF_PlayerCharacter_{name}.prefab";
            var root = new GameObject("PF_PlayerCharacter_" + name);
            try
            {
                var figure = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                var animator = figure.GetComponent<Animator>() ?? figure.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                foreach (var renderer in figure.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string key = slots[i] ? slots[i].name : "PH_finish";
                        if (key.StartsWith("PH_glow")) key = "PH_glow_lamp";
                        slots[i] = materials.TryGetValue(key, out var m) ? m : materials["PH_finish"];
                    }
                    renderer.sharedMaterials = slots;
                }
                root.AddComponent<CharacterRig>();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Speeds from the manifest, lengths from the imported clips.</summary>
        private static GaitSet Gait(GameObject model, CharacterModelImport.Manifest manifest)
        {
            GaitClip Of(string clip) => new GaitClip(CharacterModelImport.SpeedOf(manifest, clip), Clip(model, clip).length);
            return new GaitSet
            {
                idle = Clip(model, "Idle").length, stroll = Of("Stroll"), walk = Of("Walk"), run = Of("Run"), back = Of("WalkBack"),
                strafe = Of("StrafeRight")
            };
        }

        /// <summary>
        /// Height of ankle and ball above the sole, from the bind pose (the transforms of an FBX may hold the first frame
        /// of a clip instead of the rest pose).
        /// </summary>
        private static Vector2 SoleRest(GameObject model)
        {
            var body = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.EndsWith("LOD0", System.StringComparison.Ordinal));
            float Height(string bone)
            {
                int index = System.Array.FindIndex(body.bones, b => b && b.name == bone);
                if (index < 0) throw new MissingReferenceException($"Knochen {bone} fehlt in {model.name}.");
                Vector3 rest = body.sharedMesh.bindposes[index].inverse.GetColumn(3);
                return model.transform.InverseTransformPoint(body.transform.TransformPoint(rest)).y;
            }
            return new Vector2(Height("Foot_L"), Height("Toe_L"));
        }

        private static void SetRig(GameObject prefab, Vector4 rect, GaitSet gait, Vector2 soleRest)
        {
            var so = new SerializedObject(prefab.GetComponent<CharacterRig>());
            so.FindProperty("faceRect").vector4Value = rect;
            so.FindProperty("soleRest").vector2Value = soleRest;
            var set = so.FindProperty("gait");
            set.FindPropertyRelative("idle").floatValue = gait.idle;
            foreach (var (name, clip) in new[]
                     { ("stroll", gait.stroll), ("walk", gait.walk), ("run", gait.run), ("back", gait.back), ("strafe", gait.strafe) })
            {
                var entry = set.FindPropertyRelative(name);
                entry.FindPropertyRelative("speed").floatValue = clip.speed;
                entry.FindPropertyRelative("seconds").floatValue = clip.seconds;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SavePrefabAsset(prefab);
        }

        private static CharacterDefinition Definition(int index, GameObject prefab, Vector4 rect)
        {
            var definition = LoadOrCreate<CharacterDefinition>($"{DataFolder}/CHR_{Names[index]}.asset");
            definition.Configure(Keys[index], prefab, Suits[index], rect);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        private static void PreviewPrefab()
        {
            string path = $"{PrefabFolder}/PF_CharacterPreview.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path)) return;
            var root = new GameObject("PF_CharacterPreview");
            try
            {
                root.AddComponent<CharacterPreview>();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
