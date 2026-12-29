using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.Experiments.P12Interaction
{
    /// <summary>
    /// P1.2-010 Lightweight Environment Interaction:
    /// - Pooled fading footprints grounded via raycast on soil/grass only (max 24 active, alpha fades over 10s, resets on respawn)
    /// - Subtle procedural ambient breeze + soft river audio (Rp0, zero external audio assets!)
    /// - Toggleable via [F10].
    /// </summary>
    public sealed class HuluLarenEnvironmentInteraction : MonoBehaviour
    {
        public bool footprintsEnabled = true;
        public bool ambientAudioEnabled = true;

        private const int MaxFootprints = 24;
        private const float FootprintLifetimeSeconds = 10.0f;
        private const float BaseFootprintAlpha = 0.60f;
        private const float StepSpacing = 0.72f;
        private const float RespawnResetDistance = 3.0f;
        private const float HorizontalJumpResetDistance = 2.5f;

        private static readonly string[] ExcludedSurfaceTokens =
        {
            "bridge", "plank", "water", "river", "rock", "stone",
            "windmill", "mill", "cart", "crate", "barrel", "fence"
        };

        private static readonly Color FootprintBaseRgb = new Color(0.28f, 0.22f, 0.16f, BaseFootprintAlpha);

        private readonly GameObject[] footprints = new GameObject[MaxFootprints];
        private readonly float[] fpAge = new float[MaxFootprints];
        private readonly Material[] fpMat = new Material[MaxFootprints];
        private readonly RaycastHit[] rayHits = new RaycastHit[8];
        private int fpCursor;
        private bool stepLeft;
        private Vector3 lastFootPos;
        private bool hasLastFootPos;
        private float footDistAccum;
        private HuluLarenP1 p1;
        private AudioSource windAudio, riverAudio;
        private AudioClip windClip, riverClip;

        void Start()
        {
            p1 = FindAnyObjectByType<HuluLarenP1>();
            InitFootprintPool();
            if (ambientAudioEnabled) InitProceduralAmbientAudio();
            if (p1 != null && p1.Player != null)
            {
                lastFootPos = p1.Player.transform.position;
                hasLastFootPos = true;
            }
        }

        private void InitFootprintPool()
        {
            var shader = Shader.Find("Raveldis/P1/TransparentUnlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            var poolRoot = new GameObject("P12_FootprintPool").transform;
            poolRoot.SetParent(transform, false);
            for (int i = 0; i < MaxFootprints; i++)
            {
                var fp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fp.name = $"FP_{i}";
                Destroy(fp.GetComponent<Collider>());
                fp.transform.SetParent(poolRoot, false);
                fp.transform.localScale = new Vector3(0.14f, 0.01f, 0.24f);

                var m = new Material(shader);
                ConfigureTransparentMaterial(m);
                m.SetColor("_BaseColor", FootprintBaseRgb);

                var r = fp.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                fp.SetActive(false);

                footprints[i] = fp;
                fpMat[i] = m;
                fpAge[i] = FootprintLifetimeSeconds;
            }
        }

        private static void ConfigureTransparentMaterial(Material m)
        {
            if (m == null) return;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        private void InitProceduralAmbientAudio()
        {
            // Original procedural filtered-noise breeze & river audio (zero copyrighted assets!)
            int sampleRate = 22050;
            int len = sampleRate * 4;
            float[] windSamples = new float[len];
            float[] riverSamples = new float[len];
            var rng = new System.Random(101);
            float lpW = 0f, lpR = 0f;
            for (int i = 0; i < len; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpW = lpW * 0.985f + white * 0.015f;
                float mod = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * i / len);
                windSamples[i] = lpW * 1.4f * mod;

                float white2 = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpR = lpR * 0.92f + white2 * 0.08f;
                riverSamples[i] = lpR * 0.55f;
            }
            windClip = AudioClip.Create("Raveldis_ProceduralWind", len, 1, sampleRate, false);
            windClip.SetData(windSamples, 0);
            riverClip = AudioClip.Create("Raveldis_ProceduralRiver", len, 1, sampleRate, false);
            riverClip.SetData(riverSamples, 0);

            windAudio = gameObject.AddComponent<AudioSource>();
            windAudio.clip = windClip; windAudio.loop = true; windAudio.volume = 0.08f; windAudio.spatialBlend = 0f;
            windAudio.Play();

            var rGo = new GameObject("ProceduralRiverAudio");
            rGo.transform.SetParent(transform, false);
            rGo.transform.position = new Vector3(0f, 0f, 0.45f);
            riverAudio = rGo.AddComponent<AudioSource>();
            riverAudio.clip = riverClip; riverAudio.loop = true; riverAudio.volume = 0.14f;
            riverAudio.spatialBlend = 1f; riverAudio.minDistance = 2.5f; riverAudio.maxDistance = 20f;
            riverAudio.Play();
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame)
                footprintsEnabled = !footprintsEnabled;

            float dt = Time.deltaTime;
            for (int i = 0; i < MaxFootprints; i++)
            {
                if (!footprints[i].activeSelf) continue;
                fpAge[i] += dt;
                if (fpAge[i] >= FootprintLifetimeSeconds)
                {
                    footprints[i].SetActive(false);
                    continue;
                }
                float alpha = BaseFootprintAlpha * (1f - Mathf.Clamp01(fpAge[i] / FootprintLifetimeSeconds));
                var c = FootprintBaseRgb;
                c.a = alpha;
                fpMat[i].SetColor("_BaseColor", c);
            }

            if (p1 == null || p1.Player == null) return;
            Vector3 pos = p1.Player.transform.position;
            if (!hasLastFootPos)
            {
                lastFootPos = pos;
                hasLastFootPos = true;
                return;
            }

            float movedHorizontal = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(lastFootPos.x, 0f, lastFootPos.z));
            float movedTotal = Vector3.Distance(pos, lastFootPos);

            // Reset tracking on respawn or large teleport so no stray footprints are spawned
            if (movedHorizontal > HorizontalJumpResetDistance || movedTotal > RespawnResetDistance)
            {
                footDistAccum = 0f;
                lastFootPos = pos;
                return;
            }

            lastFootPos = pos;
            if (!footprintsEnabled || !p1.IsGrounded) return;

            footDistAccum += movedHorizontal;
            if (footDistAccum >= StepSpacing)
            {
                footDistAccum = 0f;
                SpawnFootprint(pos, p1.BodyVisual != null ? p1.BodyVisual.rotation : Quaternion.identity);
            }
        }

        private void SpawnFootprint(Vector3 playerPos, Quaternion facing)
        {
            float side = stepLeft ? -0.14f : 0.14f;
            stepLeft = !stepLeft;
            Vector3 offset = facing * new Vector3(side, 0f, 0f);
            Vector3 rayOrigin = playerPos + offset + Vector3.up * 0.6f;

            int hitCount = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, rayHits, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hitCount <= 0) return;

            bool foundValid = false;
            RaycastHit bestHit = default;
            float bestDist = float.MaxValue;
            Transform playerRoot = p1.Player.transform;

            for (int i = 0; i < hitCount; i++)
            {
                var h = rayHits[i];
                if (h.collider == null) continue;
                if (h.collider.transform == playerRoot || h.collider.transform.IsChildOf(playerRoot)) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestHit = h;
                    foundValid = true;
                }
            }

            if (!foundValid || IsExcludedSurface(bestHit.collider.name)) return;

            Vector3 forward = Vector3.ProjectOnPlane(facing * Vector3.forward, bestHit.normal);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.Cross(bestHit.normal, Vector3.right);
            forward.Normalize();

            var fp = footprints[fpCursor];
            fp.transform.position = bestHit.point + bestHit.normal * 0.015f;
            fp.transform.rotation = Quaternion.LookRotation(forward, bestHit.normal);
            fpMat[fpCursor].SetColor("_BaseColor", FootprintBaseRgb);
            fp.SetActive(true);
            fpAge[fpCursor] = 0f;
            fpCursor = (fpCursor + 1) % MaxFootprints;
        }

        private static bool IsExcludedSurface(string colliderName)
        {
            if (string.IsNullOrEmpty(colliderName)) return false;
            string lower = colliderName.ToLowerInvariant();
            for (int i = 0; i < ExcludedSurfaceTokens.Length; i++)
            {
                if (lower.Contains(ExcludedSurfaceTokens[i]))
                    return true;
            }
            return false;
        }

        void OnDestroy()
        {
            for (int i = 0; i < fpMat.Length; i++)
                if (fpMat[i] != null) Destroy(fpMat[i]);
            if (windClip != null) Destroy(windClip);
            if (riverClip != null) Destroy(riverClip);
        }
    }
}
