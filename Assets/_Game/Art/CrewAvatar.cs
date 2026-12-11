using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The alien crew avatar of another player (planet and lobby room): the imported model when the library has it,
    /// else a small primitive figure. Origin = the player's body centre, local up = the player's up.
    /// </summary>
    public static class CrewAvatar
    {
        public static Transform Create(string name, ModelLibrary models, Material suit)
        {
            var avatar = new GameObject(name).transform;
            if (models && models.Spawn(GameModel.AlienCrew, avatar, suit)) return avatar;
            Color green = new Color(.47f, .88f, .62f);
            FieldProps.Part(avatar, "Anzug", PrimitiveType.Capsule, Vector3.down * .18f, new Vector3(.62f, .67f, .58f), new Color(.98f, .6f, .16f), suit);
            FieldProps.Part(avatar, "Kopf", PrimitiveType.Sphere, Vector3.up * .66f, new Vector3(.8f, .74f, .68f), green, suit);
            FieldProps.Part(avatar, "Rucksack", PrimitiveType.Cube, new Vector3(0, 0, -.32f), new Vector3(.5f, .64f, .27f), new Color(.38f, .29f, .55f), suit);
            foreach (int side in new[] { -1, 1 })
                FieldProps.Part(avatar, "Auge", PrimitiveType.Sphere, new Vector3(side * .18f, .73f, .26f),
                    new Vector3(.16f, .22f, .12f), new Color(.11f, .14f, .20f), suit);
            return avatar;
        }
    }
}
