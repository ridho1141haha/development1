using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Character;
using Raveldis.P1.Core;
using Raveldis.P1.Input;
using Raveldis.P1.UI;
using Raveldis.P2A;
using Raveldis.P2A.Interaction;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

/// <summary>
/// Suite pengujian otomatis P2A.2 Tahap A — Contextual Interaction Foundation:
/// - Resolver deterministik (jarak, skor kamera/tubuh, tie-breaker TargetId, hysteresis, dwell, switch advantage, cooldown).
/// - Line-of-Sight berbasis Physics.RaycastNonAlloc (oklusi, self-collider hierarchy, saturasi buffer primer/cadangan).
/// - Registry pra-alokasi (anti-duplikat & aman terhadap objek dihancurkan).
/// - Integrasi Input Keyboard [E] & Mobile TouchRole.Interact (multitouch, target hilang saat ditahan, backward compatibility).
/// - Contextual HUD (PlayerHUD + MobileControlsUI cached labels, visibility, idle coverage <= 15%).
/// - Gameplay hook OnPostGroundEvaluated (walk grounded, airborne/respawn rejection, focus/pause cleanup) & Zero-Alloc Audit.
/// </summary>
public class HuluLarenP2AInteractionTests : InputTestFixture
{
    private sealed class StubInteractableTarget : IInteractableTarget
    {
        public string TargetId { get; set; }
        public Vector3 InteractionPoint { get; set; }
        public float EnterRadius { get; set; } = InteractionResolver.DefaultEnterRadius;
        public float ExitRadius { get; set; } = InteractionResolver.DefaultExitRadius;
        public float PriorityBias { get; set; }
        public Collider TargetCollider { get; set; }
        public Transform TargetRoot { get; set; }
        public bool IsEnabled { get; set; } = true;
        public bool CanInteractFlag { get; set; } = true;
        public string VerbLabel { get; set; } = "Periksa";
        public string TargetLabel { get; set; } = "Target";
        public int ExecuteCount { get; private set; }
        public double LastExecuteTime { get; private set; } = double.NegativeInfinity;

        public bool CanInteract(in InteractionContext context) => CanInteractFlag;
        public string GetVerbLabel(in InteractionContext context) => VerbLabel;
        public string GetTargetLabel(in InteractionContext context) => TargetLabel;

        public void Execute(in InteractionContext context)
        {
            ExecuteCount++;
            LastExecuteTime = context.TimeSeconds;
        }
    }

    private sealed class DestroyableMonoTarget : MonoBehaviour, IInteractableTarget
    {
        public string TargetId => "mono_destroyable";
        public Vector3 InteractionPoint => transform.position;
        public float EnterRadius => InteractionResolver.DefaultEnterRadius;
        public float ExitRadius => InteractionResolver.DefaultExitRadius;
        public float PriorityBias => 0f;
        public Collider TargetCollider => null;
        public Transform TargetRoot => transform;
        public bool IsEnabled => isActiveAndEnabled;

        public bool CanInteract(in InteractionContext context) => isActiveAndEnabled;
        public string GetVerbLabel(in InteractionContext context) => "Periksa";
        public string GetTargetLabel(in InteractionContext context) => "Objek";
        public void Execute(in InteractionContext context) { }
    }

    private static readonly MethodInfo FocusMethod =
        typeof(HuluLarenP1).GetMethod("OnApplicationFocus", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly MethodInfo PauseMethod =
        typeof(HuluLarenP1).GetMethod("OnApplicationPause", BindingFlags.NonPublic | BindingFlags.Instance);

    private GameObject camObj;
    private GameObject p1Obj;
    private GameObject coordObj;
    private GameObject tempRoot;
    private Keyboard keyboard;
    private Touchscreen touchscreen;

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        touchscreen = InputSystem.AddDevice<Touchscreen>();
        foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
            es.enabled = false;
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        if (coordObj != null) UnityEngine.Object.DestroyImmediate(coordObj);
        if (tempRoot != null) UnityEngine.Object.DestroyImmediate(tempRoot);
        if (p1Obj != null) UnityEngine.Object.DestroyImmediate(p1Obj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        base.TearDown();
    }

    private IEnumerator SpawnP1WithCoordinator(bool spawnDefaultTargets = false)
    {
        yield return SpawnP1();
        coordObj = new GameObject("P2ACoordinator_P2A2Test");
        var coord = coordObj.AddComponent<HuluLarenP2ACoordinator>();
        coord.SpawnDefaultInspectionTargets = spawnDefaultTargets;
        coord.AutoAdvance = false;
        coord.BindTo(p1Obj.GetComponent<HuluLarenP1>());
        yield return null;
        yield return null;
    }

    private IEnumerator SpawnP1()
    {
        camObj = new GameObject("P2A2TestCamera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        p1Obj = new GameObject("HuluLarenP1_P2A2Test");
        p1Obj.AddComponent<HuluLarenP1>();

        yield return null;
        yield return null;
    }

    private static void Teleport(HuluLarenP1 p1, Vector3 pos)
    {
        var cc = p1.Player;
        cc.enabled = false;
        cc.transform.position = pos;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    private static InteractionContext MakeContext(
        Vector3 pos,
        Vector3 bodyForward,
        Vector3 camForward,
        double time,
        bool grounded = true,
        Transform playerRoot = null,
        bool falling = false,
        bool respawning = false)
    {
        return new InteractionContext(pos, bodyForward, camForward, grounded, time, playerRoot, falling, respawning);
    }

    private static bool TryMeasureThreadAllocatedBytes(out long bytes)
    {
        try
        {
            bytes = GC.GetAllocatedBytesForCurrentThread();
            return bytes >= 0;
        }
        catch
        {
            bytes = -1;
            return false;
        }
    }

    // =========================================================================
    // 1. DETERMINISTIC TARGET RESOLVER TESTS
    // =========================================================================

    [Test]
    public void P2A2_01_TargetSelection_ByDistance()
    {
        var registry = new InteractableRegistry();
        var farTarget = new StubInteractableTarget { TargetId = "target_far", InteractionPoint = new Vector3(0f, 0.5f, 2.0f) };
        var nearTarget = new StubInteractableTarget { TargetId = "target_near", InteractionPoint = new Vector3(0f, 0.5f, 1.0f) };
        registry.Register(farTarget);
        registry.Register(nearTarget);

        var resolver = new InteractionResolver(registry);
        var ctx = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0);
        InteractionResolution res = resolver.Resolve(in ctx);

        Assert.IsTrue(res.HasTarget);
        Assert.AreSame(nearTarget, res.Target);
        Assert.AreEqual(1.0f, res.Distance, 0.001f);
    }

    [Test]
    public void P2A2_02_DirectionalScoring_CameraAndBodyHorizontal()
    {
        var registry = new InteractableRegistry();
        var frontTarget = new StubInteractableTarget { TargetId = "target_front", InteractionPoint = new Vector3(0f, 0.5f, 1.5f) };
        var sideTarget = new StubInteractableTarget { TargetId = "target_side", InteractionPoint = new Vector3(1.5f, 0.5f, 0f) };
        var behindTarget = new StubInteractableTarget { TargetId = "target_behind", InteractionPoint = new Vector3(0f, 0.5f, -1.0f) };
        registry.Register(frontTarget);
        registry.Register(sideTarget);
        registry.Register(behindTarget);

        var resolver = new InteractionResolver(registry);

        // Tubuh menghadap +Z, kamera menghadap +X (sama jarak 1.5m) -> keduanya maxViewDot=1.0, behind dot=-1.0 ditolak (<0.26)
        // Sekarang tubuh & kamera menghadap +Z -> frontTarget dipilih, sideTarget (dot=0 < 0.26) dan behindTarget ditolak.
        var ctxForward = MakeContext(Vector3.zero, Vector3.forward, new Vector3(0f, -0.7f, 1f), 1.0);
        InteractionResolution res1 = resolver.Resolve(in ctxForward);
        Assert.IsTrue(res1.HasTarget);
        Assert.AreSame(frontTarget, res1.Target);

        // Hanya kamera yang menoleh ke +X (tubuh tetap +Z), sementara frontTarget dihapus -> sideTarget harus diterima via camera horizontal forward.
        registry.Unregister(frontTarget);
        var ctxCamSide = MakeContext(Vector3.zero, Vector3.forward, new Vector3(1f, 0.6f, 0f), 1.5);
        InteractionResolution res2 = resolver.Resolve(in ctxCamSide);
        Assert.IsTrue(res2.HasTarget);
        Assert.AreSame(sideTarget, res2.Target);

        // Target di belakang tubuh & kamera (dot < 0.26) harus ditolak.
        registry.Unregister(sideTarget);
        var ctxBehind = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 2.0);
        InteractionResolution res3 = resolver.Resolve(in ctxBehind);
        Assert.IsFalse(res3.HasTarget);
    }

    [Test]
    public void P2A2_03_DeterministicTargetIdTieBreak()
    {
        // Daftarkan dalam urutan terbalik (b dulu baru a) pada posisi & skor identik
        var reg1 = new InteractableRegistry();
        var b1 = new StubInteractableTarget { TargetId = "board_b", InteractionPoint = new Vector3(0f, 0.5f, 1.5f) };
        var a1 = new StubInteractableTarget { TargetId = "board_a", InteractionPoint = new Vector3(0f, 0.5f, 1.5f) };
        reg1.Register(b1);
        reg1.Register(a1);

        var reg2 = new InteractableRegistry();
        var a2 = new StubInteractableTarget { TargetId = "board_a", InteractionPoint = new Vector3(0f, 0.5f, 1.5f) };
        var b2 = new StubInteractableTarget { TargetId = "board_b", InteractionPoint = new Vector3(0f, 0.5f, 1.5f) };
        reg2.Register(a2);
        reg2.Register(b2);

        var ctx = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0);
        var r1 = new InteractionResolver(reg1).Resolve(in ctx);
        var r2 = new InteractionResolver(reg2).Resolve(in ctx);

        Assert.AreEqual("board_a", r1.Target.TargetId);
        Assert.AreEqual("board_a", r2.Target.TargetId);
    }

