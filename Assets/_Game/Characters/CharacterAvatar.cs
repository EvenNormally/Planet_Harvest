using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// A visible miner (other players on the planet and in the lobby, the title show, the customisation preview): an
    /// empty root that callers place and orient, with the character prefab below it. Changing the character swaps only
    /// the child, so name tags, terrain focus and anything else parented to the root stay. Without a character catalog
    /// (models not built) the old alien crew figure is used.
    /// </summary>
    public sealed class CharacterAvatar : MonoBehaviour
    {
        /// <summary>The player's capsule centre lies this far above the feet (RadialPlayer: height 2.2).</summary>
        public const float CentreHeight = 1.1f;

        private ModelLibrary library;
        private Material toolFinish;
        private bool centred;
        private int character = -1;
        private int tool = -1;
        private Transform fallback;

        public CharacterRig Rig { get; private set; }
        public CharacterLook Look { get; private set; }
        public int Character => character;

        /// <summary>
        /// Creates an avatar. <paramref name="centred"/>: the root is the player's capsule centre (network avatars);
        /// otherwise the root is at the feet (previews, title show).
        /// </summary>
        public static CharacterAvatar Create(string name, ModelLibrary models, CharacterLook look, Material toolFinish,
            Transform parent = null, bool centred = true)
        {
            var root = new GameObject(name);
            if (parent) root.transform.SetParent(parent, false);
            var avatar = root.AddComponent<CharacterAvatar>();
            avatar.library = models;
            avatar.toolFinish = toolFinish;
            avatar.centred = centred;
            avatar.Apply(look ?? CharacterLook.Default());
            return avatar;
        }

        /// <summary>Shows a look; rebuilds the figure only when the character changed.</summary>
        public void Apply(CharacterLook look)
        {
            if (look == null) return;
            Look = look.Clone();
            if (look.Character != character || !Rig && !fallback) Build(look.Character);
            if (Rig) Rig.SetFace(Look.Face);
        }

        private void Build(int index)
        {
            character = index;
            int heldTool = tool;
            tool = -1;
            if (Rig) Destroy(Rig.gameObject);
            if (fallback) Destroy(fallback.gameObject);
            Rig = null;
            fallback = null;
            var definition = library && library.Characters ? library.Characters.Get(index) : null;
            if (definition && definition.Prefab)
            {
                var figure = Instantiate(definition.Prefab, transform, false);
                figure.name = definition.Prefab.name;
                figure.transform.localPosition = centred ? Vector3.down * CentreHeight : Vector3.zero;
                Rig = figure.GetComponent<CharacterRig>();
                if (Rig) Rig.Configure(definition.FaceRect);
            }
            else
            {
                var old = CrewAvatar.Create("Figur", library, toolFinish ? toolFinish : FieldProps.Finish());
                old.SetParent(transform, false);
                if (!centred) old.localPosition = Vector3.up * CentreHeight;
                fallback = old;
            }
            if (heldTool >= 0) HoldTool(heldTool);
        }

        /// <summary>Hips of the clip "Ride" over the soles (0.5 m, char_anims.ride) less the pelvis under them.</summary>
        private const float RideHips = .46f;

        /// <summary>
        /// Riding a hover vehicle: the figure kneels on <paramref name="seat"/> (in the frame of this root) while the root stays
        /// the player's capsule, which carries the vehicle. Null: feet at the capsule's lower end again.
        /// </summary>
        public void SitOn(Vector3? seat)
        {
            if (!Rig) return;
            Vector3 feet = seat is { } at ? at + Vector3.down * RideHips : centred ? Vector3.down * CentreHeight : Vector3.zero;
            if (Rig.transform.localPosition != feet) Rig.transform.localPosition = feet;
        }

        /// <summary>Shows a tool in the hand (-1 = none); switching between two tools plays the switch gesture.</summary>
        public void HoldTool(int index)
        {
            if (index == tool) return;
            bool swap = tool >= 0 && index >= 0;
            tool = index;
            if (!Rig) return;
            Rig.HoldTool(index, library, toolFinish);
            if (swap) Rig.Play(Gesture.Switch);
        }
    }
}
