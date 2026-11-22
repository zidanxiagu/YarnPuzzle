using UnityEngine;

namespace YarnScapes.Presentation.Blueprint
{
    // Stable IDs are serialized on actual scene nodes, not inferred from screenshots.
    public sealed class UIBlueprintNode : MonoBehaviour
    {
        public string id, asset, action, role;
    }
}