    [Test]
    public void P2A2_04_EnterExitHysteresis()
    {
        var registry = new InteractableRegistry();
        var target = new StubInteractableTarget { TargetId = "stone_note", InteractionPoint = new Vector3(0f, 0.5f, 0f) };
        registry.Register(target);
        var resolver = new InteractionResolver(registry);

        // Di luar enter radius (2.30m > 2.20m) -> tidak terakuisisi
        var ctxOutsideEnter = MakeContext(new Vector3(0f, 0f, -2.30f), Vector3.forward, Vector3.forward, 1.0);
        Assert.IsFalse(resolver.Resolve(in ctxOutsideEnter).HasTarget);

        // Masuk dalam enter radius (2.10m <= 2.20m) -> terakuisisi
        var ctxInsideEnter = MakeContext(new Vector3(0f, 0f, -2.10f), Vector3.forward, Vector3.forward, 1.1);
        Assert.AreSame(target, resolver.Resolve(in ctxInsideEnter).Target);

        // Mundur ke zona hysteresis (2.45m, > 2.20m tetapi <= 2.55m) -> tetap dipertahankan
        var ctxHysteresis = MakeContext(new Vector3(0f, 0f, -2.45f), Vector3.forward, Vector3.forward, 1.2);
        Assert.AreSame(target, resolver.Resolve(in ctxHysteresis).Target);

        // Mundur melewati exit radius (2.60m > 2.55m) -> dilepas pada frame yang sama
        var ctxOutsideExit = MakeContext(new Vector3(0f, 0f, -2.60f), Vector3.forward, Vector3.forward, 1.3);
        Assert.IsFalse(resolver.Resolve(in ctxOutsideExit).HasTarget);
    }

    [Test]
    public void P2A2_05_SwitchAdvantage_And_DwellTime()
    {
        var registry = new InteractableRegistry();
        var targetA = new StubInteractableTarget { TargetId = "a_first", InteractionPoint = new Vector3(0f, 0.5f, 1.8f) };
        var targetB = new StubInteractableTarget { TargetId = "b_second", InteractionPoint = new Vector3(0f, 0.5f, 1.0f) };
        registry.Register(targetA);

        var resolver = new InteractionResolver(registry);

        // Akuisisi A pada t = 1.00s
        var ctx0 = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.00);
        Assert.AreSame(targetA, resolver.Resolve(in ctx0).Target);

