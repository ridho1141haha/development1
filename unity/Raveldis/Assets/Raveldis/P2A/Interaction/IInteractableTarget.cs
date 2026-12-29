using UnityEngine;

namespace Raveldis.P2A.Interaction
{
    /// <summary>
    /// Kontrak target interaksi kontekstual P2A.2.
    /// Dipisahkan dari tampilan dan penyimpanan agar dapat diuji deterministik tanpa dependency UI/scene.
    /// </summary>
    public interface IInteractableTarget
    {
        string TargetId { get; }
        Vector3 InteractionPoint { get; }
        float EnterRadius { get; }
        float ExitRadius { get; }
        float PriorityBias { get; }
        Collider TargetCollider { get; }
        /// <summary>
        /// Root transform khusus prop target (bukan container lingkungan) untuk dukungan sibling/child collider pada LOS.
        /// </summary>
        Transform TargetRoot { get; }
        bool IsEnabled { get; }

        bool CanInteract(in InteractionContext context);
        string GetVerbLabel(in InteractionContext context);
        string GetTargetLabel(in InteractionContext context);
        void Execute(in InteractionContext context);
    }
}
