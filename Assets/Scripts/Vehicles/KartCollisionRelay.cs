using UnityEngine;

/// Lives on the kart's physics sphere and forwards collisions to its
/// VehicleController (wall bumps, kart-vs-kart shoves). Added at runtime.
public class KartCollisionRelay : MonoBehaviour
{
    [HideInInspector] public VehicleController vehicle;

    void OnCollisionEnter(Collision collision)
    {
        if (vehicle != null) vehicle.HandleCollision(collision);
    }
}
