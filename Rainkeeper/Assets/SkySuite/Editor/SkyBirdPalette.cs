using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SkySuite.Editor
{
    /// <summary>Static decorative birds in metres, facing +Z, with grounded unit-scale roots.</summary>
    public static class SkyBirdPalette
    {
        public static List<GameObject> Build(string game)
        {
            var assets = new BirdAssets(game);
            var birds = new List<GameObject>();
            Save("Robin - perched", Robin);
            Save("Sparrow - looking aside", Sparrow);
            Save("Goldfinch - perched", Goldfinch);
            Save("Blue jay - crested", BlueJay);
            Save("Blackbird - singing", Blackbird);
            Save("Dove - resting", Dove);
            Save("Owl - watching", Owl);
            Save("Gull - landing wings", Gull);
            Save("Mallard duck - standing", Duck);
            Save("Heron - wading", Heron);
            Save("Hummingbird - raised wings", Hummingbird);
            Save("Swallow - gliding", Swallow);
            return birds;

            void Save(string name, Action<Bird> compose)
            {
                birds.Add(SkyWorldPrefabUtility.Save(assets.Folder + "/" + name + ".prefab", () =>
                {
                    var bird = new Bird(name, assets);
                    try
                    {
                        compose(bird);
                        bird.Ground();
                        return bird.Root;
                    }
                    catch { Object.DestroyImmediate(bird.Root); throw; }
                }));
            }
        }

        static void Robin(Bird b)
        {
            b.Blob("Round brown body", b.A.Brown, V(0, .17f, 0), V(.19f, .22f, .25f));
            b.Blob("Orange breast", b.A.Rust, V(0, .18f, .083f), V(.155f, .18f, .13f));
            b.Blob("Round head", b.A.Brown, V(0, .315f, .065f), V(.14f, .135f, .14f));
            b.Blob("Orange face", b.A.Rust, V(0, .305f, .112f), V(.112f, .098f, .07f));
            b.FoldedWings(b.A.DarkBrown, .085f, .19f, -.015f, .14f, .21f);
            b.FanTail(b.A.DarkBrown, V(0, .16f, -.09f), .13f, .038f, 3, 10);
            b.Beak("Fine beak", b.A.Charcoal, V(0, .31f, .13f), .026f, .024f, .045f);
            b.SideEyes(V(0, .333f, .093f), .061f, .012f);
            b.Legs(.034f, .08f, .02f, b.A.Brown);
        }

        static void Sparrow(Bird b)
        {
            b.Blob("Compact body", b.A.Brown, V(0, .145f, -.012f), V(.17f, .18f, .23f));
            b.Blob("Buff belly", b.A.Buff, V(0, .13f, .068f), V(.13f, .14f, .12f));
            var head = b.Group("Head turned right", V(0, .266f, .065f), Quaternion.Euler(0, 24, 0));
            b.Blob("Head", b.A.Buff, V(0, 0, 0), V(.125f, .12f, .13f), head);
            b.Blob("Chestnut cap", b.A.DarkBrown, V(0, .036f, -.007f), V(.126f, .075f, .12f), head);
            b.Blob("Black bib", b.A.Charcoal, V(0, -.035f, .049f), V(.062f, .05f, .033f), head);
            b.Beak("Seed beak", b.A.Horn, V(0, -.005f, .055f), .04f, .033f, .036f, head);
            b.SideEyes(V(0, .012f, .034f), .054f, .011f, head);
            b.FoldedWings(b.A.DarkBrown, .076f, .15f, -.027f, .12f, .18f);
            b.Blob("Left buff wing bar", b.A.Buff, V(-.093f, .17f, -.025f), V(.015f, .025f, .13f));
            b.Blob("Right buff wing bar", b.A.Buff, V(.093f, .17f, -.025f), V(.015f, .025f, .13f));
            b.FanTail(b.A.DarkBrown, V(0, .12f, -.095f), .12f, .028f, 3, 7);
            b.Legs(.029f, .068f, .02f, b.A.Brown);
        }

        static void Goldfinch(Bird b)
        {
            b.Blob("Slender buff body", b.A.Buff, V(0, .15f, -.008f), V(.14f, .175f, .20f));
            b.Blob("Cream breast", b.A.Cream, V(0, .16f, .055f), V(.105f, .135f, .11f));
            b.Blob("Black head", b.A.Charcoal, V(0, .267f, .055f), V(.11f, .115f, .115f));
            b.Blob("White nape", b.A.Cream, V(0, .266f, .022f), V(.114f, .09f, .067f));
            b.Blob("Red face", b.A.Red, V(0, .267f, .099f), V(.09f, .083f, .055f));
            b.FoldedWings(b.A.Charcoal, .062f, .16f, -.022f, .13f, .19f);
            b.Blob("Left golden wing panel", b.A.Yellow, V(-.084f, .158f, -.018f), V(.014f, .037f, .13f));
            b.Blob("Right golden wing panel", b.A.Yellow, V(.084f, .158f, -.018f), V(.014f, .037f, .13f));
            b.FanTail(b.A.Charcoal, V(0, .12f, -.083f), .14f, .025f, 3, 6);
            b.Beak("Pointed ivory seed beak", b.A.Horn, V(0, .265f, .115f), .029f, .026f, .04f);
            b.SideEyes(V(0, .285f, .083f), .046f, .009f);
            b.Legs(.025f, .07f, .018f, b.A.Pink);
        }

        static void BlueJay(Bird b)
        {
            b.Blob("Alert body", b.A.Blue, V(0, .22f, -.015f), V(.21f, .25f, .30f));
            b.Blob("White breast", b.A.Cream, V(0, .23f, .085f), V(.165f, .21f, .145f));
            b.Blob("Blue head", b.A.Blue, V(0, .39f, .07f), V(.16f, .155f, .16f));
            b.Blob("White face", b.A.Cream, V(0, .378f, .124f), V(.13f, .095f, .08f));
            b.Part("Tall pointed crest", b.A.Beak, b.A.Blue, V(0, .438f, .025f), V(.095f, .07f, .14f), Quaternion.Euler(-65, 180, 0));
            b.Blob("Black collar", b.A.Charcoal, V(0, .326f, .07f), V(.155f, .045f, .13f));
            b.FoldedWings(b.A.DeepBlue, .096f, .235f, -.04f, .18f, .27f);
            for (int i = 0; i < 3; i++)
            {
                float z = -.025f - i * .045f;
                b.Blob("Left wing bar " + i, b.A.Cream, V(-.122f, .245f, z), V(.018f, .023f, .018f));
                b.Blob("Right wing bar " + i, b.A.Cream, V(.122f, .245f, z), V(.018f, .023f, .018f));
            }
            b.FanTail(b.A.DeepBlue, V(0, .18f, -.13f), .26f, .038f, 3, 7);
            b.Beak("Strong black beak", b.A.Charcoal, V(0, .387f, .145f), .04f, .035f, .065f);
            b.SideEyes(V(0, .411f, .113f), .068f, .012f);
            b.Legs(.042f, .11f, .018f, b.A.Charcoal);
        }

        static void Blackbird(Bird b)
        {
            b.Blob("Sleek body", b.A.Charcoal, V(0, .225f, -.025f), V(.215f, .25f, .32f));
            b.Blob("Upright neck", b.A.Charcoal, V(0, .35f, .065f), V(.125f, .16f, .13f));
            b.Blob("Singing head", b.A.Charcoal, V(0, .435f, .085f), V(.145f, .135f, .15f));
            b.FoldedWings(b.A.BlackWing, .095f, .24f, -.06f, .19f, .28f);
            b.FanTail(b.A.Charcoal, V(0, .18f, -.15f), .27f, .042f, 3, 5);
            b.Part("Upper open singing beak", b.A.Beak, b.A.Orange, V(0, .44f, .15f), V(.037f, .023f, .075f), Quaternion.Euler(-15, 0, 0));
            b.Part("Lower open singing beak", b.A.Beak, b.A.Orange, V(0, .423f, .15f), V(.035f, .016f, .067f), Quaternion.Euler(12, 0, 0));
            b.SideEyes(V(0, .455f, .12f), .062f, .012f, null, b.A.Orange);
            b.Legs(.04f, .12f, .015f, b.A.Charcoal);
        }

        static void Dove(Bird b)
        {
            b.Blob("Plump dove body", b.A.WarmGrey, V(0, .18f, -.025f), V(.26f, .28f, .36f));
            b.Blob("Soft breast", b.A.PaleGrey, V(0, .23f, .095f), V(.185f, .23f, .19f));
            b.Blob("Slender neck", b.A.WarmGrey, V(0, .345f, .085f), V(.11f, .19f, .12f));
            b.Blob("Small dove head", b.A.PaleGrey, V(0, .445f, .105f), V(.135f, .13f, .15f));
            b.FoldedWings(b.A.WarmGrey, .115f, .205f, -.055f, .20f, .32f);
            b.FanTail(b.A.PaleGrey, V(0, .15f, -.16f), .21f, .065f, 5, 17);
            b.Beak("Tiny dove beak", b.A.Charcoal, V(0, .439f, .17f), .024f, .021f, .045f);
            b.SideEyes(V(0, .462f, .139f), .056f, .011f);
            b.Legs(.048f, .08f, .025f, b.A.Pink);
        }

        static void Owl(Bird b)
        {
            b.Blob("Upright owl body", b.A.DarkBrown, V(0, .21f, -.02f), V(.29f, .32f, .25f));
            b.Blob("Cream chest", b.A.Buff, V(0, .20f, .083f), V(.205f, .25f, .09f));
            b.Blob("Broad owl head", b.A.Brown, V(0, .425f, .025f), V(.275f, .235f, .22f));
            for (int side = -1; side <= 1; side += 2)
            {
                b.Blob("Facial disc " + side, b.A.Cream, V(side * .065f, .425f, .111f), V(.13f, .15f, .045f));
                b.Blob("Golden eye " + side, b.A.Yellow, V(side * .064f, .438f, .134f), V(.069f, .074f, .028f));
                b.Blob("Forward pupil " + side, b.A.Charcoal, V(side * .064f, .438f, .148f), V(.032f, .047f, .013f));
                b.Blob("Eye glint " + side, b.A.White, V(side * .064f - .006f, .449f, .154f), V(.009f, .011f, .006f));
                b.Part("Ear tuft " + side, b.A.Beak, b.A.DarkBrown, V(side * .097f, .505f, -.005f), V(.065f, .045f, .10f), Quaternion.Euler(-78, 0, -side * 18));
            }
            b.Beak("Hooked owl beak", b.A.Horn, V(0, .405f, .137f), .035f, .04f, .045f);
            b.FoldedWings(b.A.Brown, .133f, .22f, -.035f, .25f, .22f);
            b.FanTail(b.A.DarkBrown, V(0, .13f, -.12f), .12f, .042f, 3, 8);
            b.Legs(.062f, .065f, .035f, b.A.Horn, .014f);
            for (int row = 0; row < 3; row++)
                for (int side = -1; side <= 1; side += 2)
                    b.Blob("Chest feather " + row + " " + side, b.A.Brown, V(side * .044f, .13f + row * .055f, .128f), V(.023f, .032f, .012f));
        }

        static void Gull(Bird b)
        {
            b.Blob("Streamlined white body", b.A.White, V(0, .22f, -.035f), V(.22f, .22f, .40f));
            b.Blob("Landing neck", b.A.White, V(0, .32f, .115f), V(.11f, .18f, .12f));
            b.Blob("White gull head", b.A.White, V(0, .407f, .16f), V(.135f, .135f, .17f));
            b.SpreadWings(b.A.Wing, b.A.PaleGrey, V(0, .28f, -.025f), .105f, .58f, .28f, 13);
            b.SpreadWings(b.A.Wing, b.A.Charcoal, V(0, .283f, -.025f), .49f, .22f, .20f, 13);
            b.FanTail(b.A.White, V(0, .20f, -.21f), .19f, .065f, 3, 10);
            b.Beak("Long yellow bill", b.A.Yellow, V(0, .401f, .232f), .04f, .034f, .105f);
            b.SideEyes(V(0, .432f, .197f), .056f, .011f);
            b.Legs(.048f, .13f, .055f, b.A.Pink, .008f);
        }

        static void Duck(Bird b)
        {
            b.Blob("Broad horizontal duck body", b.A.WarmGrey, V(0, .18f, -.055f), V(.31f, .25f, .43f));
            b.Blob("Chestnut duck breast", b.A.Rust, V(0, .235f, .105f), V(.22f, .23f, .19f));
            b.Blob("Green neck", b.A.Green, V(0, .34f, .13f), V(.11f, .22f, .125f));
            b.Blob("White neck ring", b.A.White, V(0, .292f, .13f), V(.12f, .032f, .132f));
            b.Blob("Mallard head", b.A.Green, V(0, .445f, .16f), V(.16f, .145f, .17f));
            b.Part("Flat yellow duck bill", b.A.Bill, b.A.Yellow, V(0, .426f, .222f), V(.105f, .05f, .11f));
            b.FoldedWings(b.A.Brown, .14f, .205f, -.08f, .185f, .31f);
            b.Blob("Left blue speculum", b.A.DeepBlue, V(-.165f, .22f, -.07f), V(.018f, .055f, .13f));
            b.Blob("Right blue speculum", b.A.DeepBlue, V(.165f, .22f, -.07f), V(.018f, .055f, .13f));
            b.FanTail(b.A.Charcoal, V(0, .225f, -.24f), .115f, .04f, 3, 12, 28);
            b.SideEyes(V(0, .468f, .202f), .069f, .011f);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Between("Orange leg " + side, b.A.Orange, V(side * .065f, .095f, .015f), V(side * .065f, .02f, .035f), .012f);
                b.Part("Webbed foot " + side, b.A.Bill, b.A.Orange, V(side * .065f, .014f, .015f), V(.10f, .023f, .12f));
            }
        }

        static void Heron(Bird b)
        {
            b.Blob("Long heron body", b.A.Slate, V(0, .64f, -.035f), V(.25f, .30f, .43f));
            b.FoldedWings(b.A.Slate, .115f, .65f, -.065f, .26f, .38f);
            b.FanTail(b.A.Charcoal, V(0, .61f, -.235f), .16f, .045f, 3, 10);
            b.Between("Lower folded S neck", b.A.Cream, V(0, .68f, .105f), V(0, .85f, .025f), .044f);
            b.Between("Upper S neck", b.A.Cream, V(0, .85f, .025f), V(0, 1.04f, .155f), .037f);
            b.Blob("Slim heron head", b.A.Cream, V(0, 1.065f, .18f), V(.115f, .105f, .18f));
            b.Blob("Dark crown", b.A.Charcoal, V(0, 1.10f, .155f), V(.11f, .035f, .16f));
            b.Beak("Long spear beak", b.A.Horn, V(0, 1.058f, .255f), .047f, .037f, .24f);
            b.SideEyes(V(0, 1.082f, .218f), .048f, .01f, null, b.A.Yellow);
            b.Between("Left long leg", b.A.Horn, V(-.055f, .55f, -.02f), V(-.06f, .035f, .035f), .012f);
            b.Between("Right long leg", b.A.Horn, V(.055f, .55f, -.03f), V(.08f, .035f, -.03f), .012f);
            b.Toes(-.06f, .035f, b.A.Horn, .11f, .008f);
            b.Toes(.08f, -.03f, b.A.Horn, .11f, .008f);
            b.Part("Trailing head plume", b.A.Feather, b.A.Charcoal, V(0, 1.10f, .13f), V(.022f, .02f, .18f), Quaternion.Euler(8, 180, 0));
        }

        static void Hummingbird(Bird b)
        {
            b.Blob("Tiny upright green body", b.A.Green, V(0, .11f, -.012f), V(.088f, .13f, .155f));
            b.Blob("Ruby throat", b.A.Red, V(0, .16f, .048f), V(.06f, .07f, .04f));
            b.Blob("Tiny hummingbird head", b.A.Green, V(0, .205f, .055f), V(.082f, .078f, .09f));
            b.SpreadWings(b.A.NarrowWing, b.A.WingGrey, V(0, .15f, -.01f), .037f, .24f, .12f, 52);
            b.FanTail(b.A.DeepGreen, V(0, .08f, -.07f), .15f, .02f, 3, 12);
            b.Beak("Needle beak", b.A.Charcoal, V(0, .204f, .093f), .012f, .011f, .14f);
            b.SideEyes(V(0, .221f, .075f), .035f, .008f);
            b.Legs(.018f, .04f, .025f, b.A.Charcoal, .0035f);
        }

        static void Swallow(Bird b)
        {
            b.Blob("Slender gliding body", b.A.DeepBlue, V(0, .105f, -.015f), V(.13f, .12f, .26f));
            b.Blob("White underside", b.A.Cream, V(0, .081f, .013f), V(.10f, .07f, .21f));
            b.Blob("Swallow head", b.A.DeepBlue, V(0, .135f, .12f), V(.102f, .105f, .12f));
            b.Blob("Rust throat", b.A.Rust, V(0, .11f, .163f), V(.075f, .06f, .04f));
            b.SpreadWings(b.A.NarrowWing, b.A.DeepBlue, V(0, .139f, -.01f), .055f, .43f, .27f, -5);
            b.Part("Long left tail streamer", b.A.Feather, b.A.DeepBlue, V(-.025f, .10f, -.12f), V(.038f, .035f, .29f), Quaternion.Euler(0, 163, 0));
            b.Part("Long right tail streamer", b.A.Feather, b.A.DeepBlue, V(.025f, .10f, -.12f), V(.038f, .035f, .29f), Quaternion.Euler(0, 197, 0));
            b.Beak("Short swallow beak", b.A.Charcoal, V(0, .132f, .174f), .032f, .02f, .025f);
            b.SideEyes(V(0, .158f, .148f), .043f, .01f);
            b.Legs(.023f, .055f, .038f, b.A.Charcoal, .004f);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        sealed class Bird
        {
            public readonly GameObject Root;
            public readonly BirdAssets A;
            readonly Transform visual;

            public Bird(string name, BirdAssets assets)
            {
                A = assets;
                Root = SkyWorldPrefabUtility.Node(name);
                visual = SkyWorldPrefabUtility.Node("Visual", Root.transform).transform;
            }

            public Transform Group(string name, Vector3 position, Quaternion rotation)
            {
                var node = SkyWorldPrefabUtility.Node(name, visual).transform;
                node.localPosition = position; node.localRotation = rotation;
                return node;
            }

            public GameObject Part(string name, Mesh mesh, Material material, Vector3 position, Vector3 scale,
                Quaternion? rotation = null, Transform parent = null)
            {
                var item = SkyWorldPrefabUtility.Node(name, parent ? parent : visual);
                item.transform.localPosition = position;
                item.transform.localRotation = rotation ?? Quaternion.identity;
                item.transform.localScale = scale;
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                item.AddComponent<MeshRenderer>().sharedMaterial = material;
                return item;
            }

            public void Blob(string name, Material material, Vector3 position, Vector3 size, Transform parent = null)
                => Part(name, A.Sphere, material, position, size, null, parent);

            public void Beak(string name, Material material, Vector3 position, float width, float height, float length, Transform parent = null)
                => Part(name, A.Beak, material, position, V(width, height, length), null, parent);

            public void Between(string name, Material material, Vector3 start, Vector3 end, float radius)
                => Part(name, A.Cylinder, material, (start + end) * .5f, V(radius * 2, (end - start).magnitude, radius * 2), Quaternion.FromToRotation(Vector3.up, end - start));

            public void SideEyes(Vector3 center, float halfWidth, float radius, Transform parent = null, Material ring = null)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var p = center + V(side * halfWidth, 0, 0);
                    if (ring) Blob("Eye ring " + side, ring, p, V(radius * 1.25f, radius * 2.65f, radius * 2.65f), parent);
                    Blob("Eye " + side, A.Charcoal, p + V(side * radius * .35f, 0, .001f), V(radius * 1.2f, radius * 2, radius * 2), parent);
                    Blob("Eye glint " + side, A.White, p + V(side * radius * .82f, radius * .32f, radius * .32f), V(radius * .25f, radius * .45f, radius * .45f), parent);
                }
            }

            public void FoldedWings(Material material, float halfWidth, float y, float z, float height, float length)
            {
                Blob("Left folded wing", material, V(-halfWidth, y, z), V(halfWidth * .65f, height, length));
                Blob("Right folded wing", material, V(halfWidth, y, z), V(halfWidth * .65f, height, length));
            }

            public void FanTail(Material material, Vector3 root, float length, float width, int count, float spread, float lift = 8)
            {
                for (int i = 0; i < count; i++)
                {
                    float angle = count == 1 ? 0 : Mathf.Lerp(-spread, spread, i / (float)(count - 1));
                    Part("Tail feather " + (i + 1), A.Feather, material, root + V(angle * .0005f, 0, 0), V(width, .05f, length), Quaternion.Euler(-lift, 180 + angle, 0));
                }
            }

            public void SpreadWings(Mesh rightMesh, Material material, Vector3 center, float halfWidth, float length, float chord, float lift)
            {
                Mesh leftMesh = rightMesh == A.NarrowWing ? A.NarrowWingLeft : A.WingLeft;
                Part("Right spread wing", rightMesh, material, center + V(halfWidth, 0, 0), V(length, .17f, chord), Quaternion.Euler(0, 0, lift));
                Part("Left spread wing", leftMesh, material, center - V(halfWidth, 0, 0), V(length, .17f, chord), Quaternion.Euler(0, 0, -lift));
            }

            public void Legs(float halfWidth, float height, float z, Material material, float radius = .006f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * halfWidth;
                    Between("Leg " + side, material, V(x, height + .025f, z - .015f), V(x, .016f, z), radius);
                    Toes(x, z, material, height * .6f, radius * .7f);
                }
            }

            public void Toes(float x, float z, Material material, float length, float radius)
            {
                for (int toe = -1; toe <= 1; toe++)
                    Between("Forward toe " + x + " " + toe, material, V(x, .014f, z), V(x + toe * length * .38f, .012f, z + length), radius);
                Between("Rear toe " + x, material, V(x, .014f, z), V(x, .012f, z - length * .45f), radius);
            }

            public void Ground()
            {
                Bounds bounds = SkyArt.LocalBounds(Root);
                visual.localPosition -= V(0, bounds.min.y, 0);
                Root.transform.localScale = Vector3.one;
            }
        }

        sealed class BirdAssets
        {
            public readonly string Folder;
            readonly string meshes;
            public readonly Mesh Sphere, Cylinder, Beak, Bill, Feather, Wing, WingLeft, NarrowWing, NarrowWingLeft;
            public readonly Material Brown, DarkBrown, Buff, Cream, Rust, Red, Yellow, Orange, Horn, Pink;
            public readonly Material Charcoal, BlackWing, White, WarmGrey, PaleGrey, Slate, WingGrey, Blue, DeepBlue, Green, DeepGreen;

            public BirdAssets(string game)
            {
                string root = SkyWorldPrefabUtility.Root(game);
                Folder = root + "/Birds";
                meshes = root + "/Support/Expanded/BirdMeshes";
                string materials = root + "/Support/Expanded/Materials";
                Material Color(string name, byte r, byte g, byte b) => SkyWorldPrefabUtility.ColorMaterial(materials, "Bird " + name, new Color32(r, g, b, 255));
                Brown = Color("warm brown", 123, 88, 60); DarkBrown = Color("dark brown", 70, 50, 38);
                Buff = Color("buff", 190, 165, 120); Cream = Color("cream", 234, 226, 204);
                Rust = Color("rust breast", 190, 80, 37); Red = Color("red mask", 177, 37, 35);
                Yellow = Color("golden yellow", 238, 190, 51); Orange = Color("orange feet", 222, 133, 38);
                Horn = Color("horn", 180, 156, 103); Pink = Color("pink feet", 165, 104, 107);
                Charcoal = Color("charcoal", 28, 32, 37); BlackWing = Color("black wing", 46, 49, 55);
                White = Color("white", 240, 241, 231); WarmGrey = Color("warm grey", 142, 145, 139);
                PaleGrey = Color("pale grey", 189, 199, 203); Slate = Color("heron slate", 104, 125, 141);
                WingGrey = Color("flight grey", 98, 112, 115); Blue = Color("jay blue", 67, 124, 180);
                DeepBlue = Color("deep blue", 35, 65, 99); Green = Color("green", 42, 118, 89);
                DeepGreen = Color("deep green", 30, 72, 63);
                Sphere = MeshAsset("Faceted ellipsoid", SphereMesh);
                Cylinder = MeshAsset("Six sided leg", CylinderMesh);
                Beak = MeshAsset("Pointed beak", BeakMesh);
                Bill = MeshAsset("Flat bill and webbed foot", BillMesh);
                Feather = MeshAsset("Tail feather", () => Plate(new[] { P(-.30f, 0), P(.30f, 0), P(.50f, .6f), P(0, 1), P(-.50f, .6f) }, false));
                Vector2[] wing = { P(0, .12f), P(.30f, .20f), P(.72f, .02f), P(1, -.30f), P(.72f, -.39f), P(.20f, -.16f) };
                Vector2[] narrow = { P(0, .12f), P(.22f, .18f), P(.70f, -.05f), P(1, -.58f), P(.64f, -.34f), P(.12f, -.10f) };
                Wing = MeshAsset("Broad spread wing right", () => Plate(wing, false));
                WingLeft = MeshAsset("Broad spread wing left", () => Plate(wing, true));
                NarrowWing = MeshAsset("Swept spread wing right", () => Plate(narrow, false));
                NarrowWingLeft = MeshAsset("Swept spread wing left", () => Plate(narrow, true));
            }

            Mesh MeshAsset(string name, Func<Mesh> create)
            {
                string path = meshes + "/" + name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing) return existing;
                if (File.Exists(path)) throw new InvalidOperationException("Existing bird mesh was left untouched: " + path);
                SkyWorldPrefabUtility.EnsureFolder(meshes);
                Mesh mesh = create(); mesh.name = name;
                try { AssetDatabase.CreateAsset(mesh, path); return mesh; }
                catch { Object.DestroyImmediate(mesh); throw; }
            }
        }

        static Vector2 P(float x, float z) => new Vector2(x, z);

        // Duplicate triangle vertices keep the small, deliberately faceted silhouettes flat-shaded.
        sealed class MeshBuilder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int> triangles = new List<int>();

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < .0000000001f) return;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) { var swap = b; b = c; c = swap; }
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            }

            public Mesh Finish()
            {
                var mesh = new Mesh();
                mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                return mesh;
            }
        }

        static Mesh SphereMesh()
        {
            var m = new MeshBuilder();
            const int segments = 10, rings = 6;
            Vector3 Point(int ring, int segment)
            {
                float latitude = -Mathf.PI * .5f + Mathf.PI * ring / rings;
                float longitude = Mathf.PI * 2 * segment / segments;
                return V(Mathf.Cos(latitude) * Mathf.Cos(longitude), Mathf.Sin(latitude), Mathf.Cos(latitude) * Mathf.Sin(longitude)) * .5f;
            }
            for (int y = 0; y < rings; y++)
                for (int x = 0; x < segments; x++)
                {
                    Vector3 a = Point(y, x), b = Point(y + 1, x), c = Point(y + 1, x + 1), d = Point(y, x + 1);
                    m.Face(a, b, c, a + b + c); m.Face(a, c, d, a + c + d);
                }
            return m.Finish();
        }

        static Mesh CylinderMesh()
        {
            var m = new MeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3, b = (i + 1) * Mathf.PI / 3;
                Vector3 p = V(Mathf.Cos(a) * .5f, -.5f, Mathf.Sin(a) * .5f);
                Vector3 q = V(Mathf.Cos(b) * .5f, -.5f, Mathf.Sin(b) * .5f);
                Vector3 r = q + Vector3.up, s = p + Vector3.up;
                Vector3 outward = p + q; outward.y = 0;
                m.Face(p, q, r, outward); m.Face(p, r, s, outward);
                m.Face(V(0, -.5f, 0), p, q, Vector3.down);
                m.Face(V(0, .5f, 0), r, s, Vector3.up);
            }
            return m.Finish();
        }

        static Mesh BeakMesh()
        {
            var m = new MeshBuilder();
            Vector3[] corners = { V(-.5f, -.5f, 0), V(.5f, -.5f, 0), V(.5f, .5f, 0), V(-.5f, .5f, 0) };
            Vector3 tip = V(0, 0, 1), center = V(0, 0, .25f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i], b = corners[(i + 1) % 4];
                m.Face(a, b, tip, (a + b + tip) / 3 - center);
            }
            m.Face(corners[0], corners[2], corners[1], Vector3.back);
            m.Face(corners[0], corners[3], corners[2], Vector3.back);
            return m.Finish();
        }

        static Mesh BillMesh()
        {
            var m = new MeshBuilder();
            Vector3[] p = { V(-.42f, -.3f, 0), V(.42f, -.3f, 0), V(.42f, .3f, 0), V(-.42f, .3f, 0), V(-.5f, -.15f, 1), V(.5f, -.15f, 1), V(.5f, .15f, 1), V(-.5f, .15f, 1) };
            int[,] sides = { { 0, 1, 2, 3 }, { 4, 7, 6, 5 }, { 0, 4, 5, 1 }, { 3, 2, 6, 7 }, { 0, 3, 7, 4 }, { 1, 5, 6, 2 } };
            Vector3 center = V(0, 0, .5f);
            for (int i = 0; i < sides.GetLength(0); i++)
            {
                Vector3 a = p[sides[i, 0]], b = p[sides[i, 1]], c = p[sides[i, 2]], d = p[sides[i, 3]];
                Vector3 outward = (a + b + c + d) * .25f - center;
                m.Face(a, b, c, outward); m.Face(a, c, d, outward);
            }
            return m.Finish();
        }

        static Mesh Plate(Vector2[] outline, bool mirror)
        {
            var m = new MeshBuilder();
            Vector3 center = Vector3.zero;
            foreach (Vector2 p in outline) center += V(mirror ? -p.x : p.x, 0, p.y);
            center /= outline.Length;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                Vector3 p = V(mirror ? -a.x : a.x, 0, a.y), q = V(mirror ? -b.x : b.x, 0, b.y);
                m.Face(p, q, center + V(0, .07f, 0), Vector3.up);
                m.Face(p, q, center - V(0, .07f, 0), Vector3.down);
            }
            return m.Finish();
        }
    }
}
