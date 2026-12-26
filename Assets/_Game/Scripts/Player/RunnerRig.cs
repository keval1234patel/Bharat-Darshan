using System;
using System.Collections.Generic;
using InfiniteRoad.Util;
using InfiniteRoad.World;
using UnityEngine;

namespace InfiniteRoad.Player
{
    // Every joint of the runner's skeleton
    public enum Joint
    {
        Pelvis, Spine, Chest, Neck, Head,
        ShoulderL, ShoulderR, ElbowL, ElbowR, WristL, WristR,
        HipL, HipR, KneeL, KneeR, AnkleL, AnkleR,
        Count // not a joint: the number of joints
    }

    // RunnerRig builds the runner character: an athletic 1.83 m runner in a running vest,
    // shorts and running shoes. The body is made from smooth, muscle-shaped parts attached
    // to a real joint hierarchy (pelvis > spine > chest > shoulders > elbows ...), so the
    // RunnerAnimator can animate it like a skeleton.
    // The character faces +Z (the running direction) and its feet touch y = 0.
    public class RunnerRig : MonoBehaviour
    {
        [Tooltip("Materials for skin, clothes and shoes.")]
        [SerializeField] private WorldTheme theme;

        // ---------- Body measurements (meters) ----------

        // Height of the ankle joint above the ground (includes the shoe sole)
        private const float AnkleHeight = 0.085f;

        // Shin length (knee to ankle)
        private const float ShinLength = 0.44f;

        // Thigh length (hip to knee)
        private const float ThighLength = 0.45f;

        // How far the hip joints sit below the pelvis centre
        private const float HipDrop = 0.06f;

        // Side distance of each hip joint from the middle
        private const float HipSpread = 0.095f;

        // Side distance of each shoulder joint from the middle
        private const float ShoulderSpread = 0.185f;

        // Upper arm and forearm lengths
        private const float UpperArmLength = 0.285f;
        private const float ForearmLength = 0.255f;

        // All joint transforms, indexed by the Joint enum
        private readonly Transform[] joints = new Transform[(int)Joint.Count];

        // Every mesh this rig created, so they can be freed when the runner is destroyed
        private readonly List<Mesh> createdMeshes = new List<Mesh>();

        // Height of the pelvis above the ground when standing straight
        public float PelvisHeight => AnkleHeight + ShinLength + ThighLength + HipDrop;

        // True once the body has been built
        public bool IsBuilt { get; private set; }

        // Gives the animator access to a joint
        public Transform GetJoint(Joint joint) => joints[(int)joint];

        // Awake runs when the object is created; build the body straight away
        private void Awake()
        {
            Build();
        }

