using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using NUnit.Framework;
using Raveldis.P2A.Discovery;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// Suite pengujian fondasi P2A.5-A — Paper Boat Discovery Foundation &amp; RopeBridge OnEnable Recovery:
/// - Pemulihan visual dan collider RopeBridgeController saat disable/re-enable di tengah animasi konstruksi.
/// - Kompatibilitas backward save lama P2A.4 (tanpa field PaperBoat / TotalBoatsSent / HasSentBoat / SentBoatSeal / InspectedBoats).
/// - InspectPaperBoats (mutasi PlayerState saja, WorldState &amp; Revision tidak berubah).
/// - LaunchPaperBoat (3 segel bawaan, satu per karakter, batas fase &lt; 8.0 s vs &gt;= 8.0 s, independen RouteStage, CAS).
/// - Interleaved revisions dengan NorthReport, SouthVerification, dan RopeInstalled.
/// - Bounded launch_boat history (maks 16), proteksi milestone permanen, Seq monotonik independen History.Count.
/// - Proteksi torn-write (AfterWorldCommitBeforePlayerSave) + pre-eviction durable profile sync di bawah WorldLockScope.
/// - Integrasi AsyncDiscoveryDispatcher (FIFO, CAS, gameplay southPhase snapshot yang ditangkap saat enqueue).
/// </summary>
public class HuluLarenP2APaperBoatFoundationTests
{
    private string tempSaveDir;
    private DateTime utcNow;

