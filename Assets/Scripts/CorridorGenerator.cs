using System.Collections.Generic;
using UnityEngine;

namespace ShatterPulse
{
    public class CorridorGenerator : MonoBehaviour
    {
        public Transform player;
        public int segmentCount = 10;
        public float segmentLength = 24f;
        public float hallWidth = 10f;
        public float hallHeight = 8.5f;

        private readonly List<GameObject> segments = new List<GameObject>();
        private float nextZ;
        private int segIndex;

        private Material floorMat;
        private Material wallMat;
        private Material accentMat;
        private Material glassMat;
        private Material crystalMat;
        private Material goldMat;
        private Material magentaMat;

        public readonly Color[] zoneAccents =
        {
            new Color(0.08f, 0.88f, 1.00f), // Zone 1: Cyber Citadel (Cyan)
            new Color(1.00f, 0.18f, 0.32f), // Zone 2: Crimson Vault (Ruby)
            new Color(0.14f, 0.96f, 0.56f), // Zone 3: Emerald Sanctum (Mint)
            new Color(1.00f, 0.62f, 0.12f), // Zone 4: Solar Monolith (Amber)
            new Color(0.84f, 0.20f, 1.00f)  // Zone 5: Void Overdrive (Ultraviolet)
        };

        public readonly Color[] zoneFogs =
        {
            new Color(0.03f, 0.06f, 0.14f),
            new Color(0.14f, 0.03f, 0.06f),
            new Color(0.02f, 0.12f, 0.09f),
            new Color(0.15f, 0.08f, 0.03f),
            new Color(0.09f, 0.02f, 0.16f)
        };

        public readonly string[] zoneNames =
        {
            "CYBER CITADEL", "CRIMSON VAULT", "EMERALD SANCTUM", "SOLAR MONOLITH", "VOID OVERDRIVE"
        };

        public void InitCorridor()
        {
            floorMat   = CrystalMaterials.MakeLit(new Color(0.06f, 0.08f, 0.12f), 0.55f, 0.94f);
            wallMat    = CrystalMaterials.MakeLit(new Color(0.09f, 0.11f, 0.16f), 0.35f, 0.72f);
            accentMat  = CrystalMaterials.MakeGlow(zoneAccents[0], zoneAccents[0] * 3.8f);
            glassMat   = CrystalMaterials.MakeGlow(new Color(0.55f, 0.82f, 0.96f), new Color(0.15f, 0.32f, 0.45f) * 1.4f, 0.55f, 0.96f);
            crystalMat = CrystalMaterials.MakeGlow(new Color(0.10f, 0.92f, 1.00f), new Color(0.10f, 0.92f, 1.00f) * 3.6f, 0.4f, 0.96f);
            goldMat    = CrystalMaterials.MakeGlow(new Color(1.00f, 0.82f, 0.16f), new Color(1.00f, 0.76f, 0.10f) * 4.2f, 0.7f, 0.96f);
            magentaMat = CrystalMaterials.MakeGlow(new Color(0.98f, 0.18f, 0.92f), new Color(0.98f, 0.18f, 0.92f) * 4.2f, 0.5f, 0.96f);

            ResetCorridor();
        }

        public void UpdateZoneTheme(int zoneIdx, float dt)
        {
            int z = Mathf.Clamp(zoneIdx, 0, zoneAccents.Length - 1);
            Color targetAccent = zoneAccents[z];
            Color targetFog = zoneFogs[z];

            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFog, dt * 1.8f);
            if (Camera.main != null)
                Camera.main.backgroundColor = RenderSettings.fogColor;

            Color cur = accentMat.GetColor("_BaseColor");
            Color nxt = Color.Lerp(cur, targetAccent, dt * 2.0f);
            accentMat.SetColor("_BaseColor", nxt);
            accentMat.SetColor("_EmissionColor", nxt * 3.8f);
        }

        public void ResetCorridor()
        {
            foreach (var s in segments) if (s != null) Destroy(s);
            segments.Clear();
            nextZ = -segmentLength;
            segIndex = 0;

            for (int i = 0; i < segmentCount; i++)
            {
                segments.Add(BuildSegment(nextZ, segIndex++));
                nextZ += segmentLength;
            }
        }

