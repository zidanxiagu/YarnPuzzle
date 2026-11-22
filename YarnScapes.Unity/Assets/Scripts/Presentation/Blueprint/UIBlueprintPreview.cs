using UnityEngine;

namespace YarnScapes.Presentation.Blueprint
{
    // Isolated design workbench: no repository/progress store and no production-save access.
    public sealed class UIBlueprintPreview : MonoBehaviour
    {
        public UIBlueprintView view;
        public string lastAction;
        private void Start() { view.ActionRequested += Handle; }
        private void OnDestroy() { if (view != null) view.ActionRequested -= Handle; }
        private void Handle(string action)
        {
            lastAction = action;
            if (action == "home" || action == "collection") view.Build(action);
            else if (action == "resume" || action.StartsWith("art:")) view.Build("gameplay");
            else Debug.Log("BLUEPRINT_ACTION_UNBOUND: " + action + " (design workbench; no gameplay/save mutation)");
        }
    }
}
