using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class TrackFeature
    {
        public Transform tr;
        public float zPos;
        public float laneX;
        public bool isRamp;
        public bool triggered;
    }

    public class HighwayEndlessTrack : MonoBehaviour
    {
        public Transform player;
        public Material roadMaterial;
        public int chunkCount = 14;
        public float chunkLength = 48f;
        public float roadWidth = 16.4f;

        private readonly List<GameObject> chunks = new List<GameObject>();
        private readonly List<float> chunkStartZ = new List<float>();
        private readonly List<GameObject> buildingPrefabs = new List<GameObject>();
        public readonly List<TrackFeature> features = new List<TrackFeature>();
        private float nextZ;

        private Material sidewalkMat, railMat, curbRed, curbWhite, lampGlow, cyanGlow, magentaGlow, orangeGlow;
        private Material tunnelWallMat, trunkMat, leafMat, darkFrame, dashMat, centerMat, oceanMat;
        private Transform oceanPlane;

        private readonly string[] buildingPaths =
        {
            "Models/city/red_building",
            "Models/city/brown_building",
            "Models/city/green_building",
            "Models/city/pizza_corner",
            "Models/city/red_corner"
        };

        public void BuildTrack()
        {
            foreach (string bp in buildingPaths)
            {
                var p = Resources.Load<GameObject>(bp);
                if (p != null) buildingPrefabs.Add(p);
            }

            dashMat       = ModelUtils.MakeLitMaterial(new Color(0.96f, 0.96f, 0.98f), 0f, 0.4f);
            centerMat     = ModelUtils.MakeLitMaterial(new Color(1f, 0.80f, 0.16f), 0f, 0.4f);
            sidewalkMat   = ModelUtils.MakeLitMaterial(new Color(0.24f, 0.26f, 0.31f), 0.1f, 0.45f);
            railMat       = ModelUtils.MakeLitMaterial(new Color(0.75f, 0.79f, 0.85f), 0.82f, 0.72f);
            curbRed       = ModelUtils.MakeLitMaterial(new Color(0.92f, 0.14f, 0.16f), 0.12f, 0.5f);
            curbWhite     = ModelUtils.MakeLitMaterial(new Color(0.96f, 0.96f, 0.98f), 0.12f, 0.5f);
            lampGlow      = ModelUtils.MakeEmissiveMaterial(new Color(1f, 0.94f, 0.78f), new Color(1f, 0.86f, 0.55f) * 4.4f);
            cyanGlow      = ModelUtils.MakeEmissiveMaterial(new Color(0.08f, 0.88f, 1f), new Color(0.08f, 0.88f, 1f) * 4.5f);
            magentaGlow   = ModelUtils.MakeEmissiveMaterial(new Color(0.98f, 0.16f, 0.82f), new Color(0.98f, 0.16f, 0.82f) * 4.2f);
            orangeGlow    = ModelUtils.MakeEmissiveMaterial(new Color(1f, 0.55f, 0.08f), new Color(1f, 0.48f, 0.05f) * 4.4f);
            tunnelWallMat = ModelUtils.MakeLitMaterial(new Color(0.09f, 0.11f, 0.16f), 0.5f, 0.72f);
            trunkMat      = ModelUtils.MakeLitMaterial(new Color(0.32f, 0.22f, 0.14f), 0f, 0.2f);
            leafMat       = ModelUtils.MakeLitMaterial(new Color(0.12f, 0.54f, 0.24f), 0.05f, 0.35f);
            darkFrame     = ModelUtils.MakeLitMaterial(new Color(0.12f, 0.14f, 0.18f), 0.65f, 0.55f);
            oceanMat      = ModelUtils.MakeLitMaterial(new Color(0.04f, 0.24f, 0.42f), 0.48f, 0.95f);

            // Shimmering Reflective Coastal Ocean Plane that follows the player
            GameObject ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(ocean.GetComponent<Collider>());
            ocean.name = "CoastalOcean";
            ocean.transform.parent = transform;
            ocean.transform.localScale = new Vector3(120f, 1f, 120f);
            ocean.transform.position = new Vector3(120f, -9.5f, 200f);
            ocean.GetComponent<Renderer>().sharedMaterial = oceanMat;
            oceanPlane = ocean.transform;

            ResetTrack();
        }

        public void ResetTrack()
        {
            foreach (var c in chunks) if (c != null) Destroy(c);
            chunks.Clear();
            chunkStartZ.Clear();
            features.Clear();

            nextZ = -chunkLength;
            for (int i = 0; i < chunkCount; i++)
            {
                chunks.Add(BuildSplineChunk(nextZ, i));
                chunkStartZ.Add(nextZ);
                nextZ += chunkLength;
            }
        }

        private Mesh BuildRibbonMesh(float zStart, float length, int segs, float halfW, float yOff, float uvTileZ)
        {
            Mesh m = new Mesh();
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            Vector2[] uvs = new Vector2[(segs + 1) * 2];
            int[] tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = zStart + t * length;
                Vector3 pL = RoadSpline.GetPoint(z, -halfW, yOff);
                Vector3 pR = RoadSpline.GetPoint(z, halfW, yOff);
                verts[i * 2] = pL;
                verts[i * 2 + 1] = pR;
                uvs[i * 2] = new Vector2(0f, t * uvTileZ);
                uvs[i * 2 + 1] = new Vector2(2f, t * uvTileZ);

                if (i < segs)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti]     = b;
                    tris[ti + 1] = b + 2;
                    tris[ti + 2] = b + 1;
                    tris[ti + 3] = b + 1;
                    tris[ti + 4] = b + 2;
                    tris[ti + 5] = b + 3;
                }
            }

            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private GameObject BuildSplineChunk(float zStart, int idx)
        {
            GameObject root = new GameObject("SplineChunk_" + idx);
            root.transform.parent = transform;

            // 1. Curved, Rolling Procedural Asphalt Road Mesh
            var roadObj = new GameObject("RoadMesh");
            roadObj.transform.parent = root.transform;
            var mf = roadObj.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildRibbonMesh(zStart, chunkLength + 0.5f, 12, roadWidth * 0.5f, 0f, 5f);
            var mr = roadObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = roadMaterial;

            // 2. Curved Sidewalk Decks (left coastal boulevard + right seawall)
            for (int side = -1; side <= 1; side += 2)
            {
                var deckObj = new GameObject("Deck_" + side);
                deckObj.transform.parent = root.transform;
                var dmf = deckObj.AddComponent<MeshFilter>();
                float inner = side > 0 ? roadWidth * 0.5f : -(roadWidth * 0.5f + 22f);
                float outer = side > 0 ? (roadWidth * 0.5f + 6f) : -roadWidth * 0.5f;
                dmf.sharedMesh = BuildOffsetRibbon(zStart, chunkLength + 0.5f, 8, inner, outer, 0.18f);
                deckObj.AddComponent<MeshRenderer>().sharedMaterial = sidewalkMat;
            }

            // 3. Curved Lane Dividers, Racing Curbs & Guardrail Posts
            float[] laneDivs = { -4f, 0f, 4f };
            for (float dz = 4f; dz < chunkLength; dz += 9.6f)
            {
                float z = zStart + dz;
                Quaternion rot = RoadSpline.GetRotation(z);

                foreach (float lx in laneDivs)
                {
                    var dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(dash.GetComponent<Collider>());
                    dash.transform.parent = root.transform;
                    dash.transform.position = RoadSpline.GetPoint(z, lx, 0.04f);
                    dash.transform.rotation = rot;
                    dash.transform.localScale = new Vector3(lx == 0f ? 0.24f : 0.14f, 0.03f, 4.4f);
                    dash.GetComponent<Renderer>().sharedMaterial = lx == 0f ? centerMat : dashMat;
                }

                // Red/White F1 curbs + Guardrail segments
                for (int side = -1; side <= 1; side += 2)
                {
                    var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(curb.GetComponent<Collider>());
                    curb.transform.parent = root.transform;
                    curb.transform.position = RoadSpline.GetPoint(z, side * (roadWidth * 0.5f - 0.18f), 0.08f);
                    curb.transform.rotation = rot;
                    curb.transform.localScale = new Vector3(0.45f, 0.10f, 4.8f);
                    curb.GetComponent<Renderer>().sharedMaterial = (((int)dz) % 2 == 0) ? curbRed : curbWhite;

                    var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(rail.GetComponent<Collider>());
                    rail.transform.parent = root.transform;
                    rail.transform.position = RoadSpline.GetPoint(z, side * (roadWidth * 0.5f + 0.32f), 0.55f);
                    rail.transform.rotation = rot;
                    rail.transform.localScale = new Vector3(0.30f, 0.85f, 9.8f);
                    rail.GetComponent<Renderer>().sharedMaterial = railMat;
                }
            }

            // 4. Neon Overpass Tunnel every 5th chunk (curves seamlessly with the spline!)
            bool isTunnel = (idx >= 2 && idx % 5 == 3);
            if (isTunnel)
            {
                for (float dz = 6f; dz < chunkLength; dz += 12f)
                {
                    float z = zStart + dz;
                    Quaternion rot = RoadSpline.GetRotation(z);
                    Material neon = ((int)dz % 24 == 6) ? cyanGlow : magentaGlow;

                    var archTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(archTop.GetComponent<Collider>());
                    archTop.transform.parent = root.transform;
                    archTop.transform.position = RoadSpline.GetPoint(z, 0f, 8.2f);
                    archTop.transform.rotation = rot;
                    archTop.transform.localScale = new Vector3(roadWidth + 2.2f, 0.65f, 12.2f);
                    archTop.GetComponent<Renderer>().sharedMaterial = tunnelWallMat;

                    var lightStrip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(lightStrip.GetComponent<Collider>());
                    lightStrip.transform.parent = root.transform;
                    lightStrip.transform.position = RoadSpline.GetPoint(z, 0f, 7.82f);
                    lightStrip.transform.rotation = rot;
                    lightStrip.transform.localScale = new Vector3(roadWidth - 0.6f, 0.18f, 0.55f);
                    lightStrip.GetComponent<Renderer>().sharedMaterial = neon;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(wall.GetComponent<Collider>());
                        wall.transform.parent = root.transform;
                        wall.transform.position = RoadSpline.GetPoint(z, side * (roadWidth * 0.5f + 0.8f), 4.1f);
                        wall.transform.rotation = rot;
                        wall.transform.localScale = new Vector3(0.8f, 8.2f, 12.2f);
                        wall.GetComponent<Renderer>().sharedMaterial = tunnelWallMat;

                        var nBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(nBar.GetComponent<Collider>());
                        nBar.transform.parent = root.transform;
                        nBar.transform.position = RoadSpline.GetPoint(z, side * (roadWidth * 0.5f + 0.35f), 2.1f);
                        nBar.transform.rotation = rot;
                        nBar.transform.localScale = new Vector3(0.14f, 0.18f, 12.0f);
                        nBar.GetComponent<Renderer>().sharedMaterial = side > 0 ? cyanGlow : magentaGlow;
                    }
                }
            }
            else
            {
                // Street Lamps & Neon Archways
                float midZ = zStart + chunkLength * 0.5f;
                Quaternion midRot = RoadSpline.GetRotation(midZ);

                for (int side = -1; side <= 1; side += 2)
                {
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(pole.GetComponent<Collider>());
                    pole.transform.parent = root.transform;
                    pole.transform.position = RoadSpline.GetPoint(midZ, side * (roadWidth * 0.5f + 1.0f), 4.2f);
                    pole.transform.rotation = midRot;
                    pole.transform.localScale = new Vector3(0.16f, 4.2f, 0.16f);
                    pole.GetComponent<Renderer>().sharedMaterial = railMat;

                    var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(bulb.GetComponent<Collider>());
                    bulb.transform.parent = root.transform;
                    bulb.transform.position = RoadSpline.GetPoint(midZ, side * (roadWidth * 0.5f + 0.1f), 8.2f);
                    bulb.transform.rotation = midRot;
                    bulb.transform.localScale = new Vector3(1.8f, 0.15f, 0.38f);
                    bulb.GetComponent<Renderer>().sharedMaterial = lampGlow;
                }

                if (idx % 3 == 1)
                {
                    var gantry = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(gantry.GetComponent<Collider>());
                    gantry.transform.parent = root.transform;
                    gantry.transform.position = RoadSpline.GetPoint(midZ, 0f, 8.8f);
                    gantry.transform.rotation = midRot;
                    gantry.transform.localScale = new Vector3(roadWidth + 2.8f, 0.5f, 0.5f);
                    gantry.GetComponent<Renderer>().sharedMaterial = darkFrame;

                    var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(sign.GetComponent<Collider>());
                    sign.transform.parent = root.transform;
                    sign.transform.position = RoadSpline.GetPoint(midZ - 0.3f, 0f, 8.6f);
                    sign.transform.rotation = midRot;
                    sign.transform.localScale = new Vector3(8.5f, 1.5f, 0.22f);
                    sign.GetComponent<Renderer>().sharedMaterial = (idx % 2 == 0) ? cyanGlow : magentaGlow;
                }

                // Left Side: Real 3D City Houses + Palm Trees (Right Side opens to the Coastal Ocean!)
                if (buildingPrefabs.Count > 0)
                {
                    for (int bIdx = 0; bIdx < 2; bIdx++)
                    {
                        float bz = zStart + 12f + bIdx * 24f;
                        GameObject prefab = buildingPrefabs[(idx * 3 + bIdx) % buildingPrefabs.Count];
                        GameObject slot = new GameObject("CityHouse");
                        slot.transform.parent = root.transform;
                        slot.transform.position = RoadSpline.GetPoint(bz, -(roadWidth * 0.5f + 12.2f), 0.18f);
                        slot.transform.rotation = RoadSpline.GetRotation(bz) * Quaternion.Euler(0f, 90f, 0f);

                        GameObject bldg = Instantiate(prefab, slot.transform);
                        foreach (var c in bldg.GetComponentsInChildren<Collider>(true)) Destroy(c);
                        ModelUtils.EnsureVisibleMaterials(bldg);
                        ModelUtils.NormalizeModel(bldg, 14.5f + ((idx + bIdx) % 3) * 5.0f, true, 0f);
                    }
                }

                // Trees along left boulevard + ocean promenade
                for (int tIdx = 0; tIdx < 2; tIdx++)
                {
                    float tz = zStart + 8f + tIdx * 26f;
                    float tx = -(roadWidth * 0.5f + 3.2f);
                    var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(trunk.GetComponent<Collider>());
                    trunk.transform.parent = root.transform;
                    trunk.transform.position = RoadSpline.GetPoint(tz, tx, 2.4f);
                    trunk.transform.localScale = new Vector3(0.28f, 2.4f, 0.28f);
                    trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                    var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(crown.GetComponent<Collider>());
                    crown.transform.parent = root.transform;
                    crown.transform.position = RoadSpline.GetPoint(tz, tx, 5.2f);
                    crown.transform.localScale = new Vector3(2.9f, 2.2f, 2.9f);
                    crown.GetComponent<Renderer>().sharedMaterial = leafMat;
                }
            }

            // 5. Interactive Stunt Jump Ramps & Nitro Boost Pads aligned to the 3D Spline!
            float[] lanes = { -5.8f, -2.0f, 2.0f, 5.8f };
            if (idx >= 3 && idx % 4 == 0)
            {
                float rz = zStart + chunkLength * 0.55f;
                float rx = lanes[(idx / 4) % lanes.Length];
                GameObject rampObj = new GameObject("JumpRamp");
                rampObj.transform.parent = root.transform;
                rampObj.transform.position = RoadSpline.GetPoint(rz, rx, 0f);
                rampObj.transform.rotation = RoadSpline.GetRotation(rz);

                GameObject slope = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(slope.GetComponent<Collider>());
                slope.transform.SetParent(rampObj.transform, false);
                slope.transform.localScale = new Vector3(3.1f, 0.25f, 7.2f);
                slope.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                slope.transform.localRotation = Quaternion.Euler(-13f, 0f, 0f);
                slope.GetComponent<Renderer>().sharedMaterial = darkFrame;

                for (int s = -1; s <= 1; s++)
                {
                    var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(stripe.GetComponent<Collider>());
                    stripe.transform.SetParent(slope.transform, false);
                    stripe.transform.localScale = new Vector3(0.84f, 0.16f, 0.14f);
                    stripe.transform.localPosition = new Vector3(0f, 0.52f, s * 0.28f);
                    stripe.GetComponent<Renderer>().sharedMaterial = orangeGlow;
                }
                features.Add(new TrackFeature { tr = rampObj.transform, zPos = rz, laneX = rx, isRamp = true });
            }
            else if (idx >= 2 && idx % 3 == 2)
            {
                float bz = zStart + chunkLength * 0.45f;
                float bx = lanes[(idx + 1) % lanes.Length];
                GameObject padObj = new GameObject("BoostPad");
                padObj.transform.parent = root.transform;
                padObj.transform.position = RoadSpline.GetPoint(bz, bx, 0.04f);
                padObj.transform.rotation = RoadSpline.GetRotation(bz);

                for (int c = -1; c <= 1; c++)
                {
                    var chev = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(chev.GetComponent<Collider>());
                    chev.transform.SetParent(padObj.transform, false);
                    chev.transform.localScale = new Vector3(2.6f, 0.05f, 0.9f);
                    chev.transform.localPosition = new Vector3(0f, 0.02f, c * 1.9f);
                    chev.GetComponent<Renderer>().sharedMaterial = cyanGlow;
                }
                features.Add(new TrackFeature { tr = padObj.transform, zPos = bz, laneX = bx, isRamp = false });
            }

            return root;
        }

        private Mesh BuildOffsetRibbon(float zStart, float length, int segs, float xMin, float xMax, float yOff)
        {
            Mesh m = new Mesh();
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            Vector2[] uvs = new Vector2[(segs + 1) * 2];
            int[] tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = zStart + t * length;
                verts[i * 2] = RoadSpline.GetPoint(z, xMin, yOff);
                verts[i * 2 + 1] = RoadSpline.GetPoint(z, xMax, yOff);
                uvs[i * 2] = new Vector2(0f, t);
                uvs[i * 2 + 1] = new Vector2(1f, t);
                if (i < segs)
                {
                    int b = i * 2, ti = i * 6;
                    tris[ti] = b; tris[ti + 1] = b + 2; tris[ti + 2] = b + 1;
                    tris[ti + 3] = b + 1; tris[ti + 4] = b + 2; tris[ti + 5] = b + 3;
                }
            }
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private void Update()
        {
            if (player == null || chunks.Count == 0) return;

            if (oceanPlane != null)
                oceanPlane.position = new Vector3(player.position.x + 140f, -10.5f, player.position.z + 180f);

            // Recycle behind-camera chunks by rebuilding at the new curved spline Z!
            for (int i = 0; i < chunks.Count; i++)
            {
                if (chunkStartZ[i] + chunkLength < player.position.z - 32f)
                {
                    features.RemoveAll(f => f.tr == null || f.tr.IsChildOf(chunks[i].transform));
                    Destroy(chunks[i]);
                    int newIdx = Mathf.RoundToInt(nextZ / chunkLength);
                    chunks[i] = BuildSplineChunk(nextZ, newIdx);
                    chunkStartZ[i] = nextZ;
                    nextZ += chunkLength;
                }
            }
        }
    }
}