        // Builds the skeleton and attaches the body parts
        public void Build()
        {
            if (IsBuilt) return;
            IsBuilt = true;

            // ---------- Skeleton ----------
            Transform pelvis = CreateJoint(Joint.Pelvis, transform, new Vector3(0f, PelvisHeight, 0f));
            Transform spine = CreateJoint(Joint.Spine, pelvis, new Vector3(0f, 0.08f, 0f));
            Transform chest = CreateJoint(Joint.Chest, spine, new Vector3(0f, 0.19f, 0f));
            Transform neck = CreateJoint(Joint.Neck, chest, new Vector3(0f, 0.25f, -0.01f));
            Transform head = CreateJoint(Joint.Head, neck, new Vector3(0f, 0.075f, 0.005f));

            Transform shoulderL = CreateJoint(Joint.ShoulderL, chest, new Vector3(-ShoulderSpread, 0.215f, -0.012f));
            Transform shoulderR = CreateJoint(Joint.ShoulderR, chest, new Vector3(ShoulderSpread, 0.215f, -0.012f));
            Transform elbowL = CreateJoint(Joint.ElbowL, shoulderL, new Vector3(0f, -UpperArmLength, 0f));
            Transform elbowR = CreateJoint(Joint.ElbowR, shoulderR, new Vector3(0f, -UpperArmLength, 0f));
            Transform wristL = CreateJoint(Joint.WristL, elbowL, new Vector3(0f, -ForearmLength, 0f));
            Transform wristR = CreateJoint(Joint.WristR, elbowR, new Vector3(0f, -ForearmLength, 0f));

            Transform hipL = CreateJoint(Joint.HipL, pelvis, new Vector3(-HipSpread, -HipDrop, 0f));
            Transform hipR = CreateJoint(Joint.HipR, pelvis, new Vector3(HipSpread, -HipDrop, 0f));
            Transform kneeL = CreateJoint(Joint.KneeL, hipL, new Vector3(0f, -ThighLength, 0f));
            Transform kneeR = CreateJoint(Joint.KneeR, hipR, new Vector3(0f, -ThighLength, 0f));
            Transform ankleL = CreateJoint(Joint.AnkleL, kneeL, new Vector3(0f, -ShinLength, 0f));
            Transform ankleR = CreateJoint(Joint.AnkleR, kneeR, new Vector3(0f, -ShinLength, 0f));

            // ---------- Torso ----------
            BuildTorso(pelvis, spine, chest);

            // ---------- Head and neck ----------
            BuildHead(neck, head);

            // ---------- Arms ----------
            BuildArm(shoulderL, elbowL, wristL, -1f);
            BuildArm(shoulderR, elbowR, wristR, 1f);

            // ---------- Legs ----------
            BuildLeg(hipL, kneeL, ankleL, -1f);
            BuildLeg(hipR, kneeR, ankleR, 1f);
        }

        // Hips (in shorts), stomach and chest (in a running vest)
        private void BuildTorso(Transform pelvis, Transform spine, Transform chest)
        {
            // Hips and seat, covered by the shorts. Slightly fuller at the back (glutes).
            AddPart("Hips", pelvis, theme.shorts, SweepMesh.Build("Hips", 0.27f,
                s => new Vector2(Key(s, 0f, 0.15f, 0.45f, 0.168f, 1f, 0.15f), Key(s, 0f, 0.11f, 0.4f, 0.122f, 1f, 0.105f)),
                1f, s => new Vector2(0f, Key(s, 0f, -0.01f, 0.35f, -0.018f, 1f, 0f)), null, new Vector3(0f, -0.15f, 0f),
                20, 22, -1f, 0.08f)); // flat top: it hides inside the stomach so there is no pinch

            // Stomach: narrow waist
            // Both ends are almost flat so it blends into the hips and chest without a "waist pinch"
            AddPart("Abdomen", spine, theme.shirt, SweepMesh.Build("Abdomen", 0.3f,
                s => new Vector2(Key(s, 0f, 0.155f, 0.5f, 0.143f, 1f, 0.15f), Key(s, 0f, 0.11f, 0.5f, 0.102f, 1f, 0.106f)),
                1f, null, null, new Vector3(0f, -0.07f, 0f), 20, 14, 0.06f, 0.06f));

            // Chest: wide at the lats and shoulders, deeper at the front (pecs), rounded at the shoulders
            AddPart("Chest", chest, theme.shirt, SweepMesh.Build("Chest", 0.31f,
                s => new Vector2(Key(s, 0f, 0.148f, 0.55f, 0.178f, 0.85f, 0.168f, 1f, 0.13f), Key(s, 0f, 0.104f, 0.5f, 0.122f, 0.85f, 0.1f, 1f, 0.08f)),
                1f, s => new Vector2(0f, Key(s, 0f, 0f, 0.5f, 0.014f, 1f, -0.01f)), null, new Vector3(0f, -0.04f, 0f),
                20, 22, 0.06f, -1f)); // flat bottom joins the stomach smoothly, rounded shoulders on top

            // Trapezius muscles: a soft slope from the neck to the shoulders (skin, the vest is cut away here)
            AddPart("Trapezius", chest, theme.skin, SweepMesh.Build("Trapezius", 0.36f,
                s => new Vector2(0.032f, Key(s, 0f, 0.045f, 0.5f, 0.06f, 1f, 0.045f)), -1f, null,
                Quaternion.Euler(0f, 0f, 90f), new Vector3(-0.18f, 0.235f, -0.015f), 14, 16));
        }

