using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Raveldis.Experiments.P12Character
{
    /// <summary>
    /// Memasang CHR_Human_Prototype ke BodyVisual milik HuluLarenP1 tanpa mengubah collider/motor/crossing.
    /// Tekan [V] saat runtime untuk beralih antara Humanoid v2.1 dan balok merah fallback P1.1.
    /// Mendukung flag CLI -capturePreview untuk screenshot bukti D3D11 otomatis (HUMAN-01..12 subset).
    /// </summary>
    public sealed class P12PreviewCharacterSpawner : MonoBehaviour
    {
        public GameObject humanoidPrefab;
        private GameObject spawnedHumanoid;
        private Renderer[] fallbackRenderers;
        private bool showHumanoid = true;
        private HuluLarenP1 p1;
        private Animator anim;

        IEnumerator Start()
        {
            // Wait 1 frame so HuluLarenP1.Start() always finishes creating BodyVisual first
            yield return null;
            p1 = FindAnyObjectByType<HuluLarenP1>();
            if (p1 == null || p1.BodyVisual == null || humanoidPrefab == null)
            {
                Debug.LogWarning("[RAVELDIS_PREVIEW] Waiting failed: missing HuluLarenP1/BodyVisual/humanoidPrefab.");
                yield break;
            }

            // Keep original red block renderers for instant [V] fallback toggle
            fallbackRenderers = p1.BodyVisual.GetComponentsInChildren<Renderer>(true);
            SetFallbackVisible(false);

            spawnedHumanoid = Instantiate(humanoidPrefab, p1.BodyVisual, false);
            spawnedHumanoid.name = "CHR_Human_Prototype_Live";
            // Ensure upright orientation regardless of Blender FBX root axis (-90 X / 0)
            spawnedHumanoid.transform.localRotation = Quaternion.identity;
            Transform headBone = FindDeep(spawnedHumanoid.transform, "Head");
            Transform hipsBone = FindDeep(spawnedHumanoid.transform, "Hips");
            if (headBone != null && hipsBone != null)
            {
                Vector3 upDir = (headBone.position - hipsBone.position).normalized;
                if (Vector3.Dot(upDir, Vector3.up) < 0.7f)
                {
                    spawnedHumanoid.transform.localRotation = Quaternion.FromToRotation(upDir, Vector3.up);
                }
            }
            anim = spawnedHumanoid.GetComponent<Animator>();
            if (anim != null)
            {
                anim.applyRootMotion = false;
                var bridge = spawnedHumanoid.AddComponent<HumanoidLocomotionBridge>();
                bridge.animator = anim;
                bridge.controller = p1;
            }

            // Wait for Animator Idle state to tick several frames so BakeMesh measures true rendered pose
            yield return new WaitForSeconds(0.25f);
            spawnedHumanoid.transform.localPosition = Vector3.zero;
            if (anim != null) anim.Update(0f);

            float groundY = p1.Player != null ? p1.Player.bounds.min.y : 0f;
            if (p1.Player != null && Physics.Raycast(p1.Player.bounds.center, Vector3.down, out RaycastHit hit, 5f))
                groundY = hit.point.y;

            Transform hips = FindDeep(spawnedHumanoid.transform, "Hips");
            Transform lFoot = FindDeep(spawnedHumanoid.transform, "LeftFoot");
            Transform rFoot = FindDeep(spawnedHumanoid.transform, "RightFoot");
            Transform lToes = FindDeep(spawnedHumanoid.transform, "LeftToes");
            Transform rToes = FindDeep(spawnedHumanoid.transform, "RightToes");
            Transform armT = FindDeep(spawnedHumanoid.transform, "Armature");

            float bakedMinYBefore = MeasureFootwearBakedMinY(spawnedHumanoid);
            Debug.Log($"[RAVELDIS_GND] BEFORE | groundY={groundY:F4} | ccMinY={(p1.Player != null ? p1.Player.bounds.min.y : 0f):F4} | bodyVisY={p1.BodyVisual.position.y:F4} | charY={spawnedHumanoid.transform.position.y:F4} | armY={(armT ? armT.position.y : 0f):F4} | hipsY={(hips ? hips.position.y : 0f):F4} | lFootY={(lFoot ? lFoot.position.y : 0f):F4} | rFootY={(rFoot ? rFoot.position.y : 0f):F4} | lToesY={(lToes ? lToes.position.y : 0f):F4} | rToesY={(rToes ? rToes.position.y : 0f):F4} | bakedFootMinY={bakedMinYBefore:F4}");

            float dy = groundY - bakedMinYBefore;
            spawnedHumanoid.transform.position += new Vector3(0f, dy, 0f);
            float bakedMinYAfter = MeasureFootwearBakedMinY(spawnedHumanoid);
            Debug.Log($"[RAVELDIS_GND] AFTER  | appliedDy={dy:F4} | bakedFootMinY={bakedMinYAfter:F4} | errorCm={(bakedMinYAfter - groundY) * 100f:F2}cm | localPos={spawnedHumanoid.transform.localPosition:F4}");
            Debug.Log("[RAVELDIS_PREVIEW] Humanoid v2.1 attached to HuluLaren BodyVisual (press [V] to toggle red block fallback).");

            if (Array.Exists(Environment.GetCommandLineArgs(), a => a == "-capturePreview"))
                StartCoroutine(CaptureEvidenceRoutine());
        }

        private static float MeasureFootwearBakedMinY(GameObject root)
        {
            float minY = float.MaxValue;
            SkinnedMeshRenderer footwear = null;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name.IndexOf("Footwear", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    footwear = smr;
                    break;
                }
            }
            var targets = footwear != null ? new[] { footwear } : root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var temp = new Mesh();
            foreach (var smr in targets)
            {
                smr.BakeMesh(temp);
                var verts = temp.vertices;
                Matrix4x4 l2w = smr.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++)
                {
                    float wy = l2w.MultiplyPoint3x4(verts[i]).y;
                    if (wy < minY) minY = wy;
                }
            }
            Destroy(temp);
            return minY < float.MaxValue * 0.5f ? minY : root.transform.position.y;
        }

        private IEnumerator CaptureEvidenceRoutine()
        {
            string outDir = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-CharacterPreview03\Evidence\Screenshots");
            Directory.CreateDirectory(outDir);
            var cam = Camera.main;
            Vector3 playerPos = p1.Player != null ? p1.Player.transform.position : Vector3.zero;
            float t0Norm = anim != null ? anim.GetCurrentAnimatorStateInfo(0).normalizedTime : 0f;

            // HUMAN-01: Spawn facing windmill (default camera view)
            yield return new WaitForSeconds(0.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "HUMAN-01.png"));
            yield return new WaitForSeconds(0.4f);

            // HUMAN-04: Idle playback delta check
            float t1Norm = anim != null ? anim.GetCurrentAnimatorStateInfo(0).normalizedTime : 0f;
            Debug.Log($"[RAVELDIS_LOC_PLAYBACK] Idle normalizedTime: {t0Norm:F3} -> {t1Norm:F3} | rootMotion={anim?.applyRootMotion} | playerPos={playerPos:F3}");

            // Temporary dedicated capture camera for clean orthographic-like angles
            var capGo = new GameObject("CaptureCam");
            var cap = capGo.AddComponent<Camera>();
            cap.fieldOfView = 45f;
            if (cam != null)
            {
                cam.enabled = false;
                cap.clearFlags = cam.clearFlags;
                cap.backgroundColor = cam.backgroundColor;
            }

            // HUMAN-02: Front view (above ground looking straight at upright character)
            Vector3 center = p1.Player != null ? p1.Player.transform.position : Vector3.zero;
            cap.transform.position = center + new Vector3(0f, 0.55f, 4.2f);
            cap.transform.LookAt(center + new Vector3(0f, 0.05f, 0f));
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "HUMAN-02.png"));
            yield return new WaitForSeconds(0.35f);

            // HUMAN-03: Back view
            cap.transform.position = center + new Vector3(0f, 0.55f, -4.2f);
            cap.transform.LookAt(center + new Vector3(0f, 0.05f, 0f));
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "HUMAN-03.png"));
            yield return new WaitForSeconds(0.35f);

            // HUMAN-11: Face close-up
            cap.transform.position = center + new Vector3(0.22f, 0.85f, 1.35f);
            cap.transform.LookAt(center + new Vector3(0f, 0.72f, 0f));
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "HUMAN-11.png"));
            yield return new WaitForSeconds(0.35f);

            // HUMAN-12: Side-by-side URP red block comparison
            var redRef = GameObject.CreatePrimitive(PrimitiveType.Cube);
            redRef.transform.position = center + new Vector3(1.15f, -0.025f, 0f);
            redRef.transform.localScale = new Vector3(0.55f, 1.75f, 0.45f);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null)
            {
                var rMat = new Material(urpLit);
                rMat.SetColor("_BaseColor", new Color(0.82f, 0.16f, 0.14f));
                redRef.GetComponent<Renderer>().material = rMat;
            }
            cap.transform.position = center + new Vector3(0.55f, 0.55f, 4.4f);
            cap.transform.LookAt(center + new Vector3(0.55f, 0.05f, 0f));
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "HUMAN-12.png"));
            yield return new WaitForSeconds(0.45f);

            Debug.Log("[RAVELDIS_PREVIEW] CAPTURE_COMPLETE -> " + outDir);
            Application.Quit(0);
        }

        private static Transform FindDeep(Transform root, string target)
        {
            if (root.name == target) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = FindDeep(root.GetChild(i), target);
                if (hit != null) return hit;
            }
            return null;
        }

        void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current != null
                && UnityEngine.InputSystem.Keyboard.current.vKey.wasPressedThisFrame
                && spawnedHumanoid != null)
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