    [SetUp]
    public void SetUp()
    {
        tempSaveDir = Path.Combine(Path.GetTempPath(), "raveldis_p2a5a_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempSaveDir);
        utcNow = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
    }

    [TearDown]
    public void TearDown()
    {
        if (!string.IsNullOrEmpty(tempSaveDir) && Directory.Exists(tempSaveDir))
        {
            try { Directory.Delete(tempSaveDir, true); }
            catch { }
        }
    }

    private LocalJsonWorldStore CreatePersistentStore()
    {
        return new LocalJsonWorldStore(
            baseRootDirectory: tempSaveDir,
            environment: WorldStoreEnvironment.AutomatedTest,
            utcClock: () => utcNow);
    }

    private DateTime AdvanceClock()
    {
        utcNow = utcNow.AddSeconds(1);
        return utcNow;
    }

    [UnityTest]
    public IEnumerator P2A5A_01_RopeBridgeOnEnable_RecoversVisualAndColliderAfterInterruptedConstruction()
    {
        var bridgeGo = new GameObject("P2A5A_RopeBridgeRecoveryTest");
        try
        {
            var bridge = bridgeGo.AddComponent<RopeBridgeController>();
            bridge.Initialize();

            int completedCallbackCount = 0;
            bridge.SyncFromWorldState(
                RouteStage.RopeInstalled,
                "world_rope_recovery",
                playConstructionAnimation: true,
                onConstructionCompleted: () => completedCallbackCount++);

            Assert.IsTrue(bridge.IsInstalled);
            Assert.IsTrue(bridge.IsConstructing);
            Assert.IsFalse(bridge.IsColliderActive, "Collider must remain inactive while constructing.");

            // Biarkan konstruksi berjalan sebagian lalu interupsi dengan SetActive(false)
            yield return null;
            yield return null;
            Assert.IsTrue(bridge.IsConstructing, "Construction should still be in progress after 2 frames.");
            Assert.Less(bridge.ConstructionProgress, 1f);

            bridgeGo.SetActive(false);
            yield return null;

            Assert.IsFalse(bridge.IsConstructing, "OnDisable must stop active construction coroutine.");
            Assert.IsFalse(bridge.IsColliderActive, "Collider is inactive while disabled.");

            // Aktifkan kembali: OnEnable wajib memulihkan pose penuh & collider aktif tanpa macet
            bridgeGo.SetActive(true);
            yield return null;

            Assert.IsTrue(bridge.IsInstalled, "Bridge must remain installed after re-enable.");
            Assert.IsFalse(bridge.IsConstructing, "Bridge must no longer be constructing after recovery.");
            Assert.AreEqual(1f, bridge.ConstructionProgress, 0.0001f, "ConstructionProgress must recover to 1.0.");
            Assert.IsTrue(bridge.IsColliderActive, "RopeRoute collider must be active after OnEnable recovery.");
            Assert.IsNotNull(bridge.RopeRouteCollider);
            Assert.IsTrue(bridge.RopeRouteCollider.enabled);
            Assert.AreEqual(1, completedCallbackCount, "Pending completion callback should fire once on recovery.");

            // Disable/re-enable kedua tidak boleh menggandakan callback atau mematikan collider
            bridgeGo.SetActive(false);
            yield return null;
            bridgeGo.SetActive(true);
            yield return null;

            Assert.IsTrue(bridge.IsColliderActive);
            Assert.AreEqual(1, completedCallbackCount, "Completion callback must not fire a second time.");
        }
        finally
        {
            if (bridgeGo != null)
                Object.Destroy(bridgeGo);
        }
        yield return null;
    }

    [Test]
    public void P2A5A_02_BackwardCompatibility_OldP2A4SaveWithoutBoatFields_DefaultsToNpcAldrenGandum()
    {
        // Format JSON persis P2A.4 (tanpa PaperBoat, TotalBoatsSent, HasSentBoat, SentBoatSeal, InspectedBoats)
        const string legacyWorldJson = @"{
  ""WorldId"": ""hulu_laren_legacy"",
  ""SchemaVersion"": 1,
  ""Revision"": 2,
  ""RouteStage"": 2,
  ""FirstFinder"": {
    ""Role"": ""report_north"",
    ""Members"": [{ ""PlayerId"": ""kendi"", ""DisplayName"": ""Kendi"" }],
    ""RecordedAtUtc"": ""2026-12-29T10:00:00Z"",
    ""SubmissionKey"": ""report_north:hulu_laren_legacy""
  },
  ""VerifiedReturn"": {
    ""Role"": ""verify_south"",
    ""Members"": [{ ""PlayerId"": ""ranting"", ""DisplayName"": ""Ranting"" }],
    ""RecordedAtUtc"": ""2026-12-29T10:05:00Z"",
    ""SubmissionKey"": ""verify_south:hulu_laren_legacy""
  },
  ""History"": [
    { ""Seq"": 1, ""EventType"": ""report_north"", ""ActorIds"": [""kendi""], ""ActorNames"": [""Kendi""], ""AtUtc"": ""2026-12-29T10:00:00Z"", ""Detail"": """" },
    { ""Seq"": 2, ""EventType"": ""verify_south"", ""ActorIds"": [""ranting""], ""ActorNames"": [""Ranting""], ""AtUtc"": ""2026-12-29T10:05:00Z"", ""Detail"": """" }
  ],
  ""CreatedAtUtc"": ""2026-12-29T10:00:00Z"",
  ""UpdatedAtUtc"": ""2026-12-29T10:05:00Z""
}";

        const string legacyPlayerJson = @"{
  ""PlayerId"": ""kendi"",
  ""WorldId"": ""hulu_laren_legacy"",
  ""DisplayName"": ""Kendi"",
  ""SchemaVersion"": 1,
  ""HasNorthProof"": true,
  ""HasSouthProof"": false,
  ""CarryingRope"": false,
  ""LastSyncedWorldRevision"": 2,
  ""SubmittedRoles"": [""report_north""],
  ""UpdatedAtUtc"": ""2026-12-29T10:00:00Z""
}";

        DeserializationResult<WorldState> worldRes = WorldStateJsonSerializer.DeserializeAndValidateWorld(legacyWorldJson, "hulu_laren_legacy");
        Assert.AreEqual(SchemaValidationStatus.Valid, worldRes.Status, worldRes.Error);
        Assert.IsNotNull(worldRes.Value);
        Assert.IsNotNull(worldRes.Value.PaperBoat);
        Assert.IsTrue(worldRes.Value.PaperBoat.IsNpcDefault);
        Assert.AreEqual("Aldren", worldRes.Value.PaperBoat.SenderDisplayName);
        Assert.AreEqual("Gandum", worldRes.Value.PaperBoat.Seal);
        Assert.AreEqual(0, worldRes.Value.TotalBoatsSent);
        Assert.AreEqual(RouteStage.TwoWayVerified, worldRes.Value.RouteStage);

        // Clone isolasi
        WorldState clonedWorld = worldRes.Value.Clone();
        clonedWorld.PaperBoat.SenderDisplayName = "Mutated";
        Assert.AreEqual("Aldren", worldRes.Value.PaperBoat.SenderDisplayName);

        DeserializationResult<PlayerState> playerRes = WorldStateJsonSerializer.DeserializeAndValidatePlayer(legacyPlayerJson, "hulu_laren_legacy", "kendi");
        Assert.AreEqual(SchemaValidationStatus.Valid, playerRes.Status, playerRes.Error);
        Assert.IsNotNull(playerRes.Value);
        Assert.IsFalse(playerRes.Value.HasSentBoat);
        Assert.AreEqual(string.Empty, playerRes.Value.SentBoatSeal);
        Assert.IsFalse(playerRes.Value.InspectedBoats);

        // Validasi penolakan skema tidak valid
        WorldState badWorld = worldRes.Value.Clone();
        badWorld.TotalBoatsSent = -1;
        Assert.AreEqual(SchemaValidationStatus.InvalidSchema, WorldStateJsonSerializer.ValidateWorldState(badWorld, "hulu_laren_legacy", out _));

        PlayerState badPlayer = playerRes.Value.Clone();
        badPlayer.HasSentBoat = false;
        badPlayer.SentBoatSeal = "Gandum";
        Assert.AreEqual(SchemaValidationStatus.InvalidSchema, WorldStateJsonSerializer.ValidatePlayerState(badPlayer, "hulu_laren_legacy", "kendi", out _));
    }

    [Test]
    public void P2A5A_03_InspectPaperBoats_MutatesPlayerOnlyWithoutChangingWorldRevision()
    {
        LocalJsonWorldStore store = CreatePersistentStore();
        var service = new DiscoveryService(store, AdvanceClock);

        BoardSubmissionResult inspect = service.InspectPaperBoats("world_inspect", "sari", "Sari");
        Assert.AreEqual(DiscoveryOutcome.Inspected, inspect.Outcome);
        Assert.IsTrue(inspect.Succeeded);
        Assert.IsFalse(inspect.MutatedWorld);
        Assert.AreEqual(DiscoveryActionIds.InspectBoats, inspect.ActionId);
        Assert.AreEqual(0, inspect.Revision);
        Assert.AreEqual(RouteStage.Unreported, inspect.RouteStage);
        Assert.IsNotNull(inspect.WorldSnapshot);
        Assert.IsTrue(inspect.WorldSnapshot.PaperBoat.IsNpcDefault);
        Assert.AreEqual("Aldren", inspect.WorldSnapshot.PaperBoat.SenderDisplayName);
        Assert.AreEqual("Gandum", inspect.WorldSnapshot.PaperBoat.Seal);
        Assert.AreEqual(0, inspect.WorldSnapshot.TotalBoatsSent);
        Assert.IsNotNull(inspect.PlayerSnapshot);
        Assert.IsTrue(inspect.PlayerSnapshot.InspectedBoats);
        Assert.IsFalse(inspect.PlayerSnapshot.HasSentBoat);

        // Reload melalui store baru: InspectedBoats tetap persisten, world revision tetap 0
        LocalJsonWorldStore reloadedStore = CreatePersistentStore();
        WorldState reloadedWorld = reloadedStore.LoadWorld("world_inspect");
        PlayerState reloadedPlayer = reloadedStore.LoadPlayer("world_inspect", "sari");
        Assert.AreEqual(0, reloadedWorld.Revision);
        Assert.AreEqual(0, reloadedWorld.TotalBoatsSent);
        Assert.IsTrue(reloadedPlayer.InspectedBoats);
        Assert.IsFalse(reloadedPlayer.HasSentBoat);
    }

