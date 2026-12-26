using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class HighwayEndlessTrack : MonoBehaviour
    {
        public Transform player;
        public Material roadMaterial;
        public int chunkCount = 14;
        public float chunkLength = 48f;
        public float roadWidth = 16f;

        private readonly List<GameObject> chunks = new List<GameObject>();
        private readonly List<GameObject> buildingPrefabs = new List<GameObject>();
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

            Material dashMat     = ModelUtils.MakeLitMaterial(new Color(0.95f, 0.96f, 0.98f), 0.05f, 0.35f);
            Material centerMat   = ModelUtils.MakeLitMaterial(new Color(1.00f, 0.80f, 0.14f), 0.05f, 0.35f);
            Material sidewalkMat = ModelUtils.MakeLitMaterial(new Color(0.32f, 0.34f, 0.38f), 0.08f, 0.28f);
            Material curbMat     = ModelUtils.MakeLitMaterial(new Color(0.54f, 0.56f, 0.60f), 0.12f, 0.32f);
            Material railMat     = ModelUtils.MakeLitMaterial(new Color(0.74f, 0.78f, 0.84f), 0.78f, 0.68f);
            Material poleMat     = ModelUtils.MakeLitMaterial(new Color(0.24f, 0.27f, 0.32f), 0.72f, 0.58f);
            Material lampGlow    = ModelUtils.MakeEmissiveMaterial(new Color(1f, 0.95f, 0.82f), new Color(1f, 0.88f, 0.58f) * 4.5f);
            Material signBoard   = ModelUtils.MakeEmissiveMaterial(new Color(0.06f, 0.34f, 0.24f), new Color(0.12f, 0.75f, 0.52f) * 1.6f);

            nextZ = -chunkLength;
            for (int i = 0; i < chunkCount; i++)
            {
                chunks.Add(CreateChunk(nextZ, i, dashMat, centerMat, sidewalkMat, curbMat, railMat, poleMat, lampGlow, signBoard));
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
        }

        private GameObject CreateChunk(float zPos, int idx, Material dashMat, Material centerMat, Material sidewalkMat,
            Material curbMat, Material railMat, Material poleMat, Material lampGlow, Material signBoard)
        {
            GameObject root = new GameObject("HighwayChunk_" + idx);
            root.transform.parent = transform;
            root.transform.position = new Vector3(0f, 0f, zPos);

            // High-Detail PBR Asphalt Road
            GameObject road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(road.GetComponent<Collider>());
            road.transform.SetParent(root.transform, false);
            road.transform.localScale = new Vector3(roadWidth, 0.4f, chunkLength);
            road.transform.localPosition = new Vector3(0f, -0.2f, chunkLength * 0.5f);
            var rr = road.GetComponent<Renderer>();
            if (roadMaterial != null) rr.sharedMaterial = roadMaterial;
            rr.receiveShadows = true;

            // Crisp Lane Lines (double yellow center + white dashed lanes)
            float[] laneDivs = { -4f, 0f, 4f };
            foreach (float lx in laneDivs)
            {
                if (lx == 0f)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(line.GetComponent<Collider>());
                        line.transform.SetParent(root.transform, false);
                        line.transform.localScale = new Vector3(0.12f, 0.015f, chunkLength);
                        line.transform.localPosition = new Vector3(s * 0.14f, 0.012f, chunkLength * 0.5f);
                        line.GetComponent<Renderer>().sharedMaterial = centerMat;
                    }
                }
                else
                {
                    for (float dz = 4f; dz < chunkLength; dz += 10f)
                    {
                        GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(dash.GetComponent<Collider>());
                        dash.transform.SetParent(root.transform, false);
                        dash.transform.localScale = new Vector3(0.14f, 0.015f, 4.4f);
                        dash.transform.localPosition = new Vector3(lx, 0.012f, dz);
                        dash.GetComponent<Renderer>().sharedMaterial = dashMat;
                    }
                }
            }

            // Solid white road shoulder edge lines
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(edge.GetComponent<Collider>());
                edge.transform.SetParent(root.transform, false);
                edge.transform.localScale = new Vector3(0.16f, 0.015f, chunkLength);
                edge.transform.localPosition = new Vector3(side * (roadWidth * 0.5f - 0.35f), 0.012f, chunkLength * 0.5f);
                edge.GetComponent<Renderer>().sharedMaterial = dashMat;
            }

            // Clean Highway Overhead Sign Gantry every 4 chunks
            if (idx % 4 == 2)
            {
                GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(root.transform, false);
                beam.transform.localScale = new Vector3(roadWidth + 2.4f, 0.42f, 0.42f);
                beam.transform.localPosition = new Vector3(0f, 8.8f, chunkLength * 0.5f);
                beam.GetComponent<Renderer>().sharedMaterial = poleMat;

                GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(board.GetComponent<Collider>());
                board.transform.SetParent(root.transform, false);
                board.transform.localScale = new Vector3(7.4f, 1.45f, 0.16f);
                board.transform.localPosition = new Vector3(0f, 8.6f, chunkLength * 0.5f - 0.28f);
                board.GetComponent<Renderer>().sharedMaterial = signBoard;
            }

            // Sidewalks, Curbs, Metallic Guardrails, Street Lamps & Real 3D City Houses
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject walk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(walk.GetComponent<Collider>());
                walk.transform.SetParent(root.transform, false);
                walk.transform.localScale = new Vector3(26f, 0.45f, chunkLength);
                walk.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 13f), -0.08f, chunkLength * 0.5f);
                walk.GetComponent<Renderer>().sharedMaterial = sidewalkMat;

                GameObject curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(curb.GetComponent<Collider>());
                curb.transform.SetParent(root.transform, false);
                curb.transform.localScale = new Vector3(0.35f, 0.22f, chunkLength);
                curb.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.15f), 0.11f, chunkLength * 0.5f);
                curb.GetComponent<Renderer>().sharedMaterial = curbMat;

                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(rail.GetComponent<Collider>());
                rail.transform.SetParent(root.transform, false);
                rail.transform.localScale = new Vector3(0.24f, 0.55f, chunkLength);
                rail.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.35f), 0.55f, chunkLength * 0.5f);
                rail.GetComponent<Renderer>().sharedMaterial = railMat;

                // Street Lamp
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(pole.GetComponent<Collider>());
                pole.transform.SetParent(root.transform, false);
                pole.transform.localScale = new Vector3(0.14f, 4.2f, 0.14f);
                pole.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.95f), 4.2f, chunkLength * 0.5f);
                pole.GetComponent<Renderer>().sharedMaterial = poleMat;

                GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(arm.GetComponent<Collider>());
                arm.transform.SetParent(root.transform, false);
                arm.transform.localScale = new Vector3(2.2f, 0.12f, 0.12f);
                arm.transform.localPosition = new Vector3(side * (roadWidth * 0.5f - 0.1f), 8.3f, chunkLength * 0.5f);
                arm.GetComponent<Renderer>().sharedMaterial = poleMat;

                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(root.transform, false);
                bulb.transform.localScale = new Vector3(1.1f, 0.12f, 0.32f);
                bulb.transform.localPosition = new Vector3(side * (roadWidth * 0.5f - 0.65f), 8.2f, chunkLength * 0.5f);
                bulb.GetComponent<Renderer>().sharedMaterial = lampGlow;

                // Real 3D City Houses from apex-drive-web
                if (buildingPrefabs.Count > 0)
                {
                    for (int bIdx = 0; bIdx < 2; bIdx++)
                    {
                        GameObject prefab = buildingPrefabs[(idx * 3 + bIdx + (side > 0 ? 2 : 0)) % buildingPrefabs.Count];
                        GameObject slot = new GameObject("BuildingSlot");
                        slot.transform.SetParent(root.transform, false);
                        slot.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 11.8f), 0.14f, 12f + bIdx * 24f);
                        slot.transform.localRotation = Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f);

                        GameObject bldg = Instantiate(prefab, slot.transform);
                        foreach (var c in bldg.GetComponentsInChildren<Collider>(true)) Destroy(c);
                        ModelUtils.EnsureVisibleMaterials(bldg);
                        ModelUtils.NormalizeModel(bldg, 14.5f + ((idx + bIdx) % 3) * 4.5f, true, 0f);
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
                }
            }
        }
    }
}
