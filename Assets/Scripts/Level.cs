using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace HuntNight
{
    /// <summary>
    /// Builds the placeholder mansion (basement, ground floor, 2nd floor; 4x4 rooms each, joined by staircases)
    /// and the Test Area arena out of primitives.
    /// </summary>
    public static class Level
    {
        public const int N = 4;
        public const float S = 12f, H = 3.2f, T = 0.5f, DW = 2.4f, DH = 3f;
        public const float SlabT = 0.6f;                 // ceiling (0.2) + next floor (0.4)
        public const float FloorH = H + SlabT;           // 3.8 m between floors

        public struct MapRect { public Rect r; public int floor; }

        public static Transform Root;
        public static readonly List<Light> Lights = new List<Light>();
        public static readonly List<float> LightBase = new List<float>();
        public static readonly List<Material> FixtureMats = new List<Material>();
        public static readonly List<MapRect> MapRects = new List<MapRect>();
        public static Vector3 MainDoorPos, MainDoorInner;
        public static int MainRoomI = 1, MainRoomJ = 0;

        // Staircases: a flight in room (i,j) of floor f climbs to floor f+1 (rooms listed per lower floor).
        static readonly Vector2Int[] stairBasement = { new Vector2Int(3, 1), new Vector2Int(1, 3) };   // basement  -> ground
        static readonly Vector2Int[] stairGround = { new Vector2Int(0, 1), new Vector2Int(2, 2) };     // ground    -> 2nd floor

        // Test arena
        public static readonly Vector3 ArenaCenter = new Vector3(150f, 0f, 0f);
        public static Vector3 TestPlayerSpawn;
        public static readonly List<Vector3> TestKeys = new List<Vector3>();
        public static readonly List<Vector3> TestDummies = new List<Vector3>();

        static readonly bool[][,] openE = { new bool[N, N], new bool[N, N], new bool[N, N] };
        static readonly bool[][,] openN = { new bool[N, N], new bool[N, N], new bool[N, N] };
        static System.Random rnd;
        static Transform doorRoot, stairRoot;
        static Material doorMat, woodMat, wardMat, trimMat, crateMat, concreteMat, fixtureMat;

        // ------------------------------------------------------------------ helpers

        public static float FloorY(int f) { return f * FloorH; }
        public static int FloorOf(float y) { return Mathf.Clamp(Mathf.RoundToInt(y / FloorH), -1, 1); }
        public static string FloorName(int f) { return f < 0 ? "BASEMENT" : f == 0 ? "GROUND FLOOR" : "2ND FLOOR"; }

        public static Vector3 RoomCenter(int i, int j, int f = 0)
        {
            return new Vector3((i - (N - 1) * 0.5f) * S, f * FloorH, (j - (N - 1) * 0.5f) * S);
        }

        public static Vector3 Snap(Vector3 p)
        {
            NavMeshHit h;
            return NavMesh.SamplePosition(p, out h, 4f, NavMesh.AllAreas) ? h.position : p;
        }

        public static Vector3 RandomPatrolPoint(bool test)
        {
            if (test)
                return Snap(ArenaCenter + new Vector3(Random.Range(-18f, 18f), 0, Random.Range(-18f, 18f)));
            float r = Random.value;
            int f = r < 0.45f ? 0 : r < 0.75f ? 1 : -1;
            return Snap(RoomCenter(Random.Range(0, N), Random.Range(0, N), f) + new Vector3(Random.Range(-3f, 3f), 0, Random.Range(-3f, 3f)));
        }

        static bool HasStairUp(int f, int i, int j)
        {
            Vector2Int[] list = f == -1 ? stairBasement : f == 0 ? stairGround : null;
            if (list == null) return false;
            foreach (var v in list) if (v.x == i && v.y == j) return true;
            return false;
        }

        // ------------------------------------------------------------------ build

        public static void Build(Transform parent)
        {
            Root = new GameObject("Level").transform;
            Root.SetParent(parent, false);
            doorRoot = new GameObject("Doors").transform;
            doorRoot.SetParent(parent, false);
            stairRoot = new GameObject("Stairs").transform;
            stairRoot.SetParent(parent, false);

            doorMat = Gfx.Mat(new Color(.4f, .24f, .14f), 0, .2f, Gfx.Grid, 1, 1);
            woodMat = Gfx.Mat(new Color(.5f, .32f, .18f), 0, .2f, Gfx.Grid, 1, 1);
            wardMat = Gfx.Mat(new Color(.36f, .2f, .12f), 0, .2f, Gfx.Grid, 1, 1);
            trimMat = Gfx.Mat(new Color(.9f, .75f, .4f));
            crateMat = Gfx.Mat(new Color(.8f, .6f, .35f), 0, .1f, Gfx.Crate, 1, 1);
            concreteMat = Gfx.Mat(new Color(.55f, .55f, .58f), 0, .1f, Gfx.Grid, 1, 1);
            fixtureMat = Gfx.Mat(new Color(1f, .85f, .55f), 1.6f);
            FixtureMats.Add(fixtureMat);

            for (int f = -1; f <= 1; f++)
            {
                rnd = new System.Random(7313 + f * 101);
                CarveMaze(f);
                BuildFloor(f);
            }

            BuildTestArena();

            Physics.SyncTransforms();
            // minimap footprint: boxes that stick up from their floor (walls, furniture, stairs...), not slabs / lintels
            foreach (var bc in Root.GetComponentsInChildren<BoxCollider>())
            {
                var b = bc.bounds;
                int f = Mathf.Clamp(Mathf.RoundToInt(b.center.y / FloorH), -1, 1);
                float top = b.max.y - f * FloorH;
                float bottom = b.min.y - f * FloorH;
                if (top < 0.5f || bottom > 2.0f) continue;
                MapRects.Add(new MapRect { r = new Rect(b.min.x, b.min.z, b.size.x, b.size.z), floor = f });
            }

            var surf = Root.gameObject.AddComponent<NavMeshSurface>();
            surf.collectObjects = CollectObjects.Children;
            surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surf.BuildNavMesh();
        }

        static void AddLight(Vector3 pos, float range, float intensity, Color col, bool spotDown = false)
        {
            var lg = new GameObject("RoomLight");
            lg.transform.SetParent(Root, false);
            lg.transform.position = pos;
            var l = lg.AddComponent<Light>();
            if (spotDown)
            {
                // downward cone: lights its own room but not the floor above
                l.type = LightType.Spot;
                l.spotAngle = 150f;
                l.innerSpotAngle = 100f;
                lg.transform.rotation = Quaternion.Euler(90, 0, 0);
            }
            else l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            Lights.Add(l);
            LightBase.Add(intensity);
        }

        static void BuildFloor(int f)
        {
            float y0 = f * FloorH;
            Material[] wallMats;
            Material floorMat, ceilMat;
            Color lightCol; float lightI;
            if (f == 0)
            {
                wallMats = new[]
                {
                    Gfx.Mat(new Color(.55f, .42f, .36f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.40f, .46f, .44f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.52f, .38f, .42f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.48f, .46f, .36f), 0, .1f, Gfx.Grid, 3, 1),
                };
                floorMat = Gfx.Mat(new Color(.34f, .22f, .16f), 0, .25f, Gfx.Grid, 3, 3);
                ceilMat = Gfx.Mat(new Color(.2f, .19f, .19f), 0, .1f, Gfx.Grid, 3, 3);
                lightCol = new Color(1f, .78f, .5f); lightI = 11f;
            }
            else if (f == 1)
            {
                wallMats = new[]
                {
                    Gfx.Mat(new Color(.36f, .30f, .50f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.30f, .44f, .50f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.50f, .32f, .38f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.44f, .48f, .34f), 0, .1f, Gfx.Grid, 3, 1),
                };
                floorMat = Gfx.Mat(new Color(.30f, .12f, .14f), 0, .15f, Gfx.Grid, 3, 3);     // carpet
                ceilMat = Gfx.Mat(new Color(.22f, .2f, .22f), 0, .1f, Gfx.Grid, 3, 3);
                lightCol = new Color(1f, .85f, .62f); lightI = 11f;
            }
            else
            {
                wallMats = new[]
                {
                    Gfx.Mat(new Color(.40f, .42f, .45f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.34f, .38f, .40f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.42f, .40f, .38f), 0, .1f, Gfx.Grid, 3, 1),
                    Gfx.Mat(new Color(.36f, .40f, .36f), 0, .1f, Gfx.Grid, 3, 1),
                };
                floorMat = Gfx.Mat(new Color(.30f, .30f, .32f), 0, .1f, Gfx.Grid, 3, 3);
                ceilMat = Gfx.Mat(new Color(.16f, .16f, .17f), 0, .1f, Gfx.Grid, 3, 3);
                lightCol = new Color(.7f, .85f, 1f); lightI = 7f;
            }

            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    var c = RoomCenter(i, j, f);
                    bool holeAbove = HasStairUp(f, i, j);        // stair leaves this room's ceiling
                    bool holeBelow = HasStairUp(f - 1, i, j);    // stair arrives through this room's floor
                    Slab("Floor", c, y0 - 0.2f, 0.4f, floorMat, true, holeBelow);
                    Slab("Ceiling", c, y0 + H + 0.1f, 0.2f, ceilMat, false, holeAbove);
                    AddLight(c + new Vector3(0, H - 0.35f, 0), 9.5f, lightI, lightCol, true);
                    Gfx.Prim(PrimitiveType.Sphere, Root, "Fixture", c + new Vector3(0, H - 0.25f, 0), Vector3.one * .35f, fixtureMat, false);
                    if (holeAbove)
                    {
                        Stairs(c);
                        // short NavMesh link bridging the top of the flight to the floor above (baked ramp stops just short of it)
                        var lk = new GameObject("StairLink");
                        lk.transform.SetParent(Root, false);
                        Vector3 ls = c + new Vector3(-5.07f, 13.5f * FloorH / 16f, -4.45f);
                        Vector3 le = c + new Vector3(-4.8f, FloorH, -2.2f);
                        lk.transform.position = ls;
                        var link = lk.AddComponent<NavMeshLink>();
                        link.startPoint = Vector3.zero;
                        link.endPoint = le - ls;
                        link.width = 1.2f;
                        link.bidirectional = true;
                        link.UpdateLink();
                    }
                    if (holeBelow)   // railing around the opening on the arrival floor (left open at the top of the stairs, west end)
                    {
                        Gfx.Box(Root, "Railing", c + new Vector3(-2.65f, 0.5f, -3.15f), new Vector3(2.5f, 1f, 0.12f), woodMat);
                        Gfx.Box(Root, "Railing", c + new Vector3(-1.4f, 0.5f, -4.45f), new Vector3(0.12f, 1f, 2.6f), woodMat);
                    }
                    Furnish(c, f, holeAbove || holeBelow);
                }

            // internal walls
            for (int i = 0; i < N - 1; i++)
                for (int j = 0; j < N; j++)
                    Wall(RoomCenter(i, j, f) + new Vector3(S / 2, 0, 0), false, S + T, openE[f + 1][i, j], rnd.NextDouble() < .7, wallMats[(i + j) % 4]);
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N - 1; j++)
                    Wall(RoomCenter(i, j, f) + new Vector3(0, 0, S / 2), true, S + T, openN[f + 1][i, j], rnd.NextDouble() < .7, wallMats[(i * 2 + j) % 4]);

            // outer walls
            for (int j = 0; j < N; j++)
            {
                Wall(RoomCenter(0, j, f) + new Vector3(-S / 2, 0, 0), false, S + T, false, false, wallMats[1]);
                Wall(RoomCenter(N - 1, j, f) + new Vector3(S / 2, 0, 0), false, S + T, false, false, wallMats[1]);
            }
            for (int i = 0; i < N; i++)
            {
                Wall(RoomCenter(i, N - 1, f) + new Vector3(0, 0, S / 2), true, S + T, false, false, wallMats[2]);
                if (f == 0 && i == MainRoomI) BuildMainDoor(RoomCenter(i, 0, f) + new Vector3(0, 0, -S / 2), wallMats[2]);
                else Wall(RoomCenter(i, 0, f) + new Vector3(0, 0, -S / 2), true, S + T, false, false, wallMats[2]);
            }
        }

        /// <summary>Horizontal slab for one room; with a hole leaves the south-west corner open for the staircase.</summary>
        static void Slab(string name, Vector3 c, float yCenter, float thick, Material m, bool collider, bool hole)
        {
            if (!hole)
            {
                Gfx.Box(Root, name, new Vector3(c.x, yCenter, c.z), new Vector3(S, thick, S), m, collider);
                return;
            }
            const float hx = -1.4f, hz = -3.15f;
            Gfx.Box(Root, name, new Vector3(c.x + (hx + 6f) / 2f, yCenter, c.z), new Vector3(6f - hx, thick, S), m, collider);
            Gfx.Box(Root, name, new Vector3(c.x + (-6f + hx) / 2f, yCenter, c.z + (hz + 6f) / 2f), new Vector3(hx + 6f, thick, 6f - hz), m, collider);
        }

        /// <summary>16-step flight along the south wall, climbing east, from this room's floor up to the next floor.</summary>
        static void Stairs(Vector3 c)
        {
            const int steps = 16;
            const float run = 4.35f, width = 2.6f;
            float tread = run / steps, rise = FloorH / steps;
            // visible steps (solid, walkable by the player) live outside the NavMesh bake...
            // bottom step is at the open (east) end, x = -1.4; the top is against the west wall, x = -5.75
            for (int k = 1; k <= steps; k++)
                Gfx.Box(stairRoot, "Step", c + new Vector3(-1.4f - (k - .5f) * tread, k * rise / 2f, -4.45f), new Vector3(tread, k * rise, width), concreteMat);
            // ...and an invisible ramp through the step noses gives the AI a smooth, reliable surface to path over.
            float len = Mathf.Sqrt(run * run + FloorH * FloorH);
            float ang = Mathf.Atan2(FloorH, run) * Mathf.Rad2Deg;
            Vector3 mid = c + new Vector3(-1.4f - run / 2f, FloorH / 2f, -4.45f);
            Vector3 normal = new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad), 0f);
            var ramp = Gfx.Box(Root, "StairRamp", mid - normal * 0.15f, new Vector3(len, 0.3f, width), concreteMat);
            ramp.transform.rotation = Quaternion.Euler(0, 0, -ang);
            ramp.GetComponent<MeshRenderer>().enabled = false;
        }

        // ------------------------------------------------------------------ mansion

        static void CarveMaze(int f)
        {
            var oe = openE[f + 1]; var on = openN[f + 1];
            var vis = new bool[N, N];
            var stack = new Stack<Vector2Int>();
            stack.Push(Vector2Int.zero);
            vis[0, 0] = true;
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (stack.Count > 0)
            {
                var c = stack.Peek();
                var opts = new List<Vector2Int>();
                foreach (var d in dirs)
                {
                    var n = c + d;
                    if (n.x >= 0 && n.y >= 0 && n.x < N && n.y < N && !vis[n.x, n.y]) opts.Add(n);
                }
                if (opts.Count == 0) { stack.Pop(); continue; }
                var nx = opts[rnd.Next(opts.Count)];
                OpenBetween(oe, on, c, nx);
                vis[nx.x, nx.y] = true;
                stack.Push(nx);
            }
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    if (i < N - 1 && !oe[i, j] && rnd.NextDouble() < .35) oe[i, j] = true;
                    if (j < N - 1 && !on[i, j] && rnd.NextDouble() < .35) on[i, j] = true;
                }
        }

        static void OpenBetween(bool[,] oe, bool[,] on, Vector2Int a, Vector2Int b)
        {
            if (b.x == a.x + 1) oe[a.x, a.y] = true;
            else if (b.x == a.x - 1) oe[b.x, b.y] = true;
            else if (b.y == a.y + 1) on[a.x, a.y] = true;
            else on[b.x, b.y] = true;
        }

        /// <summary>A wall of given length; optionally with a doorway (and a sliding door) in the middle.</summary>
        static void Wall(Vector3 c, bool alongX, float len, bool open, bool withDoor, Material m, float height = H)
        {
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            Vector3 Size(float l, float h) { return alongX ? new Vector3(l, h, T) : new Vector3(T, h, l); }
            if (!open)
            {
                Gfx.Box(Root, "Wall", c + Vector3.up * height / 2, Size(len, height), m);
                return;
            }
            float side = (len - DW) / 2f;
            Gfx.Box(Root, "WallA", c + axis * -(DW / 2 + side / 2) + Vector3.up * height / 2, Size(side, height), m);
            Gfx.Box(Root, "WallB", c + axis * (DW / 2 + side / 2) + Vector3.up * height / 2, Size(side, height), m);
            Gfx.Box(Root, "Lintel", c + Vector3.up * (DH + (height - DH) / 2), Size(DW, height - DH), m);
            if (withDoor)
            {
                var size = alongX ? new Vector3(DW, DH, .2f) : new Vector3(.2f, DH, DW);
                var d = Gfx.Box(doorRoot, "Door", c + Vector3.up * DH / 2, size, doorMat);
                var door = d.AddComponent<Door>();
                door.closedPos = d.transform.position;
                door.openPos = door.closedPos + axis * (DW * 0.96f);
            }
        }

        static void BuildMainDoor(Vector3 mc, Material m)
        {
            Wall(mc, true, S + T, true, false, m);
            var panelMat = Gfx.Mat(new Color(.5f, .1f, .1f), 0, .2f, Gfx.Grid, 1, 1);
            Gfx.Box(doorRoot, "MainDoor", mc + Vector3.up * DH / 2, new Vector3(DW, DH, .3f), panelMat);
            var sign = Gfx.Mat(new Color(.2f, 1f, .3f), 2f);
            FixtureMats.Add(sign);
            Gfx.Box(Root, "ExitSign", mc + new Vector3(0, DH - .1f, .3f), new Vector3(1.4f, .15f, .05f), sign, false);
            AddLight(mc + new Vector3(0, 2.6f, 1.5f), 6f, 1.2f, new Color(.4f, 1f, .5f));
            MainDoorPos = mc;
            MainDoorInner = mc + new Vector3(0, 0, 1.6f);
        }

        static void Furnish(Vector3 c, int f, bool stairRoom)
        {
            bool basement = f < 0;
            var corners = new List<Vector2Int> { new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1) };
            if (stairRoom) corners.Remove(new Vector2Int(-1, -1));      // south-west corner belongs to the staircase
            for (int k = corners.Count - 1; k > 0; k--)
            {
                int r = rnd.Next(k + 1);
                var tmp = corners[k]; corners[k] = corners[r]; corners[r] = tmp;
            }
            int n = corners.Count;
            if (n > 0 && rnd.NextDouble() < (basement ? .45 : .8)) Wardrobe(c + new Vector3(corners[0].x * 3.8f, 0, corners[0].y * 5.3f), corners[0].y);
            if (n > 1 && rnd.NextDouble() < (basement ? .25 : .85))
                Gfx.Box(Root, "Table", c + new Vector3(corners[1].x * 3.6f, .45f, corners[1].y * 3.3f), new Vector3(2.2f, .9f, 1.3f), woodMat);
            if (n > 2 && rnd.NextDouble() < (basement ? .9 : .6))
            {
                Gfx.Box(Root, "Crate", c + new Vector3(corners[2].x * 4.4f, .55f, corners[2].y * 4.3f), Vector3.one * 1.1f, crateMat);
                if (rnd.NextDouble() < .4)
                    Gfx.Box(Root, "CrateTop", c + new Vector3(corners[2].x * 4.4f, 1.4f, corners[2].y * 4.3f), Vector3.one * .8f, crateMat);
            }
            if (n > 3 && rnd.NextDouble() < .3) Wardrobe(c + new Vector3(corners[3].x * 3.8f, 0, corners[3].y * 5.3f), corners[3].y);
            if (n > 0 && rnd.NextDouble() < (basement ? .7 : .45))
            {
                var p = corners[rnd.Next(n)];
                Gfx.Box(Root, "Pillar", c + new Vector3(p.x * 2.6f, H / 2, p.y * 2.6f), new Vector3(.9f, H, .9f), concreteMat);
            }
        }

        /// <summary>Wardrobe against a wall. sz = which wall it is against (+1 north wall, -1 south wall); it faces away from the wall.</summary>
        static void Wardrobe(Vector3 p, int sz)
        {
            var root = new GameObject("Wardrobe");
            root.transform.SetParent(Root, false);
            root.transform.position = p;
            Gfx.Box(root.transform, "Body", new Vector3(0, 1.25f, 0), new Vector3(1.7f, 2.5f, .9f), wardMat);
            Gfx.Box(root.transform, "Seam", new Vector3(0, 1.25f, -sz * .46f), new Vector3(.04f, 2.3f, .03f), trimMat, false);
            Gfx.Box(root.transform, "HandleL", new Vector3(-.12f, 1.2f, -sz * .47f), new Vector3(.05f, .3f, .05f), trimMat, false);
            Gfx.Box(root.transform, "HandleR", new Vector3(.12f, 1.2f, -sz * .47f), new Vector3(.05f, .3f, .05f), trimMat, false);
            var hs = root.AddComponent<HideSpot>();
            hs.inside = p;
            hs.entry = p + new Vector3(0, 0, -sz * 1.4f);
            hs.yaw = sz > 0 ? 180f : 0f;
        }

        // ------------------------------------------------------------------ test arena

        static void BuildTestArena()
        {
            var c = ArenaCenter;
            var floor = Gfx.Mat(new Color(.5f, .55f, .5f), 0, .15f, Gfx.Grid, 22, 22);
            var wall = Gfx.Mat(new Color(.35f, .38f, .45f), 0, .1f, Gfx.Grid, 11, 2);
            var fixture = FixtureMats[0];
            Gfx.Box(Root, "ArenaFloor", c + new Vector3(0, -.2f, 0), new Vector3(44, .4f, 44), floor);
            Gfx.Box(Root, "ArenaWallN", c + new Vector3(0, 2.5f, 22.3f), new Vector3(45.2f, 5, .6f), wall);
            Gfx.Box(Root, "ArenaWallS", c + new Vector3(0, 2.5f, -22.3f), new Vector3(45.2f, 5, .6f), wall);
            Gfx.Box(Root, "ArenaWallE", c + new Vector3(22.3f, 2.5f, 0), new Vector3(.6f, 5, 45.2f), wall);
            Gfx.Box(Root, "ArenaWallW", c + new Vector3(-22.3f, 2.5f, 0), new Vector3(.6f, 5, 45.2f), wall);
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    AddLight(c + new Vector3(x * 14f, 5.5f, z * 14f), 26f, 4f, new Color(1f, .9f, .75f));
                    Gfx.Prim(PrimitiveType.Sphere, Root, "Fixture", c + new Vector3(x * 14f, 5.3f, z * 14f), Vector3.one * .4f, fixture, false);
                }

            TestPlayerSpawn = c + new Vector3(-18f, 0, -18f);
            Gfx.Sign(Root, c + new Vector3(-18f, 3.2f, -21.6f), 0f, "TEST AREA - START", 6f);

            // --- cover field: crates, pillars, low walls
            Vector2[] crates = { new Vector2(-8, -6), new Vector2(-5, -9), new Vector2(-2, -4), new Vector2(3, -7), new Vector2(7, -3), new Vector2(-6, 2), new Vector2(0, 1), new Vector2(5, 3), new Vector2(-9, -12) };
            foreach (var p in crates) Gfx.Box(Root, "Crate", c + new Vector3(p.x, .75f, p.y), Vector3.one * 1.5f, crateMat);
            Gfx.Box(Root, "CrateTop", c + new Vector3(-2, 1.9f, -4), Vector3.one * 1f, crateMat);
            Vector2[] pillars = { new Vector2(4, -12), new Vector2(-3, 6), new Vector2(8, 7), new Vector2(-12, -4) };
            foreach (var p in pillars) Gfx.Box(Root, "Pillar", c + new Vector3(p.x, 2f, p.y), new Vector3(1.2f, 4, 1.2f), concreteMat);
            Gfx.Box(Root, "LowWall", c + new Vector3(-10, .6f, -1), new Vector3(5, 1.2f, .5f), concreteMat);
            Gfx.Box(Root, "LowWall", c + new Vector3(2, .6f, -1), new Vector3(.5f, 1.2f, 4), concreteMat);
            Gfx.Box(Root, "LowWall", c + new Vector3(10, .6f, -8), new Vector3(4, 1.2f, .5f), concreteMat);
            Gfx.Sign(Root, c + new Vector3(0, 3.2f, -21.6f), 0f, "COVER FIELD", 6f);

            // --- platform with ramp (south side) and steps (east side)
            Gfx.Box(Root, "Platform", c + new Vector3(17, .75f, -12), new Vector3(6, 1.5f, 6), concreteMat);
            var ramp = Gfx.Box(Root, "Ramp", c + new Vector3(17, .6f, -17.5f), new Vector3(4, .3f, 5.22f), concreteMat);
            ramp.transform.rotation = Quaternion.Euler(-16.7f, 0, 0);
            for (int k = 1; k <= 6; k++)
                Gfx.Box(Root, "Step", c + new Vector3(20 + .8f * (6 - k) + .4f, .125f * k, -12), new Vector3(.8f, .25f * k, 4), concreteMat);
            TestKeys.Add(c + new Vector3(17, 1.5f, -12));
            Gfx.Sign(Root, c + new Vector3(17, 3.2f, -21.6f), 0f, "RAMP + STEPS", 6f);

            // --- hide & door room (north-west)
            var rc = c + new Vector3(-14, 0, 10);
            Wall(rc + new Vector3(0, 0, -5), true, 10.5f, true, true, wall);      // south wall with sliding door
            Wall(rc + new Vector3(0, 0, 5), true, 10.5f, false, false, wall);     // north
            Wall(rc + new Vector3(5, 0, 0), false, 10.5f, false, false, wall);    // east
            Wall(rc + new Vector3(-5, 0, 0), false, 10.5f, true, false, wall);    // west (open doorway)
            Wardrobe(rc + new Vector3(-3, 0, 4.3f), 1);
            Wardrobe(rc + new Vector3(3, 0, 4.3f), 1);
            Gfx.Box(Root, "Table", rc + new Vector3(3, .45f, -2), new Vector3(2.2f, .9f, 1.3f), woodMat);
            TestKeys.Add(rc + new Vector3(0, 0, 1));
            Gfx.Sign(Root, rc + new Vector3(0, 3.2f, 5.4f), 180f, "HIDE + DOOR TEST", 6f);

            // --- shooting range / dummy lane (north)
            for (int k = 0; k < 5; k++) TestDummies.Add(c + new Vector3(-8 + k * 5.5f, 0, 17));
            for (int k = 0; k < 4; k++) Gfx.Box(Root, "RangeCover", c + new Vector3(-5 + k * 5.5f, .6f, 12), new Vector3(2.4f, 1.2f, .5f), concreteMat);
            Gfx.Sign(Root, c + new Vector3(0, 3.2f, 21.6f), 180f, "SHOOTING RANGE", 6f);

            // --- key + trap corner (north-east)
            Gfx.Box(Root, "Pedestal", c + new Vector3(16, .5f, 14), new Vector3(1.2f, 1f, 1.2f), concreteMat);
            TestKeys.Add(c + new Vector3(16, 1f, 14));
            Gfx.Sign(Root, c + new Vector3(16, 3.2f, 21.6f), 180f, "KEY + TRAP CORNER", 6f);
        }
    }
}
