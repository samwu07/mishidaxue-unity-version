using UnityEngine;
namespace Foraging {
    public class CarryContact : MonoBehaviour {
        public RushRuntime owner;
        void OnCollisionEnter(Collision collision){if(owner)owner.CountContact();}
    }
}
