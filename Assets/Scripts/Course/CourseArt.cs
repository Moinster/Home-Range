using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>The look, kept apart from course data: swap the art here and every course changes.</summary>
    public class CourseArt : ScriptableObject
    {
        public Material terrain, flagPole, flag, sign, mat, matFrame, rubber, ball, ballClose, tracer, digits, cupMask, cup, grass, sky, clouds, rain, building, road, model, spray, water, seaSpray;
        public ComputeShader waves;
        public Mesh[] ballMeshes;               // the ball with its dimples: seen close, and from a little further away
        public GameObject[] trees;               // same order as treeKinds in course.json
        public GameObject tuft, tall;
        public Plant[] plants;                  // garden and wild plants that courses place by name
        [System.Serializable] public class Plant { public string name; public GameObject prefab; }
        public Look[] looks;                    // every model that trees and larger plants can have; Forest hands them out
        /// <summary>One model. x, z = the middle of its crown, r = how far the leaves reach from there, top and low = where they end and begin, all at size 1.</summary>
        [System.Serializable] public class Look { public string name; public GameObject prefab; public float x, z, r, top, low; }
        public Turf[] turf;                     // the pictures of every kind of grass
        [System.Serializable] public class Turf { public string name; public Texture2D albedo, normal; public Vector4 average; }
        public Full[] full;                     // the closest shape of every tree, as it is and with a fuller crown for Ultra
        [System.Serializable] public class Full { public GameObject part; public Mesh plain, dense; }
        public Sound[] sounds;                  // every sound of the game, with a few takes of each so that no two shots sound the same
        [System.Serializable] public class Sound { public string name; public AudioClip[] takes; }
    }
}