        private GameObject BuildSegment(float zPos, int idx)
        {
            GameObject root = new GameObject("HallSeg_" + idx);
            root.transform.parent = transform;
            root.transform.position = new Vector3(0f, 0f, zPos);

            // Reflective Obsidian Floor (with collider so glass shards bounce off it!)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root.transform, false);
            floor.transform.localScale = new Vector3(hallWidth + 2f, 0.4f, segmentLength + 0.1f);
            floor.transform.localPosition = new Vector3(0f, -0.2f, segmentLength * 0.5f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            // Architectural Ceiling Rib + Side Walls
            var ceil = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(ceil.GetComponent<Collider>());
            ceil.transform.SetParent(root.transform, false);
            ceil.transform.localScale = new Vector3(hallWidth + 2f, 0.4f, segmentLength + 0.1f);
            ceil.transform.localPosition = new Vector3(0f, hallHeight + 0.2f, segmentLength * 0.5f);
            ceil.GetComponent<Renderer>().sharedMaterial = wallMat;

            // Perspective Neon Frame Archway (gives an insane sense of speed!)
            for (int side = -1; side <= 1; side += 2)
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.SetParent(root.transform, false);
                wall.transform.localScale = new Vector3(0.5f, hallHeight, segmentLength + 0.1f);
                wall.transform.localPosition = new Vector3(side * (hallWidth * 0.5f + 0.25f), hallHeight * 0.5f, segmentLength * 0.5f);
                wall.GetComponent<Renderer>().sharedMaterial = wallMat;

                // Glowing Floor Edge Strip
                var fStrip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(fStrip.GetComponent<Collider>());
                fStrip.transform.SetParent(root.transform, false);
                fStrip.transform.localScale = new Vector3(0.14f, 0.08f, segmentLength);
                fStrip.transform.localPosition = new Vector3(side * (hallWidth * 0.5f - 0.15f), 0.04f, segmentLength * 0.5f);
                fStrip.GetComponent<Renderer>().sharedMaterial = accentMat;

                // Vertical Neon Pillar Rib
                var pRib = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(pRib.GetComponent<Collider>());
                pRib.transform.SetParent(root.transform, false);
                pRib.transform.localScale = new Vector3(0.24f, hallHeight, 0.28f);
                pRib.transform.localPosition = new Vector3(side * (hallWidth * 0.5f - 0.12f), hallHeight * 0.5f, segmentLength * 0.5f);
                pRib.GetComponent<Renderer>().sharedMaterial = accentMat;
            }

            // Overhead Neon Light Beam
            var topRib = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(topRib.GetComponent<Collider>());
            topRib.transform.SetParent(root.transform, false);
            topRib.transform.localScale = new Vector3(hallWidth - 0.4f, 0.20f, 0.28f);
            topRib.transform.localPosition = new Vector3(0f, hallHeight - 0.12f, segmentLength * 0.5f);
            topRib.GetComponent<Renderer>().sharedMaterial = accentMat;

            // Leave first 2 segments open for smooth intro
            if (idx < 2) return root;

            // Spawn Cyan Bonus Crystal Pyramids (+3 Orbs!) on left/right pedestals
            int cSide = (idx % 2 == 0) ? -1 : 1;
            SpawnCrystalPyramid(root.transform, new Vector3(cSide * Random.Range(2.4f, 3.6f), 0f, segmentLength * 0.35f), 2.8f);
            if (idx % 3 == 0)
                SpawnCrystalPyramid(root.transform, new Vector3(-cSide * Random.Range(2.2f, 3.5f), 0f, segmentLength * 0.72f), 2.5f);

            // Spawn Special Power-Up Octahedron every 7 segments!
            if (idx % 7 == 5)
            {
                bool isSlowMo = (idx % 14 == 5);
                SpawnPowerUp(root.transform, new Vector3(Random.Range(-2.2f, 2.2f), 3.6f, segmentLength * 0.5f), isSlowMo);
            }

            // Spawn Shatterable Glass Obstacles!
            int pattern = idx % 5;
            if (pattern == 0)
            {
                // Tall Center Glass Monolith (shatter to clear!)
                SpawnGlassPane(root.transform, new Vector3(0f, 2.8f, segmentLength * 0.78f), new Vector3(3.4f, 5.2f, 0.35f), 0f, 0f, 0f);
            }
            else if (pattern == 1)
            {
                // Sliding Glass Doors
                SpawnGlassPane(root.transform, new Vector3(0f, 2.8f, segmentLength * 0.78f), new Vector3(3.8f, 5.0f, 0.35f), 0f, 2.6f, 2.2f);
            }
            else if (pattern == 2)
            {
                // Spinning Glass Helicopter Blade!
                SpawnGlassPane(root.transform, new Vector3(0f, 3.2f, segmentLength * 0.78f), new Vector3(6.8f, 1.35f, 0.35f), (idx % 2 == 0 ? 58f : -58f), 0f, 0f);
            }
            else if (pattern == 3)
            {
                // Twin Side Glass Pillars + Upper Crossbar
                SpawnGlassPane(root.transform, new Vector3(-2.3f, 2.6f, segmentLength * 0.75f), new Vector3(2.2f, 5.0f, 0.35f), 0f, 0f, 0f);
                SpawnGlassPane(root.transform, new Vector3( 2.3f, 2.6f, segmentLength * 0.75f), new Vector3(2.2f, 5.0f, 0.35f), 0f, 0f, 0f);
            }
            else
            {
                // Horizontal Glass Bar at Camera Eye-Level!
                SpawnGlassPane(root.transform, new Vector3(0f, 2.9f, segmentLength * 0.78f), new Vector3(hallWidth - 1.2f, 1.85f, 0.35f), 0f, 0f, 0f);
            }

            return root;
        }

