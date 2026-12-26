using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class TrackFeature
    {
        public Transform tr;
        public bool isRamp;
        public bool triggered;
    }

    public class HighwayEndlessTrack : MonoBehaviour
    {
        public Transform player;
        public Material roadMaterial;
        public int chunkCount = 12;
        public float chunkLength = 48f;
        public float roadWidth = 16f;

        private readonly List<GameObject> chunks = new List<GameObject>();
        private readonly List<GameObject> buildingPrefabs = new List<GameObject>();
        public readonly List<TrackFeature> features = new List<TrackFeature>();
        private float nextZ;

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

            Material dashMat = ModelUtils.MakeLitMaterial(new Color(0.96f, 0.96f, 0.98f), 0f, 0.35f);
            Material centerMat = ModelUtils.MakeLitMaterial(new Color(1f, 0.80f, 0.16f), 0f, 0.35f);
            Material sidewalkMat = ModelUtils.MakeLitMaterial(new Color(0.28f, 0.30f, 0.35f), 0.08f, 0.32f);
            Material railMat = ModelUtils.MakeLitMaterial(new Color(0.72f, 0.76f, 0.82f), 0.78f, 0.68f);
            Material curbRed = ModelUtils.MakeLitMaterial(new Color(0.92f, 0.14f, 0.16f), 0.1f, 0.4f);
            Material curbWhite = ModelUtils.MakeLitMaterial(new Color(0.96f, 0.96f, 0.98f), 0.1f, 0.4f);
            Material lampGlow = ModelUtils.MakeEmissiveMaterial(new Color(1f, 0.94f, 0.78f), new Color(1f, 0.86f, 0.55f) * 4.2f);
            Material cyanGlow = ModelUtils.MakeEmissiveMaterial(new Color(0.08f, 0.88f, 1f), new Color(0.08f, 0.88f, 1f) * 4.2f);
            Material magentaGlow = ModelUtils.MakeEmissiveMaterial(new Color(0.98f, 0.16f, 0.82f), new Color(0.98f, 0.16f, 0.82f) * 3.8f);
            Material orangeGlow = ModelUtils.MakeEmissiveMaterial(new Color(1f, 0.55f, 0.08f), new Color(1f, 0.48f, 0.05f) * 4.0f);
            Material tunnelWallMat = ModelUtils.MakeLitMaterial(new Color(0.10f, 0.12f, 0.17f), 0.45f, 0.65f);
            Material trunkMat = ModelUtils.MakeLitMaterial(new Color(0.32f, 0.22f, 0.14f), 0f, 0.2f);
            Material leafMat = ModelUtils.MakeLitMaterial(new Color(0.14f, 0.52f, 0.22f), 0.05f, 0.35f);
            Material darkFrame = ModelUtils.MakeLitMaterial(new Color(0.12f, 0.14f, 0.18f), 0.6f, 0.5f);

            nextZ = -chunkLength;
            for (int i = 0; i < chunkCount; i++)
            {
                chunks.Add(CreateChunk(nextZ, i, dashMat, centerMat, sidewalkMat, railMat, curbRed, curbWhite,
                    lampGlow, cyanGlow, magentaGlow, orangeGlow, tunnelWallMat, trunkMat, leafMat, darkFrame));
                nextZ += chunkLength;
            }
        }

        public void ResetTrack()
        {
            nextZ = -chunkLength;
            for (int i = 0; i < chunks.Count; i++)
            {
                chunks[i].transform.position = new Vector3(0f, 0f, nextZ);
                nextZ += chunkLength;
            }
            foreach (var f in features) f.triggered = false;
        }

        private GameObject CreateChunk(float zPos, int idx, Material dashMat, Material centerMat, Material sidewalkMat,
            Material railMat, Material curbRed, Material curbWhite, Material lampGlow, Material cyanGlow,
            Material magentaGlow, Material orangeGlow, Material tunnelWallMat, Material trunkMat, Material leafMat, Material darkFrame)
        {
            GameObject root = new GameObject("HighwayChunk_" + idx);
            root.transform.parent = transform;
            root.transform.position = new Vector3(0f, 0f, zPos);

            // Asphalt road surface
            GameObject road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(road.GetComponent<Collider>());
            road.transform.SetParent(root.transform, false);
            road.transform.localScale = new Vector3(roadWidth, 0.4f, chunkLength);
            road.transform.localPosition = new Vector3(0f, -0.2f, chunkLength * 0.5f);
            if (roadMaterial != null) road.GetComponent<Renderer>().sharedMaterial = roadMaterial;

            // Lane dividers + glowing cat's-eye studs
            float[] laneDivs = { -4f, 0f, 4f };
            foreach (float lx in laneDivs)
            {
                for (float dz = 4f; dz < chunkLength; dz += 9.6f)
                {
                    GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(dash.GetComponent<Collider>());
                    dash.transform.SetParent(root.transform, false);
                    dash.transform.localScale = new Vector3(lx == 0f ? 0.24f : 0.14f, 0.02f, 4.4f);
                    dash.transform.localPosition = new Vector3(lx, 0.015f, dz);
                    dash.GetComponent<Renderer>().sharedMaterial = lx == 0f ? centerMat : dashMat;
                }
            }

            // Red/White F1 racing curbs along both edges
            for (int side = -1; side <= 1; side += 2)
            {
                for (int c = 0; c < 8; c++)
                {
                    GameObject curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(curb.GetComponent<Collider>());
                    curb.transform.SetParent(root.transform, false);
                    curb.transform.localScale = new Vector3(0.45f, 0.08f, chunkLength / 8f);
                    curb.transform.localPosition = new Vector3(side * (roadWidth * 0.5f - 0.18f), 0.04f, (c + 0.5f) * (chunkLength / 8f));
                    curb.GetComponent<Renderer>().sharedMaterial = (c % 2 == 0) ? curbRed : curbWhite;
                }
            }

            // Neon Overpass Tunnel every 5th chunk (looks incredible at 300+ km/h!)
            bool isTunnel = (idx % 5 == 3);
            if (isTunnel)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(wall.GetComponent<Collider>());
                    wall.transform.SetParent(root.transform, false);
                    wall.transform.localScale = new Vector3(0.8f, 8.2f, chunkLength);
                    wall.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.7f), 4.1f, chunkLength * 0.5f);
                    wall.GetComponent<Renderer>().sharedMaterial = tunnelWallMat;

                    GameObject neonRail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(neonRail.GetComponent<Collider>());
                    neonRail.transform.SetParent(root.transform, false);
                    neonRail.transform.localScale = new Vector3(0.14f, 0.18f, chunkLength);
                    neonRail.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.25f), 2.1f, chunkLength * 0.5f);
                    neonRail.GetComponent<Renderer>().sharedMaterial = (side > 0) ? cyanGlow : magentaGlow;
                }

                GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(roof.GetComponent<Collider>());
                roof.transform.SetParent(root.transform, false);
                roof.transform.localScale = new Vector3(roadWidth + 2.2f, 0.6f, chunkLength);
                roof.transform.localPosition = new Vector3(0f, 8.2f, chunkLength * 0.5f);
                roof.GetComponent<Renderer>().sharedMaterial = tunnelWallMat;

                for (float tz = 6f; tz < chunkLength; tz += 12f)
                {
                    GameObject arch = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(arch.GetComponent<Collider>());
                    arch.transform.SetParent(root.transform, false);
                    arch.transform.localScale = new Vector3(roadWidth - 0.8f, 0.16f, 0.45f);
                    arch.transform.localPosition = new Vector3(0f, 7.82f, tz);
                    arch.GetComponent<Renderer>().sharedMaterial = ((int)tz % 24 == 6) ? cyanGlow : magentaGlow;
                }
            }
            else if (idx % 3 == 1)
            {
                // Highway Neon Gantry Arch
                GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(root.transform, false);
                beam.transform.localScale = new Vector3(roadWidth + 2.6f, 0.48f, 0.48f);
                beam.transform.localPosition = new Vector3(0f, 8.8f, chunkLength * 0.5f);
                beam.GetComponent<Renderer>().sharedMaterial = darkFrame;

                GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(board.GetComponent<Collider>());
                board.transform.SetParent(root.transform, false);
                board.transform.localScale = new Vector3(8.5f, 1.5f, 0.2f);
                board.transform.localPosition = new Vector3(0f, 8.6f, chunkLength * 0.5f - 0.3f);
                board.GetComponent<Renderer>().sharedMaterial = (idx % 2 == 0) ? cyanGlow : magentaGlow;
            }

            // Interactive Gameplay Features on Road: Jump Ramps & Nitro Boost Pads!
            float[] lanes = { -5.8f, -2.0f, 2.0f, 5.8f };
            if (idx >= 3 && idx % 4 == 0)
            {
                // 3D Stunt Jump Ramp!
                float rx = lanes[(idx / 4) % lanes.Length];
                GameObject rampObj = new GameObject("JumpRamp");
                rampObj.transform.SetParent(root.transform, false);
                rampObj.transform.localPosition = new Vector3(rx, 0f, chunkLength * 0.55f);

                GameObject slope = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(slope.GetComponent<Collider>());
                slope.transform.SetParent(rampObj.transform, false);
                slope.transform.localScale = new Vector3(3.1f, 0.25f, 7.2f);
                slope.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                slope.transform.localRotation = Quaternion.Euler(-13f, 0f, 0f);
                slope.GetComponent<Renderer>().sharedMaterial = darkFrame;

                for (int s = -1; s <= 1; s++)
                {
                    GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(stripe.GetComponent<Collider>());
                    stripe.transform.SetParent(slope.transform, false);
                    stripe.transform.localScale = new Vector3(0.82f, 0.16f, 0.14f);
                    stripe.transform.localPosition = new Vector3(0f, 0.52f, s * 0.28f);
                    stripe.GetComponent<Renderer>().sharedMaterial = orangeGlow;
                }

                features.Add(new TrackFeature { tr = rampObj.transform, isRamp = true });
            }
            else if (idx >= 2 && idx % 3 == 2)
            {
                // Glowing Cyan Nitro Boost Pad!
                float bx = lanes[(idx + 1) % lanes.Length];
                GameObject padObj = new GameObject("BoostPad");
                padObj.transform.SetParent(root.transform, false);
                padObj.transform.localPosition = new Vector3(bx, 0.03f, chunkLength * 0.45f);

                for (int c = -1; c <= 1; c++)
                {
                    GameObject chev = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(chev.GetComponent<Collider>());
                    chev.transform.SetParent(padObj.transform, false);
                    chev.transform.localScale = new Vector3(2.5f, 0.04f, 0.9f);
                    chev.transform.localPosition = new Vector3(0f, 0.02f, c * 1.9f);
                    chev.GetComponent<Renderer>().sharedMaterial = cyanGlow;
                }

                features.Add(new TrackFeature { tr = padObj.transform, isRamp = false });
            }

            // Sidewalks, guardrails, street lamps, trees, billboards & real 3D city houses
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject walk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(walk.GetComponent<Collider>());
                walk.transform.SetParent(root.transform, false);
                walk.transform.localScale = new Vector3(28f, 0.5f, chunkLength);
                walk.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 14f), -0.1f, chunkLength * 0.5f);
                walk.GetComponent<Renderer>().sharedMaterial = sidewalkMat;

                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(rail.GetComponent<Collider>());
                rail.transform.SetParent(root.transform, false);
                rail.transform.localScale = new Vector3(0.32f, 0.78f, chunkLength);
                rail.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.2f), 0.39f, chunkLength * 0.5f);
                rail.GetComponent<Renderer>().sharedMaterial = railMat;

                if (!isTunnel)
                {
                    // Street lamp
                    GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(pole.GetComponent<Collider>());
                    pole.transform.SetParent(root.transform, false);
                    pole.transform.localScale = new Vector3(0.15f, 4.2f, 0.15f);
                    pole.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.9f), 4.2f, chunkLength * 0.5f);
                    pole.GetComponent<Renderer>().sharedMaterial = railMat;

                    GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(bulb.GetComponent<Collider>());
                    bulb.transform.SetParent(root.transform, false);
                    bulb.transform.localScale = new Vector3(1.6f, 0.14f, 0.36f);
                    bulb.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.1f), 8.2f, chunkLength * 0.5f);
                    bulb.GetComponent<Renderer>().sharedMaterial = lampGlow;

                    // Stylized roadside trees between buildings
                    for (int tIdx = 0; tIdx < 2; tIdx++)
                    {
                        float tz = 8f + tIdx * 28f;
                        float tx = side * (roadWidth * 0.5f + 3.2f);
                        GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Destroy(trunk.GetComponent<Collider>());
                        trunk.transform.SetParent(root.transform, false);
                        trunk.transform.localScale = new Vector3(0.28f, 2.4f, 0.28f);
                        trunk.transform.localPosition = new Vector3(tx, 2.4f, tz);
                        trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                        GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(crown.GetComponent<Collider>());
                        crown.transform.SetParent(root.transform, false);
                        crown.transform.localScale = new Vector3(2.8f, 2.2f, 2.8f);
                        crown.transform.localPosition = new Vector3(tx, 5.1f, tz);
                        crown.GetComponent<Renderer>().sharedMaterial = leafMat;
                    }

                    // Glowing Neon Roadside Billboard
                    if ((idx + (side > 0 ? 1 : 0)) % 3 == 0)
                    {
                        GameObject bPost = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Destroy(bPost.GetComponent<Collider>());
                        bPost.transform.SetParent(root.transform, false);
                        bPost.transform.localScale = new Vector3(0.22f, 3.0f, 0.22f);
                        bPost.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 4.8f), 3.0f, 22f);
                        bPost.GetComponent<Renderer>().sharedMaterial = darkFrame;

                        GameObject bSign = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(bSign.GetComponent<Collider>());
                        bSign.transform.SetParent(root.transform, false);
                        bSign.transform.localScale = new Vector3(0.22f, 2.6f, 6.2f);
                        bSign.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 4.8f), 6.2f, 22f);
                        bSign.GetComponent<Renderer>().sharedMaterial = (side > 0) ? orangeGlow : cyanGlow;
                    }
                }

                // Real 3D City Houses
                if (buildingPrefabs.Count > 0)
                {
                    for (int bIdx = 0; bIdx < 2; bIdx++)
                    {
                        GameObject prefab = buildingPrefabs[(idx * 3 + bIdx + (side > 0 ? 2 : 0)) % buildingPrefabs.Count];
                        GameObject slot = new GameObject("BuildingSlot");
                        slot.transform.SetParent(root.transform, false);
                        slot.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 12.2f), 0.15f, 12f + bIdx * 24f);
                        slot.transform.localRotation = Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f);

                        GameObject bldg = Instantiate(prefab, slot.transform);
                        foreach (var c in bldg.GetComponentsInChildren<Collider>(true)) Destroy(c);
                        ModelUtils.EnsureVisibleMaterials(bldg);
                        ModelUtils.NormalizeModel(bldg, 14.5f + ((idx + bIdx) % 3) * 5.0f, true, 0f);
                    }
                }
            }

            return root;
        }

        private void Update()
        {
            if (player == null || chunks.Count == 0) return;
            for (int i = 0; i < chunks.Count; i++)
            {
                if (chunks[i].transform.position.z + chunkLength < player.position.z - 28f)
                {
                    chunks[i].transform.position = new Vector3(0f, 0f, nextZ);
                    nextZ += chunkLength;
                    // Reset triggers on features inside this recycled chunk
                    foreach (var f in features)
                    {
                        if (f.tr != null && f.tr.IsChildOf(chunks[i].transform))
                            f.triggered = false;
                    }
                }
            }
        }
    }
}