    [Test]
    public void P2A5A_04_LaunchPaperBoat_PhaseBoundary_Below8Accepted_AtOrAbove8Rejected()
    {
        LocalJsonWorldStore store = CreatePersistentStore();
        var service = new DiscoveryService(store, AdvanceClock);

        // Fase >= 8.0 detik (High tide / kisi tertutup) wajib ditolak
        BoardSubmissionResult at8 = service.LaunchPaperBoat("world_phase", "p1", PaperBoatSeal.Gandum, 8.0, "P1", 0);
        Assert.AreEqual(DiscoveryOutcome.RejectedWrongPhase, at8.Outcome);
        Assert.IsFalse(at8.Succeeded);
        Assert.IsFalse(at8.MutatedWorld);
        Assert.AreEqual(0, at8.Revision);

        BoardSubmissionResult at119 = service.LaunchPaperBoat("world_phase", "p1", PaperBoatSeal.Daun, 11.999, "P1", 0);
        Assert.AreEqual(DiscoveryOutcome.RejectedWrongPhase, at119.Outcome);
        Assert.IsFalse(at119.Succeeded);

        // Argumen tidak valid (NaN, negatif, segel bukan bawaan)
        BoardSubmissionResult badPhase = service.LaunchPaperBoat("world_phase", "p1", PaperBoatSeal.Gandum, double.NaN, "P1", 0);
        Assert.AreEqual(DiscoveryOutcome.RejectedInvalidArgument, badPhase.Outcome);

        BoardSubmissionResult badSeal = service.LaunchPaperBoat("world_phase", "p1", "CustomText", 2.0, "P1", 0);
        Assert.AreEqual(DiscoveryOutcome.RejectedInvalidArgument, badSeal.Outcome);

        // Fase < 8.0 detik (batas 7.999 s) wajib diterima
        BoardSubmissionResult ok799 = service.LaunchPaperBoat("world_phase", "p1", PaperBoatSeal.Gandum, 7.999, "P1", 0);
        Assert.AreEqual(DiscoveryOutcome.Success, ok799.Outcome);
        Assert.IsTrue(ok799.Succeeded);
        Assert.IsTrue(ok799.MutatedWorld);
        Assert.AreEqual(1, ok799.Revision);
        Assert.AreEqual(RouteStage.Unreported, ok799.RouteStage);
        Assert.AreEqual(1, ok799.WorldSnapshot.TotalBoatsSent);
        Assert.AreEqual("p1", ok799.WorldSnapshot.PaperBoat.SenderPlayerId);
        Assert.AreEqual("Gandum", ok799.WorldSnapshot.PaperBoat.Seal);
        Assert.IsFalse(ok799.WorldSnapshot.PaperBoat.IsNpcDefault);
        Assert.IsTrue(ok799.PlayerSnapshot.HasSentBoat);
        Assert.AreEqual("Gandum", ok799.PlayerSnapshot.SentBoatSeal);

        // Fase 0.0 detik (siklus baru) diterima untuk pemain kedua
        BoardSubmissionResult ok0 = service.LaunchPaperBoat("world_phase", "p2", PaperBoatSeal.Bintang, 0.0, "P2", 1);
        Assert.AreEqual(DiscoveryOutcome.Success, ok0.Outcome);
        Assert.AreEqual(2, ok0.Revision);
        Assert.AreEqual(2, ok0.WorldSnapshot.TotalBoatsSent);
    }

    [Test]
    public void P2A5A_05_LaunchPaperBoat_OnePerCharacter_StaleCAS_AndProfileIsolation()
    {
        LocalJsonWorldStore store = CreatePersistentStore();
        var service = new DiscoveryService(store, AdvanceClock);

        BoardSubmissionResult first = service.LaunchPaperBoat("world_cas", "kendi", PaperBoatSeal.Daun, 3.5, "  Kendi  ", 0);
        Assert.AreEqual(DiscoveryOutcome.Success, first.Outcome);
        Assert.AreEqual(1, first.Revision);
        Assert.AreEqual("Kendi", first.WorldSnapshot.PaperBoat.SenderDisplayName);

        // Pengiriman ulang oleh karakter sama ditolak (satu per karakter)
        BoardSubmissionResult duplicate = service.LaunchPaperBoat("world_cas", "kendi", PaperBoatSeal.Bintang, 3.5, "Kendi", 1);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, duplicate.Outcome);
        Assert.IsFalse(duplicate.MutatedWorld);
        Assert.AreEqual(1, duplicate.Revision);
        Assert.AreEqual(1, duplicate.WorldSnapshot.TotalBoatsSent);

