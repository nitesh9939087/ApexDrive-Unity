using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class HighwayEndlessTrack : MonoBehaviour
    {
        public Transform player;
        public Material roadMaterial;
        public int chunkCount = 12;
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

            Material dashMat = ModelUtils.MakeLitMaterial(new Color(0.96f, 0.96f, 0.98f), 0f, 0.3f);
            Material centerMat = ModelUtils.MakeLitMaterial(new Color(1f, 0.80f, 0.16f), 0f, 0.3f);
            Material sidewalkMat = ModelUtils.MakeLitMaterial(new Color(0.36f, 0.38f, 0.42f), 0.05f, 0.25f);
            Material railMat = ModelUtils.MakeLitMaterial(new Color(0.68f, 0.72f, 0.78f), 0.72f, 0.62f);
            Material lampGlow = ModelUtils.MakeEmissiveMaterial(new Color(1f, 0.94f, 0.78f), new Color(1f, 0.86f, 0.55f) * 3.8f);
            Material signGlow = ModelUtils.MakeEmissiveMaterial(new Color(0.08f, 0.42f, 0.30f), new Color(0.18f, 0.92f, 0.75f) * 1.8f);

            nextZ = -chunkLength;
            for (int i = 0; i < chunkCount; i++)
            {
                chunks.Add(CreateChunk(nextZ, i, dashMat, centerMat, sidewalkMat, railMat, lampGlow, signGlow));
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

        private GameObject CreateChunk(float zPos, int idx, Material dashMat, Material centerMat, Material sidewalkMat, Material railMat, Material lampGlow, Material signGlow)
        {
            GameObject root = new GameObject("HighwayChunk_" + idx);
            root.transform.parent = transform;
            root.transform.position = new Vector3(0f, 0f, zPos);

            GameObject road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(road.GetComponent<Collider>());
            road.transform.SetParent(root.transform, false);
            road.transform.localScale = new Vector3(roadWidth, 0.4f, chunkLength);
            road.transform.localPosition = new Vector3(0f, -0.2f, chunkLength * 0.5f);
            if (roadMaterial != null) road.GetComponent<Renderer>().sharedMaterial = roadMaterial;

            float[] laneDivs = { -4f, 0f, 4f };
            foreach (float lx in laneDivs)
            {
                for (float dz = 4f; dz < chunkLength; dz += 10f)
                {
                    GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(dash.GetComponent<Collider>());
                    dash.transform.SetParent(root.transform, false);
                    dash.transform.localScale = new Vector3(lx == 0f ? 0.22f : 0.14f, 0.02f, 4.6f);
                    dash.transform.localPosition = new Vector3(lx, 0.015f, dz);
                    dash.GetComponent<Renderer>().sharedMaterial = lx == 0f ? centerMat : dashMat;
                }
            }

            if (idx % 4 == 2)
            {
                GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(root.transform, false);
                beam.transform.localScale = new Vector3(roadWidth + 2.4f, 0.45f, 0.45f);
                beam.transform.localPosition = new Vector3(0f, 8.8f, chunkLength * 0.5f);
                beam.GetComponent<Renderer>().sharedMaterial = railMat;

                GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(board.GetComponent<Collider>());
                board.transform.SetParent(root.transform, false);
                board.transform.localScale = new Vector3(7.5f, 1.45f, 0.18f);
                board.transform.localPosition = new Vector3(0f, 8.6f, chunkLength * 0.5f - 0.28f);
                board.GetComponent<Renderer>().sharedMaterial = signGlow;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject walk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(walk.GetComponent<Collider>());
                walk.transform.SetParent(root.transform, false);
                walk.transform.localScale = new Vector3(24f, 0.5f, chunkLength);
                walk.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 12f), -0.1f, chunkLength * 0.5f);
                walk.GetComponent<Renderer>().sharedMaterial = sidewalkMat;

                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(rail.GetComponent<Collider>());
                rail.transform.SetParent(root.transform, false);
                rail.transform.localScale = new Vector3(0.32f, 0.78f, chunkLength);
                rail.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.2f), 0.39f, chunkLength * 0.5f);
                rail.GetComponent<Renderer>().sharedMaterial = railMat;

                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(pole.GetComponent<Collider>());
                pole.transform.SetParent(root.transform, false);
                pole.transform.localScale = new Vector3(0.16f, 4.2f, 0.16f);
                pole.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.9f), 4.2f, chunkLength * 0.5f);
                pole.GetComponent<Renderer>().sharedMaterial = railMat;

                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(root.transform, false);
                bulb.transform.localScale = new Vector3(1.6f, 0.14f, 0.36f);
                bulb.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.1f), 8.2f, chunkLength * 0.5f);
                bulb.GetComponent<Renderer>().sharedMaterial = lampGlow;

                if (buildingPrefabs.Count > 0)
                {
                    for (int bIdx = 0; bIdx < 2; bIdx++)
                    {
                        GameObject prefab = buildingPrefabs[(idx * 3 + bIdx + (side > 0 ? 2 : 0)) % buildingPrefabs.Count];
                        GameObject slot = new GameObject("BuildingSlot");
                        slot.transform.SetParent(root.transform, false);
                        slot.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 11.5f), 0.15f, 12f + bIdx * 24f);
                        slot.transform.localRotation = Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f);

                        GameObject bldg = Instantiate(prefab, slot.transform);
                        foreach (var c in bldg.GetComponentsInChildren<Collider>(true)) Destroy(c);
                        ModelUtils.EnsureVisibleMaterials(bldg);
                        ModelUtils.NormalizeModel(bldg, 14f + ((idx + bIdx) % 3) * 4.5f, true, 0f);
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
