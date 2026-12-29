using System;
using System.Collections;
using NUnit.Framework;
using Raveldis.P1.Traversal;
using Raveldis.P2A.Discovery;
using Raveldis.P2A.Interaction;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Suite pengujian P2A.3 — Discovery, Personal Proof, Shared Board State Machine,
/// CrossingTracker Hardening (bridge bypass, RopeRoute, anti-jitter), Session Store,
/// dan perbaikan technical debt P2A.2 (TargetRoot cache capacity 32 &amp; cleanup).
/// Seluruh aturan domain diuji dengan waktu dan sampel posisi deterministik.
/// </summary>
public class HuluLarenP2ADiscoveryTests
{
    private InMemoryWorldSessionStore store;
    private DateTime clockUtc;
    private DiscoveryService service;

    [SetUp]
    public void SetUp()
    {
        store = new InMemoryWorldSessionStore();
        clockUtc = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);
        service = new DiscoveryService(store, () => clockUtc);
    }

    [TearDown]
    public void TearDown()
    {
        store?.ClearAllForTest();
        InMemoryWorldSessionStore.ResetAllForTest();
    }

    private void AdvanceClock(int seconds)
    {
        clockUtc = clockUtc.AddSeconds(seconds);
    }

    private static void StepSurface(CrossingTracker tracker, Vector3 pos, string surface, bool grounded = true, float velY = 0f, float normalY = 1f)
    {
        tracker.EvaluateSurfaceSample(grounded, velY, pos, surface, normalY, pos);
    }

    [Test]
    public void P2A3_01_ValidNorthProof()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(0f, 0.05f, -6.5f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");
        StepSurface(tracker, new Vector3(0f, 0.08f, 3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.05f, 6.5f), "North");

        Assert.IsTrue(tracker.JustCrossed);
        Assert.IsTrue(tracker.CrossedWithProof);
        Assert.IsTrue(tracker.CrossedToNorth);
        Assert.IsTrue(tracker.VerifiedNorth);
        Assert.IsFalse(tracker.VerifiedSouth);
        Assert.AreEqual(1, tracker.CrossingSequence);

        PersonalProofResult res = service.RecordPersonalProof("w1", "p1", ProofDirection.North, "Kendi");
        Assert.IsTrue(res.NewlyRecorded);
        Assert.IsTrue(res.HasNorthProof);
        Assert.IsFalse(res.HasSouthProof);
    }

    [Test]
    public void P2A3_02_ValidSouthProof()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(true);

        StepSurface(tracker, new Vector3(0f, 0.05f, 6.5f), "North");
        StepSurface(tracker, new Vector3(0f, 0.08f, 3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");
        StepSurface(tracker, new Vector3(0f, 0.05f, -6.5f), "South");

        Assert.IsTrue(tracker.JustCrossed);
        Assert.IsTrue(tracker.CrossedWithProof);
        Assert.IsFalse(tracker.CrossedToNorth);
        Assert.IsTrue(tracker.VerifiedSouth);
        Assert.IsFalse(tracker.VerifiedNorth);
        Assert.AreEqual(1, tracker.CrossingSequence);

        PersonalProofResult res = service.RecordPersonalProof("w1", "p1", ProofDirection.South, "Kendi");
        Assert.IsTrue(res.NewlyRecorded);
        Assert.IsTrue(res.HasSouthProof);
        Assert.IsFalse(res.HasNorthProof);
    }

    [Test]
    public void P2A3_03_StoneWithoutIsland_Invalid()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(0f, 0.05f, -6.5f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.05f, 6.5f), "North");

        Assert.IsTrue(tracker.JustCrossed);
        Assert.IsFalse(tracker.CrossedWithProof);
        Assert.IsFalse(tracker.VerifiedNorth);
    }

    [Test]
    public void P2A3_04_IslandWithoutStone_Invalid()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(0f, 0.05f, -6.5f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");
        StepSurface(tracker, new Vector3(0f, 0.05f, 6.5f), "North");

        Assert.IsTrue(tracker.JustCrossed);
        Assert.IsFalse(tracker.CrossedWithProof);
        Assert.IsFalse(tracker.VerifiedNorth);
    }

    [Test]
    public void P2A3_05_BridgeCrossing_Invalid_AndPreservesLegacyMessage()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(-7f, 0.05f, -6.0f), "South");
        StepSurface(tracker, new Vector3(-7f, 0.06f, 0.0f), "Bridge");
        StepSurface(tracker, new Vector3(-7f, 0.05f, 6.0f), "North");

        Assert.IsTrue(tracker.JustCrossed);
        Assert.IsFalse(tracker.CrossedWithProof);
        Assert.IsTrue(tracker.CrossedViaBridge);
        Assert.IsFalse(tracker.VerifiedNorth);
        StringAssert.Contains("Jembatan aman", tracker.ResultMessage);
    }

    [Test]
    public void P2A3_06_BridgeEdgeAirborneBypass_AndSlowFrameSwept_Invalid_NoBankMouthFalsePositive()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        // 1. Berjalan di daratan sekitar mulut jembatan TIDAK boleh memicu false positive
        StepSurface(tracker, new Vector3(-7.0f, 0.05f, -5.4f), "South");
        StepSurface(tracker, new Vector3(-6.2f, 0.05f, -5.1f), "South");
        Assert.IsFalse(tracker.Bridge, "Walking on mainland near bridge mouth must NOT trigger Bridge taint.");
        Assert.IsFalse(tracker.AttemptInvalidated);

        // 2. Melompat airborne di sisi tepi jembatan (dalam margin radius karakter + toleransi) di atas sungai
        StepSurface(tracker, new Vector3(-5.35f, 1.10f, 0.0f), string.Empty, grounded: false, velY: 2.0f);
        Assert.IsTrue(tracker.Bridge, "Airborne bypass along bridge edge corridor must mark Bridge.");
        Assert.IsTrue(tracker.AttemptInvalidated);

        // Mendarat di tepi utara -> percobaan harus ditolak
        StepSurface(tracker, new Vector3(-5.35f, 0.05f, 6.0f), "North");
        Assert.IsFalse(tracker.CrossedWithProof);
        Assert.IsFalse(tracker.VerifiedNorth);

        // 3. Slow-frame swept segment: satu langkah besar melintasi koridor jembatan tanpa sample tengah
        tracker.SetSide(false);
        tracker.NotifyTeleportOrRespawn(new Vector3(-7.0f, 0.05f, -6.0f));
        StepSurface(tracker, new Vector3(-7.0f, 0.05f, -6.0f), "South");
        // Anggap pemain membawa Stone+Island lalu frame lambat melompati seluruh koridor jembatan
        StepSurface(tracker, new Vector3(-7.0f, 0.05f, 6.0f), "North");
        Assert.IsTrue(tracker.CrossedViaBridge, "Slow-frame segment crossing bridge corridor must be caught.");
        Assert.IsFalse(tracker.CrossedWithProof);
    }

    [Test]
    public void P2A3_07_BridgeThenStoneAndIsland_RemainsInvalid()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(-7f, 0.05f, -6.0f), "South");
        StepSurface(tracker, new Vector3(-7f, 0.06f, -1.0f), "Bridge");
        // Mencoba memulihkan kelayakan bukti dengan menginjak Stone dan Island setelah menggunakan Bridge
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");
        StepSurface(tracker, new Vector3(0f, 0.05f, 6.0f), "North");

        Assert.IsTrue(tracker.JustCrossed);
        Assert.IsFalse(tracker.CrossedWithProof, "Touching Stone + Island after Bridge must NOT recover proof.");
        Assert.IsTrue(tracker.CrossedViaBridge);
        Assert.IsFalse(tracker.VerifiedNorth);
    }

    [Test]
    public void P2A3_08_RopeRoute_Invalid()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(0f, 0.05f, -6.0f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.25f, 0.0f), "RopeRoute");
        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");
        StepSurface(tracker, new Vector3(0f, 0.05f, 6.0f), "North");

        Assert.IsTrue(tracker.JustCrossed);
        Assert.IsFalse(tracker.CrossedWithProof);
        Assert.IsTrue(tracker.CrossedViaRopeRoute);
        Assert.IsFalse(tracker.VerifiedNorth);
    }

    [Test]
    public void P2A3_09_FloodedStoneSweep_ResetsAttempt_Invalid()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(0f, 0.05f, -6.0f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");
        // Tersapu batu terendam -> RespawnController memanggil NotifyTeleportOrRespawn + ClearTrace
        tracker.NotifyTeleportOrRespawn(new Vector3(0f, 0.08f, -9.0f));
        tracker.ClearTrace("Buih tadi menutup pijakan. Tunggu air surut.");

        Assert.IsFalse(tracker.Stone);
        Assert.IsFalse(tracker.Island);
        Assert.IsTrue(tracker.JustLostProof);
        Assert.IsFalse(tracker.HasActiveAttempt);

        // Teleport/pendaratan ke North tanpa bukti baru harus ditolak
        StepSurface(tracker, new Vector3(0f, 0.05f, 6.5f), "North");
        Assert.IsFalse(tracker.CrossedWithProof);
        Assert.IsFalse(tracker.VerifiedNorth);
    }

    [Test]
    public void P2A3_10_ReturnToOriginBank_ResetsAttempt_PreservesEarnedProof()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);
        tracker.RestorePersonalProof(hasNorthProof: true, hasSouthProof: false);

        // Mulai percobaan dari South, injak Stone, lalu kembali ke South
        StepSurface(tracker, new Vector3(0f, 0.05f, -6.0f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        Assert.IsTrue(tracker.Stone);
        StepSurface(tracker, new Vector3(0f, 0.05f, -6.0f), "South");

        Assert.IsFalse(tracker.Stone, "Returning to origin bank must reset active attempt.");
        Assert.IsFalse(tracker.HasActiveAttempt);
        Assert.IsFalse(tracker.JustCrossed);
        Assert.IsTrue(tracker.VerifiedNorth, "Earned personal proof must remain intact.");
    }

    [Test]
    public void P2A3_11_Respawn_PreservesEarnedProof()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        // Raih bukti utara sah
        StepSurface(tracker, new Vector3(0f, 0.05f, -6.0f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");
        StepSurface(tracker, new Vector3(0f, 0.05f, 6.0f), "North");
        Assert.IsTrue(tracker.VerifiedNorth);

        PersonalProofResult saved = service.RecordPersonalProof("w1", "p1", ProofDirection.North, "Kendi");
        Assert.IsTrue(saved.NewlyRecorded);

        // Jatuh ke sungai & respawn
        tracker.NotifyTeleportOrRespawn(new Vector3(0f, 0.08f, 7.0f));
        tracker.ClearTrace("Terjatuh. Bukti perjalanan ini terputus.");

        Assert.IsTrue(tracker.VerifiedNorth, "VerifiedNorth must persist after respawn.");
        PlayerState reloaded = service.GetPlayerSnapshot("w1", "p1");
        Assert.IsTrue(reloaded.HasNorthProof, "Personal proof in store must persist after respawn.");
    }

    [Test]
    public void P2A3_12_OutOfBounds_ResetsActiveAttempt_PreservesEarnedProof()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);
        tracker.RestorePersonalProof(hasNorthProof: true, hasSouthProof: false);

        StepSurface(tracker, new Vector3(0f, 0.05f, -6.0f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        Assert.IsTrue(tracker.HasActiveAttempt);

        // Out-of-bounds recovery
        tracker.NotifyTeleportOrRespawn(new Vector3(0f, 0.08f, -9.0f));
        tracker.ClearTrace("Keluar batas wilayah. Kembali ke posisi aman.");

        Assert.IsFalse(tracker.HasActiveAttempt);
        Assert.IsTrue(tracker.VerifiedNorth);
    }

    [Test]
    public void P2A3_13_BankColliderJitter_AndStoneJitter_NoSpam()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(0f, 0.05f, -6.0f), "South");

        // Jitter di Stone: beberapa tick grounded/airborne pada Stone hanya memicu JustEnteredStone sekali
        int stoneEvents = 0;
        for (int i = 0; i < 6; i++)
        {
            StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone", grounded: (i % 2 == 0));
            if (tracker.JustEnteredStone) stoneEvents++;
        }
        Assert.AreEqual(1, stoneEvents, "Stone jitter must trigger JustEnteredStone at most once per attempt.");

        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");

        // Jitter di collider tepi North (berulang mendarat di North)
        int crossingEvents = 0;
        for (int i = 0; i < 5; i++)
        {
            StepSurface(tracker, new Vector3(0f, 0.05f, 5.05f), "North");
            if (tracker.JustCrossed) crossingEvents++;
        }
        Assert.AreEqual(1, crossingEvents, "Bank collider jitter must emit exactly one crossing event.");
        Assert.AreEqual(1, tracker.CrossingSequence);
    }

    [Test]
    public void P2A3_14_DuplicateCrossing_SingleSequencePerTrip()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        StepSurface(tracker, new Vector3(0f, 0.05f, -6.0f), "South");
        StepSurface(tracker, new Vector3(0f, 0.08f, -3.0f), "Stone");
        StepSurface(tracker, new Vector3(0f, 0.08f, 0.0f), "Island");
        StepSurface(tracker, new Vector3(0f, 0.05f, 5.2f), "North");
        Assert.AreEqual(1, tracker.CrossingSequence);
        Assert.IsTrue(tracker.JustCrossed);

        // Tick berikutnya masih di North -> tidak boleh menggandakan sequence atau event
        StepSurface(tracker, new Vector3(0f, 0.05f, 5.3f), "North");
        Assert.AreEqual(1, tracker.CrossingSequence);
        Assert.IsFalse(tracker.JustCrossed);
    }

    [Test]
    public void P2A3_15_DuplicatePersonalProof_Idempotent()
    {
        PersonalProofResult first = service.RecordPersonalProof("w1", "p1", ProofDirection.North, "Kendi");
        AdvanceClock(5);
        PersonalProofResult second = service.RecordPersonalProof("w1", "p1", ProofDirection.North, "Kendi");

        Assert.IsTrue(first.NewlyRecorded);
        Assert.AreEqual(DiscoveryOutcome.Success, first.Outcome);
        Assert.IsFalse(second.NewlyRecorded);
        Assert.AreEqual(DiscoveryOutcome.AlreadyRecorded, second.Outcome);
        Assert.IsTrue(second.HasNorthProof);
    }

    [Test]
    public void P2A3_16_NorthReportWithoutProof_Rejected()
    {
        BoardSubmissionResult res = service.SubmitNorthReport("w1", "p1", "Kendi");
        Assert.IsFalse(res.Succeeded);
        Assert.IsFalse(res.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedMissingProof, res.Outcome);
        Assert.AreEqual(RouteStage.Unreported, res.RouteStage);
        Assert.AreEqual(0, res.Revision);
        Assert.IsNull(res.WorldSnapshot.FirstFinder);
        Assert.AreEqual(0, res.WorldSnapshot.History.Count);
    }

    [Test]
    public void P2A3_17_SouthVerificationBeforeNorthReported_Rejected()
    {
        service.RecordPersonalProof("w1", "p1", ProofDirection.South, "Kendi");
        BoardSubmissionResult res = service.SubmitSouthVerification("w1", "p1", "Kendi");

        Assert.IsFalse(res.Succeeded);
        Assert.IsFalse(res.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedWrongStage, res.Outcome);
        Assert.AreEqual(RouteStage.Unreported, res.RouteStage);
        Assert.AreEqual(0, res.Revision);
    }

    [Test]
    public void P2A3_18_EarlySouthProof_RemainsValidAfterNorthReport()
    {
        // Pemain B memperoleh bukti selatan lebih awal sebelum papan utara dilaporkan
        service.RecordPersonalProof("w1", "player-b", ProofDirection.South, "Ranting");
        Assert.AreEqual(
            DiscoveryOutcome.RejectedWrongStage,
            service.SubmitSouthVerification("w1", "player-b", "Ranting").Outcome);

        // Pemain A melaporkan papan utara
        service.RecordPersonalProof("w1", "player-a", ProofDirection.North, "Kendi");
        BoardSubmissionResult northRes = service.SubmitNorthReport("w1", "player-a", "Kendi");
        Assert.IsTrue(northRes.Succeeded);
        Assert.AreEqual(RouteStage.NorthReported, northRes.RouteStage);

        // Bukti selatan Pemain B yang diperoleh lebih awal tetap sah untuk mengesahkan papan selatan
        BoardSubmissionResult southRes = service.SubmitSouthVerification("w1", "player-b", "Ranting");
        Assert.IsTrue(southRes.Succeeded);
        Assert.AreEqual(RouteStage.TwoWayVerified, southRes.RouteStage);
        Assert.AreEqual("player-b", southRes.WorldSnapshot.VerifiedReturn.PrimaryPlayerId);
    }

    [Test]
    public void P2A3_19_SinglePlayerCompletesBothDirections()
    {
        service.RecordPersonalProof("w1", "solo", ProofDirection.North, "Kendi");
        BoardSubmissionResult r1 = service.SubmitNorthReport("w1", "solo", "Kendi");
        Assert.IsTrue(r1.Succeeded);
        Assert.AreEqual(RouteStage.NorthReported, r1.RouteStage);
        Assert.AreEqual(1, r1.Revision);

        AdvanceClock(10);
        service.RecordPersonalProof("w1", "solo", ProofDirection.South, "Kendi");
        BoardSubmissionResult r2 = service.SubmitSouthVerification("w1", "solo", "Kendi");
        Assert.IsTrue(r2.Succeeded);
        Assert.AreEqual(RouteStage.TwoWayVerified, r2.RouteStage);
        Assert.AreEqual(2, r2.Revision);
        Assert.AreEqual("solo", r2.WorldSnapshot.FirstFinder.PrimaryPlayerId);
        Assert.AreEqual("solo", r2.WorldSnapshot.VerifiedReturn.PrimaryPlayerId);
        Assert.IsTrue(r2.PlayerSnapshot.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
        Assert.IsTrue(r2.PlayerSnapshot.HasSubmittedRole(DiscoveryActionIds.VerifySouth));
    }

    [Test]
    public void P2A3_20_TwoPlayersContributeSeparately()
    {
        service.RecordPersonalProof("w1", "p-a", ProofDirection.North, "Kendi");
        BoardSubmissionResult r1 = service.SubmitNorthReport("w1", "p-a", "Kendi");
        Assert.IsTrue(r1.Succeeded);

        service.RecordPersonalProof("w1", "p-b", ProofDirection.South, "Ranting");
        BoardSubmissionResult r2 = service.SubmitSouthVerification("w1", "p-b", "Ranting");
        Assert.IsTrue(r2.Succeeded);

        Assert.AreEqual(RouteStage.TwoWayVerified, r2.RouteStage);
        Assert.AreEqual("p-a", r2.WorldSnapshot.FirstFinder.PrimaryPlayerId);
        Assert.AreEqual("Kendi", r2.WorldSnapshot.FirstFinder.PrimaryDisplayName);
        Assert.AreEqual("p-b", r2.WorldSnapshot.VerifiedReturn.PrimaryPlayerId);
        Assert.AreEqual("Ranting", r2.WorldSnapshot.VerifiedReturn.PrimaryDisplayName);
        Assert.AreEqual(2, r2.WorldSnapshot.History.Count);
    }

    [Test]
    public void P2A3_21_DuplicateSubmission_NoRevisionOrHistoryInflation()
    {
        service.RecordPersonalProof("w1", "p-a", ProofDirection.North, "Kendi");
        BoardSubmissionResult r1 = service.SubmitNorthReport("w1", "p-a", "Kendi");
        Assert.IsTrue(r1.Succeeded);
        Assert.AreEqual(1, r1.Revision);

        BoardSubmissionResult dupSame = service.SubmitNorthReport("w1", "p-a", "Kendi");
        Assert.IsFalse(dupSame.Succeeded);
        Assert.IsFalse(dupSame.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, dupSame.Outcome);
        Assert.AreEqual(1, dupSame.Revision);
        Assert.AreEqual(1, dupSame.WorldSnapshot.History.Count);

        service.RecordPersonalProof("w1", "p-a", ProofDirection.South, "Kendi");
        BoardSubmissionResult r2 = service.SubmitSouthVerification("w1", "p-a", "Kendi");
        Assert.IsTrue(r2.Succeeded);
        Assert.AreEqual(2, r2.Revision);

        BoardSubmissionResult dupSouth = service.SubmitSouthVerification("w1", "p-a", "Kendi");
        Assert.IsFalse(dupSouth.Succeeded);
        Assert.AreEqual(2, dupSouth.Revision);
        Assert.AreEqual(2, dupSouth.WorldSnapshot.History.Count);
    }

    [Test]
    public void P2A3_22_FirstFinder_Immutable()
    {
        service.RecordPersonalProof("w1", "p-a", ProofDirection.North, "Kendi");
        service.SubmitNorthReport("w1", "p-a", "Kendi");

        service.RecordPersonalProof("w1", "p-b", ProofDirection.North, "Ranting");
        BoardSubmissionResult overwriteAttempt = service.SubmitNorthReport("w1", "p-b", "Ranting");

        Assert.IsFalse(overwriteAttempt.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, overwriteAttempt.Outcome);
        Assert.AreEqual("p-a", overwriteAttempt.WorldSnapshot.FirstFinder.PrimaryPlayerId);
        Assert.AreEqual("Kendi", overwriteAttempt.WorldSnapshot.FirstFinder.PrimaryDisplayName);
        Assert.AreEqual(1, overwriteAttempt.Revision);
    }

    [Test]
    public void P2A3_23_Revision_StrictlyMonotonic()
    {
        WorldState w0 = service.GetWorldSnapshot("w1");
        Assert.AreEqual(0, w0.Revision);

        service.RecordPersonalProof("w1", "p1", ProofDirection.North, "Kendi");
        BoardSubmissionResult r1 = service.SubmitNorthReport("w1", "p1", "Kendi");
        Assert.AreEqual(1, r1.Revision);
        Assert.AreEqual(1, r1.WorldSnapshot.History[0].Seq);

        service.RecordPersonalProof("w1", "p1", ProofDirection.South, "Kendi");
        BoardSubmissionResult r2 = service.SubmitSouthVerification("w1", "p1", "Kendi");
        Assert.AreEqual(2, r2.Revision);
        Assert.AreEqual(2, r2.WorldSnapshot.History[1].Seq);
    }

    [Test]
    public void P2A3_24_ReadOnlyInspection_ZeroMutation()
    {
        BoardInspectionSnapshot before = service.InspectBoard("w1", "p1");
        Assert.AreEqual(RouteStage.Unreported, before.RouteStage);
        Assert.AreEqual(0, before.Revision);
        Assert.IsFalse(before.CanReportNorth);
        Assert.IsFalse(before.CanVerifySouth);
        Assert.AreEqual(0, store.StoredWorldCount, "Read-only inspection must not mutate store.");
        Assert.AreEqual(0, store.StoredPlayerCount, "Read-only inspection must not mutate store.");

        service.RecordPersonalProof("w1", "p1", ProofDirection.North, "Kendi");
        BoardInspectionSnapshot ready = service.InspectBoard("w1", "p1");
        Assert.IsTrue(ready.CanReportNorth);
        Assert.IsFalse(ready.CanVerifySouth);
        Assert.AreEqual(0, service.GetWorldSnapshot("w1").Revision);
    }

    [Test]
    public void P2A3_25_SessionReloadRecovery_IsolatedStore()
    {
        // Simulasi dua lifecycle service berbeda berbagi satu InMemoryWorldSessionStore (scene reload dalam sesi yang sama)
        var sessionStore = new InMemoryWorldSessionStore();
        var serviceBeforeReload = new DiscoveryService(sessionStore, () => clockUtc);
        serviceBeforeReload.RecordPersonalProof("hulu-session", "p1", ProofDirection.North, "Kendi");
        serviceBeforeReload.SubmitNorthReport("hulu-session", "p1", "Kendi");

        // Scene reload: instance service baru, store sesi yang sama
        var serviceAfterReload = new DiscoveryService(sessionStore, () => clockUtc);
        WorldState recoveredWorld = serviceAfterReload.GetWorldSnapshot("hulu-session");
        PlayerState recoveredPlayer = serviceAfterReload.GetPlayerSnapshot("hulu-session", "p1");

        Assert.AreEqual(RouteStage.NorthReported, recoveredWorld.RouteStage);
        Assert.AreEqual(1, recoveredWorld.Revision);
        Assert.AreEqual("p1", recoveredWorld.FirstFinder.PrimaryPlayerId);
        Assert.IsTrue(recoveredPlayer.HasNorthProof);
        Assert.IsTrue(recoveredPlayer.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
    }

    [Test]
    public void P2A3_26_SilentProofRestoration_NoCrossingOrNotificationEvent()
    {
        var tracker = new CrossingTracker();
        tracker.RestorePersonalProof(hasNorthProof: true, hasSouthProof: true);

        Assert.IsTrue(tracker.VerifiedNorth);
        Assert.IsTrue(tracker.VerifiedSouth);
        Assert.IsTrue(tracker.BothDirectionsVerified);
        Assert.IsFalse(tracker.JustCrossed, "RestorePersonalProof must NOT emit JustCrossed.");
        Assert.IsFalse(tracker.CrossedWithProof, "RestorePersonalProof must NOT emit CrossedWithProof.");
        Assert.IsFalse(tracker.JustEnteredStone);
        Assert.IsFalse(tracker.JustEnteredIsland);
        Assert.AreEqual(0, tracker.CrossingSequence, "RestorePersonalProof must NOT increment CrossingSequence.");
    }

    [Test]
    public void P2A3_27_WorldIsolation()
    {
        service.RecordPersonalProof("world-a", "p1", ProofDirection.North, "Kendi");
        service.SubmitNorthReport("world-a", "p1", "Kendi");

        WorldState worldB = service.GetWorldSnapshot("world-b");
        PlayerState playerInWorldB = service.GetPlayerSnapshot("world-b", "p1");

        Assert.AreEqual(RouteStage.Unreported, worldB.RouteStage);
        Assert.AreEqual(0, worldB.Revision);
        Assert.IsNull(worldB.FirstFinder);
        Assert.IsFalse(playerInWorldB.HasNorthProof, "Personal proof must NOT leak across worlds.");
    }

    [Test]
    public void P2A3_28_PlayerIsolation()
    {
        service.RecordPersonalProof("w1", "p-a", ProofDirection.North, "Kendi");
        PlayerState pB = service.GetPlayerSnapshot("w1", "p-b");

        Assert.IsFalse(pB.HasNorthProof, "Personal proof must NOT leak across player profiles.");
        Assert.IsFalse(pB.HasSouthProof);
        Assert.AreEqual(0, pB.SubmittedRoles.Count);
    }

    [Test]
    public void P2A3_29_DeepCopyIntegrity_NestedCollectionsProtected()
    {
        service.RecordPersonalProof("w1", "p-a", ProofDirection.North, "Kendi");
        BoardSubmissionResult res = service.SubmitNorthReport("w1", "p-a", "Kendi");

        // Mutasi agresif pada snapshot yang dikembalikan
        res.WorldSnapshot.RouteStage = RouteStage.Unreported;
        res.WorldSnapshot.Revision = 999;
        res.WorldSnapshot.FirstFinder.Members[0].DisplayName = "CORRUPTED";
        res.WorldSnapshot.FirstFinder.Members.Add(new CreditMember("hacker", "Hacker"));
        res.WorldSnapshot.History[0].ActorNames[0] = "CORRUPTED";
        res.WorldSnapshot.History.Clear();
        res.PlayerSnapshot.HasNorthProof = false;
        res.PlayerSnapshot.SubmittedRoles.Clear();

        // Reload dari store harus 100% utuh
        WorldState freshWorld = service.GetWorldSnapshot("w1");
        PlayerState freshPlayer = service.GetPlayerSnapshot("w1", "p-a");

        Assert.AreEqual(RouteStage.NorthReported, freshWorld.RouteStage);
        Assert.AreEqual(1, freshWorld.Revision);
        Assert.AreEqual(1, freshWorld.FirstFinder.Members.Count);
        Assert.AreEqual("Kendi", freshWorld.FirstFinder.PrimaryDisplayName);
        Assert.AreEqual(1, freshWorld.History.Count);
        Assert.AreEqual("Kendi", freshWorld.History[0].ActorNames[0]);
        Assert.IsTrue(freshPlayer.HasNorthProof);
        Assert.IsTrue(freshPlayer.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
    }

    [Test]
    public void P2A3_30_ResetWorldIsolation_ClearsOnlyTargetWorldAndItsPlayers()
    {
        service.RecordPersonalProof("w1", "p1", ProofDirection.North, "Kendi");
        service.SubmitNorthReport("w1", "p1", "Kendi");

        service.RecordPersonalProof("w2", "p1", ProofDirection.North, "Kendi");
        service.SubmitNorthReport("w2", "p1", "Kendi");

        service.ResetWorld("w1");

        WorldState w1After = service.GetWorldSnapshot("w1");
        PlayerState p1W1After = service.GetPlayerSnapshot("w1", "p1");
        WorldState w2After = service.GetWorldSnapshot("w2");
        PlayerState p1W2After = service.GetPlayerSnapshot("w2", "p1");

        Assert.AreEqual(RouteStage.Unreported, w1After.RouteStage);
        Assert.AreEqual(0, w1After.Revision);
        Assert.IsFalse(p1W1After.HasNorthProof, "ResetWorld must also clear players of that world.");

        Assert.AreEqual(RouteStage.NorthReported, w2After.RouteStage, "ResetWorld must NOT affect other worlds.");
        Assert.AreEqual(1, w2After.Revision);
        Assert.IsTrue(p1W2After.HasNorthProof, "ResetWorld must NOT affect players in other worlds.");
    }

    [UnityTest]
    public IEnumerator P2A3_31_TargetRootCacheCapacity32_AndCleanup_RejectsDestroyed()
    {
        Assert.AreEqual(
            InteractableRegistry.DefaultCapacity,
            InteractionLineOfSight.RootValidationCacheCapacity,
            "RootValidationCacheCapacity must match InteractableRegistry.DefaultCapacity (32).");
        Assert.AreEqual(32, InteractionLineOfSight.RootValidationCacheCapacity);

        var los = new InteractionLineOfSight();
        var tempObj = new GameObject("P2A3_TempPropRoot");
        tempObj.transform.position = new Vector3(0f, 0.5f, 1.5f);
        var col = tempObj.AddComponent<BoxCollider>();
        Physics.SyncTransforms();

        var dummy = new StubTarget("temp_prop", tempObj.transform.position, col, tempObj.transform);
        var ctx = new InteractionContext(
            playerPosition: Vector3.zero,
            playerForward: Vector3.forward,
            cameraForward: Vector3.forward,
            isGrounded: true,
            timeSeconds: 1.0);

        Assert.IsTrue(los.HasLineOfSight(in ctx, dummy));
        Assert.AreEqual(1, los.ValidatedRootCacheCount);

        // Hancurkan target -> cache tidak boleh menerima referensi destroyed
        UnityEngine.Object.Destroy(tempObj);
        yield return null;

        Assert.IsFalse(los.HasLineOfSight(in ctx, dummy));

        los.ClearRootValidationCache();
        Assert.AreEqual(0, los.ValidatedRootCacheCount, "ClearRootValidationCache must reset cache count to 0.");
    }

    private sealed class StubTarget : IInteractableTarget
    {
        public string TargetId { get; }
        public Vector3 InteractionPoint { get; }
        public float EnterRadius => InteractionResolver.DefaultEnterRadius;
        public float ExitRadius => InteractionResolver.DefaultExitRadius;
        public float PriorityBias => 0f;
        public Collider TargetCollider { get; }
        public Transform TargetRoot { get; }
        public bool IsEnabled => TargetRoot != null;

        public StubTarget(string id, Vector3 point, Collider col, Transform root)
        {
            TargetId = id;
            InteractionPoint = point;
            TargetCollider = col;
            TargetRoot = root;
        }

        public bool CanInteract(in InteractionContext context) => IsEnabled;
        public string GetVerbLabel(in InteractionContext context) => "Periksa";
        public string GetTargetLabel(in InteractionContext context) => "Uji";
        public void Execute(in InteractionContext context) { }
    }
}
