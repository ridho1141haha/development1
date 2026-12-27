using UnityEngine;
using UnityEngine.InputSystem;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using UnityEngine.InputSystem.EnhancedTouch;

// Add to one empty GameObject in a Unity 6 Universal 3D scene.
// All geometry is temporary. The scene and project settings stay untouched.
public sealed class HuluLarenP1 : MonoBehaviour
{
    CharacterController player;
    Transform wheel;
    Camera view;
    Material common;
    readonly Vector3 spawn = new Vector3(0, .08f, -9);
    float yaw, pitch = 22, vertical, grace, buffered;
    int left = -1, right = -1, falls;
    Vector2 origin, stick;
    bool stone, island, bridge, north;
    string result = "Gerbang Gandum";

    void OnEnable() => EnhancedTouchSupport.Enable();
    void OnDisable() => EnhancedTouchSupport.Disable();

    Transform Part(string label, Vector3 pos, Vector3 size, Color color, bool solid = true)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = label;
        obj.transform.SetParent(transform, false);
        obj.transform.position = pos;
        obj.transform.localScale = size;
        obj.GetComponent<Collider>().enabled = solid;
        var renderer = obj.GetComponent<Renderer>();
        renderer.sharedMaterial = common;
        var props = new MaterialPropertyBlock();
        props.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(props);
        return obj.transform;
    }

    void Start()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) { Debug.LogError("P1 requires URP Lit"); enabled = false; return; }
        common = new Material(shader);
        view = Camera.main;
        if (!view) view = new GameObject("P1 Camera").AddComponent<Camera>();
        view.nearClipPlane = .05f;
        var grass = new Color(.39f,.58f,.28f);
        var rock = new Color(.75f,.7f,.55f);
        var timber = new Color(.56f,.32f,.14f);
        Part("South", new Vector3(0,-.5f,-10), new Vector3(28,1,10), grass);
        Part("North", new Vector3(0,-.5f,10), new Vector3(28,1,10), grass);
        Part("Current", new Vector3(0,-.6f,0), new Vector3(28,.1f,10), new Color(.1f,.55f,.78f), false);
        Part("Bridge", new Vector3(-7,0,0), new Vector3(2.6f,.12f,10.4f), timber);
        Part("Island", Vector3.zero, new Vector3(3,.16f,2.4f), grass);
        foreach (int sign in new [] {-1,1})
            Part("Stone", new Vector3(0,0,sign*3), new Vector3(1.65f,.14f,1.6f), rock);
        Part("Mill", new Vector3(4,3,11), new Vector3(3,6,3), rock);
        wheel = new GameObject("Windmill").transform;
        wheel.SetParent(transform);
        wheel.position = new Vector3(4,5,9.1f);
        for (int i=0; i<4; i++)
        {
            var blade = Part("Blade",wheel.position,new Vector3(.7f,3,.16f),timber,false);
            blade.SetParent(wheel);
            blade.localRotation = Quaternion.Euler(0,0,90*i);
            blade.localPosition = blade.localRotation * Vector3.up * 1.8f;
        }
        player = new GameObject("Traveler").AddComponent<CharacterController>();
        player.transform.SetParent(transform);
        player.transform.position = spawn;
        player.center = Vector3.up * .9f;
        player.height = 1.8f;
        player.radius = .32f;
        player.stepOffset = .2f;
        var body = Part("Coat",spawn+Vector3.up*.9f,new Vector3(.6f,1.7f,.5f),new Color(.83f,.27f,.1f),false);
        body.SetParent(player.transform);
        Physics.SyncTransforms();
    }

    void OnDestroy() { if (common) Destroy(common); }

    void ResetInput()
    {
        left = right = -1;
        stick = Vector2.zero;
        buffered = 0;
    }

    void OnApplicationFocus(bool focused) { if (!focused) ResetInput(); }

    void Controls(out Vector2 move, out Vector2 look, out bool jump)
    {
        move = look = Vector2.zero;
        jump = false;
        var kb = Keyboard.current;
        if (kb != null)
        {
            move = new Vector2((kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0),
                (kb.wKey.isPressed?1:0)-(kb.sKey.isPressed?1:0));
            jump = kb.spaceKey.wasPressedThisFrame;
        }
        var mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.isPressed) look = mouse.delta.ReadValue() * .16f;
        foreach (var t in FingerTouch.activeTouches)
        {
            int id = t.touchId;
            var pos = t.screenPosition;
            if (t.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                if (pos.x > Screen.width*.78f && pos.y < Screen.height*.28f) jump = true;
                else if (pos.x < Screen.width*.5f && left < 0) { left = id; origin = pos; }
                else if (pos.x >= Screen.width*.5f && right < 0) right = id;
            }
            if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
            {
                if (left == id) { left = -1; stick = Vector2.zero; }
                if (right == id) right = -1;
                continue;
            }
            if (left == id) stick = Vector2.ClampMagnitude((pos-origin)/(Screen.height*.14f),1);
            if (right == id) look = t.delta * (110f/Screen.height);
        }
        move = Vector2.ClampMagnitude(move + stick,1);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime,.05f);
        wheel.Rotate(0,0,30*dt);
        Controls(out var move,out var look,out bool jump);
        yaw += look.x;
        pitch = Mathf.Clamp(pitch-look.y,12,62);
        buffered = jump ? .12f : buffered-dt;
        grace = player.isGrounded ? .09f : grace-dt;
        if (player.isGrounded && vertical < 0) vertical = -2;
        if (buffered > 0 && grace > 0)
        {
            vertical = 6.8f;
            grace = buffered = 0;
        }
        vertical -= 20*dt;
        var forward = Quaternion.Euler(0,yaw,0) * new Vector3(move.x,0,move.y);
        player.Move((forward*4.7f + Vector3.up*vertical)*dt);
        var p = player.transform.position;
        if (p.y < -.85f)
        {
            falls++;
            player.enabled = false;
            player.transform.position = north ? new Vector3(0,.08f,7) : spawn;
            player.enabled = true;
            vertical = grace = 0;
            ResetInput();
            ClearTrace("Terjatuh. Bukti perjalanan ini terputus.");
        }
        else if (player.isGrounded && Physics.Raycast(p+Vector3.up*.25f, Vector3.down,out var hit,.5f))
        {
            string surface = hit.collider.name;
            stone |= surface == "Stone";
            island |= surface == "Island";
            bridge |= surface == "Bridge";
            if (surface == "South" || surface == "North")
            {
                bool next = surface == "North";
                if (next != north)
                    ClearTrace(bridge ? "Jembatan aman. Tanpa bukti batu." :
                        stone && island ? "Lintasan terbukti ke " + (next?"utara":"selatan") :
                        !island ? "Belum menginjak pulau." : "Belum menginjak batu.");
                else stone = island = bridge = false;
                north = next;
            }
        }
        var rot = Quaternion.Euler(pitch,yaw,0);
        var pivot = player.transform.position + Vector3.up*1.4f;
        var back = rot*Vector3.back;
        float distance = Physics.SphereCast(pivot,.18f,back,out var wall,5.5f) ?
            Mathf.Max(.1f,wall.distance-.1f) : 5.5f;
        view.transform.SetPositionAndRotation(pivot+back*distance,rot);
    }

    void ClearTrace(string message)
    {
        stone = island = bridge = false;
        result = message;
    }

    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Clamp(Screen.height/37,13,30) };
        GUI.Box(new Rect(0,0,Screen.width,style.fontSize*3),
            result + "\nBatu " + (stone?"OK":"-") + "   Pulau " + (island?"OK":"-") + "   Jatuh " + falls,style);
        if (Touchscreen.current != null)
            GUI.Box(new Rect(Screen.width*.78f,Screen.height*.72f,Screen.width*.22f,Screen.height*.28f),"Lompat",style);
    }
}