        // Pemain lain dengan expectedRevision basi (0) ditolak CAS
        BoardSubmissionResult stale = service.LaunchPaperBoat("world_cas", "ranting", PaperBoatSeal.Bintang, 4.0, "Ranting", 0);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, stale.Outcome);
        Assert.IsFalse(stale.MutatedWorld);
        Assert.AreEqual(1, stale.Revision);
        Assert.IsFalse(stale.PlayerSnapshot.HasSentBoat);

        // Pemain lain dengan revision valid (1) berhasil & profil tetap terisolasi
        BoardSubmissionResult second = service.LaunchPaperBoat("world_cas", "ranting", PaperBoatSeal.Bintang, 4.0, "Ranting", 1);
        Assert.AreEqual(DiscoveryOutcome.Success, second.Outcome);
        Assert.AreEqual(2, second.Revision);
        Assert.AreEqual(2, second.WorldSnapshot.TotalBoatsSent);
        Assert.AreEqual("ranting", second.WorldSnapshot.PaperBoat.SenderPlayerId);
        Assert.AreEqual("Bintang", second.WorldSnapshot.PaperBoat.Seal);

        PlayerState kendiProfile = service.GetPlayerSnapshot("world_cas", "kendi");
        PlayerState rantingProfile = service.GetPlayerSnapshot("world_cas", "ranting");
        Assert.IsTrue(kendiProfile.HasSentBoat);
        Assert.AreEqual("Daun", kendiProfile.SentBoatSeal);
        Assert.IsTrue(rantingProfile.HasSentBoat);
        Assert.AreEqual("Bintang", rantingProfile.SentBoatSeal);
    }

    [Test]
    public void P2A5A_06_LaunchPaperBoat_IndependentOfRouteStage_AndInterleavedRevisionsWithBoardAndRope()
    {
        LocalJsonWorldStore store = CreatePersistentStore();
        var service = new DiscoveryService(store, AdvanceClock);
        const string worldId = "world_interleaved";

        // Rev 1: Launch boat saat RouteStage == Unreported
        BoardSubmissionResult b1 = service.LaunchPaperBoat(worldId, "boat_1", PaperBoatSeal.Gandum, 1.5, "PerahuSatu", 0);
        Assert.AreEqual(DiscoveryOutcome.Success, b1.Outcome);
        Assert.AreEqual(1, b1.Revision);
        Assert.AreEqual(RouteStage.Unreported, b1.RouteStage);

        // Rev 2: North report
        service.RecordPersonalProof(worldId, "kendi", ProofDirection.North, "Kendi");
        BoardSubmissionResult north = service.SubmitNorthReport(worldId, "kendi", "Kendi", 1);
        Assert.AreEqual(DiscoveryOutcome.Success, north.Outcome);
        Assert.AreEqual(2, north.Revision);
        Assert.AreEqual(RouteStage.NorthReported, north.RouteStage);

        // Rev 3: Launch boat saat RouteStage == NorthReported (tidak mengubah RouteStage)
        BoardSubmissionResult b2 = service.LaunchPaperBoat(worldId, "boat_2", PaperBoatSeal.Daun, 2.5, "PerahuDua", 2);
        Assert.AreEqual(DiscoveryOutcome.Success, b2.Outcome);
        Assert.AreEqual(3, b2.Revision);
        Assert.AreEqual(RouteStage.NorthReported, b2.RouteStage);

        // Rev 4: South verification
        service.RecordPersonalProof(worldId, "ranting", ProofDirection.South, "Ranting");
        BoardSubmissionResult south = service.SubmitSouthVerification(worldId, "ranting", "Ranting", 3);
        Assert.AreEqual(DiscoveryOutcome.Success, south.Outcome);
        Assert.AreEqual(4, south.Revision);
        Assert.AreEqual(RouteStage.TwoWayVerified, south.RouteStage);

        // PickupRope (tanpa ubah revision) -> Rev 5: InstallRope
        BoardSubmissionResult pickup = service.PickupRope(worldId, "sari", "Sari");
        Assert.AreEqual(DiscoveryOutcome.Success, pickup.Outcome);
        Assert.AreEqual(4, pickup.Revision);

        BoardSubmissionResult rope = service.InstallRope(worldId, "sari", "Sari", 4);
        Assert.AreEqual(DiscoveryOutcome.Success, rope.Outcome);
        Assert.AreEqual(5, rope.Revision);
        Assert.AreEqual(RouteStage.RopeInstalled, rope.RouteStage);

        // Rev 6: Launch boat saat RouteStage == RopeInstalled
        BoardSubmissionResult b3 = service.LaunchPaperBoat(worldId, "boat_3", PaperBoatSeal.Bintang, 5.0, "PerahuTiga", 5);
        Assert.AreEqual(DiscoveryOutcome.Success, b3.Outcome);
        Assert.AreEqual(6, b3.Revision);
        Assert.AreEqual(RouteStage.RopeInstalled, b3.RouteStage);
        Assert.AreEqual(3, b3.WorldSnapshot.TotalBoatsSent);
        Assert.AreEqual(6, b3.WorldSnapshot.History.Count);

        for (int i = 0; i < b3.WorldSnapshot.History.Count; i++)
            Assert.AreEqual(i + 1, b3.WorldSnapshot.History[i].Seq);
    }

    [Test]
    public void P2A5A_07_BoundedHistory16_17PlusSenders_PreservesPermanentMilestonesAndMonotonicSeq()
    {
        LocalJsonWorldStore store = CreatePersistentStore();
        var service = new DiscoveryService(store, AdvanceClock);
        const string worldId = "world_bounded_19";

        // Buat 3 milestone permanen terlebih dahulu (rev 1, 2, 3)
        service.RecordPersonalProof(worldId, "kendi", ProofDirection.North, "Kendi");
        Assert.AreEqual(DiscoveryOutcome.Success, service.SubmitNorthReport(worldId, "kendi", "Kendi", 0).Outcome);
        service.RecordPersonalProof(worldId, "ranting", ProofDirection.South, "Ranting");
        Assert.AreEqual(DiscoveryOutcome.Success, service.SubmitSouthVerification(worldId, "ranting", "Ranting", 1).Outcome);
        Assert.AreEqual(DiscoveryOutcome.Success, service.PickupRope(worldId, "sari", "Sari").Outcome);
        Assert.AreEqual(DiscoveryOutcome.Success, service.InstallRope(worldId, "sari", "Sari", 2).Outcome);

        PaperBoatSeal[] seals = { PaperBoatSeal.Gandum, PaperBoatSeal.Daun, PaperBoatSeal.Bintang };
        int expectedRev = 3;

        // Luncurkan 19 pengirim berbeda (melebihi batas 16 entri launch_boat)
        for (int i = 1; i <= 19; i++)
        {
            string pid = $"sender_{i:D2}";
            string name = $"Pengirim {i}";
            PaperBoatSeal seal = seals[(i - 1) % seals.Length];
            BoardSubmissionResult res = service.LaunchPaperBoat(worldId, pid, seal, 2.0, name, expectedRev);
            Assert.AreEqual(DiscoveryOutcome.Success, res.Outcome, $"Launch failed for {pid}: {res.Message}");
            expectedRev++;
            Assert.AreEqual(expectedRev, res.Revision);
        }

        // Reload dari disk via store baru untuk verifikasi validasi skema penuh
        LocalJsonWorldStore reloadedStore = CreatePersistentStore();
        StoreLoadResult<WorldState> loadRes = reloadedStore.LoadWorldWithStatus(worldId);
        Assert.AreEqual(StoreOperationStatus.Ok, loadRes.Status);
        WorldState world = loadRes.Value;

        Assert.AreEqual(22, world.Revision);
        Assert.AreEqual(19, world.TotalBoatsSent);
        Assert.AreEqual("sender_19", world.PaperBoat.SenderPlayerId);
        Assert.AreEqual(RouteStage.RopeInstalled, world.RouteStage);

        // Hitung milestone permanen & launch_boat di history
        int northCount = 0;
        int southCount = 0;
        int ropeCount = 0;
        int boatCount = 0;
        int prevSeq = 0;
        var remainingBoatSenders = new List<string>();

        for (int i = 0; i < world.History.Count; i++)
        {
            ContributionHistoryEntry e = world.History[i];
            Assert.Greater(e.Seq, prevSeq, "History Seq must remain strictly increasing independent of History.Count.");
            prevSeq = e.Seq;

            if (e.EventType == DiscoveryActionIds.ReportNorth) northCount++;
            else if (e.EventType == DiscoveryActionIds.VerifySouth) southCount++;
            else if (e.EventType == DiscoveryActionIds.InstallRope) ropeCount++;
            else if (e.EventType == DiscoveryActionIds.LaunchBoat)
            {
                boatCount++;
                remainingBoatSenders.Add(e.ActorIds[0]);
            }
        }

        Assert.AreEqual(1, northCount, "report_north permanent milestone must never be evicted.");
        Assert.AreEqual(1, southCount, "verify_south permanent milestone must never be evicted.");
        Assert.AreEqual(1, ropeCount, "install_rope permanent milestone must never be evicted.");
        Assert.AreEqual(WorldState.MaxLaunchBoatHistoryEntries, boatCount, "launch_boat history must be capped at 16.");
        Assert.AreEqual(19, world.History.Count, "3 permanent milestones + 16 launch_boat = 19 entries.");
        Assert.AreEqual(22, prevSeq, "Latest Seq must be 22 (> History.Count 19).");

        // Pengirim 01..03 ter-evict, pengirim 04..19 tetap ada
        Assert.IsFalse(remainingBoatSenders.Contains("sender_01"));
        Assert.IsFalse(remainingBoatSenders.Contains("sender_02"));
        Assert.IsFalse(remainingBoatSenders.Contains("sender_03"));
        Assert.AreEqual("sender_04", remainingBoatSenders[0]);
        Assert.AreEqual("sender_19", remainingBoatSenders[remainingBoatSenders.Count - 1]);
    }

    [Test]
    public void P2A5A_08_TornWritePlusEvictionProtection_PreEvictionSyncPreventsDoubleLaunch()
    {
        LocalJsonWorldStore store = CreatePersistentStore();
        bool injectTornWriteForSender01 = true;

        var service = new DiscoveryService(
            store,
            AdvanceClock,
            (stage, wid) =>
            {
                if (injectTornWriteForSender01 && stage == AtomicWriteStage.AfterWorldCommitBeforePlayerSave)
                {
                    injectTornWriteForSender01 = false;
                    throw new IOException("Simulated crash after world commit before sender_01 player save.");
                }
            });

        const string worldId = "world_torn_eviction";

        // 1. sender_01 meluncurkan perahu, tetapi crash pasca commit world sebelum player_sender_01.json tersimpan
        Assert.Throws<IOException>(() =>
            service.LaunchPaperBoat(worldId, "sender_01", PaperBoatSeal.Gandum, 1.0, "TornSender", 0));

        // Pastikan bukti di disk world ada, sedangkan file profil sender_01 belum memiliki HasSentBoat=true
        WorldState afterCrashWorld = store.LoadWorld(worldId);
        PlayerState rawSender01BeforeEviction = store.LoadPlayer(worldId, "sender_01");
        Assert.AreEqual(1, afterCrashWorld.Revision);
        Assert.AreEqual(1, afterCrashWorld.TotalBoatsSent);
        Assert.IsFalse(rawSender01BeforeEviction.HasSentBoat, "Simulated torn-write: sender_01 profile was not saved yet.");

        // 2. 16 pengirim berikutnya (sender_02..sender_17) meluncurkan perahu.
        //    Pada peluncuran sender_17, entri sender_01 di-evict dari WorldState.History.
        //    Pre-eviction durable profile sync di bawah WorldLockScope wajib menyinkronkan sender_01 ke disk!
        for (int i = 2; i <= 17; i++)
        {
            string pid = $"sender_{i:D2}";
            BoardSubmissionResult res = service.LaunchPaperBoat(worldId, pid, PaperBoatSeal.Daun, 2.0, pid, i - 1);
            Assert.AreEqual(DiscoveryOutcome.Success, res.Outcome, $"Launch failed for {pid}: {res.Message}");
        }

        // 3. Reload penuh dari disk: sender_01 sudah tidak ada di History, TAPI profilnya durabel HasSentBoat=true
        LocalJsonWorldStore reloadedStore = CreatePersistentStore();
        var reloadedService = new DiscoveryService(reloadedStore, AdvanceClock);

        WorldState finalWorld = reloadedStore.LoadWorld(worldId);
        Assert.AreEqual(17, finalWorld.Revision);
        Assert.AreEqual(17, finalWorld.TotalBoatsSent);
        Assert.AreEqual(16, finalWorld.History.Count);
        for (int i = 0; i < finalWorld.History.Count; i++)
            Assert.AreNotEqual("sender_01", finalWorld.History[i].ActorIds[0], "sender_01 should be evicted from History.");

        PlayerState syncedSender01 = reloadedStore.LoadPlayer(worldId, "sender_01");
        Assert.IsTrue(syncedSender01.HasSentBoat, "Pre-eviction durable sync must have persisted HasSentBoat=true for sender_01.");
        Assert.AreEqual("Gandum", syncedSender01.SentBoatSeal);
        Assert.IsTrue(syncedSender01.HasSubmittedRole(DiscoveryActionIds.LaunchBoat));

        // 4. sender_01 mencoba meluncurkan ulang pasca eviction -> wajib ditolak sebagai duplikat!
        BoardSubmissionResult retry = reloadedService.LaunchPaperBoat(worldId, "sender_01", PaperBoatSeal.Bintang, 1.0, "TornSender", 17);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, retry.Outcome);
        Assert.IsFalse(retry.MutatedWorld);
        Assert.AreEqual(17, retry.Revision);
        Assert.AreEqual(17, retry.WorldSnapshot.TotalBoatsSent);
    }

    [Test]
    public void P2A5A_09_AsyncDiscoveryDispatcher_InspectAndLaunch_UsesCapturedGameplayPhaseSnapshot()
    {
        LocalJsonWorldStore store = CreatePersistentStore();
        var service = new DiscoveryService(store, AdvanceClock);
        const string worldId = "world_async_boat";

        using (var dispatcher = new AsyncDiscoveryDispatcher(
            service,
            workerBeforeExecuteHookForTest: req =>
            {
                // Simulasi jeda antrean/worker agar memverifikasi worker memakai snapshot southPhase saat enqueue
                if (req.Operation == AsyncDiscoveryOperation.LaunchPaperBoat)
                    Thread.Sleep(25);
            }))
        {
            // 1. InspectPaperBoats async
            AsyncDispatchEnqueueResult enqInspect = dispatcher.EnqueueInspectPaperBoats(worldId, "async_p1", "AsyncSatu");
            Assert.AreEqual(AsyncEnqueueStatus.Enqueued, enqInspect.Status);

            AsyncDrainResult drain1 = dispatcher.FlushAndDrain(2500);
            Assert.IsTrue(drain1.Succeeded);

            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion compInspect));
            Assert.AreEqual(AsyncDiscoveryOperation.InspectPaperBoats, compInspect.Operation);
            Assert.IsTrue(compInspect.HasBoardSubmissionResult);
            Assert.AreEqual(DiscoveryOutcome.Inspected, compInspect.BoardSubmissionResult.Outcome);
            Assert.IsFalse(compInspect.BoardSubmissionResult.MutatedWorld);
            Assert.AreEqual(0, compInspect.BoardSubmissionResult.Revision);
            Assert.IsTrue(compInspect.BoardSubmissionResult.PlayerSnapshot.InspectedBoats);

            // 2. LaunchPaperBoat async dengan gameplay snapshot southPhase = 7.5 (< 8.0)
            AsyncDispatchEnqueueResult enqLaunchOk = dispatcher.EnqueueLaunchPaperBoat(
                worldId,
                "async_p1",
                PaperBoatSeal.Bintang,
                southPhaseSeconds: 7.5,
                displayName: "AsyncSatu",
                expectedRevision: 0);
            Assert.AreEqual(AsyncEnqueueStatus.Enqueued, enqLaunchOk.Status);

            AsyncDrainResult drain2 = dispatcher.FlushAndDrain(2500);
            Assert.IsTrue(drain2.Succeeded);

            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion compLaunchOk));
            Assert.AreEqual(AsyncDiscoveryOperation.LaunchPaperBoat, compLaunchOk.Operation);
            Assert.IsTrue(compLaunchOk.HasBoardSubmissionResult);
            Assert.AreEqual(DiscoveryOutcome.Success, compLaunchOk.BoardSubmissionResult.Outcome);
            Assert.IsTrue(compLaunchOk.BoardSubmissionResult.MutatedWorld);
            Assert.AreEqual(1, compLaunchOk.BoardSubmissionResult.Revision);
            Assert.AreEqual(1, compLaunchOk.BoardSubmissionResult.WorldSnapshot.TotalBoatsSent);
            Assert.AreEqual("Bintang", compLaunchOk.BoardSubmissionResult.WorldSnapshot.PaperBoat.Seal);
            Assert.IsTrue(compLaunchOk.BoardSubmissionResult.PlayerSnapshot.HasSentBoat);

            // 3. LaunchPaperBoat async dengan gameplay snapshot southPhase = 8.2 (>= 8.0) -> ditolak RejectedWrongPhase
            AsyncDispatchEnqueueResult enqLaunchClosed = dispatcher.EnqueueLaunchPaperBoat(
                worldId,
                "async_p2",
                PaperBoatSeal.Daun,
                southPhaseSeconds: 8.2,
                displayName: "AsyncDua",
                expectedRevision: 1);
            Assert.AreEqual(AsyncEnqueueStatus.Enqueued, enqLaunchClosed.Status);

            AsyncDrainResult drain3 = dispatcher.FlushAndDrain(2500);
            Assert.IsTrue(drain3.Succeeded);

            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion compLaunchClosed));
            Assert.AreEqual(DiscoveryOutcome.RejectedWrongPhase, compLaunchClosed.BoardSubmissionResult.Outcome);
            Assert.IsFalse(compLaunchClosed.BoardSubmissionResult.MutatedWorld);
            Assert.AreEqual(1, compLaunchClosed.BoardSubmissionResult.Revision);

            // 4. Argumen tidak valid ditolak non-blocking langsung saat enqueue
            AsyncDispatchEnqueueResult enqBadSeal = dispatcher.EnqueueLaunchPaperBoat(
                worldId,
                "async_p2",
                PaperBoatSeal.None,
                southPhaseSeconds: 2.0,
                displayName: "AsyncDua",
                expectedRevision: 1);
            Assert.AreEqual(AsyncEnqueueStatus.RejectedInvalidArgument, enqBadSeal.Status);

            AsyncDrainResult shutdown = dispatcher.GracefulShutdown(2500);
            Assert.IsTrue(shutdown.Succeeded);
        }
    }

    [Test]
    public void P2A5A_10_Eviction17th_Sender01SyncFailure_AbortsWorldCommit_WorldRevisionAndHistoryUnchanged()
    {
        LocalJsonWorldStore innerStore = CreatePersistentStore();
        var faultStore = new EvictionSyncFaultStore(innerStore);
        bool injectTornWriteForSender01 = true;

        var service = new DiscoveryService(
            faultStore,
            AdvanceClock,
            (stage, wid) =>
            {
                if (injectTornWriteForSender01 && stage == AtomicWriteStage.AfterWorldCommitBeforePlayerSave)
                {
                    injectTornWriteForSender01 = false;
                    throw new IOException("Simulated torn-write crash before sender_01 player save.");
                }
            });

        const string worldId = "world_eviction_sync_fail";

        // 1. sender_01 torn-write: masuk WorldState rev=1 & History, tapi player_sender_01.json belum tersimpan HasSentBoat=true
        Assert.Throws<IOException>(() =>
            service.LaunchPaperBoat(worldId, "sender_01", PaperBoatSeal.Gandum, 1.5, "PengirimSatu", 0));

        Assert.AreEqual(1, innerStore.LoadWorld(worldId).Revision);
        Assert.IsFalse(innerStore.LoadPlayer(worldId, "sender_01").HasSentBoat);

        // 2. Pengirim 02..16 berhasil -> rev=16, TotalBoatsSent=16, History.Count=16 (sender_01..sender_16)
        for (int i = 2; i <= 16; i++)
        {
            string pid = $"sender_{i:D2}";
            BoardSubmissionResult r = service.LaunchPaperBoat(worldId, pid, PaperBoatSeal.Daun, 2.0, pid, i - 1);
            Assert.AreEqual(DiscoveryOutcome.Success, r.Outcome, $"Launch failed for {pid}: {r.Message}");
        }

        WorldState worldBefore17 = innerStore.LoadWorld(worldId);
        Assert.AreEqual(16, worldBefore17.Revision);
        Assert.AreEqual(16, worldBefore17.TotalBoatsSent);
        Assert.AreEqual(16, worldBefore17.History.Count);
        Assert.AreEqual("sender_01", worldBefore17.History[0].ActorIds[0]);
        Assert.AreEqual("sender_16", worldBefore17.PaperBoat.SenderPlayerId);

        // 3. Aktifkan kegagalan sinkronisasi profil khusus sender_01 saat pengiriman ke-17 (pre-eviction sync)
        faultStore.FailCommitForPlayerId = "sender_01";
        faultStore.FailureStatus = StoreOperationStatus.IoError;

        BoardSubmissionResult failed17 = service.LaunchPaperBoat(worldId, "sender_17", PaperBoatSeal.Bintang, 3.0, "Pengirim17", 16);
        Assert.IsFalse(failed17.Succeeded, "17th launch must fail when pre-eviction sync for sender_01 fails.");
        Assert.IsFalse(failed17.MutatedWorld, "World must NOT be mutated when pre-eviction sync fails.");
        Assert.AreEqual(DiscoveryOutcome.RejectedStoreFailure, failed17.Outcome);
        Assert.AreEqual(16, failed17.Revision);

        // 4. Reload penuh dari disk: world, revision, PaperBoat, TotalBoatsSent, dan History wajib 100% tidak berubah
        LocalJsonWorldStore reloadedAfterFail = CreatePersistentStore();
        WorldState diskWorld = reloadedAfterFail.LoadWorld(worldId);
        Assert.AreEqual(16, diskWorld.Revision, "World revision must remain unchanged at 16.");
        Assert.AreEqual(16, diskWorld.TotalBoatsSent, "TotalBoatsSent must remain unchanged at 16.");
        Assert.AreEqual("sender_16", diskWorld.PaperBoat.SenderPlayerId, "Active PaperBoat must remain sender_16.");
        Assert.AreEqual(16, diskWorld.History.Count, "History count must remain unchanged at 16.");
        Assert.AreEqual("sender_01", diskWorld.History[0].ActorIds[0], "sender_01 must NOT be evicted when its sync failed.");
        Assert.AreEqual("sender_16", diskWorld.History[15].ActorIds[0], "sender_17 must NOT appear in history.");
        Assert.IsFalse(reloadedAfterFail.LoadPlayer(worldId, "sender_17").HasSentBoat, "sender_17 must not be marked HasSentBoat.");
        Assert.IsFalse(reloadedAfterFail.LoadPlayer(worldId, "sender_01").HasSentBoat, "sender_01 sync failed as injected.");

        // 5. Setelah gangguan hilang, pengiriman ke-17 berhasil bersih: sender_01 tersinkronisasi durabel lalu di-evict
        faultStore.FailCommitForPlayerId = null;
        BoardSubmissionResult recovered17 = service.LaunchPaperBoat(worldId, "sender_17", PaperBoatSeal.Bintang, 3.0, "Pengirim17", 16);
        Assert.AreEqual(DiscoveryOutcome.Success, recovered17.Outcome);
        Assert.IsTrue(recovered17.Succeeded);
        Assert.AreEqual(17, recovered17.Revision);
        Assert.AreEqual(17, recovered17.WorldSnapshot.TotalBoatsSent);
        Assert.AreEqual(16, recovered17.WorldSnapshot.History.Count);
        Assert.AreEqual("sender_02", recovered17.WorldSnapshot.History[0].ActorIds[0]);
        Assert.AreEqual("sender_17", recovered17.WorldSnapshot.PaperBoat.SenderPlayerId);
        Assert.IsTrue(innerStore.LoadPlayer(worldId, "sender_01").HasSentBoat, "sender_01 must be durably synced once retry succeeds.");
    }

    private sealed class EvictionSyncFaultStore : ITransactionalWorldStateStore
    {
        private readonly LocalJsonWorldStore inner;
        public string FailCommitForPlayerId;
        public StoreOperationStatus FailureStatus = StoreOperationStatus.IoError;

        public EvictionSyncFaultStore(LocalJsonWorldStore inner)
        {
            this.inner = inner;
        }

        public WorldStoreEnvironment Environment => inner.Environment;
        public string EnvironmentRootDirectory => inner.EnvironmentRootDirectory;

        public WorldTransactionResult<TResult> ExecuteWorldTransaction<TResult>(
            string worldId,
            Func<IWorldTransactionScope, TResult> transactionBody)
        {
            return inner.ExecuteWorldTransaction(worldId, innerScope =>
                transactionBody(new FaultScope(innerScope, this)));
        }

        private sealed class FaultScope : IWorldTransactionScope
        {
            private readonly IWorldTransactionScope innerScope;
            private readonly EvictionSyncFaultStore owner;

            public FaultScope(IWorldTransactionScope innerScope, EvictionSyncFaultStore owner)
            {
                this.innerScope = innerScope;
                this.owner = owner;
            }

            public StoreLoadResult<WorldState> LoadWorldUnlocked(string worldId) => innerScope.LoadWorldUnlocked(worldId);
            public StoreLoadResult<PlayerState> LoadPlayerUnlocked(string worldId, string playerId) => innerScope.LoadPlayerUnlocked(worldId, playerId);
            public StoreSaveResult<WorldState> TryCommitWorldUnlocked(WorldState world, int expectedRevision, WorldState knownDiskWorld) =>
                innerScope.TryCommitWorldUnlocked(world, expectedRevision, knownDiskWorld);

            public StoreSaveResult<PlayerState> TryCommitPlayerUnlocked(
                PlayerState player,
                bool worldAlreadyValidatedWritable,
                bool playerAlreadyValidatedWritable)
            {
                if (!string.IsNullOrEmpty(owner.FailCommitForPlayerId) &&
                    player != null &&
                    string.Equals(player.PlayerId, owner.FailCommitForPlayerId, StringComparison.Ordinal))
                {
                    return new StoreSaveResult<PlayerState>(
                        owner.FailureStatus,
                        succeeded: false,
                        latestSnapshot: null,
                        diagnosticMessage: "Simulated pre-eviction profile sync failure for " + player.PlayerId);
                }

                return innerScope.TryCommitPlayerUnlocked(player, worldAlreadyValidatedWritable, playerAlreadyValidatedWritable);
            }
        }

        public WorldState LoadWorld(string worldId) => inner.LoadWorld(worldId);
        public bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState committedWorld) => inner.TrySaveWorld(world, expectedRevision, out committedWorld);
        public PlayerState LoadPlayer(string worldId, string playerId) => inner.LoadPlayer(worldId, playerId);
        public void SavePlayer(PlayerState player) => inner.SavePlayer(player);
        public void ResetWorld(string worldId) => inner.ResetWorld(worldId);
        public StoreLoadResult<WorldState> LoadWorldWithStatus(string worldId) => inner.LoadWorldWithStatus(worldId);
        public StoreSaveResult<WorldState> TrySaveWorldWithStatus(WorldState world, int expectedRevision) => inner.TrySaveWorldWithStatus(world, expectedRevision);
        public StoreLoadResult<PlayerState> LoadPlayerWithStatus(string worldId, string playerId) => inner.LoadPlayerWithStatus(worldId, playerId);
        public StoreSaveResult<PlayerState> TrySavePlayerWithStatus(PlayerState player) => inner.TrySavePlayerWithStatus(player);
        public StoreOperationStatus ResetWorldWithStatus(string worldId) => inner.ResetWorldWithStatus(worldId);
    }
}
