using UnityEngine;

public sealed class DebugHUDOverlay : MonoBehaviour
{
    private HuluLarenP1 owner;

    public void Initialize(HuluLarenP1 hudOwner)
    {
        owner = hudOwner;
    }

    void OnGUI()
    {
        owner?.DrawDebugHUD();
    }
}
