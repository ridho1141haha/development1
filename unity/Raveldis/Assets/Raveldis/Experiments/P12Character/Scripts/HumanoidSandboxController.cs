using UnityEngine;

namespace Raveldis.Experiments.P12Character
{
    /// <summary>
    /// Controller visual terisolasi untuk sandbox P1.2-004.
    /// Tidak mengubah CharacterController, collider, movement, jump physics, atau crossing proof produksi.
    /// </summary>
    public sealed class HumanoidSandboxController : MonoBehaviour
    {
        public GameObject humanoidRoot;
        public GameObject fallbackRedBlock;
        public GameObject hairObject;
        public GameObject cloakObject;
        public GameObject bagObject;
        public Transform rightHandSocket;
        public Transform backSocket;

        public bool UsingHumanoid => humanoidRoot != null && humanoidRoot.activeSelf;

        public void SetVisualMode(bool useHumanoid)
        {
            if (humanoidRoot != null) humanoidRoot.SetActive(useHumanoid);
            if (fallbackRedBlock != null) fallbackRedBlock.SetActive(!useHumanoid);
        }

        public void SetHairVisible(bool visible)
        {
            if (hairObject != null) hairObject.SetActive(visible);
        }

        public void SetCloakVisible(bool visible)
        {
            if (cloakObject != null) cloakObject.SetActive(visible);
        }

        public void SetBagVisible(bool visible)
        {
            if (bagObject != null) bagObject.SetActive(visible);
        }

        public GameObject AttachProbeToSocket(Transform socket, string name = "SocketProbe")
        {
            if (socket == null) return null;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            probe.name = name;
            Destroy(probe.GetComponent<Collider>());
            probe.transform.SetParent(socket, false);
            probe.transform.localScale = Vector3.one * 0.12f;
            return probe;
        }
    }
}
