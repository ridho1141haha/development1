using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using Raveldis.P1.Core;
using Raveldis.P1.Input;
using Raveldis.P1.Traversal;
using Raveldis.P2A;
using Raveldis.P2A.Discovery;
using Raveldis.P2A.Interaction;
using Raveldis.P2A.River;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

/// <summary>
/// Suite pengujian menyeluruh P2A.4-B2 — Persistent Rope Route:
/// - Verifikasi clearance geometri (RopePickup dekat WoodenFarmCart & RopeBridge X=-3.50 m, top Y=+0.14 m).
/// - Pickup atomik tanpa mengubah WorldState.Revision + proteksi kegagalan store.
/// - Instalasi CAS berbasis revision disk + PlayerSyncPending + kegagalan tanpa konsumsi tali.
/// - Animasi konstruksi 1.10 s, collider aktif pasca selesai, tidak mengunci gerak/kamera.
/// - Lifecycle idempoten: interupsi pasca commit, reset saat konstruksi, world switch, reload & SwitchProfile.
/// - Traversal integrity: aman saat High tide, jatuh dari sisi memicu River respawn, tanpa bukti batu, bukan lastSafePosition.
/// - Mandatory 12-Step E2E (Kendi + Ranting + restart + profil ke-3 Sari).
/// - Pengukuran latency, frame spike, allocation steady-state, material count, dan perbandingan jarak/waktu tempuh.
/// </summary>
public class HuluLarenP2ARopeRouteTests
{
    private GameObject camObj;
    private GameObject rig;
    private HuluLarenP1 controller;
    private HuluLarenP2ACoordinator coordinator;
    private string tempSaveDir;
    private DateTime utcNow;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        tempSaveDir = Path.Combine(Path.GetTempPath(), "raveldis_p2a4b2_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempSaveDir);
        utcNow = new DateTime(2026, 12, 30, 15, 0, 0, DateTimeKind.Utc);
        InMemoryWorldSessionStore.ResetAllForTest();

        camObj = new GameObject("P2A4B2_MainCamera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        rig = new GameObject("P2A4B2_TestRig");
        controller = rig.AddComponent<HuluLarenP1>();
        coordinator = rig.AddComponent<HuluLarenP2ACoordinator>();
        coordinator.AutoAdvance = false;
        coordinator.SpawnDefaultInspectionTargets = true;
        coordinator.SpawnReportBoards = true;

        yield return null;
        yield return null;

        coordinator.BindTo(controller);
        coordinator.SetCycleTime(2.0);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (rig != null)
            Object.Destroy(rig);
        if (camObj != null)
            Object.Destroy(camObj);

        var env = GameObject.Find("GrayboxWorld");
        if (env != null)
            Object.Destroy(env);

        yield return null;
        yield return null;

        try
        {
            if (!string.IsNullOrEmpty(tempSaveDir) && Directory.Exists(tempSaveDir))
                Directory.Delete(tempSaveDir, recursive: true);
        }
        catch (Exception)
        {
            // Best-effort temp cleanup
        }
    }

    private LocalJsonWorldStore CreateIsolatedStore(Action<AtomicWriteStage, string> faultHook = null)
    {
        return new LocalJsonWorldStore(tempSaveDir, WorldStoreEnvironment.AutomatedTest, () => utcNow, faultHook);
    }

    private IEnumerator WaitUntilGrounded(float maxSeconds = 0.6f, string expectedSurface = null)
    {
        // Tunggu 1 frame terlebih dahulu agar CharacterMotor.Step memperbarui IsGrounded pada posisi baru pasca teleport
        yield return null;
        float elapsed = 0f;
        while (elapsed < maxSeconds)
        {
            if (controller != null && controller.IsGrounded &&
                (expectedSurface == null || controller.LastSupportSurface == expectedSurface))
                break;
            elapsed += Time.deltaTime;
            yield return null;
        }
        yield return null;
        yield return null;
    }

    private void SeedTwoWayVerified(DiscoveryService svc, string worldId)
    {
        svc.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");
        BoardSubmissionResult r1 = svc.SubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0);
        Assert.IsTrue(r1.Succeeded, "Seed NorthReport gagal: " + r1.Message);

        svc.RecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting");
        BoardSubmissionResult r2 = svc.SubmitSouthVerification(worldId, "player_b", "Ranting", expectedRevision: 1);
        Assert.IsTrue(r2.Succeeded, "Seed SouthVerification gagal: " + r2.Message);
    }

