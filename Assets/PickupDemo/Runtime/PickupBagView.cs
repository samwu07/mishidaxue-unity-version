using UnityEngine;

namespace Foraging.Pickup {
    // A physical shelf object, independent of orders and RushModel state.
    public sealed class PickupBagView : MonoBehaviour {
        public string code,description;
        public Transform[] handles=new Transform[2];
        public Renderer highlight;
        public void ShowHighlight(bool value){if(highlight)highlight.enabled=value;}
    }
}
