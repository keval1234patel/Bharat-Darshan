using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // Trees and plants beside the road (the rest of HighwayBuilder is in HighwayBuilder.cs and HighwayBuilder.Regions.cs).
    // Real Indian trees, each with its own shape, so the countryside feels natural instead of copy-pasted:
    //   - neem       : a rounded, airy crown of dusty olive leaves
    //   - mango      : short trunk, a dense, deep-green dome
    //   - banyan     : a huge, wide crown with roots hanging down from the branches to the ground
    //   - peepal     : wide and tall, fresh bright leaves
    //   - ashoka     : a tall, narrow green column (planted along many Indian roads)
    //   - eucalyptus : a tall, pale, thin trunk with a light, sparse crown
    //   - gulmohar   : an umbrella of spreading branches covered in flame-red flowers
    //   - amaltas    : yellow flower chains hanging from the crown
    //   - sal        : the tall, straight tree of the central Indian forests
    //   - babul / khejri : crooked thorny trees with flat, thin, umbrella crowns (dry land and desert)
    //   - toddy palm, coconut palm and banana plants, with fronds that arch and taper like real leaves
    //   - bushes in clumps, and grass tufts along the verge
    // Every tree is a little different: size, lean, trunk bend, crown shape and leaf shades all vary,
    // and the lower, shaded part of a crown is darker than its sunlit top, as in real light.
    public static partial class HighwayBuilder
    {
        // ---------- Extra tree mesh slots (0-5 are in HighwayBuilder.cs) ----------

        // Deep blue-green (mango), dusty olive (neem, khejri), fresh yellow-green (young leaves, peepal),
        // flame-red and golden flowers, dry brown leaves (old palm fronds, dry grass), and pale bark (eucalyptus)
        private const int TreeLeavesDeep = 6, TreeLeavesOlive = 7, TreeLeavesFresh = 8, TreeFlowerRed = 9,
            TreeFlowerYellow = 10, TreeLeavesDry = 11, TreeBarkPale = 12;

        // See-through leaf cards on the outside of crowns: a fresh green, a deep green (mango, sal) and a dusty olive (neem)
        private const int TreeLeafCards = 14, TreeLeafCardsDeep = 15, TreeLeafCardsOlive = 16;

        // Number of material slots of a tree mesh (see TreeMaterials)
        internal const int TreeSlotCount = 17; // slot 13 is the prayer-flag blue (HighwayBuilder.Mountains.cs)

        // Colours of the deep and olive leaf cards (multiplied with the leaf picture)
        private static readonly Color DeepCardTint = new Color(0.62f, 0.8f, 0.66f);
        private static readonly Color OliveCardTint = new Color(1.05f, 1f, 0.62f);

        // ---------- Leaf cards and soft crown light ----------
        private const float CrownSoftness = 0.72f;      // how much a crown lights like one round shape (0..1)
        private const float CardsPerClump = 2.6f;       // leaf cards per leaf clump on near trees
        private const float FarCardShare = 0.35f;       // far trees get this share of the cards
        private const float CardSizeShare = 1.15f;      // a card's half-size compared with one clump
        private const float CardOutwardTilt = 0.55f;    // 0 = cards lie flat on the crown, 1 = they stick straight out

        // Colours of the extra leaf shades: multiplied with the leaf texture, so the leafy pattern stays
        private static readonly Color DeepLeafTint = new Color(0.55f, 0.72f, 0.6f);
        private static readonly Color OliveLeafTint = new Color(1.02f, 0.96f, 0.58f);
        private static readonly Color FreshLeafTint = new Color(1.15f, 1.2f, 0.7f);

        // Colours of the plain (untextured) extra materials
        private static readonly Color FlowerRedColor = new Color(0.68f, 0.17f, 0.07f);
        private static readonly Color FlowerYellowColor = new Color(0.86f, 0.68f, 0.12f);

        // Plain materials (flowers, dry leaves, pale bark) are matt, like petals and bark, never shiny
        private const float PlainSmoothness = 0.15f;
        private static readonly Color DryLeafColor = new Color(0.6f, 0.47f, 0.28f);
        private static readonly Color PaleBarkColor = new Color(0.8f, 0.76f, 0.68f);

        // The tree materials made for a theme (made once, then shared by every chunk)
        private static WorldTheme treePaletteTheme;
        private static Material[] treePalette;

        // The materials of a tree mesh, in slot order (also used by the road split scenery).
        // The extra shades are copies of the theme's leaf and bark materials with a different colour.
        internal static Material[] TreeMaterials(WorldTheme theme)
        {
            if (treePalette != null && treePaletteTheme == theme) return treePalette; // already made

            Material[] materials = new Material[TreeSlotCount];
            materials[TreeBark] = theme.bark;
            materials[TreeLeavesDark] = theme.leavesDark;
            materials[TreeLeavesLight] = theme.leavesLight;
            materials[TreeTrunkWhite] = theme.lanePaint;
            materials[TreeTrunkRed] = theme.trunkPaintRed;
            materials[TreeWire] = theme.darkMetal;
            materials[TreeLeavesDeep] = TintedCopy(theme.leavesDark, DeepLeafTint, "LeavesDeep", false);
            materials[TreeLeavesOlive] = TintedCopy(theme.leavesLight, OliveLeafTint, "LeavesOlive", false);
            materials[TreeLeavesFresh] = TintedCopy(theme.leavesLight, FreshLeafTint, "LeavesFresh", false);
            materials[TreeFlowerRed] = TintedCopy(theme.leavesLight, FlowerRedColor, "FlowerRed", true);
            materials[TreeFlowerYellow] = TintedCopy(theme.leavesLight, FlowerYellowColor, "FlowerYellow", true);
            materials[TreeLeavesDry] = TintedCopy(theme.leavesLight, DryLeafColor, "LeavesDry", true);
            materials[TreeBarkPale] = TintedCopy(theme.bark, PaleBarkColor, "BarkPale", true);
            materials[TreeFlagBlue] = TintedCopy(theme.leavesLight, FlagBlueColor, "FlagBlue", true);

            // Leaf cards: older themes without the card material use the plain light leaves (still fine, just solid)
            Material cards = theme.leafCards != null ? theme.leafCards : theme.leavesLight;
            materials[TreeLeafCards] = cards;
            materials[TreeLeafCardsDeep] = theme.leafCards != null ? TintedCopy(cards, DeepCardTint, "LeafCardsDeep", false) : theme.leavesDark;
            materials[TreeLeafCardsOlive] = theme.leafCards != null ? TintedCopy(cards, OliveCardTint, "LeafCardsOlive", false) : cards;

            treePaletteTheme = theme;
            treePalette = materials;
            return materials;
        }

        // A copy of a material with another colour.
        //   plain - true drops the colour texture, so the colour shows as it is (flowers, dry leaves, pale bark)
        private static Material TintedCopy(Material source, Color color, string name, bool plain)
        {
            if (source == null) return null; // an older theme without this material: the slot stays empty
            Material copy = new Material(source) { name = name, hideFlags = HideFlags.DontSave };
            copy.SetColor("_BaseColor", color);
            if (plain)
            {
                copy.SetTexture("_BaseMap", Texture2D.whiteTexture);
                copy.SetFloat("_Smoothness", PlainSmoothness);
            }
            return copy;
        }

        // ---------- Kinds of tree ----------

        // The broad-leaved trees (palms, banana and khejri have their own builders)
        // Deodar, Pine, Poplar and Bamboo are the hill trees (built in HighwayBuilder.Mountains.cs)
        internal enum TreeKind { Neem, Mango, Banyan, Peepal, Ashoka, Eucalyptus, Gulmohar, Amaltas, Sal, Babul, Deodar, Pine, Poplar, Bamboo }

        // How common each kind is in each region, in TreeKind order (relative weights)
        //                                                   Neem Mango Banyan Peepal Ashoka Euca Gulm Amal  Sal Babul Deod Pine Popl Bamb
        private static readonly float[] PlainsTreeMix     = { 28,  18,    8,     8,    10,   12,   7,   5,    0,   4,    0,   0,   0,   0 };
        private static readonly float[] ForestTreeMix     = { 10,  14,   10,     5,     0,    0,   5,   8,   48,   0,    0,   0,   0,   0 };
        private static readonly float[] DeccanTreeMix     = { 30,  14,   10,     5,     4,    5,  10,   6,    0,  16,    0,   0,   0,   0 };
        private static readonly float[] TropicalTreeMix   = { 14,  30,   12,     8,    12,    0,  16,   8,    0,   0,    0,   0,   0,   0 };
        private static readonly float[] DesertTreeMix     = { 30,   0,    0,     5,     0,   10,   0,   5,    0,  50,    0,   0,   0,   0 };
        private static readonly float[] MountainTreeMix   = {  0,   0,    0,     4,     0,    4,   0,   0,   12,   0,   36,  30,   4,  10 };
        private static readonly float[] ColdDesertTreeMix = {  0,   0,    0,     0,     0,    0,   0,   0,    0,   0,    0,   0, 100,   0 };

        // Along an avenue, this share of trees is the side's main kind (stretches of the same tree look planted)
        private const double AvenueMainKindShare = 0.6;

        // ---------- Detail ----------

        // Leaf clumps near the road, and the simpler ones far away (there are many far trees)
        private const int ClumpRings = 5, ClumpSegments = 8;
        private const int FarClumpRings = 4, FarClumpSegments = 7;
        private const float FarClumpShare = 0.6f;        // far trees have this share of the clumps
        private const float ClumpLumpiness = 0.16f;      // how bumpy a clump is (like a bunch of leaves)
        private const float LeafUvTile = 1.5f;           // texture size on leaves (meters)
        private const float CrownCoreShare = 0.68f;      // the dark core fills this share of the crown, so no gaps show
        private const int TrunkSegments = 8, FarTrunkSegments = 6, BranchSegments = 6;

        // Trees further than this from the road (meters) are built with less detail
        private const float FarTreeX = 24f;

        // Lime paint on avenue trunks: white up to this height, then a red band (meters)
        private const float TrunkPaintHeight = 1.1f;
        private const float TrunkRedBandHeight = 0.18f;
        private const float TrunkPaintGrow = 1.08f;      // the paint is a touch wider than the bark under it

        // ---------- Verge plants ----------

        // Grass tufts per side of a chunk, and the blades in each
        private const int GrassTuftsPerSide = 14;
        private const int DesertGrassTuftsPerSide = 6;
        private const int MinGrassBlades = 5, MaxGrassBlades = 8;

        // Far trees sometimes stand together in small groves: chance a tree stands near the one before it, and how near (meters)
        private const double GroveChance = 0.4;
        private const float GroveSpread = 5f;

        // ------------------------------------------------------------------
        // Choosing a tree
        // ------------------------------------------------------------------

        // The mix of trees for a region
        private static float[] TreeMixFor(ScenicRegion region)
        {
            switch (region)
            {
                case ScenicRegion.Forest: return ForestTreeMix;
                case ScenicRegion.Deccan: return DeccanTreeMix;
                case ScenicRegion.Tropical: return TropicalTreeMix;
                case ScenicRegion.Desert: return DesertTreeMix;
                case ScenicRegion.Mountain: return MountainTreeMix;
                case ScenicRegion.ColdDesert: return ColdDesertTreeMix;
                default: return PlainsTreeMix;
            }
        }

        // Picks a kind of tree at random, using how common each kind is in the region
        internal static TreeKind PickTreeKind(System.Random random, ScenicRegion region)
        {
            float[] mix = TreeMixFor(region);
            float total = 0f;
            foreach (float weight in mix) total += weight;
            float pick = (float)random.NextDouble() * total;
            for (int i = 0; i < mix.Length; i++)
            {
                pick -= mix[i];
                if (pick <= 0f) return (TreeKind)i;
            }
            return TreeKind.Neem; // only reached through rounding
        }

        // Adds one broad-leaved tree of a kind typical for the region.
        //   scale   - 1 = an ordinary tree
        //   painted - adds the white lime paint and red band of Indian highway trees
        //   far     - a far-away tree: built with less detail
        //   kind    - a chosen kind; null picks one for the region
        internal static void AddTree(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted,
            ScenicRegion region = ScenicRegion.Plains, bool far = false, TreeKind? kind = null)
        {
            switch (kind ?? PickTreeKind(random, region))
            {
                case TreeKind.Mango: AddMango(builder, random, basePosition, scale, painted, far); break;
                case TreeKind.Banyan: AddBanyan(builder, random, basePosition, scale, painted, far, true); break;
                case TreeKind.Peepal: AddBanyan(builder, random, basePosition, scale, painted, far, false); break;
                case TreeKind.Ashoka: AddAshoka(builder, random, basePosition, scale, painted, far); break;
                case TreeKind.Eucalyptus: AddEucalyptus(builder, random, basePosition, scale, painted, far); break;
                case TreeKind.Gulmohar: AddGulmohar(builder, random, basePosition, scale, painted, far); break;
                case TreeKind.Amaltas: AddAmaltas(builder, random, basePosition, scale, painted, far); break;
                case TreeKind.Sal: AddSal(builder, random, basePosition, scale, painted, far); break;
                case TreeKind.Babul: AddKhejri(builder, random, basePosition, scale, far); break;
                case TreeKind.Deodar: AddDeodar(builder, random, basePosition, scale, far); break;
                case TreeKind.Pine: AddPine(builder, random, basePosition, scale, far); break;
                case TreeKind.Poplar: AddPoplar(builder, random, basePosition, scale, far); break;
                case TreeKind.Bamboo: AddBamboo(builder, random, basePosition, scale, far); break;
                default: AddNeem(builder, random, basePosition, scale, painted, far); break;
            }
        }

        // ------------------------------------------------------------------
        // The kinds of tree
        // ------------------------------------------------------------------

        // Neem: a medium trunk, a few branches and a rounded, airy crown of dusty olive leaves
        private static void AddNeem(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted, bool far)
        {
            float trunkHeight = RandomRange(random, 2.0f, 2.7f) * scale;
            float radius = 0.2f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, trunkHeight, radius, radius * 0.6f, TreeBark, painted, far, 6f);
            AddBranches(builder, random, top, 3, 35f, 50f, 1.4f * scale, radius * 0.55f, TreeBark, far);
            Vector3 radii = new Vector3(2.6f, 1.8f, 2.6f) * (scale * RandomRange(random, 0.9f, 1.1f));
            AddCrown(builder, random, top + Vector3.up * (1.3f * scale), radii, 10, 1.05f * scale, 0.85f,
                TreeLeavesDark, TreeLeavesOlive, TreeLeavesLight, far);
        }

        // Mango (and tamarind): a short, thick trunk and a dense, deep-green dome that reaches low
        private static void AddMango(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted, bool far)
        {
            float trunkHeight = RandomRange(random, 1.6f, 2.1f) * scale;
            float radius = 0.25f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, trunkHeight, radius, radius * 0.65f, TreeBark, painted, far, 4f);
            AddBranches(builder, random, top, 4, 40f, 60f, 1.5f * scale, radius * 0.5f, TreeBark, far);
            Vector3 radii = new Vector3(2.9f, 2.3f, 2.9f) * (scale * RandomRange(random, 0.9f, 1.1f));
            AddCrown(builder, random, top + Vector3.up * (1.5f * scale), radii, 12, 1.25f * scale, 0.9f,
                TreeLeavesDeep, TreeLeavesDeep, TreeLeavesDark, far);
        }

        // Banyan (with hanging roots) or peepal (without): a thick trunk, strong spreading branches and a huge, wide crown
        private static void AddBanyan(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted, bool far,
            bool hangingRoots)
        {
            float trunkHeight = RandomRange(random, 2.2f, 2.7f) * scale;
            float radius = (hangingRoots ? 0.4f : 0.32f) * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, trunkHeight, radius, radius * 0.7f, TreeBark, painted, far, 3f);

            // The banyan's branches spread out almost flat; the peepal's reach up more
            float minTilt = hangingRoots ? 60f : 40f, maxTilt = hangingRoots ? 75f : 55f;
            AddBranches(builder, random, top, 5, minTilt, maxTilt, 2.4f * scale, radius * 0.45f, TreeBark, far);

            Vector3 radii = hangingRoots ? new Vector3(4.2f, 2.1f, 4.2f) : new Vector3(3.4f, 2.6f, 3.4f);
            radii *= scale * RandomRange(random, 0.9f, 1.1f);
            Vector3 crownCenter = top + Vector3.up * (1.4f * scale);
            int sunSlot = hangingRoots ? TreeLeavesLight : TreeLeavesFresh;
            AddCrown(builder, random, crownCenter, radii, 16, 1.3f * scale, 0.78f, TreeLeavesDeep, TreeLeavesDark, sunSlot, far);

            if (hangingRoots) AddHangingRoots(builder, random, basePosition, crownCenter, radii, scale, far);
        }

        // The banyan's roots: thin ropes hanging from under the crown down to the ground (a few already thick pillars)
        private static void AddHangingRoots(MeshBuilder builder, System.Random random, Vector3 basePosition, Vector3 crownCenter,
            Vector3 radii, float scale, bool far)
        {
            const float rootReach = 0.8f;      // roots hang from up to this share of the crown's width
            const float pillarChance = 0.25f;  // chance a root has grown into a thick pillar
            const int rootSegments = 4;
            int count = far ? random.Next(3, 5) : random.Next(5, 9);
            float hangFrom = crownCenter.y - radii.y * 0.55f; // just under the leaves
            for (int i = 0; i < count; i++)
            {
                float angle = RandomRange(random, 0f, Mathf.PI * 2f);
                float reach = RandomRange(random, 0.35f, rootReach);
                Vector3 foot = new Vector3(basePosition.x + Mathf.Cos(angle) * radii.x * reach, basePosition.y,
                    basePosition.z + Mathf.Sin(angle) * radii.z * reach);
                bool pillar = random.NextDouble() < pillarChance;
                float rootRadius = (pillar ? RandomRange(random, 0.1f, 0.14f) : RandomRange(random, 0.035f, 0.06f)) * scale;
                // Thin roots end just above the ground; pillars have reached it
                float bottom = pillar ? foot.y : foot.y + RandomRange(random, 0.2f, 1.2f) * scale;
                builder.AddTaperedCylinder(new Vector3(foot.x, bottom, foot.z), rootRadius, rootRadius * 0.7f, hangFrom - bottom,
                    rootSegments, TreeBark);
            }
        }

        // Ashoka: a tall, narrow column of drooping dark leaves, like the rows planted along Indian roads
        private static void AddAshoka(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted, bool far)
        {
            float height = RandomRange(random, 6.5f, 8.5f) * scale;
            float baseRadius = RandomRange(random, 1.0f, 1.25f) * scale; // widest part of the column, near the bottom
            float radius = 0.13f * scale;
            AddTreeTrunk(builder, random, basePosition, height * 0.85f, radius, radius * 0.4f, TreeBark, painted, far, 1.5f);

            // Rings of clumps up the column, getting smaller towards the pointed top
            int firstVertex = builder.VertexCount;
            int levels = far ? 5 : 7;
            int clumpsPerLevel = far ? 2 : 3;
            float firstLevel = 1.1f * scale;
            for (int level = 0; level < levels; level++)
            {
                float share = level / (float)(levels - 1);               // 0 at the bottom ring, 1 at the top
                float y = firstLevel + share * (height - firstLevel - 0.6f * scale);
                float ringRadius = baseRadius * (1f - 0.75f * share) + 0.2f * scale;
                int slot = share < 0.35f ? TreeLeavesDeep : (share > 0.8f ? TreeLeavesLight : TreeLeavesDark);
                float turn = RandomRange(random, 0f, Mathf.PI * 2f);
                for (int i = 0; i < clumpsPerLevel; i++)
                {
                    float angle = turn + i * Mathf.PI * 2f / clumpsPerLevel;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ringRadius * 0.45f);
                    float size = ringRadius * RandomRange(random, 0.7f, 0.85f);
                    AddClump(builder, random, basePosition + Vector3.up * y + offset, new Vector3(size, size * 1.15f, size), slot, far);
                }
            }
            AddClump(builder, random, basePosition + Vector3.up * (height - 0.3f * scale), new Vector3(0.45f, 0.7f, 0.45f) * scale,
                TreeLeavesLight, far);

            // Light the whole column as one soft shape, and give it leafy edges
            Vector3 columnMiddle = basePosition + Vector3.up * (height * 0.5f);
            Vector3 columnRadii = new Vector3(baseRadius, height * 0.5f, baseRadius);
            builder.SoftenNormals(firstVertex, columnMiddle, CrownSoftness, columnRadii.y / columnRadii.x);
            int cards = Mathf.RoundToInt(levels * clumpsPerLevel * CardsPerClump * (far ? FarCardShare : 1f));
            AddLeafCards(builder, random, columnMiddle, columnRadii * 0.85f, cards, baseRadius * 0.6f, TreeLeafCardsDeep);
        }

        // Eucalyptus: a tall, pale, thin trunk that bends a little, and a light, sparse crown high up
        private static void AddEucalyptus(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted, bool far)
        {
            float height = RandomRange(random, 6f, 8.5f) * scale;
            float radius = 0.17f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, height, radius, radius * 0.4f, TreeBarkPale, painted, far, 3.5f);

            // Two side branches part-way up, each with a small leafy tuft
            Vector3 middle = Vector3.Lerp(basePosition, top, 0.68f);
            float yaw = RandomRange(random, 0f, 360f);
            for (int i = 0; i < 2; i++)
            {
                Quaternion direction = Quaternion.Euler(0f, yaw + i * 170f, 0f) * Quaternion.Euler(0f, 0f, RandomRange(random, 35f, 50f));
                Vector3 tip = AddLimb(builder, middle, direction, 1.4f * scale, radius * 0.4f, TreeBarkPale, BranchSegments);
                AddClump(builder, random, tip, new Vector3(0.8f, 0.6f, 0.8f) * scale, TreeLeavesOlive, far);
            }

            Vector3 radii = new Vector3(1.9f, 2.2f, 1.9f) * scale;
            AddCrown(builder, random, top + Vector3.down * (0.4f * scale), radii, 7, 0.8f * scale, 1f,
                TreeLeavesOlive, TreeLeavesOlive, TreeLeavesLight, far);
        }

        // Gulmohar: spreading branches holding a flat, wide umbrella of feathery leaves covered in flame-red flowers
        private static void AddGulmohar(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted, bool far)
        {
            const float flowerShare = 0.7f; // most leaf clumps carry some flowers
            float trunkHeight = RandomRange(random, 1.9f, 2.4f) * scale;
            float radius = 0.21f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, trunkHeight, radius, radius * 0.6f, TreeBark, painted, far, 5f);
            AddBranches(builder, random, top, 4, 55f, 70f, 2.3f * scale, radius * 0.5f, TreeBark, far);
            Vector3 radii = new Vector3(3.6f, 1.25f, 3.6f) * (scale * RandomRange(random, 0.9f, 1.1f));
            AddCrown(builder, random, top + Vector3.up * (1.1f * scale), radii, 12, 1.05f * scale, 0.6f,
                TreeLeavesDark, TreeLeavesLight, TreeLeavesFresh, far, TreeFlowerRed, flowerShare);
        }

        // Amaltas (Indian laburnum): a rounded crown with chains of golden flowers hanging below it
        private static void AddAmaltas(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted, bool far)
        {
            const float flowerShare = 0.35f;
            float trunkHeight = RandomRange(random, 2.0f, 2.5f) * scale;
            float radius = 0.17f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, trunkHeight, radius, radius * 0.6f, TreeBark, painted, far, 5f);
            AddBranches(builder, random, top, 3, 35f, 50f, 1.3f * scale, radius * 0.55f, TreeBark, far);
            Vector3 radii = new Vector3(2.2f, 1.8f, 2.2f) * (scale * RandomRange(random, 0.9f, 1.1f));
            Vector3 crownCenter = top + Vector3.up * (1.2f * scale);
            AddCrown(builder, random, crownCenter, radii, 8, 0.95f * scale, 0.85f,
                TreeLeavesDark, TreeLeavesLight, TreeLeavesFresh, far, TreeFlowerYellow, flowerShare);

            // The hanging flower chains, just under the leaves around the crown's lower edge
            if (far) return;
            int chains = random.Next(10, 17);
            for (int i = 0; i < chains; i++)
            {
                float angle = RandomRange(random, 0f, Mathf.PI * 2f);
                float reach = RandomRange(random, 0.45f, 0.8f);
                float chainLength = RandomRange(random, 0.22f, 0.34f) * scale;
                Vector3 position = crownCenter + new Vector3(Mathf.Cos(angle) * radii.x * reach, -radii.y * 0.5f - chainLength * 0.6f,
                    Mathf.Sin(angle) * radii.z * reach);
                builder.AddEllipsoid(position, new Vector3(0.09f * scale, chainLength, 0.09f * scale), FarClumpRings, FarClumpSegments,
                    TreeFlowerYellow, ClumpLumpiness, random.Next(), LeafUvTile);
            }
        }

        // Sal: the tall, straight forest tree, with a tall oval crown high above the ground
        private static void AddSal(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted, bool far)
        {
            float trunkHeight = RandomRange(random, 3.8f, 4.8f) * scale;
            float radius = 0.25f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, trunkHeight, radius, radius * 0.6f, TreeBark, painted, far, 1.5f);
            AddBranches(builder, random, top, 3, 25f, 38f, 1.5f * scale, radius * 0.5f, TreeBark, far);
            Vector3 radii = new Vector3(2.3f, 3.0f, 2.3f) * (scale * RandomRange(random, 0.9f, 1.1f));
            AddCrown(builder, random, top + Vector3.up * (1.6f * scale), radii, 11, 1.15f * scale, 1f,
                TreeLeavesDeep, TreeLeavesDark, TreeLeavesLight, far);
        }

        // Khejri (Thar desert) and babul (dry Deccan land): a short crooked trunk splitting into crooked limbs,
        // each holding a flat, thin pad of small leaves, so the whole tree is a ragged umbrella
        private static void AddKhejri(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool far = false)
        {
            float trunkHeight = RandomRange(random, 1.5f, 2.1f) * scale;
            float radius = 0.16f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, trunkHeight, radius, radius * 0.7f, TreeBark, false, far, 10f);

            int limbs = random.Next(2, 4);
            float yaw = RandomRange(random, 0f, 360f);
            for (int i = 0; i < limbs; i++)
            {
                Quaternion direction = Quaternion.Euler(0f, yaw + i * 360f / limbs + RandomRange(random, -30f, 30f), 0f) *
                                       Quaternion.Euler(0f, 0f, RandomRange(random, 25f, 45f));
                Vector3 tip = AddLimb(builder, top, direction, RandomRange(random, 1.1f, 1.6f) * scale, radius * 0.6f, TreeBark, BranchSegments);

                // A flat pad of leaves on each limb, the sunlit top lighter than the underside
                float padSize = RandomRange(random, 1.1f, 1.5f) * scale;
                AddClump(builder, random, tip, new Vector3(padSize, padSize * 0.3f, padSize * 0.9f), TreeLeavesOlive, far);
                AddClump(builder, random, tip + new Vector3(0.2f, 0.25f, -0.15f) * scale,
                    new Vector3(padSize * 0.7f, padSize * 0.22f, padSize * 0.65f), TreeLeavesLight, far);
            }
        }

        // ------------------------------------------------------------------
        // Tree parts
        // ------------------------------------------------------------------

        // Builds a tree's trunk: a wider foot where the roots spread, a gently leaning, bending, tapering trunk,
        // and (on highways) the white lime paint and red band. Returns the top of the trunk.
        //   maxLean - the most the trunk may lean or bend, in degrees
        private static Vector3 AddTreeTrunk(MeshBuilder builder, System.Random random, Vector3 basePosition, float height,
            float bottomRadius, float topRadius, int slot, bool painted, bool far, float maxLean)
        {
            const float footHeight = 0.35f;     // the flared foot of the trunk (meters)
            const float footGrow = 1.5f;        // the foot is this much wider than the trunk
            const int pieces = 3;               // the trunk bends a little at each joint
            int segments = far ? FarTrunkSegments : TrunkSegments;

            Quaternion lean = Quaternion.Euler(RandomRange(random, -maxLean, maxLean), 0f, RandomRange(random, -maxLean, maxLean));
            Vector3 bendAxis = Quaternion.Euler(0f, RandomRange(random, 0f, 360f), 0f) * Vector3.right;
            float bendPerPiece = RandomRange(random, -maxLean, maxLean) * 0.5f;

            // The flared foot, sunk a little into the ground
            builder.SetTransform(basePosition + Vector3.down * 0.05f, lean);
            builder.AddTaperedCylinder(Vector3.zero, bottomRadius * footGrow, bottomRadius, footHeight, segments, slot);

            // Lime paint, following the lean of the lowest piece
            float lowestPiece = Mathf.Max(height / pieces, TrunkPaintHeight + TrunkRedBandHeight + 0.1f);
            if (painted)
            {
                // The trunk's radius where the white paint ends and where the red band ends (it tapers evenly)
                float radiusAtWhiteTop = Mathf.Lerp(bottomRadius, topRadius, TrunkPaintHeight / height);
                float radiusAtRedTop = Mathf.Lerp(bottomRadius, topRadius, (TrunkPaintHeight + TrunkRedBandHeight) / height);
                builder.SetTransform(basePosition, lean);
                builder.AddTaperedCylinder(Vector3.zero, bottomRadius * TrunkPaintGrow, radiusAtWhiteTop * TrunkPaintGrow,
                    TrunkPaintHeight, segments, TreeTrunkWhite);
                builder.AddTaperedCylinder(Vector3.up * TrunkPaintHeight, radiusAtWhiteTop * TrunkPaintGrow, radiusAtRedTop * TrunkPaintGrow,
                    TrunkRedBandHeight, segments, TreeTrunkRed);
            }

            // The trunk itself, piece by piece: the first piece is long enough to hold the paint, the rest bend
            Vector3 point = basePosition;
            float built = 0f;
            for (int i = 0; i < pieces; i++)
            {
                float pieceLength = i == 0 ? Mathf.Min(lowestPiece, height) : (height - lowestPiece) / (pieces - 1);
                if (pieceLength <= 0f) break; // a short trunk: the first piece was enough
                float r0 = Mathf.Lerp(bottomRadius, topRadius, built / height);
                float r1 = Mathf.Lerp(bottomRadius, topRadius, (built + pieceLength) / height);
                Quaternion rotation = Quaternion.AngleAxis(bendPerPiece * i, bendAxis) * lean;
                builder.SetTransform(point, rotation);
                builder.AddTaperedCylinder(Vector3.zero, r0, r1, pieceLength * 1.03f, segments, slot); // tiny overlap hides joints
                point += rotation * (Vector3.up * pieceLength);
                built += pieceLength;
            }
            builder.ResetTransform();
            return point;
        }

        // Adds branches reaching out and up from the top of the trunk into the crown, each curving upwards at its tip.
        //   minTilt/maxTilt - how far from upright a branch starts (degrees; 90 = flat)
        private static void AddBranches(MeshBuilder builder, System.Random random, Vector3 start, int count, float minTilt, float maxTilt,
            float length, float radius, int slot, bool far)
        {
            if (far) count = Mathf.Max(2, count - 2); // far away, fewer branches are enough
            float yaw = RandomRange(random, 0f, 360f);
            for (int i = 0; i < count; i++)
            {
                float branchYaw = yaw + i * 360f / count + RandomRange(random, -20f, 20f);
                float tilt = RandomRange(random, minTilt, maxTilt);
                float branchLength = length * RandomRange(random, 0.8f, 1.15f);

                // Inner half: at the full tilt; outer half: turning upwards
                Quaternion inner = Quaternion.Euler(0f, branchYaw, 0f) * Quaternion.Euler(0f, 0f, tilt);
                Vector3 elbow = AddLimb(builder, start, inner, branchLength * 0.55f, radius, slot, BranchSegments, 0.65f);
                Quaternion outer = Quaternion.Euler(0f, branchYaw, 0f) * Quaternion.Euler(0f, 0f, tilt * 0.6f);
                AddLimb(builder, elbow, outer, branchLength * 0.45f, radius * 0.65f, slot, BranchSegments, 0.5f);
            }
        }

        // Adds one straight, tapering piece of branch pointing along "direction" (its local up). Returns its tip.
        //   tipShare - the tip's radius as a share of the base radius
        private static Vector3 AddLimb(MeshBuilder builder, Vector3 start, Quaternion direction, float length, float radius, int slot,
            int segments, float tipShare = 0.45f)
        {
            builder.SetTransform(start, direction);
            builder.AddTaperedCylinder(Vector3.zero, radius, radius * tipShare, length, segments, slot);
            builder.ResetTransform();
            return start + direction * (Vector3.up * length);
        }

        // Fills a crown with leafy clumps spread through an egg shape.
        // Lower clumps get the shadow shade, middle ones the main shade and upper ones the sunlit shade, as in real light.
        //   radii       - the size of the whole crown
        //   clumps      - how many clumps (far trees get fewer)
        //   clumpSize   - the radius of one clump
        //   flatten     - clumps are this much flatter than wide (1 = round)
        //   flowerSlot  - a flower colour that replaces some clumps (-1 = no flowers), and the share of clumps in flower
        private static void AddCrown(MeshBuilder builder, System.Random random, Vector3 center, Vector3 radii, int clumps, float clumpSize,
            float flatten, int shadowSlot, int mainSlot, int sunSlot, bool far, int flowerSlot = -1, float flowerShare = 0f)
        {
            const float upperBias = 0.35f;       // clumps favour the top half of the crown, where the light is
            const float shadeBelow = -0.25f;     // clumps lower than this (direction height) are in shadow
            const float sunAbove = 0.35f;        // clumps higher than this catch the sun

            int firstVertex = builder.VertexCount; // the crown's vertices start here (to soften their light at the end)

            // A dark core first, so the sky never shows through between the clumps
            AddClump(builder, random, center, radii * CrownCoreShare, shadowSlot, far);

            int count = far ? Mathf.Max(4, Mathf.RoundToInt(clumps * FarClumpShare)) : clumps;
            for (int i = 0; i < count; i++)
            {
                // A random direction from the middle of the crown (evenly over a sphere), nudged upwards
                float y = RandomRange(random, -1f, 1f);
                float angle = RandomRange(random, 0f, Mathf.PI * 2f);
                float ring = Mathf.Sqrt(1f - y * y);
                y = Mathf.Lerp(y, Mathf.Abs(y), upperBias);
                Vector3 direction = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);

                Vector3 position = center + Vector3.Scale(direction * RandomRange(random, 0.55f, 0.92f), radii);
                float size = clumpSize * RandomRange(random, 0.75f, 1.25f);

                int slot = direction.y < shadeBelow ? shadowSlot : (direction.y > sunAbove ? sunSlot : mainSlot);
                AddClump(builder, random, position, new Vector3(size, size * flatten, size * RandomRange(random, 0.85f, 1.15f)), slot, far);

                // Flowering trees: a few small flower clusters sit on the outside of this clump, among the leaves
                if (flowerSlot >= 0 && direction.y > shadeBelow && random.NextDouble() < flowerShare)
                {
                    AddFlowerClusters(builder, random, position, direction, size, flatten, flowerSlot, far);
                }
            }

            // Light the crown as one soft, round shape (not a pile of shiny balls), then cover it in leafy cards
            builder.SoftenNormals(firstVertex, center, CrownSoftness, radii.y / Mathf.Max(0.01f, radii.x));
            int cards = Mathf.RoundToInt(count * CardsPerClump * (far ? FarCardShare : 1f));
            AddLeafCards(builder, random, center, radii, cards, clumpSize * CardSizeShare, CardSlotFor(mainSlot));
        }

        // The leaf-card colour that goes with a crown's main leaf colour
        private static int CardSlotFor(int leafSlot)
        {
            if (leafSlot == TreeLeavesDeep || leafSlot == TreeLeavesDark) return TreeLeafCardsDeep;
            if (leafSlot == TreeLeavesOlive) return TreeLeafCardsOlive;
            return TreeLeafCards;
        }

        // Covers the outside of a crown with see-through leaf cards: small squares with a picture of a spray
        // of leaves. They stick out at different angles, so the crown's edge is ragged and leafy like a real tree.
        // Their light comes from the crown's middle outwards, so they shade softly with the crown.
        //   center, radii - the crown's middle and size; count - how many cards; halfSize - half a card's width
        private static void AddLeafCards(MeshBuilder builder, System.Random random, Vector3 center, Vector3 radii, int count,
            float halfSize, int slot)
        {
            const float upperBias = 0.3f;          // more cards on the sunny top than underneath
            const float minReach = 0.8f, maxReach = 1.02f; // cards sit on the crown's surface, a few just outside it
            for (int i = 0; i < count; i++)
            {
                // A direction from the crown's middle (evenly over a sphere, nudged upwards)
                float y = RandomRange(random, -1f, 1f);
                float angle = RandomRange(random, 0f, Mathf.PI * 2f);
                float ring = Mathf.Sqrt(1f - y * y);
                y = Mathf.Lerp(y, Mathf.Abs(y), upperBias);
                Vector3 outward = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring).normalized;
                Vector3 position = center + Vector3.Scale(outward * RandomRange(random, minReach, maxReach), radii);

                // The card's face: partly facing out, partly turned sideways, so some cards stick out of the edge
                Vector3 sideways = Vector3.Cross(outward, RandomDirection(random));
                if (sideways.sqrMagnitude < 0.0001f) sideways = Vector3.Cross(outward, Vector3.forward);
                Vector3 face = Vector3.Lerp(outward, sideways.normalized, CardOutwardTilt).normalized;
                Vector3 across = Vector3.Cross(face, RandomDirection(random));
                if (across.sqrMagnitude < 0.0001f) across = Vector3.Cross(face, Vector3.up);
                across = across.normalized;
                Vector3 along = Vector3.Cross(face, across).normalized;

                float size = halfSize * RandomRange(random, 0.8f, 1.2f);
                Vector3 a = position - across * size - along * size;
                Vector3 b = position + across * size - along * size;
                Vector3 c = position + across * size + along * size;
                Vector3 d = position - across * size + along * size;
                builder.AddQuad(a, b, c, d, outward, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), slot);
            }
        }

        // A random direction (any way at all)
        private static Vector3 RandomDirection(System.Random random)
        {
            float y = RandomRange(random, -1f, 1f);
            float angle = RandomRange(random, 0f, Mathf.PI * 2f);
            float ring = Mathf.Sqrt(1f - y * y);
            return new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);
        }

        // Dots a few small flower clusters over the outer side of a leaf clump
        //   outward - the direction from the crown's middle to the clump (flowers face out, towards the light)
        private static void AddFlowerClusters(MeshBuilder builder, System.Random random, Vector3 clumpCenter, Vector3 outward,
            float clumpSize, float flatten, int flowerSlot, bool far)
        {
            const float clusterShare = 0.2f;    // a cluster is about this share of the clump's size
            const float surfaceReach = 0.82f;   // how far out on the clump the clusters sit
            int clusters = far ? 3 : random.Next(5, 9);
            for (int i = 0; i < clusters; i++)
            {
                // Somewhere on the outer, upper side of the clump
                Vector3 spot = (outward + new Vector3(RandomRange(random, -0.8f, 0.8f), RandomRange(random, 0.1f, 0.9f),
                    RandomRange(random, -0.8f, 0.8f))).normalized;
                Vector3 position = clumpCenter + Vector3.Scale(spot, new Vector3(clumpSize, clumpSize * flatten, clumpSize)) * surfaceReach;
                float size = clumpSize * clusterShare * RandomRange(random, 0.7f, 1.2f);
                builder.AddEllipsoid(position, new Vector3(size, size * 0.7f, size), FarClumpRings, FarClumpSegments, flowerSlot,
                    ClumpLumpiness * 1.5f, random.Next(), LeafUvTile);
            }
        }

        // One bumpy clump of leaves
        private static void AddClump(MeshBuilder builder, System.Random random, Vector3 center, Vector3 radii, int slot, bool far)
        {
            int rings = far ? FarClumpRings : ClumpRings;
            int segments = far ? FarClumpSegments : ClumpSegments;
            builder.AddEllipsoid(center, radii, rings, segments, slot, ClumpLumpiness, random.Next(), LeafUvTile);
        }

        // ------------------------------------------------------------------
        // Palms and banana
        // ------------------------------------------------------------------

        // The outline of a leaf
        private enum LeafShape
        {
            Feather, // coconut frond: a thin stalk, then long ragged leaflets, tapering to a point
            Fan,     // toddy palm leaf: a long stalk, then a pleated fan with a spiky edge
            Broad,   // banana leaf: wide and oval, a little torn
            Blade    // grass: narrow, tapering to a point
        }

        // Builds one leaf as an arching, tapering strip.
        //   origin - where the leaf starts
        //   yaw    - the compass direction it points (degrees)
        //   pitch  - its starting angle above the horizontal (degrees; negative = already pointing down)
        //   droop  - how many degrees it bends down at each of its pieces (the arch)
        //   pieces - how many pieces along its length (more = smoother arch and more ragged edge)
        private static void AddLeaf(MeshBuilder builder, Vector3 origin, float yaw, float pitch, float droop, float length, float width,
            LeafShape shape, int slot, int pieces)
        {
            int count = pieces + 1;
            Vector3[] spine = new Vector3[count];
            Vector3[] across = new Vector3[count];
            Vector3[] up = new Vector3[count];
            float[] halfWidth = new float[count];

            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = heading * Vector3.right;
            Vector3 point = origin;
            float angle = pitch;
            float pieceLength = length / pieces;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)pieces; // 0 at the base, 1 at the tip
                Vector3 direction = heading * Quaternion.Euler(-angle, 0f, 0f) * Vector3.forward;
                spine[i] = point;
                across[i] = right;
                up[i] = Vector3.Cross(direction, right).normalized;
                halfWidth[i] = width * 0.5f * LeafProfile(shape, t, i);
                point += direction * pieceLength;
                angle -= droop;
            }

            float fold = shape == LeafShape.Fan ? 0.45f : (shape == LeafShape.Feather ? 0.35f : (shape == LeafShape.Broad ? 0.15f : 0f));
            builder.AddLeafStrip(spine, across, up, halfWidth, fold, slot, LeafUvTile);
        }

        // How wide a leaf is at a point along it (0 at the base, 1 at the tip), as a share of its full width
        private static float LeafProfile(LeafShape shape, float t, int index)
        {
            const float stalkWidth = 0.08f;
            switch (shape)
            {
                case LeafShape.Feather:
                    if (t < 0.12f) return stalkWidth;
                    // widest in the middle; every other point is narrower, which makes the edge look like separate leaflets
                    float feather = Mathf.Pow(Mathf.Sin(Mathf.PI * (t - 0.06f) / 0.94f), 0.6f);
                    return index % 2 == 0 ? feather : feather * 0.55f;
                case LeafShape.Fan:
                    if (t < 0.45f) return stalkWidth * 0.8f;
                    // the fan opens up to its spiky outer edge
                    float fan = 0.25f + 0.75f * (t - 0.45f) / 0.55f;
                    return index % 2 == 0 ? fan : fan * 0.75f;
                case LeafShape.Broad:
                    float broad = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.5f);
                    return index % 3 == 1 ? broad * 0.82f : broad; // a few tears along the edge
                default:
                    return 1f - t; // a grass blade narrows to its tip
            }
        }

        // A toddy (palmyra) palm: a tall, straight, dark trunk, a round crown of fan-shaped leaves on long stalks,
        // and a skirt of dry, dead leaves hanging under the crown
        internal static void AddPalm(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool far = false)
        {
            float height = RandomRange(random, 8f, 11.5f) * scale;
            float radius = 0.22f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, height, radius, radius * 0.7f, TreeBark, false, far, 4f);

            // The heart of the crown, where the leaf stalks meet
            AddClump(builder, random, top, new Vector3(0.55f, 0.6f, 0.55f) * scale, TreeLeavesDeep, far);

            int leaves = far ? 11 : 18;
            int pieces = far ? 4 : 5;
            for (int i = 0; i < leaves; i++)
            {
                float yaw = i * 137.5f + RandomRange(random, -15f, 15f); // the "golden angle" spreads leaves evenly all round
                float pitch = RandomRange(random, -45f, 70f);
                int slot = i % 4 == 0 ? TreeLeavesOlive : (i % 3 == 0 ? TreeLeavesDeep : TreeLeavesDark);
                AddLeaf(builder, top, yaw, pitch, 4f, RandomRange(random, 1.8f, 2.4f) * scale, 1.5f * scale, LeafShape.Fan, slot, pieces);
            }

            // Dead leaves hanging down under the crown
            int dead = far ? 3 : 5;
            for (int i = 0; i < dead; i++)
            {
                AddLeaf(builder, top + Vector3.down * (0.3f * scale), RandomRange(random, 0f, 360f), RandomRange(random, -85f, -65f), 2f,
                    1.6f * scale, 1.1f * scale, LeafShape.Fan, TreeLeavesDry, pieces);
            }
        }

        // A coconut palm: a tall trunk that curves as it rises, long arching feathery fronds (young ones upright,
        // old ones drooping, some dry and brown), and a bunch of coconuts under the crown
        private static void AddCoconutPalm(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool far = false)
        {
            const int trunkPieces = 5;
            float height = RandomRange(random, 8f, 11f) * scale;
            float pieceHeight = height / trunkPieces;
            float yaw = RandomRange(random, 0f, 360f);
            float bendPerPiece = RandomRange(random, 3f, 6f); // each piece leans a little more: a graceful curve
            int segments = far ? FarTrunkSegments : TrunkSegments;

            // The flared foot, then the trunk piece by piece, each leaning further and getting thinner
            builder.AddTaperedCylinder(basePosition + Vector3.down * 0.05f, 0.34f * scale, 0.22f * scale, 0.4f, segments, TreeBark);
            Vector3 point = basePosition;
            for (int i = 0; i < trunkPieces; i++)
            {
                Quaternion lean = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(bendPerPiece * (i + 1), 0f, 0f);
                float r0 = 0.22f * scale * (1f - i * 0.07f);
                float r1 = 0.22f * scale * (1f - (i + 1) * 0.07f);
                builder.SetTransform(point, lean);
                builder.AddTaperedCylinder(Vector3.zero, r0, r1, pieceHeight + 0.05f, segments, TreeBark);
                point += lean * (Vector3.up * pieceHeight);
            }
            builder.ResetTransform();

            // Coconuts under the crown
            int nuts = random.Next(4, 7);
            for (int i = 0; i < nuts; i++)
            {
                float angle = (i * 360f / nuts + RandomRange(random, -20f, 20f)) * Mathf.Deg2Rad;
                builder.AddEllipsoid(point + new Vector3(Mathf.Cos(angle), RandomRange(random, -0.45f, -0.2f), Mathf.Sin(angle)) * (0.3f * scale),
                    new Vector3(0.17f, 0.19f, 0.17f) * scale, FarClumpRings, FarClumpSegments, i % 3 == 0 ? TreeLeavesDry : TreeLeavesOlive);
            }

            // The fronds: young ones point up, most arch out, the oldest hang down; a couple of old ones have dried brown
            int fronds = far ? 10 : 16;
            int pieces = far ? 5 : 8;
            for (int i = 0; i < fronds; i++)
            {
                float frondYaw = i * 137.5f + RandomRange(random, -12f, 12f);
                float age = i / (float)(fronds - 1); // 0 = youngest, 1 = oldest
                float pitch = Mathf.Lerp(65f, -15f, age) + RandomRange(random, -8f, 8f);
                float droop = Mathf.Lerp(4f, 13f, age) * (8f / pieces);
                bool dry = age > 0.85f && random.NextDouble() < 0.6;
                int slot = dry ? TreeLeavesDry : (age < 0.2f ? TreeLeavesFresh : (i % 3 == 0 ? TreeLeavesLight : TreeLeavesDark));
                AddLeaf(builder, point, frondYaw, pitch, droop, RandomRange(random, 3.4f, 4.4f) * scale, 1.1f * scale,
                    LeafShape.Feather, slot, pieces);
            }
        }

        // A banana plant: a few green stems with big, wide, arching leaves, some torn, one hanging dry
        private static void AddBanana(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            int stems = random.Next(1, 4);
            for (int s = 0; s < stems; s++)
            {
                Vector3 foot = basePosition + new Vector3(RandomRange(random, -0.6f, 0.6f), 0f, RandomRange(random, -0.6f, 0.6f));
                float height = RandomRange(random, 1.6f, 2.6f);
                builder.AddTaperedCylinder(foot, 0.16f, 0.1f, height, 7, TreeLeavesOlive);
                Vector3 top = foot + Vector3.up * height;

                int leaves = random.Next(5, 8);
                for (int i = 0; i < leaves; i++)
                {
                    float yaw = i * 137.5f + RandomRange(random, -15f, 15f);
                    bool dry = i == leaves - 1 && random.NextDouble() < 0.5;
                    float pitch = dry ? RandomRange(random, -70f, -50f) : RandomRange(random, 15f, 60f);
                    int slot = dry ? TreeLeavesDry : (i % 2 == 0 ? TreeLeavesFresh : TreeLeavesLight);
                    AddLeaf(builder, top, yaw, pitch, 12f, RandomRange(random, 1.5f, 2.1f), 0.6f, LeafShape.Broad, slot, 6);
                }
            }
        }

        // ------------------------------------------------------------------
        // Bushes and grass
        // ------------------------------------------------------------------

        // Bushes along the verge: clumps of two to four leafy mounds in mixed greens
        private static void AddBushes(MeshBuilder builder, System.Random random, float side, float length)
        {
            int[] shades = { TreeLeavesDark, TreeLeavesOlive, TreeLeavesLight, TreeLeavesDeep };
            int count = random.Next(2, 6);
            for (int i = 0; i < count; i++)
            {
                Vector3 ground = new Vector3(side * RandomRange(random, 11f, 14.5f), VergeTop, RandomRange(random, 1f, length - 1f));
                float size = RandomRange(random, 0.45f, 1.05f);
                int mounds = random.Next(2, 5);
                int shade = shades[random.Next(shades.Length)];
                int firstVertex = builder.VertexCount; // this bush's vertices start here
                for (int m = 0; m < mounds; m++)
                {
                    float moundSize = size * RandomRange(random, 0.6f, 1f);
                    Vector3 offset = new Vector3(RandomRange(random, -size, size), moundSize * 0.4f, RandomRange(random, -size, size));
                    // Most mounds share the bush's shade; now and then a lighter, newer shoot
                    int slot = random.NextDouble() < 0.25 ? TreeLeavesLight : shade;
                    builder.AddEllipsoid(ground + offset, new Vector3(moundSize * 1.2f, moundSize * 0.75f, moundSize * 1.1f),
                        FarClumpRings, ClumpSegments, slot, ClumpLumpiness, random.Next(), LeafUvTile);
                }

                // One soft, round light over the whole bush, and a few leafy cards so its edge is not smooth
                Vector3 bushMiddle = ground + Vector3.up * (size * 0.35f);
                Vector3 bushRadii = new Vector3(size * 1.5f, size * 0.75f, size * 1.5f);
                builder.SoftenNormals(firstVertex, bushMiddle, CrownSoftness, bushRadii.y / bushRadii.x);
                AddLeafCards(builder, random, bushMiddle, bushRadii, mounds * 2, size * 0.7f, CardSlotFor(shade));
            }
        }

        // Tufts of grass dotted along the verge, in the region's grass colours
        private static void AddGrass(MeshBuilder builder, System.Random random, float side, float length, ScenicRegion region)
        {
            int[] shades = GrassShades(region);
            bool dry = region == ScenicRegion.Desert || region == ScenicRegion.ColdDesert;
            int count = dry ? DesertGrassTuftsPerSide : GrassTuftsPerSide;
            for (int i = 0; i < count; i++)
            {
                Vector3 ground = new Vector3(side * RandomRange(random, ShoulderOuter + 0.4f, VergeOuter - 0.3f), VergeTop,
                    RandomRange(random, 0.5f, length - 0.5f));
                AddGrassTuft(builder, random, ground, shades[random.Next(shades.Length)]);
            }
        }

        // The grass colours of a region: dry and golden in the desert and the Deccan, fresh green in the tropics
        private static int[] GrassShades(ScenicRegion region)
        {
            switch (region)
            {
                case ScenicRegion.Desert: return new[] { TreeLeavesDry, TreeLeavesDry, TreeLeavesOlive };
                case ScenicRegion.Deccan: return new[] { TreeLeavesDry, TreeLeavesOlive, TreeLeavesOlive };
                case ScenicRegion.Tropical: return new[] { TreeLeavesFresh, TreeLeavesLight, TreeLeavesDark };
                case ScenicRegion.Forest: return new[] { TreeLeavesDark, TreeLeavesLight, TreeLeavesOlive };
                case ScenicRegion.Mountain: return new[] { TreeLeavesFresh, TreeLeavesLight, TreeLeavesDark };
                case ScenicRegion.ColdDesert: return new[] { TreeLeavesDry, TreeLeavesDry, TreeLeavesOlive };
                default: return new[] { TreeLeavesOlive, TreeLeavesLight, TreeLeavesDry };
            }
        }

        // One tuft of grass: a few thin blades leaning out from one spot
        private static void AddGrassTuft(MeshBuilder builder, System.Random random, Vector3 ground, int slot)
        {
            const int bladePieces = 2;
            int blades = random.Next(MinGrassBlades, MaxGrassBlades + 1);
            float tuftHeight = RandomRange(random, 0.35f, 0.75f);
            for (int i = 0; i < blades; i++)
            {
                float yaw = RandomRange(random, 0f, 360f);
                float pitch = RandomRange(random, 50f, 80f); // nearly upright, leaning outwards
                AddLeaf(builder, ground, yaw, pitch, RandomRange(random, 10f, 25f), tuftHeight * RandomRange(random, 0.7f, 1.1f),
                    RandomRange(random, 0.07f, 0.11f), LeafShape.Blade, slot, bladePieces);
            }
        }

        // ------------------------------------------------------------------
        // Rows and groves
        // ------------------------------------------------------------------

        // The avenue of shady trees that lines Indian highways, trunks painted white and red.
        // Each side has a main kind of tree, mixed with others, and every tree differs in size, lean and spot.
        // Trees are left out between skipFrom and skipTo (where a lone house stands) and in front of roadside boards.
        private static void AddAvenueTrees(MeshBuilder builder, System.Random random, float side, float length, float skipFrom, float skipTo,
            ScenicRegion region)
        {
            TreeKind mainKind = PickTreeKind(random, region);
            for (float z = AvenueSpacing * 0.5f; z < length; z += AvenueSpacing)
            {
                if (random.NextDouble() < AvenueGapChance) continue;
                float treeZ = z + RandomRange(random, -1.5f, 1.5f);
                if (treeZ > skipFrom && treeZ < skipTo) continue;
                if (HidesSign(side, treeZ)) continue; // keep the roadside board in view

                TreeKind kind = random.NextDouble() < AvenueMainKindShare ? mainKind : PickTreeKind(random, region);
                Vector3 position = new Vector3(side * RandomRange(random, 9.4f, 11.6f), VergeTop, treeZ);
                bool painted = !IsHillRegion(region); // hill roads do not paint their trees white and red
                AddTree(builder, random, position, RandomRange(random, 0.8f, 1.3f), painted, region, false, kind);
            }
        }

        // A line of trees (and palms) scattered between two distances from the road; some stand together in groves.
        //   coconut - the palms are coconut palms (the south) instead of toddy palms
        private static void AddFarTreeLine(MeshBuilder trees, System.Random random, float side, float length, float minX, float maxX,
            int count, double palmChance, float minScale, float maxScale, bool coconut = false, ScenicRegion region = ScenicRegion.Plains)
        {
            Vector3 last = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Vector3 position = new Vector3(side * RandomRange(random, minX, maxX), FieldTop, RandomRange(random, 0f, length));
                if (i > 0 && random.NextDouble() < GroveChance)
                {
                    // Stand close to the tree before (a small grove), but never closer to the road than minX
                    float x = Mathf.Clamp(Mathf.Abs(last.x) + RandomRange(random, -GroveSpread, GroveSpread), minX, maxX);
                    position = new Vector3(side * x, FieldTop, Mathf.Clamp(last.z + RandomRange(random, -GroveSpread, GroveSpread), 0f, length));
                }
                last = position;

                bool far = Mathf.Abs(position.x) > FarTreeX;
                if (random.NextDouble() < palmChance)
                {
                    if (coconut) AddCoconutPalm(trees, random, position, RandomRange(random, 1f, 1.3f), far);
                    else AddPalm(trees, random, position, RandomRange(random, 0.9f, 1.2f), far);
                }
                else
                {
                    AddTree(trees, random, position, RandomRange(random, minScale, maxScale), false, region, far);
                }
            }
        }
    }
}
