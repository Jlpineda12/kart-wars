using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Checkpoint : MonoBehaviour
{
    [HideInInspector] public int index;   // lo asigna el CheckpointManager

    void OnTriggerEnter(Collider other)
    {
        // El que cruza es la ESFERA del kart — buscamos su LapTracker
        LapTracker tracker = other.GetComponentInParent<LapTracker>();
        if (tracker == null)
            tracker = other.GetComponent<LapTracker>();

        if (tracker != null)
            tracker.PassCheckpoint(index);
    }
}