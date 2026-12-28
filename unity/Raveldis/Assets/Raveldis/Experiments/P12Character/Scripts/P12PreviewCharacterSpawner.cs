using UnityEngine;

namespace Raveldis.Experiments.P12Character
{
    /// <summary>
    /// Memasang CHR_Human_Prototype ke BodyVisual milik HuluLarenP1 tanpa mengubah collider/motor/crossing.
    /// Tekan [V] saat runtime untuk beralih antara Humanoid v2.1 dan balok merah fallback P1.1.
    /// </summary>
    public sealed class P12PreviewCharacterSpawner : MonoBehaviour
    {
        public GameObject humanoidPrefab;
        private GameObject spawnedHumanoid;
        private Renderer[] fallbackRenderers;
        private bool showHumanoid = true;

        void Start()
        {
            var p1 = FindAnyObjectByType<HuluLarenP1>();
            if (p1 == null || p1.BodyVisual == null || humanoidPrefab == null)
            {
                Debug.LogWarning("[RAVELDIS_PREVIEW] Waiting failed: missing HuluLarenP1/BodyVisual/humanoidPrefab.");
                return;
            }

            // Keep original red block renderers for instant [V] fallback toggle
            fallbackRenderers = p1.BodyVisual.GetComponentsInChildren<Renderer>(true);
            SetFallbackVisible(false);

            spawnedHumanoid = Instantiate(humanoidPrefab, p1.BodyVisual, false);
            spawnedHumanoid.name = "CHR_Human_Prototype_Live";
            spawnedHumanoid.transform.localPosition = new Vector3(0f, -0.90f, 0f);
            spawnedHumanoid.transform.localRotation = Quaternion.identity;

            var anim = spawnedHumanoid.GetComponent<Animator>();
            if (anim != null)
            {
                anim.applyRootMotion = false;
                var bridge = spawnedHumanoid.AddComponent<HumanoidLocomotionBridge>();
                bridge.animator = anim;
                bridge.controller = p1;
            }
            Debug.Log("[RAVELDIS_PREVIEW] Humanoid v2.1 attached to HuluLaren BodyVisual (press [V] to toggle red block fallback).");
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.V) && spawnedHumanoid != null)
            {
                showHumanoid = !showHumanoid;
                spawnedHumanoid.SetActive(showHumanoid);
                SetFallbackVisible(!showHumanoid);
            }
        }

        private void SetFallbackVisible(bool visible)
        {
            if (fallbackRenderers == null) return;
            foreach (var r in fallbackRenderers)
                if (r != null) r.enabled = visible;
        }
    }
}