        // Neck, head, hair, ears and nose
        private void BuildHead(Transform neck, Transform head)
        {
            AddPart("Neck", neck, theme.skin, SweepMesh.Build("Neck", 0.13f,
                s => new Vector2(0.05f, 0.054f), 1f, null, null, new Vector3(0f, -0.04f, 0f), 16, 10));

            // Skull/face: a slightly long egg shape
            AddPart("Head", head, theme.skin, SweepMesh.Ellipsoid("Head", 0.235f, 0.079f, 0.098f, new Vector3(0f, 0.112f, 0.012f)));

            // Jaw: a narrower ellipsoid that shapes the chin
            AddPart("Jaw", head, theme.skin, SweepMesh.Ellipsoid("Jaw", 0.1f, 0.062f, 0.07f, new Vector3(0f, 0.035f, 0.03f)));

            // Short hair cap, sitting a little further back than the face so the forehead shows
            AddPart("Hair", head, theme.hair, SweepMesh.Ellipsoid("Hair", 0.17f, 0.084f, 0.1f, new Vector3(0f, 0.163f, -0.006f)));

            // Ears
            AddPart("EarL", head, theme.skin, SweepMesh.Ellipsoid("Ear", 0.058f, 0.013f, 0.027f, new Vector3(-0.078f, 0.105f, -0.004f)));
            AddPart("EarR", head, theme.skin, SweepMesh.Ellipsoid("Ear", 0.058f, 0.013f, 0.027f, new Vector3(0.078f, 0.105f, -0.004f)));

            // Nose
            AddPart("Nose", head, theme.skin, SweepMesh.Ellipsoid("Nose", 0.045f, 0.013f, 0.016f, new Vector3(0f, 0.1f, 0.107f)));
        }

        // Shoulder muscle, upper arm, forearm and hand (side: -1 = left, +1 = right)
        private void BuildArm(Transform shoulder, Transform elbow, Transform wrist, float side)
        {
            // Deltoid: rounded shoulder muscle
            AddPart("Deltoid", shoulder, theme.skin, SweepMesh.Ellipsoid("Deltoid", 0.13f, 0.052f, 0.056f, new Vector3(side * 0.004f, -0.04f, 0f)));

            // Upper arm with a biceps/triceps bulge
            AddPart("UpperArm", shoulder, theme.skin, SweepMesh.Build("UpperArm", UpperArmLength + 0.02f,
                s => new Vector2(Key(s, 0f, 0.05f, 0.35f, 0.048f, 1f, 0.038f), Key(s, 0f, 0.052f, 0.4f, 0.052f, 1f, 0.04f))));

            // Forearm: thicker near the elbow, slim at the wrist
            AddPart("Forearm", elbow, theme.skin, SweepMesh.Build("Forearm", ForearmLength + 0.01f,
                s => new Vector2(Key(s, 0f, 0.04f, 0.25f, 0.043f, 1f, 0.029f), Key(s, 0f, 0.04f, 0.25f, 0.045f, 1f, 0.025f))));

            // Hand, loosely closed like a runner's
            AddPart("Hand", wrist, theme.skin, SweepMesh.Ellipsoid("Hand", 0.11f, 0.03f, 0.046f, new Vector3(0f, -0.055f, 0.006f)));
        }

