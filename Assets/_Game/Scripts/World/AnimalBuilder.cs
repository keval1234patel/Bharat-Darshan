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
        Monkey,    // grey langur, sitting by the road
        Yak,       // the shaggy yak of Ladakh and the high Himalaya
        Rhino,     // the great one-horned rhinoceros of Assam (Kaziranga)
        Tiger      // the Bengal tiger, India's national animal: only flies in for tiger reserves and zoos, never stands by the road
    }

    // Facts and names of the animals, and which animals live in which kind of countryside
    public static class Animals
    {
        // Every kind, in enum order (used for counting and for the badges)
        public static readonly AnimalKind[] All =
            { AnimalKind.Cow, AnimalKind.Peacock, AnimalKind.Camel, AnimalKind.Elephant, AnimalKind.Deer, AnimalKind.Monkey, AnimalKind.Yak, AnimalKind.Rhino };

        // The id saved on the phone when a kind is seen, e.g. "peacock"
        public static string Id(AnimalKind kind) { return kind.ToString().ToLowerInvariant(); }

        // The name shown on screen
        public static string Name(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Deer: return "Spotted Deer";
                case AnimalKind.Monkey: return "Langur Monkey";
                case AnimalKind.Rhino: return "One-horned Rhino";
                case AnimalKind.Tiger: return "Bengal Tiger";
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
                case AnimalKind.Rhino: return "The one-horned rhino lives in Assam. Kaziranga National Park is home to about two out of every three of these rhinos in the whole world!";
                case AnimalKind.Tiger: return "The Bengal tiger is India's national animal. No two tigers have the same stripes!";
                case AnimalKind.Yak: return "The yak lives high in the Himalaya. Its long, shaggy coat keeps it warm in the snow, and its milk makes butter and cheese.";
                default: return "This is a grey langur. It has a black face and a tail longer than its body, and leaps from tree to tree.";
            }
        }

        // How many of a kind stand together: the smallest and largest group.
        // Always a few together, so the player clearly sees them as they run past.
        public static Vector2Int GroupSize(AnimalKind kind)
        {
            switch (kind)
            {
                // Groups are big enough to stay in view for a few seconds while the runner goes by
                case AnimalKind.Deer: return new Vector2Int(6, 9);     // deer live in herds
                case AnimalKind.Monkey: return new Vector2Int(4, 7);   // a troop of langurs
                case AnimalKind.Cow: return new Vector2Int(4, 6);
                case AnimalKind.Camel: return new Vector2Int(4, 6);    // a little caravan
                case AnimalKind.Yak: return new Vector2Int(5, 7);      // yaks graze together
                case AnimalKind.Rhino: return new Vector2Int(3, 4);    // mothers and calves in the tall grass
                case AnimalKind.Peacock: return new Vector2Int(3, 5);
                default: return new Vector2Int(3, 5);                  // elephants: mothers, aunts and calves
            }
        }

        // How far apart animals of a group stand (meters at life size): big animals need more room
        public static float GroupSpacing(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Elephant: return 4.2f;
                case AnimalKind.Rhino: return 4f;
                case AnimalKind.Camel: return 3.4f;
                case AnimalKind.Yak: return 3f;
                case AnimalKind.Cow: return 2.8f;
                case AnimalKind.Deer: return 2.2f;
                default: return 1.7f; // peacocks and monkeys
            }
        }

        // The state where the one-horned rhino lives (lower case, as journey state names are compared)
        private const string RhinoState = "assam";
        // How often an animal group in Assam is a rhino herd (the rest come from the region's usual mix)
        private const float AssamRhinoShare = 0.45f;

        // Picks an animal for one place: a few states have their own special animal (the rhino in Assam),
        // otherwise the animal comes from the kind of countryside.
        //   state - the journey's state name at that place (may be empty when not known)
        public static AnimalKind PickForPlace(ScenicRegion region, string state, System.Random random)
        {
            bool inAssam = !string.IsNullOrEmpty(state) && state.Trim().ToLowerInvariant() == RhinoState;
            if (inAssam && random.NextDouble() < AssamRhinoShare) return AnimalKind.Rhino;
            return PickForRegion(region, random);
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
                case ScenicRegion.Mountain:
                    kinds = new[] { AnimalKind.Cow, AnimalKind.Monkey, AnimalKind.Yak, AnimalKind.Deer };
                    weights = new[] { 0.35f, 0.3f, 0.2f, 0.15f };
                    break;
                case ScenicRegion.ColdDesert:
                    kinds = new[] { AnimalKind.Yak };
                    weights = new[] { 1f };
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

    // AnimalBuilder makes the 3D animals from rounded shapes, in their own colours.
    // To look natural rather than like toys:
    //   - legs bend at the knee (front) and the hock (back), taper down to the hooves, and meet the body
    //     at rounded shoulders and hips
    //   - every limb tapers (necks, tails, trunks, horns)
    //   - cows, deer and camels sometimes graze with their heads down
    //   - every animal is a slightly different shade, and cows come in white, grey and light brown, as in India
    // Each kind and pose is built once and shared. Every animal faces local +Z and stands on y = 0.
    public static class AnimalBuilder
    {
        // ---------- Material slots (each one is coloured per animal) ----------
        private const int Body = 0;    // the main coat colour
        private const int Accent = 1;  // a second colour (horns, ears, tail feathers, legs)
        private const int Dark = 2;    // hooves, noses, eyes, faces
        private const int Light = 3;   // light details (spots, tusks, feather rings)
        private const int SlotCount = 4;

        // Rounded shapes: smooth enough to look natural (not faceted) up close and in the showcase, still light for
        // phones because only a few animals are ever on screen
        private const int Rings = 8;
        private const int Segments = 14;
        private const int LimbSides = 9;

        // Limbs get thinner towards their end: the end radius is this share of the start radius
        private const float LimbTaper = 0.78f;

        // Chance that a cow, deer or camel is grazing (head down) instead of looking up
        private const float GrazingChance = 0.4f;

        // Every animal's colours are a little lighter or darker than the next one's (share, both ways)
        private const float ShadeVariation = 0.08f;

        // Cows: chance of a grey coat and of a light brown coat (the rest are white)
        private const float GreyCowChance = 0.2f;
        private const float BrownCowChance = 0.2f;

        // One mesh per kind and pose, shared (key: kind * 2, plus 1 when grazing)
        private static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();

        // Re-used colour settings (the shared material is never changed)
        private static MaterialPropertyBlock paintBlock;

        // Where and how the head being built sits: parts of a head are described in the head's own space
        // (centre at 0, facing +Z) and moved into place with this, so the same head can look up or graze
        private static Vector3 headPosition;
        private static Quaternion headRotation = Quaternion.identity;

        // Creates one animal under "parent".
        //   localPosition - where it stands; yaw - which way it faces (degrees); scale - 1 = life size
        //   allowGrazing - false keeps the head up (the state showcase wants the face to be seen)
        public static GameObject Create(Transform parent, WorldTheme theme, AnimalKind kind, Vector3 localPosition, float yaw, float scale,
            bool allowGrazing = true)
        {
            GameObject animal = new GameObject(kind.ToString());
            animal.transform.SetParent(parent, false);
            animal.transform.localPosition = localPosition;
            animal.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            animal.transform.localScale = Vector3.one * scale;

            // A repeatable random number per animal, from where it stands (the same spot always gives the same animal)
            System.Random random = new System.Random(SeedFrom(parent, localPosition, kind));
            bool canGraze = kind == AnimalKind.Cow || kind == AnimalKind.Deer || kind == AnimalKind.Camel || kind == AnimalKind.Yak || kind == AnimalKind.Rhino;
            bool grazing = allowGrazing && canGraze && random.NextDouble() < GrazingChance;

            animal.AddComponent<MeshFilter>().sharedMesh = MeshFor(kind, grazing);
            MeshRenderer meshRenderer = animal.AddComponent<MeshRenderer>();
            Material fur = theme.animalFur != null ? theme.animalFur : theme.vehiclePaint; // older themes: the white paint
            meshRenderer.sharedMaterials = new[] { fur, fur, fur, fur };

            Color[] colors = ColorsFor(kind, random);
            for (int slot = 0; slot < SlotCount; slot++) Paint(meshRenderer, slot, colors[slot]);
            return animal;
        }

        // A seed for one animal's random choices, made from its place in the world and its kind
        private static int SeedFrom(Transform parent, Vector3 localPosition, AnimalKind kind)
        {
            Vector3 world = parent != null ? parent.TransformPoint(localPosition) : localPosition;
            unchecked
            {
                return Mathf.RoundToInt(world.x * 10f) * 73856093 ^ Mathf.RoundToInt(world.z * 10f) * 19349663 ^ (int)kind * 83492791;
            }
        }

        // The four slot colours of one animal: body, accent, dark, light.
        // Each animal gets a slightly different shade; cows also come in grey and light brown.
        private static Color[] ColorsFor(AnimalKind kind, System.Random random)
        {
            Color[] colors = BaseColors(kind);
            if (kind == AnimalKind.Cow)
            {
                double coat = random.NextDouble();
                if (coat < GreyCowChance) colors[Body] = Rgb(0.7f, 0.69f, 0.66f);
                else if (coat < GreyCowChance + BrownCowChance) colors[Body] = Rgb(0.74f, 0.58f, 0.42f);
            }

            // A little lighter or darker overall, and a touch warmer or cooler (the eyes and hooves stay as they are)
            float shade = 1f + ((float)random.NextDouble() * 2f - 1f) * ShadeVariation;
            float warmth = ((float)random.NextDouble() * 2f - 1f) * ShadeVariation * 0.5f;
            foreach (int slot in new[] { Body, Accent, Light })
            {
                Color c = colors[slot];
                colors[slot] = Rgb(Mathf.Clamp01(c.r * shade * (1f + warmth)), Mathf.Clamp01(c.g * shade), Mathf.Clamp01(c.b * shade * (1f - warmth)));
            }
            return colors;
        }

        // The usual colours of each kind: body, accent, dark, light
        private static Color[] BaseColors(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Cow: return new[] { Rgb(0.9f, 0.88f, 0.83f), Rgb(0.5f, 0.46f, 0.41f), Rgb(0.15f, 0.12f, 0.1f), Rgb(0.96f, 0.95f, 0.92f) };
                case AnimalKind.Peacock: return new[] { Rgb(0.1f, 0.33f, 0.75f), Rgb(0.12f, 0.55f, 0.32f), Rgb(0.12f, 0.1f, 0.35f), Rgb(0.95f, 0.75f, 0.2f) };
                case AnimalKind.Camel: return new[] { Rgb(0.74f, 0.58f, 0.39f), Rgb(0.6f, 0.46f, 0.3f), Rgb(0.25f, 0.18f, 0.12f), Rgb(0.84f, 0.71f, 0.52f) };
                case AnimalKind.Elephant: return new[] { Rgb(0.42f, 0.41f, 0.42f), Rgb(0.5f, 0.44f, 0.45f), Rgb(0.12f, 0.12f, 0.12f), Rgb(0.93f, 0.9f, 0.82f) };
                case AnimalKind.Deer: return new[] { Rgb(0.7f, 0.41f, 0.2f), Rgb(0.56f, 0.42f, 0.28f), Rgb(0.15f, 0.1f, 0.08f), Rgb(0.95f, 0.93f, 0.88f) };
                case AnimalKind.Rhino: return new[] { Rgb(0.5f, 0.47f, 0.45f), Rgb(0.6f, 0.53f, 0.47f), Rgb(0.13f, 0.12f, 0.11f), Rgb(0.42f, 0.39f, 0.37f) };
                case AnimalKind.Tiger: return new[] { Rgb(0.88f, 0.47f, 0.13f), Rgb(0.96f, 0.94f, 0.89f), Rgb(0.07f, 0.06f, 0.05f), Rgb(0.96f, 0.94f, 0.89f) };
                case AnimalKind.Yak: return new[] { Rgb(0.2f, 0.16f, 0.13f), Rgb(0.82f, 0.8f, 0.74f), Rgb(0.08f, 0.07f, 0.06f), Rgb(0.9f, 0.88f, 0.84f) };
                default: return new[] { Rgb(0.72f, 0.71f, 0.68f), Rgb(0.58f, 0.57f, 0.55f), Rgb(0.08f, 0.08f, 0.08f), Rgb(0.88f, 0.88f, 0.86f) };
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

        // The mesh of a kind and pose, from the cache or built now
        private static Mesh MeshFor(AnimalKind kind, bool grazing)
        {
            int key = (int)kind * 2 + (grazing ? 1 : 0);
            if (meshes.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            MeshBuilder b = new MeshBuilder(SlotCount);
            switch (kind)
            {
                case AnimalKind.Cow: BuildCow(b, grazing); break;
                case AnimalKind.Peacock: BuildPeacock(b); break;
                case AnimalKind.Camel: BuildCamel(b, grazing); break;
                case AnimalKind.Elephant: BuildElephant(b); break;
                case AnimalKind.Deer: BuildDeer(b, grazing); break;
                case AnimalKind.Yak: BuildYak(b, grazing); break;
                case AnimalKind.Rhino: BuildRhino(b, grazing); break;
                case AnimalKind.Tiger: BuildTiger(b); break;
                default: BuildMonkey(b); break;
            }
            Mesh mesh = b.Build("Animal " + kind + (grazing ? " grazing" : ""));
            meshes[key] = mesh;
            return mesh;
        }

        // ------------------------------------------------------------------
        // Shared pieces
        // ------------------------------------------------------------------

        // A round "limb" (leg, neck, horn, trunk ...) from one point to another, getting thinner towards "to"
        //   endShare - the end's radius as a share of the start radius
        private static void Limb(MeshBuilder b, Vector3 from, Vector3 to, float radius, int slot, float endShare = LimbTaper)
        {
            Vector3 direction = to - from;
            float length = direction.magnitude;
            if (length < 0.001f) return; // the two points are the same: nothing to draw
            b.SetTransform(from, Quaternion.FromToRotation(Vector3.up, direction / length));
            b.AddTaperedCylinder(Vector3.zero, radius, radius * endShare, length, LimbSides, slot, true);
            b.ResetTransform();
            // A small ball at the start hides the joint with whatever the limb grows out of
            b.AddEllipsoid(from, Vector3.one * radius, 4, LimbSides, slot);
        }

        // A rounded blob (body, head, hump ...)
        private static void Blob(MeshBuilder b, Vector3 center, Vector3 radii, int slot)
        {
            b.AddEllipsoid(center, radii, Rings, Segments, slot);
        }

        // A blob turned by a rotation (heads that look down, ears)
        private static void TurnedBlob(MeshBuilder b, Vector3 center, Vector3 radii, Quaternion rotation, int slot)
        {
            b.SetTransform(center, rotation);
            b.AddEllipsoid(Vector3.zero, radii, Rings, Segments, slot);
            b.ResetTransform();
        }

        // A blob turned so its long (Y) axis points along a direction (feathers)
        private static void TurnedBlob(MeshBuilder b, Vector3 center, Vector3 radii, Vector3 upDirection, int slot)
        {
            TurnedBlob(b, center, radii, Quaternion.FromToRotation(Vector3.up, upDirection.normalized), slot);
        }

        // Sets where the next head parts go: its centre, and how far it is tipped down (degrees; 0 = looking ahead)
        private static void PlaceHead(Vector3 position, float tipDown)
        {
            headPosition = position;
            headRotation = Quaternion.Euler(tipDown, 0f, 0f);
        }

        // A point given in the head's own space, moved to where the head is
        private static Vector3 OnHead(Vector3 point) { return headPosition + headRotation * point; }

        // A blob of the head (described in the head's own space)
        private static void HeadBlob(MeshBuilder b, Vector3 center, Vector3 radii, int slot)
        {
            TurnedBlob(b, OnHead(center), radii, headRotation, slot);
        }

        // A limb of the head, such as a horn or an antler (described in the head's own space)
        private static void HeadLimb(MeshBuilder b, Vector3 from, Vector3 to, float radius, int slot)
        {
            Limb(b, OnHead(from), OnHead(to), radius, slot, 0.5f);
        }

        // Four legs under a body. Each leg bends: the front legs at the knee, the back legs at the hock
        // (which points backwards, as on real cows, deer and camels). Rounded shoulders and hips join the legs
        // to the body, and the legs end in darker hooves.
        //   halfWidth / halfLength - where the legs stand; height - leg length; radius - leg thickness at the top
        private static void FourLegs(MeshBuilder b, float halfWidth, float halfLength, float height, float radius, int slot, bool hooves)
        {
            const float jointHeight = 0.45f;   // knees and hocks are a little under half-way up
            const float hockBack = 0.12f;      // how far back the hock sits (share of the leg length)
            const float kneeForward = 0.03f;   // the front knee is slightly forward
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                bool front = corner.y > 0f;
                Vector3 foot = new Vector3(corner.x * halfWidth, 0f, corner.y * halfLength);
                Vector3 top = foot + Vector3.up * height;
                Vector3 joint = foot + new Vector3(0f, height * jointHeight, (front ? kneeForward : -hockBack) * height);

                // Upper leg (thick and muscled) and lower leg (thin, down to the hoof)
                Limb(b, top, joint, radius * 1.25f, slot, 0.7f);
                Limb(b, joint, foot + Vector3.up * (radius * 0.6f), radius * 0.85f, slot, 0.85f);

                // The shoulder or hip where the leg meets the body
                float muscle = front ? 2.2f : 2.6f;
                Blob(b, top + Vector3.down * (radius * 0.6f), new Vector3(radius * muscle * 0.8f, radius * muscle * 1.3f, radius * muscle), slot);

                if (hooves) Limb(b, foot, foot + Vector3.up * (radius * 1.2f), radius * 0.95f, Dark, 0.9f);
            }
        }

        // ------------------------------------------------------------------
        // The animals
        // ------------------------------------------------------------------

        // A zebu cow: hump over the shoulders, a hanging dewlap, short curved horns, a tufted tail.
        //   grazing - the head is down in the grass
        private static void BuildCow(MeshBuilder b, bool grazing)
        {
            FourLegs(b, 0.2f, 0.45f, 0.8f, 0.06f, Body, true);
            Blob(b, new Vector3(0f, 0.97f, 0.05f), new Vector3(0.31f, 0.3f, 0.6f), Body);           // body
            Blob(b, new Vector3(0f, 0.9f, 0.05f), new Vector3(0.27f, 0.25f, 0.45f), Body);          // round belly
            Blob(b, new Vector3(0f, 1.0f, -0.42f), new Vector3(0.27f, 0.27f, 0.22f), Body);         // rump
            Blob(b, new Vector3(0f, 1.2f, 0.36f), new Vector3(0.16f, 0.15f, 0.17f), Body);          // hump

            if (grazing)
            {
                // The neck reaches down and forward, the muzzle in the grass
                Limb(b, new Vector3(0f, 1.0f, 0.5f), new Vector3(0f, 0.42f, 0.88f), 0.15f, Body, 0.7f);
                Blob(b, new Vector3(0f, 0.75f, 0.68f), new Vector3(0.1f, 0.2f, 0.12f), Body);       // dewlap
                PlaceHead(new Vector3(0f, 0.3f, 0.93f), 70f);
            }
            else
            {
                Blob(b, new Vector3(0f, 0.9f, 0.62f), new Vector3(0.15f, 0.28f, 0.17f), Body);      // dewlap and neck
                PlaceHead(new Vector3(0f, 1.05f, 0.85f), 10f);
            }

            HeadBlob(b, Vector3.zero, new Vector3(0.13f, 0.15f, 0.22f), Body);                     // head
            HeadBlob(b, new Vector3(0f, -0.07f, 0.19f), new Vector3(0.1f, 0.09f, 0.08f), Dark);    // muzzle
            for (int side = -1; side <= 1; side += 2)
            {
                HeadLimb(b, new Vector3(side * 0.08f, 0.11f, -0.05f), new Vector3(side * 0.19f, 0.31f, -0.09f), 0.03f, Accent); // horn
                HeadBlob(b, new Vector3(side * 0.18f, 0.05f, -0.05f), new Vector3(0.08f, 0.03f, 0.05f), Body);                // ear
                HeadBlob(b, new Vector3(side * 0.1f, 0.05f, 0.1f), new Vector3(0.02f, 0.02f, 0.02f), Dark);                   // eye
            }
            Limb(b, new Vector3(0f, 1.05f, -0.6f), new Vector3(0f, 0.45f, -0.72f), 0.03f, Body, 0.6f); // tail
            Blob(b, new Vector3(0f, 0.42f, -0.73f), new Vector3(0.05f, 0.09f, 0.05f), Dark);        // tail tuft
        }

        // A peacock with its tail fanned out behind it like a big green wheel full of "eyes"
        private static void BuildPeacock(MeshBuilder b)
        {
            const int feathers = 15;             // feathers in the fan
            const float fanSpread = 80f;         // degrees each side of straight up
            const float featherLength = 0.6f;    // half-length of one feather (meters)
            Vector3 fanBase = new Vector3(0f, 0.5f, -0.16f);

            for (int i = 0; i < feathers; i++)
            {
                float angle = Mathf.Lerp(-fanSpread, fanSpread, i / (feathers - 1f)) * Mathf.Deg2Rad;
                Vector3 direction = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), -0.15f).normalized; // leaning back a little
                // Feathers in the middle are the longest, as in a real fan
                float length = featherLength * (0.85f + 0.15f * Mathf.Cos(angle));
                TurnedBlob(b, fanBase + direction * length, new Vector3(0.1f, length, 0.02f), direction, Accent);
                // The "eye" near the tip: a gold ring with a dark blue middle, in front of the feather
                Vector3 eye = fanBase + direction * (length * 1.65f) + Vector3.forward * 0.025f;
                Blob(b, eye, new Vector3(0.07f, 0.075f, 0.02f), Light);
                Blob(b, eye + Vector3.forward * 0.015f, new Vector3(0.042f, 0.045f, 0.02f), Dark);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                // Legs with a backward-bending joint, like a real bird's
                Vector3 hip = new Vector3(side * 0.05f, 0.4f, 0f);
                Vector3 joint = new Vector3(side * 0.05f, 0.2f, -0.05f);
                Limb(b, hip, joint, 0.02f, Dark, 0.7f);
                Limb(b, joint, new Vector3(side * 0.05f, 0f, 0.02f), 0.013f, Dark, 0.8f);
            }
            Blob(b, new Vector3(0f, 0.5f, 0f), new Vector3(0.13f, 0.16f, 0.2f), Body);              // body
            Limb(b, new Vector3(0f, 0.56f, 0.1f), new Vector3(0f, 0.86f, 0.18f), 0.05f, Body, 0.7f); // neck
            Blob(b, new Vector3(0f, 0.89f, 0.2f), new Vector3(0.05f, 0.05f, 0.065f), Body);         // head
            Limb(b, new Vector3(0f, 0.88f, 0.25f), new Vector3(0f, 0.87f, 0.3f), 0.012f, Dark, 0.4f); // beak
            for (int i = -1; i <= 1; i++)
            {
                // The little crest: three thin stalks with a blob on top
                Vector3 top = new Vector3(i * 0.025f, 1.0f, 0.18f);
                Limb(b, new Vector3(0f, 0.93f, 0.2f), top, 0.006f, Body, 1f);
                Blob(b, top, new Vector3(0.015f, 0.015f, 0.015f), Body);
            }
        }

        // A one-humped desert camel with long, knobbly legs and a curved neck.
        //   grazing - the long neck reaches down to nibble low plants
        private static void BuildCamel(MeshBuilder b, bool grazing)
        {
            FourLegs(b, 0.22f, 0.5f, 1.35f, 0.065f, Accent, false);
            Blob(b, new Vector3(0f, 1.55f, 0f), new Vector3(0.33f, 0.36f, 0.72f), Body);            // body
            Blob(b, new Vector3(0f, 1.45f, 0.05f), new Vector3(0.27f, 0.28f, 0.5f), Body);          // belly
            Blob(b, new Vector3(0f, 1.95f, -0.05f), new Vector3(0.24f, 0.3f, 0.32f), Body);         // hump
            Blob(b, new Vector3(0f, 1.6f, 0.5f), new Vector3(0.24f, 0.3f, 0.24f), Body);            // chest
            // Wide, soft foot pads
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                Blob(b, new Vector3(corner.x * 0.22f, 0.04f, corner.y * 0.5f + 0.03f), new Vector3(0.09f, 0.05f, 0.12f), Accent);
            }

            if (grazing)
            {
                Limb(b, new Vector3(0f, 1.6f, 0.6f), new Vector3(0f, 1.3f, 1.25f), 0.13f, Body, 0.85f);   // neck, reaching forward
                Limb(b, new Vector3(0f, 1.3f, 1.25f), new Vector3(0f, 0.68f, 1.5f), 0.11f, Body, 0.85f);  // and down
                PlaceHead(new Vector3(0f, 0.55f, 1.55f), 55f);
            }
            else
            {
                Limb(b, new Vector3(0f, 1.6f, 0.6f), new Vector3(0f, 2.05f, 0.95f), 0.13f, Body, 0.85f);  // lower neck
                Limb(b, new Vector3(0f, 2.0f, 0.93f), new Vector3(0f, 2.3f, 1.05f), 0.11f, Body, 0.85f);  // upper neck
                PlaceHead(new Vector3(0f, 2.33f, 1.18f), 0f);
            }

            HeadBlob(b, Vector3.zero, new Vector3(0.1f, 0.12f, 0.25f), Body);                       // head
            HeadBlob(b, new Vector3(0f, -0.05f, 0.22f), new Vector3(0.08f, 0.08f, 0.06f), Dark);    // mouth
            for (int side = -1; side <= 1; side += 2)
            {
                HeadBlob(b, new Vector3(side * 0.08f, 0.12f, -0.1f), new Vector3(0.03f, 0.05f, 0.03f), Body); // ear
                HeadBlob(b, new Vector3(side * 0.09f, 0.05f, 0.02f), new Vector3(0.02f, 0.02f, 0.02f), Dark); // eye
            }
            Limb(b, new Vector3(0f, 1.7f, -0.72f), new Vector3(0f, 1.15f, -0.82f), 0.035f, Accent, 0.5f);  // tail
        }

        // An Indian elephant: two domes on the forehead, a back that slopes down to the tail, big ears,
        // thick column legs with pale toenails, a trunk curling down and two small white tusks
        private static void BuildElephant(MeshBuilder b)
        {
            // Column legs: thick, nearly straight, a little wider at the foot
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                Vector3 foot = new Vector3(corner.x * 0.42f, 0f, corner.y * 0.65f);
                Limb(b, foot + Vector3.up * 1.5f, foot, 0.21f, Body, 1.1f);
                for (int nail = -1; nail <= 1; nail++)
                {
                    Blob(b, foot + new Vector3(nail * 0.09f, 0.06f, 0.2f), new Vector3(0.045f, 0.04f, 0.03f), Light); // toenails
                }
            }
            Blob(b, new Vector3(0f, 1.85f, 0.25f), new Vector3(0.7f, 0.78f, 0.85f), Body);          // front body (the highest point)
            Blob(b, new Vector3(0f, 1.7f, -0.4f), new Vector3(0.66f, 0.7f, 0.75f), Body);           // back body, sloping down
            Blob(b, new Vector3(0f, 2.1f, 1.1f), new Vector3(0.46f, 0.5f, 0.42f), Body);            // head
            for (int side = -1; side <= 1; side += 2)
            {
                Blob(b, new Vector3(side * 0.17f, 2.5f, 1.12f), new Vector3(0.2f, 0.17f, 0.2f), Body);     // forehead dome
                TurnedBlob(b, new Vector3(side * 0.48f, 2.0f, 0.95f), new Vector3(0.07f, 0.42f, 0.34f),
                    Quaternion.Euler(0f, side * 15f, side * -8f), Accent);                                // ear, folded back a little
                Blob(b, new Vector3(side * 0.3f, 2.2f, 1.45f), new Vector3(0.04f, 0.04f, 0.04f), Dark);    // eye
                Limb(b, new Vector3(side * 0.18f, 1.72f, 1.4f), new Vector3(side * 0.24f, 1.48f, 1.72f), 0.055f, Light, 0.6f); // tusk
            }
            // The trunk, in pieces getting thinner, curling forward at the tip
            Vector3[] trunk =
            {
                new Vector3(0f, 1.95f, 1.45f), new Vector3(0f, 1.45f, 1.66f), new Vector3(0f, 1.0f, 1.72f),
                new Vector3(0f, 0.62f, 1.7f), new Vector3(0f, 0.4f, 1.8f)
            };
            float trunkRadius = 0.15f;
            for (int i = 0; i < trunk.Length - 1; i++)
            {
                Limb(b, trunk[i], trunk[i + 1], trunkRadius, Body, 0.8f);
                trunkRadius *= 0.8f;
            }
            Limb(b, new Vector3(0f, 1.85f, -1.05f), new Vector3(0f, 1.1f, -1.18f), 0.045f, Body, 0.5f);  // tail
            Blob(b, new Vector3(0f, 1.07f, -1.19f), new Vector3(0.03f, 0.07f, 0.03f), Dark);              // tail tuft
        }

        // A chital (spotted deer): slim legs, white spots on a golden-brown coat, branching antlers.
        //   grazing - the head is down in the grass
        private static void BuildDeer(MeshBuilder b, bool grazing)
        {
            FourLegs(b, 0.14f, 0.36f, 0.78f, 0.032f, Body, true);
            Blob(b, new Vector3(0f, 0.95f, 0f), new Vector3(0.19f, 0.21f, 0.46f), Body);            // body
            Blob(b, new Vector3(0f, 0.97f, -0.3f), new Vector3(0.17f, 0.19f, 0.18f), Body);         // haunch
            Blob(b, new Vector3(0f, 0.85f, 0f), new Vector3(0.15f, 0.12f, 0.38f), Light);           // pale belly
            // White spots in rows along both sides
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 6; i++)
                {
                    float z = -0.32f + i * 0.13f;
                    Blob(b, new Vector3(side * 0.18f, 1.02f, z), new Vector3(0.02f, 0.035f, 0.035f), Light);
                    Blob(b, new Vector3(side * 0.165f, 0.9f, z + 0.06f), new Vector3(0.02f, 0.03f, 0.03f), Light);
                }
            }

            if (grazing)
            {
                Limb(b, new Vector3(0f, 1.0f, 0.36f), new Vector3(0f, 0.36f, 0.72f), 0.075f, Body, 0.75f); // neck, reaching down
                PlaceHead(new Vector3(0f, 0.26f, 0.78f), 70f);
            }
            else
            {
                Limb(b, new Vector3(0f, 1.0f, 0.36f), new Vector3(0f, 1.38f, 0.55f), 0.075f, Body, 0.75f); // neck
                PlaceHead(new Vector3(0f, 1.42f, 0.66f), 5f);
            }

            HeadBlob(b, Vector3.zero, new Vector3(0.07f, 0.08f, 0.16f), Body);                      // head
            HeadBlob(b, new Vector3(0f, -0.04f, 0.14f), new Vector3(0.04f, 0.04f, 0.04f), Dark);    // nose
            for (int side = -1; side <= 1; side += 2)
            {
                HeadBlob(b, new Vector3(side * 0.1f, 0.08f, -0.08f), new Vector3(0.06f, 0.025f, 0.04f), Body);  // ear
                HeadBlob(b, new Vector3(side * 0.06f, 0.03f, 0.04f), new Vector3(0.015f, 0.015f, 0.015f), Dark); // eye
                // Antler: a main beam and one branch
                Vector3 root = new Vector3(side * 0.04f, 0.06f, -0.06f);
                Vector3 tip = new Vector3(side * 0.14f, 0.48f, -0.14f);
                HeadLimb(b, root, tip, 0.016f, Accent);
                Vector3 fork = Vector3.Lerp(root, tip, 0.45f);
                HeadLimb(b, fork, fork + new Vector3(0f, 0.15f, 0.12f), 0.012f, Accent);
            }
            Limb(b, new Vector3(0f, 1.02f, -0.46f), new Vector3(0f, 0.85f, -0.55f), 0.03f, Light, 0.6f);  // short white tail
        }

        // A grey langur sitting on the ground, with a black face and a very long tail curling up behind
        private static void BuildMonkey(MeshBuilder b)
        {
            Blob(b, new Vector3(0f, 0.38f, 0f), new Vector3(0.17f, 0.27f, 0.16f), Body);             // body
            Blob(b, new Vector3(0f, 0.55f, 0.02f), new Vector3(0.15f, 0.12f, 0.13f), Body);          // shoulders
            for (int side = -1; side <= 1; side += 2)
            {
                Blob(b, new Vector3(side * 0.11f, 0.13f, 0.1f), new Vector3(0.08f, 0.08f, 0.16f), Body);          // folded leg
                Limb(b, new Vector3(side * 0.15f, 0.55f, 0.03f), new Vector3(side * 0.14f, 0.32f, 0.14f), 0.038f, Body); // upper arm
                Limb(b, new Vector3(side * 0.14f, 0.32f, 0.14f), new Vector3(side * 0.12f, 0.15f, 0.18f), 0.03f, Body);  // forearm
                Blob(b, new Vector3(side * 0.12f, 0.13f, 0.19f), new Vector3(0.04f, 0.03f, 0.05f), Dark);          // hand
            }
            Blob(b, new Vector3(0f, 0.72f, 0.02f), new Vector3(0.12f, 0.12f, 0.12f), Body);          // head
            Blob(b, new Vector3(0f, 0.71f, 0.1f), new Vector3(0.075f, 0.085f, 0.05f), Dark);         // black face
            // The long tail: down behind, along the ground, then curling up, thinner towards the tip
            Limb(b, new Vector3(0f, 0.15f, -0.12f), new Vector3(0f, 0.05f, -0.45f), 0.032f, Body, 0.9f);
            Limb(b, new Vector3(0f, 0.05f, -0.45f), new Vector3(0f, 0.15f, -0.8f), 0.029f, Body, 0.9f);
            Limb(b, new Vector3(0f, 0.15f, -0.8f), new Vector3(0f, 0.45f, -0.95f), 0.026f, Body, 0.6f);
        }

        // A yak: a big, low, dark body with a high shoulder hump, a long shaggy skirt of hair hanging almost
        // to the ground, short legs, wide pale horns curving up, and a bushy tail.
        //   grazing - the head is down in the grass
        private static void BuildYak(MeshBuilder b, bool grazing)
        {
            const int skirtTufts = 9;        // hanging tufts of hair along each flank
            FourLegs(b, 0.22f, 0.45f, 0.62f, 0.075f, Body, true);
            Blob(b, new Vector3(0f, 0.92f, 0.02f), new Vector3(0.38f, 0.36f, 0.66f), Body);          // body
            Blob(b, new Vector3(0f, 1.18f, 0.32f), new Vector3(0.3f, 0.26f, 0.3f), Body);            // high shoulder hump
            Blob(b, new Vector3(0f, 0.95f, -0.45f), new Vector3(0.32f, 0.3f, 0.24f), Body);          // rump

            // The shaggy skirt: long tufts of hair hanging from the flanks and belly, almost to the ground
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < skirtTufts; i++)
                {
                    float z = Mathf.Lerp(-0.5f, 0.55f, i / (skirtTufts - 1f));
                    float drop = 0.2f + 0.04f * Mathf.Sin(i * 1.7f);            // tufts are not all the same length
                    Blob(b, new Vector3(side * 0.3f, 0.7f - drop * 0.5f, z), new Vector3(0.1f, 0.24f + drop * 0.5f, 0.09f), Body);
                }
            }
            Blob(b, new Vector3(0f, 0.55f, 0.05f), new Vector3(0.28f, 0.2f, 0.5f), Body);            // hair under the belly

            if (grazing)
            {
                Limb(b, new Vector3(0f, 0.95f, 0.55f), new Vector3(0f, 0.4f, 0.85f), 0.17f, Body, 0.75f);
                PlaceHead(new Vector3(0f, 0.3f, 0.9f), 70f);
            }
            else
            {
                Blob(b, new Vector3(0f, 0.86f, 0.62f), new Vector3(0.2f, 0.26f, 0.2f), Body);       // neck under the hump
                PlaceHead(new Vector3(0f, 0.9f, 0.82f), 15f);
            }

            HeadBlob(b, Vector3.zero, new Vector3(0.16f, 0.17f, 0.22f), Body);                     // head
            HeadBlob(b, new Vector3(0f, -0.06f, 0.18f), new Vector3(0.11f, 0.1f, 0.09f), Dark);    // muzzle
            HeadBlob(b, new Vector3(0f, 0.12f, 0.02f), new Vector3(0.13f, 0.08f, 0.12f), Body);    // shaggy forelock
            for (int side = -1; side <= 1; side += 2)
            {
                // Horns: out to the side first, then curving up and a little forward
                HeadLimb(b, new Vector3(side * 0.12f, 0.1f, -0.04f), new Vector3(side * 0.3f, 0.14f, -0.02f), 0.04f, Accent);
                HeadLimb(b, new Vector3(side * 0.3f, 0.14f, -0.02f), new Vector3(side * 0.34f, 0.32f, 0.05f), 0.028f, Accent);
                HeadBlob(b, new Vector3(side * 0.17f, 0.02f, -0.06f), new Vector3(0.07f, 0.035f, 0.05f), Body); // ear
                HeadBlob(b, new Vector3(side * 0.11f, 0.05f, 0.1f), new Vector3(0.02f, 0.02f, 0.02f), Dark);    // eye
            }
            Limb(b, new Vector3(0f, 1.0f, -0.66f), new Vector3(0f, 0.55f, -0.78f), 0.04f, Body, 0.8f); // tail
            Blob(b, new Vector3(0f, 0.45f, -0.8f), new Vector3(0.1f, 0.2f, 0.09f), Body);            // bushy tail end
        }

        // A one-horned rhino: a huge, low, barrel body; thick skin that hangs in heavy folds at the shoulders and
        // hips like plates of armour; short, thick legs; a long head held low with one thick horn on the nose;
        // small tube-shaped ears and a thin tail. Body is grey, the skin folds a slightly darker grey (Light slot),
        // the horn a brownish grey (Accent).
        //   grazing - the head is down in the grass
        private static void BuildRhino(MeshBuilder b, bool grazing)
        {
            const int foldBumps = 5;          // little round "rivets" on each shoulder and hip plate (like the real skin)
            FourLegs(b, 0.3f, 0.55f, 0.55f, 0.1f, Body, true);
            Blob(b, new Vector3(0f, 0.98f, 0f), new Vector3(0.45f, 0.42f, 0.8f), Body);             // barrel body
            Blob(b, new Vector3(0f, 1.1f, 0.42f), new Vector3(0.42f, 0.36f, 0.32f), Body);          // big shoulders
            Blob(b, new Vector3(0f, 1.02f, -0.52f), new Vector3(0.4f, 0.38f, 0.3f), Body);          // rump
            Blob(b, new Vector3(0f, 0.72f, 0.02f), new Vector3(0.36f, 0.22f, 0.6f), Body);          // low belly

            for (int side = -1; side <= 1; side += 2)
            {
                // The "armour": a shoulder plate and a hip plate, each with a deep fold line in front of it
                TurnedBlob(b, new Vector3(side * 0.36f, 1.0f, 0.36f), new Vector3(0.12f, 0.36f, 0.26f),
                    Quaternion.Euler(0f, 0f, side * -8f), Light);                                       // shoulder plate
                TurnedBlob(b, new Vector3(side * 0.35f, 0.98f, -0.5f), new Vector3(0.12f, 0.34f, 0.26f),
                    Quaternion.Euler(0f, 0f, side * -8f), Light);                                       // hip plate
                Blob(b, new Vector3(side * 0.42f, 0.98f, 0.12f), new Vector3(0.05f, 0.3f, 0.04f), Dark);  // fold behind the shoulder
                Blob(b, new Vector3(side * 0.42f, 0.96f, -0.26f), new Vector3(0.05f, 0.28f, 0.04f), Dark); // fold in front of the hip
                for (int i = 0; i < foldBumps; i++)
                {
                    float y = 0.82f + i * 0.08f;
                    Blob(b, new Vector3(side * 0.47f, y, 0.36f + 0.04f * Mathf.Sin(i)), new Vector3(0.025f, 0.025f, 0.025f), Light); // shoulder rivets
                    Blob(b, new Vector3(side * 0.46f, y, -0.5f + 0.04f * Mathf.Cos(i)), new Vector3(0.025f, 0.025f, 0.025f), Light); // hip rivets
                }
            }

            if (grazing)
            {
                Limb(b, new Vector3(0f, 1.0f, 0.65f), new Vector3(0f, 0.45f, 0.98f), 0.24f, Body, 0.75f); // thick neck, reaching down
                Blob(b, new Vector3(0f, 0.82f, 0.74f), new Vector3(0.3f, 0.22f, 0.12f), Light);       // neck fold
                PlaceHead(new Vector3(0f, 0.34f, 1.08f), 60f);
            }
            else
            {
                Blob(b, new Vector3(0f, 0.95f, 0.74f), new Vector3(0.3f, 0.3f, 0.2f), Light);         // neck fold
                PlaceHead(new Vector3(0f, 0.85f, 1.0f), 25f);                                         // the head is always held low
            }

            HeadBlob(b, new Vector3(0f, 0f, 0.05f), new Vector3(0.2f, 0.2f, 0.34f), Body);          // long head
            HeadBlob(b, new Vector3(0f, -0.05f, 0.34f), new Vector3(0.14f, 0.12f, 0.1f), Body);     // broad upper lip
            // The one horn: thick at the base on the nose, curving slightly back to a blunt tip
            HeadLimb(b, new Vector3(0f, 0.08f, 0.3f), new Vector3(0f, 0.28f, 0.33f), 0.07f, Accent);
            HeadLimb(b, new Vector3(0f, 0.28f, 0.33f), new Vector3(0f, 0.36f, 0.27f), 0.04f, Accent);
            for (int side = -1; side <= 1; side += 2)
            {
                HeadLimb(b, new Vector3(side * 0.1f, 0.14f, -0.2f), new Vector3(side * 0.15f, 0.32f, -0.24f), 0.045f, Body); // tube ear
                HeadBlob(b, new Vector3(side * 0.16f, 0.33f, -0.24f), new Vector3(0.03f, 0.04f, 0.03f), Dark);              // ear fringe
                HeadBlob(b, new Vector3(side * 0.15f, 0.04f, 0.05f), new Vector3(0.02f, 0.02f, 0.02f), Dark);               // small eye
            }
            Limb(b, new Vector3(0f, 1.05f, -0.8f), new Vector3(0f, 0.62f, -0.88f), 0.035f, Body, 0.6f); // thin tail
            Blob(b, new Vector3(0f, 0.58f, -0.88f), new Vector3(0.03f, 0.06f, 0.03f), Dark);        // tail tuft
        }

        // A Bengal tiger standing with its head up: a long, strong orange body with black stripes down its sides
        // and over its back, a white belly, a round head with white cheeks and small round ears, padded paws
        // and a long striped tail curving up at the end.
        // Body = orange coat, Accent and Light = the white belly and face, Dark = the stripes, nose and eyes.
        private static void BuildTiger(MeshBuilder b)
        {
            const float bodyY = 0.85f;                                  // the middle of the body (meters up)
            Vector3 bodyRadii = new Vector3(0.24f, 0.26f, 0.7f);       // half the body's width, height and length
            const int sideStripes = 8;                                  // stripes down each side
            const int backStripes = 6;                                  // stripes over the back
            const int tailRings = 5;                                    // black rings around the tail

            FourLegs(b, 0.17f, 0.5f, 0.6f, 0.07f, Body, false);
            Blob(b, new Vector3(0f, bodyY, 0f), bodyRadii, Body);                                 // body
            Blob(b, new Vector3(0f, bodyY + 0.05f, 0.42f), new Vector3(0.24f, 0.25f, 0.28f), Body); // strong shoulders
            Blob(b, new Vector3(0f, bodyY - 0.14f, 0.02f), new Vector3(0.18f, 0.13f, 0.55f), Accent); // white belly

            // Black stripes down both sides, following the curve of the body so they lie on the fur
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < sideStripes; i++)
                {
                    float z = Mathf.Lerp(-0.55f, 0.5f, i / (sideStripes - 1f));
                    float along = z / bodyRadii.z;
                    float surfaceX = bodyRadii.x * Mathf.Sqrt(Mathf.Max(0f, 1f - along * along));
                    TurnedBlob(b, new Vector3(side * surfaceX * 0.97f, bodyY + 0.04f, z), new Vector3(0.025f, 0.17f, 0.03f),
                        Quaternion.Euler(0f, 0f, side * -18f), Dark);
                }
            }
            for (int i = 0; i < backStripes; i++)
            {
                float z = Mathf.Lerp(-0.5f, 0.45f, i / (backStripes - 1f));
                float along = z / bodyRadii.z;
                float surfaceY = bodyY + bodyRadii.y * Mathf.Sqrt(Mathf.Max(0f, 1f - along * along));
                Blob(b, new Vector3(0f, surfaceY - 0.02f, z), new Vector3(0.15f, 0.025f, 0.03f), Dark); // across the back
            }

            Blob(b, new Vector3(0f, bodyY + 0.08f, 0.62f), new Vector3(0.17f, 0.19f, 0.18f), Body);  // neck
            PlaceHead(new Vector3(0f, bodyY + 0.2f, 0.8f), 0f);
            HeadBlob(b, Vector3.zero, new Vector3(0.17f, 0.16f, 0.17f), Body);                        // round head
            HeadBlob(b, new Vector3(0f, -0.05f, 0.14f), new Vector3(0.1f, 0.07f, 0.08f), Light);      // white muzzle
            HeadBlob(b, new Vector3(0f, -0.01f, 0.21f), new Vector3(0.035f, 0.025f, 0.02f), Dark);    // nose
            for (int side = -1; side <= 1; side += 2)
            {
                HeadBlob(b, new Vector3(side * 0.13f, -0.05f, 0.05f), new Vector3(0.07f, 0.08f, 0.08f), Light); // white cheek ruff
                HeadBlob(b, new Vector3(side * 0.12f, 0.14f, -0.03f), new Vector3(0.05f, 0.05f, 0.025f), Body); // round ear
                HeadBlob(b, new Vector3(side * 0.12f, 0.14f, -0.015f), new Vector3(0.03f, 0.03f, 0.015f), Light); // white inside the ear
                HeadBlob(b, new Vector3(side * 0.065f, 0.04f, 0.14f), new Vector3(0.022f, 0.018f, 0.015f), Dark); // eye
                HeadBlob(b, new Vector3(side * 0.06f, 0.12f, 0.1f), new Vector3(0.012f, 0.04f, 0.04f), Dark);      // stripe above the eye
            }

            // The long tail: down from the rump, then curving up, with black rings and a black tip
            Vector3 root = new Vector3(0f, bodyY + 0.1f, -0.68f);
            Vector3 bend = new Vector3(0f, 0.5f, -1.0f);
            Vector3 tip = new Vector3(0f, 0.72f, -1.32f);
            Limb(b, root, bend, 0.045f, Body, 0.85f);
            Limb(b, bend, tip, 0.038f, Body, 0.8f);
            for (int i = 1; i <= tailRings; i++)
            {
                float t = i / (tailRings + 1f);
                Vector3 ring = t < 0.5f ? Vector3.Lerp(root, bend, t * 2f) : Vector3.Lerp(bend, tip, (t - 0.5f) * 2f);
                Blob(b, ring, new Vector3(0.05f, 0.03f, 0.05f), Dark);
            }
            Blob(b, tip, new Vector3(0.04f, 0.05f, 0.04f), Dark); // black tip
        }

        // A colour from 0..1 values
        private static Color Rgb(float r, float g, float b) { return new Color(r, g, b, 1f); }
    }
}