    [UnityTest]
    public IEnumerator P2A4B2_01_GeometryClearance_RopePickupAndRopeBridgeBounds()
    {
        var store = CreateIsolatedStore();
        coordinator.ConfigureDiscoverySession(store, "w_geom", "player_a", "Kendi", () => utcNow);
        SeedTwoWayVerified(coordinator.DiscoveryService, "w_geom");
        coordinator.DiscoveryService.PickupRope("w_geom", "player_a", "Kendi");
        coordinator.DiscoveryService.InstallRope("w_geom", "player_a", "Kendi", expectedRevision: 2);
        coordinator.SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
        yield return null;

        // 1. Verifikasi posisi Gulungan Tali dekat WoodenFarmCart & bebas dari SouthSpawn
        Assert.IsNotNull(coordinator.RopePickupTarget, "RopePickupTarget harus dibuat oleh koordinator.");
        Vector3 pickupPos = coordinator.RopePickupTarget.transform.position;
        Assert.AreEqual(-1.85f, pickupPos.x, 0.01f);
        Assert.AreEqual(-9.85f, pickupPos.z, 0.01f);
        float distFromSpawn = Vector3.Distance(
            new Vector3(pickupPos.x, 0f, pickupPos.z),
            new Vector3(controller.Settings.SouthSpawn.x, 0f, controller.Settings.SouthSpawn.z));
        Assert.GreaterOrEqual(distFromSpawn, 1.80f, "Gulungan tali tidak boleh menghalangi SouthSpawn.");

        // Jika WoodenFarmCart hadir, pastikan collider tidak overlap (juga uji bounds teoretis cart di (-2.9, 0.48, -10.8) rotY -23.4 deg)
        Vector3 cartCenter = new Vector3(-2.9f, 0f, -10.8f);
        float rad = -23.4f * Mathf.Deg2Rad;
        Vector3 cartRight = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
        Vector3 cartFwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
        Vector3 deltaCart = new Vector3(pickupPos.x - cartCenter.x, 0f, pickupPos.z - cartCenter.z);
        float localCartX = Vector3.Dot(deltaCart, cartRight);
        float localCartZ = Vector3.Dot(deltaCart, cartFwd);
        Assert.Greater(Mathf.Abs(localCartX), 1.05f, $"Gulungan tali terlalu dekat sisi gerobak (localX={localCartX:F2}, localZ={localCartZ:F2}).");

        // 2. Verifikasi tepat SATU BoxCollider bernama "RopeRoute" pada seluruh hirarki jembatan tali
        RopeBridgeController bridge = coordinator.RopeBridge;
        Assert.IsNotNull(bridge, "RopeBridgeController harus tersedia.");
        Assert.IsTrue(bridge.IsInstalled && bridge.IsColliderActive, "Jembatan tali harus aktif saat RopeInstalled.");

        Collider[] allBridgeColliders = bridge.GetComponentsInChildren<Collider>(includeInactive: true);
        Assert.AreEqual(1, allBridgeColliders.Length, "Tiang & tali pegangan harus visual-only; hanya boleh ada TEPAT SATU BoxCollider.");
        var box = allBridgeColliders[0] as BoxCollider;
        Assert.IsNotNull(box, "Collider jembatan tali harus BoxCollider.");
        Assert.AreEqual("RopeRoute", box.gameObject.name, "Nama GameObject collider harus tepat 'RopeRoute'.");

        Bounds b = box.bounds;
        Assert.AreEqual(-3.50f, b.center.x, 0.01f, "Center X jembatan tali harus -3.50 m.");
        Assert.AreEqual(1.20f, b.size.x, 0.01f, "Lebar dek jembatan tali harus 1.20 m.");
        Assert.AreEqual(10.40f, b.size.z, 0.01f, "Panjang jembatan tali harus 10.40 m (-5.20..+5.20).");
        Assert.AreEqual(0.14f, b.max.y, 0.005f, "Deck top Y harus tepat +0.14 m.");
        Assert.Greater(b.max.y, RiverCycleModel.HighWaterY, "Deck top Y harus berada di atas puncak swell High (0.115 m).");
        Assert.LessOrEqual(b.max.y, controller.Settings.StepOffset, "Kedua ujung dek harus dapat dinaiki tanpa melompat (<= StepOffset).");

        // 3. Verifikasi tidak bertabrakan dengan Bridge, Island, Stone, Board_North, Board_South, SouthRiverbankMarker
        Bounds woodenBridgeBounds = new Bounds(new Vector3(-7f, 0f, 0f), new Vector3(2.6f, 0.5f, 10.4f));
        Bounds islandBounds = new Bounds(new Vector3(0f, 0f, 0f), new Vector3(3.0f, 0.5f, 2.2f));
        Bounds southStoneBounds = new Bounds(new Vector3(0f, 0f, -3f), new Vector3(1.65f, 0.5f, 1.35f));
        Bounds northStoneBounds = new Bounds(new Vector3(0f, 0f, 3f), new Vector3(1.65f, 0.5f, 1.35f));

        Assert.IsFalse(b.Intersects(woodenBridgeBounds), "RopeRoute tidak boleh tumpang tindih dengan Wooden Bridge.");
        Assert.IsFalse(b.Intersects(islandBounds), "RopeRoute tidak boleh tumpang tindih dengan Island.");
        Assert.IsFalse(b.Intersects(southStoneBounds), "RopeRoute tidak boleh tumpang tindih dengan South Stone.");
        Assert.IsFalse(b.Intersects(northStoneBounds), "RopeRoute tidak boleh tumpang tindih dengan North Stone.");
        Assert.IsFalse(b.Intersects(coordinator.BoardNorthTarget.TargetCollider.bounds), "RopeRoute tidak boleh tumpang tindih dengan Board_North.");
        Assert.IsFalse(b.Intersects(coordinator.BoardSouthTarget.TargetCollider.bounds), "RopeRoute tidak boleh tumpang tindih dengan Board_South.");
        Assert.IsFalse(b.Intersects(coordinator.SouthRiverbankTarget.TargetCollider.bounds), "RopeRoute tidak boleh tumpang tindih dengan SouthRiverbankMarker.");
    }

    [UnityTest]
    public IEnumerator P2A4B2_02_RopePickup_Preconditions_AtomicSave_And_FailureProtection()
    {
        var store = CreateIsolatedStore();
        coordinator.ConfigureDiscoverySession(store, "w_pickup", "player_a", "Kendi", () => utcNow);
        yield return null;

        // Unreported -> pickup tidak aktif & ditolak
        Assert.IsFalse(coordinator.RopePickupTarget.IsAvailable, "Pickup tidak boleh aktif pada Unreported.");
        BoardSubmissionResult earlyPick = coordinator.DiscoveryService.PickupRope("w_pickup", "player_a", "Kendi");
        Assert.IsFalse(earlyPick.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedWrongStage, earlyPick.Outcome);

        // NorthReported -> pickup masih tidak aktif
        coordinator.DiscoveryService.RecordPersonalProof("w_pickup", "player_a", ProofDirection.North, "Kendi");
        coordinator.DiscoveryService.SubmitNorthReport("w_pickup", "player_a", "Kendi", expectedRevision: 0);
        coordinator.SyncDiscoveryCacheAndBoards();
        Assert.IsFalse(coordinator.RopePickupTarget.IsAvailable, "Pickup tidak boleh aktif pada NorthReported.");

        // TwoWayVerified -> pickup aktif!
        coordinator.DiscoveryService.RecordPersonalProof("w_pickup", "player_b", ProofDirection.South, "Ranting");
        coordinator.DiscoveryService.SubmitSouthVerification("w_pickup", "player_b", "Ranting", expectedRevision: 1);
        coordinator.SyncDiscoveryCacheAndBoards();
        Assert.IsTrue(coordinator.RopePickupTarget.IsAvailable, "Pickup wajib aktif pada TwoWayVerified ketika belum membawa tali.");
        Assert.IsTrue(coordinator.RopePickupTarget.IsEnabled);

        // Uji kegagalan penyimpanan saat pickup (StoreBusy via lock aktif) -> tidak boleh mengklaim berhasil!
        using (store.AcquireWorldLockForTest("w_pickup"))
        {
            BoardSubmissionResult busyPick = coordinator.DiscoveryService.PickupRope("w_pickup", "player_a", "Kendi");
            Assert.IsFalse(busyPick.Succeeded, "Pickup wajib gagal saat penyimpanan terkunci.");
            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, busyPick.Outcome);
        }
        Assert.IsFalse(store.LoadPlayer("w_pickup", "player_a").CarryingRope, "CarryingRope wajib tetap false setelah kegagalan save.");

        // Uji kegagalan I/O (fault injection sebelum save player) -> tidak boleh mengklaim berhasil!
        bool injectIoFail = true;
        var faultyStore = CreateIsolatedStore((stage, path) =>
        {
            if (injectIoFail && stage == AtomicWriteStage.AfterTempFlushBeforeReplace && path.Contains("player_a"))
                throw new IOException("Simulated player disk failure during rope pickup.");
        });
        var faultySvc = new DiscoveryService(faultyStore, () => utcNow);
        BoardSubmissionResult ioFailPick = faultySvc.PickupRope("w_pickup", "player_a", "Kendi");
        Assert.IsFalse(ioFailPick.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedStoreFailure, ioFailPick.Outcome);
        Assert.IsFalse(store.LoadPlayer("w_pickup", "player_a").CarryingRope);
        injectIoFail = false;

        // Pickup sukses -> atomic PlayerState.CarryingRope = true, WorldState.Revision TETAP 2!
        BoardSubmissionResult okPick = coordinator.DiscoveryService.PickupRope("w_pickup", "player_a", "Kendi");
        Assert.IsTrue(okPick.Succeeded, "Pickup seharusnya berhasil: " + okPick.Message);
        Assert.IsFalse(okPick.MutatedWorld, "Pickup tidak boleh memutasi WorldState.");
        Assert.AreEqual(2, okPick.Revision, "WorldState.Revision tidak boleh berubah saat pickup.");
        Assert.AreEqual(2, store.LoadWorld("w_pickup").Revision, "WorldState.Revision di disk wajib tetap 2.");
        Assert.AreEqual("Gulungan tali siap digunakan. Pasang jalur penyeberangan di Papan Selatan.", okPick.Message);
        Assert.IsTrue(store.LoadPlayer("w_pickup", "player_a").CarryingRope);

