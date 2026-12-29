using Raveldis.P1.Character;
using UnityEngine;

namespace Raveldis.P1.World
{
    /// <summary>
    /// Membangun geometri graybox Hulu Laren sementara saat runtime menggunakan shader URP Lit.
    /// </summary>
    public sealed class GrayboxWorld
    {
        public const float RiverSurfaceY = -0.18f;
        public const float PlayableHalfWidthX = 14.0f;
        public const float PlayableHalfLengthZ = 15.0f;
        public const float RiverHalfLengthZ = 5.0f;

        public Material SharedMaterial { get; private set; }
        public CharacterController Player { get; private set; }
        public Transform BodyVisual { get; private set; }
        public GameObject OrientationIndicator { get; private set; }
        public Windmill Windmill { get; private set; }
        public BoxCollider RiverZoneTrigger { get; private set; }
        public Bounds RiverZoneBounds { get; private set; }
        public Bounds PlayableBounds { get; private set; }
        public Bounds BridgeBounds { get; private set; }

        public bool Build(Transform root, MovementSettings settings)
        {
            var shader = Shader.Find("Raveldis/P1/Lit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
            {
                Debug.LogError("P1 requires Raveldis/P1/Lit or URP Lit");
                return false;
            }

            SharedMaterial = new Material(shader);
            var grass = new Color(0.39f, 0.58f, 0.28f);
            var rock = new Color(0.75f, 0.7f, 0.55f);
            var timber = new Color(0.56f, 0.32f, 0.14f);

            Part(root, "South", new Vector3(0f, -0.5f, -10f), new Vector3(28f, 1f, 10f), grass);
            Part(root, "North", new Vector3(0f, -0.5f, 10f), new Vector3(28f, 1f, 10f), grass);
            Part(root, "Current", new Vector3(0f, -0.6f, 0f), new Vector3(28f, 0.1f, 10f), new Color(0.1f, 0.55f, 0.78f), false);
            var bridgeTransform = Part(root, "Bridge", new Vector3(-7f, 0f, 0f), new Vector3(2.6f, 0.12f, 10.4f), timber);
            var bridgeCol = bridgeTransform.GetComponent<Collider>();
            Part(root, "Island", Vector3.zero, new Vector3(3f, 0.16f, 2.4f), grass);

            foreach (int sign in new[] { -1, 1 })
                Part(root, "Stone", new Vector3(0f, 0f, sign * 3f), new Vector3(1.65f, 0.14f, 1.6f), rock);

            Part(root, "Mill", new Vector3(4f, 3f, 11f), new Vector3(3f, 6f, 3f), rock);

            BuildRiverZoneTrigger(root);
            BuildWorldBoundaries(root);

            Transform wheel = new GameObject("Windmill").transform;
            wheel.SetParent(root);
            wheel.position = new Vector3(4f, 5f, 9.1f);
            for (int i = 0; i < 4; i++)
            {
                var blade = Part(root, "Blade", wheel.position, new Vector3(0.7f, 3f, 0.16f), timber, false);
                blade.SetParent(wheel);
                blade.localRotation = Quaternion.Euler(0f, 0f, 90f * i);
                blade.localPosition = blade.localRotation * Vector3.up * 1.8f;
            }
            Windmill = new Windmill(wheel, 30f);

            Player = new GameObject("Traveler").AddComponent<CharacterController>();
            Player.transform.SetParent(root);
            Player.transform.position = settings.SouthSpawn;
            Player.center = Vector3.up * (settings.CharacterHeight * 0.5f);
            Player.height = settings.CharacterHeight;
            Player.radius = settings.CharacterRadius;
            Player.stepOffset = settings.StepOffset;

            // Pivot visual tubuh terpisah dari CharacterController sehingga rotasi tubuh tidak mengubah collider/motor
            var bodyPivot = new GameObject("BodyVisual").transform;
            bodyPivot.SetParent(Player.transform, false);
            bodyPivot.localPosition = Vector3.zero;
            bodyPivot.localRotation = Quaternion.identity;
            BodyVisual = bodyPivot;

            var coat = Part(bodyPivot, "Coat", Vector3.up * 0.9f, new Vector3(0.6f, 1.7f, 0.5f), new Color(0.83f, 0.27f, 0.1f), false);
            coat.localPosition = Vector3.up * 0.9f;

            // Indikator arah hadap sederhana di bagian depan atas tubuh (tanpa collider, warna kontras)
            var marker = Part(bodyPivot, "FaceMarker", new Vector3(0f, 1.38f, 0.28f), new Vector3(0.36f, 0.18f, 0.12f), new Color(0.98f, 0.92f, 0.72f), false);
            marker.localPosition = new Vector3(0f, 1.38f, 0.28f);
            OrientationIndicator = marker.gameObject;
            OrientationIndicator.SetActive(settings.ShowOrientationIndicator);

            Physics.SyncTransforms();
            BridgeBounds = bridgeCol != null
                ? bridgeCol.bounds
                : new Bounds(bridgeTransform.position, bridgeTransform.localScale);
            return true;
        }

        private Transform Part(Transform root, string label, Vector3 pos, Vector3 size, Color color, bool solid = true)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = label;
            obj.transform.SetParent(root, false);
            obj.transform.position = pos;
            obj.transform.localScale = size;
            var col = obj.GetComponent<Collider>();
            if (col != null) col.enabled = solid;
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = SharedMaterial;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(props);
            return obj.transform;
        }