        private void SpawnCrystalPyramid(Transform parent, Vector3 localPos, float height)
        {
            var go = new GameObject("BonusCrystal");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(1.45f, height, 1.45f);

            go.AddComponent<MeshFilter>().sharedMesh = CrystalMaterials.GetPyramidMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = crystalMat;

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, 0f);
            col.size = new Vector3(1.05f, 1.0f, 1.05f);

            var obs = go.AddComponent<ShatterableObstacle>();
            obs.kind = ObstacleKind.CrystalBonus;
            obs.shardColor = new Color(0.10f, 0.92f, 1.00f);
            obs.shardCount = 10;
        }

        private void SpawnPowerUp(Transform parent, Vector3 localPos, bool slowMo)
        {
            var go = new GameObject(slowMo ? "SlowMoCrystal" : "RapidFireCrystal");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * 1.45f;

            go.AddComponent<MeshFilter>().sharedMesh = CrystalMaterials.GetOctahedronMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = slowMo ? goldMat : magentaMat;

            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.85f;

            var obs = go.AddComponent<ShatterableObstacle>();
            obs.kind = slowMo ? ObstacleKind.SlowMoCrystal : ObstacleKind.RapidFireCrystal;
            obs.shardColor = slowMo ? new Color(1f, 0.82f, 0.16f) : new Color(0.98f, 0.18f, 0.92f);
            obs.shardCount = 14;
            obs.rotateSpeed = 85f;
        }

        private void SpawnGlassPane(Transform parent, Vector3 localPos, Vector3 size, float rotSpd, float slideAmp, float slideSpd)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "GlassBarrier";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = glassMat;

            var obs = go.AddComponent<ShatterableObstacle>();
            obs.kind = ObstacleKind.GlassBarrier;
            obs.shardColor = new Color(0.55f, 0.85f, 1.00f);
            obs.shardCount = 14;
            obs.rotateSpeed = rotSpd;
            obs.slideAmp = slideAmp;
            obs.slideSpeed = slideSpd;
        }

        private void Update()
        {
            if (player == null || segments.Count == 0) return;

            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].transform.position.z + segmentLength < player.position.z - 12f)
                {
                    Destroy(segments[i]);
                    segments[i] = BuildSegment(nextZ, segIndex++);
                    nextZ += segmentLength;
                }
            }
        }
    }
}
