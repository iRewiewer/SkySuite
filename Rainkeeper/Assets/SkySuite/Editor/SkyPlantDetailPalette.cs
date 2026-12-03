using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SkySuite.Editor
{
    /// <summary>Missing-only, metre-sized decorative plants with grounded unit-scale roots.</summary>
    public static class SkyPlantDetailPalette
    {
        public static List<GameObject> Build(string game)
        {
            var assets = new PlantAssets(game);
            var result = new List<GameObject>();
            Save("Daisy", Daisy);
            Save("Wildflower cluster", Wildflowers);
            Save("Bluebells", Bluebells);
            Save("Lavender", Lavender);
            Save("Sunflower", Sunflower);
            Save("Tulips", Tulips);
            Save("Fern", Fern);
            Save("Broadleaf plant", Broadleaf);
            Save("Grass clump", Grass);
            Save("Tall seed grass", TallGrass);
            Save("Reeds", Reeds);
            Save("Cattails", Cattails);
            Save("Round shrub", RoundShrub);
            Save("Berry bush", BerryBush);
            Save("Trimmed hedge", Hedge);
            Save("Succulent rosette", Succulent);
            Save("Mushroom cluster", Mushrooms);
            Save("Toadstool ring", Toadstools);
            return result;

            void Save(string name, Action<Plant> compose)
            {
                result.Add(SkyWorldPrefabUtility.Save(assets.Folder + "/" + name + ".prefab", () =>
                {
                    var plant = new Plant(name, assets);
                    try { compose(plant); plant.Ground(); return plant.Root; }
                    catch { Object.DestroyImmediate(plant.Root); throw; }
                }));
            }
        }

        static void Daisy(Plant p)
        {
            p.Stem("Daisy stalk", V(0, 0, 0), V(.025f, .48f, .015f), .009f);
            p.Leaf("Left basal leaf", V(0, .06f, 0), .09f, .22f, -35, -75);
            p.Leaf("Right stalk leaf", V(.01f, .20f, 0), .065f, .17f, -30, 85);
            p.Flower("Daisy bloom", V(.025f, .48f, .015f), Quaternion.identity, 12, .055f, .145f, p.A.White, p.A.Ochre, .075f);
        }

        static void Wildflowers(Plant p)
        {
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 137.5f;
                Vector3 start = Radial(angle, .055f), top = Radial(angle, .13f) + V(0, .24f + (i % 3) * .085f, 0);
                p.Stem("Branching flower stalk " + i, start, top, .006f);
                p.Leaf("Small leaf " + i, Vector3.Lerp(start, top, .45f), .045f, .12f, -32, angle + 75);
                p.Flower("Five petal bloom " + i, top, Quaternion.Euler(i * 4, angle, 8), 5, .075f, .085f,
                    i % 2 == 0 ? p.A.Mauve : p.A.Cream, p.A.Ochre, .035f);
            }
        }

        static void Bluebells(Plant p)
        {
            p.Stem("Lower bluebell stalk", V(0, 0, 0), V(0, .34f, 0), .008f);
            p.Stem("Arched stalk", V(0, .34f, 0), V(.07f, .56f, .015f), .007f);
            p.Leaf("Long basal leaf one", V(-.015f, .02f, 0), .065f, .36f, -53, -65);
            p.Leaf("Long basal leaf two", V(.015f, .02f, 0), .055f, .32f, -45, 95);
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? 1 : -1;
                Vector3 hook = V(.06f + side * .07f, .31f + i * .075f, .015f);
                p.Stem("Bell hook " + i, V(.025f + i * .01f, hook.y - .025f, 0), hook, .004f);
                p.Part("Hanging blue bell " + i, p.A.Bell, p.A.Blue, hook, V(.13f, .12f, .13f), Quaternion.Euler(0, i * 38, side * 12));
            }
        }

        static void Lavender(Plant p)
        {
            for (int stalk = 0; stalk < 5; stalk++)
            {
                float angle = stalk * 72;
                Vector3 bottom = Radial(angle, .035f), top = Radial(angle, .09f) + V(0, .52f + (stalk % 2) * .10f, 0);
                p.Stem("Lavender woody stalk " + stalk, bottom, top, .006f);
                for (int pair = 0; pair < 3; pair++)
                {
                    Vector3 at = Vector3.Lerp(bottom, top, .18f + pair * .15f);
                    p.Leaf("Narrow lavender leaf left " + stalk + " " + pair, at, .023f, .12f, -26, angle - 70, p.A.Sage);
                    p.Leaf("Narrow lavender leaf right " + stalk + " " + pair, at, .023f, .12f, -26, angle + 70, p.A.Sage);
                }
                for (int ring = 0; ring < 5; ring++)
                    for (int side = 0; side < 3; side++)
                    {
                        Vector3 at = top - V(0, ring * .031f, 0) + Radial(side * 120 + ring * 35, .019f);
                        p.Blob("Lavender floret " + stalk + " " + ring + " " + side, p.A.Lavender, at, V(.04f, .042f, .04f));
                    }
            }
        }

        static void Sunflower(Plant p)
        {
            p.Stem("Thick sunflower stalk", V(0, 0, 0), V(0, 1.02f, .025f), .018f);
            p.Leaf("Large left heart leaf", V(0, .35f, .008f), .21f, .32f, -25, -85, p.A.DeepGreen, p.A.BroadLeaf);
            p.Leaf("Large right heart leaf", V(0, .58f, .014f), .18f, .29f, -30, 80, p.A.Green, p.A.BroadLeaf);
            p.Leaf("Upper small leaf", V(0, .78f, .02f), .105f, .19f, -38, 165);
            p.Flower("Upright sunflower face", V(0, 1.02f, .025f), Quaternion.Euler(75, 0, 0), 14, .10f, .25f, p.A.Ochre, p.A.SeedBrown, .22f);
            var face = p.Group("Visible seed pattern", V(0, 1.02f, .025f), Quaternion.Euler(75, 0, 0));
            for (int i = 0; i < 9; i++)
                p.Blob("Seed " + i, p.A.Brown, Radial(i * 137.5f, .025f + .005f * i) + V(0, .046f, 0), V(.018f, .012f, .018f), face);
        }

        static void Tulips(Plant p)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 baseAt = Radial(i * 120, .075f), top = baseAt + V((i - 1) * .025f, .43f + i * .065f, 0);
                p.Stem("Tulip stem " + i, baseAt, top, .008f);
                p.Part("Scalloped tulip cup " + i, p.A.Cup, i == 1 ? p.A.Cream : p.A.TulipPink,
                    top - V(0, .015f, 0), V(.16f, .17f, .16f), Quaternion.Euler(0, i * 47, (i - 1) * 6));
                p.Leaf("Upright tulip leaf " + i, baseAt + V(0, .03f, 0), .095f, .37f, -70, i * 120 + 40);
                p.Leaf("Outer tulip leaf " + i, baseAt + V(0, .04f, 0), .075f, .29f, -45, i * 120 - 75);
            }
        }

        static void Fern(Plant p)
        {
            for (int frond = 0; frond < 6; frond++)
            {
                var branch = p.Group("Arching fern frond " + frond, V(0, .025f, 0), Quaternion.Euler(0, frond * 60, 0));
                Vector3 Point(float t) => V(0, Mathf.Sin(t * Mathf.PI * .65f) * .34f, t * .49f);
                for (int segment = 0; segment < 8; segment++)
                    p.Stem("Frond midrib " + segment, Point(segment / 8f), Point((segment + 1) / 8f), .004f, p.A.Stem, branch);
                for (int pair = 1; pair <= 7; pair++)
                {
                    float t = pair / 8f, length = Mathf.Sin(t * Mathf.PI) * .16f + .025f;
                    Vector3 at = Point(t);
                    p.Leaf("Left fern leaflet " + pair, at, .042f * (1 - t * .5f), length, -10, -63, p.A.Green, null, branch);
                    p.Leaf("Right fern leaflet " + pair, at, .042f * (1 - t * .5f), length, -10, 63, p.A.Green, null, branch);
                }
                p.Leaf("Pointed frond tip", Point(.88f), .025f, .09f, 8, 0, p.A.Green, null, branch);
            }
        }

        static void Broadleaf(Plant p)
        {
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 137.5f, length = .36f + (i % 3) * .07f;
                Vector3 baseAt = Radial(angle, .018f) + V(0, .025f, 0);
                p.Leaf("Broad upright leaf " + i, baseAt, .21f, length, -43 - (i % 3) * 10, angle, i % 2 == 0 ? p.A.Green : p.A.DeepGreen, p.A.BroadLeaf);
                Vector3 end = baseAt + Quaternion.Euler(-43 - (i % 3) * 10, angle, 0) * V(0, 0, length * .65f);
                p.Stem("Visible leaf midrib " + i, baseAt, end, .004f, p.A.Stem);
            }
        }

        static void Grass(Plant p)
        {
            for (int i = 0; i < 19; i++)
            {
                float angle = i * 137.5f;
                p.Part("Curved grass blade " + i, p.A.Blade, i % 3 == 0 ? p.A.Sage : p.A.Green,
                    Radial(angle, .025f + (i % 3) * .018f), V(.027f + (i % 3) * .006f, .26f + (i % 5) * .045f, .10f + (i % 4) * .025f), Quaternion.Euler(0, angle, 0));
            }
        }

        static void TallGrass(Plant p)
        {
            for (int i = 0; i < 11; i++)
            {
                float angle = i * 137.5f, height = .65f + (i % 4) * .12f;
                Vector3 bottom = Radial(angle, .065f), top = bottom + Radial(angle, .11f) + V(0, height, 0);
                p.Stem("Tall grass stem " + i, bottom, top, .004f, p.A.DryGreen);
                p.Part("Tall grass blade " + i, p.A.Blade, p.A.DryGreen, bottom, V(.034f, height * .72f, .21f), Quaternion.Euler(0, angle + 45, 0));
                for (int seed = 0; seed < 5; seed++)
                {
                    Vector3 at = top - V(0, seed * .022f, 0) + Radial(angle + (seed % 2 == 0 ? 90 : -90), .014f);
                    p.Blob("Golden grass seed " + i + " " + seed, p.A.DrySeed, at, V(.022f, .045f, .022f));
                }
            }
        }

        static void Reeds(Plant p)
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 137.5f, height = .9f + (i % 3) * .16f;
                Vector3 bottom = Radial(angle, .13f), top = bottom + V(0, height, .025f);
                p.Stem("Reed cane " + i, bottom, top, .009f, p.A.DryGreen);
                p.Part("Long reed strap leaf " + i, p.A.Blade, p.A.Green, bottom + V(0, .20f, 0), V(.045f, .56f, .26f), Quaternion.Euler(0, angle, 0));
                p.Part("Upper reed leaf " + i, p.A.Blade, p.A.DryGreen, bottom + V(0, .48f, 0), V(.035f, .40f, .22f), Quaternion.Euler(0, angle + 150, 0));
                for (int branch = 0; branch < 4; branch++)
                {
                    Vector3 end = top + Radial(branch * 90 + angle, .09f) - V(0, .035f + branch * .015f, 0);
                    p.Stem("Reed panicle branch " + i + " " + branch, top - V(0, .12f, 0), end, .003f, p.A.DrySeed);
                    p.Blob("Reed airy seed tuft " + i + " " + branch, p.A.DrySeed, end, V(.045f, .10f, .045f));
                }
            }
        }

        static void Cattails(Plant p)
        {
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 137.5f, height = .86f + (i % 3) * .18f;
                Vector3 bottom = Radial(angle, .11f), top = bottom + V(0, height, 0);
                p.Stem("Cattail stalk " + i, bottom, top + V(0, .29f, 0), .007f, p.A.DryGreen);
                p.Part("Brown cylindrical cattail head " + i, p.A.Cylinder, p.A.SeedBrown, top + V(0, .095f, 0), V(.065f, .23f, .065f));
                p.Blob("Rounded cattail top " + i, p.A.SeedBrown, top + V(0, .21f, 0), V(.065f, .05f, .065f));
                p.Blob("Rounded cattail base " + i, p.A.SeedBrown, top - V(0, .02f, 0), V(.065f, .05f, .065f));
                for (int leaf = 0; leaf < 2; leaf++)
                    p.Part("Cattail blade " + i + " " + leaf, p.A.Blade, p.A.Green, bottom, V(.05f, .72f + leaf * .17f, .29f), Quaternion.Euler(0, angle + leaf * 150, 0));
            }
        }

        static void RoundShrub(Plant p)
        {
            p.Stem("Shrub trunk", V(0, 0, 0), V(0, .36f, 0), .045f, p.A.Brown);
            p.Blob("Rounded central canopy", p.A.DeepGreen, V(0, .43f, 0), V(.64f, .62f, .62f));
            for (int i = 0; i < 7; i++)
            {
                Vector3 at = Radial(i * 137.5f, .22f) + V(0, .37f + (i % 3) * .07f, 0);
                p.Stem("Shrub branch " + i, V(0, .22f, 0), at, .018f, p.A.Brown);
                p.Blob("Rounded foliage lobe " + i, i % 2 == 0 ? p.A.Green : p.A.DeepGreen, at, V(.36f, .37f, .35f));
            }
        }

        static void BerryBush(Plant p)
        {
            p.Stem("Berry bush trunk", V(0, 0, 0), V(0, .35f, 0), .025f, p.A.Brown);
            for (int branch = 0; branch < 8; branch++)
            {
                float angle = branch * 137.5f;
                Vector3 start = V(0, .12f + (branch % 3) * .055f, 0);
                Vector3 end = Radial(angle, .27f) + V(0, .40f + (branch % 3) * .08f, 0);
                p.Stem("Open berry branch " + branch, start, end, .009f, p.A.Brown);
                for (int pair = 1; pair <= 3; pair++)
                {
                    Vector3 at = Vector3.Lerp(start, end, pair / 3.5f);
                    p.Leaf("Left berry leaf " + branch + " " + pair, at, .075f, .14f, -20, angle - 70, p.A.DeepGreen);
                    p.Leaf("Right berry leaf " + branch + " " + pair, at, .075f, .14f, -20, angle + 70, p.A.Green);
                }
                for (int berry = 0; berry < 3; berry++)
                    p.Blob("Berry cluster " + branch + " " + berry, p.A.BerryRed, end + Radial(berry * 120, .025f) - V(0, berry * .012f, 0), V(.045f, .048f, .045f));
            }
        }

        static void Hedge(Plant p)
        {
            for (int i = -2; i <= 2; i++)
                p.Stem("Hedge stem " + i, V(i * .23f, 0, 0), V(i * .23f, .28f, 0), .027f, p.A.Brown);
            p.Part("Clipped octagonal hedge canopy", p.A.Hedge, p.A.DeepGreen, V(0, .12f, 0), V(1.4f, .65f, .55f));
            for (int i = 0; i < 9; i++)
            {
                float x = -.56f + (i % 5) * .28f, z = i < 5 ? .245f : -.245f;
                p.Blob("Small hedge foliage detail " + i, p.A.Green, V(x, .30f + (i % 3) * .13f, z), V(.16f, .15f, .10f));
            }
        }

        static void Succulent(Plant p)
        {
            for (int ring = 0; ring < 2; ring++)
                for (int leaf = 0; leaf < 8; leaf++)
                {
                    float angle = leaf * 45 + ring * 22.5f;
                    float length = ring == 0 ? .31f : .19f;
                    p.Part("Fleshy rosette leaf " + ring + " " + leaf, p.A.FleshyLeaf, ring == 0 ? p.A.Sage : p.A.Green,
                        V(0, .045f + ring * .035f, 0), V(ring == 0 ? .14f : .095f, .28f, length), Quaternion.Euler(ring == 0 ? -8 : -32, angle, 0));
                }
            p.Part("Central succulent spear", p.A.FleshyLeaf, p.A.Sage, V(0, .07f, 0), V(.075f, .22f, .14f), Quaternion.Euler(-72, 0, 0));
        }

        static void Mushrooms(Plant p)
        {
            for (int i = 0; i < 5; i++)
            {
                float height = .14f + (i % 3) * .065f, width = .16f + (i % 3) * .045f;
                Vector3 bottom = Radial(i * 137.5f, i == 0 ? 0 : .17f), top = bottom + V((i % 2) * .018f, height, 0);
                p.Stem("Cream mushroom stem " + i, bottom, top, .023f + i * .002f, p.A.Cream);
                p.Part("Low umbrella mushroom cap " + i, p.A.MushroomCap, p.A.MushroomTan, top, V(width, width * .52f, width), Quaternion.Euler(0, i * 31, (i - 2) * 3));
            }
        }

        static void Toadstools(Plant p)
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45, height = .19f + (i % 3) * .055f, width = .21f + (i % 2) * .04f;
                Vector3 bottom = Radial(angle, .47f), top = bottom + V(0, height, 0);
                p.Stem("Toadstool stem " + i, bottom, top, .025f, p.A.Cream);
                p.Blob("Stem skirt " + i, p.A.Cream, top - V(0, .055f, 0), V(.09f, .035f, .09f));
                var cap = p.Group("Spotted red toadstool " + i, top, Quaternion.Euler(0, angle, (i % 3 - 1) * 5));
                p.Part("Domed cap", p.A.ToadstoolCap, p.A.CapRed, Vector3.zero, V(width, width * .65f, width), null, cap);
                p.Blob("Crown spot", p.A.Cream, V(0, width * .65f * .62f, 0), V(width * .16f, .012f, width * .14f), cap);
                for (int spot = 0; spot < 5; spot++)
                {
                    Vector3 at = Radial(spot * 72 + i * 13, width * .31f) + V(0, width * .65f * .49f, 0);
                    p.Blob("Raised cap spot " + spot, p.A.Cream, at, V(width * .13f, .012f, width * .12f), cap);
                }
            }
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 Radial(float degrees, float radius)
            => Quaternion.Euler(0, degrees, 0) * V(0, 0, radius);

        sealed class Plant
        {
            public readonly GameObject Root;
            public readonly PlantAssets A;
            readonly Transform visual;

            public Plant(string name, PlantAssets assets)
            {
                A = assets; Root = SkyWorldPrefabUtility.Node(name);
                visual = SkyWorldPrefabUtility.Node("Visual", Root.transform).transform;
            }

            public Transform Group(string name, Vector3 position, Quaternion rotation)
            {
                Transform node = SkyWorldPrefabUtility.Node(name, visual).transform;
                node.localPosition = position; node.localRotation = rotation;
                return node;
            }

            public void Part(string name, Mesh mesh, Material material, Vector3 position, Vector3 scale,
                Quaternion? rotation = null, Transform parent = null)
            {
                var item = SkyWorldPrefabUtility.Node(name, parent ? parent : visual);
                item.transform.localPosition = position; item.transform.localRotation = rotation ?? Quaternion.identity;
                item.transform.localScale = scale;
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                item.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            public void Blob(string name, Material material, Vector3 position, Vector3 scale, Transform parent = null)
                => Part(name, A.Sphere, material, position, scale, null, parent);

            public void Stem(string name, Vector3 start, Vector3 end, float radius, Material material = null, Transform parent = null)
                => Part(name, A.Cylinder, material ? material : A.Stem, (start + end) * .5f,
                    V(radius * 2, (end - start).magnitude, radius * 2), Quaternion.FromToRotation(Vector3.up, end - start), parent);

            public void Leaf(string name, Vector3 root, float width, float length, float pitch, float yaw,
                Material material = null, Mesh mesh = null, Transform parent = null)
                => Part(name, mesh ? mesh : A.Leaf, material ? material : A.Green, root,
                    V(width, .04f, length), Quaternion.Euler(pitch, yaw, 0), parent);

            public void Flower(string name, Vector3 center, Quaternion rotation, int petals, float width, float length,
                Material petal, Material heart, float heartDiameter)
            {
                Transform bloom = Group(name, center, rotation);
                for (int i = 0; i < petals; i++)
                    Part("Petal " + (i + 1), A.Petal, petal, V(0, .006f, 0), V(width, .035f, length), Quaternion.Euler(0, i * 360f / petals, 0), bloom);
                Blob("Flower centre", heart, V(0, .019f, 0), V(heartDiameter, .045f, heartDiameter), bloom);
            }

            public void Ground()
            {
                Bounds bounds = SkyArt.LocalBounds(Root);
                visual.localPosition -= V(0, bounds.min.y, 0);
                Root.transform.localScale = Vector3.one;
            }
        }

        sealed class PlantAssets
        {
            public readonly string Folder;
            readonly string meshes;
            public readonly Mesh Sphere, Cylinder, Leaf, BroadLeaf, Petal, FleshyLeaf, Blade, Bell, Cup, Hedge, MushroomCap, ToadstoolCap;
            public readonly Material Stem, Green, DeepGreen, Sage, DryGreen, DrySeed, White, Cream, Mauve, Blue, Lavender;
            public readonly Material Ochre, SeedBrown, Brown, TulipPink, BerryRed, MushroomTan, CapRed;

            public PlantAssets(string game)
            {
                string root = SkyWorldPrefabUtility.Root(game);
                Folder = root + "/Plants";
                meshes = root + "/Support/Nature/Meshes";
                string materials = root + "/Support/Nature/Materials";
                Material Color(string name, byte r, byte g, byte b) => SkyWorldPrefabUtility.ColorMaterial(materials, "Plant " + name, new Color32(r, g, b, 255));
                Stem = Color("stem green", 91, 112, 65); Green = Color("leaf green", 103, 132, 76);
                DeepGreen = Color("deep foliage", 64, 96, 62); Sage = Color("sage", 141, 158, 120);
                DryGreen = Color("dry olive", 137, 144, 89); DrySeed = Color("straw seed", 170, 155, 112);
                White = Color("petal white", 231, 229, 211); Cream = Color("cream", 215, 207, 174);
                Mauve = Color("wildflower mauve", 161, 119, 145); Blue = Color("bell blue", 102, 127, 169);
                Lavender = Color("lavender purple", 139, 120, 158); Ochre = Color("sunflower ochre", 201, 166, 72);
                SeedBrown = Color("seed brown", 91, 69, 48); Brown = Color("woody brown", 114, 91, 63);
                TulipPink = Color("tulip rose", 183, 119, 124); BerryRed = Color("berry red", 155, 70, 65);
                MushroomTan = Color("mushroom tan", 171, 143, 108); CapRed = Color("toadstool terracotta", 173, 91, 72);
                Sphere = MeshAsset("faceted sphere", SphereMesh);
                Cylinder = MeshAsset("six sided cylinder", CylinderMesh);
                Leaf = MeshAsset("pointed leaf", () => LeafMesh(false, false));
                BroadLeaf = MeshAsset("broad heart leaf", () => LeafMesh(true, false));
                Petal = MeshAsset("rounded petal", () => PetalMesh());
                FleshyLeaf = MeshAsset("fleshy succulent leaf", () => LeafMesh(false, true));
                Blade = MeshAsset("curved grass blade", BladeMesh);
                Bell = MeshAsset("hollow bluebell", BellMesh);
                Cup = MeshAsset("scalloped tulip cup", CupMesh);
                Hedge = MeshAsset("bevelled hedge canopy", HedgeMesh);
                MushroomCap = MeshAsset("umbrella mushroom cap", () => CapMesh(false));
                ToadstoolCap = MeshAsset("domed toadstool cap", () => CapMesh(true));
            }

            Mesh MeshAsset(string name, Func<Mesh> create)
            {
                string path = meshes + "/Plant " + name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing) return existing;
                if (File.Exists(path)) throw new InvalidOperationException("Existing plant mesh was left untouched: " + path);
                SkyWorldPrefabUtility.EnsureFolder(meshes);
                Mesh mesh = create(); mesh.name = "Plant " + name;
                try { AssetDatabase.CreateAsset(mesh, path); return mesh; }
                catch { Object.DestroyImmediate(mesh); throw; }
            }
        }

        sealed class MeshBuilder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int> triangles = new List<int>();
            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < .0000000001f) return;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) { Vector3 swap = b; b = c; c = swap; }
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            { Face(a, b, c, outward); Face(a, c, d, outward); }
            public Mesh Finish()
            {
                var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
            }
        }

        static Mesh SphereMesh()
        {
            var m = new MeshBuilder();
            const int sides = 8, rings = 5;
            Vector3 Point(int ring, int side)
            {
                float lat = -Mathf.PI * .5f + ring * Mathf.PI / rings, angle = side * Mathf.PI * 2 / sides;
                return V(Mathf.Cos(lat) * Mathf.Cos(angle), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(angle)) * .5f;
            }
            for (int ring = 0; ring < rings; ring++)
                for (int side = 0; side < sides; side++)
                {
                    Vector3 a = Point(ring, side), b = Point(ring + 1, side), c = Point(ring + 1, side + 1), d = Point(ring, side + 1);
                    m.Face(a, b, c, a + b + c); m.Face(a, c, d, a + c + d);
                }
            return m.Finish();
        }

        static Mesh CylinderMesh()
        {
            var m = new MeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = Radial(i * 60, .5f) - V(0, .5f, 0), b = Radial((i + 1) * 60, .5f) - V(0, .5f, 0);
                m.Quad(a, b, b + Vector3.up, a + Vector3.up, V(a.x + b.x, 0, a.z + b.z));
                m.Face(V(0, -.5f, 0), a, b, Vector3.down);
                m.Face(V(0, .5f, 0), a + Vector3.up, b + Vector3.up, Vector3.up);
            }
            return m.Finish();
        }

        static Mesh LeafMesh(bool broad, bool fleshy)
        {
            Vector3[] outline = broad
                ? new[] { V(0, 0, 0), V(-.42f, 0, .12f), V(-.5f, 0, .40f), V(-.35f, 0, .68f), V(0, 0, 1), V(.35f, 0, .68f), V(.5f, 0, .40f), V(.42f, 0, .12f) }
                : new[] { V(0, 0, 0), V(-.28f, 0, .18f), V(-.5f, 0, .48f), V(-.32f, 0, .75f), V(0, fleshy ? .10f : 0, 1), V(.32f, 0, .75f), V(.5f, 0, .48f), V(.28f, 0, .18f) };
            return ClosedPlate(outline, V(0, fleshy ? .28f : .16f, .48f), V(0, fleshy ? -.12f : -.055f, .48f));
        }

        static Mesh PetalMesh()
            => ClosedPlate(new[] { V(0, 0, 0), V(-.32f, 0, .25f), V(-.5f, .02f, .65f), V(-.32f, .04f, .93f), V(0, .05f, 1), V(.32f, .04f, .93f), V(.5f, .02f, .65f), V(.32f, 0, .25f) }, V(0, .13f, .55f), V(0, -.06f, .55f));

        static Mesh ClosedPlate(Vector3[] outline, Vector3 top, Vector3 bottom)
        {
            var m = new MeshBuilder();
            for (int i = 0; i < outline.Length; i++)
            {
                Vector3 a = outline[i], b = outline[(i + 1) % outline.Length];
                m.Face(a, b, top, Vector3.up); m.Face(a, b, bottom, Vector3.down);
            }
            return m.Finish();
        }

        static Mesh BladeMesh()
        {
            var m = new MeshBuilder();
            Vector3[] lower = { V(-.5f, 0, 0), V(0, 0, -.06f), V(.5f, 0, 0), V(0, 0, .06f) };
            Vector3[] middle = { V(-.32f, .55f, .3f), V(0, .55f, .24f), V(.32f, .55f, .3f), V(0, .55f, .36f) };
            Vector3 tip = V(0, 1, 1);
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                Vector3 outward = (lower[i] + lower[next]) * .5f;
                m.Quad(lower[i], lower[next], middle[next], middle[i], outward);
                m.Face(middle[i], middle[next], tip, V(outward.x, .1f, outward.z));
                m.Face(Vector3.zero, lower[i], lower[next], Vector3.down);
            }
            return m.Finish();
        }

        // Two joined walls and a joined rim make these cups visible from below and inside.
        static Mesh BellMesh()
        {
            var m = new MeshBuilder();
            const int sides = 10;
            float[] y = { 0, -.30f, -.72f, -1 }, radius = { .12f, .17f, .33f, .5f };
            for (int side = 0; side < sides; side++)
            {
                Vector3 Point(int ring, int index, bool inner)
                {
                    Vector3 point = Radial(index * 360f / sides, Mathf.Max(.025f, radius[ring] - (inner ? .045f : 0)));
                    point.y = y[ring] - (inner && ring == 0 ? .035f : 0); return point;
                }
                for (int ring = 0; ring < y.Length - 1; ring++)
                {
                    Vector3 normal = Radial((side + .5f) * 360 / sides, 1);
                    m.Quad(Point(ring, side, false), Point(ring, side + 1, false), Point(ring + 1, side + 1, false), Point(ring + 1, side, false), normal);
                    m.Quad(Point(ring, side, true), Point(ring, side + 1, true), Point(ring + 1, side + 1, true), Point(ring + 1, side, true), -normal);
                }
                m.Quad(Point(3, side, false), Point(3, side + 1, false), Point(3, side + 1, true), Point(3, side, true), Vector3.down);
                m.Face(V(0, 0, 0), Point(0, side, false), Point(0, side + 1, false), Vector3.up);
                m.Face(V(0, -.035f, 0), Point(0, side, true), Point(0, side + 1, true), Vector3.down);
            }
            return m.Finish();
        }

        static Mesh CupMesh()
        {
            var m = new MeshBuilder();
            const int sides = 12;
            Vector3 Point(int ring, int side, bool inner)
            {
                float radius = ring == 0 ? .13f : ring == 1 ? .42f : .48f;
                float y = ring == 0 ? 0 : ring == 1 ? .52f : 1 + (side % 2 == 0 ? .06f : -.07f);
                Vector3 point = Radial(side * 360f / sides, radius - (inner ? .045f : 0));
                point.y = y + (inner && ring == 0 ? .045f : 0); return point;
            }
            for (int side = 0; side < sides; side++)
            {
                for (int ring = 0; ring < 2; ring++)
                {
                    Vector3 normal = Radial((side + .5f) * 360 / sides, 1);
                    m.Quad(Point(ring, side, false), Point(ring, side + 1, false), Point(ring + 1, side + 1, false), Point(ring + 1, side, false), normal);
                    m.Quad(Point(ring, side, true), Point(ring, side + 1, true), Point(ring + 1, side + 1, true), Point(ring + 1, side, true), -normal);
                }
                m.Quad(Point(2, side, false), Point(2, side + 1, false), Point(2, side + 1, true), Point(2, side, true), Vector3.up);
                m.Face(Vector3.zero, Point(0, side, false), Point(0, side + 1, false), Vector3.down);
                m.Face(V(0, .045f, 0), Point(0, side, true), Point(0, side + 1, true), Vector3.up);
            }
            return m.Finish();
        }

        static Mesh HedgeMesh()
        {
            var m = new MeshBuilder();
            Vector3[] outline = { V(-.35f, 0, -.5f), V(.35f, 0, -.5f), V(.5f, 0, -.35f), V(.5f, 0, .35f), V(.35f, 0, .5f), V(-.35f, 0, .5f), V(-.5f, 0, .35f), V(-.5f, 0, -.35f) };
            float[] heights = { 0, .15f, .82f, 1 }, widths = { .82f, 1, 1, .82f };
            for (int side = 0; side < outline.Length; side++)
            {
                Vector3 Point(int ring, int index) => outline[index % outline.Length] * widths[ring] + V(0, heights[ring], 0);
                for (int ring = 0; ring < 3; ring++)
                    m.Quad(Point(ring, side), Point(ring, side + 1), Point(ring + 1, side + 1), Point(ring + 1, side), outline[side] + outline[(side + 1) % outline.Length]);
                m.Face(Vector3.zero, Point(0, side), Point(0, side + 1), Vector3.down);
                m.Face(Vector3.up, Point(3, side), Point(3, side + 1), Vector3.up);
            }
            return m.Finish();
        }

        static Mesh CapMesh(bool domed)
        {
            var m = new MeshBuilder();
            const int sides = 12;
            float[] radius = { 0, .28f, .46f, .52f, .43f, 0 };
            float[] height = domed ? new[] { .62f, .52f, .27f, 0, -.045f, -.035f }
                : new[] { .50f, .39f, .17f, 0, -.06f, -.04f };
            for (int side = 0; side < sides; side++)
                for (int ring = 0; ring < radius.Length - 1; ring++)
                {
                    Vector3 Point(int r, int s) => Radial(s * 360f / sides, radius[r]) + V(0, height[r], 0);
                    Vector3 normal = ring < 3 ? Radial((side + .5f) * 360 / sides, .5f) + Vector3.up : Vector3.down;
                    m.Quad(Point(ring, side), Point(ring, side + 1), Point(ring + 1, side + 1), Point(ring + 1, side), normal);
                }
            return m.Finish();
        }
    }
}
