using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.TestTools;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class HuluLarenP1MultitouchTests : InputTestFixture
{
    private GameObject rootObj;
    private GameObject camObj;
    private HuluLarenP1 p1;
    private Touchscreen touchscreen;

    private static readonly FieldInfo PlayerField = typeof(HuluLarenP1).GetField("player", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo YawField = typeof(HuluLarenP1).GetField("yaw", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo PitchField = typeof(HuluLarenP1).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo LeftField = typeof(HuluLarenP1).GetField("left", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo RightField = typeof(HuluLarenP1).GetField("right", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo StickField = typeof(HuluLarenP1).GetField("stick", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly MethodInfo FocusMethod = typeof(HuluLarenP1).GetMethod("OnApplicationFocus", BindingFlags.NonPublic | BindingFlags.Instance);

    private CharacterController Player => (CharacterController)PlayerField.GetValue(p1);
    private float Yaw => (float)YawField.GetValue(p1);
    private float Pitch => (float)PitchField.GetValue(p1);
    private int LeftId => (int)LeftField.GetValue(p1);
    private int RightId => (int)RightField.GetValue(p1);
    private Vector2 Stick => (Vector2)StickField.GetValue(p1);

    private static readonly List<string> CsvRows = new List<string> { "scenario,trial,status,detail" };

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        touchscreen = InputSystem.AddDevice<Touchscreen>();
        // HuluLarenP1 uses EnhancedTouch + OnGUI (not UGUI EventSystem); disable any test-scene EventSystem to avoid UGUI 1.20 internal touch-cache log noise
        foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
        {
            es.enabled = false;
        }
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        base.TearDown();
    }

    [OneTimeTearDown]
    public void WriteCsv()
    {
        string outPath = @"D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-001-multitouch.csv";
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllLines(outPath, CsvRows);
        Debug.Log("[RAVELDIS_P11_001] Saved multitouch CSV: " + outPath + " (" + (CsvRows.Count - 1) + " trials)");
    }

    private IEnumerator SpawnFresh()
    {
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        yield return null;

        camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        rootObj = new GameObject("HuluLarenP1Root");
        p1 = rootObj.AddComponent<HuluLarenP1>();
        yield return null;
        yield return null;
    }

    private Vector2 LeftOrigin => new Vector2(Screen.width * 0.20f, Screen.height * 0.30f);
    private Vector2 LeftForward => new Vector2(Screen.width * 0.20f, Screen.height * 0.55f);
    private Vector2 RightOrigin => new Vector2(Screen.width * 0.65f, Screen.height * 0.55f);
    private Vector2 JumpPos => new Vector2(Screen.width * 0.88f, Screen.height * 0.12f);

    private void Record(string scenario, int trial, bool ok, string detail)
    {
        CsvRows.Add($"{scenario},{trial},{(ok ? "PASS" : "FAIL")},\"{detail.Replace("\"", "'")}\"");
    }

    // REG-02: Virtual touchscreen joystick movement (PlayerLoop-synced queueEventOnly: true)
    [UnityTest]
    public IEnumerator REG02_VirtualTouchscreenMovement_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Vector3 p0 = Player.transform.position;

            // Queue Began WITHOUT forcing InputSystem.Update() early so HuluLarenP1.Update() observes TouchPhase.Began
            BeginTouch(1, LeftOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;
            int idAfterBegan = LeftId;

            for (int f = 1; f <= 20; f++)
            {
                Vector2 pos = Vector2.Lerp(LeftOrigin, LeftForward, f / 20f);
                MoveTouch(1, pos, queueEventOnly: true, screen: touchscreen);
                yield return null;
            }
            EndTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            yield return null;

            float dz = Player.transform.position.z - p0.z;
            bool ok = (idAfterBegan == 1) && (dz > 0.5f) && (LeftId == -1) && (Stick == Vector2.zero);
            if (ok) passed++;
            Record("REG-02", t, ok, $"idAfterBegan={idAfterBegan} dz={dz:F2} leftEnd={LeftId}");
        }
        Debug.Log($"[RAVELDIS_P11_001] REG-02 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    // REG-11: Joystick + Camera orbit simultaneous (2 fingers)
    [UnityTest]
    public IEnumerator REG11_JoystickAndCameraSimultaneous_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Vector3 p0 = Player.transform.position;
            float yaw0 = Yaw;

            BeginTouch(1, LeftOrigin, queueEventOnly: true, screen: touchscreen);
            BeginTouch(2, RightOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;

            for (int f = 1; f <= 20; f++)
            {
                MoveTouch(1, Vector2.Lerp(LeftOrigin, LeftForward, f / 20f), queueEventOnly: true, screen: touchscreen);
                MoveTouch(2, RightOrigin + new Vector2(f * 6f, f * 2f), queueEventOnly: true, screen: touchscreen);
                yield return null;
            }
            EndTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            EndTouch(2, RightOrigin + new Vector2(120f, 40f), queueEventOnly: true, screen: touchscreen);
            yield return null;

            float dist = Vector3.Distance(Player.transform.position, p0);
            float dYaw = Mathf.Abs(Yaw - yaw0);
            bool ok = (dist > 0.5f) && (dYaw > 5f) && (LeftId == -1) && (RightId == -1);
            if (ok) passed++;
            Record("REG-11", t, ok, $"dist={dist:F2} dYaw={dYaw:F2}");
        }
        Debug.Log($"[RAVELDIS_P11_001] REG-11 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    // REG-12: Joystick + Jump simultaneous (2 fingers)
    [UnityTest]
    public IEnumerator REG12_JoystickAndJumpSimultaneous_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Vector3 p0 = Player.transform.position;
            float maxY = p0.y;

            BeginTouch(1, LeftOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;

            for (int f = 1; f <= 30; f++)
            {
                MoveTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
                if (f == 8) BeginTouch(2, JumpPos, queueEventOnly: true, screen: touchscreen);
                if (f == 10) EndTouch(2, JumpPos, queueEventOnly: true, screen: touchscreen);
                yield return null;
                maxY = Mathf.Max(maxY, Player.transform.position.y);
            }
            EndTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            yield return null;

            float dz = Player.transform.position.z - p0.z;
            bool ok = (maxY > p0.y + 0.8f) && (dz > 0.8f);
            if (ok) passed++;
            Record("REG-12", t, ok, $"maxY={maxY:F2} dz={dz:F2}");
        }
        Debug.Log($"[RAVELDIS_P11_001] REG-12 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    // REG-13: Joystick + Camera + Jump simultaneous (3 fingers)
    [UnityTest]
    public IEnumerator REG13_JoystickCameraJumpSimultaneous_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            Vector3 p0 = Player.transform.position;
            float yaw0 = Yaw;
            float maxY = p0.y;

            BeginTouch(1, LeftOrigin, queueEventOnly: true, screen: touchscreen);
            BeginTouch(2, RightOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;

            for (int f = 1; f <= 30; f++)
            {
                MoveTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
                MoveTouch(2, RightOrigin + new Vector2(f * 5f, 0f), queueEventOnly: true, screen: touchscreen);
                if (f == 8) BeginTouch(3, JumpPos, queueEventOnly: true, screen: touchscreen);
                if (f == 10) EndTouch(3, JumpPos, queueEventOnly: true, screen: touchscreen);
                yield return null;
                maxY = Mathf.Max(maxY, Player.transform.position.y);
            }
            EndTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            EndTouch(2, RightOrigin + new Vector2(150f, 0f), queueEventOnly: true, screen: touchscreen);
            yield return null;

            float dist = Vector3.Distance(Player.transform.position, p0);
            float dYaw = Mathf.Abs(Yaw - yaw0);
            bool ok = (dist > 0.8f) && (dYaw > 5f) && (maxY > p0.y + 0.8f);
            if (ok) passed++;
            Record("REG-13", t, ok, $"dist={dist:F2} dYaw={dYaw:F2} maxY={maxY:F2}");
        }
        Debug.Log($"[RAVELDIS_P11_001] REG-13 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    // REG-14: Release 1 finger (right camera) while left joystick finger remains active
    [UnityTest]
    public IEnumerator REG14_ReleaseOneFingerKeepOtherActive_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            BeginTouch(1, LeftOrigin, queueEventOnly: true, screen: touchscreen);
            BeginTouch(2, RightOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;

            for (int f = 1; f <= 10; f++)
            {
                MoveTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
                MoveTouch(2, RightOrigin + new Vector2(f * 4f, 0f), queueEventOnly: true, screen: touchscreen);
                yield return null;
            }
            // Release right finger ONLY
            EndTouch(2, RightOrigin + new Vector2(40f, 0f), queueEventOnly: true, screen: touchscreen);
            yield return null;

            bool rightReleasedLeftKept = (RightId == -1) && (LeftId == 1);
            Vector3 pMid = Player.transform.position;
            for (int f = 1; f <= 10; f++)
            {
                MoveTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
                yield return null;
            }
            float movedAfterRelease = Vector3.Distance(Player.transform.position, pMid);
            EndTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            yield return null;

            bool ok = rightReleasedLeftKept && (movedAfterRelease > 0.4f) && (LeftId == -1);
            if (ok) passed++;
            Record("REG-14", t, ok, $"rightReleasedLeftKept={rightReleasedLeftKept} movedAfter={movedAfterRelease:F2}");
        }
        Debug.Log($"[RAVELDIS_P11_001] REG-14 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    // REG-15: Focus loss during multitouch resets stick and finger IDs
    [UnityTest]
    public IEnumerator REG15_FocusLossDuringMultitouch_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            BeginTouch(1, LeftOrigin, queueEventOnly: true, screen: touchscreen);
            BeginTouch(2, RightOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;
            MoveTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            yield return null;

            bool activeBefore = (LeftId == 1) && (RightId == 2) && (Stick.sqrMagnitude > 0.1f);
            // Simulate focus loss
            FocusMethod.Invoke(p1, new object[] { false });
            bool resetAfter = (LeftId == -1) && (RightId == -1) && (Stick == Vector2.zero);

            EndTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            EndTouch(2, RightOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;

            bool ok = activeBefore && resetAfter;
            if (ok) passed++;
            Record("REG-15", t, ok, $"activeBefore={activeBefore} resetAfter={resetAfter}");
        }
        Debug.Log($"[RAVELDIS_P11_001] REG-15 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }

    // REG-16: Input recovers cleanly after focus returns
    [UnityTest]
    public IEnumerator REG16_InputRecoveryAfterFocus_10Trials()
    {
        int passed = 0;
        for (int t = 1; t <= 10; t++)
        {
            yield return SpawnFresh();
            BeginTouch(1, LeftOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;
            MoveTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            yield return null;

            // Focus lost, touches ended, then focus regained
            FocusMethod.Invoke(p1, new object[] { false });
            EndTouch(1, LeftForward, queueEventOnly: true, screen: touchscreen);
            yield return null;
            FocusMethod.Invoke(p1, new object[] { true });
            yield return null;

            Vector3 pBeforeRecover = Player.transform.position;
            BeginTouch(4, LeftOrigin, queueEventOnly: true, screen: touchscreen);
            yield return null;
            for (int f = 1; f <= 15; f++)
            {
                MoveTouch(4, LeftForward, queueEventOnly: true, screen: touchscreen);
                yield return null;
            }
            EndTouch(4, LeftForward, queueEventOnly: true, screen: touchscreen);
            yield return null;

            float dz = Player.transform.position.z - pBeforeRecover.z;
            bool ok = (dz > 0.5f) && (LeftId == -1);
            if (ok) passed++;
            Record("REG-16", t, ok, $"dzAfterRecover={dz:F2} leftEnd={LeftId}");
        }
        Debug.Log($"[RAVELDIS_P11_001] REG-16 PASS={passed}/10");
        Assert.AreEqual(10, passed);
    }
}