        private void BuildRiverZoneTrigger(Transform root)
        {
            var riverZoneGo = new GameObject("RiverZoneTrigger");
            riverZoneGo.layer = 2; // Ignore Raycast so camera/ground probes never collide with water volume
            riverZoneGo.transform.SetParent(root, false);
            riverZoneGo.transform.position = new Vector3(0f, -1.59f, 0f);
            RiverZoneTrigger = riverZoneGo.AddComponent<BoxCollider>();
            RiverZoneTrigger.isTrigger = true;
            RiverZoneTrigger.size = new Vector3(PlayableHalfWidthX * 2f, 2.82f, RiverHalfLengthZ * 2f);
            RiverZoneBounds = new Bounds(
                new Vector3(0f, -1.59f, 0f),
                new Vector3(PlayableHalfWidthX * 2f, 2.82f, RiverHalfLengthZ * 2f));
            PlayableBounds = new Bounds(
                new Vector3(0f, 1.0f, 0f),
                new Vector3(PlayableHalfWidthX * 2f, 10.0f, PlayableHalfLengthZ * 2f));
        }

        private static void BuildWorldBoundaries(Transform root)
        {
            // Invisible solid perimeter colliders hugging the playable platform edges [-14..14] x [-15..15].
            // Placed on layer 2 (Ignore Raycast) so CharacterController is blocked cleanly without yanking the camera.
            var boundsRoot = new GameObject("WorldBoundaries").transform;
            boundsRoot.SetParent(root, false);
            const float wallThickness = 0.6f;
            const float wallHeight = 6.0f;
            const float wallCenterY = 2.0f;

            CreateBoundaryWall(boundsRoot, "WorldBoundary_West",
                new Vector3(-(PlayableHalfWidthX + wallThickness * 0.5f - 0.1f), wallCenterY, 0f),
                new Vector3(wallThickness, wallHeight, PlayableHalfLengthZ * 2f + wallThickness * 2f));
            CreateBoundaryWall(boundsRoot, "WorldBoundary_East",
                new Vector3(PlayableHalfWidthX + wallThickness * 0.5f - 0.1f, wallCenterY, 0f),
                new Vector3(wallThickness, wallHeight, PlayableHalfLengthZ * 2f + wallThickness * 2f));
            CreateBoundaryWall(boundsRoot, "WorldBoundary_South",
                new Vector3(0f, wallCenterY, -(PlayableHalfLengthZ + wallThickness * 0.5f - 0.1f)),
                new Vector3(PlayableHalfWidthX * 2f + wallThickness * 2f, wallHeight, wallThickness));
            CreateBoundaryWall(boundsRoot, "WorldBoundary_North",
                new Vector3(0f, wallCenterY, PlayableHalfLengthZ + wallThickness * 0.5f - 0.1f),
                new Vector3(PlayableHalfWidthX * 2f + wallThickness * 2f, wallHeight, wallThickness));
        }

        private static void CreateBoundaryWall(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var wall = new GameObject(name);
            wall.layer = 2; // Ignore Raycast
            wall.transform.SetParent(parent, false);
            wall.transform.position = position;
            var box = wall.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = false;
        }

        public void Dispose()
        {
            if (SharedMaterial) Object.Destroy(SharedMaterial);
        }
    }
}