        // Daftarkan B yang jauh lebih dekat (keunggulan skor > 0.12), tetapi dwell belum mencapai 0.15s (t = 1.10s)
        registry.Register(targetB);
        var ctxBeforeDwell = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.10);
        Assert.AreSame(targetA, resolver.Resolve(in ctxBeforeDwell).Target, "Must NOT switch before minimum dwell time (0.15s).");

        // Setelah dwell >= 0.15s (t = 1.20s), B memiliki keunggulan skor > 0.12 -> berpindah ke B
        var ctxAfterDwell = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.20);
        Assert.AreSame(targetB, resolver.Resolve(in ctxAfterDwell).Target, "Must switch once dwell >= 0.15s and score advantage >= 0.12.");

        // Tambahkan C yang hanya sedikit lebih dekat dari B (keunggulan skor < 0.12) setelah dwell panjang -> tetap di B
        var targetC = new StubInteractableTarget { TargetId = "c_tiny_better", InteractionPoint = new Vector3(0f, 0.5f, 0.85f) };
        registry.Register(targetC);
        var ctxSmallAdv = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 2.00);
        Assert.AreSame(targetB, resolver.Resolve(in ctxSmallAdv).Target, "Must NOT switch when score advantage < 0.12.");
    }

    [Test]
    public void P2A2_06_InvalidOrDisabledTarget_ImmediateRelease()
    {
        var registry = new InteractableRegistry();
        var target = new StubInteractableTarget { TargetId = "toggle_target", InteractionPoint = new Vector3(0f, 0.5f, 1.2f) };
        registry.Register(target);

        var resolver = new InteractionResolver(registry);
        var ctx1 = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0);
        Assert.AreSame(target, resolver.Resolve(in ctx1).Target);

        // Nonaktifkan target -> harus dilepas di frame yang sama meski waktu belum maju 0.15s
        target.IsEnabled = false;
        var ctx2 = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.01);
        Assert.IsFalse(resolver.Resolve(in ctx2).HasTarget);
        Assert.IsNull(resolver.ActiveTarget);

        // Aktifkan kembali lalu ubah CanInteract = false -> harus segera dilepas
        target.IsEnabled = true;
        Assert.AreSame(target, resolver.Resolve(in ctx2).Target);
        target.CanInteractFlag = false;
        var ctx3 = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.02);
        Assert.IsFalse(resolver.Resolve(in ctx3).HasTarget);
    }

    // =========================================================================
    // 2. LINE OF SIGHT & REGISTRY SAFETY TESTS
    // =========================================================================

    [Test]
    public void P2A2_07_LineOfSight_OcclusionRejection()
    {
        tempRoot = new GameObject("P2A2_LOS_OcclusionRoot");
        var targetObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        targetObj.name = "TargetBox";
        targetObj.transform.SetParent(tempRoot.transform);
        targetObj.transform.position = new Vector3(0f, 1.35f, 2.0f);
        targetObj.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

        var wallObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wallObj.name = "OccluderWall";
        wallObj.transform.SetParent(tempRoot.transform);
        wallObj.transform.position = new Vector3(0f, 1.35f, 1.0f);
        wallObj.transform.localScale = new Vector3(2.0f, 2.0f, 0.2f);
        Physics.SyncTransforms();

        var los = new InteractionLineOfSight();
        var registry = new InteractableRegistry();
        var target = new StubInteractableTarget
        {
            TargetId = "behind_wall",
            InteractionPoint = targetObj.transform.position,
            TargetCollider = targetObj.GetComponent<Collider>()
        };
        registry.Register(target);

        var resolver = new InteractionResolver(registry, los.HasLineOfSight);
        var ctx = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0);

        // Terhalang dinding -> ditolak
        Assert.IsFalse(resolver.Resolve(in ctx).HasTarget, "Occluded target must be rejected.");

        // Pindahkan dinding menjauh -> LOS bersih -> diterima
        wallObj.transform.position = new Vector3(10f, 1.35f, 1.0f);
        Physics.SyncTransforms();
        Assert.AreSame(target, resolver.Resolve(in ctx).Target, "Unobstructed target must pass LOS.");

        // Pasang dinding kembali saat target sedang aktif -> harus dilepas pada frame yang sama
        wallObj.transform.position = new Vector3(0f, 1.35f, 1.0f);
        Physics.SyncTransforms();
        var ctxNext = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.01);
        Assert.IsFalse(resolver.Resolve(in ctxNext).HasTarget, "Newly occluded active target must release immediately.");
    }

    [Test]
    public void P2A2_08_LineOfSight_SelfColliderHierarchyFiltering()
    {
        tempRoot = new GameObject("P2A2_LOS_SelfRoot");

        var playerRoot = new GameObject("PlayerRoot");
        playerRoot.transform.SetParent(tempRoot.transform);
        playerRoot.transform.position = Vector3.zero;

        // Child collider pemain berada tepat di depan mata pemain menuju target
        var childColObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        childColObj.name = "PlayerShoulderCollider";
        childColObj.transform.SetParent(playerRoot.transform);
        childColObj.transform.position = new Vector3(0f, 1.35f, 0.5f);
        childColObj.transform.localScale = new Vector3(0.6f, 0.6f, 0.2f);

        var targetObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        targetObj.name = "TargetBox";
        targetObj.transform.SetParent(tempRoot.transform);
        targetObj.transform.position = new Vector3(0f, 1.35f, 1.8f);
        targetObj.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        Physics.SyncTransforms();

        var los = new InteractionLineOfSight();
        var target = new StubInteractableTarget
        {
            TargetId = "target_ahead",
            InteractionPoint = targetObj.transform.position,
            TargetCollider = targetObj.GetComponent<Collider>()
        };

        var ctxWithPlayerRoot = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0, playerRoot: playerRoot.transform);
        Assert.IsTrue(los.HasLineOfSight(in ctxWithPlayerRoot, target), "Player hierarchy colliders must be ignored by LOS.");

        // Tanpa playerRoot, collider yang sama diperlakukan sebagai penghalang
        var ctxNoRoot = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0, playerRoot: null);
        Assert.IsFalse(los.HasLineOfSight(in ctxNoRoot, target), "Without playerRoot match, intervening collider must occlude.");
    }

    [Test]
    public void P2A2_09_LineOfSight_RaycastBufferSaturation_FallbackAndConservativeReject()
    {
        tempRoot = new GameObject("P2A2_LOS_SaturationRoot");
        var playerRoot = new GameObject("PlayerRoot");
        playerRoot.transform.SetParent(tempRoot.transform);
        playerRoot.transform.position = Vector3.zero;

        // Buat 9 self-collider tipis di sepanjang garis pandang agar buffer primer[8] penuh,
        // lalu letakkan dinding penghalang di belakangnya sebelum target.
        for (int i = 0; i < 9; i++)
        {
            var selfSlice = GameObject.CreatePrimitive(PrimitiveType.Cube);
            selfSlice.name = "SelfSlice_" + i;
            selfSlice.transform.SetParent(playerRoot.transform);
            selfSlice.transform.position = new Vector3(0f, 1.35f, 0.25f + i * 0.12f);
            selfSlice.transform.localScale = new Vector3(0.5f, 0.5f, 0.04f);
        }

        var wallObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wallObj.name = "WallBehindSlices";
        wallObj.transform.SetParent(tempRoot.transform);
        wallObj.transform.position = new Vector3(0f, 1.35f, 1.55f);
        wallObj.transform.localScale = new Vector3(1.0f, 1.0f, 0.08f);

        var targetObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        targetObj.name = "TargetBehindWall";
        targetObj.transform.SetParent(tempRoot.transform);
        targetObj.transform.position = new Vector3(0f, 1.35f, 2.0f);
        targetObj.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        Physics.SyncTransforms();

        var target = new StubInteractableTarget
        {
            TargetId = "saturated_target",
            InteractionPoint = targetObj.transform.position,
            TargetCollider = targetObj.GetComponent<Collider>()
        };
        var ctx = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0, playerRoot: playerRoot.transform);

        // 1. Default LOS (primary=8, fallback=32): harus berpindah ke fallback dan mendeteksi dinding penghalang -> ditolak!
        var losWithFallback = new InteractionLineOfSight(primaryCapacity: 8, fallbackCapacity: 32);
        Assert.IsFalse(losWithFallback.HasLineOfSight(in ctx, target), "Fallback buffer must catch wall behind 9 self-colliders.");
        Assert.IsTrue(losWithFallback.LastQueryUsedFallback, "Saturated primary buffer must trigger fallback buffer.");
        Assert.IsFalse(losWithFallback.LastQueryRejectedBySaturation);

        // 2. Jika dinding disingkirkan, fallback masih meloloskan LOS bersih meski buffer primer[8] penuh oleh self-collider.
        wallObj.transform.position = new Vector3(10f, 1.35f, 1.55f);
        Physics.SyncTransforms();
        Assert.IsTrue(losWithFallback.HasLineOfSight(in ctx, target), "Unobstructed target must pass via fallback buffer.");
        Assert.IsTrue(losWithFallback.LastQueryUsedFallback);

        // 3. Jika buffer cadangan juga penuh (atau tanpa fallback), HARUS menolak secara konservatif — tidak boleh dianggap LOS bersih!
        var losSmallFallback = new InteractionLineOfSight(primaryCapacity: 4, fallbackCapacity: 8);
        Assert.IsFalse(losSmallFallback.HasLineOfSight(in ctx, target), "Saturated fallback buffer must conservatively reject LOS.");
        Assert.IsTrue(losSmallFallback.LastQueryRejectedBySaturation);
    }

    [Test]
    public void P2A2_10_Registry_DuplicatePrevention_AndDestroyedSafety()
    {
        var registry = new InteractableRegistry(capacity: 4);
        var t1 = new StubInteractableTarget { TargetId = "dup_id" };
        var t1SameId = new StubInteractableTarget { TargetId = "dup_id" };

        Assert.IsTrue(registry.Register(t1));
        Assert.IsFalse(registry.Register(t1), "Same reference duplicate must be rejected.");
        Assert.IsFalse(registry.Register(t1SameId), "Same TargetId duplicate must be rejected.");
        Assert.AreEqual(1, registry.Count);

        // Target MonoBehaviour yang dihancurkan tidak boleh memicu exception pada resolver maupun registry
        tempRoot = new GameObject("P2A2_DestroyableHost");
        var monoTarget = tempRoot.AddComponent<DestroyableMonoTarget>();
        Assert.IsTrue(registry.Register(monoTarget));
        Assert.AreEqual(2, registry.Count);

        UnityEngine.Object.DestroyImmediate(tempRoot);
        tempRoot = null;

        var resolver = new InteractionResolver(registry);
        var ctx = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0);
        Assert.DoesNotThrow(() => resolver.Resolve(in ctx));
        Assert.AreEqual(1, registry.PruneDestroyed());
        Assert.AreEqual(1, registry.Count);
    }

    // =========================================================================
    // 3. GAMEPLAY HOOK, WALKING, AIRBORNE, RESPAWN, EDGE PRESS & COOLDOWN
    // =========================================================================

    [UnityTest]
    public IEnumerator P2A2_11_InteractionAllowedWhileWalking_Grounded()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();

        var registry = new InteractableRegistry();
        var target = new StubInteractableTarget
        {
            TargetId = "walk_target",
            InteractionPoint = p1.Player.transform.position + new Vector3(0f, 0.5f, 1.5f)
        };
        registry.Register(target);
        var resolver = new InteractionResolver(registry);

        double simTime = 1.0;
        p1.OnPostGroundEvaluated += (in PlayerInputFrame input, float dt) =>
        {
            simTime += dt;
            var ctx = new InteractionContext(
                p1.Player.transform.position,
                p1.BodyVisual != null ? p1.BodyVisual.forward : Vector3.forward,
                Camera.main != null ? Camera.main.transform.forward : Vector3.forward,
                p1.IsGrounded,
                simTime,
                p1.Player.transform);
            resolver.Resolve(in ctx);
            resolver.TryExecuteActive(in ctx, input.InteractPressed);
        };

        // Berjalan maju (W) sambil grounded, lalu tekan [E]
        Press(keyboard.wKey);
        for (int i = 0; i < 6; i++) yield return null;
        Assert.IsTrue(p1.IsGrounded);
        Assert.Greater(p1.HorizontalSpeed, 0.2f, "Player must be walking/jogging.");

        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        Release(keyboard.wKey);
        yield return null;

        Assert.AreEqual(1, target.ExecuteCount, "Interaction must succeed while walking/jogging on ground.");
    }

    [UnityTest]
    public IEnumerator P2A2_12_AirborneRejection_ReleasesTargetAndBlocksExecute()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();

        var registry = new InteractableRegistry();
        var target = new StubInteractableTarget
        {
            TargetId = "air_target",
            InteractionPoint = p1.Player.transform.position + new Vector3(0f, 0.5f, 1.4f)
        };
        registry.Register(target);
        var resolver = new InteractionResolver(registry);

        double simTime = 1.0;
        p1.OnPostGroundEvaluated += (in PlayerInputFrame input, float dt) =>
        {
            simTime += dt;
            var ctx = new InteractionContext(
                p1.Player.transform.position,
                Vector3.forward,
                Vector3.forward,
                p1.IsGrounded,
                simTime,
                p1.Player.transform);
            InteractionResolution res = resolver.Resolve(in ctx);
            p1.SetContextualPrompt(res.HasTarget, res.VerbLabel, res.TargetLabel);
            resolver.TryExecuteActive(in ctx, input.InteractPressed);
        };

        yield return null;
        Assert.IsTrue(resolver.HasActiveTarget);

        // Lompat ke udara lalu tekan [E] di udara -> target dilepas dan eksekusi ditolak
        Press(keyboard.spaceKey);
        yield return null;
        Release(keyboard.spaceKey);

        Assert.IsFalse(p1.IsGrounded, "Player should be airborne.");
        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);

        Assert.AreEqual(0, target.ExecuteCount, "Airborne interaction must be rejected.");
        Assert.IsFalse(resolver.HasActiveTarget, "Active target must be cleared while airborne.");
        Assert.IsFalse(p1.PlayerHUD.IsContextualPromptVisible);
    }

    [UnityTest]
    public IEnumerator P2A2_13_RespawnRejection_AndCleanup()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();

        var registry = new InteractableRegistry();
        var target = new StubInteractableTarget
        {
            TargetId = "respawn_target",
            InteractionPoint = p1.Player.transform.position + new Vector3(0f, 0.5f, 1.2f)
        };
        registry.Register(target);
        var resolver = new InteractionResolver(registry);

        bool postGroundFiredOnFallTick = false;
        int respawnEvents = 0;
        p1.OnRespawned += () =>
        {
            respawnEvents++;
            resolver.ClearActiveTarget();
        };
        p1.OnPostGroundEvaluated += (in PlayerInputFrame input, float dt) =>
        {
            if (p1.RiverFalls > 0 && respawnEvents == 0)
                postGroundFiredOnFallTick = true;
        };

        // Pastikan context respawning/falling selalu ditolak di resolver
        var ctxRespawn = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0, grounded: true, respawning: true);
        Assert.IsFalse(resolver.Resolve(in ctxRespawn).HasTarget);
        var ctxFalling = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.1, grounded: true, falling: true);
        Assert.IsFalse(resolver.Resolve(in ctxFalling).HasTarget);

        // Aktifkan prompt terlebih dahulu, lalu jatuhkan pemain ke sungai agar respawn memicu cleanup prompt
        p1.SetContextualPrompt(true, "Periksa", "Papan");
        Assert.IsTrue(p1.PlayerHUD.IsContextualPromptVisible);
        Assert.IsTrue(p1.TouchReader.IsInteractButtonVisible);

        Teleport(p1, new Vector3(0f, -0.8f, -1.5f));
        for (int i = 0; i < 15 && respawnEvents == 0; i++)
            yield return null;

        Assert.GreaterOrEqual(respawnEvents, 1, "River fall must trigger OnRespawned.");
        Assert.IsFalse(postGroundFiredOnFallTick, "OnPostGroundEvaluated must NOT fire on fall/respawn tick.");
        Assert.IsFalse(p1.PlayerHUD.IsContextualPromptVisible, "Prompt must be cleared on respawn.");
        Assert.IsFalse(p1.MobileUI.IsInteractPromptVisible, "Mobile interact button must be hidden on respawn.");
        Assert.IsFalse(p1.TouchReader.IsInteractButtonVisible, "Touch interact hit-test must be disabled on respawn.");
    }

    [UnityTest]
    public IEnumerator P2A2_14_KeyboardEdgePress_And_Cooldown()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();

        var registry = new InteractableRegistry();
        var target = new StubInteractableTarget { TargetId = "edge_target", InteractionPoint = new Vector3(0f, 0.5f, 1.2f) };
        registry.Register(target);
        var resolver = new InteractionResolver(registry);

        // 1. Verifikasi edge press pada PlayerInputReader: tahan E selama 3 frame -> hanya frame pertama true
        Press(keyboard.eKey);
        InputSystem.Update();
        PlayerInputFrame f1 = p1.InputReader.ReadFrame();
        yield return null;
        PlayerInputFrame f2 = p1.InputReader.ReadFrame();
        yield return null;
        PlayerInputFrame f3 = p1.InputReader.ReadFrame();
        Release(keyboard.eKey);
        yield return null;

        Assert.IsTrue(f1.InteractPressed, "First frame of E press must trigger InteractPressed.");
        Assert.IsFalse(f2.InteractPressed, "Holding E must NOT retrigger InteractPressed.");
        Assert.IsFalse(f3.InteractPressed, "Holding E must NOT retrigger InteractPressed.");

        // 2. Verifikasi cooldown 0.35s pada InteractionResolver dengan waktu terinjeksi
        var ctxT0 = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 10.00);
        resolver.Resolve(in ctxT0);
        Assert.IsTrue(resolver.TryExecuteActive(in ctxT0, true));
        Assert.AreEqual(1, target.ExecuteCount);

        var ctxTooSoon = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 10.20);
        Assert.IsFalse(resolver.TryExecuteActive(in ctxTooSoon, true), "Must reject within 0.35s cooldown.");
        Assert.AreEqual(1, target.ExecuteCount);

        var ctxAfterCooldown = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 10.36);
        Assert.IsTrue(resolver.TryExecuteActive(in ctxAfterCooldown, true), "Must succeed after 0.35s cooldown.");
        Assert.AreEqual(2, target.ExecuteCount);
    }

    // =========================================================================
    // 4. MOBILE MULTITOUCH, OWNERSHIP, FOCUS/PAUSE & BACKWARD COMPATIBILITY
    // =========================================================================

    [UnityTest]
    public IEnumerator P2A2_15_MobileMultitouch_SimultaneousJoystickOrbitAndInteract()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        p1.ApplyMobileControlMode(JoystickMode.Floating);
        yield return null;

        // Pastikan jarak pusat tombol Interact ke Jump >= 170 UI px (diskalakan ke layar aktual)
        float scale = MobileControlSettings.ComputeCanvasScale(Screen.width, Screen.height, 0.5f);
        float centerDistUiPx = Vector2.Distance(p1.TouchReader.JumpButtonCenterScreen, p1.TouchReader.InteractButtonCenterScreen) / Mathf.Max(0.0001f, scale);
        Assert.GreaterOrEqual(centerDistUiPx, 169.5f, "Interact and Jump button centers must be at least 170 UI px apart.");

        // Saat tombol tersembunyi, sentuhan pada area tombol Interact harus tetap menjadi CameraOrbit
        Vector2 interactCenter = p1.TouchReader.InteractButtonCenterScreen;
        p1.SetContextualPrompt(false, string.Empty, string.Empty);
        BeginTouch(9, interactCenter, queueEventOnly: true, screen: touchscreen);
        yield return null;
        Assert.AreEqual(TouchRole.CameraOrbit, p1.TouchReader.GetRole(9), "Hidden interact button must NOT intercept CameraOrbit.");
        EndTouch(9, interactCenter, queueEventOnly: true, screen: touchscreen);
        yield return null;

        // Aktifkan tombol Interact lalu jalankan joystick (finger 1) + orbit kamera (finger 2) + interact (finger 3) bersamaan!
        p1.SetContextualPrompt(true, "Periksa", "Perahu");
        int interactTriggers = 0;
        p1.OnPostGroundEvaluated += (in PlayerInputFrame input, float dt) =>
        {
            if (input.InteractPressed) interactTriggers++;
        };

        Vector2 joyOrigin = new Vector2(Screen.width * 0.22f, Screen.height * 0.35f);
        Vector2 camOrigin = new Vector2(Screen.width * 0.62f, Screen.height * 0.68f);
        float yawBefore = p1.Yaw;

        BeginTouch(1, joyOrigin, queueEventOnly: true, screen: touchscreen);
        BeginTouch(2, camOrigin, queueEventOnly: true, screen: touchscreen);
        yield return null;

        MoveTouch(1, joyOrigin + new Vector2(0f, p1.TouchReader.JoystickMaxDisplacementPx), joyOrigin, queueEventOnly: true, screen: touchscreen);
        MoveTouch(2, camOrigin + new Vector2(90f, 0f), camOrigin, queueEventOnly: true, screen: touchscreen);
        BeginTouch(3, interactCenter, queueEventOnly: true, screen: touchscreen);
        yield return null;

        Assert.AreEqual(TouchRole.Movement, p1.TouchReader.GetRole(1));
        Assert.AreEqual(TouchRole.CameraOrbit, p1.TouchReader.GetRole(2));
        Assert.AreEqual(TouchRole.Interact, p1.TouchReader.GetRole(3));
        Assert.AreEqual(1, interactTriggers, "Interact must trigger once on TouchPhase.Began.");

        // Tahan jari 3 beberapa frame -> tidak boleh retrigger
        MoveTouch(3, interactCenter + new Vector2(4f, 4f), interactCenter, queueEventOnly: true, screen: touchscreen);
        yield return null;
        Assert.AreEqual(1, interactTriggers, "Holding Interact finger must NOT retrigger.");
        Assert.Greater(Mathf.Abs(p1.Yaw - yawBefore), 3f, "Camera orbit must still work simultaneously.");
        Assert.Greater(p1.Stick.magnitude, 0.5f, "Joystick must still work simultaneously.");

        EndTouch(3, interactCenter, queueEventOnly: true, screen: touchscreen);
        EndTouch(2, camOrigin, queueEventOnly: true, screen: touchscreen);
        EndTouch(1, joyOrigin, queueEventOnly: true, screen: touchscreen);
        yield return null;
        Assert.AreEqual(0, p1.TouchReader.ActiveOwnedCount);
    }

    [UnityTest]
    public IEnumerator P2A2_16_TargetLostWhileHoldingInteract_NoOrbitHijack()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        p1.ApplyMobileControlMode(JoystickMode.Floating);
        yield return null;

        Vector2 interactCenter = p1.TouchReader.InteractButtonCenterScreen;
        p1.SetContextualPrompt(true, "Periksa", "Papan");

        BeginTouch(4, interactCenter, queueEventOnly: true, screen: touchscreen);
        yield return null;
        Assert.AreEqual(TouchRole.Interact, p1.TouchReader.GetRole(4));
        Assert.AreEqual(4, p1.InteractTouchId);

        // Target hilang saat jari masih menempel -> tombol disembunyikan
        p1.SetContextualPrompt(false, string.Empty, string.Empty);
        float yawBeforeDrag = p1.Yaw;

        // Jari yang sama digeser jauh di sisi kanan layar -> TIDAK boleh berubah menjadi CameraOrbit!
        MoveTouch(4, interactCenter + new Vector2(-120f, 80f), interactCenter, queueEventOnly: true, screen: touchscreen);
        yield return null;
        MoveTouch(4, interactCenter + new Vector2(-200f, 110f), interactCenter + new Vector2(-120f, 80f), queueEventOnly: true, screen: touchscreen);
        yield return null;

        Assert.AreEqual(TouchRole.Interact, p1.TouchReader.GetRole(4), "Held Interact finger must keep Interact ownership until Ended/Canceled.");
        Assert.AreEqual(-1, p1.RightTouchId, "Held Interact finger must NOT hijack CameraOrbit.");
        Assert.AreEqual(yawBeforeDrag, p1.Yaw, 0.01f, "Camera yaw must NOT move from orphaned Interact drag.");

        EndTouch(4, interactCenter + new Vector2(-200f, 110f), queueEventOnly: true, screen: touchscreen);
        yield return null;
        Assert.AreEqual(-1, p1.InteractTouchId);
        Assert.AreEqual(0, p1.TouchReader.ActiveOwnedCount);
    }

    [UnityTest]
    public IEnumerator P2A2_17_FocusLoss_And_PauseCleanup()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();

        int focusFalseCount = 0;
        int pauseTrueCount = 0;
        p1.OnFocusChanged += focused => { if (!focused) focusFalseCount++; };
        p1.OnPauseChanged += paused => { if (paused) pauseTrueCount++; };

        // 1. Focus loss
        p1.SetContextualPrompt(true, "Periksa", "Perahu");
        Assert.IsTrue(p1.PlayerHUD.IsContextualPromptVisible);
        Assert.IsTrue(p1.TouchReader.IsInteractButtonVisible);

        FocusMethod.Invoke(p1, new object[] { false });
        yield return null;
        Assert.AreEqual(1, focusFalseCount);
        Assert.IsFalse(p1.PlayerHUD.IsContextualPromptVisible);
        Assert.IsFalse(p1.MobileUI.IsInteractPromptVisible);
        Assert.IsFalse(p1.TouchReader.IsInteractButtonVisible);

        // 2. Pause
        p1.SetContextualPrompt(true, "Periksa", "Papan");
        Assert.IsTrue(p1.PlayerHUD.IsContextualPromptVisible);

        PauseMethod.Invoke(p1, new object[] { true });
        yield return null;
        Assert.AreEqual(1, pauseTrueCount);
        Assert.IsFalse(p1.PlayerHUD.IsContextualPromptVisible);
        Assert.IsFalse(p1.MobileUI.IsInteractPromptVisible);
        Assert.IsFalse(p1.TouchReader.IsInteractButtonVisible);
    }

    [Test]
    public void P2A2_18_BackwardCompatibility_PlayerInputFrame_And_TouchReadOverload()
    {
        // Pemanggil lama 3 argumen & 8 argumen harus tetap valid dengan InteractPressed == false
        var frame3 = new PlayerInputFrame(Vector2.up, Vector2.zero, false);
        Assert.IsFalse(frame3.InteractPressed);

        var frame8 = new PlayerInputFrame(Vector2.up, Vector2.right, true, true, false, false, 0f, 0.5f);
        Assert.IsFalse(frame8.InteractPressed);
        Assert.IsTrue(frame8.JumpPressed);
        Assert.AreEqual(0.5f, frame8.ZoomDelta, 0.0001f);

        var frame9 = new PlayerInputFrame(Vector2.zero, Vector2.zero, false, interactPressed: true);
        Assert.IsTrue(frame9.InteractPressed);

        // Overload lama TouchInputReader.Read (5 argumen) harus tetap kompilasi & berjalan tanpa error
        var touch = new TouchInputReader();
        touch.SetSettings(new MobileControlSettings());
        touch.Enable();
        try
        {
            Vector2 look = Vector2.zero;
            bool jump = false;
            float zoom = 0f;
            Assert.DoesNotThrow(() => touch.Read(ref look, ref jump, ref zoom, 110f, 0.012f));
        }
        finally
        {
            touch.Disable();
        }
    }

    [UnityTest]
    public IEnumerator P2A2_19_PromptVisibility_DesktopAndMobile_CachedLabels_IdleCoverage()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();

        // Default: tersembunyi (alpha == 0) dan cakupan HUD mobile idle tetap <= 15%
        Assert.IsFalse(p1.PlayerHUD.IsContextualPromptVisible);
        Assert.AreEqual(0f, p1.PlayerHUD.ContextualPromptAlpha, 0.001f);
        Assert.IsFalse(p1.MobileUI.IsInteractPromptVisible);
        Assert.AreEqual(0f, p1.MobileUI.InteractButtonAlpha, 0.001f);
        Assert.LessOrEqual(MobileControlsUI.ComputeIdleScreenCoveragePercent(1920f, 1080f, p1.MobileSettings), 15f);

        // Tampilkan prompt tanpa label -> Desktop "[E] Periksa", Mobile "Periksa"
        p1.SetContextualPrompt(true, "Periksa", string.Empty);
        yield return null;
        Assert.IsTrue(p1.PlayerHUD.IsContextualPromptVisible);
        Assert.AreEqual("[E] Periksa", p1.PlayerHUD.CurrentContextualPromptText);
        Assert.Greater(p1.PlayerHUD.ContextualPromptAlpha, 0.9f);
        Assert.IsTrue(p1.MobileUI.IsInteractPromptVisible);
        Assert.AreEqual("Periksa", p1.MobileUI.CurrentInteractVerb);
        Assert.Greater(p1.MobileUI.InteractButtonAlpha, 0.5f);

        // Tampilkan prompt dengan label -> Desktop "[E] Periksa Perahu"
        p1.SetContextualPrompt(true, "Periksa", "Perahu");
        yield return null;
        Assert.AreEqual("[E] Periksa Perahu", p1.PlayerHUD.CurrentContextualPromptText);

        // Sembunyikan kembali -> alpha kembali 0
        p1.SetContextualPrompt(false, string.Empty, string.Empty);
        yield return null;
        Assert.AreEqual(0f, p1.PlayerHUD.ContextualPromptAlpha, 0.001f);
        Assert.AreEqual(0f, p1.MobileUI.InteractButtonAlpha, 0.001f);
    }

    // =========================================================================
    // 5. ZERO-ALLOCATION AUDIT AFTER WARMUP (FOLLOWING P2A1_11)
    // =========================================================================

    [UnityTest]
    public IEnumerator P2A2_20_ZeroAllocationAudit_AfterWarmup()
    {
        yield return SpawnP1();
        var p1 = p1Obj.GetComponent<HuluLarenP1>();

        var registry = new InteractableRegistry();
        var tA = new StubInteractableTarget { TargetId = "alloc_a", InteractionPoint = new Vector3(0f, 0.5f, 1.4f), VerbLabel = "Periksa", TargetLabel = "Papan" };
        var tB = new StubInteractableTarget { TargetId = "alloc_b", InteractionPoint = new Vector3(0.4f, 0.5f, 1.9f), VerbLabel = "Periksa", TargetLabel = "Perahu" };
        registry.Register(tA);
        registry.Register(tB);

        var los = new InteractionLineOfSight();
        var resolver = new InteractionResolver(registry, los.HasLineOfSight);

        bool threadAllocSupported = TryMeasureThreadAllocatedBytes(out _);
        const int warmupSteps = 60;
        const int steadySteps = 300;

        long resolverBytes = -1;
        long hudBytes = -1;
        long inputBytes = -1;

        var steadyCtx = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0, playerRoot: p1.Player.transform);

        if (threadAllocSupported)
        {
            // 1. InteractionResolver + InteractionLineOfSight isolated
            for (int i = 0; i < warmupSteps; i++)
            {
                var c = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0 + i * 0.016, playerRoot: p1.Player.transform);
                resolver.Resolve(in c);
            }
            long b0 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steadySteps; i++)
            {
                var c = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 5.0 + i * 0.016, playerRoot: p1.Player.transform);
                resolver.Resolve(in c);
            }
            resolverBytes = GC.GetAllocatedBytesForCurrentThread() - b0;

            // 2. Contextual HUD steady-state cached update
            for (int i = 0; i < warmupSteps; i++)
                p1.SetContextualPrompt(true, "Periksa", "Papan");
            long b1 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steadySteps; i++)
                p1.SetContextualPrompt(true, "Periksa", "Papan");
            hudBytes = GC.GetAllocatedBytesForCurrentThread() - b1;

            // 3. PlayerInputReader.ReadFrame() with interact polling
            for (int i = 0; i < warmupSteps; i++)
                p1.InputReader.ReadFrame();
            long b2 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steadySteps; i++)
                p1.InputReader.ReadFrame();
            inputBytes = GC.GetAllocatedBytesForCurrentThread() - b2;
        }
        else
        {
            resolver.Resolve(in steadyCtx);
        }

        Debug.Log(
            $"[RAVELDIS_P2A2_ALLOC_AUDIT] warmup={warmupSteps} steady={steadySteps} threadAllocSupported={threadAllocSupported} | " +
            $"resolver+los={resolverBytes}B | contextualHud={hudBytes}B | inputRead={inputBytes}B");

        if (threadAllocSupported)
        {
            Assert.AreEqual(0L, resolverBytes, $"InteractionResolver+LOS allocated {resolverBytes}B over {steadySteps} steady ticks.");
            Assert.AreEqual(0L, hudBytes, $"Contextual HUD allocated {hudBytes}B over {steadySteps} unchanged prompt updates.");
            Assert.AreEqual(0L, inputBytes, $"PlayerInputReader.ReadFrame allocated {inputBytes}B over {steadySteps} steady ticks.");
        }
    }

    // =========================================================================
    // 6. STAGE B MANDATORY CORRECTIONS, EDGE CASES & ISOLATED 600-FRAME PROFILING
    // =========================================================================

    [Test]
    public void P2A2_21_StaleTarget_And_WrongTargetActivation_Rejected()
    {
        var registry = new InteractableRegistry();
        var targetA = new StubInteractableTarget { TargetId = "target_a", InteractionPoint = new Vector3(0f, 0.5f, 1.5f) };
        var targetB = new StubInteractableTarget { TargetId = "target_b", InteractionPoint = new Vector3(0f, 0.5f, 1.0f) };
        registry.Register(targetA);

        var resolver = new InteractionResolver(registry);
        var ctx0 = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.00);

        // 1. Target belum pernah ditampilkan di frame sebelumnya (lastDisplayedTargetId == null) -> HARUS ditolak
        string lastDisplayed = null;
        InteractionResolution res0 = resolver.Resolve(in ctx0);
        Assert.AreSame(targetA, res0.Target);
        Assert.IsFalse(resolver.TryExecuteActive(in ctx0, interactPressed: true, expectedTargetId: lastDisplayed),
            "Never-displayed target must NOT execute on its first appearance frame.");
        Assert.AreEqual(0, targetA.ExecuteCount);
        lastDisplayed = res0.Target.TargetId;

        // 2. Target berubah pada frame terbaru (B muncul dengan keunggulan skor setelah dwell) -> input yang dimaksudkan untuk A HARUS ditolak!
        registry.Register(targetB);
        var ctxSwitch = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.30);
        InteractionResolution resSwitch = resolver.Resolve(in ctxSwitch);
        Assert.AreSame(targetB, resSwitch.Target);
        Assert.IsFalse(resolver.TryExecuteActive(in ctxSwitch, interactPressed: true, expectedTargetId: lastDisplayed),
            "Wrong-target activation must be rejected when active target switched from A to B.");
        Assert.AreEqual(0, targetA.ExecuteCount);
        Assert.AreEqual(0, targetB.ExecuteCount);
        lastDisplayed = resSwitch.Target.TargetId;

        // 3. Target B kini konsisten ditampilkan di frame sebelumnya -> eksekusi harus berhasil!
        var ctxValid = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.32);
        InteractionResolution resValid = resolver.Resolve(in ctxValid);
        Assert.AreSame(targetB, resValid.Target);
        Assert.IsTrue(resolver.TryExecuteActive(in ctxValid, interactPressed: true, expectedTargetId: lastDisplayed),
            "Identical previously-displayed target must execute cleanly.");
        Assert.AreEqual(1, targetB.ExecuteCount);

        // 4. Target hilang/nonaktif sebelum eksekusi -> ditolak & target dibersihkan
        targetB.IsEnabled = false;
        var ctxGone = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 2.00);
        Assert.IsFalse(resolver.TryExecuteActive(in ctxGone, interactPressed: true, expectedTargetId: lastDisplayed),
            "Disabled/missing target must be rejected.");
        Assert.AreEqual(1, targetB.ExecuteCount);
    }

    [Test]
    public void P2A2_22_MultiColliderSiblingTargetRoot_And_ContainerRejection()
    {
        tempRoot = new GameObject("ENV_Laren_RuralProps");

        // Prop 1: Gerobak dengan dua sibling collider di bawah TargetRoot khusus prop
        var cartRoot = new GameObject("WoodenCartProp");
        cartRoot.transform.SetParent(tempRoot.transform);
        cartRoot.transform.position = new Vector3(0f, 0.5f, 1.8f);

        var primaryColObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        primaryColObj.name = "CartBody";
        primaryColObj.transform.SetParent(cartRoot.transform);
        primaryColObj.transform.localPosition = Vector3.zero;
        primaryColObj.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

        var siblingColObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        siblingColObj.name = "CartWheelGuard";
        siblingColObj.transform.SetParent(cartRoot.transform);
        siblingColObj.transform.localPosition = new Vector3(0f, 0.85f, -0.5f); // Berada tepat di antara mata pemain & InteractionPoint
        siblingColObj.transform.localScale = new Vector3(0.8f, 0.8f, 0.15f);

        // Prop 2 (terpisah, bukan milik cartRoot, berada di container lingkungan yang sama)
        var unrelatedWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        unrelatedWall.name = "UnrelatedCrate";
        unrelatedWall.transform.SetParent(tempRoot.transform);
        unrelatedWall.transform.position = new Vector3(10f, 1.35f, 1.0f);
        unrelatedWall.transform.localScale = new Vector3(1.5f, 1.5f, 0.2f);
        Physics.SyncTransforms();

        var los = new InteractionLineOfSight(
            primaryCapacity: InteractionLineOfSight.InitialBufferCapacity,
            fallbackCapacity: InteractionLineOfSight.FallbackBufferCapacity,
            layerMask: Physics.DefaultRaycastLayers,
            eyeHeight: InteractionLineOfSight.DefaultEyeHeight);

        var targetWithPropRoot = new StubInteractableTarget
        {
            TargetId = "cart_prop",
            InteractionPoint = new Vector3(0f, 1.35f, 1.8f),
            TargetCollider = primaryColObj.GetComponent<Collider>(),
            TargetRoot = cartRoot.transform
        };

        var ctx = MakeContext(Vector3.zero, Vector3.forward, Vector3.forward, 1.0);
        Assert.IsTrue(los.HasLineOfSight(in ctx, targetWithPropRoot),
            "Sibling collider under prop-specific TargetRoot must pass LOS.");

        // Pindahkan dinding tak terkait di bawah ENV_Laren_RuralProps ke depan target
        unrelatedWall.transform.position = new Vector3(0f, 1.35f, 0.8f);
        Physics.SyncTransforms();
        Assert.IsFalse(los.HasLineOfSight(in ctx, targetWithPropRoot),
            "Unrelated collider outside prop TargetRoot must still occlude.");

        // Jika TargetRoot secara keliru diisi container lingkungan (ENV_Laren_RuralProps), LOS WAJIB menolaknya!
        Assert.IsTrue(InteractionLineOfSight.IsEnvironmentContainerRoot(tempRoot.transform),
            "ENV_Laren_RuralProps must be classified as an environment container root.");
        var targetWithContainerRoot = new StubInteractableTarget
        {
            TargetId = "cart_bad_root",
            InteractionPoint = new Vector3(0f, 1.35f, 1.8f),
            TargetCollider = primaryColObj.GetComponent<Collider>(),
            TargetRoot = tempRoot.transform
        };
        Assert.IsFalse(los.HasLineOfSight(in ctx, targetWithContainerRoot),
            "Environment container TargetRoot must NEVER be accepted as a valid prop root.");
    }

    [UnityTest]
    public IEnumerator P2A2_23_SimultaneousJumpAndInteract_JumpTakesPriority()
    {
        yield return SpawnP1WithCoordinator(spawnDefaultTargets: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        var target = new StubInteractableTarget
        {
            TargetId = "jump_priority_target",
            InteractionPoint = p1.Player.transform.position + new Vector3(0f, 0.85f, 1.3f)
        };
        coord.InteractionRegistry.Register(target);

        // Frame 1-2: tampilkan target agar lastDisplayedTargetId terisi
        yield return null;
        yield return null;
        Assert.AreEqual(target.TargetId, coord.LastDisplayedTargetId, "Target must be displayed prior to input.");

        // Tekan Space (Jump) dan E (Interact) pada frame yang SAMA -> Jump HARUS menang!
        int jumpsBefore = p1.TotalJumps;
        Press(keyboard.spaceKey);
        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.spaceKey);
        Release(keyboard.eKey);
        yield return null;

        Assert.Greater(p1.TotalJumps, jumpsBefore, "Jump must execute when Space and E are pressed simultaneously.");
        Assert.AreEqual(0, target.ExecuteCount, "Interact must be rejected when Jump is pressed on the same frame.");
    }

    [UnityTest]
    public IEnumerator P2A2_24_CooldownBypassAttempts_Rejected()
    {
        yield return SpawnP1WithCoordinator(spawnDefaultTargets: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        var target = new StubInteractableTarget
        {
            TargetId = "cooldown_target",
            InteractionPoint = p1.Player.transform.position + new Vector3(0f, 0.85f, 1.2f)
        };
        coord.InteractionRegistry.Register(target);
        yield return null;
        yield return null;
        Assert.AreEqual(target.TargetId, coord.LastDisplayedTargetId);

        // Eksekusi pertama harus berhasil
        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        yield return null;
        Assert.AreEqual(1, target.ExecuteCount);

        // Percobaan spam 5x dalam < 0.20s (termasuk ClearActiveTarget manual tidak boleh mereset cooldown!)
        for (int attempt = 0; attempt < 5; attempt++)
        {
            Press(keyboard.eKey);
            yield return null;
            Release(keyboard.eKey);
        }
        Assert.AreEqual(1, target.ExecuteCount, "Rapid presses within 0.35s cooldown must NOT bypass cooldown.");

        // Setelah >= 0.35s berlalu, eksekusi berikutnya baru diizinkan
        coord.SetInteractionTimeForTest(coord.InteractionClock + 0.40);
        yield return null; // pastikan lastDisplayedTargetId terisi
        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        Assert.AreEqual(2, target.ExecuteCount, "Execution must succeed after global 0.35s cooldown elapses.");
    }

    [UnityTest]
    public IEnumerator P2A2_25_RiverSweepNearTarget_ClearsPromptAndPreventsExecute()
    {
        yield return SpawnP1WithCoordinator(spawnDefaultTargets: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Rekam posisi aman di tepi selatan
        coord.SetCycleTime(2.0);
        Teleport(p1, new Vector3(0f, 0.08f, -7.6f));
        yield return null;
        yield return null;

        // Tempatkan target tepat di depan Batu Selatan (0, 0, -3), lalu pindahkan pemain ke Batu Selatan saat Telegraph akhir
        var stoneTarget = new StubInteractableTarget
        {
            TargetId = "near_stone_target",
            InteractionPoint = new Vector3(0f, 0.85f, -1.8f)
        };
        coord.InteractionRegistry.Register(stoneTarget);

        coord.SetCycleTime(7.90);
        Teleport(p1, new Vector3(0f, 0.14f, -3.0f));
        yield return null;
        yield return null;
        Assert.AreEqual(stoneTarget.TargetId, coord.LastDisplayedTargetId);
        Assert.IsTrue(p1.PlayerHUD.IsContextualPromptVisible);

        // Sungai naik ke High (8.3s) pada tick yang sama dengan penekanan [E] -> tersapu sungai, prompt bersih, target tidak dieksekusi!
        int fallsBefore = p1.RiverFalls;
        coord.SetCycleTime(8.30);
        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);

        Assert.Greater(p1.RiverFalls, fallsBefore, "Standing on South Stone during High must trigger river sweep.");
        Assert.AreEqual(0, stoneTarget.ExecuteCount, "River sweep tick must NOT execute contextual interaction.");
        Assert.IsNull(coord.LastDisplayedTargetId, "LastDisplayedTargetId must be cleared on river sweep respawn.");
        Assert.IsFalse(p1.PlayerHUD.IsContextualPromptVisible, "Contextual prompt must be hidden on river sweep respawn.");
    }

    [UnityTest]
    public IEnumerator P2A2_26_MultitouchCancellation_And_FocusLossDuringInteract()
    {
        yield return SpawnP1WithCoordinator(spawnDefaultTargets: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();
        p1.ApplyMobileControlMode(JoystickMode.Floating);

        var target = new StubInteractableTarget
        {
            TargetId = "cancel_focus_target",
            InteractionPoint = p1.Player.transform.position + new Vector3(0f, 0.85f, 1.3f)
        };
        coord.InteractionRegistry.Register(target);
        yield return null;
        yield return null;
        Assert.AreEqual(target.TargetId, coord.LastDisplayedTargetId);

        // 1. Multitouch cancellation pada jari Interact sementara Joystick (1) & Orbit (2) tetap aktif
        Vector2 joyOrigin = new Vector2(Screen.width * 0.22f, Screen.height * 0.35f);
        Vector2 camOrigin = new Vector2(Screen.width * 0.62f, Screen.height * 0.68f);
        Vector2 interactCenter = p1.TouchReader.InteractButtonCenterScreen;

        BeginTouch(1, joyOrigin, queueEventOnly: true, screen: touchscreen);
        BeginTouch(2, camOrigin, queueEventOnly: true, screen: touchscreen);
        BeginTouch(3, interactCenter, queueEventOnly: true, screen: touchscreen);
        yield return null;
        Assert.AreEqual(1, target.ExecuteCount);
        Assert.AreEqual(TouchRole.Interact, p1.TouchReader.GetRole(3));

        CancelTouch(3, interactCenter, queueEventOnly: true, screen: touchscreen);
        yield return null;
        Assert.AreEqual(-1, p1.InteractTouchId, "Canceled Interact touch must release InteractTouchId cleanly.");
        Assert.AreEqual(TouchRole.Movement, p1.TouchReader.GetRole(1), "Movement touch must remain active after Interact cancel.");
        Assert.AreEqual(TouchRole.CameraOrbit, p1.TouchReader.GetRole(2), "CameraOrbit touch must remain active after Interact cancel.");

        EndTouch(1, joyOrigin, queueEventOnly: true, screen: touchscreen);
        EndTouch(2, camOrigin, queueEventOnly: true, screen: touchscreen);
        yield return null;

        // 2. Focus loss membersihkan lastDisplayedTargetId & mencegah eksekusi sebelum focus kembali + re-display 1 frame
        coord.SetInteractionTimeForTest(coord.InteractionClock + 1.0);
        FocusMethod.Invoke(p1, new object[] { false });
        yield return null;
        Assert.IsNull(coord.LastDisplayedTargetId, "Focus loss must clear lastDisplayedTargetId.");
        Assert.IsFalse(p1.PlayerHUD.IsContextualPromptVisible);

        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        Assert.AreEqual(1, target.ExecuteCount, "Input during focus loss must NOT execute.");

        // Fokus kembali: frame pertama baru menampilkan ulang prompt (lastDisplayedTargetId sebelumnya null -> tolak eksekusi di frame 0)
        FocusMethod.Invoke(p1, new object[] { true });
        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        Assert.AreEqual(1, target.ExecuteCount, "First frame after focus restore must re-display before allowing execution.");
        Assert.AreEqual(target.TargetId, coord.LastDisplayedTargetId);

        // Frame berikutnya setelah ditampilkan kembali -> eksekusi normal berhasil
        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        Assert.AreEqual(2, target.ExecuteCount, "Execution must succeed once focus is restored and target was displayed.");
    }

    [UnityTest]
    public IEnumerator P2A2_27_SceneReload_And_DuplicateSubscriptionGuard()
    {
        yield return SpawnP1WithCoordinator(spawnDefaultTargets: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Panggil BindTo dan siklus disable/enable berulang untuk memastikan tidak ada duplicate subscription
        coord.BindTo(p1);
        coord.BindTo(p1);
        coord.enabled = false;
        coord.enabled = true;
        coord.BindTo(p1);

        var target = new StubInteractableTarget
        {
            TargetId = "dup_sub_target",
            InteractionPoint = p1.Player.transform.position + new Vector3(0f, 0.85f, 1.3f)
        };
        coord.InteractionRegistry.Register(target);
        yield return null;
        yield return null;

        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        Assert.AreEqual(1, target.ExecuteCount, "Repeated BindTo/OnEnable must NEVER cause duplicate subscriptions or double execution.");

        // Simulasi scene reload: hancurkan instansi lama dan buat baru
        UnityEngine.Object.DestroyImmediate(coordObj);
        UnityEngine.Object.DestroyImmediate(p1Obj);
        UnityEngine.Object.DestroyImmediate(camObj);
        coordObj = null;
        p1Obj = null;
        camObj = null;
        yield return null;

        yield return SpawnP1WithCoordinator(spawnDefaultTargets: true);
        var p1Reloaded = p1Obj.GetComponent<HuluLarenP1>();
        var coordReloaded = coordObj.GetComponent<HuluLarenP2ACoordinator>();
        Assert.IsTrue(coordReloaded.IsBoundToController, "Reloaded coordinator must bind cleanly to fresh HuluLarenP1.");
        Assert.IsNotNull(coordReloaded.SouthRiverbankTarget, "Reloaded coordinator must recreate South riverbank inspection target.");
        Assert.IsFalse(p1Reloaded.PlayerHUD.IsContextualPromptVisible, "Fresh scene must start with hidden prompt.");
    }

    [UnityTest]
    public IEnumerator P2A2_28_InspectionTargets_WoodenCartFourSides_And_SouthRiverbankMarker()
    {
        yield return SpawnP1WithCoordinator(spawnDefaultTargets: true);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // 1. Verifikasi SouthRiverbankMarker berada di daratan selatan yang aman, di luar RiverZoneBounds & koridor traversal utama
        InspectablePropTarget marker = coord.SouthRiverbankTarget;
        Assert.IsNotNull(marker, "SouthRiverbankMarker must be spawned and registered.");
        Vector3 markerWorldPos = marker.TargetRoot.position;
        Assert.Less(markerWorldPos.z, -5.5f, "South riverbank marker must be cleanly on South bank.");
        Assert.IsFalse(p1.World.RiverZoneBounds.Contains(markerWorldPos), "Marker must be outside RiverZoneBounds.");
        Assert.IsTrue(markerWorldPos.x < -1.9f && markerWorldPos.x > -4.6f, "Marker must sit outside main stepping-stone & bridge road corridors.");
        Assert.IsFalse(InteractionLineOfSight.IsEnvironmentContainerRoot(marker.TargetRoot));

        // Dekati SouthRiverbankMarker, pastikan prompt, highlight, dan feedback naratif bekerja (read-only)
        Teleport(p1, new Vector3(markerWorldPos.x, 0.08f, markerWorldPos.z - 1.35f));
        p1.OrbitCamera?.SetOrientationForTest(0f, 18f, 4.0f);
        p1.SnapCameraToPlayer();
        yield return null;
        yield return null;
        Assert.AreEqual(HuluLarenP2ACoordinator.SouthRiverbankTargetId, coord.LastDisplayedTargetId);
        Assert.IsTrue(marker.IsFocused, "Focused inspection target must enable subtle highlight.");
        Assert.AreEqual("[E] Periksa Patok Sungai", p1.PlayerHUD.CurrentContextualPromptText);

        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        Assert.AreEqual(1, marker.InspectionCount);
        Assert.IsTrue(p1.Notifications.ContainsVisible("Takik patok"), "Narrative inspection feedback must appear.");

        // Menjauh -> highlight mati
        Teleport(p1, new Vector3(0f, 0.08f, -12.0f));
        yield return null;
        Assert.IsFalse(marker.IsFocused, "Unfocused target must turn off highlight.");

        // 2. Bangun WoodenFarmCart sesuai geometri aktual HuluLarenArchitectureDressing di bawah ENV_Laren_RuralProps
        tempRoot = new GameObject("ENV_Laren_RuralProps");
        var cart = new GameObject("WoodenFarmCart");
        cart.transform.SetParent(tempRoot.transform, false);
        cart.transform.position = new Vector3(-2.9f, 0.48f, -10.8f);
        cart.transform.localEulerAngles = new Vector3(0f, -23.4f, 0f);
        var cartCol = cart.AddComponent<BoxCollider>();
        cartCol.center = new Vector3(0f, 0.38f, 0f);
        cartCol.size = new Vector3(1.45f, 0.76f, 2.2f);
        Physics.SyncTransforms();

        Assert.IsTrue(coord.TryBindWoodenFarmCart(), "Coordinator must bind WoodenFarmCart.");
        InspectablePropTarget cartTarget = coord.WoodenCartTarget;
        Assert.IsNotNull(cartTarget);
        Assert.AreSame(cart.transform, cartTarget.TargetRoot, "WoodenFarmCart TargetRoot must be cart itself, NEVER ENV_Laren_RuralProps.");
        Assert.GreaterOrEqual(cartTarget.InteractionPoint.y, 0.85f, "WoodenFarmCart InteractionPoint Y must be >= 0.85m.");
        Assert.LessOrEqual(cartTarget.InteractionPoint.y, 1.00f, "WoodenFarmCart InteractionPoint Y must be <= 1.00m.");

        // Verifikasi aksesibilitas & LOS WoodenFarmCart dari KEEMPAT SISI (kanan, kiri, depan, belakang)
        Vector3[] localOffsets =
        {
            new Vector3( 1.55f, 0f,  0.00f), // sisi kanan (+X lokal)
            new Vector3(-1.55f, 0f,  0.00f), // sisi kiri (-X lokal)
            new Vector3( 0.00f, 0f,  1.80f), // sisi depan (+Z lokal)
            new Vector3( 0.00f, 0f, -1.80f), // sisi belakang (-Z lokal)
        };
        string[] sideNames = { "Right(+X)", "Left(-X)", "Front(+Z)", "Back(-Z)" };

        for (int s = 0; s < localOffsets.Length; s++)
        {
            Vector3 worldStand = cart.transform.TransformPoint(localOffsets[s]);
            worldStand.y = 0.08f;
            Vector3 toCart = cartTarget.InteractionPoint - worldStand;
            float yawToCart = Mathf.Atan2(toCart.x, toCart.z) * Mathf.Rad2Deg;

            coord.SetInteractionTimeForTest(coord.InteractionClock + 1.0);
            Teleport(p1, worldStand);
            p1.OrbitCamera?.SetOrientationForTest(yawToCart, 18f, 3.8f);
            p1.SnapCameraToPlayer();
            yield return null;
            yield return null;

            Assert.AreEqual(HuluLarenP2ACoordinator.WoodenCartTargetId, coord.LastDisplayedTargetId,
                $"WoodenFarmCart must be resolvable and LOS-clear from side {sideNames[s]}.");

            int beforeCount = cartTarget.InspectionCount;
            Press(keyboard.eKey);
            yield return null;
            Release(keyboard.eKey);
            Assert.AreEqual(beforeCount + 1, cartTarget.InspectionCount,
                $"WoodenFarmCart must execute inspection cleanly from side {sideNames[s]}.");
        }
    }

    [UnityTest]
    public IEnumerator P2A2_29_StageB_Profiling_SteadyIdleActive_Transitions_And_WholeFrame()
    {
        yield return SpawnP1WithCoordinator(spawnDefaultTargets: true);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        InspectablePropTarget marker = coord.SouthRiverbankTarget;
        Assert.IsNotNull(marker);

        bool threadAllocSupported = TryMeasureThreadAllocatedBytes(out _);
        const int warmupFrames = 60;
        const int steadyFrames = 600;

        MethodInfo postGroundMethod = typeof(HuluLarenP2ACoordinator).GetMethod(
            "HandlePostGroundEvaluated",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(postGroundMethod);

        // Siapkan delegasi typed agar pemanggilan tidak mengalokasi array object[] / boxing saat profiling!
        var invokePostGround = (HuluLarenP1.PostGroundEvaluatedHandler)Delegate.CreateDelegate(
            typeof(HuluLarenP1.PostGroundEvaluatedHandler),
            coord,
            postGroundMethod);

        PlayerInputFrame idleInput = new PlayerInputFrame(Vector2.zero, Vector2.zero, false);

        // 0. Kalibrasi positif counter alokasi agar tidak pernah mengklaim 0 B dari counter no-op!
        long threadCalibBefore = threadAllocSupported ? GC.GetAllocatedBytesForCurrentThread() : -1;
        long monoCalibBefore = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        byte[] calibBuf = new byte[4096];
        calibBuf[0] = 1;
        long threadCalibDelta = threadAllocSupported ? (GC.GetAllocatedBytesForCurrentThread() - threadCalibBefore) : -1;
        long monoCalibDelta = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - monoCalibBefore;
        bool threadCounterSensitive = threadAllocSupported && threadCalibDelta >= 4096;
        bool monoCounterSensitive = monoCalibDelta >= 4096;
        GC.KeepAlive(calibBuf);

        // Helper baca counter yang terkalibrasi (prioritas ThreadAllocatedBytes bila sensitif, fallback Profiler.GetMonoUsedSizeLong)
        Func<long> readAllocCounter = threadCounterSensitive
            ? (Func<long>)GC.GetAllocatedBytesForCurrentThread
            : (monoCounterSensitive ? (Func<long>)UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong : null);
        string activeCounterName = threadCounterSensitive
            ? "GC.GetAllocatedBytesForCurrentThread"
            : (monoCounterSensitive ? "Profiler.GetMonoUsedSizeLong" : "UNAVAILABLE");

        // 1. Steady-State IDLE (jauh dari target): 60 warmup + 600 steady frames
        Teleport(p1, new Vector3(0f, 0.08f, -12.0f));
        p1.OrbitCamera?.SetOrientationForTest(0f, 18f, 4.0f);
        p1.SnapCameraToPlayer();
        yield return null;

        for (int i = 0; i < warmupFrames; i++)
            invokePostGround(in idleInput, 1f / 60f);

        long idleSteadyBytes = -1;
        if (readAllocCounter != null)
        {
            long startBytes = readAllocCounter();
            for (int i = 0; i < steadyFrames; i++)
                invokePostGround(in idleInput, 1f / 60f);
            idleSteadyBytes = readAllocCounter() - startBytes;
        }

        // 2. Steady-State ACTIVE TARGET (Patok Sungai fokus stabil): 60 warmup + 600 steady frames
        Vector3 markerPos = marker.TargetRoot.position;
        Teleport(p1, new Vector3(markerPos.x, 0.08f, markerPos.z - 1.35f));
        p1.OrbitCamera?.SetOrientationForTest(0f, 18f, 4.0f);
        p1.SnapCameraToPlayer();
        yield return null;

        for (int i = 0; i < warmupFrames; i++)
            invokePostGround(in idleInput, 1f / 60f);
        Assert.AreEqual(HuluLarenP2ACoordinator.SouthRiverbankTargetId, coord.LastDisplayedTargetId);

        long activeSteadyBytes = -1;
        if (readAllocCounter != null)
        {
            long startBytes = readAllocCounter();
            for (int i = 0; i < steadyFrames; i++)
                invokePostGround(in idleInput, 1f / 60f);
            activeSteadyBytes = readAllocCounter() - startBytes;
        }

        // 3. Pengukuran terpisah: 200 transisi visibility & 200 perubahan label HUD (agar terlihat melampaui granularitas halaman Mono)
        const int transitionCount = 200;
        long transitionTotalBytes = -1;
        long labelChangeTotalBytes = -1;
        if (readAllocCounter != null)
        {
            long t0 = readAllocCounter();
            for (int i = 0; i < transitionCount; i++)
            {
                p1.SetContextualPrompt(false, string.Empty, string.Empty);
                p1.SetContextualPrompt(true, "Periksa", "Patok Sungai");
            }
            transitionTotalBytes = readAllocCounter() - t0;

            long l0 = readAllocCounter();
            for (int i = 0; i < transitionCount; i++)
            {
                p1.SetContextualPrompt(true, "Periksa", (i & 1) == 0 ? "Gerobak Kayu" : "Patok Sungai");
            }
            labelChangeTotalBytes = readAllocCounter() - l0;
        }

        // 4. Keseluruhan frame Unity (ProfilerRecorder "GC Allocated In Frame") selama 60 frame nyata setelah warmup
        long wholeFrameSum = 0;
        long wholeFrameMax = 0;
        int wholeFrameSamples = 0;
        using (var gcFrameRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
        {
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                if (gcFrameRec.Valid)
                {
                    long v = gcFrameRec.LastValue;
                    wholeFrameSum += v;
                    if (v > wholeFrameMax) wholeFrameMax = v;
                    wholeFrameSamples++;
                }
            }
        }
        double wholeFrameAvg = wholeFrameSamples > 0 ? (double)wholeFrameSum / wholeFrameSamples : -1.0;

        Debug.Log(
            $"[RAVELDIS_P2A2_STAGEB_PROFILING] counter={activeCounterName} threadCalib={threadCalibDelta}B monoCalib={monoCalibDelta}B | " +
            $"warmup={warmupFrames} steady={steadyFrames} | " +
            $"steadyIdlePath={idleSteadyBytes}B | steadyActivePath={activeSteadyBytes}B | " +
            $"transitionTotal({transitionCount}x)={transitionTotalBytes}B ({(transitionTotalBytes >= 0 ? (double)transitionTotalBytes / transitionCount : -1.0):F1}B/ev) | " +
            $"labelChangeTotal({transitionCount}x)={labelChangeTotalBytes}B ({(labelChangeTotalBytes >= 0 ? (double)labelChangeTotalBytes / transitionCount : -1.0):F1}B/ev) | " +
            $"unityWholeFrameSamples={wholeFrameSamples} avg={wholeFrameAvg:F1}B max={wholeFrameMax}B");

        if (readAllocCounter != null)
        {
            Assert.AreEqual(0L, idleSteadyBytes, $"Steady idle interaction path allocated {idleSteadyBytes}B over {steadyFrames} frames.");
            Assert.AreEqual(0L, activeSteadyBytes, $"Steady active-target interaction path allocated {activeSteadyBytes}B over {steadyFrames} frames.");
        }
    }
}
