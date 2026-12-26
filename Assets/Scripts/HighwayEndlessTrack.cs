using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class HighwayEndlessTrack : MonoBehaviour
    {
        public Transform player;
        public Material roadMaterial;
        public int chunkCount = 11;
        public float chunkLength = 50f;
        public float roadWidth = 16f;

        private readonly List<GameObject> chunks = new List<GameObject>();
        private float nextZ;

        public void BuildTrack()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material dashMat = new Material(lit) { color = new Color(0.96f, 0.96f, 0.98f) };
            Material centerMat = new Material(lit) { color = new Color(1f, 0.80f, 0.18f) };
            Material railMat = new Material(lit) { color = new Color(0.62f, 0.68f, 0.75f) };
            railMat.SetFloat("_Metallic", 0.65f);
            railMat.SetFloat("_Smoothness", 0.55f);

            Material lampGlow = new Material(lit);
            lampGlow.color = new Color(1f, 0.92f, 0.74f);
            lampGlow.EnableKeyword("_EMISSION");
            lampGlow.SetColor("_EmissionColor", new Color(1f, 0.86f, 0.55f) * 3.8f);

            Material bldgMat = new Material(lit) { color = new Color(0.12f, 0.16f, 0.25f) };
            bldgMat.SetFloat("_Smoothness", 0.4f);

            Material neonAccent = new Material(lit);
            neonAccent.EnableKeyword("_EMISSION");
            neonAccent.SetColor("_EmissionColor", new Color(0.25f, 0.88f, 1f) * 3.2f);

            nextZ = -chunkLength;
            for (int i = 0; i < chunkCount; i++)
            {
                chunks.Add(CreateChunk(nextZ, dashMat, centerMat, railMat, lampGlow, bldgMat, neonAccent));
                nextZ += chunkLength;
            }
        }

        private GameObject CreateChunk(float zPos, Material dashMat, Material centerMat, Material railMat, Material lampGlow, Material bldgMat, Material neonAccent)
        {
            GameObject root = new GameObject("HighwayChunk");
            root.transform.parent = transform;
            root.transform.position = new Vector3(0f, 0f, zPos);

            GameObject road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "Road";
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

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.transform.SetParent(root.transform, false);
                rail.transform.localScale = new Vector3(0.45f, 0.92f, chunkLength);
                rail.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.25f), 0.44f, chunkLength * 0.5f);
                rail.GetComponent<Renderer>().sharedMaterial = railMat;

                // Streetlight pole + glowing fixture
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(pole.GetComponent<Collider>());
                pole.transform.SetParent(root.transform, false);
                pole.transform.localScale = new Vector3(0.18f, 4.4f, 0.18f);
                pole.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 1.0f), 4.4f, chunkLength * 0.5f);
                pole.GetComponent<Renderer>().sharedMaterial = railMat;

                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(root.transform, false);
                bulb.transform.localScale = new Vector3(1.5f, 0.16f, 0.42f);
                bulb.transform.localPosition = new Vector3(side * (roadWidth * 0.5f + 0.2f), 8.6f, chunkLength * 0.5f);
                bulb.GetComponent<Renderer>().sharedMaterial = lampGlow;

                // Skyline tower with glowing neon trim
                float h = Random.Range(14f, 42f);
                GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(root.transform, false);
                float bx = side * (roadWidth * 0.5f + Random.Range(11f, 20f));
                float bz = Random.Range(10f, chunkLength - 10f);
                b.transform.localScale = new Vector3(Random.Range(8f, 15f), h, Random.Range(10f, 18f));
                b.transform.localPosition = new Vector3(bx, h * 0.5f, bz);
                b.GetComponent<Renderer>().sharedMaterial = bldgMat;

                GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(strip.GetComponent<Collider>());
                strip.transform.SetParent(root.transform, false);
                strip.transform.localScale = new Vector3(0.3f, 0.35f, 10f);
                strip.transform.localPosition = new Vector3(bx - side * 4.5f, h - 1.5f, bz);
                strip.GetComponent<Renderer>().sharedMaterial = neonAccent;
            }

            return root;
        }

        private void Update()
        {
            if (player == null || chunks.Count == 0) return;
            for (int i = 0; i < chunks.Count; i++)
            {
                if (chunks[i].transform.position.z + chunkLength < player.position.z - 25f)
                {
                    chunks[i].transform.position = new Vector3(0f, 0f, nextZ);
                    nextZ += chunkLength;
                }
            }
        }
    }
}
