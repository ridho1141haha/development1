using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using Raveldis.P2A;
using Raveldis.P2A.Discovery;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// Wrapper tipis PlayMode untuk PersistenceBenchmarkRunner.
/// Menggunakan runner runtime identik dengan jalur CLI standalone (-raveldisBenchmarkP2A4C)
/// pada direktori QA terisolasi (WorldStoreEnvironment.QA).
/// </summary>
[Category("P2A4C_Benchmark")]
public class HuluLarenP2APersistenceBenchmarkTests
{
    private GameObject camObj;
    private GameObject rig;
    private HuluLarenP1 controller;
    private HuluLarenP2ACoordinator coordinator;
    private string tempQaRootDir;
    private DateTime utcNow;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        tempQaRootDir = Path.Combine(Path.GetTempPath(), "raveldis_p2a4c_qa_playmode_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempQaRootDir);
        utcNow = new DateTime(2026, 12, 30, 16, 0, 0, DateTimeKind.Utc);
        InMemoryWorldSessionStore.ResetAllForTest();

        camObj = new GameObject("P2A4C_BenchCamera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        rig = new GameObject("P2A4C_BenchRig");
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
            if (!string.IsNullOrEmpty(tempQaRootDir) && Directory.Exists(tempQaRootDir))
                Directory.Delete(tempQaRootDir, recursive: true);
        }
        catch (Exception)
        {
            // Best-effort temp QA directory cleanup.
        }
    }

    [UnityTest]
    public IEnumerator P2A4C_Bench_01_ReportNorth_30Samples()
    {
        yield return ExecuteActionViaRunner(PersistenceBenchmarkAction.SubmitNorthReport);
    }

    [UnityTest]
    public IEnumerator P2A4C_Bench_02_VerifySouth_30Samples()
    {
        yield return ExecuteActionViaRunner(PersistenceBenchmarkAction.SubmitSouthVerification);
    }

    [UnityTest]
    public IEnumerator P2A4C_Bench_03_PickupRope_30Samples()
    {
        yield return ExecuteActionViaRunner(PersistenceBenchmarkAction.PickupRope);
    }

    [UnityTest]
    public IEnumerator P2A4C_Bench_04_InstallRope_30Samples()
    {
        yield return ExecuteActionViaRunner(PersistenceBenchmarkAction.InstallRope);
    }

    private IEnumerator ExecuteActionViaRunner(PersistenceBenchmarkAction action)
    {
        var runner = new PersistenceBenchmarkRunner(
            PersistenceBenchmarkRunner.DefaultSampleCount,
            PersistenceBenchmarkRunner.DefaultPreTriggerFrames,
            PersistenceBenchmarkRunner.DefaultPostTriggerFrames);

        PersistenceBenchmarkActionReport report = null;
        yield return runner.RunSingleActionCoroutine(
            coordinator,
            action,
            tempQaRootDir,
            r => report = r,
            () => utcNow);

        Assert.IsNotNull(report, "PersistenceBenchmarkRunner wajib mengembalikan report.");
        Assert.AreEqual(PersistenceBenchmarkRunner.DefaultSampleCount, report.RequestedSamples);
        Assert.AreEqual(0, report.FailedSamples, $"Terdapat sampel gagal pada {report.ActionName}.");
        Assert.AreEqual(PersistenceBenchmarkRunner.DefaultSampleCount, report.SuccessSamples);
    }
}
