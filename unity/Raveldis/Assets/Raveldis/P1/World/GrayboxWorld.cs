using Raveldis.P1.Character;
using UnityEngine;

namespace Raveldis.P1.World
{
    /// <summary>
    /// Membangun geometri graybox Hulu Laren sementara saat runtime menggunakan shader URP Lit.
    /// </summary>
    public sealed class GrayboxWorld
    {
        public Material SharedMaterial { get; private set; }
        public CharacterController Player { get; private set; }
        public Transform BodyVisual { get; private set; }
        public GameObject OrientationIndicator { get; private set; }
        public Windmill Windmill { get; private set; }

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
            Part(root, "Bridge", new Vector3(-7f, 0f, 0f), new Vector3(2.6f, 0.12f, 10.4f), timber);
            Part(root, "Island", Vector3.zero, new Vector3(3f, 0.16f, 2.4f), grass);

            foreach (int sign in new[] { -1, 1 })
                Part(root, "Stone", new Vector3(0f, 0f, sign * 3f), new Vector3(1.65f, 0.14f, 1.6f), rock);

            Part(root, "Mill", new Vector3(4f, 3f, 11f), new Vector3(3f, 6f, 3f), rock);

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

        public void Dispose()
        {
            if (SharedMaterial) Object.Destroy(SharedMaterial);
        }
    }
}
