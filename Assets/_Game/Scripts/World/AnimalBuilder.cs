using System.Collections.Generic;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // The animals that can be seen beside the road
    public enum AnimalKind
    {
        Cow,       // white zebu cow with a hump (everywhere in the countryside)
        Peacock,   // India's national bird, with its tail fanned out
        Camel,     // the desert (Rajasthan)
        Elephant,  // the south and the forests
        Deer,      // chital, the spotted deer of the forests
        Monkey     // grey langur, sitting by the road
    }

    // Facts and names of the animals, and which animals live in which kind of countryside
    public static class Animals
    {
        // Every kind, in enum order (used for counting and for the badges)
        public static readonly AnimalKind[] All =
            { AnimalKind.Cow, AnimalKind.Peacock, AnimalKind.Camel, AnimalKind.Elephant, AnimalKind.Deer, AnimalKind.Monkey };

        // The id saved on the phone when a kind is seen, e.g. "peacock"
        public static string Id(AnimalKind kind) { return kind.ToString().ToLowerInvariant(); }

        // The name shown on screen
        public static string Name(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Deer: return "Spotted Deer";
                case AnimalKind.Monkey: return "Langur Monkey";
                default: return kind.ToString();
            }
        }

        // One short, true fact for children
        public static string Fact(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Cow: return "In India, cows are loved and cared for. Many village families keep one for fresh milk every day.";
                case AnimalKind.Peacock: return "The peacock is India's national bird. Only the male has the long tail with shining 'eyes' on it.";
                case AnimalKind.Camel: return "The camel is called the ship of the desert. It can walk for days in the hot sand without drinking water.";
                case AnimalKind.Elephant: return "The elephant is India's national heritage animal. A grown-up elephant can eat over 100 kg of food a day!";
                case AnimalKind.Deer: return "This is a chital, or spotted deer. Unlike most deer, it keeps its white spots all its life.";
                default: return "This is a grey langur. It has a black face and a tail longer than its body, and leaps from tree to tree.";
            }
        }

        // How many of a kind stand together: the smallest and largest group.
        // Always a few together, so the player clearly sees them as they run past.
        public static Vector2Int GroupSize(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Deer: return new Vector2Int(4, 6);     // deer live in herds
                case AnimalKind.Monkey: return new Vector2Int(3, 5);   // a troop of langurs
                case AnimalKind.Cow: return new Vector2Int(3, 4);
                case AnimalKind.Camel: return new Vector2Int(3, 4);    // a little caravan
                case AnimalKind.Peacock: return new Vector2Int(2, 4);
                default: return new Vector2Int(2, 3);                  // elephants: a mother, an aunt and a calf
            }
        }

        // How far apart animals of a group stand (meters at life size): big animals need more room
        public static float GroupSpacing(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Elephant: return 4.2f;
                case AnimalKind.Camel: return 3.4f;
                case AnimalKind.Cow: return 2.8f;
                case AnimalKind.Deer: return 2.2f;
                default: return 1.7f; // peacocks and monkeys
            }
        }

        // Picks an animal that lives in this kind of countryside (each region has its own mix)
        public static AnimalKind PickForRegion(ScenicRegion region, System.Random random)
        {
            AnimalKind[] kinds;
            float[] weights;
            switch (region)
            {
                case ScenicRegion.Desert:
                    kinds = new[] { AnimalKind.Camel, AnimalKind.Peacock, AnimalKind.Cow };
                    weights = new[] { 0.6f, 0.2f, 0.2f };
                    break;
                case ScenicRegion.Tropical:
                    kinds = new[] { AnimalKind.Elephant, AnimalKind.Cow, AnimalKind.Peacock, AnimalKind.Monkey };
                    weights = new[] { 0.35f, 0.3f, 0.2f, 0.15f };
                    break;
                case ScenicRegion.Forest:
                    kinds = new[] { AnimalKind.Deer, AnimalKind.Monkey, AnimalKind.Peacock, AnimalKind.Elephant };
                    weights = new[] { 0.4f, 0.25f, 0.2f, 0.15f };
                    break;
                case ScenicRegion.Deccan:
                    kinds = new[] { AnimalKind.Cow, AnimalKind.Monkey, AnimalKind.Peacock };
                    weights = new[] { 0.35f, 0.3f, 0.35f };
                    break;
                default: // the plains
                    kinds = new[] { AnimalKind.Cow, AnimalKind.Peacock, AnimalKind.Monkey };
                    weights = new[] { 0.45f, 0.35f, 0.2f };
                    break;
            }

            // A weighted random pick: a bigger weight means more often
            float total = 0f;
            foreach (float weight in weights) total += weight;
            float roll = (float)random.NextDouble() * total;
            for (int i = 0; i < kinds.Length; i++)
            {
                roll -= weights[i];
                if (roll <= 0f) return kinds[i];
            }
            return kinds[kinds.Length - 1];
        }
    }

    // AnimalBuilder makes the 3D animals from simple rounded shapes, in their own colours.
    // Each kind is built once and shared. Every animal faces local +Z and stands on y = 0.
    public static class AnimalBuilder
    {
        // ---------- Material slots (each one is coloured per animal) ----------
        private const int Body = 0;    // the main coat colour
        private const int Accent = 1;  // a second colour (horns, ears, tail feathers, legs)
        private const int Dark = 2;    // hooves, noses, eyes, faces
        private const int Light = 3;   // light details (spots, tusks, feather rings)
        private const int SlotCount = 4;

        // Rounded shapes: smooth enough beside the road, light enough for phones
        private const int Rings = 6;
        private const int Segments = 10;
        private const int LimbSides = 6;

        // One mesh per kind, shared
        private static readonly Dictionary<AnimalKind, Mesh> meshes = new Dictionary<AnimalKind, Mesh>();

        // Re-used colour settings (the shared material is never changed)
        private static MaterialPropertyBlock paintBlock;

        // Creates one animal under "parent".
        //   localPosition - where it stands; yaw - which way it faces (degrees); scale - 1 = life size
        public static GameObject Create(Transform parent, WorldTheme theme, AnimalKind kind, Vector3 localPosition, float yaw, float scale)
        {
            GameObject animal = new GameObject(kind.ToString());
            animal.transform.SetParent(parent, false);
            animal.transform.localPosition = localPosition;
            animal.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            animal.transform.localScale = Vector3.one * scale;

            animal.AddComponent<MeshFilter>().sharedMesh = MeshFor(kind);
            MeshRenderer meshRenderer = animal.AddComponent<MeshRenderer>();
            Material fur = theme.animalFur != null ? theme.animalFur : theme.vehiclePaint; // older themes: the white paint
            meshRenderer.sharedMaterials = new[] { fur, fur, fur, fur };

            Color[] colors = ColorsFor(kind);
            for (int slot = 0; slot < SlotCount; slot++) Paint(meshRenderer, slot, colors[slot]);
            return animal;
        }

        // The four slot colours of each kind: body, accent, dark, light
        private static Color[] ColorsFor(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Cow: return new[] { Rgb(0.93f, 0.91f, 0.86f), Rgb(0.55f, 0.5f, 0.45f), Rgb(0.15f, 0.12f, 0.1f), Rgb(0.98f, 0.97f, 0.94f) };
                case AnimalKind.Peacock: return new[] { Rgb(0.1f, 0.33f, 0.75f), Rgb(0.12f, 0.55f, 0.32f), Rgb(0.12f, 0.1f, 0.35f), Rgb(0.95f, 0.75f, 0.2f) };
                case AnimalKind.Camel: return new[] { Rgb(0.76f, 0.6f, 0.4f), Rgb(0.62f, 0.47f, 0.3f), Rgb(0.25f, 0.18f, 0.12f), Rgb(0.85f, 0.72f, 0.52f) };
                case AnimalKind.Elephant: return new[] { Rgb(0.45f, 0.44f, 0.45f), Rgb(0.55f, 0.47f, 0.48f), Rgb(0.12f, 0.12f, 0.12f), Rgb(0.95f, 0.93f, 0.85f) };
                case AnimalKind.Deer: return new[] { Rgb(0.72f, 0.42f, 0.2f), Rgb(0.6f, 0.45f, 0.3f), Rgb(0.15f, 0.1f, 0.08f), Rgb(0.96f, 0.94f, 0.9f) };
                default: return new[] { Rgb(0.74f, 0.73f, 0.7f), Rgb(0.6f, 0.59f, 0.57f), Rgb(0.08f, 0.08f, 0.08f), Rgb(0.9f, 0.9f, 0.88f) };
            }
        }

        // Colours one material slot
        private static void Paint(MeshRenderer meshRenderer, int slot, Color color)
        {
            if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
            paintBlock.Clear();
            paintBlock.SetColor("_BaseColor", color);
            meshRenderer.SetPropertyBlock(paintBlock, slot);
        }

        // The mesh of a kind, from the cache or built now
        private static Mesh MeshFor(AnimalKind kind)
        {
            if (meshes.TryGetValue(kind, out Mesh cached) && cached != null) return cached;
            MeshBuilder b = new MeshBuilder(SlotCount);
            switch (kind)
            {
                case AnimalKind.Cow: BuildCow(b); break;
                case AnimalKind.Peacock: BuildPeacock(b); break;
                case AnimalKind.Camel: BuildCamel(b); break;
                case AnimalKind.Elephant: BuildElephant(b); break;
                case AnimalKind.Deer: BuildDeer(b); break;
                default: BuildMonkey(b); break;
            }
            Mesh mesh = b.Build("Animal " + kind);
            meshes[kind] = mesh;
            return mesh;
        }

        // ------------------------------------------------------------------
        // Shared pieces
        // ------------------------------------------------------------------

        // A round "limb" (leg, neck, horn, trunk ...) from one point to another
        private static void Limb(MeshBuilder b, Vector3 from, Vector3 to, float radius, int slot)
        {
            Vector3 direction = to - from;
            float length = direction.magnitude;
            if (length < 0.001f) return; // the two points are the same: nothing to draw
            b.SetTransform(from, Quaternion.FromToRotation(Vector3.up, direction / length));
            b.AddCylinder(Vector3.zero, radius, length, LimbSides, slot);
            b.ResetTransform();
        }

        // A rounded blob (body, head, hump ...)
        private static void Blob(MeshBuilder b, Vector3 center, Vector3 radii, int slot)
        {
            b.AddEllipsoid(center, radii, Rings, Segments, slot);
        }

        // A blob turned so its long (Y) axis points along a direction (feathers, ears)
        private static void TurnedBlob(MeshBuilder b, Vector3 center, Vector3 radii, Vector3 upDirection, int slot)
        {
            b.SetTransform(center, Quaternion.FromToRotation(Vector3.up, upDirection.normalized));
            b.AddEllipsoid(Vector3.zero, radii, Rings, Segments, slot);
            b.ResetTransform();
        }

        // Four straight legs under a body, with darker hooves
        //   halfWidth / halfLength - where the legs stand; height - leg length; radius - leg thickness
        private static void FourLegs(MeshBuilder b, float halfWidth, float halfLength, float height, float radius, int slot, bool hooves)
        {
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                Vector3 foot = new Vector3(corner.x * halfWidth, 0f, corner.y * halfLength);
                Limb(b, foot, foot + Vector3.up * height, radius, slot);
                if (hooves) Limb(b, foot, foot + Vector3.up * (radius * 1.4f), radius * 1.1f, Dark);
            }
        }

        // ------------------------------------------------------------------
        // The animals
        // ------------------------------------------------------------------

        // A white zebu cow: hump over the shoulders, a hanging dewlap, short curved horns
        private static void BuildCow(MeshBuilder b)
        {
            FourLegs(b, 0.2f, 0.45f, 0.8f, 0.065f, Body, true);
            Blob(b, new Vector3(0f, 0.95f, 0f), new Vector3(0.32f, 0.3f, 0.62f), Body);            // body
            Blob(b, new Vector3(0f, 1.2f, 0.36f), new Vector3(0.16f, 0.15f, 0.17f), Body);         // hump
            Blob(b, new Vector3(0f, 0.9f, 0.62f), new Vector3(0.15f, 0.28f, 0.17f), Body);         // dewlap and neck
            Blob(b, new Vector3(0f, 1.05f, 0.85f), new Vector3(0.13f, 0.15f, 0.22f), Body);        // head
            Blob(b, new Vector3(0f, 0.97f, 1.04f), new Vector3(0.1f, 0.09f, 0.08f), Dark);         // muzzle
            for (int side = -1; side <= 1; side += 2)
            {
                Limb(b, new Vector3(side * 0.08f, 1.16f, 0.8f), new Vector3(side * 0.19f, 1.36f, 0.76f), 0.025f, Accent); // horn
                Blob(b, new Vector3(side * 0.18f, 1.1f, 0.8f), new Vector3(0.08f, 0.03f, 0.05f), Body);                  // ear
                Blob(b, new Vector3(side * 0.1f, 1.1f, 0.95f), new Vector3(0.02f, 0.02f, 0.02f), Dark);                  // eye
            }
            Limb(b, new Vector3(0f, 1.05f, -0.6f), new Vector3(0f, 0.45f, -0.72f), 0.025f, Body);  // tail
            Blob(b, new Vector3(0f, 0.42f, -0.73f), new Vector3(0.05f, 0.08f, 0.05f), Dark);       // tail tuft
        }

        // A peacock with its tail fanned out behind it like a big green wheel full of "eyes"
        private static void BuildPeacock(MeshBuilder b)
        {
            const int feathers = 13;             // feathers in the fan
            const float fanSpread = 80f;         // degrees each side of straight up
            const float featherLength = 0.6f;    // half-length of one feather (meters)
            Vector3 fanBase = new Vector3(0f, 0.5f, -0.16f);

            for (int i = 0; i < feathers; i++)
            {
                float angle = Mathf.Lerp(-fanSpread, fanSpread, i / (feathers - 1f)) * Mathf.Deg2Rad;
                Vector3 direction = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), -0.15f).normalized; // leaning back a little
                TurnedBlob(b, fanBase + direction * featherLength, new Vector3(0.11f, featherLength, 0.02f), direction, Accent);
                // The "eye" near the tip: a gold ring with a dark blue middle, in front of the feather
                Vector3 eye = fanBase + direction * (featherLength * 1.65f) + Vector3.forward * 0.025f;
                Blob(b, eye, new Vector3(0.075f, 0.075f, 0.02f), Light);
                Blob(b, eye + Vector3.forward * 0.015f, new Vector3(0.045f, 0.045f, 0.02f), Dark);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Limb(b, new Vector3(side * 0.05f, 0f, 0f), new Vector3(side * 0.05f, 0.38f, 0f), 0.015f, Dark); // legs
            }
            Blob(b, new Vector3(0f, 0.5f, 0f), new Vector3(0.13f, 0.16f, 0.2f), Body);              // body
            Limb(b, new Vector3(0f, 0.56f, 0.1f), new Vector3(0f, 0.86f, 0.18f), 0.045f, Body);      // neck
            Blob(b, new Vector3(0f, 0.89f, 0.2f), new Vector3(0.05f, 0.05f, 0.065f), Body);         // head
            Limb(b, new Vector3(0f, 0.88f, 0.25f), new Vector3(0f, 0.87f, 0.3f), 0.012f, Dark);      // beak
            for (int i = -1; i <= 1; i++)
            {
                // The little crest: three thin stalks with a blob on top
                Vector3 top = new Vector3(i * 0.025f, 1.0f, 0.18f);
                Limb(b, new Vector3(0f, 0.93f, 0.2f), top, 0.006f, Body);
                Blob(b, top, new Vector3(0.015f, 0.015f, 0.015f), Body);
            }
        }

        // A one-humped desert camel with a long curved neck
        private static void BuildCamel(MeshBuilder b)
        {
            FourLegs(b, 0.22f, 0.5f, 1.35f, 0.07f, Accent, false);
            Blob(b, new Vector3(0f, 1.55f, 0f), new Vector3(0.33f, 0.38f, 0.75f), Body);            // body
            Blob(b, new Vector3(0f, 1.95f, -0.05f), new Vector3(0.25f, 0.3f, 0.32f), Body);         // hump
            Limb(b, new Vector3(0f, 1.6f, 0.6f), new Vector3(0f, 2.05f, 0.95f), 0.12f, Body);        // lower neck
            Limb(b, new Vector3(0f, 2.0f, 0.93f), new Vector3(0f, 2.3f, 1.05f), 0.1f, Body);         // upper neck
            Blob(b, new Vector3(0f, 2.33f, 1.18f), new Vector3(0.1f, 0.12f, 0.25f), Body);          // head
            Blob(b, new Vector3(0f, 2.28f, 1.4f), new Vector3(0.08f, 0.08f, 0.06f), Dark);          // mouth
            for (int side = -1; side <= 1; side += 2)
            {
                Blob(b, new Vector3(side * 0.08f, 2.45f, 1.08f), new Vector3(0.03f, 0.05f, 0.03f), Body); // ear
                Blob(b, new Vector3(side * 0.09f, 2.38f, 1.2f), new Vector3(0.02f, 0.02f, 0.02f), Dark);  // eye
            }
            Limb(b, new Vector3(0f, 1.7f, -0.72f), new Vector3(0f, 1.15f, -0.82f), 0.03f, Accent);  // tail
        }

        // An Indian elephant: big ears, a long trunk curling down and two small white tusks
        private static void BuildElephant(MeshBuilder b)
        {
            FourLegs(b, 0.42f, 0.65f, 1.3f, 0.2f, Body, false);
            Blob(b, new Vector3(0f, 1.8f, 0f), new Vector3(0.7f, 0.75f, 1.1f), Body);               // body
            Blob(b, new Vector3(0f, 2.1f, 1.1f), new Vector3(0.48f, 0.5f, 0.45f), Body);            // head
            for (int side = -1; side <= 1; side += 2)
            {
                Blob(b, new Vector3(side * 0.46f, 2.05f, 0.95f), new Vector3(0.1f, 0.42f, 0.36f), Accent); // ear
                Blob(b, new Vector3(side * 0.3f, 2.2f, 1.45f), new Vector3(0.04f, 0.04f, 0.04f), Dark);    // eye
                Limb(b, new Vector3(side * 0.18f, 1.72f, 1.4f), new Vector3(side * 0.22f, 1.45f, 1.75f), 0.05f, Light); // tusk
            }
            // The trunk, in three pieces getting thinner
            Limb(b, new Vector3(0f, 1.9f, 1.48f), new Vector3(0f, 1.3f, 1.68f), 0.14f, Body);
            Limb(b, new Vector3(0f, 1.32f, 1.67f), new Vector3(0f, 0.78f, 1.72f), 0.11f, Body);
            Limb(b, new Vector3(0f, 0.8f, 1.72f), new Vector3(0f, 0.45f, 1.62f), 0.08f, Body);
            Limb(b, new Vector3(0f, 1.95f, -1.05f), new Vector3(0f, 1.2f, -1.15f), 0.04f, Body);    // tail
        }

        // A chital (spotted deer): slim legs, white spots on a golden-brown coat, branching antlers
        private static void BuildDeer(MeshBuilder b)
        {
            FourLegs(b, 0.14f, 0.36f, 0.78f, 0.035f, Body, true);
            Blob(b, new Vector3(0f, 0.95f, 0f), new Vector3(0.2f, 0.22f, 0.48f), Body);             // body
            Blob(b, new Vector3(0f, 0.85f, 0f), new Vector3(0.16f, 0.12f, 0.4f), Light);            // pale belly
            // White spots in rows along both sides
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 6; i++)
                {
                    float z = -0.32f + i * 0.13f;
                    Blob(b, new Vector3(side * 0.19f, 1.02f, z), new Vector3(0.02f, 0.035f, 0.035f), Light);
                    Blob(b, new Vector3(side * 0.17f, 0.9f, z + 0.06f), new Vector3(0.02f, 0.03f, 0.03f), Light);
                }
            }
            Limb(b, new Vector3(0f, 1.0f, 0.36f), new Vector3(0f, 1.38f, 0.55f), 0.07f, Body);       // neck
            Blob(b, new Vector3(0f, 1.42f, 0.66f), new Vector3(0.07f, 0.08f, 0.16f), Body);          // head
            Blob(b, new Vector3(0f, 1.38f, 0.8f), new Vector3(0.04f, 0.04f, 0.04f), Dark);           // nose
            for (int side = -1; side <= 1; side += 2)
            {
                Blob(b, new Vector3(side * 0.1f, 1.5f, 0.58f), new Vector3(0.06f, 0.025f, 0.04f), Body);  // ear
                // Antler: a main beam and one branch
                Vector3 root = new Vector3(side * 0.04f, 1.48f, 0.6f);
                Vector3 tip = new Vector3(side * 0.14f, 1.9f, 0.52f);
                Limb(b, root, tip, 0.015f, Accent);
                Limb(b, Vector3.Lerp(root, tip, 0.45f), Vector3.Lerp(root, tip, 0.45f) + new Vector3(0f, 0.15f, 0.12f), 0.012f, Accent);
            }
            Limb(b, new Vector3(0f, 1.02f, -0.46f), new Vector3(0f, 0.85f, -0.55f), 0.03f, Light);  // short white tail
        }

        // A grey langur sitting on the ground, with a black face and a very long tail curling up behind
        private static void BuildMonkey(MeshBuilder b)
        {
            Blob(b, new Vector3(0f, 0.38f, 0f), new Vector3(0.17f, 0.27f, 0.16f), Body);             // body
            for (int side = -1; side <= 1; side += 2)
            {
                Blob(b, new Vector3(side * 0.11f, 0.13f, 0.1f), new Vector3(0.08f, 0.08f, 0.16f), Body);        // folded leg
                Limb(b, new Vector3(side * 0.15f, 0.55f, 0.03f), new Vector3(side * 0.12f, 0.15f, 0.17f), 0.035f, Body); // arm
                Blob(b, new Vector3(side * 0.12f, 0.13f, 0.19f), new Vector3(0.04f, 0.03f, 0.05f), Dark);        // hand
            }
            Blob(b, new Vector3(0f, 0.72f, 0.02f), new Vector3(0.12f, 0.12f, 0.12f), Body);          // head
            Blob(b, new Vector3(0f, 0.71f, 0.1f), new Vector3(0.075f, 0.085f, 0.05f), Dark);         // black face
            // The long tail: down behind, along the ground, then curling up
            Limb(b, new Vector3(0f, 0.15f, -0.12f), new Vector3(0f, 0.05f, -0.45f), 0.03f, Body);
            Limb(b, new Vector3(0f, 0.05f, -0.45f), new Vector3(0f, 0.15f, -0.8f), 0.028f, Body);
            Limb(b, new Vector3(0f, 0.15f, -0.8f), new Vector3(0f, 0.45f, -0.95f), 0.025f, Body);
        }

        // A colour from 0..1 values
        private static Color Rgb(float r, float g, float b) { return new Color(r, g, b, 1f); }
    }
}
