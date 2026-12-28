using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

public class HuluLarenP1ModularEquivalenceTests : InputTestFixture
{
    private GameObject rootObj;
    private GameObject camObj;
    private HuluLarenP1 p1;
    private Keyboard keyboard;
    private Mouse mouse;

    private CharacterController Player => p1.Player;
    private string ResultText => p1.ResultMessage;
    private int Falls => p1.Falls;
    private bool StoneFlag => p1.StoneFlag;
    private bool IslandFlag => p1.IslandFlag;
    private float Yaw => p1.Yaw;

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        base.TearDown();
    }

    private IEnumerator SpawnFresh(int fps = 60)
    {
        Time.captureFramerate = fps;
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        yield return null;

        camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        rootObj = new GameObject("HuluLarenP1Root");
        p1 = rootObj.AddComponent<HuluLarenP1>();
        p1.ApplyMovementProfile(Raveldis.P1.Character.MovementProfileType.Legacy, false);
        yield return null;
        yield return null;
    }

    private IEnumerator HoldKey(UnityEngine.InputSystem.Controls.KeyControl key, int frames)
    {
        Press(key);
        for (int i = 0; i < frames; i++) yield return null;
        Release(key);
        yield return null;
    }

    [UnityTest]
    public IEnumerator REG01_KeyboardMovement_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Vector3 p0 = Player.transform.position;
            yield return HoldKey(keyboard.wKey, 15);
            Vector3 pW = Player.transform.position;
            yield return HoldKey(keyboard.dKey, 15);
            Vector3 pD = Player.transform.position;
            yield return HoldKey(keyboard.sKey, 15);
            Vector3 pS = Player.transform.position;
            yield return HoldKey(keyboard.aKey, 15);
            Vector3 pA = Player.transform.position;
            if ((pW.z > p0.z + 0.2f) && (pD.x > pW.x + 0.2f) && (pS.z < pD.z - 0.2f) && (pA.x < pS.x - 0.2f)) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-01 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    [UnityTest]
    public IEnumerator REG03_CameraAndMovementSimultaneous_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Vector3 p0 = Player.transform.position;
            float yaw0 = Yaw;
            Press(keyboard.wKey);
            Press(mouse.rightButton);
            for (int f = 0; f < 15; f++)
            {
                InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(18f, 6f));
                yield return null;
            }
            Release(mouse.rightButton);
            Release(keyboard.wKey);
            yield return null;
            if ((Mathf.Abs(Yaw - yaw0) > 1f) && (Vector3.Distance(Player.transform.position, p0) > 0.2f)) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-03 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    [UnityTest]
    public IEnumerator REG04_MovementAndJumpSimultaneous_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Vector3 p0 = Player.transform.position;
            float maxY = p0.y;
            Press(keyboard.wKey);
            Press(keyboard.spaceKey);
            yield return null;
            Release(keyboard.spaceKey);
            for (int f = 0; f < 25; f++)
            {
                maxY = Mathf.Max(maxY, Player.transform.position.y);
                yield return null;
            }
            Release(keyboard.wKey);
            yield return null;
            if ((maxY > p0.y + 0.5f) && (Player.transform.position.z > p0.z + 0.3f)) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-04 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    private IEnumerator CrossBridge(bool southToNorth)
    {
        int guard = 0;
        if (southToNorth)
        {
            Press(keyboard.aKey);
            while (Player.transform.position.x > -7.0f && guard++ < 400) yield return null;
            Release(keyboard.aKey);
            yield return null;
            Press(keyboard.wKey);
            guard = 0;
            while (Player.transform.position.z < 6.0f && guard++ < 600) yield return null;
            Release(keyboard.wKey);
            yield return null;
        }
        else
        {
            yield return CrossBridge(true);
            Press(keyboard.sKey);
            guard = 0;
            while (Player.transform.position.z > -6.0f && guard++ < 600) yield return null;
            Release(keyboard.sKey);
            yield return null;
        }
        for (int i = 0; i < 5; i++) yield return null;
    }

    [UnityTest]
    public IEnumerator REG05_BridgeSouthToNorth_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            yield return CrossBridge(true);
            if (Player.transform.position.z > 5.0f && ResultText.Contains("Jembatan aman") && !StoneFlag && Falls == 0) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-05 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    [UnityTest]
    public IEnumerator REG06_BridgeNorthToSouth_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            yield return CrossBridge(false);
            if (Player.transform.position.z < -5.0f && ResultText.Contains("Jembatan aman") && !StoneFlag && Falls == 0) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-06 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    private IEnumerator CrossStones(bool southToNorth)
    {
        var key = southToNorth ? keyboard.wKey : keyboard.sKey;
        float[] jumpZ = southToNorth ? new[] { -5.80f, -2.80f, 0.20f, 3.20f } : new[] { 5.80f, 2.80f, -0.20f, -3.20f };
        int nextJump = 0;
        int guard = 0;
        Press(key);
        while (guard++ < 700)
        {
            float z = Player.transform.position.z;
            if (nextJump < jumpZ.Length)
            {
                bool shouldJump = southToNorth ? (z >= jumpZ[nextJump]) : (z <= jumpZ[nextJump]);
                if (shouldJump && Player.isGrounded)
                {
                    Press(keyboard.spaceKey);
                    yield return null;
                    Release(keyboard.spaceKey);
                    nextJump++;
                }
            }
            if (southToNorth && z > 5.8f && Player.isGrounded) break;
            if (!southToNorth && z < -5.8f && Player.isGrounded) break;
            if (Falls > 0) break;
            yield return null;
        }
        Release(key);
        for (int i = 0; i < 6; i++) yield return null;
    }

    [UnityTest]
    public IEnumerator REG07_StonesSouthToNorth_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            yield return CrossStones(true);
            if (ResultText.Contains("Lintasan terbukti ke utara") && Falls == 0) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-07 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    [UnityTest]
    public IEnumerator REG08_StonesNorthToSouth_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            yield return CrossBridge(true);
            Press(keyboard.dKey);
            int g = 0;
            while (Player.transform.position.x < -0.05f && g++ < 400) yield return null;
            Release(keyboard.dKey);
            yield return null;
            yield return CrossStones(false);
            if (ResultText.Contains("Lintasan terbukti ke selatan") && Falls == 0) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-08 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    [UnityTest]
    public IEnumerator REG09_FallRecovery_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Press(keyboard.wKey);
            int g = 0;
            while (Falls == 0 && g++ < 400) yield return null;
            Release(keyboard.wKey);
            yield return null;
            if (Falls == 1 && Player.transform.position.z < -7.0f && ResultText.Contains("Terjatuh")) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-09 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    [UnityTest]
    public IEnumerator REG10_TraceProofReset_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Press(keyboard.wKey);
            int g = 0;
            bool jumped = false;
            bool sawStone = false;
            while (Falls == 0 && g++ < 500)
            {
                if (!jumped && Player.transform.position.z >= -5.80f && Player.isGrounded)
                {
                    Press(keyboard.spaceKey);
                    yield return null;
                    Release(keyboard.spaceKey);
                    jumped = true;
                }
                if (StoneFlag) sawStone = true;
                yield return null;
            }
            Release(keyboard.wKey);
            yield return null;
            if (sawStone && Falls == 1 && !StoneFlag && !IslandFlag && ResultText.Contains("Terjatuh")) passed++;
        }
        Debug.Log($"[RAVELDIS_P11_002] REG-10 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    [UnityTest]
    public IEnumerator PhysicsEquivalence_234JumpSweep()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-002-jump-sensitivity.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string> { "direction,fps,speed_pct,offset_m,target_takeoff_z,actual_takeoff_z,landing_z,stone_hit,outcome" };

        int[] fpsList = { 30, 60, 90 };
        int[] speedPcts = { 60, 80, 100 };
        string[] directions = { "North", "South" };
        int totalRuns = 0, totalHits = 0, totalShort = 0, totalOvershoot = 0;

        foreach (string dir in directions)
        {
            bool goingNorth = dir == "North";
            float optZ = goingNorth ? -5.80f : 5.80f;
            foreach (int fps in fpsList)
            {
                foreach (int speedPct in speedPcts)
                {
                    for (int oi = -6; oi <= 6; oi++)
                    {
                        float offset = oi * 0.1f;
                        float targetTakeoffZ = goingNorth ? (optZ + offset) : (optZ - offset);
                        yield return SpawnFresh(fps);

                        if (!goingNorth)
                        {
                            Player.enabled = false;
                            Player.transform.position = new Vector3(0f, 0.08f, 9.0f);
                            Player.enabled = true;
                            p1.SetStartingSideForTest(true);
                            yield return null;
                        }

                        var moveKey = goingNorth ? keyboard.wKey : keyboard.sKey;
                        float actualTakeoffZ = float.NaN, landingZ = float.NaN;
                        bool jumped = false, landedAfterJump = false;
                        int guard = 0, maxFrames = fps * 6, airFrames = 0;

                        while (guard < maxFrames)
                        {
                            bool hold = (speedPct == 100) || (speedPct == 80 && (guard % 5 != 4)) || (speedPct == 60 && (guard % 5 < 3));
                            if (hold) Press(moveKey); else Release(moveKey);

                            float z = Player.transform.position.z;
                            if (!jumped)
                            {
                                bool reached = goingNorth ? (z >= targetTakeoffZ) : (z <= targetTakeoffZ);
                                if (reached && Player.isGrounded)
                                {
                                    actualTakeoffZ = z;
                                    Press(keyboard.spaceKey);
                                    yield return null;
                                    Release(keyboard.spaceKey);
                                    jumped = true;
                                    guard++;
                                    continue;
                                }
                            }
                            else
                            {
                                airFrames++;
                                if (airFrames > 3 && Player.isGrounded) { landingZ = Player.transform.position.z; landedAfterJump = true; break; }
                                if (Falls > 0) { landingZ = Player.transform.position.z; break; }
                                if (Player.transform.position.y < -0.2f && float.IsNaN(landingZ)) landingZ = Player.transform.position.z;
                            }
                            yield return null;
                            guard++;
                        }
                        Release(moveKey);
                        yield return null;

                        bool hitStone = StoneFlag && Falls == 0 && landedAfterJump;
                        string outcome;
                        if (hitStone) { outcome = "PASS_STONE"; totalHits++; }
                        else if (!jumped) { outcome = "FAIL_WALKED_OFF_BEFORE_JUMP"; totalOvershoot++; }
                        else
                        {
                            float absLand = Mathf.Abs(landingZ);
                            if (absLand > 3.8f) { outcome = "FAIL_TOO_SHORT"; totalShort++; }
                            else if (absLand < 2.2f) { outcome = "FAIL_OVERSHOOT"; totalOvershoot++; }
                            else { outcome = "FAIL_EDGE_SLIP"; totalShort++; }
                        }
                        totalRuns++;
                        rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F1},{4:F2},{5:F2},{6:F2},{7},{8}",
                            dir, fps, speedPct, offset, targetTakeoffZ, actualTakeoffZ, landingZ, hitStone, outcome));
                    }
                }
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_002] JumpEquivalence total={totalRuns} PASS_STONE={totalHits} TOO_SHORT={totalShort} OVERSHOOT={totalOvershoot}");
        Assert.AreEqual(234, totalRuns);
        Assert.AreEqual(172, totalHits, "PASS_STONE must match baseline 172 exactly");
        Assert.AreEqual(48, totalShort, "FAIL_TOO_SHORT must match baseline 48 exactly");
        Assert.AreEqual(14, totalOvershoot, "FAIL_OVERSHOOT must match baseline 14 exactly");
    }
}
