using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SkySuite.Editor
{
    /// <summary>Missing-only, grounded wooden scenery. These pieces carry no gameplay behaviour.</summary>
    public static class SkyWoodlandPropPalette
    {
        public static List<GameObject> Build(string game)
        {
            var assets = new WoodAssets(game);
            var result = new List<GameObject>();
            Save("Fallen log", FallenLog);
            Save("Hollow log", HollowLog);
            Save("Forked branch", ForkedBranch);
            Save("Tree stump", TreeStump);
            Save("Mossy stump", MossyStump);
            Save("Bare tree", BareTree);
            Save("Garden bench", Bench);
            Save("Picnic table", PicnicTable);
            Save("Short plank bridge", PlankBridge);
            Save("Arched bridge", ArchedBridge);
            Save("Fence straight", FenceStraight);
            Save("Fence corner", FenceCorner);
            Save("Fence gate", FenceGate);
            Save("Rustic arch", RusticArch);
            Save("Blank signpost", Signpost);
            Save("Birdhouse", Birdhouse);
            Save("Flower planter", FlowerPlanter);
            Save("Pergola", Pergola);
            return result;

            void Save(string name, Action<Prop> compose)
            {
                result.Add(SkyWorldPrefabUtility.Save(assets.Folder + "/Props/" + name + ".prefab", () =>
                {
                    var prop = new Prop(name, assets);
                    try
                    {
                        compose(prop);
                        prop.Ground();
                        return prop.Root;
                    }
                    catch { Object.DestroyImmediate(prop.Root); throw; }
                }));
            }
        }

        static void FallenLog(Prop p)
        {
            p.Log("Fallen trunk", V(-1.35f, .36f, 0), V(1.35f, .36f, 0), .35f);
            p.Log("Broken upward branch", V(-.45f, .52f, 0), V(-.6f, .93f, .12f), .10f);
            p.Log("Broken side branch", V(.55f, .39f, -.15f), V(.75f, .29f, -.65f), .08f);
            p.Blob("Small moss patch", p.A.Moss, V(.35f, .69f, .025f), V(.55f, .10f, .34f));
        }

        static void HollowLog(Prop p)
        {
            p.Tube("Open hollow trunk", V(-1.2f, .48f, 0), V(1.2f, .48f, 0), .47f);
            p.Log("Broken branch", V(.2f, .78f, -.05f), V(.45f, 1.05f, -.25f), .105f);
            p.Blob("Moss along bark", p.A.Moss, V(-.15f, .92f, 0), V(.75f, .09f, .28f));
        }

        static void ForkedBranch(Prop p)
        {
            p.Log("Main branch", V(-1.1f, .15f, -.08f), V(.12f, .30f, .04f), .12f);
            p.Log("Long fork", V(.05f, .29f, .03f), V(1.15f, .55f, .58f), .075f);
            p.Log("Low fork", V(.05f, .29f, .03f), V(.9f, .22f, -.57f), .07f);
            p.Log("Fine twig", V(.67f, .43f, .34f), V(.68f, .76f, .43f), .028f);
        }

        static void Stump(Prop p)
        {
            p.Log("Cut stump", V(0, .05f, 0), V(0, .76f, 0), .49f);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * Mathf.PI * 2 / 5;
                var outward = V(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                p.Log("Root flare " + i, outward * .18f + Vector3.up * .25f,
                    outward * .69f + Vector3.up * .06f, .14f);
            }
        }

        static void TreeStump(Prop p) => Stump(p);

        static void MossyStump(Prop p)
        {
            Stump(p);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI * 2 / 6;
                p.Blob("Uneven moss cushion " + i, p.A.Moss,
                    V(Mathf.Cos(angle) * .25f, .77f + i % 2 * .035f, Mathf.Sin(angle) * .25f), V(.34f, .14f, .30f));
            }
            p.Blob("Moss on north root", p.A.Moss, V(0, .13f, .49f), V(.32f, .10f, .42f));
        }

        static void BareTree(Prop p)
        {
            p.Log("Upright trunk", V(0, 0, 0), V(.07f, 1.45f, .03f), .23f);
            p.Log("Upper trunk", V(.07f, 1.40f, .03f), V(-.12f, 2.65f, .08f), .14f);
            p.Log("Left bough", V(.02f, 1.04f, .03f), V(-.82f, 1.88f, .12f), .10f);
            p.Log("Left tip", V(-.82f, 1.88f, .12f), V(-1.03f, 2.33f, .23f), .045f);
            p.Log("Left twig", V(-.48f, 1.54f, .09f), V(-.96f, 1.68f, -.18f), .04f);
            p.Log("Right bough", V(.02f, 1.56f, .04f), V(.72f, 2.12f, -.1f), .085f);
            p.Log("Right tip", V(.72f, 2.12f, -.1f), V(.96f, 2.55f, -.04f), .04f);
            p.Log("Rear branch", V(-.03f, 1.88f, .05f), V(-.18f, 2.28f, -.72f), .065f);
            p.Log("Rear fork", V(-.18f, 2.28f, -.72f), V(.08f, 2.57f, -.87f), .03f);
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * .5f;
                p.Log("Visible root " + i, V(0, .22f, 0), V(Mathf.Cos(angle) * .46f, .04f, Mathf.Sin(angle) * .46f), .11f);
            }
        }

        static void Bench(Prop p)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .80f;
                p.Beam("Front leg " + side, V(x, .02f, -.23f), V(x, .46f, -.19f), .085f, p.A.Weathered);
                p.Beam("Rear upright " + side, V(x, .02f, .23f), V(x, 1.03f, .33f), .085f, p.A.Weathered);
                p.Cube("Seat support " + side, V(x, .40f, 0), V(.09f, .09f, .66f), p.A.Timber);
                p.Cube("Armrest " + side, V(x, .73f, .02f), V(.11f, .065f, .62f), p.A.Cut);
                p.Beam("Armrest support " + side, V(x, .47f, -.18f), V(x, .73f, -.18f), .045f, p.A.Timber);
            }
            for (int i = 0; i < 4; i++)
                p.Cube("Seat slat " + i, V(0, .48f, -.23f + i * .15f), V(1.98f, .065f, .13f), p.A.Timber);
            for (int i = 0; i < 3; i++)
                p.Cube("Back slat " + i, V(0, .68f + i * .15f, .30f), V(1.98f, .115f, .055f), p.A.Cut);
        }

        static void PicnicTable(Prop p)
        {
            for (int end = -1; end <= 1; end += 2)
            {
                float x = end * .83f;
                p.Beam("A-frame front leg " + end, V(x, 0, -.62f), V(x, .76f, -.25f), .10f, p.A.Weathered);
                p.Beam("A-frame rear leg " + end, V(x, 0, .62f), V(x, .76f, .25f), .10f, p.A.Weathered);
                p.Cube("Seat cross support " + end, V(x, .35f, 0), V(.11f, .09f, 2.10f), p.A.Weathered);
            }
            for (int i = 0; i < 6; i++)
                p.Cube("Tabletop board " + i, V(0, .80f, -.40f + i * .16f), V(2.50f, .065f, .145f), p.A.Timber);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 2; i++)
                    p.Cube("Seat board " + side + " " + i, V(0, .45f, side * (.78f + i * .16f)), V(2.50f, .065f, .145f), p.A.Cut);
            p.Beam("Longitudinal brace", V(-.83f, .30f, 0), V(.83f, .69f, 0), .065f, p.A.Weathered);
        }

        static void PlankBridge(Prop p)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .58f;
                p.Cube("Lower stringer " + side, V(x, .08f, 0), V(.13f, .15f, 3.20f), p.A.Weathered);
                for (int i = 0; i < 3; i++)
                    p.Beam("Railing post " + side + " " + i, V(side * .73f, .12f, -1.35f + i * 1.35f), V(side * .73f, .97f, -1.35f + i * 1.35f), .075f, p.A.Timber);
                p.Beam("Handrail " + side, V(side * .73f, .96f, -1.48f), V(side * .73f, .96f, 1.48f), .085f, p.A.Cut);
            }
            for (int i = 0; i < 13; i++)
                p.Cube("Walkway plank " + i, V(0, .20f, -1.44f + i * .24f), V(1.40f, .075f, .21f), i % 3 == 0 ? p.A.Cut : p.A.Timber);
        }

        static void ArchedBridge(Prop p)
        {
            const int spans = 16;
            for (int i = 0; i < spans; i++)
            {
                float z = -2.1f + (i + .5f) * 4.2f / spans;
                float y = BridgeHeight(z);
                float slope = -1.2f * z / (2.1f * 2.1f);
                p.Cube("Arched deck plank " + i, V(0, y, z), V(1.55f, .075f, .25f), p.A.Timber,
                    Quaternion.Euler(-Mathf.Atan(slope) * Mathf.Rad2Deg, 0, 0));
                for (int side = -1; side <= 1; side += 2)
                {
                    float a = -2.1f + i * 4.2f / spans, b = -2.1f + (i + 1) * 4.2f / spans;
                    p.Beam("Curved stringer " + side + " " + i, V(side * .62f, BridgeHeight(a) - .12f, a),
                        V(side * .62f, BridgeHeight(b) - .12f, b), .13f, p.A.Weathered);
                }
            }
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 5; i++)
                {
                    float z = -2.05f + i * 1.025f;
                    p.Beam("Arch railing post " + side + " " + i, V(side * .82f, BridgeHeight(z), z),
                        V(side * .82f, BridgeHeight(z) + .76f, z), .07f, p.A.Timber);
                    if (i > 0)
                    {
                        float previous = z - 1.025f;
                        p.Beam("Rising handrail " + side + " " + i, V(side * .82f, BridgeHeight(previous) + .76f, previous),
                            V(side * .82f, BridgeHeight(z) + .76f, z), .075f, p.A.Cut);
                    }
                }
        }

        static float BridgeHeight(float z) => .18f + .60f * (1 - z * z / (2.1f * 2.1f));

        static void FencePanel(Prop p, Vector3 origin, Quaternion rotation, string name)
        {
            Vector3 At(float x, float y) => origin + rotation * V(x, y, 0);
            foreach (float x in new[] { -1.1f, 1.1f })
                p.Cube(name + " post " + x, At(x, .57f), V(.12f, 1.14f, .12f), p.A.Weathered, rotation);
            foreach (float y in new[] { .37f, .82f })
                p.Cube(name + " rail " + y, At(0, y), V(2.2f, .09f, .075f), p.A.Weathered, rotation);
            for (int i = 0; i < 8; i++)
                p.Part(name + " pointed picket " + i, p.A.Picket, new[] { p.A.Timber }, At(-.94f + i * .268f, .07f), V(.15f, 1.08f, .065f), rotation);
        }

        static void FenceStraight(Prop p) => FencePanel(p, Vector3.zero, Quaternion.identity, "Straight fence");

        static void FenceCorner(Prop p)
        {
            FencePanel(p, V(1.1f, 0, 0), Quaternion.identity, "East fence");
            FencePanel(p, V(0, 0, 1.1f), Quaternion.Euler(0, -90, 0), "North fence");
        }

        static void FenceGate(Prop p)
        {
            for (int side = -1; side <= 1; side += 2)
                p.Cube("Gate post " + side, V(side * .94f, .69f, 0), V(.16f, 1.38f, .16f), p.A.Weathered);
            for (int i = 0; i < 7; i++)
                p.Part("Gate picket " + i, p.A.Picket, new[] { p.A.Cut }, V(-.72f + i * .24f, .13f, 0), V(.19f, 1.02f, .08f));
            p.Cube("Upper gate rail", V(0, .92f, -.08f), V(1.65f, .095f, .075f), p.A.Timber);
            p.Cube("Lower gate rail", V(0, .29f, -.08f), V(1.65f, .095f, .075f), p.A.Timber);
            p.Beam("Diagonal gate brace", V(-.76f, .29f, -.13f), V(.76f, .92f, -.13f), .07f, p.A.Timber);
            p.Cube("Upper hinge", V(-.88f, .91f, .02f), V(.24f, .055f, .10f), p.A.Iron);
            p.Cube("Lower hinge", V(-.88f, .30f, .02f), V(.24f, .055f, .10f), p.A.Iron);
            p.Cube("Latch", V(.80f, .73f, .08f), V(.20f, .045f, .07f), p.A.Iron);
        }

        static void RusticArch(Prop p)
        {
            p.Log("Left rustic post", V(-.95f, 0, 0), V(-.87f, 2.1f, .02f), .10f);
            p.Log("Right rustic post", V(.95f, 0, 0), V(.87f, 2.1f, -.02f), .10f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 8, b = (i + 1) * Mathf.PI / 8;
                p.Log("Curved arch branch " + i, V(Mathf.Cos(a) * .87f, 2.1f + Mathf.Sin(a) * .60f, 0),
                    V(Mathf.Cos(b) * .87f, 2.1f + Mathf.Sin(b) * .60f, 0), .085f);
            }
            p.Log("Left diagonal brace", V(-.92f, 1.70f, 0), V(-.53f, 2.40f, 0), .045f);
            p.Log("Right diagonal brace", V(.92f, 1.70f, 0), V(.53f, 2.40f, 0), .045f);
            for (int i = 0; i < 5; i++)
                p.Blob("Climbing leaf cluster " + i, p.A.Leaf, V(-.95f + i * .075f, .72f + i * .34f, .09f), V(.22f, .32f, .18f));
        }

        static void Signpost(Prop p)
        {
            p.Cube("Sign post", V(0, .78f, 0), V(.12f, 1.56f, .12f), p.A.Weathered);
            p.Cube("Blank sign board", V(0, 1.27f, .075f), V(1.08f, .53f, .075f), p.A.Cut);
            p.Cube("Board upper edging", V(0, 1.54f, .075f), V(1.15f, .045f, .10f), p.A.Timber);
            for (int side = -1; side <= 1; side += 2)
                p.Blob("Dark fixing peg " + side, p.A.Iron, V(side * .39f, 1.27f, .12f), V(.026f, .026f, .014f));
        }

        static void Birdhouse(Prop p)
        {
            p.Cube("Birdhouse post", V(0, .74f, 0), V(.11f, 1.48f, .11f), p.A.Weathered);
            p.Cube("Raised birdhouse", V(0, 1.68f, 0), V(.48f, .52f, .42f), p.A.Cut);
            for (int side = -1; side <= 1; side += 2)
                p.Cube("Sloped roof " + side, V(side * .145f, 1.99f, 0), V(.36f, .055f, .60f), p.A.Bark, Quaternion.Euler(0, 0, -side * 30));
            p.Part("Dark entrance", p.A.Log, new[] { p.A.Iron, p.A.Iron }, V(0, 1.73f, .22f), V(.14f, .012f, .14f), Quaternion.Euler(90, 0, 0));
            p.Log("Small landing perch", V(0, 1.57f, .19f), V(0, 1.57f, .40f), .018f);
            p.Cube("House floor lip", V(0, 1.42f, .01f), V(.57f, .055f, .51f), p.A.Timber);
        }

        static void FlowerPlanter(Prop p)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                p.Cube("Long planter wall " + side, V(0, .25f, side * .27f), V(1.25f, .42f, .065f), p.A.Timber);
                p.Cube("Short planter wall " + side, V(side * .61f, .25f, 0), V(.065f, .42f, .54f), p.A.Cut);
                p.Cube("Planter top rim " + side, V(0, .48f, side * .27f), V(1.34f, .065f, .09f), p.A.Cut);
                p.Cube("Planter foot " + side, V(side * .44f, .04f, 0), V(.14f, .08f, .55f), p.A.Weathered);
            }
            p.Cube("Visible soil", V(0, .41f, 0), V(1.15f, .05f, .46f), p.A.Soil);
            for (int i = 0; i < 5; i++)
            {
                float x = -.46f + i * .23f, y = .72f + i % 2 * .13f, z = i % 2 == 0 ? -.10f : .10f;
                p.Beam("Flower stem " + i, V(x, .42f, z), V(x, y, z), .018f, p.A.Leaf);
                p.Blob("Leaf " + i, p.A.Leaf, V(x + .04f, .57f, z), V(.16f, .06f, .09f));
                for (int petal = 0; petal < 5; petal++)
                {
                    float angle = petal * Mathf.PI * 2 / 5;
                    p.Blob("Flower " + i + " petal " + petal, p.A.Blossom,
                        V(x + Mathf.Cos(angle) * .065f, y, z + Mathf.Sin(angle) * .065f), V(.10f, .07f, .10f));
                }
                p.Blob("Flower centre " + i, p.A.Cut, V(x, y + .025f, z), V(.065f, .055f, .065f));
            }
        }

        static void Pergola(Prop p)
        {
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    p.Cube("Pergola post " + x + " " + z, V(x * 1.10f, 1.15f, z * .90f), V(.14f, 2.30f, .14f), p.A.Weathered);
                    p.Beam("Diagonal post brace " + x + " " + z, V(x * 1.10f, 1.80f, z * .90f), V(x * .70f, 2.30f, z * .90f), .075f, p.A.Timber);
                }
            for (int side = -1; side <= 1; side += 2)
                p.Cube("Main roof beam " + side, V(0, 2.31f, side * .90f), V(2.75f, .16f, .13f), p.A.Timber);
            for (int i = 0; i < 8; i++)
                p.Cube("Open roof rafter " + i, V(-1.25f + i * .357f, 2.45f, 0), V(.10f, .12f, 2.55f), p.A.Cut);
            for (int i = 0; i < 4; i++)
                p.Cube("Side trellis slat " + i, V(-1.10f, .65f + i * .24f, 0), V(.05f, .045f, 1.75f), p.A.Timber);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        sealed class Prop
        {
            public readonly GameObject Root;
            public readonly WoodAssets A;
            readonly Transform visual;

            public Prop(string name, WoodAssets assets)
            {
                A = assets;
                Root = SkyWorldPrefabUtility.Node(name);
                visual = SkyWorldPrefabUtility.Node("Visual", Root.transform).transform;
            }

            public GameObject Cube(string name, Vector3 position, Vector3 size, Material material, Quaternion? rotation = null)
            {
                var item = SkyWorldPrefabUtility.Primitive(name, PrimitiveType.Cube, visual, position, size, material);
                item.transform.localRotation = rotation ?? Quaternion.identity;
                return item;
            }

            public void Beam(string name, Vector3 start, Vector3 end, float width, Material material)
            {
                Cube(name, (start + end) * .5f, V(width, (end - start).magnitude, width), material,
                    Quaternion.FromToRotation(Vector3.up, end - start));
            }

            public GameObject Part(string name, Mesh mesh, Material[] materials, Vector3 position, Vector3 size, Quaternion? rotation = null)
            {
                var item = SkyWorldPrefabUtility.Node(name, visual);
                item.transform.localPosition = position;
                item.transform.localRotation = rotation ?? Quaternion.identity;
                item.transform.localScale = size;
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                item.AddComponent<MeshRenderer>().sharedMaterials = materials;
                return item;
            }

            public void Log(string name, Vector3 start, Vector3 end, float radius)
            {
                Part(name, A.Log, new[] { A.Bark, A.Cut }, (start + end) * .5f,
                    V(radius * 2, (end - start).magnitude, radius * 2), Quaternion.FromToRotation(Vector3.up, end - start));
            }

            public void Tube(string name, Vector3 start, Vector3 end, float radius)
            {
                Part(name, A.Hollow, new[] { A.Bark, A.DarkInside, A.Cut }, (start + end) * .5f,
                    V(radius * 2, (end - start).magnitude, radius * 2), Quaternion.FromToRotation(Vector3.up, end - start));
            }

            public void Blob(string name, Material material, Vector3 position, Vector3 size)
                => Part(name, A.Mound, new[] { material }, position, size);

            public void Ground()
            {
                visual.localPosition -= Vector3.up * SkyArt.LocalBounds(Root).min.y;
                Root.transform.localScale = Vector3.one;
            }
        }

        sealed class WoodAssets
        {
            public readonly string Folder;
            public readonly Material Bark, Cut, Timber, Weathered, DarkInside, Iron, Moss, Soil, Leaf, Blossom;
            Mesh log, hollow, picket, mound;
            public Mesh Log => log ? log : (log = MeshAsset("Wood faceted trunk", () => TrunkMesh(false)));
            public Mesh Hollow => hollow ? hollow : (hollow = MeshAsset("Wood hollow trunk", () => TrunkMesh(true)));
            public Mesh Picket => picket ? picket : (picket = MeshAsset("Wood pointed picket", PicketMesh));
            public Mesh Mound => mound ? mound : (mound = MeshAsset("Wood moss and flower form", MoundMesh));

            public WoodAssets(string game)
            {
                Folder = SkyWorldPrefabUtility.Root(game);
                string materials = Folder + "/Support/Nature/Materials";
                Bark = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood bark", new Color(.29f, .23f, .17f));
                Cut = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood cut ends", new Color(.70f, .56f, .35f));
                Timber = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood warm timber", new Color(.55f, .40f, .25f));
                Weathered = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood weathered timber", new Color(.42f, .38f, .30f));
                DarkInside = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood hollow interior", new Color(.20f, .16f, .12f));
                Iron = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood iron fittings", new Color(.23f, .28f, .27f));
                Moss = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood moss", new Color(.35f, .50f, .26f));
                Soil = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood planter soil", new Color(.22f, .18f, .13f));
                Leaf = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood climbing leaves", new Color(.32f, .48f, .31f));
                Blossom = SkyWorldPrefabUtility.ColorMaterial(materials, "Wood planter flowers", new Color(.72f, .50f, .55f));
            }

            Mesh MeshAsset(string name, Func<Mesh> create)
            {
                string folder = Folder + "/Support/Nature/Meshes", path = folder + "/" + name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing) return existing;
                if (File.Exists(path)) throw new InvalidOperationException("Existing wood mesh was left untouched: " + path);
                SkyWorldPrefabUtility.EnsureFolder(folder);
                var mesh = create(); mesh.name = name;
                try { AssetDatabase.CreateAsset(mesh, path); return mesh; }
                catch { Object.DestroyImmediate(mesh); throw; }
            }
        }

        sealed class MeshBuilder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int>[] triangles;

            public MeshBuilder(int submeshes)
            {
                triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) triangles[i] = new List<int>();
            }

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int submesh = 0)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) { var swap = b; b = c; c = swap; }
                int index = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles[submesh].Add(index); triangles[submesh].Add(index + 1); triangles[submesh].Add(index + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int submesh = 0)
            {
                Face(a, b, c, outward, submesh); Face(a, c, d, outward, submesh);
            }

            public Mesh Finish()
            {
                var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.subMeshCount = triangles.Length;
                for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
                mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
            }
        }

        static Mesh TrunkMesh(bool hollow)
        {
            var mesh = new MeshBuilder(hollow ? 3 : 2);
            const int sides = 9;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides, b = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 bottomA = V(Mathf.Cos(a) * .5f, -.5f, Mathf.Sin(a) * .5f);
                Vector3 bottomB = V(Mathf.Cos(b) * .5f, -.5f, Mathf.Sin(b) * .5f);
                Vector3 topA = V(Mathf.Cos(a) * .43f, .5f, Mathf.Sin(a) * .43f);
                Vector3 topB = V(Mathf.Cos(b) * .43f, .5f, Mathf.Sin(b) * .43f);
                Vector3 outward = V(Mathf.Cos((a + b) * .5f), 0, Mathf.Sin((a + b) * .5f));
                mesh.Quad(bottomA, bottomB, topB, topA, outward);
                if (hollow)
                {
                    Vector3 innerBottomA = V(Mathf.Cos(a) * .31f, -.5f, Mathf.Sin(a) * .31f);
                    Vector3 innerBottomB = V(Mathf.Cos(b) * .31f, -.5f, Mathf.Sin(b) * .31f);
                    Vector3 innerTopA = V(Mathf.Cos(a) * .27f, .5f, Mathf.Sin(a) * .27f);
                    Vector3 innerTopB = V(Mathf.Cos(b) * .27f, .5f, Mathf.Sin(b) * .27f);
                    mesh.Quad(innerBottomA, innerBottomB, innerTopB, innerTopA, -outward, 1);
                    mesh.Quad(bottomA, bottomB, innerBottomB, innerBottomA, Vector3.down, 2);
                    mesh.Quad(topA, topB, innerTopB, innerTopA, Vector3.up, 2);
                }
                else
                {
                    mesh.Face(V(0, -.5f, 0), bottomA, bottomB, Vector3.down, 1);
                    mesh.Face(V(0, .5f, 0), topA, topB, Vector3.up, 1);
                }
            }
            return mesh.Finish();
        }

        static Mesh PicketMesh()
        {
            var outline = new[] { new Vector2(-.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, .80f), new Vector2(0, 1), new Vector2(-.5f, .80f) };
            var mesh = new MeshBuilder(1);
            for (int i = 0; i < outline.Length; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % outline.Length];
                Vector3 frontA = V(a.x, a.y, .5f), frontB = V(b.x, b.y, .5f);
                Vector3 backA = V(a.x, a.y, -.5f), backB = V(b.x, b.y, -.5f);
                mesh.Face(V(0, .45f, .5f), frontA, frontB, Vector3.forward);
                mesh.Face(V(0, .45f, -.5f), backA, backB, Vector3.back);
                mesh.Quad(frontA, backA, backB, frontB, V(b.y - a.y, a.x - b.x, 0));
            }
            return mesh.Finish();
        }

        static Mesh MoundMesh()
        {
            var mesh = new MeshBuilder(1);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3, b = (i + 1) * Mathf.PI / 3;
                Vector3 p = V(Mathf.Cos(a) * .5f, 0, Mathf.Sin(a) * .5f);
                Vector3 q = V(Mathf.Cos(b) * .5f, 0, Mathf.Sin(b) * .5f);
                mesh.Face(p, q, V(.04f, .5f, -.03f), Vector3.up);
                mesh.Face(p, q, V(0, -.5f, 0), Vector3.down);
            }
            return mesh.Finish();
        }
    }
}
