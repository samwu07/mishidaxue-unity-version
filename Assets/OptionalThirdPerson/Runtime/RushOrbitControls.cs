using UnityEngine;
using Foraging.OptionalView;

namespace Foraging {
    // When the optional folder is removed, Unity compiles away these partial method calls.
    public partial class RushRuntime {
        OptionalThirdPerson orbitView;

        internal void SetOrbitView(OptionalThirdPerson viewOverride) {
            orbitView = viewOverride;
        }

        partial void CustomizeGameplayMovement(ref Vector2 input, ref bool handlesLook) {
            if (!orbitView || !orbitView.CanOrbit) return;
            handlesLook = true;
            if(!orbitView.FreeFlight)orbitView.ApplyMovement(ref input, ref yaw);
        }

        partial void CustomizeGameplayAim(ref Ray aim, ref bool showReticle) {
            if (!orbitView || !orbitView.CanOrbit) return;
            // Keep interaction from the player's eyes even when the camera is facing the player.
            aim = new Ray(player.TransformPoint(eyePosition), Quaternion.Euler(pitch, yaw, 0) * Vector3.forward);
            showReticle = false;
        }
    }
}
