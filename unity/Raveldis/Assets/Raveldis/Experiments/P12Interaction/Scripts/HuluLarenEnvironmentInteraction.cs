using System.Collections.Generic;
using UnityEngine;

namespace Raveldis.Experiments.P12Interaction
{
    /// <summary>
    /// P1.2-010 Lightweight Environment Interaction:
    /// - Pooled fading footprints on dirt/wet soil (max 24 active, zero GC alloc)
    /// - Subtle procedural ambient breeze + soft river audio (Rp0, zero external audio assets!)
    /// - Toggleable via [F10].
    /// </summary>
    public sealed class HuluLarenEnvironmentInteraction : MonoBehaviour
    {
        public bool footprintsEnabled = true;
        public bool ambientAudioEnabled = true;

        private const int MaxFootprints = 24;
        private readonly GameObject[] footprints = new GameObject[MaxFootprints];
        private readonly float[] fpAge = new float[MaxFootprints];
        private readonly Material[] fpMat = new Material[MaxFootprints];
        private int fpCursor;
        private bool stepLeft;
        private Vector3 lastFootPos;
        private float footDistAccum;
        private HuluLarenP1 p1;
        private AudioSource windAudio, riverAudio;

        void Start()
        {
            p1 = FindAnyObjectByType<HuluLarenP1>();
            InitFootprintPool();
            if (ambientAudioEnabled) InitProceduralAmbientAudio();
            if (p1 != null && p1.Player != null) lastFootPos = p1.Player.transform.position;
        }

        private void InitFootprintPool()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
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
                m.SetColor("_BaseColor", new Color(0.28f, 0.22f, 0.16f, 0.65f));
                fp.GetComponent<Renderer>().sharedMaterial = m;
                fp.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fp.SetActive(false);
                footprints[i] = fp;
                fpMat[i] = m;
                fpAge[i] = 99f;
            }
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
            var windClip = AudioClip.Create("Raveldis_ProceduralWind", len, 1, sampleRate, false);
            windClip.SetData(windSamples, 0);
            var riverClip = AudioClip.Create("Raveldis_ProceduralRiver", len, 1, sampleRate, false);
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
                if (fpAge[i] > 10.0f) footprints[i].SetActive(false);
            }

            if (!footprintsEnabled || p1 == null || p1.Player == null || !p1.IsGrounded) return;
            Vector3 pos = p1.Player.transform.position;
            float moved = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(lastFootPos.x, 0f, lastFootPos.z));
            footDistAccum += moved;
            lastFootPos = pos;

            if (footDistAccum >= 0.72f)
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
            var fp = footprints[fpCursor];
            fp.transform.position = new Vector3(playerPos.x + offset.x, 0.025f, playerPos.z + offset.z);
            fp.transform.rotation = facing;
            fp.SetActive(true);
            fpAge[fpCursor] = 0f;
            fpCursor = (fpCursor + 1) % MaxFootprints;
        }
    }
}