        // Thigh, shorts leg, shin, sock and shoe (side: -1 = left, +1 = right)
        private void BuildLeg(Transform hip, Transform knee, Transform ankle, float side)
        {
            // Thigh: strong quadriceps that slim towards the knee
            AddPart("Thigh", hip, theme.skin, SweepMesh.Build("Thigh", ThighLength + 0.03f,
                s => new Vector2(Key(s, 0f, 0.082f, 0.2f, 0.086f, 0.65f, 0.068f, 1f, 0.052f), Key(s, 0f, 0.086f, 0.25f, 0.09f, 0.65f, 0.07f, 1f, 0.055f)),
                -1f, s => new Vector2(0f, Key(s, 0f, 0f, 0.35f, 0.008f, 1f, 0f))));

            // Shorts leg covering the top of the thigh
            AddPart("ShortsLeg", hip, theme.shorts, SweepMesh.Build("ShortsLeg", 0.25f,
                s => new Vector2(Key(s, 0f, 0.094f, 1f, 0.093f), Key(s, 0f, 0.098f, 1f, 0.097f)),
                -1f, null, null, new Vector3(0f, 0.03f, 0f), 20, 12, 0.08f, 0.08f));

            // Shin: calf muscle bulges at the back
            AddPart("Shin", knee, theme.skin, SweepMesh.Build("Shin", ShinLength + 0.02f,
                s => new Vector2(Key(s, 0f, 0.052f, 0.3f, 0.056f, 0.75f, 0.04f, 1f, 0.032f), Key(s, 0f, 0.055f, 0.3f, 0.066f, 0.75f, 0.042f, 1f, 0.034f)),
                -1f, s => new Vector2(0f, Key(s, 0f, 0f, 0.3f, -0.013f, 1f, 0f))));

            // Ankle sock
            AddPart("Sock", ankle, theme.sock, SweepMesh.Build("Sock", 0.13f,
                s => new Vector2(0.038f, 0.04f), -1f, null, null, new Vector3(0f, 0.1f, 0f), 16, 10));

            // Running shoe: built pointing down, then turned to point forward.
            // Width grows towards the ball of the foot; height drops towards the toe.
            AddPart("Shoe", ankle, theme.shoe, SweepMesh.Build("Shoe", 0.28f,
                s => new Vector2(Key(s, 0f, 0.043f, 0.6f, 0.05f, 1f, 0.04f), Key(s, 0f, 0.052f, 0.5f, 0.042f, 1f, 0.027f)),
                -1f, s => new Vector2(0f, Key(s, 0f, 0.012f, 1f, -0.012f)),
                Quaternion.Euler(-90f, 0f, 0f), new Vector3(0f, -0.03f, -0.06f)));

            // Foam sole: a flat, rounded shape that follows the outline of the shoe
            AddPart("Sole", ankle, theme.sole, SweepMesh.Build("Sole", 0.295f,
                s => new Vector2(Key(s, 0f, 0.045f, 0.6f, 0.053f, 1f, 0.042f), 0.013f),
                -1f, null, Quaternion.Euler(-90f, 0f, 0f), new Vector3(0f, -0.07f, -0.068f), 18, 16));
        }

        // Creates a joint (an empty transform) at a position relative to its parent joint
        private Transform CreateJoint(Joint joint, Transform parent, Vector3 localPosition)
        {
            Transform t = new GameObject(joint.ToString()).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            joints[(int)joint] = t;
            return t;
        }

        // Attaches a visible body part to a joint
        private void AddPart(string partName, Transform joint, Material material, Mesh mesh)
        {
            createdMeshes.Add(mesh);
            GameObject part = new GameObject(partName);
            part.transform.SetParent(joint, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        // Smoothly blends between "keys" (position, value, position, value ...) along a body part.
        // Example: Key(s, 0, 0.05, 0.5, 0.07, 1, 0.04) is 0.05 at the start, 0.07 in the middle, 0.04 at the end.
        private static float Key(float s, params float[] keys)
        {
            // Before the first key: use the first value
            if (s <= keys[0]) return keys[1];

            for (int i = 0; i + 3 < keys.Length; i += 2)
            {
                float s0 = keys[i], v0 = keys[i + 1], s1 = keys[i + 2], v1 = keys[i + 3];
                if (s <= s1)
                {
                    // SmoothStep gives soft, natural-looking curves between the keys
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s0, s1, s));
                    return Mathf.Lerp(v0, v1, t);
                }
            }

            // After the last key: use the last value
            return keys[keys.Length - 1];
        }

        // OnDestroy runs when the runner is removed; free all generated meshes
        private void OnDestroy()
        {
            foreach (Mesh mesh in createdMeshes)
            {
                if (mesh == null) continue;
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }
            createdMeshes.Clear();
        }
    }
}