        // Refresh UI/prop -> pickup nonaktif untuk profil yang sudah membawa tali, namun tetap aktif bagi profil lain (Ranting)
        coordinator.SyncDiscoveryCacheAndBoards();
        Assert.IsFalse(coordinator.RopePickupTarget.IsAvailable, "Pickup tidak tersedia jika profil sudah membawa tali.");
        Assert.AreEqual("Pasang", coordinator.BoardSouthTarget.CachedVerbLabel);
        Assert.AreEqual("Jalur Tali", coordinator.BoardSouthTarget.CachedTargetLabel);

        // Ambil ulang saat sudah membawa tali -> ditolak (AlreadyRecorded)
        BoardSubmissionResult dupPick = coordinator.DiscoveryService.PickupRope("w_pickup", "player_a", "Kendi");
        Assert.IsFalse(dupPick.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.AlreadyRecorded, dupPick.Outcome);

        // SwitchProfile ke Ranting -> pickup tersedia lagi karena Ranting belum membawa tali
        coordinator.SwitchProfile("player_b", "Ranting");
        Assert.IsTrue(coordinator.RopePickupTarget.IsAvailable, "Profil lain yang belum membawa tali tetap dapat melihat gulungan tali.");
        Assert.AreEqual("Periksa", coordinator.BoardSouthTarget.CachedVerbLabel);
    }

    [UnityTest]
    public IEnumerator P2A4B2_03_InstallCas_FailurePreservesRope_And_TornTransactionReconciles()
    {
        var store = CreateIsolatedStore();
        coordinator.ConfigureDiscoverySession(store, "w_cas", "player_a", "Kendi", () => utcNow);
        SeedTwoWayVerified(coordinator.DiscoveryService, "w_cas");
        coordinator.DiscoveryService.PickupRope("w_cas", "player_a", "Kendi");
        coordinator.SyncDiscoveryCacheAndBoards();
        yield return null;

        // 1. Stale revision CAS (world belum RopeInstalled, expectedRevision salah = 1) -> gagal, tali TIDAK dikonsumsi, jembatan TIDAK aktif
        BoardSubmissionResult staleRes = coordinator.DiscoveryService.InstallRope("w_cas", "player_a", "Kendi", expectedRevision: 1);
        Assert.IsFalse(staleRes.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, staleRes.Outcome);
        Assert.IsTrue(store.LoadPlayer("w_cas", "player_a").CarryingRope, "CarryingRope tidak boleh dikonsumsi jika instalasi gagal.");
        Assert.AreEqual(RouteStage.TwoWayVerified, store.LoadWorld("w_cas").RouteStage);
        Assert.IsFalse(coordinator.RopeBridge.IsInstalled);

        // 2. StoreBusy saat instalasi -> tidak mengaktifkan konstruksi optimistik & tidak mengonsumsi tali
        using (store.AcquireWorldLockForTest("w_cas"))
        {
            BoardSubmissionResult busyInstall = coordinator.DiscoveryService.InstallRope("w_cas", "player_a", "Kendi", expectedRevision: 2);
            Assert.IsFalse(busyInstall.Succeeded);
            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, busyInstall.Outcome);
        }
        Assert.IsTrue(store.LoadPlayer("w_cas", "player_a").CarryingRope);
        Assert.IsFalse(coordinator.RopeBridge.IsInstalled);

        // 3. Torn transaction: WorldState commit berhasil, PlayerState save gagal -> PlayerSyncPending == true,
        //    kontribusi publik tetap aman (rev 3, history 3), dan rekonsiliasi otomatis membersihkan CarryingRope secara idempoten!
        bool failPlayerSaveOnce = true;
        var tornStore = CreateIsolatedStore((stage, path) =>
        {
            if (failPlayerSaveOnce && stage == AtomicWriteStage.AfterTempFlushBeforeReplace && path.Contains("player_a"))
            {
                failPlayerSaveOnce = false;
                throw new IOException("Simulated torn player save after world commit.");
            }
        });
        var tornSvc = new DiscoveryService(tornStore, () => utcNow);
        BoardSubmissionResult tornRes = tornSvc.InstallRope("w_cas", "player_a", "Kendi", expectedRevision: 2);

        Assert.IsTrue(tornRes.Succeeded, "Kontribusi publik yang sudah commit harus dipertahankan.");
        Assert.IsTrue(tornRes.MutatedWorld);
        Assert.IsTrue(tornRes.PlayerSyncPending, "PlayerSyncPending wajib true jika penyimpanan profil gagal pasca world commit.");
        Assert.AreEqual(RouteStage.RopeInstalled, tornRes.RouteStage);
        Assert.AreEqual(3, tornRes.Revision);
        Assert.IsTrue(tornRes.Message.Contains("Sinkronisasi profil tertunda"));

        // Sebelum rekonsiliasi: player di disk masih CarryingRope == true
        Assert.IsTrue(store.LoadPlayer("w_cas", "player_a").CarryingRope);

        // Load berikutnya -> rekonsiliasi otomatis idempoten membersihkan CarryingRope & mencatat role install_rope tanpa menggandakan revision/history
        PlayerState rec1 = coordinator.DiscoveryService.ReconcilePlayerWithWorld("w_cas", "player_a");
        PlayerState rec2 = coordinator.DiscoveryService.ReconcilePlayerWithWorld("w_cas", "player_a");
        WorldState finalWorld = store.LoadWorld("w_cas");

        Assert.IsFalse(rec1.CarryingRope);
        Assert.IsFalse(rec2.CarryingRope);
        Assert.IsTrue(rec1.HasSubmittedRole(DiscoveryActionIds.InstallRope));
        Assert.AreEqual(3, finalWorld.Revision, "Rekonsiliasi tidak boleh menambah revision.");
        Assert.AreEqual(3, finalWorld.History.Count, "Rekonsiliasi tidak boleh menggandakan history.");
    }

    [UnityTest]
    public IEnumerator P2A4B2_04_ConstructionAnimation_ColliderDelay_And_UnlockedControls()
    {
        var store = CreateIsolatedStore();
        coordinator.ConfigureDiscoverySession(store, "w_anim", "player_a", "Kendi", () => utcNow);
        SeedTwoWayVerified(coordinator.DiscoveryService, "w_anim");
        coordinator.DiscoveryService.PickupRope("w_anim", "player_a", "Kendi");
        coordinator.SyncDiscoveryCacheAndBoards();
        yield return null;

        // Tempatkan pemain di depan Board_South dan eksekusi interaksi kontekstual "Pasang Jalur Tali"
        Vector3 southFront = HuluLarenP2ACoordinator.BoardSouthPosition
            + coordinator.BoardSouthTarget.transform.forward * 1.45f;
        southFront.y = 0.02f;
        controller.TeleportPlayerForSession(southFront, isNorth: false);
        Vector3 dirToBoard = (coordinator.BoardSouthTarget.InteractionPoint - southFront).normalized;
        float yaw = Mathf.Atan2(dirToBoard.x, dirToBoard.z) * Mathf.Rad2Deg;
        if (controller.BodyVisual != null)
            controller.BodyVisual.rotation = Quaternion.Euler(0f, yaw, 0f);
        controller.OrbitCamera.SetOrientationForTest(yaw, 14f, 3.6f);
        controller.SnapCameraToPlayer();
        yield return WaitUntilGrounded();

        Assert.AreEqual(
            ReportBoardTarget.BoardSouthTargetId,
            coordinator.LastDisplayedTargetId,
            $"grounded={controller.IsGrounded} pos={controller.Player.transform.position:F2} cam={(Camera.main != null ? Camera.main.transform.forward.ToString("F2") : "null")} body={(controller.BodyVisual != null ? controller.BodyVisual.forward.ToString("F2") : "null")} dist={Vector3.Distance(controller.Player.transform.position, coordinator.BoardSouthTarget.InteractionPoint):F2}");
        Assert.AreEqual("Pasang", coordinator.BoardSouthTarget.CachedVerbLabel);
        Assert.AreEqual("Jalur Tali", coordinator.BoardSouthTarget.CachedTargetLabel);

        // Eksekusi melalui Board_South (meniru tekan E)
        coordinator.SetInteractionTimeForTest(coordinator.InteractionClock + 1.0);
        var ctx = new InteractionContext(
            controller.Player.transform.position,
            dirToBoard,
            dirToBoard,
            controller.IsGrounded,
            coordinator.InteractionClock,
            controller.Player.transform);
        bool exec = coordinator.InteractionResolver.TryExecuteActive(in ctx, interactPressed: true, expectedTargetId: coordinator.LastDisplayedTargetId);
        Assert.IsTrue(exec, "Eksekusi pemasangan di Board_South harus berhasil.");

        // Di bawah async runtime C3-B, animasi konstruksi baru dimulai SETELAH commit disk sah (tidak optimistik)
        if (coordinator.HasAsyncDispatcher)
        {
            Assert.IsFalse(coordinator.RopeBridge.IsColliderActive, "Collider tidak boleh aktif sebelum commit & konstruksi selesai.");
            float waitCommit = 0f;
            while (!coordinator.RopeBridge.IsConstructing && waitCommit < 2.5f)
            {
                waitCommit += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        // Segera setelah commit sah: animasi sedang berjalan, collider BELUM aktif!
        Assert.IsTrue(coordinator.RopeBridge.IsConstructing, "Animasi pemasangan pertama harus berjalan.");
        Assert.IsFalse(coordinator.RopeBridge.IsColliderActive, "Collider RopeRoute TIDAK boleh aktif sebelum konstruksi selesai.");

        // Verifikasi kamera dan pergerakan TIDAK dikunci saat konstruksi berlangsung
        float yawBefore = controller.Yaw;
        controller.OrbitCamera.SetOrientationForTest(yawBefore + 25f, 18f, 4.0f);
        Assert.AreNotEqual(yawBefore, controller.Yaw, "Kamera tidak boleh dikunci selama konstruksi.");
        Assert.IsTrue(controller.Player.enabled, "CharacterController tidak boleh dinonaktifkan selama konstruksi.");

        // Tunggu 0.45 s -> masih constructing, collider tetap nonaktif
        yield return new WaitForSeconds(0.45f);
        Assert.IsTrue(coordinator.RopeBridge.IsConstructing);
        Assert.IsFalse(coordinator.RopeBridge.IsColliderActive);
        Assert.Greater(coordinator.RopeBridge.ConstructionProgress, 0.20f);

        // Tunggu hingga selesai (~1.10 s total)
        float waited = 0f;
        while (coordinator.RopeBridge.IsConstructing && waited < 1.5f)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        Assert.IsFalse(coordinator.RopeBridge.IsConstructing, "Konstruksi harus selesai dalam ~1.10 s.");
        Assert.IsTrue(coordinator.RopeBridge.IsColliderActive, "Collider RopeRoute wajib aktif setelah konstruksi selesai.");
        Assert.GreaterOrEqual(controller.Notifications.VisibleCount, 1, "Toast keberhasilan harus muncul setelah konstruksi selesai.");
    }

    [UnityTest]
    public IEnumerator P2A4B2_05_Lifecycle_Interruption_Reset_WorldSwitch_And_ReloadIdempotency()
    {
        var store = CreateIsolatedStore();
        coordinator.ConfigureDiscoverySession(store, "w_life_a", "player_a", "Kendi", () => utcNow);
        SeedTwoWayVerified(coordinator.DiscoveryService, "w_life_a");
        coordinator.DiscoveryService.PickupRope("w_life_a", "player_a", "Kendi");
        coordinator.SyncDiscoveryCacheAndBoards();
        yield return null;

        // 1. Interupsi setelah world commit sebelum animasi selesai: mulai animasi, lalu langsung reload/sync ulang tanpa replay!
        BoardSubmissionResult install = coordinator.DiscoveryService.InstallRope("w_life_a", "player_a", "Kendi", expectedRevision: 2);
        Assert.IsTrue(install.Succeeded);
        coordinator.SyncRopeRouteFromWorldState(install.WorldSnapshot, playConstructionAnimation: true, completionToastMessage: install.Message);
        Assert.IsTrue(coordinator.RopeBridge.IsConstructing);
        Assert.IsFalse(coordinator.RopeBridge.IsColliderActive);
        yield return new WaitForSeconds(0.20f);

        // Simulasi reload/restart saat animasi masih 20% -> harus langsung tampil selesai tanpa replay!
        coordinator.SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true, playRopeConstructionAnimation: false);
        Assert.IsTrue(coordinator.RopeBridge.IsInstalled);
        Assert.IsFalse(coordinator.RopeBridge.IsConstructing, "Reload tidak boleh memutar ulang animasi konstruksi.");
        Assert.IsTrue(coordinator.RopeBridge.IsColliderActive, "Collider harus langsung aktif pasca reload.");

        // 2. Reset saat konstruksi sedang berjalan -> callback tertunda TIDAK boleh mengaktifkan kembali jembatan/collider!
        coordinator.SyncRopeRouteFromWorldState(install.WorldSnapshot, playConstructionAnimation: true, completionToastMessage: "STALE_TOAST_SHOULD_NOT_FIRE");
        Assert.IsTrue(coordinator.RopeBridge.IsConstructing);
        controller.Notifications.ClearAll();
        coordinator.ResetActiveWorldForTest();
        Assert.IsFalse(coordinator.RopeBridge.IsInstalled);
        Assert.IsFalse(coordinator.RopeBridge.IsConstructing);
        Assert.IsFalse(coordinator.RopeBridge.IsColliderActive);

        // Tunggu melewati seluruh durasi animasi lama (1.25 s) -> pastikan tetap mati & tidak ada toast basi
        yield return new WaitForSeconds(1.25f);
        Assert.IsFalse(coordinator.RopeBridge.IsInstalled, "Callback animasi lama tidak boleh mengaktifkan ulang jembatan pasca reset.");
        Assert.IsFalse(coordinator.RopeBridge.IsColliderActive, "Collider tidak boleh aktif kembali pasca reset.");
        Assert.AreEqual(0, controller.Notifications.VisibleCount, "Toast dari animasi yang dibatalkan tidak boleh muncul.");

        // 3. World switch saat konstruksi berjalan -> world baru yang Unreported tidak boleh tercemar animasi world lama
        SeedTwoWayVerified(coordinator.DiscoveryService, "w_life_a");
        coordinator.DiscoveryService.PickupRope("w_life_a", "player_a", "Kendi");
        BoardSubmissionResult install2 = coordinator.DiscoveryService.InstallRope("w_life_a", "player_a", "Kendi", expectedRevision: 2);
        coordinator.SyncRopeRouteFromWorldState(install2.WorldSnapshot, playConstructionAnimation: true, completionToastMessage: "STALE_WORLD_A");
        Assert.IsTrue(coordinator.RopeBridge.IsConstructing);

        coordinator.ConfigureDiscoverySession(store, "w_life_b", "player_a", "Kendi", () => utcNow);
        yield return new WaitForSeconds(1.25f);
        Assert.IsFalse(coordinator.RopeBridge.IsInstalled, "World B yang Unreported tidak boleh menerima objek dari animasi World A.");
        Assert.IsFalse(coordinator.RopeBridge.IsColliderActive);

        // 4. Reload & SwitchProfile berulang -> tepat 1 instance jembatan, 1 collider, 0 pertumbuhan material
        coordinator.ConfigureDiscoverySession(store, "w_life_a", "player_a", "Kendi", () => utcNow);
        int matCountInitial = coordinator.RopeBridge.OwnedMaterialCount;
        for (int i = 0; i < 6; i++)
        {
            coordinator.SwitchProfile(i % 2 == 0 ? "player_b" : "player_a", i % 2 == 0 ? "Ranting" : "Kendi");
            coordinator.SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
        }
        yield return null;

        RopeBridgeController[] bridges = coordinator.GetComponentsInChildren<RopeBridgeController>(includeInactive: true);
        Assert.AreEqual(1, bridges.Length, "Maksimal satu instance RopeBridgeController per world aktif.");
        Assert.AreEqual(1, bridges[0].GetComponentsInChildren<Collider>(includeInactive: true).Length, "Tidak boleh ada duplicate collider.");
        Assert.AreEqual(matCountInitial, bridges[0].OwnedMaterialCount, "Jumlah material tidak boleh bertambah pasca reload/SwitchProfile berulang.");
        Assert.IsFalse(bridges[0].IsConstructing, "SwitchProfile tidak boleh memutar ulang animasi.");
        Assert.IsTrue(bridges[0].IsColliderActive);
    }

    [UnityTest]
    public IEnumerator P2A4B2_06_TraversalIntegrity_HighTideSafety_SideFall_NoProof_NoLastSafe()
    {
        var store = CreateIsolatedStore();
        coordinator.ConfigureDiscoverySession(store, "w_trav", "player_a", "Kendi", () => utcNow);
        SeedTwoWayVerified(coordinator.DiscoveryService, "w_trav");
        coordinator.DiscoveryService.PickupRope("w_trav", "player_a", "Kendi");
        coordinator.DiscoveryService.InstallRope("w_trav", "player_a", "Kendi", expectedRevision: 2);
        coordinator.SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
        coordinator.SwitchProfile("player_c", "Sari");
        yield return null;

        // 1. Rekam lastSafePosition valid di daratan selatan (-3.5, 0.02, -7.2)
        controller.TeleportPlayerForSession(new Vector3(-3.50f, 0.02f, -7.20f), isNorth: false);
        yield return WaitUntilGrounded();
        Vector3 savedBankSafePos = controller.LastSafePosition;
        Assert.LessOrEqual(savedBankSafePos.z, -5.5f, "lastSafePosition harus berada di daratan selatan.");

        // 2. Berdiri di atas RopeRoute saat High tide (t = 9.5 s; deck top 0.14 + skinWidth 0.08 = 0.22 -> spawn 0.23)
        coordinator.SetCycleTime(9.5);
        int fallsBefore = controller.RiverFalls;
        var cc = controller.Player;
        cc.enabled = false;
        cc.transform.position = new Vector3(RopeBridgeController.CenterX, 0.23f, 0f);
        cc.enabled = true;
        Physics.SyncTransforms();
        yield return WaitUntilGrounded();
        for (int i = 0; i < 6; i++) yield return null;

        Assert.AreEqual(fallsBefore, controller.RiverFalls, "Berdiri di atas RopeRoute saat High tide wajib aman (0 falls).");
        Assert.AreEqual("RopeRoute", controller.LastSupportSurface, "Permukaan support aktual harus terbaca sebagai 'RopeRoute'.");
        Assert.LessOrEqual(controller.LastSafePosition.z, -5.5f, "RopeRoute TIDAK boleh menggantikan lastSafePosition daratan.");

        // 3. Kedua ujung dapat dinaiki tanpa melompat (uji langkah langsung dari South Z=-5.55 ke Z=-4.80 dan North Z=+5.55 ke Z=+4.80)
        cc.enabled = false;
        cc.transform.position = new Vector3(RopeBridgeController.CenterX, 0.02f, -5.55f);
        cc.enabled = true;
        Physics.SyncTransforms();
        yield return WaitUntilGrounded();
        for (int step = 0; step < 18; step++)
        {
            cc.Move(new Vector3(0f, -0.05f, 0.08f));
            yield return null;
        }
        Assert.Greater(cc.transform.position.z, -5.0f, "Pemain harus bisa naik ke ujung selatan RopeRoute tanpa melompat.");
        Assert.GreaterOrEqual(cc.transform.position.y, 0.12f, "Karakter harus naik mulus ke elevasi dek (+0.14 m) via StepOffset.");

        cc.enabled = false;
        cc.transform.position = new Vector3(RopeBridgeController.CenterX, 0.02f, 5.55f);
        cc.enabled = true;
        Physics.SyncTransforms();
        yield return WaitUntilGrounded();
        for (int step = 0; step < 18; step++)
        {
            cc.Move(new Vector3(0f, -0.05f, -0.08f));
            yield return null;
        }
        Assert.Less(cc.transform.position.z, 5.0f, "Pemain harus bisa naik ke ujung utara RopeRoute tanpa melompat.");
        Assert.GreaterOrEqual(cc.transform.position.y, 0.12f);

        // 4. Jatuh dari sisi dek ke sungai -> wajib memicu FallCause.River respawn ke daratan
        controller.TeleportPlayerForSession(new Vector3(-3.50f, 0.02f, -7.20f), isNorth: false);
        yield return WaitUntilGrounded();
        int fallsBeforeSide = controller.RiverFalls;
        cc.enabled = false;
        cc.transform.position = new Vector3(-2.35f, -0.75f, 0f);
        cc.enabled = true;
        Physics.SyncTransforms();
        for (int i = 0; i < 20 && controller.RiverFalls == fallsBeforeSide; i++)
            yield return null;

        Assert.Greater(controller.RiverFalls, fallsBeforeSide, "Jatuh dari sisi dek RopeRoute wajib memicu FallCause.River.");
        Assert.AreEqual(FallCause.River, controller.LastFallCause);
        Assert.LessOrEqual(controller.Player.transform.position.z, -5.5f, "Respawn wajib kembali ke daratan aman, bukan ke dek tali.");

        // 5. CrossingTracker: RopeRoute menolak bukti & lompatan dari RopeRoute -> Stone -> Island tetap menggugurkan percobaan aktif!
        var tracker = new CrossingTracker();
        tracker.SetSide(false);
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(-3.50f, 0.14f, -2.0f), "RopeRoute", 1f, new Vector3(-3.50f, 0.14f, -2.0f));
        Assert.IsTrue(tracker.RopeRoute);
        Assert.IsTrue(tracker.AttemptInvalidated, "Menginjak RopeRoute wajib menggugurkan kelayakan bukti percobaan aktif.");
        // Lompat dari RopeRoute ke Stone & Island lalu mendarat di North
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0f), "Island", 1f, new Vector3(0f, 0.08f, 0f));
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3f), "Stone", 1f, new Vector3(0f, 0.08f, 3f));
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 6f), "North", 1f, new Vector3(0f, 0.08f, 6f));
        Assert.IsTrue(tracker.JustCrossed);
        Assert.IsFalse(tracker.CrossedWithProof, "Lompatan dari RopeRoute menuju Stone/Island tidak boleh memberi bukti.");
        Assert.IsFalse(tracker.VerifiedNorth);

        // 6. Jalur batu tetap dapat digunakan secara independen setelah tali terpasang & jembatan kayu tetap aman
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3f), "Stone", 1f, new Vector3(0f, 0.08f, 3f));
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0f), "Island", 1f, new Vector3(0f, 0.08f, 0f));
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3f), "Stone", 1f, new Vector3(0f, 0.08f, -3f));
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -6f), "South", 1f, new Vector3(0f, 0.08f, -6f));
        Assert.IsTrue(tracker.CrossedWithProof && tracker.VerifiedSouth, "Jalur Stone + Island wajib tetap sah pasca instalasi tali.");

        // 7. Personal proof yang sudah diraih tetap tersimpan walau pemain kemudian melintasi RopeRoute atau Bridge
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(-3.50f, 0.14f, 0f), "RopeRoute", 1f, new Vector3(-3.50f, 0.14f, 0f));
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(-3.50f, 0.08f, 6f), "North", 1f, new Vector3(-3.50f, 0.08f, 6f));
        Assert.IsTrue(tracker.VerifiedSouth, "Personal proof yang sudah diperoleh tidak boleh terhapus saat memakai RopeRoute.");
        Assert.AreEqual("Jalur tali aman. Tanpa bukti batu.", tracker.ResultMessage);

        // Wooden Bridge juga tetap aman pada High tide
        int fallsBeforeBridge = controller.RiverFalls;
        cc.enabled = false;
        cc.transform.position = new Vector3(-7.0f, 0.14f, 0f);
        cc.enabled = true;
        Physics.SyncTransforms();
        for (int i = 0; i < 6; i++) yield return null;
        Assert.AreEqual(fallsBeforeBridge, controller.RiverFalls, "Jembatan kayu wajib tetap aman.");
    }

    [UnityTest]
    public IEnumerator P2A4B2_07_Mandatory12StepE2E_TwoProfilesAndRestartProfileC()
    {
        const string worldId = "w_mandatory_e2e";
        var storeRun1 = new LocalJsonWorldStore(tempSaveDir, WorldStoreEnvironment.QA);
        coordinator.ConfigureDiscoverySession(storeRun1, worldId, "player_a", "Kendi", () => utcNow);
        yield return null;

        // 1. Kendi memperoleh bukti utara dan melaporkan
        coordinator.DiscoveryService.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");
        BoardSubmissionResult step1 = coordinator.DiscoveryService.SubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0);
        Assert.IsTrue(step1.Succeeded && step1.RouteStage == RouteStage.NorthReported && step1.Revision == 1);

        // 2. Ranting memperoleh bukti selatan dan memverifikasi
        coordinator.SwitchProfile("player_b", "Ranting");
        coordinator.DiscoveryService.RecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting");
        BoardSubmissionResult step2 = coordinator.DiscoveryService.SubmitSouthVerification(worldId, "player_b", "Ranting", expectedRevision: 1);
        Assert.IsTrue(step2.Succeeded && step2.RouteStage == RouteStage.TwoWayVerified && step2.Revision == 2);
        coordinator.SyncDiscoveryCacheAndBoards();

        // 3. Gulungan tali tersedia
        Assert.IsTrue(coordinator.RopePickupTarget.IsAvailable, "Step 3: Gulungan tali harus tersedia setelah TwoWayVerified.");

        // 4. Kedua profil mengambil tali sebelum pemasangan (tanpa menaikkan world revision!)
        BoardSubmissionResult pickB = coordinator.DiscoveryService.PickupRope(worldId, "player_b", "Ranting");
        Assert.IsTrue(pickB.Succeeded);
        coordinator.SwitchProfile("player_a", "Kendi");
        Assert.IsTrue(coordinator.RopePickupTarget.IsAvailable);
        BoardSubmissionResult pickA = coordinator.DiscoveryService.PickupRope(worldId, "player_a", "Kendi");
        Assert.IsTrue(pickA.Succeeded);
        Assert.AreEqual(2, storeRun1.LoadWorld(worldId).Revision, "Step 4: Pickup oleh kedua profil tidak boleh menaikkan world revision.");

        // 5. Kendi memasang jalur tali
        BoardSubmissionResult installA = coordinator.DiscoveryService.InstallRope(worldId, "player_a", "Kendi", expectedRevision: 2);
        Assert.IsTrue(installA.Succeeded && !installA.PlayerSyncPending);

        // 6. Verifikasi revision 3 dan history 3 pada world baru
        WorldState worldAfterInstall = storeRun1.LoadWorld(worldId);
        Assert.AreEqual(RouteStage.RopeInstalled, worldAfterInstall.RouteStage);
        Assert.AreEqual(3, worldAfterInstall.Revision, "Step 6: Revision harus tepat 3.");
        Assert.AreEqual(3, worldAfterInstall.History.Count, "Step 6: History harus tepat 3.");
        Assert.AreEqual("Kendi", worldAfterInstall.FirstFinder.PrimaryDisplayName);
        Assert.AreEqual("Ranting", worldAfterInstall.VerifiedReturn.PrimaryDisplayName);
        Assert.AreEqual("Kendi", worldAfterInstall.RopeInstalled.PrimaryDisplayName);

        // 7. Ranting tidak dapat menggandakan pemasangan
        BoardSubmissionResult dupB = coordinator.DiscoveryService.InstallRope(worldId, "player_b", "Ranting", expectedRevision: 2);
        Assert.IsFalse(dupB.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, dupB.Outcome);
        Assert.AreEqual(3, storeRun1.LoadWorld(worldId).Revision);
        Assert.AreEqual(3, storeRun1.LoadWorld(worldId).History.Count);

        // 8. CarryingRope kedua profil direkonsiliasi
        PlayerState pA = coordinator.DiscoveryService.ReconcilePlayerWithWorld(worldId, "player_a");
        PlayerState pB = coordinator.DiscoveryService.ReconcilePlayerWithWorld(worldId, "player_b");
        Assert.IsFalse(pA.CarryingRope, "Step 8: CarryingRope Kendi wajib false.");
        Assert.IsFalse(pB.CarryingRope, "Step 8: CarryingRope Ranting wajib direkonsiliasi ke false.");
        Assert.IsTrue(pA.HasSubmittedRole(DiscoveryActionIds.InstallRope));
        Assert.IsFalse(pB.HasSubmittedRole(DiscoveryActionIds.InstallRope), "Ranting tidak boleh mendapat role install_rope.");

        // 9. Simulasi restart aplikasi (store baru & sesi segar)
        var storeRun2 = new LocalJsonWorldStore(tempSaveDir, WorldStoreEnvironment.QA);
        coordinator.ConfigureDiscoverySession(storeRun2, worldId, "player_c", "Sari", () => utcNow);
        yield return null;

        // 10. Profil baru Sari melihat jalur terpasang langsung tanpa replay animasi
        Assert.AreEqual(RouteStage.RopeInstalled, coordinator.CachedWorldStage);
        Assert.AreEqual(3, coordinator.CachedWorldRevision);
        Assert.IsTrue(coordinator.RopeBridge.IsInstalled);
        Assert.IsFalse(coordinator.RopeBridge.IsConstructing, "Step 10: Tidak boleh replay animasi pasca restart.");
        Assert.IsTrue(coordinator.RopeBridge.IsColliderActive);
        Assert.IsFalse(coordinator.RopePickupTarget.IsAvailable);

        // 11. Profil baru Sari melintasi jalur tali saat High tide tanpa jatuh
        coordinator.SetCycleTime(9.5);
        int fallsBefore = controller.RiverFalls;
        var cc = controller.Player;
        controller.TeleportPlayerForSession(new Vector3(RopeBridgeController.CenterX, 0.23f, 0f), isNorth: false);
        yield return WaitUntilGrounded(expectedSurface: RopeBridgeController.RopeRouteColliderName);
        for (int i = 0; i < 4; i++) yield return null;
        Assert.AreEqual(fallsBefore, controller.RiverFalls, "Step 11: Profil baru aman di atas jalur tali saat High tide.");
        Assert.AreEqual("RopeRoute", controller.LastSupportSurface);

        // 12. Profil baru Sari tetap dapat memperoleh bukti melalui batu secara sah
        coordinator.SetCycleTime(2.0);
        controller.TeleportPlayerForSession(new Vector3(0f, 0.02f, -6.5f), isNorth: false);
        yield return WaitUntilGrounded();
        controller.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3.0f), "Stone", 1f, new Vector3(0f, 0.08f, -3.0f));
        controller.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0.0f), "Island", 1f, new Vector3(0f, 0.08f, 0.0f));
        controller.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3.0f), "Stone", 1f, new Vector3(0f, 0.08f, 3.0f));
        cc.enabled = false;
        cc.transform.position = new Vector3(0f, 0.02f, 6.2f);
        cc.enabled = true;
        Physics.SyncTransforms();
        yield return WaitUntilGrounded();
        for (int i = 0; i < 3; i++) yield return null;

        Assert.IsTrue(controller.Crossing.VerifiedNorth, "Step 12: Sari harus memperoleh bukti utara sah lewat batu.");
        Assert.IsTrue(coordinator.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
        coordinator.PumpAsyncCompletions(8);
        PlayerState pC = storeRun2.LoadPlayer(worldId, "player_c");
        Assert.IsTrue(pC.HasNorthProof, "Step 12: Bukti pribadi Sari wajib tersimpan di store.");
        Assert.IsFalse(pC.CarryingRope);
    }

    [UnityTest]
    public IEnumerator P2A4B2_08_Metrics_Latency_FrameSpike_Allocation_And_RouteComparison()
    {
        var store = CreateIsolatedStore();
        var svc = new DiscoveryService(store, () => utcNow);

        // 1. Ukur Pickup save latency & Install transaction latency pada 5 world terisolasi
        const int samples = 5;
        double[] pickupMs = new double[samples];
        double[] installMs = new double[samples];
        var sw = new Stopwatch();

        for (int i = 0; i < samples; i++)
        {
            string wid = "w_perf_" + i;
            SeedTwoWayVerified(svc, wid);

            sw.Restart();
            BoardSubmissionResult pRes = svc.PickupRope(wid, "player_a", "Kendi");
            sw.Stop();
            Assert.IsTrue(pRes.Succeeded);
            pickupMs[i] = sw.Elapsed.TotalMilliseconds;

            sw.Restart();
            BoardSubmissionResult iRes = svc.InstallRope(wid, "player_a", "Kendi", expectedRevision: 2);
            sw.Stop();
            Assert.IsTrue(iRes.Succeeded);
            installMs[i] = sw.Elapsed.TotalMilliseconds;
        }

        Array.Sort(pickupMs);
        Array.Sort(installMs);

        // 2. Ukur frame-time spike selama animasi konstruksi 1.10 s
        coordinator.ConfigureDiscoverySession(store, "w_spike", "player_a", "Kendi", () => utcNow);
        SeedTwoWayVerified(coordinator.DiscoveryService, "w_spike");
        coordinator.DiscoveryService.PickupRope("w_spike", "player_a", "Kendi");
        coordinator.SyncDiscoveryCacheAndBoards();
        yield return null;

        float maxInstallFrameMs = 0f;
        var installSw = Stopwatch.StartNew();
        BoardSubmissionResult liveInstall = coordinator.DiscoveryService.InstallRope("w_spike", "player_a", "Kendi", expectedRevision: 2);
        coordinator.SyncDiscoveryCacheAndBoards(false, playRopeConstructionAnimation: true, ropeCompletionToast: liveInstall.Message);
        double syncFrameMs = installSw.Elapsed.TotalMilliseconds;

        var frameSw = new Stopwatch();
        int animFrames = 0;
        float animElapsed = 0f;
        while (coordinator.RopeBridge.IsConstructing && animElapsed < 2.2f)
        {
            frameSw.Restart();
            yield return null;
            frameSw.Stop();
            float ms = (float)frameSw.Elapsed.TotalMilliseconds;
            if (ms > maxInstallFrameMs) maxInstallFrameMs = ms;
            animElapsed += Time.deltaTime;
            animFrames++;
        }
        Assert.IsFalse(coordinator.RopeBridge.IsConstructing, "Animasi konstruksi harus selesai dalam batas waktu.");

        // 3. Allocation steady-state terisolasi (60 warmup + 600 iterasi) vs whole-frame Unity
        //    Kalibrasi counter GC.GetAllocatedBytesForCurrentThread & Mono terlebih dahulu agar jujur terhadap runtime aktif
        long monoCalibBefore = Profiler.GetMonoUsedSizeLong();
        byte[] calibProbe = new byte[4096];
        calibProbe[0] = 1;
        long monoCalibDelta = Profiler.GetMonoUsedSizeLong() - monoCalibBefore;
        long threadCalibBefore = GC.GetAllocatedBytesForCurrentThread();
        byte[] calibProbe2 = new byte[4096];
        calibProbe2[0] = 1;
        long threadCalibDelta = GC.GetAllocatedBytesForCurrentThread() - threadCalibBefore;
        bool threadAllocCounterValid = threadCalibDelta >= 4096;

        // 3a. Pengukuran terisolasi komponen RopeRoute/Board/Pickup/Resolver steady-state (60 warmup + 600 iterasi)
        Vector3 southFrontIso = HuluLarenP2ACoordinator.BoardSouthPosition
            + coordinator.BoardSouthTarget.transform.forward * 1.45f;
        southFrontIso.y = 0.02f;
        Vector3 dirIso = (coordinator.BoardSouthTarget.InteractionPoint - southFrontIso).normalized;
        WorldState snapIso = coordinator.DiscoveryService.GetWorldSnapshot("w_spike");
        for (int w = 0; w < 60; w++)
        {
            var isoCtx = new InteractionContext(southFrontIso, dirIso, dirIso, true, 10.0 + w * 0.016, controller.Player.transform);
            coordinator.InteractionResolver.Resolve(in isoCtx);
            coordinator.BoardSouthTarget.RefreshCachedState(snapIso.RouteStage, snapIso.Revision, false, false, false);
            coordinator.RopePickupTarget.RefreshAvailability(snapIso.RouteStage, false);
            coordinator.RopeBridge.SyncFromWorldState(snapIso.RouteStage, snapIso.WorldId, false);
            coordinator.BoardSouthTarget.TickHighlightVisual(10.0 + w * 0.016);
        }
        long isolatedThreadAllocBefore = threadAllocCounterValid ? GC.GetAllocatedBytesForCurrentThread() : 0;
        long isolatedMonoBefore = Profiler.GetMonoUsedSizeLong();
        var isoSw = Stopwatch.StartNew();
        for (int i = 0; i < 600; i++)
        {
            var isoCtx = new InteractionContext(southFrontIso, dirIso, dirIso, true, 20.0 + i * 0.016, controller.Player.transform);
            coordinator.InteractionResolver.Resolve(in isoCtx);
            coordinator.BoardSouthTarget.RefreshCachedState(snapIso.RouteStage, snapIso.Revision, false, false, false);
            coordinator.RopePickupTarget.RefreshAvailability(snapIso.RouteStage, false);
            coordinator.RopeBridge.SyncFromWorldState(snapIso.RouteStage, snapIso.WorldId, false);
            coordinator.BoardSouthTarget.TickHighlightVisual(20.0 + i * 0.016);
        }
        isoSw.Stop();
        long isolatedThreadAllocDelta = threadAllocCounterValid
            ? GC.GetAllocatedBytesForCurrentThread() - isolatedThreadAllocBefore
            : -1L;
        long isolatedMonoDelta = Profiler.GetMonoUsedSizeLong() - isolatedMonoBefore;
        long effectiveIsolatedAllocDelta = threadAllocCounterValid ? isolatedThreadAllocDelta : isolatedMonoDelta;
        string isoAllocSource = threadAllocCounterValid ? "ThreadCounter" : "MonoUsedFallback_Indicative";
        bool isoAllocIndicative = !threadAllocCounterValid;
        double isolatedPerTickUs = (isoSw.Elapsed.TotalMilliseconds * 1000.0) / 600.0;

        for (int w = 0; w < 60; w++) yield return null;

        using (var gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
        {
            // Whole-frame Idle steady-state (600 frame)
            long idleMonoStart = Profiler.GetMonoUsedSizeLong();
            long idleGcTotal = 0;
            for (int f = 0; f < 600; f++)
            {
                yield return null;
                if (gcRec.Valid) idleGcTotal += gcRec.LastValue;
            }
            long idleMonoDelta = Profiler.GetMonoUsedSizeLong() - idleMonoStart;

            // Whole-frame Active prompt steady-state (berdiri di depan Board_South selama 600 frame)
            controller.TeleportPlayerForSession(southFrontIso, isNorth: false);
            float yawIso = Mathf.Atan2(dirIso.x, dirIso.z) * Mathf.Rad2Deg;
            if (controller.BodyVisual != null)
                controller.BodyVisual.rotation = Quaternion.Euler(0f, yawIso, 0f);
            controller.OrbitCamera.SetOrientationForTest(yawIso, 14f, 3.6f);
            controller.SnapCameraToPlayer();
            yield return WaitUntilGrounded();
            for (int w = 0; w < 60; w++) yield return null;

            long activeMonoStart = Profiler.GetMonoUsedSizeLong();
            long activeGcTotal = 0;
            for (int f = 0; f < 600; f++)
            {
                yield return null;
                if (gcRec.Valid) activeGcTotal += gcRec.LastValue;
            }
            long activeMonoDelta = Profiler.GetMonoUsedSizeLong() - activeMonoStart;

            // 4. Perbandingan jarak & estimasi waktu tempuh: Wooden Bridge (X=-7.0) vs RopeRoute (X=-3.50) dari SouthSpawn (0, -9) -> NorthLanding (0, +6.5)
            Vector2 southStart = new Vector2(0f, -9.0f);
            Vector2 northGoal = new Vector2(0f, 6.5f);

            float bridgeDist =
                Vector2.Distance(southStart, new Vector2(-7.0f, -5.2f)) +
                Vector2.Distance(new Vector2(-7.0f, -5.2f), new Vector2(-7.0f, 5.2f)) +
                Vector2.Distance(new Vector2(-7.0f, 5.2f), northGoal);

            float ropeDist =
                Vector2.Distance(southStart, new Vector2(-3.5f, -5.2f)) +
                Vector2.Distance(new Vector2(-3.5f, -5.2f), new Vector2(-3.5f, 5.2f)) +
                Vector2.Distance(new Vector2(-3.5f, 5.2f), northGoal);

            float runSpeed = Mathf.Max(0.1f, controller.Settings.MoveSpeed);
            float bridgeTimeSec = bridgeDist / runSpeed;
            float ropeTimeSec = ropeDist / runSpeed;
            float savingsPct = ((bridgeDist - ropeDist) / bridgeDist) * 100f;

            Assert.Less(ropeDist, bridgeDist, "Jalur tali di X=-3.50 harus lebih singkat daripada jembatan kayu di X=-7.0.");
            Assert.AreEqual(
                0,
                effectiveIsolatedAllocDelta,
                threadAllocCounterValid
                    ? "Jalur evaluasi steady-state RopeRoute/Board/Pickup terisolasi wajib 0 B pada GC.GetAllocatedBytesForCurrentThread."
                    : "Jalur evaluasi steady-state RopeRoute/Board/Pickup terisolasi wajib 0 B pada fallback indikatif Profiler.GetMonoUsedSizeLong.");

            Debug.Log(
                $"[P2A4B2_METRICS] pickupMs_med={pickupMs[samples / 2]:F2} pickupMs_max={pickupMs[samples - 1]:F2} " +
                $"installMs_med={installMs[samples / 2]:F2} installMs_max={installMs[samples - 1]:F2} " +
                $"installSyncMs={syncFrameMs:F2} animFrames={animFrames} animMaxFrameMs={maxInstallFrameMs:F2} " +
                $"monoCalibB={monoCalibDelta} threadCalibB={threadCalibDelta} threadAllocValid={threadAllocCounterValid} gcRecValid={gcRec.Valid} " +
                $"isoAllocSource={isoAllocSource} isoAllocIndicative={isoAllocIndicative} isoThreadAllocB={isolatedThreadAllocDelta} " +
                $"isoMonoDeltaB={isolatedMonoDelta} isoPerTickUs={isolatedPerTickUs:F2} " +
                $"idleMonoDeltaB={idleMonoDelta} idleGcRecSumB={idleGcTotal} " +
                $"activeMonoDeltaB={activeMonoDelta} activeGcRecSumB={activeGcTotal} " +
                $"ownedMaterials={coordinator.RopeBridge.OwnedMaterialCount} " +
                $"bridgeDistM={bridgeDist:F2} bridgeTimeS={bridgeTimeSec:F2} " +
                $"ropeDistM={ropeDist:F2} ropeTimeS={ropeTimeSec:F2} speedMps={runSpeed:F2} savingsPct={savingsPct:F1}");
        }
    }
}
